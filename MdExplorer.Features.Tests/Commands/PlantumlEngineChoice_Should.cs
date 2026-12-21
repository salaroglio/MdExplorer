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
    
        // ── Scrittura dalla maschera «Impostazioni documento» ──────────────────────────────

        private static string W(string text, PlantumlEngine e) => PlantumlEngineChoice.Write(text, e);

        [TestMethod]
        public void Write_rust_under_a_new_mde_branch_keeping_the_rest()
        {
            var before = Doc("title: Uno\nauthor: Carlo  # io\nword_section:\n  write_toc: true");
            var after = W(before, PlantumlEngine.Rust);
            Assert.AreEqual(Doc("title: Uno\nauthor: Carlo  # io\nword_section:\n  write_toc: true\nmde:\n  render:\n    plantuml: rust"), after);
            Assert.AreEqual(PlantumlEngine.Rust, PlantumlEngineChoice.Of(after));
        }

        [TestMethod]
        public void Write_rust_inside_the_existing_mde_and_render_branches()
        {
            Assert.AreEqual(Doc("title: Uno\nmde:\n    author: Carlo\n    render:\n        plantuml: rust\naltro: x"),
                W(Doc("title: Uno\nmde:\n    author: Carlo\naltro: x"), PlantumlEngine.Rust), "il rientro è quello del documento");
            Assert.AreEqual(Doc("mde:\n  render:\n    tema: scuro\n    plantuml: rust"),
                W(Doc("mde:\n  render:\n    tema: scuro"), PlantumlEngine.Rust));
            Assert.AreEqual(Doc("mde:\n  render:\n    plantuml: rust\n  author: Carlo"),
                W(Doc("mde:\n  render:\n    plantuml: java\n  author: Carlo"), PlantumlEngine.Rust), "il valore si cambia sul posto");
        }

        [TestMethod]
        public void Write_java_by_removing_the_key_and_the_branches_left_empty()
        {
            Assert.AreEqual(Doc("title: Uno"), W(Doc("title: Uno\nmde:\n  render:\n    plantuml: rust"), PlantumlEngine.Java));
            Assert.AreEqual(Doc("mde:\n  author: Carlo"), W(Doc("mde:\n  render:\n    plantuml: rust\n  author: Carlo"), PlantumlEngine.Java));
            Assert.AreEqual(Doc("mde:\n  render:\n    tema: scuro"), W(Doc("mde:\n  render:\n    plantuml: rust\n    tema: scuro"), PlantumlEngine.Java));
            var untouched = Doc("title: Uno\nmde:\n  author: Carlo");
            Assert.AreEqual(untouched, W(untouched, PlantumlEngine.Java), "senza chiave non cambia niente");
        }

        [TestMethod]
        public void Go_back_and_forth_to_the_same_document()
        {
            var before = Doc("title: Uno\nmde:\n  author: Carlo\n  word_section:\n    write_toc: false");
            Assert.AreEqual(before, W(W(before, PlantumlEngine.Rust), PlantumlEngine.Java));
        }

        [TestMethod]
        public void Keep_windows_line_endings_and_the_bom()
        {
            var before = "\uFEFF---\r\ntitle: Uno\r\n---\r\n\r\n# T\r\n";
            Assert.AreEqual("\uFEFF---\r\ntitle: Uno\r\nmde:\r\n  render:\r\n    plantuml: rust\r\n---\r\n\r\n# T\r\n",
                W(before, PlantumlEngine.Rust));
        }

        [TestMethod]
        public void Create_the_front_matter_only_for_rust()
        {
            Assert.AreEqual("---\nmde:\n  render:\n    plantuml: rust\n---\n# Solo testo\n", W("# Solo testo\n", PlantumlEngine.Rust));
            Assert.AreEqual("# Solo testo\n", W("# Solo testo\n", PlantumlEngine.Java));
        }

        [TestMethod]
        public void Refuse_a_branch_written_on_one_line()
        {
            var ex = Assert.ThrowsExactly<InvalidOperationException>(() => W(Doc("mde: { author: Carlo }"), PlantumlEngine.Rust));
            StringAssert.Contains(ex.Message, "'mde:'");
        }
}
}
