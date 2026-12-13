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

        private static OkfMigrationResult Full(string text, string path = "docs/a.md")
        {
            var result = OkfMigration.Migrate(new OkfFile(path, text));
            Assert.AreNotEqual(OkfMigrationOutcome.Refused, result.Outcome, result.Reason);
            return result;
        }

        [TestMethod]
        public void Add_the_type_as_first_key_after_moving_the_keys()
        {
            var result = Full("---\ntitle: Piano\nauthor: Ada\n---\n\n# Piano\n");

            Assert.AreEqual("---\ntype: Document\ntitle: Piano\nmde:\n  author: Ada\n---\n\n# Piano\n", result.NewText);
            Assert.AreEqual("Document", result.AddedType);
            Assert.AreEqual(OkfMigrationOutcome.Unchanged, Full(result.NewText).Outcome, "una seconda volta non fa nulla");
        }

        [TestMethod]
        public void Give_a_front_matter_with_the_type_to_a_document_without_one()
        {
            Assert.AreEqual("---\ntype: Document\n---\n\n# Titolo\n\ntesto\n", Full("# Titolo\n\ntesto\n").NewText);
            Assert.AreEqual("\uFEFF---\r\ntype: Document\r\n---\r\n\r\n# Titolo\r\n", Full("\uFEFF# Titolo\r\n").NewText);
            Assert.AreEqual("---\ntype: Document\n---\n\n# Titolo\n", Full("\n# Titolo\n").NewText, "una riga vuota c'è già");
            Assert.AreEqual("---\ntype: Document\n---\n", Full("").NewText);
        }

        [TestMethod]
        public void Deduce_the_type_from_what_mde_already_knows()
        {
            Assert.AreEqual("Slide", Full("---\ntitle: T\ndocument_type: slides\n---\n# Uno\n").AddedType);
            Assert.AreEqual("Ownership", Full("---\nmde_type: ownership\n---\n").AddedType);
            Assert.AreEqual("Workflow", Full("---\nmde_type: workflow\nworkflow: ./x.workflow.json\n---\n").AddedType);
            Assert.AreEqual("Test", Full("---\ne2e:\n  baseUrl: https://example.org\n---\n").AddedType);
            Assert.AreEqual("Test", Full("# Login\n", "test-e2e/login.e2e.md").AddedType);
            Assert.AreEqual("source", Full("---\ntitle: T\nkind: source\n---\n").AddedType);
            Assert.AreEqual("Document", Full("---\nmde:\n  document_type: Document\n---\n").AddedType);
        }

        [TestMethod]
        public void Keep_a_type_that_is_there_and_fill_an_empty_one()
        {
            var has = Full("---\ntype: Metric\nauthor: Ada\n---\n");
            Assert.AreEqual("---\ntype: Metric\nmde:\n  author: Ada\n---\n", has.NewText);
            Assert.IsNull(has.AddedType);

            Assert.AreEqual("---\ntitle: T\ntype: Document\n---\n", Full("---\ntitle: T\ntype:\n---\n").NewText);
        }

        [TestMethod]
        public void Repair_a_value_yaml_cannot_read_by_closing_it_between_quotes()
        {
            var colon = Full("---\ntitle: Piano: seconda parte\nauthor: Ada\n---\n# x\n");
            Assert.AreEqual("---\ntype: Document\ntitle: 'Piano: seconda parte'\nmde:\n  author: Ada\n---\n# x\n", colon.NewText);
            CollectionAssert.AreEqual(new[] { 2 }, colon.RepairedLines.ToList());
            Assert.AreEqual("Piano: seconda parte", MdeFrontMatter.Read(colon.NewText).Scalar("title"));

            var tail = Full("---\ntitle: \"Beyond RAG: l'idea\" — Autore\nkind: source\ntags: [a, b]\n---\n");
            Assert.AreEqual("\"Beyond RAG: l'idea\" — Autore", MdeFrontMatter.Read(tail.NewText).Scalar("title"), "nemmeno una lettera cambia");
            StringAssert.Contains(tail.NewText, "title: '\"Beyond RAG: l''idea\" — Autore'\n");

            var two = Full("---\ntitle: Uno: due\ndescription: Tre: quattro\r\n---\n".Replace("\r\n", "\n"));
            CollectionAssert.AreEqual(new[] { 2, 3 }, two.RepairedLines.ToList());
        }

        [TestMethod]
        public void Refuse_only_what_cannot_be_repaired()
        {
            var open = OkfMigration.Migrate(new OkfFile("a.md", "---\nauthor: Ada\n# x\n"));
            Assert.AreEqual(OkfMigrationOutcome.Refused, open.Outcome);
            Assert.IsNotNull(open.Reason);

            var both = OkfMigration.Migrate(new OkfFile("a.md", "---\nauthor: Ada\nmde:\n  author: Grace\n---\n"));
            Assert.AreEqual(OkfMigrationOutcome.Refused, both.Outcome);
        }

        [TestMethod]
        public void Leave_the_reserved_files_alone()
        {
            Assert.AreEqual(OkfMigrationOutcome.Unchanged, OkfMigration.Migrate(new OkfFile("llm-wiki/index.md", "---\nauthor: Ada\n---\n# Indice\n")).Outcome);
            Assert.AreEqual(OkfMigrationOutcome.Unchanged, OkfMigration.Migrate(new OkfFile("log.md", "# Log\n")).Outcome);
        }

        [TestMethod]
        public void Plan_the_migration_of_a_project_without_writing()
        {
            var plan = OkfMigration.Plan(new[]
            {
                new OkfFile("a.md", "---\nauthor: Ada\ndate: 13/12/2026\n---\n"),
                new OkfFile("docs/b.md", "---\ndate: 12/12/2026\n---\n"),
                new OkfFile("docs/c.md", "---\ntype: Metric\n---\n"),
                new OkfFile("docs/d.md", "---\nauthor: Ada\n# non si chiude\n"),
                new OkfFile("docs/index.md", "# Indice\n"),
            });

            CollectionAssert.AreEqual(new[] { "a.md", "docs/b.md" }, plan.ToMigrate.Select(i => i.Path).ToList());
            CollectionAssert.AreEqual(new[] { "docs/d.md" }, plan.Refused.Select(i => i.Path).ToList());
            Assert.AreEqual(2, plan.Unchanged);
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
            int n = 0, different = 0, repaired = 0;
            var types = new Dictionary<string, int>();
            string Safe(Func<string> read) { try { return read(); } catch (Exception ex) { return "!" + ex.GetType().Name + ": " + ex.Message; } }
            foreach (var root in roots.Split(':', StringSplitOptions.RemoveEmptyEntries))
            {
                n++;
                foreach (var file in OkfConformance.BundleFiles(root, _ => false))
                {
                    var result = OkfMigration.Migrate(file);
                    if (result.RepairedLines.Count > 0) repaired++;
                    if (result.AddedType != null) types[result.AddedType] = types.GetValueOrDefault(result.AddedType) + 1;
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
                    // Un documento che prima non aveva metadati, o li aveva illeggibili, ora ne ha di leggibili: lì si confronta solo il titolo.
                    var was = MdeFrontMatter.Read(file.Text);
                    var comparable = was.Present && was.Error == null;
                    if (was.Error != null) continue;   // riparato: prima non si leggeva, non c'è un «prima» con cui confrontare
                    var before = comparable ? View(file.Text) : MarkdownTitleExtractor.ExtractTitle(file.Text) ?? "null";
                    var after = comparable ? View(result.NewText) : MarkdownTitleExtractor.ExtractTitle(result.NewText) ?? "null";
                    if (before != after) { different++; lines.Add($"diverso {n}/{file.Path}\n   prima: {before.Replace("\n", " ¦ ")}\n   dopo:  {after.Replace("\n", " ¦ ")}"); }
                }
            }
            var report = $"esiti: {string.Join(", ", counts.Select(c => $"{c.Key}={c.Value}"))}; riparati: {repaired}; letti in modo diverso dopo la migrazione: {different}\ntype aggiunti: {string.Join(", ", types.OrderByDescending(m => m.Value).Select(m => $"{m.Key}={m.Value}"))}\nchiavi spostate: {string.Join(", ", moved.OrderByDescending(m => m.Value).Select(m => $"{m.Key}={m.Value}"))}\n" + string.Join("\n", lines);
            var output = Environment.GetEnvironmentVariable("MDE_OKF_MIGRATION_PROBE_OUT");
            if (!string.IsNullOrEmpty(output)) File.WriteAllText(output, report);
            Assert.Inconclusive(report.Length > 3000 ? report.Substring(0, 3000) : report);
        }
    }
}
