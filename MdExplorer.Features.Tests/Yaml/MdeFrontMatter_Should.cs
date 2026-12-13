using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MdExplorer.Features.Okf;
using MdExplorer.Features.Yaml;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using YamlDotNet.RepresentationModel;

namespace MdExplorer.Features.Tests.Yaml
{
    [TestClass]
    public class MdeFrontMatter_Should
    {
        // Lo stesso documento nelle due forme: come lo scrive MDE oggi e come sarà dopo la migrazione.
        private const string TopLevel =
            "---\ntitle: Comitato di gara\nauthor: Ada\ndocument_type: slides\nreveal:\n  theme: black\n  config:\n    transition: fade\ntags:\n- gara\n---\n# Uno\n";

        private const string Namespaced =
            "---\ntype: Slide\ntitle: Comitato di gara\ntags:\n- gara\nmde:\n  author: Ada\n  document_type: slides\n  reveal:\n    theme: black\n    config:\n      transition: fade\n---\n# Uno\n";

        [TestMethod]
        public void Read_the_same_mde_values_from_the_two_forms()
        {
            var old = MdeFrontMatter.Read(TopLevel);
            var migrated = MdeFrontMatter.Read(Namespaced);

            foreach (var key in new[] { "author", "document_type" })
                Assert.AreEqual(old.MdeScalar(key), migrated.MdeScalar(key), key);
            Assert.AreEqual("slides", migrated.MdeScalar("document_type"));
            Assert.AreEqual(Describe(old.MdeNode("reveal")), Describe(migrated.MdeNode("reveal")));
            Assert.AreEqual("theme=black;config={transition=fade;};", Describe(migrated.MdeNode("reveal")));
            Assert.IsNull(migrated.MdeScalar("email"), "una chiave che manca");
        }

        [TestMethod]
        public void Tell_the_form_of_the_document()
        {
            Assert.AreEqual(MdeFrontMatterForm.TopLevel, MdeFrontMatter.Read(TopLevel).Form);
            Assert.AreEqual(MdeFrontMatterForm.Namespaced, MdeFrontMatter.Read(Namespaced).Form);
            Assert.AreEqual(MdeFrontMatterForm.Mixed, MdeFrontMatter.Read("---\nauthor: Ada\nmde:\n  date: 2026-12-13\n---\n").Form);
            Assert.AreEqual(MdeFrontMatterForm.None, MdeFrontMatter.Read("---\ntype: Metric\ntitle: Ricavi\n---\n").Form);
            Assert.AreEqual(MdeFrontMatterForm.None, MdeFrontMatter.Read("# senza metadati\n").Form);
        }

        [TestMethod]
        public void Prefer_the_key_under_mde_and_list_the_duplicates()
        {
            var front = MdeFrontMatter.Read("---\ndocument_type: Document\nauthor: Ada\nmde:\n  document_type: slides\n---\n");

            Assert.AreEqual("slides", front.MdeScalar("document_type"));
            Assert.AreEqual("Ada", front.MdeScalar("author"), "al primo livello quando sotto mde: non c'è");
            CollectionAssert.AreEqual(new[] { "document_type" }, front.Duplicates.ToList());
        }

        [TestMethod]
        public void Read_okf_and_shared_keys_only_at_the_top_level()
        {
            var front = MdeFrontMatter.Read("---\ntitle: Vero\nmde:\n  title: Altro\n  type: Finto\n  status: draft\n---\n");

            Assert.AreEqual("Vero", front.Scalar("title"));
            Assert.IsNull(front.Scalar("type"), "type sotto mde: non è il type di OKF");
            Assert.IsFalse(front.Has("status"));
            Assert.AreEqual(0, front.Duplicates.Count, "title non è una chiave di MDE: non è un doppione");
        }

        [TestMethod]
        public void Leave_the_mde_block_of_a_skill_alone()
        {
            // Il ramo mde: delle skill (origin, version) non contiene chiavi dei documenti.
            var front = MdeFrontMatter.Read("---\nname: mde-doc\ndescription: scrive\nmde:\n  origin: mdexplorer\n  version: 3\n---\n");

            Assert.AreEqual(MdeFrontMatterForm.None, front.Form);
            Assert.IsNull(front.MdeScalar("document_type"));
            CollectionAssert.AreEqual(new[] { "origin", "version" }, front.NamespacedKeys.ToList());
        }

        [TestMethod]
        public void Treat_an_mde_key_that_is_not_a_mapping_as_no_namespace()
        {
            var front = MdeFrontMatter.Read("---\nmde: sì\nauthor: Ada\n---\n");
            Assert.AreEqual("Ada", front.MdeScalar("author"));
            Assert.AreEqual(MdeFrontMatterForm.TopLevel, front.Form);
        }

        [TestMethod]
        public void Locate_a_key_in_the_file_in_the_two_forms()
        {
            // Righe da 1 nel file, fine esclusa.
            Assert.AreEqual(new MdeFrontMatterKey("reveal", false, 5, 9, 0), MdeFrontMatter.Read(TopLevel).Locate("reveal"));
            Assert.AreEqual(new MdeFrontMatterKey("document_type", false, 4, 5, 0), MdeFrontMatter.Read(TopLevel).Locate("document_type"));
            Assert.AreEqual(new MdeFrontMatterKey("reveal", true, 9, 13, 2), MdeFrontMatter.Read(Namespaced).Locate("reveal"));
            Assert.AreEqual(new MdeFrontMatterKey("author", true, 7, 8, 2), MdeFrontMatter.Read(Namespaced).Locate("author"));
            Assert.IsNull(MdeFrontMatter.Read(Namespaced).Locate("e2e"));

            // Sotto mde: l'ultima chiave finisce dove inizia la chiave successiva del primo livello.
            var between = MdeFrontMatter.Read("---\nmde:\n  author: Ada\n  reveal:\n    theme: black\ntitle: Dopo\n---\n");
            Assert.AreEqual(new MdeFrontMatterKey("reveal", true, 4, 6, 2), between.Locate("reveal"));
        }

        [TestMethod]
        public void Say_where_the_body_starts_and_keep_the_yaml_text()
        {
            var front = MdeFrontMatter.Read("﻿---\r\nauthor: Ada\r\n---\r\n# Titolo\r\n");
            Assert.IsTrue(front.Present);
            Assert.AreEqual(4, front.BodyLine);
            Assert.AreEqual("author: Ada", front.Yaml);
            Assert.AreEqual(1, MdeFrontMatter.Read("# Titolo\n").BodyLine);
        }

        [TestMethod]
        public void Report_why_a_block_cannot_be_read()
        {
            var open = MdeFrontMatter.Read("---\nauthor: Ada\n# Titolo\n");
            Assert.IsTrue(open.Present);
            Assert.IsNotNull(open.Error);
            Assert.IsNull(open.MdeScalar("author"));

            var broken = MdeFrontMatter.Read("---\ntitle: Piano: seconda parte\n---\n");
            StringAssert.Contains(broken.Error, "2");
            Assert.AreEqual(MdeFrontMatterForm.None, broken.Form);
        }

        /// <summary>
        /// Sonda sui progetti veri, fuori dalla suite: con <c>MDE_FRONTMATTER_PROBE</c> = cartelle separate da ':' confronta,
        /// per ogni documento, i valori del lettore unico con quelli del descrittore di oggi e scrive le differenze.
        /// </summary>
        [TestMethod]
        public void Probe_real_projects_against_todays_descriptor()
        {
            var roots = Environment.GetEnvironmentVariable("MDE_FRONTMATTER_PROBE");
            if (string.IsNullOrEmpty(roots)) Assert.Inconclusive("MDE_FRONTMATTER_PROBE non impostata: sonda non eseguita.");

            var parser = new YamlDocumentDescriptorParser();
            var lines = new List<string>();
            int files = 0, withBlock = 0, same = 0;
            var forms = new Dictionary<MdeFrontMatterForm, int>();
            var n = 0;
            foreach (var root in roots.Split(':', StringSplitOptions.RemoveEmptyEntries))
            {
                n++;
                foreach (var file in OkfConformance.BundleFiles(root, _ => false))
                {
                    files++;
                    var path = file.Path;
                    var text = file.Text;
                    var front = MdeFrontMatter.Read(text);
                    forms[front.Form] = forms.GetValueOrDefault(front.Form) + 1;
                    var old = parser.GetDescriptor(text);
                    if (front.Present) withBlock++;
                    var word = front.MdeNode("word_section") as YamlMappingNode;
                    string Word(string key) => word != null && word.Children.TryGetValue(new YamlScalarNode(key), out var v) ? (v as YamlScalarNode)?.Value : null;
                    var now = $"{front.MdeScalar("author")}|{front.MdeScalar("document_type")}|{front.MdeScalar("email")}|{front.Scalar("title")}|{front.MdeScalar("date")}|{Word("document_header")}|{string.Equals(Word("write_toc"), "true", StringComparison.OrdinalIgnoreCase)}";
                    var before = old == null ? "||||||False" : $"{old.Author}|{old.DocumentType}|{old.Email}|{old.Title}|{old.Date}|{old.WordSection?.DocumentHeader}|{old.WordSection?.WriteToc == true}";
                    if (now == before) same++;
                    else lines.Add($"{n}/{path}\n   oggi:  {before}\n   nuovo: {now}{(front.Error != null ? "\n   errore: " + front.Error : "")}");
                }
            }
            var report = $"documenti {files}, con blocco {withBlock}, uguali {same}, diversi {lines.Count}\nforme: {string.Join(", ", forms.Select(f => $"{f.Key}={f.Value}"))}\n" + string.Join("\n", lines);
            var output = Environment.GetEnvironmentVariable("MDE_FRONTMATTER_PROBE_OUT");
            if (!string.IsNullOrEmpty(output)) File.WriteAllText(output, report);
            Assert.Inconclusive(report.Length > 3000 ? report.Substring(0, 3000) : report);
        }

        private static string Describe(YamlNode node) => node switch
        {
            YamlScalarNode s => s.Value,
            YamlMappingNode m => string.Concat(m.Children.Select(c => $"{((YamlScalarNode)c.Key).Value}={(c.Value is YamlMappingNode ? "{" + Describe(c.Value) + "}" : Describe(c.Value))};")),
            YamlSequenceNode q => "[" + string.Join(",", q.Children.Select(Describe)) + "]",
            _ => null,
        };
    }
}
