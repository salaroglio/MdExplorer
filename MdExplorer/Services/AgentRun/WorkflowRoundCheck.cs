using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using MdExplorer.Features.Agents.Workflow;
using MdExplorer.Features.Agents.Workflow.Lean;
using MdExplorer.Features.Services;
using MdExplorer.Services.Lean;
using Microsoft.Extensions.Logging;

namespace MdExplorer.Services.AgentRun
{
    /// <summary>L'esito della prova dei giri. <see cref="Checked"/> falso = non fatta, e <see cref="Reason"/> dice perché.</summary>
    public sealed record WorkflowRoundCheckResult(bool Checked, string Reason, IReadOnlyList<WorkflowIssue> Issues)
    {
        public static WorkflowRoundCheckResult Not(string reason) => new(false, reason, Array.Empty<WorkflowIssue>());
    }

    /// <summary>
    /// Prova con Lean tutti i giri possibili di un workflow che ha già superato il controllo. Lean può eseguire comandi: gira
    /// solo isolato, senza rete, su un testo che scrive MDE. Una prova non riuscita si dice, non passa per «tutto a posto».
    /// </summary>
    public sealed class WorkflowRoundCheck
    {
        private readonly LeanRunner _lean;
        private readonly ILogger<WorkflowRoundCheck> _logger;

        public WorkflowRoundCheck(LeanRunner lean, ILogger<WorkflowRoundCheck> logger) { _lean = lean; _logger = logger; }

        public async Task<WorkflowRoundCheckResult> CheckAsync(WorkflowCheckResult check, CancellationToken ct = default)
        {
            if (!check.IsValid || check.Descriptor?.Cards == null)
                return WorkflowRoundCheckResult.Not(UiText.Say("prima si correggono gli errori", "fix the errors first"));
            try
            {
                if (_lean.Missing() is { } missing) return WorkflowRoundCheckResult.Not(missing);
                var run = await _lean.RunAsync(WorkflowToLean.Program(check.Descriptor), ct);
                return run.Done ? new WorkflowRoundCheckResult(true, null, WorkflowRoundProblems.Read(check.Descriptor, run.Output)) : WorkflowRoundCheckResult.Not(run.Reason);
            }
            catch (InvalidOperationException ex)
            {
                _logger.LogWarning("[Workflow] prova dei giri non riuscita: {Reason}", ex.Message);
                return WorkflowRoundCheckResult.Not(ex.Message);
            }
        }
    }
}
