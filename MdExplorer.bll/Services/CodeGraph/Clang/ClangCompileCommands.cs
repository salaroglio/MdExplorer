using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace MdExplorer.Features.Services.CodeGraph.Clang
{
    /// <summary>
    /// Le opzioni di compilazione di ogni sorgente da <c>compile_commands.json</c> (D3 dello sprint 2026-12-03): il formato
    /// cross-platform che producono CMake, Meson, Ninja e, per i Makefile, Bear. Da ogni voce si tiene SOLO ciò che cambia
    /// il significato del sorgente (cartelle di inclusione, macro, standard, file inclusi a forza, poche opzioni del
    /// linguaggio): il resto riguarda la generazione del codice, e un'opzione che Clang non conosce fermerebbe l'analisi.
    /// Le voci scritte per <c>cl.exe</c> (<c>/I</c>, <c>/D</c>, <c>/std:</c>, <c>/FI</c>) si traducono.
    /// </summary>
    public sealed class ClangCompileCommands
    {
        public const string FileName = "compile_commands.json";

        private readonly Dictionary<string, string[]> _byFile;

        private ClangCompileCommands(Dictionary<string, string[]> byFile, List<string> files, List<string> problems)
        {
            _byFile = byFile; Files = files; Problems = problems;
        }

        /// <summary>I <c>compile_commands.json</c> letti, come percorsi assoluti.</summary>
        public IReadOnlyList<string> Files { get; }
        /// <summary>Ciò che non si è potuto leggere, col motivo.</summary>
        public IReadOnlyList<string> Problems { get; }
        public int Count => _byFile.Count;

        /// <summary>Le opzioni di un sorgente (percorso assoluto); null se nessuna voce lo nomina.</summary>
        public string[] For(string absolutePath) => _byFile.TryGetValue(Path.GetFullPath(absolutePath), out var args) ? args : null;

        public static StringComparer PathComparer => OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

        /// <summary>
        /// Cerca i file accanto ai sorgenti: in ogni cartella fra la radice del progetto e un sorgente, e nelle sue cartelle
        /// di build (<c>build*</c>, <c>cmake-build-*</c>, <c>out/build/*</c>). Se un sorgente è in più file vale il primo,
        /// in ordine di percorso: lo stesso sorgente compilato in due configurazioni ha un'analisi sola.
        /// </summary>
        public static ClangCompileCommands Find(string projectPath, IEnumerable<string> sources)
        {
            var root = Path.GetFullPath(projectPath);
            var folders = new SortedSet<string>(StringComparer.Ordinal) { root };
            foreach (var source in sources)
                for (var d = Path.GetDirectoryName(Path.GetFullPath(source)); d != null && d.Length > root.Length && d.StartsWith(root, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal); d = Path.GetDirectoryName(d))
                    if (!folders.Add(d)) break;

            var candidates = new SortedSet<string>(StringComparer.Ordinal);
            foreach (var folder in folders)
            {
                if (!Directory.Exists(folder)) continue;
                candidates.Add(Path.Combine(folder, FileName));
                foreach (var pattern in new[] { "build*", "cmake-build-*" })
                    foreach (var build in Directory.EnumerateDirectories(folder, pattern)) candidates.Add(Path.Combine(build, FileName));
                var vs = Path.Combine(folder, "out", "build");
                if (Directory.Exists(vs))
                    foreach (var build in Directory.EnumerateDirectories(vs)) candidates.Add(Path.Combine(build, FileName));
            }

            var byFile = new Dictionary<string, string[]>(PathComparer);
            var read = new List<string>(); var problems = new List<string>();
            foreach (var file in candidates.Where(File.Exists))
            {
                try
                {
                    using var doc = JsonDocument.Parse(File.ReadAllText(file), new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
                    if (doc.RootElement.ValueKind != JsonValueKind.Array) { problems.Add($"{file}: non è un elenco di voci"); continue; }
                    foreach (var entry in doc.RootElement.EnumerateArray())
                    {
                        if (entry.ValueKind != JsonValueKind.Object || !entry.TryGetProperty("file", out var f) || f.ValueKind != JsonValueKind.String) continue;
                        var directory = entry.TryGetProperty("directory", out var d) && d.ValueKind == JsonValueKind.String ? d.GetString() : Path.GetDirectoryName(file);
                        var source = Path.GetFullPath(f.GetString(), directory);
                        if (byFile.ContainsKey(source)) continue;
                        var written = entry.TryGetProperty("arguments", out var a) && a.ValueKind == JsonValueKind.Array
                            ? a.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString()).ToList()
                            : entry.TryGetProperty("command", out var c) && c.ValueKind == JsonValueKind.String ? Split(c.GetString(), OperatingSystem.IsWindows()) : new List<string>();
                        byFile[source] = Meaningful(written, directory).ToArray();
                    }
                    read.Add(file);
                }
                catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException or ArgumentException)
                {
                    problems.Add($"{file}: {ex.Message}");
                }
            }
            return new ClangCompileCommands(byFile, read, problems);
        }

        /// <summary>Opzioni con il valore attaccato o nell'argomento dopo, che nominano una cartella o un file.</summary>
        private static readonly string[] PathOptions = { "-isystem", "-iquote", "-idirafter", "-include", "-isysroot", "-imacros", "-I", "-F" };
        /// <summary>Opzioni del linguaggio che cambiano che cosa il sorgente vuol dire.</summary>
        private static readonly HashSet<string> Switches = new(StringComparer.Ordinal)
        {
            "-nostdinc", "-nostdinc++", "-nostdlibinc", "-fms-extensions", "-fms-compatibility", "-fshort-enums", "-fshort-wchar", "-funsigned-char", "-fsigned-char",
            "-fno-exceptions", "-fno-rtti", "-fgnu89-inline", "-ffreestanding", "-fchar8_t", "-fno-char8_t", "-fcoroutines", "-m32", "-m64", "-pthread", "-ansi",
        };

        /// <summary>Ciò che di una riga di compilazione serve all'analisi, con i percorsi resi assoluti rispetto a <paramref name="directory"/>.</summary>
        public static List<string> Meaningful(IReadOnlyList<string> arguments, string directory)
        {
            var kept = new List<string>();
            string Abs(string p) => string.IsNullOrEmpty(p) || p.StartsWith("=", StringComparison.Ordinal) ? p : Path.GetFullPath(p, directory ?? Directory.GetCurrentDirectory());
            for (var i = 1; i < arguments.Count; i++)   // il primo è il compilatore
            {
                var arg = arguments[i];
                if (arg.Length == 0) continue;
                string Next() => i + 1 < arguments.Count ? arguments[++i] : null;

                var path = PathOptions.FirstOrDefault(o => arg.StartsWith(o, StringComparison.Ordinal));
                if (path != null)
                {
                    var value = arg.Length > path.Length ? arg[path.Length..].TrimStart('=') : Next();
                    if (!string.IsNullOrEmpty(value)) { kept.Add(path); kept.Add(Abs(value)); }
                }
                else if (arg == "-D" || arg == "-U") { var value = Next(); if (value != null) kept.Add(arg + value); }
                else if (arg.StartsWith("-D", StringComparison.Ordinal) || arg.StartsWith("-U", StringComparison.Ordinal) || arg.StartsWith("-std=", StringComparison.Ordinal)
                    || arg.StartsWith("--target=", StringComparison.Ordinal) || arg.StartsWith("--sysroot=", StringComparison.Ordinal)) kept.Add(arg);
                else if (arg == "-target" || arg == "--sysroot" || arg == "-x") { var value = Next(); if (value != null) { kept.Add(arg); kept.Add(value); } }
                else if (arg.StartsWith("-x", StringComparison.Ordinal) && arg.Length > 2) kept.Add(arg);
                else if (Switches.Contains(arg)) kept.Add(arg);
                // cl.exe e clang-cl
                else if (arg.StartsWith("/I", StringComparison.Ordinal) || arg.StartsWith("/external:I", StringComparison.Ordinal))
                {
                    var prefix = arg.StartsWith("/I", StringComparison.Ordinal) ? "/I" : "/external:I";
                    var value = arg.Length > prefix.Length ? arg[prefix.Length..] : Next();
                    if (!string.IsNullOrEmpty(value)) { kept.Add(prefix == "/I" ? "-I" : "-isystem"); kept.Add(Abs(value)); }
                }
                else if (arg.StartsWith("/D", StringComparison.Ordinal)) { var value = arg.Length > 2 ? arg[2..] : Next(); if (!string.IsNullOrEmpty(value)) kept.Add("-D" + value); }
                else if (arg.StartsWith("/U", StringComparison.Ordinal) && arg.Length > 2) kept.Add("-U" + arg[2..]);
                else if (arg.StartsWith("/FI", StringComparison.Ordinal)) { var value = arg.Length > 3 ? arg[3..] : Next(); if (!string.IsNullOrEmpty(value)) { kept.Add("-include"); kept.Add(Abs(value)); } }
                else if (arg.StartsWith("/std:", StringComparison.Ordinal))
                {
                    var std = arg["/std:".Length..];
                    kept.Add("-std=" + (std == "c++latest" ? "c++23" : std == "clatest" ? "c23" : std));
                }
            }
            return kept;
        }

        /// <summary>
        /// Spezza una riga di comando negli argomenti. Regole POSIX (apici, virgolette, barra rovesciata che protegge); su
        /// Windows la barra rovesciata è un separatore di percorso e protegge solo le virgolette.
        /// </summary>
        public static List<string> Split(string command, bool windows)
        {
            var args = new List<string>();
            var current = new StringBuilder();
            var has = false; char quote = '\0';
            for (var i = 0; i < command.Length; i++)
            {
                var ch = command[i];
                if (quote == '\'') { if (ch == '\'') quote = '\0'; else current.Append(ch); continue; }
                if (ch == '\\' && i + 1 < command.Length && (windows ? command[i + 1] == '"' : quote == '\0' || command[i + 1] is '"' or '\\' or '$' or '`'))
                {
                    current.Append(command[++i]); has = true; continue;
                }
                if (quote == '"') { if (ch == '"') quote = '\0'; else current.Append(ch); continue; }
                if (ch == '"' || (ch == '\'' && !windows)) { quote = ch; has = true; continue; }
                if (char.IsWhiteSpace(ch)) { if (has || current.Length > 0) { args.Add(current.ToString()); current.Clear(); has = false; } continue; }
                current.Append(ch);
            }
            if (has || current.Length > 0) args.Add(current.ToString());
            return args;
        }
    }
}
