using System.Linq;
using MdExplorer.Features.Agents.Workflow;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MdExplorer.Features.Tests.Agents
{
    /// <summary>La mappa del workflow con «sei qui» («Il passo in vista», F2), sul workflow della gara.</summary>
    [TestClass]
    public class WorkflowMap_Should
    {
        private static string[] Lines(string diagram) => diagram.Split('\n');

        [TestMethod]
        public void Put_on_each_arrow_what_passes_and_mark_the_step_you_are_on()
        {
            var map = WorkflowPlantuml.RenderMap(GaraDiProva.Bound(), "tecnica");
            var lines = Lines(map);

            StringAssert.Contains(map, "top to bottom direction", "verticale, come il diagramma del workflow");
            Assert.AreEqual(1, lines.Count(l => l.StartsWith("rectangle") && l.Contains("<<here>>")), "un solo step in evidenza");
            StringAssert.Contains(lines.Single(l => l.StartsWith("rectangle") && l.Contains("<<here>>")), "Scheda tecnica");

            var toTecnica = lines.Single(l => l.StartsWith("s_ricerca ") && l.Contains(" s_tecnica"));
            StringAssert.Contains(toTecnica, "codice", "i valori che il pulsante porta, per nome");
            StringAssert.Contains(toTecnica, "capitolato");
            StringAssert.Contains(toTecnica, "«Avvia il giro", "e il pulsante che fa partire lo step");
            StringAssert.Contains(toTecnica, "bold", "le frecce dello step in evidenza si distinguono");

            var toSintesi = lines.Single(l => l.StartsWith("s_tecnica ") && l.Contains(" s_sintesi"));
            StringAssert.Contains(toSintesi, "tecnica", "il documento consegnato, per nome breve");
            Assert.IsFalse(toSintesi.Contains("docs/"), "il percorso non si scrive sulla freccia");
            StringAssert.Contains(toSintesi, "bold");

            var other = lines.Single(l => l.StartsWith("s_contratto ") && l.Contains(" s_sintesi"));
            Assert.IsFalse(other.Contains("bold"), "le altre frecce restano neutre");
            Assert.IsTrue(lines.Any(l => l.StartsWith("start ") && l.Contains(" s_ricerca")), "il primo step parte dall'avvio del workflow");
        }

        [TestMethod]
        public void Draw_the_map_without_a_marked_step()
        {
            var map = WorkflowPlantuml.RenderMap(GaraDiProva.Bound());
            Assert.IsFalse(Lines(map).Any(l => l.StartsWith("rectangle") && l.Contains("<<here>>")));
            Assert.IsFalse(map.Contains("bold"));
            StringAssert.Contains(map, "Decidi se partecipare");
        }
    }
}
