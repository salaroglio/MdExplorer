using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace MdExplorer.Features.Services.CodeGraph.Clang
{
    /// <summary>Un progetto di Visual C++ letto per l'analisi: i suoi sorgenti con le opzioni di ognuno, in UNA configurazione.</summary>
    public sealed class VcxProject
    {
        public string File { get; init; }
        /// <summary>La configurazione letta (<c>Debug|x64</c>); null se il progetto non ne dichiara.</summary>
        public string Configuration { get; init; }
        public IReadOnlyList<string> Configurations { get; init; }
        /// <summary>Sorgente (percorso assoluto) → opzioni per Clang.</summary>
        public Dictionary<string, string[]> Sources { get; } = new(ClangCompileCommands.PathComparer);
        /// <summary>Le intestazioni che il progetto elenca (<c>ClInclude</c>): si analizzano con le opzioni del progetto.</summary>
        public HashSet<string> Headers { get; } = new(ClangCompileCommands.PathComparer);
        public string[] HeaderOptions { get; set; }
        /// <summary>I progetti che riferisce (<c>ProjectReference</c>), come percorsi assoluti.</summary>
        public List<string> References { get; } = new();
        /// <summary>Le macro di MSBuild che MdExplorer non conosce, trovate in cartelle di inclusione o definizioni: quelle voci sono saltate.</summary>
        public SortedSet<string> UnknownMacros { get; } = new(StringComparer.OrdinalIgnoreCase);
        public List<string> Problems { get; } = new();
    }

    /// <summary>
    /// Le opzioni di compilazione dai progetti di Visual C++ (<c>.vcxproj</c>, D3 dello sprint 2026-12-03: dopo
    /// <c>compile_commands.json</c>). MSBuild non c'è su ogni macchina e non si esegue: si legge il file con le sue regole
    /// — una configurazione, le proprietà nell'ordine in cui sono scritte, le condizioni su configurazione e piattaforma, i
    /// fogli di proprietà importati per percorso, <c>%(Nome)</c> per il valore ereditato. Ciò che dipende da una macro che
    /// non si conosce (una variabile d'ambiente, una proprietà dei file di Microsoft) si salta e si dice.
    /// </summary>
    public sealed class ClangVcxProjects
    {
        private readonly Dictionary<string, VcxProject> _owner = new(ClangCompileCommands.PathComparer);

        public List<VcxProject> Projects { get; } = new();
        public bool Any => Projects.Count > 0;

        /// <summary>Il progetto che elenca il file fra i sorgenti o le intestazioni; null se nessuno. Se sono più d'uno vale il primo per percorso.</summary>
        public VcxProject Of(string absolutePath) => _owner.TryGetValue(Path.GetFullPath(absolutePath), out var p) ? p : null;

        /// <summary>Le opzioni di un file; null se nessun progetto lo elenca.</summary>
        public string[] For(string absolutePath)
        {
            var p = Of(absolutePath);
            if (p == null) return null;
            return p.Sources.TryGetValue(Path.GetFullPath(absolutePath), out var args) ? args : p.HeaderOptions;
        }

        private static readonly HashSet<string> SkippedDirs = new(StringComparer.OrdinalIgnoreCase) { ".git", "node_modules", ".mde-code", ".vs" };

        /// <summary>Cerca i <c>.vcxproj</c> sotto la cartella comune dei file dell'ambito (un progetto può stare accanto ai sorgenti o in una cartella sua).</summary>
        public static ClangVcxProjects Find(IEnumerable<string> perimeterFiles)
        {
            var found = new ClangVcxProjects();
            var dirs = perimeterFiles.Select(f => Path.GetDirectoryName(Path.GetFullPath(f))).Distinct(ClangCompileCommands.PathComparer).ToList();
            if (dirs.Count == 0) return found;
            var common = dirs[0];
            foreach (var d in dirs.Skip(1))
                while (common != null && !(d + Path.DirectorySeparatorChar).StartsWith(common.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
                    common = Path.GetDirectoryName(common);
            if (common == null || !Directory.Exists(common)) return found;

            var files = new List<string>();
            var stack = new Stack<string>(); stack.Push(common);
            while (stack.Count > 0)
            {
                var dir = stack.Pop();
                try
                {
                    files.AddRange(Directory.EnumerateFiles(dir, "*.vcxproj"));
                    foreach (var sub in Directory.EnumerateDirectories(dir)) if (!SkippedDirs.Contains(Path.GetFileName(sub))) stack.Push(sub);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { /* una cartella che non si legge non ha progetti da dare */ }
            }
            foreach (var file in files.OrderBy(f => f, StringComparer.Ordinal))
            {
                var project = Load(file);
                found.Projects.Add(project);
                foreach (var source in project.Sources.Keys.Concat(project.Headers)) found._owner.TryAdd(source, project);
            }
            return found;
        }

        // ------------------------------------------------------------------ lettura di un progetto

        private sealed class Evaluation
        {
            public readonly Dictionary<string, string> Properties = new(StringComparer.OrdinalIgnoreCase);
            /// <summary>I valori predefiniti di <c>ClCompile</c> (<c>ItemDefinitionGroup</c>).</summary>
            public readonly Dictionary<string, string> Defaults = new(StringComparer.OrdinalIgnoreCase);
            public readonly HashSet<string> Imported = new(ClangCompileCommands.PathComparer);
        }

        private static readonly Regex Macro = new(@"\$\(([A-Za-z_][A-Za-z0-9_.]*)\)", RegexOptions.Compiled);
        private static readonly Regex Inherited = new(@"%\(([A-Za-z_][A-Za-z0-9_]*)\)", RegexOptions.Compiled);

        public static VcxProject Load(string file)
        {
            file = Path.GetFullPath(file);
            XDocument doc;
            try { doc = XDocument.Load(file); }
            catch (Exception ex) when (ex is System.Xml.XmlException or IOException or UnauthorizedAccessException)
            {
                var broken = new VcxProject { File = file, Configurations = Array.Empty<string>() };
                broken.Problems.Add($"{file}: {ex.Message}");
                return broken;
            }
            var root = doc.Root;
            var configurations = root.Elements().Where(e => Is(e, "ItemGroup") && string.Equals((string)e.Attribute("Label"), "ProjectConfigurations", StringComparison.OrdinalIgnoreCase))
                .SelectMany(g => g.Elements().Where(e => Is(e, "ProjectConfiguration"))).Select(e => (string)e.Attribute("Include")).Where(v => !string.IsNullOrWhiteSpace(v) && v.Contains('|')).ToList();
            // una sola configurazione: la prima per x64 (la piattaforma di oggi), altrimenti la prima scritta
            var chosen = configurations.FirstOrDefault(c => c.EndsWith("|x64", StringComparison.OrdinalIgnoreCase)) ?? configurations.FirstOrDefault();
            var project = new VcxProject { File = file, Configuration = chosen, Configurations = configurations };

            var dir = Path.GetDirectoryName(file);
            var ev = new Evaluation();
            var parts = (chosen ?? "|").Split('|');
            ev.Properties["Configuration"] = parts[0];
            ev.Properties["Platform"] = parts[1];
            ev.Properties["ProjectDir"] = dir + Path.DirectorySeparatorChar;
            ev.Properties["MSBuildProjectDirectory"] = dir;
            ev.Properties["ProjectName"] = ev.Properties["MSBuildProjectName"] = Path.GetFileNameWithoutExtension(file);
            for (var up = new DirectoryInfo(dir); up != null; up = up.Parent)
            {
                bool hasSolution;
                try { hasSolution = up.EnumerateFiles("*.sln").Any(); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { break; }
                if (hasSolution) { ev.Properties["SolutionDir"] = up.FullName + Path.DirectorySeparatorChar; break; }
            }
            ev.Imported.Add(file);
            Evaluate(root, file, ev, project, items: true);

            project.HeaderOptions = Options(ev, ev.Defaults, project, dir, asC: false);
            return project;
        }

        private static bool Is(XElement e, string name) => e.Name.LocalName.Equals(name, StringComparison.OrdinalIgnoreCase);

        private static string Expand(string value, Evaluation ev) => value == null ? null : Macro.Replace(value, m => ev.Properties.TryGetValue(m.Groups[1].Value, out var v) ? v : m.Value);

        private static string ToPath(string written, string baseDir)
            => Path.GetFullPath(written.Trim().Replace('\\', Path.DirectorySeparatorChar), baseDir);

        private static void Evaluate(XElement root, string file, Evaluation ev, VcxProject project, bool items)
        {
            var dir = Path.GetDirectoryName(file);
            var before = ev.Properties.TryGetValue("MSBuildThisFileDirectory", out var was) ? was : null;
            ev.Properties["MSBuildThisFileDirectory"] = dir + Path.DirectorySeparatorChar;
            foreach (var group in root.Elements())
            {
                if (!Holds(group, ev)) continue;
                if (Is(group, "PropertyGroup"))
                {
                    foreach (var p in group.Elements()) if (Holds(p, ev)) ev.Properties[p.Name.LocalName] = Expand(p.Value, ev);
                }
                else if (Is(group, "ImportGroup") || Is(group, "Import"))
                {
                    foreach (var import in Is(group, "Import") ? new[] { group } : group.Elements().Where(e => Is(e, "Import")))
                    {
                        if (!Holds(import, ev)) continue;
                        var written = Expand((string)import.Attribute("Project"), ev);
                        // i file di Microsoft ($(VCTargetsPath)…) non ci sono fuori da Visual Studio: ciò che darebbero non si inventa
                        if (string.IsNullOrWhiteSpace(written) || written.Contains("$(") || written.Contains('*')) continue;
                        string path;
                        try { path = ToPath(written, dir); } catch (ArgumentException) { continue; }
                        if (!System.IO.File.Exists(path) || !ev.Imported.Add(path)) continue;
                        try { Evaluate(XDocument.Load(path).Root, path, ev, project, items: false); }
                        catch (Exception ex) when (ex is System.Xml.XmlException or IOException or UnauthorizedAccessException) { project.Problems.Add($"{path}: {ex.Message}"); }
                        ev.Properties["MSBuildThisFileDirectory"] = dir + Path.DirectorySeparatorChar;
                    }
                }
                else if (Is(group, "ItemDefinitionGroup"))
                {
                    foreach (var cl in group.Elements().Where(e => Is(e, "ClCompile") && Holds(e, ev)))
                        foreach (var m in cl.Elements()) if (Holds(m, ev)) ev.Defaults[m.Name.LocalName] = Inherit(Expand(m.Value, ev), m.Name.LocalName, ev.Defaults);
                }
                else if (items && Is(group, "ItemGroup"))
                {
                    foreach (var item in group.Elements().Where(e => Holds(e, ev)))
                    {
                        var include = Expand((string)item.Attribute("Include"), ev);
                        if (string.IsNullOrWhiteSpace(include)) continue;
                        if (Is(item, "ProjectReference"))
                        {
                            if (!include.Contains("$(")) try { project.References.Add(ToPath(include, dir)); } catch (ArgumentException) { }
                            continue;
                        }
                        if (!Is(item, "ClCompile") && !Is(item, "ClInclude")) continue;
                        if (include.Contains("$(") || include.Contains('*') || include.Contains('?'))
                        {
                            project.Problems.Add($"{file}: {item.Name.LocalName} Include=\"{include}\" non è un percorso scritto (macro sconosciuta o caratteri jolly): saltato");
                            continue;
                        }
                        string path;
                        try { path = ToPath(include, dir); } catch (ArgumentException) { continue; }
                        if (Is(item, "ClInclude")) { project.Headers.Add(path); continue; }
                        var own = new Dictionary<string, string>(ev.Defaults, StringComparer.OrdinalIgnoreCase);
                        foreach (var m in item.Elements()) if (Holds(m, ev)) own[m.Name.LocalName] = Inherit(Expand(m.Value, ev), m.Name.LocalName, ev.Defaults);
                        // escluso dalla compilazione in questa configurazione: per il progetto quel sorgente qui non c'è
                        if (own.TryGetValue("ExcludedFromBuild", out var excluded) && excluded.Trim().Equals("true", StringComparison.OrdinalIgnoreCase)) continue;
                        var asC = own.TryGetValue("CompileAs", out var compileAs) && compileAs.Trim().Equals("CompileAsC", StringComparison.OrdinalIgnoreCase)
                            || !(compileAs?.Trim().Equals("CompileAsCpp", StringComparison.OrdinalIgnoreCase) ?? false) && path.EndsWith(".c", StringComparison.OrdinalIgnoreCase);
                        project.Sources[path] = Options(ev, own, project, dir, asC);
                    }
                }
            }
            if (before != null) ev.Properties["MSBuildThisFileDirectory"] = before;
        }

        private static string Inherit(string value, string name, Dictionary<string, string> defaults)
            => Inherited.Replace(value ?? string.Empty, m => m.Groups[1].Value.Equals(name, StringComparison.OrdinalIgnoreCase) && defaults.TryGetValue(name, out var v) ? v : string.Empty);

        // ------------------------------------------------------------------ condizioni

        private static bool Holds(XElement e, Evaluation ev)
        {
            var condition = (string)e.Attribute("Condition");
            return string.IsNullOrWhiteSpace(condition) || Condition(Expand(condition, ev));
        }

        private static readonly Regex Comparison = new(@"^\s*'(?<a>[^']*)'\s*(?<op>==|!=)\s*'(?<b>[^']*)'\s*$", RegexOptions.Compiled);
        private static readonly Regex ExistsCall = new(@"^\s*(?<not>!)?\s*exists\s*\(\s*'(?<p>[^']*)'\s*\)\s*$", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        /// <summary>
        /// Le condizioni che i progetti di Visual C++ usano davvero: confronti fra stringhe, <c>Exists('…')</c>, uniti da
        /// <c>And</c> / <c>Or</c>. Una condizione scritta in un altro modo, o che dipende da una macro sconosciuta, non vale:
        /// ciò che sta sotto non si prende (meglio un'opzione in meno, che poi si vede negli avvisi, di una inventata).
        /// </summary>
        public static bool Condition(string condition)
        {
            var or = Regex.Split(condition, @"\s+or\s+", RegexOptions.IgnoreCase);
            if (or.Length > 1) return or.Any(Condition);
            var and = Regex.Split(condition, @"\s+and\s+", RegexOptions.IgnoreCase);
            if (and.Length > 1) return and.All(Condition);
            var text = condition.Trim();
            while (text.StartsWith("(", StringComparison.Ordinal) && text.EndsWith(")", StringComparison.Ordinal) && !ExistsCall.IsMatch(text)) text = text[1..^1].Trim();
            if (text.Equals("true", StringComparison.OrdinalIgnoreCase)) return true;
            var c = Comparison.Match(text);
            if (c.Success)
            {
                if (c.Groups["a"].Value.Contains("$(") || c.Groups["b"].Value.Contains("$("))
                    // una proprietà mai definita vale la stringa vuota, come in MSBuild
                    return Compare(Macro.Replace(c.Groups["a"].Value, string.Empty), Macro.Replace(c.Groups["b"].Value, string.Empty), c.Groups["op"].Value);
                return Compare(c.Groups["a"].Value, c.Groups["b"].Value, c.Groups["op"].Value);
            }
            var x = ExistsCall.Match(text);
            if (x.Success)
            {
                var p = x.Groups["p"].Value;
                var exists = !p.Contains("$(") && p.Length > 0 && (System.IO.File.Exists(p.Replace('\\', Path.DirectorySeparatorChar)) || Directory.Exists(p.Replace('\\', Path.DirectorySeparatorChar)));
                return x.Groups["not"].Success ? !exists : exists;
            }
            return false;
        }

        private static bool Compare(string a, string b, string op) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase) == (op == "==");

        // ------------------------------------------------------------------ dalle proprietà alle opzioni di Clang

        private static IEnumerable<string> List(Dictionary<string, string> values, string name, VcxProject project)
        {
            if (!values.TryGetValue(name, out var value) || string.IsNullOrWhiteSpace(value)) yield break;
            foreach (var raw in value.Split(';'))
            {
                var item = raw.Trim();
                if (item.Length == 0) continue;
                var unknown = Macro.Matches(item);
                if (unknown.Count > 0) { foreach (Match m in unknown) project.UnknownMacros.Add(m.Value); continue; }
                yield return item;
            }
        }

        private static string[] Options(Evaluation ev, Dictionary<string, string> cl, VcxProject project, string dir, bool asC)
        {
            var args = new List<string>();
            var platform = ev.Properties.GetValueOrDefault("Platform") ?? string.Empty;
            var target = platform.ToLowerInvariant() switch { "x64" => "x86_64-pc-windows-msvc", "win32" or "x86" => "i686-pc-windows-msvc", "arm64" => "aarch64-pc-windows-msvc", _ => null };
            if (target != null) args.Add("--target=" + target);
            args.Add("-fms-extensions"); args.Add("-fms-compatibility");
            if (cl.TryGetValue("CompileAs", out var compileAs))
            {
                if (compileAs.Trim().Equals("CompileAsC", StringComparison.OrdinalIgnoreCase)) { args.Add("-x"); args.Add("c"); }
                else if (compileAs.Trim().Equals("CompileAsCpp", StringComparison.OrdinalIgnoreCase)) { args.Add("-x"); args.Add("c++"); }
            }
            if (asC)
            {
                var std = (cl.GetValueOrDefault("LanguageStandard_C") ?? string.Empty).Trim().ToLowerInvariant() switch { "stdc11" => "c11", "stdc17" => "c17", "stdclatest" => "c23", _ => null };
                if (std != null) args.Add("-std=" + std);
            }
            else
            {
                // senza LanguageStandard il compilatore di Microsoft usa C++14
                var std = (cl.GetValueOrDefault("LanguageStandard") ?? string.Empty).Trim().ToLowerInvariant() switch
                    { "stdcpp17" => "c++17", "stdcpp20" => "c++20", "stdcpp23" or "stdcpplatest" or "stdcpp23preview" => "c++23", _ => "c++14" };
                args.Add("-std=" + std);
            }
            // ciò che i file di Microsoft ricavano dalle proprietà del progetto, e che cambia il senso del sorgente
            switch ((ev.Properties.GetValueOrDefault("CharacterSet") ?? string.Empty).Trim().ToLowerInvariant())
            {
                case "unicode": args.Add("-DUNICODE"); args.Add("-D_UNICODE"); break;
                case "multibyte": args.Add("-D_MBCS"); break;
            }
            if ((ev.Properties.GetValueOrDefault("UseDebugLibraries") ?? string.Empty).Trim().Equals("true", StringComparison.OrdinalIgnoreCase)) args.Add("-D_DEBUG");

            foreach (var d in List(cl, "PreprocessorDefinitions", project)) args.Add("-D" + d);
            foreach (var u in List(cl, "UndefinePreprocessorDefinitions", project)) args.Add("-U" + u);
            foreach (var i in List(cl, "AdditionalIncludeDirectories", project))
                try { args.Add("-I"); args.Add(ToPath(i, dir)); } catch (ArgumentException) { args.RemoveAt(args.Count - 1); }
            foreach (var f in List(cl, "ForcedIncludeFiles", project))
                try { args.Add("-include"); args.Add(ToPath(f, dir)); } catch (ArgumentException) { args.RemoveAt(args.Count - 1); }
            return args.ToArray();
        }
    }
}
