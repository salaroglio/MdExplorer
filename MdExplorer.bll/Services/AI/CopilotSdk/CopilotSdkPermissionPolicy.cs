using System.Collections.Generic;
using System.Linq;
using System;
using System.IO;
using Microsoft.Copilot;

namespace MdExplorer.Features.Services.AI.CopilotSdk
{
    /// <summary>
    /// What the chat lets Copilot do without asking, on the SDK transport.
    ///
    /// <para>
    /// The SDK approves NOTHING on its own: a session without a permission handler has every tool
    /// call refused, and Copilot answers "I cannot read the file, access was denied" — measured
    /// 10/09/2026 on a file inside the project. The ACP transport never met the problem because
    /// the CLI was started with <c>--allow-all-tools</c> and approved by itself.
    /// </para>
    ///
    /// <para>
    /// The policy reproduces that flag, and deliberately goes no further: tools run freely, but
    /// reading and writing stay inside the project, as with <c>--allow-all-tools</c>, which does
    /// NOT disable the CLI's path check (that is <c>--allow-all-paths</c>). URLs and extension
    /// management are refused: under ACP they would have been asked for, left unanswered, and the
    /// turn would have hung — refusing with a reason is strictly better than that, and granting
    /// them would widen what the chat could do compared to before. Changing the security posture
    /// is a decision for its own sake, not a side effect of changing transport.
    /// </para>
    /// </summary>
    public static class CopilotSdkPermissionPolicy
    {
        public readonly struct Verdict
        {
            public Verdict(bool approved, string what, string reason)
            {
                Approved = approved; What = what; Reason = reason;
            }

            public bool Approved { get; }

            /// <summary>What was asked, in words fit for a log line.</summary>
            public string What { get; }

            /// <summary>Why it was refused; null when approved.</summary>
            public string Reason { get; }
        }

        /// <summary>
        /// The same policy, with the restrictions of an e2e test session on top (F4c): no shell (D29)
        /// and no reading of the credentials and secrets files. Everything else as <see cref="Decide(PermissionRequest, string)"/>.
        /// </summary>
        public static Verdict Decide(PermissionRequest request, string workingDirectory, CopilotChat.CopilotSessionProfile profile,
            IReadOnlyList<string> extraRoots = null, bool allowWeb = false)
        {
            if (profile != null)
            {
                if (profile.DenyShell && request is PermissionRequestShell shell)
                    return new Verdict(false, "eseguire: " + shell.FullCommandText,
                        profile.DenyReason ?? MdExplorer.Features.Services.UiText.Say("durante i test e2e la shell è disattivata, per proteggere le credenziali", "during e2e tests the shell is disabled, to protect the credentials"));
                if (profile.DenyWrite && request is PermissionRequestWrite anyWrite)
                    return new Verdict(false, "scrivere " + anyWrite.FileName,
                        profile.DenyReason ?? MdExplorer.Features.Services.UiText.Say("questa sessione è in sola lettura", "this session is read-only"));
                if (profile.DenyRead && request is PermissionRequestRead anyRead)
                    return new Verdict(false, "leggere " + anyRead.Path,
                        profile.DenyReason ?? MdExplorer.Features.Services.UiText.Say("in questa sessione non si leggono file: quello che serve è nella richiesta", "in this session no file is read: what is needed is in the request"));
                if (request is PermissionRequestRead read && IsDenied(read.Path, workingDirectory, profile))
                    return new Verdict(false, "leggere " + read.Path,
                        MdExplorer.Features.Services.UiText.Say("è un file di credenziali: durante i test e2e le usa solo il server Playwright", "it is a credentials file: during e2e tests only the Playwright server uses it"));
                if (request is PermissionRequestMcp tool && profile.DeniedMcpTools.Any(d =>
                        string.Equals(d, tool.ToolName, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(d, tool.ServerName + "/" + tool.ToolName, StringComparison.OrdinalIgnoreCase)))
                    return new Verdict(false, $"usare lo strumento MCP {tool.ServerName}/{tool.ToolName}",
                        MdExplorer.Features.Services.UiText.Say("durante i test e2e questo strumento è vietato: può leggere le credenziali aggirando i divieti", "during e2e tests this tool is forbidden: it could read the credentials and get around the bans"));
                if (request is PermissionRequestWrite write && IsProtected(write.FileName, workingDirectory, profile))
                    return new Verdict(false, "scrivere " + write.FileName,
                        MdExplorer.Features.Services.UiText.Say("durante i test e2e la configurazione degli agenti non si modifica", "during e2e tests the agents configuration is not changed"));
            }
            // Un profilo e2e il web non lo apre mai, qualunque sia la scelta del progetto.
            return Decide(request, workingDirectory, extraRoots, allowWeb && profile == null);
        }

        private static string Full(string path, string workingDirectory) =>
            Path.GetFullPath(Path.IsPathRooted(path) || string.IsNullOrWhiteSpace(workingDirectory) ? path : Path.Combine(workingDirectory, path));

        private static bool IsDenied(string path, string workingDirectory, CopilotChat.CopilotSessionProfile profile)
        {
            if (string.IsNullOrWhiteSpace(path)) return false;
            var full = Full(path, workingDirectory);
            if (profile.DeniedReadPaths.Any(d => string.Equals(full, Path.GetFullPath(d), StringComparison.OrdinalIgnoreCase))) return true;
            var name = Path.GetFileName(full);
            return profile.DeniedReadNames.Any(pattern => System.Text.RegularExpressions.Regex.IsMatch(name,
                "^" + System.Text.RegularExpressions.Regex.Escape(pattern).Replace("\\*", ".*") + "$",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase));
        }

        private static bool IsProtected(string path, string workingDirectory, CopilotChat.CopilotSessionProfile profile)
        {
            if (string.IsNullOrWhiteSpace(path) || string.IsNullOrWhiteSpace(workingDirectory)) return false;
            var relative = Path.GetRelativePath(Path.GetFullPath(workingDirectory), Full(path, workingDirectory)).Replace('\\', '/');
            var name = Path.GetFileName(relative);
            return profile.DeniedWritePaths.Any(p => p.EndsWith("/", StringComparison.Ordinal)
                ? relative.StartsWith(p, StringComparison.OrdinalIgnoreCase)
                // A file entry protects that name wherever it is: CLAUDE.md, AGENTS.md are read in every folder.
                : string.Equals(relative, p, StringComparison.OrdinalIgnoreCase) || string.Equals(name, p, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// I comandi che raggiungono un server da soli: nella chat di MDE i file delle radici remote passano SOLO da MDE
        /// Remote (remote_edit, remote_write), che tiene la codifica dell'estensione. Lo stesso elenco va a Copilot CLI come
        /// <c>--deny-tool=shell(…)</c> sul trasporto ACP (<see cref="DeniedShellRules"/>), dove decide il CLI.
        /// </summary>
        public static IReadOnlyList<string> RemoteCopyCommands => MdExplorer.Features.Services.AI.RemoteCopyShellRules.Commands;

        /// <summary>Le regole <c>--deny-tool</c> per Copilot CLI: provato dal vivo (1.0.114), blocca anche «echo ciao &amp;&amp; ssh -V».</summary>
        public static IEnumerable<string> DeniedShellRules => MdExplorer.Features.Services.AI.RemoteCopyShellRules.Copilot;

        // Un comando in posizione di comando: a inizio riga o dopo ; & | ( ` $( , con davanti sudo, env, VAR=… o un percorso.
        private static readonly System.Text.RegularExpressions.Regex RemoteCopyInText = new(
            @"(?:^|[;&|\n(`]|\$\()\s*(?:(?:sudo|env|exec|command|nohup)\s+|\w+=\S*\s+)*(?:""?[^\s""]*[/\\])?(ssh|scp|sftp|rsync)(?:\.exe)?""?(?=\s|$|[;&|)])",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Compiled);

        /// <summary>Il comando ssh/scp/sftp/rsync che la riga lancia, o null: dai comandi scomposti dal CLI, poi dal testo.</summary>
        public static string RemoteCopyCommand(PermissionRequestShell shell)
        {
            foreach (var command in shell.Commands ?? Array.Empty<PermissionRequestShellCommand>())
            {
                var first = (command?.Identifier ?? "").Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "";
                var name = Path.GetFileNameWithoutExtension(first.Trim('"', '\''));
                var hit = RemoteCopyCommands.FirstOrDefault(c => string.Equals(c, name, StringComparison.OrdinalIgnoreCase));
                if (hit != null) return hit;
            }
            var match = RemoteCopyInText.Match(shell.FullCommandText ?? "");
            return match.Success ? match.Groups[1].Value.ToLowerInvariant() : null;
        }

        /// <summary>Perché una scrittura nativa su una radice è rifiutata, e che cosa usare: lo legge il modello.</summary>
        public static string RootWriteReason => MdExplorer.Features.Services.UiText.Say(
            "è un file di una radice di codice: nella chat di MDE si modifica solo con remote_edit o remote_write (percorso @alias/…), che lo scrivono e ne tengono l'originale, così l'utente rivede e può annullare ogni pezzo",
            "it is a file of a code root: in the MDE chat it is changed only with remote_edit or remote_write (path @alias/…), which write it and keep the original, so the user reviews and can undo each piece");

        private static string RemoteCopyReason(string command) => MdExplorer.Features.Services.UiText.Say(
            $"nella chat di MDE «{command}» non si usa: i file di una radice remota si leggono e si scrivono con remote_read, remote_edit e remote_write, che passano da MDE Remote e tengono la codifica della radice (CP-850…)",
            $"«{command}» is not used in the MDE chat: the files of a remote root are read and written with remote_read, remote_edit and remote_write, which go through MDE Remote and keep the root's encoding (CP-850…)");

        /// <param name="extraRoots">Le radici di codice esterne collegate del progetto (radici esterne F3, R3): dentro, MarkAgent
        /// legge e scrive come nel progetto. Il resto fuori resta negato.</param>
        /// <param name="allowWeb">L'utente ha acceso «Consenti alla chat l'accesso al web» per questo progetto
        /// (<c>Project.ChatWebAccessEnabled</c>): le richieste di indirizzo web sono approvate. Spento = negate, come prima.</param>
        public static Verdict Decide(PermissionRequest request, string workingDirectory, IReadOnlyList<string> extraRoots = null, bool allowWeb = false)
        {
            switch (request)
            {
                case PermissionRequestRead read:
                    return InsideProject(read.Path, workingDirectory, "leggere", extraRoots);

                case PermissionRequestWrite write:
                    return InsideProject(write.FileName, workingDirectory, "scrivere", extraRoots);

                case PermissionRequestShell shell:
                    // Un file di una radice remota scritto con ssh/scp salta MDE Remote, e con lui la codifica della radice
                    // (26/11/2026: un .bs CP-850 riscritto in UTF-8 da Copilot, e nessuno se n'è accorto).
                    if (RemoteCopyCommand(shell) is { } remote)
                        return new Verdict(false, "eseguire: " + shell.FullCommandText, RemoteCopyReason(remote));
                    // --allow-all-tools approved shell commands, and the ACP chat relied on it.
                    return new Verdict(true, "eseguire: " + shell.FullCommandText, null);

                case PermissionRequestMcp mcp:
                    return new Verdict(true, $"usare lo strumento MCP {mcp.ServerName}/{mcp.ToolName}", null);

                case PermissionRequestCustomTool tool:
                    return new Verdict(true, "usare lo strumento " + tool.ToolName, null);

                case PermissionRequestMemory memory:
                    return new Verdict(true, "usare la memoria dell'agente", null);

                case PermissionRequestUrl url:
                    return allowWeb
                        ? new Verdict(true, "aprire " + url.Url, null)
                        : new Verdict(false, "aprire " + url.Url,
                            MdExplorer.Features.Services.UiText.Say("in questo progetto la chat non ha l'accesso al web: si accende dalla rotella di MarkAgent, «Consenti alla chat l'accesso al web»",
                                "in this project the chat has no web access: turn it on from the MarkAgent gear, «Allow the chat to access the web»"));

                default:
                    return new Verdict(false, "richiesta di tipo " + (request?.Kind ?? "sconosciuto"),
                        MdExplorer.Features.Services.UiText.Say("la chat di MDE non autorizza questo tipo di richiesta", "the MDE chat does not allow this kind of request"));
            }
        }

        /// <summary>
        /// Same containment rule as the include commands: the path is resolved against the
        /// project, and anything landing outside it is refused. The trailing separator keeps a
        /// sibling folder whose name merely starts like the project's out.
        /// </summary>
        private static Verdict InsideProject(string path, string workingDirectory, string verb, IReadOnlyList<string> extraRoots = null)
        {
            var what = $"{verb} {path}";

            if (string.IsNullOrWhiteSpace(path))
                return new Verdict(false, what, MdExplorer.Features.Services.UiText.Say("percorso vuoto", "empty path"));
            if (string.IsNullOrWhiteSpace(workingDirectory))
                return new Verdict(false, what, MdExplorer.Features.Services.UiText.Say("la sessione non ha una cartella di progetto", "the session has no project folder"));

            var root = Path.GetFullPath(workingDirectory);
            var rootWithSeparator = root.EndsWith(Path.DirectorySeparatorChar) ? root : root + Path.DirectorySeparatorChar;
            var full = Path.GetFullPath(Path.IsPathRooted(path) ? path : Path.Combine(root, path));

            var inside = full.StartsWith(rootWithSeparator, StringComparison.OrdinalIgnoreCase)
                         || string.Equals(full, root, StringComparison.OrdinalIgnoreCase);

            if (!inside && extraRoots != null && extraRoots.Any(r => MdExplorer.Features.Utilities.PathContainment.IsInside(r, full)))
                // Le radici si leggono; si scrivono solo con remote_edit/remote_write, che ne tengono l'originale per la revisione
                // (sprint 2026-11-27-Modifiche-Da-Approvare-Sulle-Radici, D4).
                return verb == "scrivere"
                    ? new Verdict(false, what, RootWriteReason)
                    : new Verdict(true, what + " (radice di codice esterna collegata)", null);

            return inside
                ? new Verdict(true, what, null)
                : new Verdict(false, what, MdExplorer.Features.Services.UiText.Say("è fuori dalla cartella del progetto e dalle radici di codice collegate", "it is outside the project folder and the linked code roots"));
        }
    }
}
