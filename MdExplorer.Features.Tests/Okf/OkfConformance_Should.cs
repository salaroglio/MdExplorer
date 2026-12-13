using System.IO;
using System.Linq;
using MdExplorer.Features.Okf;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MdExplorer.Features.Tests.Okf
{
    [TestClass]
    public class OkfConformance_Should
    {
        private static OkfConformanceReport Check(params (string Path, string Text)[] files)
            => OkfConformance.Check(files.Select(f => new OkfFile(f.Path, f.Text)));

        private static OkfDocumentResult One(string text)
            => Check(("docs/a.md", text)).Documents.Single();

        [TestMethod]
        public void Accept_a_document_whose_front_matter_has_only_type()
        {
            var doc = One("---\ntype: Metric\n---\n# Revenue\n");
            Assert.AreEqual(OkfDocumentState.Conformant, doc.State);
            Assert.AreEqual("Metric", doc.Type);
        }

        [TestMethod]
        public void Accept_unknown_keys_next_to_type()
        {
            var doc = One("---\ntitle: Piano\ndocument_type: Document\nword_section:\n  write_toc: false\ntype: Document\n---\ntesto\n");
            Assert.AreEqual(OkfDocumentState.Conformant, doc.State);
        }

        [TestMethod]
        public void Accept_windows_line_endings_and_a_byte_order_mark()
        {
            var doc = One("﻿---\r\ntype: Playbook\r\n---\r\n# Steps\r\n");
            Assert.AreEqual(OkfDocumentState.Conformant, doc.State);
        }

        [TestMethod]
        public void Warn_about_an_mde_key_written_in_both_places_without_removing_conformance()
        {
            var report = Check(("docs/a.md", "---\ntype: Slide\ndocument_type: Document\nmde:\n  document_type: slides\n---\ntesto\n"));
            Assert.IsTrue(report.IsConformant);
            var finding = report.Findings.Single();
            Assert.AreEqual(OkfFindingKind.MdeKeyInBothPlaces, finding.Kind);
            Assert.IsTrue(finding.IsWarning);
            StringAssert.Contains(finding.Message, "document_type");
        }

        [TestMethod]
        public void Report_a_document_without_front_matter()
        {
            Assert.AreEqual(OkfDocumentState.NoFrontMatter, One("# Titolo\n\ntesto\n").State);
        }

        [TestMethod]
        public void Not_take_a_horizontal_rule_further_down_for_front_matter()
        {
            Assert.AreEqual(OkfDocumentState.NoFrontMatter, One("# Titolo\n\n---\ntype: Metric\n---\n").State);
        }

        [TestMethod]
        public void Report_front_matter_without_type()
        {
            Assert.AreEqual(OkfDocumentState.MissingType, One("---\ntitle: Piano\nmde_type: ownership\n---\n").State);
        }

        [TestMethod]
        public void Report_an_empty_type_as_missing()
        {
            Assert.AreEqual(OkfDocumentState.MissingType, One("---\ntype:\n---\n").State);
            Assert.AreEqual(OkfDocumentState.MissingType, One("---\ntype: \"  \"\n---\n").State);
        }

        [TestMethod]
        public void Report_an_empty_front_matter_block_as_missing_type()
        {
            Assert.AreEqual(OkfDocumentState.MissingType, One("---\n---\ntesto\n").State);
        }

        [TestMethod]
        public void Report_invalid_yaml_with_the_line_counted_in_the_file()
        {
            var doc = One("---\ntype: Metric\ntitle: Grafo: come chiedere\n---\n");
            Assert.AreEqual(OkfDocumentState.UnreadableFrontMatter, doc.State);
            StringAssert.Contains(doc.Detail, "3");
        }

        [TestMethod]
        public void Report_front_matter_that_is_never_closed()
        {
            Assert.AreEqual(OkfDocumentState.UnreadableFrontMatter, One("---\ntype: Metric\n# Titolo\n").State);
        }

        [TestMethod]
        public void Report_front_matter_that_is_not_a_mapping()
        {
            Assert.AreEqual(OkfDocumentState.UnreadableFrontMatter, One("---\n- uno\n- due\n---\n").State);
        }

        [TestMethod]
        public void Not_count_index_and_log_as_documents()
        {
            var report = Check(
                ("index.md", "# Gruppo\n\n* [A](a.md) - una\n"),
                ("log.md", "# Log\n\n## 2026-12-13\n* **Creation**: nato.\n"),
                ("a.md", "---\ntype: Metric\n---\n"));
            Assert.AreEqual(1, report.Documents.Count);
            Assert.AreEqual(0, report.Findings.Count);
            Assert.IsTrue(report.IsConformant);
        }

        [TestMethod]
        public void Allow_only_okf_version_in_the_root_index()
        {
            Assert.AreEqual(0, Check(("index.md", "---\nokf_version: \"0.2\"\n---\n# Gruppo\n")).Findings.Count);

            var withTitle = Check(("index.md", "---\nokf_version: \"0.2\"\ntitle: Indice\n---\n# Gruppo\n"));
            Assert.AreEqual(OkfFindingKind.IndexWithFrontMatter, withTitle.Findings.Single().Kind);
            Assert.IsFalse(withTitle.IsConformant);
        }

        [TestMethod]
        public void Report_front_matter_in_an_index_below_the_root()
        {
            var report = Check(("llm-wiki/index.md", "---\nokf_version: \"0.2\"\n---\n# Gruppo\n"));
            Assert.AreEqual(OkfFindingKind.IndexWithFrontMatter, report.Findings.Single().Kind);
        }

        [TestMethod]
        public void Report_a_log_with_front_matter()
        {
            var report = Check(("llm-wiki/log.md", "---\ntitle: Log\nkind: log\n---\n## 2026-05-10\n* nato\n"));
            Assert.AreEqual(OkfFindingKind.LogOutOfFormat, report.Findings.Single().Kind);
        }

        [TestMethod]
        public void Report_a_log_without_date_headings()
        {
            var report = Check(("log.md", "# Log\n\n[2026-05-10 09:00] INGEST — una pagina\n"));
            Assert.AreEqual(OkfFindingKind.LogOutOfFormat, report.Findings.Single().Kind);
        }

        [TestMethod]
        public void Not_take_a_date_heading_inside_a_code_block_for_a_log_entry()
        {
            var report = Check(("log.md", "# Log\n\n```markdown\n## 2026-05-10\n```\n"));
            Assert.AreEqual(OkfFindingKind.LogOutOfFormat, report.Findings.Single().Kind);
        }

        [TestMethod]
        public void Warn_about_a_status_outside_the_vocabulary_without_removing_conformance()
        {
            var report = Check(("a.md", "---\ntype: Document\nstatus: disegno — zero codice\n---\n"));
            Assert.AreEqual(OkfFindingKind.StatusOutsideVocabulary, report.Findings.Single().Kind);
            Assert.AreEqual(OkfDocumentState.Conformant, report.Documents.Single().State);
            Assert.IsTrue(report.IsConformant);
        }

        [TestMethod]
        public void Not_warn_about_a_status_of_the_vocabulary()
        {
            Assert.AreEqual(0, Check(("a.md", "---\ntype: Document\nstatus: deprecated\n---\n")).Findings.Count);
        }

        [TestMethod]
        public void Skip_files_that_are_not_markdown()
        {
            var report = Check(("docs/docs.md.directory", "testo"), ("a.txt", "testo"));
            Assert.AreEqual(0, report.Documents.Count);
        }

        [TestMethod]
        public void Count_documents_by_state()
        {
            var report = Check(
                ("a.md", "---\ntype: Metric\n---\n"),
                ("b.md", "---\ntitle: B\n---\n"),
                ("c.md", "# C\n"));
            Assert.AreEqual(1, report.Count(OkfDocumentState.Conformant));
            Assert.AreEqual(1, report.Count(OkfDocumentState.MissingType));
            Assert.AreEqual(1, report.Count(OkfDocumentState.NoFrontMatter));
            Assert.IsFalse(report.IsConformant);
        }

        [TestMethod]
        public void Leave_out_dot_folders_and_the_folders_the_project_ignores()
        {
            var root = Path.Combine(Path.GetTempPath(), "okf-" + System.Guid.NewGuid().ToString("N"));
            try
            {
                void Write(string relative)
                {
                    var full = Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar));
                    Directory.CreateDirectory(Path.GetDirectoryName(full));
                    File.WriteAllText(full, "---\ntype: Document\n---\n");
                }
                Write("README.md");
                Write("docs/analisi/a.md");
                Write("docs/docs.md.directory");
                Write(".claude/skills/mde-doc/SKILL.md");
                Write("docs/.bozze/b.md");
                Write("client/node_modules/x/README.md");

                var files = OkfConformance.BundleFiles(root, folder => Path.GetFileName(folder) == "node_modules").ToList();

                CollectionAssert.AreEqual(new[] { "README.md", "docs/analisi/a.md" }, files.Select(f => f.Path).ToList());
                Assert.IsTrue(OkfConformance.Check(files).IsConformant);
            }
            finally
            {
                if (Directory.Exists(root)) Directory.Delete(root, true);
            }
        }

        [TestMethod]
        public void Tell_whether_a_document_is_inside_the_bundle()
        {
            var root = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "okf-bundle");
            bool Ignored(string folder) => folder.EndsWith("esclusa", System.StringComparison.Ordinal);

            Assert.IsTrue(OkfConformance.IsInBundle(root, "README.md", Ignored));
            Assert.IsTrue(OkfConformance.IsInBundle(root, "guida/uso.md", Ignored));
            Assert.IsFalse(OkfConformance.IsInBundle(root, ".mde-template/demo/presentazione.md", Ignored));
            Assert.IsFalse(OkfConformance.IsInBundle(root, "guida/.bozze/uso.md", Ignored));
            Assert.IsFalse(OkfConformance.IsInBundle(root, "esclusa/uso.md", Ignored));
            Assert.IsFalse(OkfConformance.IsInBundle(root, "", Ignored));
        }
    }
}
