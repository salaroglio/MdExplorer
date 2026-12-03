using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using MdExplorer.Features.Services.CodeGraph;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MdExplorer.Features.Tests.CodeGraph
{
    /// <summary>
    /// Sonda dei tempi dell'anteprima della descrizione (03/12/2026): gli stessi passi di CodeDocJobService.BuildPlanAsync,
    /// uno alla volta, su una cartella finta di N file. Gira solo con MDE_PREVIEW_PROBE_FILES=N.
    /// </summary>
    [TestClass]
    public class CodeDocPreviewTimingProbe
    {
        [TestMethod]
        public void Time_each_step_of_the_description_preview()
        {
            if (!int.TryParse(Environment.GetEnvironmentVariable("MDE_PREVIEW_PROBE_FILES"), out var files) || files <= 0) { Assert.Inconclusive("sonda: MDE_PREVIEW_PROBE_FILES=N"); return; }
            const int perFile = 8;
            // MDE_PREVIEW_PROBE_KEEP=cartella: i file restano lì, per provare il servizio vero su una cartella di quelle dimensioni
            var keep = Environment.GetEnvironmentVariable("MDE_PREVIEW_PROBE_KEEP");
            var project = !string.IsNullOrEmpty(keep) ? keep : Path.Combine(Path.GetTempPath(), "mde-preview-probe-" + Guid.NewGuid().ToString("N"));
            try
            {
                var rnd = new Random(7);
                var text = string.Join(" ", Enumerable.Repeat("descrizione di prova del simbolo, lunga come una vera", 9));
                var sw = Stopwatch.StartNew();
                for (var f = 0; f < files; f++)
                {
                    var source = $"src/p{f / 500}/File{f}.cs";
                    var ast = new CodeScript { Header = new CodeScriptHeader { Schema = CodeScriptParser.CurrentSchema, Kind = CodeScriptKind.Ast, Source = source, Language = "csharp", SourceHash = "h", Extractor = "roslyn", ExtractorVersion = "1" } };
                    var doc = new CodeScript { Header = new CodeScriptHeader { Schema = CodeScriptParser.CurrentSchema, Kind = CodeScriptKind.Doc, Source = source, WrittenBy = "t", WrittenAt = "now" } };
                    ast.Symbols.Add(new ScriptSymbol { Id = $"c{f}", Kind = "class", Name = $"C{f}", QualifiedName = $"Demo.C{f}", LineStart = 1, LineEnd = 400, Signature = $"public class C{f}" });
                    for (var m = 0; m < perFile; m++)
                    {
                        var id = $"f{f}_{m}";
                        var s = new ScriptSymbol { Id = id, Kind = "method", Name = "M" + m, QualifiedName = $"Demo.C{f}.M{m}()", LineStart = 10 + m * 40, LineEnd = 45 + m * 40, Signature = $"public int M{m}()", ReturnType = "int", ParentId = $"c{f}", BodyHash = "b" + m };
                        ast.Symbols.Add(s);
                        for (var k = 0; k < 3; k++)
                            ast.Edges.Add(new ScriptEdge { SourceId = id, TargetId = $"f{rnd.Next(files)}_{rnd.Next(perFile)}", Relation = "calls", Confidence = "extracted", Line = 12 + m * 40 + k });
                        if (rnd.Next(10) < 8) doc.SymbolDocs.Add(new ScriptSymbolDoc { SymbolId = id, Summary = text, SignatureHash = CodeDocPlanner.SignatureHash(s, Array.Empty<ScriptParameter>()), BodyHash = s.BodyHash, ContextHash = "vecchio", PromptVersion = "1" });
                    }
                    var astPath = CodeScriptWriter.ScriptPathFor(project, source, CodeScriptKind.Ast);
                    Directory.CreateDirectory(Path.GetDirectoryName(astPath));
                    File.WriteAllText(astPath, CodeScriptWriter.Serialize(ast), Encoding.UTF8);
                    File.WriteAllText(CodeScriptWriter.ScriptPathFor(project, source, CodeScriptKind.Doc), CodeScriptWriter.Serialize(doc), Encoding.UTF8);
                }
                var root = CodeGraphPaths.GetScriptsRoot(project);
                Console.WriteLine($"preparati {files} file ({Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories).Sum(x => new FileInfo(x).Length) / 1048576} MB) in {sw.Elapsed.TotalSeconds:0.0} s");

                sw.Restart();
                var asts = new List<(CodeScript Ast, string DocPath, string DocRel)>();
                foreach (var astPath in Directory.EnumerateFiles(root, "*" + CodeGraphPaths.AstScriptSuffix, SearchOption.AllDirectories).OrderBy(x => x, StringComparer.Ordinal))
                {
                    var a = CodeScriptParser.Parse(File.ReadAllText(astPath, Encoding.UTF8), CodeGraphPaths.ToProjectRelative(project, astPath));
                    var docPath = CodeScriptWriter.ScriptPathFor(project, a.Header.Source, CodeScriptKind.Doc);
                    asts.Add((a, docPath, CodeGraphPaths.ToProjectRelative(project, docPath)));
                }
                Console.WriteLine($"1 lettura dei file di analisi: {sw.Elapsed.TotalSeconds:0.0} s");

                sw.Restart();
                var existingOf = new Dictionary<string, CodeScript>(StringComparer.Ordinal);
                var summaries = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (var f in asts)
                {
                    var existing = CodeDocPlanner.ReadScriptOrNull(f.DocPath, f.DocRel);
                    if (existing != null) { CodeDocPlanner.RealignBodyHashes(f.Ast, existing, () => null); CodeDocPlanner.TrivialDocs(f.Ast, existing, "it", false); CodeDocPlanner.DropOrphans(existing, f.Ast); }
                    existingOf[f.Ast.Header.Source] = existing;
                    if (existing != null) foreach (var d in existing.SymbolDocs) summaries[d.SymbolId] = d.Summary;
                }
                Console.WriteLine($"2 lettura delle descrizioni: {sw.Elapsed.TotalSeconds:0.0} s");

                sw.Restart();
                var graph = new CodeDocGraph(asts.Select(x => x.Ast));
                Console.WriteLine($"3 grafo delle chiamate: {sw.Elapsed.TotalSeconds:0.0} s");

                sw.Restart();
                string Summary(string id) => summaries.TryGetValue(id, out var x) ? x : null;
                var all = new CodeDocAssessment();
                var candidates = new List<CodeDocCandidate>();
                foreach (var f in asts)
                {
                    var a = CodeDocPlanner.Assess(f.Ast, existingOf[f.Ast.Header.Source], false, false, id => graph.ContextHash(id, Summary), "1");
                    candidates.AddRange(a.Candidates);
                    foreach (var kv in a.Counts) all.Counts[kv.Key] = all.Count(kv.Key) + kv.Value;
                    all.Rewritten.UnionWith(a.Rewritten);
                    foreach (var kv in a.Followable) all.Followable[kv.Key] = kv.Value;
                }
                Console.WriteLine($"4 giudizio di ogni descrizione: {sw.Elapsed.TotalSeconds:0.0} s ({string.Join(", ", all.Counts.Select(kv => kv.Key + " " + kv.Value))})");

                sw.Restart();
                var cascade = CodeDocPlanner.Cascade(all, graph);
                Console.WriteLine($"5 cascata: {sw.Elapsed.TotalSeconds:0.0} s ({cascade.Count})");

                sw.Restart();
                var groups = graph.Plan(candidates);
                Console.WriteLine($"6 piano delle richieste: {sw.Elapsed.TotalSeconds:0.0} s ({groups.Count} richieste)");

                sw.Restart();
                var bytes = Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories).Sum(x => new FileInfo(x).Length);
                Console.WriteLine($"7 peso dei file su disco: {sw.Elapsed.TotalSeconds:0.0} s");
            }
            finally { if (string.IsNullOrEmpty(keep)) try { Directory.Delete(project, true); } catch (IOException) { } }
        }
    }
}
