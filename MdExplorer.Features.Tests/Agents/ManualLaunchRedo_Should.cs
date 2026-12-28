using System.Collections.Generic;
using System.Linq;
using MdExplorer.Features.Execution;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MdExplorer.Features.Tests.Agents
{
    /// <summary>Un lancio a mano rieseguito nella copia: quale prompt vale, e quali valori mancano (28/12/2026).</summary>
    [TestClass]
    public class ManualLaunchRedo_Should
    {
        private const string Launched = "Leggi <documento> e scrivi la sintesi.";
        private static readonly Dictionary<string, string> Values = new() { ["DOCUMENTO"] = "docs/a.md" };
        private static string Card(string prompt) => AgentPromptComposer.UpsertPromptTemplate("# scheda", prompt);

        [TestMethod]
        public void Keep_the_launched_prompt_when_the_older_one_of_the_copy_was_not_touched()
        {
            var redo = ManualLaunchRedo.Compose(Launched, "Prompt vecchio su <documento>.", Values, Card("Prompt vecchio su <documento>.\r\n"));
            Assert.IsFalse(redo.FromCard);
            Assert.AreEqual("Leggi docs/a.md e scrivi la sintesi.", redo.Body);
            Assert.AreEqual("DOCUMENTO=docs/a.md", string.Join(";", redo.Values.Select(v => v.Key + "=" + v.Value)));
        }

        [TestMethod]
        public void Use_the_prompt_adjusted_in_the_copy_with_the_values_of_the_launch()
        {
            var redo = ManualLaunchRedo.Compose(Launched, Launched, Values, Card("Leggi <documento> e fai una tabella."));
            Assert.IsTrue(redo.FromCard);
            Assert.AreEqual("Leggi docs/a.md e fai una tabella.", redo.Body);
            Assert.AreEqual(0, redo.NewValues.Count);
        }

        [TestMethod]
        public void Ask_only_for_the_parameters_the_launch_did_not_have()
        {
            var card = Card("```params\n# @param DOCUMENTO — il documento\n# @param TAGLIO — per chi si scrive\n```\n\nLeggi <documento> per <taglio>.");
            var redo = ManualLaunchRedo.Compose(Launched, Launched, Values, card);
            Assert.AreEqual("taglio", redo.NewValues.Single().Id.ToLowerInvariant());
            Assert.IsNull(redo.NewValues.Single().Value);

            redo = ManualLaunchRedo.Compose(Launched, Launched, Values, card, new Dictionary<string, string> { [redo.NewValues.Single().Id] = " tecnici " });
            Assert.AreEqual("tecnici", redo.NewValues.Single().Value);
            Assert.AreEqual("Leggi docs/a.md per tecnici.", redo.Body);
        }

        [TestMethod]
        public void Work_without_a_prompt_in_the_card()
        {
            var redo = ManualLaunchRedo.Compose(Launched, null, Values, "# scheda senza prompt");
            Assert.IsFalse(redo.FromCard);
            StringAssert.StartsWith(redo.Body, "Leggi docs/a.md");
        }
    }
}
