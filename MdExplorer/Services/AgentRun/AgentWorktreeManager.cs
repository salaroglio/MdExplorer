using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using MdExplorer.Features.Agents;
using MdExplorer.Features.Utilities;
using MdExplorer.Services.Git;
using MdExplorer.Utilities;
using Microsoft.Extensions.Logging;

namespace MdExplorer.Services.AgentRun
{
    /// <summary>Esito del prepare-before-run di un worktree (Fase 7c/7d).</summary>
    public sealed class WorktreePrepareResult
    {
        public bool Success { get; private set; }
        public string WorktreePath { get; private set; }
        /// <summary>Il merge del branch di handoff è in conflitto → il chiamante lo mappa su not-ready/merge-conflict-with-main.</summary>
        public bool MergeConflict { get; private set; }
        /// <summary>La sync al ref/commit di handoff è fallita (ref assente/fetch ko, Fase 7d.5) → not-ready/git-sync-failed.</summary>
        public bool SyncFailed { get; private set; }
        /// <summary>
        /// La scrivania della catena è occupata da chi ci sta ancora lavorando. Non è un
        /// fallimento: è un «non adesso», e il chiamante deve aspettare invece di ritentare.
        /// </summary>
        public bool Busy { get; private set; }
        public string Error { get; private set; }

        public static WorktreePrepareResult Ok(string path) => new() { Success = true, WorktreePath = path };
        public static WorktreePrepareResult Conflict(string path) => new() { Success = false, MergeConflict = true, WorktreePath = path, Error = "merge-conflict-with-main" };
        public static WorktreePrepareResult SyncFail(string path) => new() { Success = false, SyncFailed = true, WorktreePath = path, Error = "git-sync-failed" };
        public static WorktreePrepareResult Fail(string error) => new() { Success = false, Error = error };
        public static WorktreePrepareResult BusyDesk(string why) => new() { Success = false, Busy = true, Error = why };
    }

    /// <summary>Esito dell'auto-merge di un deliverable nel default (Fase 7g).</summary>
    public enum DeliverableMergeOutcome
    {
        /// <summary>Fuso nel ramo di destinazione e pushato su origin.</summary>
        Merged,
        /// <summary>Conflitto di merge → il chiamante lo mappa su not-ready (l'agente rilavora).</summary>
        Conflict,
        /// <summary>Fallito (fetch/checkout/push ko, es. non-fast-forward): ritentabile.</summary>
        Failed,
        /// <summary>
        /// Il ramo dell'agente non è più al commit approvato (l'agente ci ha scritto dopo): non si fonde niente, chi
        /// approva deve riguardare la versione nuova.
        /// </summary>
        Moved,
    }

    /// <summary>Esito del merge di un deliverable: com'è andata e, se fuso, il commit del ramo principale che lo contiene.</summary>
    public sealed record DeliverableMerge(DeliverableMergeOutcome Outcome, string MergeCommit = null);

    /// <summary>
    /// La cartella del progetto dopo «Autorizza» (D11 del ramo del workflow, 04/12/2026): portata avanti, lasciata com'era
    /// perché è su un altro ramo, o non portata avanti (con il perché di git).
    /// </summary>
    public sealed record FolderUpdate(bool Done, bool SameBranch, string Problem = null)
    {
        public static readonly FolderUpdate Updated = new(true, true);
        public static readonly FolderUpdate OtherBranch = new(false, false);
        public static FolderUpdate NotUpdated(string problem) => new(false, true, problem);
    }

    /// <summary>Esito del commit+push del branch d'attività di un agente (Fase 7d.2/7d.5).</summary>
    public sealed class HandoffPushResult
    {
        /// <summary>Nome del branch pushato (ref COMPLETO da usare come handoffRef, es. <c>agent/&lt;A&gt;/&lt;id&gt;</c>).</summary>
        /// <summary>
        /// Nome <b>pubblicato</b> su origin: parlante, ricavato dai file toccati. È quello da
        /// spedire al collega come ref di handoff — il locale su origin non esiste.
        /// </summary>
        public string Branch { get; init; }

        /// <summary>Il ramo di destinazione del lavoro: dove entra quando lo si autorizza (F0 del ramo del workflow, 04/12/2026).</summary>
        public string Base { get; init; }

        /// <summary>
        /// Nome <b>locale</b> del branch d'attività. Serve alle operazioni git in casa (merge,
        /// cancellazione): il nome pubblicato non ha un ref locale, e usarlo per un <c>merge</c>
        /// lo farebbe fallire — che è esattamente ciò che è successo la prima volta.
        /// </summary>
        public string LocalBranch { get; init; }
        /// <summary>Sha del commit di testa pushato (baseCommit a cui il ricevente deve sincronizzarsi).</summary>
        public string HeadSha { get; init; }
    }

    /// <summary>
    /// Come è andata la consegna del lavoro di un agente: tre esiti che il vecchio <c>null</c>
    /// confondeva. «Niente da consegnare» è normale (l'agente ha solo letto o risposto); un
    /// <see cref="Error"/> è un lavoro che c'è e non è stato pubblicato, e l'umano deve saperlo.
    /// </summary>
    public sealed class DeliveryAttempt
    {
        /// <summary>Il branch pubblicato; non nullo solo se la consegna è riuscita.</summary>
        public HandoffPushResult Pushed { get; init; }

        /// <summary>L'agente non ha prodotto commit rispetto al default: non c'è nulla da pubblicare né da rivedere.</summary>
        public bool NothingToDeliver { get; init; }

        /// <summary>Perché il lavoro non è stato pubblicato; null se non c'è stato un fallimento.</summary>
        public string Error { get; init; }

        /// <summary>Dove sta il lavoro non pubblicato (il suo posto di lavoro), da dire all'umano.</summary>
        public string WorktreePath { get; init; }
    }

    /// <summary>
    /// Isolamento d'esecuzione per-agente (Fase 7c, §7bis): ogni agente ha un <b>worktree git
    /// persistente</b> FUORI dal progetto sorvegliato, in <c>{AppData}/MdExplorer/worktrees/
    /// {project-hash}/{agente}</c>. A ogni risveglio il worktree è "preparato" (fetch + reset +
    /// branch fresco per-attività da <c>origin/&lt;base&gt;</c> + merge dell'eventuale handoff),
    /// così il lavoro dell'agente non tocca la working tree dell'umano.
    /// <para>
    /// <b>LibGit2Sharp non sa fare <c>git worktree</c></b> → tutte le operazioni shellano il
    /// binario <c>git</c> (stesso pattern di <c>ModernGitService.RunNativeGitAsync</c>, con
    /// <c>GIT_TERMINAL_PROMPT=0</c>). Opt-in: gira solo se <c>agentCity.useAgentWorktrees</c>.
    /// </para>
    /// </summary>
    /// <summary>L'esito della fusione di un ramo in un altro, su origin (F5 del ramo del workflow).</summary>
    public sealed record BranchMerge(DeliverableMergeOutcome Outcome, string Commit = null, IReadOnlyList<string> Conflicts = null, string Error = null);

    public interface IAgentWorktreeManager
    {
        /// <summary>
        /// Fonde <c>origin/&lt;source&gt;</c> in <c>origin/&lt;into&gt;</c> in un posto temporaneo, senza toccare la cartella del
        /// progetto: commit di fusione (sempre, anche quando basterebbe andare avanti) firmato dalla persona, poi pubblicato.
        /// In conflitto non risolve niente: dice i file e lascia i due rami come sono.
        /// </summary>
        Task<BranchMerge> MergeBranchOnOriginAsync(string projectPath, string source, string into, string message, CancellationToken ct = default);

        /// <summary>Crea (se assente) il worktree dell'agente e ne ritorna il path. Idempotente.</summary>
        Task<string> EnsureWorktreeAsync(string projectPath, string agentName, CancellationToken ct = default);

        /// <summary>
        /// Prepara il worktree per un run: fetch, reset --hard + clean -fd (MAI -x), branch
        /// <c>agent/&lt;destinazione&gt;/&lt;agente&gt;</c> (con -2… se occupato) da <c>origin/&lt;baseBranch&gt;</c>, e —
        /// se <paramref name="handoffRef"/> è dato (ref COMPLETO) — merge di <c>origin/&lt;handoffRef&gt;</c>.
        /// Conflitto di merge → <see cref="WorktreePrepareResult.MergeConflict"/> (non auto-risolve).
        /// </summary>
        /// <summary>
        /// Prenota la copia di <paramref name="agentName"/> mentre una persona la tiene (sessione d'intervento aperta):
        /// l'agente ci rilavora <b>com'è</b>, senza fetch, senza reset, senza pulizia. È il rilancio chiesto da chi è
        /// dentro la copia (02/12/2026); senza la sessione aperta non si passa di qui.
        /// </summary>
        Task<WorktreePrepareResult> ContinueInHeldCopyAsync(string projectPath, string agentName, CancellationToken ct = default);

        /// <summary>
        /// Il ramo su cui ha lavorato quell'attività (il turno di un lancio), o null: un ramo rimasto senza lavoro lo riusa il
        /// lancio dopo dello stesso agente, e da allora è suo.
        /// </summary>
        Task<string> BranchOfActivityAsync(string projectPath, string activityId, CancellationToken ct = default);

        /// <summary>true se nella copia ci sono commit dell'agente non ancora nel ramo di destinazione (quelli della persona non contano).</summary>
        Task<bool> HasAgentCommitsAsync(string projectPath, string agentName, string worktreePath, CancellationToken ct = default);

        /// <summary>
        /// Porta alla versione di adesso del ramo di destinazione una copia in cui non c'è ancora lavoro. Se c'è lavoro non
        /// tocca niente. Null = a posto, altrimenti perché la copia è rimasta com'era.
        /// </summary>
        Task<string> CatchUpEmptyCopyAsync(string projectPath, string worktreePath, CancellationToken ct = default);

        /// <summary>
        /// Continua una catena locale: il destinatario eredita la scrivania e il ramo del
        /// mittente, e li usa <b>com'è</b>.
        /// <para>
        /// Qui NON si fa né fetch né <c>reset --hard</c> né <c>clean -fd</c>: quelle servono a
        /// ripulire un posto che arriva da un lavoro estraneo, mentre qui quello che c'è sopra è
        /// esattamente il motivo per cui il secondo agente è stato chiamato. Ripulire
        /// cancellerebbe la consegna.
        /// </para>
        /// <para>
        /// Fallisce — invece di ripiegare su un posto nuovo — se il ramo atteso non è più lì: chi
        /// continua una catena deve trovare lo stato che gli è stato passato, non un altro.
        /// </para>
        /// </summary>
        Task<WorktreePrepareResult> ContinueChainAsync(
            string projectPath, string expectedBranch, CancellationToken ct = default);

        /// <summary>
        /// La firma git di un turno: autore l'agente, committer la persona responsabile su questo computer (il nome e
        /// l'email git del progetto, o l'identità impersonata nei test). Persona sconosciuta = solo l'agente.
        /// </summary>
        Task<IReadOnlyDictionary<string, string>> AgentGitIdentityAsync(string projectPath, string agentName, CancellationToken ct = default);

        Task<WorktreePrepareResult> PrepareForRunAsync(
            string projectPath, string agentName, string activityId,
            string baseBranch = null, string handoffRef = null, CancellationToken ct = default);

        /// <summary>Rimuove il worktree dell'agente (git worktree remove + prune; best-effort se il progetto è sparito).</summary>
        Task RemoveWorktreeAsync(string projectPath, string agentName, CancellationToken ct = default);

        /// <summary>
        /// Fase 7d.2/7d.5 — nel worktree dell'agente: <c>commit -a</c> (identità dell'agente, salta
        /// se pulito) poi push del branch d'attività su origin (refspec, non upstream-only).
        /// Ritorna branch (ref completo) + sha di testa, o <c>null</c> se non c'è worktree o il push
        /// fallisce. È il "commit → push" che precede la richiesta federata (§6).
        /// </summary>
        Task<HandoffPushResult> CommitAndPushBranchAsync(string projectPath, string agentName, string commitMessage, CancellationToken ct = default);

        /// <summary>
        /// Come <see cref="CommitAndPushBranchAsync"/>, ma dice PERCHÉ non c'è un branch pubblicato:
        /// niente da consegnare, oppure un errore da riferire all'umano. Null solo se l'agente non
        /// ha un posto di lavoro.
        /// </summary>
        Task<DeliveryAttempt> TryCommitAndPushBranchAsync(string projectPath, string agentName, string commitMessage, CancellationToken ct = default);

        /// <summary>Fase 7d.1 — merge esplicito <paramref name="sourceRef"/> in <paramref name="intoBranch"/> (native). Metodo base.</summary>
        /// <summary>File toccati dal lavoro dell'agente, per la revisione umana.</summary>
        Task<IReadOnlyList<ChangedFile>> ChangedFilesAsync(string projectPath, string agentName, CancellationToken ct = default);

        Task<bool> MergeBranchAsync(string projectPath, string sourceRef, string intoBranch, CancellationToken ct = default);

        /// <summary>
        /// Fase 7g — fonde il branch d'attività nel default e lo pusha su origin, SENZA disturbare
        /// la working tree dell'umano: opera nel worktree dell'agente in <b>detached HEAD</b> su
        /// <c>origin/&lt;default&gt;</c> (git vieta lo stesso branch in due worktree), poi
        /// <c>push origin HEAD:&lt;default&gt;</c>. Conflitto → <see cref="DeliverableMergeOutcome.Conflict"/>.
        /// <para>
        /// Fonde <b>esattamente</b> <paramref name="commit"/>, la versione che la persona ha visto e approvato: se il ramo
        /// d'attività non è più lì → <see cref="DeliverableMergeOutcome.Moved"/>, e non si fonde niente.
        /// </para>
        /// </summary>
        Task<DeliverableMerge> MergeDeliverableAsync(string projectPath, string agentName, string activityBranch, string commit, string intoBranch, CancellationToken ct = default);

        /// <summary>
        /// Il ramo di destinazione di un ramo d'attività (F0 del ramo del workflow, 04/12/2026): dove entra il lavoro quando lo si
        /// autorizza. Lo scrive <see cref="PrepareForRunAsync"/> nella configurazione git del ramo (<c>branch.&lt;ramo&gt;.mdeBase</c>).
        /// Null se il ramo non l'ha (nato prima del 04/12/2026: allora partiva dal ramo predefinito).
        /// </summary>
        Task<string> TargetBranchOfAsync(string projectPath, string localBranch, CancellationToken ct = default);

        /// <summary>
        /// Com'è adesso su origin il ramo pubblicato di una consegna: il commit di <c>origin/&lt;ramo&gt;</c> e i file cambiati
        /// rispetto a <c>origin/&lt;destinazione&gt;</c>. Legge i riferimenti che il repository ha già (nessuna rete): un push
        /// fatto da qui li aggiorna subito, quello di un collega al prossimo fetch. Head null se il ramo non è su origin.
        /// </summary>
        Task<(string Head, IReadOnlyList<ChangedFile> Files)> PublishedStateAsync(string projectPath, string publishedBranch, string intoBranch, CancellationToken ct = default);

        /// <summary>
        /// Dopo «Autorizza» (D11): se la cartella del progetto è su <paramref name="branch"/>, la porta avanti fino a
        /// <c>origin/&lt;branch&gt;</c>, solo se si può senza fondere (fast-forward) e senza toccare le modifiche in corso.
        /// L'esito: portata avanti, su un altro ramo (non si tocca), o non portata avanti con il perché di git.
        /// </summary>
        Task<FolderUpdate> FastForwardProjectAsync(string projectPath, string branch, CancellationToken ct = default);

        /// <summary>Fase 7d.1 — cancella un branch (locale e, se <paramref name="remoteToo"/>, sul remote).</summary>
        Task DeleteBranchAsync(string projectPath, string branch, bool remoteToo, CancellationToken ct = default);

        /// <summary>Fase 7d.1/7d.4 — branch <c>agent/*</c> già fusi in <paramref name="intoBranch"/> (native <c>git branch --merged</c>).</summary>
        Task<IReadOnlyList<string>> ListMergedAgentBranchesAsync(string projectPath, string intoBranch, CancellationToken ct = default);

        /// <summary>
        /// Fase 7e.1 — path relativi dei submodule "toccati" (sporchi) nel worktree, per il gate del
        /// codice (§6bis). Legge i submodule dal <c>.gitmodules</c> e li incrocia con
        /// <c>git status --porcelain</c>. Vuoto se il worktree non ha submodule o sono puliti.
        /// </summary>
        Task<IReadOnlyList<string>> GetDirtySubmodulesAsync(string worktreePath, CancellationToken ct = default);

        /// <summary>
        /// Dove stanno i posti di lavoro degli agenti: <c>{progetto}/.worktrees</c>.
        /// <para>
        /// Dentro il progetto, non in AppData, perché un worktree è utile solo finché il progetto
        /// esiste: spostare o cancellare la documentazione portava via i worktree lasciando in
        /// AppData cartelle che nessuno collegava più a niente. La cartella è esclusa da indice,
        /// albero e git (<see cref="MdExplorer.Service.Services.FoldersIgnoreService.AgentWorktreesFolder"/>).
        /// </para>
        /// </summary>
        string WorktreeRootForProject(string projectPath);

        /// <summary>
        /// Il posto attualmente occupato da <paramref name="agentName"/>, oppure <c>null</c> se
        /// l'agente non ne ha uno.
        /// <para>
        /// Non è più una funzione del nome: con il pool un agente non ha una cartella sua, occupa
        /// uno dei posti disponibili, e quale sia lo dice <b>git</b> — il branch in checkout nel
        /// posto. Chiedere a git invece che tenere un registro a parte significa che spegnere
        /// l'applicazione, rimuovere un worktree a mano o cambiare macchina non lasciano mai
        /// un'assegnazione che dice una cosa mentre il disco ne dice un'altra.
        /// </para>
        /// </summary>
        Task<string> FindAgentWorktreeAsync(string projectPath, string agentName, CancellationToken ct = default);

        /// <summary>Ramo in checkout in un posto di lavoro; <c>null</c> se detached o indeterminato.</summary>
        Task<string> CurrentBranchAsync(string worktreePath, CancellationToken ct = default);

        /// <summary>Il percorso è escluso da <c>.gitignore</c>: esiste nella cartella, ma nella copia di un agente non arriva.</summary>
        Task<bool> IsIgnoredAsync(string folder, string relativePath, CancellationToken ct = default);

        /// <summary>
        /// <c>origin</c> risponde? E <paramref name="branch"/> (null = non interessa) è pubblicato? È ciò che serve alla copia di un
        /// agente per nascere, chiesto prima invece di scoprirlo a lancio fatto.
        /// </summary>
        Task<(bool Reachable, bool Published, string Detail)> OriginStateAsync(string folder, string branch, CancellationToken ct = default);

        /// <summary>
        /// Il testo di un file com'è in un commit (<c>git show &lt;sha&gt;:&lt;path&gt;</c>): ciò che un agente ha
        /// consegnato, letto dalla consegna stessa e non dal posto di lavoro — che nel frattempo può essere
        /// passato a un altro agente. <c>null</c> se il commit non ha quel file.
        /// </summary>
        Task<string> ReadFileAtAsync(string projectPath, string commit, string relativePath, CancellationToken ct = default);

        /// <summary>
        /// Il ramo principale di origin (<c>origin/main</c>), lo stesso in cui un'approvazione fonde la consegna: chi
        /// chiede dove sta un documento approvato e chi lo fonde devono guardare lo stesso posto.
        /// </summary>
        Task<string> OriginDefaultAsync(string projectPath, CancellationToken ct = default);

        /// <summary>
        /// Il posto di lavoro dell'agente ha qualcosa da passare? Vero se ci sono file senza commit (anche nuovi) o
        /// commit non ancora in <c>origin/&lt;default&gt;</c>. Falso per un posto appena preparato, e anche quando
        /// l'agente non ha un posto. Serve a decidere se una catena ha senso: chi non ha scritto niente non ha niente
        /// da far ereditare al destinatario.
        /// </summary>
        Task<bool> HasWorkToHandOverAsync(string projectPath, string agentName, CancellationToken ct = default);

        /// <summary>I posti esistenti e chi li occupa, per la vista di revisione e per il reaper.</summary>
        Task<IReadOnlyList<WorktreeSlot>> ListSlotsAsync(string projectPath, CancellationToken ct = default);

        /// <summary>
        /// Rimette il lavoro di un agente su un posto perché una persona possa metterci mano.
        /// <para>
        /// Serve perché con il pool il posto dov'è nato quel lavoro può essere già stato preso da
        /// un altro agente. Il lavoro però non è andato perso — è un branch — quindi lo si
        /// rimaterializza: si prende un posto e ci si fa il check-out. Da qui in poi la sessione
        /// d'intervento lo protegge da chi vorrebbe subentrare.
        /// </para>
        /// </summary>
        Task<string> MaterializeForReviewAsync(string projectPath, string agentName, string localBranch, CancellationToken ct = default);

        /// <summary>
        /// I file con modifiche senza commit in una copia di lavoro (righe di <c>git status --porcelain</c>).
        /// Vuoto = tutto committato: la copia si può lasciare senza perdere niente.
        /// </summary>
        Task<IReadOnlyList<string>> UncommittedAsync(string worktreePath, CancellationToken ct = default);

        /// <summary>
        /// Il commit di tutto ciò che c'è in una copia, <b>a nome dell'agente</b>: il lavoro che ha appena rifatto lì su
        /// richiesta di chi la tiene. Null se è andato bene o se non c'era niente; altrimenti il perché.
        /// </summary>
        Task<string> CommitAllAsAgentAsync(string projectPath, string agentName, string repositoryPath, string message, CancellationToken ct = default);

        /// <summary>
        /// Committa tutto ciò che è cambiato in un repository (la copia di lavoro, o un suo submodule) con il
        /// messaggio dato e l'identità git di chi lavora. Restituisce <c>null</c> se è andata, altrimenti il motivo.
        /// </summary>
        Task<string> CommitAllAsync(string repositoryPath, string message, CancellationToken ct = default);

        /// <summary>
        /// Quanti commit della copia non sono ancora sul ramo <b>pubblicato</b> dell'agente (quello che i colleghi
        /// vedono e che l'approvazione fonde). Il ramo locale segue il ramo di base, quindi «avanti rispetto al
        /// suo upstream» conterebbe sempre anche il lavoro già consegnato. Senza ramo pubblicato si conta dal ramo di base.
        /// </summary>
        /// <summary>
        /// Il ramo di destinazione di <paramref name="localBranch"/> (scritto alla sua nascita) se su origin non c'è più — per
        /// esempio il ramo di un giro annullato (18/12/2026) — altrimenti null.
        /// </summary>
        Task<string> TargetMissingOnOriginAsync(string worktreePath, string localBranch, CancellationToken ct = default);

        Task<int> UnpublishedCommitsAsync(string worktreePath, string publishedBranch, CancellationToken ct = default);

        /// <summary>
        /// Pubblica la testa della copia sul ramo pubblicato dell'agente, solo in avanti. Restituisce il commit
        /// pubblicato, oppure il motivo per cui non è andata.
        /// </summary>
        Task<(string HeadSha, string Error)> PublishToAsync(string worktreePath, string publishedBranch, CancellationToken ct = default);

        /// <summary>
        /// Il turno è finito: il posto torna disponibile. Va chiamato comunque sia andata —
        /// altrimenti un run fallito prima del commit terrebbe la scrivania occupata.
        /// </summary>
        void ReleaseSlot(string worktreePath);

        /// <summary>Rimuove un posto del pool (usato dal reaper per i posti oltre il limite).</summary>
        Task RemoveSlotAsync(string projectPath, int slotIndex, CancellationToken ct = default);

        /// <summary>
        /// <c>git worktree prune</c>: toglie da <c>.git/worktrees</c> i riferimenti a cartelle
        /// sparite. Senza, git rifiuta di ricreare un posto con lo stesso nome.
        /// </summary>
        Task PruneWorktreesAsync(string projectPath, CancellationToken ct = default);
    }

    /// <summary>Un posto di lavoro del pool e il suo occupante attuale.</summary>
    public sealed class WorktreeSlot
    {
        /// <summary>Numero del posto (1..N), come compare nel path: <c>.worktrees/slot-1</c>.</summary>
        public int Index { get; init; }
        public string Path { get; init; }
        /// <summary>Agente che ci sta lavorando, dedotto dal branch in checkout. <c>null</c> = libero.</summary>
        public string Agent { get; init; }
        /// <summary>Branch in checkout, o <c>null</c> se detached/indeterminato.</summary>
        public string Branch { get; init; }
        /// <summary>
        /// L'attività per cui lavora (RequestId o Id del messaggio che l'ha fatto partire): la configurazione del ramo
        /// (<c>branch.&lt;ramo&gt;.mdeActivity</c>, 17/12/2026); per i rami di prima, l'ultima parte di <c>agent/&lt;agente&gt;/&lt;attività&gt;</c>.
        /// </summary>
        public string Activity { get; init; }
        /// <summary>Data dell'ultimo commit visibile dal posto: dice quale posto è fermo da più tempo.</summary>
        public DateTimeOffset LastActivityUtc { get; init; }
        /// <summary>C'è una sessione d'intervento umana aperta: il posto non si tocca.</summary>
        public bool Held { get; init; }
        /// <summary>Qualcuno ci sta lavorando adesso (un turno in corso ha prenotato il posto).</summary>
        public bool Running { get; init; }
    }

    /// <summary>
    /// Non c'è una scrivania disponibile <b>adesso</b>: non è un errore, è un «aspetta». Chi consegna i
    /// messaggi rimette il lavoro in coda invece di consumare un tentativo.
    /// </summary>
    public sealed class DesksBusyException : InvalidOperationException
    {
        public DesksBusyException(string message) : base(message) { }
    }

    public sealed class AgentWorktreeManager : IAgentWorktreeManager, IDisposable
    {
        // git non trovato / timeout: codici sentinella (fuori dal range 0..255 dei veri exit).
        private const int GitNotFoundExit = -9999;
        private const int GitTimeoutExit = -9998;
        // La cartella di lavoro non esiste: non è colpa di git, ed è bene non dire che lo è.
        private const int GitBadWorkingDirExit = -9997;
        private const int DefaultTimeoutMs = 300000;

        private readonly ILogger<AgentWorktreeManager> _logger;
        // Un lock per repo (project-hash): git worktree add/remove toccano lo stesso .git/worktrees;
        // e un agente esegue una cosa alla volta (actor model). Serializza per repo, non globale.
        private readonly ConcurrentDictionary<string, SemaphoreSlim> _repoGates = new();

        // Posti prenotati da un run in corso: path del posto → quando è cominciato.
        // Senza questo, l'eviction sceglierebbe per data dell'ultimo commit e un agente appena
        // partito — che di commit non ne ha ancora fatti — sarebbe il candidato ideale a farsi
        // togliere la scrivania mentre ci sta scrivendo. La prenotazione scade da sola: se un
        // processo muore a metà run, il posto non resta bloccato per sempre.
        private readonly ConcurrentDictionary<string, (string Agent, DateTimeOffset Since)> _leases =
            new(StringComparer.OrdinalIgnoreCase);
        private static readonly TimeSpan LeaseMaxAge = TimeSpan.FromHours(6);

        /// <summary>
        /// Il posto è prenotato da <b>qualcun altro</b>. La prenotazione porta il nome di chi l'ha
        /// presa perché altrimenti impedirebbe anche a lui di tornarci: un agente che prepara due
        /// volte di fila si troverebbe la propria prenotazione a sbarrargli la strada.
        /// </summary>
        private bool IsLeasedByOthers(string slotPath, string agentName)
            => _leases.TryGetValue(slotPath, out var lease)
               && DateTimeOffset.UtcNow - lease.Since < LeaseMaxAge
               && !string.Equals(lease.Agent, agentName, StringComparison.OrdinalIgnoreCase);

        private bool IsLeased(string slotPath)
            => _leases.TryGetValue(slotPath, out var lease)
               && DateTimeOffset.UtcNow - lease.Since < LeaseMaxAge;
        private bool _disposed;

        private readonly IAgentWorktreeHoldService _hold;
        private readonly MdExplorer.Services.Federation.IEffectiveOwnerIdentity _ownerIdentity;
        private readonly IAgentWorktreePreference _preference;
        private readonly MdExplorer.Services.DatabaseManager.IDatabaseManager _windows;

        public AgentWorktreeManager(
            ILogger<AgentWorktreeManager> logger,
            IAgentWorktreeHoldService hold,
            MdExplorer.Services.Federation.IEffectiveOwnerIdentity ownerIdentity,
            IAgentWorktreePreference preference,
            MdExplorer.Services.DatabaseManager.IDatabaseManager windows = null)
        {
            _logger = logger;
            _hold = hold;
            _ownerIdentity = ownerIdentity;
            _preference = preference;
            _windows = windows;
        }

        /// <summary>
        /// Una finestra di MDE sta lavorando in questa cartella («Ci metto mano»). Chi deve cambiarne il ramo (la fusione
        /// dell'approvazione fa <c>checkout --detach</c>) non la tocca: la finestra resterebbe senza ramo, con i file che
        /// cambiano sotto gli occhi (diagnostica 87W9-EZ, 18/12/2026: «no branch» nella toolbar).
        /// </summary>
        private bool AWindowWorksIn(string path)
        {
            if (_windows == null || string.IsNullOrEmpty(path)) return false;
            return _windows.GetRegisteredConnectionIds()
                .Select(_windows.GetProjectPath)
                .Any(p => p != null && AgentPathComparer.Equals(p, path));
        }

        public async Task<IReadOnlyDictionary<string, string>> AgentGitIdentityAsync(string projectPath, string agentName, CancellationToken ct = default)
        {
            var (name, email) = await ResponsiblePersonAsync(projectPath, ct);
            return AgentGitIdentity.EnvFor(agentName, name, email);
        }

        /// <summary>La persona che risponde degli agenti di questo computer: chi ne autorizza la partenza e ne approva il lavoro.</summary>
        private async Task<(string Name, string Email)> ResponsiblePersonAsync(string projectPath, CancellationToken ct)
        {
            try
            {
                var owner = _ownerIdentity?.Resolve(projectPath);
                if (string.IsNullOrWhiteSpace(owner?.Email)) return (null, null);
                if (owner.Impersonated) return (owner.Email, owner.Email);
                var (c, name, _) = await GitAsync(projectPath, new[] { "config", "user.name" }, ct);
                return (c == 0 && !string.IsNullOrWhiteSpace(name) ? name.Trim() : owner.Email, owner.Email);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "[Worktree] persona responsabile non leggibile per '{Project}': firma solo dell'agente.", projectPath);
                return (null, null);
            }
        }

        public string WorktreeRootForProject(string projectPath)
            => Path.Combine(projectPath ?? string.Empty,
                MdExplorer.Service.Services.FoldersIgnoreService.AgentWorktreesFolder);

        // Allowlist stretta per il nome agente usato come componente di path e di branch: solo
        // identificatori (i nomi a2a sono kebab-case). Blocca traversal ('..', separatori) e
        // qualsiasi carattere che possa uscire dalla dir dell'agente o confondere git.
        private static readonly System.Text.RegularExpressions.Regex SafeAgentName =
            new("^[A-Za-z0-9._-]+$", System.Text.RegularExpressions.RegexOptions.Compiled);

        /// <summary>
        /// Il nome dell'agente finisce in un path e in un nome di branch: qui si ferma tutto ciò
        /// che potrebbe uscire dalla cartella del pool o confondere git.
        /// </summary>
        public static string ValidateAgentName(string agentName)
        {
            var name = (agentName ?? string.Empty).Trim();
            if (name.Length == 0 || name == "." || name == ".." || !SafeAgentName.IsMatch(name))
                throw new ArgumentException(MdExplorer.Features.Services.UiText.Say($"Nome agente non valido per un path di worktree: '{agentName}'.", $"Agent name not valid for a worktree path: '{agentName}'."), nameof(agentName));
            return name;
        }

        public async Task<string> EnsureWorktreeAsync(string projectPath, string agentName, CancellationToken ct = default)
        {
            var gate = _repoGates.GetOrAdd(RepoKey(projectPath), _ => new SemaphoreSlim(1, 1));
            await gate.WaitAsync(ct);
            try
            {
                return await AcquireSlotUnlockedAsync(projectPath, agentName, ct);
            }
            finally { gate.Release(); }
        }

        /// <summary>
        /// Assegna un posto del pool a <paramref name="agentName"/> — riusandolo, creandone uno
        /// nuovo se ci sta nel limite, o subentrando in quello fermo da più tempo.
        /// <para>
        /// Il pool esiste perché un worktree costa una copia intera del progetto: con un posto per
        /// agente, una città di dieci agenti moltiplicava per dieci la documentazione sul disco.
        /// Con due posti (il default), due agenti lavorano davvero in parallelo e il terzo aspetta
        /// il suo turno subentrando — che è esattamente quello che farebbe una persona con due
        /// scrivanie.
        /// </para>
        /// <para>
        /// Subentrare non perde niente: il lavoro dell'agente precedente è già un commit sul suo
        /// branch e, se aveva consegnato, anche su origin. Quello che <b>non</b> si tocca mai è un
        /// posto con una sessione d'intervento aperta: lì dentro c'è del lavoro umano non salvato.
        /// </para>
        /// </summary>
        private async Task<string> AcquireSlotUnlockedAsync(string projectPath, string agentName, CancellationToken ct)
        {
            var name = ValidateAgentName(agentName);
            var root = WorktreeRootForProject(projectPath);
            var slots = await ReadSlotsUnlockedAsync(projectPath, ct);

            // 1) L'agente ha già un posto: ci torna. Il prepare lo riporterà in ordine.
            var own = slots.FirstOrDefault(x => string.Equals(x.Agent, name, StringComparison.OrdinalIgnoreCase));
            if (own != null)
            {
                _leases[own.Path] = (name, DateTimeOffset.UtcNow);
                return own.Path;
            }

            var limit = _preference.SlotsFor(projectPath);

            // 2) Un posto libero (nessuno ci lavora) entro il limite: il caso normale all'avvio.
            var free = slots.FirstOrDefault(
                x => x.Agent == null && !x.Held && !IsLeasedByOthers(x.Path, name) && x.Index <= limit);
            if (free != null)
            {
                _leases[free.Path] = (name, DateTimeOffset.UtcNow);
                return free.Path;
            }

            // 3) C'è spazio nel limite per un posto nuovo.
            if (slots.Count(x => x.Index <= limit) < limit)
            {
                var used = new HashSet<int>(slots.Select(x => x.Index));
                var index = Enumerable.Range(1, limit).First(i => !used.Contains(i));
                var path = Path.Combine(root, "slot-" + index);

                Directory.CreateDirectory(root);

                // La riga '.worktrees/' nel .gitignore la scrive l'apertura del progetto — ma un
                // agente puo' svegliarsi senza che nessuno abbia aperto niente (attivazione
                // headless, messaggio federato), e allora la cartella comparirebbe fra i file non
                // tracciati. Verificato dal vivo: '?? .worktrees/' in 'git status' dopo il primo
                // risveglio. La si scrive qui, dove la cartella nasce.
                try { MdExplorer.Service.ProjectsManager.EnsureGitignoreEntries(projectPath); }
                catch (Exception ex) { _logger.LogWarning(ex, "[Worktree] .gitignore non aggiornato per '{Path}'.", projectPath); }

                var (code, _, err) = await GitAsync(projectPath, new[] { "worktree", "add", "--detach", path }, ct);
                if (code != 0)
                    throw new InvalidOperationException(
                        $"Creazione del posto di lavoro {index} fallita in '{projectPath}' (è un repo git?): {Describe(code, err)}");

                _leases[path] = (name, DateTimeOffset.UtcNow);
                _logger.LogInformation("[Worktree] posto {Index} creato per '{Agent}': {Path}", index, name, path);
                return path;
            }

            // 4) Tutti occupati: subentro in quello fermo da più tempo, saltando le sessioni umane.
            var victim = slots.Where(x => !x.Held && !IsLeasedByOthers(x.Path, name))
                              .OrderByDescending(x => x.Index > limit)   // i posti oltre il limite vanno riassorbiti per primi
                              .ThenBy(x => x.LastActivityUtc)
                              .FirstOrDefault();
            if (victim == null)
                throw new DesksBusyException(
                    $"Tutti i {slots.Count} posti di lavoro di '{projectPath}' sono occupati da un run in corso o da " +
                    $"una sessione d'intervento aperta: '{name}' non ha dove lavorare. Aspetta che un agente finisca, " +
                    "concludi una revisione dalla vista di revisione, oppure aumenta i posti nelle impostazioni del progetto.");

            _logger.LogInformation(
                "[Worktree] '{Agent}' subentra nel posto {Index}, lasciato da '{Previous}' (fermo dal {When:u}).",
                name, victim.Index, victim.Agent ?? "nessuno", victim.LastActivityUtc);
            _leases[victim.Path] = (name, DateTimeOffset.UtcNow);
            return victim.Path;
        }

        /// <summary>Legge i posti esistenti da disco e da git. Chiamare con il gate del repo preso.</summary>
        private async Task<List<WorktreeSlot>> ReadSlotsUnlockedAsync(string projectPath, CancellationToken ct)
        {
            var root = WorktreeRootForProject(projectPath);
            var result = new List<WorktreeSlot>();
            if (!Directory.Exists(root)) return result;

            IEnumerable<string> dirs;
            try { dirs = Directory.EnumerateDirectories(root, "slot-*"); }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "[Worktree] lettura dei posti in '{Root}' fallita.", root);
                return result;
            }

            foreach (var dir in dirs)
            {
                if (!int.TryParse(Path.GetFileName(dir).Substring("slot-".Length), out var index))
                    continue;

                // Cartella che non è (più) un worktree valido: la tolgo di mezzo e la ricreo dopo.
                var (probe, _, _) = await GitAsync(dir, new[] { "rev-parse", "--is-inside-work-tree" }, ct);
                if (probe != 0)
                {
                    _logger.LogWarning("[Worktree] '{Path}' non è un worktree valido: lo rimuovo.", dir);
                    await RemoveWorktreeUnlockedAsync(projectPath, "slot-" + index, dir, ct);
                    continue;
                }

                var (_, branchOut, _) = await GitAsync(dir, new[] { "rev-parse", "--abbrev-ref", "HEAD" }, ct);
                var branch = (branchOut ?? string.Empty).Trim();
                if (branch.Length == 0 || branch == "HEAD") branch = null;

                // L'agente lo dice la configurazione del ramo (16/12/2026); i rami di prima, agent/<agente>/<attività>, il nome.
                string agent = null, activity = null;
                if (branch != null)
                {
                    var (kc, kout, _) = await GitAsync(dir, new[] { "config", "--get", AgentKey(branch) }, ct);
                    var configured = kc == 0 && !string.IsNullOrWhiteSpace(kout);
                    agent = configured ? kout.Trim() : AgentOfBranch(branch);
                    var (ac, aout, _) = await GitAsync(dir, new[] { "config", "--get", ActivityKey(branch) }, ct);
                    activity = ac == 0 && !string.IsNullOrWhiteSpace(aout) ? aout.Trim()
                        : configured ? null : branch.Substring(branch.LastIndexOf('/') + 1);
                }

                var when = DateTimeOffset.MinValue;
                var (lc, lout, _) = await GitAsync(dir, new[] { "log", "-1", "--format=%ct" }, ct);
                if (lc == 0 && long.TryParse((lout ?? string.Empty).Trim(), out var epoch))
                    when = DateTimeOffset.FromUnixTimeSeconds(epoch);

                result.Add(new WorktreeSlot
                {
                    Index = index,
                    Path = dir,
                    Agent = agent,
                    Branch = branch,
                    Activity = activity,
                    LastActivityUtc = when,
                    Held = agent != null && _hold.IsHeld(projectPath, agent),
                    Running = IsLeased(dir),
                });
            }

            return result.OrderBy(x => x.Index).ToList();
        }

        /// <summary>
        /// Allinea i submodule al commit pinnato dal branch in checkout. Restituisce <c>null</c>
        /// se è andata, altrimenti il motivo — che il chiamante deve trattare come un fallimento,
        /// non ignorare: un agente con il codice assente o al commit sbagliato documenterebbe una
        /// realtà che non esiste.
        /// </summary>
        private async Task<string> SyncSubmodulesAsync(string worktreePath, CancellationToken ct)
        {
            if (!File.Exists(Path.Combine(worktreePath, ".gitmodules")))
                return null;

            // sync: l'URL nel .gitmodules può essere cambiato SUL BRANCH appena messo in checkout.
            var (syc, _, sye) = await GitAsync(worktreePath, new[] { "submodule", "sync", "--recursive" }, ct);
            if (syc != 0)
                return $"git submodule sync fallito: {Describe(syc, sye)}";

            // --force è il pezzo che mancava: senza, un submodule con modifiche locali resta com'è
            // e se le porta nel run successivo. --recursive per i nidificati.
            var (sc, _, se) = await GitAsync(worktreePath,
                new[] { "submodule", "update", "--init", "--recursive", "--force" }, ct);
            if (sc != 0)
                return $"git submodule update fallito: {Describe(sc, se)}. " +
                       "L'agente lavorerebbe con il codice assente o disallineato rispetto alla documentazione.";

            // Il 'clean -fd' del padre non scende nei submodule: i file non tracciati lasciati lì
            // dentro sopravvivrebbero. MAI -x, come per il padre: gli ignorati (build, dipendenze)
            // restano e non si ricostruiscono ogni volta.
            await GitAsync(worktreePath, new[] { "submodule", "foreach", "--recursive", "git clean -fd" }, ct);
            return null;
        }

        /// <summary>
        /// Da <c>agent/&lt;nome&gt;/&lt;attività&gt;</c>, il nome dei rami nati prima del 16/12/2026, al nome dell'agente. I rami nuovi
        /// (<c>agent/&lt;destinazione&gt;/&lt;agente&gt;</c>) lo scrivono in <c>branch.&lt;ramo&gt;.mdeAgent</c>.
        /// </summary>
        private static string AgentOfBranch(string branch)
        {
            if (string.IsNullOrEmpty(branch) || !branch.StartsWith("agent/", StringComparison.Ordinal))
                return null;
            var rest = branch.Substring("agent/".Length);
            var slash = rest.IndexOf('/');
            return slash > 0 ? rest.Substring(0, slash) : null;
        }

        public async Task<string> FindAgentWorktreeAsync(string projectPath, string agentName, CancellationToken ct = default)
        {
            var name = ValidateAgentName(agentName);
            var gate = _repoGates.GetOrAdd(RepoKey(projectPath), _ => new SemaphoreSlim(1, 1));
            await gate.WaitAsync(ct);
            try
            {
                var slots = await ReadSlotsUnlockedAsync(projectPath, ct);
                return slots.FirstOrDefault(x => string.Equals(x.Agent, name, StringComparison.OrdinalIgnoreCase))?.Path;
            }
            finally { gate.Release(); }
        }

        public async Task<string> OriginDefaultAsync(string projectPath, CancellationToken ct = default)
            => "origin/" + await ResolveDefaultBranchAsync(projectPath, ct);

        public async Task<string> ReadFileAtAsync(string projectPath, string commit, string relativePath, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(commit) || string.IsNullOrWhiteSpace(relativePath)) return null;
            var path = relativePath.Replace('\\', '/').TrimStart('/');
            var (code, text, _) = await GitAsync(projectPath, new[] { "show", $"{commit.Trim()}:{path}" }, ct);
            return code == 0 ? text : null;
        }

        /// <summary>La chiave della configurazione git dove un ramo d'attività ricorda il suo ramo di destinazione.</summary>
        private static string TargetKey(string localBranch) => "branch." + localBranch + ".mdeBase";

        /// <summary>L'agente che lavora nel ramo (16/12/2026): il nome del ramo non lo dice più in una posizione fissa.</summary>
        private static string AgentKey(string localBranch) => "branch." + localBranch + ".mdeAgent";
        private static string ActivityKey(string localBranch) => "branch." + localBranch + ".mdeActivity";

        /// <summary>
        /// Il nome libero per il ramo di lavoro: <c>agent/&lt;destinazione&gt;/&lt;agente&gt;</c>, o con -2, -3… Un nome è occupato
        /// se è aperto in un'altra copia, se su origin c'è una consegna con quel nome non ancora entrata nella destinazione
        /// (in attesa o rifiutata), o se in casa ha commit che non sono né lì né su origin (il lavoro salvato prima di riusare
        /// la copia). Null se non se ne trova uno entro -50.
        /// </summary>
        private async Task<string> FreeWorkBranchAsync(string projectPath, string worktreePath, string target, string agentName, CancellationToken ct)
        {
            var wanted = AgentBranchNaming.WorkBranch(target, agentName);
            var (_, list, _) = await GitAsync(projectPath, new[] { "worktree", "list", "--porcelain" }, ct);
            var elsewhere = MdExplorer.Services.Git.WorktreeBranches.OpenElsewhere(list, worktreePath);
            async Task<bool> Exists(string reference) => (await GitAsync(worktreePath, new[] { "rev-parse", "--verify", "--quiet", reference + "^{commit}" }, ct)).Item1 == 0;
            async Task<bool> Inside(string a, string b) => (await GitAsync(worktreePath, new[] { "merge-base", "--is-ancestor", a, b }, ct)).Item1 == 0;
            var into = "refs/remotes/origin/" + target;
            for (var i = 1; i <= 50; i++)
            {
                var name = i == 1 ? wanted : wanted + "-" + i;
                if (elsewhere.ContainsKey(name)) continue;
                var remote = "refs/remotes/origin/" + name;
                if (await Exists(remote) && !await Inside(remote, into)) continue;
                var local = "refs/heads/" + name;
                if (await Exists(local) && !await Inside(local, into) && !(await Exists(remote) && await Inside(local, remote))) continue;
                return name;
            }
            return null;
        }

        public async Task<(string Head, IReadOnlyList<ChangedFile> Files)> PublishedStateAsync(
            string projectPath, string publishedBranch, string intoBranch, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(publishedBranch)) return (null, System.Array.Empty<ChangedFile>());
            var (hc, head, _) = await GitAsync(projectPath,
                new[] { "rev-parse", "--verify", "--quiet", "refs/remotes/origin/" + publishedBranch.Trim() + "^{commit}" }, ct);
            if (hc != 0 || string.IsNullOrWhiteSpace(head)) return (null, System.Array.Empty<ChangedFile>());
            head = head.Trim();
            if (string.IsNullOrWhiteSpace(intoBranch)) return (head, System.Array.Empty<ChangedFile>());
            var (dc, dout, _) = await GitAsync(projectPath,
                new[] { "diff", "--name-status", $"origin/{intoBranch.Trim()}...{head}" }, ct);
            return (head, dc == 0 ? AgentMergeRequestService.ParseNameStatus(dout) : System.Array.Empty<ChangedFile>());
        }

        public async Task<string> TargetBranchOfAsync(string projectPath, string localBranch, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(localBranch)) return null;
            var (code, outp, _) = await GitAsync(projectPath, new[] { "config", "--get", TargetKey(localBranch.Trim()) }, ct);
            var value = (outp ?? string.Empty).Trim();
            return code == 0 && value.Length > 0 ? value : null;
        }

        /// <summary>
        /// Il ramo di destinazione del ramo in cui si trova una copia. Un ramo nato prima del 04/12/2026 non lo ha scritto:
        /// partiva dal ramo predefinito, e quello resta il suo (non è un ripiego, è dove era nato).
        /// </summary>
        private async Task<string> TargetOfWorktreeAsync(string worktreePath, CancellationToken ct)
        {
            var branch = await CurrentBranchAsync(worktreePath, ct);
            var target = branch == null ? null : await TargetBranchOfAsync(worktreePath, branch, ct);
            return target ?? await ResolveDefaultBranchAsync(worktreePath, ct);
        }

        public async Task<FolderUpdate> FastForwardProjectAsync(string projectPath, string branch, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(branch)) return FolderUpdate.OtherBranch;
            var current = await CurrentBranchAsync(projectPath, ct);
            if (!string.Equals(current, branch.Trim(), StringComparison.Ordinal)) return FolderUpdate.OtherBranch;
            var gate = _repoGates.GetOrAdd(RepoKey(projectPath), _ => new SemaphoreSlim(1, 1));
            await gate.WaitAsync(ct);
            try
            {
                // Solo in avanti: se la cartella ha commit suoi non pubblicati, o modifiche in corso sugli stessi file, git
                // si rifiuta e la cartella resta com'è. Le modifiche in corso su altri file restano dove sono.
                var (code, _, err) = await GitAsync(projectPath, new[] { "merge", "--ff-only", "origin/" + branch.Trim() }, ct);
                if (code == 0)
                {
                    _logger.LogInformation("[Worktree] cartella del progetto portata avanti su origin/{Branch} dopo l'autorizzazione.", branch);
                    return FolderUpdate.Updated;
                }
                _logger.LogInformation("[Worktree] cartella del progetto non portata avanti su origin/{Branch}: {Err}", branch, err);
                // Il perché in parole della persona; la riga di git resta nel log.
                var (ac, ahead, _) = await GitAsync(projectPath, new[] { "rev-list", "--count", "origin/" + branch.Trim() + "..HEAD" }, ct);
                var why = ac == 0 && int.TryParse(ahead?.Trim(), out var n) && n > 0
                    ? MdExplorer.Features.Services.UiText.Say("hai commit tuoi non ancora pubblicati su questo ramo.", "you have commits of your own not yet published on this branch.")
                    : MdExplorer.Features.Services.UiText.Say("hai modifiche in corso sugli stessi file.", "you have changes in progress on the same files.");
                return FolderUpdate.NotUpdated(why);
            }
            finally { gate.Release(); }
        }

        public async Task<bool> IsIgnoredAsync(string folder, string relativePath, CancellationToken ct = default)
        {
            var (code, _, err) = await GitAsync(folder, new[] { "check-ignore", "-q", "--", relativePath.Replace('\\', '/') }, ct);
            // 0 = escluso, 1 = no. Un percorso dentro un submodule esce con 128: è di un altro repository, git qui non lo esclude.
            if (code > 1 && !(err ?? "").Contains("submodule", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException($"git check-ignore: {Describe(code, err)}");
            return code == 0;
        }

        public async Task<(bool Reachable, bool Published, string Detail)> OriginStateAsync(string folder, string branch, CancellationToken ct = default)
        {
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
            limit.CancelAfter(TimeSpan.FromSeconds(20));
            try
            {
                var (code, outp, err) = await GitAsync(folder, new[] { "ls-remote", "--heads", "origin" }, limit.Token);
                if (code != 0) return (false, false, FirstLine(Describe(code, err)));
                var published = branch == null || (outp ?? "").Split('\n').Any(l => l.TrimEnd().EndsWith("\trefs/heads/" + branch, StringComparison.Ordinal));
                return (true, published, null);
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                return (false, false, MdExplorer.Features.Services.UiText.Say("nessuna risposta in 20 secondi", "no answer in 20 seconds"));
            }
        }

        public async Task<string> CurrentBranchAsync(string worktreePath, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(worktreePath) || !Directory.Exists(worktreePath)) return null;
            // symbolic-ref: il ramo c'è anche in un repository senza commit; fallisce solo con HEAD staccato.
            var (code, outp, _) = await GitAsync(worktreePath, new[] { "symbolic-ref", "--short", "-q", "HEAD" }, ct);
            var branch = (outp ?? string.Empty).Trim();
            return code != 0 || branch.Length == 0 ? null : branch;
        }

        public async Task<bool> HasWorkToHandOverAsync(string projectPath, string agentName, CancellationToken ct = default)
        {
            var worktreePath = await FindAgentWorktreeAsync(projectPath, agentName, ct);
            if (worktreePath == null || !Directory.Exists(worktreePath)) return false;

            var (sc, status, _) = await GitAsync(worktreePath, new[] { "status", "--porcelain" }, ct);
            if (sc == 0 && !string.IsNullOrWhiteSpace(status)) return true;

            var baseBranch = await TargetOfWorktreeAsync(worktreePath, ct);
            var (rc, ahead, _) = await GitAsync(worktreePath, new[] { "rev-list", "--count", $"origin/{baseBranch}..HEAD" }, ct);
            return rc == 0 && int.TryParse((ahead ?? string.Empty).Trim(), out var n) && n > 0;
        }

        public async Task<IReadOnlyList<WorktreeSlot>> ListSlotsAsync(string projectPath, CancellationToken ct = default)
        {
            var gate = _repoGates.GetOrAdd(RepoKey(projectPath), _ => new SemaphoreSlim(1, 1));
            await gate.WaitAsync(ct);
            try { return await ReadSlotsUnlockedAsync(projectPath, ct); }
            finally { gate.Release(); }
        }

        public void ReleaseSlot(string worktreePath)
        {
            if (!string.IsNullOrEmpty(worktreePath)) _leases.TryRemove(worktreePath, out _);
        }

        public async Task RemoveSlotAsync(string projectPath, int slotIndex, CancellationToken ct = default)
        {
            var gate = _repoGates.GetOrAdd(RepoKey(projectPath), _ => new SemaphoreSlim(1, 1));
            await gate.WaitAsync(ct);
            try
            {
                var path = Path.Combine(WorktreeRootForProject(projectPath), "slot-" + slotIndex);
                if (IsLeased(path))
                {
                    _logger.LogInformation("[Worktree] posto {Index} in uso da un run: non lo rimuovo ora.", slotIndex);
                    return;
                }
                await RemoveWorktreeUnlockedAsync(projectPath, "slot-" + slotIndex, path, ct);
                _leases.TryRemove(path, out _);
            }
            finally { gate.Release(); }
        }

        public async Task PruneWorktreesAsync(string projectPath, CancellationToken ct = default)
        {
            if (!Directory.Exists(projectPath)) return;
            var gate = _repoGates.GetOrAdd(RepoKey(projectPath), _ => new SemaphoreSlim(1, 1));
            await gate.WaitAsync(ct);
            try { await GitAsync(projectPath, new[] { "worktree", "prune" }, ct); }
            finally { gate.Release(); }
        }

        public async Task<IReadOnlyList<string>> UncommittedAsync(string worktreePath, CancellationToken ct = default)
        {
            var (code, text, err) = await GitAsync(worktreePath, new[] { "status", "--porcelain" }, ct);
            if (code != 0)
                throw new InvalidOperationException(MdExplorer.Features.Services.UiText.Say($"Non riesco a leggere lo stato di '{worktreePath}': {Describe(code, err)}", $"Cannot read the status of '{worktreePath}': {Describe(code, err)}"));
            return (text ?? string.Empty).Split('\n', StringSplitOptions.RemoveEmptyEntries)
                .Select(l => l.TrimEnd('\r')).Where(l => l.Length > 0).ToList();
        }

        public async Task<string> TargetMissingOnOriginAsync(string worktreePath, string localBranch, CancellationToken ct = default)
        {
            var target = await TargetBranchOfAsync(worktreePath, localBranch, ct);
            if (target == null) return null;
            var (vc, _, _) = await GitAsync(worktreePath, new[] { "rev-parse", "--verify", "--quiet", "origin/" + target + "^{commit}" }, ct);
            return vc == 0 ? null : target;
        }

        public async Task<int> UnpublishedCommitsAsync(string worktreePath, string publishedBranch, CancellationToken ct = default)
        {
            var from = string.IsNullOrWhiteSpace(publishedBranch) ? null : "origin/" + publishedBranch.Trim();
            if (from != null)
            {
                var (vc, _, _) = await GitAsync(worktreePath, new[] { "rev-parse", "--verify", "--quiet", from + "^{commit}" }, ct);
                if (vc != 0) from = null;
            }
            if (from == null)
            {
                var target = "origin/" + await TargetOfWorktreeAsync(worktreePath, ct);
                var (tc, _, _) = await GitAsync(worktreePath, new[] { "rev-parse", "--verify", "--quiet", target + "^{commit}" }, ct);
                if (tc == 0) from = target;
            }
            // Né il ramo pubblicato né quello di destinazione sono su origin (18/12/2026: il ramo di un giro annullato,
            // mai pubblicato o cancellato): non pubblicati sono i commit che nessun ramo di origin contiene.
            var range = from != null ? new[] { "rev-list", "--count", from + "..HEAD" }
                                     : new[] { "rev-list", "--count", "HEAD", "--not", "--remotes=origin" };
            var (code, text, err) = await GitAsync(worktreePath, range, ct);
            if (code != 0)
                throw new InvalidOperationException(MdExplorer.Features.Services.UiText.Say($"Non riesco a contare i commit non pubblicati di '{worktreePath}': {Describe(code, err)}", $"Cannot count the unpublished commits of '{worktreePath}': {Describe(code, err)}"));
            return int.TryParse((text ?? string.Empty).Trim(), out var n) ? n : 0;
        }

        public async Task<(string HeadSha, string Error)> PublishToAsync(string worktreePath, string publishedBranch, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(publishedBranch)) return (null, "manca il nome del ramo pubblicato");
            var (pc, _, pe) = await GitAsync(worktreePath, new[] { "push", "origin", "HEAD:refs/heads/" + publishedBranch.Trim() }, ct);
            if (pc != 0) return (null, FirstLine(Describe(pc, pe)));
            var (_, sha, _) = await GitAsync(worktreePath, new[] { "rev-parse", "HEAD" }, ct);
            return ((sha ?? string.Empty).Trim(), null);
        }

        public async Task<string> CommitAllAsAgentAsync(string projectPath, string agentName, string repositoryPath, string message, CancellationToken ct = default)
        {
            var (ac, _, ae) = await GitAsync(repositoryPath, new[] { "add", "-A" }, ct);
            if (ac != 0) return Describe(ac, ae);
            var (sc, status, se) = await GitAsync(repositoryPath, new[] { "status", "--porcelain" }, ct);
            if (sc != 0) return Describe(sc, se);
            if (string.IsNullOrWhiteSpace(status)) return null;   // l'agente non ha cambiato niente
            var identity = await AgentGitIdentityAsync(projectPath, agentName, ct);
            var (cc, _, ce) = await GitAsync(repositoryPath, new[] { "commit", "-m", message.Trim() }, ct, identity);
            return cc == 0 ? null : Describe(cc, ce);
        }

        public async Task<string> CommitAllAsync(string repositoryPath, string message, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(message)) return "Manca il messaggio del commit.";
            var (ac, _, ae) = await GitAsync(repositoryPath, new[] { "add", "-A" }, ct);
            if (ac != 0) return Describe(ac, ae);
            var (cc, _, ce) = await GitAsync(repositoryPath, new[] { "commit", "-m", message.Trim() }, ct);
            return cc == 0 ? null : Describe(cc, ce);
        }

        /// <summary>
        /// Una scrivania sta per essere ripulita (<c>reset --hard</c>, <c>clean -fd</c>) per un altro lavoro. Se
        /// sopra c'è qualcosa di non committato — un turno finito male, una modifica fatta a mano — lo si
        /// committa sul ramo che è in checkout: resta in locale, ritrovabile, e la pulizia non lo tocca più.
        /// <para>Restituisce <c>null</c> se non c'era niente o se è stato salvato; altrimenti il motivo per
        /// cui la scrivania NON va ripulita. Chiamare con il gate del repository preso.</para>
        /// </summary>
        private async Task<string> SaveUnfinishedWorkUnlockedAsync(string worktreePath, CancellationToken ct)
        {
            // I contenuti sporchi DENTRO un submodule non si salvano da qui (il commit del padre non li vede): li
            // rimette in ordine l'allineamento dei submodule, che è il loro posto. Qui conta il repository del posto.
            var (sc, status, _) = await GitAsync(worktreePath, new[] { "status", "--porcelain", "--ignore-submodules=dirty" }, ct);
            if (sc != 0 || string.IsNullOrWhiteSpace(status)) return null;

            var branch = await CurrentBranchAsync(worktreePath, ct);
            if (string.IsNullOrWhiteSpace(branch))
                return $"Sul posto '{worktreePath}' ci sono modifiche senza commit e nessun ramo su cui salvarle: " +
                       "mi rifiuto di ripulirlo. Committale o scartale a mano, poi il lavoro riparte.";

            await GitAsync(worktreePath, new[] { "add", "-A" }, ct);
            var (cc, _, ce) = await GitAsync(worktreePath, new[]
            {
                "-c", "user.name=MdExplorer", "-c", "user.email=mdexplorer@localhost",
                "commit", "-m", "lavoro non concluso, salvato prima di riusare la scrivania",
            }, ct);
            if (cc != 0)
                return $"Sul posto '{worktreePath}' ci sono modifiche senza commit che non riesco a salvare sul ramo " +
                       $"'{branch}' ({Describe(cc, ce)}): mi rifiuto di ripulirlo.";

            _logger.LogWarning(
                "[Worktree] lavoro senza commit sul posto '{Path}' salvato sul ramo '{Branch}' prima di riusarlo.",
                worktreePath, branch);
            return null;
        }

        public async Task<string> MaterializeForReviewAsync(
            string projectPath, string agentName, string localBranch, CancellationToken ct = default)
        {
            var name = ValidateAgentName(agentName);
            if (string.IsNullOrWhiteSpace(localBranch))
                throw new ArgumentException(MdExplorer.Features.Services.UiText.Say("Branch mancante: non so cosa rimettere sul posto.", "Branch missing: I do not know what to put back."), nameof(localBranch));

            var gate = _repoGates.GetOrAdd(RepoKey(projectPath), _ => new SemaphoreSlim(1, 1));
            await gate.WaitAsync(ct);
            try
            {
                var slots = await ReadSlotsUnlockedAsync(projectPath, ct);

                // Già lì e già su quel branch: non c'è niente da rifare.
                var here = slots.FirstOrDefault(x => string.Equals(x.Branch, localBranch, StringComparison.Ordinal));
                if (here != null)
                {
                    _leases[here.Path] = (name, DateTimeOffset.UtcNow);
                    return here.Path;
                }

                var path = await AcquireSlotUnlockedAsync(projectPath, name, ct);
                try
                {
                    // Il posto arriva da un altro lavoro: va ripulito, altrimenti il check-out
                    // si porterebbe dietro i file dell'agente precedente. Ma prima ciò che non è
                    // committato si salva sul suo ramo: ripulire non deve mai voler dire perdere.
                    var unsaved = await SaveUnfinishedWorkUnlockedAsync(path, ct);
                    if (unsaved != null) throw new InvalidOperationException(unsaved);
                    await GitAsync(path, new[] { "reset", "--hard" }, ct);
                    await GitAsync(path, new[] { "clean", "-fd" }, ct);

                    var (cc, _, ce) = await GitAsync(path, new[] { "checkout", localBranch }, ct);
                    if (cc != 0)
                        throw new InvalidOperationException(
                            $"Non riesco a rimettere il branch '{localBranch}' sul posto {path}: {Describe(cc, ce)}. " +
                            "Se il branch risulta già in uso, un altro posto lo sta tenendo aperto.");

                    var subProblem = await SyncSubmodulesAsync(path, ct);
                    if (subProblem != null)
                        throw new InvalidOperationException(subProblem);
                    return path;
                }
                catch
                {
                    // Non si entra: la prenotazione non deve restare, o il posto risulta «sta lavorando» per ore.
                    _leases.TryRemove(path, out _);
                    throw;
                }
            }
            finally { gate.Release(); }
        }

        public async Task<string> BranchOfActivityAsync(string projectPath, string activityId, CancellationToken ct = default)
        {
            var (code, text, _) = await GitAsync(projectPath, new[] { "config", "--get-regexp", @"^branch\..*\.mdeactivity$" }, ct);
            if (code != 0) return null;   // 1 = nessun ramo di agenti
            foreach (var line in (text ?? string.Empty).Split('\n').Select(l => l.Trim()))
            {
                var space = line.LastIndexOf(' ');
                if (space < 0 || !string.Equals(line.Substring(space + 1), activityId, StringComparison.OrdinalIgnoreCase)) continue;
                var branch = line.Substring("branch.".Length, space - "branch.".Length - ".mdeactivity".Length);
                var (exists, _, _) = await GitAsync(projectPath, new[] { "rev-parse", "--verify", "--quiet", "refs/heads/" + branch }, ct);
                return exists == 0 ? branch : null;
            }
            return null;
        }

        public async Task<bool> HasAgentCommitsAsync(string projectPath, string agentName, string worktreePath, CancellationToken ct = default)
        {
            var author = (await AgentGitIdentityAsync(projectPath, agentName, ct))["GIT_AUTHOR_EMAIL"];
            var target = "origin/" + await TargetOfWorktreeAsync(worktreePath, ct);
            var (code, text, err) = await GitAsync(worktreePath, new[] { "log", "--format=%ae", target + "..HEAD" }, ct);
            if (code != 0)
                throw new InvalidOperationException(MdExplorer.Features.Services.UiText.Say($"Non riesco a leggere i commit di '{worktreePath}': {Describe(code, err)}", $"Cannot read the commits of '{worktreePath}': {Describe(code, err)}"));
            return (text ?? string.Empty).Split('\n').Any(l => string.Equals(l.Trim(), author, StringComparison.OrdinalIgnoreCase));
        }

        public async Task<string> CatchUpEmptyCopyAsync(string projectPath, string worktreePath, CancellationToken ct = default)
        {
            var gate = _repoGates.GetOrAdd(RepoKey(projectPath), _ => new SemaphoreSlim(1, 1));
            await gate.WaitAsync(ct);
            try
            {
                var (sc, status, se) = await GitAsync(worktreePath, new[] { "status", "--porcelain" }, ct);
                if (sc != 0) return FirstLine(Describe(sc, se));
                if (!string.IsNullOrWhiteSpace(status)) return null;
                var (fc, _, fe) = await GitAsync(worktreePath, new[] { "fetch", "origin" }, ct);
                if (fc != 0) return FirstLine(Describe(fc, fe));
                var target = "origin/" + await TargetOfWorktreeAsync(worktreePath, ct);
                var (ac, ahead, ae) = await GitAsync(worktreePath, new[] { "rev-list", "--count", target + "..HEAD" }, ct);
                if (ac != 0) return FirstLine(Describe(ac, ae));
                if (ahead.Trim() != "0") return null;
                var (mc, _, me) = await GitAsync(worktreePath, new[] { "merge", "--ff-only", target }, ct);
                return mc != 0 ? FirstLine(Describe(mc, me)) : await SyncSubmodulesAsync(worktreePath, ct);
            }
            finally { gate.Release(); }
        }

        public async Task<WorktreePrepareResult> ContinueInHeldCopyAsync(string projectPath, string agentName, CancellationToken ct = default)
        {
            var gate = _repoGates.GetOrAdd(RepoKey(projectPath), _ => new SemaphoreSlim(1, 1));
            await gate.WaitAsync(ct);
            try
            {
                var desk = (await ReadSlotsUnlockedAsync(projectPath, ct)).FirstOrDefault(
                    x => string.Equals(x.Agent, agentName, StringComparison.OrdinalIgnoreCase));
                if (desk == null)
                    return WorktreePrepareResult.Fail(MdExplorer.Features.Services.UiText.Say(
                        $"'{agentName}' non ha una copia di lavoro in questo momento.", $"'{agentName}' has no working copy right now."));
                if (!desk.Held)
                    return WorktreePrepareResult.Fail(MdExplorer.Features.Services.UiText.Say(
                        $"Nella copia di '{agentName}' non c'è nessuno: il rilancio nella copia si fa da dentro, dopo «Ci metto mano».",
                        $"Nobody is inside the copy of '{agentName}': the relaunch in the copy is done from inside, after «Take it over»."));
                if (IsLeased(desk.Path))
                    return WorktreePrepareResult.BusyDesk(MdExplorer.Features.Services.UiText.Say(
                        $"'{agentName}' sta già lavorando in questa copia.", $"'{agentName}' is already working in this copy."));

                _leases[desk.Path] = (agentName, DateTimeOffset.UtcNow);
                _logger.LogInformation("[Worktree] '{Agent}' rilavora nella copia tenuta da una persona, posto {Index} ({Branch}).", agentName, desk.Index, desk.Branch);
                return WorktreePrepareResult.Ok(desk.Path);
            }
            finally { gate.Release(); }
        }

        public async Task<WorktreePrepareResult> ContinueChainAsync(
            string projectPath, string expectedBranch, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(expectedBranch))
                return WorktreePrepareResult.Fail(MdExplorer.Features.Services.UiText.Say("Ramo della catena mancante: non so quale scrivania continuare.", "Chain branch missing: I do not know which desk to continue."));

            var gate = _repoGates.GetOrAdd(RepoKey(projectPath), _ => new SemaphoreSlim(1, 1));
            await gate.WaitAsync(ct);
            try
            {
                var slots = await ReadSlotsUnlockedAsync(projectPath, ct);
                var desk = slots.FirstOrDefault(x => string.Equals(x.Branch, expectedBranch, StringComparison.Ordinal));

                if (desk == null)
                {
                    // Nessuno ha piu' quel ramo in checkout: la scrivania e' stata riciclata da un
                    // altro agente mentre la catena era in corso. Il lavoro non e' perso (e' un
                    // ramo), ma questa NON e' piu' una continuazione — dirlo, non fingere.
                    return WorktreePrepareResult.Fail(
                        $"La scrivania con il ramo '{expectedBranch}' non c'è più: la catena si è interrotta. " +
                        "Il lavoro è sul suo ramo e si può riprendere dalla revisione.");
                }

                if (desk.Held)
                {
                    return WorktreePrepareResult.BusyDesk(
                        $"sul posto {desk.Index} c'è una sessione d'intervento aperta");
                }

                // Il mittente sta ancora scrivendo: «lo stato in cui si trova» non esiste finché
                // non si ferma, e due processi sulla stessa cartella si pestano i piedi.
                if (IsLeased(desk.Path))
                {
                    return WorktreePrepareResult.BusyDesk(
                        $"sul posto {desk.Index} c'è ancora un turno in corso");
                }

                // Nient'altro. La scrivania si usa com'è: e' tutto il punto.
                var (kc, kout, _) = await GitAsync(desk.Path, new[] { "config", "--get", AgentKey(expectedBranch) }, ct);
                _leases[desk.Path] = ((kc == 0 && !string.IsNullOrWhiteSpace(kout) ? kout.Trim() : AgentOfBranch(expectedBranch)) ?? "catena", DateTimeOffset.UtcNow);
                _logger.LogInformation("[Worktree] catena continuata sul posto {Index} ({Branch}).", desk.Index, expectedBranch);
                return WorktreePrepareResult.Ok(desk.Path);
            }
            finally { gate.Release(); }
        }

        public async Task<WorktreePrepareResult> PrepareForRunAsync(
            string projectPath, string agentName, string activityId,
            string baseBranch = null, string handoffRef = null, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(activityId))
                return WorktreePrepareResult.Fail(MdExplorer.Features.Services.UiText.Say("activityId mancante: impossibile nominare il branch d'attività.", "activityId missing: cannot name the activity branch."));

            var gate = _repoGates.GetOrAdd(RepoKey(projectPath), _ => new SemaphoreSlim(1, 1));
            await gate.WaitAsync(ct);
            // Il posto prenotato qui si libera a fine turno da chi lo usa; se la preparazione fallisce il turno non
            // parte, e la prenotazione va tolta subito: altrimenti il posto risulta «sta lavorando» per ore.
            string acquired = null;
            var prepared = false;
            try
            {
                // RETE SOTTO LA RETE: con una sessione d'intervento aperta l'agente e' gia' in
                // coda e non dovrebbe arrivare fin qui. Se ci arriva lo stesso — coda aggirata,
                // run forzato — qui sotto ci sono 'reset --hard' e 'clean -fd', che
                // cancellerebbero il lavoro senza commit di una persona senza chiedere e senza
                // recupero. Meglio un run rifiutato che lavoro umano distrutto.
                if (_hold.IsHeld(projectPath, agentName))
                {
                    var why = _hold.ReasonFor(projectPath, agentName);
                    return WorktreePrepareResult.Fail(
                        $"Sessione d'intervento aperta sul worktree di '{agentName}' ({why}): mi rifiuto di ripulirlo. " +
                        "Chiudila dalla vista di revisione — concludendo o annullando — e l'agente riprende.");
                }

                // Lo stesso agente sta già lavorando (un messaggio mentre gira un lancio a mano, o il contrario):
                // tornerebbe sulla sua scrivania e la ripulirebbe sotto i piedi del turno in corso. Aspetta.
                var mine = (await ReadSlotsUnlockedAsync(projectPath, ct)).FirstOrDefault(
                    x => string.Equals(x.Agent, agentName, StringComparison.OrdinalIgnoreCase));
                if (mine != null && mine.Running)
                    return WorktreePrepareResult.BusyDesk(
                        $"'{agentName}' sta già lavorando sul posto {mine.Index}: il nuovo lavoro aspetta che finisca.");

                string worktreePath;
                try { worktreePath = await AcquireSlotUnlockedAsync(projectPath, agentName, ct); }
                catch (DesksBusyException busy) { return WorktreePrepareResult.BusyDesk(busy.Message); }
                acquired = worktreePath;

                // Prima di ripulire: ciò che c'è sopra e non è committato si salva sul suo ramo.
                var unsaved = await SaveUnfinishedWorkUnlockedAsync(worktreePath, ct);
                if (unsaved != null) return WorktreePrepareResult.Fail(unsaved);

                // 1) fetch origin
                var (fc, _, fe) = await GitAsync(worktreePath, new[] { "fetch", "origin" }, ct);
                if (fc != 0) return WorktreePrepareResult.Fail(MdExplorer.Features.Services.UiText.Say($"git fetch origin fallito: {Describe(fc, fe)}", $"git fetch origin failed: {Describe(fc, fe)}"));

                // Il ramo di destinazione lo decide chi lancia (il ramo del giro, o quello corrente del progetto): deve
                // essere pubblicato, perché la copia parte da origin/<ramo> e l'autorizzazione lo pubblica lì.
                if (string.IsNullOrWhiteSpace(baseBranch))
                    return WorktreePrepareResult.Fail(MdExplorer.Features.Services.UiText.Say(
                        "Manca il ramo in cui entrerà il lavoro dell'agente: il lavoro non parte.", "The branch the agent's work will go into is missing: the work does not start."));
                var resolvedBase = baseBranch.Trim();
                var (oc, _, _) = await GitAsync(worktreePath, new[] { "rev-parse", "--verify", "--quiet", "origin/" + resolvedBase + "^{commit}" }, ct);
                if (oc != 0)
                    return WorktreePrepareResult.Fail(MdExplorer.Features.Services.UiText.Say(
                        $"Il ramo «{resolvedBase}» non è pubblicato su origin: il lavoro dell'agente parte da lì e ci torna quando lo autorizzi. Pubblicalo dalla barra di git e rilancia.",
                        $"The branch «{resolvedBase}» is not published on origin: the agent's work starts from there and goes back there when you approve it. Publish it from the git bar and relaunch."));

                // 2) reset --hard + clean -fd (MAI -x: gli untracked ignorati restano)
                var (rc, _, re) = await GitAsync(worktreePath, new[] { "reset", "--hard" }, ct);
                if (rc != 0) return WorktreePrepareResult.Fail(MdExplorer.Features.Services.UiText.Say($"git reset --hard fallito: {Describe(rc, re)}", $"git reset --hard failed: {Describe(rc, re)}"));
                await GitAsync(worktreePath, new[] { "clean", "-fd" }, ct);   // best-effort: pulizia scratch

                // 3) branch fresco per-attività da origin/<base>
                // Il ramo dell'agente (16/12/2026): agent/<ramo di destinazione>/<agente>, lo stesso che si pubblica su origin.
                var branch = await FreeWorkBranchAsync(projectPath, worktreePath, resolvedBase, agentName, ct);
                if (branch == null)
                    return WorktreePrepareResult.Fail(MdExplorer.Features.Services.UiText.Say(
                        $"Nessun nome libero per il ramo di '{agentName}' dopo «{AgentBranchNaming.WorkBranch(resolvedBase, agentName)}-50»: troppe consegne non ancora entrate in «{resolvedBase}».",
                        $"No free name for the branch of '{agentName}' after «{AgentBranchNaming.WorkBranch(resolvedBase, agentName)}-50»: too many deliveries not yet in «{resolvedBase}»."));
                var (cc, _, ce) = await GitAsync(worktreePath, new[] { "checkout", "-B", branch, "origin/" + resolvedBase }, ct);
                if (cc != 0) return WorktreePrepareResult.Fail(MdExplorer.Features.Services.UiText.Say($"git checkout -B '{branch}' da 'origin/{resolvedBase}' fallito: {Describe(cc, ce)}", $"git checkout -B '{branch}' from 'origin/{resolvedBase}' failed: {Describe(cc, ce)}"));
                var (tc, _, te) = await GitAsync(worktreePath, new[] { "config", TargetKey(branch), resolvedBase }, ct);
                if (tc == 0) (tc, _, te) = await GitAsync(worktreePath, new[] { "config", AgentKey(branch), agentName }, ct);
                // L'attività non sta più nel nome del ramo (16/12/2026): la legge il sottomenu «Worktree» per sapere giro e passo.
                if (tc == 0) (tc, _, te) = await GitAsync(worktreePath, new[] { "config", ActivityKey(branch), activityId }, ct);
                if (tc != 0) return WorktreePrepareResult.Fail(MdExplorer.Features.Services.UiText.Say($"non riesco a scrivere il ramo di destinazione di '{branch}': {Describe(tc, te)}", $"cannot write the target branch of '{branch}': {Describe(tc, te)}"));

                // 4) merge dell'handoff (ref COMPLETO): sync fallita (ref assente) → git-sync-failed;
                //    conflitto di merge → merge-conflict-with-main. NON auto-risolvere (7d.5).
                if (!string.IsNullOrWhiteSpace(handoffRef))
                {
                    var remoteRef = "origin/" + handoffRef.Trim();
                    // Il ref di handoff deve esistere sul remote (dopo il fetch): se manca, la sync
                    // al lavoro di A è fallita a monte (branch non pushato/ref sbagliato).
                    var (vc, _, _) = await GitAsync(worktreePath, new[] { "rev-parse", "--verify", "--quiet", remoteRef + "^{commit}" }, ct);
                    if (vc != 0)
                    {
                        _logger.LogWarning("[Worktree] ref di handoff '{Ref}' assente sul remote per '{Agent}': git-sync-failed.", remoteRef, agentName);
                        return WorktreePrepareResult.SyncFail(worktreePath);
                    }
                    var (mc, _, me) = await GitAsync(worktreePath, new[] { "merge", remoteRef }, ct);
                    if (mc != 0)
                    {
                        await GitAsync(worktreePath, new[] { "merge", "--abort" }, ct);   // ripristina lo stato pulito
                        _logger.LogWarning("[Worktree] merge di '{Ref}' in conflitto per '{Agent}': not-ready. {Err}", remoteRef, agentName, me);
                        return WorktreePrepareResult.Conflict(worktreePath);
                    }
                }

                // 5) SUBMODULE: devono seguire il padre, non arrangiarsi.
                //
                // Un worktree fresco non li popola, e il 'reset --hard' del padre NON entra
                // dentro di loro: senza i passi qui sotto un agente si troverebbe il codice al
                // commit di un run precedente — o modificato da un altro agente — mentre la
                // documentazione e' a quello nuovo. Lavorerebbe su una realta' che non esiste.
                {
                    var problem = await SyncSubmodulesAsync(worktreePath, ct);
                    if (problem != null) return WorktreePrepareResult.Fail(problem);
                }

                _logger.LogInformation("[Worktree] preparato per '{Agent}': branch '{Branch}' da origin/{Base}", agentName, branch, resolvedBase);
                prepared = true;
                return WorktreePrepareResult.Ok(worktreePath);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                return WorktreePrepareResult.Fail(ex.Message);
            }
            finally
            {
                if (acquired != null && !prepared) _leases.TryRemove(acquired, out _);
                gate.Release();
            }
        }

        public async Task RemoveWorktreeAsync(string projectPath, string agentName, CancellationToken ct = default)
        {
            var name = ValidateAgentName(agentName);
            var gate = _repoGates.GetOrAdd(RepoKey(projectPath), _ => new SemaphoreSlim(1, 1));
            await gate.WaitAsync(ct);
            try
            {
                var slots = await ReadSlotsUnlockedAsync(projectPath, ct);
                var own = slots.FirstOrDefault(x => string.Equals(x.Agent, name, StringComparison.OrdinalIgnoreCase));
                // Nessun posto occupato da questo agente: non c'è niente da rimuovere. Con il pool
                // è la condizione normale — un agente che non lavora semplicemente non occupa nulla.
                if (own == null) return;
                await RemoveWorktreeUnlockedAsync(projectPath, name, own.Path, ct);
            }
            finally { gate.Release(); }
        }

        private async Task RemoveWorktreeUnlockedAsync(string projectPath, string agentName, string worktreePath, CancellationToken ct)
        {
            if (!Directory.Exists(worktreePath))
                return;

            // Progetto ancora presente → rimozione pulita via git (aggiorna .git/worktrees).
            if (Directory.Exists(projectPath))
            {
                ProcessCwd.LeaveIfInside(worktreePath, projectPath);
                var (code, _, err) = await GitAsync(projectPath, new[] { "worktree", "remove", "--force", worktreePath }, ct);
                await GitAsync(projectPath, new[] { "worktree", "prune" }, ct);
                if (code == 0)
                {
                    _logger.LogInformation("[Worktree] rimosso per '{Agent}': {Path}", agentName, worktreePath);
                    return;
                }
                _logger.LogWarning("[Worktree] 'git worktree remove' fallito per '{Agent}' ({Err}): elimino la cartella direttamente.", agentName, err);
            }

            // Progetto sparito o remove fallito: elimina la cartella best-effort.
            try { Directory.Delete(worktreePath, recursive: true); }
            catch (Exception ex) { _logger.LogWarning(ex, "[Worktree] eliminazione cartella '{Path}' fallita.", worktreePath); }
        }

        public async Task<HandoffPushResult> CommitAndPushBranchAsync(string projectPath, string agentName, string commitMessage, CancellationToken ct = default)
            => (await TryCommitAndPushBranchAsync(projectPath, agentName, commitMessage, ct))?.Pushed;

        public async Task<DeliveryAttempt> TryCommitAndPushBranchAsync(string projectPath, string agentName, string commitMessage, CancellationToken ct = default)
        {
            var worktreePath = await FindAgentWorktreeAsync(projectPath, agentName, ct);
            if (worktreePath == null || !Directory.Exists(worktreePath))
                return null;

            var gate = _repoGates.GetOrAdd(RepoKey(projectPath), _ => new SemaphoreSlim(1, 1));
            await gate.WaitAsync(ct);
            try
            {
                var identity = await AgentGitIdentityAsync(projectPath, agentName, ct);
                await GitAsync(worktreePath, new[] { "add", "-A" }, ct);

                // Distinguo "nulla in attesa di commit" (ok, si prosegue) da un commit FALLITO (index.lock,
                // hook, stato non risolto): non basta ignorare l'exit code, altrimenti pubblicheremmo
                // un branch SENZA il lavoro dell'agente (fallback silenzioso vietato, REGOLA #2).
                var (stc, statusOut, _) = await GitAsync(worktreePath, new[] { "status", "--porcelain" }, ct);
                if (stc == 0 && !string.IsNullOrWhiteSpace(statusOut))
                {
                    var msg = string.IsNullOrWhiteSpace(commitMessage) ? "agent deliverable" : commitMessage;
                    var (cc, _, ce) = await GitAsync(worktreePath, new[] { "commit", "-m", msg }, ct, identity);
                    if (cc != 0)
                    {
                        _logger.LogError("[Worktree] commit del deliverable di '{Agent}' FALLITO ({Err}): handoff NON pubblicato per non perdere il lavoro dell'agente.", agentName, Describe(cc, ce));
                        return new DeliveryAttempt { Error = MdExplorer.Features.Services.UiText.Say($"il commit del lavoro è fallito ({FirstLine(Describe(cc, ce))})", $"committing the work failed ({FirstLine(Describe(cc, ce))})"), WorktreePath = worktreePath };
                    }
                }

                var (bc, branchOut, _) = await GitAsync(worktreePath, new[] { "rev-parse", "--abbrev-ref", "HEAD" }, ct);
                var (hc, shaOut, _) = await GitAsync(worktreePath, new[] { "rev-parse", "HEAD" }, ct);
                if (bc != 0 || hc != 0)
                    return new DeliveryAttempt { Error = MdExplorer.Features.Services.UiText.Say("non riesco a leggere il ramo di lavoro dell'agente", "cannot read the agent's working branch"), WorktreePath = worktreePath };
                var branch = branchOut.Trim();
                var headSha = shaOut.Trim();
                if (string.IsNullOrWhiteSpace(branch) || branch == "HEAD")
                    return new DeliveryAttempt { NothingToDeliver = true, WorktreePath = worktreePath };   // detached: nessun branch d'attività in attesa di push

                // Un agente che ha solo letto o risposto non ha prodotto commit rispetto al default:
                // non c'è niente da pubblicare né da far rivedere. Pubblicare comunque un ramo
                // identico al default riempiva origin di rami vuoti e la UI di richieste senza file.
                // Se il confronto non è possibile (nessun origin/<default>) si prosegue come prima.
                var baseBranch = await TargetOfWorktreeAsync(worktreePath, ct);
                var (ac, aheadOut, _) = await GitAsync(worktreePath, new[] { "rev-list", "--count", $"origin/{baseBranch}..HEAD" }, ct);
                if (ac == 0 && int.TryParse(aheadOut.Trim(), out var ahead) && ahead == 0)
                {
                    _logger.LogInformation("[Worktree] '{Agent}': nessun commit rispetto a origin/{Base}, niente da pubblicare.", agentName, baseBranch);
                    return new DeliveryAttempt { NothingToDeliver = true, WorktreePath = worktreePath };
                }

                var published = branch;   // lo stesso nome in locale e su origin (16/12/2026)

                // Push per REFSPEC (PushAsync di LibGit2Sharp è upstream-only): pubblica il branch
                // locale sotto il nome parlante.
                var (pc, _, pe) = await GitAsync(worktreePath, new[] { "push", "origin", "--force-with-lease", branch + ":refs/heads/" + published }, ct);
                if (pc != 0)
                {
                    _logger.LogWarning("[Worktree] push del branch '{Branch}' per '{Agent}' fallito: {Err}", published, agentName, Describe(pc, pe));
                    return new DeliveryAttempt { Error = MdExplorer.Features.Services.UiText.Say($"il push del ramo '{published}' su origin è fallito ({FirstLine(Describe(pc, pe))})", $"pushing branch '{published}' to origin failed ({FirstLine(Describe(pc, pe))})"), WorktreePath = worktreePath };
                }

                _logger.LogInformation("[Worktree] deliverable di '{Agent}' pubblicato: {Branch}@{Sha} (locale: {Local})",
                    agentName, published, headSha, branch);

                // Il ref di handoff spedito al collega DEVE essere quello pubblicato: il locale
                // non esiste su origin, e il peer farebbe 'merge origin/<locale>' senza trovarlo.
                return new DeliveryAttempt
                {
                    Pushed = new HandoffPushResult { Branch = published, Base = baseBranch, LocalBranch = branch, HeadSha = headSha },
                    WorktreePath = worktreePath,
                };
            }
            finally { gate.Release(); }
        }

        /// <summary>
        /// File toccati dal lavoro dell'agente rispetto al punto in cui il ramo si e' separato
        /// dal default. E' lo stesso dato da cui si ricava l'etichetta del branch: qui serve
        /// all'umano per capire cosa sta autorizzando.
        /// </summary>
        public async Task<IReadOnlyList<ChangedFile>> ChangedFilesAsync(
            string projectPath, string agentName, CancellationToken ct = default)
        {
            var worktreePath = await FindAgentWorktreeAsync(projectPath, agentName, ct);
            if (worktreePath == null || !Directory.Exists(worktreePath)) return System.Array.Empty<ChangedFile>();

            try
            {
                var baseBranch = await TargetOfWorktreeAsync(worktreePath, ct);
                var (dc, dout, _) = await GitAsync(worktreePath,
                    new[] { "diff", "--name-status", $"origin/{baseBranch}...HEAD" }, ct);
                if (dc != 0) return System.Array.Empty<ChangedFile>();
                return AgentMergeRequestService.ParseNameStatus(dout);
            }
            catch (System.Exception ex)
            {
                _logger.LogWarning(ex, "[Worktree] elenco file toccati non calcolabile per '{Agent}'.", agentName);
                return System.Array.Empty<ChangedFile>();
            }
        }

        public async Task<bool> MergeBranchAsync(string projectPath, string sourceRef, string intoBranch, CancellationToken ct = default)
        {
            // ⚠️ Muta la working tree del repo (checkout + merge): metodo DORMIENTE in 7d, lo
            // innescherà 7g (gate del merge) con le sue guardie. Non è chiamato automaticamente ora.
            var gate = _repoGates.GetOrAdd(RepoKey(projectPath), _ => new SemaphoreSlim(1, 1));
            await gate.WaitAsync(ct);
            try
            {
                var (cc, _, ce) = await GitAsync(projectPath, new[] { "checkout", intoBranch }, ct);
                if (cc != 0) { _logger.LogWarning("[Worktree] merge: checkout '{Into}' fallito: {Err}", intoBranch, ce); return false; }
                var (mc, _, me) = await GitAsync(projectPath, new[] { "merge", sourceRef }, ct);
                if (mc != 0)
                {
                    await GitAsync(projectPath, new[] { "merge", "--abort" }, ct);
                    _logger.LogWarning("[Worktree] merge di '{Src}' in '{Into}' fallito: {Err}", sourceRef, intoBranch, me);
                    return false;
                }
                return true;
            }
            finally { gate.Release(); }
        }

        public async Task<DeliverableMerge> MergeDeliverableAsync(string projectPath, string agentName, string activityBranch, string commit, string intoBranch, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(activityBranch))
                return new DeliverableMerge(DeliverableMergeOutcome.Failed);
            if (string.IsNullOrWhiteSpace(intoBranch))
                throw new ArgumentException("Serve il ramo in cui fondere: quello del giro, o quello da cui il lavoro è partito.", nameof(intoBranch));
            var def = intoBranch.Trim();
            if (string.IsNullOrWhiteSpace(commit))
                throw new ArgumentException("Serve il commit approvato: si fonde la versione vista, non la testa del ramo.", nameof(commit));

            var worktreePath = await FindAgentWorktreeAsync(projectPath, agentName, ct);
            string temporary = null;
            if (worktreePath != null && AWindowWorksIn(worktreePath))
            {
                _logger.LogInformation("[Worktree] auto-merge di '{Branch}': una finestra lavora nella copia di '{Agent}' ({Path}), fondo in una copia temporanea.",
                    activityBranch, agentName, worktreePath);
                worktreePath = null;
            }
            if (worktreePath == null || !Directory.Exists(worktreePath))
            {
                // La scrivania dell'agente è stata riciclata: i posti sono pochi e gli agenti molti, e un agente che
                // ha consegnato non la tiene finché la persona non approva. Il suo lavoro però è un ramo, e per
                // fonderlo basta un posto qualunque: se ne apre uno temporaneo invece di perdere l'approvazione
                // (la richiesta risultava «fallita» e non si poteva ripetere).
                temporary = await CreateTemporaryMergeWorktreeAsync(projectPath, def, ct);
                if (temporary == null) return new DeliverableMerge(DeliverableMergeOutcome.Failed);
                worktreePath = temporary;
            }

            var gate = _repoGates.GetOrAdd(RepoKey(projectPath), _ => new SemaphoreSlim(1, 1));
            await gate.WaitAsync(ct);
            try
            {
                var (fc, _, _) = await GitAsync(worktreePath, new[] { "fetch", "origin" }, ct);
                if (fc != 0) return new DeliverableMerge(DeliverableMergeOutcome.Failed);

                // Si fonde la versione approvata, non quello che c'è sul ramo adesso: se l'agente ci ha scritto dopo, chi
                // approva non l'ha vista.
                var (hc, head, he) = await GitAsync(worktreePath, new[] { "rev-parse", "--verify", activityBranch + "^{commit}" }, ct);
                if (hc != 0) { _logger.LogWarning("[Worktree] auto-merge: ramo '{Branch}' non trovato: {Err}", activityBranch, he); return new DeliverableMerge(DeliverableMergeOutcome.Failed); }
                var (vc, seenOut, ve) = await GitAsync(worktreePath, new[] { "rev-parse", "--verify", commit + "^{commit}" }, ct);
                if (vc != 0) { _logger.LogWarning("[Worktree] auto-merge: commit approvato {Commit} non trovato: {Err}", commit, ve); return new DeliverableMerge(DeliverableMergeOutcome.Failed); }
                var seen = seenOut.Trim();
                if (head.Trim() != seen)
                {
                    _logger.LogWarning("[Worktree] auto-merge: '{Branch}' è a {Head}, non al commit approvato {Commit}: niente merge.", activityBranch, head.Trim(), seen);
                    return new DeliverableMerge(DeliverableMergeOutcome.Moved);
                }

                // Detached su origin/<destinazione>: evita "branch già checked-out" (il main è nel progetto umano).
                var (cc, _, ce) = await GitAsync(worktreePath, new[] { "checkout", "--detach", "origin/" + def }, ct);
                if (cc != 0) { _logger.LogWarning("[Worktree] auto-merge: checkout detached su origin/{Def} fallito: {Err}", def, ce); return new DeliverableMerge(DeliverableMergeOutcome.Failed); }

                // Il commit di merge lo firma chi approva: è la persona che fa entrare il lavoro dell'agente, e ne risponde.
                // --no-ff: anche quando il default non è avanzato l'approvazione resta scritta nella storia, con il suo nome.
                // I commit dell'agente restano suoi (autore), con il responsabile come committer.
                var (approverName, approverEmail) = await ResponsiblePersonAsync(projectPath, ct);
                var (mc, _, me) = await GitAsync(worktreePath, new[] { "merge", "--no-ff", "--no-edit", "-m",
                        $"Merge branch '{activityBranch}' ({seen}): lavoro di {agentName}, approvato", seen }, ct,
                    approverEmail != null ? AgentGitIdentity.EnvForPerson(approverName, approverEmail) : AgentGitIdentity.EnvFor(agentName));
                if (mc != 0)
                {
                    await GitAsync(worktreePath, new[] { "merge", "--abort" }, ct);
                    _logger.LogWarning("[Worktree] auto-merge di '{Branch}' in '{Def}' in conflitto: not-ready. {Err}", activityBranch, def, me);
                    return new DeliverableMerge(DeliverableMergeOutcome.Conflict);
                }
                var (rc, merged, re) = await GitAsync(worktreePath, new[] { "rev-parse", "HEAD" }, ct);
                if (rc != 0) { _logger.LogWarning("[Worktree] auto-merge: commit di merge illeggibile: {Err}", re); return new DeliverableMerge(DeliverableMergeOutcome.Failed); }

                // Push del merge sul default di origin (non-fast-forward → qualcun altro ha spinto: ritentabile).
                var (pc, _, pe) = await GitAsync(worktreePath, new[] { "push", "origin", "HEAD:refs/heads/" + def }, ct);
                if (pc != 0) { _logger.LogWarning("[Worktree] auto-merge: push di '{Def}' fallito (non-fast-forward?): {Err}", def, pe); return new DeliverableMerge(DeliverableMergeOutcome.Failed); }

                _logger.LogInformation("[Worktree] deliverable di '{Agent}' auto-merge in '{Def}' e push fatto.", agentName, def);
                return new DeliverableMerge(DeliverableMergeOutcome.Merged, merged.Trim());
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "[Worktree] auto-merge fallito per '{Agent}'", agentName);
                return new DeliverableMerge(DeliverableMergeOutcome.Failed);
            }
            finally
            {
                gate.Release();
                if (temporary != null) await RemoveTemporaryMergeWorktreeAsync(projectPath, temporary);
            }
        }

        public async Task<BranchMerge> MergeBranchOnOriginAsync(string projectPath, string source, string into, string message, CancellationToken ct = default)
        {
            string Say(string it, string en) => MdExplorer.Features.Services.UiText.Say(it, en);
            var (fc, _, fe) = await GitAsync(projectPath, new[] { "fetch", "--quiet", "origin",
                "+refs/heads/" + source + ":refs/remotes/origin/" + source, "+refs/heads/" + into + ":refs/remotes/origin/" + into }, ct);
            if (fc != 0) return new BranchMerge(DeliverableMergeOutcome.Failed, Error: Say($"i rami non si scaricano da origin: {fe.Trim()}", $"the branches cannot be downloaded from origin: {fe.Trim()}"));
            var temporary = await CreateTemporaryMergeWorktreeAsync(projectPath, into, ct);
            if (temporary == null) return new BranchMerge(DeliverableMergeOutcome.Failed, Error: Say("non riesco a preparare il posto per la fusione (il log dice perché).", "I cannot prepare the place for the merge (the log says why)."));
            var gate = _repoGates.GetOrAdd(RepoKey(projectPath), _ => new SemaphoreSlim(1, 1));
            await gate.WaitAsync(ct);
            try
            {
                var (name, email) = await ResponsiblePersonAsync(projectPath, ct);
                if (email == null) return new BranchMerge(DeliverableMergeOutcome.Failed, Error: Say("git non sa chi sei (user.email): impostalo, poi riprova.", "git does not know who you are (user.email): set it, then try again."));
                var (mc, _, me) = await GitAsync(temporary, new[] { "merge", "--no-ff", "--no-edit", "-m", message, "origin/" + source }, ct,
                    AgentGitIdentity.EnvForPerson(name, email));
                if (mc != 0)
                {
                    var (_, unmerged, _) = await GitAsync(temporary, new[] { "diff", "--name-only", "--diff-filter=U" }, ct);
                    await GitAsync(temporary, new[] { "merge", "--abort" }, ct);
                    var files = unmerged.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
                    _logger.LogWarning("[Worktree] fusione di '{Source}' in '{Into}' in conflitto: {Files}. {Err}", source, into, string.Join(", ", files), me);
                    return files.Count > 0
                        ? new BranchMerge(DeliverableMergeOutcome.Conflict, Conflicts: files)
                        : new BranchMerge(DeliverableMergeOutcome.Failed, Error: me.Trim());
                }
                var (rc, merged, _) = await GitAsync(temporary, new[] { "rev-parse", "HEAD" }, ct);
                if (rc != 0) return new BranchMerge(DeliverableMergeOutcome.Failed, Error: Say("il commit di fusione non si legge.", "the merge commit cannot be read."));
                var (pc, _, pe) = await GitAsync(temporary, new[] { "push", "origin", "HEAD:refs/heads/" + into }, ct);
                if (pc != 0)
                    return new BranchMerge(DeliverableMergeOutcome.Failed, Error: Say($"la fusione non si pubblica su «{into}» (qualcuno ha pubblicato nel frattempo? riprova): {pe.Trim()}",
                                                                                     $"the merge cannot be published on «{into}» (did someone publish meanwhile? try again): {pe.Trim()}"));
                await GitAsync(projectPath, new[] { "update-ref", "refs/remotes/origin/" + into, merged.Trim() }, ct);
                return new BranchMerge(DeliverableMergeOutcome.Merged, merged.Trim());
            }
            finally
            {
                gate.Release();
                await RemoveTemporaryMergeWorktreeAsync(projectPath, temporary);
            }
        }

        /// <summary>
        /// Un posto fuori dai posti degli agenti, solo per fondere un ramo. Non occupa nessuna scrivania (non può
        /// restare senza posto, né portarne via uno a un agente che lavora) e sparisce a merge finito.
        /// </summary>
        private async Task<string> CreateTemporaryMergeWorktreeAsync(string projectPath, string def, CancellationToken ct)
        {
            var path = Path.Combine(Path.GetTempPath(), "mde-merge-" + Guid.NewGuid().ToString("N"));
            try
            {
                var (c, _, e) = await GitAsync(projectPath, new[] { "worktree", "add", "--detach", path, "origin/" + def }, ct);
                if (c != 0)
                {
                    _logger.LogWarning("[Worktree] posto temporaneo per il merge non creato: {Err}", e);
                    return null;
                }
                return path;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "[Worktree] posto temporaneo per il merge non creato.");
                return null;
            }
        }

        private async Task RemoveTemporaryMergeWorktreeAsync(string projectPath, string path)
        {
            try
            {
                ProcessCwd.LeaveIfInside(path, projectPath);
                var (c, _, e) = await GitAsync(projectPath, new[] { "worktree", "remove", "--force", path }, CancellationToken.None);
                if (c != 0)
                {
                    _logger.LogWarning("[Worktree] 'worktree remove' del posto temporaneo fallito ({Err}): elimino la cartella.", e);
                    try { Directory.Delete(path, recursive: true); } catch (Exception) { /* best-effort */ }
                    await GitAsync(projectPath, new[] { "worktree", "prune" }, CancellationToken.None);
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "[Worktree] pulizia del posto temporaneo '{Path}' fallita.", path);
            }
        }

        public async Task DeleteBranchAsync(string projectPath, string branch, bool remoteToo, CancellationToken ct = default)
        {
            var gate = _repoGates.GetOrAdd(RepoKey(projectPath), _ => new SemaphoreSlim(1, 1));
            await gate.WaitAsync(ct);
            try
            {
                var (lc, _, le) = await GitAsync(projectPath, new[] { "branch", "-D", branch }, ct);
                if (lc != 0) _logger.LogWarning("[Worktree] cancellazione branch locale '{Branch}' fallita: {Err}", branch, le);
                if (remoteToo)
                {
                    var (rc, _, re) = await GitAsync(projectPath, new[] { "push", "origin", "--delete", branch }, ct);
                    if (rc != 0) _logger.LogWarning("[Worktree] cancellazione branch remoto '{Branch}' fallita: {Err}", branch, re);
                }
            }
            finally { gate.Release(); }
        }

        public async Task<IReadOnlyList<string>> ListMergedAgentBranchesAsync(string projectPath, string intoBranch, CancellationToken ct = default)
        {
            // Prima si guarda in locale se c'è almeno un ramo agent/*: senza, non c'è niente da pulire e
            // NON si va in rete. Il reaper chiama questo metodo per OGNI progetto della lista 60 s dopo
            // l'avvio, e ResolveDefaultBranchAsync, senza origin/HEAD, fa «git ls-remote»: su un remoto
            // privato senza accesso apriva il login di GitHub a ogni avvio (09/11/2026).
            var (lc, local, _) = await GitAsync(projectPath, new[] { "for-each-ref", "--format=%(refname:short)", "refs/heads/agent/" }, ct);
            if (lc != 0 || string.IsNullOrWhiteSpace(local)) return System.Array.Empty<string>();

            // Ogni ramo d'attività si confronta con il SUO ramo di destinazione (F0, 04/12/2026): il ramo del giro o quello
            // da cui il lavoro è partito. Il ramo predefinito si chiede solo per i rami nati prima, che non lo ricordano.
            // Solo il dato locale (origin/HEAD), mai la rete: senza, un ramo vecchio resta dov'è.
            string fallbackDefault = null; var fallbackRead = false;
            var result = new List<string>();
            foreach (var branch in local.Split('\n').Select(x => x.Trim()).Where(x => x.StartsWith("agent/", StringComparison.Ordinal)))
            {
                var into = !string.IsNullOrWhiteSpace(intoBranch) ? intoBranch.Trim() : await TargetBranchOfAsync(projectPath, branch, ct);
                if (into == null)
                {
                    if (!fallbackRead) { fallbackDefault = await LocalDefaultBranchAsync(projectPath, ct); fallbackRead = true; }
                    if (fallbackDefault == null) continue;
                    into = fallbackDefault;
                }
                // Il ramo di destinazione com'è su origin: è lì che l'autorizzazione fonde e pubblica, mentre quello in casa può
                // essere indietro. Senza origin (un repository mai pubblicato), quello in casa.
                var (hc, _, _) = await GitAsync(projectPath, new[] { "rev-parse", "--verify", "--quiet", "refs/remotes/origin/" + into }, ct);
                var target = hc == 0 ? "origin/" + into : into;
                var (ac, _, _) = await GitAsync(projectPath, new[] { "merge-base", "--is-ancestor", branch, target }, ct);
                if (ac == 0) result.Add(branch);
            }
            return result;
        }

        public async Task<IReadOnlyList<string>> GetDirtySubmodulesAsync(string worktreePath, CancellationToken ct = default)
        {
            var submodulePaths = ReadSubmodulePaths(worktreePath);
            if (submodulePaths.Count == 0)
                return System.Array.Empty<string>();

            var (code, outp, _) = await GitAsync(worktreePath, new[] { "status", "--porcelain", "--ignore-submodules=none" }, ct);
            if (code != 0)
                return System.Array.Empty<string>();

            var dirty = new List<string>();
            foreach (var raw in outp.Split('\n'))
            {
                if (raw.Length < 4) continue;
                var status = raw.Substring(0, 2);
                if (status == "  ") continue;                 // pulito
                var path = GitPaths.Unquote(raw.Substring(3)); // porcelain: 2 char stato + spazio + path
                var slash = path.IndexOf(" -> ", System.StringComparison.Ordinal);
                if (slash >= 0) path = path.Substring(slash + 4);   // rename: prendi la destinazione
                path = path.TrimEnd('/');
                if (submodulePaths.Contains(path) && !dirty.Contains(path))
                    dirty.Add(path);
            }
            return dirty;
        }

        /// <summary>Legge i path dei submodule dal <c>.gitmodules</c> del worktree (normalizzati a '/').</summary>
        private static HashSet<string> ReadSubmodulePaths(string worktreePath)
        {
            var set = new HashSet<string>(System.StringComparer.Ordinal);
            var gm = Path.Combine(worktreePath, ".gitmodules");
            if (!File.Exists(gm)) return set;
            try
            {
                foreach (var line in File.ReadAllLines(gm))
                {
                    var t = line.Trim();
                    if (!t.StartsWith("path", System.StringComparison.OrdinalIgnoreCase)) continue;
                    var eq = t.IndexOf('=');
                    if (eq < 0) continue;
                    var p = t.Substring(eq + 1).Trim().Replace('\\', '/').TrimEnd('/');
                    if (p.Length > 0) set.Add(p);
                }
            }
            catch { /* best-effort */ }
            return set;
        }

        /// <summary>Il ramo predefinito come lo sa il repository in casa (<c>origin/HEAD</c>), senza andare in rete; null se non lo sa.</summary>
        private async Task<string> LocalDefaultBranchAsync(string worktreePath, CancellationToken ct)
        {
            var (code, outp, _) = await GitAsync(worktreePath, new[] { "symbolic-ref", "--short", "refs/remotes/origin/HEAD" }, ct);
            if (code != 0 || string.IsNullOrWhiteSpace(outp)) return null;
            var name = outp.Trim();
            var slash = name.IndexOf('/');
            return slash >= 0 ? name.Substring(slash + 1) : name;   // "origin/main" → "main"
        }

        /// <summary>
        /// Il ramo predefinito del repository: dal 04/12/2026 serve solo al lavoro nato prima, che non ricorda il suo ramo di
        /// destinazione. Se non si trova si dice, non si suppone «main».
        /// </summary>
        private async Task<string> ResolveDefaultBranchAsync(string worktreePath, CancellationToken ct)
        {
            var known = await LocalDefaultBranchAsync(worktreePath, ct);
            if (known != null) return known;
            // Un repository creato con «git init» + «remote add» non ha origin/HEAD: lo dice il remoto stesso.
            var (lc, ls, _) = await GitAsync(worktreePath, new[] { "ls-remote", "--symref", "origin", "HEAD" }, ct);
            if (lc == 0)
            {
                var line = (ls ?? string.Empty).Split('\n').FirstOrDefault(l => l.StartsWith("ref: refs/heads/", StringComparison.Ordinal));
                if (line != null) return line.Substring("ref: refs/heads/".Length).Split('\t')[0].Trim();
            }
            throw new InvalidOperationException(MdExplorer.Features.Services.UiText.Say(
                "Non trovo il ramo predefinito di origin, dove entrava il lavoro nato prima del 04/12/2026. Controlla che origin risponda e riprova.",
                "I cannot find origin's default branch, where work born before 04/12/2026 used to go. Check that origin answers and try again."));
        }

        private static string RepoKey(string projectPath) => Helper.HGetHashString(projectPath ?? string.Empty);

        /// <summary>
        /// Solo la prima riga di un messaggio di git: all'umano basta il motivo, non l'elenco dei ref
        /// respinti e i percorsi interni che seguono.
        /// </summary>
        private static string FirstLine(string text)
            => (text ?? string.Empty).Split('\n', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.Trim() ?? string.Empty;

        private static string Describe(int code, string stderr)
            => code == GitNotFoundExit ? "git non trovato nel PATH"
             : code == GitBadWorkingDirExit ? stderr
             : code == GitTimeoutExit ? "timeout"
             : $"exit {code}: {stderr?.Trim()}";

        /// <summary>
        /// Esegue git nativo (LibGit2Sharp non fa worktree). Gli argomenti passano come
        /// <see cref="ProcessStartInfo.ArgumentList"/>: ogni token è un argv <b>letterale</b>, quindi
        /// nessun quoting e <b>nessuna injection</b> possibile (anche da ref/branch controllati da
        /// una città peer). <c>GIT_TERMINAL_PROMPT=0</c> = fail-fast senza hang.
        /// </summary>
        private async Task<(int ExitCode, string Stdout, string Stderr)> GitAsync(
            string workingDirectory, string[] args, CancellationToken ct,
            IReadOnlyDictionary<string, string> extraEnv = null)
        {
            var pretty = string.Join(" ", args);
            _logger.LogDebug("[Worktree] git -C {Dir}: git {Args}", workingDirectory, pretty);
            var caller = GitNetworkLog.Caller(args);
            var clock = Stopwatch.StartNew();
            var process = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = "git",
                    WorkingDirectory = workingDirectory,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    // git scrive in UTF-8. Senza dirlo, su Windows l'output viene letto con la codifica della console e le
                    // lettere accentate di un documento («è», «à») arrivano come «Ã¨», «Ã »: su Linux non si vede, lì il default è UTF-8.
                    StandardOutputEncoding = System.Text.Encoding.UTF8,
                    StandardErrorEncoding = System.Text.Encoding.UTF8,
                    RedirectStandardError = true,
                    CreateNoWindow = true,
                }
            };
            // N2 (QA 07/11): i nomi con lettere accentate in chiaro, non in ottale fra virgolette.
            foreach (var a in GitPaths.QuotePathOff)
                process.StartInfo.ArgumentList.Add(a);
            foreach (var a in args)
                process.StartInfo.ArgumentList.Add(a);
            process.StartInfo.EnvironmentVariables["GIT_TERMINAL_PROMPT"] = "0";
            if (extraEnv != null)
                foreach (var kv in extraEnv)
                    process.StartInfo.EnvironmentVariables[kv.Key] = kv.Value;

            try { process.Start(); }
            catch (System.ComponentModel.Win32Exception ex)
            {
                // Win32Exception(2) = "file o directory inesistente", e copre DUE casi diversi:
                // git assente, oppure la cartella di lavoro sparita. Raccontarne uno solo manda
                // a cercare la cosa sbagliata — successo dal vivo: "git non trovato nel PATH"
                // con git regolarmente installato e un progetto cancellato dal disco.
                if (!Directory.Exists(workingDirectory))
                {
                    _logger.LogError("[Worktree] cartella di lavoro inesistente: {Dir}", workingDirectory);
                    return (GitBadWorkingDirExit, string.Empty, $"cartella di lavoro inesistente: {workingDirectory}");
                }
                _logger.LogError(ex, "[Worktree] git non trovato nel PATH");
                return (GitNotFoundExit, string.Empty, ex.Message);
            }

            // Leggere PRIMA di attendere: leggere dopo WaitForExit può deadlockare col buffer pieno.
            var stdoutTask = process.StandardOutput.ReadToEndAsync();
            var stderrTask = process.StandardError.ReadToEndAsync();
            var completed = await Task.Run(() => process.WaitForExit(DefaultTimeoutMs), ct);
            if (!completed)
            {
                try { process.Kill(true); } catch { }
                _logger.LogError("[Worktree] git {Args} in timeout ({Ms}ms)", pretty, DefaultTimeoutMs);
                GitNetworkLog.Done(caller, workingDirectory, args, GitTimeoutExit, "timeout", clock.Elapsed);
                return (GitTimeoutExit, string.Empty, "timeout");
            }

            var (stdout, stderr) = (await stdoutTask, await stderrTask);
            GitNetworkLog.Done(caller, workingDirectory, args, process.ExitCode, stderr, clock.Elapsed);
            return (process.ExitCode, stdout, stderr);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            foreach (var g in _repoGates.Values)
                g.Dispose();
            _repoGates.Clear();
        }
    }
}
