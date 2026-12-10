using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MdExplorer.Features.Services;
using MdExplorer.Features.Services.CodeGraph;
using MdExplorer.Services.Git;
using Microsoft.Extensions.Logging;

namespace MdExplorer.Services.CodeGraph
{
    /// <summary>Che cosa git dice di <c>.mde-code/</c> in questo momento.</summary>
    public sealed class CodeScriptsGitSnapshot
    {
        /// <summary>Null se git non può rispondere: il motivo è in <see cref="WhyNot"/>.</summary>
        public CodeAlignmentPoint Point { get; set; }
        public string WhyNot { get; set; }
        public bool Ok => Point != null;
    }

    /// <summary>Perché git non ha potuto guidare l'allineamento.</summary>
    public enum CodeGitAlignmentBlock
    {
        None,
        /// <summary>git assente, progetto fuori da un repository, script nascosti da .gitignore: git non potrà mai rispondere.</summary>
        GitCannotAnswer,
        /// <summary>Il punto di git non è mai stato ricordato (primo allineamento, database del grafo nuovo, ricarica interrotta).</summary>
        NoPoint,
        SchemaChanged,
        /// <summary>Il punto ricordato non è più nel repository (storia riscritta e ripulita).</summary>
        PointGone,
    }

    /// <summary>L'esito di un allineamento guidato da git.</summary>
    public sealed class CodeGitAlignment
    {
        /// <summary>Falso: l'allineamento NON è stato fatto, e <see cref="WhyNot"/> dice perché.</summary>
        public bool Aligned { get; set; }
        /// <summary>Perché git non ha guidato: anche quando poi si sono confrontati tutti gli script (<see cref="Complete"/>).</summary>
        public string WhyNot { get; set; }
        public CodeGitAlignmentBlock Block { get; set; }
        /// <summary>Si sono confrontati TUTTI gli script (git non poteva guidare): dichiarato nel log e, quando è una volta sola, alla finestra.</summary>
        public bool Complete { get; set; }
        /// <summary>Quanti script git ha indicato come da guardare.</summary>
        public int Candidates { get; set; }
        public CodeScriptLoadOutcome Load { get; set; }
    }

    public interface ICodeGraphGitAligner
    {
        /// <summary>Fotografa <c>.mde-code/</c> secondo git: l'albero del commit corrente e gli script non salvati.</summary>
        Task<CodeScriptsGitSnapshot> SnapshotAsync(string projectPath, CancellationToken ct = default);
        /// <summary>
        /// L'allineamento guidato da git (D3, D4): dal punto ricordato chiede a git le differenze e tocca solo quelle. Se git
        /// non può rispondere, o il punto non c'è o non vale più, NON allinea e dice perché (D6).
        /// </summary>
        Task<CodeGitAlignment> AlignAsync(string projectPath, CancellationToken ct = default, bool compact = true, Action<string, int, int> progress = null);
        /// <summary>
        /// L'allineamento completo (confronta tutti gli script), che in più ricorda il punto di git: da lì in poi
        /// <see cref="AlignAsync"/> può lavorare. Senza git allinea lo stesso e non ricorda niente.
        /// </summary>
        Task<CodeScriptLoadOutcome> AlignCompleteAsync(string projectPath, CancellationToken ct = default, bool compact = true, Action<string, int, int> progress = null);
        /// <summary>
        /// L'allineamento che parte da solo (apertura del progetto, script cambiati sul disco, dopo un'analisi): guidato da
        /// git; se git non può guidare confronta tutti gli script e lo DICHIARA (<see cref="CodeGitAlignment.Complete"/>).
        /// Senza punto ricordato, o con lo schema cambiato, succede una volta: da lì in poi guida git (decisione del 10/12/2026).
        /// </summary>
        Task<CodeGitAlignment> AlignAutomaticAsync(string projectPath, CancellationToken ct = default, bool compact = true, Action<string, int, int> progress = null);
        /// <summary>La ricarica da capo di una cartella, che alla fine ricorda il punto di git.</summary>
        Task<CodeScriptLoadOutcome> ReloadFolderAsync(string projectPath, string folderRelative, CancellationToken ct = default, Action<string, int, int> progress = null, bool compact = true);
    }

    /// <summary>
    /// 10/12/2026, dalla diagnostica di un cliente e dalle misure (piano «L'allineamento del grafo guidato da git»): rileggere
    /// tutti gli script per sapere che cosa è cambiato costa quanto il repository; git lo sa in millisecondi ed è esatto.
    /// I candidati sono: le differenze fra l'albero ricordato e quello di adesso, gli script che allora non erano come nel
    /// commit, e quelli che non lo sono adesso. Uno script cambiato fra i due allineamenti sta per forza in uno dei tre
    /// insiemi; di ogni candidato lo store confronta poi l'impronta, quindi un candidato in più non costa una scrittura.
    /// </summary>
    public sealed class CodeGraphGitAligner : ICodeGraphGitAligner
    {
        private const string Folder = CodeGraphPaths.ScriptsFolderName;
        private readonly INativeGitRunner _git;
        private readonly ICodeGraphStore _store;
        private readonly ILogger<CodeGraphGitAligner> _logger;

        public CodeGraphGitAligner(INativeGitRunner git, ICodeGraphStore store, ILogger<CodeGraphGitAligner> logger)
        {
            _git = git; _store = store; _logger = logger;
        }

        private static List<string> Paths(string zeroSeparated, string prefix = null)
            => (zeroSeparated ?? string.Empty).Split('\0', StringSplitOptions.RemoveEmptyEntries).Select(p => prefix == null ? p : prefix + p).ToList();

        public async Task<CodeScriptsGitSnapshot> SnapshotAsync(string projectPath, CancellationToken ct = default)
        {
            var inside = await _git.RunAsync(projectPath, new[] { "rev-parse", "--is-inside-work-tree" }, ct);
            if (!inside.Ok)
                return new CodeScriptsGitSnapshot
                {
                    WhyNot = inside.ExitCode == NativeGitRunner.GitNotFoundExit
                        ? UiText.Say("git non è installato", "git is not installed")
                        : UiText.Say("il progetto non sta in un repository git", "the project is not in a git repository")
                };
            // Uno script che .gitignore nasconde a git non comparirebbe mai fra i cambiati: basta uno perché git non possa
            // rispondere. (check-ignore non basta: di una cartella ignorata con dei file già in git dice «non ignorata».)
            var hidden = await _git.RunAsync(projectPath, new[] { "ls-files", "-z", "--others", "--ignored", "--exclude-standard", "--", Folder }, ct);
            if (!hidden.Ok) throw new InvalidOperationException($"git ls-files --ignored -- {Folder}: {hidden.Describe()}");
            var ignored = Paths(hidden.Stdout).Count(p => CodeGraphPaths.IsLoadableScript(System.IO.Path.Combine(projectPath, p)));
            if (ignored > 0)
                return new CodeScriptsGitSnapshot { WhyNot = UiText.Say($"{ignored} script di {Folder} sono ignorati da git (.gitignore)", $"{ignored} scripts of {Folder} are ignored by git (.gitignore)") };

            var point = new CodeAlignmentPoint { Schema = CodeScriptParser.CurrentSchema };
            var head = await _git.RunAsync(projectPath, new[] { "rev-parse", "--verify", "-q", "HEAD" }, ct);
            if (head.Ok)
            {
                var tree = await _git.RunAsync(projectPath, new[] { "rev-parse", "--verify", "-q", $"HEAD:./{Folder}" }, ct);
                // la cartella non è ancora in nessun commit: l'albero vuoto
                point.Tree = tree.Ok ? tree.Stdout.Trim() : await EmptyTreeAsync(projectPath, ct);
                // diverso dal commit (salvato in indice o no), poi i file che git non conosce ancora
                var changed = await _git.RunAsync(projectPath, new[] { "diff", "--name-only", "-z", "--no-renames", "--relative", "HEAD", "--", Folder }, ct);
                if (!changed.Ok) throw new InvalidOperationException($"git diff HEAD -- {Folder}: {changed.Describe()}");
                point.Dirty.AddRange(Paths(changed.Stdout));
                var untracked = await _git.RunAsync(projectPath, new[] { "ls-files", "-z", "--others", "--exclude-standard", "--", Folder }, ct);
                if (!untracked.Ok) throw new InvalidOperationException($"git ls-files --others -- {Folder}: {untracked.Describe()}");
                point.Dirty.AddRange(Paths(untracked.Stdout));
            }
            else
            {
                // repository senza commit: tutto quello che c'è è «non salvato»
                point.Tree = await EmptyTreeAsync(projectPath, ct);
                var all = await _git.RunAsync(projectPath, new[] { "ls-files", "-z", "--cached", "--others", "--exclude-standard", "--", Folder }, ct);
                if (!all.Ok) throw new InvalidOperationException($"git ls-files -- {Folder}: {all.Describe()}");
                point.Dirty.AddRange(Paths(all.Stdout));
            }
            point.Dirty = point.Dirty.Select(p => p.Replace('\\', '/')).Distinct(StringComparer.Ordinal).OrderBy(p => p, StringComparer.Ordinal).ToList();
            return new CodeScriptsGitSnapshot { Point = point };
        }

        /// <summary>L'identificativo dell'albero vuoto in QUESTO repository (cambia con il formato degli oggetti), creato se manca.</summary>
        private async Task<string> EmptyTreeAsync(string projectPath, CancellationToken ct)
        {
            var empty = await _git.RunAsync(projectPath, new[] { "mktree" }, ct, stdin: string.Empty);
            if (!empty.Ok) throw new InvalidOperationException($"git mktree: {empty.Describe()}");
            return empty.Stdout.Trim();
        }

        public async Task<CodeGitAlignment> AlignAsync(string projectPath, CancellationToken ct = default, bool compact = true, Action<string, int, int> progress = null)
        {
            static CodeGitAlignment Not(CodeGitAlignmentBlock block, string why) => new CodeGitAlignment { Block = block, WhyNot = why };
            // la fotografia PRIMA di leggere gli script: quello che cambia dopo lo trova l'allineamento seguente
            var snapshot = await SnapshotAsync(projectPath, ct);
            if (!snapshot.Ok) return Not(CodeGitAlignmentBlock.GitCannotAnswer, snapshot.WhyNot);
            var before = await _store.GetAlignmentPointAsync(projectPath, ct);
            if (before == null)
                return Not(CodeGitAlignmentBlock.NoPoint, UiText.Say("il grafo non è mai stato allineato ricordando il punto di git", "the graph has never been aligned remembering the git point"));
            if (before.Schema != snapshot.Point.Schema)
                return Not(CodeGitAlignmentBlock.SchemaChanged, UiText.Say($"gli script sono passati dallo schema {before.Schema} allo schema {snapshot.Point.Schema}", $"the scripts moved from schema {before.Schema} to schema {snapshot.Point.Schema}"));
            var exists = await _git.RunAsync(projectPath, new[] { "cat-file", "-e", before.Tree + "^{tree}" }, ct);
            if (!exists.Ok)
                return Not(CodeGitAlignmentBlock.PointGone, UiText.Say($"il punto ricordato ({Short(before.Tree)}) non è più nel repository git", $"the remembered point ({Short(before.Tree)}) is no longer in the git repository"));

            var candidates = new SortedSet<string>(StringComparer.Ordinal);
            if (!string.Equals(before.Tree, snapshot.Point.Tree, StringComparison.Ordinal))
            {
                var diff = await _git.RunAsync(projectPath, new[] { "diff-tree", "-r", "--no-renames", "--name-only", "-z", before.Tree, snapshot.Point.Tree }, ct);
                if (!diff.Ok) throw new InvalidOperationException($"git diff-tree {Short(before.Tree)} {Short(snapshot.Point.Tree)}: {diff.Describe()}");
                // i percorsi di due alberi sono relativi alla cartella degli script
                candidates.UnionWith(Paths(diff.Stdout, Folder + "/"));
            }
            candidates.UnionWith(before.Dirty);
            candidates.UnionWith(snapshot.Point.Dirty);
            var load = await _store.AlignScriptsAsync(projectPath, candidates, snapshot.Point, ct, compact, progress);
            _logger.LogInformation("[CodeGraph] '{Project}': allineamento da git {From}→{To}, {Candidates} script da guardare: {Loaded} caricati, {Removed} tolti, {Skipped} invariati, {Failed} falliti",
                projectPath, Short(before.Tree), Short(snapshot.Point.Tree), candidates.Count, load.Loaded, load.Removed, load.Skipped, load.Failed);
            return new CodeGitAlignment { Aligned = true, Candidates = candidates.Count, Load = load };
        }

        public async Task<CodeScriptLoadOutcome> AlignCompleteAsync(string projectPath, CancellationToken ct = default, bool compact = true, Action<string, int, int> progress = null)
        {
            var snapshot = await SnapshotAsync(projectPath, ct);
            if (!snapshot.Ok)
                _logger.LogInformation("[CodeGraph] '{Project}': allineamento completo senza punto di git — {Why}", projectPath, snapshot.WhyNot);
            return await _store.LoadProjectAsync(projectPath, ct, compact, progress, snapshot.Point);
        }

        public async Task<CodeGitAlignment> AlignAutomaticAsync(string projectPath, CancellationToken ct = default, bool compact = true, Action<string, int, int> progress = null)
        {
            var guided = await AlignAsync(projectPath, ct, compact, progress);
            if (guided.Aligned) return guided;
            // git non può guidare: si confrontano tutti gli script, e si dice (mai in silenzio, D6)
            _logger.LogWarning("[CodeGraph] '{Project}': git non guida l'allineamento ({Why}) — si confrontano TUTTI gli script{Once}",
                projectPath, guided.WhyNot, guided.Block == CodeGitAlignmentBlock.GitCannotAnswer ? string.Empty : "; da qui in poi guida git");
            guided.Load = await AlignCompleteAsync(projectPath, ct, compact, progress);
            guided.Aligned = true;
            guided.Complete = true;
            return guided;
        }

        public async Task<CodeScriptLoadOutcome> ReloadFolderAsync(string projectPath, string folderRelative, CancellationToken ct = default, Action<string, int, int> progress = null, bool compact = true)
        {
            var snapshot = await SnapshotAsync(projectPath, ct);
            return await _store.ReloadFolderAsync(projectPath, folderRelative, ct, progress, compact, snapshot.Point);
        }

        private static string Short(string id) => string.IsNullOrEmpty(id) ? "-" : id[..Math.Min(8, id.Length)];
    }
}
