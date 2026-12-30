using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using MdExplorer.Features.Diagrams.States;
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

        private sealed class RandomDiagram
        {
            private int _states;
            private readonly List<(int From, int To, string Event, string Guard, Func<int, bool, bool> Holds)> _arrows = new();
            public string Text { get; private set; }

            public static RandomDiagram Create(Random r)
            {
                var d = new RandomDiagram { _states = r.Next(2, 6) };
                string Name(int s) => s < 0 ? "[*]" : s == d._states ? "[*]" : "S" + s;
                d._arrows.Add((-1, 0, "", "", (_, _) => true));
                for (var i = r.Next(2, 10); i > 0; i--)
                {
                    var (n, m) = (r.Next(1, 4), r.Next(1, 4));
                    (string, Func<int, bool, bool>) guard = r.Next(9) switch
                    {
                        0 => ($"x <= {n}", (x, _) => x <= 2 * n), 1 => ($"x > {n}", (x, _) => x > 2 * n), 2 => ($"x = {n}", (x, _) => x == 2 * n),
                        3 => ("f", (_, f) => f), 4 => ("non f", (_, f) => !f), 5 => ($"x >= {n} e x < {m}", (x, _) => x >= 2 * n && x < 2 * m),
                        6 => ($"non (x != {n} o f)", (x, f) => x == 2 * n && !f), _ => ("", (_, _) => true),
                    };
                    d._arrows.Add((r.Next(d._states), r.Next(4) == 0 ? d._states : r.Next(d._states), new[] { "a", "b", "" }[r.Next(3)], guard.Item1, guard.Item2));
                }
                d._arrows.Add((r.Next(d._states), d._states, "z", "", (_, _) => true));
                d.Text = string.Join("\n", d._arrows.Select(a => $"{Name(a.From)} --> {Name(a.To)} : {a.Event}{(a.Guard == "" ? "" : $" [{a.Guard}]")}"));
                return d;
            }

            public IEnumerable<string> Problems()
            {
                string Id(int s) => s < 0 ? "/start" : s == _states ? "/end" : "S" + s;
                var (found, reached, taken) = (new HashSet<string>(), new HashSet<int>(), new HashSet<int>());
                var size = _states + 2;   // -1 sta in fondo
                int At(int s) => s < 0 ? size - 1 : s;
                foreach (var x in Enumerable.Range(0, 9))
                foreach (var f in new[] { true, false })
                {
                    var on = _arrows.Select((a, i) => (a, i)).Where(p => p.a.Holds(x, f)).ToList();
                    var w = new bool[size, size];                                 // almeno un passo
                    foreach (var (a, _) in on) w[At(a.From), At(a.To)] = true;
                    for (var k = 0; k < size; k++) for (var i = 0; i < size; i++) for (var j = 0; j < size; j++) w[i, j] |= w[i, k] && w[k, j];
                    bool Go(int i, int j) => i == j || w[i, j];
                    for (var s = -1; s < _states + 1; s++)
                    {
                        if (!Go(size - 1, At(s))) continue;
                        reached.Add(s);
                        var mine = on.Where(p => p.a.From == s).ToList();
                        foreach (var p in mine) taken.Add(p.i);
                        if (s == _states) continue;
                        if (mine.Count == 0) { found.Add("deadEnd " + Id(s)); continue; }
                        if (w[At(s), At(s)])
                        {
                            var ring = Enumerable.Range(0, _states).Where(o => w[At(s), o] && w[o, At(s)]).ToList();
                            var name = string.Join(",", ring.Select(Id));
                            if (Go(At(s), _states)) found.Add("again " + name);
                            else if (Enumerable.Range(0, size).Where(o => w[At(s), o]).All(ring.Contains)) found.Add("loop " + name);
                        }
                        foreach (var e in _arrows.Where(a => a.From == s).Select(a => a.Event).Distinct().Where(e => mine.All(p => p.a.Event != e))) found.Add($"gap {Id(s)} {e}");
                        foreach (var p in mine) foreach (var q in mine.Where(q => q.i > p.i && q.a.Event == p.a.Event && q.a.To != p.a.To)) found.Add($"overlap {Id(s)} {p.i}+{q.i}");
                    }
                }
                foreach (var s in Enumerable.Range(0, _states + 1).Where(s => !reached.Contains(s) && _arrows.Any(a => a.From == s || a.To == s))) found.Add("unreached " + Id(s));
                for (var i = 0; i < _arrows.Count; i++) if (reached.Contains(_arrows[i].From) && !taken.Contains(i)) found.Add("neverTaken " + i);
                return found;
            }
        }

        private static ProcessModel Model(string text)
        {
            var build = ProcessModelBuilder.Read(text);
            Assert.IsTrue(build.IsValid, text + "\n" + string.Join("\n", build.Errors));
            return build.Model;
        }

        private static IReadOnlyList<ProcessProblem> Run(string text)
        {
            var model = Model(text);
            return ProcessProblems.Read(model, Execute(ProcessToLean.Program(model)).Split('\n'));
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
