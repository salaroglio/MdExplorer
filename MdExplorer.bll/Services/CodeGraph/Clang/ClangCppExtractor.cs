using ClangSharp.Interop;
using MdExplorer.Features.Services;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace MdExplorer.Features.Services.CodeGraph.Clang
{
    /// <summary>
    /// C e C++ nel grafo del codice con un compilatore vero (sprint 2026-12-03-Grafo-Del-Codice-C-Cpp): Clang come libreria,
    /// l'equivalente di Roslyn per il C#. Ogni <c>.c</c> si compila come C, gli altri sorgenti come C++; le intestazioni
    /// seguono chi le include (D1).
    /// <para>
    /// <b>Unità di lavoro</b> = unità di traduzione (un sorgente con tutto ciò che include). La stessa intestazione arriva
    /// da più unità: ciò che se ne ricava si UNISCE (stessa chiave = stesso simbolo), così il risultato non dipende
    /// dall'ordine. Si analizzano tutte le unità dell'ambito anche quando si riscrive un file solo, come Roslyn compila
    /// tutto il progetto: dove sta la definizione di un simbolo lo sa solo chi le ha viste tutte.
    /// </para>
    /// <para>
    /// <b>Chiave di un simbolo</b> = l'USR di Clang: uguale fra dichiarazione e definizione e fra unità diverse, distingue
    /// gli overload. <b>Dichiarazione e definizione</b> sono un simbolo solo, scritto nel file della definizione (righe e
    /// corpo sono i suoi); senza definizione nell'ambito (virtuale pura, funzione di un altro programma) nel file della
    /// prima dichiarazione. Una classe solo annunciata (<c>struct sqlite3;</c>) è un simbolo esterno.
    /// </para>
    /// <para>
    /// <b>Che cosa NON entra</b>, detto qui perché non sia un taglio silenzioso: i namespace non sono nodi (come in C#:
    /// stanno nel nome qualificato); le macro non sono simboli (le chiamate dentro una macro sì, alla riga dove è usata);
    /// le chiamate attraverso un puntatore a funzione non hanno una destinazione; gli usi di variabili e campi non sono
    /// relazioni (come in C#).
    /// </para>
    /// </summary>
    public sealed class ClangCppExtractor : ICodeExtractor
    {
        private static readonly HashSet<string> CSources = new(StringComparer.OrdinalIgnoreCase) { ".c" };
        private static readonly HashSet<string> CppSources = new(StringComparer.OrdinalIgnoreCase) { ".cc", ".cpp", ".cxx", ".c++" };

        private readonly ClangToolchainStore _store;
        private readonly ILogger<ClangCppExtractor> _logger;

        public ClangCppExtractor(ClangToolchainStore store, ILogger<ClangCppExtractor> logger)
        {
            _store = store; _logger = logger;
            ClangNative.Use(store);
        }

        public string LanguageId => CodeLanguages.Cpp;
        public string ExtractorName => "clang";
        /// <summary>La versione di Clang ne fa parte: un compilatore nuovo può risolvere diversamente.</summary>
        public string ExtractorVersion => "1+clang" + ClangToolchain.Version;

        public string Availability => _store.IsInstalled
            ? "ready"
            : UiText.Say($"compilatore C/C++ da scaricare (circa {ClangToolchain.ApproxDownloadMb(_store.Rid)} MB)", $"C/C++ compiler to download (about {ClangToolchain.ApproxDownloadMb(_store.Rid)} MB)");

        // ------------------------------------------------------------------ ciò che si raccoglie da un'unità

        private sealed class Target
        {
            public string Usr, Name, Qualified, Chain;
            public bool Local;
        }

        /// <param name="Chain">La destinazione e ciò che la contiene, ognuno col file dove QUESTA unità lo vede definito: vedi <see cref="Occurrence.Chain"/>.</param>
        private sealed record Ref(string Usr, string Name, string Qualified, string Chain, string Relation, string Confidence, int Line, bool Dynamic);

        private sealed class Param { public string Name, Type, Direction, Default; public bool Nullable; }

        /// <summary>Una dichiarazione vista in un file: più unità danno la stessa, e i riferimenti si uniscono.</summary>
        private sealed class Occurrence
        {
            public string Usr, Kind, Name, Qualified, File, Signature, ReturnType, ReturnTypeName, Visibility, Comment;
            public string ParentUsr, ParentName, ParentQualified;
            /// <summary>
            /// La dichiarazione e ciò che la contiene (dall'interno all'esterno), una riga «chiave TAB file della definizione
            /// vista da questa unità». Serve quando lo stesso nome è definito in più file: sono programmi diversi (in un
            /// programma solo una definizione è ammessa), quindi simboli diversi, distinti dal file della definizione.
            /// </summary>
            public string Chain;
            /// <summary>La chiave del simbolo nel grafo: la chiave di Clang, più il file quando il nome è definito in più file.</summary>
            public string Key;
            public int LineStart, LineEnd, Column;
            public bool IsStatic, IsDefinition;
            public List<Param> Params = new();
            public HashSet<Ref> Refs = new();
            /// <summary>Tabelle e procedure nominate dall'SQL scritto nelle stringhe del corpo.</summary>
            public HashSet<(string Name, SqlAccess Access, bool Dynamic, int Line)> Sql = new();
            /// <summary>Metodo banale (vuoto, getter, setter, costante): lo descrive MdExplorer, non l'LLM.</summary>
            public string Trivial, TrivialOf;
        }

        private sealed record Include(string From, int Line, string Written, string To, bool Found);

        private sealed class Collected
        {
            public readonly Dictionary<(string File, string Usr, int Line, bool Def, string Chain), Occurrence> Occurrences = new();
            public readonly Dictionary<string, HashSet<string>> Overriders = new(StringComparer.Ordinal);
            public readonly HashSet<Include> Includes = new();
            public readonly Dictionary<string, SortedSet<string>> CompiledAs = new(StringComparer.Ordinal);
            /// <summary>Un typedef che dà solo il nome a una struct (<c>typedef struct {…} Foo;</c>): chi lo usa, usa la struct.</summary>
            public readonly Dictionary<string, string> Aliases = new(StringComparer.Ordinal);
            public readonly HashSet<string> Seen = new(StringComparer.Ordinal);
            public readonly Dictionary<string, (int Errors, string First)> Errors = new(StringComparer.Ordinal);
            public readonly List<string> Failed = new();
            /// <summary>I sorgenti che nessun file di progetto nomina: analizzati con le opzioni predefinite (D4).</summary>
            public readonly List<string> Assumed = new();

            public void Merge(Collected other)
            {
                foreach (var (key, occ) in other.Occurrences)
                {
                    if (Occurrences.TryGetValue(key, out var mine)) { mine.Refs.UnionWith(occ.Refs); mine.Sql.UnionWith(occ.Sql); }
                    else Occurrences[key] = occ;
                }
                foreach (var (b, d) in other.Overriders)
                {
                    if (!Overriders.TryGetValue(b, out var set)) Overriders[b] = set = new HashSet<string>(StringComparer.Ordinal);
                    set.UnionWith(d);
                }
                Includes.UnionWith(other.Includes);
                foreach (var (f, langs) in other.CompiledAs)
                {
                    if (!CompiledAs.TryGetValue(f, out var set)) CompiledAs[f] = set = new SortedSet<string>(StringComparer.Ordinal);
                    set.UnionWith(langs);
                }
                foreach (var (a, b) in other.Aliases) Aliases[a] = b;
                Seen.UnionWith(other.Seen);
                foreach (var (f, e) in other.Errors)
                    Errors[f] = Errors.TryGetValue(f, out var had) ? (Math.Max(had.Errors, e.Errors), had.First ?? e.First) : e;
                Failed.AddRange(other.Failed);
                Assumed.AddRange(other.Assumed);
            }
        }

        // ------------------------------------------------------------------ estrazione

        public CodeExtractionResult Extract(CodeExtractionRequest request, CancellationToken ct = default)
        {
            var missing = _store.Missing();
            if (missing != null)
                throw new InvalidOperationException(UiText.Say($"Il compilatore C/C++ non è utilizzabile: {missing}.", $"The C/C++ compiler cannot be used: {missing}."));

            var result = new CodeExtractionResult();
            var comparer = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
            var perimeter = new Dictionary<string, CodeSourceFile>(comparer);
            foreach (var f in request.AllFiles) perimeter[Path.GetFullPath(f.AbsolutePath)] = f;

            var units = request.AllFiles.Where(f => IsSource(f.AbsolutePath)).OrderBy(f => f.LogicalPath, StringComparer.Ordinal).ToList();
            var includeDirs = request.AllFiles.Where(f => !IsSource(f.AbsolutePath)).Select(f => Path.GetDirectoryName(Path.GetFullPath(f.AbsolutePath)))
                .Distinct(comparer).OrderBy(d => d, StringComparer.Ordinal).ToList();
            var anyCpp = units.Any(u => !IsC(u.AbsolutePath));

            // D3: le opzioni di ogni sorgente dal file di progetto; chi non c'è si analizza con le predefinite, e si dice (D4)
            var commands = ClangCompileCommands.Find(request.ProjectPath, units.Select(u => u.AbsolutePath));
            // …poi dai progetti di Visual C++, che in più dicono di quale progetto è ogni file
            var vcx = ClangVcxProjects.Find(perimeter.Keys);
            string[] OptionsOf(string path) => commands.For(path) ?? vcx.For(path);
            if (vcx.Any)
                foreach (var f in request.AllFiles)
                    result.Projects[f.LogicalPath] = vcx.Of(f.AbsolutePath) is { } owner ? LogicalOf(f, owner.File) : CodeProjectFiles.None;

            var all = new Collected();
            var done = 0;
            ParseAll(units, u => IsC(u.AbsolutePath), OptionsOf, true, perimeter, includeDirs, all, () => request.Report("clang", Interlocked.Increment(ref done), units.Count), ct);

            // le intestazioni che nessuna unità include: analizzate da sole, come C solo se nell'ambito non c'è C++
            var orphans = request.AllFiles.Where(f => !IsSource(f.AbsolutePath) && !all.Seen.Contains(f.LogicalPath)).OrderBy(f => f.LogicalPath, StringComparer.Ordinal).ToList();
            ParseAll(orphans, _ => !anyCpp && units.Count > 0, vcx.For, false, perimeter, includeDirs, all, null, ct);

            Assemble(request, all, result);
            Warn(all, result.Warnings);
            WarnOptions(request, units, commands, vcx, all, result.Warnings, anyCpp, ct);
            return result;
        }

        private static bool IsC(string path) => CSources.Contains(Path.GetExtension(path));
        private static bool IsSource(string path) => CSources.Contains(Path.GetExtension(path)) || CppSources.Contains(Path.GetExtension(path));

        /// <summary>
        /// Le unità in parallelo, ognuna col suo indice di Clang, su thread con una pila grande: la visita è ricorsiva e un
        /// albero profondo (una lunga catena di else-if, un inizializzatore enorme) non deve far cadere il processo.
        /// </summary>
        /// <summary>Il percorso logico di un file di progetto, a partire da quello di un suo sorgente (vale anche per le radici esterne <c>@alias</c>).</summary>
        private static string LogicalOf(CodeSourceFile source, string projectFile)
        {
            var parts = source.LogicalPath.Split('/').ToList();
            parts.RemoveAt(parts.Count - 1);
            var relative = Path.GetRelativePath(Path.GetDirectoryName(Path.GetFullPath(source.AbsolutePath)), projectFile).Replace('\\', '/');
            foreach (var piece in relative.Split('/'))
            {
                if (piece == ".") continue;
                if (piece == ".." && parts.Count > 0 && parts[^1] != ".." && !(parts.Count == 1 && parts[0].StartsWith("@", StringComparison.Ordinal))) parts.RemoveAt(parts.Count - 1);
                else parts.Add(piece);
            }
            return string.Join("/", parts);
        }

        private void ParseAll(List<CodeSourceFile> files, Func<CodeSourceFile, bool> asC, Func<string, string[]> options, bool areUnits, Dictionary<string, CodeSourceFile> perimeter,
            List<string> includeDirs, Collected all, Action progress, CancellationToken ct)
        {
            if (files.Count == 0) return;
            var next = -1;
            Exception failure = null;
            var workers = Enumerable.Range(0, Math.Clamp(Environment.ProcessorCount / 2, 1, Math.Min(4, files.Count))).Select(_ => new Thread(() =>
            {
                try
                {
                    using var index = CXIndex.Create(false, false);
                    while (failure == null && !ct.IsCancellationRequested)
                    {
                        var i = Interlocked.Increment(ref next);
                        if (i >= files.Count) break;
                        var local = new UnitWalker(this, perimeter, files[i], asC(files[i])).Parse(index, options(files[i].AbsolutePath), areUnits, includeDirs, _store.ResourceDir);
                        lock (all) all.Merge(local);
                        progress?.Invoke();
                    }
                }
                catch (Exception ex) { Interlocked.CompareExchange(ref failure, ex, null); }
            }, 256 * 1024 * 1024) { IsBackground = true, Name = "mde-clang" }).ToList();
            foreach (var w in workers) w.Start();
            foreach (var w in workers) w.Join();
            if (failure != null) throw new InvalidOperationException(UiText.Say($"Analisi C/C++ interrotta: {failure.Message}", $"C/C++ analysis interrupted: {failure.Message}"), failure);
            ct.ThrowIfCancellationRequested();
        }

        // ------------------------------------------------------------------ una unità di traduzione

        private sealed class UnitWalker
        {
            private readonly ClangCppExtractor _x;
            private readonly Dictionary<string, CodeSourceFile> _perimeter;
            private readonly CodeSourceFile _unit;
            private readonly bool _asC;
            private readonly Collected _out = new();
            private readonly Dictionary<IntPtr, string> _files = new();
            private readonly Dictionary<string, Target> _targets = new(StringComparer.Ordinal);
            private CXTranslationUnit _tu;
            /// <summary>La funzione chiamata dalla chiamata in cui si è: il suo nome scritto lì non è un «passata come valore».</summary>
            private string _pendingCallee;

            public UnitWalker(ClangCppExtractor x, Dictionary<string, CodeSourceFile> perimeter, CodeSourceFile unit, bool asC)
            {
                _x = x; _perimeter = perimeter; _unit = unit; _asC = asC;
            }

            /// <param name="project">Le opzioni del sorgente dal file di progetto; null = nessuna voce lo nomina.</param>
            /// <param name="isUnit">Un sorgente (non un'intestazione analizzata da sola): senza voce va fra gli «analizzati con le predefinite».</param>
            public Collected Parse(CXIndex index, string[] project, bool isUnit, List<string> includeDirs, string resourceDir)
            {
                var args = new List<string> { _asC ? "-xc" : "-xc++" };
                if (project != null)
                {
                    // lo standard solo se il progetto non lo dice; le sue cartelle di inclusione bastano, nell'ordine in cui le ha scritte
                    if (!project.Any(a => a.StartsWith("-std=", StringComparison.Ordinal))) args.Add(_asC ? "-std=c17" : "-std=c++17");
                    args.AddRange(project);
                }
                else
                {
                    if (isUnit) _out.Assumed.Add(_unit.LogicalPath);
                    args.Add(_asC ? "-std=c17" : "-std=c++17");
                    args.AddRange(includeDirs.Select(d => "-I" + d));
                }
                args.AddRange(new[] { "-resource-dir", resourceDir, "-fparse-all-comments", "-ferror-limit=0", "-Wno-everything" });
                var flags = CXTranslationUnit_Flags.CXTranslationUnit_DetailedPreprocessingRecord | CXTranslationUnit_Flags.CXTranslationUnit_KeepGoing;
                var error = CXTranslationUnit.TryParse(index, Path.GetFullPath(_unit.AbsolutePath), args.ToArray(), ReadOnlySpan<CXUnsavedFile>.Empty, flags, out _tu);
                _out.Seen.Add(_unit.LogicalPath);
                if (error != CXErrorCode.CXError_Success || _tu.Handle == IntPtr.Zero)
                {
                    _out.Failed.Add($"{_unit.LogicalPath} ({error})");
                    return _out;
                }
                try
                {
                    Diagnostics();
                    foreach (var child in Children(_tu.Cursor))
                    {
                        if (child.Kind == CXCursorKind.CXCursor_InclusionDirective) { Inclusion(child); continue; }
                        if (child.IsPreprocessing) continue;
                        if (FileOf(child) == null) continue;   // libreria, SDK: fuori dall'ambito
                        Declaration(child, parent: null);
                    }
                }
                finally { _tu.Dispose(); }
                return _out;
            }

            private void Diagnostics()
            {
                for (uint i = 0; i < _tu.NumDiagnostics; i++)
                {
                    using var d = _tu.GetDiagnostic(i);
                    if (d.Severity < CXDiagnosticSeverity.CXDiagnostic_Error) continue;
                    d.Location.GetExpansionLocation(out var file, out var line, out _, out _);
                    var where = Logical(file) ?? _unit.LogicalPath;
                    var text = $"{where}:{line}: {d.Spelling.CString}";
                    _out.Errors[where] = _out.Errors.TryGetValue(where, out var had) ? (had.Errors + 1, had.First) : (1, text);
                }
            }

            private void Inclusion(CXCursor directive)
            {
                directive.Location.GetExpansionLocation(out var fromFile, out var line, out _, out _);
                var from = Logical(fromFile);
                if (from == null) return;
                var included = directive.IncludedFile;
                var found = included.Handle != IntPtr.Zero;
                var to = found ? Logical(included) : null;
                if (to != null) _out.Seen.Add(to);
                _out.Includes.Add(new Include(from, (int)line, directive.Spelling.CString, to, found));
            }

            // ---- dove sta un cursore

            private string Logical(CXFile file)
            {
                if (file.Handle == IntPtr.Zero) return null;
                if (_files.TryGetValue(file.Handle, out var known)) return known;
                var name = file.Name.CString;
                var logical = !string.IsNullOrEmpty(name) && _perimeter.TryGetValue(Path.GetFullPath(name), out var f) ? f.LogicalPath : null;
                if (logical != null)
                {
                    _out.Seen.Add(logical);
                    if (!_out.CompiledAs.TryGetValue(logical, out var set)) _out.CompiledAs[logical] = set = new SortedSet<string>(StringComparer.Ordinal);
                    set.Add(_asC ? "C" : "C++");
                }
                return _files[file.Handle] = logical;
            }

            private string FileOf(CXCursor c)
            {
                c.Location.GetExpansionLocation(out var file, out _, out _, out _);
                return Logical(file);
            }

            private static int LineOf(CXCursor c)
            {
                c.Location.GetExpansionLocation(out _, out var line, out _, out _);
                return (int)line;
            }

            private static unsafe List<CXCursor> Children(CXCursor c)
            {
                var list = new List<CXCursor>();
                c.VisitChildren((child, parent, data) => { list.Add(child); return CXChildVisitResult.CXChildVisit_Continue; }, default);
                return list;
            }

            // Un cursore «assente» di FirstOrDefault NON è il cursore nullo di Clang (IsNull direbbe false): si chiede così
            private static CXCursor FirstOrNull(IEnumerable<CXCursor> cursors, Func<CXCursor, bool> where = null)
            {
                foreach (var c in cursors) if (where == null || where(c)) return c;
                return CXCursor.Null;
            }

            private static CXCursor LastOrNull(IEnumerable<CXCursor> cursors, Func<CXCursor, bool> where)
            {
                var found = CXCursor.Null;
                foreach (var c in cursors) if (where(c)) found = c;
                return found;
            }

            // ---- dichiarazioni

            private static bool IsRecord(CXCursorKind k) => k is CXCursorKind.CXCursor_ClassDecl or CXCursorKind.CXCursor_StructDecl or CXCursorKind.CXCursor_UnionDecl
                or CXCursorKind.CXCursor_ClassTemplate or CXCursorKind.CXCursor_ClassTemplatePartialSpecialization;

            private static bool IsFunctionLike(CXCursorKind k) => k is CXCursorKind.CXCursor_FunctionDecl or CXCursorKind.CXCursor_CXXMethod or CXCursorKind.CXCursor_Constructor
                or CXCursorKind.CXCursor_Destructor or CXCursorKind.CXCursor_ConversionFunction or CXCursorKind.CXCursor_FunctionTemplate;

            private static bool IsTypeLike(CXCursorKind k) => IsRecord(k) || k is CXCursorKind.CXCursor_EnumDecl or CXCursorKind.CXCursor_TypedefDecl
                or CXCursorKind.CXCursor_TypeAliasDecl or CXCursorKind.CXCursor_TypeAliasTemplateDecl;

            private static string RecordKind(CXCursor c)
            {
                var k = c.Kind is CXCursorKind.CXCursor_ClassTemplate or CXCursorKind.CXCursor_ClassTemplatePartialSpecialization ? c.TemplateCursorKind : c.Kind;
                return k == CXCursorKind.CXCursor_ClassDecl ? "class" : "struct";   // una union è una struct i cui campi si sovrappongono
            }

            private static string FunctionKind(CXCursor c)
            {
                var k = c.Kind == CXCursorKind.CXCursor_FunctionTemplate ? c.TemplateCursorKind : c.Kind;
                return k switch
                {
                    CXCursorKind.CXCursor_Constructor => "constructor",
                    CXCursorKind.CXCursor_CXXMethod or CXCursorKind.CXCursor_Destructor or CXCursorKind.CXCursor_ConversionFunction => "method",
                    _ => "function",
                };
            }

            private void Declaration(CXCursor c, Occurrence parent)
            {
                switch (c.Kind)
                {
                    case CXCursorKind.CXCursor_Namespace:
                    case CXCursorKind.CXCursor_LinkageSpec:
                    case CXCursorKind.CXCursor_UnexposedDecl:
                        foreach (var child in Children(c)) Declaration(child, parent);
                        return;
                    case CXCursorKind.CXCursor_EnumDecl:
                        Enum(c, parent);
                        return;
                    case CXCursorKind.CXCursor_TypedefDecl:
                    case CXCursorKind.CXCursor_TypeAliasDecl:
                    case CXCursorKind.CXCursor_TypeAliasTemplateDecl:
                        Alias(c, parent);
                        return;
                    case CXCursorKind.CXCursor_VarDecl:
                    case CXCursorKind.CXCursor_FieldDecl:
                        Variable(c, parent);
                        return;
                }
                if (IsRecord(c.Kind)) Record(c, parent);
                else if (IsFunctionLike(c.Kind)) Function(c);
            }

            private void Record(CXCursor c, Occurrence parent)
            {
                if (!c.IsDefinition) return;   // solo annunciata: se nessuno la definisce nell'ambito resta esterna
                var children = Children(c);
                if (c.IsAnonymous)
                {
                    // struct/union senza nome dentro un'altra: i suoi campi sono campi di chi la contiene
                    foreach (var child in children) Declaration(child, parent);
                    return;
                }
                var occ = Open(c, RecordKind(c), definition: true);
                if (occ == null) return;
                occ.Signature = $"{(c.Kind == CXCursorKind.CXCursor_UnionDecl ? "union" : occ.Kind)} {occ.Qualified}";
                foreach (var child in children)
                {
                    if (child.Kind == CXCursorKind.CXCursor_CXXBaseSpecifier)
                    {
                        var b = TargetOf(child.Type.Declaration);
                        if (b != null && !b.Local) occ.Refs.Add(new Ref(b.Usr, b.Name, b.Qualified, b.Chain, "inherits", "extracted", LineOf(child), false));
                        References(child, occ);   // gli argomenti di una base generica: Base<Foo> usa Foo
                    }
                    else Declaration(child, occ);
                }
            }

            private void Enum(CXCursor c, Occurrence parent)
            {
                if (!c.IsDefinition) return;
                // enum senza nome (frequente in C): le sue costanti sono di chi lo contiene
                var owner = c.IsAnonymous ? parent : Open(c, "enum", definition: true);
                if (!c.IsAnonymous && owner == null) return;
                if (!c.IsAnonymous) owner.Signature = $"enum {owner.Qualified}";
                foreach (var child in Children(c))
                {
                    if (child.Kind != CXCursorKind.CXCursor_EnumConstantDecl) continue;
                    var k = Open(child, "field", definition: true, parent: owner);
                    if (k == null) continue;
                    k.Signature = k.Qualified; k.IsStatic = true;
                    References(child, k);
                }
            }

            private void Alias(CXCursor c, Occurrence parent)
            {
                var underlying = c.Kind == CXCursorKind.CXCursor_TypeAliasTemplateDecl ? default : c.TypedefDeclUnderlyingType;
                if (c.Kind != CXCursorKind.CXCursor_TypeAliasTemplateDecl)
                {
                    // typedef struct {…} Foo; e typedef struct Foo Foo; il nome è già quello della struct: un nodo solo
                    var tag = underlying.CanonicalType.Declaration;
                    if (!tag.IsNull && (IsRecord(tag.Kind) || tag.Kind == CXCursorKind.CXCursor_EnumDecl) && tag.Spelling.CString == c.Spelling.CString)
                    {
                        var usr = c.Usr.CString; var tagUsr = Normalize(tag).Usr.CString;
                        if (!string.IsNullOrEmpty(usr) && !string.IsNullOrEmpty(tagUsr)) _out.Aliases[usr] = tagUsr;
                        return;
                    }
                }
                var occ = Open(c, "type", definition: true, parent: parent);
                if (occ == null) return;
                occ.Signature = c.Kind == CXCursorKind.CXCursor_TypeAliasTemplateDecl ? $"using {occ.Qualified}"
                    : c.Kind == CXCursorKind.CXCursor_TypedefDecl ? $"typedef {underlying.Spelling.CString} {occ.Qualified}"
                    : $"using {occ.Qualified} = {underlying.Spelling.CString}";
                References(c, occ);
            }

            private void Variable(CXCursor c, Occurrence parent)
            {
                var occ = Open(c, "field", definition: c.Kind == CXCursorKind.CXCursor_FieldDecl || c.IsDefinition, parent: parent);
                if (occ == null) return;
                occ.ReturnType = c.Type.Spelling.CString;
                occ.Signature = $"{occ.ReturnType} {occ.Qualified}";
                occ.IsStatic = c.Kind == CXCursorKind.CXCursor_VarDecl;   // una variabile globale o un membro static: una sola per programma
                References(c, occ);
            }

            private void Function(CXCursor c)
            {
                var occ = Open(c, FunctionKind(c), definition: c.IsDefinition);
                if (occ == null) return;
                var plain = occ.Kind != "constructor" && c.Kind != CXCursorKind.CXCursor_Destructor && (c.Kind != CXCursorKind.CXCursor_FunctionTemplate || c.TemplateCursorKind != CXCursorKind.CXCursor_Destructor);
                var result = c.ResultType;
                if (plain)
                {
                    occ.ReturnType = result.Spelling.CString;
                    occ.ReturnTypeName = GraphTypeName(result);
                }
                var constSuffix = c.CXXMethod_IsConst ? " const" : string.Empty;
                occ.Signature = $"{(plain ? occ.ReturnType + " " : string.Empty)}{occ.Qualified}{constSuffix}";
                occ.IsStatic = c.CXXMethod_IsStatic || (occ.Kind == "function" && c.StorageClass == CX_StorageClass.CX_SC_Static);

                var position = 0;
                foreach (var p in Children(c).Where(p => p.Kind == CXCursorKind.CXCursor_ParmDecl))
                {
                    var type = p.Type;
                    var name = p.Spelling.CString;
                    occ.Params.Add(new Param
                    {
                        Name = string.IsNullOrEmpty(name) ? "arg" + position : name, Type = type.Spelling.CString,
                        Direction = Direction(type), Nullable = type.CanonicalType.kind == CXTypeKind.CXType_Pointer, Default = DefaultOf(p),
                    });
                    position++;
                }

                // i metodi che questo ridefinisce: chi chiama quelli per puntatore alla base può eseguire questo
                var overridden = c.OverriddenCursors;
                try
                {
                    foreach (var o in overridden)
                    {
                        var b = TargetOf(o);
                        if (b == null) continue;
                        if (!_out.Overriders.TryGetValue(b.Usr, out var set)) _out.Overriders[b.Usr] = set = new HashSet<string>(StringComparer.Ordinal);
                        set.Add(occ.Usr);
                    }
                }
                finally { if (overridden.Length > 0) CXCursor.DisposeOverriddenCursors(overridden); }

                if (occ.Kind == "method" && c.IsDefinition)
                {
                    var body = LastOrNull(Children(c), x => x.Kind == CXCursorKind.CXCursor_CompoundStmt);
                    if (!body.IsNull) occ.Trivial = TrivialShape(body, out occ.TrivialOf);
                }
                References(c, occ);
            }

            /// <summary>Senza parentesi e conversioni implicite: l'espressione che conta.</summary>
            private static CXCursor Bare(CXCursor e)
            {
                while (!e.IsNull && e.Kind is CXCursorKind.CXCursor_UnexposedExpr or CXCursorKind.CXCursor_ParenExpr)
                {
                    var inner = Children(e);
                    if (inner.Count != 1) break;
                    e = inner[0];
                }
                return e;
            }

            /// <summary>Un campo dell'oggetto stesso (<c>x_</c>, <c>this-&gt;x_</c>) o un membro static: il suo nome; null per tutto il resto.</summary>
            private static string OwnField(CXCursor e)
            {
                if (e.IsNull) return null;
                var r = e.Referenced;
                if (e.Kind == CXCursorKind.CXCursor_MemberRefExpr && !r.IsNull && r.Kind == CXCursorKind.CXCursor_FieldDecl)
                {
                    var on = FirstOrNull(Children(e).Select(Bare), x => !x.IsNull && x.Kind != CXCursorKind.CXCursor_TypeRef);
                    return on.IsNull || on.Kind == CXCursorKind.CXCursor_CXXThisExpr ? r.Spelling.CString : null;
                }
                if (e.Kind == CXCursorKind.CXCursor_DeclRefExpr && !r.IsNull && r.Kind == CXCursorKind.CXCursor_VarDecl && IsRecord(r.SemanticParent.Kind)) return r.Spelling.CString;
                return null;
            }

            /// <summary>
            /// La forma di un metodo banale, come per Java (D41): <c>empty</c>, <c>getter</c> (torna un proprio campo),
            /// <c>setter</c> (assegna un parametro a un proprio campo), <c>constant</c> (torna un valore scritto o una
            /// costante). Un delegante (<c>return other.f();</c>) non lo è: il suo significato dipende da chi riceve la chiamata.
            /// </summary>
            private string TrivialShape(CXCursor body, out string of)
            {
                of = null;
                var statements = Children(body);
                if (statements.Count == 0) return "empty";
                if (statements.Count != 1) return null;
                var st = statements[0];
                if (st.Kind == CXCursorKind.CXCursor_ReturnStmt)
                {
                    var e = Bare(FirstOrNull(Children(st)));
                    if (e.IsNull) return null;
                    if (OwnField(e) is { } field) { of = field; return "getter"; }
                    var isLiteral = e.Kind is CXCursorKind.CXCursor_IntegerLiteral or CXCursorKind.CXCursor_FloatingLiteral or CXCursorKind.CXCursor_StringLiteral
                        or CXCursorKind.CXCursor_CharacterLiteral or CXCursorKind.CXCursor_CXXBoolLiteralExpr or CXCursorKind.CXCursor_CXXNullPtrLiteralExpr;
                    var isConstant = e.Kind == CXCursorKind.CXCursor_DeclRefExpr && !e.Referenced.IsNull && e.Referenced.Kind == CXCursorKind.CXCursor_EnumConstantDecl;
                    if (isLiteral || isConstant) { of = Text(e.Extent); return string.IsNullOrEmpty(of) ? null : "constant"; }
                    return null;
                }
                if (st.Kind == CXCursorKind.CXCursor_BinaryOperator && st.BinaryOperatorKind == CXBinaryOperatorKind.CXBinaryOperator_Assign)
                {
                    var sides = Children(st);
                    if (sides.Count != 2) return null;
                    var right = Bare(sides[1]);
                    if (right.Kind != CXCursorKind.CXCursor_DeclRefExpr || right.Referenced.IsNull || right.Referenced.Kind != CXCursorKind.CXCursor_ParmDecl) return null;
                    if (OwnField(Bare(sides[0])) is { } field) { of = field; return "setter"; }
                }
                return null;
            }

            /// <summary>Il testo scritto in un tratto di sorgente, un token dopo l'altro.</summary>
            private string Text(CXSourceRange range)
            {
                var tokens = _tu.Tokenize(range);
                try
                {
                    var sb = new StringBuilder(); string previous = null;
                    foreach (var token in tokens)
                    {
                        var text = token.GetSpelling(_tu).CString;
                        if (text.Length == 0) continue;
                        if (previous != null && IsWord(previous[^1]) && IsWord(text[0])) sb.Append(' ');
                        sb.Append(text); previous = text;
                    }
                    return sb.ToString();
                }
                finally { if (tokens.Length > 0) _tu.DisposeTokens(tokens); }
            }

            /// <summary>I segnaposto di printf (<c>%s</c>, <c>%d</c>, <c>%lu</c>…): lì il testo arriva a tempo di esecuzione.</summary>
            private static readonly System.Text.RegularExpressions.Regex PrintfHole = new(@"%[-+ #0]*(\d+|\*)?(\.(\d+|\*))?(hh|h|ll|l|z|j|t|L)?[sdiuxXfgeEcp]", System.Text.RegularExpressions.RegexOptions.Compiled);

            /// <summary>Il valore di una stringa scritta: i pezzi accostati (<c>"a" "b"</c>) uniti, le sequenze con la barra tradotte, le stringhe grezze <c>R"(…)"</c> così come sono.</summary>
            private string LiteralValue(CXCursor literal)
            {
                var tokens = _tu.Tokenize(literal.Extent);
                try
                {
                    var sb = new StringBuilder();
                    foreach (var token in tokens)
                    {
                        if (token.Kind != CXTokenKind.CXToken_Literal) continue;
                        var t = token.GetSpelling(_tu).CString;
                        var quote = t.IndexOf('"');
                        if (quote < 0 || t.Length < quote + 2) continue;
                        if (quote > 0 && t[quote - 1] == 'R')
                        {
                            var open = t.IndexOf('(', quote); var close = t.LastIndexOf(')');
                            if (open > 0 && close > open) sb.Append(t, open + 1, close - open - 1);
                            continue;
                        }
                        for (var i = quote + 1; i < t.Length - 1; i++)
                        {
                            if (t[i] != '\\' || i + 1 >= t.Length - 1) { sb.Append(t[i]); continue; }
                            var e = t[++i];
                            switch (e)
                            {
                                case 'n': sb.Append('\n'); break;
                                case 't': sb.Append('\t'); break;
                                case 'r': sb.Append('\r'); break;
                                case '0': sb.Append(' '); break;
                                case 'x':
                                    while (i + 1 < t.Length - 1 && Uri.IsHexDigit(t[i + 1])) i++;
                                    sb.Append(' ');
                                    break;
                                default: sb.Append(e); break;   // \\ \" \' e ciò che non cambia il senso di una frase SQL
                            }
                        }
                    }
                    return sb.Length == 0 ? null : sb.ToString();
                }
                finally { if (tokens.Length > 0) _tu.DisposeTokens(tokens); }
            }

            /// <summary>SQL scritto in una stringa (come per C#): le tabelle lette e scritte e le procedure chiamate, della dichiarazione che la contiene.</summary>
            private void SqlIn(CXCursor literal, Occurrence owner)
            {
                var text = LiteralValue(literal);
                if (text == null || text.Length < 12 || text.Length > EmbeddedSql.MaxLength || text.IndexOf(' ') < 0) return;
                text = PrintfHole.Replace(text, EmbeddedSql.Hole.ToString());
                var line = LineOf(literal);
                foreach (var o in EmbeddedSql.Analyze(text)) owner.Sql.Add((o.Dynamic ? "?" : o.Name, o.Access, o.Dynamic, line));
            }

            /// <summary>Per valore, <c>const&amp;</c>, <c>const*</c> e <c>&amp;&amp;</c> il chiamante non rivede il valore: <c>in</c>; puntatore o riferimento non const: <c>ref</c>, il valore può tornare cambiato (se sia solo <c>out</c> il compilatore non lo sa).</summary>
            private static string Direction(CXType type)
            {
                var t = type.CanonicalType;
                if (t.kind is CXTypeKind.CXType_Pointer or CXTypeKind.CXType_LValueReference)
                {
                    var pointee = t.PointeeType;
                    // un puntatore a funzione (callback) si passa per essere chiamato, non per riavere un valore
                    if (pointee.kind is CXTypeKind.CXType_FunctionProto or CXTypeKind.CXType_FunctionNoProto) return "in";
                    return pointee.IsConstQualified ? "in" : "ref";
                }
                return "in";
            }

            private string DefaultOf(CXCursor parameter)
            {
                var tokens = _tu.Tokenize(parameter.Extent);
                try
                {
                    var sb = new StringBuilder();
                    var after = false; string previous = null;
                    foreach (var token in tokens)
                    {
                        var text = token.GetSpelling(_tu).CString;
                        if (!after) { after = text == "="; continue; }
                        if (previous != null && IsWord(previous[^1]) && IsWord(text[0])) sb.Append(' ');
                        sb.Append(text); previous = text;
                    }
                    return sb.Length == 0 ? null : sb.ToString();
                }
                finally { if (tokens.Length > 0) _tu.DisposeTokens(tokens); }
            }

            private static bool IsWord(char ch) => char.IsLetterOrDigit(ch) || ch == '_';

            /// <summary>Il nome qualificato del tipo restituito com'è nel grafo; null per i tipi del linguaggio e ciò che non è una classe o un enum.</summary>
            private string GraphTypeName(CXType type)
            {
                var t = type.CanonicalType;
                while (t.kind is CXTypeKind.CXType_Pointer or CXTypeKind.CXType_LValueReference or CXTypeKind.CXType_RValueReference) t = t.PointeeType.CanonicalType;
                var decl = t.Declaration;
                if (decl.IsNull || !(IsRecord(decl.Kind) || decl.Kind == CXCursorKind.CXCursor_EnumDecl)) return null;
                var target = TargetOf(decl);
                return target == null || target.Local ? null : target.Qualified;
            }

            /// <summary>Apre (o ritrova) la dichiarazione di <paramref name="c"/> nel suo file; null se non ha una chiave o sta fuori dall'ambito.</summary>
            private Occurrence Open(CXCursor c, string kind, bool definition, Occurrence parent = null)
            {
                var file = FileOf(c);
                var usr = c.Usr.CString;
                if (file == null || string.IsNullOrEmpty(usr)) return null;
                c.Extent.Start.GetExpansionLocation(out _, out var start, out var column, out _);
                c.Extent.End.GetExpansionLocation(out _, out var end, out _, out _);
                var chain = ChainOf(c, usr, definition ? file : null);
                var key = (file, usr, (int)start, definition, chain);
                if (_out.Occurrences.TryGetValue(key, out var known)) return known;

                var name = c.Spelling.CString;
                var owner = Enclosing(c);
                var qualifiedOwner = owner?.Qualified;
                var display = IsFunctionLike(c.Kind) ? c.DisplayName.CString : name;
                var occ = new Occurrence
                {
                    Usr = usr, Chain = chain, Kind = kind, Name = name, File = file, Column = (int)column, LineStart = (int)start, LineEnd = Math.Max((int)end, (int)start), IsDefinition = definition,
                    Qualified = string.IsNullOrEmpty(qualifiedOwner) ? display : qualifiedOwner + "::" + display,
                    Visibility = VisibilityOf(c), Comment = NullIfEmpty(c.RawCommentText.CString),
                    ParentUsr = parent?.Usr ?? (owner != null && !owner.IsNamespace ? owner.Usr : null),
                    ParentName = parent?.Name ?? owner?.Name, ParentQualified = parent?.Qualified ?? owner?.Qualified,
                };
                _out.Occurrences[key] = occ;
                return occ;
            }

            private static string NullIfEmpty(string s) => string.IsNullOrWhiteSpace(s) ? null : s;

            private static string VisibilityOf(CXCursor c) => c.CXXAccessSpecifier switch
            {
                CX_CXXAccessSpecifier.CX_CXXPrivate => "private",
                CX_CXXAccessSpecifier.CX_CXXProtected => "protected",
                CX_CXXAccessSpecifier.CX_CXXPublic => "public",
                // fuori da una classe: static e namespace anonimo valgono solo nel loro file
                _ => c.Linkage == CXLinkageKind.CXLinkage_Internal ? "internal" : "public",
            };

            private sealed record Scope(string Usr, string Name, string Qualified, bool IsNamespace);

            /// <summary>Ciò che contiene la dichiarazione per il linguaggio (la classe di un metodo definito fuori, il namespace): dà il nome qualificato.</summary>
            private Scope Enclosing(CXCursor c)
            {
                var parts = new List<string>();
                Scope nearest = null;
                for (var p = c.SemanticParent; !p.IsNull && p.Kind != CXCursorKind.CXCursor_TranslationUnit; p = p.SemanticParent)
                {
                    if (p.Kind == CXCursorKind.CXCursor_LinkageSpec || p.IsAnonymous || p.IsInlineNamespace) continue;
                    var name = p.Spelling.CString;
                    if (string.IsNullOrEmpty(name)) continue;
                    parts.Add(name);
                    if (nearest == null) nearest = new Scope(Normalize(p).Usr.CString, name, null, p.Kind == CXCursorKind.CXCursor_Namespace);
                }
                if (nearest == null) return null;
                parts.Reverse();
                return nearest with { Qualified = string.Join("::", parts) };
            }

            // ---- riferimenti

            /// <summary>L'istanza di un template conta come il template: <c>twice&lt;int&gt;</c> è <c>twice</c>, <c>vector&lt;int&gt;::size</c> è <c>vector::size</c>.</summary>
            private static CXCursor Normalize(CXCursor c)
            {
                var template = c.SpecializedCursorTemplate;
                return template.IsNull ? c : template;
            }

            private Target TargetOf(CXCursor referenced)
            {
                if (referenced.IsNull) return null;
                var c = Normalize(referenced);
                var usr = c.Usr.CString;
                if (string.IsNullOrEmpty(usr)) return null;
                if (_targets.TryGetValue(usr, out var known)) return known;
                var local = false;
                for (var p = c.SemanticParent; !p.IsNull && p.Kind != CXCursorKind.CXCursor_TranslationUnit; p = p.SemanticParent)
                    if (IsFunctionLike(p.Kind)) { local = true; break; }
                var owner = Enclosing(c);
                var name = c.Spelling.CString;
                // typedef struct {…} Foo: chi usa Foo usa la struct, e conta dove è definita lei
                var chained = c;
                if (c.Kind == CXCursorKind.CXCursor_TypedefDecl)
                {
                    var tag = c.TypedefDeclUnderlyingType.CanonicalType.Declaration;
                    if (!tag.IsNull && (IsRecord(tag.Kind) || tag.Kind == CXCursorKind.CXCursor_EnumDecl) && tag.Spelling.CString == name) chained = Normalize(tag);
                }
                return _targets[usr] = new Target { Usr = usr, Name = name, Qualified = string.IsNullOrEmpty(owner?.Qualified) ? name : owner.Qualified + "::" + name, Local = local, Chain = ChainOf(chained, null, null) };
            }

            /// <summary>Vedi <see cref="Occurrence.Chain"/>: <paramref name="c"/> e ciò che lo contiene, ognuno col file dove questa unità lo vede definito (vuoto = qui non è definito).</summary>
            private string ChainOf(CXCursor c, string ownUsr, string ownDefinitionFile)
            {
                var sb = new StringBuilder();
                var self = true;
                for (var p = c; !p.IsNull && p.Kind != CXCursorKind.CXCursor_TranslationUnit; p = p.SemanticParent)
                {
                    if (!self && (p.Kind is CXCursorKind.CXCursor_Namespace or CXCursorKind.CXCursor_LinkageSpec || p.IsAnonymous)) continue;
                    var n = Normalize(p);
                    var usr = self && ownUsr != null ? ownUsr : n.Usr.CString;
                    string file = null;
                    if (self && ownDefinitionFile != null) file = ownDefinitionFile;
                    else { var d = n.Definition; if (!d.IsNull) file = FileOf(d); }
                    self = false;
                    if (string.IsNullOrEmpty(usr)) continue;
                    sb.Append(usr).Append('\t').Append(file).Append('\n');
                }
                return sb.ToString();
            }

            /// <summary>Tutto ciò che la dichiarazione nomina: tipi (references), chiamate (calls), costruzioni (instantiates), funzioni passate come valore.</summary>
            private void References(CXCursor node, Occurrence owner)
            {
                foreach (var child in Children(node))
                {
                    switch (child.Kind)
                    {
                        case CXCursorKind.CXCursor_TypeRef:
                        case CXCursorKind.CXCursor_TemplateRef:
                            {
                                var r = child.Referenced;
                                if (!r.IsNull && IsTypeLike(r.Kind)) Add(owner, TargetOf(r), "references", "extracted", LineOf(child));
                                break;
                            }
                        case CXCursorKind.CXCursor_StringLiteral:
                            SqlIn(child, owner);
                            break;
                        case CXCursorKind.CXCursor_CallExpr:
                            {
                                var saved = _pendingCallee;
                                _pendingCallee = Call(child, owner);
                                References(child, owner);
                                _pendingCallee = saved;
                                continue;
                            }
                        case CXCursorKind.CXCursor_DeclRefExpr:
                        case CXCursorKind.CXCursor_MemberRefExpr:
                            {
                                var r = child.Referenced;
                                if (r.IsNull || !IsFunctionLike(r.Kind)) break;
                                var t = TargetOf(r);
                                if (t == null) break;
                                if (_pendingCallee == t.Usr) { _pendingCallee = null; break; }   // è la funzione chiamata qui, già registrata
                                // passata come valore (callback, puntatore a funzione): chi la riceve può eseguirla
                                if (!r.IsImplicit) Add(owner, t, "calls", "inferred", LineOf(child));
                                break;
                            }
                    }
                    References(child, owner);
                }
            }

            /// <summary>Registra la chiamata e torna la chiave della funzione chiamata (null se non è una funzione risolta).</summary>
            private string Call(CXCursor call, Occurrence owner)
            {
                var line = LineOf(call);
                var r = call.Referenced;
                if (!r.IsNull)
                {
                    if (!IsFunctionLike(r.Kind)) return null;   // attraverso un puntatore a funzione o un oggetto: nessuna destinazione certa
                    var t = TargetOf(r);
                    if (t == null) return null;
                    var constructs = (r.Kind == CXCursorKind.CXCursor_FunctionTemplate ? r.TemplateCursorKind : r.Kind) == CXCursorKind.CXCursor_Constructor;
                    if (constructs) Add(owner, TargetOf(r.SemanticParent), "instantiates", "extracted", line);
                    // ciò che il compilatore crea da solo (costruttore e assegnazione impliciti) non è nel grafo
                    if (!r.IsImplicit) Add(owner, t, "calls", "extracted", line, dynamic: call.IsDynamicCall);
                    return t.Usr;
                }
                // non risolta (dentro un template dipende dal tipo): i candidati per nome sono incerti
                var callee = FirstOrNull(Children(call));
                while (!callee.IsNull && callee.Kind == CXCursorKind.CXCursor_UnexposedExpr) callee = FirstOrNull(Children(callee));
                if (callee.IsNull) return null;
                if (callee.Kind is CXCursorKind.CXCursor_DeclRefExpr or CXCursorKind.CXCursor_MemberRefExpr)
                {
                    var overloads = FirstOrNull(Children(callee), x => x.Kind == CXCursorKind.CXCursor_OverloadedDeclRef);
                    if (!overloads.IsNull) callee = overloads;
                }
                if (callee.Kind == CXCursorKind.CXCursor_OverloadedDeclRef)
                {
                    for (uint i = 0; i < callee.NumOverloadedDecls; i++)
                    {
                        var candidate = callee.GetOverloadedDecl(i);
                        if (IsFunctionLike(candidate.Kind)) Add(owner, TargetOf(candidate), "calls", "ambiguous", line);
                    }
                }
                return null;
            }

            private static void Add(Occurrence owner, Target target, string relation, string confidence, int line, bool dynamic = false)
            {
                if (target == null || target.Local || target.Usr == owner.Usr) return;
                owner.Refs.Add(new Ref(target.Usr, target.Name, target.Qualified, target.Chain, relation, confidence, line, dynamic));
            }
        }

        // ------------------------------------------------------------------ dai fatti raccolti ai file del grafo

        private string Id(string kind, string key) => RoslynCSharpExtractor.StableId(LanguageId, kind, key);

        private void Assemble(CodeExtractionRequest request, Collected all, CodeExtractionResult result)
        {
            string Resolved(string usr) => usr != null && all.Aliases.TryGetValue(usr, out var tag) ? tag : usr;

            // Lo stesso nome DEFINITO in più file (i main di più programmi, due librerie con la stessa funzione): in un
            // programma solo una definizione è ammessa, quindi sono simboli diversi. Si distinguono dal file della
            // definizione, e chi li nomina indica quello che la SUA unità vede definito.
            var multi = new HashSet<string>(all.Occurrences.Values.Where(o => o.IsDefinition).GroupBy(o => o.Usr, StringComparer.Ordinal)
                .Where(g => g.Select(o => o.File).Distinct(StringComparer.Ordinal).Skip(1).Any()).Select(g => g.Key), StringComparer.Ordinal);

            // La chiave nel grafo; null = l'unità non vede la definizione, quindi non sa quale dei simboli sia
            string Scoped(string usr, string chain, bool skipSelf)
            {
                if (usr == null || multi.Count == 0 || string.IsNullOrEmpty(chain)) return usr;
                var entries = chain.Split('\n', StringSplitOptions.RemoveEmptyEntries);
                var key = usr;
                for (var i = entries.Length - 1; i >= (skipSelf ? 1 : 0); i--)
                {
                    var tab = entries[i].IndexOf('\t');
                    if (!multi.Contains(entries[i][..tab])) continue;
                    if (tab == entries[i].Length - 1) return null;
                    key += "@" + entries[i][(tab + 1)..];
                }
                return key;
            }

            // un simbolo sta dove è definito; senza definizione nell'ambito, nella prima dichiarazione
            var chosen = new Dictionary<string, List<Occurrence>>(StringComparer.Ordinal);
            foreach (var occ in all.Occurrences.Values) occ.Key = Scoped(occ.Usr, occ.Chain, skipSelf: false);
            foreach (var group in all.Occurrences.Values.Where(o => o.Key != null).GroupBy(o => o.Key, StringComparer.Ordinal))
            {
                var definitions = group.Where(o => o.IsDefinition).GroupBy(o => o.File, StringComparer.Ordinal)
                    .Select(g => g.OrderBy(o => o.LineStart).First()).OrderBy(o => o.File, StringComparer.Ordinal).ToList();
                chosen[group.Key] = definitions.Count > 0
                    ? definitions
                    : new List<Occurrence> { group.OrderBy(o => o.File, StringComparer.Ordinal).ThenBy(o => o.LineStart).First() };
                // ciò che le altre dichiarazioni nominano (un valore predefinito scritto solo nell'intestazione) resta del simbolo
                // e i valori predefiniti dei parametri, che il C++ vuole scritti una volta sola (di solito nell'intestazione).
                // La riga di quei riferimenti è di un altro file: qui valgono alla riga del simbolo
                foreach (var target in chosen[group.Key])
                    foreach (var other in group.Where(o => !chosen[group.Key].Contains(o)).OrderBy(o => o.File, StringComparer.Ordinal).ThenBy(o => o.LineStart))
                    {
                        foreach (var r in other.Refs)
                            if (!target.Refs.Any(x => x.Usr == r.Usr && x.Relation == r.Relation && x.Chain == r.Chain)) target.Refs.Add(r with { Line = target.LineStart });
                        for (var i = 0; i < Math.Min(target.Params.Count, other.Params.Count); i++)
                            target.Params[i].Default ??= other.Params[i].Default;
                    }
            }
            var kinds = chosen.ToDictionary(kv => kv.Key, kv => kv.Value[0].Kind, StringComparer.Ordinal);
            var usrOf = chosen.ToDictionary(kv => kv.Key, kv => kv.Value[0].Usr, StringComparer.Ordinal);
            var byUsr = chosen.GroupBy(kv => kv.Value[0].Usr, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.Select(kv => kv.Key).OrderBy(k => k, StringComparer.Ordinal).ToList(), StringComparer.Ordinal);
            string ParentKey(Occurrence o) => Scoped(Resolved(o.ParentUsr), o.Chain, skipSelf: true);
            var parents = chosen.ToDictionary(kv => kv.Key, kv => ParentKey(kv.Value[0]), StringComparer.Ordinal);
            // I simboli che un riferimento può indicare: uno; più d'uno se l'unità non vede quale definizione (incerto); nessuno = esterno
            List<string> Keys(string usr, string chain)
            {
                usr = Resolved(usr);
                var key = Scoped(usr, chain, skipSelf: false);
                if (key != null) return kinds.ContainsKey(key) ? new List<string> { key } : new List<string>();
                return byUsr.GetValueOrDefault(usr) ?? new List<string>();
            }
            var byFile = chosen.Values.SelectMany(v => v).GroupBy(o => o.File, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.OrderBy(o => o.LineStart).ThenBy(o => o.Column).ThenBy(o => o.Usr, StringComparer.Ordinal).ToList(), StringComparer.Ordinal);
            var includes = all.Includes.GroupBy(i => i.From, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.OrderBy(i => i.Line).ToList(), StringComparer.Ordinal);

            IEnumerable<string> Overriders(string usr)
            {
                var seen = new HashSet<string>(StringComparer.Ordinal);
                var queue = new Queue<string>(); queue.Enqueue(usr);
                while (queue.Count > 0)
                    if (all.Overriders.TryGetValue(queue.Dequeue(), out var set))
                        foreach (var d in set.OrderBy(d => d, StringComparer.Ordinal)) if (seen.Add(d)) { queue.Enqueue(d); yield return d; }
            }

            bool IsAncestor(string usr, string ofKey)
            {
                for (var p = parents.GetValueOrDefault(ofKey); p != null; p = parents.GetValueOrDefault(p)) if (usrOf.GetValueOrDefault(p) == usr) return true;
                return false;
            }

            foreach (var file in request.FilesToEmit.OrderBy(f => f.LogicalPath, StringComparer.Ordinal))
            {
                string text;
                try { text = request.ReadText(file); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
                {
                    result.Warnings.Add(CodeWarnings.FileUnreadable, $"{file.LogicalPath}: {ex.Message}");
                    continue;
                }
                var script = new CodeScript
                {
                    Header = new CodeScriptHeader
                    {
                        Schema = CodeScriptParser.CurrentSchema, Kind = CodeScriptKind.Ast, Source = file.LogicalPath, Language = LanguageId,
                        SourceHash = Sha256(text), Extractor = ExtractorName, ExtractorVersion = ExtractorVersion, GeneratedAt = DateTime.UtcNow.ToString("o"),
                    }
                };
                var externals = new HashSet<string>(StringComparer.Ordinal);
                var edges = new HashSet<string>(StringComparer.Ordinal);
                var moduleId = Id("module", file.LogicalPath);
                var compiledAs = all.CompiledAs.TryGetValue(file.LogicalPath, out var langs) ? string.Join(", ", langs) : null;
                script.Symbols.Add(new ScriptSymbol
                {
                    Id = moduleId, Kind = "module", Name = Path.GetFileName(file.LogicalPath), QualifiedName = file.LogicalPath, LineStart = 1,
                    LineEnd = Math.Max(1, text.Count(ch => ch == '\n') + (text.Length > 0 && text[^1] != '\n' ? 1 : 0)),
                    // D1: resta scritto se il file è stato compilato come C, come C++ o in tutti e due i modi
                    Signature = compiledAs == null ? file.LogicalPath : $"{file.LogicalPath} ({compiledAs})", Visibility = "public",
                });

                string External(string name, string qualified)
                {
                    var id = Id("external", qualified);
                    if (externals.Add(id)) script.Symbols.Add(new ScriptSymbol { Id = id, Kind = "external", Name = name, QualifiedName = qualified });
                    return id;
                }
                string IdOf(string key, string name, string qualified) => key != null && kinds.TryGetValue(key, out var kind) ? Id(kind, key) : External(name, qualified);
                void Edge(string source, string target, string relation, string confidence, int? line)
                {
                    if (source == null || target == null || source == target) return;
                    if (!edges.Add($"{source}|{target}|{relation}|{line}")) return;
                    script.Edges.Add(new ScriptEdge { SourceId = source, TargetId = target, Relation = relation, Confidence = confidence, Line = line });
                }

                foreach (var include in includes.GetValueOrDefault(file.LogicalPath) ?? new List<Include>())
                {
                    var target = include.To != null ? Id("module", include.To) : External(Path.GetFileName(include.Written), "<" + include.Written + ">");
                    Edge(moduleId, target, "imports", include.Found ? "extracted" : "ambiguous", include.Line);
                }

                foreach (var occ in byFile.GetValueOrDefault(file.LogicalPath) ?? new List<Occurrence>())
                {
                    var id = Id(occ.Kind, occ.Key);
                    var parentId = occ.ParentUsr == null ? moduleId : IdOf(ParentKey(occ), occ.ParentName, occ.ParentQualified);
                    script.Symbols.Add(new ScriptSymbol
                    {
                        Id = id, Kind = occ.Kind, Name = occ.Name, QualifiedName = occ.Qualified, LineStart = occ.LineStart, LineEnd = occ.LineEnd,
                        Signature = occ.Signature, ReturnType = occ.ReturnType, ReturnTypeName = occ.ReturnTypeName, Visibility = occ.Visibility,
                        IsStatic = occ.IsStatic, ParentId = parentId, Comment = occ.Comment, Trivial = occ.Trivial, TrivialOf = occ.TrivialOf,
                    });
                    Edge(parentId, id, "contains", "extracted", occ.LineStart);
                    for (var i = 0; i < occ.Params.Count; i++)
                    {
                        var p = occ.Params[i];
                        script.Parameters.Add(new ScriptParameter { SymbolId = id, Position = i, Name = p.Name, ParameterType = p.Type, Direction = p.Direction, IsNullable = p.Nullable, DefaultValue = p.Default });
                    }
                    // SQL nelle stringhe: stessi nodi esterni di C# e VB (li ricollega il caricamento ai simboli veri del database)
                    foreach (var q in occ.Sql.OrderBy(q => q.Line).ThenBy(q => q.Name, StringComparer.Ordinal).ThenBy(q => q.Access))
                    {
                        var key = q.Dynamic ? "dynamic:?" : (q.Access == SqlAccess.Call ? "symbol:" : "table:") + q.Name.ToUpperInvariant();
                        var sqlId = RoslynCSharpExtractor.StableId(RoslynExtractorBase.SqlLanguage, "external", key);
                        if (externals.Add(sqlId)) script.Symbols.Add(new ScriptSymbol { Id = sqlId, Kind = "external", Name = q.Name.Split('.').Last(), QualifiedName = q.Name, Language = RoslynExtractorBase.SqlLanguage });
                        Edge(id, sqlId, q.Access switch { SqlAccess.Write => "writes", SqlAccess.Call => "calls", _ => "reads" }, q.Dynamic ? "ambiguous" : "inferred", q.Line);
                    }
                    var inherited = new HashSet<string>(occ.Refs.Where(r => r.Relation == "inherits").Select(r => Resolved(r.Usr)), StringComparer.Ordinal);
                    foreach (var r in occ.Refs.OrderBy(r => r.Line).ThenBy(r => r.Relation, StringComparer.Ordinal).ThenBy(r => r.Usr, StringComparer.Ordinal))
                    {
                        var usr = Resolved(r.Usr);
                        if (usr == occ.Usr) continue;
                        // il proprio tipo nominato nella firma (Circle::area, il costruttore) e la base già detta con «inherits» non sono usi
                        if (r.Relation == "references" && (IsAncestor(usr, occ.Key) || inherited.Contains(usr))) continue;
                        var keys = Keys(usr, r.Chain);
                        if (keys.Count == 0) Edge(id, External(r.Name, r.Qualified), r.Relation, r.Confidence, r.Line);
                        // più definizioni e questa unità non vede quale: ognuna è possibile, nessuna è certa
                        foreach (var k in keys) Edge(id, Id(kinds[k], k), r.Relation, keys.Count > 1 ? "ambiguous" : r.Confidence, r.Line);
                        // chiamata virtuale: gira anche ogni ridefinizione nota (dedotto)
                        if (r.Dynamic)
                            foreach (var d in Overriders(usr))
                                foreach (var k in byUsr.GetValueOrDefault(d) ?? new List<string>()) Edge(id, Id(kinds[k], k), "calls", "inferred", r.Line);
                    }
                }
                result.Scripts.Add((file, script));
            }
        }

        private static void Warn(Collected all, CodeWarnings warnings)
        {
            if (all.Failed.Count > 0)
                warnings.Add(CodeWarnings.FileUnreadable, UiText.Say(
                    $"C/C++: {all.Failed.Count} file non analizzati da Clang: {Some(all.Failed.OrderBy(f => f, StringComparer.Ordinal))}",
                    $"C/C++: {all.Failed.Count} files not analysed by Clang: {Some(all.Failed.OrderBy(f => f, StringComparer.Ordinal))}"));
            var missing = all.Includes.Where(i => !i.Found).OrderBy(i => i.From, StringComparer.Ordinal).ThenBy(i => i.Line).Select(i => $"{i.From}:{i.Line} <{i.Written}>").ToList();
            if (missing.Count > 0)
                warnings.Add(CodeWarnings.Unresolved, UiText.Say(
                    $"C/C++: {missing.Count} #include non trovati (ciò che dichiarano resta non risolto): {Some(missing)}",
                    $"C/C++: {missing.Count} #include not found (what they declare stays unresolved): {Some(missing)}"));
            if (all.Errors.Count > 0)
            {
                var files = all.Errors.OrderBy(e => e.Key, StringComparer.Ordinal).Select(e => $"{e.Key} ({e.Value.Errors}; {e.Value.First})").ToList();
                warnings.Add(CodeWarnings.LanguageRules, UiText.Say(
                    $"C/C++: {all.Errors.Values.Sum(e => e.Errors)} errori di compilazione in {files.Count} file; l'analisi prosegue con ciò che Clang ricostruisce: {Some(files)}",
                    $"C/C++: {all.Errors.Values.Sum(e => e.Errors)} compile errors in {files.Count} files; the analysis goes on with what Clang recovers: {Some(files)}"));
            }
        }

        /// <summary>
        /// Che opzioni sono state usate (D4) e se le intestazioni di sistema ci sono: senza, ogni nome di libreria resta non
        /// risolto e i tipi che ne dipendono escono sbagliati, quindi si dice che cosa installare.
        /// </summary>
        private void WarnOptions(CodeExtractionRequest request, List<CodeSourceFile> units, ClangCompileCommands commands, ClangVcxProjects vcx, Collected all, CodeWarnings warnings, bool anyCpp, CancellationToken ct)
        {
            string Rel(string path) => CodeGraphPaths.ToProjectRelative(request.ProjectPath, path);
            foreach (var problem in commands.Problems.Concat(vcx.Projects.SelectMany(p => p.Problems)))
                warnings.Add(CodeWarnings.FileUnreadable, UiText.Say($"C/C++: {problem}", $"C/C++: {problem}"));
            // un progetto di Visual C++ si legge in UNA configurazione: quale, quando ne ha più d'una
            foreach (var p in vcx.Projects.Where(p => p.Configurations.Count > 1 && p.Sources.Count > 0))
                warnings.Add(CodeWarnings.OptionsAssumed, UiText.Say(
                    $"C/C++: {Rel(p.File)} analizzato nella configurazione {p.Configuration} (ne ha {p.Configurations.Count}: {string.Join(", ", p.Configurations)}); macro e sorgenti delle altre non sono nel grafo.",
                    $"C/C++: {Rel(p.File)} analysed in the {p.Configuration} configuration (it has {p.Configurations.Count}: {string.Join(", ", p.Configurations)}); macros and sources of the others are not in the graph."));
            foreach (var p in vcx.Projects.Where(p => p.UnknownMacros.Count > 0))
                warnings.Add(CodeWarnings.LibraryMissing, UiText.Say(
                    $"C/C++: {Rel(p.File)} usa macro di MSBuild che MdExplorer non conosce ({string.Join(", ", p.UnknownMacros)}): le cartelle di inclusione e le definizioni che le contengono sono saltate.",
                    $"C/C++: {Rel(p.File)} uses MSBuild macros MdExplorer does not know ({string.Join(", ", p.UnknownMacros)}): the include folders and the definitions containing them are skipped."));
            if (vcx.Projects.Any(p => p.Sources.Count > 0) && !OperatingSystem.IsWindows())
                warnings.Add(CodeWarnings.LibraryMissing, UiText.Say(
                    "C/C++: progetti di Visual C++ analizzati fuori da Windows: le intestazioni di Windows e di Visual C++ qui non ci sono, quindi ciò che dichiarano resta non risolto. L'analisi completa si fa su Windows con Visual Studio installato.",
                    "C/C++: Visual C++ projects analysed outside Windows: the Windows and Visual C++ headers are not here, so what they declare stays unresolved. The complete analysis is done on Windows with Visual Studio installed."));
            var assumed = all.Assumed.OrderBy(f => f, StringComparer.Ordinal).ToList();
            if (assumed.Count > 0)
            {
                var read = commands.Files.Concat(vcx.Projects.Select(p => p.File)).Select(Rel).ToList();
                var from = read.Count == 0
                    ? UiText.Say($"nessun {ClangCompileCommands.FileName} né .vcxproj nel progetto", $"no {ClangCompileCommands.FileName} or .vcxproj in the project")
                    : UiText.Say($"non nominati in {string.Join(", ", read)}", $"not named in {string.Join(", ", read)}");
                warnings.Add(CodeWarnings.OptionsAssumed, UiText.Say(
                    $"C/C++: {assumed.Count} sorgenti su {units.Count} analizzati con le opzioni predefinite (C17/C++17, inclusioni = le cartelle delle intestazioni dell'ambito, nessuna macro): {from}. {Some(assumed)}",
                    $"C/C++: {assumed.Count} sources out of {units.Count} analysed with the default options (C17/C++17, include folders = the folders of the headers in scope, no macros): {from}. {Some(assumed)}"));
            }
            var missing = MissingSystemHeaders(units.Any(u => IsC(u.AbsolutePath)), anyCpp, ct);
            if (missing.Count > 0)
            {
                var install = OperatingSystem.IsWindows()
                    ? UiText.Say("installare Visual Studio (o i Build Tools) con «Sviluppo di applicazioni desktop con C++»", "install Visual Studio (or the Build Tools) with «Desktop development with C++»")
                    : OperatingSystem.IsMacOS()
                        ? UiText.Say("installare gli strumenti da riga di comando di Xcode (xcode-select --install)", "install the Xcode command line tools (xcode-select --install)")
                        : UiText.Say("installare il compilatore di sistema (Debian/Ubuntu: build-essential; Fedora: gcc-c++)", "install the system compiler (Debian/Ubuntu: build-essential; Fedora: gcc-c++)");
                warnings.Add(CodeWarnings.LibraryMissing, UiText.Say(
                    $"C/C++: le intestazioni di sistema non si trovano ({string.Join(", ", missing)}): i nomi di libreria restano non risolti e i tipi che ne dipendono possono essere sbagliati; {install}.",
                    $"C/C++: the system headers cannot be found ({string.Join(", ", missing)}): library names stay unresolved and the types depending on them may be wrong; {install}."));
            }
        }

        /// <summary>Prova a compilare un sorgente di una riga per lingua con le sole opzioni predefinite: le intestazioni che Clang non trova.</summary>
        private List<string> MissingSystemHeaders(bool c, bool cpp, CancellationToken ct)
        {
            var missing = new List<string>();
            var folder = Path.Combine(Path.GetTempPath(), "mde-clang-probe", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                using var index = CXIndex.Create(false, false);
                foreach (var (use, file, header, language) in new[] { (c, "probe.c", "stdio.h", "-xc"), (cpp, "probe.cpp", "vector", "-xc++") })
                {
                    if (!use) continue;
                    ct.ThrowIfCancellationRequested();
                    var path = Path.Combine(folder, file);
                    File.WriteAllText(path, $"#include <{header}>\n");
                    var error = CXTranslationUnit.TryParse(index, path, new[] { language, "-resource-dir", _store.ResourceDir }, ReadOnlySpan<CXUnsavedFile>.Empty, CXTranslationUnit_Flags.CXTranslationUnit_KeepGoing, out var tu);
                    if (error != CXErrorCode.CXError_Success || tu.Handle == IntPtr.Zero) { missing.Add($"<{header}>"); continue; }
                    try
                    {
                        for (uint i = 0; i < tu.NumDiagnostics; i++)
                        {
                            using var d = tu.GetDiagnostic(i);
                            if (d.Severity >= CXDiagnosticSeverity.CXDiagnostic_Error) { missing.Add($"<{header}>"); break; }
                        }
                    }
                    finally { tu.Dispose(); }
                }
            }
            finally { try { Directory.Delete(folder, true); } catch (IOException) { /* temporanei */ } }
            return missing;
        }

        /// <summary>I primi dieci, e quanti ne restano: mai un taglio senza dirlo.</summary>
        private static string Some(IEnumerable<string> items)
        {
            var list = items.ToList();
            return list.Count <= 10 ? string.Join("; ", list) : string.Join("; ", list.Take(10)) + UiText.Say($"; e altri {list.Count - 10}", $"; and {list.Count - 10} more");
        }

        private static string Sha256(string content)
        {
            using var sha = SHA256.Create();
            return Convert.ToHexString(sha.ComputeHash(Encoding.UTF8.GetBytes(content))).ToLowerInvariant();
        }
    }
}
