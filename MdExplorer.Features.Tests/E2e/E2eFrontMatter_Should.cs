using MdExplorer.Features.E2e;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MdExplorer.Features.Tests.E2e
{
    [TestClass]
    public class E2eFrontMatter_Should
    {
        private const string Test =
            "---\n" +
            "title: Login # un commento che deve restare\n" +
            "e2e:\n" +
            "  baseUrl: https://example.org\n" +
            "  run:\n" +
            "    dedicatedSession: false\n" +
            "  artifacts: login.e2e/\n" +
            "author: qualcuno\n" +
            "---\n" +
            "# Login\n";

        [TestMethod]
        public void Read_an_old_dedicatedSession_as_obsolete_and_leave_unsaid_keys_null()
        {
            // D10 of sprint 2026-09-29-Motore-LLM-Unico: the tests always run in a session of their own; an old file
            // still runs, and says so.
            Assert.AreEqual(new E2eRunSettings(null, null, null, null) { ObsoleteDedicatedSession = true },
                E2eFrontMatter.ReadRunSettings(Test, "t.e2e.md"));
        }

        [TestMethod]
        public void Write_and_read_back_the_engine_and_its_model()
        {
            var written = E2eFrontMatter.WriteRunSettings("# x\n", new E2eRunSettings("opencode", "anthropic/claude-sonnet-5", null, null), "x.e2e.md");
            StringAssert.Contains(written, "    engine: opencode\n    model: \"anthropic/claude-sonnet-5\"\n");
            Assert.AreEqual(new E2eRunSettings("opencode", "anthropic/claude-sonnet-5", null, null), E2eFrontMatter.ReadRunSettings(written, "x.e2e.md"));
        }

        [TestMethod]
        public void Refuse_a_model_without_an_engine_and_an_unknown_engine_saying_what_to_write()
        {
            var noEngine = Assert.ThrowsExactly<E2eFormatException>(() =>
                E2eFrontMatter.ReadRunSettings("---\ne2e:\n  run:\n    model: gpt-5\n---\n", "t.e2e.md"));
            StringAssert.Contains(noEngine.Message, "write the engine too");
            var unknown = Assert.ThrowsExactly<E2eFormatException>(() =>
                E2eFrontMatter.ReadRunSettings("---\ne2e:\n  run:\n    engine: gemini\n---\n", "t.e2e.md"));
            StringAssert.Contains(unknown.Message, "claude, copilot, opencode");
        }

        [TestMethod]
        public void Read_no_settings_from_a_file_without_e2e_block()
        {
            Assert.AreEqual(E2eRunSettings.None, E2eFrontMatter.ReadRunSettings("---\ntitle: x\n---\n# x\n", "x.md"));
            Assert.AreEqual(E2eRunSettings.None, E2eFrontMatter.ReadRunSettings("# senza front matter\n", "x.md"));
        }

        [TestMethod]
        public void Replace_the_run_block_and_touch_nothing_else()
        {
            // The old dedicatedSession goes away when the dialog saves (D10).
            var written = E2eFrontMatter.WriteRunSettings(Test, new E2eRunSettings(null, null, true, false), "t.e2e.md");

            Assert.AreEqual(
                "---\n" +
                "title: Login # un commento che deve restare\n" +
                "e2e:\n" +
                "  baseUrl: https://example.org\n" +
                "  run:\n" +
                "    commitAfterRun: true\n" +
                "    headless: false\n" +
                "  artifacts: login.e2e/\n" +
                "author: qualcuno\n" +
                "---\n" +
                "# Login\n", written);
        }

        [TestMethod]
        public void Remove_run_when_nothing_is_said_and_e2e_when_it_is_left_empty()
        {
            var folder = "---\ntitle: cartella\ne2e:\n  run:\n    headless: true\n---\n# cartella\n";
            Assert.AreEqual("---\ntitle: cartella\n---\n# cartella\n", E2eFrontMatter.WriteRunSettings(folder, E2eRunSettings.None, "c.md.directory"));

            var test = E2eFrontMatter.WriteRunSettings(Test, E2eRunSettings.None, "t.e2e.md");
            StringAssert.Contains(test, "e2e:\n  baseUrl: https://example.org\n  artifacts: login.e2e/\n");
            Assert.IsFalse(test.Contains("run:"));
        }

        [TestMethod]
        public void Add_an_e2e_block_to_a_front_matter_that_has_none_keeping_its_line_endings()
        {
            var crlf = "---\r\ntitle: cartella\r\n---\r\n# cartella\n| a | b |\n";
            var written = E2eFrontMatter.WriteRunSettings(crlf, new E2eRunSettings("claude", "sonnet", null, null), "c.md.directory");
            Assert.AreEqual("---\r\ntitle: cartella\r\ne2e:\r\n  run:\r\n    engine: claude\r\n    model: \"sonnet\"\r\n---\r\n# cartella\n| a | b |\n", written);
        }

        [TestMethod]
        public void Give_a_front_matter_to_a_file_without_one()
        {
            var written = E2eFrontMatter.WriteRunSettings("# titolo\n", new E2eRunSettings(null, null, null, true), "x.md");
            Assert.AreEqual("---\ne2e:\n  run:\n    headless: true\n---\n# titolo\n", written);
        }

        [TestMethod]
        public void Refuse_the_flow_style_and_values_that_are_not_booleans_with_what_to_do()
        {
            var flow = Assert.ThrowsExactly<E2eFormatException>(() =>
                E2eFrontMatter.ReadRunSettings("---\ne2e: { baseUrl: x }\n---\n", "t.e2e.md"));
            StringAssert.Contains(flow.Message, "block form");

            var notBool = Assert.ThrowsExactly<E2eFormatException>(() =>
                E2eFrontMatter.ReadRunSettings("---\ne2e:\n  run:\n    headless: forse\n---\n", "t.e2e.md"));
            StringAssert.Contains(notBool.Message, "'e2e.run.headless' is 'forse'");

            var unknown = Assert.ThrowsExactly<E2eFormatException>(() =>
                E2eFrontMatter.ReadRunSettings("---\ne2e:\n  run:\n    headles: true\n---\n", "t.e2e.md"));
            StringAssert.Contains(unknown.Message, "unknown key 'e2e.run.headles'");
        }

        [TestMethod]
        public void Carry_the_e2e_block_over_a_regenerated_file()
        {
            var old = "---\r\nauthor: a\r\ne2e:\r\n  run:\r\n    commitAfterRun: true\r\n---\r\n# vecchio\n";
            var regenerated = "---\r\nauthor: b\r\ndate: oggi\r\n---\r\n# nuovo\n";

            Assert.AreEqual(
                "---\r\nauthor: b\r\ndate: oggi\r\ne2e:\r\n  run:\r\n    commitAfterRun: true\r\n---\r\n# nuovo\n",
                E2eFrontMatter.CarryOverBlock(old, regenerated));
            Assert.AreEqual(regenerated, E2eFrontMatter.CarryOverBlock(null, regenerated));
            Assert.AreEqual(regenerated, E2eFrontMatter.CarryOverBlock("---\r\nauthor: a\r\n---\r\n", regenerated));
        }

        // ── The same test in the OKF-compatible form: MdExplorer's keys under mde: (sprint 2026-12-13, F1b) ──

        private const string UnderMde =
            "---\n" +
            "type: Test\n" +
            "title: Login # un commento che deve restare\n" +
            "mde:\n" +
            "  author: qualcuno\n" +
            "  e2e:\n" +
            "    baseUrl: https://example.org\n" +
            "    run:\n" +
            "      engine: claude\n" +
            "      headless: true\n" +
            "    artifacts: login.e2e/\n" +
            "  document_type: Document\n" +
            "status: draft\n" +
            "---\n" +
            "# Login\n";

        [TestMethod]
        public void Read_the_e2e_block_from_under_mde_as_the_one_at_the_top_level()
        {
            Assert.AreEqual(new E2eRunSettings("claude", null, null, true), E2eFrontMatter.ReadRunSettings(UnderMde, "t.e2e.md"));
            Assert.AreEqual("e2e:\n  baseUrl: https://example.org\n  run:\n    engine: claude\n    headless: true\n  artifacts: login.e2e/", E2eFrontMatter.ReadBlock(UnderMde));
            Assert.AreEqual("https://example.org", ((YamlDotNet.RepresentationModel.YamlScalarNode)E2eFrontMatter.ReadMapping(UnderMde, "t.e2e.md").Children[new YamlDotNet.RepresentationModel.YamlScalarNode("baseUrl")]).Value);
        }

        [TestMethod]
        public void Replace_the_run_block_under_mde_and_touch_nothing_else()
        {
            var written = E2eFrontMatter.WriteRunSettings(UnderMde, new E2eRunSettings("codex", "m/1", false, null), "t.e2e.md");

            Assert.AreEqual(UnderMde.Replace("      engine: claude\n      headless: true\n", "      engine: codex\n      model: \"m/1\"\n      commitAfterRun: false\n"), written);
        }

        [TestMethod]
        public void Remove_run_and_then_the_e2e_block_under_mde_when_left_empty()
        {
            var noRun = E2eFrontMatter.WriteRunSettings(UnderMde, E2eRunSettings.None, "t.e2e.md");
            Assert.AreEqual(UnderMde.Replace("    run:\n      engine: claude\n      headless: true\n", ""), noRun);

            var only = "---\ntitle: T\nmde:\n  document_type: Document\n  e2e:\n    run:\n      headless: true\ntype: Test\n---\n# x\n";
            Assert.AreEqual("---\ntitle: T\nmde:\n  document_type: Document\ntype: Test\n---\n# x\n", E2eFrontMatter.WriteRunSettings(only, E2eRunSettings.None, "t.e2e.md"));
        }

        [TestMethod]
        public void Add_the_e2e_block_under_mde_to_a_document_that_keeps_its_keys_there()
        {
            var text = "---\r\ntype: Test\r\nmde:\r\n    document_type: Document\r\ntitle: T\r\n---\r\n# x\r\n";

            var written = E2eFrontMatter.WriteRunSettings(text, new E2eRunSettings(null, null, true, null), "t.e2e.md");

            Assert.AreEqual("---\r\ntype: Test\r\nmde:\r\n    document_type: Document\r\n    e2e:\r\n      run:\r\n        commitAfterRun: true\r\ntitle: T\r\n---\r\n# x\r\n", written);
        }

        [TestMethod]
        public void Prefer_the_block_under_mde_and_refuse_its_flow_style()
        {
            var both = "---\ne2e:\n  run:\n    headless: false\nmde:\n  e2e:\n    run:\n      headless: true\n---\n";
            Assert.AreEqual(true, E2eFrontMatter.ReadRunSettings(both, "t.e2e.md").Headless);

            Assert.ThrowsExactly<E2eFormatException>(() => E2eFrontMatter.ReadRunSettings("---\nmde:\n  e2e: { run: { headless: true } }\n---\n", "t.e2e.md"));
        }
    }
}
