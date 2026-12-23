using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace MdExplorer.Features.Agents
{
    /// <summary>
    /// Che cosa è andato storto in un turno, per il log e quindi per «Invia diagnostica» (23/12/2026): solo fatti tecnici.
    /// Gli errori diventano categorie fisse e codici; nomi, percorsi, comandi e testi dell'agente non entrano mai, perché
    /// parlano dei documenti di chi lavora. Il testo intero resta nel diario del turno, su quel computer.
    /// </summary>
    public static class AgentTurnTechnicalSummary
    {
        public const string Unclassified = "non-classificato";
        private const RegexOptions Opt = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled;

        private static readonly (string Code, Regex Pattern)[] Causes =
        {
            ("skill-mancante", new Regex(@"skill\W.{0,60}(not found|unknown|non (esiste|trovat|disponibil|presente))|(unknown|missing) skill|manca la skill", Opt)),
            ("comando-non-trovato", new Regex(@"command not found|is not recognized as|CommandNotFoundException|comando non (trovato|riconosciuto)|non è riconosciuto come", Opt)),
            ("strumento-non-disponibile", new Regex(@"(tool|strumento)\W.{0,60}(not (found|available|allowed)|unknown|does not exist|non (è )?(disponibile|consentito|esiste))|unknown tool|no such tool", Opt)),
            ("file-non-trovato", new Regex(@"ENOENT|no such file|(file|path|directory|folder|document)\b.{0,200}(not found|does(n't| not) exist)|(could not|cannot|can't) find (the |a )?(file|path|document)|(file|percorso|cartella|documento)\b.{0,200}non (è stat[oa] )?(esist|trovat|presente)|non (trovo|esiste|è presente) (il|la|un|una|alcun|nessun)? ?(file|percorso|cartella|documento)|manca(no)? (il|i|la|un|una) (file|documento|documenti|cartella)", Opt)),
            ("permesso-negato", new Regex(@"EACCES|EPERM|permission denied|access (is |to .{0,200} is )?denied|accesso negato|permess[oi] negat|not permitted|unauthorizedaccess|rejected by (the )?(user|policy)", Opt)),
            ("autenticazione", new Regex(@"\b401\b|unauthorized|authentication (failed|required)|not logged in|login required|autenticazione|token (assente|scaduto|non valido|expired|invalid)", Opt)),
            ("limite-di-utilizzo", new Regex(@"\b429\b|rate.?limit|quota (exceeded|esaurita)|too many requests", Opt)),
            ("contesto-troppo-lungo", new Regex(@"context (length|window)|too many tokens|prompt is too long|(file|content|output).{0,40}(too large|exceeds)|troppo (lungo|grande)", Opt)),
            ("rete", new Regex(@"ENOTFOUND|ECONNREFUSED|ECONNRESET|could not resolve host|network (error|is unreachable)|connection (refused|reset)|errore di rete", Opt)),
            ("tempo-scaduto", new Regex(@"ETIMEDOUT|timed? ?out|tempo scaduto", Opt)),
            ("formato-non-leggibile", new Regex(@"binary file|unsupported (file|format|media)|invalid (json|yaml|encoding)|formato non (supportato|leggibile|valido)|non è leggibile|non leggibile", Opt)),
            ("parametro-non-valido", new Regex(@"(invalid|missing|required) (argument|parameter|input|value)|(parameter|argument).{0,40}(required|missing|invalid)|parametro.{0,60}(mancante|non valid|obbligatori)|manca(no)? (il|i) (parametro|parametri)", Opt)),
            ("modifica-non-applicata", new Regex(@"no match(es)? found|old_(string|str).{0,40}not found|patch (failed|does not apply)", Opt)),
        };

        // Codici senza contenuto: aiutano quando la categoria non basta.
        private static readonly Regex Codes = new Regex(@"\bE[A-Z]{4,14}\b(?=[:\s,]|$)|\b0x[0-9A-Fa-f]{8}\b|\bexit(ed)?( with)?( code)?[ :=]+-?\d{1,10}\b|\bHTTP[ /:]*[1-5]\d\d\b", RegexOptions.CultureInvariant | RegexOptions.Compiled);
        private static readonly HashSet<string> Errno = new(StringComparer.Ordinal)
        {
            "ENOENT", "EACCES", "EPERM", "EEXIST", "EISDIR", "ENOTDIR", "ENOTEMPTY", "EBUSY", "EMFILE", "ENOSPC", "EINVAL", "EPIPE",
            "ENOTFOUND", "ECONNREFUSED", "ECONNRESET", "ETIMEDOUT", "ENAMETOOLONG", "EROFS",
        };
        private static readonly HashSet<string> Groups = new(StringComparer.Ordinal)
        {
            AgentToolPhrase.GroupRead, AgentToolPhrase.GroupList, AgentToolPhrase.GroupSearch, AgentToolPhrase.GroupCreate, AgentToolPhrase.GroupEdit,
            AgentToolPhrase.GroupShell, AgentToolPhrase.GroupWeb, AgentToolPhrase.GroupAgent, AgentToolPhrase.GroupPlan, AgentToolPhrase.GroupTool,
        };

        /// <summary>Le categorie riconosciute in un testo; vuoto = nessuna. Non torna mai pezzi del testo.</summary>
        public static IReadOnlyList<string> Classify(string text)
            => string.IsNullOrWhiteSpace(text) ? Array.Empty<string>() : Causes.Where(c => c.Pattern.IsMatch(text)).Select(c => c.Code).ToList();

        private static string Cause(string detail)
        {
            var causes = Classify(detail);
            var name = causes.Count > 0 ? string.Join("+", causes) : string.IsNullOrWhiteSpace(detail) ? "senza-dettaglio" : Unclassified;
            var codes = string.IsNullOrEmpty(detail) ? new List<string>()
                : Codes.Matches(detail).Select(m => m.Value).Where(v => v[0] != 'E' || Errno.Contains(v)).Distinct().Take(3).ToList();
            return codes.Count == 0 ? name : name + " [" + string.Join(", ", codes) + "]";
        }

        /// <summary>I file citati nell'incarico: quanti ci sono dove l'agente lavora, quanti solo nel progetto, quanti in nessuno dei due.</summary>
        public sealed record CitedFiles(int InWorkFolder, int OnlyInProject, int Nowhere, IReadOnlyList<string> OnlyInProjectTypes);

        private static readonly Regex Token = new Regex(@"`(?<p>[^`\r\n]{3,260})`|""(?<p>[^""\r\n]{3,260})""|(?<p>[^\s`""'<>|*?(){}\[\],;]{3,260})", RegexOptions.CultureInvariant | RegexOptions.Compiled);
        private static readonly Regex HasExtension = new Regex(@"\.[A-Za-z][A-Za-z0-9]{0,7}$", RegexOptions.CultureInvariant | RegexOptions.Compiled);

        /// <summary>
        /// Da chiamare prima del turno. «Solo nel progetto» è il caso di un documento non ancora salvato in git: chi lancia lo
        /// vede, l'agente nella sua copia no.
        /// </summary>
        public static CitedFiles FilesIn(string prompt, string projectPath, string workFolder)
        {
            int here = 0, onlyProject = 0, nowhere = 0;
            var types = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (Match m in Token.Matches(prompt ?? string.Empty))
            {
                var path = m.Groups["p"].Value.Trim().TrimEnd('.', ':', '!').Replace('\\', '/');
                if (path.Contains("://") || path.IndexOfAny(new[] { '*', '?', '<', '>', '|', '{', '}' }) >= 0 || !HasExtension.IsMatch(path)) continue;
                var root = projectPath.Replace('\\', '/').TrimEnd('/') + "/";
                if (path.StartsWith(root, StringComparison.OrdinalIgnoreCase)) path = path.Substring(root.Length);
                if (path.StartsWith("./")) path = path.Substring(2);
                if (Path.IsPathRooted(path) || path.Split('/').Contains("..") || !seen.Add(path)) continue;
                if (File.Exists(Path.Combine(workFolder, path))) here++;
                else if (File.Exists(Path.Combine(projectPath, path))) { onlyProject++; types.Add(Path.GetExtension(path).ToLowerInvariant()); }
                else if (path.Contains('/')) nowhere++;
            }
            return new CitedFiles(here, onlyProject, nowhere, types.ToList());
        }

        /// <summary>Il riassunto del turno, su una riga.</summary>
        public static string Describe(AgentTurnDiaryView turn, CitedFiles files, bool ownCopy)
        {
            var tools = turn.Entries.Where(e => e.Kind == AgentTurnEvent.KindTool).ToList();
            var parts = new List<string>
            {
                "esito " + turn.Outcome,
                "durata " + (int)((turn.FinishedAtUtc ?? DateTime.UtcNow) - turn.StartedAtUtc).TotalSeconds + "s",
                "copia separata " + (ownCopy ? "sì" : "no"),
            };
            parts.Add(tools.Count == 0 ? "strumenti nessuno" : "strumenti " + string.Join(", ", tools.GroupBy(GroupOf).Select(g =>
            {
                var failed = g.Where(e => e.Status == AgentTurnEvent.StatusFailed).ToList();
                var open = g.Count(e => e.Status == AgentTurnEvent.StatusRunning);
                return g.Key + " " + g.Count()
                    + (failed.Count == 0 ? "" : " (falliti " + failed.Count + ": " + string.Join(", ", failed.GroupBy(e => Cause(e.Detail)).Select(c => c.Key + " x" + c.Count())) + ")")
                    + (open == 0 ? "" : " (senza esito " + open + ")");
            })));
            if (tools.Count > 0 && tools[^1].Status == AgentTurnEvent.StatusFailed)
                parts.Add("ultimo strumento fallito: " + GroupOf(tools[^1]) + ", " + Cause(tools[^1].Detail));
            var errors = turn.Entries.Where(e => e.Kind == AgentTurnEvent.KindError).Select(e => Cause(e.Text)).ToList();
            if (!string.IsNullOrWhiteSpace(turn.Diagnostic)) errors.Add(Cause(turn.Diagnostic));
            if (errors.Count > 0) parts.Add("errori del motore: " + string.Join(", ", errors.Distinct()));
            var said = turn.Entries.Where(e => e.Kind == AgentTurnEvent.KindMessage).SelectMany(e => Classify(e.Text)).Distinct().ToList();
            if (said.Count > 0) parts.Add("indizi nella risposta: " + string.Join(", ", said));
            if (files != null)
                parts.Add($"file citati nell'incarico: {files.InWorkFolder} presenti, {files.OnlyInProject} solo nel progetto e non nella copia dell'agente"
                    + (files.OnlyInProjectTypes.Count == 0 ? "" : " (" + string.Join(" ", files.OnlyInProjectTypes) + ")") + $", {files.Nowhere} inesistenti (anche file da creare)");
            if (turn.Truncated) parts.Add("diario incompleto");
            return string.Join("; ", parts);
        }

        private static string GroupOf(AgentTurnDiaryEntry e) => e.Group != null && Groups.Contains(e.Group) ? e.Group : "altro";
    }
}
