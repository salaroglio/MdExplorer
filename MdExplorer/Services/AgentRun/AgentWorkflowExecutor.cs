using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Ad.Tools.Dal.Extensions;
using MdExplorer.Abstractions.DB;
using MdExplorer.Abstractions.Entities.UserDB;
using MdExplorer.Features.Agents;
using MdExplorer.Features.Agents.Workflow;
using MdExplorer.Features.Agents.Workflow.Scheduler;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.AspNetCore.SignalR;

namespace MdExplorer.Services.AgentRun
{
    /// <summary>
    /// L'esecutore del workflow (S3): il ponte tra ciò che succede nel servizio (un lancio, una consegna, un'approvazione,
    /// un rifiuto, un pulsante, un «Avvia» dalla posta) e lo schedulatore. Scrive l'evento nel registro del giro, chiede
    /// allo schedulatore che cosa fare per i passi dei <b>propri</b> agenti, e lo fa: accoda l'incarico con il brief, o lo
    /// mette «da avviare». Senza un workflow attivo non fa niente: tutto resta come prima.
    /// </summary>
    /// <summary>Un giro appena avviato: l'id, il ramo in cui lavora, se è un ramo suo, e che cosa dire.</summary>
    public sealed record StartedRound(string Round, string Branch, bool OwnBranch, IReadOnlyList<string> Notes);

    public interface IAgentWorkflowExecutor
    {
        /// <summary>Il progetto ha un workflow configurato (anche se con errori: allora non si fa niente, e lo si dice).</summary>
        bool IsActive(string projectPath);

        /// <summary>Il titolo di un passo di un giro, dal workflow con cui il giro è nato (PW: ognuno ha il suo). Null se non c'è.</summary>
        string StepLabel(string projectPath, string roundId, string stepId);

        /// <summary>
        /// I passi che questo computer ha passato a un altro e che da 24 ore non danno notizie: un avviso ciascuno, una volta
        /// (17/10/2026, avviso di lavoro non processato). Quanti ne ha avvisati.
        /// </summary>
        int CheckStalledSteps(string projectPath, DateTime now);

        /// <summary>Un turno è finito: consegna, conclusione senza artefatto, o fallimento.</summary>
        void OnRunEnded(string projectPath, string agentName, string runId, Guid? triggerMessageId, AgentMergeRequest delivered, bool succeeded, string error);

        /// <summary>
        /// La persona ha approvato o rifiutato un artefatto. <paramref name="mergeCommit"/>: per un'approvazione, il commit
        /// del ramo principale in cui la versione approvata è entrata.
        /// </summary>
        void OnDecided(AgentMergeRequest request, string mergeCommit = null);

        /// <summary>«Fai ripartire» un lavoro rifiutato di un giro. False = non è di un giro: si fa come sempre.</summary>
        bool TryRework(AgentMergeRequest request);

        /// <summary>«Fai ripartire» un passo non riuscito di un giro: torna «da avviare» al suo responsabile.</summary>
        void RetryFailed(string projectPath, string roundId, string stepId);

        /// <summary>
        /// Un lavoro rifiutato di un giro che è già ripartito: nel registro il suo passo ha un tentativo dopo il suo. Non è
        /// più fermo, quindi non è «da fare». False anche per un lavoro che non è di un giro.
        /// </summary>
        bool IsSuperseded(AgentMergeRequest request);

        /// <summary>
        /// «Torna al passo» (D17): i passi di un agente che vengono prima di quello di questa consegna, a cui si può tornare. Vuota
        /// se la consegna non è di un giro.
        /// </summary>
        IReadOnlyList<ReturnTarget> ReturnTargets(AgentMergeRequest request);

        /// <summary>
        /// Dalla consegna ancora da approvare si torna a <paramref name="toStep"/> con una nota: la consegna si chiude, il passo
        /// riparte (subito se è mio, altrimenti «da avviare» al suo responsabile), quelli dopo si rifanno o si decidono. Throws
        /// con il motivo se non si può.
        /// </summary>
        ReturnDone ReturnToStep(AgentMergeRequest request, string toStep, string note);

        /// <summary>
        /// Per un lavoro rifiutato di un giro: quante volte si può ancora far ripartire. Null = senza limite, o non è di un giro
        /// (<paramref name="linked"/> dice quale dei due).
        /// </summary>
        int? ReworksLeft(AgentMergeRequest request, out bool linked, out string why);

        /// <summary>
        /// La persona ha premuto un pulsante sotto un messaggio. False = il workflow non lo gestisce: si risponde all'agente come
        /// sempre. <paramref name="assign"/>: a chi va ogni passo che il pulsante fa partire, per gli agenti di un team (W22).
        /// Throws <see cref="InvalidOperationException"/>, con cosa fare, se manca una scelta o non va bene.
        /// </summary>
        /// <paramref name="values"/>: i valori che la persona ha scritto per l'esito di un suo passo (workflow v3, F4).
        bool TryReply(string projectPath, AgentMessage answered, ResolvedReply chosen, IReadOnlyDictionary<string, string> assign = null,
            IReadOnlyDictionary<string, string> values = null);

        /// <summary>
        /// Il «tocca a te» del passo di una persona non aspetta più un esito: l'ha dato, o il passo non c'è più. Per la posta:
        /// un messaggio chiuso non è «da fare».
        /// </summary>
        bool IsPersonStepClosed(AgentMessage message);

        /// <summary>I passi che un pulsante farebbe partire, con chi ne può rispondere: per far scegliere chi preme (W22).</summary>
        IReadOnlyList<ReplyTarget> ReplyTargets(string projectPath, AgentMessage answered, string replyId);

        /// <summary>
        /// Chi ha un passo «da avviare» lo passa a un collega che risponde dello stesso agente (W22: per esempio perché va in
        /// ferie). Throws <see cref="InvalidOperationException"/>, con cosa fare, quando non si può.
        /// </summary>
        void PassTo(AgentMessage held, string toEmail, string note);

        /// <summary>
        /// «Prendo io»: il passo era di chi non risponde più dell'agente e l'agente ha un team; lo prende chi ne risponde, da
        /// questo computer. Il registro lo scrive, e il passo riparte da qui (da avviare, o da approvare).
        /// </summary>
        void TakeOver(string projectPath, string roundId, string stepId);

        /// <summary>
        /// Il responsabile ha avviato un passo «da avviare». <paramref name="entries"/>: gli entry point che ha compilato
        /// (01/12/2026); restano nel registro, nell'evento di avvio.
        /// </summary>
        void OnOwnerStarted(AgentMessage message, IReadOnlyDictionary<string, string> entries = null);

        /// <summary>
        /// I workflow del progetto che si possono avviare (sprint 2026-12-01-Il-Workflow-Al-Centro, D1): hanno almeno un passo
        /// che parte con l'avvio del workflow. Per ognuno le variabili iniziali da chiedere.
        /// </summary>
        IReadOnlyList<StartableWorkflow> Startable(string projectPath);

        /// <summary>
        /// Come <see cref="Startable(string)"/>, dal ramo scelto come ramo di partenza (F4a del ramo del workflow): il ramo
        /// corrente si legge dalla cartella, un altro dal suo commit (origin, o solo locale). Throws con il motivo se il ramo non
        /// c'è o i suoi workflow non si leggono.
        /// </summary>
        IReadOnlyList<StartableWorkflow> Startable(string projectPath, string branch);

        /// <summary>Le modifiche non salvate della cartella (D13), dalla radice del repository: quelle che l'avvio può spostare o salvare.</summary>
        IReadOnlyList<string> PendingChanges(string projectPath);

        /// <summary>
        /// Avvia un workflow: apre un giro con le variabili iniziali, e i passi di lancio toccano ai loro responsabili (o
        /// partono da soli, se l'hanno scelto). Torna l'id del giro. Throws <see cref="InvalidOperationException"/>, con che
        /// cosa fare, se il workflow non si può avviare o manca un valore.
        /// </summary>
        /// <param name="assign">Per gli step che partono con l'avvio e hanno più responsabili: a chi va (un'email), o
        /// <c>@any</c> / assente = il primo disponibile (17/12/2026).</param>
        StartedRound StartWorkflow(string projectPath, string workflowDocument, IReadOnlyDictionary<string, string> values,
            bool ownBranch = false, string baseBranch = null, bool carryChanges = false, string branchName = null,
            IReadOnlyDictionary<string, string> assign = null);

        /// <summary>Il ramo corrente del progetto, quello che la finestra di avvio propone come ramo di partenza. Null con HEAD staccato.</summary>
        string CurrentBranchOf(string projectPath);

        /// <summary>Gli entry point di un passo «da avviare»: che cosa il responsabile deve (o può) scrivere prima di avviarlo.</summary>
        IReadOnlyList<EntryPoint> EntryPoints(AgentMessage held);

        /// <summary>
        /// La scheda del passo per chi ne risponde («Il passo in vista», D6): l'incarico in attesa, diviso in ciò che la
        /// persona deve sapere. Calcolata dal workflow e dal giro di adesso. Null se il messaggio non è di un giro, o se
        /// l'incarico non si ricompone (il motivo va nel log).
        /// </summary>
        MdExplorer.Features.Agents.Workflow.StepSheet StepSheet(AgentMessage held);

        /// <summary>
        /// I passi dei workflow del progetto in cui lavora <paramref name="agent"/> («Il passo in vista», F2): da qui la
        /// finestra degli agenti apre la mappa con il passo in evidenza. Vuoto = l'agente non è in nessun workflow.
        /// </summary>
        IReadOnlyList<AgentWorkflowStep> StepsOf(string projectPath, string agent);

        /// <summary>
        /// La mappa di un workflow con «sei qui» sul passo <paramref name="step"/> (null = nessuno), come diagramma PlantUML.
        /// Il workflow è quello del giro <paramref name="roundId"/>, se dato, altrimenti il documento <paramref name="document"/>
        /// fra quelli del progetto. Un workflow che non c'è o non si legge: <see cref="InvalidOperationException"/> che dice quale.
        /// </summary>
        /// <param name="closeUp">True = il passo da vicino (F3) al posto della mappa: serve <paramref name="step"/>, di un agente.</param>
        WorkflowMapView WorkflowMap(string projectPath, string document, string roundId, string step, bool closeUp = false, string youAreHere = null);

        /// <summary>Le richieste di modifica del progetto («Il passo in vista», D7), dalla più recente: lette dal registro com'è su questo computer.</summary>
        IReadOnlyList<ChangeRequestView> ChangeRequests(string projectPath);
        /// <summary>Chiede una modifica a chi risponde del passo vicino. <paramref name="direction"/>: <c>before</c> o <c>after</c>.</summary>
        ChangeRequestView AskChange(string projectPath, string document, string roundId, string step, string other, string direction, string what, string why);
        /// <summary>Chi risponde del passo vicino dice che l'ha fatta (e il giro, se c'è, la prende subito) o perché no.</summary>
        (ChangeRequestView Request, RoundAdoption Adoption) DecideChange(string projectPath, string id, bool done, string note);
        /// <summary>Chi ha chiesto ha visto l'esito: la richiesta esce dalla sua posta.</summary>
        void MarkChangeSeen(string projectPath, string id);
        /// <summary>Il contesto di una richiesta, da dare a MarkAgent prima di farla.</summary>
        string ChangeBriefing(string projectPath, string id);
        /// <summary>«Vale subito» (D8): il giro aperto prende legami e interfacce del workflow com'è adesso.</summary>
        RoundAdoption AdoptWorkflow(string projectPath, string roundId);

        /// <summary>
        /// Il ramo in cui entra il lavoro di un giro (F0 del ramo del workflow, 04/12/2026). Null se il giro è nato prima e
        /// non lo ricorda: allora i suoi passi entravano nel ramo predefinito.
        /// </summary>
        string RoundBranch(string projectPath, string roundId);

        /// <summary>D20: il giro in cui si può entrare (ha un ramo suo, non è finito né annullato); throws con il perché.</summary>
        RoundCopy RoundToEnter(string projectPath, string roundId);
        IReadOnlyDictionary<string, CopyRoundStep> RoundStepsOfActivities(string projectPath, IEnumerable<string> activityIds);
        /// <summary>L'ultimo step del giro dato a <paramref name="agent"/>: per le copie del 16/12 senza attività salvata.</summary>
        CopyRoundStep LatestRoundStepOf(string projectPath, string agent, string roundId);
        /// <summary>A chi è aperto lo step della richiesta («il primo disponibile»); vuoto se non è aperto.</summary>
        IReadOnlyList<string> OpenTo(AgentMessage held);
        IReadOnlyList<string> RoundsWithCopy(string projectPath);

        /// <summary>D20: crea la copia del giro su questo computer, se non c'è; throws con il perché.</summary>
        RoundCopy EnsureRoundCopy(string projectPath, string roundId);

        /// <summary>D20: che cosa nella copia del giro non è salvato (file e commit non pubblicati).</summary>
        IReadOnlyList<string> RoundCopyUnsaved(string projectPath, string roundId, string branch);

        /// <summary>D20: dove la persona scrive per il giro: la copia, se il giro ha un ramo suo; altrimenti la cartella del progetto.</summary>
        string RoundWorkFolder(string projectPath, string roundId);

        /// <summary>Il ramo del giro, se il giro ne ha uno suo ed è ancora aperto; null altrimenti.</summary>
        string RoundBranchOf(string projectPath, string roundId);

        /// <summary>D20: toglie le copie pulite dei giri finiti o annullati.</summary>
        void SweepRoundCopies(string projectPath);

        /// <summary>
        /// Il progetto com'è nel ramo di un giro al suo ultimo commit (D16 del ramo del workflow, 06/12/2026): da lì si leggono
        /// la scheda dell'agente e le responsabilità quando l'agente parte. Con <paramref name="fetch"/> il ramo si scarica
        /// prima da origin. Null per un giro senza un ramo suo (che legge dalla cartella). Throws con il perché se il ramo
        /// non si trova o non si scarica.
        /// </summary>
        MdExplorer.Features.Agents.Workflow.ProjectFiles RoundFiles(string projectPath, string roundId, bool fetch);

        /// <summary>
        /// D19: i file che definiscono il workflow (schede degli agenti, skill, responsabilità, workflow, sezioni degli agenti di
        /// <c>.development.yml</c>, istruzioni generali) cambiati nel ramo del giro rispetto a <paramref name="target"/> (null: il
        /// ramo di partenza), più quelli aggiunti a mano in <paramref name="extra"/>. Throws con il perché.
        /// </summary>
        RoundStructure Structure(string projectPath, string roundId, string target, IReadOnlyCollection<string> extra = null);

        /// <summary>D19, «vedi»: le differenze di un file fra il ramo scelto e il ramo del giro.</summary>
        string StructureDiff(string projectPath, string roundId, string target, string path);

        /// <summary>D19: un commit a nome della persona in <paramref name="target"/> con solo i file scelti, presi dal ramo del giro, pubblicato.</summary>
        Task<StructureCarried> CarryStructureAsync(string projectPath, string roundId, string target, IReadOnlyList<StructureChoice> choices, CancellationToken ct = default);

        /// <summary>D18: la consegna è il lavoro di un passo di un giro.</summary>
        bool IsRoundDelivery(AgentMergeRequest request);

        /// <summary>D18: i file del workflow cambiati nel ramo di una consegna ancora da decidere, rispetto al ramo in cui entrerebbe.</summary>
        RoundStructure DeliveryStructure(AgentMergeRequest request, IReadOnlyCollection<string> extra = null);

        /// <summary>D18: le differenze di un file fra la consegna e il ramo in cui entrerebbe.</summary>
        string DeliveryStructureDiff(AgentMergeRequest request, string path);

        /// <summary>D18: prima di chiudere una consegna senza autorizzarla, porta i file scelti nel ramo in cui sarebbe entrata.</summary>
        Task<StructureCarried> CarryFromDeliveryAsync(AgentMergeRequest request, IReadOnlyList<StructureChoice> choices, CancellationToken ct = default);

        /// <summary>D18: prima di annullare un giro con il suo ramo, porta i file scelti nel ramo di partenza.</summary>
        Task<StructureCarried> CarryBeforeCancelAsync(string projectPath, string roundId, IReadOnlyList<StructureChoice> choices, CancellationToken ct = default);

        /// <summary>«Fondi nel ramo di partenza»: in conflitto non cambia niente e dice i file.</summary>
        Task<RoundBranchEnded> MergeRoundAsync(string projectPath, string roundId, CancellationToken ct = default);

        /// <summary>«Tienilo come ramo di progetto»: il ramo del giro prende il nome dato, con la sua origine registrata.</summary>
        RoundBranchEnded KeepAsProject(string projectPath, string roundId, string name);

        /// <summary>
        /// L'incarico di un passo «da avviare» con gli entry point compilati: il prompt dell'agente riempito anche con quelli.
        /// Null se il passo non ne ha (l'incarico resta com'è). Throws <see cref="InvalidOperationException"/> se manca un
        /// entry point obbligatorio.
        /// </summary>
        string StartBody(AgentMessage held, IReadOnlyDictionary<string, string> entries);

        /// <summary>
        /// «Rilancia l'agente qui» (04/12/2026): l'incarico di un passo già consegnato, ricomposto con il prompt della scheda
        /// <b>della copia</b> e i valori del giro di allora. Null se l'incarico non viene da un giro (resta il suo testo).
        /// Throws <see cref="InvalidOperationException"/>, con che cosa fare, se la scheda della copia non ha più un lavoro
        /// solo con il suo prompt o l'incarico non si compone più.
        /// </summary>
        CopyRedo RedoInCopy(AgentMessage assignment, string copyCardContent, IReadOnlyDictionary<string, string> newValues);

        /// <summary>Il responsabile ha scelto l'avvio automatico dei passi di questo agente (D7/D9: una scelta sua, nel suo MDE).</summary>
        bool AutoStart(string projectPath, string agent);
        void SetAutoStart(string projectPath, string agent, bool enabled);

        /// <summary>Il responsabile non ha avviato un passo «da avviare».</summary>
        void OnOwnerDeclined(AgentMessage message, string reason);

        /// <summary>
        /// Dopo un cambio di responsabile (una delega, la sua fine): i passi in sospeso dei giri seguono l'agente. Su questo
        /// computer ricompaiono quelli degli agenti diventati miei («da avviare», consegne da approvare); quelli degli agenti
        /// non più miei escono dalla posta, con il motivo. Poi lo schedulatore fa partire ciò che ora tocca a me.
        /// </summary>
        void Reconcile(string projectPath, bool refresh = true);
        /// <summary>Allinea il registro dei giri a origin, senza accavallarsi con chi lo sta scrivendo.</summary>
        void RefreshLedger(string projectPath);

        /// <summary>
        /// Perché questa persona non può decidere su un passo di un giro (ne risponde un altro); null se può, o se non è di un
        /// giro. Un passo ha un solo computer che ne scrive il registro.
        /// </summary>
        string NotYours(AgentMessage message);

        /// <summary>Come sopra, per una richiesta di approvazione: vale solo se è di un giro.</summary>
        string NotYours(AgentMergeRequest request);

        /// <summary>
        /// A che punto sono i giri aperti dal messaggio di un turno (chi ha premuto il pulsante li segue da lì): una riga per
        /// passo, letta dal registro. Vuoto se quel turno non ha aperto giri.
        /// </summary>
        IReadOnlyList<RoundProgress> ProgressOfRun(string projectPath, string runId);

        /// <summary>I giri del progetto, dal più recente: per la posta, dove ogni giro è una voce con i suoi passi e i suoi messaggi.</summary>
        IReadOnlyList<RoundSummary> Rounds(string projectPath);

        /// <summary>
        /// «Annulla il giro» (30/11/2026): lo annulla chi l'ha lanciato. Il registro lo scrive e lo pubblica; su questo computer
        /// gli incarichi del giro escono dalla posta, i turni in corso si fermano, le consegne da approvare si chiudono. Gli
        /// altri computer fanno lo stesso quando lo leggono. Throws <see cref="InvalidOperationException"/> (giro concluso o
        /// inesistente) e <see cref="UnauthorizedAccessException"/> (non l'hai lanciato tu), con il perché.
        /// </summary>
        RoundCancellation Cancel(string projectPath, string roundId, string note);

        /// <summary>Il giro è annullato: niente di suo riparte (per la posta, che non ritenta i suoi incarichi).</summary>
        bool IsCancelled(string projectPath, string roundId);

        /// <summary>
        /// Un agente consegna, durante il suo turno, un valore che il suo passo calcola per il giro (metodo del 30/11/2026,
        /// strumento MCP <c>SetRoundValue</c>). Il valore resta in attesa e va nel registro quando il turno finisce. Restituisce
        /// che cosa manca ancora; throws <see cref="InvalidOperationException"/> con che cosa fare se il valore non va.
        /// </summary>
        string SetRoundValue(MdExplorer.Features.Agents.RunTokenClaims claims, string name, string value);

        /// <summary>
        /// Ciò che un agente ha scritto alla persona durante uno step va anche nel registro del giro, intero (22/12/2026): si legge
        /// da qualunque computer. Fuori da un giro non fa niente. Un problema si scrive nel log: il messaggio è già in posta.
        /// </summary>
        void RecordMessage(MdExplorer.Features.Agents.RunTokenClaims claims, Guid messageId, string body, string repliesJson);

        /// <summary>I messaggi degli agenti salvati nel registro del giro.</summary>
        IReadOnlyList<RoundMessage> RoundMessages(string projectPath, string roundId);

        /// <summary>
        /// Archivia i giri per tutto il progetto, o li riporta in posta. Throws <see cref="UnauthorizedAccessException"/> se chi
        /// chiede non può, <see cref="InvalidOperationException"/> se il giro non c'è o è in corso.
        /// </summary>
        void ArchiveRounds(string projectPath, IReadOnlyCollection<string> roundIds, bool archived);

        /// <summary>
        /// I giri fuori dalla posta e i turni dei loro messaggi: quelli archiviati nel registro, e quelli di
        /// <paramref name="markedHere"/> (i segni di prima del 22/12/2026, solo di questo computer) su cui il registro non dice niente.
        /// </summary>
        ArchivedRoundSet ArchivedRounds(string projectPath, ICollection<string> markedHere);
    }

    /// <summary>Un workflow che si può avviare, con le sue variabili iniziali.</summary>
    /// <summary>Un passo di un workflow del progetto in cui lavora un agente.</summary>
    public sealed class AgentWorkflowStep
    {
        public string Document { get; init; }
        public string Workflow { get; init; }
        public string Step { get; init; }
        public string Label { get; init; }
    }

    /// <summary>La mappa di un workflow: il titolo e il diagramma.</summary>
    public sealed class WorkflowMapView
    {
        public string Title { get; init; }
        public string Step { get; init; }
        public string Plantuml { get; init; }
    }

    /// <summary>Uno step che parte con l'avvio e ha più responsabili: il primo disponibile, o una persona scelta.</summary>
    public sealed class StartChoice
    {
        public string Step { get; init; }
        public string Label { get; init; }
        public string Agent { get; init; }
        public IReadOnlyList<AgentOwnerPerson> Owners { get; init; }
    }

    public sealed class StartableWorkflow
    {
        /// <summary>Il documento del workflow, dalla radice del progetto: è il suo nome per chi lo avvia.</summary>
        public string Document { get; init; }
        public string Title { get; init; }
        public string Description { get; init; }
        public IReadOnlyList<MdExplorer.Features.Agents.Workflow.WorkflowVariableSources.LaunchVariable> Variables { get; init; }
        /// <summary>I passi che partono con l'avvio, con il loro agente.</summary>
        public IReadOnlyList<string> FirstSteps { get; init; }
        /// <summary>Gli step che partono con l'avvio e hanno più responsabili: si sceglie a chi vanno (17/12/2026).</summary>
        public IReadOnlyList<StartChoice> Choices { get; init; } = Array.Empty<StartChoice>();
        /// <summary>I ruoli che lo avviano (<c>launch.by</c>); vuoto: chiunque.</summary>
        public IReadOnlyList<string> LaunchBy { get; init; } = Array.Empty<string>();
        /// <summary>Chi guarda lo può avviare.</summary>
        public bool CanLaunch { get; init; } = true;
        /// <summary>Perché no: «lo avvia il ruolo Account manager (Maria Rossi)». Null se lo può avviare.</summary>
        public string LaunchNote { get; init; }
        /// <summary>La parte fissa del nome del ramo del giro: <c>workflow/&lt;workflow&gt;/</c>.</summary>
        public string BranchBase { get; init; }
        /// <summary>I pezzi dell'ultima parte del nome del ramo (<c>"branch": { "from": [ … ] }</c>); vuoto: la data.</summary>
        public IReadOnlyList<string> BranchPieces { get; init; } = Array.Empty<string>();
    }

    /// <summary>L'incarico ricomposto per il rilancio nella copia: il testo, e i parametri nuovi del prompt della copia.</summary>
    public sealed class CopyRedo
    {
        public string Body { get; init; }
        /// <summary>I parametri che il prompt della copia ha in più del giro: il valore lo dà chi rilancia.</summary>
        public IReadOnlyList<EntryPoint> NewValues { get; init; } = Array.Empty<EntryPoint>();
        /// <summary>Quelli ancora senza valore: finché ce n'è uno non si rilancia.</summary>
        public IReadOnlyList<string> Missing { get; init; } = Array.Empty<string>();
    }

    /// <summary>Un entry point di un passo: un valore che dà il responsabile avviandolo.</summary>
    public sealed class EntryPoint
    {
        public string Id { get; init; }
        /// <summary>Che cosa chiedere: l'etichetta scritta nel workflow, o la descrizione del parametro.</summary>
        public string Label { get; init; }
        public bool Required { get; init; }
        /// <summary>Il valore dato la volta prima (un rifacimento lo ripropone).</summary>
        public string Value { get; init; }
    }

    /// <summary>Un giro, visto dalla posta.</summary>
    public sealed class RoundSummary
    {
        public string Id { get; init; }
        /// <summary>Il titolo del workflow («Gara»).</summary>
        public string Title { get; init; }
        /// <summary>I valori del giro (il bando: «NC-2027-014»), nell'ordine delle variabili del workflow.</summary>
        public IReadOnlyList<string> Values { get; init; } = Array.Empty<string>();
        /// <summary>I valori del giro col loro nome, nell'ordine delle variabili del workflow: la posta li mostra uno per riga.</summary>
        public IReadOnlyList<KeyValuePair<string, string>> NamedValues { get; init; } = Array.Empty<KeyValuePair<string, string>>();
        public DateTime StartedAt { get; init; }
        public string StartedBy { get; init; }
        /// <summary>L'ultimo evento del giro: per ordinare e per dire «aggiornato».</summary>
        public DateTime LastActivityAt { get; init; }
        /// <summary>Tutti i passi sono conclusi (approvati, conclusi, non avviati per scelta, falliti).</summary>
        public bool Finished { get; init; }
        /// <summary>
        /// Non concluso ma fermo: nessun passo può più andare avanti senza che qualcuno ne faccia ripartire uno rifiutato,
        /// non avviato o fallito (<see cref="WorkflowScheduler.IsStopped"/>). Si può archiviare come un giro concluso.
        /// </summary>
        public bool Stopped { get; init; }
        /// <summary>Annullato da chi l'ha lanciato (30/11/2026): si archivia come un giro concluso.</summary>
        public bool Cancelled { get; init; }
        public string CancelledBy { get; init; }
        public string CancelNote { get; init; }
        /// <summary>Chi guarda può annullarlo: l'ha lanciato lui, e il giro non è concluso né già annullato.</summary>
        public bool CanCancel { get; init; }
        /// <summary>Giro aperto che chi guarda non può annullare: chi può (per il pulsante spento). Null negli altri casi.</summary>
        public string WhyNotCancel { get; init; }
        /// <summary>L'archiviazione in vigore nel registro, valida per tutti; null se non c'è.</summary>
        public RoundArchiving ArchivedBy { get; init; }
        /// <summary>Giro chiuso che chi guarda non può archiviare per tutti: chi può. Null negli altri casi.</summary>
        public string WhyNotArchive { get; init; }
        public int StepsDone { get; init; }
        public int StepsTotal { get; init; }
        public IReadOnlyList<RoundProgress> Steps { get; init; } = Array.Empty<RoundProgress>();
        /// <summary>Il ramo in cui entra il lavoro del giro (il suo, o quello corrente all'avvio); null per un giro di prima del 04/12/2026.</summary>
        public string Branch { get; init; }
        /// <summary>Il ramo di partenza, solo per un giro con un ramo suo (F3).</summary>
        public string BaseBranch { get; init; }
        /// <summary>Come è finito il ramo del giro (F5): <c>fuso</c> o <c>ramo-di-progetto</c>; null finché non è finito.</summary>
        public string EndedHow { get; init; }
        /// <summary>Il ramo in cui è stato fuso, o il nome del ramo di progetto.</summary>
        public string EndedBranch { get; init; }
        /// <summary>I turni di lavoro del giro: i messaggi scritti da questi turni sono messaggi del giro.</summary>
        public IReadOnlyList<string> Runs { get; init; } = Array.Empty<string>();
    }

    /// <summary>Un passo di un giro visto da chi lo aspetta.</summary>
    public sealed class RoundProgress
    {
        public string Id { get; init; }
        public string Round { get; init; }
        public string Step { get; init; }
        public string Label { get; init; }
        public string Agent { get; init; }
        /// <summary>Il passo di una persona: il suo ruolo (e <see cref="Agent"/> è null).</summary>
        public string Person { get; init; }
        /// <summary>Chi ne risponde, se si sa.</summary>
        public string Owner { get; init; }
        /// <summary>Il passo è di chi non risponde più dell'agente e io posso prenderlo («Prendo io»).</summary>
        public bool CanTake { get; init; }
        /// <summary>«Fai ripartire»: il passo è fermo e può tornare «da avviare».</summary>
        public bool CanRestart { get; init; }
        /// <summary>waiting · tostart · asked (tocca a una persona) · declined · working · approval · approved · rejected · done · failed · cancelled (non finito, e il giro è annullato)</summary>
        public string State { get; init; }
        public string Note { get; init; }
        /// <summary>
        /// Il turno che ha consegnato (o concluso) il passo non ha scritto alla persona: la scheda dell'agente lo chiede, il
        /// modello a volte se ne dimentica. Lo si dice, così chi segue il giro non aspetta un messaggio che non arriverà.
        /// </summary>
        public bool Silent { get; init; }
    }

    /// <summary>Un passo che un pulsante fa partire, e chi ne può rispondere.</summary>
    public sealed class ReplyTarget
    {
        public string Step { get; init; }
        public string Label { get; init; }
        public string Agent { get; init; }
        /// <summary>Il passo di una persona: il suo ruolo (e <see cref="Agent"/> è null).</summary>
        public string Person { get; init; }
        public IReadOnlyList<AgentOwnerPerson> Owners { get; init; } = Array.Empty<AgentOwnerPerson>();
        /// <summary>Più responsabili: chi preme deve scegliere.</summary>
        public bool NeedsChoice => Owners.Count > 1;
    }

    public partial class AgentWorkflowExecutor : IAgentWorkflowExecutor
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly MdExplorer.Services.IProjectMetadataService _metadata;
        private readonly IAgentWakeGuard _wakeGuard;
        private readonly MdExplorer.Services.Federation.IEffectiveOwnerIdentity _identity;
        private readonly IAgentMailbox _mailbox;
        private readonly IRoundStore _store;
        private readonly IBranchLineage _lineage;
        private readonly MdExplorer.Services.IProjectOwnershipService _ownership;
        private readonly IWorkflowBell _bell;
        private readonly Microsoft.AspNetCore.SignalR.IHubContext<MdExplorer.Hubs.MonitorMDHub> _hub;
        private readonly ILogger<AgentWorkflowExecutor> _logger;

        /// <summary>Un lock per progetto: registro e git di un progetto si toccano uno alla volta.</summary>
        /// <summary>Gli avvisi «bloccato» già dati: lo schedulatore ripete l'azione finché la causa resta, l'avviso no.</summary>
        private readonly ConcurrentDictionary<string, byte> _told = new();
        private readonly IAgentWorktreeManager _worktrees;
        /// <summary>Il workflow di un giro con le schede del suo ramo, per commit del ramo (D16): si rilegge solo quando il ramo cambia.</summary>
        private readonly ConcurrentDictionary<string, WorkflowDescriptor> _boundAt = new();
        /// <summary>Le responsabilità del ramo di un giro, per commit del ramo (D16).</summary>
        private readonly ConcurrentDictionary<string, IReadOnlyList<OwnershipEntry>> _tableAt = new();

        /// <summary>La lingua dell'interfaccia: incarichi e avvisi in posta la seguono (16/10/2026).</summary>
        private readonly MdExplorer.Features.Services.IUiLanguage _language;
        private readonly IOverdueWorkWatcher _overdue;
        /// <summary>I turni in corso: per fermare quelli di un giro annullato.</summary>
        private readonly MdExplorer.Features.Agents.IAgentActivityBoard _board;
        /// <summary>
        /// I valori calcolati consegnati da un turno ancora in corso (turno senza trattini → valore → testo): vanno nel
        /// registro con l'evento di fine. Un turno che non finisce in questo processo (MDE chiuso) non ha finito il passo.
        /// </summary>
        private readonly ConcurrentDictionary<string, ConcurrentDictionary<string, string>> _computed = new(StringComparer.OrdinalIgnoreCase);

        public AgentWorkflowExecutor(
            IServiceScopeFactory scopeFactory,
            MdExplorer.Services.IProjectMetadataService metadata,
            IAgentWakeGuard wakeGuard,
            MdExplorer.Services.Federation.IEffectiveOwnerIdentity identity,
            IAgentMailbox mailbox,
            IRoundStore store,
            MdExplorer.Services.IProjectOwnershipService ownership,
            IWorkflowBell bell,
            Microsoft.AspNetCore.SignalR.IHubContext<MdExplorer.Hubs.MonitorMDHub> hub,
            ILogger<AgentWorkflowExecutor> logger,
            MdExplorer.Features.Services.IUiLanguage language,
            IOverdueWorkWatcher overdue,
            MdExplorer.Features.Agents.IAgentActivityBoard board,
            IBranchLineage lineage,
            IAgentWorktreeManager worktrees)
        {
            _lineage = lineage;
            _worktrees = worktrees;
            _board = board;
            _language = language;
            _overdue = overdue;
            _bell = bell;
            _hub = hub;
            _ownership = ownership;
            _store = store;
            _scopeFactory = scopeFactory;
            _metadata = metadata;
            _wakeGuard = wakeGuard;
            _identity = identity;
            _mailbox = mailbox;
            _logger = logger;
        }

        public bool IsActive(string projectPath) => Configured(projectPath);

        public string CurrentBranchOf(string projectPath) => CurrentBranch(projectPath, out _);

        public string StepLabel(string projectPath, string roundId, string stepId)
            => string.IsNullOrWhiteSpace(stepId) ? null : WorkflowFor(projectPath, roundId)?.Step(stepId)?.Label;

        // ---- gli eventi ----

        public string SetRoundValue(MdExplorer.Features.Agents.RunTokenClaims claims, string name, string value)
        {
            string Say(string it, string en) => MdExplorer.Features.Services.UiText.Say(it, en);
            if (claims == null) throw new ArgumentNullException(nameof(claims));
            var link = claims.TriggerMessageId != null ? LinkOfMessage(claims.TriggerMessageId.Value) : LinkOfRun(claims.ProjectPath, claims.RunId.ToString("N"));
            if (link == null)
                throw new InvalidOperationException(Say("Il tuo turno non è uno step di un giro: non ci sono valori da consegnare.", "Your turn is not a step of a round: there are no values to deliver."));
            if (CancellationOf(claims.ProjectPath, link.RoundId) is { } cancelled)
                throw new InvalidOperationException(WhyCancelled(cancelled));
            var step = WorkflowFor(claims.ProjectPath, link.RoundId)?.Step(link.Step);
            if (step == null)
                throw new InvalidOperationException(Say($"Lo step «{link.Step}» del giro {link.RoundId} non si trova più nel suo workflow.", $"Step «{link.Step}» of round {link.RoundId} is no longer in its workflow."));
            if (!Same(step.Agent, claims.AgentName))
                throw new InvalidOperationException(Say($"Lo step «{step.Label}» è di '{step.Agent}', non tuo.", $"Step «{step.Label}» belongs to '{step.Agent}', not to you."));
            if (step.Computes.Count == 0)
                throw new InvalidOperationException(Say($"Lo step «{step.Label}» non calcola valori per il giro: non c'è niente da consegnare.", $"Step «{step.Label}» computes no values for the round: there is nothing to deliver."));
            var key = (name ?? "").Trim();
            if (!step.Computes.ContainsKey(key))
                throw new InvalidOperationException(Say($"«{key}» non è un valore dello step «{step.Label}»: i suoi valori sono {string.Join(", ", step.Computes.Keys)}.",
                                                        $"«{key}» is not a value of step «{step.Label}»: its values are {string.Join(", ", step.Computes.Keys)}."));
            if (string.IsNullOrWhiteSpace(value))
                throw new InvalidOperationException(Say($"Il valore di «{key}» è vuoto: consegna il valore che hai calcolato.", $"The value of «{key}» is empty: deliver the value you computed."));

            var values = _computed.GetOrAdd(RunKey(claims.RunId.ToString("N")), _ => new ConcurrentDictionary<string, string>(StringComparer.Ordinal));
            values[key] = value.Trim();
            var left = step.Computes.Keys.Where(k => !values.ContainsKey(k)).ToList();
            _logger.LogInformation("[Workflow] giro {Round}: «{Step}» ha consegnato il valore '{Name}'", link.RoundId, step.Label, key);
            return left.Count == 0
                ? Say($"«{key}» consegnato. Hai consegnato tutti i valori dello step «{step.Label}».", $"«{key}» delivered. You have delivered all the values of step «{step.Label}».")
                : Say($"«{key}» consegnato. Mancano ancora: {string.Join(", ", left)}.", $"«{key}» delivered. Still missing: {string.Join(", ", left)}.");
        }

        private static string RunKey(string runId) => (runId ?? "").Replace("-", "").ToLowerInvariant();

        public void OnRunEnded(string projectPath, string agentName, string runId, Guid? triggerMessageId, AgentMergeRequest delivered, bool succeeded, string error)
        {
            // I valori consegnati dal turno: si tolgono comunque, anche se il turno non è di un giro o il giro è annullato.
            var pending = runId != null && _computed.TryRemove(RunKey(runId), out var p) ? p : null;
            var link = triggerMessageId != null ? LinkOfMessage(triggerMessageId.Value) : LinkOfRun(projectPath, runId);
            if (link == null) return;
            var wf = WorkflowFor(projectPath, link.RoundId);
            var step = wf?.Step(link.Step);
            if (step == null) return;

            if (CancellationOf(projectPath, link.RoundId) is { } cancelled)
            {
                // Il turno è finito (o è stato fermato) dopo l'annullamento: il registro non lo scrive, la consegna si chiude.
                _logger.LogInformation("[Workflow] giro {Round} annullato: la fine di «{Step}» non si registra", link.RoundId, step.Label);
                if (delivered != null) CloseRequests(projectPath, new[] { delivered.Id }, null, WhyCancelled(cancelled));
                return;
            }

            // I valori calcolati (v4): per variabile, e quelli che il turno non ha consegnato.
            var values = step.Computes.Where(kv => pending != null && pending.ContainsKey(kv.Key)).ToDictionary(kv => kv.Value, kv => pending[kv.Key], StringComparer.Ordinal);
            var missing = step.Computes.Keys.Where(k => pending == null || !pending.ContainsKey(k)).ToList();
            var missingNote = missing.Count == 0 ? null : MdExplorer.Features.Services.UiText.Say(
                $"«{step.Label}» non ha consegnato {(missing.Count == 1 ? "il valore" : "i valori")} {string.Join(", ", missing)}: si consegnano con lo strumento SetRoundValue, prima di finire.",
                $"«{step.Label}» did not deliver the value{(missing.Count == 1 ? "" : "s")} {string.Join(", ", missing)}: they are delivered with the SetRoundValue tool, before finishing.");

            RoundEvent evt;
            if (delivered != null)
                evt = new RoundEvent
                {
                    Type = RoundEventType.Delivered, Branch = delivered.PublishedBranch, Commit = delivered.HeadSha, Run = runId,
                    Files = DeliveredFiles(delivered), Values = values.Count > 0 ? values : null,
                };
            else if (succeeded && step.Produces.Count > 0)
                // Doveva consegnare e non l'ha fatto: è un fallimento che si dice, non un «concluso» che fa andare avanti.
                evt = new RoundEvent { Type = RoundEventType.Failed, Run = runId, Note = $"«{step.Label}» doveva consegnare {string.Join(", ", step.Produces)} e non ha scritto niente." };
            else if (succeeded && missingNote != null)
                // Senza i suoi valori i passi dopo partirebbero sul vuoto: il passo non è finito, e lo si dice.
                evt = new RoundEvent { Type = RoundEventType.Failed, Run = runId, Note = missingNote };
            else if (succeeded)
                evt = new RoundEvent { Type = RoundEventType.Done, Run = runId, Values = values.Count > 0 ? values : null };
            else
                evt = new RoundEvent { Type = RoundEventType.Failed, Run = runId, Note = error };

            evt.At = DateTime.UtcNow; evt.By = Me(projectPath); evt.Round = link.Round; evt.Attempt = link.Attempt;
            Locked(projectPath, () => Write(projectPath, link.RoundId, step, evt, $"giro {link.RoundId}: «{step.Label}» {Verb(evt.Type)}"));

            // Ha consegnato i documenti ma non i valori: la consegna si rifiuta con il perché, e «Fai ripartire» rimette
            // l'agente al lavoro con quel motivo (lo stesso giro dei rifiuti di una persona).
            if (delivered != null && missingNote != null && RejectDelivery(delivered.Id, missingNote) is { } rejected)
            {
                OnDecided(rejected);
                return;
            }
            Evaluate(projectPath, link.RoundId);
        }

        /// <summary>Rifiuta una consegna ancora da approvare, con il perché; null se non è più da approvare.</summary>
        private AgentMergeRequest RejectDelivery(Guid requestId, string why)
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUserSettingsDB>();
            db.BeginTransaction();
            var dal = db.GetDal<AgentMergeRequest>();
            var request = dal.GetList().FirstOrDefault(r => r.Id == requestId);
            if (request == null || request.Status != AgentMergeRequest.StatusEnum.Pending) { db.Commit(); return null; }
            request.Status = AgentMergeRequest.StatusEnum.Rejected;
            request.DecidedAt = DateTime.UtcNow;
            request.Note = why;
            dal.Save(request);
            db.Commit();
            return request;
        }

        public void OnDecided(AgentMergeRequest request, string mergeCommit = null)
        {
            if (request == null) return;
            var type = request.Status == AgentMergeRequest.StatusEnum.Merged ? RoundEventType.Approved
                     : request.Status == AgentMergeRequest.StatusEnum.Rejected ? RoundEventType.Rejected
                     : null;
            if (type == null) return;
            var link = LinkOfRun(request.ProjectPath, request.RunId);
            if (link == null) return;
            var step = WorkflowFor(request.ProjectPath, link.RoundId)?.Step(link.Step);
            if (step == null) return;
            // Una consegna superata da un ritorno (D17): la sua decisione non conta più, e non si scrive.
            if (link.Attempt < RoundLedger.Load(_store.Root(request.ProjectPath), link.RoundId).FloorOf(step.Id))
            {
                _logger.LogInformation("[Workflow] giro {Round}: decisione su «{Step}» (tentativo {Attempt}) non scritta, superata da un ritorno", link.RoundId, step.Label, link.Attempt);
                return;
            }

            var decision = new RoundEvent
            {
                Type = type, At = DateTime.UtcNow, By = Me(request.ProjectPath), Round = link.Round, Attempt = link.Attempt,
                Run = request.RunId, Note = type == RoundEventType.Rejected ? request.Note : null,
                // La versione giudicata e, se approvata, dove è entrata: «approvato» vale per quel commit, non per il file.
                Commit = request.HeadSha, Merge = type == RoundEventType.Approved ? mergeCommit : null,
            };
            var message = $"giro {link.RoundId}: «{step.Label}» {Verb(type)}";
            Locked(request.ProjectPath, () =>
            {
                if (step.ApprovalBy == null) { Write(request.ProjectPath, link.RoundId, step, decision, message); return; }
                // Approvato per ruolo (F5): la decisione va nel file di chi approva, il file del passo resta del responsabile.
                RoundLedger.AppendDecision(_store.Root(request.ProjectPath), link.RoundId, step.Id, decision);
                CommitAndPublish(request.ProjectPath, link.RoundId, message + $" ({step.ApprovalBy})");
            });
            if (type == RoundEventType.Rejected) TellLostCorrections(request);
            Evaluate(request.ProjectPath, link.RoundId);
        }

        public bool IsSuperseded(AgentMergeRequest request)
        {
            if (request?.Status != AgentMergeRequest.StatusEnum.Rejected) return false;
            var link = LinkOfRun(request.ProjectPath, request.RunId);
            if (link == null) return false;
            var round = RoundLedger.Load(_store.Root(request.ProjectPath), link.RoundId);
            // Il giro è annullato: il lavoro rifiutato non è più da far ripartire.
            if (round.Cancelled != null) return true;
            return round.EventsOf(link.Step).Any(e => e.Round == link.Round && e.Attempt > link.Attempt);
        }

        public bool TryRework(AgentMergeRequest request)
        {
            var link = request == null ? null : LinkOfRun(request.ProjectPath, request.RunId);
            if (link == null) return false;
            var wf = WorkflowFor(request.ProjectPath, link.RoundId);
            var step = wf?.Step(link.Step);
            if (step == null) return false;

            var round = RoundLedger.Load(_store.Root(request.ProjectPath), link.RoundId);
            if (round.Cancelled != null) throw new InvalidOperationException(WhyCancelled(round.Cancelled));
            var owner = OwnerOf(request.ProjectPath, wf, round, step);
            if (step.ApprovalBy != null && !Same(owner.Email, Me(request.ProjectPath)))
                throw new InvalidOperationException(MdExplorer.Features.Services.UiText.Say(
                    $"«{step.Label}» lo fa ripartire chi risponde dell'agente ({owner.Email ?? owner.Problem}): l'agente lavora sul suo computer.",
                    $"«{step.Label}» is restarted by the agent's owner ({owner.Email ?? owner.Problem}): the agent works on their computer."));
            var view = WorkflowScheduler.View(wf, round, step);
            if (view.Status != StepStatus.Rejected)
                throw new InvalidOperationException(MdExplorer.Features.Services.UiText.Say($"«{step.Label}» non è fermo per un rifiuto ({view.Status}): non c'è niente da far ripartire.", $"«{step.Label}» is not stopped by a decline ({view.Status}): there is nothing to restart."));
            // Il limite c'è solo se l'autore l'ha scritto (W9).
            var until = wf.LoopOf(step.Id, WorkflowLoopKind.UntilApproved);
            if (until?.Max != null && view.RejectionsInRound > until.Max.Value)
                throw new InvalidOperationException(MdExplorer.Features.Services.UiText.Say($"«{step.Label}» è già stato rifatto {until.Max} {(until.Max == 1 ? "volta" : "volte")}: è il massimo che il workflow dà al ciclo «{until.Id}». Il lavoro resta fermo.", $"«{step.Label}» has already been redone {until.Max} {(until.Max == 1 ? "time" : "times")}: that is the most the workflow allows for the loop «{until.Id}». The work stays stopped."));

            // Lo stesso incarico, con gli stessi ingressi risolti: prima ripartiva senza i file da cui il passo parte.
            var action = WorkflowScheduler.Rework(wf, round, step, request.Note);
            Locked(request.ProjectPath, () => Execute(request.ProjectPath, link.RoundId, action, startedBy: Me(request.ProjectPath), resumed: false));
            return true;
        }

        public void RetryFailed(string projectPath, string roundId, string stepId)
        {
            var wf = WorkflowFor(projectPath, roundId)
                ?? throw new InvalidOperationException(MdExplorer.Features.Services.UiText.Say($"Il giro '{roundId}' non ha più il suo workflow.", $"Round '{roundId}' no longer has its workflow."));
            var step = wf.Step(stepId)
                ?? throw new InvalidOperationException(MdExplorer.Features.Services.UiText.Say($"Lo step '{stepId}' non è nel workflow del giro.", $"Step '{stepId}' is not in the round's workflow."));
            Locked(projectPath, () =>
            {
                var round = RoundLedger.Load(_store.Root(projectPath), roundId);
                if (round.Cancelled != null) throw new InvalidOperationException(WhyCancelled(round.Cancelled));
                Execute(projectPath, roundId, WorkflowScheduler.Retry(wf, round, step), startedBy: Me(projectPath), resumed: false);
            });
        }

        public int? ReworksLeft(AgentMergeRequest request, out bool linked, out string why)
        {
            why = null;
            var link = request == null ? null : LinkOfRun(request.ProjectPath, request.RunId);
            linked = link != null;
            if (link == null) return null;
            var wf = WorkflowFor(request.ProjectPath, link.RoundId);
            var step = wf?.Step(link.Step);
            var until = step == null ? null : wf.LoopOf(step.Id, WorkflowLoopKind.UntilApproved);
            if (until?.Max == null) return null;
            var view = WorkflowScheduler.View(wf, RoundLedger.Load(_store.Root(request.ProjectPath), link.RoundId), step);
            var left = Math.Max(0, until.Max.Value - (view.RejectionsInRound - 1));
            if (left == 0)
                why = MdExplorer.Features.Services.UiText.Say($"«{step.Label}» è già stato rifatto {until.Max} {(until.Max == 1 ? "volta" : "volte")}: è il massimo che il workflow dà al ciclo «{until.Id}». Il lavoro resta fermo.", $"«{step.Label}» has already been redone {until.Max} {(until.Max == 1 ? "time" : "times")}: that is the most the workflow allows for the loop «{until.Id}». The work stays stopped.");
            return left;
        }

        public IReadOnlyList<ReplyTarget> ReplyTargets(string projectPath, AgentMessage answered, string replyId)
        {
            var link = answered == null ? null : SourceOf(projectPath, answered);
            var wf = link == null ? null : WorkflowFor(projectPath, link.RoundId);
            if (wf == null) return Array.Empty<ReplyTarget>();
            return wf.Steps.Where(s => s.Trigger?.Kind == WorkflowTriggerKind.Reply && s.Trigger.FromStep == link.Step
                                       && string.Equals(s.Trigger.ReplyId, replyId, StringComparison.OrdinalIgnoreCase))
                .Select(s => new ReplyTarget { Step = s.Id, Label = s.Label, Agent = s.Agent, Person = s.Role, Owners = TeamOf(projectPath, link.RoundId, s) })
                .ToList();
        }

        public bool TryReply(string projectPath, AgentMessage answered, ResolvedReply chosen, IReadOnlyDictionary<string, string> assign = null,
            IReadOnlyDictionary<string, string> values = null)
        {
            if (answered == null || chosen == null) return false;
            if (answered.TriggerSource == MdExplorer.Features.Agents.AgentTexts.PersonStepSource)
            {
                ClosePersonStep(answered, chosen, assign, values);
                return true;
            }
            if (answered.TriggerSource == MdExplorer.Features.Agents.AgentTexts.RecheckSource)
            {
                AnswerRecheck(answered, chosen);
                return true;
            }
            if (!Configured(projectPath)) return false;
            var link = LinkOfRun(projectPath, answered.RunId);
            if (link == null) return false;
            // Il workflow del giro (PW: ce ne può essere più d'uno), com'è adesso: un giro nuovo dalla stessa ricerca nasce da lui.
            var current = CurrentOf(projectPath, link.RoundId);
            if (current == null) return false;
            var wf = current.Descriptor;
            var jsonPath = current.JsonPath;
            // Il workflow fa partire qualcosa con questo pulsante sotto questo passo? Altrimenti risponde l'agente, come sempre.
            if (!wf.Steps.Any(s => s.Trigger?.Kind == WorkflowTriggerKind.Reply && s.Trigger.FromStep == link.Step
                                   && string.Equals(s.Trigger.ReplyId, chosen.Id, StringComparison.OrdinalIgnoreCase)))
                return false;
            if (chosen.Values == null)
                throw new InvalidOperationException(MdExplorer.Features.Services.UiText.Say("Questo pulsante è di prima dello schedulatore e non porta i suoi valori: rilancia la ricerca per avere i pulsanti nuovi.", "This button predates the scheduler and does not carry its values: launch the search again to get the new buttons."));

            // Chi preme sceglie a chi va ogni passo di un agente con un team (W22); con un solo responsabile non c'è scelta.
            var assignments = Assignments(projectPath, answered, chosen.Id, assign);

            var source = wf.Step(link.Step);
            var target = Locked(projectPath, () =>
            {
                // Tutti i giri nati da questa ricerca (lo stesso turno): uno per pulsante premuto (W19).
                var rounds = RoundsOfRun(projectPath, answered.RunId, source.Id);
                bool Pressed(RoundState r, out bool same)
                {
                    var p = r.EventsOf(source.Id).Where(e => e.Type == RoundEventType.Replied
                                                             && string.Equals(e.Reply, chosen.Id, StringComparison.OrdinalIgnoreCase)).ToList();
                    same = p.Any(e => SameValues(e.Values, chosen.Values));
                    return p.Count > 0;
                }
                var replied = new RoundEvent
                {
                    Type = RoundEventType.Replied, At = DateTime.UtcNow, By = Me(projectPath), Reply = chosen.Id,
                    Values = new Dictionary<string, string>(chosen.Values, StringComparer.Ordinal),
                    Assign = assignments.Count > 0 ? assignments : null,
                };

                foreach (var r in rounds)
                    if (Pressed(r, out var same) && same)
                        return null;   // questo pulsante ha già il suo giro
                var free = rounds.FirstOrDefault(r => !Pressed(r, out _));
                if (free != null)
                {
                    Write(projectPath, free.Header.Id, source, replied, $"giro {free.Header.Id}: «{chosen.Label}»");
                    return free.Header.Id;
                }

                // Un altro bando dalla stessa ricerca (W19): un giro nuovo, che parte da quella ricerca.
                var origin = rounds.First();
                var now = DateTime.UtcNow;
                var id = RoundLedger.NewRoundId(jsonPath, now);
                RoundLedger.Open(_store.Root(projectPath), new RoundHeader { Id = id, Workflow = jsonPath, StartedAt = now, StartedBy = Me(projectPath), Branch = origin.Header.Branch, BaseBranch = origin.Header.BaseBranch });
                // Lo stesso workflow del giro da cui viene (F4c), non quello della cartella.
                var originJson = RoundLedger.LoadWorkflowSnapshot(_store.Root(projectPath), origin.Header.Id);
                if (originJson != null) SnapshotWorkflowText(projectPath, id, originJson, wf);
                else SnapshotWorkflow(projectPath, id, jsonPath, wf);
                foreach (var e in origin.EventsOf(source.Id).Where(e => e.Type != RoundEventType.Replied))
                    RoundLedger.Append(_store.Root(projectPath), id, source.Id, source.Agent, e);
                Write(projectPath, id, source, replied, $"giro {id}: «{chosen.Label}» (dalla ricerca del giro {origin.Header.Id})");
                _logger.LogInformation("[Workflow] giro {Round} aperto da «{Reply}» sul giro {From}", id, chosen.Label, origin.Header.Id);
                return id;
            });
            if (target != null) Evaluate(projectPath, target);
            return true;
        }

        /// <summary>
        /// Chi preme un pulsante sceglie a chi va ogni passo che fa partire, quando il suo agente o il suo ruolo è di un team
        /// (W22); con una persona sola non c'è scelta. Throws con cosa fare se manca una scelta o non va bene.
        /// </summary>
        private Dictionary<string, string> Assignments(string projectPath, AgentMessage answered, string replyId, IReadOnlyDictionary<string, string> assign)
        {
            var assignments = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var t in ReplyTargets(projectPath, answered, replyId))
            {
                var who = t.Person != null
                    ? MdExplorer.Features.Services.UiText.Say($"il ruolo «{t.Person}»", $"the role «{t.Person}»")
                    : MdExplorer.Features.Services.UiText.Say($"l'agente '{t.Agent}'", $"agent '{t.Agent}'");
                string to = null;
                assign?.TryGetValue(t.Step, out to);
                // Senza scelta, o con «Il primo disponibile»: lo step di un agente va a chi lo avvia per primo (17/12/2026). Il ruolo
                // di uno step di una persona, invece, va ancora scelto (D6 dello sprint «Il primo disponibile»).
                if (string.IsNullOrWhiteSpace(to) || to.Trim() == StepOwners.AnyOne)
                {
                    if (t.NeedsChoice && t.Person != null)
                        throw new InvalidOperationException(MdExplorer.Features.Services.UiText.Say(
                            $"«{t.Label}»: {who} è di più persone ({string.Join(", ", t.Owners.Select(o => o.Email))}): scegli a chi va.",
                            $"«{t.Label}»: {who} belongs to more than one person ({string.Join(", ", t.Owners.Select(o => o.Email))}): choose who gets it."));
                    if (t.NeedsChoice) assignments[t.Step] = StepOwners.AnyOne;
                    continue;
                }
                if (!t.Owners.Any(o => string.Equals(o.Email, to.Trim(), StringComparison.OrdinalIgnoreCase)))
                    throw new InvalidOperationException(MdExplorer.Features.Services.UiText.Say(
                        $"«{t.Label}»: {to} non è fra chi ha {who} ({(t.Owners.Count == 0 ? "nessuno" : string.Join(", ", t.Owners.Select(o => o.Email)))}).",
                        $"«{t.Label}»: {to} is not among those who have {who} ({(t.Owners.Count == 0 ? "no one" : string.Join(", ", t.Owners.Select(o => o.Email)))})."));
                assignments[t.Step] = to.Trim().ToLowerInvariant();
            }
            return assignments;
        }

        /// <summary>
        /// La persona chiude il suo passo con un esito (workflow v3, F4). Solo chi ne risponde, solo mentre le tocca. Prima si
        /// controllano i valori dell'esito e i documenti che il passo dichiara: scritti, nel commit, pubblicati. Poi il registro
        /// scrive l'esito (con i valori e le scelte per i passi che fa partire) e la chiusura (documenti, commit, versioni ricevute).
        /// </summary>
        private void ClosePersonStep(AgentMessage message, ResolvedReply chosen, IReadOnlyDictionary<string, string> assign,
            IReadOnlyDictionary<string, string> values)
        {
            var projectPath = message.ProjectPath;
            var wf = WorkflowFor(projectPath, message.WorkflowRound)
                ?? throw new InvalidOperationException(MdExplorer.Features.Services.UiText.Say("Il progetto non ha un workflow attivo.", "The project has no active workflow."));
            var step = wf.Step(message.WorkflowStep);
            if (step?.IsProgram == true)
            {
                StartProgram(message, wf, step, chosen);
                return;
            }
            if (step?.IsPerson != true)
                throw new InvalidOperationException(MdExplorer.Features.Services.UiText.Say($"Lo step '{message.WorkflowStep}' non è lo step di una persona nel workflow del giro.", $"Step '{message.WorkflowStep}' is not a person's step in the round's workflow."));
            var outcome = step.Outcomes.FirstOrDefault(o => string.Equals(o.Id, chosen.Id, StringComparison.Ordinal))
                ?? throw new InvalidOperationException(MdExplorer.Features.Services.UiText.Say($"'{chosen.Id}' non è un esito di «{step.Label}».", $"'{chosen.Id}' is not an outcome of «{step.Label}»."));

            var carried = new Dictionary<string, string>(StringComparer.Ordinal);
            var missing = new List<string>();
            foreach (var name in outcome.Values)
            {
                string v = null;
                values?.TryGetValue(name, out v);
                if (string.IsNullOrWhiteSpace(v)) missing.Add(name);
                else carried[name] = v.Trim();
            }
            if (missing.Count > 0)
                throw new InvalidOperationException(MdExplorer.Features.Services.UiText.Say(
                    $"«{outcome.Label}» porta {string.Join(", ", missing.Select(n => "{" + n + "}"))}: scrivilo prima di premere.",
                    $"«{outcome.Label}» carries {string.Join(", ", missing.Select(n => "{" + n + "}"))}: write it before pressing."));

            var assignments = Assignments(projectPath, message, outcome.Id, assign);
            var me = Me(projectPath);
            Locked(projectPath, () =>
            {
                var round = RoundLedger.Load(_store.Root(projectPath), message.WorkflowRound);
                var owner = OwnerOf(projectPath, wf, round, step);
                if (!Same(owner.Email, me))
                    throw new InvalidOperationException(owner.Email != null
                        ? MdExplorer.Features.Services.UiText.Say($"«{step.Label}» tocca a {owner.Email}: lo chiude lei, dal suo computer.", $"«{step.Label}» is {owner.Email}'s turn: they close it, from their own computer.")
                        : owner.Problem);
                var view = WorkflowScheduler.View(wf, round, step);
                if (view.Status != StepStatus.Asked)
                    throw new InvalidOperationException(MdExplorer.Features.Services.UiText.Say($"«{step.Label}» non aspetta un esito ({view.Status}).", $"«{step.Label}» is not waiting for an outcome ({view.Status})."));

                var (files, commit) = PersonDocuments(PersonWorkPlace(projectPath, message.WorkflowRound, step), step, view.Last?.Commit);
                var received = WorkflowScheduler.Ask(wf, round, step).Inputs.SelectMany(i => i.Files)
                    .Select(f => f.Commit == null ? f.Path : f.Path + "@" + f.Commit).ToList();
                var now = DateTime.UtcNow;
                RoundLedger.Append(_store.Root(projectPath), message.WorkflowRound, step.Id, null, new RoundEvent
                {
                    Type = RoundEventType.Replied, At = now, By = me, Reply = outcome.Id, Attempt = view.Attempt,
                    Values = carried.Count > 0 ? carried : null, Assign = assignments.Count > 0 ? assignments : null,
                });
                Write(projectPath, message.WorkflowRound, step, new RoundEvent
                {
                    Type = RoundEventType.Done, At = now, By = me, Files = files, Commit = commit, Attempt = view.Attempt,
                    Received = received.Count > 0 ? received : null,
                }, $"giro {message.WorkflowRound}: «{step.Label}» — {outcome.Label}");
            });
            MarkRead(message.Id);
            _logger.LogInformation("[Workflow] giro {Round}: «{Step}» chiuso da {Me} con «{Outcome}»", message.WorkflowRound, step.Label, me, outcome.Label);
            Evaluate(projectPath, message.WorkflowRound);
        }

        /// <summary>
        /// Dove la persona scrive i documenti del suo passo: la copia del giro, se il giro ha un ramo suo (D20); altrimenti la
        /// cartella del progetto. Fuori dalla copia il giro non vede niente: si dice di entrarci.
        /// </summary>
        private string PersonWorkPlace(string projectPath, string roundId, WorkflowStep step)
        {
            var own = OwnRoundBranch(projectPath, roundId);
            if (own == null) return projectPath;
            var path = RoundCopyPath(projectPath, roundId);
            if (!Directory.Exists(path) || Git(path, "rev-parse", "--is-inside-work-tree").Code != 0)
                throw new InvalidOperationException(MdExplorer.Features.Services.UiText.Say(
                    $"«{step.Label}» si chiude dalla copia del giro, e su questo computer la copia non c'è ancora: premi «Entra nel giro», scrivi lì i documenti, poi chiudi lo step.",
                    $"«{step.Label}» is closed from the round copy, and this computer does not have it yet: press «Enter the round», write the documents there, then close the step."));
            return path;
        }

        /// <summary>
        /// I documenti che il passo di una persona dichiara (<c>produces</c>): per ognuno almeno un file cambiato da quando il
        /// passo le è toccato, senza modifiche fuori dal commit, e il commit pubblicato (chi viene dopo lo legge dal suo
        /// computer). Niente di questo si indovina: manca qualcosa = si dice che cosa fare. Torna i file e il loro ultimo commit.
        /// </summary>
        private (List<string> Files, string Commit) PersonDocuments(string projectPath, WorkflowStep step, string askedCommit)
        {
            if (step.Outputs.Count == 0) return (null, null);
            string Say(string it, string en) => MdExplorer.Features.Services.UiText.Say(it, en);
            if (string.IsNullOrWhiteSpace(askedCommit))
                throw new InvalidOperationException(Say($"Il registro non dice da quale commit «{step.Label}» è toccato a te: non si può sapere quali documenti hai scritto.",
                    $"The ledger does not say from which commit «{step.Label}» became your turn: there is no way to know which documents you wrote."));

            var prefix = Git(projectPath, "rev-parse", "--show-prefix").Out.Trim();
            var dirty = Git(projectPath, "status", "--porcelain=v1", "--untracked-files=all").Out
                .Split('\n', StringSplitOptions.RemoveEmptyEntries)
                .Select(l => l.Length > 3 ? MdExplorer.Services.Git.GitPaths.Unquote(l.Substring(3)) : "")
                .Select(p => p.Contains(" -> ") ? p.Substring(p.IndexOf(" -> ", StringComparison.Ordinal) + 4) : p)
                .Where(p => p.StartsWith(prefix, StringComparison.Ordinal)).Select(p => p.Substring(prefix.Length)).ToList();
            var diff = Git(projectPath, "diff", "--name-only", "--relative", askedCommit, "HEAD");
            if (diff.Code != 0)
                throw new InvalidOperationException(Say($"Non riesco a confrontare i documenti con il commit {askedCommit}: {diff.Err.Trim()}",
                    $"I cannot compare the documents with commit {askedCommit}: {diff.Err.Trim()}"));
            var changed = diff.Out.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => l.Trim()).ToList();

            var files = new List<string>();
            foreach (var o in step.Outputs)
            {
                var notCommitted = dirty.Where(p => WorkflowScheduler.Matches(o.Path, p)).ToList();
                if (notCommitted.Count > 0)
                    throw new InvalidOperationException(Say($"«{o.Id}»: {string.Join(", ", notCommitted)} ha modifiche fuori dal commit. Fai il commit e pubblicalo, poi chiudi lo step.",
                        $"«{o.Id}»: {string.Join(", ", notCommitted)} has changes outside the commit. Commit and publish them, then close the step."));
                var mine = changed.Where(p => WorkflowScheduler.Matches(o.Path, p)).ToList();
                if (mine.Count == 0)
                    throw new InvalidOperationException(Say($"«{o.Id}»: da quando lo step ti è toccato non hai scritto {o.Path}. Scrivilo, fai il commit e pubblicalo, poi chiudi lo step.",
                        $"«{o.Id}»: since the step became your turn you have not written {o.Path}. Write it, commit and publish it, then close the step."));
                files.AddRange(mine);
            }
            var last = Git(projectPath, new[] { "log", "-1", "--format=%H", askedCommit + "..HEAD", "--" }.Concat(files).ToArray()).Out.Trim();
            var upstream = Git(projectPath, "rev-parse", "--abbrev-ref", "--symbolic-full-name", "@{u}");
            if (upstream.Code != 0)
                throw new InvalidOperationException(Say("Il ramo non ha un remoto: pubblicalo, così chi viene dopo legge i tuoi documenti.",
                    "The branch has no remote: publish it, so whoever comes next can read your documents."));
            if (Git(projectPath, "merge-base", "--is-ancestor", last, "@{u}").Code != 0)
                throw new InvalidOperationException(Say($"Il commit dei tuoi documenti ({last}) non è pubblicato su {upstream.Out.Trim()}: pubblicalo, poi chiudi lo step.",
                    $"The commit of your documents ({last}) is not published on {upstream.Out.Trim()}: publish it, then close the step."));
            return (files.Distinct().ToList(), last);
        }

        public bool IsPersonStepClosed(AgentMessage message)
        {
            if (message?.TriggerSource == MdExplorer.Features.Agents.AgentTexts.RecheckSource && message.WorkflowRound != null) return IsRecheckClosed(message);
            if (message?.TriggerSource != MdExplorer.Features.Agents.AgentTexts.PersonStepSource || message.WorkflowRound == null) return false;
            var wf = WorkflowFor(message.ProjectPath, message.WorkflowRound);
            var step = wf?.Step(message.WorkflowStep);
            if (step == null) return true;
            var round = RoundLedger.Load(_store.Root(message.ProjectPath), message.WorkflowRound);
            return round.Cancelled != null || WorkflowScheduler.View(wf, round, step).Status != StepStatus.Asked;
        }

        public IReadOnlyList<StartableWorkflow> Startable(string projectPath)
        {
            var set = Workflows(projectPath);
            if (set == null || !_store.IsAvailable(projectPath)) return Array.Empty<StartableWorkflow>();
            return StartableOf(set, _ownership.GetActiveOwnership(projectPath), Me(projectPath));
        }

        public IReadOnlyList<StartableWorkflow> Startable(string projectPath, string branch)
        {
            var current = CurrentBranch(projectPath, out _);
            if (string.IsNullOrWhiteSpace(branch) || string.Equals(branch.Trim(), current, StringComparison.Ordinal)) return Startable(projectPath);
            if (!_store.IsAvailable(projectPath)) return Array.Empty<StartableWorkflow>();
            var name = branch.Trim();
            var tip = TipOf(projectPath, name) ?? throw new InvalidOperationException(MdExplorer.Features.Services.UiText.Say(
                $"Il ramo «{name}» non c'è, né su origin né in questo computer.", $"The branch «{name}» does not exist, neither on origin nor on this computer."));
            var set = WorkflowsAt(projectPath, tip, name, out var files, out _);
            return StartableOf(set, _ownership.GetActiveOwnership(projectPath, files), Me(projectPath));
        }

        public IReadOnlyList<string> PendingChanges(string projectPath) => FolderChanges.Pending(projectPath);

        private static IReadOnlyList<StartableWorkflow> StartableOf(IReadOnlyList<ProjectWorkflow> set, IReadOnlyList<OwnershipEntry> table, string me)
            => set.Where(w => w.Descriptor.Steps.Any(s => s.Trigger?.Kind == WorkflowTriggerKind.Launch))
                .Select(w =>
                {
                    var note = WhyNotLauncher(w.Descriptor, table, me);
                    return new StartableWorkflow
                    {
                        Document = w.Document, Title = w.Descriptor.Title, Description = w.Descriptor.Description,
                        Variables = MdExplorer.Features.Agents.Workflow.WorkflowVariableSources.AskedAtLaunch(w.Descriptor),
                        FirstSteps = w.Descriptor.Steps.Where(s => s.Trigger?.Kind == WorkflowTriggerKind.Launch)
                            .Select(s => s.Label + " (" + (s.Agent ?? s.Role) + ")").ToList(),
                        Choices = w.Descriptor.Steps.Where(s => s.Trigger?.Kind == WorkflowTriggerKind.Launch && s.IsAgent)
                            .Select(s => new StartChoice { Step = s.Id, Label = s.Label, Agent = s.Agent, Owners = AgentOwnerRule.Decide(table, s.Agent, me).Owners })
                            .Where(c => c.Owners.Count > 1).ToList(),
                        LaunchBy = w.Descriptor.LaunchBy, CanLaunch = note == null, LaunchNote = note,
                        BranchBase = MdExplorer.Features.Agents.Workflow.Scheduler.RoundBranchName.Base(w.JsonPath), BranchPieces = w.Descriptor.BranchPieces,
                    };
                }).ToList();

        /// <summary>
        /// Perché chi guarda non può avviare il workflow (09/12/2026): il workflow dice i ruoli che lo avviano
        /// (<c>launch.by</c>), il documento delle responsabilità le persone che li hanno. Null se lo può avviare, o se il
        /// workflow non dice chi lo avvia.
        /// </summary>
        private static string WhyNotLauncher(WorkflowDescriptor wf, IReadOnlyList<OwnershipEntry> table, string me)
        {
            if (wf.LaunchBy.Count == 0) return null;
            var people = wf.LaunchBy.SelectMany(r => AgentOwnerRule.Members(table, r)).ToList();
            if (me != null && people.Any(p => Same(p.Email, me))) return null;
            var roles = string.Join(", ", wf.LaunchBy);
            var plural = wf.LaunchBy.Count > 1;
            if (people.Count == 0)
                return MdExplorer.Features.Services.UiText.Say(
                    $"«{wf.Title}» lo avvia {(plural ? "chi ha uno dei ruoli" : "il ruolo")} {roles}, che nel documento delle responsabilità non ha nessuno.",
                    $"«{wf.Title}» is started by {(plural ? "whoever has one of the roles" : "the role")} {roles}, which no one has in the responsibilities document.");
            var who = string.Join(", ", people.Select(p => string.IsNullOrWhiteSpace(p.Name) ? p.Email : p.Name).Distinct(StringComparer.OrdinalIgnoreCase));
            return MdExplorer.Features.Services.UiText.Say(
                $"«{wf.Title}» lo avvia {(plural ? "chi ha uno dei ruoli" : "il ruolo")} {roles} ({who}): {(me == null ? "git non sa chi sei (user.email)" : $"tu ({me}) non ce l'hai")}.",
                $"«{wf.Title}» is started by {(plural ? "whoever has one of the roles" : "the role")} {roles} ({who}): {(me == null ? "git does not know who you are (user.email)" : $"you ({me}) do not have it")}.");
        }

        /// <summary>
        /// Perché chi guarda non può annullare un giro aperto (11/12/2026); null se può. Lo annulla chi l'ha avviato, o chi ha
        /// OGGI uno dei ruoli che avviano quel workflow (<c>launch.by</c> del workflow com'è adesso nel progetto): altrimenti un giro avviato da chi ha cambiato
        /// email o è uscito dalle responsabilità non lo annulla più nessuno. Un giro senza «avviato da» lo annulla chiunque.
        /// </summary>
        private static string WhyNotCanceller(Func<IReadOnlyList<string>> launchByToday, string startedBy, Lazy<IReadOnlyList<OwnershipEntry>> table, string me)
        {
            if (string.IsNullOrWhiteSpace(startedBy) || Same(startedBy, me)) return null;
            var roles = launchByToday() ?? Array.Empty<string>();
            var people = roles.SelectMany(r => AgentOwnerRule.Members(table.Value, r)).ToList();
            if (me != null && people.Any(p => Same(p.Email, me))) return null;
            if (people.Count == 0)
                return MdExplorer.Features.Services.UiText.Say(
                    $"Il giro lo annulla chi l'ha avviato ({startedBy}).", $"The round is cancelled by whoever started it ({startedBy}).");
            var who = string.Join(", ", people.Select(p => string.IsNullOrWhiteSpace(p.Name) ? p.Email : p.Name).Distinct(StringComparer.OrdinalIgnoreCase));
            var plural = roles.Count > 1;
            return MdExplorer.Features.Services.UiText.Say(
                $"Il giro lo annulla chi l'ha avviato ({startedBy}) o chi ha {(plural ? "uno dei ruoli" : "il ruolo")} {string.Join(", ", roles)} ({who}).",
                $"The round is cancelled by whoever started it ({startedBy}) or whoever has {(plural ? "one of the roles" : "the role")} {string.Join(", ", roles)} ({who}).");
        }

        /// <summary>Il commit di un ramo: su origin se c'è (è da lì che partono gli agenti), altrimenti quello locale. Null se non c'è.</summary>
        private static string TipOf(string projectPath, string branch)
        {
            foreach (var r in new[] { "refs/remotes/origin/" + branch, "refs/heads/" + branch })
            {
                var tip = Git(projectPath, "rev-parse", "--verify", "--quiet", r + "^{commit}");
                if (tip.Code == 0) return tip.Out.Trim();
            }
            return null;
        }

        /// <summary>
        /// I workflow del progetto com'erano a un commit (F4a): la configurazione (<c>.development.yml</c>), i documenti dei
        /// workflow, le schede e le responsabilità, tutti da lì. Throws con il motivo se non si leggono.
        /// </summary>
        private IReadOnlyList<ProjectWorkflow> WorkflowsAt(string projectPath, string commit, string label, out ProjectFiles files, out string skipped)
        {
            string Say(string it, string en) => MdExplorer.Features.Services.UiText.Say(it, en);
            files = ProjectFiles.AtCommit(projectPath, commit, label);
            var city = _metadata.AgentCityFromText(files.ReadText(MdExplorer.Features.Configuration.DevelopmentConfigText.FileName));
            if (city?.WorkflowDocs is not { Count: > 0 })
                throw new InvalidOperationException(Say($"Nel ramo «{label}» non c'è nessun workflow (agentCity.workflowDocs in .development.yml).",
                                                        $"The branch «{label}» has no workflow (agentCity.workflowDocs in .development.yml)."));
            // Un workflow con errori resta fuori, gli altri si avviano; quello scartato lo dice l'avvio, se è lui che si sceglie.
            var set = WorkflowDocument.LoadAll(files, city.WorkflowDocs, city.OwnershipDoc, out skipped);
            if (skipped != null) _logger.LogWarning("[Workflow] nel ramo {Branch} alcuni workflow restano fuori: {Problem}", label, skipped);
            return set;
        }

        public StartedRound StartWorkflow(string projectPath, string workflowDocument, IReadOnlyDictionary<string, string> values,
            bool ownBranch = false, string baseBranch = null, bool carryChanges = false, string branchName = null,
            IReadOnlyDictionary<string, string> assign = null)
        {
            string Say(string it, string en) => MdExplorer.Features.Services.UiText.Say(it, en);
            if (!_store.IsAvailable(projectPath))
                throw new InvalidOperationException(Say("Il progetto non è un repository git: il registro dei giri vive in git, e il workflow non si può avviare.",
                                                        "The project is not a git repository: the round log lives in git, and the workflow cannot be started."));
            // Il ramo di partenza (F3 del ramo del workflow, D1-D2): quello scelto, o il corrente.
            var current = CurrentBranch(projectPath, out var noBranch);
            var start = !string.IsNullOrWhiteSpace(baseBranch) ? baseBranch.Trim() : current ?? throw new InvalidOperationException(noBranch);
            var isCurrent = current != null && string.Equals(start, current, StringComparison.Ordinal);
            var originTip = Git(projectPath, "rev-parse", "--verify", "--quiet", "refs/remotes/origin/" + start + "^{commit}");
            string onOrigin = originTip.Code == 0 ? originTip.Out.Trim() : null;
            if (ownBranch && onOrigin == null)
                throw new InvalidOperationException(Say($"Il ramo «{start}» non è su origin, e il ramo del giro nasce da lì. Pubblicalo dalla barra di git e riprova.",
                                                        $"The branch «{start}» is not on origin, and the round branch starts from there. Publish it from the git bar and try again."));

            // Le modifiche non salvate (D13): solo dal ramo corrente, e solo se chi avvia lo chiede (la casella è già spuntata).
            var pending = isCurrent && carryChanges ? FolderChanges.Pending(projectPath) : Array.Empty<string>();
            string carried = null;
            string head = null;
            var noCommit = Say($"Il ramo «{start}» non ha ancora nessun commit, e il giro parte da un commit. Salva i file con un primo commit dalla barra di git e riavvia il workflow.",
                               $"The branch «{start}» has no commit yet, and the round starts from a commit. Save the files in a first commit from the git bar and start the workflow again.");
            if (pending.Count > 0)
            {
                var headTip = Git(projectPath, "rev-parse", "--verify", "--quiet", "HEAD^{commit}");
                if (headTip.Code != 0) throw new InvalidOperationException(noCommit);
                head = headTip.Out.Trim();
                if (ownBranch && head != onOrigin)
                    throw new InvalidOperationException(Say($"Nella tua cartella il ramo «{start}» non è uguale a quello su origin (commit non pubblicati, o da scaricare): le modifiche si sposterebbero sopra un commit diverso da quello da cui nasce il ramo del giro. Allinealo dalla barra di git, oppure togli la spunta «Sposta», e riprova.",
                                                            $"In your folder the branch «{start}» differs from the one on origin (unpublished commits, or some to download): the changes would move on top of a commit other than the one the round branch starts from. Align it from the git bar, or untick «Move», and try again."));
                if (!ownBranch && onOrigin != null && Git(projectPath, "merge-base", "--is-ancestor", onOrigin, head).Code != 0)
                    throw new InvalidOperationException(Say($"Il ramo «{start}» su origin ha commit che nella tua cartella non ci sono: le modifiche non si potrebbero pubblicare. Scarica gli aggiornamenti dalla barra di git e riprova.",
                                                            $"The branch «{start}» on origin has commits your folder does not have: the changes could not be published. Download the updates from the git bar and try again."));
                carried = FolderChanges.Snapshot(projectPath, pending, Say($"MDE: modifiche non salvate portate nel workflow «{workflowDocument}»",
                                                                           $"MDE: unsaved changes brought into the workflow «{workflowDocument}»"));
            }

            // Il commit da cui il giro nasce e si fotografa (F4a): mai la cartella.
            var source = carried ?? (ownBranch ? onOrigin : onOrigin ?? TipOf(projectPath, start)) ?? throw new InvalidOperationException(noCommit);
            var hasOrigin = Git(projectPath, "remote", "get-url", "origin").Code == 0;
            var set = WorkflowsAt(projectPath, source, start, out var files, out var skipped);
            var doc = (workflowDocument ?? "").Trim().Replace('\\', '/').TrimStart('/');
            var chosen = set.FirstOrDefault(w => string.Equals(w.Document, doc, StringComparison.OrdinalIgnoreCase));
            if (chosen == null)
            {
                throw new InvalidOperationException(skipped != null && skipped.Contains(doc, StringComparison.OrdinalIgnoreCase)
                    ? Say($"«{workflowDocument}» ha errori e non si avvia: {skipped}", $"«{workflowDocument}» has errors and cannot start: {skipped}")
                    : Say($"'{workflowDocument}' non è tra i workflow del ramo «{start}».", $"'{workflowDocument}' is not among the workflows of the branch «{start}»."));
            }
            var wf = chosen.Descriptor;
            // Il tipo di dato di ogni variabile è obbligatorio per un giro nuovo (sprint 2026-12-15-Tipo-Di-Dato-Obbligatorio, D4).
            var untyped = MdExplorer.Features.Agents.Workflow.WorkflowBinder.MissingTypes(wf);
            if (untyped.Count > 0)
                throw new InvalidOperationException(Say(
                    $"«{wf.Title}» non si avvia: {(untyped.Count == 1 ? "una variabile non dichiara" : $"{untyped.Count} variabili non dichiarano")} il tipo di dato ({string.Join(", ", untyped.Select(u => "{" + u.Path.Split('.')[1] + "}"))}). Aprire «Variabili e impostazioni» del workflow e premere «Scrivi i tipi ricavati», poi controllarli.",
                    $"«{wf.Title}» cannot start: {(untyped.Count == 1 ? "a variable does not declare" : $"{untyped.Count} variables do not declare")} its data type ({string.Join(", ", untyped.Select(u => "{" + u.Path.Split('.')[1] + "}"))}). Open the workflow's «Variables and settings», press «Write the derived types», then check them."));
            // E i parametri degli agenti dichiarano il loro tipo, uguale a quello della variabile che ricevono (F2).
            var badParams = MdExplorer.Features.Agents.Workflow.WorkflowBinder.ParameterTypes(wf);
            if (badParams.Count > 0)
                throw new InvalidOperationException(Say(
                    $"«{wf.Title}» non si avvia: {badParams[0].Message}{(badParams.Count > 1 ? $" (e altri {badParams.Count - 1} problemi di tipo)" : "")} Rimedio: {badParams[0].Fix}. Il controllo del workflow li elenca tutti; le schede le può sistemare MarkAgent.",
                    $"«{wf.Title}» cannot start: {badParams[0].Message}{(badParams.Count > 1 ? $" (and {badParams.Count - 1} more type problems)" : "")} Fix: {badParams[0].Fix}. The workflow check lists them all; MarkAgent can fix the cards."));
            var launchTable = _ownership.GetActiveOwnership(projectPath, files);
            var notLauncher = WhyNotLauncher(wf, launchTable, Me(projectPath));
            if (notLauncher != null) throw new InvalidOperationException(notLauncher);
            // A chi va ogni step che parte con l'avvio, se chi avvia l'ha scelto (17/12/2026); senza scelta, il primo disponibile.
            var chosenOwners = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var (stepId, to) in assign ?? new Dictionary<string, string>())
            {
                if (string.IsNullOrWhiteSpace(to) || to.Trim() == StepOwners.AnyOne) continue;
                var s = wf.Step(stepId);
                if (s == null || !s.IsAgent || s.Trigger?.Kind != WorkflowTriggerKind.Launch)
                    throw new InvalidOperationException(Say($"'{stepId}' non è uno step di un agente che parte con l'avvio: non c'è da scegliere a chi va.",
                                                            $"'{stepId}' is not an agent step that starts with the launch: there is no one to choose."));
                var team = Team(projectPath, launchTable, s.Agent);
                if (!team.Any(o => Same(o.Email, to.Trim())))
                    throw new InvalidOperationException(Say($"«{s.Label}»: {to.Trim()} non risponde dell'agente '{s.Agent}' ({string.Join(", ", team.Select(o => o.Email))}).",
                                                            $"«{s.Label}»: {to.Trim()} does not answer for agent '{s.Agent}' ({string.Join(", ", team.Select(o => o.Email))})."));
                chosenOwners[s.Id] = to.Trim().ToLowerInvariant();
            }
            if (!wf.Steps.Any(s => s.Trigger?.Kind == WorkflowTriggerKind.Launch))
                throw new InvalidOperationException(Say($"«{wf.Title}» non ha uno step che parte con l'avvio (\"trigger\": {{ \"launch\": true }}).",
                                                        $"«{wf.Title}» has no step that starts with the workflow (\"trigger\": {{ \"launch\": true }})."));

            // Le variabili iniziali: tutte, e solo quelle (le altre le portano i pulsanti o le calcolano gli agenti).
            var asked = MdExplorer.Features.Agents.Workflow.WorkflowVariableSources.AskedAtLaunch(wf);
            var kept = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var v in asked)
                if (values != null && values.TryGetValue(v.Name, out var x) && !string.IsNullOrWhiteSpace(x)) kept[v.Name] = x.Trim();
            var missing = asked.Where(v => !kept.ContainsKey(v.Name)).Select(v => "{" + v.Name + "}").ToList();
            if (missing.Count > 0)
                throw new InvalidOperationException(Say($"Per avviare «{wf.Title}» {(missing.Count == 1 ? "manca il valore iniziale" : "mancano i valori iniziali")} {string.Join(", ", missing)}.",
                                                        $"To start «{wf.Title}» the initial value{(missing.Count == 1 ? "" : "s")} {string.Join(", ", missing)} {(missing.Count == 1 ? "is" : "are")} missing."));

            var now = DateTime.UtcNow;
            var roundId = RoundLedger.NewRoundId(chosen.JsonPath, now);

            // Il ramo del giro nasce su origin dal commit di partenza, senza toccare la cartella della persona.
            string roundBranch = null;
            var sha = source;
            if (ownBranch)
            {
                roundBranch = CreateRoundBranch(projectPath, chosen.JsonPath, wf, kept, branchName, sha);
                Git(projectPath, "update-ref", "refs/remotes/origin/" + roundBranch, sha);
                // La copia di sicurezza delle modifiche spostate, fino alla fine del giro (D13).
                if (carried != null) Git(projectPath, "update-ref", MovedRefPrefix + roundId, carried);
            }
            else if (carried != null)
            {
                // Senza ramo suo: le modifiche diventano un commit nel ramo corrente. Il ramo avanza al commit solo se è ancora dove
                // l'abbiamo letto; l'indice si riallinea, i file della cartella no (sono già quelli del commit). Poi si pubblica.
                var moved = Git(projectPath, "update-ref", "refs/heads/" + start, carried, head);
                if (moved.Code != 0)
                    throw new InvalidOperationException(Say($"Il ramo «{start}» è cambiato mentre partiva il giro: riprova. ({moved.Err.Trim()})",
                                                            $"The branch «{start}» changed while the round was starting: try again. ({moved.Err.Trim()})"));
                Git(projectPath, "reset", "--quiet");
                var publish = hasOrigin ? Git(projectPath, "push", "--quiet", "origin", start + ":refs/heads/" + start) : (Code: 0, Out: "", Err: "");
                if (publish.Code != 0)
                    throw new InvalidOperationException(Say($"Le modifiche sono salvate nel commit {carried[..7]} del ramo «{start}», ma non si pubblicano: {publish.Err.Trim()}. Pubblicale dalla barra di git e riavvia il workflow.",
                                                            $"The changes are saved in commit {carried[..7]} of the branch «{start}», but cannot be published: {publish.Err.Trim()}. Publish them from the git bar and start the workflow again."));
            }

            string id;
            try
            {
                id = Locked(projectPath, () =>
                {
                    RoundLedger.Open(_store.Root(projectPath), new RoundHeader
                    {
                        Id = roundId, Workflow = chosen.JsonPath, StartedAt = now, StartedBy = Me(projectPath), Values = kept,
                        Branch = roundBranch ?? start, BaseBranch = roundBranch == null ? null : start,
                    });
                    SnapshotWorkflowText(projectPath, roundId, files.ReadText(chosen.JsonPath), wf);
                    foreach (var (stepId, to) in chosenOwners)
                        RoundLedger.Append(_store.Root(projectPath), roundId, stepId, wf.Step(stepId).Agent, new RoundEvent
                        {
                            Type = RoundEventType.Assigned, At = now, By = Me(projectPath), Owner = to, Round = 1, Attempt = 1,
                            Note = "scelto da chi ha avviato il workflow",
                        });
                    CommitAndPublish(projectPath, roundId, $"giro {roundId}: «{wf.Title}» avviato");
                    _logger.LogInformation("[Workflow] giro {Round} aperto: workflow «{Title}» avviato da {Me}, nel ramo {Branch}", roundId, wf.Title, Me(projectPath), roundBranch ?? start);
                    return roundId;
                });
            }
            catch
            {
                // Il giro non è nato: il suo ramo non resta orfano su origin.
                if (roundBranch != null)
                {
                    Git(projectPath, "push", "--quiet", "origin", "--delete", roundBranch);
                    Git(projectPath, "update-ref", "-d", "refs/remotes/origin/" + roundBranch);
                    if (carried != null) Git(projectPath, "update-ref", "-d", MovedRefPrefix + roundId);
                }
                throw;
            }

            var notes = new List<string>();
            // Le modifiche spostate escono dalla cartella solo adesso, col giro aperto, e solo i file ancora identici al commit.
            if (roundBranch != null && carried != null)
            {
                try
                {
                    var left = FolderChanges.Remove(projectPath, carried, pending);
                    notes.Add(Say($"{pending.Count - left.Count} {(pending.Count - left.Count == 1 ? "file spostato" : "file spostati")} nel ramo del giro.",
                                  $"{pending.Count - left.Count} file{(pending.Count - left.Count == 1 ? "" : "s")} moved into the round branch."));
                    if (left.Count > 0)
                        notes.Add(Say($"Cambiati mentre il giro partiva, e rimasti nella tua cartella: {string.Join(", ", left)}.",
                                      $"Changed while the round was starting, and left in your folder: {string.Join(", ", left)}."));
                }
                catch (InvalidOperationException ex)
                {
                    notes.Add(Say($"Le modifiche sono nel ramo del giro, ma non le ho tolte dalla tua cartella: {ex.Message}",
                                  $"The changes are in the round branch, but I did not remove them from your folder: {ex.Message}"));
                }
            }
            else if (carried != null)
                notes.Add(hasOrigin
                    ? Say($"{pending.Count} {(pending.Count == 1 ? "file salvato" : "file salvati")} nel ramo «{start}» e pubblicati.",
                          $"{pending.Count} file{(pending.Count == 1 ? "" : "s")} saved in the branch «{start}» and published.")
                    : Say($"{pending.Count} {(pending.Count == 1 ? "file salvato" : "file salvati")} nel ramo «{start}»: il progetto non ha origin, il commit resta in questo computer.",
                          $"{pending.Count} file{(pending.Count == 1 ? "" : "s")} saved in the branch «{start}»: the project has no origin, the commit stays on this computer."));

            // La parentela del ramo del giro (F1), fuori dal lucchetto del registro, che non è rientrante.
            if (roundBranch != null)
            {
                var problem = _lineage.Record(projectPath, roundBranch, start, sha, BranchKind.Round, id);
                if (problem != null)
                    notes.Add(Say($"Non ho potuto registrare da dove nasce il ramo del giro: {problem}", $"I could not record where the round branch comes from: {problem}"));
            }

            // I passi che partono con l'avvio: quelli dei miei agenti adesso, gli altri sul computer di chi ne risponde.
            Evaluate(projectPath, id);
            return new StartedRound(id, roundBranch ?? start, roundBranch != null, notes);
        }

        /// <summary>Il nome del ramo di un giro: <c>workflow/</c> e l'id del giro (data, workflow, sei caratteri).</summary>
        public const string RoundBranchPrefix = MdExplorer.Features.Agents.Workflow.Scheduler.RoundBranchName.Prefix;

        /// <summary>
        /// Crea su origin il ramo di un giro (16/12/2026) e ne torna il nome: quello scritto nella finestra di avvio, se c'è,
        /// altrimenti quello proposto, <c>workflow/&lt;workflow&gt;/&lt;pezzi di "branch", o la data&gt;</c>. Il ramo nasce
        /// solo se non c'è (<c>--force-with-lease</c> col valore atteso vuoto, e «*» nell'uscita): due avvii insieme non finiscono sullo stesso
        /// ramo. Un nome scritto che c'è già, o che si scontra con un altro ramo, si rifiuta; a quello proposto si aggiunge
        /// -2, -3…
        /// </summary>
        private static string CreateRoundBranch(string projectPath, string workflowPath, WorkflowDescriptor wf, IReadOnlyDictionary<string, string> values, string written, string sha)
        {
            string Say(string it, string en) => MdExplorer.Features.Services.UiText.Say(it, en);
            const string prefix = MdExplorer.Features.Agents.Workflow.Scheduler.RoundBranchName.Prefix;
            // Creato davvero solo se git lo segna «*» (ramo nuovo): «=» vuol dire che c'era già, con lo stesso commit, e un push
            // normale lo darebbe per riuscito (lo stesso ramo per due giri).
            (int Code, string Out, string Err) Create(string name)
            {
                var push = Git(projectPath, "push", "--porcelain", "--force-with-lease=refs/heads/" + name + ":", "origin", sha + ":refs/heads/" + name);
                var created = push.Code == 0 && push.Out.Split('\n').Any(l => l.StartsWith("*\t", StringComparison.Ordinal));
                return (created ? 0 : push.Code == 0 ? 1 : push.Code, push.Out, push.Err.Trim().Length > 0 ? push.Err : push.Out);
            }
            if (!string.IsNullOrWhiteSpace(written))
            {
                var name = written.Trim();
                if (!name.StartsWith(prefix, StringComparison.Ordinal) || name.Length == prefix.Length)
                    throw new InvalidOperationException(Say($"Il nome del ramo di un giro comincia con «{prefix}»: «{name}» non lo fa.",
                                                            $"A round branch name starts with «{prefix}»: «{name}» does not."));
                if (Git(projectPath, "check-ref-format", "--branch", name).Code != 0)
                    throw new InvalidOperationException(Say($"«{name}» non è un nome di ramo valido per git (niente spazi, «..», «~», «^», «:», «?», «*», «[» e niente «/» alla fine).",
                                                            $"«{name}» is not a valid git branch name (no spaces, «..», «~», «^», «:», «?», «*», «[» and no «/» at the end)."));
                var clash = BranchClash(projectPath, name);
                if (clash != null) throw new InvalidOperationException(clash);
                var push = Create(name);
                if (push.Code != 0)
                    throw new InvalidOperationException(BranchClash(projectPath, name) ?? Say($"Il ramo del giro «{name}» non si pubblica su origin: {push.Err.Trim()}",
                                                                                              $"The round branch «{name}» cannot be published on origin: {push.Err.Trim()}"));
                return name;
            }
            var proposed = MdExplorer.Features.Agents.Workflow.Scheduler.RoundBranchName.Propose(workflowPath, wf.BranchPieces, values, DateTime.Now);
            for (var i = 1; i <= 50; i++)
            {
                var candidate = i == 1 ? proposed : proposed + "-" + i;
                if (BranchClash(projectPath, candidate) != null) continue;
                var push = Create(candidate);
                if (push.Code == 0) return candidate;
                // Nato altrove nel frattempo: il prossimo nome. Altrimenti è un problema di origin, e si dice.
                if (BranchClash(projectPath, candidate) == null)
                    throw new InvalidOperationException(Say($"Il ramo del giro «{candidate}» non si pubblica su origin: {push.Err.Trim()}",
                                                            $"The round branch «{candidate}» cannot be published on origin: {push.Err.Trim()}"));
            }
            throw new InvalidOperationException(Say($"Non si trova un nome libero per il ramo del giro dopo «{proposed}-50»: scrivi il nome a mano.",
                                                    $"No free name for the round branch after «{proposed}-50»: write the name by hand."));
        }

        /// <summary>
        /// Perché il ramo <paramref name="name"/> non si può creare: c'è già, oppure c'è un ramo che è una sua «cartella»
        /// (<c>workflow/gara</c> per <c>workflow/gara/x</c>) o che sta dentro di lui. Git non li tiene insieme. Null se è libero,
        /// in questo computer e su origin.
        /// </summary>
        private static string BranchClash(string projectPath, string name)
        {
            string Say(string it, string en) => MdExplorer.Features.Services.UiText.Say(it, en);
            var local = Git(projectPath, "for-each-ref", "--format=%(refname)", "refs/heads/");
            var remote = Git(projectPath, "ls-remote", "--heads", "origin");
            if (remote.Code != 0)
                throw new InvalidOperationException(Say($"Non si legge su origin se il ramo «{name}» c'è già: {remote.Err.Trim()}",
                                                        $"Cannot read on origin whether the branch «{name}» exists: {remote.Err.Trim()}"));
            IEnumerable<string> Heads(string text) => text.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0)
                .Select(l => l.Contains('\t') ? l[(l.IndexOf('\t') + 1)..] : l)
                .Where(r => r.StartsWith("refs/heads/", StringComparison.Ordinal)).Select(r => r["refs/heads/".Length..]);
            foreach (var (heads, it, en) in new[] { (Heads(local.Out), "in questo computer", "on this computer"), (Heads(remote.Out), "su origin", "on origin") })
                foreach (var head in heads)
                {
                    if (head == name)
                        return Say($"Il ramo «{name}» esiste già {it}: cambia il nome.", $"The branch «{name}» already exists {en}: change the name.");
                    if (name.StartsWith(head + "/", StringComparison.Ordinal) || head.StartsWith(name + "/", StringComparison.Ordinal))
                        return Say($"Il ramo «{name}» si scontra con il ramo «{head}» {it}: git non tiene insieme un ramo e un altro che lo usa come cartella. Cambia il nome.",
                                   $"The branch «{name}» clashes with the branch «{head}» {en}: git cannot keep a branch together with another that uses it as a folder. Change the name.");
                }
            return null;
        }

        /// <summary>La copia di sicurezza delle modifiche spostate nel ramo del giro (D13): <c>refs/mde/sposta/&lt;id del giro&gt;</c>.</summary>
        public const string MovedRefPrefix = "refs/mde/sposta/";

        public IReadOnlyList<EntryPoint> EntryPoints(AgentMessage held)
        {
            if (held?.WorkflowRound == null) return Array.Empty<EntryPoint>();
            try
            {
                var wf = WorkflowFor(held.ProjectPath, held.WorkflowRound);
                var step = wf?.Step(held.WorkflowStep);
                if (step == null || !step.Inputs.Values.Any(i => i.Ask != null)) return Array.Empty<EntryPoint>();
                var round = RoundLedger.Load(_store.Root(held.ProjectPath), held.WorkflowRound);
                var before = round.EntriesOf(step.Id);
                var skill = wf.Cards?.Agents.TryGetValue(step.Agent, out var card) == true ? card.Skill(step.Skill) : null;
                return step.Inputs.Where(kv => kv.Value.Ask != null).Select(kv => new EntryPoint
                {
                    Id = kv.Key,
                    Label = !string.IsNullOrWhiteSpace(kv.Value.Label) ? kv.Value.Label
                        : skill?.Inputs?.FirstOrDefault(i => i.Id == kv.Key)?.Description ?? kv.Key,
                    Required = kv.Value.Ask == WorkflowInput.AskRequired,
                    Value = before != null && before.TryGetValue(kv.Key, out var v) ? v : null,
                }).ToList();
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "[Workflow] entry point dello step '{Step}' del giro {Round} non letti", held.WorkflowStep, held.WorkflowRound);
                return Array.Empty<EntryPoint>();
            }
        }

        public MdExplorer.Features.Agents.Workflow.StepSheet StepSheet(AgentMessage held)
        {
            if (held?.WorkflowRound == null || held.WorkflowStep == null) return null;
            try
            {
                var wf = WorkflowFor(held.ProjectPath, held.WorkflowRound);
                var step = wf?.Step(held.WorkflowStep);
                if (step == null || !step.IsAgent) return null;
                var round = RoundLedger.Load(_store.Root(held.ProjectPath), held.WorkflowRound);
                // Un incarico rimasto in posta per un passo che nel registro non è più «da avviare» (l'ha avviato un altro
                // computer): la scheda non c'è, e non è un errore.
                var action = ToStartAction(held.ProjectPath, wf, round, step);
                if (action == null) return null;
                return MdExplorer.Features.Agents.Workflow.StepSheets.Of(wf, action, _ownership.GetActiveOwnership(held.ProjectPath), round, Me(held.ProjectPath));
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "[Workflow] scheda dello step '{Step}' del giro {Round} non composta", held.WorkflowStep, held.WorkflowRound);
                return null;
            }
        }

        /// <summary>
        /// L'incarico di uno step «da avviare», per mostrarlo; null se non lo è. Uno step aperto a più persone («il primo
        /// disponibile») è «da avviare» solo nella posta: nel registro non c'è ancora niente (22/12/2026: la posta non ne
        /// mostrava la scheda, né «Vedi dove sei nel workflow»).
        /// </summary>
        private SchedulerAction ToStartAction(string projectPath, WorkflowDescriptor wf, RoundState round, WorkflowStep step)
        {
            var views = WorkflowScheduler.Views(wf, round);
            if (views[step.Id].Status == StepStatus.Held) return WorkflowScheduler.Resume(wf, round, step);
            return OpenAndReady(wf, round, views, step, OwnerOf(projectPath, wf, round, step)) ? WorkflowScheduler.Resume(wf, round, step, open: true) : null;
        }

        /// <summary>Lo step è aperto a più persone, e ciò che lo fa partire è già successo: aspetta che una lo avvii.</summary>
        private static bool OpenAndReady(WorkflowDescriptor wf, RoundState round, IReadOnlyDictionary<string, StepView> views, WorkflowStep step, StepOwner owner)
            => step.IsAgent && owner.Open && round.Cancelled == null && views[step.Id].Status == StepStatus.NotStarted
               && WorkflowScheduler.TriggerSatisfied(wf, round, views, step);

        public IReadOnlyList<AgentWorkflowStep> StepsOf(string projectPath, string agent)
        {
            var set = Workflows(projectPath);
            if (set == null || string.IsNullOrWhiteSpace(agent)) return Array.Empty<AgentWorkflowStep>();
            return set.SelectMany(w => w.Descriptor.Steps
                    .Where(s => s.Id != null && s.IsAgent && string.Equals(s.Agent, agent, StringComparison.OrdinalIgnoreCase))
                    .Select(s => new AgentWorkflowStep { Document = w.Document, Workflow = w.Descriptor.Title ?? w.Document, Step = s.Id, Label = s.Label ?? s.Id }))
                .ToList();
        }

        public WorkflowMapView WorkflowMap(string projectPath, string document, string roundId, string step, bool closeUp = false, string youAreHere = null)
        {
            WorkflowDescriptor wf;
            RoundState round = null;
            if (!string.IsNullOrWhiteSpace(roundId))
            {
                wf = WorkflowFor(projectPath, roundId)
                     ?? throw new InvalidOperationException(MdExplorer.Features.Services.UiText.Say($"Il workflow del giro {roundId} non si legge.", $"The workflow of round {roundId} cannot be read."));
                round = RoundLedger.Load(_store.Root(projectPath), roundId);
            }
            else
            {
                var wanted = (document ?? "").Replace('\\', '/').Trim('/');
                wf = Workflows(projectPath)?.FirstOrDefault(w => string.Equals((w.Document ?? "").Replace('\\', '/').Trim('/'), wanted, StringComparison.OrdinalIgnoreCase))?.Descriptor
                     ?? throw new InvalidOperationException(MdExplorer.Features.Services.UiText.Say($"'{document}' non è fra i workflow di questo progetto, o ha errori.", $"'{document}' is not among this project's workflows, or it has errors."));
            }
            if (!string.IsNullOrWhiteSpace(step) && wf.Step(step) == null)
                throw new InvalidOperationException(MdExplorer.Features.Services.UiText.Say($"Il workflow non ha lo step '{step}'.", $"The workflow has no step '{step}'."));
            var here = string.IsNullOrWhiteSpace(step) ? null : step;
            if (closeUp)
            {
                var target = here == null ? null : wf.Step(here);
                if (target == null || !target.IsAgent)
                    throw new InvalidOperationException(MdExplorer.Features.Services.UiText.Say("Lo step da vicino si apre sullo step di un agente.", "The close view opens on an agent's step."));
                // In un giro, se il passo aspetta l'avvio, la scheda porta i valori del giro; altrimenti il workflow com'è scritto.
                var action = (round == null ? null : ToStartAction(projectPath, wf, round, target)) ?? WorkflowScheduler.Outline(wf, target);
                var sheet = MdExplorer.Features.Agents.Workflow.StepSheets.Of(wf, action, _ownership.GetActiveOwnership(projectPath), round, Me(projectPath));
                var waiting = PendingChangesOf(projectPath, document, round?.Header?.Id, target.Id).Select(v => new StepSheetPending
                {
                    Other = Same(v.Request.Step, target.Id) ? v.Request.Other : v.Request.Step,
                    OtherLabel = Same(v.Request.Step, target.Id) ? v.OtherLabel : v.StepLabel,
                    // Verso questo passo: chi è l'altro sta prima. «before» chiesto da qui, oppure «after» chiesto dall'altro.
                    Incoming = Same(v.Request.Step, target.Id) == (v.Request.Direction == WorkflowChangeRequest.Before),
                    What = v.Request.What,
                    WaitingFor = string.Join(", ", v.Owners.Select(o => o.Name ?? o.Email)),
                }).ToList();
                return new WorkflowMapView { Title = wf.Title, Step = target.Label, Plantuml = WorkflowPlantuml.RenderStep(wf, sheet, waiting, WorkflowDocumentNames.TitlesFrom(projectPath), youAreHere, round) };
            }
            return new WorkflowMapView { Title = wf.Title, Step = here == null ? null : wf.Step(here).Label, Plantuml = WorkflowPlantuml.RenderMap(wf, here, round, WorkflowDocumentNames.TitlesFrom(projectPath)) };
        }

        public string StartBody(AgentMessage held, IReadOnlyDictionary<string, string> entries)
        {
            if (held?.WorkflowRound == null) return null;
            // D16: un incarico che aspettava «Avvia» si ricompone con la scheda del ramo del giro com'è adesso (scaricato prima),
            // non com'era quando è entrato in posta.
            RoundFiles(held.ProjectPath, held.WorkflowRound, fetch: true);
            var wf = WorkflowFor(held.ProjectPath, held.WorkflowRound);
            var step = wf?.Step(held.WorkflowStep);
            // Si ricompone sempre: anche il workflow del giro può essere cambiato da quando l'incarico è entrato in posta (D8).
            if (step == null) return null;
            var round = RoundLedger.Load(_store.Root(held.ProjectPath), held.WorkflowRound);
            var owner = OwnerOf(held.ProjectPath, wf, round, step);
            // Uno step aperto che intanto ha preso un altro (la sua presa è arrivata, la mia richiesta non è ancora ritirata).
            if (TakenByOther(held.ProjectPath, held.WorkflowRound, step, round, owner) is { } taken) throw taken;
            var action = WorkflowScheduler.Resume(wf, round, step, entries, owner.Open);
            if (action.Kind == SchedulerActionKind.Blocked) throw new InvalidOperationException(action.Reason);
            var missing = action.MissingEntries;
            if (missing.Count > 0)
                throw new InvalidOperationException(MdExplorer.Features.Services.UiText.Say(
                    $"Per avviare «{step.Label}» {(missing.Count == 1 ? "manca" : "mancano")}: {string.Join(", ", missing.Select(m => m.Label ?? m.Description ?? m.Id))}.",
                    $"To start «{step.Label}» {(missing.Count == 1 ? "this is" : "these are")} missing: {string.Join(", ", missing.Select(m => m.Label ?? m.Description ?? m.Id))}."));
            return MdExplorer.Features.Agents.AgentTexts.Assignment(_language.Current, action, held.WorkflowRound);
        }

        public CopyRedo RedoInCopy(AgentMessage assignment, string copyCardContent, IReadOnlyDictionary<string, string> newValues)
        {
            if (assignment?.WorkflowRound == null) return null;
            var agent = assignment.ToAgent;
            var parsed = new MdExplorer.Features.Yaml.YamlAgentCardParser().GetDescriptor(copyCardContent ?? "");
            if (!parsed.IsValid)
                throw new InvalidOperationException(MdExplorer.Features.Services.UiText.Say(
                    $"Nella copia la scheda di «{agent}» non si legge: {parsed.RegistrationError}. Correggila e rilancia.",
                    $"In the copy the card of «{agent}» cannot be read: {parsed.RegistrationError}. Fix it and relaunch."));
            if (string.IsNullOrWhiteSpace(parsed.Prompt))
                throw new InvalidOperationException(MdExplorer.Features.Services.UiText.Say(
                    $"Nella copia la scheda di «{agent}» non ha più il prompt (la sezione «Prompt template» in fondo): rimettilo e rilancia.",
                    $"In the copy the card of «{agent}» no longer has its prompt (the «Prompt template» section at the end): put it back and relaunch."));

            var wf = WorkflowFor(assignment.ProjectPath, assignment.WorkflowRound)
                ?? throw new InvalidOperationException(MdExplorer.Features.Services.UiText.Say(
                    $"Il workflow del giro {assignment.WorkflowRound} non si legge: l'incarico non si ricompone.",
                    $"The workflow of round {assignment.WorkflowRound} cannot be read: the assignment cannot be recomposed."));
            var step = wf.Step(assignment.WorkflowStep)
                ?? throw new InvalidOperationException(MdExplorer.Features.Services.UiText.Say(
                    $"Il giro {assignment.WorkflowRound} non ha lo step «{assignment.WorkflowStep}»: l'incarico non si ricompone.",
                    $"Round {assignment.WorkflowRound} has no step «{assignment.WorkflowStep}»: the assignment cannot be recomposed."));
            var round = RoundLedger.Load(_store.Root(assignment.ProjectPath), assignment.WorkflowRound);
            var action = WorkflowScheduler.Redo(wf, round, step, parsed.Prompt, newValues);
            return new CopyRedo
            {
                Body = MdExplorer.Features.Agents.AgentTexts.Assignment(_language.Current, action, assignment.WorkflowRound),
                // Nuovo = il passo del workflow non lo conosce: gli altri ingressi vengono tutti dal passo (Begin).
                NewValues = action.Inputs.Where(i => !step.Inputs.ContainsKey(i.Id))
                    .Select(i => new EntryPoint { Id = i.Id, Label = i.Label, Required = true, Value = i.Text }).ToList(),
                Missing = action.MissingEntries.Select(i => i.Label ?? i.Id).ToList(),
            };
        }

        private static string AutoStartKey(string projectPath, string agent)
            => "AgentAutoStart|" + (agent ?? "").Trim().ToLowerInvariant() + "|" + System.IO.Path.GetFullPath(projectPath ?? ".").TrimEnd(System.IO.Path.DirectorySeparatorChar);

        public bool AutoStart(string projectPath, string agent)
        {
            try
            {
                var key = AutoStartKey(projectPath, agent);
                using var scope = _scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<IUserSettingsDB>();
                db.BeginTransaction();
                var on = db.GetDal<Setting>().GetList().FirstOrDefault(x => x.Name == key)?.ValueInt == 1;
                db.Commit();
                return on;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "[Workflow] scelta di avvio automatico di '{Agent}' non letta: lo avvia il responsabile", agent);
                return false;
            }
        }

        public void SetAutoStart(string projectPath, string agent, bool enabled)
        {
            var key = AutoStartKey(projectPath, agent);
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUserSettingsDB>();
            db.BeginTransaction();
            var dal = db.GetDal<Setting>();
            var row = dal.GetList().FirstOrDefault(x => x.Name == key) ?? new Setting { Name = key };
            row.ValueInt = enabled ? 1 : 0;
            dal.Save(row);
            db.Commit();
            _logger.LogInformation("[Workflow] avvio automatico degli step di '{Agent}' = {Enabled}", agent, enabled);
        }

        public void OnOwnerStarted(AgentMessage message, IReadOnlyDictionary<string, string> entries = null)
        {
            if (message?.WorkflowRound == null) return;
            var step = WorkflowFor(message.ProjectPath, message.WorkflowRound)?.Step(message.WorkflowStep);
            if (step == null) return;
            if (CancellationOf(message.ProjectPath, message.WorkflowRound) is { } cancelled)
                throw new InvalidOperationException(WhyCancelled(cancelled));
            var swf = WorkflowFor(message.ProjectPath, message.WorkflowRound);
            Locked(message.ProjectPath, () =>
            {
                // Uno step aperto si prende prima di avviarlo: se l'ha preso un altro, qui ci si ferma e l'agente non parte.
                Claim(message.ProjectPath, message.WorkflowRound, swf, step);
                Write(message.ProjectPath, message.WorkflowRound, step, new RoundEvent
            {
                Type = RoundEventType.Started, At = DateTime.UtcNow, By = Me(message.ProjectPath),
                Round = message.WorkflowRoundNo ?? 1, Attempt = message.WorkflowAttempt ?? 1,
                Note = message.OwnerNote, Engine = message.StartProvider, Model = message.StartModel,
                Inputs = entries == null ? null : entries.Where(kv => step.Inputs.TryGetValue(kv.Key, out var i) && i.Ask != null && !string.IsNullOrWhiteSpace(kv.Value))
                    .ToDictionary(kv => kv.Key, kv => kv.Value.Trim(), StringComparer.Ordinal) is { Count: > 0 } given ? given : null,
            }, $"giro {message.WorkflowRound}: «{step.Label}» avviato dal responsabile");
            });
        }

        public void OnOwnerDeclined(AgentMessage message, string reason)
        {
            if (message?.WorkflowRound == null) return;
            var step = WorkflowFor(message.ProjectPath, message.WorkflowRound)?.Step(message.WorkflowStep);
            if (step == null) return;
            var wf = WorkflowFor(message.ProjectPath, message.WorkflowRound);
            var written = Locked(message.ProjectPath, () =>
            {
                // Un incarico «da avviare» rimasto nella posta per un passo che intanto è andato avanti (consegnato,
                // approvato): rifiutarlo chiude solo quell'incarico. Scritto nel registro, il «non avviato» copriva
                // l'approvazione e il giro mostrava il passo come rifiutato (01/12/2026).
                // Uno step aperto (D5): chi non lo avvia lo prende e lo rifiuta, come farebbe il responsabile unico.
                var claimed = Claim(message.ProjectPath, message.WorkflowRound, wf, step);
                var status = WorkflowScheduler.Views(wf, RoundLedger.Load(_store.Root(message.ProjectPath), message.WorkflowRound))[step.Id].Status;
                if (status != StepStatus.Held && !(claimed && status == StepStatus.NotStarted))
                {
                    _logger.LogWarning("[Workflow] giro {Round}: «{Step}» è già {Status}: il rifiuto dell'incarico {Id} non va nel registro",
                        message.WorkflowRound, step.Label, status, message.Id);
                    return false;
                }
                Write(message.ProjectPath, message.WorkflowRound, step, new RoundEvent
                {
                    Type = RoundEventType.Declined, At = DateTime.UtcNow, By = Me(message.ProjectPath),
                    Round = message.WorkflowRoundNo ?? 1, Attempt = message.WorkflowAttempt ?? 1, Note = reason,
                }, $"giro {message.WorkflowRound}: «{step.Label}» non avviato");
                return true;
            });
            if (!written) return;
            // Un passo facoltativo scartato lascia partire chi lo aspetta (R7 della valutazione del 07/11).
            if (step.Optional) Evaluate(message.ProjectPath, message.WorkflowRound);
        }

        public void RefreshLedger(string projectPath) => _store.Refresh(projectPath, work => Locked(projectPath, work));

        public void Reconcile(string projectPath, bool refresh = true)
        {
            if (Workflows(projectPath) is not { Count: > 0 } || !_store.IsAvailable(projectPath)) return;
            if (refresh)
            try { RefreshLedger(projectPath); }
            catch (Exception ex) { _logger.LogWarning(ex, "[Workflow] il registro dei giri non si è aggiornato da origin: si lavora con quello che c'è"); }
            foreach (var id in RoundLedger.RoundIds(_store.Root(projectPath)))
            {
                try
                {
                    var rwf = WorkflowFor(projectPath, id);
                    if (rwf == null) continue;
                    // Annullato altrove: qui si chiude quello che resta del giro, una volta, e non si valuta più.
                    if (CancellationOf(projectPath, id) is { } cancelled)
                    {
                        if (_told.TryAdd($"{projectPath}|{id}|cancelled", 0)) Locked(projectPath, () => CloseHere(projectPath, id, cancelled));
                        continue;
                    }
                    Locked(projectPath, () =>
                    {
                        var round = RoundLedger.Load(_store.Root(projectPath), id);
                        var wf = rwf;   // il workflow con cui è nato il giro
                        var views = WorkflowScheduler.Views(wf, round);
                        var me = Me(projectPath);
                        foreach (var step in wf.Steps)
                        {
                            var view = views[step.Id];
                            if (view.Status == StepStatus.NotStarted) continue;
                            var owner = OwnerOf(projectPath, wf, round, step);
                            var approver = step.RequiresApproval ? ApproverOf(projectPath, wf, round, step) : owner;
                            // Una consegna da approvare si decide sul computer di chi approva (il responsabile, o il ruolo di approval.by).
                            if (view.Status == StepStatus.Delivered && Same(approver.Email, me))
                                AdoptDelivery(projectPath, id, step, view.Last);
                            if (owner.Open) continue;   // aperto: è nella posta di chi può prenderlo (OfferOpenSteps)
                            if (!Same(owner.Email, me))
                            {
                                // Preso da un altro (presa e avvio arrivati insieme): il ritiro dice «lo ha preso».
                                Withdraw(projectPath, id, step, owner.Email ?? owner.Problem,
                                    taken: round.Claims.Any(c => c.Step == step.Id && Same(c.By, owner.Email)));
                                continue;
                            }
                            FailInterruptedProgram(projectPath, id, step, view, me);
                            if (view.Status == StepStatus.Asked && !HasPersonMessage(projectPath, id, step.Id))
                                Execute(projectPath, id, WorkflowScheduler.Ask(wf, round, step), startedBy: null, resumed: true);
                            else if (view.Status == StepStatus.Held && !HasPendingAssignment(projectPath, id, step.Id))
                                Execute(projectPath, id, WorkflowScheduler.Resume(wf, round, step), startedBy: null, resumed: true);
                            if (step.ApprovalBy != null && !Same(approver.Email, me))
                                MirrorDecisions(projectPath, round, step);
                        }
                    });
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "[Workflow] giro {Round}: la ripresa degli step in sospeso è fallita", id);
                    continue;
                }
                Evaluate(projectPath, id);
            }
        }

        public void PassTo(AgentMessage held, string toEmail, string note)
        {
            if (held?.WorkflowRound == null) throw new InvalidOperationException(MdExplorer.Features.Services.UiText.Say("Questo incarico non è di un giro del workflow: non c'è uno step da passare.", "This assignment is not part of a workflow round: there is no step to hand over."));
            var projectPath = held.ProjectPath;
            var wf = WorkflowFor(projectPath, held.WorkflowRound) ?? throw new InvalidOperationException(MdExplorer.Features.Services.UiText.Say("Il progetto non ha un workflow attivo.", "The project has no active workflow."));
            var step = wf.Step(held.WorkflowStep) ?? throw new InvalidOperationException(MdExplorer.Features.Services.UiText.Say($"Lo step '{held.WorkflowStep}' non è nel workflow.", $"Step '{held.WorkflowStep}' is not in the workflow."));
            var to = (toEmail ?? "").Trim().ToLowerInvariant();
            var me = Me(projectPath);
            Locked(projectPath, () =>
            {
                var round = RoundLedger.Load(_store.Root(projectPath), held.WorkflowRound);
                var now = OwnerOf(projectPath, wf, round, step);
                if (now.Open)
                    throw new InvalidOperationException(MdExplorer.Features.Services.UiText.Say(
                        $"«{step.Label}» non assegnato: è già nella posta del team ({string.Join(", ", now.Offered)}).",
                        $"«{step.Label}» is unassigned and already in the team's mail ({string.Join(", ", now.Offered)})."));
                if (!Same(now.Email, me))
                    throw new InvalidOperationException(MdExplorer.Features.Services.UiText.Say($"«{step.Label}» non è tuo ({now.Email ?? now.Problem}): lo passa chi ne risponde.", $"«{step.Label}» is not yours ({now.Email ?? now.Problem}): its owner hands it over."));
                var team = Team(projectPath, TableOf(projectPath, held.WorkflowRound), step.Agent);
                if (Same(to, me)) throw new InvalidOperationException(MdExplorer.Features.Services.UiText.Say($"«{step.Label}» è già tuo.", $"«{step.Label}» is already yours."));
                if (!team.Any(o => Same(o.Email, to)))
                    throw new InvalidOperationException($"{(to.Length == 0 ? "Scegli a chi" : to + " non risponde dell'agente '" + step.Agent + "'")}: " +
                        $"«{step.Label}» si passa a chi ne risponde con te ({string.Join(", ", team.Where(o => !Same(o.Email, me)).Select(o => o.Email))}).");
                var view = WorkflowScheduler.View(wf, round, step);
                Write(projectPath, held.WorkflowRound, step, new RoundEvent
                {
                    Type = RoundEventType.Assigned, At = DateTime.UtcNow, By = me, Owner = to, Round = view.Round, Attempt = view.Attempt,
                    Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim(),
                }, $"giro {held.WorkflowRound}: «{step.Label}» passato a {to}");
                Withdraw(projectPath, held.WorkflowRound, step, to);
            });
            _logger.LogInformation("[Workflow] giro {Round}: «{Step}» passato da {Me} a {To}", held.WorkflowRound, step.Label, me, to);
        }

        public void TakeOver(string projectPath, string roundId, string stepId)
        {
            var wf = WorkflowFor(projectPath, roundId) ?? throw new InvalidOperationException(MdExplorer.Features.Services.UiText.Say("Il progetto non ha un workflow attivo.", "The project has no active workflow."));
            var step = wf.Step(stepId) ?? throw new InvalidOperationException(MdExplorer.Features.Services.UiText.Say($"Lo step '{stepId}' non è nel workflow.", $"Step '{stepId}' is not in the workflow."));
            var me = Me(projectPath);
            Locked(projectPath, () =>
            {
                var round = RoundLedger.Load(_store.Root(projectPath), roundId);
                var now = OwnerOf(projectPath, wf, round, step);
                if (now.Email != null)
                    throw new InvalidOperationException(MdExplorer.Features.Services.UiText.Say($"«{step.Label}» è di {now.Email}: si prende solo uno step di chi non ne risponde più.", $"«{step.Label}» belongs to {now.Email}: you can only take a step from someone who is no longer its owner."));
                if (!now.CanTake.Any(e => Same(e, me)))
                    throw new InvalidOperationException(now.CanTake.Count == 0
                        ? now.Problem
                        : $"«{step.Label}» lo prende chi risponde dell'agente '{step.Agent}' ({string.Join(", ", now.CanTake)}), e tu ({me}) no.");
                var view = WorkflowScheduler.View(wf, round, step);
                Write(projectPath, roundId, step, new RoundEvent
                {
                    Type = RoundEventType.Assigned, At = DateTime.UtcNow, By = me, Owner = me, Round = view.Round, Attempt = view.Attempt,
                    Note = "preso da chi ne risponde: chi lo aveva non risponde più dell'agente",
                }, $"giro {roundId}: «{step.Label}» preso da {me}");
            });
            _logger.LogInformation("[Workflow] giro {Round}: «{Step}» preso da {Me}", roundId, step.Label, me);
            // Il passo ora è mio: si riprende da qui (incarico da avviare, consegna da approvare) e si valuta il giro.
            Reconcile(projectPath, refresh: false);
            Evaluate(projectPath, roundId);
        }

        public string NotYours(AgentMessage message)
        {
            if (message?.WorkflowRound == null) return null;
            return NotYours(message.ProjectPath, message.WorkflowRound, message.WorkflowStep);
        }

        public string NotYours(AgentMergeRequest request)
        {
            var link = request == null ? null : LinkOfRun(request.ProjectPath, request.RunId);
            if (link == null) return null;
            // Una consegna da decidere è di chi approva (approval.by, F5); far ripartire un rifiuto è di chi risponde dell'agente.
            if (request.Status != AgentMergeRequest.StatusEnum.Pending) return NotYours(request.ProjectPath, link.RoundId, link.Step);
            var wf = WorkflowFor(request.ProjectPath, link.RoundId);
            var step = wf?.Step(link.Step);
            if (step == null) return null;
            var approver = ApproverOf(request.ProjectPath, wf, RoundLedger.Load(_store.Root(request.ProjectPath), link.RoundId), step);
            if (Same(approver.Email, Me(request.ProjectPath))) return null;
            if (approver.Email == null) return approver.Problem;
            return step.ApprovalBy != null
                ? MdExplorer.Features.Services.UiText.Say($"«{step.Label}» lo approva {approver.Email} (ruolo {step.ApprovalBy}), dal suo computer.", $"«{step.Label}» is approved by {approver.Email} (role {step.ApprovalBy}), from their own computer.")
                : MdExplorer.Features.Services.UiText.Say($"«{step.Label}» è di {approver.Email}: lo decide chi ne risponde, dal suo computer.", $"«{step.Label}» belongs to {approver.Email}: the owner decides, from their own computer.");
        }

        private string NotYours(string projectPath, string roundId, string stepId)
        {
            var wf = WorkflowFor(projectPath, roundId);
            var step = wf?.Step(stepId);
            if (step == null) return null;
            var owner = OwnerOf(projectPath, wf, RoundLedger.Load(_store.Root(projectPath), roundId), step);
            if (owner.IsFor(Me(projectPath))) return null;
            return owner.Email != null
                ? MdExplorer.Features.Services.UiText.Say($"«{step.Label}» è di {owner.Email}: lo decide chi ne risponde, dal suo computer.", $"«{step.Label}» belongs to {owner.Email}: the owner decides, from their own computer.")
                : owner.Problem;
        }

        public IReadOnlyList<RoundProgress> ProgressOfRun(string projectPath, string runId)
        {
            if (Workflows(projectPath) is not { Count: > 0 } || string.IsNullOrWhiteSpace(runId) || !_store.IsAvailable(projectPath)) return Array.Empty<RoundProgress>();
            var result = new List<RoundProgress>();
            var wrote = RunsThatWrote(projectPath);
            // I giri in cui questo turno ha lavorato un passo e la persona ha premuto un suo pulsante: di qualunque workflow.
            foreach (var round in AllRounds(projectPath).OrderBy(r => r.Header.StartedAt))
            {
                var sources = round.Steps.Values
                    .Where(r => r.Events.Any(e => SameRun(e.Run, runId)) && r.Events.Any(e => e.Type == RoundEventType.Replied))
                    .Select(r => r.Step).ToList();
                if (sources.Count == 0) continue;
                var rwf = WorkflowFor(projectPath, round.Header.Id);
                if (rwf == null) continue;
                var views = WorkflowScheduler.Views(rwf, round);
                foreach (var source in sources)
                    foreach (var step in rwf.Steps.Where(s => s.Id != source && s.Trigger?.Kind != WorkflowTriggerKind.Launch))
                        result.Add(Progress(projectPath, rwf, round, step, views[step.Id], wrote));
            }
            return result;
        }

        public RoundCancellation Cancel(string projectPath, string roundId, string note)
        {
            var summary = CancelCheck(projectPath, roundId);
            if (summary.Cancelled) return CancellationOf(projectPath, roundId);
            var me = Me(projectPath);
            return CancelLocked(projectPath, roundId, note, me);
        }

        /// <summary>Il giro si può annullare da qui (chi l'ha lanciato, non concluso); throws con il perché.</summary>
        private RoundSummary CancelCheck(string projectPath, string roundId)
        {
            if (!_store.IsAvailable(projectPath))
                throw new InvalidOperationException(MdExplorer.Features.Services.UiText.Say("Il progetto non è un repository git: qui non ci sono giri.", "The project is not a git repository: there are no rounds here."));
            var summary = Rounds(projectPath).FirstOrDefault(r => r.Id == roundId)
                ?? throw new InvalidOperationException(MdExplorer.Features.Services.UiText.Say($"Il giro '{roundId}' non c'è nel registro di questo progetto.", $"Round '{roundId}' is not in this project's ledger."));
            if (summary.Cancelled) return summary;
            if (summary.Finished)
                throw new InvalidOperationException(MdExplorer.Features.Services.UiText.Say("Il giro è già concluso: non c'è niente da annullare, si archivia.", "The round is already finished: there is nothing to cancel, archive it."));
            if (summary.WhyNotCancel != null) throw new UnauthorizedAccessException(summary.WhyNotCancel);
            // D20: la copia del giro si chiude con lui; con lavoro non salvato ci si ferma prima.
            var own = OwnRoundBranch(projectPath, roundId);
            if (own != null) RequireRoundCopySaved(projectPath, roundId, own);
            return summary;
        }

        private RoundCancellation CancelLocked(string projectPath, string roundId, string note, string me)
        {
            return Locked(projectPath, () =>
            {
                var written = RoundLedger.Cancel(_store.Root(projectPath), roundId, new RoundCancellation
                {
                    At = DateTime.UtcNow, By = me, Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim(),
                });
                // Un giro annullato va in archivio per tutti, nello stesso commit (22/12/2026).
                RoundLedger.Archive(_store.Root(projectPath), roundId, me, true, DateTime.UtcNow);
                CommitAndPublish(projectPath, roundId, $"giro {roundId}: annullato");
                _told.TryAdd($"{projectPath}|{roundId}|cancelled", 0);
                CloseHere(projectPath, roundId, written);
                _logger.LogInformation("[Workflow] giro {Round} annullato da {Me}", roundId, me);
                // D8: il ramo del giro sparisce con il giro, e lo si dice.
                var round = RoundLedger.Load(_store.Root(projectPath), roundId);
                if (round.Header.BaseBranch != null && round.Ended == null)
                {
                    // D18: le correzioni rimaste solo nel ramo del giro si perdono con lui, e lo si dice.
                    var lost = LostWithRoundBranch(projectPath, round.Header.Branch, round.Header.BaseBranch) ?? "";
                    var problem = DeleteRoundBranch(projectPath, roundId, round.Header.Branch);
                    RemoveRoundCopy(projectPath, roundId, round.Header.Branch);
                    TellUser(projectPath, MdExplorer.Features.Agents.AgentTexts.PersonStepSender, problem == null
                        ? MdExplorer.Features.Agents.AgentTexts.Pick(_language.Current,
                            $"[INFO] Giro {roundId} annullato: il suo ramo «{round.Header.Branch}» è cancellato, su origin e su questo computer." + lost,
                            $"[INFO] Round {roundId} cancelled: its branch «{round.Header.Branch}» is deleted, on origin and on this computer." + lost)
                        : MdExplorer.Features.Agents.AgentTexts.Pick(_language.Current,
                            $"[INFO] Giro {roundId} annullato, ma il suo ramo «{round.Header.Branch}» non si cancella da origin: {problem}" + lost,
                            $"[INFO] Round {roundId} cancelled, but its branch «{round.Header.Branch}» cannot be deleted from origin: {problem}" + lost));
                }
                return written;
            });
        }

        public bool IsCancelled(string projectPath, string roundId) => CancellationOf(projectPath, roundId) != null;

        /// <summary>L'annullamento del giro, o null (anche se il giro non si legge: lì decide chi lo legge).</summary>
        private RoundCancellation CancellationOf(string projectPath, string roundId)
        {
            if (string.IsNullOrWhiteSpace(roundId) || !_store.IsAvailable(projectPath)) return null;
            try { return RoundLedger.Load(_store.Root(projectPath), roundId).Cancelled; }
            catch (Exception ex) { _logger.LogWarning(ex, "[Workflow] giro {Round}: non si legge se è annullato", roundId); return null; }
        }

        private static string WhyCancelled(RoundCancellation c)
            => MdExplorer.Features.Services.UiText.Say(
                $"Il giro è stato annullato da {c.By ?? "chi l'ha lanciato"}{(string.IsNullOrWhiteSpace(c.Note) ? "" : ": " + c.Note)}.",
                $"The round was cancelled by {c.By ?? "whoever launched it"}{(string.IsNullOrWhiteSpace(c.Note) ? "" : ": " + c.Note)}.");

        /// <summary>
        /// Su questo computer, quello che resta di un giro annullato: gli incarichi in coda o al lavoro diventano falliti con il
        /// perché, il «tocca a te» delle persone esce dalla posta, le consegne da approvare si chiudono, i turni si fermano.
        /// Sotto il lock.
        /// </summary>
        private void CloseHere(string projectPath, string roundId, RoundCancellation cancelled)
        {
            var why = WhyCancelled(cancelled);   // prima della transazione: la lingua non si legge dentro
            var round = RoundLedger.Load(_store.Root(projectPath), roundId);
            var runs = round.Steps.Values.SelectMany(r => r.Events).Where(e => !string.IsNullOrEmpty(e.Run))
                .Select(e => e.Run.Replace("-", "").ToLowerInvariant()).ToHashSet();

            var working = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var closedMessages = 0;
            using (var scope = _scopeFactory.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<IUserSettingsDB>();
                db.BeginTransaction();
                var dal = db.GetDal<AgentMessage>();
                var ofRound = dal.GetList().ToList().Where(m => m.WorkflowRound == roundId && AgentPathComparer.Equals(m.ProjectPath, projectPath)).ToList();
                foreach (var m in ofRound)
                {
                    if (m.ToAgent == ConversationHopGuard.UserRecipient)
                    {
                        if (m.TriggerSource == MdExplorer.Features.Agents.AgentTexts.PersonStepSource && m.ArchivedAt == null)
                        {
                            m.ArchivedAt = DateTime.UtcNow;
                            m.ReadAt ??= DateTime.UtcNow;
                            dal.Save(m);
                            closedMessages++;
                        }
                        continue;
                    }
                    if (m.State != AgentMessage.StateEnum.Pending && m.State != AgentMessage.StateEnum.Delivered) continue;
                    if (m.State == AgentMessage.StateEnum.Delivered) working.Add(m.ToAgent);
                    m.State = AgentMessage.StateEnum.Failed;
                    m.Error = why;
                    m.ProcessedAt = DateTime.UtcNow;
                    m.DeferredReason = null;
                    m.NextAttemptAt = null;
                    dal.Save(m);
                    closedMessages++;
                }
                db.Commit();
            }
            var closedRequests = CloseRequests(projectPath, null, runs, why);

            // I turni del giro ancora in corso qui: quelli con il turno nel registro (il lancio), e quelli degli incarichi al lavoro.
            var stopped = 0;
            foreach (var a in _board.Running(projectPath))
                if (a.RunId != null && runs.Contains(a.RunId.Replace("-", "").ToLowerInvariant()) || working.Contains(a.AgentName ?? ""))
                    if (_board.Stop(a.Id)) stopped++;

            _logger.LogInformation("[Workflow] giro {Round} annullato: qui chiusi {Messages} incarichi, {Requests} consegne, fermati {Turns} turni",
                roundId, closedMessages, closedRequests, stopped);
        }

        /// <summary>Chiude come rifiutate le consegne da approvare indicate (per id o per turno), con il perché. Quante.</summary>
        private int CloseRequests(string projectPath, IEnumerable<Guid> ids, HashSet<string> runs, string why)
        {
            var wanted = ids?.ToHashSet();
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUserSettingsDB>();
            db.BeginTransaction();
            var dal = db.GetDal<AgentMergeRequest>();
            var pending = dal.GetList().ToList().Where(r => r.Status == AgentMergeRequest.StatusEnum.Pending && AgentPathComparer.Equals(r.ProjectPath, projectPath)
                                                          && (wanted != null && wanted.Contains(r.Id)
                                                              || runs != null && r.RunId != null && runs.Contains(r.RunId.Replace("-", "").ToLowerInvariant()))).ToList();
            foreach (var r in pending)
            {
                r.Status = AgentMergeRequest.StatusEnum.Rejected;
                r.DecidedAt = DateTime.UtcNow;
                r.Note = why;
                dal.Save(r);
            }
            db.Commit();
            foreach (var r in pending) TellLostCorrections(r);
            return pending.Count;
        }

        private IEnumerable<RoundState> AllRounds(string projectPath)
        {
            foreach (var id in RoundLedger.RoundIds(_store.Root(projectPath)))
            {
                RoundState round;
                try { round = RoundLedger.Load(_store.Root(projectPath), id); }
                catch (Exception ex) { _logger.LogError(ex, "[Workflow] giro {Round} illeggibile", id); continue; }
                yield return round;
            }
        }

        private static bool SameRun(string a, string b)
            => a != null && b != null && string.Equals(a.Replace("-", ""), b.Replace("-", ""), StringComparison.OrdinalIgnoreCase);

        public IReadOnlyList<RoundSummary> Rounds(string projectPath)
        {
            if (Workflows(projectPath) is not { Count: > 0 } || !_store.IsAvailable(projectPath)) return Array.Empty<RoundSummary>();
            var result = new List<RoundSummary>();
            var wrote = RunsThatWrote(projectPath);
            var me = Me(projectPath);
            // Le responsabilità di OGGI: servono solo ai giri ancora aperti (chi può annullarli).
            var table = new Lazy<IReadOnlyList<OwnershipEntry>>(() => _ownership.GetActiveOwnership(projectPath));
            foreach (var id in RoundLedger.RoundIds(_store.Root(projectPath)))
            {
                RoundState round;
                try { round = RoundLedger.Load(_store.Root(projectPath), id); }
                catch (Exception ex) { _logger.LogError(ex, "[Workflow] giro {Round} illeggibile", id); continue; }
                var rwf = WorkflowFor(projectPath, id);
                if (rwf == null) continue;
                var views = WorkflowScheduler.Views(rwf, round);
                var steps = rwf.Steps.Select(step => Progress(projectPath, rwf, round, step, views[step.Id], wrote)).ToList();
                // Chi ha scritto alla persona da un altro computer si vede solo dal registro: si legge solo se qui manca qualcuno.
                if (steps.Any(s => s.Silent))
                    try
                    {
                        var everywhere = wrote.Concat(RoundLedger.Messages(_store.Root(projectPath), id).Select(m => RunKey(m.Run))).ToHashSet();
                        steps = rwf.Steps.Select(step => Progress(projectPath, rwf, round, step, views[step.Id], everywhere)).ToList();
                    }
                    catch (Exception ex) { _logger.LogError(ex, "[Workflow] giro {Round}: messaggi illeggibili", id); }
                var closed = new[] { "approved", "done", "declined", "failed" };
                var events = round.Steps.Values.SelectMany(r => r.Events).ToList();
                var variables = round.Variables;
                var open = round.Cancelled == null && !steps.All(s => closed.Contains(s.State));
                // Il ruolo che avvia si legge dal workflow com'è OGGI nel progetto, non da quello con cui il giro è nato: un
                // giro nato prima che il workflow dicesse chi lo avvia lo annulla comunque chi ha il ruolo adesso.
                var whyNot = open ? WhyNotCanceller(() => CurrentOf(projectPath, id)?.Descriptor.LaunchBy, round.Header.StartedBy, table, me) : null;
                var over = round.Cancelled != null || !open || WorkflowScheduler.IsStopped(rwf, round, views);
                result.Add(new RoundSummary
                {
                    ArchivedBy = round.ArchivedBy,
                    WhyNotArchive = over ? WhyNotArchiver(projectPath, rwf, () => CurrentOf(projectPath, id)?.Descriptor.LaunchBy, round, table, me) : null,
                    Id = id, Title = rwf.Title, StartedAt = round.Header.StartedAt, StartedBy = round.Header.StartedBy,
                    NamedValues = rwf.Variables.Keys.Where(n => variables.TryGetValue(n, out var v) && !string.IsNullOrWhiteSpace(v))
                        .Select(n => new KeyValuePair<string, string>(n, variables[n])).ToList(),
                    Values = rwf.Variables.Keys.Where(variables.ContainsKey).Select(k => variables[k]).ToList(),
                    LastActivityAt = events.Count > 0 ? events.Max(e => e.At) : round.Header.StartedAt,
                    Steps = steps,
                    StepsTotal = steps.Count,
                    StepsDone = steps.Count(s => s.State is "approved" or "done"),
                    Finished = steps.All(s => closed.Contains(s.State)),
                    Stopped = !steps.All(s => closed.Contains(s.State)) && round.Cancelled == null && WorkflowScheduler.IsStopped(rwf, round, views),
                    Cancelled = round.Cancelled != null,
                    Branch = round.Header.Branch,
                    BaseBranch = round.Header.BaseBranch,
                    EndedHow = round.Ended?.How,
                    EndedBranch = round.Ended?.Branch,
                    CancelledBy = round.Cancelled?.By,
                    CancelNote = round.Cancelled?.Note,
                    CanCancel = open && whyNot == null,
                    WhyNotCancel = open ? whyNot : null,
                    Runs = events.Where(e => !string.IsNullOrEmpty(e.Run)).Select(e => e.Run.Replace("-", "")).Distinct().ToList(),
                });
            }
            return result.OrderByDescending(r => r.LastActivityAt).ToList();
        }

        /// <summary>I turni (senza trattini) che hanno scritto almeno un messaggio alla persona, nel progetto.</summary>
        private HashSet<string> RunsThatWrote(string projectPath)
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUserSettingsDB>();
            db.BeginTransaction();
            var runs = db.GetDal<AgentMessage>().GetList()
                .Where(m => m.ToAgent == ConversationHopGuard.UserRecipient && m.RunId != null)
                .Select(m => new { m.RunId, m.ProjectPath }).ToList();
            db.Commit();
            return runs.Where(m => AgentPathComparer.Equals(m.ProjectPath, projectPath))
                       .Select(m => m.RunId.Replace("-", "").ToLowerInvariant()).ToHashSet();
        }

        private RoundProgress Progress(string projectPath, WorkflowDescriptor wf, RoundState round, WorkflowStep step, StepView view,
            HashSet<string> wrote)
        {
            var owner = OwnerOf(projectPath, wf, round, step);
            var state = view.Status switch
            {
                // Il passo a cui si è tornati (D17) non aspetta altri passi: aspetta il suo responsabile.
                StepStatus.NotStarted when round.LastReturnFor(step.Id)?.To == step.Id => "tostart",
                // Aperto a più persone: non aspetta gli step prima, aspetta che una lo avvii.
                StepStatus.NotStarted when owner.Open && OpenAndReady(wf, round, WorkflowScheduler.Views(wf, round), step, owner) => "tostart",
                StepStatus.NotStarted => "waiting",
                StepStatus.Held => "tostart",
                StepStatus.Asked => "asked",
                StepStatus.Declined => "declined",
                StepStatus.Working or StepStatus.RoundApproved => "working",
                StepStatus.Delivered => "approval",
                StepStatus.Rejected => "rejected",
                StepStatus.Failed => "failed",
                StepStatus.Finished => step.Produces.Count > 0 && step.RequiresApproval ? "approved" : "done",
                // D17: dopo un ritorno, un passo già fatto che il suo responsabile deve decidere, o che aspetta i passi rifatti.
                StepStatus.Recheck => "recheck",
                StepStatus.RecheckWaiting => "recheckwaiting",
                _ => "working",
            };
            // Il giro è annullato: ciò che non è arrivato alla fine non aspetta più nessuno.
            if (round.Cancelled != null && state is not ("approved" or "done" or "declined" or "failed" or "rejected")) state = "cancelled";
            return new RoundProgress
            {
                Id = round.Header.Id + "/" + step.Id, Round = round.Header.Id, Step = step.Id, Label = step.Label,
                Agent = step.Agent, Person = step.Person, State = state,
                // In approvazione il passo aspetta chi approva (approval.by), non chi risponde dell'agente.
                Owner = state == "approval" && step.ApprovalBy != null ? ApproverOf(projectPath, wf, round, step).Email : owner.Email,
                CanTake = round.Cancelled == null && owner.CanTake.Any(e => Same(e, Me(projectPath))),
                CanRestart = round.Cancelled == null && WorkflowScheduler.CanRestart(view),
                Note = state is "declined" or "rejected" or "failed" ? view.Last?.Note : null,
                Silent = state is "approval" or "approved" or "done" && Silent(round, step, wrote),
            };
        }

        /// <summary>Il turno che ha consegnato o concluso il passo (l'ultimo) non ha scritto alla persona.</summary>
        private static bool Silent(RoundState round, WorkflowStep step, HashSet<string> wrote)
        {
            var finishing = round.EventsOf(step.Id).LastOrDefault(e => (e.Type == RoundEventType.Delivered || e.Type == RoundEventType.Done)
                                                                       && !string.IsNullOrEmpty(e.Run));
            return finishing != null && !wrote.Contains(finishing.Run.Replace("-", "").ToLowerInvariant());
        }

        /// <summary>Chi risponde del passo, dal registro e dal documento delle responsabilità (W22).</summary>
        private StepOwner OwnerOf(string projectPath, WorkflowDescriptor wf, RoundState round, WorkflowStep step)
        {
            var table = TableOf(projectPath, round.Header.Id, round.Header.BaseBranch != null && round.Cancelled == null && round.Ended == null ? round.Header.Branch : null);
            OrderClaims(projectPath, round);
            return StepOwners.Of(wf, round, step, agent => Team(projectPath, table, agent).Select(o => o.Email).ToList(),
                role => AgentOwnerRule.Members(table, role).Select(o => o.Email).ToList());
        }

        /// <summary>Chi approva le consegne del passo: il responsabile, o chi ha il ruolo di <c>approval.by</c> (F5).</summary>
        private StepOwner ApproverOf(string projectPath, WorkflowDescriptor wf, RoundState round, WorkflowStep step)
        {
            OrderClaims(projectPath, round);   // chi approva uno step preso dal primo disponibile segue la prima presa pubblicata
            var table = TableOf(projectPath, round.Header.Id, round.Header.BaseBranch != null && round.Cancelled == null && round.Ended == null ? round.Header.Branch : null);
            return StepOwners.Approver(wf, round, step, agent => Team(projectPath, table, agent).Select(o => o.Email).ToList(),
                role => AgentOwnerRule.Members(table, role).Select(o => o.Email).ToList());
        }

        /// <summary>
        /// Sul computer di chi risponde dell'agente, la consegna aperta qui la decide chi approva per ruolo, altrove: quando
        /// la sua decisione arriva nel registro, la richiesta di qui si chiude con quella (approvata: il merge l'ha fatto lui;
        /// rifiutata: da qui si fa ripartire). Va chiamato sotto il lock.
        /// </summary>
        private void MirrorDecisions(string projectPath, RoundState round, WorkflowStep step)
        {
            var decisions = round.EventsOf(step.Id).Where(e => (e.Type == RoundEventType.Approved || e.Type == RoundEventType.Rejected) && !string.IsNullOrEmpty(e.Run)).ToList();
            if (decisions.Count == 0) return;
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUserSettingsDB>();
            db.BeginTransaction();
            var dal = db.GetDal<AgentMergeRequest>();
            var pending = dal.GetList().ToList().Where(r => r.Status == AgentMergeRequest.StatusEnum.Pending && r.RunId != null
                                                          && AgentPathComparer.Equals(r.ProjectPath, projectPath)).ToList();
            foreach (var d in decisions)
            {
                var request = pending.FirstOrDefault(r => string.Equals(r.RunId.Replace("-", ""), d.Run.Replace("-", ""), StringComparison.OrdinalIgnoreCase));
                if (request == null) continue;
                var approved = d.Type == RoundEventType.Approved;
                request.Status = approved ? AgentMergeRequest.StatusEnum.Merged : AgentMergeRequest.StatusEnum.Rejected;
                request.DecidedAt = d.At;
                request.Note = approved
                    ? MdExplorer.Features.Services.UiText.Say($"Approvato da {d.By} (ruolo {step.ApprovalBy}), che l'ha unito dal suo computer: arriva con «Scarica gli aggiornamenti».",
                        $"Approved by {d.By} (role {step.ApprovalBy}), who merged it from their computer: it arrives with «Download updates».")
                    : d.Note;
                dal.Save(request);
                _logger.LogInformation("[Workflow] «{Step}»: decisione di {By} riportata sulla richiesta di qui ({Status})", step.Label, d.By, request.Status);
            }
            db.Commit();
        }

        /// <summary>Chi può fare un passo: chi risponde del suo agente, o chi ha il suo ruolo.</summary>
        private IReadOnlyList<AgentOwnerPerson> TeamOf(string projectPath, string roundId, WorkflowStep step)
        {
            var table = TableOf(projectPath, roundId);
            return step.IsAgent ? Team(projectPath, table, step.Agent) : AgentOwnerRule.Members(table, step.Role);
        }

        /// <summary>Chi risponde di un agente: una persona o un team.</summary>
        private IReadOnlyList<AgentOwnerPerson> Team(string projectPath, IReadOnlyList<OwnershipEntry> table, string agent)
            => AgentOwnerRule.Decide(table, agent, Me(projectPath)).Owners;

        /// <summary>Un incarico «da avviare» di un passo che non è più mio esce dalla posta, con il perché. Sotto il lock.</summary>
        private void Withdraw(string projectPath, string roundId, WorkflowStep step, string who, bool taken = false)
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUserSettingsDB>();
            db.BeginTransaction();
            var dal = db.GetDal<AgentMessage>();
            // Il «tocca a te» di una persona è già consegnato (processed) appena entra in posta: lo si ritira finché non è archiviato.
            var held = dal.GetList().ToList().Where(m => (m.State == AgentMessage.StateEnum.Pending
                                                          || m.TriggerSource == MdExplorer.Features.Agents.AgentTexts.PersonStepSource && m.ArchivedAt == null)
                                                         && m.WorkflowRound == roundId
                                                         && m.WorkflowStep == step.Id && AgentPathComparer.Equals(m.ProjectPath, projectPath)).ToList();
            foreach (var m in held)
            {
                if (m.ToAgent == ConversationHopGuard.UserRecipient)
                {
                    // Il «tocca a te» di un passo di una persona: non è un lavoro fallito, è passato a un altro.
                    m.ArchivedAt = m.ReadAt = DateTime.UtcNow;
                    dal.Save(m);
                    continue;
                }
                m.State = AgentMessage.StateEnum.Failed;
                m.Error = taken ? MdExplorer.Features.Services.UiText.Say($"Ritirato: «{step.Label}» in carico a {who}.", $"Withdrawn: «{step.Label}» claimed by {who}.")
                    : MdExplorer.Features.Services.UiText.Say($"«{step.Label}» ora è di {who}: lo riprende il suo MdExplorer.", $"«{step.Label}» now belongs to {who}: their MdExplorer picks it up.");
                m.ProcessedAt = DateTime.UtcNow;
                m.DeferredReason = null;
                m.NextAttemptAt = null;
                dal.Save(m);
            }
            db.Commit();
            if (held.Count > 0)
                _logger.LogInformation("[Workflow] giro {Round}: «{Step}» passato a {Who}, tolto dalla posta di questo computer", roundId, step.Label, who);
        }

        /// <summary>Questo computer ha già messo in posta il «tocca a te» del passo (anche se la persona l'ha archiviato).</summary>
        private bool HasPersonMessage(string projectPath, string roundId, string stepId)
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUserSettingsDB>();
            db.BeginTransaction();
            var found = db.GetDal<AgentMessage>().GetList().ToList().Any(m => m.TriggerSource == MdExplorer.Features.Agents.AgentTexts.PersonStepSource
                                                                           && m.WorkflowRound == roundId && m.WorkflowStep == stepId
                                                                           && AgentPathComparer.Equals(m.ProjectPath, projectPath));
            db.Commit();
            return found;
        }

        private void MarkRead(Guid messageId)
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUserSettingsDB>();
            db.BeginTransaction();
            var dal = db.GetDal<AgentMessage>();
            var m = dal.GetList().FirstOrDefault(x => x.Id == messageId);
            if (m != null && m.ReadAt == null) { m.ReadAt = DateTime.UtcNow; dal.Save(m); }
            db.Commit();
        }

        private bool HasPendingAssignment(string projectPath, string roundId, string stepId)
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUserSettingsDB>();
            db.BeginTransaction();
            var found = db.GetDal<AgentMessage>().GetList().ToList().Any(m => m.State == AgentMessage.StateEnum.Pending && m.WorkflowRound == roundId
                                                                           && m.WorkflowStep == stepId && AgentPathComparer.Equals(m.ProjectPath, projectPath));
            db.Commit();
            return found;
        }

        /// <summary>
        /// Una consegna in attesa di approvazione, nata sul computer di un altro: la richiesta si ricostruisce dal ramo pubblicato
        /// (W16: i rami degli agenti sono pubblicati a ogni consegna). Sotto il lock.
        /// </summary>
        private void AdoptDelivery(string projectPath, string roundId, WorkflowStep step, RoundEvent delivered)
        {
            if (delivered?.Branch == null) return;
            using var scope = _scopeFactory.CreateScope();
            var requests = scope.ServiceProvider.GetRequiredService<IAgentMergeRequestService>();
            var db = scope.ServiceProvider.GetRequiredService<IUserSettingsDB>();
            db.BeginTransaction();
            var known = db.GetDal<AgentMergeRequest>().GetList().ToList().Any(r => string.Equals(r.PublishedBranch, delivered.Branch, StringComparison.OrdinalIgnoreCase)
                                                                                 && AgentPathComparer.Equals(r.ProjectPath, projectPath));
            db.Commit();
            if (known) return;

            var fetch = Git(projectPath, "fetch", "--quiet", "origin", delivered.Branch);
            var head = Git(projectPath, "rev-parse", "--verify", "origin/" + delivered.Branch);
            if (fetch.Code != 0 || head.Code != 0)
            {
                var why = MdExplorer.Features.Services.UiText.Say($"la consegna di «{step.Label}» è sul ramo {delivered.Branch}, che su origin non si trova ({(fetch.Err + head.Err).Trim()})", $"the delivery of «{step.Label}»: its branch {delivered.Branch} is not on origin ({(fetch.Err + head.Err).Trim()})");
                if (_told.TryAdd($"{projectPath}|{roundId}|adopt|{delivered.Branch}", 0))
                {
                    _logger.LogError("[Workflow] giro {Round}: {Why}", roundId, why);
                    TellUser(projectPath, step.Agent, MdExplorer.Features.Agents.AgentTexts.Pick(_language.Current,
                        $"Il giro {roundId} non riesce a riprendere {why}.", $"Round {roundId} cannot resume {why}."));
                }
                return;
            }
            var diff = Git(projectPath, "diff", "--name-status", "HEAD...origin/" + delivered.Branch);
            requests.Open(projectPath, step.Agent, delivered.Branch, "origin/" + delivered.Branch, head.Out.Trim(),
                AgentMergeRequestService.ParseNameStatus(diff.Out), delivered.Run, baseBranch: RoundBranch(projectPath, roundId));
            _logger.LogInformation("[Workflow] giro {Round}: la consegna di «{Step}» ({Branch}) ora si approva da questo computer", roundId, step.Label, delivered.Branch);
        }

        // ---- lo schedulatore e le sue azioni ----

        /// <summary>Chiede allo schedulatore che cosa fare per i miei passi del giro, e lo fa.</summary>
        private void Evaluate(string projectPath, string roundId) => Evaluate(projectPath, roundId, fresh: false);

        /// <param name="fresh">
        /// Il ramo del giro è appena stato scaricato. Quando un agente sta per partire, prima si scarica il ramo (D16): la scheda
        /// corretta e autorizzata da un collega sul suo computer deve valere già per l'incarico che si compone adesso.
        /// </param>
        private void Evaluate(string projectPath, string roundId, bool fresh)
        {
            var refetch = false;
            try
            {
                var wf = WorkflowFor(projectPath, roundId);
                if (wf == null) return;
                Locked(projectPath, () =>
                {
                    var round = RoundLedger.Load(_store.Root(projectPath), roundId);
                    if (round.Cancelled != null) return 0;
                    ApplyReturns(projectPath, round);
                    var me = Me(projectPath);
                    var owners = wf.Steps.ToDictionary(s => s.Id, s => OwnerOf(projectPath, wf, round, s));
                    var actions = WorkflowScheduler.Decide(wf, round, (WorkflowStep s) => Same(owners[s.Id].Email, me));
                    // Un passo pronto a partire di cui non si sa chi risponde: non si indovina, si dice (una volta).
                    var views = WorkflowScheduler.Views(wf, round);
                    // Anche gli step che partono con l'avvio, in un giro nato dall'avvio del workflow (17/12/2026): prima un passo
                    // così, fermo, non lo diceva nessuno. Uno step aperto non è fermo: è nella posta di chi può prenderlo.
                    foreach (var s in wf.Steps.Where(s => owners[s.Id].Email == null && !owners[s.Id].Open
                                                          && (s.Trigger?.Kind != WorkflowTriggerKind.Launch || round.StartedFromWorkflow)
                                                          && views[s.Id].Status == StepStatus.NotStarted
                                                          && WorkflowScheduler.TriggerSatisfied(wf, round, views, s)))
                        if (_told.TryAdd($"{projectPath}|{roundId}|{s.Id}|owner|{owners[s.Id].Problem}", 0))
                        {
                            _logger.LogWarning("[Workflow] giro {Round}: {Problem}", roundId, owners[s.Id].Problem);
                            TellUserOnce(projectPath, s.Agent ?? MdExplorer.Features.Agents.AgentTexts.PersonStepSender, MdExplorer.Features.Agents.AgentTexts.Pick(_language.Current,
                                $"Il giro {roundId} è fermo: {owners[s.Id].Problem}", $"Round {roundId} is stopped: {owners[s.Id].Problem}"));
                        }
                    if (!fresh && round.Header.BaseBranch != null
                        && actions.Any(a => a.Kind is SchedulerActionKind.Start or SchedulerActionKind.Hold))
                    {
                        refetch = true;
                        return 0;
                    }
                    foreach (var action in actions)
                        Execute(projectPath, roundId, action, startedBy: null, resumed: false);
                    OfferOpenSteps(projectPath, roundId, wf, round, owners);
                    return 0;
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[Workflow] giro {Round}: la valutazione dello schedulatore è fallita", roundId);
                return;
            }
            if (!refetch) return;
            try { RoundFiles(projectPath, roundId, fetch: true); }
            catch (InvalidOperationException ex)
            {
                if (_told.TryAdd($"{projectPath}|{roundId}|fetch|{ex.Message}", 0))
                    _logger.LogWarning("[Workflow] giro {Round}: {Problem}. L'agente parte con il ramo com'era all'ultimo scaricamento.", roundId, ex.Message);
            }
            Evaluate(projectPath, roundId, fresh: true);
        }

        /// <summary>Fa un'azione: l'incarico in coda (subito o «da avviare») e il suo evento nel registro. Va chiamato sotto il lock.</summary>
        private void Execute(string projectPath, string roundId, SchedulerAction action, string startedBy, bool resumed)
        {
            var step = action.Step;
            if (action.Kind == SchedulerActionKind.Blocked)
            {
                if (_told.TryAdd($"{projectPath}|{roundId}|{step.Id}|{action.Round}|{action.Attempt}|{action.Reason}", 0))
                {
                    _logger.LogWarning("[Workflow] giro {Round}: {Reason}", roundId, action.Reason);
                    // Che cosa fare per i valori che mancano: rilanciare (se si danno al lancio) o premere un pulsante.
                    var how = action.Missing.Count > 0
                        ? MdExplorer.Features.Agents.Workflow.WorkflowVariableSources.HowToProvide(WorkflowFor(projectPath, roundId), action.Missing)
                        : null;
                    TellUserOnce(projectPath, step.Agent ?? MdExplorer.Features.Agents.AgentTexts.PersonStepSender, MdExplorer.Features.Agents.AgentTexts.Pick(_language.Current,
                        $"Il giro {roundId} è fermo: {action.Reason}" + (how != null ? $" Che cosa fare: {how}." : ""),
                        $"Round {roundId} is stopped: {action.Reason}" + (how != null ? $" What to do: {how}." : "")));
                }
                return;
            }
            if (action.Kind == SchedulerActionKind.Ask)
            {
                AskPerson(projectPath, roundId, action, resumed);
                return;
            }
            if (action.Kind == SchedulerActionKind.Recheck)
            {
                AskRecheck(projectPath, roundId, action);
                return;
            }

            // Il responsabile può aver scelto l'avvio automatico dei passi di questo agente (D7): allora parte da solo, a meno
            // che manchi un entry point obbligatorio, che solo lui può dare.
            var hold = action.Kind == SchedulerActionKind.Hold;
            if (hold && action.MissingEntries.Count == 0 && AutoStart(projectPath, step.Agent))
            {
                hold = false;
                _logger.LogInformation("[Workflow] giro {Round}: «{Step}» parte da solo, per scelta del responsabile di '{Agent}'", roundId, step.Label, step.Agent);
            }
            var result = _mailbox.Enqueue(new EnqueueRequest
            {
                ProjectPath = projectPath,
                FromAgent = ConversationHopGuard.UserRecipient,
                ToAgent = step.Agent,
                Body = MdExplorer.Features.Agents.AgentTexts.Assignment(_language.Current, action, roundId),
                TriggerSource = "workflow",
                AwaitOwner = hold,
                ReworkNote = action.ReworkNote,
                WorkflowRound = roundId,
                WorkflowStep = step.Id,
                WorkflowRoundNo = action.Round,
                WorkflowAttempt = action.Attempt,
            });
            if (!result.Accepted)
            {
                // Senza l'incarico in coda, il passo non partirebbe mai e nessuno saprebbe perché.
                _logger.LogError("[Workflow] giro {Round}: l'incarico per '{Agent}' (step '{Step}') non è entrato in coda: {Why}",
                    roundId, step.Agent, step.Id, result.RejectionReason);
                TellUser(projectPath, step.Agent, MdExplorer.Features.Agents.AgentTexts.Pick(_language.Current,
                    $"Il giro {roundId} non è riuscito a far partire «{step.Label}»: {result.RejectionReason}",
                    $"Round {roundId} could not start «{step.Label}»: {result.RejectionReason}"));
                return;
            }

            Write(projectPath, roundId, step, new RoundEvent
            {
                Type = hold ? RoundEventType.Held : RoundEventType.Started, At = DateTime.UtcNow,
                By = startedBy ?? Me(projectPath), Round = action.Round, Attempt = action.Attempt, Note = action.ReworkNote,
            }, $"giro {roundId}: «{step.Label}» {(hold ? "da avviare" : action.Attempt > 1 ? "rifatto" : "partito")}{(resumed ? $" (ripreso da {Me(projectPath)})" : "")}");
            _logger.LogInformation("[Workflow] giro {Round}: «{Step}» {What} per '{Agent}' (giro {N}, tentativo {A})",
                roundId, step.Label, hold ? "da avviare" : "partito", step.Agent, action.Round, action.Attempt);
            if (hold)
                // Chi ne risponde lo deve sapere adesso: badge e avviso, come per ogni «da avviare».
                _ = _hub.Clients.All.SendAsync("agentStartRequested", new
                {
                    messageId = result.MessageId.ToString(), fromAgent = ConversationHopGuard.UserRecipient, toAgent = step.Agent,
                    step = step.Label, projectPath,
                });
        }

        // ---- registro e git ----

        /// <summary>
        /// «Tocca a te» nella posta della persona: il compito, che cosa riceve, che cosa scrive, e gli esiti come pulsanti.
        /// La prima volta il registro scrive «asked» con il commit del progetto (da lì si contano i suoi documenti); ripreso su
        /// un altro computer, il messaggio torna in posta e il registro resta com'è. Va chiamato sotto il lock.
        /// </summary>
        private void AskPerson(string projectPath, string roundId, SchedulerAction action, bool resumed)
        {
            var step = action.Step;
            // Lo step programma ha un pulsante solo: «Avvia» (sprint «Lo step programma», F2).
            var replies = step.IsProgram
                ? new List<ResolvedReply> { new() { Id = MdExplorer.Features.Agents.AgentTexts.ProgramRunReply,
                    Label = MdExplorer.Features.Agents.AgentTexts.Pick(_language.Current, "Avvia", "Start"),
                    Message = MdExplorer.Features.Agents.AgentTexts.Pick(_language.Current, "Avvia", "Start"), Description = "",
                    Values = new Dictionary<string, string>(StringComparer.Ordinal) } }
                : step.Outcomes.Select(o => new ResolvedReply
            {
                Id = o.Id, Label = o.Label, Message = o.Label,
                Description = o.Values.Count == 0 ? "" : MdExplorer.Features.Agents.AgentTexts.Pick(_language.Current,
                    "Porta " + string.Join(", ", o.Values.Select(v => "{" + v + "}")) + ".", "Carries " + string.Join(", ", o.Values.Select(v => "{" + v + "}")) + "."),
                Values = o.Values.ToDictionary(v => v, _ => "", StringComparer.Ordinal),
            }).ToList();
            string head = null;
            if (!resumed && OwnRoundBranch(projectPath, roundId) != null)
            {
                // D20: la persona lavora nella copia del giro; i suoi documenti si contano dal ramo del giro com'è adesso.
                try { head = RoundTip(projectPath, roundId, fetch: true).Tip; }
                catch (InvalidOperationException ex)
                {
                    _logger.LogError(ex, "[Workflow] giro {Round}: «{Step}» non può toccare alla persona, il ramo del giro non si legge", roundId, step.Label);
                    return;
                }
            }
            else if (!resumed)
            {
                var h = Git(projectPath, "rev-parse", "HEAD");
                if (h.Code != 0)
                {
                    _logger.LogError("[Workflow] giro {Round}: «{Step}» non può toccare alla persona, il progetto non ha un commit: {Err}", roundId, step.Label, h.Err);
                    return;
                }
                head = h.Out.Trim();
            }
            var result = _mailbox.Enqueue(new EnqueueRequest
            {
                ProjectPath = projectPath,
                FromAgent = MdExplorer.Features.Agents.AgentTexts.PersonStepSender,
                ToAgent = ConversationHopGuard.UserRecipient,
                Body = step.IsProgram
                    ? MdExplorer.Features.Agents.AgentTexts.ProgramTurn(_language.Current, action, roundId)
                    : MdExplorer.Features.Agents.AgentTexts.PersonTurn(_language.Current, action, roundId),
                Replies = System.Text.Json.JsonSerializer.Serialize(replies),
                TriggerSource = MdExplorer.Features.Agents.AgentTexts.PersonStepSource,
                WorkflowRound = roundId,
                WorkflowStep = step.Id,
                WorkflowRoundNo = 1,
                WorkflowAttempt = action.Attempt,
            });
            if (!result.Accepted)
            {
                _logger.LogError("[Workflow] giro {Round}: «tocca a te» di «{Step}» non entrato in posta: {Why}", roundId, step.Label, result.RejectionReason);
                return;
            }
            if (!resumed)
                Write(projectPath, roundId, step, new RoundEvent
                {
                    Type = RoundEventType.Asked, At = DateTime.UtcNow, By = Me(projectPath), Commit = head, Attempt = action.Attempt,
                }, $"giro {roundId}: «{step.Label}» tocca a {Me(projectPath)}");
            _logger.LogInformation("[Workflow] giro {Round}: «{Step}» tocca a {Me}{Resumed}", roundId, step.Label, Me(projectPath), resumed ? " (ripreso)" : "");
        }

        /// <summary>Scrive un evento nel file del passo e lo committa (solo quei file). Va chiamato sotto il lock.</summary>
        private void Write(string projectPath, string roundId, WorkflowStep step, RoundEvent evt, string commitMessage)
        {
            RoundLedger.Append(_store.Root(projectPath), roundId, step.Id, step.Agent, evt);
            CommitAndPublish(projectPath, roundId, commitMessage);
        }

        /// <summary>
        /// Committa la cartella del giro sul ramo del registro e la pubblica (W16): è così che gli altri computer lo vengono a
        /// sapere. Il ramo è suo, non quello della persona. Se la pubblicazione non riesce si dice nel log: il commit resta.
        /// </summary>
        private void CommitAndPublish(string projectPath, string roundId, string message)
        {
            var problem = _store.Publish(projectPath, roundId, message);
            if (problem != null)
                _logger.LogWarning("[Workflow] giro {Round}: {Problem} (partirà con la prossima pubblicazione).", roundId, problem);
            else
                _bell.Ring(projectPath, roundId);   // gli altri computer guardano adesso, non al prossimo controllo
        }

        private static (int Code, string Out, string Err) Git(string cwd, params string[] args) => GitCli.Run(cwd, args);

        public string RoundBranch(string projectPath, string roundId)
        {
            if (string.IsNullOrWhiteSpace(roundId) || !_store.IsAvailable(projectPath)) return null;
            try { return RoundLedger.Load(_store.Root(projectPath), roundId)?.Header?.Branch; }
            catch (ArgumentException) { return null; }
        }

        /// <summary>
        /// Il ramo corrente del progetto, in cui entrerà il lavoro di un giro che si apre adesso (F0, 04/12/2026). Null, con il
        /// perché, se il progetto non è su un ramo (HEAD staccato): un giro lì non saprebbe dove portare il lavoro.
        /// </summary>
        private static string CurrentBranch(string projectPath, out string problem)
        {
            problem = null;
            // symbolic-ref: il ramo c'è anche in un repository senza commit; fallisce solo con HEAD staccato.
            var head = Git(projectPath, "symbolic-ref", "--short", "-q", "HEAD");
            var name = head.Out?.Trim();
            if (head.Code == 0 && !string.IsNullOrEmpty(name)) return name;
            problem = MdExplorer.Features.Services.UiText.Say(
                "Il progetto non è su un ramo (HEAD staccato): il giro non saprebbe in quale ramo portare il lavoro. Passa a un ramo e riprova.",
                "The project is not on a branch (detached HEAD): the round would not know which branch to bring the work into. Switch to a branch and try again.");
            return null;
        }

        // ---- legami ----

        private sealed class Link
        {
            public string RoundId;
            public string Step;
            public int Round = 1;
            public int Attempt = 1;
        }

        /// <summary>Il passo di un giro che un turno (RunId) ha lavorato: dal suo evento nel registro.</summary>
        private Link LinkOfRun(string projectPath, string runId)
        {
            if (string.IsNullOrWhiteSpace(runId) || Workflows(projectPath) is not { Count: > 0 } || !_store.IsAvailable(projectPath)) return null;
            var key = runId.Replace("-", "");
            foreach (var id in RoundLedger.RoundIds(_store.Root(projectPath)).Reverse())
            {
                RoundState round;
                try { round = RoundLedger.Load(_store.Root(projectPath), id); }
                catch (Exception ex) { _logger.LogError(ex, "[Workflow] giro {Round} illeggibile", id); continue; }
                foreach (var record in round.Steps.Values)
                {
                    var e = record.Events.LastOrDefault(x => x.Run != null && string.Equals(x.Run.Replace("-", ""), key, StringComparison.OrdinalIgnoreCase));
                    if (e != null) return new Link { RoundId = id, Step = record.Step, Round = e.Round, Attempt = e.Attempt };
                }
            }
            return null;
        }

        /// <summary>I giri in cui un turno ha lavorato un passo, dal più vecchio: il primo è quello che il turno ha aperto.</summary>
        private List<RoundState> RoundsOfRun(string projectPath, string runId, string stepId)
        {
            var key = (runId ?? "").Replace("-", "");
            var found = new List<RoundState>();
            foreach (var id in RoundLedger.RoundIds(_store.Root(projectPath)))
            {
                RoundState round;
                try { round = RoundLedger.Load(_store.Root(projectPath), id); }
                catch (Exception ex) { _logger.LogError(ex, "[Workflow] giro {Round} illeggibile", id); continue; }
                if (round.EventsOf(stepId).Any(e => e.Run != null && string.Equals(e.Run.Replace("-", ""), key, StringComparison.OrdinalIgnoreCase)))
                    found.Add(round);
            }
            return found.OrderBy(r => r.Header.StartedAt).ToList();
        }

        /// <summary>
        /// Il passo sotto il cui messaggio stanno i pulsanti: il «tocca a te» di una persona lo porta scritto; il messaggio di un
        /// agente lo ricava dal turno che l'ha scritto.
        /// </summary>
        private Link SourceOf(string projectPath, AgentMessage message)
            => message.TriggerSource == MdExplorer.Features.Agents.AgentTexts.PersonStepSource && message.WorkflowRound != null
                ? new Link { RoundId = message.WorkflowRound, Step = message.WorkflowStep }
                : LinkOfRun(projectPath, message.RunId);

        /// <summary>Il passo di un giro che un incarico dello schedulatore fa partire: scritto sul messaggio.</summary>
        private Link LinkOfMessage(Guid messageId)
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUserSettingsDB>();
            db.BeginTransaction();
            var m = db.GetDal<AgentMessage>().GetList().FirstOrDefault(x => x.Id == messageId);
            db.Commit();
            return m?.WorkflowRound == null ? null
                : new Link { RoundId = m.WorkflowRound, Step = m.WorkflowStep, Round = m.WorkflowRoundNo ?? 1, Attempt = m.WorkflowAttempt ?? 1 };
        }

        // ---- di contorno ----

        /// <summary>
        /// Il workflow di un giro (16/10/2026): quello con cui è nato, salvato nel registro con le schede a cui era unito
        /// (17/10/2026), così un workflow o una scheda cambiati a giro aperto non fermano né cambiano i passi rimasti. Un
        /// giro aperto prima che si salvasse usa quello attuale, come prima. Con il workflow spento (nessun documento) non
        /// lavora niente.
        /// </summary>
        private WorkflowDescriptor WorkflowFor(string projectPath, string roundId)
        {
            if (!Configured(projectPath)) return null;
            if (string.IsNullOrWhiteSpace(roundId) || !_store.IsAvailable(projectPath)) return OnlyWorkflow(projectPath);
            string json;
            try { json = RoundLedger.LoadWorkflowSnapshot(_store.Root(projectPath), roundId); }
            catch (ArgumentException) { return OnlyWorkflow(projectPath); }   // id non di un giro: chi chiama lo dirà
            if (json == null) return CurrentOf(projectPath, roundId)?.Descriptor;
            // D16 (06/12/2026): la struttura resta quella con cui il giro è nato; le schede degli agenti si leggono dal ramo del
            // giro com'è adesso, così una scheda corretta e autorizzata a metà giro vale già per i passi dopo.
            if (OwnRoundBranch(projectPath, roundId) != null) return BoundToRoundBranch(projectPath, roundId, json);
            var parsed = WorkflowFile.ReadSnapshot(json, RoundLedger.LoadCardsSnapshot(_store.Root(projectPath), roundId));
            if (parsed.IsValid) return parsed.Descriptor;
            var first = parsed.Issues.First(i => i.Severity == WorkflowSeverity.Error);
            if (_told.TryAdd($"{projectPath}|{roundId}|snapshot", 0))
                _logger.LogError("[Workflow] giro {Round}: il workflow con cui è nato non si legge ({Problem}): il giro è fermo, va chiuso.", roundId, first);
            return null;
        }

        /// <summary>
        /// Il workflow del giro (la struttura fotografata) unito alle schede del ramo del giro al suo ultimo commit noto. Una
        /// scheda che nel ramo non va più bene (manca, non ha il prompt, ha due lavori) ferma il giro e lo dice alla persona,
        /// una volta per commit: non si torna alla scheda di prima.
        /// </summary>
        private WorkflowDescriptor BoundToRoundBranch(string projectPath, string roundId, string json)
        {
            (string Branch, string Tip) at;
            try { at = RoundTip(projectPath, roundId, fetch: false); }
            catch (InvalidOperationException ex)
            {
                if (_told.TryAdd($"{projectPath}|{roundId}|branch|{ex.Message}", 0))
                {
                    _logger.LogError("[Workflow] giro {Round}: {Problem}", roundId, ex.Message);
                    TellUserOnce(projectPath, MdExplorer.Features.Agents.AgentTexts.PersonStepSender, MdExplorer.Features.Agents.AgentTexts.Pick(_language.Current,
                        $"Il giro {roundId} è fermo: {ex.Message}", $"Round {roundId} is stopped: {ex.Message}"));
                }
                return null;
            }
            // Anche la struttura conta: a giro aperto può cambiare (D8), con lo stesso commit del ramo.
            var key = $"{projectPath}|{roundId}|{at.Tip}|{json?.Length}|{json?.GetHashCode()}";
            if (_boundAt.TryGetValue(key, out var known)) return known;
            var files = ProjectFiles.AtCommit(projectPath, at.Tip, at.Branch);
            var parsed = WorkflowFile.ReadBound(files, json);
            if (!parsed.IsValid)
            {
                var first = parsed.Issues.First(i => i.Severity == WorkflowSeverity.Error);
                if (_told.TryAdd(key + "|invalid", 0))
                {
                    _logger.LogError("[Workflow] giro {Round}: nel ramo {Branch} il workflow non si unisce alle schede ({Problem}): il giro è fermo.", roundId, files.Where, first);
                    TellUserOnce(projectPath, MdExplorer.Features.Agents.AgentTexts.PersonStepSender, MdExplorer.Features.Agents.AgentTexts.Pick(_language.Current,
                        $"Il giro {roundId} è fermo: nel ramo «{files.Where}» {first.Message}" + (first.Fix != null ? $" Che cosa fare: {first.Fix}, poi autorizza la correzione nel ramo del giro." : ""),
                        $"Round {roundId} is stopped: in the branch «{files.Where}» {first.Message}" + (first.Fix != null ? $" What to do: {first.Fix}, then authorize the fix in the round branch." : "")));
                }
                return null;
            }
            _boundAt[key] = parsed.Descriptor;
            return parsed.Descriptor;
        }

        public ProjectFiles RoundFiles(string projectPath, string roundId, bool fetch)
        {
            var at = RoundTip(projectPath, roundId, fetch);
            return at.Branch == null ? null : ProjectFiles.AtCommit(projectPath, at.Tip, at.Branch);
        }

        /// <summary>Il ramo del giro e il suo ultimo commit (su origin se c'è, altrimenti locale); (null, null) per un giro senza ramo.</summary>
        private (string Branch, string Tip) RoundTip(string projectPath, string roundId, bool fetch)
        {
            string Say(string it, string en) => MdExplorer.Features.Services.UiText.Say(it, en);
            return TipOfRoundBranch(projectPath, OwnRoundBranch(projectPath, roundId), fetch);
        }

        /// <summary>
        /// Il ramo del giro, solo se il giro ne ha uno suo (nato con «Crea un ramo per il workflow»: ricorda il ramo di
        /// partenza). Un giro che lavora nel ramo corrente legge ancora
        /// dalla cartella: è lì che la persona lavora (D16 vale per il giro con il suo ramo).
        /// </summary>
        public string RoundBranchOf(string projectPath, string roundId)
            => string.IsNullOrWhiteSpace(projectPath) || string.IsNullOrWhiteSpace(roundId) ? null : OwnRoundBranch(projectPath, roundId);

        private string OwnRoundBranch(string projectPath, string roundId)
        {
            if (string.IsNullOrWhiteSpace(roundId) || !_store.IsAvailable(projectPath)) return null;
            RoundState round;
            try { round = RoundLedger.Load(_store.Root(projectPath), roundId); }
            catch (ArgumentException) { return null; }
            // Un giro annullato o il cui ramo è finito (fuso, o tenuto con un altro nome) non ha più un ramo da leggere.
            return round?.Header?.BaseBranch != null && round.Cancelled == null && round.Ended == null ? round.Header.Branch : null;
        }

        private static (string Branch, string Tip) TipOfRoundBranch(string projectPath, string branch, bool fetch)
        {
            string Say(string it, string en) => MdExplorer.Features.Services.UiText.Say(it, en);
            if (branch == null) return (null, null);
            var tracking = "refs/remotes/origin/" + branch;
            if (!fetch)
            {
                var known = Git(projectPath, "rev-parse", "--verify", "--quiet", tracking + "^{commit}");
                if (known.Code == 0) return (branch, known.Out.Trim());
            }
            if (Git(projectPath, "remote", "get-url", "origin").Code == 0)
            {
                var got = Git(projectPath, "fetch", "--quiet", "origin", "+refs/heads/" + branch + ":" + tracking);
                if (got.Code != 0)
                    throw new InvalidOperationException(Say($"il ramo del giro «{branch}» non si scarica da origin ({got.Err.Trim()}). Controlla la connessione e che il ramo esista ancora su origin.",
                                                            $"the round branch «{branch}» cannot be downloaded from origin ({got.Err.Trim()}). Check the connection and that the branch still exists on origin."));
            }
            var tip = TipOf(projectPath, branch) ?? throw new InvalidOperationException(Say(
                $"il ramo del giro «{branch}» non c'è, né su origin né in questo computer.", $"the round branch «{branch}» does not exist, neither on origin nor on this computer."));
            return (branch, tip);
        }

        /// <summary>Le responsabilità che valgono per un giro: quelle del suo ramo al suo ultimo commit noto (D16); per un giro senza ramo, quelle della cartella.</summary>
        private IReadOnlyList<OwnershipEntry> TableOf(string projectPath, string roundId) => TableOf(projectPath, roundId, OwnRoundBranch(projectPath, roundId));

        private IReadOnlyList<OwnershipEntry> TableOf(string projectPath, string roundId, string branch)
        {
            (string Branch, string Tip) at;
            try { at = TipOfRoundBranch(projectPath, branch, fetch: false); }
            catch (InvalidOperationException ex)
            {
                // Il giro è già fermo per questo (BoundToRoundBranch lo dice): nessuna tabella, nessun responsabile.
                _logger.LogWarning("[Workflow] giro {Round}: responsabilità non lette dal ramo ({Problem})", roundId, ex.Message);
                return null;
            }
            if (at.Branch == null) return _ownership.GetActiveOwnership(projectPath);
            var key = $"{projectPath}|{at.Tip}";
            if (_tableAt.TryGetValue(key, out var known)) return known;
            var table = _ownership.GetActiveOwnership(projectPath, ProjectFiles.AtCommit(projectPath, at.Tip, at.Branch));
            _tableAt[key] = table;
            return table;
        }

        /// <summary>Salva nel giro appena aperto il workflow com'è adesso e le schede a cui è unito: il giro andrà avanti con quelli.</summary>
        private void SnapshotWorkflow(string projectPath, string roundId, string jsonPath, WorkflowDescriptor wf)
            => SnapshotWorkflowText(projectPath, roundId, File.ReadAllText(Path.Combine(projectPath, jsonPath.Replace('/', Path.DirectorySeparatorChar))), wf);

        /// <summary>Come sopra, con il testo del workflow già letto: dal commit da cui il giro nasce (F4a).</summary>
        private void SnapshotWorkflowText(string projectPath, string roundId, string json, WorkflowDescriptor wf)
        {
            RoundLedger.SaveWorkflowSnapshot(_store.Root(projectPath), roundId, json);
            RoundLedger.SaveCardsSnapshot(_store.Root(projectPath), roundId, wf.Cards.ToJson());
        }

        private bool Configured(string projectPath) => _metadata.GetAgentCity(projectPath)?.WorkflowDocs is { Count: > 0 };

        /// <summary>
        /// I workflow del progetto com'è adesso (PW: un elenco). Vuoto = nessuno; null = uno non si legge o due non stanno
        /// insieme: lo schedulatore è fermo per tutti, perché senza tutte le regole non si sa chi avvia.
        /// </summary>
        private IReadOnlyList<ProjectWorkflow> Workflows(string projectPath)
        {
            var city = _metadata.GetAgentCity(projectPath);
            var set = WorkflowDocument.LoadAll(projectPath, city?.WorkflowDocs, city?.OwnershipDoc, out var problem);
            // Un workflow con errori resta fuori; gli altri vanno avanti (09/12/2026).
            if (problem != null && _told.TryAdd(projectPath + "|workflow|" + problem, 0))
                _logger.LogError("[Workflow] in {Project} alcuni workflow restano fuori finché non sono corretti: {Problem}", projectPath, problem);
            return set;
        }

        /// <summary>Il workflow, quando il progetto ne ha uno solo: dove non c'è un giro da cui sapere quale.</summary>
        private WorkflowDescriptor OnlyWorkflow(string projectPath)
            => Workflows(projectPath) is { Count: 1 } set ? set[0].Descriptor : null;

        /// <summary>
        /// Il workflow di un giro com'è adesso nel progetto: quello che la sua apertura nomina (<see cref="RoundHeader.Workflow"/>).
        /// Null se non è più nell'elenco (lo si dice nel log, una volta), o se i workflow non si leggono.
        /// </summary>
        private ProjectWorkflow CurrentOf(string projectPath, string roundId)
        {
            if (string.IsNullOrWhiteSpace(roundId) || !_store.IsAvailable(projectPath)) return null;
            string json;
            try { json = RoundLedger.Load(_store.Root(projectPath), roundId).Header?.Workflow; }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[Workflow] giro {Round} illeggibile", roundId);
                return null;
            }
            var set = Workflows(projectPath);
            if (set == null) return null;
            var found = set.FirstOrDefault(w => string.Equals(w.JsonPath, json, StringComparison.OrdinalIgnoreCase));
            if (found == null && _told.TryAdd($"{projectPath}|{roundId}|gone", 0))
                _logger.LogError("[Workflow] giro {Round}: il suo workflow '{Json}' non è più tra quelli del progetto: il giro è fermo.", roundId, json);
            return found;
        }

        public int CheckStalledSteps(string projectPath, DateTime now)
        {
            if (Workflows(projectPath) is not { Count: > 0 } || !_store.IsAvailable(projectPath)) return 0;
            var me = Me(projectPath);
            if (string.IsNullOrWhiteSpace(me)) return 0;
            var told = 0;
            foreach (var id in RoundLedger.RoundIds(_store.Root(projectPath)))
            {
                try
                {
                    var rwf = WorkflowFor(projectPath, id);
                    if (rwf == null) continue;
                    var round = RoundLedger.Load(_store.Root(projectPath), id);
                    var owners = rwf.Steps.ToDictionary(s => s.Id, s => OwnerOf(projectPath, rwf, round, s).Email);
                    foreach (var stalled in StalledSteps.Find(rwf, round, s => owners[s.Id], me, now))
                    {
                        var label = stalled.Step.Label;
                        var who = stalled.OwnerEmail;
                        var since = stalled.Since;
                        var key = $"round:{id}:{stalled.Step.Id}:{stalled.Round}:{stalled.Attempt}";
                        if (_overdue.NotifyOnce(projectPath, key, now, () => TellUser(projectPath, stalled.Step.Agent,
                                MdExplorer.Features.Agents.AgentTexts.Pick(_language.Current,
                                    $"[ATTENZIONE] Giro {id}: «{label}» tocca a {who} e non dà notizie dal {since:dd/MM/yyyy HH:mm} (UTC), da più di 24 ore. " +
                                    $"MdExplorer non sa perché: computer spento, incarico mai avviato o agente fermo. Verifica con {who}. " +
                                    "Quando hai chiarito, archivia questo messaggio.",
                                    $"[ATTENTION] Round {id}: «{label}» is up to {who} and has given no news since {since:yyyy-MM-dd HH:mm} (UTC), more than 24 hours. " +
                                    $"MdExplorer does not know why: computer off, assignment never started or agent stuck. Check with {who}. " +
                                    "When it is clear, archive this message."))))
                        {
                            told++;
                            _logger.LogWarning("[Workflow] giro {Round}: «{Step}» di {Who} fermo dal {Since:u}: avvisata la persona.", id, label, who, since);
                        }
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "[Workflow] giro {Round}: il controllo degli step fermi è fallito", id);
                }
            }
            return told;
        }

        private string Me(string projectPath)
        {
            try { return _identity.ResolveEmail(projectPath); }
            catch { return null; }
        }

        /// <summary>
        /// Un avviso «il giro è fermo» si dà una volta sola: se lo stesso testo dallo stesso mittente è già nella posta del
        /// progetto non si ripete. La memoria di ciò che si è detto (<c>_told</c>) si azzera a ogni avvio di MDE, e un giro
        /// fermo ridiceva la stessa cosa a ogni riavvio, anche da archiviato (01/12/2026).
        /// </summary>
        private void TellUserOnce(string projectPath, string agent, string body)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<IUserSettingsDB>();
                db.BeginTransaction();
                var told = db.GetDal<AgentMessage>().GetList().ToList().Any(m => m.FromAgent == agent && m.ToAgent == ConversationHopGuard.UserRecipient
                                                                              && m.Body == body && AgentPathComparer.Equals(m.ProjectPath, projectPath));
                db.Commit();
                if (told) return;
            }
            catch (Exception ex) { _logger.LogWarning(ex, "[Workflow] non so se l'avviso è già stato dato: lo do"); }
            TellUser(projectPath, agent, body);
        }

        private void TellUser(string projectPath, string agent, string body)
        {
            try
            {
                _mailbox.Enqueue(new EnqueueRequest
                {
                    ProjectPath = projectPath, FromAgent = agent, ToAgent = ConversationHopGuard.UserRecipient, Body = body,
                });
            }
            catch (Exception ex) { _logger.LogError(ex, "[Workflow] avviso alla persona non partito"); }
        }

        private List<string> DeliveredFiles(AgentMergeRequest request)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var svc = scope.ServiceProvider.GetService<IAgentMergeRequestService>();
                return svc?.FilesOf(request).Where(f => f.Change != "deleted").Select(f => f.Path).ToList() ?? new List<string>();
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "[Workflow] file consegnati non letti per {Branch}", request.PublishedBranch);
                return new List<string>();
            }
        }

        // Il lucchetto è quello del registro (F1, 04/12/2026): anche il registro dei rami scrive sullo stesso ramo.
        private T Locked<T>(string projectPath, Func<T> work) => _store.Exclusive(projectPath, work);

        private void Locked(string projectPath, Action work) => Locked(projectPath, () => { work(); return 0; });

        private static string Verb(string type) => type switch
        {
            RoundEventType.Delivered => "consegnato",
            RoundEventType.Approved => "approvato",
            RoundEventType.Rejected => "rifiutato",
            RoundEventType.Done => "concluso",
            RoundEventType.Failed => "fallito",
            _ => type,
        };

        private static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

        private static bool SameValues(Dictionary<string, string> a, Dictionary<string, string> b)
            => (a?.Count ?? 0) == (b?.Count ?? 0) && (a ?? new()).All(kv => b != null && b.TryGetValue(kv.Key, out var v) && v == kv.Value);
    }
}
