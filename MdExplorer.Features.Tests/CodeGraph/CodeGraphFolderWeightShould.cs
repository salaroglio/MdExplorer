using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using MdExplorer.Features.Services.CodeGraph;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MdExplorer.Features.Tests.CodeGraph
{
    /// <summary>Le triple di una cartella contate a blocchi di script sono le stesse contate su tutto il grafo (02/12/2026).</summary>
    [TestClass]
    public class CodeGraphFolderWeightShould
    {
        private string _project;
        private CodeGraphStore _store;

        [TestInitialize]
        public void Setup()
        {
            _store = FusekiFixture.NewStore();
            _project = Path.Combine(Path.GetTempPath(), "mde-codegraph-tests", Guid.NewGuid().ToString("N"), "project");
            Directory.CreateDirectory(_project);
        }

        [TestCleanup]
        public void Cleanup() { try { Directory.Delete(Path.GetDirectoryName(_project), true); } catch { } }

        private void Script(string source, IEnumerable<(string Id, string Kind, string Qn)> symbols, IEnumerable<(string From, string To, string Rel)> edges = null)
        {
            var s = new CodeScript { Header = new CodeScriptHeader
            {
                Schema = CodeScriptParser.CurrentSchema, Kind = CodeScriptKind.Ast, Source = source, Language = "java", SourceHash = "h", Extractor = "test", ExtractorVersion = "1", GeneratedAt = "2026-10-14T00:00:00Z",
            } };
            foreach (var (id, kind, qn) in symbols) s.Symbols.Add(new ScriptSymbol { Id = id, Kind = kind, Name = qn.Split('.').Last(), QualifiedName = qn, LineStart = 1 });
            foreach (var (from, to, rel) in edges ?? Enumerable.Empty<(string, string, string)>())
                s.Edges.Add(new ScriptEdge { SourceId = from, TargetId = to, Relation = rel, Confidence = "extracted", Line = 3 });
            var path = CodeScriptWriter.ScriptPathFor(_project, source, CodeScriptKind.Ast);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, CodeScriptWriter.Serialize(s));
        }

        [TestMethod]
        public async Task Count_a_folder_block_by_block_as_on_the_whole_graph()
        {
            // «wide» ha più script di un blocco; le frecce attraversano i blocchi e le cartelle nei due versi, e più frecce di
            // script diversi partono dallo stesso simbolo di fuori verso lo stesso bersaglio (l'arco diretto conta una volta)
            var n = CodeGraphStore.BatchScripts + 37;
            for (var i = 0; i < n; i++)
                Script($"wide/W{i:000}.java", new[] { ($"w{i}", "class", $"wide.W{i}"), ($"wm{i}", "method", $"wide.W{i}.run()") },
                    new[] { ($"wm{i}", $"w{(i + 1) % n}", "calls"), ($"wm{i}", $"s{i % 5}", "calls"), ($"s{i % 3}", $"w{i % 7}", "references"), ($"s{i % 3}", "w0", "references") });
            for (var i = 0; i < 5; i++)
                Script($"small/S{i}.java", new[] { ($"s{i}", "class", $"small.S{i}") }, new[] { ($"s{i}", $"w{i * 40}", "calls"), ($"s{i}", $"s{(i + 1) % 5}", "calls"), ($"w{i}", $"s{i}", "references") });
            var load = await _store.LoadProjectAsync(_project);
            Assert.AreEqual(0, load.Failed, load.FirstError);

            var steps = new List<(int Done, int Total)>();
            await _store.TripleCountsAsync(_project, "wide", default, (done, of) => steps.Add((done, of)));
            CollectionAssert.AreEqual(new[] { (0, n), (CodeGraphStore.BatchScripts, n), (n, n) }, steps, "l'avanzamento: zero, un blocco, tutti gli script");

            long sum = 0;
            foreach (var folder in new[] { "wide", "small", "missing" })
            {
                var (blocks, total) = await _store.TripleCountsAsync(_project, folder);
                var whole = await _store.FolderTriplesWholeAsync(_project, folder);
                Assert.AreEqual(whole, blocks, $"cartella «{folder}»");
                Assert.IsTrue(total >= blocks, $"«{folder}»: {blocks} su {total}");
                if (folder == "missing") Assert.AreEqual(0, blocks); else Assert.IsTrue(blocks > 0, $"«{folder}» vuota");
                sum += blocks;
            }
            Assert.IsTrue(sum <= (await _store.TripleCountsAsync(_project, "wide")).Total, $"le cartelle insieme non superano il database: {sum}");
        }

        /// <summary>«Salute del database» (03/12/2026): un progetto per impronta con le sue triple, e gli script su disco contro quelli ricordati.</summary>
        [TestMethod]
        public async Task Tell_who_fills_the_database_and_whether_the_scripts_match_the_graph()
        {
            for (var i = 0; i < 4; i++) Script($"a/A{i}.java", new[] { ($"a{i}", "class", $"a.A{i}") }, new[] { ($"a{i}", $"a{(i + 1) % 4}", "calls") });
            Assert.AreEqual(0, (await _store.LoadProjectAsync(_project)).Failed);

            // un secondo progetto nello stesso database
            var first = _project;
            _project = Path.Combine(Path.GetDirectoryName(first), "other");
            Directory.CreateDirectory(_project);
            Script("b/B0.java", new[] { ("b0", "class", "b.B0") });
            Assert.AreEqual(0, (await _store.LoadProjectAsync(_project)).Failed);
            var second = _project;
            _project = first;

            // dopo il caricamento: uno script sparisce dal disco e uno nuovo non è ancora caricato
            File.Delete(CodeScriptWriter.ScriptPathFor(_project, "a/A3.java", CodeScriptKind.Ast));
            Script("a/New.java", new[] { ("n0", "class", "a.New") });

            var health = await _store.DatabaseHealthAsync(_project);

            var (_, total) = await _store.TripleCountsAsync(_project, "a");
            Assert.AreEqual(total, health.TotalTriples, "tutte le triple del database");
            Assert.AreEqual(health.TotalTriples, health.Projects.Sum(p => p.Triples) + health.OtherTriples, "ogni tripla sta in un progetto o in «altro»");
            var mine = health.Projects.Single(p => p.Hash == CodeGraphIris.ProjectHash(first));
            var theirs = health.Projects.Single(p => p.Hash == CodeGraphIris.ProjectHash(second));
            Assert.IsTrue(mine.Triples > theirs.Triples && theirs.Triples > 0, $"quattro script pesano più di uno: {mine.Triples} e {theirs.Triples}");
            CollectionAssert.AreEqual(health.Projects.OrderByDescending(p => p.Triples).Select(p => p.Triples).ToList(), health.Projects.Select(p => p.Triples).ToList(), "dal più pesante");

            Assert.AreEqual(4, health.Alignment.OnDisk, "A0, A1, A2 e New");
            Assert.AreEqual(4, health.Alignment.InGraph, "A0, A1, A2 e A3");
            Assert.AreEqual(1, health.Alignment.MissingInGraph, "New");
            Assert.AreEqual(1, health.Alignment.NotOnDisk, "A3");
            Assert.AreEqual(0, health.Alignment.DataWithoutState);
        }

        [TestMethod]
        public async Task Remove_the_graphs_of_one_project_and_leave_the_others_as_they_are()
        {
            // due progetti nello stesso database: quello «non più noto» sparisce tutto (dati e stato), l'altro non perde una tripla
            for (var i = 0; i < 3; i++) Script($"a/A{i}.java", new[] { ($"a{i}", "class", $"a.A{i}") }, new[] { ($"a{i}", $"a{(i + 1) % 3}", "calls") });
            Assert.AreEqual(0, (await _store.LoadProjectAsync(_project)).Failed);
            var kept = _project;
            _project = Path.Combine(Path.GetDirectoryName(kept), "gone");
            Directory.CreateDirectory(_project);
            for (var i = 0; i < 2; i++) Script($"b/B{i}.java", new[] { ($"b{i}", "class", $"b.B{i}") }, new[] { ($"b{i}", $"b{(i + 1) % 2}", "calls") });
            Assert.AreEqual(0, (await _store.LoadProjectAsync(_project)).Failed);
            var gone = CodeGraphIris.ProjectHash(_project);
            _project = kept;

            var before = await _store.DatabaseHealthAsync(kept);
            var keptTriples = before.Projects.Single(p => p.Hash == CodeGraphIris.ProjectHash(kept)).Triples;
            var goneTriples = before.Projects.Single(p => p.Hash == gone).Triples;
            Assert.IsTrue(goneTriples > 0);

            await _store.RemoveProjectGraphsAsync(gone);

            var after = await _store.DatabaseHealthAsync(kept);
            Assert.IsFalse(after.Projects.Any(p => p.Hash == gone), "né il grafo dei dati né quello dello stato");
            Assert.AreEqual(keptTriples, after.Projects.Single(p => p.Hash == CodeGraphIris.ProjectHash(kept)).Triples, "l'altro progetto com'era");
            Assert.AreEqual(before.TotalTriples - goneTriples, after.TotalTriples, "dal database mancano solo le triple del progetto tolto");
            Assert.AreEqual(3, after.Alignment.InGraph, "gli script ricordati dell'altro progetto");
        }

        [TestMethod]
        public async Task Refuse_a_hash_that_is_not_a_project_hash()
        {
            foreach (var bad in new[] { null, "", "abc", "0123456789ABCDEF0123456789ABCDEF", "0123456789abcdef0123456789abcde> ; DROP ALL #" })
                await Assert.ThrowsExactlyAsync<ArgumentException>(() => _store.RemoveProjectGraphsAsync(bad), $"«{bad}»");
        }
    }
}
