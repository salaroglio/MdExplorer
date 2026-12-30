using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using LibGit2Sharp;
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
        private readonly SemaphoreSlim _one = new(1, 1);

        /// <param name="draw">L'SVG di un diagramma PlantUML.</param>
        public ProcessVerificationService(LeanRunner lean, Func<string, Task<byte[]>> draw) { _lean = lean; _draw = draw; }

        public string MissingLean() => _lean.Missing();

        /// <exception cref="InvalidDataException">Il file degli esiti non si legge: non lo si riscrive sopra.</exception>
        public Task<VerificationPage> VerifyAsync(string path, CancellationToken ct) => Change(path, async (document, record) =>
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
            var page = await Change(path, (document, record) =>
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

        private Task<VerificationPage> Change(string path, Func<VerificationDocument, VerificationRecord, Task> change, CancellationToken ct)
            => Change(path, async (d, r) => { await change(d, r); return true; }, ct);

        private async Task<VerificationPage> Change(string path, Func<VerificationDocument, VerificationRecord, Task<bool>> change, CancellationToken ct)
        {
            await _one.WaitAsync(ct);
            try
            {
                var document = VerificationDocument.Parse(await File.ReadAllTextAsync(path, ct));
                var record = VerificationRecord.Load(path);
                if (await change(document, record)) record.Save(path);
                var view = new VerificationView(path, buttons: true);
                return new VerificationPage(document.Sections.Select(view.Bar).ToList(), document.Sections.SelectMany(s => s.Blocks.Select(b => view.Row(s, b))).ToList());
            }
            finally { _one.Release(); }
        }

        /// <summary>Che cosa non torna fra il diagramma letto e quello disegnato; null = le stesse frecce.</summary>
        private async Task<string> DrawnOtherwise(VerificationSection section, CancellationToken ct)
        {
            // PlantUML conta le righe da «@startuml»: si legge lo stesso testo che gli si dà.
            var source = section.Diagram.TrimStart();
            var first = section.Line + section.Diagram.Take(section.Diagram.Length - source.Length).Count(c => c == '\n');
            source = source.TrimEnd() + "\n";
            string svg;
            try { svg = Encoding.UTF8.GetString(await _draw(source)); }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                return UiText.Say($"PlantUML non ha disegnato il diagramma, e senza disegno non si può controllare di averlo letto bene: {ex.Message}", $"PlantUML did not draw the diagram, and without the drawing there is no way to check that it was read correctly: {ex.Message}");
            }
            try
            {
                var differences = DrawnArrows.Differences(StateDiagramParser.Parse(source).Diagram, svg);
                return differences.Count == 0 ? null
                    : UiText.Say("il diagramma letto non è quello disegnato: è un difetto di MdExplorer, da segnalare. ", "the diagram as read is not the one drawn: this is a defect of MdExplorer, please report it. ")
                      + string.Join("; ", differences.Select(d => UiText.Say($"riga {d.Line + first - 1}: ", $"line {d.Line + first - 1}: ") + d.Message));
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
