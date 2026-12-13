using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MdExplorer.Features.Agents;
using MdExplorer.Features.E2e;
using MdExplorer.Features.Okf;
using MdExplorer.Features.Slides;
using MdExplorer.Features.Utilities;
using MdExplorer.Features.Yaml;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MdExplorer.Features.Tests.Okf
{
    [TestClass]
    public class OkfMigration_Should
    {
        private static string Migrated(string text)
        {
            var result = OkfMigration.MoveUnderMde(text);
            Assert.AreEqual(OkfMigrationOutcome.Migrated, result.Outcome, result.Reason);
            return result.NewText;
        }

        [TestMethod]
        public void Move_the_mde_keys_under_mde_and_leave_the_rest_as_written()
        {
            var text = "---\ntitle: Piano   # il titolo\nauthor: Ada\ndocument_type: Document\ntags:\n- gara\nword_section:\n  write_toc: true\n  document_header: Project\nstatus: in corso\n---\n\n# Piano\n\ntesto\n";

            Assert.AreEqual("---\ntitle: Piano   # il titolo\ntags:\n- gara\nstatus: in corso\nmde:\n  author: Ada\n  document_type: Document\n  word_section:\n    write_toc: true\n    document_header: Project\n---\n\n# Piano\n\ntesto\n", Migrated(text));
            CollectionAssert.AreEqual(new[] { "author", "document_type", "word_section" }, OkfMigration.MoveUnderMde(text).MovedKeys.ToList());
        }

        [TestMethod]
        public void Keep_comments_quotes_and_values_on_several_lines()
        {
            var text = "---\n# intestazione\nauthor: \"Ada: la prima\"\ntitle: T\ne2e:\n  baseUrl: https://example.org   # il sito\n\n  notes: |\n    riga uno\n      rientrata\n  run:\n    headless: true\n---\n# x\n";

            var migrated = Migrated(text);

            Assert.AreEqual("---\n# intestazione\ntitle: T\nmde:\n  author: \"Ada: la prima\"\n  e2e:\n    baseUrl: https://example.org   # il sito\n\n    notes: |\n      riga uno\n        rientrata\n    run:\n      headless: true\n---\n# x\n", migrated);
            Assert.AreEqual(E2eFrontMatter.ReadBlock(text), E2eFrontMatter.ReadBlock(migrated));
        }

        [TestMethod]
        public void Keep_windows_line_endings_and_the_byte_order_mark()
        {
            var text = "\uFEFF---\r\nauthor: Ada\r\ntitle: T\r\n---\r\n# x\r\n";
            Assert.AreEqual("\uFEFF---\r\ntitle: T\r\nmde:\r\n  author: Ada\r\n---\r\n# x\r\n", Migrated(text));
        }

        [TestMethod]
        public void Add_to_an_mde_block_that_is_already_there_with_its_indentation()
        {
            var text = "---\nmde:\n    origin: altro\ntitle: T\ndocument_type: slides\n---\n# x\n";
            Assert.AreEqual("---\nmde:\n    origin: altro\n    document_type: slides\ntitle: T\n---\n# x\n", Migrated(text));

            Assert.AreEqual("---\nmde:\n  author: Ada\ntitle: T\n---\n", Migrated("---\nmde:\nauthor: Ada\ntitle: T\n---\n"), "un ramo mde: vuoto");
        }

        [TestMethod]
        public void Leave_alone_what_has_nothing_to_move()
        {
            foreach (var text in new[]
            {
                "# senza metadati\n",
                "---\ntype: Metric\ntitle: Ricavi\n---\n",
                "---\ntitle: T\nmde:\n  author: Ada\n---\n",
                "---\nname: mde-doc\ndescription: scrive\nmde:\n  origin: mdexplorer\n---\n",
            })
                Assert.AreEqual(OkfMigrationOutcome.Unchanged, OkfMigration.MoveUnderMde(text).Outcome, text);
        }

        [TestMethod]
        public void Refuse_with_the_reason_what_it_cannot_move_safely()
        {
            void Refused(string text, string because)
            {
                var result = OkfMigration.MoveUnderMde(text);
                Assert.AreEqual(OkfMigrationOutcome.Refused, result.Outcome, text);
                Assert.IsNull(result.NewText);
                StringAssert.Contains(result.Reason, because);
            }
            Refused("---\ntitle: Piano: seconda parte\nauthor: Ada\n---\n", "2");
            Refused("---\nauthor: Ada\n# x\n", "---");
            Refused("---\nauthor: Ada\nmde:\n  author: Grace\n---\n", "author");
            Refused("---\nauthor: Ada\nmde: { origin: altro }\n---\n", "mde:");
            Refused("---\nauthor: Ada\nmde: testo\n---\n", "mde:");
        }

        [TestMethod]
        public void Give_a_document_that_every_reader_reads_as_before()
        {
            var deck = "---\ntitle: Comitato\ndocument_type: slides\nreveal:\n  theme: white\n  config:\n    transition: fade\n---\n# Uno\n\n---\n\n## Due\n";
            var migrated = Migrated(deck);

            var parser = new YamlDocumentDescriptorParser();
            Assert.AreEqual(parser.GetDescriptor(deck).DocumentType, parser.GetDescriptor(migrated).DocumentType);
            var (before, bodyBefore) = SlideDeckFrontMatter.Read(deck, false);
            var (after, bodyAfter) = SlideDeckFrontMatter.Read(migrated, false);
            Assert.AreEqual(before.Theme + before.Config.ToJsonString() + before.Title, after.Theme + after.Config.ToJsonString() + after.Title);
            Assert.AreEqual(bodyBefore, bodyAfter);
            Assert.AreEqual(OkfMigrationOutcome.Unchanged, OkfMigration.MoveUnderMde(migrated).Outcome, "una seconda volta non fa nulla");
        }

        [TestMethod]
        public void Plan_the_migration_of_a_project_without_writing()
        {
            var plan = OkfMigration.Plan(new[]
            {
                new OkfFile("a.md", "---\nauthor: Ada\ndate: 13/12/2026\n---\n"),
                new OkfFile("docs/b.md", "---\ndate: 12/12/2026\n---\n"),
                new OkfFile("docs/c.md", "# niente\n"),
                new OkfFile("docs/d.md", "---\ntitle: Uno: due\n---\n"),
            });

            CollectionAssert.AreEqual(new[] { "a.md", "docs/b.md" }, plan.ToMigrate.Select(i => i.Path).ToList());
            CollectionAssert.AreEqual(new[] { "docs/d.md" }, plan.Refused.Select(i => i.Path).ToList());
            Assert.AreEqual(1, plan.Unchanged);
            CollectionAssert.AreEqual(new[] { ("date", 2), ("author", 1) }, plan.MovedKeys.ToList());
        }

        /// <summary>
        /// Sonda sui progetti veri, fuori dalla suite: con <c>MDE_OKF_MIGRATION_PROBE</c> = cartelle separate da ':' sposta in
        /// memoria ogni documento e controlla che i lettori di MDE lo leggano come prima. Non scrive nei progetti.
        /// </summary>
        [TestMethod]
        public void Probe_real_projects_migrated_in_memory()
        {
            var roots = Environment.GetEnvironmentVariable("MDE_OKF_MIGRATION_PROBE");
            if (string.IsNullOrEmpty(roots)) Assert.Inconclusive("MDE_OKF_MIGRATION_PROBE non impostata: sonda non eseguita.");

            var parser = new YamlDocumentDescriptorParser();
            var counts = new Dictionary<OkfMigrationOutcome, int>();
            var lines = new List<string>();
            var moved = new Dictionary<string, int>();
            int n = 0, different = 0;
            string Safe(Func<string> read) { try { return read(); } catch (Exception ex) { return "!" + ex.GetType().Name + ": " + ex.Message; } }
            foreach (var root in roots.Split(':', StringSplitOptions.RemoveEmptyEntries))
            {
                n++;
                foreach (var file in OkfConformance.BundleFiles(root, _ => false))
                {
                    var result = OkfMigration.MoveUnderMde(file.Text);
                    counts[result.Outcome] = counts.GetValueOrDefault(result.Outcome) + 1;
                    if (result.Outcome == OkfMigrationOutcome.Refused) { lines.Add($"rifiutato {n}/{file.Path}: {result.Reason}"); continue; }
                    if (result.Outcome != OkfMigrationOutcome.Migrated) continue;
                    foreach (var key in result.MovedKeys) moved[key] = moved.GetValueOrDefault(key) + 1;

                    string View(string text) => string.Join("\n",
                        Safe(() => { var d = parser.GetDescriptor(text); return d == null ? "null" : $"{d.Author}|{d.DocumentType}|{d.Email}|{d.Title}|{d.Date}|{d.WordSection?.WriteToc}|{d.WordSection?.DocumentHeader}|{d.WordSection?.TemplateSection?.InheritFromTemplate}|{d.WordSection?.TemplateSection?.CustomTemplate}|{d.WordSection?.TemplateSection?.TemplateType}|{d.WordSection?.PredefinedPages != null}"; }),
                        Safe(() => { var (s, body) = SlideDeckFrontMatter.Read(text, false); return $"{s.Title}|{s.Theme}|{s.HighlightTheme}|{s.Config?.ToJsonString()}|{body.Length}"; }),
                        Safe(() => E2eFrontMatter.ReadBlock(text) ?? "null"),
                        Safe(() => E2eFrontMatter.ReadRunSettings(text, "f").ToString()),
                        Safe(() => { var o = OwnershipDocParser.Parse(text); return $"{o.IsOwnershipDoc}|{o.Entries?.Count}|{o.HasErrors}"; }),
                        Safe(() => MarkdownTitleExtractor.ExtractTitle(text) ?? "null"));
                    var before = View(file.Text);
                    var after = View(result.NewText);
                    if (before != after) { different++; lines.Add($"diverso {n}/{file.Path}\n   prima: {before.Replace("\n", " ¦ ")}\n   dopo:  {after.Replace("\n", " ¦ ")}"); }
                }
            }
            var report = $"esiti: {string.Join(", ", counts.Select(c => $"{c.Key}={c.Value}"))}; letti in modo diverso dopo lo spostamento: {different}\nchiavi spostate: {string.Join(", ", moved.OrderByDescending(m => m.Value).Select(m => $"{m.Key}={m.Value}"))}\n" + string.Join("\n", lines);
            var output = Environment.GetEnvironmentVariable("MDE_OKF_MIGRATION_PROBE_OUT");
            if (!string.IsNullOrEmpty(output)) File.WriteAllText(output, report);
            Assert.Inconclusive(report.Length > 3000 ? report.Substring(0, 3000) : report);
        }
    }
}
