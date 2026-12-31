using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using LibGit2Sharp;
using MdExplorer.Abstractions.Models;
using MdExplorer.Features.Diagrams.States;
using MdExplorer.Features.Diagrams.States.Verification;
using MdExplorer.Features.Services;
using MdExplorer.Services.Lean;

namespace MdExplorer.Services.Verification
{
    /// <summary>I pezzi della pagina da ridisegnare: le barre dei diagrammi e le righe delle regole, nell'ordine del documento.</summary>
    public sealed record VerificationPage(IReadOnlyList<string> Bars, IReadOnlyList<string> Rows);

    /// <summary>
    /// «Verifica» e «Conferma» di un documento di verifica. Prima di Lean si confrontano le frecce lette con quelle che
    /// PlantUML ha disegnato: se non sono le stesse il difetto è nel nostro traduttore, e un esito non varrebbe niente.
    /// </summary>
    public sealed class ProcessVerificationService
    {
        private readonly LeanRunner _lean;
        private readonly Func<string, Task<byte[]>> _draw;
        private readonly TranslatorDoubts _doubts;
        private readonly SemaphoreSlim _one = new(1, 1);

        /// <param name="draw">L'SVG di un diagramma PlantUML.</param>
        public ProcessVerificationService(LeanRunner lean, Func<string, Task<byte[]>> draw, TranslatorDoubts doubts = null) { _lean = lean; _draw = draw; _doubts = doubts; }

        public string MissingLean() => _lean.Missing();

        /// <exception cref="InvalidDataException">Il file degli esiti non si legge: non lo si riscrive sopra.</exception>
        public Task<VerificationPage> VerifyAsync(string project, string path, CancellationToken ct) => Change(project, path, async (document, record) =>
        {
            foreach (var section in document.Sections.Where(s => s.Model != null))
            {
                var now = DateTime.UtcNow;
                VerificationRecord.Process Not(string reason) => new(now, reason, new());
                foreach (var block in section.Blocks) record.Outcomes.Remove(section.RulePrint(block));   // mai un esito di prima accanto a un «non si sa»

                if (await DrawnOtherwise(section, ct) is { } difference) { record.Processes[section.DiagramPrint] = Not(difference); continue; }
                var run = await _lean.RunAsync(ProcessToLean.Program(section.Model), ct);
                if (!run.Done) { record.Processes[section.DiagramPrint] = Not(run.Reason); continue; }

                var verdict = ProcessProblems.Read(section.Model, run.Output);
                record.Processes[section.DiagramPrint] = new(now, verdict.Checked ? null : verdict.Reason,
                    verdict.Problems.Select(p => new VerificationRecord.Problem(p.IsQuestion, p.Line, p.Message, p.Path)).ToList());
                foreach (var outcome in verdict.Rules)
                {
                    var block = section.Blocks.Single(b => b.Index == outcome.Rule.Line);
                    record.Outcomes[section.RulePrint(block)] = new(block.Rule, outcome.Verdict, outcome.Message, outcome.Path, now);
                }
            }
            record.Prune(document);
        }, ct);

        /// <returns>null se nel file quella regola non c'è più com'era quando la persona l'ha letta.</returns>
        public async Task<VerificationPage> ConfirmAsync(string project, string path, string confirmation, bool confirmed, CancellationToken ct)
        {
            var found = false;
            var page = await Change(project, path, (document, record) =>
            {
                var block = document.Blocks.FirstOrDefault(b => b.Confirmation == confirmation && b.Error == null);
                if (block == null) return Task.FromResult(false);
                found = true;
                if (confirmed) record.Confirmations[confirmation] = new(block.Rule, Person(project), DateTime.UtcNow);
                else record.Confirmations.Remove(confirmation);
                return Task.FromResult(true);
            }, ct);
            return found ? page : null;
        }

        private Task<VerificationPage> Change(string project, string path, Func<VerificationDocument, VerificationRecord, Task> change, CancellationToken ct)
            => Change(project, path, async (d, r) => { await change(d, r); return true; }, ct);

        private async Task<VerificationPage> Change(string project, string path, Func<VerificationDocument, VerificationRecord, Task<bool>> change, CancellationToken ct)
        {
            await _one.WaitAsync(ct);
            try
            {
                var document = await ReadAsync(project, path, ct);
                var record = VerificationRecord.Load(path);
                var changed = await change(document, record);
                ct.ThrowIfCancellationRequested();   // interrotto a metà: restano gli esiti di prima
                if (changed) record.Save(path);
                var view = new VerificationView(path, buttons: true);
                return new VerificationPage(document.Sections.Select(view.Bar).ToList(), document.Sections.SelectMany(s => s.Blocks.Select(b => view.Row(s, b))).ToList());
            }
            finally { _one.Release(); }
        }

        private static async Task<VerificationDocument> ReadAsync(string project, string path, CancellationToken ct)
            => VerificationDocument.Parse(await File.ReadAllTextAsync(path, ct), VerificationDocument.Reader(new RequestInfo { CurrentRoot = project, CurrentQueryRequest = Path.GetRelativePath(project, path), AbsolutePathFile = path }));

        // ── Per MarkAgent ────────────────────────────────────────────────────────

        /// <summary>Verifica e racconta tutto a MarkAgent: gli esiti, e il Lean da confrontare con il disegno.</summary>
        public async Task<object> ReportAsync(string project, string path, CancellationToken ct)
        {
            await VerifyAsync(project, path, ct);
            var (document, record, view) = (await ReadAsync(project, path, ct), VerificationRecord.Load(path), new VerificationView(path, buttons: false));
            return new
            {
                document = Path.GetRelativePath(project, path).Replace('\\', '/'),
                processes = document.Sections.Select(s =>
                {
                    var process = record.Processes.GetValueOrDefault(s.DiagramPrint);
                    return new
                    {
                        diagram = s.Index, inFile = s.Source ?? Path.GetFileName(path), firstLine = s.Line,
                        verified = s.Model != null && process is { Reason: null },
                        notVerifiedBecause = s.Model == null ? string.Join("; ", s.Errors.Select(e => s.At(e.Line, e.Message))) : process?.Reason,
                        problems = process?.Problems.Select(p => new { line = p.Line + s.Line - 1, isQuestion = p.Question, message = p.Message, path = p.Path }),
                        rules = s.Blocks.Select(b =>
                        {
                            var outcome = s.Model == null || b.Error != null ? null : record.Outcomes.GetValueOrDefault(s.RulePrint(b));
                            return new
                            {
                                line = b.Line, rule = b.Rule, error = b.Error, reads = b.Node == null ? null : ProcessRuleText.Of(b.Node), meaning = b.Meaning, sentence = b.Quote, sentenceNote = view.QuoteNote(b),
                                outcome = b.IsAssumption ? "assumption" : outcome == null ? "not verified" : outcome.Verdict.ToString().ToLowerInvariant(), outcome?.Message, outcome?.Path,
                                confirmedBy = record.Confirmations.GetValueOrDefault(b.Confirmation)?.By,
                            };
                        }),
                        lean = s.Model == null ? null : ProcessToLean.Question(s.Model),
                    };
                }),
            };
        }

        /// <summary>MarkAgent legge nel Lean una cosa diversa da quella disegnata: si annota, senza nomi, per la diagnostica.</summary>
        /// <param name="line">La riga del file in cui sta il diagramma.</param>
        /// <returns>null se annotato; altrimenti che cosa non va nella richiesta.</returns>
        public async Task<string> DoubtAsync(string project, string path, int diagram, int line, string kind, CancellationToken ct)
        {
            if (!TranslatorDoubts.Kinds.Contains(kind)) return $"kind: {string.Join(", ", TranslatorDoubts.Kinds)}";
            var section = (await ReadAsync(project, path, ct)).Sections.FirstOrDefault(s => s.Index == diagram && s.Model != null);
            if (section == null) return $"diagram {diagram}: not found, or not readable";
            var at = line - section.Line + 1;
            if (at < 1 || at > section.Diagram.Split('\n').Length) return $"line {line}: outside the diagram, which starts at line {section.Line}";
            _doubts?.Add("markagent", kind, section.Diagram, at);
            return null;
        }

        /// <summary>Che cosa non torna fra il diagramma letto e quello disegnato; null = le stesse frecce.</summary>
        private async Task<string> DrawnOtherwise(VerificationSection section, CancellationToken ct)
        {
            // PlantUML conta le righe da «@startuml»: si legge lo stesso testo che gli si dà.
            var source = section.Diagram.TrimStart();
            var first = section.Line + section.Diagram.Take(section.Diagram.Length - source.Length).Count(c => c == '\n');
            source = source.TrimEnd() + "\n";
            if (!source.StartsWith("@start", StringComparison.OrdinalIgnoreCase)) { source = "@startuml\n" + source + "@enduml\n"; first--; }   // PlantUML li aggiunge da sé
            string svg;
            try { svg = Encoding.UTF8.GetString(await _draw(source)); }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                return UiText.Say($"PlantUML non ha disegnato il diagramma, e senza disegno non si può controllare di averlo letto bene: {ex.Message}", $"PlantUML did not draw the diagram, and without the drawing there is no way to check that it was read correctly: {ex.Message}");
            }
            try
            {
                var differences = DrawnArrows.Differences(StateDiagramParser.Parse(source).Diagram, svg);
                foreach (var d in differences) _doubts?.Add("mdexplorer", "arrow", source, d.Line);
                return differences.Count == 0 ? null
                    : UiText.Say("il diagramma letto non è quello disegnato: è un difetto di MdExplorer, da segnalare. ", "the diagram as read is not the one drawn: this is a defect of MdExplorer, please report it. ")
                      + string.Join("; ", differences.Select(d => section.At(d.Line + first - 1, d.Message)));
            }
            catch (InvalidOperationException ex) { return ex.Message; }
        }

        private static string Person(string project)
        {
            var git = Repository.Discover(project);
            string name;
            if (git != null) { using var repository = new Repository(git); name = Of(repository.Config); }
            else { using var config = Configuration.BuildFrom(null); name = Of(config); }
            return string.IsNullOrEmpty(name) ? throw new InvalidOperationException(UiText.Say("per confermare serve il nome della persona in git (user.name)", "confirming needs the person's name in git (user.name)")) : name;

            static string Of(Configuration config) => config.Get<string>("user.name")?.Value?.Trim();
        }
    }
}
