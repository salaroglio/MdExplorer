using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MdExplorer.Features.Services.CodeGraph;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MdExplorer.Features.Tests.CodeGraph
{
    /// <summary>
    /// 14/12/2026: la vista del grafo mostra al più <see cref="CodeGraphStore.MaxViewFiles"/> file. Oltre, lo dice e si parte
    /// da un file cercato per nome: lui e i file collegati, i più vicini prima, sempre entro il limite.
    /// </summary>
    [TestClass]
    public class CodeViewLimitShould
    {
        private string _root;
        private string _project;
        private CodeGraphStore _store;

        /// <summary>Un file con un simbolo «S» che chiama i simboli «S» dei file dati.</summary>
        private void Script(string source, params string[] calls)
        {
            var lines = $"{{\"schema\":1,\"kind\":\"ast\",\"source\":\"{source}\",\"language\":\"toy\",\"sourceHash\":\"h\",\"extractor\":\"declarative\",\"extractorVersion\":\"2\",\"generatedAt\":\"2026-12-14T10:00:00Z\"}}\n" +
                $"{{\"type\":\"symbol\",\"id\":\"{source}:S\",\"kind\":\"function\",\"name\":\"S\",\"qualifiedName\":\"{source}:S\",\"lineStart\":1,\"lineEnd\":9,\"signature\":\"PROC S\"}}\n" +
                string.Concat(calls.Select((c, i) => $"{{\"type\":\"edge\",\"sourceId\":\"{source}:S\",\"targetId\":\"{c}:S\",\"relation\":\"calls\",\"confidence\":\"extracted\",\"line\":{i + 2}}}\n"));
            var path = Path.Combine(_project, ".mde-code", source.Replace('/', Path.DirectorySeparatorChar) + ".ast.ttl");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, CodeScriptWriter.Serialize(CodeScriptParser.Parse(lines, "fixture.jsonl")));
        }

        [TestInitialize]
        public async Task Setup()
        {
            _store = FusekiFixture.NewStore();   // Inconclusive se Java 21 o il jar mancano
            _root = Path.Combine(Path.GetTempPath(), "mde-codegraph-tests", Guid.NewGuid().ToString("N"));
            _project = Path.Combine(_root, "project");
            for (var i = 0; i < 60; i++) Script($"lots/F{i:00}.toy", "hub/Hub.toy");   // 60 file, tutti chiamano Hub
            Script("hub/Hub.toy");
            Script("a/Caller.toy", "b/Target.toy");
            Script("b/Target.toy", "lots/F00.toy");
            Script("c/Alone.toy");
            var outcome = await _store.LoadProjectAsync(_project, compact: false);
            Assert.AreEqual(0, outcome.Failed, outcome.FirstError);
        }

        [TestCleanup]
        public void Cleanup()
        {
            if (_root != null) try { Directory.Delete(_root, true); } catch { /* best effort */ }
        }

        private static string[] Files(CodeGraphViewModel view) => view.Nodes.Where(n => n.Kind == "file").Select(n => n.Path).ToArray();

        [TestMethod]
        public async Task Show_fifty_files_of_a_larger_folder_and_say_how_many_there_are()
        {
            var lots = await _store.BuildViewAsync(_project, "lots", null, null, null, null);
            Assert.AreEqual(50, Files(lots).Length);
            Assert.IsTrue(lots.Truncated);
            Assert.AreEqual(60, lots.TotalFiles);

            var small = await _store.BuildViewAsync(_project, "a", null, null, null, null);
            CollectionAssert.AreEqual(new[] { "a/Caller.toy" }, Files(small));
            Assert.IsFalse(small.Truncated, "sotto il limite: niente avviso");
            Assert.IsNull(small.TotalFiles);
        }

        [TestMethod]
        public async Task Find_a_file_by_a_piece_of_its_name_in_the_whole_project()
        {
            var target = await _store.SearchFilesAsync(_project, "TARG");
            CollectionAssert.AreEqual(new[] { "b/Target.toy" }, target.Select(f => f.Path).ToArray(), "senza distinguere le maiuscole");
            Assert.AreEqual(1, target[0].Symbols);
            Assert.AreEqual(10, (await _store.SearchFilesAsync(_project, "f0")).Count, "F00…F09");
            Assert.AreEqual(0, (await _store.SearchFilesAsync(_project, "lots")).Count, "il nome del file, non la cartella");
            await Assert.ThrowsExactlyAsync<ArgumentException>(() => _store.SearchFilesAsync(_project, "x"));
        }

        [TestMethod]
        public async Task Build_the_view_from_a_file_with_the_nearest_linked_files_first()
        {
            var view = await _store.BuildViewAsync(_project, "", null, null, null, null, "b/Target.toy", CancellationToken.None);
            var files = Files(view);

            Assert.AreEqual("b/Target.toy", files[0], "il file cercato per primo");
            CollectionAssert.AreEquivalent(new[] { "a/Caller.toy", "lots/F00.toy" }, files.Skip(1).Take(2).ToArray(), "a un passo: chi lo chiama e chi chiama");
            Assert.AreEqual("hub/Hub.toy", files[3], "a due passi");
            Assert.AreEqual(50, files.Length, "a tre passi gli altri 59: entra quello che ci sta");
            Assert.IsTrue(view.Truncated);
            CollectionAssert.DoesNotContain(files, "c/Alone.toy", "non collegato");
            Assert.AreEqual("b/Target.toy", view.FromFile);
            Assert.IsTrue(view.Nodes.Any(n => n.Kind != "file" && n.Path == "b/Target.toy"), "il file di partenza è aperto: si vedono i suoi simboli");
            Assert.IsTrue(view.Links.Count > 0, "le relazioni fra i file mostrati");
        }

        [TestMethod]
        public async Task Show_only_what_is_linked_when_it_fits()
        {
            var view = await _store.BuildViewAsync(_project, "lots", null, null, null, null, "a/Caller.toy", CancellationToken.None);
            var files = Files(view);
            Assert.AreEqual("a/Caller.toy", files[0], "la cartella aperta non restringe: si cerca in tutto il progetto");
            Assert.AreEqual("b/Target.toy", files[1]);
        }

        [TestMethod]
        public async Task Refuse_a_file_that_is_not_in_the_graph()
        {
            var refused = await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
                _store.BuildViewAsync(_project, "", null, null, null, null, "nowhere/Missing.toy", CancellationToken.None));
            StringAssert.Contains(refused.Message, "nowhere/Missing.toy");
        }
    }
}
