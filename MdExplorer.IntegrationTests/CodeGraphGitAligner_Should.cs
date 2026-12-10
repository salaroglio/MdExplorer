using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using MdExplorer.Features.Services.CodeGraph;
using MdExplorer.Services.CodeGraph;
using MdExplorer.Services.Git;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MdExplorer.IntegrationTests
{
    /// <summary>
    /// 10/12/2026, piano «L'allineamento del grafo guidato da git» (D3, D4, D6): git dice quali script guardare dal punto
    /// ricordato. Un repository git vero; lo store è finto e ricorda che cosa gli si chiede. Gli script cambiati fra due
    /// allineamenti sono sempre fra i candidati (in un commit, salvati a metà, nuovi, cancellati); senza cambi non ce ne
    /// sono; quando git non può rispondere l'allineamento non si fa e dice perché.
    /// </summary>
    [TestClass]
    public class CodeGraphGitAligner_Should
    {
        public class FakeStore : DispatchProxy
        {
            public CodeAlignmentPoint Point;
            public List<string> Candidates;
            public int CompleteCalls, AlignCalls, ReloadCalls;

            protected override object Invoke(MethodInfo method, object[] args)
            {
                switch (method.Name)
                {
                    case nameof(ICodeGraphStore.GetAlignmentPointAsync): return Task.FromResult(Point);
                    case nameof(ICodeGraphStore.AlignScriptsAsync):
                        AlignCalls++;
                        Candidates = ((IReadOnlyCollection<string>)args[1]).OrderBy(c => c, StringComparer.Ordinal).ToList();
                        Point = (CodeAlignmentPoint)args[2];
                        return Task.FromResult(new CodeScriptLoadOutcome());
                    case nameof(ICodeGraphStore.LoadProjectAsync):
                        CompleteCalls++;
                        Point = (CodeAlignmentPoint)args[4];
                        return Task.FromResult(new CodeScriptLoadOutcome());
                    case nameof(ICodeGraphStore.ReloadFolderAsync):
                        ReloadCalls++;
                        Point = (CodeAlignmentPoint)args[5];
                        return Task.FromResult(new CodeScriptLoadOutcome());
                    default: throw new NotSupportedException(method.Name);
                }
            }
        }

        private string _root, _project, _scripts;
        private NativeGitRunner _git;
        private FakeStore _store;
        private CodeGraphGitAligner _aligner;

        [TestInitialize]
        public void Setup()
        {
            _root = Path.Combine(Path.GetTempPath(), "mde-gitaligner-tests", Guid.NewGuid().ToString("N"));
            Open(Path.Combine(_root, "project"));
            _git = new NativeGitRunner(NullLogger<NativeGitRunner>.Instance);
            var store = DispatchProxy.Create<ICodeGraphStore, FakeStore>();
            _store = (FakeStore)(object)store;
            _aligner = new CodeGraphGitAligner(_git, store, NullLogger<CodeGraphGitAligner>.Instance);
        }

        private void Open(string project)
        {
            _project = project;
            _scripts = Path.Combine(_project, ".mde-code", "src");
            Directory.CreateDirectory(_scripts);
            foreach (var name in new[] { "A", "B", "C" }) Write(name, "uno");
            File.WriteAllText(Path.Combine(_project, ".mde-code", "note.md"), "non è uno script");
        }

        [TestCleanup]
        public void Cleanup() { try { Directory.Delete(_root, true); } catch { } }

        private void Write(string name, string content) => File.WriteAllText(Path.Combine(_scripts, name + ".cs.ast.ttl"), "# " + content + "\n");
        private static string Rel(string name) => $".mde-code/src/{name}.cs.ast.ttl";

        private async Task GitIn(string where, params string[] args)
        {
            var r = await _git.RunAsync(where, new[] { "-c", "user.name=t", "-c", "user.email=t@example.com" }.Concat(args).ToArray());
            Assert.IsTrue(r.Ok, $"git {string.Join(' ', args)}: {r.Describe()}");
        }
        private Task Git(params string[] args) => GitIn(_project, args);
        private async Task Commit(string message) { await Git("add", "-A"); await Git("commit", "-q", "-m", message); }

        [TestMethod]
        public async Task Look_only_at_the_scripts_git_says_changed_since_the_remembered_point()
        {
            await Git("init", "-q");
            await Commit("uno");

            // mai allineato ricordando il punto: non si allinea e si dice, senza toccare lo store (qui i testi del servizio sono in inglese)
            var never = await _aligner.AlignAsync(_project);
            Assert.IsFalse(never.Aligned);
            StringAssert.Contains(never.WhyNot, "never been aligned");
            Assert.AreEqual(0, _store.AlignCalls + _store.CompleteCalls);

            // l'allineamento completo ricorda il punto: l'albero della cartella nel commit, niente di non salvato
            await _aligner.AlignCompleteAsync(_project);
            var tree = (await _git.RunAsync(_project, new[] { "rev-parse", "HEAD:.mde-code" })).Stdout.Trim();
            Assert.AreEqual(tree, _store.Point.Tree);
            Assert.AreEqual(0, _store.Point.Dirty.Count);

            // niente è cambiato: nessun candidato
            var same = await _aligner.AlignAsync(_project);
            Assert.IsTrue(same.Aligned, same.WhyNot);
            Assert.AreEqual(0, same.Candidates);

            // A cambia in un commit; B si cancella senza salvare; C cambia e resta in indice; D è nuovo e git non lo conosce
            Write("A", "due"); await Commit("due");
            File.Delete(Path.Combine(_scripts, "B.cs.ast.ttl"));
            Write("C", "due"); await Git("add", Rel("C"));
            Write("D", "uno");
            var mixed = await _aligner.AlignAsync(_project);
            Assert.IsTrue(mixed.Aligned, mixed.WhyNot);
            CollectionAssert.AreEqual(new[] { Rel("A"), Rel("B"), Rel("C"), Rel("D") }, _store.Candidates);
            CollectionAssert.AreEqual(new[] { Rel("B"), Rel("C"), Rel("D") }, _store.Point.Dirty, "quelli non ancora in un commit si ricordano");

            // C torna com'era nel commit senza passare da un commit: git non vede più differenze, ma era fra i non salvati
            await Git("reset", "-q", "HEAD", "--", Rel("C")); await Git("checkout", "--", Rel("C"));
            var reverted = await _aligner.AlignAsync(_project);
            CollectionAssert.Contains(_store.Candidates, Rel("C"), "cambiato fra i due allineamenti: va guardato");

            // tutto in un commit: l'albero cambia, i non salvati di prima restano candidati una volta, poi basta
            await Commit("tre");
            await _aligner.AlignAsync(_project);
            CollectionAssert.AreEqual(new[] { Rel("B"), Rel("D") }, _store.Candidates);
            Assert.AreEqual(0, _store.Point.Dirty.Count);
            await _aligner.AlignAsync(_project);
            Assert.AreEqual(0, _store.Candidates.Count);
        }

        [TestMethod]
        public async Task Say_why_and_align_nothing_when_git_cannot_answer()
        {
            // fuori da un repository
            var outside = await _aligner.AlignAsync(_project);
            Assert.IsFalse(outside.Aligned);
            StringAssert.Contains(outside.WhyNot, "not in a git repository");
            // l'allineamento completo si fa lo stesso, e non ricorda niente
            await _aligner.AlignCompleteAsync(_project);
            Assert.AreEqual(1, _store.CompleteCalls);
            Assert.IsNull(_store.Point);

            await Git("init", "-q");
            await Commit("uno");
            await _aligner.AlignCompleteAsync(_project);
            var good = _store.Point;

            // lo schema degli script è cambiato da allora
            _store.Point = new CodeAlignmentPoint { Tree = good.Tree, Schema = good.Schema - 1 };
            StringAssert.Contains((await _aligner.AlignAsync(_project)).WhyNot, "schema");

            // il punto ricordato non è più nel repository
            _store.Point = new CodeAlignmentPoint { Tree = new string('a', good.Tree.Length), Schema = good.Schema };
            StringAssert.Contains((await _aligner.AlignAsync(_project)).WhyNot, "no longer in the git repository");

            Assert.AreEqual(0, _store.AlignCalls, "in nessuno di questi casi si è allineato qualcosa");

            // git non vede gli script nuovi: la cartella è ignorata (quelli già in un commit li segue ancora, e non basta)
            _store.Point = good;
            File.WriteAllText(Path.Combine(_project, ".gitignore"), ".mde-code/\n");
            Assert.IsTrue((await _aligner.AlignAsync(_project)).Aligned, "finché nessuno script è nascosto a git, git risponde");
            Assert.AreEqual(1, _store.AlignCalls);
            Write("D", "uno");
            StringAssert.Contains((await _aligner.AlignAsync(_project)).WhyNot, "1 scripts of .mde-code are ignored by git");
            Assert.AreEqual(1, _store.AlignCalls, "con uno script nascosto a git non si allinea");

        }

        /// <summary>
        /// L'allineamento che parte da solo (F4, decisione del 10/12/2026): quando git non può guidare si confrontano tutti gli
        /// script e lo si dichiara. Senza punto ricordato o con lo schema cambiato succede UNA volta, poi guida git; dove git
        /// non può mai rispondere è ogni volta, come prima di questo lavoro.
        /// </summary>
        [TestMethod]
        public async Task Compare_everything_once_and_say_so_when_git_cannot_guide_the_automatic_alignment()
        {
            // fuori da un repository: confronto completo ogni volta, dichiarato, senza punto
            var outside = await _aligner.AlignAutomaticAsync(_project);
            Assert.IsTrue(outside.Aligned && outside.Complete);
            Assert.AreEqual(CodeGitAlignmentBlock.GitCannotAnswer, outside.Block);
            Assert.IsNotNull(outside.Load);
            await _aligner.AlignAutomaticAsync(_project);
            Assert.AreEqual(2, _store.CompleteCalls);
            Assert.IsNull(_store.Point);

            await Git("init", "-q");
            await Commit("uno");
            // mai ricordato: una volta completo, e il punto resta
            var first = await _aligner.AlignAutomaticAsync(_project);
            Assert.IsTrue(first.Complete);
            Assert.AreEqual(CodeGitAlignmentBlock.NoPoint, first.Block);
            StringAssert.Contains(first.WhyNot, "never been aligned");
            Assert.AreEqual(3, _store.CompleteCalls);
            // da qui guida git
            Write("A", "due");
            var second = await _aligner.AlignAutomaticAsync(_project);
            Assert.IsTrue(second.Aligned);
            Assert.IsFalse(second.Complete);
            Assert.AreEqual(CodeGitAlignmentBlock.None, second.Block);
            CollectionAssert.AreEqual(new[] { Rel("A") }, _store.Candidates);
            Assert.AreEqual(3, _store.CompleteCalls);

            // lo schema degli script è cambiato (un MDE nuovo): di nuovo una volta, poi git
            _store.Point = new CodeAlignmentPoint { Tree = _store.Point.Tree, Schema = _store.Point.Schema - 1 };
            var schema = await _aligner.AlignAutomaticAsync(_project);
            Assert.IsTrue(schema.Complete);
            Assert.AreEqual(CodeGitAlignmentBlock.SchemaChanged, schema.Block);
            Assert.AreEqual(CodeScriptParser.CurrentSchema, _store.Point.Schema);
            Assert.IsFalse((await _aligner.AlignAutomaticAsync(_project)).Complete);
            Assert.AreEqual(4, _store.CompleteCalls);

            // la ricarica da capo di una cartella ricorda il punto fotografato prima
            _store.Point = null;
            await _aligner.ReloadFolderAsync(_project, "src");
            Assert.AreEqual(1, _store.ReloadCalls);
            CollectionAssert.AreEqual(new[] { Rel("A") }, _store.Point.Dirty);
        }

        [TestMethod]
        public async Task Treat_every_script_as_unsaved_before_the_first_commit_and_work_in_a_subfolder_of_the_repository()
        {
            // il progetto è una sottocartella del repository, che non ha ancora commit
            Directory.Delete(_project, true);
            Open(Path.Combine(_root, "repo", "docs", "project"));
            await GitIn(Path.Combine(_root, "repo"), "init", "-q");

            await _aligner.AlignCompleteAsync(_project);
            CollectionAssert.AreEqual(new[] { ".mde-code/note.md", Rel("A"), Rel("B"), Rel("C") }, _store.Point.Dirty, "percorsi relativi al progetto");

            await GitIn(Path.Combine(_root, "repo"), "add", "-A"); await GitIn(Path.Combine(_root, "repo"), "commit", "-q", "-m", "uno");
            Write("B", "due"); await GitIn(Path.Combine(_root, "repo"), "add", "-A"); await GitIn(Path.Combine(_root, "repo"), "commit", "-q", "-m", "due");
            var after = await _aligner.AlignAsync(_project);
            Assert.IsTrue(after.Aligned, after.WhyNot);
            // dall'albero vuoto a quello del commit: tutti, B compreso; i non salvati di prima sono gli stessi
            CollectionAssert.AreEqual(new[] { ".mde-code/note.md", Rel("A"), Rel("B"), Rel("C") }, _store.Candidates);

            Write("B", "tre"); await GitIn(Path.Combine(_root, "repo"), "add", "-A"); await GitIn(Path.Combine(_root, "repo"), "commit", "-q", "-m", "tre");
            await _aligner.AlignAsync(_project);
            CollectionAssert.AreEqual(new[] { Rel("B") }, _store.Candidates);
        }
    }
}

namespace MdExplorer.IntegrationTests
{
    using MdExplorer.Features.Services.Fuseki;
    using MdExplorer.Features.Services.KnowledgeGraph;
    using MdExplorer.Features.Utilities;
    using Microsoft.Extensions.DependencyInjection;

    /// <summary>
    /// L'esattezza dell'allineamento guidato da git, da capo a fondo (10/12/2026): git vero, Fuseki vero, store vero. Una
    /// sequenza casuale di script creati, cambiati e cancellati, lasciati non salvati, messi in indice, in un commit,
    /// riportati com'erano, o cambiati passando a un altro ramo. Dopo ogni allineamento guidato da git il confronto di
    /// TUTTI gli script non deve trovare più niente da caricare né da togliere.
    /// </summary>
    [TestClass]
    public class CodeGraphGitAlignerExactness_Should
    {
        private sealed class PathJavaLocator : IJavaLocator
        {
            public string ResolveJavaPath() => "java";
            public string ResolveJavaPath(Ad.Tools.Dal.Abstractions.Interfaces.ISessionDB session) => "java";
            public JavaProbe Probe(string javaPath) => new JavaLocator(null).Probe(javaPath);
            public JavaProbe FindBest(int minimumMajor) => new JavaLocator(null).FindBest(minimumMajor);
        }

        private static FusekiProcessManager _fuseki;
        private static string _data;

        [ClassCleanup]
        public static void Stop()
        {
            _fuseki?.Dispose();
            if (_data != null) { try { Directory.Delete(_data, true); } catch { } }
        }

        private static FusekiProcessManager FusekiOrInconclusive()
        {
            if (_fuseki != null) return _fuseki;
            var probe = new JavaLocator(null).Probe("java");
            if (!probe.IsRunnable || probe.Major == null || probe.Major < 21) Assert.Inconclusive("serve Java 21 nel PATH");
            var jar = Path.Combine(AppContext.BaseDirectory, "Binaries", "jena-fuseki-server.jar");
            if (!File.Exists(jar)) Assert.Inconclusive("jar di Fuseki non copiato nell'output dei test: " + jar);
            _data = Path.Combine(Path.GetTempPath(), "mde-gitaligner-fuseki-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(_data);
            return _fuseki = new FusekiProcessManager(new ManagedFusekiOptions { JarPath = jar, DataDirectory = _data, HeapMegabytes = 256 },
                new PathJavaLocator(), NullLogger<FusekiProcessManager>.Instance);
        }

        private static string Script(string name, int version)
        {
            var source = $"src/{name}.cs";
            var ast = new CodeScript { Header = new CodeScriptHeader { Schema = CodeScriptParser.CurrentSchema, Kind = CodeScriptKind.Ast, Source = source, Language = "csharp", SourceHash = "h" + version, Extractor = "roslyn", ExtractorVersion = "1", GeneratedAt = "2026-12-10T00:00:00Z" } };
            ast.Symbols.Add(new ScriptSymbol { Id = "c-" + name, Kind = "class", Name = name, QualifiedName = "Demo." + name, LineStart = 1, LineEnd = 9, Signature = "public class " + name });
            ast.Symbols.Add(new ScriptSymbol { Id = $"m-{name}", Kind = "method", Name = "V" + version, QualifiedName = $"Demo.{name}.V{version}()", LineStart = 2, LineEnd = 4, Signature = $"public int V{version}()" });
            ast.Edges.Add(new ScriptEdge { SourceId = "c-" + name, TargetId = "m-" + name, Relation = "contains", Confidence = "extracted", Line = 2 });
            return CodeScriptWriter.Serialize(ast);
        }

        [TestMethod]
        public async Task Leave_nothing_for_the_complete_comparison_after_every_git_guided_alignment()
        {
            var http = new ServiceCollection().AddHttpClient().BuildServiceProvider().GetRequiredService<System.Net.Http.IHttpClientFactory>();
            var store = new CodeGraphStore(FusekiOrInconclusive(), new FusekiClient(http, NullLogger<FusekiClient>.Instance), NullLogger<CodeGraphStore>.Instance);
            var git = new NativeGitRunner(NullLogger<NativeGitRunner>.Instance);
            var aligner = new CodeGraphGitAligner(git, store, NullLogger<CodeGraphGitAligner>.Instance);
            var names = Enumerable.Range(0, 12).Select(i => "File" + i).ToArray();

            foreach (var seed in new[] { 7, 20261210 })
            {
                var root = Path.Combine(Path.GetTempPath(), "mde-gitaligner-exact", Guid.NewGuid().ToString("N"));
                var project = Path.Combine(root, "project");
                var scripts = Path.Combine(project, ".mde-code", "src");
                Directory.CreateDirectory(scripts);
                try
                {
                    async Task Git(params string[] args)
                    {
                        var r = await git.RunAsync(project, new[] { "-c", "user.name=t", "-c", "user.email=t@example.com" }.Concat(args).ToArray());
                        Assert.IsTrue(r.Ok, $"git {string.Join(' ', args)}: {r.Describe()}");
                    }
                    string PathOf(string name) => Path.Combine(scripts, name + ".cs.ast.ttl");
                    var random = new Random(seed);
                    var version = 0;
                    foreach (var name in names.Take(6)) File.WriteAllText(PathOf(name), Script(name, 0));
                    await Git("init", "-q", "-b", "main");
                    // prima del primo commit: tutto «non salvato»
                    var first = await aligner.AlignCompleteAsync(project, compact: false);
                    Assert.AreEqual(6, first.Loaded, first.FirstError);
                    var onOther = false;

                    for (var step = 0; step < 24; step++)
                    {
                        var what = $"seme {seed}, passo {step}";
                        var did = new List<string>();
                        for (var k = random.Next(0, 4); k > 0; k--)
                        {
                            var name = names[random.Next(names.Length)];
                            if (File.Exists(PathOf(name)) && random.Next(3) == 0) { File.Delete(PathOf(name)); did.Add("via " + name); }
                            else { File.WriteAllText(PathOf(name), Script(name, ++version)); did.Add("scritto " + name); }
                        }
                        var hasHead = (await git.RunAsync(project, new[] { "rev-parse", "--verify", "-q", "HEAD" })).Ok;
                        switch (random.Next(6))
                        {
                            case 0: did.Add("lasciato com'è"); break;
                            case 1: await Git("add", "-A"); did.Add("in indice"); break;
                            case 2: await Git("add", "-A"); await Git("commit", "-q", "--allow-empty", "-m", what); did.Add("commit"); break;
                            case 3:
                                if (!hasHead) break;
                                // i file che git conosce tornano com'erano nel commit, senza passare da un commit
                                await Git("reset", "-q", "HEAD"); await Git("checkout", "--", "."); did.Add("riportati al commit");
                                break;
                            default:
                                // un altro ramo: i file cambiano perché cambia il commit, con la cartella pulita
                                await Git("add", "-A"); await Git("commit", "-q", "--allow-empty", "-m", what);
                                if (onOther) { await Git("checkout", "-q", "main"); onOther = false; did.Add("tornato a main"); }
                                else
                                {
                                    var commits = int.Parse((await git.RunAsync(project, new[] { "rev-list", "--count", "HEAD" })).Stdout.Trim());
                                    await Git("checkout", "-q", "-B", "altro", "HEAD~" + Math.Min(commits - 1, 2));
                                    onOther = true; did.Add("passato a un ramo più indietro");
                                }
                                break;
                        }
                        what += " (" + string.Join(", ", did) + ")";

                        var guided = await aligner.AlignAsync(project, compact: false);
                        Assert.IsTrue(guided.Aligned, what + ": " + guided.WhyNot);
                        Assert.AreEqual(0, guided.Load.Failed, what + ": " + guided.Load.FirstError);

                        // il confronto di tutti gli script non trova più niente; il punto ricordato resta quello
                        var point = await store.GetAlignmentPointAsync(project);
                        var complete = await store.LoadProjectAsync(project, default, compact: false, alignedTo: point);
                        Assert.AreEqual(0, complete.Loaded, what + ": script cambiati che git non ha indicato");
                        Assert.AreEqual(0, complete.Removed, what + ": script spariti che git non ha indicato");
                        Assert.AreEqual(Directory.GetFiles(scripts).Length, (await store.GetStatusAsync(project)).Files, what);
                    }
                }
                finally { try { Directory.Delete(root, true); } catch { } }
            }
        }
    }
}
