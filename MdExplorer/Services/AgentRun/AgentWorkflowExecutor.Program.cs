using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Ad.Tools.Dal.Extensions;
using MdExplorer.Abstractions.DB;
using MdExplorer.Abstractions.Entities.UserDB;
using MdExplorer.Features.Agents;
using MdExplorer.Features.Agents.Workflow;
using MdExplorer.Features.Agents.Workflow.Scheduler;
using MdExplorer.Services.Execution;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace MdExplorer.Services.AgentRun
{
    /// <summary>
    /// Lo step programma (sprint 2026-12-17-Lo-Step-Programma, F2). Tocca a chi ne risponde come lo step di una persona; con
    /// «Avvia» il programma gira sul suo computer, in una copia di lavoro sua dal ramo del giro (D10) e fuori dal lucchetto
    /// del progetto (D12). Codice di uscita 0 = completato: i soli file di <c>produces</c> entrano nel ramo del giro, con un
    /// commit pubblicato. Altro = non riuscito, con le ultime righe dell'errore; il log intero resta in questo computer.
    /// </summary>
    public partial class AgentWorkflowExecutor
    {
        private static readonly TimeSpan ProgramTimeout = TimeSpan.FromMinutes(10);
        private const int ProgramTailLines = 20;

        /// <summary>Le esecuzioni in corso in questo processo (id dell'esecuzione): uno step avviato che non è qui è stato interrotto.</summary>
        private readonly ConcurrentDictionary<string, byte> _programRuns = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>«Avvia» sotto il messaggio dello step programma. Throws con che cosa fare se non può partire.</summary>
        private void StartProgram(AgentMessage message, WorkflowDescriptor wf, WorkflowStep step, ResolvedReply chosen)
        {
            var projectPath = message.ProjectPath;
            var roundId = message.WorkflowRound;
            if (!string.Equals(chosen.Id, AgentTexts.ProgramRunReply, StringComparison.Ordinal))
                throw new InvalidOperationException(Say($"'{chosen.Id}' non è un pulsante di «{step.Label}».", $"'{chosen.Id}' is not a button of «{step.Label}»."));
            // Isolato (F3, D8): se qui l'isolamento non si può avere lo step non parte, e lo si dice prima di avviare.
            if (step.Sandbox != WorkflowSandbox.Off)
            {
                using var check = _scopeFactory.CreateScope();
                check.ServiceProvider.GetRequiredService<IProcessSandbox>().Check();
            }
            else if (!ExecutionTrusted(projectPath))
                throw new InvalidOperationException(Say(
                    $"«{step.Label}» non è isolato e il progetto non ha «esegui codice» attivo: attivarlo dalle impostazioni del progetto, poi avviare lo step.",
                    $"«{step.Label}» is not isolated and the project does not have «run code» enabled: enable it in the project settings, then start the step."));
            if (Git(projectPath, "remote", "get-url", "origin").Code != 0)
                throw new InvalidOperationException(Say("Il progetto non ha un remoto origin: i file del programma entrano nel ramo del giro con un push.",
                                                        "The project has no origin remote: the program's files enter the round branch with a push."));

            var me = Me(projectPath);
            var runId = Guid.NewGuid().ToString("N");
            SchedulerAction action = null;
            string branch = null;
            _programRuns[runId] = 0;   // prima dell'evento: chi lo legge in questo processo lo trova già in corso
            try
            {
                Locked(projectPath, () =>
                {
                    var round = RoundLedger.Load(_store.Root(projectPath), roundId);
                    if (round.Cancelled != null) throw new InvalidOperationException(WhyCancelled(round.Cancelled));
                    var owner = OwnerOf(projectPath, wf, round, step);
                    if (!Same(owner.Email, me))
                        throw new InvalidOperationException(owner.Email != null
                            ? Say($"«{step.Label}» è in carico a {owner.Email}.", $"«{step.Label}» is assigned to {owner.Email}.")
                            : owner.Problem);
                    var view = WorkflowScheduler.View(wf, round, step);
                    if (view.Status != StepStatus.Asked)
                        throw new InvalidOperationException(Say($"«{step.Label}» non è da avviare ({view.Status}).", $"«{step.Label}» is not waiting to start ({view.Status})."));
                    action = WorkflowScheduler.Ask(wf, round, step);
                    if (action.Kind == SchedulerActionKind.Blocked) throw new InvalidOperationException(action.Reason);
                    branch = round.Header.Branch ?? throw new InvalidOperationException(Say(
                        $"Il giro {roundId} è di prima del ramo del workflow: non dice in quale ramo entrano i file del programma.",
                        $"Round {roundId} predates the workflow branch: it does not say which branch the program's files enter."));
                    Write(projectPath, roundId, step, new RoundEvent
                    {
                        Type = RoundEventType.Started, At = DateTime.UtcNow, By = me, Attempt = view.Attempt, Run = runId,
                    }, $"giro {roundId}: «{step.Label}» avviato ({step.Run})");
                });
            }
            catch
            {
                _programRuns.TryRemove(runId, out _);
                throw;
            }
            MarkRead(message.Id);
            _logger.LogInformation("[Workflow] giro {Round}: «{Step}» avviato da {Me}: {Run}", roundId, step.Label, me, step.Run);
            _ = Task.Run(() => RunProgramAsync(projectPath, roundId, step, action, branch, runId));
        }

        /// <summary>Il lavoro in background: copia, lancio, file, evento finale. Non lancia eccezioni: l'esito va nel registro.</summary>
        private async Task RunProgramAsync(string projectPath, string roundId, WorkflowStep step, SchedulerAction action, string branch, string runId)
        {
            var tail = new Queue<string>();
            void Keep(string line)
            {
                lock (tail)
                {
                    tail.Enqueue(line.TrimEnd('\r', '\n'));
                    while (tail.Count > ProgramTailLines) tail.Dequeue();
                }
            }
            string failure = null;
            List<string> files = null;
            string commit = null;
            string copy = null;
            var started = DateTime.UtcNow;
            IAgentTurnDiary diary = null;
            AgentTurnInProgress turn = null;
            try
            {
                using var scope = _scopeFactory.CreateScope();
                diary = scope.ServiceProvider.GetService<IAgentTurnDiary>();
                var runner = scope.ServiceProvider.GetRequiredService<ShellRunner>();
                var shells = scope.ServiceProvider.GetRequiredService<ShellRegistry>();
                turn = _board.Begin(step.Run, projectPath, "program", runId);
                diary?.Open(turn.Activity);

                var (_, tip) = TipOfRoundBranch(projectPath, branch, fetch: true);
                copy = Path.Combine(Path.GetTempPath(), "mde-program", runId);
                Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
                var added = Git(projectPath, "worktree", "add", "--detach", copy, tip);
                if (added.Code != 0)
                    throw new InvalidOperationException(Say($"la copia di lavoro non si crea: {added.Err.Trim()}", $"the working copy cannot be created: {added.Err.Trim()}"));

                var gitDir = Git(copy, "rev-parse", "--absolute-git-dir").Out.Trim();   // prima che il programma tocchi la copia

                var program = ProgramFile(copy, step);
                var launch = ProgramInterpreters.Resolve(program, shells, Environment.GetEnvironmentVariable("PATH"),
                    Environment.GetEnvironmentVariable(MdExplorer.Features.E2e.E2eEnvironment.ElectronVariable),
                    isolated: step.Sandbox != WorkflowSandbox.Off);
                var args = launch.Prefix.Concat(ProgramInterpreters.Anchor(copy, action.Args, step.Outputs.Select(o => o.Path))).ToList();
                diary?.Append(turn.Activity.Id, "command", launch.Executable + " " + string.Join(" ", args.Select(a => a.Contains(' ') ? $"\"{a}\"" : a)));
                // isolato: lo stesso comando dentro l'isolamento del sistema (bubblewrap su Linux); se non si può, throw (D8)
                var command = step.Sandbox == WorkflowSandbox.Off
                    ? new SandboxedCommand(launch.Executable, args, launch.Environment)
                    : scope.ServiceProvider.GetRequiredService<IProcessSandbox>().Wrap(
                        new SandboxRequest(launch.Executable, args, copy, launch.Environment, Network: step.Sandbox == WorkflowSandbox.Network));

                var result = await runner.RunProgramAsync(command.Executable, command.Arguments, copy, command.Environment,
                    line => { diary?.Append(turn.Activity.Id, "output", line.TrimEnd('\r', '\n')); return Task.CompletedTask; },
                    line => { Keep(line); diary?.Append(turn.Activity.Id, "error", line.TrimEnd('\r', '\n')); return Task.CompletedTask; },
                    ProgramTimeout, turn.StopRequested);
                if (turn.Stopped) failure = Say("fermato con «Ferma»", "stopped with «Stop»");
                else if (result.TimedOut) failure = Say($"superato il tempo massimo di {ProgramTimeout.TotalMinutes:0} minuti", $"exceeded the time limit of {ProgramTimeout.TotalMinutes:0} minutes");
                else if (result.ExitCode != 0) failure = Say($"codice di uscita {result.ExitCode}", $"exit code {result.ExitCode}");
                else (files, commit) = DeliverProgramFiles(gitDir, copy, roundId, step, branch, m => diary?.Append(turn.Activity.Id, "note", m));
            }
            catch (Exception ex)
            {
                failure = ex.Message;
                _logger.LogWarning(ex, "[Workflow] giro {Round}: «{Step}» non riuscito", roundId, step.Label);
            }
            finally
            {
                try { diary?.Close(turn?.Activity.Id ?? Guid.Empty, (failure == null ? AgentTurnOutcome.Completed : AgentTurnOutcome.ToolFailure).ToString(), failure, null); }
                catch (Exception ex) { _logger.LogDebug(ex, "[Workflow] diario del programma non chiuso"); }
                turn?.Dispose();
                if (copy != null) RemoveCopy(projectPath, copy);
                _programRuns.TryRemove(runId, out _);
            }

            string lastLines;
            lock (tail) lastLines = string.Join("\n", tail);
            var minutes = (DateTime.UtcNow - started).TotalMinutes;
            try
            {
                var written = Locked(projectPath, () =>
                {
                    var round = RoundLedger.Load(_store.Root(projectPath), roundId);
                    if (round.Cancelled != null) return false;
                    var wf = WorkflowFor(projectPath, roundId);
                    var view = wf == null ? null : WorkflowScheduler.View(wf, round, wf.Step(step.Id) ?? step);
                    // Nel frattempo è successo altro (un'altra esecuzione, un annullamento): l'esito di questa non vale più.
                    if (view == null || view.Status != StepStatus.Working || view.Last?.Run != runId) return false;
                    Write(projectPath, roundId, step, failure == null
                        ? new RoundEvent { Type = RoundEventType.Done, At = DateTime.UtcNow, By = Me(projectPath), Attempt = view.Attempt, Run = runId, Files = files, Commit = commit }
                        : new RoundEvent
                        {
                            Type = RoundEventType.Failed, At = DateTime.UtcNow, By = Me(projectPath), Attempt = view.Attempt, Run = runId,
                            Note = failure + (lastLines.Length == 0 ? "" : "\n" + lastLines),
                        },
                        $"giro {roundId}: «{step.Label}» {(failure == null ? "completato" : "non riuscito")}");
                    return true;
                });
                if (!written) return;
                _logger.LogInformation("[Workflow] giro {Round}: «{Step}» {Outcome} in {Minutes:0.0} min", roundId, step.Label, failure == null ? "completato" : "non riuscito: " + failure, minutes);
                if (failure != null)
                    TellUser(projectPath, AgentTexts.PersonStepSender, AgentTexts.Pick(_language.Current,
                        $"Giro {roundId}: «{step.Label}» non riuscito: {failure}." + (lastLines.Length == 0 ? "" : $"\n\nUltime righe dell'errore:\n{lastLines}") +
                        "\n\nLog completo nel diario dell'attività su questo computer. «Fai ripartire» dal giro avvia un nuovo tentativo.",
                        $"Round {roundId}: «{step.Label}» failed: {failure}." + (lastLines.Length == 0 ? "" : $"\n\nLast error lines:\n{lastLines}") +
                        "\n\nFull log in the activity diary on this computer. «Restart» from the round starts a new attempt."));
                Evaluate(projectPath, roundId);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[Workflow] giro {Round}: l'esito di «{Step}» non è entrato nel registro", roundId, step.Label);
            }
        }

        /// <summary>
        /// Il programma nella copia, controllato (D3): dentro la copia, esistente, senza collegamenti simbolici lungo il percorso
        /// (un collegamento porterebbe fuori dal repository un percorso che il controllo del workflow ha visto dentro).
        /// </summary>
        private static string ProgramFile(string copy, WorkflowStep step)
        {
            var root = Path.GetFullPath(copy).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            var full = Path.GetFullPath(Path.Combine(copy, step.Run));
            if (!full.StartsWith(root, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
                throw new InvalidOperationException(Say($"«{step.Run}» è fuori dal repository.", $"«{step.Run}» is outside the repository."));
            if (!File.Exists(full))
                throw new InvalidOperationException(Say($"il programma «{step.Run}» non c'è nel ramo del giro.", $"the program «{step.Run}» is not in the round branch."));
            var path = root.TrimEnd(Path.DirectorySeparatorChar);
            foreach (var part in step.Run.Split('/', StringSplitOptions.RemoveEmptyEntries))
            {
                path = Path.Combine(path, part);
                var info = new FileInfo(path);
                if (info.LinkTarget != null || (info.Attributes & FileAttributes.ReparsePoint) != 0 && info.Exists)
                    throw new InvalidOperationException(Say($"«{step.Run}» passa da un collegamento simbolico ({part}): lo step programma lancia solo file del repository.",
                                                            $"«{step.Run}» goes through a symbolic link ({part}): the program step runs only files of the repository."));
            }
            return full;
        }

        /// <summary>
        /// I file che il programma ha scritto, per ogni voce di <c>produces</c> almeno uno; gli altri cambiamenti restano nella
        /// copia e spariscono con lei (D10). Commit nella copia e push sul ramo del giro; se nel frattempo il ramo è andato
        /// avanti, il commit si rimette sopra (fino a tre volte). Torna i file e il commit.
        /// </summary>
        private (List<string> Files, string Commit) DeliverProgramFiles(string gitDir, string copy, string roundId, WorkflowStep step, string branch, Action<string> note)
        {
            if (step.Outputs.Count == 0) return (null, null);
            // Il programma può aver riscritto tutto nella copia, il file «.git» e gli script dei suoi hook compresi, e questi
            // comandi girano fuori dall'isolamento: il repository si indica, e niente di ciò che sta nella copia si esegue.
            (int Code, string Out, string Err) InCopy(params string[] args) => Git(copy, new[]
            {
                "--git-dir=" + gitDir, "--work-tree=" + copy, "-c", "core.fsmonitor=false", "-c", "core.hooksPath=" + Path.Combine(gitDir, "mde-no-hooks"),
                "-c", "diff.ignoreSubmodules=all", "-c", "submodule.recurse=false",
            }.Concat(args).ToArray());
            var changed = InCopy("status", "--ignore-submodules=all", "--porcelain=v1", "--untracked-files=all").Out
                .Split('\n', StringSplitOptions.RemoveEmptyEntries)
                .Select(l => l.Length > 3 ? MdExplorer.Services.Git.GitPaths.Unquote(l.Substring(3)) : "")
                .Select(p => p.Contains(" -> ") ? p.Substring(p.IndexOf(" -> ", StringComparison.Ordinal) + 4) : p)
                .Where(p => p.Length > 0).ToList();
            var files = new List<string>();
            foreach (var o in step.Outputs)
            {
                var mine = changed.Where(p => WorkflowScheduler.Matches(o.Path, p)).ToList();
                if (mine.Count == 0)
                    throw new InvalidOperationException(Say($"«{o.Id}»: il programma non ha scritto {o.Path}", $"«{o.Id}»: the program did not write {o.Path}"));
                files.AddRange(mine);
            }
            files = files.Distinct().ToList();
            var left = changed.Except(files).ToList();
            if (left.Count > 0) note(Say($"Fuori da produces, non entrano: {string.Join(", ", left)}", $"Outside produces, not delivered: {string.Join(", ", left)}"));

            var add = InCopy(new[] { "add", "--" }.Concat(files).ToArray());
            if (add.Code != 0) throw new InvalidOperationException(Say($"i file non entrano nel commit: {add.Err.Trim()}", $"the files cannot be committed: {add.Err.Trim()}"));
            var made = InCopy("commit", "--quiet", "-m", $"giro {roundId}: «{step.Label}» ({step.Run})");
            if (made.Code != 0) throw new InvalidOperationException(Say($"il commit non riesce: {(made.Err + made.Out).Trim()}", $"the commit fails: {(made.Err + made.Out).Trim()}"));
            // Il resto che il programma ha cambiato non entra (D10): via prima di pubblicare. Un .lfsconfig suo manderebbe i file
            // altrove, e git non rimette niente sopra finché c'è. Con Git LFS il contenuto lo carica il suo hook, che git-lfs si
            // rimette da solo nella cartella degli hook indicata sopra.
            InCopy("reset", "--hard", "--quiet");
            InCopy("clean", "-ffdxq");
            for (var attempt = 1; ; attempt++)
            {
                var push = InCopy("push", "--quiet", "origin", "HEAD:refs/heads/" + branch);
                if (push.Code == 0) break;
                if (attempt == 3)
                    throw new InvalidOperationException(Say($"i file non si pubblicano sul ramo {branch}: {push.Err.Trim()}", $"the files cannot be published on branch {branch}: {push.Err.Trim()}"));
                // Il ramo è andato avanti nel frattempo: il commit si rimette sopra quello nuovo.
                var fetched = InCopy("fetch", "--quiet", "origin", branch);
                var rebased = fetched.Code == 0 ? InCopy("rebase", "--quiet", "FETCH_HEAD") : fetched;
                if (rebased.Code != 0)
                {
                    InCopy("rebase", "--abort");
                    throw new InvalidOperationException(Say($"il ramo {branch} è cambiato e i file del programma non si rimettono sopra: {rebased.Err.Trim()}",
                                                            $"branch {branch} changed and the program's files cannot be put on top: {rebased.Err.Trim()}"));
                }
            }
            return (files, InCopy("rev-parse", "HEAD").Out.Trim());
        }

        /// <summary>La copia si butta (D10): con <c>git worktree remove</c>, o a mano se git non ci riesce.</summary>
        private void RemoveCopy(string projectPath, string copy)
        {
            if (Git(projectPath, "worktree", "remove", "--force", copy).Code == 0) return;
            try
            {
                if (Directory.Exists(copy)) Directory.Delete(copy, recursive: true);
                Git(projectPath, "worktree", "prune");
            }
            catch (Exception ex) { _logger.LogWarning(ex, "[Workflow] copia del programma non rimossa: {Copy}", copy); }
        }

        /// <summary>
        /// Uno step programma avviato su questo computer da me, la cui esecuzione non è in questo processo: MDE si è chiuso
        /// mentre il programma lavorava. Si dice «non riuscito», così si può far ripartire, invece di restare avviato per sempre.
        /// Va chiamato sotto il lucchetto.
        /// </summary>
        private void FailInterruptedProgram(string projectPath, string roundId, WorkflowStep step, StepView view, string me)
        {
            if (!step.IsProgram || view.Status != StepStatus.Working || view.Last?.Run == null || !Same(view.Last.By, me)
                || _programRuns.ContainsKey(view.Last.Run)) return;
            Write(projectPath, roundId, step, new RoundEvent
            {
                Type = RoundEventType.Failed, At = DateTime.UtcNow, By = me, Attempt = view.Attempt, Run = view.Last.Run,
                Note = Say("interrotto: MDE si è chiuso mentre il programma lavorava", "interrupted: MDE closed while the program was running"),
            }, $"giro {roundId}: «{step.Label}» interrotto");
            _logger.LogWarning("[Workflow] giro {Round}: «{Step}» interrotto (MDE chiuso durante l'esecuzione)", roundId, step.Label);
        }

        /// <summary>«Esegui codice» del progetto (<see cref="Project.ExecutionTrusted"/>), dal database delle impostazioni.</summary>
        private bool ExecutionTrusted(string projectPath)
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUserSettingsDB>();
            db.BeginTransaction();
            try
            {
                var wanted = Path.GetFullPath(projectPath).TrimEnd('/', '\\');
                var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
                var trusted = db.GetDal<Project>().GetList().ToList()
                    .Any(p => p.ExecutionTrusted && p.Path != null && string.Equals(Path.GetFullPath(p.Path).TrimEnd('/', '\\'), wanted, comparison));
                db.Commit();
                return trusted;
            }
            catch
            {
                db.Rollback();
                throw;
            }
        }
    }
}
