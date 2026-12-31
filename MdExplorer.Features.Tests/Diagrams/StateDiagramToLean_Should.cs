using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using MdExplorer.Features.Diagrams.States;
using MdExplorer.Features.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MdExplorer.Features.Tests.Diagrams
{
    /// <summary>
    /// Dal diagramma di stato a Lean. I test che eseguono Lean vogliono il suo percorso in <c>MDE_TEST_LEAN</c>; senza,
    /// risultano «non eseguiti», non passati.
    /// </summary>
    [TestClass]
    public class StateDiagramToLean_Should
    {
        private const string Expenses = @"@startuml
skinparam shadowing false
[*] --> Bozza
Bozza --> DalCapo : invia [importo <= 1000] / richiedente
Bozza --> DalDirettore : invia [importo > 1000] / richiedente
DalCapo --> Approvata : approva / capo
DalCapo --> Rifiutata : rifiuta / capo
DalDirettore --> Approvata : approva / direttore
Approvata --> [*]
Rifiutata --> [*]
@enduml";

        [TestCleanup]
        public void Reset() => UiText.Use(null);

        // ── L'albero ─────────────────────────────────────────────────────────────

        [TestMethod]
        public void Keep_in_the_tree_what_is_written_and_where()
        {
            var parse = StateDiagramParser.Parse(Expenses);
            Assert.IsTrue(parse.IsValid, string.Join("\n", parse.Errors));
            var arrows = parse.Diagram.Members.OfType<TransitionDeclaration>().ToList();
            Assert.AreEqual(8, arrows.Count);
            Assert.IsTrue(arrows[0].From.IsPoint);
            Assert.AreEqual(new TransitionLabel(4, "invia", new NumberGuard(4, "importo", GuardOperator.LessOrEqual, 1000), "richiedente"), arrows[1].Label);
            Assert.IsTrue(arrows[7].To.IsPoint);
        }

        [TestMethod]
        public void Bind_not_before_and_before_or()
        {
            var guard = Guard("non a e b o importo >= 10,5 e tipo != urgente");
            Assert.AreEqual(new OrGuard(1,
                new AndGuard(1, new NotGuard(1, new FlagGuard(1, "a")), new FlagGuard(1, "b")),
                new AndGuard(1, new NumberGuard(1, "importo", GuardOperator.GreaterOrEqual, 10.5m), new NotGuard(1, new WordGuard(1, "tipo", "urgente")))), guard);
            Assert.AreEqual(Guard("non (a o b)"), Guard("!(a || b)"));
            Assert.AreEqual(Guard("completa"), Guard("completa = sì"));
            Assert.AreEqual(Guard("non completa"), Guard("completa = no"));
        }

        private static GuardNode Guard(string text)
        {
            var parse = StateDiagramParser.Parse($"A --> B : e [{text}]");
            Assert.IsTrue(parse.IsValid, string.Join("\n", parse.Errors));
            return ((TransitionDeclaration)parse.Diagram.Members[0]).Label.Guard;
        }

        [TestMethod]
        public void Skip_only_what_does_not_change_the_meaning()
        {
            var parse = StateDiagramParser.Parse(@"@startuml
title Spese
!theme plain
hide empty description
left to right direction
skinparam state {
  BackgroundColor White
}
<style>
stateDiagram { }
</style>
' commento
/' anche
A --> Z '/
note right of A : una nota
note left of A
  B --> C
end note
legend right
  C --> D
endlegend
state ""In attesa"" as A <<choice>> #pink
A : descrizione
A -[#red,dashed]-> B #blue
B <-down- C
A -[hidden]-> C
@enduml");
            Assert.IsTrue(parse.IsValid, string.Join("\n", parse.Errors));
            CollectionAssert.AreEqual(new[] { "A>B@24", "C>B@25" }, parse.Diagram.Members.OfType<TransitionDeclaration>().Select(t => $"{t.From.State}>{t.To.State}@{t.Line}").ToArray());
        }

        [TestMethod]
        [DataRow("A --> B : e [importo sopra soglia]", 1)]
        [DataRow("A --> B : e [importo <= 1.000]", 1)]
        [DataRow("A --> B : e [importo <= alto]", 1)]
        [DataRow("A --> B : e [(a o b]", 1)]
        [DataRow("A --> B : e [a", 1)]
        [DataRow("A --> B\n!include altro.puml", 2)]
        [DataRow("A --> B\nstate C <<fork>>", 2)]
        [DataRow("A --> B\nstate C {\nD --> E\n--\nF --> G\n}", 4)]
        [DataRow("A --> B\nstate C {\nD --> E", 2)]
        [DataRow("A --> B\n}", 2)]
        [DataRow("A --> B\nA --> C[H]", 2)]
        [DataRow("A --> B\nnote left\nC --> D", 2)]
        [DataRow("A -- B", 1)]
        public void Refuse_with_its_line_what_it_does_not_understand(string text, int line)
        {
            var parse = StateDiagramParser.Parse(text);
            Assert.AreEqual(1, parse.Errors.Count, string.Join("\n", parse.Errors));
            Assert.AreEqual(line, parse.Errors[0].Line);
        }

        [TestMethod]
        [DataRow("A --> [*]", 1)]
        [DataRow("[*] --> A", 1)]
        [DataRow("[*] --> A\nA --> B : e [x > 1]\nA --> [*] : f [x = alto]", 3)]
        [DataRow("[*] --> A\nA --> [*] : e [altrimenti]", 2)]
        [DataRow("[*] --> A\nA --> [*]\nA --> C : e\nstate C {\nD --> E\n}", 3)]
        [DataRow("[*] --> C\nstate C {\n[*] --> E\n}\nC --> [*]", 5)]
        public void Refuse_a_process_that_does_not_hold_together(string text, int line)
        {
            var build = ProcessModelBuilder.Read(text);
            Assert.IsFalse(build.IsValid);
            Assert.AreEqual(line, build.Errors[0].Line, string.Join("\n", build.Errors));
        }

        // ── Il testo di Lean ─────────────────────────────────────────────────────

        [TestMethod]
        public void Write_every_arrow_for_lean()
        {
            var text = ProcessToLean.Definition(Model(Expenses), "spese");
            StringAssert.Contains(text, @"source := ""Bozza"", target := ""DalCapo"", event := ""invia"", guard := (.number ""importo"" .le (1000)), actor := ""richiedente"", depth := 1");
            StringAssert.Contains(text, @"start := ""/start"", final := ""/end""");
            var scaled = ProcessToLean.Definition(Model("[*] --> A\nA --> [*] : e [x <= 10.5]\nA --> [*] : e [x > 11]"), "p");
            StringAssert.Contains(scaled, ".le (105)");
            StringAssert.Contains(scaled, ".gt (110)");
        }

        [TestMethod]
        public void Never_take_an_incomplete_result_for_a_good_one()
        {
            foreach (var output in new[] { Array.Empty<string>(), new[] { "unreached\tBozza\t\t" }, new[] { "boh\tBozza\t\t", "end" }, new[] { "unreached\tNessuno\t\t", "end" } })
                Assert.ThrowsExactly<InvalidOperationException>(() => ProcessProblems.Read(Model(Expenses), output));
        }

        // ── Lean ─────────────────────────────────────────────────────────────────

        [TestMethod]
        public void Ask_only_about_the_refusal_the_director_does_not_have()
        {
            var problem = Run(Expenses).Single();
            Assert.AreEqual(ProcessProblemKind.Missing, problem.Kind);
            Assert.IsTrue(problem.IsQuestion);
            foreach (var part in new[] { "«DalDirettore»", "«rifiuta»", "«DalCapo»" }) StringAssert.Contains(problem.Message, part);
        }

        [TestMethod]
        public void Tell_what_goes_wrong_and_in_which_case()
        {
            Has(Run(Expenses.Replace("DalCapo --> Approvata : approva / capo\nDalCapo --> Rifiutata : rifiuta / capo\n", "").Replace("DalCapo --> Approvata : approva / capo\r\nDalCapo --> Rifiutata : rifiuta / capo\r\n", "")),
                ProcessProblemKind.DeadEnd, "«DalCapo»", "1000", "Bozza → invia → DalCapo");
            Has(Run(Expenses.Replace("importo > 1000", "importo > 5000")), ProcessProblemKind.DeadEnd, "«Bozza»", "importo", "1000", "5000");
            Has(Run(Expenses.Replace("importo > 1000", "importo > 5000").Replace("Approvata --> [*]", "Approvata --> [*]\nBozza --> [*] : ritira")), ProcessProblemKind.Gap, "«Bozza»", "«invia»", "importo", "1000", "5000");
            Has(Run(Expenses.Replace("importo > 1000", "importo >= 1000")), ProcessProblemKind.Overlap, "importo = 1000", "«DalCapo»", "«DalDirettore»");
            Has(Run(Expenses.Replace("importo > 1000]", "importo > 1000 e importo < 10]")), ProcessProblemKind.NeverTaken, "«DalDirettore»");
            Has(Run("[*] --> A\nA --> B : va\nB --> C : va\nC --> B : torna\nA --> [*] : fine"), ProcessProblemKind.Loop, "«B»", "«C»");
            Has(Run("[*] --> A\nA --> B : va\nB --> A : torna\nB --> [*] : fine"), ProcessProblemKind.Again, "«A»", "«B»");
            Has(Run("[*] --> A\nA --> [*] : fine\nZ --> [*]"), ProcessProblemKind.Unreached, "«Z»");
        }

        [TestMethod]
        public void Leave_out_of_the_case_the_data_that_do_not_matter()
        {
            var problem = Run("[*] --> A\nA --> [*] : e [x > 5]\nA --> B : e [x <= 5]\nB --> [*] : f [urgente]\nB --> [*] : f [non urgente e tipo = raro]").Single(p => p.Kind == ProcessProblemKind.DeadEnd);
            StringAssert.Contains(problem.Message, "urgente");
            StringAssert.Contains(problem.Message, "tipo");
            StringAssert.Contains(problem.Message, "x");
            var other = Run("[*] --> A\nA --> B : e [x > 5]\nA --> B : e [x <= 5]\nA --> [*] : f").Single(p => p.Kind == ProcessProblemKind.DeadEnd);
            Assert.IsFalse(other.Message.Contains("x"), other.Message);
        }

        [TestMethod]
        public void Enter_and_leave_a_state_that_contains_others()
        {
            const string text = @"[*] --> Esame
state ""In esame"" as Esame {
  [*] --> Tecnico
  Tecnico --> Legale : ok
  Legale --> [*] : ok
  Legale --> Tecnico : annulla
}
Esame --> Firmata
Esame --> Chiusa : annulla
Firmata --> [*]
Chiusa --> [*]";
            // Da «Legale», «annulla» torna al Tecnico: vince la freccia interna, quindi non ce ne sono due.
            var problems = Run(text);
            Assert.IsFalse(problems.Any(p => !p.IsQuestion), string.Join("\n", problems));
            Has(Run(text.Replace("Esame --> Firmata\n", "").Replace("Esame --> Firmata\r\n", "").Replace("Firmata --> [*]", "")), ProcessProblemKind.Again, "«Tecnico»");
            Has(Run(text.Replace("  Legale --> [*] : ok", "  Legale --> Fermo : ok\n  Tecnico --> [*] : salta").Replace("Esame --> Chiusa : annulla", "Firmata --> Chiusa : annulla")), ProcessProblemKind.DeadEnd, "«Fermo»", "Tecnico → ok → Legale");
        }

        // ── I difetti trovati dalla revisione del 30/12/2026 ─────────────────────

        [TestMethod]
        public void Read_the_arrows_of_a_state_named_like_a_keyword()
        {
            foreach (var name in new[] { "Note", "Title", "Header", "Footer", "Caption", "Scale", "Legend", "State" })
            {
                var parse = StateDiagramParser.Parse($"[*] --> A\nA --> {name} : scrivi\n{name} --> B\n{name} --> [*] : chiudi\nB --> [*]\ntitle prima --> dopo");
                Assert.IsTrue(parse.IsValid, name + "\n" + string.Join("\n", parse.Errors));
                Assert.AreEqual(5, parse.Diagram.Members.Count, name);
            }
        }

        [TestMethod]
        public void Not_lose_lines_to_a_comment()
        {
            Assert.AreEqual(3, StateDiagramParser.Parse("[*] --> A\n' vecchio /' qui\nA --> B : x\n' fine '/\nA --> [*] : y").Diagram.Members.Count);
            Assert.AreEqual(1, StateDiagramParser.Parse("/' uno\nA --> C\ndue '/ A --> B /' tre '/").Diagram.Members.Count);
        }

        [TestMethod]
        public void Read_the_inline_styles()
        {
            var parse = StateDiagramParser.Parse("state A #pink;line:red {\n[*] --> B\nB --> [*] : x\n}\nstate C #line:red;text:blue : descrizione\nstate D ##[dashed]blue\nnote right of A #line:red\nA --> Z\nend note\nnote left of A #red : una riga\nC --> D #red : e [x > 1]\nC --> D #blue: f");
            Assert.IsTrue(parse.IsValid, string.Join("\n", parse.Errors));
            CollectionAssert.AreEqual(new[] { "e", "f" }, parse.Diagram.Members.OfType<TransitionDeclaration>().Select(t => t.Label.Event).ToArray());
        }

        [TestMethod]
        public void Keep_a_state_with_empty_braces()
            => Has(Run("[*] --> A\nA --> [*] : e\nstate C {\n}\nC --> [*] : x"), ProcessProblemKind.Unreached, "«C»");

        [TestMethod]
        public void Read_else_as_what_the_same_person_cannot_do_otherwise()
        {
            const string text = "[*] --> A\nA --> B : e [x > 5] / capo\nA --> C : e [altrimenti] / capo\nA --> D : e [x <= 3] / direttore\nB --> [*]\nC --> [*]\nD --> [*]";
            var other = Model(text).Transitions.Single(t => t.To == "C");
            Assert.AreEqual(new NotGuard(3, new NumberGuard(2, "x", GuardOperator.Greater, 5)), other.Guard);
            Assert.IsTrue(ProcessModelBuilder.Read(text.Replace(" [x <= 3]", "")).IsValid);
        }

        [TestMethod]
        public void Not_call_unhandled_an_automatic_step_that_can_wait()
            => Assert.AreEqual(0, Run("[*] --> A\nA --> B : [urgente]\nA --> C : invia\nB --> [*]\nC --> [*]").Count);

        [TestMethod]
        public void Ask_nothing_about_the_end_of_a_state_that_contains_others()
            => Assert.AreEqual(0, Run("[*] --> E\nstate E {\n[*] --> T\nT --> [*] : ok\n}\nE --> F\nE --> C : annulla\nF --> [*]\nC --> [*]").Count);

        [TestMethod]
        public void Keep_two_emoji_apart()
            => Assert.AreEqual(0, Run("[*] --> A\nA --> B : 👍\nA --> C : 👎\nB --> [*]\nC --> [*]").Count);

        [TestMethod]
        public void Say_that_it_does_not_know_when_the_cases_are_too_many()
        {
            var model = Model("[*] --> A\n" + string.Join("\n", Enumerable.Range(0, 20).Select(i => $"A --> [*] : e{i} [d{i} > {i}]")));
            var clock = Stopwatch.StartNew();
            var verdict = ProcessProblems.Read(model, Execute(ProcessToLean.Program(model)).Split('\n'));
            Assert.IsFalse(verdict.Checked);
            StringAssert.Contains(verdict.Reason, "3486784401");
            Assert.IsTrue(clock.Elapsed.TotalSeconds < 15, "lo si dice prima di provare");
        }

        private static void Has(IReadOnlyList<ProcessProblem> problems, ProcessProblemKind kind, params string[] parts)
        {
            var all = string.Join("\n", problems);
            Assert.IsTrue(problems.Any(p => p.Kind == kind && parts.All(x => (p.Message + " | " + p.Path).Contains(x))), $"{kind} {string.Join(" ", parts)}:\n{all}");
        }

        /// <summary>
        /// Diagrammi a caso, scritti come testo: Lean e un secondo calcolo, fatto qui in un altro modo (matrice di
        /// raggiungibilità su una griglia di valori), devono dire la stessa cosa.
        /// </summary>
        [TestMethod]
        public void Agree_with_a_second_calculation_on_random_diagrams()
        {
            var random = new Random(20261230);
            var diagrams = Enumerable.Range(0, 250).Select(_ => RandomDiagram.Create(random)).ToList();
            var models = diagrams.Select(d => Model(d.Text)).ToList();
            Assert.IsTrue(diagrams.Count(d => d.Text.Contains("Box {")) > 40 && diagrams.Count(d => d.Text.Contains("altrimenti")) > 10, "servono abbastanza stati composti e «altrimenti»");
            var program = new StringBuilder(ProcessToLean.Library()).Append("\nopen MdeProcess\n");
            for (var i = 0; i < models.Count; i++) program.Append(ProcessToLean.Definition(models[i], "p" + i)).Append($"#eval report p{i}\n");
            var results = Execute(program.ToString()).Split("end\n").SkipLast(1).Select(r => r.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => l.Split('\t')).ToList()).ToList();
            Assert.AreEqual(models.Count, results.Count);

            var seen = new Dictionary<string, int>();
            for (var i = 0; i < models.Count; i++)
            {
                var lean = results[i].Where(p => p[0] != "missing").Select(p => p[0] switch
                {
                    "overlap" => $"overlap {p[1]} {string.Join("+", new[] { p[2], p[3] }.Select(a => models[i].Transitions[int.Parse(a, CultureInfo.InvariantCulture)].Declaration).OrderBy(x => x))}",
                    "loop" or "again" => p[0] + " " + string.Join(",", p[1].Split(',').OrderBy(x => x, StringComparer.Ordinal)),
                    _ => (p[0] + " " + string.Join(" ", p.Skip(1).Take(p.Length - 3))),
                }).OrderBy(x => x, StringComparer.Ordinal).ToList();
                var here = diagrams[i].Problems().OrderBy(x => x, StringComparer.Ordinal).ToList();
                CollectionAssert.AreEqual(here, lean, $"{diagrams[i].Text}\n\nqui:\n{string.Join("\n", here)}\n\nLean:\n{string.Join("\n", lean)}");
                foreach (var k in here.Select(h => h.Split(' ')[0]).Distinct()) seen[k] = seen.GetValueOrDefault(k) + 1;
            }
            Console.WriteLine(string.Join(", ", seen.Select(k => $"{k.Key} {k.Value}")));
            foreach (var kind in new[] { "deadEnd", "loop", "gap", "overlap", "again", "unreached", "neverTaken" })
                Assert.IsTrue(seen.GetValueOrDefault(kind) >= 5, $"troppo pochi casi di {kind} per dire qualcosa");
        }

        /// <summary>
        /// Il traduttore contro PlantUML stesso: le frecce disegnate devono essere quelle lette, riga per riga.
        /// </summary>
        [TestMethod]
        public void Read_the_same_arrows_plantuml_draws()
        {
            var random = new Random(20261231);
            var texts = Enumerable.Range(0, 60).Select(_ => "@startuml\nhide empty description\n" + RandomDiagram.Create(random).Text + "\n@enduml\n").ToList();
            texts.Add("@startuml\n[*] --> A\nA --> Note : scrivi\n' vecchio /' qui\nA --> B : x [importo <= 1000] / capo\n' fine '/\nstate C #pink;line:red {\n[*] --> D\nD --> [*] : ok\n}\nnote right of A #line:red\nA --> Z\nend note\nB --> C #red : v\nC -[#red,dashed]-> A : torna\nA <-- D : su\nstate V {\n}\nV --> [*]\nNote --> [*]\n@enduml\n");
            var drawings = Draw(texts);
            for (var i = 0; i < texts.Count; i++)
            {
                var parse = StateDiagramParser.Parse(texts[i]);
                Assert.IsTrue(parse.IsValid, texts[i] + string.Join("\n", parse.Errors));
                var differences = DrawnArrows.Differences(parse.Diagram, drawings[i]);
                Assert.AreEqual(0, differences.Count, texts[i] + string.Join("\n", differences));
            }
            // E se una freccia si perde, lo si vede.
            var last = StateDiagramParser.Parse(texts[^1].Replace("A --> B : x", "' A --> B : x")).Diagram;
            StringAssert.Contains(DrawnArrows.Differences(last, drawings[^1]).Single().Message, "A → B");
            Assert.ThrowsExactly<InvalidOperationException>(() => DrawnArrows.Differences(last, "<svg></svg>"));
        }

        private static List<string> Draw(List<string> texts)
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "MdExplorer", "Binaries", "plantuml.jar"))) dir = dir.Parent;
            if (dir == null) Assert.Inconclusive("plantuml.jar non trovato");
            var folder = Directory.CreateTempSubdirectory("mde-puml-").FullName;
            try
            {
                for (var i = 0; i < texts.Count; i++) File.WriteAllText(Path.Combine(folder, $"d{i}.puml"), texts[i], new UTF8Encoding(false));
                var args = new[] { "-Djava.awt.headless=true", "-jar", Path.Combine(dir.FullName, "MdExplorer", "Binaries", "plantuml.jar"), "-charset", "UTF-8", "-tsvg", folder };
                try
                {
                    using var p = Process.Start(new ProcessStartInfo("java", args) { UseShellExecute = false });
                    p.WaitForExit();
                }
                catch (System.ComponentModel.Win32Exception) { Assert.Inconclusive("java non trovato: test non eseguito."); }
                return Enumerable.Range(0, texts.Count).Select(i => File.ReadAllText(Path.Combine(folder, $"d{i}.svg"))).ToList();
            }
            finally { Directory.Delete(folder, true); }
        }

        // ── Le regole prese dal testo ────────────────────────────────────────────

        [TestMethod]
        public void Judge_the_rules_of_the_expenses()
        {
            var rules = Rules(Expenses, "arrivaSempre Approvata Rifiutata\nmaiStesso invia approva\nmaiSenzaPrima approva invia\nsoloSe DalDirettore [importo > 1000]\nsoloSe DalDirettore [importo > 5000]\npuoArrivare Rifiutata quando [importo > 1000]\npuoArrivare Rifiutata\narrivaSempre Rifiutata\nmaiSenzaPrima approva invia quando [importo > 5 e importo < 3]");
            CollectionAssert.AreEqual(new[] { RuleVerdict.True, RuleVerdict.Violated, RuleVerdict.True, RuleVerdict.True, RuleVerdict.Violated, RuleVerdict.Violated, RuleVerdict.True, RuleVerdict.Violated, RuleVerdict.Empty },
                rules.Select(r => r.Verdict).ToArray(), string.Join("\n", rules));
            StringAssert.Contains(rules[1].Message, "«richiedente»");
            StringAssert.Contains(rules[1].Message, "«capo»");
            StringAssert.Contains(rules[4].Message, "importo");
            Assert.AreNotEqual("", rules[4].Path);
            CollectionAssert.AreEqual(new[] { RuleVerdict.True, RuleVerdict.Violated }, Rules(Expenses, "maiSenzaPrima Rifiutata rifiuta\nmaiSenzaPrima rifiuta Rifiutata").Select(r => r.Verdict).ToArray());
        }

        [TestMethod]
        public void Take_the_assumptions_into_account_only_when_written()
        {
            UiText.Use(new FixedUiLanguage("it"));
            Assert.AreEqual(RuleVerdict.Violated, Rules(Expenses, "maiStesso invia approva\nipotesi ruoliDistinti richiedente capo").Single().Verdict, "resta il direttore");
            Assert.AreEqual(RuleVerdict.True, Rules(Expenses, "maiStesso invia approva\nipotesi ruoliDistinti richiedente capo\nipotesi ruoliDistinti direttore richiedente").Single().Verdict);

            const string back = "[*] --> A\nA --> B : invia\nB --> A : rimanda\nB --> C : approva\nC --> [*]";
            var loop = Rules(back, "arrivaSempre C").Single();
            Assert.AreEqual(RuleVerdict.Violated, loop.Verdict);
            StringAssert.Contains(loop.Message, "giriFiniti");
            Assert.AreEqual(RuleVerdict.True, Rules(back, "arrivaSempre C\nipotesi giriFiniti").Single().Verdict);
        }

        [TestMethod]
        public void Refuse_a_rule_it_cannot_tie_to_the_diagram()
        {
            UiText.Use(new FixedUiLanguage("it"));
            foreach (var (rule, why) in new[]
            {
                ("arrivaSempre Sospesa", "Sospesa"), ("maiStesso invia firma", "firma"), ("soloSe approva [urgente]", "urgente"), ("puoArrivare Rifiutata quando [ore > 3]", "ore"),
                ("maiStesso invia", "non capita"), ("maiSenzaPrima invia Invia", "due volte"), ("ogni tanto invia", "non capita"), ("maiStesso invia approva [importo > 3]", "quando"), ("soloSe approva [altrimenti]", "altrimenti"),
                ("ipotesi ruoliDistinti capo cuoco", "cuoco"), ("ipotesi ruoliDistinti capo Capo", "stesso"), ("ipotesi giriFiniti capo", "non capita"), ("ipotesi tuttoBene", "non capita"),
            })
            {
                var errors = ProcessModelBuilder.Read(Expenses, "arrivaSempre Approvata Rifiutata\n" + rule).Errors;
                Assert.IsTrue(errors.Count > 0, rule);
                Assert.IsTrue(errors.All(e => e.InRules && e.Line == 2), rule);
                StringAssert.Contains(errors[0].Message, why);
            }
            StringAssert.Contains(ProcessModelBuilder.Read("[*] --> Chiusa\nChiusa --> [*] : chiusa", "maiSenzaPrima chiusa fine").Errors.Single().Message, "sia un evento sia uno stato");
        }

        [TestMethod]
        public void Say_in_plain_words_what_a_rule_means()
        {
            UiText.Use(new FixedUiLanguage("it"));
            var set = ProcessRuleParser.Parse("arrivaSempre A B C\nmaiStesso \"invia tutto\" approva quando [importo > 1000 e non urgente]\nsoloSe approva [tipo = viaggio o importo <= 0,5]").Rules;
            Assert.AreEqual("ogni pratica arriva a «A», «B» o «C»", ProcessRuleText.Of(set.Rules[0]));
            Assert.AreEqual("quando importo > 1000 e non urgente, chi fa «invia tutto» non può fare «approva» sulla stessa pratica", ProcessRuleText.Of(set.Rules[1]));
            StringAssert.StartsWith(ProcessRuleText.Of(set.Rules[2]), "«approva» succede solo se tipo = viaggio o importo ≤ 0");
        }

        /// <summary>Le regole contro un secondo calcolo, che segue la storia di ogni percorso; e ogni esempio deve essere un percorso vero.</summary>
        [TestMethod]
        public void Agree_with_a_second_calculation_on_random_rules()
        {
            var random = new Random(20261229);
            var all = Enumerable.Range(0, 250).Select(_ => RandomDiagram.Create(random)).Select(d => (Diagram: d, Rules: d.RandomRules(random))).ToList();
            var models = all.Select(d => Model(d.Diagram.Text, d.Rules.Text)).ToList();
            var program = new StringBuilder(ProcessToLean.Library()).Append("\nopen MdeProcess\n");
            for (var i = 0; i < models.Count; i++) program.Append(ProcessToLean.Definition(models[i], "p" + i)).Append($"#eval report p{i}\n");
            var results = Execute(program.ToString()).Split("end\n").SkipLast(1).ToList();
            Assert.AreEqual(models.Count, results.Count);

            var seen = new Dictionary<string, int>();
            for (var i = 0; i < models.Count; i++)
            {
                var lean = results[i].Split('\n').Select(l => l.Split('\t')).Where(p => p[0] == "rule").ToList();
                var here = all[i].Rules.Expected;
                var text = $"{all[i].Diagram.Text}\n\n{all[i].Rules.Text}\n\n{results[i]}";
                Assert.AreEqual(here.Count, lean.Count, text);
                for (var r = 0; r < here.Count; r++)
                {
                    Assert.AreEqual(here[r], lean[r][2], $"regola {r + 1}\n{text}");
                    var kind = models[i].Rules[r].Written.GetType().Name + " " + here[r];
                    seen[kind] = seen.GetValueOrDefault(kind) + 1;
                    var at = "/start";
                    foreach (var id in lean[r][5].Split(',', StringSplitOptions.RemoveEmptyEntries))
                    {
                        var arrow = models[i].Transitions[int.Parse(id, CultureInfo.InvariantCulture)];
                        Assert.AreEqual(at, arrow.From, $"il percorso della regola {r + 1} salta\n{text}");
                        at = arrow.To;
                    }
                }
            }
            Console.WriteLine(string.Join(", ", seen.OrderBy(k => k.Key).Select(k => $"{k.Key} {k.Value}")));
            foreach (var kind in new[] { "AlwaysReachesRule", "CanReachRule", "NeverWithoutRule", "NeverSameRule", "OnlyIfRule" })
            foreach (var verdict in new[] { "holds", "violated" })
                Assert.IsTrue(seen.GetValueOrDefault(kind + " " + verdict) >= 5, $"troppo pochi casi di {kind} {verdict}");
        }

        [TestMethod]
        public void Keep_what_another_person_can_do_from_outside()
        {
            const string text = "[*] --> Esame : invia / richiedente\nstate Esame {\n[*] --> Tecnico\nTecnico --> [*] : approva / capo\n}\nEsame --> Ok : approva / richiedente\nEsame --> Ok\nOk --> [*]";
            var rule = "maiStesso invia approva\nipotesi ruoliDistinti richiedente capo";
            Assert.AreEqual(RuleVerdict.Violated, Rules(text.Replace("[*] --> Esame : invia / richiedente", "[*] --> Bozza\nBozza --> Esame : invia / richiedente"), rule).Single().Verdict);
            // La stessa persona, dentro e fuori: vale la freccia più interna.
            Assert.AreEqual(RuleVerdict.True, Rules(text.Replace("[*] --> Esame : invia / richiedente", "[*] --> Bozza\nBozza --> Esame : invia / richiedente").Replace("approva / richiedente", "approva / capo"), rule).Single().Verdict);
        }

        private static IReadOnlyList<RuleOutcome> Rules(string text, string rules)
        {
            var model = Model(text, rules);
            var verdict = ProcessProblems.Read(model, Execute(ProcessToLean.Program(model)).Split('\n'));
            Assert.IsTrue(verdict.Checked, verdict.Reason);
            return verdict.Rules;
        }

        /// <summary>Un diagramma a caso, con più persone, «altrimenti», uno stato composto e nomi che sembrano parole di PlantUML.</summary>
        private sealed class RandomDiagram
        {
            private sealed record Arrow(string From, string To, string Event, string Actor, string Guard, Func<int, bool, bool> Holds);
            private readonly List<string> _states = new();   // tutti, nell'ordine in cui compaiono; «I…» stanno dentro «Box»
            private readonly List<Arrow> _arrows = new();
            private bool _box;
            public string Text { get; private set; }

            private static bool Inner(string s) => s is "Box/start" or "Box/end" || s[0] == 'I';

            public static RandomDiagram Create(Random r)
            {
                var d = new RandomDiagram { _box = r.Next(3) == 0 };
                var outer = new[] { "Note", "Title", "Header", "Bozza", "Legend", "Scale" }.OrderBy(_ => r.Next()).Take(r.Next(2, 6)).ToList();
                var inner = d._box ? new[] { "I1", "I2", "I3" }.Take(r.Next(1, 4)).ToList() : new List<string>();
                var from = d._box ? outer.Append("Box").ToList() : outer;
                string Pick(List<string> of) => of[r.Next(of.Count)];
                (string, Func<int, bool, bool>) Condition()
                {
                    var (n, m) = (r.Next(1, 4), r.Next(1, 4));
                    return r.Next(9) switch
                    {
                        0 => ($"x <= {n}", (x, _) => x <= 2 * n), 1 => ($"x > {n}", (x, _) => x > 2 * n), 2 => ($"x = {n}", (x, _) => x == 2 * n),
                        3 => ("f", (_, f) => f), 4 => ("non f", (_, f) => !f), 5 => ($"x >= {n} e x < {m}", (x, _) => x >= 2 * n && x < 2 * m),
                        6 => ($"non (x != {n} o f)", (x, f) => x == 2 * n && !f), _ => ("", (_, _) => true),
                    };
                }
                void Add(string a, string b, string e, string who, (string, Func<int, bool, bool>) g) => d._arrows.Add(new Arrow(a, b, e, who, g.Item1, g.Item2));
                (string, Func<int, bool, bool>) always = ("", (_, _) => true);

                if (d._box)
                {
                    Add("Box/start", inner[0], "", "", always);
                    for (var i = r.Next(1, 5); i > 0; i--) Add(Pick(inner), r.Next(3) == 0 ? "Box/end" : Pick(inner), Pick(new() { "a", "b" }), Pick(new() { "", "p", "q" }), Condition());
                    Add(Pick(inner), "Box/end", "k", "", always);
                }
                Add("/start", outer[0], "", "", always);
                for (var i = r.Next(2, 10); i > 0; i--)
                {
                    var e = Pick(new() { "a", "b", "" });
                    Add(Pick(from), r.Next(4) == 0 ? "/end" : Pick(from), e, e == "" ? "" : Pick(new() { "", "p", "q" }), Condition());
                }
                Add(Pick(outer), "/end", "z", "", always);

                // «altrimenti», dove le altre frecce della stessa persona hanno tutte una condizione.
                for (var i = 0; i < d._arrows.Count; i++)
                {
                    var a = d._arrows[i];
                    var others = d._arrows.Where((o, k) => k != i && o.From == a.From && o.Event == a.Event && (o.Actor == a.Actor || o.Actor == "" || a.Actor == "")).ToList();
                    if (a.Guard == "" && others.Count > 0 && others.All(o => o.Guard is not ("" or "altrimenti")))
                        d._arrows[i] = a with { Guard = "altrimenti", Holds = (x, f) => others.All(o => !o.Holds(x, f)) };
                }
                string Line(Arrow a)
                {
                    string Name(string s) => s.EndsWith("/start") || s.EndsWith("/end") ? "[*]" : s;
                    var label = $"{a.Event}{(a.Guard == "" ? "" : $" [{a.Guard}]")}{(a.Actor == "" ? "" : $" / {a.Actor}")}";
                    return $"{Name(a.From)} --> {Name(a.To)}{(label == "" ? "" : " : " + label)}";
                }
                var inside = d._arrows.Where(a => Inner(a.From)).Select(Line);
                d.Text = (d._box ? "state Box {\n" + string.Join("\n", inside) + "\n}\n" : "") + string.Join("\n", d._arrows.Where(a => !Inner(a.From)).Select(Line));
                foreach (var s in d._arrows.SelectMany(a => new[] { a.From, a.To }).Where(s => s != "Box" && !s.Contains('/')).Distinct()) d._states.Add(s);
                return d;
            }

            /// <summary>Che cosa può succedere a una pratica in uno stato: detto per esteso, non copiando la libreria.</summary>
            private IEnumerable<(string To, Arrow Arrow, int Index)> Moves(string s, int x, bool f)
            {
                var own = _arrows.Select((a, i) => (a, i)).Where(p => p.a.From == s && p.a.Holds(x, f)).ToList();
                foreach (var (a, i) in own) yield return (Enter(a.To), a, i);
                if (!Inner(s) || s == "Box/start") yield break;
                foreach (var (a, i) in _arrows.Select((a, i) => (a, i)).Where(p => p.a.From == "Box" && p.a.Holds(x, f)))
                    if (a.Event == "" ? s == "Box/end" : own.All(o => o.a.Event != a.Event || o.a.Actor != "" && o.a.Actor != a.Actor)) yield return (Enter(a.To), a, i);
            }

            /// <summary>Regole a caso sul diagramma, con il verdetto di un calcolo scritto in un altro modo.</summary>
            public (string Text, List<string> Expected) RandomRules(Random r)
            {
                string Pick(IReadOnlyList<string> of) => of[r.Next(of.Count)];
                var events = _arrows.Select(a => a.Event).Where(e => e != "").Distinct().ToList();
                var states = _states.Append("fine").Concat(_box ? new[] { "Box" } : Array.Empty<string>()).ToList();
                var steps = events.Concat(events).Concat(states).ToList();
                var actors = _arrows.Select(a => a.Actor).Where(a => a != "").Distinct().ToList();
                var finite = r.Next(2) == 0;
                var distinct = actors.Count == 2 && r.Next(2) == 0;
                var cases = Enumerable.Range(0, 9).SelectMany(x => new[] { (X: x, F: true), (X: x, F: false) }).ToList();
                (string, Func<int, bool, bool>) Guard()
                {
                    var n = r.Next(1, 4);
                    return r.Next(4) switch { 0 => ($"x > {n}", (x, _) => x > 2 * n), 1 => ($"x <= {n}", (x, _) => x <= 2 * n), 2 when _arrows.Any(a => a.Guard.Contains('f')) => ("non f", (_, f) => !f), _ => ($"x != {n}", (x, _) => x != 2 * n) };
                }
                bool In(string s, string name) => name == "Box" ? Inner(s) : name == "fine" ? s == "/end" : s == name;
                bool Does(string step, (string To, Arrow Arrow, int Index) m) => events.Contains(step) ? m.Arrow.Event == step : In(m.To, step);

                // Tutti gli stati raggiunti insieme a un ricordo del percorso; «next» dice come il ricordo cambia (null = non si prosegue).
                HashSet<(string At, string Memory)> Walk(int x, bool f, string memory, Func<string, (string To, Arrow Arrow, int Index), IEnumerable<string>> next)
                {
                    var seen = new HashSet<(string, string)> { ("/start", memory) };
                    var todo = new Stack<(string At, string Memory)>(seen.Select(s => (s.Item1, s.Item2)));
                    while (todo.Count > 0)
                    {
                        var c = todo.Pop();
                        foreach (var m in Moves(c.At, x, f)) foreach (var n in next(c.Memory, m)) if (seen.Add((m.To, n))) todo.Push((m.To, n));
                    }
                    return seen;
                }

                var hasX = _arrows.Any(a => a.Guard.Contains('x'));
                var (text, expected) = (new List<string>(), new List<string>());
                for (var i = 0; i < 6; i++)
                {
                    var when = hasX && r.Next(4) == 0 ? Guard() : ("", (_, _) => true);
                    Func<int, bool, string> judge;   // «good», «bad» o «idle» in un caso
                    string line;
                    var reach = i == 1;
                    switch (i)
                    {
                        case 0:
                            var goals = Enumerable.Range(0, r.Next(1, 4)).Select(_ => Pick(states)).Distinct().ToList();
                            line = "arrivaSempre " + string.Join(" ", goals);
                            judge = (x, f) =>
                            {
                                var here = Walk(x, f, "", (_, _) => new[] { "" }).Select(c => c.At).ToList();
                                bool Goal(string s) => goals.Any(g => In(s, g));
                                if (!finite)
                                {   // il più grande insieme di stati da cui si può evitare il traguardo per sempre
                                    var avoid = here.Where(s => !Goal(s)).ToHashSet();
                                    while (avoid.RemoveWhere(s => Moves(s, x, f).Any() && !Moves(s, x, f).Any(m => avoid.Contains(m.To))) > 0) { }
                                    return avoid.Contains("/start") ? "bad" : "good";
                                }
                                var can = here.Where(Goal).ToHashSet();
                                while (here.Where(s => !can.Contains(s) && Moves(s, x, f).Any(m => can.Contains(m.To))).ToList() is { Count: > 0 } more) can.UnionWith(more);
                                return Walk(x, f, "", (_, m) => Goal(m.To) ? Array.Empty<string>() : new[] { "" }).All(c => can.Contains(c.At)) ? "good" : "bad";
                            };
                            break;
                        case 1:
                            var goal = Pick(states);
                            line = "puoArrivare " + goal;
                            judge = (x, f) => Walk(x, f, "", (_, _) => new[] { "" }).Any(c => In(c.At, goal)) ? "good" : "idle";
                            break;
                        case 2:
                        case 3:
                            var (step, first) = (Pick(steps), Pick(steps));
                            while (first == step) first = Pick(steps);
                            var together = !events.Contains(step);   // l'evento viene prima dello stato in cui porta
                            line = $"maiSenzaPrima {step} {first}";
                            judge = (x, f) =>
                            {
                                var walk = Walk(x, f, "no", (done, m) => new[] { done == "sì" || Does(first, m) ? "sì" : "no" });
                                var times = walk.SelectMany(c => Moves(c.At, x, f).Where(m => Does(step, m)).Select(m => c.Memory == "sì" || (together && Does(first, m)))).ToList();
                                return times.Count == 0 ? "idle" : times.All(t => t) ? "good" : "bad";
                            };
                            break;
                        case 4:
                            var (one, two) = (Pick(events), Pick(events));
                            line = $"maiStesso {one} {two}";
                            judge = (x, f) =>
                            {
                                bool Together(string a, string b) => !(distinct && a != "" && b != "" && a != b);
                                bool Both(string a, string b) => Walk(x, f, "-", (who, m) => who == "-" && m.Arrow.Event == a ? new[] { who, m.Arrow.Actor } : new[] { who })
                                    .Where(c => c.Memory != "-").Any(c => Moves(c.At, x, f).Any(m => m.Arrow.Event == b && Together(c.Memory, m.Arrow.Actor)));
                                var events = Walk(x, f, "", (_, _) => new[] { "" }).SelectMany(c => Moves(c.At, x, f)).Select(m => m.Arrow.Event).ToHashSet();
                                return !events.Contains(one) || !events.Contains(two) ? "idle" : Both(one, two) || Both(two, one) ? "bad" : "good";
                            };
                            break;
                        default:
                            if (!hasX) continue;
                            var (what, guard) = (Pick(steps), Guard());
                            line = $"soloSe {what} [{guard.Item1}]";
                            judge = (x, f) => !Walk(x, f, "", (_, _) => new[] { "" }).SelectMany(c => Moves(c.At, x, f)).Any(m => Does(what, m)) ? "idle" : guard.Item2(x, f) ? "good" : "bad";
                            break;
                    }
                    text.Add(line + (when.Item1 == "" ? "" : $" quando [{when.Item1}]"));
                    var verdicts = cases.Where(c => when.Item2(c.X, c.F)).Select(c => judge(c.X, c.F)).ToList();
                    expected.Add(verdicts.Contains("bad") ? "violated" : verdicts.Contains("good") ? "holds" : reach && verdicts.Count > 0 ? "violated" : "empty");
                }
                if (finite) text.Add("ipotesi giriFiniti");
                if (distinct) text.Add($"ipotesi ruoliDistinti {actors[0]} {actors[1]}");
                return (string.Join("\n", text), expected);
            }

            private static string Enter(string to) => to == "Box" ? "Box/start" : to;

            public IEnumerable<string> Problems()
            {
                var all = _states.Append("/start").Append("/end").Concat(_box ? new[] { "Box/start", "Box/end" } : Array.Empty<string>()).ToList();
                var (found, reached, taken) = (new HashSet<string>(), new HashSet<string>(), new HashSet<int>());
                var n = all.Count;
                foreach (var x in Enumerable.Range(0, 9))
                foreach (var f in new[] { true, false })
                {
                    var moves = all.Select(s => Moves(s, x, f).ToList()).ToList();
                    var w = new bool[n, n];                                       // almeno un passo
                    for (var s = 0; s < n; s++) foreach (var m in moves[s]) w[s, all.IndexOf(m.To)] = true;
                    for (var k = 0; k < n; k++) for (var i = 0; i < n; i++) for (var j = 0; j < n; j++) w[i, j] |= w[i, k] && w[k, j];
                    var (start, end) = (all.IndexOf("/start"), all.IndexOf("/end"));
                    for (var s = 0; s < n; s++)
                    {
                        if (s != start && !w[start, s]) continue;
                        reached.Add(all[s]);
                        foreach (var m in moves[s]) taken.Add(m.Index);
                        if (s == end) continue;
                        if (moves[s].Count == 0) { found.Add("deadEnd " + all[s]); continue; }
                        if (w[s, s])
                        {
                            var ring = Enumerable.Range(0, n).Where(o => w[s, o] && w[o, s]).ToList();
                            var name = string.Join(",", ring.Select(o => all[o]).OrderBy(o => o, StringComparer.Ordinal));
                            if (w[s, end]) found.Add("again " + name);
                            else if (Enumerable.Range(0, n).Where(o => w[s, o]).All(ring.Contains)) found.Add("loop " + name);
                        }
                        var events = _arrows.Where(a => a.From == all[s] || (a.From == "Box" && Inner(all[s]) && all[s] != "Box/start")).Select(a => a.Event).Where(e => e != "").Distinct();
                        foreach (var e in events.Where(e => moves[s].All(m => m.Arrow.Event != e))) found.Add($"gap {all[s]} {e}");
                        foreach (var p in moves[s])
                        foreach (var q in moves[s].Where(q => q.Index > p.Index && q.Arrow.Event == p.Arrow.Event && q.To != p.To && q.Arrow.From == p.Arrow.From && (q.Arrow.Actor == p.Arrow.Actor || q.Arrow.Actor == "" || p.Arrow.Actor == "")))
                            found.Add($"overlap {all[s]} {p.Index}+{q.Index}");
                    }
                }
                foreach (var s in all.Where(s => !reached.Contains(s))) found.Add("unreached " + s);
                for (var i = 0; i < _arrows.Count; i++)
                {
                    var a = _arrows[i];
                    var from = a.From != "Box" ? new[] { a.From } : a.Event == "" ? new[] { "Box/end" } : all.Where(s => Inner(s) && s != "Box/start");
                    if (from.Any(reached.Contains) && !taken.Contains(i)) found.Add("neverTaken " + i);
                }
                return found;
            }
        }

        private static ProcessModel Model(string text, string rules = null)
        {
            var build = ProcessModelBuilder.Read(text, rules);
            Assert.IsTrue(build.IsValid, text + "\n" + rules + "\n" + string.Join("\n", build.Errors));
            return build.Model;
        }

        private static IReadOnlyList<ProcessProblem> Run(string text)
        {
            var model = Model(text);
            var verdict = ProcessProblems.Read(model, Execute(ProcessToLean.Program(model)).Split('\n'));
            Assert.IsTrue(verdict.Checked, verdict.Reason);
            return verdict.Problems;
        }

        private static string Execute(string text)
        {
            var lean = Environment.GetEnvironmentVariable("MDE_TEST_LEAN");
            if (string.IsNullOrWhiteSpace(lean)) Assert.Inconclusive("MDE_TEST_LEAN non indica dove sta lean: test non eseguito.");
            var file = Path.Combine(Path.GetTempPath(), "mde-lean-" + Guid.NewGuid().ToString("N") + ".lean");
            File.WriteAllText(file, text, new UTF8Encoding(false));
            try
            {
                using var p = Process.Start(new ProcessStartInfo(lean, new[] { file }) { RedirectStandardOutput = true, StandardOutputEncoding = Encoding.UTF8, UseShellExecute = false });
                var output = p.StandardOutput.ReadToEnd();
                p.WaitForExit();
                Assert.AreEqual(0, p.ExitCode, output.Length > 3000 ? output.Substring(0, 3000) : output);
                return output;
            }
            finally { File.Delete(file); }
        }
    }
}
