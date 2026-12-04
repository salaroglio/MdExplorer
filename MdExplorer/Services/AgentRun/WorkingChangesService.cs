using System;
using MdExplorer.Features.Services;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MdExplorer.Services.Git;
using Microsoft.Extensions.Logging;

namespace MdExplorer.Services.AgentRun
{
    /// <summary>Di chi è il lavoro che si sta guardando.</summary>
    public enum ChangesContextKind
    {
        /// <summary>Il tuo: la working tree del progetto.</summary>
        User,
        /// <summary>Di un agente: il posto di lavoro dov'è in checkout il suo branch.</summary>
        Agent,
    }

    /// <summary>Un file diverso rispetto al ramo di partenza, e in che modo.</summary>
    public sealed class WorkingChange
    {
        /// <summary><c>added</c> | <c>modified</c> | <c>deleted</c> | <c>renamed</c> | <c>untracked</c>.</summary>
        public string Change { get; init; }
        /// <summary>Percorso relativo alla radice del contesto (progetto o posto di lavoro).</summary>
        public string Path { get; init; }
        /// <summary>Da dove veniva, sui rinominati.</summary>
        public string OldPath { get; init; }
    }

    /// <summary>
    /// Un <b>repository</b> dentro il contesto: il progetto stesso, oppure uno dei suoi submodule.
    /// <para>
    /// È l'unità di cui si parla, perché è l'unità in cui si <b>committa</b>. Prima la vista aveva
    /// un solo <c>Branch</c> e una sola lista di file: una forma che può rappresentare un
    /// repository solo, e infatti i submodule finivano nella lista dei file — l'unico posto
    /// rimasto — comparendo come cartelle travestite da documenti.
    /// </para>
    /// </summary>
    public sealed class RepoChanges
    {
        /// <summary>Vuoto per la radice; per i submodule il percorso relativo ad essa.</summary>
        public string Path { get; init; }
        /// <summary>Come chiamarlo in interfaccia: il nome della cartella del progetto, o il path del submodule.</summary>
        public string Label { get; init; }
        /// <summary>0 = radice, 1 = submodule, 2 = submodule dentro un submodule. Solo per il rientro visivo.</summary>
        public int Depth { get; init; }

        /// <summary>Ramo su cui si lavora qui. <c>null</c> se <see cref="Detached"/>.</summary>
        public string Branch { get; init; }
        /// <summary>HEAD staccato: un commit fatto qui resterebbe orfano.</summary>
        public bool Detached { get; init; }
        /// <summary>Ramo remoto di riferimento. <c>null</c> = nessun upstream configurato.</summary>
        public string Upstream { get; init; }
        /// <summary>Ramo di partenza rispetto al quale è calcolata la differenza.</summary>
        public string BaseBranch { get; init; }
        /// <summary>Commit avanti rispetto all'upstream: quanto c'è in attesa di push.</summary>
        public int Ahead { get; init; }
        /// <summary>Commit indietro rispetto all'upstream: quanto c'è da tirare giù.</summary>
        public int Behind { get; init; }

        /// <summary>Commit locali che il ramo di riferimento non ha ancora: in attesa di push.</summary>
        public IReadOnlyList<WorkingChange> Unpushed { get; init; } = Array.Empty<WorkingChange>();

        /// <summary>
        /// Solo cio' che <c>git status</c> vede: <b>in attesa di commit</b>. <see cref="Files"/> contiene anche i
        /// commit non ancora pubblicati (il lavoro rispetto al ramo di riferimento, che serve alla
        /// revisione): usato per «in attesa di commit» faceva restare accesi, dopo un commit, i file appena
        /// salvati, e il push li annunciava come «rimasti indietro» (visto il 29/09/2026).
        /// </summary>
        public IReadOnlyList<WorkingChange> Uncommitted { get; init; } = Array.Empty<WorkingChange>();

        /// <summary>
        /// Cio' che il ramo di riferimento ha e tu no: <b>da scaricare</b>. Non e' lavoro tuo e
        /// non va committato — sta in un elenco a parte apposta perche' non si confonda.
        /// </summary>
        public IReadOnlyList<WorkingChange> Incoming { get; init; } = Array.Empty<WorkingChange>();

        /// <summary>
        /// Il padre registra per questo submodule un commit diverso da quello in checkout, e non è
        /// ancora committato nel padre. È una modifica <b>del padre</b>, non di questo repository:
        /// per questo sta qui come segnale e non fra i suoi file.
        /// </summary>
        public bool PointerMoved { get; init; }

        /// <summary>
        /// Submodule dichiarato ma mai popolato (prefisso <c>-</c> di <c>git submodule status</c>).
        /// Invisibile a <c>git status</c>: senza questo campo sembrerebbe pulito.
        /// </summary>
        public bool NotInitialized { get; init; }

        /// <summary>
        /// Il commit che <b>il progetto registra</b> per questo submodule <b>non risulta su nessun
        /// remoto</b>. È il segnale del disastro: pubblicando il progetto adesso, chi clona
        /// troverebbe un riferimento a un commit che non esiste per lui.
        /// <para>
        /// Non coincide con <see cref="Ahead"/>: con HEAD staccato <c>Ahead</c> vale 0 — non c'è un
        /// ramo di cui essere avanti — eppure il commit può benissimo non essere pubblicato.
        /// Verificato con un test, che senza questo campo passava a torto.
        /// </para>
        /// </summary>
        public bool RecordedCommitUnpublished { get; init; }

        /// <summary>Perché non si è potuto stabilire <see cref="RecordedCommitUnpublished"/>. <c>null</c> = si è stabilito.</summary>
        public string RecordedCommitUnknown { get; init; }

        public IReadOnlyList<WorkingChange> Files { get; init; }

        /// <summary>Il commit che il repository contenitore registra per questo submodule. <c>null</c> sulla radice.</summary>
        public string RecordedCommit { get; init; }
        /// <summary>Il commit in checkout qui.</summary>
        public string HeadCommit { get; init; }
        /// <summary>
        /// Dove sta il commit in checkout rispetto a quello registrato: <c>same</c>, <c>ahead</c>
        /// (versione nuova da registrare), <c>behind</c> (va allineato), <c>diverged</c>,
        /// <c>unknown</c> (il registrato non è ancora stato scaricato). <c>null</c> sulla radice.
        /// <para>
        /// <see cref="PointerMoved"/> da solo non basta: git usa la stessa sigla nei due versi, e
        /// committare il progetto con un submodule più indietro registra la versione vecchia.
        /// </para>
        /// </summary>
        public string Relation { get; init; }

        /// <summary>
        /// I submodule di questo repository che hanno una versione nuova <b>da registrare qui</b>
        /// con un commit: è lavoro di questo repository, non del submodule.
        /// </summary>
        public IReadOnlyList<string> PointersToRegister { get; init; } = Array.Empty<string>();

        /// <summary>Un'unione rimasta a metà dopo uno scaricamento.</summary>
        public bool MergeInProgress { get; init; }
        /// <summary>I percorsi in conflitto dell'unione in corso.</summary>
        public IReadOnlyList<string> Conflicts { get; init; } = Array.Empty<string>();

        /// <summary>
        /// Con HEAD staccato: il ramo su cui «Aggiorna all'ultima» rimetterebbe questo submodule.
        /// <c>null</c> = non c'è un ramo su cui tornare senza perdere di vista il commit in checkout.
        /// </summary>
        public string DetachedTarget { get; init; }

        /// <summary>Perché l'ultima interrogazione del remoto non è riuscita. <c>null</c> = è riuscita, o non c'è stata.</summary>
        public string RemoteProblem { get; init; }

        /// <summary>Perché da qui non si può pubblicare. <c>null</c> = si può.</summary>
        public string PushBlocker { get; init; }
        /// <summary>Perché qui non si può scaricare dal remoto. <c>null</c> = si può.</summary>
        public string PullBlocker { get; init; }
        /// <summary>Perché questo submodule non si può allineare alla versione registrata. <c>null</c> = si può.</summary>
        public string AlignBlocker { get; init; }

        /// <summary>
        /// Perché qui non si può committare. <c>null</c> = si può. Il pulsante si disabilita
        /// sempre <b>con questo motivo scritto</b>: mai spento in silenzio.
        /// </summary>
        public string CommitBlocker { get; init; }

        /// <summary>
        /// Perché pushare <b>questo</b> repository romperebbe qualcosa per gli altri. Vuoto = niente
        /// da segnalare.
        /// </summary>
        public IReadOnlyList<string> PushWarnings { get; init; }
    }

    public sealed class WorkingChangesView
    {
        public string ContextKind { get; init; }
        /// <summary>Come si chiama il contesto in interfaccia: "Il tuo lavoro" o il nome dell'agente.</summary>
        public string ContextLabel { get; init; }
        /// <summary>Radice sul filesystem: il progetto, o il posto di lavoro dell'agente.</summary>
        public string RootPath { get; init; }
        /// <summary>Ramo su cui si sta lavorando qui.</summary>
        public string Branch { get; init; }
        /// <summary>Ramo di partenza rispetto al quale è calcolata la differenza.</summary>
        public string BaseBranch { get; init; }

        /// <summary>
        /// I repository del contesto: <c>Repos[0]</c> è <b>sempre</b> la radice, poi i submodule
        /// in ordine di percorso.
        /// </summary>
        public IReadOnlyList<RepoChanges> Repos { get; init; }


        /// <summary>Vero se non c'è git: l'interfaccia deve dirlo, non mostrare "nessuna modifica".</summary>
        public bool NotAGitRepository { get; init; }
        /// <summary>Motivo per cui la lettura non è riuscita. <c>null</c> = è andata.</summary>
        public string Problem { get; init; }
    }

    /// <summary>Le due versioni di un file a confronto nel tab delle differenze.</summary>
    public sealed class DocumentVersions
    {
        /// <summary>La cartella del contesto: il progetto, o la copia di lavoro dell'agente.</summary>
        public string Root { get; set; }
        public string FullPath { get; set; }
        /// <summary>Il percorso del file dalla <see cref="Root"/>, con «/» (dentro un submodule comprende il suo percorso).</summary>
        public string RelativeToRoot { get; set; }
        /// <summary>Il riferimento del confronto (es. <c>origin/main</c>); null = l'indice del repository.</summary>
        public string BaseRef { get; set; }
        public string OldText { get; set; }
        public string NewText { get; set; }
    }

    public interface IWorkingChangesService
    {
        /// <summary>
        /// Cosa è cambiato nel contesto indicato rispetto al ramo di partenza.
        /// <paramref name="agentName"/> <c>null</c> = il lavoro dell'utente nel progetto.
        /// </summary>
        Task<WorkingChangesView> GetAsync(string projectPath, string agentName, CancellationToken ct = default);

        /// <summary>
        /// Differenza testuale di un singolo file, in formato unified diff.
        /// <paramref name="repoPath"/> <c>null</c> o vuoto = la radice; altrimenti il percorso del
        /// submodule, e <paramref name="relativePath"/> è relativo a <b>quello</b>.
        /// </summary>
        /// <param name="oldPath">
        /// Percorso precedente, quando il file e' stato rinominato. Serve perche' git riconosca
        /// la rinomina: con un percorso solo la vede come un file nuovo.
        /// </param>
        Task<string> DiffAsync(string projectPath, string agentName, string relativePath,
            string repoPath = null, string oldPath = null, CancellationToken ct = default);

        /// <summary>
        /// Le due versioni di un file come testo: quella del riferimento con cui <see cref="DiffAsync"/> confronta
        /// (null se lì il file non c'è: aggiunto) e quella nella cartella di lavoro (null se non c'è più: tolto).
        /// Stessi parametri e stesso riferimento di <see cref="DiffAsync"/>: le due viste parlano dello stesso confronto.
        /// </summary>
        Task<DocumentVersions> ReadVersionsAsync(string projectPath, string agentName, string relativePath,
            string repoPath = null, string oldPath = null, CancellationToken ct = default);

        /// <summary>
        /// Butta via le modifiche a un singolo file, riportandolo com'era sul ramo di partenza
        /// (o eliminandolo, se non esisteva). Irreversibile: nessun commit lo trattiene.
        /// </summary>
        /// <summary>
        /// «Scarta» (N3 della valutazione del 07/11). Il tuo lavoro: butta solo le modifiche non ancora in un commit, e il file torna al
        /// tuo ultimo commit (HEAD); i commit, anche non pubblicati, non si toccano. Il lavoro di un agente (revisione): il file torna
        /// com'era dove il suo ramo è nato, anche se l'agente l'aveva già committato, con un commit nel suo ramo, così la richiesta di
        /// unione non lo porta più. <paramref name="oldPath"/>: il nome di prima, per un file rinominato.
        /// </summary>
        Task<string> DiscardAsync(string projectPath, string agentName, string relativePath,
            string repoPath = null, CancellationToken ct = default, string oldPath = null);
    }

    /// <summary>
    /// La vista delle differenze, letta da <b>git</b>.
    /// <para>
    /// Git è la fonte di verità e interrogarlo costa poco. Il FileSystemWatcher sarebbe una
    /// seconda fonte, più rumorosa, destinata prima o poi a dire qualcosa di diverso — e a quel
    /// punto non si saprebbe a chi credere. Il prezzo, dichiarato: modificando un file con un
    /// editor esterno la vista non se ne accorge da sola, si aggiorna all'apertura, col pulsante
    /// rinfresca e dopo ogni azione.
    /// </para>
    /// <para>
    /// La domanda è la stessa nei due contesti — «cosa è cambiato qui rispetto al ramo
    /// principale» — e per questo la risposta arriva da un solo confronto, che comprende sia ciò
    /// che è già stato committato sia ciò che è ancora da salvare. Un agente che ha consegnato e
    /// una persona che sta scrivendo si guardano nello stesso modo.
    /// </para>
    /// </summary>
    public sealed class WorkingChangesService : IWorkingChangesService
    {
        private readonly INativeGitRunner _git;
        private readonly IAgentWorktreeManager _worktree;
        private readonly IAgentMergeRequestService _requests;
        private readonly IRepoWorkflowGuard _guard;
        private readonly IRepoRemoteState _remotes;
        private readonly ILogger<WorkingChangesService> _logger;

        public WorkingChangesService(
            INativeGitRunner git,
            IAgentWorktreeManager worktree,
            IAgentMergeRequestService requests,
            IRepoWorkflowGuard guard,
            IRepoRemoteState remotes,
            ILogger<WorkingChangesService> logger)
        {
            _git = git;
            _worktree = worktree;
            _requests = requests;
            _guard = guard;
            _remotes = remotes;
            _logger = logger;
        }

        private static string AgentDeskPullBlocker => MdExplorer.Features.Services.UiText.Say("Nel posto di lavoro di un agente gli scaricamenti li decide il run, non si fanno da qui.", "In an agent's workplace the run decides the pulls: they are not done from here.");

        public async Task<WorkingChangesView> GetAsync(string projectPath, string agentName, CancellationToken ct = default)
        {
            var (root, label, kind, problem) = await ResolveContextAsync(projectPath, agentName, ct);
            if (problem != null)
                return new WorkingChangesView
                {
                    ContextKind = kind.ToString().ToLowerInvariant(), ContextLabel = label, Problem = problem,
                    Repos = Array.Empty<RepoChanges>(),
                };

            // Un '.git' nella cartella risponde da solo; si chiede a git solo quando non c'è (cartella
            // dentro un repository più grande, oppure nessun repository).
            var hasOwnGit = Directory.Exists(Path.Combine(root, ".git")) || File.Exists(Path.Combine(root, ".git"));
            if (!hasOwnGit && !(await _git.RunAsync(root, new[] { "rev-parse", "--is-inside-work-tree" }, ct)).Ok)
            {
                return new WorkingChangesView
                {
                    ContextKind = kind.ToString().ToLowerInvariant(),
                    ContextLabel = label,
                    RootPath = root,
                    NotAGitRepository = true,
                    Repos = Array.Empty<RepoChanges>(),
                };
            }

            // Chi esiste lo dice 'submodule status', MAI 'status': un submodule dichiarato ma non
            // popolato non produce nemmeno una riga di 'status' (verificato in F0), quindi
            // partendo da li' sparirebbe dalla vista invece di comparire come "non popolato".
            var subs = await ReadSubmodulesAsync(root, ct);
            var subPaths = new HashSet<string>(subs.Select(s => s.Path), StringComparer.OrdinalIgnoreCase);

            // Di quali il padre registra un commit diverso da quello in checkout: e' una modifica
            // DEL PADRE, che si committa nel padre — non del submodule.
            var rootStatus = await ReadStatusAsync(root, ct);
            var moved = rootStatus.MovedPointers;

            // Le versioni di ogni submodule viste dal repository che lo contiene. Si leggono PRIMA
            // di costruire le righe: una riga deve sapere dei suoi figli (cosa c'e' da registrare,
            // cosa blocca il commit), e i campi sono init-only.
            var entries = subs.OrderBy(x => x.Path, StringComparer.OrdinalIgnoreCase).ToList();
            var pointers = new Dictionary<string, SubmodulePointer>(StringComparer.OrdinalIgnoreCase);
            foreach (var s in entries)
            {
                if (s.NotInitialized) continue;
                var dir = DirOf(root, s.Path);
                if (!Directory.Exists(dir)) continue;
                var (parentPath, relative) = ParentOf(s.Path, subPaths);
                pointers[s.Path] = await _guard.ReadPointerAsync(DirOf(root, parentPath), relative, dir, ct);
            }

            var agentDesk = kind == ChangesContextKind.Agent;

            // I submodule PRIMA della radice, e i piu' profondi prima dei loro contenitori: gli
            // avvisi e i blocchi di un repository si calcolano da come stanno i suoi figli.
            var built = new Dictionary<string, RepoChanges>(StringComparer.OrdinalIgnoreCase);
            foreach (var s in entries.OrderByDescending(x => x.Path.Count(c => c == '/')))
            {
                var depth = 1 + subs.Count(o => !ReferenceEquals(o, s) &&
                                                s.Path.StartsWith(o.Path + "/", StringComparison.OrdinalIgnoreCase));

                if (s.NotInitialized)
                {
                    // Dichiarato e mai popolato: non e' pulito e non e' un errore. «Allinea» lo
                    // scarica, quindi e' una condizione risolvibile.
                    built[s.Path] = new RepoChanges
                    {
                        Path = s.Path, Label = s.Path, Depth = depth,
                        NotInitialized = true,
                        PointerMoved = moved.Contains(s.Path),
                        Files = Array.Empty<WorkingChange>(),
                        PushWarnings = Array.Empty<string>(),
                        CommitBlocker = MdExplorer.Features.Services.UiText.Say("Submodule non popolato: non c'è niente da mettere in un commit finché non viene scaricato.", "Submodule not populated: there is nothing to commit until it is pulled."),
                        PushBlocker = MdExplorer.Features.Services.UiText.Say("Submodule non popolato: non c'è niente da pubblicare.", "Submodule not populated: there is nothing to push."),
                        PullBlocker = MdExplorer.Features.Services.UiText.Say("Submodule non popolato: prima va scaricato con «Allinea».", "Submodule not populated: first pull it with «Align»."),
                        AlignBlocker = agentDesk ? AgentDeskPullBlocker : null,
                    };
                    continue;
                }

                var dir = DirOf(root, s.Path);
                if (!Directory.Exists(dir))
                {
                    built[s.Path] = new RepoChanges
                    {
                        Path = s.Path, Label = s.Path, Depth = depth,
                        NotInitialized = true,
                        Files = Array.Empty<WorkingChange>(),
                        PushWarnings = Array.Empty<string>(),
                        CommitBlocker = MdExplorer.Features.Services.UiText.Say($"La cartella '{s.Path}' non esiste sul disco.", $"The folder '{s.Path}' does not exist on disk."),
                        PushBlocker = MdExplorer.Features.Services.UiText.Say($"La cartella '{s.Path}' non esiste sul disco.", $"The folder '{s.Path}' does not exist on disk."),
                        PullBlocker = MdExplorer.Features.Services.UiText.Say($"La cartella '{s.Path}' non esiste sul disco.", $"The folder '{s.Path}' does not exist on disk."),
                        AlignBlocker = agentDesk ? AgentDeskPullBlocker : null,
                    };
                    continue;
                }

                pointers.TryGetValue(s.Path, out var pointer);
                var (unpublished, unknown) = await IsRecordedCommitUnpublishedAsync(dir, s.Path, pointer?.Recorded, ct);
                var children = ChildrenOf(s.Path, entries, subPaths).Select(c => built[c]).ToList();
                built[s.Path] = await ReadRepoAsync(dir, s.Path, s.Path, depth, null, moved.Contains(s.Path),
                                                    Array.Empty<string>(), unpublished, unknown, pointer, children, agentDesk, ct);
            }

            var subRepos = entries.Select(s => built[s.Path]).ToList();
            var rootChildren = ChildrenOf(string.Empty, entries, subPaths).Select(c => built[c]).ToList();

            var repos = new List<RepoChanges>
            {
                await ReadRepoAsync(root, string.Empty,
                                    Path.GetFileName(root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)),
                                    0, subPaths, false, PushWarningsForRoot(subRepos), false, null, null, rootChildren, agentDesk, ct, rootStatus),
            };
            repos.AddRange(subRepos);

            var rootRepo = repos[0];
            return new WorkingChangesView
            {
                ContextKind = kind.ToString().ToLowerInvariant(),
                ContextLabel = label,
                RootPath = root,
                Branch = rootRepo.Branch,
                BaseBranch = rootRepo.BaseBranch,
                Repos = repos,
            };
        }

        /// <summary>
        /// Legge un repository: dove sta il suo ramo, e cosa e' diverso qui dentro.
        /// <paramref name="excludePaths"/> toglie dai file i percorsi che sono submodule — senza,
        /// una cartella comparirebbe travestita da documento, che e' il difetto da cui si parte.
        /// </summary>
        private async Task<RepoChanges> ReadRepoAsync(
            string dir, string relativePath, string label, int depth,
            ISet<string> excludePaths, bool pointerMoved, IReadOnlyList<string> pushWarnings,
            bool recordedCommitUnpublished, string recordedCommitUnknown,
            SubmodulePointer pointer, IReadOnlyList<RepoChanges> children, bool agentDesk, CancellationToken ct,
            RepoStatus status = null)
        {
            // UNA lettura di 'git status' per repository: ramo, upstream, avanti/indietro e i file non
            // salvati stanno tutti lì. Prima erano tre 'status' e un 'rev-parse @{upstream}'.
            status ??= await ReadStatusAsync(dir, ct);
            var (branch, detached, upstream, ahead, behind) = (status.Branch, status.Detached, status.Upstream, status.Ahead, status.Behind);
            // Lo stesso upstream che direbbe 'rev-parse @{upstream}', quando esiste davvero (git ne conta
            // avanti/indietro); altrimenti si chiede come prima, col ripiego sul ramo predefinito.
            var baseRef = status.UpstreamExists ? status.Upstream : await ResolveBaseRefAsync(dir, ct);
            // Avanti di 0 = nessun commit locale che la base non abbia: il confronto sarebbe vuoto. Idem indietro.
            var nothingAhead = status.UpstreamExists && status.Ahead == 0;
            var nothingBehind = status.UpstreamExists && status.Behind == 0;

            // La scrivania di un agente: il ramo locale segue il ramo di base, quindi «avanti rispetto all'upstream»
            // conterebbe per sempre anche il lavoro già consegnato. Da pubblicare è ciò che manca al ramo PUBBLICATO.
            if (agentDesk && depth == 0 && !string.IsNullOrEmpty(branch))
            {
                try { ahead = await _worktree.UnpublishedCommitsAsync(dir, _requests.PublishedBranchOf(branch), ct); }
                catch (InvalidOperationException ex) { _logger.LogDebug("[Changes] commit non pubblicati di '{Dir}' non contati: {Why}", dir, ex.Message); }
            }

            var merge = await _guard.ReadMergeAsync(dir, ct);

            // Con HEAD staccato non c'e' un ramo di cui essere indietro: si guarda il ramo su cui
            // «Aggiorna all'ultima» rimetterebbe il submodule, se ce n'e' uno.
            string detachedTarget = null;
            if (detached && depth > 0)
            {
                detachedTarget = await _guard.DetachedTargetAsync(dir, ct);
                if (detachedTarget != null)
                {
                    var count = await _git.RunAsync(dir, new[] { "rev-list", "--count", $"HEAD..origin/{detachedTarget}" }, ct);
                    if (count.Ok && int.TryParse(count.Stdout?.Trim(), out var n)) behind = n;
                }
            }

            // Cosa c'e' da registrare qui, e cosa impedisce di committare: lo dicono i figli.
            children ??= Array.Empty<RepoChanges>();
            var toRegister = children.Where(c => c.Relation == SubmoduleRelation.Ahead).Select(c => c.Path).ToList();
            var pointerBlocker = children
                .Select(c => RepoWorkflowGuard.PointerCommitBlocker(c.Path, c.Relation))
                .FirstOrDefault(b => b != null);

            var mergeMessage = merge.InProgress
                ? MdExplorer.Features.Services.UiText.Say("Unione in corso: va conclusa con un commit, oppure annullata.", "Merge in progress: finish it with a commit, or abort it.")
                : null;

            var commitBlocker =
                detached ? MdExplorer.Features.Services.UiText.Say("HEAD staccato: un commit fatto qui non finirebbe su nessun ramo e resterebbe orfano.", "Detached HEAD: a commit made here would land on no branch and be orphaned.")
                : RepoWorkflowGuard.MergeCommitBlocker(merge) ?? pointerBlocker;

            var unpublishedChild = children.FirstOrDefault(c => c.RecordedCommitUnknown != null || c.RecordedCommitUnpublished);
            var pushBlocker =
                detached ? MdExplorer.Features.Services.UiText.Say("HEAD staccato: non c'è un ramo da pubblicare.", "Detached HEAD: there is no branch to push.")
                : mergeMessage != null ? mergeMessage
                : upstream == null ? MdExplorer.Features.Services.UiText.Say("Nessun ramo remoto configurato: non c'è dove pubblicare.", "No remote branch configured: there is nowhere to push.")
                : behind > 0 ? MdExplorer.Features.Services.UiText.Say($"Il remoto ha {behind} commit che qui mancano: prima scarica, poi pubblica.", $"The remote has {behind} commits missing here: pull first, then push.")
                : unpublishedChild != null
                    ? unpublishedChild.RecordedCommitUnknown
                      ?? MdExplorer.Features.Services.UiText.Say($"Prima pubblica '{unpublishedChild.Path}': qui si registra un suo commit che non è ancora sul suo remoto.", $"Push '{unpublishedChild.Path}' first: this records one of its commits that is not yet on its remote.")
                : null;

            string pullBlocker;
            if (agentDesk) pullBlocker = AgentDeskPullBlocker;
            else if (mergeMessage != null) pullBlocker = mergeMessage;
            else if (detached)
                pullBlocker = depth == 0
                    ? MdExplorer.Features.Services.UiText.Say("HEAD staccato: non c'è un ramo da aggiornare.", "Detached HEAD: there is no branch to update.")
                    : detachedTarget == null
                        ? MdExplorer.Features.Services.UiText.Say("HEAD staccato su un commit che non sta sul ramo principale di questo submodule: va rimesso su un ramo a mano.", "Detached HEAD on a commit that is not on this submodule's main branch: put it back on a branch by hand.")
                        : null;
            else if (upstream == null) pullBlocker = MdExplorer.Features.Services.UiText.Say("Nessun ramo remoto configurato: non c'è da dove scaricare.", "No remote branch configured: there is nowhere to pull from.");
            else if (behind > 0 && ahead > 0 && children.Count > 0)
                // Tu e il remoto avete spostato lo stesso submodule? Scaricando adesso git si
                // fermerebbe con un conflitto sulla cartella (provato in sandbox l'01/10/2026).
                pullBlocker = await _guard.PointerConflictAheadAsync(dir, upstream, ct);
            else pullBlocker = null;

            var alignBlocker = depth == 0 ? null : agentDesk ? AgentDeskPullBlocker : mergeMessage;

            // Tre domande diverse, tre elenchi diversi. Prima erano un mucchio solo, e il
            // mucchio mentiva: 'diff <base>' senza i tre punti confronta il ramo remoto con la
            // working tree, quindi mescola quello che devi salvare, quello che hai gia' salvato
            // e non hai pushato, e — il caso che ha fatto scoprire il difetto — quello che devi
            // ancora SCARICARE. Le prime due sono tue, la terza no, e finivano tutte sotto lo
            // stesso pulsante "Commit".
            //
            // Il caso reale (04/09/2026): un collega rinomina una cartella e pusha; chi non ha
            // ancora fatto pull si vede 223 file elencati come in attesa di commit. Erano l'inverso
            // del suo commit.

            // IL TUO LAVORO, e solo il tuo. Due pezzi:
            //
            //   a) i commit locali che il ramo di riferimento non ha  ('base...HEAD')
            //   b) cio' che non e' ancora committato                  ('git status')
            //
            // Prima era un solo 'diff <base>' a DUE punti, e li' stava il difetto: due punti
            // confrontano il ramo remoto con la working tree, quindi ci finisce dentro anche
            // l'INVERSO di cio' che il remoto ha in piu' — cioe' quello che devi ancora
            // SCARICARE, presentato come roba tua da salvare.
            //
            // Il caso reale (04/09/2026): un collega rinomina una cartella e pusha; chi non ha
            // ancora fatto pull si vede 223 file elencati come in attesa di commit. Erano l'inverso
            // del suo commit. I tre punti partono dall'antenato comune e quel lato non lo
            // guardano nemmeno.
            var files = new List<WorkingChange>();
            var unpushed = new List<WorkingChange>();
            var incoming = new List<WorkingChange>();

            if (baseRef != null)
            {
                // '--ignore-submodules=all': un submodule sporco farebbe comparire la sua
                // cartella qui come "modificata". La sua riga esiste gia', con dentro i suoi file.
                if (!nothingAhead)
                {
                    var mine = await _git.RunAsync(dir,
                        new[] { "diff", "--name-status", "-M", "--ignore-submodules=all", $"{baseRef}...HEAD" }, ct);
                    if (mine.Ok) unpushed.AddRange(ParseNameStatus(mine.Stdout));
                    else _logger.LogDebug("[Changes] diff '{Base}...HEAD' non riuscito in '{Dir}': {Why}", baseRef, dir, mine.Describe());
                }

                // Cio' che il ramo di riferimento ha e tu no: NON e' lavoro tuo, e sta in un
                // elenco a parte proprio perche' non si confonda con esso.
                if (!nothingBehind)
                {
                    var theirs = await _git.RunAsync(dir,
                        new[] { "diff", "--name-status", "-M", "--ignore-submodules=all", $"HEAD...{baseRef}" }, ct);
                    if (theirs.Ok) incoming.AddRange(ParseNameStatus(theirs.Stdout));
                    else _logger.LogDebug("[Changes] diff 'HEAD...{Base}' non riuscito in '{Dir}': {Why}", baseRef, dir, theirs.Describe());
                }
            }

            files.AddRange(unpushed);

            // Il lavoro in corso vince su quello gia' committato: se un file e' stato
            // committato e poi toccato di nuovo, quello che conta e' che va salvato.
            var uncommitted = new List<WorkingChange>();
            if (status.Ok)
            {
                foreach (var change in status.Uncommitted)
                {
                    files.RemoveAll(f => string.Equals(f.Path, change.Path, StringComparison.Ordinal));
                    files.Add(change);
                    uncommitted.Add(change);
                }
            }
            else _logger.LogDebug("[Changes] status non riuscito in '{Dir}': {Why}", dir, status.Problem);

            if (excludePaths != null && excludePaths.Count > 0)
            {
                files.RemoveAll(f => excludePaths.Contains(f.Path.TrimEnd('/')));
                unpushed.RemoveAll(f => excludePaths.Contains(f.Path.TrimEnd('/')));
                uncommitted.RemoveAll(f => excludePaths.Contains(f.Path.TrimEnd('/')));
                incoming.RemoveAll(f => excludePaths.Contains(f.Path.TrimEnd('/')));
            }

            return new RepoChanges
            {
                Path = relativePath,
                Label = label,
                Depth = depth,
                Branch = branch,
                Detached = detached,
                Upstream = upstream,
                BaseBranch = baseRef,
                Ahead = ahead,
                Behind = behind,
                PointerMoved = pointerMoved,
                RecordedCommitUnpublished = recordedCommitUnpublished,
                RecordedCommitUnknown = recordedCommitUnknown,
                RecordedCommit = pointer?.Recorded,
                HeadCommit = pointer?.CheckedOut,
                Relation = pointer?.Relation,
                PointersToRegister = toRegister,
                MergeInProgress = merge.InProgress,
                Conflicts = merge.Conflicts,
                DetachedTarget = detachedTarget,
                RemoteProblem = _remotes.Get(dir),
                PushBlocker = pushBlocker,
                PullBlocker = pullBlocker,
                AlignBlocker = alignBlocker,
                Files = files.OrderBy(f => f.Path, StringComparer.OrdinalIgnoreCase).ToList(),
                Unpushed = unpushed.OrderBy(f => f.Path, StringComparer.OrdinalIgnoreCase).ToList(),
                Uncommitted = uncommitted.OrderBy(f => f.Path, StringComparer.OrdinalIgnoreCase).ToList(),
                Incoming = incoming.OrderBy(f => f.Path, StringComparer.OrdinalIgnoreCase).ToList(),
                PushWarnings = pushWarnings ?? Array.Empty<string>(),
                CommitBlocker = commitBlocker,
            };
        }

        private static string DirOf(string root, string relativePath)
            => string.IsNullOrEmpty(relativePath)
                ? root
                : Path.Combine(root, relativePath.Replace('/', Path.DirectorySeparatorChar));

        /// <summary>
        /// Il repository che contiene un submodule, e il percorso del submodule <b>dentro di lui</b>:
        /// per un submodule annidato non è la radice, e la radice non sa nemmeno che esiste.
        /// </summary>
        private static (string ParentPath, string Relative) ParentOf(string path, ISet<string> allSubmodules)
        {
            var parent = string.Empty;
            foreach (var other in allSubmodules)
            {
                if (other.Length > parent.Length && path.StartsWith(other + "/", StringComparison.OrdinalIgnoreCase))
                    parent = other;
            }
            return (parent, parent.Length == 0 ? path : path.Substring(parent.Length + 1));
        }

        private static IEnumerable<string> ChildrenOf(string parentPath, IEnumerable<SubmoduleEntry> entries, ISet<string> allSubmodules)
            => entries.Select(e => e.Path)
                      .Where(p => string.Equals(ParentOf(p, allSubmodules).ParentPath, parentPath, StringComparison.OrdinalIgnoreCase));

        public async Task<string> DiffAsync(string projectPath, string agentName, string relativePath,
            string repoPath = null, string oldPath = null, CancellationToken ct = default)
        {
            var (root, _, _, problem) = await ResolveContextAsync(projectPath, agentName, ct);
            if (problem != null) throw new InvalidOperationException(problem);

            // Un file dentro un submodule appartiene a UN ALTRO repository: chiedere il suo diff
            // alla radice non darebbe niente, perche' la radice di quel file non sa nulla.
            var dir = await ResolveRepoDirAsync(root, repoPath, ct);
            var safe = SafeRelative(dir, relativePath);
            // Stesso riferimento della lista: se divergessero, un file elencato come cambiato
            // potrebbe mostrare un diff vuoto.
            var baseRef = await ResolveBaseRefAsync(dir, ct);

            // Un file mai aggiunto a git non ha un "prima": il diff contro il ramo di partenza
            // sarebbe vuoto e sembrerebbe che non sia cambiato niente. '--no-index' contro il
            // nulla mostra il contenuto come se fosse tutto aggiunto, che è la verità.
            var tracked = await _git.RunAsync(dir, new[] { "ls-files", "--error-unmatch", safe }, ct);
            if (!tracked.Ok)
            {
                var devnull = OperatingSystem.IsWindows() ? "NUL" : "/dev/null";
                var added = await _git.RunAsync(dir, new[] { "diff", "--no-index", "--", devnull, safe }, ct);
                // '--no-index' esce 1 quando i file differiscono: è il caso normale, non un errore.
                return added.Stdout ?? string.Empty;
            }

            // Una rinomina git la riconosce solo se vede ENTRAMBI i lati. Passando il solo
            // percorso nuovo, non puo' accoppiarli e risponde "new file mode / index 0000000",
            // cioe' un file nuovo — mentre la lista, che il diff completo lo aveva, lo aveva
            // giustamente chiamato "rinominato". Due viste che si contraddicono a un click di
            // distanza, ed e' cosi' che una cartella rinominata da un collega e' sembrata
            // duecento file nuovi da salvare.
            var paths = string.IsNullOrWhiteSpace(oldPath)
                ? new[] { safe }
                : new[] { SafeRelative(dir, oldPath), safe };

            var args = baseRef != null
                ? new[] { "diff", "-M", baseRef, "--" }.Concat(paths).ToArray()
                : new[] { "diff", "-M", "--" }.Concat(paths).ToArray();
            var res = await _git.RunAsync(dir, args, ct);
            if (!res.Ok && string.IsNullOrEmpty(res.Stdout))
                throw new InvalidOperationException(MdExplorer.Features.Services.UiText.Say($"Differenza non calcolabile per '{relativePath}': {res.Describe()}", $"Cannot compute the diff for '{relativePath}': {res.Describe()}"));
            return res.Stdout ?? string.Empty;
        }

        public async Task<DocumentVersions> ReadVersionsAsync(string projectPath, string agentName, string relativePath,
            string repoPath = null, string oldPath = null, CancellationToken ct = default)
        {
            var (root, _, _, problem) = await ResolveContextAsync(projectPath, agentName, ct);
            if (problem != null) throw new InvalidOperationException(problem);

            var dir = await ResolveRepoDirAsync(root, repoPath, ct);
            var safe = SafeRelative(dir, relativePath);
            var baseRef = await ResolveBaseRefAsync(dir, ct);
            var full = Path.GetFullPath(Path.Combine(dir, safe));

            // «Prima»: il file com'è nel riferimento (col vecchio nome, se è stato rinominato). Senza riferimento
            // git diff confronta con l'indice, e così si fa qui. Se lì non c'è, il file è nuovo.
            var before = string.IsNullOrWhiteSpace(oldPath) ? safe : SafeRelative(dir, oldPath);
            var shown = await _git.RunAsync(dir, new[] { "show", (baseRef ?? string.Empty) + ":" + before }, ct);

            return new DocumentVersions
            {
                Root = root,
                FullPath = full,
                RelativeToRoot = Path.GetRelativePath(root, full).Replace(Path.DirectorySeparatorChar, '/'),
                BaseRef = baseRef,
                OldText = shown.Ok ? shown.Stdout ?? string.Empty : null,
                NewText = File.Exists(full) ? await File.ReadAllTextAsync(full, ct) : null,
            };
        }

        public async Task<string> DiscardAsync(string projectPath, string agentName, string relativePath,
            string repoPath = null, CancellationToken ct = default, string oldPath = null)
        {
            var (root, _, kind, problem) = await ResolveContextAsync(projectPath, agentName, ct);
            if (problem != null) throw new InvalidOperationException(problem);

            var dir = await ResolveRepoDirAsync(root, repoPath, ct);
            var paths = new List<string> { SafeRelative(dir, relativePath) };
            if (!string.IsNullOrWhiteSpace(oldPath)) paths.Add(SafeRelative(dir, oldPath));

            if (kind == ChangesContextKind.Agent)
                return await DiscardFromAgentWorkAsync(dir, paths, ct);

            // Il tuo lavoro: solo ciò che non è ancora in un commit. Prima si ripristinava dal remoto (@{upstream}) e si perdevano
            // i tuoi commit non pubblicati, o entrava nel file la versione di un collega scaricata e non unita.
            var status = await _git.RunAsync(dir, new[] { "status", "--porcelain=v1", "--untracked-files=all", "--" }.Concat(paths).ToArray(), ct);
            if (!status.Ok) throw new InvalidOperationException(UiText.Say($"Stato di '{relativePath}' non leggibile: {status.Describe()}", $"Cannot read the state of '{relativePath}': {status.Describe()}"));
            if (string.IsNullOrWhiteSpace(status.Stdout))
                throw new InvalidOperationException(UiText.Say(
                    $"'{relativePath}' non ha modifiche da scartare: quello che vedi è già in un tuo commit, e un commit non si scarta da qui.",
                    $"'{relativePath}' has no changes to discard: what you see is already in one of your commits, and a commit is not discarded from here."));

            foreach (var safe in paths)
            {
                var full = Path.Combine(dir, safe);
                if (await InCommitAsync(dir, "HEAD", safe, ct))
                {
                    var res = await _git.RunAsync(dir, new[] { "restore", "--source=HEAD", "--staged", "--worktree", "--", safe }, ct);
                    if (!res.Ok)
                        throw new InvalidOperationException(UiText.Say($"Ripristino di '{safe}' fallito: {res.Describe()}", $"Restoring '{safe}' failed: {res.Describe()}"));
                }
                else
                {
                    // Nuovo (mai in un commit): riportarlo com'era vuol dire che non esista. Se era già aggiunto, si toglie anche da lì.
                    await _git.RunAsync(dir, new[] { "rm", "--cached", "--quiet", "--ignore-unmatch", "--", safe }, ct);
                    if (File.Exists(full)) File.Delete(full);
                }
            }
            return "ripristinato da HEAD";
        }

        /// <summary>
        /// Nella revisione di un agente: il file torna com'era nel punto in cui il suo ramo è nato dal ramo principale (non com'è ora
        /// sul remoto: ci entrerebbe il lavoro di un collega arrivato nel frattempo), con un commit nel ramo dell'agente.
        /// </summary>
        private async Task<string> DiscardFromAgentWorkAsync(string dir, IReadOnlyList<string> paths, CancellationToken ct)
        {
            var baseRef = await ResolveBaseRefAsync(dir, ct)
                ?? throw new InvalidOperationException(UiText.Say("Non trovo il ramo da cui è nato il lavoro dell'agente.", "I cannot find the branch the agent's work was born from."));
            var fork = await _git.RunAsync(dir, new[] { "merge-base", "HEAD", baseRef }, ct);
            var origin = fork.Stdout?.Trim();
            if (!fork.Ok || string.IsNullOrEmpty(origin))
                throw new InvalidOperationException(UiText.Say($"Non trovo il punto in cui il lavoro dell'agente si è staccato da {baseRef}: {fork.Describe()}",
                                                               $"I cannot find where the agent's work split from {baseRef}: {fork.Describe()}"));

            foreach (var safe in paths)
            {
                var full = Path.Combine(dir, safe);
                if (await InCommitAsync(dir, origin, safe, ct))
                {
                    var res = await _git.RunAsync(dir, new[] { "restore", "--source=" + origin, "--staged", "--worktree", "--", safe }, ct);
                    if (!res.Ok)
                        throw new InvalidOperationException(UiText.Say($"Ripristino di '{safe}' fallito: {res.Describe()}", $"Restoring '{safe}' failed: {res.Describe()}"));
                }
                else
                {
                    // Non c'era quando l'agente è partito: l'ha creato lui, quindi via.
                    await _git.RunAsync(dir, new[] { "rm", "--cached", "--quiet", "--ignore-unmatch", "--", safe }, ct);
                    if (File.Exists(full)) File.Delete(full);
                }
            }

            var changed = await _git.RunAsync(dir, new[] { "status", "--porcelain=v1", "--untracked-files=no", "--" }.Concat(paths).ToArray(), ct);
            if (string.IsNullOrWhiteSpace(changed.Stdout)) return "già com'era";
            var shown = string.Join(", ", paths);
            var commit = await _git.RunAsync(dir, new[] { "commit", "--quiet", "-m", $"MDE: tolto {shown} dal lavoro dell'agente (revisione)", "--" }.Concat(paths).ToArray(), ct);
            if (!commit.Ok)
                throw new InvalidOperationException(UiText.Say(
                    $"Il file è tornato com'era, ma il commit nel ramo dell'agente non è riuscito ({commit.Describe()}): finché non c'è, la richiesta di unione lo porta ancora.",
                    $"The file is back as it was, but the commit in the agent's branch failed ({commit.Describe()}): until it exists, the merge request still brings it."));
            return "tolto dal lavoro dell'agente";
        }

        private async Task<bool> InCommitAsync(string dir, string commit, string path, CancellationToken ct)
            => (await _git.RunAsync(dir, new[] { "cat-file", "-e", commit + ":" + path.Replace('\\', '/') }, ct)).Ok;

        // ---- contesto ----

        private async Task<(string Root, string Label, ChangesContextKind Kind, string Problem)> ResolveContextAsync(
            string projectPath, string agentName, CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(projectPath) || !Directory.Exists(projectPath))
                return (null, null, ChangesContextKind.User, MdExplorer.Features.Services.UiText.Say("Nessun progetto aperto.", "No project open."));

            if (string.IsNullOrWhiteSpace(agentName))
                return (projectPath, MdExplorer.Features.Services.UiText.Say("Il tuo lavoro", "Your work"), ChangesContextKind.User, null);

            string worktree;
            try { worktree = await _worktree.FindAgentWorktreeAsync(projectPath, agentName, ct); }
            catch (ArgumentException ex) { return (null, agentName, ChangesContextKind.Agent, ex.Message); }

            if (worktree == null || !Directory.Exists(worktree))
                return (null, agentName, ChangesContextKind.Agent,
                    MdExplorer.Features.Services.UiText.Say($"'{agentName}' non occupa nessun posto di lavoro: il suo lavoro va prima rimesso su un posto dalla revisione.", $"'{agentName}' occupies no workplace: its work must first be put back on one from the review."));

            return (worktree, agentName, ChangesContextKind.Agent, null);
        }

        /// <summary>
        /// Il riferimento con cui confrontarsi qui, completo (es. <c>origin/develop-2026</c>).
        /// <para>
        /// È l'<b>upstream del ramo in checkout</b>: il ramo che l'utente vede. Il ramo predefinito
        /// del repository (<c>origin/HEAD</c>) risponderebbe a un'altra domanda — «di quanto questo
        /// ramo si discosta dal principale» — che su un ramo di lavoro lungo vuol dire mesi di
        /// lavoro già pubblicato. Misurato il 18/08 su MdExplorer: <b>469 file contro 20</b>.
        /// </para>
        /// <para>
        /// Senza upstream si ricade sul ramo predefinito, ed è il caso del ramo di un agente
        /// (<c>agent/&lt;nome&gt;/&lt;attività&gt;</c>), che un upstream non ce l'ha mai: lì la
        /// domanda giusta è davvero «cosa ha prodotto rispetto al ramo da cui è nato».
        /// </para>
        /// </summary>
        private async Task<string> ResolveBaseRefAsync(string dir, CancellationToken ct)
        {
            var upstream = await _git.RunAsync(dir,
                new[] { "rev-parse", "--abbrev-ref", "--symbolic-full-name", "@{upstream}" }, ct);
            if (upstream.Ok)
            {
                var value = upstream.Stdout?.Trim();
                if (!string.IsNullOrEmpty(value)) return value;
            }

            // Il ramo di un agente ricorda dove entrerà il suo lavoro (F0 del ramo del workflow, 04/12/2026): il confronto è
            // con quello, non con il ramo predefinito.
            var head = await _git.RunAsync(dir, new[] { "rev-parse", "--abbrev-ref", "HEAD" }, ct);
            var current = head.Ok ? head.Stdout?.Trim() : null;
            if (!string.IsNullOrEmpty(current) && current != "HEAD")
            {
                var target = await _git.RunAsync(dir, new[] { "config", "--get", "branch." + current + ".mdeBase" }, ct);
                var value = target.Ok ? target.Stdout?.Trim() : null;
                if (!string.IsNullOrEmpty(value)) return "origin/" + value;
            }

            var fallback = await ResolveBaseBranchAsync(dir, ct);
            return fallback != null ? "origin/" + fallback : null;
        }

        /// <summary>Il ramo di partenza del remote (<c>origin/HEAD</c>), <c>null</c> se non risolvibile.</summary>
        private async Task<string> ResolveBaseBranchAsync(string root, CancellationToken ct)
        {
            var res = await _git.RunAsync(root, new[] { "symbolic-ref", "--short", "refs/remotes/origin/HEAD" }, ct);
            if (res.Ok)
            {
                var value = res.Stdout?.Trim();
                if (!string.IsNullOrEmpty(value) && value.StartsWith("origin/", StringComparison.Ordinal))
                    return value.Substring("origin/".Length);
            }

            // Nessun origin/HEAD (repo mai clonato, remote senza default): se 'main' esiste sul
            // remote lo si usa, altrimenti si rinuncia — meglio nessun confronto che un confronto
            // contro un ramo inventato.
            foreach (var candidate in new[] { "main", "master" })
            {
                var probe = await _git.RunAsync(root, new[] { "rev-parse", "--verify", "--quiet", "origin/" + candidate }, ct);
                if (probe.Ok) return candidate;
            }
            return null;
        }

        /// <summary>
        /// La cartella del repository su cui agire: la radice, o uno dei suoi submodule.
        /// <para>
        /// Il percorso arriva dal client, quindi passa da <see cref="SafeRelative"/> — che
        /// impedisce di uscire dal contesto — e poi si verifica che li' ci sia davvero un
        /// repository git: un errore chiaro adesso, invece di un comando git eseguito nel posto
        /// sbagliato che risponde "nessuna differenza".
        /// </para>
        /// </summary>
        private async Task<string> ResolveRepoDirAsync(string root, string repoPath, CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(repoPath)) return root;

            var safe = SafeRelative(root, repoPath);
            var dir = Path.Combine(root, safe.Replace('/', Path.DirectorySeparatorChar));
            if (!Directory.Exists(dir))
                throw new ArgumentException(MdExplorer.Features.Services.UiText.Say($"Il repository '{repoPath}' non esiste sul disco.", $"Repository '{repoPath}' does not exist on disk."), nameof(repoPath));

            var probe = await _git.RunAsync(dir, new[] { "rev-parse", "--is-inside-work-tree" }, ct);
            if (!probe.Ok)
                throw new ArgumentException(MdExplorer.Features.Services.UiText.Say($"'{repoPath}' non è un repository git.", $"'{repoPath}' is not a git repository."), nameof(repoPath));

            return dir;
        }

        // ---- i repository ----

        private sealed class SubmoduleEntry
        {
            public string Path { get; init; }
            /// <summary>Prefisso <c>-</c>: dichiarato nel <c>.gitmodules</c> ma mai scaricato.</summary>
            public bool NotInitialized { get; init; }
        }

        /// <summary>
        /// I submodule dichiarati, <b>ricorsivamente</b>, col percorso relativo alla radice.
        /// <para>
        /// Fonte obbligata: <c>git status</c> non nomina un submodule non popolato, quindi
        /// enumerare da li' lo farebbe sparire invece di mostrarlo come "non popolato" (F0).
        /// Senza <c>.gitmodules</c> il comando non stampa niente ed esce 0: nessun submodule.
        /// </para>
        /// </summary>
        private async Task<List<SubmoduleEntry>> ReadSubmodulesAsync(string root, CancellationToken ct)
        {
            // Non 'git submodule status': per ogni submodule calcola anche un nome leggibile del commit
            // (fino a quattro 'git describe'), che qui non serve e su Windows costa decine di secondi.
            var listed = await MdExplorer.Services.Git.SubmoduleLister.ListAsync(_git, root, _logger, ct);
            return listed.Select(s => new SubmoduleEntry { Path = s.Path, NotInitialized = s.NotInitialized }).ToList();
        }

        /// <summary>Ciò che una lettura di <c>git status</c> dice di un repository.</summary>
        public sealed class RepoStatus
        {
            public bool Ok { get; init; }
            public string Problem { get; init; }
            public string Branch { get; set; }
            public bool Detached { get; set; }
            public string Upstream { get; set; }
            /// <summary>git ha contato avanti/indietro: l'upstream configurato esiste davvero.</summary>
            public bool UpstreamExists { get; set; }
            public int Ahead { get; set; }
            public int Behind { get; set; }
            /// <summary>
            /// I submodule per cui <b>questo</b> repository registra un commit diverso da quello in checkout:
            /// si committa qui, non nel submodule.
            /// </summary>
            public HashSet<string> MovedPointers { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            /// <summary>I file che differiscono da HEAD, submodule esclusi: hanno la loro riga.</summary>
            public List<WorkingChange> Uncommitted { get; } = new List<WorkingChange>();
        }

        private async Task<RepoStatus> ReadStatusAsync(string dir, CancellationToken ct)
        {
            var res = await _git.RunAsync(dir, new[] { "status", "--porcelain=v2", "--branch", "--untracked-files=all" }, ct);
            return res.Ok ? ParseStatusV2(res.Stdout) : new RepoStatus { Ok = false, Problem = res.Describe() };
        }

        /// <summary>
        /// Legge <c>git status --porcelain=v2 --branch --untracked-files=all</c>.
        /// <para>
        /// Le righe <c>#</c> dicono ramo, upstream e avanti/indietro. Le altre sono i file: la colonna
        /// <c>&lt;sub&gt;</c> vale <c>N...</c> per un file e <c>S&lt;c&gt;&lt;m&gt;&lt;u&gt;</c> per un
        /// submodule, dove <c>C</c> = commit cambiato (verificato: <c>SC..</c> puntatore spostato,
        /// <c>S.MU</c> solo contenuto sporco). È la distinzione fra «si committa nel padre» e «si
        /// committa nel submodule», e git la dà già fatta.
        /// </para>
        /// <para>
        /// I submodule non entrano fra i file, come con <c>--ignore-submodules=all</c> (confrontato il
        /// 23/11/2026 su un repository con submodule sporco, spostato, in stage e appena aggiunto).
        /// </para>
        /// </summary>
        public static RepoStatus ParseStatusV2(string output)
        {
            var status = new RepoStatus { Ok = true };
            foreach (var line in SplitLines(output))
            {
                if (line.StartsWith("# ", StringComparison.Ordinal))
                {
                    if (line.StartsWith("# branch.head ", StringComparison.Ordinal))
                    {
                        var value = line.Substring("# branch.head ".Length).Trim();
                        if (value == "(detached)") status.Detached = true; else status.Branch = value;
                    }
                    else if (line.StartsWith("# branch.upstream ", StringComparison.Ordinal))
                    {
                        status.Upstream = line.Substring("# branch.upstream ".Length).Trim();
                    }
                    else if (line.StartsWith("# branch.ab ", StringComparison.Ordinal))
                    {
                        status.UpstreamExists = true;
                        foreach (var token in line.Substring("# branch.ab ".Length).Split(' ', StringSplitOptions.RemoveEmptyEntries))
                        {
                            if (token.Length < 2 || !int.TryParse(token.Substring(1), out var n)) continue;
                            if (token[0] == '+') status.Ahead = n;
                            else if (token[0] == '-') status.Behind = n;
                        }
                    }
                    continue;
                }

                if (line.StartsWith("? ", StringComparison.Ordinal))
                {
                    status.Uncommitted.Add(new WorkingChange { Change = "untracked", Path = Unquote(line.Substring(2).Trim()) });
                    continue;
                }

                // "1 XY sub mH mI mW hH hI path" · "2 XY sub mH mI mW hH hI Xscore path<TAB>origPath"
                // "u XY sub m1 m2 m3 mW h1 h2 h3 path": il percorso è l'ultimo campo e può contenere spazi.
                var kind = line.Length > 1 && line[1] == ' ' ? line[0] : '\0';
                var pathAt = kind == '1' ? 8 : kind == '2' ? 9 : kind == 'u' ? 10 : -1;
                if (pathAt < 0) continue;
                var f = line.Split(' ');
                if (f.Length <= pathAt) continue;
                var xy = f[1];
                var sub = f[2];
                if (xy.Length < 2) continue;
                var rest = string.Join(" ", f.Skip(pathAt));

                if (sub.Length >= 4 && sub[0] == 'S')
                {
                    // Spostato = il checkout del submodule differisce dall'indice ('C'), OPPURE il nuovo
                    // puntatore e' gia' in stage ma non committato (X diverso da '.'): prima contava
                    // solo 'C', e un puntatore messo in stage — lo fa il commit della toolbar — spariva dalla
                    // vista senza essere mai stato committato (visto il 29/09/2026).
                    if (kind == '1' && (sub[1] == 'C' || xy[0] != '.')) status.MovedPointers.Add(Unquote(rest));
                    continue;
                }

                if (kind == '2')
                {
                    var tab = rest.IndexOf('\t');
                    if (tab > 0)
                    {
                        status.Uncommitted.Add(new WorkingChange
                        {
                            Change = "renamed",
                            OldPath = Unquote(rest.Substring(tab + 1).Trim()),
                            Path = Unquote(rest.Substring(0, tab).Trim()),
                        });
                        continue;
                    }
                }

                // Conta il codice piu' significativo fra indice (x) e working tree (y):
                // un file aggiunto all'indice e poi modificato resta "aggiunto".
                var code = xy[0] != '.' ? xy[0] : xy[1];
                var change = code switch
                {
                    'A' => "added",
                    'D' => "deleted",
                    'M' => "modified",
                    'C' => "added",
                    'T' => "modified",
                    'U' => "modified",
                    _ => null,
                };
                if (change == null) continue;
                status.Uncommitted.Add(new WorkingChange { Change = change, Path = Unquote(rest.Trim()) });
            }
            return status;
        }

        /// <summary>
        /// Il commit che il progetto registra per questo submodule è già su un remoto?
        /// <para>
        /// È la stessa domanda che si fa <c>git push --recurse-submodules=check</c>, e si risponde
        /// allo stesso modo: si prende lo sha registrato dal padre e si guarda se è raggiungibile
        /// da un riferimento remoto del submodule. <c>rev-list &lt;sha&gt; --not --remotes</c> non
        /// stampa niente quando lo è.
        /// </para>
        /// <para>
        /// Se non si riesce a stabilirlo — lo sha non c'è nemmeno nel submodule, il comando
        /// fallisce — <b>si dichiara di non saperlo</b> invece di dare per buono. Chi decide se
        /// pubblicare deve poter distinguere «è a posto» da «non lo so».
        /// </para>
        /// </summary>
        private async Task<(bool Unpublished, string Unknown)> IsRecordedCommitUnpublishedAsync(
            string dir, string submodulePath, string sha, CancellationToken ct)
        {
            if (string.IsNullOrEmpty(sha))
                return (false, null);   // il padre non registra ancora niente: non c'è un rischio da segnalare

            var probe = await _git.RunAsync(dir, new[] { "rev-list", "--max-count=1", sha, "--not", "--remotes" }, ct);
            if (!probe.Ok)
                return (true, MdExplorer.Features.Services.UiText.Say($"Il commit {sha.Substring(0, Math.Min(8, sha.Length))} registrato per '{submodulePath}' non è verificabile qui: {probe.Describe()}", $"The commit {sha.Substring(0, Math.Min(8, sha.Length))} recorded for '{submodulePath}' cannot be verified here: {probe.Describe()}"));

            return (!string.IsNullOrWhiteSpace(probe.Stdout), null);
        }

        /// <summary>
        /// Perche' pushare il padre adesso romperebbe il repository per gli altri.
        /// <para>
        /// È il disastro classico dei submodule: il padre pubblica un riferimento a un commit che
        /// sul remoto del figlio non esiste, e l'errore lo vede <b>chi clona</b>, giorni dopo. Qui
        /// si dice <b>prima</b>; a impedirlo materialmente ci pensa
        /// <c>--recurse-submodules=on-demand</c>, che pusha il padre per ultimo (F5).
        /// </para>
        /// </summary>
        private static IReadOnlyList<string> PushWarningsForRoot(IEnumerable<RepoChanges> submodules)
        {
            var warnings = new List<string>();
            foreach (var s in submodules)
            {
                if (s.RecordedCommitUnknown != null)
                {
                    warnings.Add(s.RecordedCommitUnknown);
                }
                else if (s.RecordedCommitUnpublished)
                {
                    // Il caso che rompe il repository per gli altri, e l'unico che va detto sempre:
                    // vale anche con HEAD staccato, dove 'Ahead' e' 0 e non segnalerebbe niente.
                    warnings.Add(s.Detached
                        ? MdExplorer.Features.Services.UiText.Say($"'{s.Path}' ha HEAD staccato e il commit registrato non è su nessun remoto: non è pubblicabile finché non lo metti su un ramo.", $"'{s.Path}' has a detached HEAD and the recorded commit is on no remote: it cannot be pushed until you put it on a branch.")
                        : MdExplorer.Features.Services.UiText.Say($"'{s.Path}' punta a un commit non pubblicato: va pubblicato per primo, altrimenti chi clona trova un riferimento inesistente.", $"'{s.Path}' points to an unpushed commit: push it first, otherwise whoever clones finds a reference that does not exist."));
                }
                else if (s.Ahead > 0)
                {
                    warnings.Add(MdExplorer.Features.Services.UiText.Say($"'{s.Path}' ha {s.Ahead} commit senza push.", $"'{s.Path}' has {s.Ahead} unpushed commits."));
                }
                else if (!s.NotInitialized && s.Upstream == null && s.Branch != null)
                {
                    warnings.Add(MdExplorer.Features.Services.UiText.Say($"'{s.Path}' non ha un ramo remoto configurato: il suo lavoro non è pubblicabile così com'è.", $"'{s.Path}' has no remote branch configured: its work cannot be pushed as it is."));
                }
            }
            return warnings;
        }

        // ---- lettura dell'output di git ----

        /// <summary>
        /// Legge <c>git status --porcelain</c>: cio' che differisce da HEAD, cioe' l'unica cosa
        /// che ha senso chiamare "in attesa di commit".
        /// <para>
        /// Prima di qui si leggevano solo le righe <c>??</c> e tutto il resto arrivava da un
        /// diff contro il ramo remoto: per questo comparivano file gia' committati, e perfino
        /// file che mancavano perche' non era stato fatto pull.
        /// </para>
        /// </summary>
        public static IReadOnlyList<WorkingChange> ParsePorcelainStatus(string output)
        {
            var list = new List<WorkingChange>();
            foreach (var line in SplitLines(output))
            {
                if (line.Length < 4) continue;
                var x = line[0];
                var y = line[1];
                var rest = line.Substring(3);

                if (x == '?' && y == '?')
                {
                    list.Add(new WorkingChange { Change = "untracked", Path = Unquote(rest.Trim()) });
                    continue;
                }

                // Le rinomine portano i due percorsi separati da " -> ".
                if (x == 'R' || y == 'R')
                {
                    var sep = rest.IndexOf(" -> ", StringComparison.Ordinal);
                    if (sep > 0)
                    {
                        list.Add(new WorkingChange
                        {
                            Change = "renamed",
                            OldPath = Unquote(rest.Substring(0, sep).Trim()),
                            Path = Unquote(rest.Substring(sep + 4).Trim()),
                        });
                        continue;
                    }
                }

                // Conta il codice piu' significativo fra indice (x) e working tree (y):
                // un file aggiunto all'indice e poi modificato resta "aggiunto".
                var code = x != ' ' && x != '?' ? x : y;
                var change = code switch
                {
                    'A' => "added",
                    'D' => "deleted",
                    'M' => "modified",
                    'C' => "added",
                    'T' => "modified",
                    'U' => "modified",
                    _ => null,
                };
                if (change == null) continue;
                list.Add(new WorkingChange { Change = change, Path = Unquote(rest.Trim()) });
            }
            return list;
        }

        internal static IReadOnlyList<WorkingChange> ParseNameStatus(string output)
        {
            var list = new List<WorkingChange>();
            foreach (var line in SplitLines(output))
            {
                var parts = line.Split('\t');
                if (parts.Length < 2) continue;
                var code = parts[0].Trim();

                if (code.StartsWith("R", StringComparison.Ordinal) && parts.Length >= 3)
                {
                    list.Add(new WorkingChange { Change = "renamed", OldPath = Unquote(parts[1]), Path = Unquote(parts[2]) });
                    continue;
                }

                var change = code[0] switch
                {
                    'A' => "added",
                    'D' => "deleted",
                    'M' => "modified",
                    'C' => "added",
                    'T' => "modified",
                    _ => null,
                };
                if (change == null) continue;
                list.Add(new WorkingChange { Change = change, Path = Unquote(parts[1]) });
            }
            return list;
        }

        private static IEnumerable<string> SplitLines(string s)
            => (s ?? string.Empty).Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(x => x.TrimEnd('\r'));

        /// <summary>Git cita i percorsi con caratteri speciali: virgolette tolte e sequenze decodificate (N2, QA 07/11).</summary>
        private static string Unquote(string path) => MdExplorer.Services.Git.GitPaths.Unquote(path);

        /// <summary>
        /// Il percorso arriva dal client: deve restare dentro la radice del contesto. Senza questo
        /// un <c>../../</c> farebbe leggere — o peggio ripristinare — file fuori dal progetto.
        /// </summary>
        private static string SafeRelative(string root, string relativePath)
        {
            if (string.IsNullOrWhiteSpace(relativePath))
                throw new ArgumentException(MdExplorer.Features.Services.UiText.Say("Percorso mancante.", "Path missing."), nameof(relativePath));

            var normalized = relativePath.Replace('\\', '/').TrimStart('/');
            var full = Path.GetFullPath(Path.Combine(root, normalized));
            var rootFull = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            if (!full.StartsWith(rootFull, StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException($"Percorso fuori dal contesto: '{relativePath}'.", nameof(relativePath));

            return normalized;
        }
    }
}
