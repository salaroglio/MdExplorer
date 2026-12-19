using System.Linq;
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
        public void Read_render_only_under_mde()
        {
            CollectionAssert.Contains(new System.Collections.Generic.List<string>(MdExplorer.Features.Yaml.MdeFrontMatter.NamespacedOnlyKeys), "render");
            CollectionAssert.DoesNotContain(new System.Collections.Generic.List<string>(MdExplorer.Features.Yaml.MdeFrontMatter.MdeKeys), "render",
                "una chiave al primo livello che la migrazione OKF sposterebbe sotto mde:");
            Assert.AreEqual(PlantumlEngine.Java, PlantumlEngineChoice.Of("---\nrender:\n  plantuml: rsut\n---\n# T\n"),
                "al primo livello non vale");
            Assert.AreEqual(MdExplorer.Features.Yaml.MdeFrontMatterForm.Namespaced,
                MdExplorer.Features.Yaml.MdeFrontMatter.Read("---\nmde:\n  render:\n    plantuml: rust\n---\n").Form);
        }

        [TestMethod]
        public void Not_move_a_top_level_render_in_the_okf_migration()
        {
            const string text = "---\nauthor: Carlo\nrender:\n  plantuml: rsut\n---\n# T\n";
            var result = MdExplorer.Features.Okf.OkfMigration.Migrate(new MdExplorer.Features.Okf.OkfFile("doc.md", text));
            Assert.AreEqual(MdExplorer.Features.Okf.OkfMigrationOutcome.Migrated, result.Outcome, result.Reason);
            CollectionAssert.AreEqual(new[] { "author" }, result.MovedKeys.ToArray(), "si sposta solo author");
            StringAssert.Contains(result.NewText, "\nrender:\n  plantuml: rsut", "render resta al primo livello");
            Assert.AreEqual(PlantumlEngine.Java, PlantumlEngineChoice.Of(result.NewText), "e dopo la migrazione non diventa attiva");
        }
    }
}
