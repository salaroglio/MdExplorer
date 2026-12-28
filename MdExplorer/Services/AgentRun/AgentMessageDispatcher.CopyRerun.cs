using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Ad.Tools.Dal.Extensions;
using MdExplorer.Abstractions.DB;
using MdExplorer.Abstractions.Entities.UserDB;
using MdExplorer.Features.Agents;
using MdExplorer.Features.Execution;
using MdExplorer.Features.Services;
using MdExplorer.Services.AgentRegistry;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace MdExplorer.Services.AgentRun
{
    /// <summary>Che cosa si può rilanciare nella copia di un agente, e con che cosa (per la finestra di conferma).</summary>
    public sealed class CopyRerunPlan
    {
        /// <summary>Null = si può rilanciare.</summary>
        public string WhyNot { get; init; }
        public Guid? RequestId { get; init; }
        public string Agent { get; init; }
        /// <summary>La scheda dell'agente dentro la copia, relativa alla copia.</summary>
        public string CardPath { get; init; }
        public string RoundId { get; init; }
        public string StepId { get; init; }
        /// <summary>Strumenti o interfaccia della scheda sono diversi da quelli di cui la persona si è fidata.</summary>
        public bool CardChanged { get; init; }
        public IReadOnlyList<string> ToolsTrusted { get; init; } = Array.Empty<string>();
        public IReadOnlyList<string> ToolsNow { get; init; } = Array.Empty<string>();
        public bool Running { get; init; }
        /// <summary>L'incarico che l'agente riceverà: per un passo di un giro, ricomposto dal prompt della scheda della copia.</summary>
        public string AssignmentText { get; init; }
        /// <summary>I parametri che il prompt della copia ha in più del giro: li dà chi rilancia.</summary>
        public IReadOnlyList<EntryPoint> NewValues { get; init; } = Array.Empty<EntryPoint>();
        /// <summary>Quelli ancora senza valore: finché ce n'è uno non si rilancia.</summary>
        public IReadOnlyList<string> Missing { get; init; } = Array.Empty<string>();

        /// <summary>Il lavoro viene da un lancio senza messaggio (a mano o pianificato), non da un incarico.</summary>
        public bool Manual { get; init; }
        public DateTime? LaunchedAt { get; init; }
        /// <summary>I valori del lancio (per un giro li dice il giro).</summary>
        public IReadOnlyList<KeyValuePair<string, string>> Values { get; init; } = Array.Empty<KeyValuePair<string, string>>();
        /// <summary>Lancio a mano: il prompt è quello ritoccato nella copia; false = quello lanciato.</summary>
        public bool PromptFromCard { get; init; }

        /// <summary>Lancio a mano finito senza file o in errore: non c'è ancora una consegna, nasce se la riesecuzione produce file.</summary>
        public bool NothingDelivered { get; init; }

        internal Guid? LaunchId { get; init; }
        internal string RunId { get; init; }
        internal string ProjectPath { get; init; }
        internal string LocalBranch { get; init; }
        internal AgentMergeRequest Request { get; init; }
        internal AgentMessage Assignment { get; init; }
        internal AgentRegistryEntry Entry { get; init; }
        internal string CardContent { get; init; }
        internal string DeskPath { get; init; }
    }

    /// <summary>
    /// Il rilancio di un agente <b>nella sua copia</b>, chiesto da chi ci è dentro dopo «Ci metto mano» (02/12/2026).
    /// <para>
    /// Il ciclo: la consegna non piace → la persona ritocca la scheda dell'agente nella copia (con MarkAgent) → rilancia
    /// lì → guarda le differenze → autorizza, ed entrano nel progetto insieme la scheda ritoccata e il lavoro nuovo. Il
    /// ramo principale resta com'è finché non si autorizza.
    /// </para>
    /// <para>
    /// L'agente riceve <b>lo stesso incarico</b> del passo (con i valori del giro già dentro), legge la scheda <b>della
    /// copia</b> e lavora sopra ciò che c'è, senza ripulire. Alla fine il lavoro è salvato e pubblicato sullo stesso ramo:
    /// la richiesta di approvazione resta una, e il registro del giro non cambia (il passo è già «consegnato»).
    /// </para>
    /// </summary>
    public partial class AgentMessageDispatcher
    {
        /// <summary>L'evento per le finestre: il rilancio nella copia è partito, è finito, è fallito.</summary>
        public const string CopyRerunEvent = "agentCopyRerun";

        private readonly ConcurrentDictionary<string, byte> _copyReruns = new(StringComparer.OrdinalIgnoreCase);

        private static string RerunKey(string projectPath, string agentName) => projectPath + "\n" + agentName;

        public bool IsRerunningInCopy(string projectPath, string agentName) => _copyReruns.ContainsKey(RerunKey(projectPath, agentName));

        /// <summary>Che cosa si rilancerebbe nella copia di <paramref name="agentName"/>, o perché non si può.</summary>
        /// <param name="newValues">I valori dei parametri nuovi del prompt della copia, se chi rilancia li ha già dati.</param>
        public async Task<CopyRerunPlan> PlanCopyRerunAsync(string projectPath, string agentName, IReadOnlyDictionary<string, string> newValues = null, CancellationToken ct = default)
        {
            CopyRerunPlan No(string it, string en) => new CopyRerunPlan { Agent = agentName, WhyNot = UiText.Say(it, en) };

            var desk = (await _worktree.ListSlotsAsync(projectPath, ct))
                .FirstOrDefault(x => string.Equals(x.Agent, agentName, StringComparison.OrdinalIgnoreCase));
            // Un agente provato più volte ha più consegne in attesa: vale quella del ramo su cui è la copia, non l'ultima.
            var waiting = _mergeRequests.Pending(projectPath)
                .Where(r => string.Equals(r.AgentName, agentName, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(r => r.CreatedAt).ToList();
            var request = desk == null ? waiting.FirstOrDefault()
                : waiting.FirstOrDefault(r => string.Equals(r.LocalBranch, desk.Branch, StringComparison.Ordinal));
            // Finito senza consegnare file, o in errore: la consegna non c'è, ma la copia dice di quale lancio è (28/12/2026).
            var empty = request == null && desk != null ? LaunchWithoutDelivery(desk.Activity) : null;
            if (request == null && empty == null)
                return No($"'{agentName}' non ha una consegna in attesa: non c'è un lavoro da rifare.", $"'{agentName}' has no delivery waiting: there is no work to redo.");
            // Senza messaggio è un lancio a mano o pianificato: vale ciò che si è salvato alla partenza (28/12/2026).
            var manual = !Guid.TryParse(request?.TriggerMessageId, out var messageId);
            AgentLaunch launch = null;
            AgentMessage assignment = null;
            if (manual)
            {
                launch = empty ?? LaunchOf(request.RunId);
                if (launch == null)
                    return No($"MdExplorer non ha i valori con cui '{agentName}' è stato lanciato: è partito con una versione precedente, o su un altro computer. Rilancialo dalla finestra di lancio.",
                              $"MdExplorer does not have the values '{agentName}' was launched with: it started with an earlier version, or on another computer. Launch it again from the launch window.");
            }
            else using (var scope = _scopeFactory.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<IUserSettingsDB>();
                db.BeginTransaction();
                var msg = db.GetDal<AgentMessage>().GetList().FirstOrDefault(m => m.Id == messageId);
                db.Commit();
                assignment = msg == null ? null : Clone(msg);
            }
            if (!manual && assignment == null)
                return No("L'incarico di questa consegna non è più in posta: non so che cosa far rifare all'agente.",
                          "The assignment of this delivery is no longer in the mail: I do not know what to have the agent redo.");

            var entry = _registry.RefreshCatalog(projectPath)
                .FirstOrDefault(e => e.IsCitizen && string.Equals(e.Name, agentName, StringComparison.OrdinalIgnoreCase));
            // A mano si lancia anche un agente che non è (ancora) della città: basta la sua scheda.
            var outsider = entry == null && manual && File.Exists(launch.AgentFilePath);
            if (outsider) entry = Outsider(agentName, launch.AgentFilePath);
            if (entry == null || string.IsNullOrWhiteSpace(entry.AgentFilePath))
                return No($"L'agente «{agentName}» non è nella città degli agenti di questo progetto.", $"The agent «{agentName}» is not in this project's agent city.");

            if (desk == null || !desk.Held)
                return No($"L'agente si riesegue da dentro la copia di '{agentName}': entraci con «Ci metto mano».",
                          $"The agent is run again from inside the copy of '{agentName}': enter it with «Take it over».");

            // Le responsabilità sono quelle DELLA COPIA, come la scheda (D15 del ramo del workflow, 06/12/2026): mentre si mette a
            // punto un agente, ciò che si scrive nella copia vale subito, anche senza commit.
            var copyFiles = MdExplorer.Features.Agents.Workflow.ProjectFiles.Disk(desk.Path);
            var owner = outsider ? null : _wakeGuard.Check(projectPath, entry.Name, copyFiles);
            // Un lancio a mano è partito con le responsabilità del progetto, che nella copia possono mancare (non ancora salvate in git).
            if (manual && owner != null && !owner.CanWorkHere) owner = _wakeGuard.Check(projectPath, entry.Name);
            if (owner != null && !owner.CanWorkHere)
                return new CopyRerunPlan { Agent = agentName, WhyNot = owner.Explain(UiText.Current) };

            // La fiducia: quella data all'agente su questo computer, o, per un passo di un giro, quella automatica per gli agenti
            // che le responsabilità assegnano a chi rilancia (D14, come quando il passo è partito).
            var roundTrust = !string.IsNullOrWhiteSpace(assignment?.WorkflowRound) && owner?.Kind == AgentOwnerKind.Mine;
            // Un lancio a mano non la chiede: la persona l'ha lanciato lei.
            if (!manual && !entry.Trusted && !entry.TrustDecayed && !roundTrust)
                return No($"L'agente «{agentName}» non è fidato su questo computer: prima concedigli la fiducia nel pannello «Città degli agenti».",
                          $"The agent «{agentName}» is not trusted on this computer: trust it first in the «City of agents» panel.");

            // La scheda è quella DELLA COPIA: è lì che la persona l'ha ritoccata.
            var relative = Path.GetRelativePath(projectPath, entry.AgentFilePath);
            var cardInCopy = Path.Combine(desk.Path, relative);
            if (!File.Exists(cardInCopy))
                return No($"Nella copia manca la scheda dell'agente ({relative}): non era ancora salvata in git quando è partito. Salvala e lancialo di nuovo.",
                          $"The agent's card is missing in the copy ({relative}): it was not in git yet when the agent started. Commit it and launch it again.");
            var content = await File.ReadAllTextAsync(cardInCopy, ct);
            var parsed = new MdExplorer.Features.Yaml.YamlAgentCardParser().GetDescriptor(content);
            var cardError = AgentCardRules.LaunchError(parsed, entry.Name, _projectMetadata.GetAgentCards(projectPath)?.RequireToolsAndRuntime == true);
            if (cardError != null)
                return new CopyRerunPlan { Agent = agentName, WhyNot = cardError };

            // L'incarico: per un passo di un giro si ricompone dal prompt della scheda DELLA COPIA, con i valori del giro di
            // allora (04/12/2026); un incarico che non viene da un giro resta il suo testo.
            CopyRedo redo = null;
            ManualLaunchRedo again = null;
            if (manual)
            {
                again = ManualLaunchRedo.Compose(launch.Prompt, launch.CopyPrompt, ValuesOf(launch), content, newValues);
                var (provider, model) = AgentRunJobService.RequestedEngine(new AgentRunRequestModel { Engine = launch.Engine, Model = launch.Model }, content);
                assignment = new AgentMessage
                {
                    ProjectPath = projectPath, FromAgent = ConversationHopGuard.UserRecipient, ToAgent = entry.Name,
                    Body = AgentPromptPaths.RelativeToProject(again.Body, projectPath), TriggerSource = "manual", StartProvider = provider, StartModel = model,
                };
            }
            else try { redo = _workflow.RedoInCopy(assignment, content, newValues); }
            catch (InvalidOperationException ex) { return No(ex.Message, ex.Message); }
            catch (ArgumentException ex) { return No(ex.Message, ex.Message); }
            if (redo != null) assignment.Body = redo.Body;

            var toolsNow = (parsed.Tools ?? new List<string>()).ToList();
            var hashNow = AgentTrustHasher.ComputeHash(parsed.Card, parsed.Tools);
            // La fiducia è stata data alla scheda del progetto: quella della copia la eredita finché la parte importante
            // (interfaccia e strumenti) è la stessa. Se è cambiata, la persona lo vede e lo conferma per questo rilancio.
            // Per un lancio a mano il confronto è con la scheda del progetto, quella lanciata.
            var changed = !string.Equals(hashNow, (manual ? null : entry.A2ABlockHash) ?? entry.CurrentA2ABlockHash, StringComparison.Ordinal);

            return new CopyRerunPlan
            {
                RequestId = request?.Id,
                NothingDelivered = empty != null,
                RunId = request?.RunId ?? launch?.RunId,
                ProjectPath = projectPath,
                LocalBranch = desk.Branch,
                Agent = entry.Name,
                CardPath = relative.Replace('\\', '/'),
                RoundId = assignment.WorkflowRound,
                StepId = assignment.WorkflowStep,
                CardChanged = changed,
                ToolsTrusted = entry.Tools?.ToList() ?? new List<string>(),
                ToolsNow = toolsNow,
                Running = desk.Running || IsRerunningInCopy(projectPath, entry.Name),
                AssignmentText = WithOwnerNote(assignment, WithReworkNote(assignment)),
                NewValues = again?.NewValues.Select(v => new EntryPoint { Id = v.Id, Label = v.Label, Required = true, Value = v.Value }).ToList()
                    ?? redo?.NewValues ?? Array.Empty<EntryPoint>(),
                Missing = again?.NewValues.Where(v => v.Value == null).Select(v => v.Label).ToList() ?? redo?.Missing ?? Array.Empty<string>(),
                Manual = manual,
                LaunchedAt = launch?.StartedAt,
                LaunchId = launch?.Id,
                Values = again?.Values ?? Array.Empty<KeyValuePair<string, string>>(),
                PromptFromCard = again?.FromCard ?? false,
                Request = request,
                Assignment = assignment,
                Entry = entry,
                CardContent = content,
                DeskPath = desk.Path,
            };
        }

        /// <summary>Il lancio di quel turno, se non ha mai prodotto una consegna (una già decisa non si riapre da qui).</summary>
        private AgentLaunch LaunchWithoutDelivery(string run)
        {
            var launch = LaunchOf(run);
            if (launch == null) return null;
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUserSettingsDB>();
            db.BeginTransaction();
            var delivered = db.GetDal<AgentMergeRequest>().GetList().Where(r => r.RunId == run).ToList().Count > 0;
            db.Commit();
            return delivered ? null : launch;
        }

        /// <summary>
        /// «Ci metto mano» su un lancio a mano finito senza consegnare file, o in errore: la sua copia torna su un posto di lavoro, alla
        /// versione di adesso del progetto, e la tiene la persona. Solleva con il motivo se non si può.
        /// </summary>
        /// <returns>L'agente, e l'avviso da dare se la copia non si è potuta aggiornare.</returns>
        public async Task<(string Agent, string Notice)> TakeLaunchAsync(string projectPath, string run, string reason, CancellationToken ct = default)
        {
            var launch = LaunchOf(run);
            if (launch == null || !AgentPathComparer.Equals(launch.ProjectPath, projectPath))
                throw new InvalidOperationException(UiText.Say("MdExplorer non ha i valori di questo lancio: è di una versione precedente. Rilancia l'agente dalla finestra di lancio.",
                    "MdExplorer does not have the values of this launch: it is from an earlier version. Launch the agent again from the launch window."));
            if (LaunchWithoutDelivery(run) == null)
                throw new InvalidOperationException(UiText.Say($"Questo lancio di '{launch.AgentName}' ha già una consegna: si lavora da lì.", $"This launch of '{launch.AgentName}' already has a delivery: work from there."));
            if ((await _worktree.ListSlotsAsync(projectPath, ct)).Any(x => x.Running && string.Equals(x.Agent, launch.AgentName, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException(UiText.Say($"'{launch.AgentName}' sta lavorando adesso: riprova quando ha finito.", $"'{launch.AgentName}' is working right now: try again when it has finished."));
            var branch = await _worktree.BranchOfActivityAsync(projectPath, run, ct);
            if (branch == null)
                throw new InvalidOperationException(UiText.Say($"La copia di questo lancio non c'è più: '{launch.AgentName}' è stato rilanciato dopo, o il suo ramo è stato cancellato.",
                    $"The copy of this launch is gone: '{launch.AgentName}' was launched again later, or its branch was deleted."));

            var desk = await _worktree.MaterializeForReviewAsync(projectPath, launch.AgentName, branch, ct);
            try
            {
                // Un turno interrotto può aver lasciato file a metà: sono dell'agente, e si salvano a suo nome prima che entri la persona.
                // Se la persona è già dentro, ciò che non è salvato può essere suo: non si tocca.
                bool alreadyInside;
                using (var scope = _scopeFactory.CreateScope())
                    alreadyInside = scope.ServiceProvider.GetRequiredService<IAgentWorktreeHoldService>().HeldSince(projectPath, launch.AgentName) != null;
                if (!alreadyInside && (await _worktree.UncommittedAsync(desk, ct)).Count > 0)
                {
                    var lost = await _worktree.CommitAllAsAgentAsync(projectPath, launch.AgentName, desk,
                        UiText.Say($"lavoro interrotto di {launch.AgentName}", $"interrupted work of {launch.AgentName}"), ct);
                    if (lost != null)
                        throw new InvalidOperationException(UiText.Say($"Non riesco a salvare i file lasciati a metà da '{launch.AgentName}': {lost}", $"I can't save the files '{launch.AgentName}' left half done: {lost}"));
                }
                var old = await _worktree.CatchUpEmptyCopyAsync(projectPath, desk, ct);
                if (old != null) _logger.LogWarning("[Dispatcher] copia di '{Agent}' non aggiornata al progetto: {Why}", launch.AgentName, old);
                using (var scope = _scopeFactory.CreateScope())
                    scope.ServiceProvider.GetRequiredService<IAgentWorktreeHoldService>().Open(projectPath, launch.AgentName, reason);
                return (launch.AgentName, old == null ? null
                    : UiText.Say($"La copia è rimasta alla versione del lancio, senza le novità del progetto ({old}).", $"The copy stayed at the version of the launch, without what is new in the project ({old})."));
            }
            finally { _worktree.ReleaseSlot(desk); }
        }

        private AgentLaunch LaunchOf(string run)
        {
            if (string.IsNullOrWhiteSpace(run)) return null;
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUserSettingsDB>();
            db.BeginTransaction();
            var found = db.GetDal<AgentLaunch>().GetList().Where(l => l.RunId == run).ToList().FirstOrDefault();
            db.Commit();
            return found;
        }

        private static Dictionary<string, string> ValuesOf(AgentLaunch launch)
            => string.IsNullOrWhiteSpace(launch.ParameterValuesJson) ? new Dictionary<string, string>()
                : System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(launch.ParameterValuesJson);

        /// <summary>Un agente senza blocco a2a, letto dalla sua scheda nel progetto.</summary>
        private static AgentRegistryEntry Outsider(string name, string cardPath)
        {
            var parsed = new MdExplorer.Features.Yaml.YamlAgentCardParser().GetDescriptor(File.ReadAllText(cardPath));
            return new AgentRegistryEntry
            {
                Name = name, AgentFilePath = cardPath, Tools = (parsed.Tools ?? new List<string>()).ToList(),
                CurrentA2ABlockHash = AgentTrustHasher.ComputeHash(parsed.Card, parsed.Tools),
            };
        }

        /// <summary>I valori dati rieseguendo restano con il lancio: la volta dopo non si richiedono.</summary>
        private void KeepNewValues(CopyRerunPlan plan)
        {
            if (plan.LaunchId == null || plan.NewValues.Count == 0) return;
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUserSettingsDB>();
            db.BeginTransaction();
            try
            {
                var dal = db.GetDal<AgentLaunch>();
                var launch = dal.GetList().Where(l => l.Id == plan.LaunchId.Value).ToList().Single();
                var values = ValuesOf(launch);
                foreach (var v in plan.NewValues) values[v.Id] = v.Value;
                launch.ParameterValuesJson = System.Text.Json.JsonSerializer.Serialize(values);
                dal.Save(launch);
                db.Commit();
            }
            catch { db.Rollback(); throw; }
        }

        /// <summary>
        /// Rilancia l'agente nella sua copia. Ritorna subito l'errore se non può partire; il turno poi va per conto suo e
        /// dice com'è finito con l'evento <see cref="CopyRerunEvent"/>.
        /// </summary>
        /// <param name="note">Indicazioni di chi rilancia: l'agente le riceve dopo l'incarico.</param>
        /// <param name="acceptCardChanges">La persona ha visto che strumenti o interfaccia sono cambiati e si fida per questo rilancio.</param>
        /// <returns>Null se è partito, altrimenti il perché.</returns>
        public async Task<string> StartCopyRerunAsync(string projectPath, string agentName, string note, bool acceptCardChanges,
            IReadOnlyDictionary<string, string> newValues = null, CancellationToken ct = default)
        {
            var plan = await PlanCopyRerunAsync(projectPath, agentName, newValues, ct);
            if (plan.WhyNot != null) return plan.WhyNot;
            if (plan.Missing.Count > 0)
                return UiText.Say(
                    $"Il prompt della scheda nella copia chiede {(plan.Missing.Count == 1 ? "un valore" : "dei valori")} che {(plan.Manual ? "il lancio" : "il giro")} non ha: {string.Join(", ", plan.Missing)}. Scrivilo nella finestra di «Riesegui l'agente».",
                    $"The prompt of the card in the copy asks for {(plan.Missing.Count == 1 ? "a value" : "values")} the {(plan.Manual ? "launch" : "round")} does not have: {string.Join(", ", plan.Missing)}. Write it in the «Run the agent again» window.");
            if (plan.CardChanged && !acceptCardChanges)
                return UiText.Say(
                    $"Nella copia la scheda di «{plan.Agent}» chiede strumenti o un'interfaccia diversi da quelli di cui ti sei fidato: serve la tua conferma per rieseguirlo.",
                    $"In the copy the card of «{plan.Agent}» asks for tools or an interface different from the ones you trusted: your confirmation is needed to run it again.");

            var key = RerunKey(projectPath, plan.Agent);
            if (!_copyReruns.TryAdd(key, 0))
                return UiText.Say($"'{plan.Agent}' sta già lavorando in questa copia.", $"'{plan.Agent}' is already working in this copy.");

            var gate = _runGate.TryEnter(projectPath, plan.Agent);
            if (!gate.Admitted)
            {
                _copyReruns.TryRemove(key, out _);
                return UiText.Say("Stanno già lavorando troppi agenti: riprova quando uno ha finito.", "Too many agents are already working: try again when one has finished.");
            }

            var prep = await _worktree.ContinueInHeldCopyAsync(projectPath, plan.Agent, ct);
            if (!prep.Success)
            {
                gate.Slot?.Dispose();
                _copyReruns.TryRemove(key, out _);
                return prep.Error;
            }

            // Il turno dura minuti: la richiesta torna subito, l'esito arriva con l'evento.
            _ = Task.Run(() => RunCopyRerunAsync(plan, note, gate.Slot, prep.WorktreePath, key));
            return null;
        }

        private async Task RunCopyRerunAsync(CopyRerunPlan plan, string note, IDisposable slot, string deskPath, string key)
        {
            var projectPath = plan.ProjectPath;
            var entry = plan.Entry;
            var snapshot = plan.Assignment;
            string error = null;
            var files = 0;
            try
            {
                await Tell(projectPath, entry.Name, "started", null, 0);
                KeepNewValues(plan);

                // Ciò che la persona (o MarkAgent per lei) ha ritoccato nella copia prima del rilancio resta a suo nome:
                // il commit dell'agente, dopo, contiene solo il lavoro dell'agente.
                if ((await _worktree.UncommittedAsync(deskPath, CancellationToken.None)).Count > 0)
                {
                    var notKept = await _worktree.CommitAllAsync(deskPath,
                        UiText.Say($"ritocchi nella copia di {entry.Name} prima di rieseguirlo", $"adjustments in the copy of {entry.Name} before running it again"), CancellationToken.None);
                    if (notKept != null)
                    {
                        error = UiText.Say($"non riesco a salvare i ritocchi fatti nella copia ({notKept})", $"I can't save the adjustments made in the copy ({notKept})");
                        return;
                    }
                }

                var catalog = _registry.GetCatalog(projectPath);
                var run = Guid.NewGuid();
                var body = plan.AssignmentText + (plan.NothingDelivered ? UiText.Say(
                    "\n\n---\nStai RIFACENDO questo incarico nella tua copia di lavoro, su richiesta di chi ne risponde: la volta scorsa non " +
                    "sei arrivato a una consegna, e la tua scheda può essere stata ritoccata. Se avevi già scritto qualcosa, è qui. Fai il lavoro secondo la scheda di adesso.",
                    "\n\n---\nYou are REDOING this assignment in your working copy, at the request of your owner: last time you did not " +
                    "get to a delivery, and your card may have been adjusted. If you had already written something, it is here. Do the work following the card as it is now.") : UiText.Say(
                    "\n\n---\nStai RIFACENDO questo incarico nella tua copia di lavoro, su richiesta di chi ne risponde: il lavoro che avevi " +
                    "consegnato è già qui, e la tua scheda può essere stata ritoccata. Rifai il lavoro secondo la scheda di adesso, " +
                    "aggiornando o sostituendo ciò che avevi consegnato.",
                    "\n\n---\nYou are REDOING this assignment in your working copy, at the request of your owner: the work you had " +
                    "delivered is already here, and your card may have been adjusted. Redo the work following the card as it is now, " +
                    "updating or replacing what you had delivered."));
                if (!string.IsNullOrWhiteSpace(note))
                    body += UiText.Say("\nIndicazioni per questo rifacimento: ", "\nNotes for this redo: ") + note.Trim();

                var startedAt = DateTime.UtcNow;
                LlmWakeOutcome outcome;
                try
                {
                    outcome = await _llmWaker.WakeAsync(new LlmWakeRequest
                    {
                        RunId = run,
                        // Lo stesso incarico: i valori che l'agente calcola per il giro vanno al passo giusto.
                        TriggerMessageId = plan.Manual ? null : snapshot.Id,
                        IsTask = plan.Manual,
                        AgentName = entry.Name,
                        AgentFileContent = plan.CardContent,
                        ProjectPath = projectPath,
                        WorkingDirectory = deskPath,
                        ConversationId = plan.Manual ? null : snapshot.ConversationId.ToString(),
                        FromAgent = snapshot.FromAgent,
                        MessageBody = body,
                        Topics = AgentTopics.Split(snapshot.Topics),
                        Roster = BuildRoster(catalog, entry.Name, projectPath),
                        Ownership = SafeGetOwnership(projectPath, MdExplorer.Features.Agents.Workflow.ProjectFiles.Disk(deskPath)),
                        RetrievedMemory = plan.Manual ? null : await SafeRecallMemoryAsync(snapshot, entry, CancellationToken.None),
                        DeclaredTools = plan.ToolsNow.ToList(),
                        // La persona è dentro la copia e ha chiesto lei il rilancio; se la scheda è cambiata l'ha confermato.
                        Trusted = true,
                        RuntimeProvider = snapshot.StartProvider ?? entry.RuntimeProvider,
                        RuntimeModel = snapshot.StartProvider != null ? snapshot.StartModel : snapshot.StartModel ?? entry.RuntimeModel,
                        GitIdentity = await _worktree.AgentGitIdentityAsync(projectPath, entry.Name, CancellationToken.None),
                    }, CancellationToken.None);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "[Dispatcher] rilancio di '{Agent}' nella sua copia fallito", entry.Name);
                    outcome = LlmWakeOutcome.Fail(ex.Message);
                }
                LogLlmExecution(snapshot, entry, startedAt, outcome);

                if (!outcome.Success)
                {
                    error = outcome.Error ?? UiText.Say("il turno non è arrivato in fondo", "the turn did not complete");
                    return;
                }

                // Salvato a nome dell'agente e pubblicato SUL RAMO DELLA RICHIESTA (lo stesso dell'uscita dalla copia): la
                // richiesta resta una, con la versione nuova da approvare, e ricorda il turno del passo, da cui il giro
                // va avanti. La consegna normale sceglierebbe il nome del ramo dai file toccati: con la scheda ritoccata
                // ne nascerebbe un altro, e con lui una seconda richiesta.
                var notSaved = await _worktree.CommitAllAsAgentAsync(projectPath, entry.Name, deskPath,
                    UiText.Say($"deliverable {entry.Name} (rifatto nella copia)", $"deliverable {entry.Name} (redone in the copy)"), CancellationToken.None);
                if (notSaved != null)
                {
                    error = UiText.Say($"il commit del lavoro rifatto è fallito ({notSaved})", $"committing the redone work failed ({notSaved})");
                    return;
                }
                // Conta il lavoro dell'agente, anche quello salvato da un turno interrotto: i ritocchi della persona no.
                if (plan.NothingDelivered && !await _worktree.HasAgentCommitsAsync(projectPath, entry.Name, deskPath, CancellationToken.None))
                {
                    // Ancora nessun file: una consegna con i soli ritocchi della persona non sarebbe il lavoro dell'agente.
                    _logger.LogInformation("[Dispatcher] '{Agent}' rieseguito nella copia: ancora nessun file da consegnare.", entry.Name);
                    if (!AgentRunJobService.MarkNothingDelivered(_scopeFactory, run.ToString("N"), plan.RunId))
                        _deliveryReporter.ReportNothingDelivered(projectPath, entry.Name, plan.RunId, outcome.Output);
                    return;
                }
                var notPublished = await _mergeRequests.PublishCopyAsync(projectPath, entry.Name, deskPath, plan.LocalBranch, CancellationToken.None);
                if (notPublished != null)
                {
                    error = UiText.Say($"il lavoro rifatto non è stato pubblicato ({notPublished})", $"the redone work was not published ({notPublished})");
                    return;
                }
                var updated = plan.RequestId != null ? _mergeRequests.Get(plan.RequestId.Value)
                    : _mergeRequests.Pending(projectPath).FirstOrDefault(r => string.Equals(r.LocalBranch, plan.LocalBranch, StringComparison.Ordinal));
                if (updated == null)
                {
                    error = UiText.Say($"il lavoro è pubblicato sul ramo '{plan.LocalBranch}', ma senza una richiesta di approvazione", $"the work is published on the branch '{plan.LocalBranch}', but without an approval request");
                    return;
                }
                files = _mergeRequests.FilesOf(updated).Count;
                var publishedBranch = updated.PublishedBranch;
                try
                {
                    await _hubContext.Clients.All.SendAsync("agentMergeRequested", new
                    {
                        projectPath, agentName = entry.Name, branch = publishedBranch, files, requestId = updated?.Id, runId = plan.RunId,
                    });
                }
                catch (Exception ex) { _logger.LogWarning(ex, "[Dispatcher] notifica della consegna rifatta non inviata."); }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[Dispatcher] rilancio di '{Agent}' nella sua copia interrotto", entry.Name);
                error = ex.Message;
            }
            finally
            {
                _worktree.ReleaseSlot(deskPath);
                slot?.Dispose();
                _copyReruns.TryRemove(key, out _);
                await Tell(projectPath, entry.Name, error == null ? "done" : "error", error, files);
            }
        }

        private async Task Tell(string projectPath, string agentName, string phase, string error, int files)
        {
            try { await _hubContext.Clients.All.SendAsync(CopyRerunEvent, new { projectPath, agentName, phase, error, files }); }
            catch (Exception ex) { _logger.LogWarning(ex, "[Dispatcher] evento del rilancio nella copia non inviato."); }
        }
    }
}
