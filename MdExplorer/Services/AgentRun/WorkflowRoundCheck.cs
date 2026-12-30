using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using MdExplorer.Features.Agents.Workflow;
using MdExplorer.Features.Agents.Workflow.Lean;
using MdExplorer.Features.Services;
using MdExplorer.Features.Services.Lean;
using MdExplorer.Services.Execution;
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
        private static readonly TimeSpan Limit = TimeSpan.FromSeconds(30);
        private readonly LeanToolchainStore _lean;
        private readonly IProcessSandbox _sandbox;
        private readonly ShellRunner _runner;
        private readonly ILogger<WorkflowRoundCheck> _logger;

        public WorkflowRoundCheck(LeanToolchainStore lean, IProcessSandbox sandbox, ShellRunner runner, ILogger<WorkflowRoundCheck> logger)
        {
            _lean = lean; _sandbox = sandbox; _runner = runner; _logger = logger;
        }

        public async Task<WorkflowRoundCheckResult> CheckAsync(WorkflowCheckResult check, CancellationToken ct = default)
        {
            if (!check.IsValid || check.Descriptor?.Cards == null)
                return WorkflowRoundCheckResult.Not(UiText.Say("prima si correggono gli errori", "fix the errors first"));
            if (_lean.Missing() is { } missing) return WorkflowRoundCheckResult.Not(missing);

            var folder = Path.Combine(_lean.RunFolder, Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(folder);
                var file = Path.Combine(folder, "workflow.lean");
                await File.WriteAllTextAsync(file, WorkflowToLean.Program(check.Descriptor), new UTF8Encoding(false), ct);
                var command = _sandbox.Wrap(new SandboxRequest(_lean.Program, new[] { "-j", "1", "-M", "2048", file }, folder, new Dictionary<string, string>(), Network: false));

                var (output, errors) = (new List<string>(), new List<string>());
                var run = await _runner.RunProgramAsync(command.Executable, command.Arguments, folder, command.Environment,
                    line => { lock (output) output.Add(line); return Task.CompletedTask; },
                    line => { lock (errors) errors.Add(line); return Task.CompletedTask; }, Limit, ct);
                if (run.TimedOut)
                    return Failed(UiText.Say($"i giri possibili sono troppi: la prova non è finita in {Limit.TotalSeconds:0} secondi",
                                             $"there are too many possible rounds: the test did not finish in {Limit.TotalSeconds:0} seconds"));
                if (run.ExitCode != 0)
                    return Failed(UiText.Say($"Lean si è fermato con un errore ({run.ExitCode}): ", $"Lean stopped with an error ({run.ExitCode}): ") + string.Join(" ", errors.Count > 0 ? errors : output).Trim());
                return new WorkflowRoundCheckResult(true, null, WorkflowRoundProblems.Read(check.Descriptor, output));
            }
            catch (Exception ex) when (ex is InvalidOperationException or IOException or UnauthorizedAccessException or Win32Exception)
            {
                return Failed(ex.Message);
            }
            finally
            {
                try { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { _logger.LogDebug(ex, "[Workflow] cartella della prova non tolta"); }
            }
        }

        private WorkflowRoundCheckResult Failed(string reason)
        {
            _logger.LogWarning("[Workflow] prova dei giri non riuscita: {Reason}", reason);
            return WorkflowRoundCheckResult.Not(reason);
        }
    }
}
