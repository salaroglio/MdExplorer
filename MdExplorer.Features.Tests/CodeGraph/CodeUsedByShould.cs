using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using MdExplorer.Features.Services.CodeGraph;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MdExplorer.Features.Tests.CodeGraph
{
    /// <summary>
    /// 14/12/2026, dal cliente: «quali file della cartella usano questa funzione?» non ha avuto risposta dal grafo. Due cause,
    /// tutte e due qui: il nome chiesto in minuscolo mentre il sorgente (un linguaggio che non distingue le maiuscole) lo scrive
    /// in maiuscolo, e «chi chiama» che dà i primi 50 chiamanti — tutti dello stesso file — senza dire che ce ne sono altri.
    /// </summary>
    [TestClass]
    public class CodeUsedByShould
    {
        private string _root;
        private string _project;
        private CodeGraphStore _store;

        /// <summary>Un file con le funzioni date; ognuna chiama i simboli (id) dati.</summary>
        private void Script(string source, string[] functions, params string[] calls)
        {
            var lines = $"{{\"schema\":1,\"kind\":\"ast\",\"source\":\"{source}\",\"language\":\"toy\",\"sourceHash\":\"h\",\"extractor\":\"declarative\",\"extractorVersion\":\"2\",\"generatedAt\":\"2026-12-14T10:00:00Z\"}}\n" +
                string.Concat(functions.Select((n, i) => $"{{\"type\":\"symbol\",\"id\":\"{source}:{n}\",\"kind\":\"function\",\"name\":\"{n}\",\"qualifiedName\":\"{source}:{n}\",\"lineStart\":{i * 10 + 1},\"lineEnd\":{i * 10 + 9},\"signature\":\"PROC {n}\"}}\n")) +
                string.Concat(functions.SelectMany((n, i) => calls.Select(c => $"{{\"type\":\"edge\",\"sourceId\":\"{source}:{n}\",\"targetId\":\"{c}\",\"relation\":\"calls\",\"confidence\":\"extracted\",\"line\":{i * 10 + 3}}}\n")));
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
            const string scan = "lib/Scan.toy:SCANINIT";
            Script("lib/Scan.toy", new[] { "SCANINIT", "Other" });
            // il primo file in ordine alfabetico ha da solo più di 50 chiamanti: riempie la risposta di «chi chiama»
            Script("so/A.toy", Enumerable.Range(0, 60).Select(i => $"Step{i:00}").ToArray(), scan);
            Script("so/B.toy", new[] { "Run" }, scan);
            Script("so/C.toy", new[] { "Run" }, scan);
            Script("so/Quiet.toy", new[] { "Run" }, "lib/Scan.toy:Other");
            Script("elsewhere/D.toy", new[] { "Run" }, scan);
            var outcome = await _store.LoadProjectAsync(_project, compact: false);
            Assert.AreEqual(0, outcome.Failed, outcome.FirstError);
        }

        [TestCleanup]
        public void Cleanup()
        {
            if (_root != null) try { Directory.Delete(_root, true); } catch { /* best effort */ }
        }

        [TestMethod]
        public async Task Find_the_symbol_whatever_the_case_the_question_uses()
        {
            var exact = await _store.SymbolsNamedAsync(_project, "SCANINIT");
            Assert.AreEqual("lib/Scan.toy:SCANINIT", exact.Symbols.Single().QualifiedName);
            Assert.IsFalse(exact.IgnoringCase);

            var lower = await _store.SymbolsNamedAsync(_project, "scaninit");
            Assert.AreEqual("lib/Scan.toy:SCANINIT", lower.Symbols.Single().QualifiedName, "il sorgente lo scrive in maiuscolo");
            Assert.IsTrue(lower.IgnoringCase, "e chi chiede lo sa");

            Assert.AreEqual(0, (await _store.SymbolsNamedAsync(_project, "scan")).Symbols.Count, "un pezzo del nome non è il nome");
            Assert.AreEqual(0, (await _store.SymbolsNamedAsync(_project, "nowhere")).Symbols.Count);
        }

        /// <summary>Tutti gli strumenti partono da qui: la catena delle chiamate (chi chiama, impatto, who-reaches) non parte se il nome non si risolve.</summary>
        [TestMethod]
        public async Task Resolve_the_name_in_another_case_before_taking_it_as_a_piece_of_a_name()
        {
            var lower = await _store.ResolveAsync(_project, "scaninit");
            Assert.AreEqual("lib/Scan.toy:SCANINIT", lower.Single().QualifiedName);

            // «run» è il nome intero di quattro funzioni e un pezzo di nessun'altra: restano quelle, anche solo sotto una cartella
            Assert.AreEqual(4, (await _store.ResolveAsync(_project, "run")).Count);
            Assert.AreEqual(3, (await _store.ResolveAsync(_project, "run", "so/", null)).Count);

            // un pezzo di nome resta un pezzo di nome, come prima
            CollectionAssert.Contains((await _store.ResolveAsync(_project, "scanin")).Select(x => x.Name).ToArray(), "SCANINIT");
        }

        [TestMethod]
        public async Task List_every_file_that_uses_the_symbol_where_the_callers_tool_shows_one()
        {
            var id = (await _store.SymbolsNamedAsync(_project, "scaninit")).Symbols.Single().Id;

            var callers = await _store.NeighborsAsync(_project, id, "calls", "in", 1, 50);
            Assert.AreEqual(50, callers.Count);
            CollectionAssert.DoesNotContain(callers.Select(c => c.Path).Distinct().ToArray(), "so/B.toy", "il difetto: 50 righe in ordine di nome, e due file che la usano non ci sono");

            var files = await _store.UsedByAsync(_project, new[] { id }, "calls");
            CollectionAssert.AreEqual(new[] { "elsewhere/D.toy", "so/A.toy", "so/B.toy", "so/C.toy" }, files.Select(f => f.Path).ToArray());
            Assert.AreEqual(60, files.Single(f => f.Path == "so/A.toy").Callers);
            Assert.AreEqual(3, files.Single(f => f.Path == "so/A.toy").FirstLine);
            Assert.IsFalse(files.Any(f => f.Path == "so/Quiet.toy"), "chiama un'altra funzione dello stesso file");
            Assert.AreEqual(0, (await _store.UsedByAsync(_project, new[] { id }, "inherits")).Count);
        }
    }
}
