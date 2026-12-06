using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MdExplorer.Abstractions.Entities.UserDB;
using MdExplorer.Features.Agents;
using Microsoft.Extensions.Logging;

namespace MdExplorer.Services.AgentRun
{
    /// <summary>
    /// D18 (sprint 2026-12-04-Ramo-Del-Workflow, F4e): le correzioni non si perdono in silenzio. Una consegna di un giro che si
    /// chiude senza autorizzazione porta con sé le modifiche fatte nel suo ramo, anche le correzioni della persona a schede,
    /// skill, responsabilità e workflow: il passo, se riparte, riparte da un ramo nuovo. Prima di chiudere, la persona sceglie
    /// che cosa portare nel ramo in cui la consegna sarebbe entrata; quello che resta fuori lo dice un avviso.
    /// </summary>
    public partial class AgentWorkflowExecutor
    {
        public bool IsRoundDelivery(AgentMergeRequest request)
            => request != null && LinkOfRun(request.ProjectPath, request.RunId) != null;

        public RoundStructure DeliveryStructure(AgentMergeRequest request, IReadOnlyCollection<string> extra = null)
            => DeliveryStructureAt(request, extra, out _, out _, out _);

        public string DeliveryStructureDiff(AgentMergeRequest request, string path)
        {
            var clean = (path ?? "").Replace('\\', '/').TrimStart('/');
            var structure = DeliveryStructureAt(request, new[] { clean }, out var tip, out var targetTip, out var prefix);
            var diff = Git(request.ProjectPath, "diff", "--no-color", "--no-renames", targetTip, tip, "--", prefix + clean);
            if (diff.Code != 0) throw new InvalidOperationException(Say($"Le differenze di {clean} non si leggono: {diff.Err.Trim()}", $"The differences of {clean} cannot be read: {diff.Err.Trim()}"));
            return diff.Out;
        }

        public async Task<StructureCarried> CarryFromDeliveryAsync(AgentMergeRequest request, IReadOnlyList<StructureChoice> choices, CancellationToken ct = default)
        {
            if (choices == null || choices.Count == 0)
                throw new InvalidOperationException(Say("Non hai scelto nessun file da portare.", "You have not chosen any file to bring."));
            var notYours = NotYours(request);
            if (notYours != null) throw new InvalidOperationException(notYours);
            var paths = choices.Select(c => (c.Path ?? "").Replace('\\', '/').TrimStart('/')).ToList();
            var structure = DeliveryStructureAt(request, paths, out var tip, out var targetTip, out var prefix);
            return await CarryBetweenAsync(request.ProjectPath, $"dalla consegna di {request.AgentName} ({structure.Branch})", structure, choices, paths, tip, targetTip, prefix, ct);
        }

        private RoundStructure DeliveryStructureAt(AgentMergeRequest request, IReadOnlyCollection<string> extra, out string tip, out string targetTip, out string prefix)
        {
            if (request == null) throw new InvalidOperationException(Say("La consegna non c'è.", "The delivery does not exist."));
            if (request.Status != AgentMergeRequest.StatusEnum.Pending)
                throw new InvalidOperationException(Say("La consegna è già decisa: le sue correzioni non si portano più da qui.", "The delivery has already been decided: its corrections can no longer be brought from here."));
            var link = LinkOfRun(request.ProjectPath, request.RunId)
                ?? throw new InvalidOperationException(Say("La consegna non è di un passo di un giro.", "The delivery is not a step of a round."));
            var (branch, into, problem) = DeliveryBranches(request);
            if (problem != null) throw new InvalidOperationException(problem);
            var structure = StructureBetween(request.ProjectPath, branch, into, extra, out tip, out targetTip, out prefix);
            return new RoundStructure { Round = link.RoundId, Branch = branch, BaseBranch = into, Target = into, Files = structure.Files };
        }

        /// <summary>Il ramo della consegna e quello in cui sarebbe entrata; il perché se uno dei due manca.</summary>
        private static (string Branch, string Into, string Problem) DeliveryBranches(AgentMergeRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.PublishedBranch))
                return (null, null, Say("La consegna non è pubblicata su origin.", "The delivery is not published on origin."));
            if (string.IsNullOrWhiteSpace(request.BaseBranch))
                return (null, null, Say("La consegna è nata prima del 04/12/2026: non ricorda in quale ramo sarebbe entrata.", "The delivery was created before 04/12/2026: it does not remember which branch it would have gone into."));
            return (request.PublishedBranch, request.BaseBranch, null);
        }

        /// <summary>
        /// Una consegna di un giro si è chiusa senza entrare: se nel suo ramo restano file del workflow cambiati, un avviso dice quali.
        /// </summary>
        private void TellLostCorrections(AgentMergeRequest request)
        {
            var link = request == null ? null : LinkOfRun(request.ProjectPath, request.RunId);
            if (link == null) return;
            var step = StepLabel(request.ProjectPath, link.RoundId, link.Step) ?? link.Step;
            var (branch, into, problem) = DeliveryBranches(request);
            string body;
            if (problem != null)
                body = AgentTexts.Pick(_language.Current,
                    $"[INFO] Consegna di «{request.AgentName}» (passo «{step}») chiusa: non so se c'erano correzioni da salvare. {problem}",
                    $"[INFO] Delivery of «{request.AgentName}» (step «{step}») closed: I cannot tell whether there were corrections to save. {problem}");
            else
            {
                IReadOnlyList<string> lost;
                try { lost = StructureBetween(request.ProjectPath, branch, into, null, out _, out _, out _).Files.Select(f => f.Path).ToList(); }
                catch (InvalidOperationException ex)
                {
                    TellUser(request.ProjectPath, AgentTexts.PersonStepSender, AgentTexts.Pick(_language.Current,
                        $"[INFO] Consegna di «{request.AgentName}» (passo «{step}») chiusa: non ho potuto controllare se c'erano correzioni da salvare. {ex.Message}",
                        $"[INFO] Delivery of «{request.AgentName}» (step «{step}») closed: I could not check whether there were corrections to save. {ex.Message}"));
                    return;
                }
                if (lost.Count == 0) return;
                body = AgentTexts.Pick(_language.Current,
                    $"[INFO] Consegna di «{request.AgentName}» (passo «{step}») chiusa: queste correzioni non sono entrate in «{into}»: {string.Join(", ", lost)}.",
                    $"[INFO] Delivery of «{request.AgentName}» (step «{step}») closed: these corrections did not go into «{into}»: {string.Join(", ", lost)}.");
            }
            TellUser(request.ProjectPath, AgentTexts.PersonStepSender, body);
            _logger.LogInformation("[Workflow] giro {Round}: consegna di {Agent} chiusa, avviso delle correzioni non salvate", link.RoundId, request.AgentName);
        }

        /// <summary>Le correzioni del ramo del giro che non sono nel ramo di partenza: si perdono con l'annullamento.</summary>
        private string LostWithRoundBranch(string projectPath, string branch, string into)
        {
            try
            {
                var lost = StructureBetween(projectPath, branch, into, null, out _, out _, out _).Files.Select(f => f.Path).ToList();
                return lost.Count == 0 ? null : AgentTexts.Pick(_language.Current,
                    $" Queste correzioni non sono entrate in «{into}»: {string.Join(", ", lost)}.",
                    $" These corrections did not go into «{into}»: {string.Join(", ", lost)}.");
            }
            catch (InvalidOperationException ex)
            {
                return AgentTexts.Pick(_language.Current,
                    $" Non ho potuto controllare se c'erano correzioni da salvare: {ex.Message}",
                    $" I could not check whether there were corrections to save: {ex.Message}");
            }
        }

        public async Task<StructureCarried> CarryBeforeCancelAsync(string projectPath, string roundId, IReadOnlyList<StructureChoice> choices, CancellationToken ct = default)
        {
            CancelCheck(projectPath, roundId);
            return await CarryStructureAsync(projectPath, roundId, null, choices, ct);
        }
    }
}
