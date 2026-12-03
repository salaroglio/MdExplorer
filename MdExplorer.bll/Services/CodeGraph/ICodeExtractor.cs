using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace MdExplorer.Features.Services.CodeGraph
{
    /// <summary>
    /// Un file sorgente da analizzare: percorso assoluto su questa macchina e percorso LOGICO, uguale su ogni macchina, con
    /// <c>/</c>: relativo alla radice del progetto per le cartelle interne (<c>program/x.ps1</c>), <c>@alias/…</c> per le
    /// radici di codice esterne (<c>@backend/Api/Foo.cs</c>). È la chiave degli script, del grafo e dei nomi dei moduli.
    /// </summary>
    public sealed record CodeSourceFile(string AbsolutePath, string LogicalPath);

    /// <summary>
    /// Che cosa l'estrattore riceve: TUTTI i file del linguaggio nella cartella (servono per risolvere i nomi) e quali
    /// di questi vanno (ri)emessi. Lo scanner decide i candidati, l'hash nell'intestazione conferma (D14).
    /// </summary>
    public sealed class CodeExtractionRequest
    {
        public string ProjectPath { get; init; }
        public IReadOnlyList<CodeSourceFile> AllFiles { get; init; }
        public IReadOnlyList<CodeSourceFile> FilesToEmit { get; init; }
        /// <summary>Le codifiche per estensione della radice (<see cref="CodeSourceText"/>); null = riconosciute dal contenuto.</summary>
        public IReadOnlyDictionary<string, string> ExtensionEncodings { get; init; }
        /// <summary>Da dove arrivano i testi; null = dal disco di questa macchina (<see cref="LocalCodeSources"/>).</summary>
        public ICodeSources Sources { get; init; }

        /// <summary>
        /// L'avanzamento per il pannello dei lavori in sfondo (13/11/2026, utente: «una misura di quanto devo aspettare»): la fase
        /// (<see cref="ReadStep"/>: i file letti, anche quelli che servono solo a risolvere; <see cref="EmitStep"/>: gli script
        /// fatti), a che file si è, su quanti. null = nessuno lo guarda.
        /// </summary>
        public Action<string, int, int> Progress { get; init; }
        public const string ReadStep = "read";
        public const string EmitStep = "emit";
        public void Report(string step, int done, int total) => Progress?.Invoke(step, done, total);

        /// <summary>Il testo di un file del perimetro: l'unico modo in cui un estrattore lo legge.</summary>
        public string ReadText(CodeSourceFile file) => (Sources ?? new LocalCodeSources(ExtensionEncodings)).Read(file);

        /// <summary>Se un file (anche fuori dal perimetro, es. lo script che una pagina carica) esiste.</summary>
        public bool Exists(CodeSourceFile file) => (Sources ?? new LocalCodeSources(ExtensionEncodings)).Exists(file);
    }

    /// <summary>
    /// Da dove arriva il testo dei sorgenti: il disco di questa macchina, o la memoria per una radice remota (sprint
    /// Cartella-Remota-Via-SSH, G-D2: i testi si leggono via MDE Remote, si elaborano e si buttano, niente copia locale).
    /// </summary>
    public interface ICodeSources
    {
        string Read(CodeSourceFile file);
        bool Exists(CodeSourceFile file);
    }

    /// <summary>I sorgenti sul disco di questa macchina, con le codifiche per estensione della radice.</summary>
    public sealed class LocalCodeSources : ICodeSources
    {
        private readonly IReadOnlyDictionary<string, string> _encodings;
        public LocalCodeSources(IReadOnlyDictionary<string, string> encodings) { _encodings = encodings; }
        public string Read(CodeSourceFile file) => CodeSourceText.Read(file.AbsolutePath, _encodings);
        public bool Exists(CodeSourceFile file) => System.IO.File.Exists(file.AbsolutePath);
    }

    /// <summary>
    /// I testi di una radice remota, letti prima via MDE Remote (il lettore degli estrattori è sincrono, MDE Remote no) e
    /// tenuti solo per l'analisi. Un file che il server non ha dato si legge con il suo motivo, come un file locale non
    /// leggibile; uno mai chiesto è un errore di chi prepara l'analisi, mai un testo vuoto.
    /// </summary>
    public sealed class InMemoryCodeSources : ICodeSources
    {
        private readonly Dictionary<string, string> _texts = new(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _failures = new(StringComparer.Ordinal);
        private readonly HashSet<string> _existing;

        /// <param name="existing">I percorsi logici di tutti i file della radice (da <c>tree</c>), per <see cref="Exists"/>.</param>
        public InMemoryCodeSources(IEnumerable<string> existing) { _existing = new HashSet<string>(existing, StringComparer.Ordinal); }

        public bool Has(CodeSourceFile file) => _texts.ContainsKey(Key(file)) || _failures.ContainsKey(Key(file));
        public void Add(CodeSourceFile file, string text) => _texts[Key(file)] = text;
        public void Fail(CodeSourceFile file, string reason) => _failures[Key(file)] = reason;

        public string Read(CodeSourceFile file)
        {
            if (_texts.TryGetValue(Key(file), out var text)) return text;
            if (_failures.TryGetValue(Key(file), out var reason)) throw new System.IO.InvalidDataException($"{file.LogicalPath}: {reason}");
            throw new InvalidOperationException(UiText.Say($"{file.LogicalPath}: il testo non è stato letto dal server prima dell'analisi", $"{file.LogicalPath}: the text was not read from the server before the analysis"));
        }

        public bool Exists(CodeSourceFile file) => _existing.Contains(file.LogicalPath);

        /// <summary>Una pagina dentro un file sta nel testo del file.</summary>
        private static string Key(CodeSourceFile file) => CodeInlinePages.HostOf(file.LogicalPath);
    }

    public sealed class CodeExtractionResult
    {
        public List<(CodeSourceFile File, CodeScript Script)> Scripts { get; } = new();
        public CodeWarnings Warnings { get; } = new();
        /// <summary>
        /// Le chiavi di simboli di un ALTRO linguaggio a cui questi script puntano (15/11/2026, dal cliente: VB che usa un
        /// progetto C# e viceversa), con il linguaggio e i file che le dichiarano per come li vede questo estrattore. L'id
        /// vero di un simbolo nasce dal file che lo dichiara (<see cref="CodeFileScope"/>) e lo decide l'analisi dell'altro
        /// linguaggio: senza questo elenco l'arco restava sulla chiave, un nodo che non esiste.
        /// </summary>
        public Dictionary<string, (string Language, SortedSet<string> Files)> ForeignDeclarations { get; } = new(StringComparer.Ordinal);
        /// <summary>
        /// Il progetto di ogni file dell'ambito (percorso logico del sorgente → percorso logico del file di progetto, vuoto =
        /// nessuno) quando l'estrattore lo SA perché il progetto elenca i suoi file (Visual C++). Vuoto = non lo sa: vale la
        /// regola del file di progetto più vicino (<see cref="CodeProjectFiles"/>).
        /// </summary>
        public Dictionary<string, string> Projects { get; } = new(StringComparer.Ordinal);
    }

    /// <summary>Un produttore di script AST per un linguaggio (D1): Roslyn per il C#, tree-sitter per gli altri.</summary>
    public interface ICodeExtractor
    {
        string LanguageId { get; }
        /// <summary>Nome e versione finiscono nell'intestazione: cambiarli vuol dire riparsare tutto.</summary>
        string ExtractorName { get; }
        string ExtractorVersion { get; }
        /// <summary><c>ready</c>, oppure perché oggi non può lavorare (es. grammatica non scaricata).</summary>
        string Availability { get; }
        CodeExtractionResult Extract(CodeExtractionRequest request, CancellationToken ct = default);
    }

    public interface ICodeExtractorRegistry
    {
        /// <summary>L'estrattore pronto per il linguaggio, o null (e <see cref="Availability"/> dice perché).</summary>
        ICodeExtractor Get(string languageId);
        /// <summary><c>ready</c> oppure il motivo, in italiano, per cui oggi quel linguaggio non si analizza.</summary>
        string Availability(string languageId);
        /// <summary>
        /// Gli stessi estrattori più quelli dei linguaggi definiti nel progetto (<see cref="CodeLanguageCatalog.ForProject"/>):
        /// la definizione si rilegge a ogni analisi, così una regola cambiata vale subito.
        /// </summary>
        ICodeExtractorRegistry ForProject(CodeLanguageCatalog catalog);
    }

    public sealed class CodeExtractorRegistry : ICodeExtractorRegistry
    {
        private readonly Dictionary<string, ICodeExtractor> _extractors;
        private readonly CodeLanguageCatalog _catalog;

        public CodeExtractorRegistry(IEnumerable<ICodeExtractor> extractors) : this(extractors, CodeLanguageCatalog.BuiltIn) { }

        private CodeExtractorRegistry(IEnumerable<ICodeExtractor> extractors, CodeLanguageCatalog catalog)
        {
            _extractors = extractors.ToDictionary(e => e.LanguageId, StringComparer.OrdinalIgnoreCase);
            _catalog = catalog;
        }

        public ICodeExtractorRegistry ForProject(CodeLanguageCatalog catalog)
        {
            var builtIn = _extractors.Values.Where(e => e is not DeclarativeLanguageExtractor and not TemplatePageExtractor and not XmlCatalogExtractor);
            // un pacchetto con la sezione template è un dialetto di pagine (D42 passo 2), gli altri sono linguaggi a righe
            var declared = catalog.All.Where(l => l.Definition != null).Select(l => l.Definition.Template != null
                ? (ICodeExtractor)new TemplatePageExtractor(l.Definition)
                : l.Definition.Xml != null ? new XmlCatalogExtractor(l.Definition)
                : new DeclarativeLanguageExtractor(l.Definition));
            return new CodeExtractorRegistry(builtIn.Concat(declared), catalog);
        }

        /// <summary>L'estrattore pronto; null se non c'è o se oggi non può lavorare (grammatica assente).</summary>
        public ICodeExtractor Get(string languageId)
            => _extractors.TryGetValue(languageId, out var e) && e.Availability == "ready" ? e : null;

        public string Availability(string languageId)
        {
            if (_extractors.TryGetValue(languageId, out var e)) return e.Availability;
            if (_catalog.Errors.TryGetValue(languageId, out var broken)) return broken.Message;
            var lang = _catalog.ById(languageId);
            if (lang == null) return "linguaggio sconosciuto";
            return lang.ExtractorKind == CodeExtractorKind.TreeSitter
                ? "estrattore tree-sitter non ancora disponibile (grammatica da scaricare, fase F3)"
                : "estrattore non disponibile";
        }
    }
}
