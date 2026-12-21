using System;
using MdExplorer.Features.Yaml;
using MdExplorer.Features.Yaml.Models;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MdExplorer.Features.Tests.Yaml
{
    /// <summary>
    /// Il descrittore del documento legge e scrive le chiavi di MDE dove il documento le tiene: al primo livello come
    /// oggi, oppure sotto <c>mde:</c> nella forma compatibile con OKF (sprint 2026-12-13-Progetti-Conformi-A-OKF, F1b).
    /// </summary>
    [TestClass]
    public class YamlDocumentDescriptorUnderMde_Should
    {
        private const string Today = "---\nauthor: Ada\ndocument_type: Document\nemail: ada@example.com\ntitle: Piano\ndate: 13/12/2026\nword_section:\n  write_toc: true\n  document_header: Project\n  template_section:\n    inherit_from_template: project\n    template_type: inherits\n---\n\n# Piano\n";

        private const string Migrated = "---\ntype: Document\ntitle: Piano\nstatus: draft\nmde:\n  author: Ada\n  document_type: Document\n  email: ada@example.com\n  date: 13/12/2026\n  word_section:\n    write_toc: true\n    document_header: Project\n    template_section:\n      inherit_from_template: project\n      template_type: inherits\n---\n\n# Piano\n";

        private readonly YamlDocumentDescriptorParser _parser = new();

        private static string Describe(MdExplorerDocumentDescriptor d)
            => $"{d.Author}|{d.DocumentType}|{d.Email}|{d.Title}|{d.Date}|{d.WordSection.WriteToc}|{d.WordSection.DocumentHeader}|{d.WordSection.TemplateSection.InheritFromTemplate}|{d.WordSection.TemplateSection.TemplateType}";

        [TestMethod]
        public void Save_the_settings_and_the_plantuml_engine_without_losing_either()
        {
            // La maschera «Impostazioni documento»: prima le chiavi del descrittore, poi il motore (MdFilesController).
            foreach (var doc in new[] { Today, Migrated })
            {
                var descriptor = _parser.GetDescriptor(doc);
                descriptor.PlantumlEngine = "rust";
                descriptor.Author = "Grace";
                var saved = MdExplorer.Features.Commands.PlantumlEngineChoice.Write(_parser.SetDescriptor(descriptor, doc),
                    MdExplorer.Features.Commands.PlantumlEngine.Rust);
                Assert.IsFalse(saved.Contains("plantuml_engine"), "il motore non si scrive fra le chiavi del descrittore");
                Assert.AreEqual(MdExplorer.Features.Commands.PlantumlEngine.Rust, MdExplorer.Features.Commands.PlantumlEngineChoice.Of(saved));
                Assert.AreEqual("Grace", _parser.GetDescriptor(saved).Author);

                // Salvare di nuovo le impostazioni non perde il motore.
                var again = _parser.SetDescriptor(_parser.GetDescriptor(saved), saved);
                Assert.AreEqual(MdExplorer.Features.Commands.PlantumlEngine.Rust, MdExplorer.Features.Commands.PlantumlEngineChoice.Of(again));
                Assert.AreEqual("Grace", _parser.GetDescriptor(again).Author);
            }
        }

        [TestMethod]
        public void Read_the_same_descriptor_from_the_two_forms()
        {
            Assert.AreEqual("Ada|Document|ada@example.com|Piano|13/12/2026|True|Project|project|inherits", Describe(_parser.GetDescriptor(Today)));
            Assert.AreEqual(Describe(_parser.GetDescriptor(Today)), Describe(_parser.GetDescriptor(Migrated)));
        }

        [TestMethod]
        public void Save_under_mde_a_document_that_keeps_its_keys_there()
        {
            var descriptor = _parser.GetDescriptor(Migrated);
            descriptor.Author = "Grace";
            descriptor.Title = "Piano rivisto";
            descriptor.WordSection.WriteToc = false;

            var saved = _parser.SetDescriptor(descriptor, Migrated).Replace("\r\n", "\n");

            var front = MdeFrontMatter.Read(saved);
            Assert.IsNull(front.Error, saved);
            Assert.AreEqual(MdeFrontMatterForm.Namespaced, front.Form, saved);
            Assert.AreEqual("Piano rivisto", front.Scalar("title"));
            Assert.AreEqual("Document", front.Scalar("type"), "le chiavi di OKF restano come sono scritte");
            Assert.AreEqual("draft", front.Scalar("status"));
            Assert.IsFalse(front.Has("author"), "nessuna chiave di MDE torna al primo livello");
            Assert.AreEqual("Grace|Document|ada@example.com|Piano rivisto|13/12/2026|False|Project|project|inherits", Describe(_parser.GetDescriptor(saved)));
            StringAssert.EndsWith(saved, "---\n\n# Piano\n");
        }

        [TestMethod]
        public void Keep_the_other_keys_under_mde_as_written()
        {
            var deck = "---\ntype: Slide\ntitle: Comitato\nmde:\n    document_type: slides\n    reveal:\n        theme: white   # chiaro\n        config:\n            slideNumber: c/t\n    e2e:\n        baseUrl: https://example.com\n---\n# Uno\n";
            var descriptor = _parser.GetDescriptor(deck);
            Assert.AreEqual("slides", descriptor.DocumentType);

            var saved = _parser.SetDescriptor(descriptor, deck).Replace("\r\n", "\n");

            StringAssert.Contains(saved, "    reveal:\n        theme: white   # chiaro\n        config:\n            slideNumber: c/t\n    e2e:\n        baseUrl: https://example.com\n---\n");
            StringAssert.Contains(saved, "mde:\n    author:", "le chiavi scritte prendono il rientro di quelle che c'erano");
            var front = MdeFrontMatter.Read(saved);
            Assert.IsNull(front.Error, saved);
            Assert.AreEqual("slides", front.MdeScalar("document_type"));
            Assert.AreEqual(0, front.Duplicates.Count);
        }

        [TestMethod]
        public void Bring_a_key_left_at_the_top_level_under_mde()
        {
            var mixed = "---\ntitle: Piano\nauthor: Vecchio\nmde:\n  document_type: Document\n---\ntesto\n";
            var descriptor = _parser.GetDescriptor(mixed);
            Assert.AreEqual("Vecchio", descriptor.Author);

            var front = MdeFrontMatter.Read(_parser.SetDescriptor(descriptor, mixed));

            Assert.AreEqual(MdeFrontMatterForm.Namespaced, front.Form);
            Assert.AreEqual("Vecchio", front.MdeScalar("author"));
        }

        [TestMethod]
        public void Leave_a_document_of_today_at_the_top_level()
        {
            var descriptor = _parser.GetDescriptor(Today);
            descriptor.Author = "Grace";

            var front = MdeFrontMatter.Read(_parser.SetDescriptor(descriptor, Today));

            Assert.AreEqual(MdeFrontMatterForm.TopLevel, front.Form);
            Assert.AreEqual("Grace", front.Scalar("author"));
            CollectionAssert.DoesNotContain(new System.Collections.Generic.List<string>(front.Keys), "mde");
        }

        [TestMethod]
        public void Refuse_an_mde_branch_written_between_braces()
        {
            var flow = "---\ntitle: Piano\nmde: { document_type: Document }\n---\ntesto\n";
            var descriptor = _parser.GetDescriptor(flow);
            Assert.AreEqual("Document", descriptor.DocumentType);
            Assert.ThrowsExactly<InvalidOperationException>(() => _parser.SetDescriptor(descriptor, flow));
        }
    }
}
