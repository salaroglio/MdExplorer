using System;
using System.Collections.Concurrent;
using System.IO;
using MdExplorer.Features.Agents.Workflow.Scheduler;
using Microsoft.Extensions.Logging;

namespace MdExplorer.Services.AgentRun
{
    /// <summary>
    /// Dove vive il registro dei giri: sul ramo <c>mde/giri</c> del repository, mai nel ramo su cui lavora la persona. Il
    /// ramo ha una sua copia di lavoro nascosta dentro la cartella di git (non compare nell'albero dei file né tra le
    /// modifiche), e si pubblica su origin per conto suo. Ogni file del registro ha un solo computer che lo scrive (W16):
    /// due computer che pubblicano insieme si allineano con un rebase che non può andare in conflitto, e la copia della
    /// persona non viene mai toccata.
    /// </summary>
    public interface IRoundStore
    {
        /// <summary>Il progetto è un repository git: senza, non ci sono giri (il registro vive in git).</summary>
        bool IsAvailable(string projectPath);

        /// <summary>La radice da passare a <see cref="RoundLedger"/>: la copia di lavoro del ramo, creata se manca.</summary>
        string Root(string projectPath);

        /// <summary>Il registro c'è già, qui o su origin. Guarda e basta: non lo crea.</summary>
        bool Exists(string projectPath);

        /// <summary>Ci sono commit del registro mai arrivati su origin.</summary>
        bool HasUnpublished(string projectPath);

        /// <summary>Scarica le novità del registro da origin (se c'è) e ci si allinea.</summary>
        void Refresh(string projectPath, Action<Action> exclusive = null);

        /// <summary>Committa la cartella del giro sul ramo e la pubblica. Null se fatto; altrimenti cosa non è andato.</summary>
        string Publish(string projectPath, string roundId, string message);

        /// <summary>
        /// Committa un percorso del registro (relativo alla sua radice, con <c>/</c>) e lo pubblica: come <see cref="Publish"/>,
        /// per ciò che non è la cartella di un giro (il registro dei rami, F1 del ramo del workflow).
        /// </summary>
        string PublishPath(string projectPath, string relativePath, string message);

        /// <summary>
        /// Esegue <paramref name="work"/> da solo rispetto a chiunque altro scriva nel registro di questo progetto (i giri, i
        /// rami): un lucchetto per progetto, non rientrante. Scrittura, commit e allineamento passano tutti da qui.
        /// </summary>
        T Exclusive<T>(string projectPath, Func<T> work);
    }

    public class RoundStore : IRoundStore
    {
        public const string Branch = "mde/giri";
        private const string RemoteRef = "refs/remotes/origin/" + Branch;
        /// <summary>Il commit vuoto da cui nasce il ramo: l'albero vuoto di git.</summary>
        private const string EmptyTree = "4b825dc642cb6eb9a060e54bf8d69288fbee4904";

        private readonly ILogger<RoundStore> _logger;
        private readonly ConcurrentDictionary<string, string> _roots = new(StringComparer.OrdinalIgnoreCase);

        public RoundStore(ILogger<RoundStore> logger)
        {
            _logger = logger;
        }

        public bool IsAvailable(string projectPath)
            => _roots.ContainsKey(projectPath) || Git(projectPath, "rev-parse", "--git-dir").Code == 0;

        public bool Exists(string projectPath)
            => _roots.ContainsKey(projectPath)
               || Git(projectPath, "rev-parse", "--verify", "--quiet", "refs/heads/" + Branch).Code == 0
               || (HasRemote(projectPath) && FetchLedger(projectPath));

        public bool HasUnpublished(string projectPath)
        {
            if (!HasRemote(projectPath)) return false;
            var ahead = Git(Root(projectPath), "rev-list", "--count", "origin/" + Branch + ".." + Branch);
            return ahead.Code != 0 || ahead.Out.Trim() != "0";   // senza il ramo su origin non è mai partito niente
        }

        private readonly ConcurrentDictionary<string, object> _creating = new(StringComparer.OrdinalIgnoreCase);

        public string Root(string projectPath)
        {
            // Una creazione alla volta: due richieste insieme aprirebbero due volte la stessa copia di lavoro.
            lock (_creating.GetOrAdd(projectPath, _ => new object())) return RootOf(projectPath);
        }

        private string RootOf(string projectPath)
        {
            if (_roots.TryGetValue(projectPath, out var known) && File.Exists(Path.Combine(known, ".git")))
                return known;

            var common = Git(projectPath, "rev-parse", "--path-format=absolute", "--git-common-dir");
            if (common.Code != 0)
                throw new InvalidOperationException(MdExplorer.Features.Services.UiText.Say($"Il progetto non è un repository git, e il registro dei giri vive in git: {common.Err.Trim()}", $"The project is not a git repository, and the round log lives in git: {common.Err.Trim()}"));
            var root = Path.Combine(common.Out.Trim(), "mde-giri");

            if (!File.Exists(Path.Combine(root, ".git")))
            {
                Git(projectPath, "worktree", "prune");
                if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
                if (HasRemote(projectPath)) FetchLedger(projectPath);

                var hasLocal = Git(projectPath, "rev-parse", "--verify", "--quiet", "refs/heads/" + Branch).Code == 0;
                var hasRemote = Git(projectPath, "rev-parse", "--verify", "--quiet", RemoteRef).Code == 0;
                if (!hasLocal && !hasRemote)
                {
                    // Il ramo nasce da un commit vuoto: non ha niente in comune con il lavoro della persona.
                    var first = Git(projectPath, "commit-tree", EmptyTree, "-m", "registro dei giri del workflow");
                    if (first.Code != 0) throw new InvalidOperationException(MdExplorer.Features.Services.UiText.Say($"Il ramo {Branch} non si crea: {first.Err.Trim()}", $"Branch {Branch} cannot be created: {first.Err.Trim()}"));
                    Must(projectPath, "branch", Branch, first.Out.Trim());
                }
                else if (!hasLocal)
                    Must(projectPath, "branch", Branch, RemoteRef);
                Must(projectPath, "worktree", "add", "--quiet", root, Branch);
                _logger.LogInformation("[Giri] registro dei giri di {Project} sul ramo {Branch} ({Root})", projectPath, Branch, root);
            }
            _roots[projectPath] = root;
            return root;
        }

        /// <param name="exclusive">
        /// Esegue l'allineamento dei file del registro da solo rispetto a chi li scrive. Lo scaricamento da origin sta
        /// fuori (è rete, e tocca solo i riferimenti); il rebase riscrive i file dei giri, e su Windows una scrittura nello
        /// stesso istante falliva con «Access to the path is denied» (01/12/2026: un passo avviato senza che il giro lo
        /// sapesse).
        /// </param>
        public void Refresh(string projectPath, Action<Action> exclusive = null)
        {
            var root = Root(projectPath);
            if (!HasRemote(projectPath)) return;
            if (!FetchLedger(root)) return;   // il ramo su origin non c'è ancora: nasce con la prima pubblicazione
            if (exclusive != null) exclusive(() => Rebase(root));
            else Rebase(root);
        }

        private readonly ConcurrentDictionary<string, System.Threading.SemaphoreSlim> _locks = new(StringComparer.OrdinalIgnoreCase);

        public T Exclusive<T>(string projectPath, Func<T> work)
        {
            var gate = _locks.GetOrAdd(projectPath, _ => new System.Threading.SemaphoreSlim(1, 1));
            gate.Wait();
            try { return work(); }
            finally { gate.Release(); }
        }

        public string Publish(string projectPath, string roundId, string message)
            => PublishPath(projectPath, RoundLedger.Folder + "/" + roundId, message);

        public string PublishPath(string projectPath, string relativePath, string message)
        {
            var root = Root(projectPath);
            var folder = relativePath;
            var add = Git(root, "add", "--", folder);
            if (add.Code != 0) return "git add: " + add.Err.Trim();
            var commit = Git(root, "commit", "--quiet", "-m", message, "--", folder);
            if (commit.Code != 0 && !(commit.Out + commit.Err).Contains("nothing to commit"))
                return "commit: " + (commit.Err.Trim().Length > 0 ? commit.Err.Trim() : commit.Out.Trim());
            if (!HasRemote(projectPath)) return null;

            // Git fa da arbitro: se un altro computer ha pubblicato prima, ci si allinea e si riprova.
            string last = null;
            for (var attempt = 0; attempt < 3; attempt++)
            {
                var push = Git(root, "push", "--quiet", "origin", Branch);
                if (push.Code == 0) return null;
                last = push.Err.Trim();
                if (!FetchLedger(root)) break;
                var problem = Rebase(root);
                if (problem != null) return problem;
            }
            return "non pubblicato: " + last;
        }

        /// <summary>Porta i commit locali del registro sopra quelli di origin. Un conflitto vorrebbe dire due scrittori sullo stesso file: si annulla e si dice.</summary>
        private string Rebase(string root)
        {
            var rebase = Git(root, "rebase", "--quiet", "origin/" + Branch);
            if (rebase.Code == 0) return null;
            Git(root, "rebase", "--abort");
            var why = MdExplorer.Features.Services.UiText.Say($"il registro dei giri non si allinea con origin ({rebase.Err.Trim()}): due computer hanno scritto lo stesso file", $"the round log cannot be aligned with origin ({rebase.Err.Trim()}): two computers wrote the same file");
            _logger.LogError("[Giri] {Why}", why);
            return why;
        }

        /// <summary>
        /// Scarica il ramo del registro da origin. Vero se ora c'è <see cref="RemoteRef"/>.
        /// <para>
        /// Con il refspec a modello, un ramo che su origin non c'è è «niente da scaricare» (exit 0), non un errore:
        /// è il caso normale di un progetto con la città accesa dove nessun giro è ancora partito, e
        /// «git fetch origin mde/giri» lo diceva come errore ogni minuto (09/11/2026, 441 volte in un giorno).
        /// Il modello prende anche eventuali rami «mde/giri…» con un nome più lungo: solo riferimenti in più, innocui.
        /// </para>
        /// </summary>
        private static bool FetchLedger(string cwd)
        {
            if (Git(cwd, "fetch", "--quiet", "origin", $"+refs/heads/{Branch}*:refs/remotes/origin/{Branch}*").Code != 0) return false;
            return Git(cwd, "rev-parse", "--verify", "--quiet", RemoteRef).Code == 0;
        }

        private static bool HasRemote(string projectPath) => Git(projectPath, "remote", "get-url", "origin").Code == 0;

        private static void Must(string cwd, params string[] args)
        {
            var r = Git(cwd, args);
            if (r.Code != 0) throw new InvalidOperationException($"git {string.Join(" ", args)}: {r.Err.Trim()}");
        }

        private static (int Code, string Out, string Err) Git(string cwd, params string[] args) => GitCli.Run(cwd, args);
    }
}
