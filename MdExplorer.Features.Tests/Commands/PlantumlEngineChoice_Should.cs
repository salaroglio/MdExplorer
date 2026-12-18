using System;
using MdExplorer.Features.Commands;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MdExplorer.Features.Tests.Commands
{
    /// <summary>
    /// Il motore dei diagrammi scelto dal documento (sprint docs-internal/Sprints/2026-12-18-PlantUML-In-Rust.md, D5).
    /// </summary>
    [TestClass]
    public class PlantumlEngineChoice_Should
    {
        private static string Doc(string yaml) => $"---\n{yaml}\n---\n\n# Titolo\n";

        [TestMethod]
        public void Stay_on_java_without_the_key()
        {
            Assert.AreEqual(PlantumlEngine.Java, PlantumlEngineChoice.Of("# Solo testo\n"));
            Assert.AreEqual(PlantumlEngine.Java, PlantumlEngineChoice.Of(Doc("title: Uno\nmde:\n  author: Carlo")));
            Assert.AreEqual(PlantumlEngine.Java, PlantumlEngineChoice.Of(Doc("mde:\n  render:\n    altro: x")));
        }

        [TestMethod]
        public void Read_the_engine_under_mde()
        {
            Assert.AreEqual(PlantumlEngine.Rust, PlantumlEngineChoice.Of(Doc("title: Uno\nmde:\n  render:\n    plantuml: rust")));
            Assert.AreEqual(PlantumlEngine.Rust, PlantumlEngineChoice.Of(Doc("mde:\n  render:\n    plantuml: Rust")));
            Assert.AreEqual(PlantumlEngine.Java, PlantumlEngineChoice.Of(Doc("mde:\n  render:\n    plantuml: java")));
        }

        [TestMethod]
        public void Not_read_the_key_at_the_top_level()
        {
            Assert.AreEqual(PlantumlEngine.Java, PlantumlEngineChoice.Of(Doc("render:\n  plantuml: rust")),
                "chiave nuova: solo sotto mde:");
        }

        [TestMethod]
        public void Refuse_an_unknown_engine_naming_the_allowed_ones()
        {
            var ex = Assert.ThrowsExactly<InvalidOperationException>(
                () => PlantumlEngineChoice.Of(Doc("mde:\n  render:\n    plantuml: rsut")));
            StringAssert.Contains(ex.Message, "rsut");
            StringAssert.Contains(ex.Message, "'java'");
            StringAssert.Contains(ex.Message, "'rust'");
        }

        [TestMethod]
        public void Keep_the_two_drawings_apart_in_the_cache()
        {
            const string code = "@startuml\nA -> B\n@enduml\n";
            Assert.AreEqual(code, PlantumlEngineChoice.CacheKey(code, PlantumlEngine.Java), "i disegni Java di oggi restano validi");
            Assert.AreNotEqual(code, PlantumlEngineChoice.CacheKey(code, PlantumlEngine.Rust));
        }

        [TestMethod]
        public void Know_render_as_a_key_of_mde()
        {
            CollectionAssert.Contains(new System.Collections.Generic.List<string>(MdExplorer.Features.Yaml.MdeFrontMatter.MdeKeys), "render",
                "la migrazione OKF la riconosce");
        }
    }
}
