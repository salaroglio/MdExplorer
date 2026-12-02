using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using MdExplorer.Features.Services.CodeGraph;
using MdExplorer.Features.Services.KnowledgeGraph;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MdExplorer.Features.Tests.CodeGraph
{
    /// <summary>
    /// 02/12/2026, dal cliente: dopo ogni caricamento il ricollegamento dell'SQL chiedeva al grafo TUTTE le frecce con un
    /// riferimento scritto, e su un grafo grande la domanda scadeva a 15 secondi — anche caricando sole descrizioni. Ora parte
    /// da ciò che è cambiato nel caricamento. Qui: il risultato è quello giusto in qualunque ordine entrino, cambino ed escano
    /// database e codice; con sole descrizioni non si chiede niente; un ricollegamento da rifare si rifà su tutto il grafo.
    /// </summary>
    [TestClass]
    public class CodeSqlRelinkIncrementalShould
    {
        private static readonly string[] Names = { "ALFA", "BETA", "GAMMA", "DELTA", "OMEGA" };

        private CodeGraphStore _store;
        private Recorder _recorder;
        private string _root, _project, _vb, _db;

        /// <summary>Il client vero, che in più ricorda il testo di ogni domanda e di ogni scrittura.</summary>
        public class Recorder : DispatchProxy
        {
            public IFusekiClient Inner;
            public readonly List<string> Sparql = new();
            protected override object Invoke(MethodInfo method, object[] args)
            {
                if (method.Name is "QueryAsync" or "UpdateAsync" && args.Length > 2 && args[2] is string text) lock (Sparql) Sparql.Add(text);
                return method.Invoke(Inner, args);
            }
        }

        [TestInitialize]
        public void Setup()
        {
            var client = DispatchProxy.Create<IFusekiClient, Recorder>();
            _recorder = (Recorder)(object)client;
            _recorder.Inner = FusekiFixture.NewClient();
            _store = new CodeGraphStore(FusekiFixture.ManagerOrInconclusive(), client, NullLogger<CodeGraphStore>.Instance);
            _root = Path.Combine(Path.GetTempPath(), "mde-sqlrelink-tests", Guid.NewGuid().ToString("N"));
            _project = Path.Combine(_root, "project");
            _vb = Path.Combine(_project, "program", "vb");
            _db = Path.Combine(_project, "program", "db");
            Directory.CreateDirectory(_vb); Directory.CreateDirectory(_db);
            SetDatabaseLanguage(true);
        }

        [TestCleanup]
        public void Cleanup() { try { Directory.Delete(_root, true); } catch { } }

        [TestMethod]
        public async Task Give_the_right_arrows_whatever_enters_changes_or_leaves()
        {
            foreach (var seed in new[] { 7, 20261202 })
            {
                var random = new Random(seed);
                var procs = new Dictionary<string, HashSet<string>>();          // file del database → procedure
                var calls = new Dictionary<string, List<string>>();             // classe VB → nomi come sono scritti nell'SQL
                for (var step = 0; step < 14; step++)
                {
                    var what = $"seme {seed}, passo {step}";
                    // il database: un file entra, cambia o esce
                    if (random.Next(3) > 0)
                    {
                        var file = "f" + random.Next(3);
                        var chosen = Names.Where(_ => random.Next(3) == 0).ToHashSet();
                        if (chosen.Count == 0 || random.Next(5) == 0) { procs.Remove(file); RemoveSource(_db, file + ".toy"); }
                        else { procs[file] = chosen; WriteToy(file, chosen); }
                    }
                    // il codice: una classe entra, cambia, si rianalizza uguale, o esce
                    if (random.Next(3) > 0)
                    {
                        var cls = "C" + random.Next(3);
                        if (calls.ContainsKey(cls) && random.Next(4) == 0) EmitVb(cls, calls[cls]);          // rianalizzata: torna ai nodi esterni
                        else if (calls.ContainsKey(cls) && random.Next(5) == 0) { calls.Remove(cls); RemoveSource(_vb, cls + ".vb"); }
                        else
                        {
                            var written = Names.Where(_ => random.Next(2) == 0)
                                .Select(n => (random.Next(3) == 0 ? "GEST." : "") + (random.Next(2) == 0 ? n.ToLowerInvariant() : n)).ToList();
                            calls[cls] = written;
                            EmitVb(cls, written);
                        }
                    }

                    var outcome = await _store.LoadProjectAsync(_project);
                    Assert.AreEqual(0, outcome.Failed, $"{what}: {outcome.FirstError}");

                    // la verità, senza passare dal grafo: una procedura si collega se UN solo file del database la definisce
                    foreach (var (cls, written) in calls)
                    {
                        var expected = string.Join(" ", written.Select(w => w.Split('.').Last().ToUpperInvariant()).OrderBy(n => n, StringComparer.Ordinal)
                            .Select(n => n + ":" + (procs.Values.Count(set => set.Contains(n)) == 1 ? "function" : "external")));
                        Assert.AreEqual(expected, await Targets(cls), $"{what}, classe {cls}; database: {string.Join(" | ", procs.Select(p => p.Key + "=" + string.Join(",", p.Value)))}");
                    }
                    Assert.AreEqual(0, (await _store.SqlRelinkOwedAsync(_project)).Count, $"{what}: guardando tutto il grafo non deve restare niente da ricollegare");
                    Assert.AreEqual("ok:toy", await _store.SqlRelinkStateAsync(_project), what);
                }
                // si riparte da un progetto vuoto per il seme dopo
                foreach (var f in Directory.GetFiles(_db).Concat(Directory.GetFiles(_vb))) RemoveSource(Path.GetDirectoryName(f), Path.GetFileName(f));
                await _store.LoadProjectAsync(_project);
            }
        }

        [TestMethod]
        public async Task Ask_the_graph_nothing_when_only_descriptions_are_loaded()
        {
            WriteToy("f0", new[] { "ALFA" });
            EmitVb("C0", new[] { "alfa", "BETA" });
            await _store.LoadProjectAsync(_project);
            Assert.AreEqual("ALFA:function BETA:external", await Targets("C0"));

            var run = (await _store.ResolveAsync(_project, "C0.Run")).Single(x => x.Kind == "method").Id;
            var doc = new CodeScript { Header = new CodeScriptHeader { Schema = CodeScriptParser.CurrentSchema, Kind = CodeScriptKind.Doc, Source = "program/vb/C0.vb", WrittenBy = "prova", WrittenAt = "2026-12-02T00:00:00Z" } };
            doc.SymbolDocs.Add(new ScriptSymbolDoc { SymbolId = run, Summary = "Esegue due istruzioni SQL.", SignatureHash = "x" });
            var path = CodeScriptWriter.ScriptPathFor(_project, "program/vb/C0.vb", CodeScriptKind.Doc);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, CodeScriptWriter.Serialize(doc));

            lock (_recorder.Sparql) _recorder.Sparql.Clear();
            var outcome = await _store.LoadProjectAsync(_project);

            Assert.AreEqual((1, 0), (outcome.Loaded, outcome.Failed), outcome.FirstError);
            List<string> asked;
            lock (_recorder.Sparql) asked = _recorder.Sparql.ToList();
            Assert.IsFalse(asked.Any(q => q.Contains("code:written ?w")), "nessuna domanda sulle frecce ricollegate");
            Assert.IsFalse(asked.Any(q => q.Contains("code:sqlRelink") && q.Contains(CodeGraphStore.SqlRelinkPending)), "le descrizioni non aprono un ricollegamento");
            Assert.IsFalse(asked.Any(q => q.Contains("code:language \"sql\"") && q.TrimStart().Contains("SELECT")), "nessuna domanda sui nodi esterni dell'SQL");
            Assert.AreEqual("ALFA:function BETA:external", await Targets("C0"));
        }

        [TestMethod]
        public async Task Redo_it_over_the_whole_graph_when_the_database_languages_change()
        {
            WriteToy("f0", new[] { "ALFA" });
            EmitVb("C0", new[] { "alfa" });
            await _store.LoadProjectAsync(_project);
            Assert.AreEqual("ALFA:function", await Targets("C0"));

            // il linguaggio non è più «database»: nessuno script è cambiato, ma le frecce tornano ai nodi esterni
            SetDatabaseLanguage(false);
            var back = await _store.LoadProjectAsync(_project);
            Assert.AreEqual((0, 1), (back.Loaded, back.SqlRelinked), back.FirstError);
            Assert.AreEqual("ALFA:external", await Targets("C0"));
            Assert.AreEqual("ok:", await _store.SqlRelinkStateAsync(_project));

            // e torna «database»: di nuovo senza che uno script cambi
            SetDatabaseLanguage(true);
            var again = await _store.LoadProjectAsync(_project);
            Assert.AreEqual(1, again.SqlRelinked, again.FirstError);
            Assert.AreEqual("ALFA:function", await Targets("C0"));
            Assert.AreEqual("ok:toy", await _store.SqlRelinkStateAsync(_project));
            Assert.AreEqual(0, (await _store.SqlRelinkOwedAsync(_project)).Count);
        }

        [TestMethod]
        public void Know_the_keys_a_symbol_is_found_under_and_the_name_without_its_schema()
        {
            var member = new CodeOwnerMember { MemberId = "p", MemberName = "CHIUDI", MemberQualifiedName = "db/pkg.pkb:PKG.CHIUDI" };
            CollectionAssert.AreEqual(new[] { "CHIUDI", "PKG.CHIUDI" }, CodeSqlLinker.KeysOf(member).ToArray());
            Assert.AreEqual("PKG.CHIUDI", CodeSqlLinker.WithoutSchema(" GEST.PKG.CHIUDI "));
            Assert.AreEqual("CHIUDI", CodeSqlLinker.WithoutSchema("PKG.CHIUDI"));
            Assert.IsNull(CodeSqlLinker.WithoutSchema("CHIUDI"));
            Assert.IsNull(CodeSqlLinker.WithoutSchema("CHIUDI."));
        }

        // ------------------------------------------------------------------ attrezzi

        private void SetDatabaseLanguage(bool database)
        {
            var package = Path.Combine(DeclarativeLanguage.FolderOf(_project), "toy");
            Directory.CreateDirectory(package);
            File.WriteAllText(Path.Combine(package, LanguagePackage.DefinitionFile),
                database ? DeclarativeLanguageExtractorShould.ToyDefinition.Replace("ignoreCase: true", "ignoreCase: true\ndatabase: true") : DeclarativeLanguageExtractorShould.ToyDefinition);
        }

        private void WriteToy(string file, IEnumerable<string> procedures)
        {
            var source = Path.Combine(_db, file + ".toy");
            File.WriteAllText(source, string.Concat(procedures.OrderBy(p => p, StringComparer.Ordinal).Select(p => $"PROC {p}()\nENDPROC\n")));
            // la definizione letta ogni volta: è quella che dice se il linguaggio è «database»
            Emit(new DeclarativeLanguageExtractor(CodeLanguageCatalog.ForProject(_project).ById("toy").Definition), _db, "*.toy", source);
        }

        private void EmitVb(string cls, IEnumerable<string> written)
        {
            var source = Path.Combine(_vb, cls + ".vb");
            File.WriteAllText(source,
                $"Public Class {cls}\n  Public Sub Run()\n" +
                string.Concat(written.Select(w => $"    Esegui(\"BEGIN {w}(1); END;\")\n")) +
                "  End Sub\n  Private Sub Esegui(sql As String)\n  End Sub\nEnd Class\n");
            Emit(new RoslynVisualBasicExtractor(NullLogger<RoslynVisualBasicExtractor>.Instance), _vb, "*.vb", source);
        }

        private void Emit(ICodeExtractor extractor, string folder, string pattern, string only)
        {
            var files = Directory.GetFiles(folder, pattern).OrderBy(f => f).Select(f => new CodeSourceFile(f, CodeGraphPaths.ToProjectRelative(_project, f))).ToList();
            var emit = files.Where(f => string.Equals(f.AbsolutePath, only, StringComparison.Ordinal)).ToList();
            Assert.AreEqual(1, emit.Count, only);
            foreach (var (file, script) in extractor.Extract(new CodeExtractionRequest { ProjectPath = _project, AllFiles = files, FilesToEmit = emit }).Scripts)
            {
                var path = CodeScriptWriter.ScriptPathFor(_project, file.LogicalPath, CodeScriptKind.Ast);
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path, CodeScriptWriter.Serialize(script));
            }
        }

        private void RemoveSource(string folder, string name)
        {
            var source = Path.Combine(folder, name);
            if (!File.Exists(source)) return;
            File.Delete(source);
            var script = CodeScriptWriter.ScriptPathFor(_project, CodeGraphPaths.ToProjectRelative(_project, source), CodeScriptKind.Ast);
            if (File.Exists(script)) File.Delete(script);
        }

        /// <summary>Dove vanno le chiamate SQL di <c>Run</c>: <c>NOME:function</c> (la procedura vera) o <c>NOME:external</c>.</summary>
        private async Task<string> Targets(string cls)
        {
            var run = (await _store.ResolveAsync(_project, cls + ".Run")).Single(x => x.Kind == "method").Id;
            var edges = (await _store.NeighborsAsync(_project, run, null, "out", 1, 50)).Where(e => e.Relation == "calls" && e.Other.Name != "Esegui");
            return string.Join(" ", edges.Select(e => e.Other.Name.ToUpperInvariant() + ":" + e.Other.Kind).OrderBy(x => x, StringComparer.Ordinal));
        }
    }
}
