using System;
using System.IO;
using System.Linq;
using MdExplorer.Features.Agents;
using MdExplorer.Features.Agents.Workflow;
using MdExplorer.Features.Agents.Workflow.Scheduler;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MdExplorer.Features.Tests.Agents
{
    /// <summary>Il passo da vicino («Il passo in vista», F3), sul workflow della gara, fuori da un giro.</summary>
    [TestClass]
    public class WorkflowStepView_Should
    {
        private static readonly OwnershipEntry[] Ownership =
        {
            new() { Role = "Responsabile tecnico", Responsible = "Mario Rossi", GitEmail = "mario.rossi@example.com", Agents = new[] { "responsabile-tecnico" } },
        };

        private static string View(string step, string here = null)
        {
            var wf = GaraDiProva.Bound();
            var sheet = StepSheets.Of(wf, WorkflowScheduler.Outline(wf, wf.Step(step)), Ownership);
            var view = WorkflowPlantuml.RenderStep(wf, sheet, here: here);
            if (Environment.GetEnvironmentVariable("MDE_DUMP_VIEWS") is { Length: > 0 } folder)
                File.WriteAllText(Path.Combine(folder, "step-" + step + ".puml"), view);
            return view;
        }

        [TestMethod]
        public void Put_origins_above_with_the_parameter_and_deliveries_below_with_who_uses_them()
        {
            var view = View("tecnica");
            var lines = view.Split('\n');
            StringAssert.Contains(view, "top to bottom direction");

            var fromRicerca = lines.Single(l => l.StartsWith("o_ricerca ") && l.Contains(" step"));
            StringAssert.Contains(fromRicerca, ",bold]->", "«Cerca i bandi» fa partire lo step");
            StringAssert.Contains(fromRicerca, "codice", "ciò che passa");
            StringAssert.Contains(fromRicerca, "capitolato");
            StringAssert.Contains(fromRicerca, "«Avvia il giro", "con il pulsante che lo fa partire");

            Assert.IsTrue(lines.Any(l => l.StartsWith("o_fixed -[") && l.Contains(",dashed]-> step") && l.Contains("criterio")), "un valore scritto nel workflow non fa partire lo step");
            StringAssert.Contains(lines.Single(l => l.StartsWith("rectangle") && l.Contains(" as o_ricerca")), "account-manager", "chi fa partire lo step si vede con il suo agente");

            var delivery = lines.Single(l => l.StartsWith("file ") && l.Contains("tecnica.md"));
            StringAssert.Contains(delivery, "Responsabile tecnico", "chi approva");
            Assert.IsTrue(lines.Any(l => l.StartsWith("d_0 ") && l.Contains("> u_sintesi") && l.Contains("<b>schede</b>")), "chi la usa, e in quale parametro");
            StringAssert.Contains(lines.Single(l => l.StartsWith("rectangle") && l.Contains(" as u_sintesi")), WorkflowPlantuml.StepLink + "sintesi", "e si passa allo step vicino");
        }

        [TestMethod]
        public void Show_where_the_files_of_an_input_come_from()
        {
            var view = View("sintesi");
            var lines = view.Split('\n');
            var fromTecnica = lines.Single(l => l.StartsWith("o_tecnica ") && l.Contains(" step"));
            StringAssert.Contains(fromTecnica, "<b>schede</b>");
            Assert.AreEqual(3, lines.Count(l => l.Contains(" step") && l.Contains("<b>schede</b>")), "le tre schede, ognuna dal suo step");
        }

        /// <summary>22/12/2026: i due disegni parlano la stessa lingua, il dettaglio è la mappa vista da vicino.</summary>
        [TestMethod]
        public void Draw_the_neighbours_exactly_as_the_map_does()
        {
            var wf = GaraDiProva.Bound();
            string Box(string line) => line.Substring(0, line.LastIndexOf(" as ", StringComparison.Ordinal));
            var map = WorkflowPlantuml.RenderMap(wf, "sintesi").Split('\n').Where(l => l.StartsWith("rectangle ")).Select(Box).ToHashSet();
            foreach (var s in wf.Steps.Where(s => s.IsAgent))
            {
                var lines = View(s.Id, here: "sintesi").Split('\n');
                foreach (var l in lines.Where(l => l.StartsWith("rectangle ") && (l.Contains(" as o_") || l.Contains(" as u_")) && !l.EndsWith(" as o_fixed") && !l.EndsWith(" as o_you")))
                {
                    // «SEI QUI» c'è in tutti e due; il blu nel dettaglio è dello step che si guarda.
                    Assert.IsTrue(map.Contains(Box(l)) || map.Contains(Box(l) + " <<here>>"), s.Id + ": " + l);
                }
                foreach (var next in wf.Steps.Where(n => n.Trigger?.Kind == WorkflowTriggerKind.After && n.Trigger.After.Contains(s.Id)))
                    Assert.IsTrue(lines.Any(l => l.Contains(" as u_" + next.Id.Replace('-', '_'))), $"{next.Id} parte da {s.Id}: nel dettaglio c'è, come nella mappa");
            }
        }

        /// <summary>22/12/2026: la descrizione di un valore calcolato, su una riga sola, allargava tutto il disegno.</summary>
        [TestMethod]
        public void Break_long_texts_into_lines_without_losing_a_word()
        {
            var wf = GaraDiProva.Bound();
            var sheet = StepSheets.Of(wf, WorkflowScheduler.Outline(wf, wf.Step("tecnica")), Ownership);
            var text = string.Join(" ", Enumerable.Range(1, 60).Select(i => "parola" + i));
            sheet.Values.Add(new StepSheetValue { Id = "esito", Description = text });
            sheet.Deliveries[0].Note = text;

            var view = WorkflowPlantuml.RenderStep(wf, sheet).Split('\n');
            foreach (var box in new[] { view.Single(l => l.Contains(" <<value>> as v_0")), view.Single(l => l.StartsWith("file ")) })
            {
                var rows = box.Split("\\n").Select(r => System.Text.RegularExpressions.Regex.Match(r, "<size:10><i>(parola.*?)</i></size>")).Where(m => m.Success).Select(m => m.Groups[1].Value).ToList();
                Assert.IsTrue(rows.Count > 1 && rows.All(r => r.Length <= WorkflowPlantuml.TextWidth), box);
                Assert.AreEqual(text, string.Join(" ", rows), "a capo, mai tagliato");
            }
        }

        /// <summary>22/12/2026: sulla freccia si distingue un documento del repository da una variabile del workflow.</summary>
        [TestMethod]
        public void Mark_documents_and_variables_with_their_own_symbol()
        {
            var map = WorkflowPlantuml.RenderMap(GaraDiProva.Bound(), "tecnica").Split('\n');
            var arrow = map.Single(l => l.StartsWith("s_ricerca ") && l.Contains("> s_tecnica"));
            StringAssert.Contains(arrow, "<&tag> codice", "una variabile");
            var fromTecnica = map.Single(l => l.StartsWith("s_tecnica ") && l.Contains("> s_sintesi"));
            StringAssert.Contains(fromTecnica, "<&document> ", "la scheda è un documento");
            Assert.IsFalse(fromTecnica.Contains("<&tag>"), fromTecnica);
            Assert.AreEqual(2, map.SkipWhile(l => !l.StartsWith("legend")).Count(l => l.Contains("<&document>") || l.Contains("<&tag>")), "la legenda li spiega");

            var detail = View("sintesi").Split('\n');
            Assert.AreEqual(3, detail.Count(l => l.Contains("> step") && l.Contains("<b>schede</b>") && l.Contains("<&document> ")), "gli stessi simboli nel dettaglio");
        }

        /// <summary>22/12/2026: nel disegno il nome, nella legenda il valore del giro, qualunque sia lo stato dello step.</summary>
        [TestMethod]
        public void Tell_the_values_of_the_round_in_the_legend()
        {
            var wf = GaraDiProva.Bound();
            var text = string.Join(" ", Enumerable.Range(1, 40).Select(i => "parola" + i));
            var round = new RoundState { Header = new RoundHeader { Id = "g", Values = new() { ["codice"] = text } } };
            var sheet = StepSheets.Of(wf, WorkflowScheduler.Outline(wf, wf.Step("tecnica")), Ownership);
            foreach (var view in new[] { WorkflowPlantuml.RenderMap(wf, "tecnica", round), WorkflowPlantuml.RenderStep(wf, sheet, round: round) })
            {
                var parts = view.Split("legend right");
                Assert.IsFalse(parts[0].Contains("parola1"), "nel disegno solo il nome");
                StringAssert.Contains(parts[1], "<b>codice</b> = parola1");
                StringAssert.Contains(parts[1], "parola40", "intero");
                Assert.IsTrue(parts[1].Split('\n').All(l => l.Length < 140), "a capo");
                StringAssert.Contains(parts[1], "<b>capitolato</b> = <i>", "non ancora scritta: lo dice");
            }
            Assert.IsFalse(WorkflowPlantuml.RenderMap(wf, "tecnica").Contains("<b>codice</b> ="), "fuori da un giro non ci sono valori");
        }

        [TestMethod]
        public void Break_a_value_without_spaces_too()
        {
            var path = "docs/" + string.Join("/", Enumerable.Range(1, 20).Select(i => "cartella" + i)) + "/" + new string('x', 130) + ".md";
            var round = new RoundState { Header = new RoundHeader { Id = "g", Values = new() { ["codice"] = path } } };
            var rows = WorkflowPlantuml.RenderMap(GaraDiProva.Bound(), "tecnica", round).Split('\n')
                .SkipWhile(l => !l.Contains("<b>codice</b> = ")).TakeWhile((l, i) => i == 0 || l.StartsWith("          "))
                .Select(l => System.Text.RegularExpressions.Regex.Replace(l.Replace("<b>codice</b> = ", ""), "<U\\+([0-9A-F]{4})>", m => ((char)Convert.ToInt32(m.Groups[1].Value, 16)).ToString()).Trim()).ToList();
            Assert.IsTrue(rows.Count > 4 && rows.All(r => r.Length <= WorkflowPlantuml.TextWidth), string.Join("\n", rows));
            Assert.AreEqual(path, string.Concat(rows), "a capo, mai tagliato");
        }

        [TestMethod]
        public void Link_each_step_of_the_map_to_its_close_view()
        {
            var map = WorkflowPlantuml.RenderMap(GaraDiProva.Bound(), "tecnica");
            StringAssert.Contains(map, WorkflowPlantuml.StepLink + "sintesi ");
            Assert.IsFalse(map.Contains(WorkflowPlantuml.StepLink + "decisione"), "lo step di una persona non ha una scheda da aprire");
        }
    }
}
