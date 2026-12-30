using System;
using System.IO;
using System.Linq;
using Markdig;
using MdExplorer.Abstractions.Models;
using MdExplorer.Features.Commands.html;
using MdExplorer.Features.Commands.pdf;
using MdExplorer.Features.Diagrams.States;
using MdExplorer.Features.Diagrams.States.Verification;
using MdExplorer.Features.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MdExplorer.Features.Tests.Diagrams
{
    /// <summary>Il documento di verifica: come si legge, come si vede, quando un esito o una conferma non valgono più.</summary>
    [TestClass]
    public class VerificationDocument_Should
    {
        private const string Text = @"---
title: Spese
---
# Verifica

```plantuml
@startuml
[*] --> Bozza
Bozza --> DalCapo : invia / richiedente
DalCapo --> [*] : approva / capo
@enduml
```

```lean-regola
maiStesso invia approva
---
Chi chiede non può approvare.
> Nessuno può approvare la **propria** richiesta.
```

```lean-regola
ipotesi ruoliDistinti richiedente capo
---
Un capo non chiede spese.
```

```lean-regola
arrivaSempre Sospesa
---
Uno stato che non c'è <b>
```
";
        private string _root, _path;

        [TestInitialize]
        public void Setup()
        {
            UiText.Use(new FixedUiLanguage("it"));
            _root = Directory.CreateTempSubdirectory("mde-verifica-").FullName;
            File.WriteAllText(_path = Path.Combine(_root, "spese.verifica.md"), Text);
        }
        [TestCleanup] public void Cleanup() { UiText.Use(null); Directory.Delete(_root, true); }

        private string Page(string text, bool readOnly = false)
        {
            var (command, request) = (new FromLeanRuleToVerificationHtml(), new RequestInfo { AbsolutePathFile = _path, ReadOnly = readOnly });
            var html = Markdown.ToHtml(command.TransformInNewMDFromMD(text, request), new MarkdownPipelineBuilder().UseYamlFrontMatter().UseAdvancedExtensions().Build());
            return System.Net.WebUtility.HtmlDecode(command.TransformAfterConversion(html, request));
        }

        private static VerificationRecord Judged(VerificationDocument document, RuleVerdict verdict)
        {
            var (section, record) = (document.Sections[0], new VerificationRecord());
            record.Processes[section.DiagramPrint] = new(DateTime.UtcNow, null, new());
            record.Outcomes[section.RulePrint(section.Blocks[0])] = new(section.Blocks[0].Rule, verdict, "perché", "Bozza → invia", DateTime.UtcNow);
            record.Confirmations[section.Blocks[0].Confirmation] = new(section.Blocks[0].Rule, "Anna", DateTime.UtcNow);
            return record;
        }

        [TestMethod]
        public void Read_diagram_rules_and_their_lines()
        {
            var section = VerificationDocument.Parse(Text.Replace("\n", "\r\n")).Sections.Single();
            Assert.AreEqual(0, section.Errors.Count);
            Assert.AreEqual(2, section.Blocks.Count(b => b.Error == null));
            Assert.AreEqual("Nessuno può approvare la **propria** richiesta.", section.Blocks[0].Quote);
            Assert.AreEqual("```lean-regola", Text.Split('\n')[section.Blocks[0].Line - 1].Trim());
            Assert.AreEqual(1, section.Model.Rules.Count);
            StringAssert.Contains(section.Blocks[2].Error, "Sospesa");

            var broken = VerificationDocument.Parse(Text.Replace("DalCapo --> [*] : approva / capo", "boh")).Sections.Single();
            Assert.IsNull(broken.Model);
            Assert.AreEqual("boh", Text.Replace("DalCapo --> [*] : approva / capo", "boh").Split('\n')[broken.Errors[0].Line - 1].Trim());
        }

        [TestMethod]
        public void Tie_the_rules_to_the_diagram_before_them()
        {
            var two = VerificationDocument.Parse(Text + "\n```plantuml\n@startuml\n[*] --> X\nX --> [*] : y\n@enduml\n```\n\n```lean-regola\npuoArrivare X\n---\nCi si arriva.\n```\n");
            CollectionAssert.AreEqual(new[] { 3, 1 }, two.Sections.Select(s => s.Blocks.Count).ToArray());
            Assert.IsNull(two.Sections[1].Blocks[0].Error);
            StringAssert.Contains(VerificationDocument.Parse("```lean-regola\npuoArrivare X\n---\nCi si arriva.\n```").Sections.Single().Errors.Single().Message, "diagramma");
            foreach (var bad in new[] { "puoArrivare X\npuoArrivare Y\n---\nDue.", "---\nNiente.", "puoArrivare DalCapo" })
                Assert.IsNotNull(VerificationDocument.Parse(Text + $"\n```lean-regola\n{bad}\n```\n").Blocks.Last().Error, bad);
        }

        [TestMethod]
        public void Show_the_outcome_on_the_row_and_forget_it_when_something_changes()
        {
            Judged(VerificationDocument.Parse(Text), RuleVerdict.Violated).Save(_path);
            var page = Page(Text);
            StringAssert.Contains(page, "Violata");
            StringAssert.Contains(page, "Bozza → invia");
            Assert.IsFalse(new VerificationView(_path, true).Row(VerificationDocument.Parse(Text).Sections[0], VerificationDocument.Parse(Text).Sections[0].Blocks[2]).Contains("<b>"), "il testo non diventa HTML");
            StringAssert.Contains(page, "Confermata da Anna");
            
            Assert.AreEqual(1, page.Split("mde-verify-bar ").Length - 1);

            // La conferma guarda le due colonne, l'esito il diagramma, la regola e le ipotesi.
            foreach (var (from, to, outcome, confirmation) in new[]
            {
                ("Chi chiede non può approvare.", "Chi chiede può approvare.", true, false),
                ("la **propria** richiesta", "la richiesta di un altro", true, false),
                ("approva / capo", "approva / direttore", false, true),
                ("ipotesi ruoliDistinti richiedente capo", "ipotesi giriFiniti", false, true),
                ("title: Spese", "title: Altro", true, true),
            })
            {
                page = Page(Text.Replace(from, to));
                Assert.AreEqual(outcome, page.Contains("Violata"), from);
                Assert.AreEqual(!outcome, page.Contains("Da ricontrollare"), from);
                Assert.AreEqual(confirmation, page.Contains("Confermata da Anna"), from);
                Assert.AreEqual(!confirmation, page.Contains("da riconfermare"), from);
            }
        }

        [TestMethod]
        public void Tell_when_the_sentence_is_no_longer_in_the_specification()
        {
            Assert.IsFalse(Page(Text).Contains("questa frase non è in"));   // senza specifica accanto non si può dire
            File.WriteAllText(Path.Combine(_root, "spese.md"), "Regole:\n\nNessuno può approvare\nla *propria* richiesta. Altro.");
            Assert.IsFalse(Page(Text).Contains("questa frase non è in"));
            File.WriteAllText(Path.Combine(_root, "spese.md"), "Ognuno approva la propria richiesta.");
            StringAssert.Contains(Page(Text), "questa frase non è in spese.md");
        }

        [TestMethod]
        public void Offer_the_buttons_only_where_they_work()
        {
            StringAssert.Contains(Page(Text), "<button");
            // I comandi che vengono dopo leggono la pagina come XML: un attributo senza valore li fermerebbe tutti.
            var section = VerificationDocument.Parse(Text).Sections[0];
            var view = new VerificationView(_path, buttons: true);
            System.Xml.Linq.XElement.Parse("<div>" + view.Bar(section) + string.Concat(section.Blocks.Select(b => view.Row(section, b))) + "</div>");
            Assert.IsFalse(Page(Text, readOnly: true).Contains("<button"));
            File.WriteAllText(VerificationRecord.PathFor(_path), "<<<<<<< HEAD");
            var page = Page(Text);
            StringAssert.Contains(page, "non si legge");
            Assert.IsFalse(page.Contains("<button"));
        }

        /// <summary>Il Lean mostrato non è un riassunto: ogni pezzo si ritrova, tale e quale, nel programma che si esegue.</summary>
        [TestMethod]
        public void Show_the_lean_that_is_really_run()
        {
            var text = Text.Replace("maiStesso invia approva", "maiStesso invia approva quando [importo > 10,5]").Replace("invia / richiedente", "invia [importo > 0] / richiedente")
                + "\n```lean-regola\nipotesi giriFiniti\n---\nI giri finiscono.\n```\n\n```lean-regola\narrivaSempre DalCapo\n---\nA.\n```\n\n```lean-regola\nsoloSe DalCapo [importo > 0]\n---\nB.\n```\n";
            var section = VerificationDocument.Parse(text).Sections.Single();
            var program = ProcessToLean.Program(section.Model);
            var good = section.Blocks.Where(b => b.Error == null).ToList();
            Assert.AreEqual(5, good.Count);
            foreach (var block in good) StringAssert.Contains(program, ProcessToLean.Of(section.Model, block.Node), block.Rule);
            StringAssert.Contains(ProcessToLean.Of(section.Model, good[0].Node), "applies := (.number \"importo\" .gt (105))");
            StringAssert.EndsWith(program, ProcessToLean.Question(section.Model));
            var page = Page(text);
            foreach (var block in good) StringAssert.Contains(page, ProcessToLean.Of(section.Model, block.Node));
            StringAssert.Contains(page, ProcessToLean.Question(section.Model));
            StringAssert.Contains(page, ProcessToLean.Library());
            Assert.IsFalse(new VerificationView(_path, true).Row(section, section.Blocks.First(b => b.Error != null)).Contains("mde-verify-source"));
        }

        [TestMethod]
        public void Leave_the_examples_as_code()
        {
            var page = Page("````markdown\n" + Text + "\n````\n");
            Assert.IsFalse(page.Contains("mde-verify"));
        }

        [TestMethod]
        public void Become_a_table_in_word_and_pdf()
        {
            Judged(VerificationDocument.Parse(Text), RuleVerdict.True).Save(_path);
            var text = new FromLeanRuleToVerificationPdf().TransformInNewMDFromMD(Text, new RequestInfo { AbsolutePathFile = _path });
            Assert.IsFalse(text.Contains("lean-regola"));
            StringAssert.Contains(text, "| maiStesso invia approva Lean: .neverSame \"invia\" \"approva\" | Chi chiede non può approvare.");
            StringAssert.Contains(text, "**Vera**");
            StringAssert.Contains(text, "approvare la propria richiesta.");
            StringAssert.Contains(text, "@enduml");
        }
    }
}
