using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using MdExplorer.Features.Services;

namespace MdExplorer.Features.Agents
{
    /// <summary>
    /// Uno strumento usato da un agente, detto in una frase per chi guarda il diario del turno: «Legge docs/nota.md»,
    /// «Cerca i file docs/**/*.md», «Esegue: npm test». Vale per i quattro motori (Copilot, Claude Code, Codex, opencode):
    /// ognuno chiama gli strumenti a modo suo (<c>view</c>, <c>Read</c>, <c>read</c>…), la frase è una.
    ///
    /// <para>
    /// Prima del 30/11/2026 il diario mostrava il nome interno e l'argomento («view · C:\…\docs\nota.md») e, a parte, un
    /// «↳ ok» per ogni fine: l'utente vedeva liste di percorsi e di «ok» senza capire a che cosa si riferissero.
    /// </para>
    ///
    /// <para>
    /// Deterministico: nome e argomenti entrano, una frase esce, nella lingua dell'interfaccia (<see cref="UiText"/>).
    /// Uno strumento che non si conosce ha comunque la sua frase («Usa lo strumento X · argomento»), mai il silenzio.
    /// Il <see cref="AgentToolPhrase.Result.Group"/> dice la famiglia dell'operazione: il diario raggruppa quelle uguali di fila.
    /// </para>
    /// </summary>
    public static class AgentToolPhrase
    {
        public const string GroupRead = "read";
        public const string GroupList = "list";
        public const string GroupSearch = "search";
        public const string GroupCreate = "create";
        public const string GroupEdit = "edit";
        public const string GroupShell = "shell";
        public const string GroupWeb = "web";
        public const string GroupAgent = "agent";
        public const string GroupPlan = "plan";
        public const string GroupTool = "tool";

        public const int MaxCommandChars = 120;
        public const int MaxDetailChars = 160;

        public readonly struct Result
        {
            public string Phrase { get; }
            public string Group { get; }
            public Result(string phrase, string group) { Phrase = phrase; Group = group; }
        }

        /// <param name="toolName">Il nome come lo dà il motore.</param>
        /// <param name="arguments">Gli argomenti della chiamata; può mancare.</param>
        /// <param name="workingDirectory">La cartella in cui lavora l'agente: i percorsi dentro si mostrano relativi a lei.</param>
        /// <param name="mcpServer">Il server MCP quando il motore lo dà a parte (Copilot); per gli altri si legge dal nome.</param>
        public static Result Describe(string toolName, JsonElement? arguments, string workingDirectory, string mcpServer = null)
        {
            var name = string.IsNullOrWhiteSpace(toolName) ? null : toolName.Trim();
            var args = arguments is { ValueKind: JsonValueKind.Object } a ? a : (JsonElement?)null;

            // Server MCP: «Usa server/strumento». Claude li chiama mcp__server__strumento, Codex server/strumento.
            var (server, mcpTool) = McpParts(name, mcpServer);
            if (server != null)
            {
                var subject = Subject(args, workingDirectory);
                return new Result(UiText.Say($"Usa {server}/{mcpTool}", $"Uses {server}/{mcpTool}") + (subject != null ? " · " + subject : ""), GroupTool);
            }

            var path = Path(args, workingDirectory);
            switch ((name ?? string.Empty).ToLowerInvariant())
            {
                case "view":
                case "read":
                case "read_file":
                case "notebookread":
                    return path != null
                        ? new Result(UiText.Say("Legge ", "Reads ") + path, GroupRead)
                        : new Result(UiText.Say("Legge un file", "Reads a file"), GroupRead);

                case "ls":
                case "list":
                case "list_dir":
                case "list_directory":
                    return new Result(path != null
                        ? UiText.Say("Guarda la cartella ", "Looks at the folder ") + path
                        : UiText.Say("Guarda la cartella del progetto", "Looks at the project folder"), GroupList);

                case "glob":
                {
                    var pattern = Text(args, "pattern") ?? string.Empty;
                    return new Result(UiText.Say("Cerca i file ", "Looks for the files ") + pattern + In(path), GroupSearch);
                }

                case "grep":
                case "rg":
                case "search":
                case "search_files":
                {
                    var pattern = Text(args, "pattern") ?? Text(args, "query") ?? Text(args, "regex") ?? string.Empty;
                    return new Result(UiText.Say("Cerca «", "Searches for «") + pattern + "»" + In(path), GroupSearch);
                }

                case "bash":
                case "shell":
                case "powershell":
                case "pwsh":
                case "run_in_terminal":
                    return new Result(UiText.Say("Esegue: ", "Runs: ") + Short(Command(args), MaxCommandChars), GroupShell);

                case "read_bash":
                case "read_powershell":
                    return new Result(UiText.Say("Legge l'uscita di un comando", "Reads the output of a command"), GroupShell);
                case "write_bash":
                case "write_powershell":
                    return new Result(UiText.Say("Scrive a un comando in corso", "Writes to a running command"), GroupShell);
                case "stop_bash":
                case "stop_powershell":
                    return new Result(UiText.Say("Ferma un comando", "Stops a command"), GroupShell);

                case "create":
                case "write":
                case "write_file":
                    return new Result(path != null ? UiText.Say("Crea ", "Creates ") + path : UiText.Say("Crea un file", "Creates a file"), GroupCreate);

                case "edit":
                case "multiedit":
                case "str_replace":
                case "str_replace_editor":
                case "notebookedit":
                case "apply_patch":
                case "patch":
                {
                    var files = path != null ? new List<string> { path } : ChangedFiles(args, workingDirectory);
                    return new Result(files.Count > 0
                        ? UiText.Say("Modifica ", "Edits ") + string.Join(", ", files)
                        : UiText.Say("Modifica un file", "Edits a file"), GroupEdit);
                }

                case "web_fetch":
                case "webfetch":
                case "fetch":
                {
                    var url = Text(args, "url");
                    return new Result(url != null ? UiText.Say("Legge la pagina ", "Reads the page ") + url : UiText.Say("Legge una pagina web", "Reads a web page"), GroupWeb);
                }

                case "web_search":
                case "websearch":
                {
                    var query = Text(args, "query") ?? string.Empty;
                    return new Result(UiText.Say("Cerca sul web «", "Searches the web for «") + query + "»", GroupWeb);
                }

                case "task":
                case "agent":
                {
                    var description = Text(args, "description") ?? Text(args, "prompt");
                    return new Result(description != null
                        ? UiText.Say("Affida un compito a un sotto-agente: ", "Hands a task to a sub-agent: ") + Short(description, MaxCommandChars)
                        : UiText.Say("Affida un compito a un sotto-agente", "Hands a task to a sub-agent"), GroupAgent);
                }

                case "todowrite":
                case "todo_write":
                case "update_todo":
                case "todoread":
                    return new Result(UiText.Say("Aggiorna la lista delle cose da fare", "Updates its to-do list"), GroupPlan);

                case "report_intent":
                {
                    // Copilot dice così che cosa sta per fare («Exploring the documents»): è la riga più utile di tutte.
                    var intent = Text(args, "intent");
                    return new Result(intent != null ? UiText.Say("Ora: ", "Now: ") + intent : UiText.Say("Cambia attività", "Moves on"), GroupPlan);
                }

                case "skill":
                {
                    var skill = Text(args, "skill") ?? Text(args, "name");
                    return new Result(skill != null ? UiText.Say("Usa la skill ", "Uses the skill ") + skill : UiText.Say("Usa una skill", "Uses a skill"), GroupTool);
                }

                default:
                {
                    var subject = Subject(args, workingDirectory);
                    var shown = name ?? UiText.Say("senza nome", "without a name");
                    return new Result(UiText.Say("Usa lo strumento ", "Uses the tool ") + shown + (subject != null ? " · " + subject : ""), GroupTool);
                }
            }
        }

        /// <summary>
        /// Che cosa dire alla fine di uno strumento: per un errore la sua prima riga, accorciata; per un successo niente
        /// (la spunta basta: i motori scrivono i risultati ognuno a modo suo, e contarli sarebbe indovinare).
        /// </summary>
        public static string Outcome(bool failed, string content)
        {
            if (!failed || string.IsNullOrWhiteSpace(content)) return null;
            var first = content.Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l.Length > 0);
            return first == null ? null : Short(first, MaxDetailChars);
        }

        /// <summary>
        /// L'evento del diario da una chiamata o da un risultato di strumento come li danno Claude Code, Codex e opencode
        /// (<see cref="Services.AI.ChatHistory.ChatToolRecord"/>, lo stesso che va nella cronologia delle chat); null se
        /// non è né l'una né l'altro.
        /// </summary>
        public static AgentTurnEvent? EventOf(Services.AI.ChatHistory.ChatToolRecord record, string workingDirectory)
        {
            if (record == null) return null;
            if (record.Kind == Services.AI.ChatHistory.ChatRecordEvent.KindToolCall)
            {
                var said = Describe(record.Tool, record.Json, workingDirectory);
                return AgentTurnEvent.ToolStarted(record.CallId, said.Phrase, said.Group);
            }
            if (record.Kind == Services.AI.ChatHistory.ChatRecordEvent.KindToolResult)
                return AgentTurnEvent.ToolFinished(record.CallId, record.IsError, Outcome(record.IsError, record.Content));
            return null;
        }

        private static (string server, string tool) McpParts(string name, string mcpServer)
        {
            if (!string.IsNullOrWhiteSpace(mcpServer)) return (mcpServer, name ?? "?");
            if (name == null) return (null, null);
            if (name.StartsWith("mcp__", StringComparison.Ordinal))
            {
                var rest = name.Substring(5);
                var cut = rest.IndexOf("__", StringComparison.Ordinal);
                return cut > 0 ? (rest.Substring(0, cut), rest.Substring(cut + 2)) : (rest, "?");
            }
            var slash = name.IndexOf('/');
            return slash > 0 && slash < name.Length - 1 ? (name.Substring(0, slash), name.Substring(slash + 1)) : (null, null);
        }

        private static string Text(JsonElement? args, string key)
            => args is { } a && a.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(v.GetString())
                ? v.GetString()
                : null;

        private static string Command(JsonElement? args)
        {
            if (args is not { } a || !a.TryGetProperty("command", out var c)) return string.Empty;
            // Codex manda il comando come elenco di parole.
            if (c.ValueKind == JsonValueKind.Array) return string.Join(" ", c.EnumerateArray().Select(x => x.ValueKind == JsonValueKind.String ? x.GetString() : x.GetRawText()));
            return c.ValueKind == JsonValueKind.String ? c.GetString() : string.Empty;
        }

        private static string Path(JsonElement? args, string workingDirectory)
        {
            var raw = Text(args, "path") ?? Text(args, "file_path") ?? Text(args, "filePath") ?? Text(args, "notebook_path") ?? Text(args, "dir_path");
            return raw == null ? null : Relative(raw, workingDirectory);
        }

        private static string In(string path) => path == null || path == "." ? "" : UiText.Say(" in ", " in ") + path;

        /// <summary>I file di una modifica che non ha un solo percorso: Codex (<c>changes[].path</c>) e le patch (<c>*** Update File: …</c>).</summary>
        private static List<string> ChangedFiles(JsonElement? args, string workingDirectory)
        {
            var files = new List<string>();
            if (args is not { } a) return files;
            if (a.TryGetProperty("changes", out var changes) && changes.ValueKind == JsonValueKind.Array)
                foreach (var change in changes.EnumerateArray())
                    if (change.ValueKind == JsonValueKind.Object && change.TryGetProperty("path", out var p) && p.ValueKind == JsonValueKind.String)
                        files.Add(Relative(p.GetString(), workingDirectory));
            var patch = Text(args, "patch") ?? Text(args, "input") ?? Text(args, "patchText");
            if (patch != null)
                foreach (var line in patch.Split('\n'))
                {
                    var t = line.Trim();
                    foreach (var marker in new[] { "*** Update File:", "*** Add File:", "*** Delete File:" })
                        if (t.StartsWith(marker, StringComparison.Ordinal)) files.Add(Relative(t.Substring(marker.Length).Trim(), workingDirectory));
                }
            return files.Distinct().ToList();
        }

        /// <summary>Per uno strumento sconosciuto: l'argomento che dice su che cosa lavora, come <see cref="AgentToolLine"/>.</summary>
        private static string Subject(JsonElement? args, string workingDirectory)
        {
            var path = Path(args, workingDirectory);
            if (path != null) return path;
            foreach (var key in new[] { "command", "pattern", "query", "url", "name" })
                if (Text(args, key) is { } v) return Short(v, AgentToolLine.MaxArgumentChars);
            return null;
        }

        /// <summary>Un percorso dentro la cartella di lavoro si legge meglio relativo a lei, con le barre «/»; fuori resta com'è.</summary>
        internal static string Relative(string path, string workingDirectory)
        {
            if (string.IsNullOrWhiteSpace(path)) return path;
            if (string.IsNullOrWhiteSpace(workingDirectory) || !System.IO.Path.IsPathRooted(path)) return path.Replace('\\', '/');
            try
            {
                var relative = System.IO.Path.GetRelativePath(workingDirectory, path);
                if (relative.StartsWith("..", StringComparison.Ordinal) || System.IO.Path.IsPathRooted(relative)) return path;
                return relative.Replace('\\', '/');
            }
            catch (ArgumentException)
            {
                return path;
            }
        }

        private static string Short(string text, int max)
        {
            var t = (text ?? string.Empty).Trim();
            var newline = t.IndexOf('\n');
            if (newline >= 0) t = t.Substring(0, newline).TrimEnd() + " …";
            return t.Length <= max ? t : t.Substring(0, max) + "…";
        }
    }
}
