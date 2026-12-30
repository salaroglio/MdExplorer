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
            Assert.AreEqual(1, VerificationDocument.Parse("```\n```\n\n" + Text).Sections.Count, "un blocco vuoto non disturba");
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

        // ── Il diagramma nella specifica ─────────────────────────────────────────

        private const string Diagram = "```plantuml\n@startuml\n[*] --> Bozza\nBozza --> DalCapo : invia / richiedente\nDalCapo --> [*] : approva / capo\n@enduml\n```\n";
        private const string Included = "```plantuml(@md, ./spese.md)\n```\n\n```lean-regola\nmaiStesso invia approva\n---\nA.\n```\n";

        private RequestInfo Request => new() { CurrentRoot = _root, CurrentQueryRequest = "spese.verifica.md", AbsolutePathFile = _path };
        private VerificationSection Read(string specification, string text = Included)
        {
            File.WriteAllText(Path.Combine(_root, "spese.md"), specification);
            return VerificationDocument.Parse(text, VerificationDocument.Reader(Request)).Sections.Single();
        }

        [TestMethod]
        public void Take_the_diagram_from_the_specification()
        {
            var section = Read("# Spese\n\nTesto.\n\n" + Diagram);
            Assert.AreEqual(0, section.Errors.Count);
            Assert.IsNull(section.Blocks[0].Error);
            Assert.AreEqual(("spese.md", 6), (section.Source, section.Line));
            Assert.AreNotEqual(section.DiagramPrint, Read("# Spese\n\n" + Diagram.Replace("/ capo", "/ direttore")).DiagramPrint, "se cambia nella specifica, l'esito non vale più");

            var broken = Read("# Spese\n\n" + Diagram.Replace("DalCapo --> [*] : approva / capo", "boh"));
            StringAssert.StartsWith(broken.At(broken.Errors[0].Line, broken.Errors[0].Message), "spese.md, riga 7: ");

            // Quello che si verifica è quello che si vede.
            Read("# Spese\n\n" + Diagram);
            var page = new MdExplorer.Features.Commands.FromExternalDataToPlantuml(Microsoft.Extensions.Logging.Abstractions.NullLogger<MdExplorer.Features.Commands.FromExternalDataToPlantuml>.Instance).TransformInNewMDFromMD(Included, Request);
            StringAssert.Contains(page, Diagram);
        }

        [TestMethod]
        public void Say_which_diagram_is_missing_or_ambiguous()
        {
            string Error(string specification, string text = Included) => Read(specification, text).Errors.Single().Message;
            StringAssert.Contains(Error("# Spese\n\n```plantuml\n@startuml\nAnna -> Bruno : ciao\n@enduml\n```\n"), "non c'è un diagramma di stato");
            var two = "# Spese\n\n## Rimborso\n\n" + Diagram + "\n### Nota\n\n## **Anticipo**\n\n" + Diagram.Replace("DalCapo", "InCassa");
            StringAssert.Contains(Error(two), "2 diagrammi");
            StringAssert.Contains(Read(two, Included.Replace("spese.md)\n", "spese.md)\nAnticipo\n")).Diagram, "InCassa");
            StringAssert.Contains(Read(two, Included.Replace("spese.md)\n", "spese.md)\n## Rimborso\n")).Diagram, "DalCapo");
            StringAssert.Contains(Error(two, Included.Replace("spese.md)\n", "spese.md)\nAltro\n")), "non c'è il titolo");
            StringAssert.Contains(Error("# Spese", Included.Replace("./spese.md", "./altro.md")), "file non trovato");
            StringAssert.Contains(Error("# Spese", Included.Replace("./spese.md", "../../fuori.md")), "esce dalla cartella");
        }

        [TestMethod]
        public void Put_a_wrong_condition_on_its_own_rule()
        {
            var specification = "# Spese\n\n" + Diagram.Replace("invia /", "invia [importo <= 1000] /") + "";
            string Rule(string rule) => $"```lean-regola\n{rule}\n---\nX.\n```\n\n";
            var head = "```plantuml(@md, ./spese.md)\n```\n\n";
            var alone = Read(specification, head + Rule("soloSe DalCapo [importo = urgente]"));
            StringAssert.Contains(alone.Blocks[0].Error, "importo");
            Assert.IsNotNull(alone.Model);
            var three = Read(specification, head + Rule("arrivaSempre DalCapo") + Rule("maiStesso invia approva") + Rule("soloSe DalCapo [importo = urgente]") + Rule("soloSe DalCapo [importo <= 1000]"));
            CollectionAssert.AreEqual(new[] { true, true, false, true }, three.Blocks.Select(b => b.Error == null).ToArray());
        }

        [TestMethod]
        public void Refuse_a_name_that_means_two_states()
        {
            var two = "```plantuml\n@startuml\nstate \"In attesa\" as A\nstate \"In attesa\" as B\n[*] --> A\nA --> B : invia [importo > 1000]\nB --> [*] : approva\n@enduml\n```\n";
            string Error(string name) => Read(two, Included.Replace("maiStesso invia approva", $"soloSe {name} [importo > 1000]")).Blocks[0].Error;
            StringAssert.Contains(Error("\"In attesa\""), "A, B");
            Assert.IsNull(Error("B"));
        }

        [TestMethod]
        public void Doubt_old_outcomes_when_the_translation_changes()
        {
            var now = Read("# Spese\n\n" + Diagram);
            var before = now with { Model = now.Model with { Transitions = now.Model.Transitions.Select(t => t with { Actor = "" }).ToList() } };   // lo stesso testo, tradotto da una versione con un difetto
            Assert.AreNotEqual(before.DiagramPrint, now.DiagramPrint);
            Assert.AreNotEqual(before.RulePrint(before.Blocks[0]), now.RulePrint(now.Blocks[0]));
            Assert.AreNotEqual(VerificationRecord.PathFor("/p/spese.md"), VerificationRecord.PathFor("/p/spese.verifica.md"));
            Assert.AreEqual("/p/spese.verifica.json", VerificationRecord.PathFor("/p/spese.verifica.md"));
        }

        // ── Il diagramma anonimo ─────────────────────────────────────────────────

        [TestMethod]
        public void Hide_every_name_and_keep_the_lean_the_same()
        {
            const string secret = @"@startuml Contratti_Rossi
skinparam state { BackgroundColor<<Rossi>> #AABB12 }
title Ordini della Rossi SpA
' chiedere a Mario
state ""In attesa di Mario"" as InAttesa
[*] --> InAttesa
InAttesa --> Lavorazione : invia offerta [importo <= 1250,50 e non urgente] / commerciale
InAttesa --> Direzione : invia offerta [importo > 1250,50 o sconto >= 30] / commerciale
InAttesa --> Scartata : invia offerta [altrimenti] / commerciale
state Lavorazione {
  [*] --> Prima
  Prima --> [*] : fatto [esito = positivo] / tecnico
  Prima --> Prima : rifai [esito != positivo] / tecnico
}
note right of Direzione : Mario decide
Lavorazione --> [*]
Direzione --> [*] : firma\\nsubito / Mario
Scartata --> [*]
@enduml";
            ProcessModel Model(string text)
            {
                var parse = StateDiagramParser.Parse(text);
                Assert.IsTrue(parse.IsValid, string.Join("; ", parse.Errors.Select(e => e.Line + ": " + e.Message)) + "\n" + text);
                var build = ProcessModelBuilder.Build(parse.Diagram, ProcessRuleSet.Empty);
                Assert.IsNotNull(build.Model, string.Join("; ", build.Errors.Select(e => e.Line + ": " + e.Message)) + "\n" + text);
                return build.Model;
            }
            var text = AnonymousDiagram.Of(secret.Replace("\\\\n", "\\n"), Model(secret));
            foreach (var word in new[] { "rossi", "spa", "mario", "attesa", "lavorazione", "direzione", "offerta", "importo", "1250", "sconto", "30", "urgente", "commerciale", "esito", "positivo", "tecnico", "firma", "ordini", "AABB" })
                Assert.IsFalse(text.Contains(word, StringComparison.OrdinalIgnoreCase), word + "\n" + text);
            StringAssert.Contains(text, "[dato1 <= 20,50 e non");   // l'ordine dei numeri resta: 30 < 1250,50
            StringAssert.Contains(text, ">= 10]");
            Assert.AreEqual(secret.Split('\n').Length, text.Split('\n').Length);
            Assert.AreEqual(AnonymousDiagram.Shape(Model(secret)), AnonymousDiagram.Shape(Model(text)));
            Assert.AreNotEqual(AnonymousDiagram.Shape(Model(secret)), AnonymousDiagram.Shape(Model(secret.Replace("<= 1250,50", "< 1250,50"))));
            Assert.IsFalse(AnonymousDiagram.Of("Mario fa cose [*", null).Contains("Mario"), "anche se il diagramma non si legge");
        }

        // ── La skill ─────────────────────────────────────────────────────────────

        /// <summary>La skill insegna a scrivere le regole: se un suo esempio non si leggesse, MarkAgent sbaglierebbe sempre.</summary>
        [TestMethod]
        public void Read_every_example_of_the_skill()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "MdExplorer", "skills"))) dir = dir.Parent;
            var skill = File.ReadAllText(Path.Combine(dir.FullName, "MdExplorer", "skills", "mde-verifica-specifica-lean", "SKILL.md")).Replace("\r\n", "\n");
            var specification = "Nessuno può approvare la propria richiesta.\n\n```plantuml\n@startuml\n[*] --> Bozza\nBozza --> DalCapo : invia [importo <= 1000] / richiedente\nBozza --> DalDirettore : invia [importo > 1000] / richiedente\n"
                + "DalCapo --> Approvata : approva / capo\nDalCapo --> Rifiutata : rifiuta / capo\nDalDirettore --> Approvata : approva / direttore\nApprovata --> [*]\nRifiutata --> [*]\n@enduml\n```\n";

            var example = skill.Split("`````markdown\n")[1].Split("\n`````")[0];
            var section = Read(specification, example);
            Assert.AreEqual(0, section.Errors.Count);
            Assert.IsNull(section.Blocks.Single().Error);
            Assert.IsNull(new VerificationView(_path, true).QuoteNote(section.Blocks[0]));

            var rules = System.Text.RegularExpressions.Regex.Matches(skill.Split("### Le regole")[1].Split("\n## ")[0], @"^\| `([^`…]+)` \|", System.Text.RegularExpressions.RegexOptions.Multiline).Select(m => m.Groups[1].Value).Where(r => r.Contains(' ')).ToList();
            Assert.IsTrue(rules.Count >= 7, string.Join("\n", rules));
            foreach (var rule in rules)
                Assert.IsNull(Read(specification, $"```plantuml(@md, spese.md)\n```\n\n```lean-regola\n{rule}\n---\nX.\n```\n").Blocks[0].Error, rule);
        }
    }
}
