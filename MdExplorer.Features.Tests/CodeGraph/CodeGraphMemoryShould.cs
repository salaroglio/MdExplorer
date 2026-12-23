using System.Linq;
using MdExplorer.Features.Services.CodeGraph;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using VDS.RDF;

namespace MdExplorer.Features.Tests.CodeGraph
{
    /// <summary>Rileggere i grafi del codice non deve lasciare niente in memoria (23/12/2026).</summary>
    [TestClass]
    public class CodeGraphMemoryShould
    {
        [TestMethod]
        public void Not_keep_the_addresses_of_the_scripts_it_reads()
        {
            UriFactory.Root.InternUris = true;   // com'è appena caricata la libreria
            CodeScriptTurtle.Read(CodeScriptWriter.Serialize(Script()), "a.ast.ttl");
            Assert.IsFalse(UriFactory.Root.InternUris);
        }

        [TestMethod]
        public void Share_equal_texts_without_changing_the_script()
        {
            var script = CodeScriptTurtle.Read(CodeScriptWriter.Serialize(Script()), "a.ast.ttl");
            var before = CodeScriptWriter.Serialize(script);
            new CodeScriptStrings().Share(script);
            Assert.AreEqual(before, CodeScriptWriter.Serialize(script));
            Assert.AreSame(script.Symbols.Single(s => s.Name == "due").Id, script.Edges[0].TargetId);
        }

        private static CodeScript Script()
        {
            var s = new CodeScript { Header = new CodeScriptHeader { Schema = CodeScriptParser.CurrentSchema, Kind = CodeScriptKind.Ast, Source = "a.toy", Language = "toy", SourceHash = "h", Extractor = "toy", ExtractorVersion = "1" } };
            foreach (var n in new[] { "uno", "due" })
                s.Symbols.Add(new ScriptSymbol { Id = "sym-" + n, Kind = "function", Name = n, QualifiedName = "a." + n, Visibility = "public" });
            s.Edges.Add(new ScriptEdge { SourceId = "sym-uno", TargetId = "sym-due", Relation = "calls", Confidence = "extracted", Line = 3 });
            return s;
        }
    }
}
