using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using MdExplorer.Features.Services.CodeGraph;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MdExplorer.Features.Tests.CodeGraph
{
    /// <summary>Vista guidata, passo 2 del 14/10/2026: la mappa per livelli con le frecce sommate (Fuseki vero).</summary>
    [TestClass]
    public class CodeGraphMapShould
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

        private void Script(string source, IEnumerable<(string Id, string Kind, string Qn)> symbols, IEnumerable<(string From, string To, string Rel, string Conf)> edges = null)
        {
            var s = new CodeScript { Header = new CodeScriptHeader
            {
                Schema = CodeScriptParser.CurrentSchema, Kind = CodeScriptKind.Ast, Source = source, Language = "java", SourceHash = "h", Extractor = "test", ExtractorVersion = "1", GeneratedAt = "2026-10-14T00:00:00Z",
            } };
            foreach (var (id, kind, qn) in symbols) s.Symbols.Add(new ScriptSymbol { Id = id, Kind = kind, Name = qn.Split('.').Last(), QualifiedName = qn, LineStart = 1 });
            foreach (var (from, to, rel, conf) in edges ?? Enumerable.Empty<(string, string, string, string)>())
                s.Edges.Add(new ScriptEdge { SourceId = from, TargetId = to, Relation = rel, Confidence = conf, Line = 3 });
            var path = CodeScriptWriter.ScriptPathFor(_project, source, CodeScriptKind.Ast);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, CodeScriptWriter.Serialize(s));
        }

        private async Task Build()
        {
            const string J = "app/src/main/java/com/acme/";
            Script(J + "order/OrderService.java", new[] { ("os", "class", "com.acme.order.OrderService"), ("save", "method", "com.acme.order.OrderService.save()") },
                new[] { ("save", "charge", "calls", "extracted") });
            Script(J + "order/OrderRepo.java", new[] { ("repo", "class", "com.acme.order.OrderRepo") });
            Script(J + "pay/Payment.java", new[] { ("pay", "class", "com.acme.pay.Payment"), ("charge", "method", "com.acme.pay.Payment.charge()"), ("ext", "external", "org.lib.X") },
                new[] { ("pay", "repo", "imports", "extracted"), ("charge", "ext", "calls", "extracted") });
            Script(J + "App.java", new[] { ("app", "class", "com.acme.App"), ("main", "method", "com.acme.App.main()") },
                new[] { ("main", "save", "calls", "inferred"), ("main", "util", "calls", "extracted") });
            Script("lib/Util.java", new[] { ("utilc", "class", "Util"), ("util", "method", "Util.run()") });
            var load = await _store.LoadProjectAsync(_project);
            Assert.AreEqual(0, load.Failed, load.FirstError);
        }

        [TestMethod]
        public async Task Compact_the_folder_chain_and_sum_the_arrows_between_the_parts()
        {
            await Build();
            var map = await _store.MapAsync(_project, "app", new[] { "app", "lib" });

            Assert.AreEqual("folders", map.Level);
            Assert.AreEqual("app/src/main/java/com/acme", map.Folder, "src/main/java/com/acme si attraversa da sola");
            Assert.AreEqual(4, map.Files);
            var order = map.Groups.Single(g => g.Label == "order");
            Assert.AreEqual("app/src/main/java/com/acme/order", order.Folder);
            Assert.AreEqual(2, order.Files);
            Assert.AreEqual(1, map.Groups.Single(g => g.Kind == "files").Files, "App.java sta sciolto nella cartella");

            var orderToPay = map.Links.Single(l => l.From == order.Id && l.To == "app/src/main/java/com/acme/pay");
            Assert.AreEqual(1, orderToPay.Count);
            Assert.AreEqual(1, orderToPay.ByRelation["calls"]);
            Assert.IsFalse(map.Links.Any(l => l.ByRelation.ContainsKey("imports")), "gli imports non fanno frecce");
            var looseToOrder = map.Links.Single(l => l.From == "__files" && l.To == order.Id);
            Assert.AreEqual(1, looseToOrder.ByConfidence["inferred"], "la certezza resta visibile");
            Assert.AreEqual(1, map.Links.Single(l => l.From == "__files" && l.To == "__out").Count, "la chiamata verso lib esce di qui");
            Assert.AreEqual("app/src/main/java/com", map.Groups.Single(g => g.Kind == "outside").Folder);
        }

        [TestMethod]
        public async Task Show_the_programs_with_the_arrows_between_them()
        {
            await Build();
            var map = await _store.MapAsync(_project, "", new[] { "app", "lib" });

            Assert.AreEqual("programs", map.Level);
            CollectionAssert.AreEquivalent(new[] { "app", "lib" }, map.Groups.Select(g => g.Id).ToArray());
            Assert.AreEqual(4, map.Groups.Single(g => g.Id == "app").Files);
            var link = map.Links.Single();
            Assert.AreEqual(("app", "lib", 1), (link.From, link.To, link.Count));
        }

        /// <summary>
        /// 02/12/2026: la pagina apre un livello senza frecce e chiede le frecce di una parte alla volta. Devono essere le stesse
        /// della mappa intera: per ogni parte, esattamente le frecce che nella mappa intera partono da lei o ci arrivano.
        /// </summary>
        private async Task AssertPartByPartEqualsWhole(string folder, string[] programs)
        {
            var whole = await _store.MapAsync(_project, folder, programs);
            var parts = await _store.MapPartsAsync(_project, folder, programs);

            Assert.AreEqual(0, parts.Links.Count, "il livello senza frecce");
            Assert.AreEqual((whole.Level, whole.Folder, whole.Files, whole.Symbols, whole.HiddenGroups), (parts.Level, parts.Folder, parts.Files, parts.Symbols, parts.HiddenGroups));
            string Shape(CodeGraphMapGroup x) => $"{x.Id}|{x.Kind}|{x.Label}|{x.Folder}|{x.Files}|{x.Symbols}";
            CollectionAssert.AreEqual(whole.Groups.Where(x => x.Kind != "outside").Select(Shape).ToList(), parts.Groups.Select(Shape).ToList(), "le stesse parti, con gli stessi numeri");

            string Text(CodeGraphMapLink l) => $"{l.From} → {l.To}: {l.Count} [{string.Join(",", l.ByRelation.OrderBy(x => x.Key).Select(x => x.Key + "=" + x.Value))}] [{string.Join(",", l.ByConfidence.OrderBy(x => x.Key).Select(x => x.Key + "=" + x.Value))}]";
            var seen = new HashSet<string>();
            foreach (var part in parts.Groups)
            {
                var asked = (await _store.MapPartLinksAsync(_project, folder, part.Id, programs)).Select(Text).OrderBy(x => x, StringComparer.Ordinal).ToList();
                var expected = whole.Links.Where(l => l.From == part.Id || l.To == part.Id).Select(Text).OrderBy(x => x, StringComparer.Ordinal).ToList();
                CollectionAssert.AreEqual(expected, asked, $"le frecce di «{part.Id}» in «{folder}»:\n  attese: {string.Join("; ", expected)}\n  avute: {string.Join("; ", asked)}");
                foreach (var l in asked) seen.Add(l);
            }
            Assert.AreEqual(whole.Links.Count, seen.Count, "parte per parte si ritrovano tutte le frecce della mappa intera");
        }

        [TestMethod]
        public async Task Give_part_by_part_the_same_arrows_as_the_whole_map()
        {
            await Build();
            // un programma dentro un altro, e frecce in tutti i versi: fra programmi, fra cartelle, dai file sciolti, verso fuori e da fuori
            Script("app/tools/Tool.java", new[] { ("tool", "class", "Tool"), ("toolrun", "method", "Tool.run()") },
                new[] { ("toolrun", "save", "calls", "extracted"), ("toolrun", "util", "calls", "ambiguous"), ("toolrun", "charge", "references", "inferred") });
            Script("lib/Util2.java", new[] { ("util2c", "class", "Util2"), ("util2", "method", "Util2.go()") },
                new[] { ("util2", "save", "calls", "extracted"), ("util2", "toolrun", "calls", "extracted"), ("util2", "util", "calls", "extracted") });
            { var loaded = await _store.LoadProjectAsync(_project); Assert.AreEqual(0, loaded.Failed, loaded.FirstError); }

            var whole = await _store.MapAsync(_project, "", new[] { "app", "lib", "app/tools" });
            Assert.IsTrue(whole.Links.Count >= 4, "il progetto di prova ha frecce fra i tre programmi: " + whole.Links.Count);
            await AssertPartByPartEqualsWhole("", new[] { "app", "lib", "app/tools" });
            await AssertPartByPartEqualsWhole("app", new[] { "app", "lib" });
            await AssertPartByPartEqualsWhole("app/src/main/java/com/acme", new[] { "app", "lib" });
            await AssertPartByPartEqualsWhole("lib", new[] { "app", "lib" });

            await Assert.ThrowsExactlyAsync<ArgumentException>(() => _store.MapPartLinksAsync(_project, "", "non-esiste", new[] { "app", "lib" }));
            await Assert.ThrowsExactlyAsync<ArgumentException>(() => _store.MapPartLinksAsync(_project, "app", "app/non-esiste", new[] { "app", "lib" }));
        }

        [TestMethod]
        public async Task Give_part_by_part_the_same_arrows_also_for_the_gathered_folders_and_across_several_queries()
        {
            // più cartelle del limite (alcune finiscono in «+N altre») e più file di una domanda sola in una parte
            for (var i = 0; i < CodeGraphStore.MapMaxGroups + 3; i++)
                Script($"big/m{i:00}/F.java", new[] { ($"c{i}", "class", $"m{i}.F") }, i > 0 ? new[] { ($"c{i}", "c0", "calls", "extracted"), ($"c{i}", $"c{(i + 5) % (CodeGraphStore.MapMaxGroups + 3)}", "references", "inferred") } : null);
            for (var i = 0; i < CodeGraphStore.MapFilesPerQuery + 7; i++)
                Script($"big/wide/W{i:000}.java", new[] { ($"w{i}", "class", $"wide.W{i}") }, new[] { ($"w{i}", $"c{i % 9}", "calls", "extracted"), ($"w{i}", $"w{(i + 1) % 50}", "calls", "extracted") });
            Script("big/m01/G.java", new[] { ("g1", "class", "m1.G") }, new[] { ("g1", "w3", "calls", "extracted"), ("g1", $"w{CodeGraphStore.MapFilesPerQuery + 2}", "calls", "extracted") });
            { var loaded = await _store.LoadProjectAsync(_project); Assert.AreEqual(0, loaded.Failed, loaded.FirstError); }

            await AssertPartByPartEqualsWhole("big", new[] { "big" });

            // un blocco alla volta, come li chiede la pagina: sommati sono la risposta intera
            var wide = "big/wide";
            var whole = await _store.MapPartLinksAsync(_project, "big", wide, new[] { "big" });
            var first = await _store.MapPartLinksBlockAsync(_project, "big", wide, 0, new[] { "big" });
            Assert.AreEqual(2, first.Blocks, "più file di una domanda: due blocchi");
            var second = await _store.MapPartLinksBlockAsync(_project, "big", wide, 1, new[] { "big" });
            var summed = first.Links.Concat(second.Links).GroupBy(l => (l.From, l.To))
                .Select(x => $"{x.Key.From} → {x.Key.To}: {x.Sum(l => l.Count)} calls={x.Sum(l => l.ByRelation.GetValueOrDefault("calls"))} extracted={x.Sum(l => l.ByConfidence.GetValueOrDefault("extracted"))}").OrderBy(x => x, StringComparer.Ordinal).ToList();
            var expected = whole.Select(l => $"{l.From} → {l.To}: {l.Count} calls={l.ByRelation.GetValueOrDefault("calls")} extracted={l.ByConfidence.GetValueOrDefault("extracted")}").OrderBy(x => x, StringComparer.Ordinal).ToList();
            CollectionAssert.AreEqual(expected, summed);
            Assert.IsTrue(first.Links.Count > 0 && second.Links.Count > 0, "tutti e due i blocchi portano frecce");
            await Assert.ThrowsExactlyAsync<ArgumentException>(() => _store.MapPartLinksBlockAsync(_project, "big", wide, 2, new[] { "big" }));
        }

        [TestMethod]
        public async Task Gather_the_smaller_folders_beyond_the_limit()
        {
            for (var i = 0; i < CodeGraphStore.MapMaxGroups + 3; i++)
                Script($"big/m{i:00}/F.java", new[] { ($"c{i}", "class", $"m{i}.F") }, i > 0 ? new[] { ($"c{i}", "c0", "calls", "extracted") } : null);
            await _store.LoadProjectAsync(_project);

            var map = await _store.MapAsync(_project, "big", new[] { "big" });

            Assert.AreEqual(3, map.HiddenGroups);
            Assert.AreEqual(CodeGraphStore.MapMaxGroups + 1, map.Groups.Count);
            Assert.IsTrue(map.Links.Any(l => l.From == "__more"), "le frecce delle cartelle raccolte restano, sul gruppo «+N»");
        }
    }
}
