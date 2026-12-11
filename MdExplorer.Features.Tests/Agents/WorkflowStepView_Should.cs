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

        private static string View(string step)
        {
            var wf = GaraDiProva.Bound();
            var sheet = StepSheets.Of(wf, WorkflowScheduler.Outline(wf, wf.Step(step)), Ownership);
            var view = WorkflowPlantuml.RenderStep(sheet);
            if (Environment.GetEnvironmentVariable("MDE_DUMP_VIEWS") is { Length: > 0 } folder)
                File.WriteAllText(Path.Combine(folder, "passo-" + step + ".puml"), view);
            return view;
        }

        [TestMethod]
        public void Put_origins_above_with_the_parameter_and_deliveries_below_with_who_uses_them()
        {
            var view = View("tecnica");
            var lines = view.Split('\n');
            StringAssert.Contains(view, "top to bottom direction");

            var fromRicerca = lines.Single(l => l.StartsWith("o_ricerca ") && l.Contains(" step"));
            StringAssert.Contains(fromRicerca, "-->", "«Cerca i bandi» fa partire il passo");
            StringAssert.Contains(fromRicerca, "<b>codice</b>", "il parametro in cui entra");
            StringAssert.Contains(fromRicerca, "<b>capitolato</b>");
            StringAssert.Contains(fromRicerca, "«Avvia il giro", "con il pulsante che lo fa partire");

            Assert.IsTrue(lines.Any(l => l.StartsWith("o_fixed ..> step") && l.Contains("<b>criterio</b>")), "un valore scritto nel workflow non fa partire il passo");
            StringAssert.Contains(lines.Single(l => l.StartsWith("rectangle") && l.Contains(" as o_ricerca")), "account-manager", "chi fa partire il passo si vede con il suo agente");

            var delivery = lines.Single(l => l.StartsWith("file ") && l.Contains("tecnica.md"));
            StringAssert.Contains(delivery, "Responsabile tecnico", "chi approva");
            Assert.IsTrue(lines.Any(l => l.StartsWith("d_0 --> u_sintesi") && l.Contains("<b>schede</b>")), "chi la usa, e in quale parametro");
            StringAssert.Contains(view, WorkflowPlantuml.MapLink + "tecnica", "si torna alla mappa");
            StringAssert.Contains(lines.Single(l => l.StartsWith("rectangle") && l.Contains(" as u_sintesi")), WorkflowPlantuml.StepLink + "sintesi", "e si passa al passo vicino");
        }

        [TestMethod]
        public void Show_where_the_files_of_an_input_come_from()
        {
            var view = View("sintesi");
            var lines = view.Split('\n');
            var fromTecnica = lines.Single(l => l.StartsWith("o_tecnica ") && l.Contains(" step"));
            StringAssert.Contains(fromTecnica, "<b>schede</b>");
            Assert.AreEqual(3, lines.Count(l => l.Contains(" step") && l.Contains("<b>schede</b>")), "le tre schede, ognuna dal suo passo");
        }

        [TestMethod]
        public void Link_each_step_of_the_map_to_its_close_view()
        {
            var map = WorkflowPlantuml.RenderMap(GaraDiProva.Bound(), "tecnica");
            StringAssert.Contains(map, WorkflowPlantuml.StepLink + "sintesi ");
            Assert.IsFalse(map.Contains(WorkflowPlantuml.StepLink + "decisione"), "il passo di una persona non ha una scheda da aprire");
        }
    }
}
