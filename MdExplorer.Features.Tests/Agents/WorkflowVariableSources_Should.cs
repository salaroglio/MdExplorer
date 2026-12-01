using System;
using System.Collections.Generic;
using System.Linq;
using MdExplorer.Features.Agents.Workflow;
using MdExplorer.Features.Agents.Workflow.Scheduler;
using MdExplorer.Features.Services;
using MdExplorer.Features.Yaml.Models;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MdExplorer.Features.Tests.Agents
{
    /// <summary>
    /// Da dove arriva il valore di ogni variabile di un workflow (30/11/2026). Un workflow con variabili date al lancio e
    /// senza pulsanti restava fermo dopo il primo passo, perché il giro non aveva variabili: ora si chiedono al lancio quelle
    /// che nessun pulsante porta, e un passo che ne userebbe una che non può arrivargli è segnalato.
    /// </summary>
    [TestClass]
    public class WorkflowVariableSources_Should
    {
        [TestInitialize]
        public void Italian() => UiText.Use(new FixedUiLanguage("it"));

        [TestCleanup]
        public void Reset() => UiText.Use(null);

        /// <summary>Come il collaudo che si è fermato: le variabili date al lancio, nessun pulsante.</summary>
        private const string LaunchOnly = @"{
  ""mde_workflow"": 3, ""title"": ""Collaudo di prova"",
  ""variables"": { ""iniziativa"": ""L'iniziativa."", ""documenti"": ""I requisiti."", ""metodo"": ""Il metodo dei rischi."" },
  ""steps"": [
    { ""id"": ""perimetro"", ""agent"": ""capo"", ""skill"": ""delimita"", ""title"": ""Delimitare"", ""trigger"": { ""launch"": true }, ""start"": ""manual"",
      ""brief"": ""Delimita {iniziativa} da {documenti}."" },
    { ""id"": ""rischi"", ""agent"": ""analista"", ""skill"": ""rischi"", ""trigger"": { ""after"": [""perimetro""] }, ""start"": ""auto"",
      ""brief"": ""Rischi di {iniziativa} con {metodo}."" }
  ]
}";

        private static WorkflowCardSet Cards(AgentCardReply reply = null)
        {
            var cards = new WorkflowCardSet().Job("capo", "delimita").Job("analista", "rischi").Job("analista", "dopo");
            if (reply != null)
            {
                cards.Agents["capo"].Replies.Add(reply);
                cards.Agents["capo"].Skill("delimita").Replies = new List<string> { reply.Id };
            }
            return cards;
        }

        [TestMethod]
        public void Ask_at_launch_every_variable_no_button_carries_in_the_order_declared()
        {
            var wf = GaraV3.Bound(LaunchOnly, Cards());

            CollectionAssert.AreEqual(new[] { "iniziativa", "documenti", "metodo" }, WorkflowVariableSources.AskedAtLaunch(wf).Select(v => v.Name).ToArray());
            Assert.AreEqual("I requisiti.", WorkflowVariableSources.AskedAtLaunch(wf)[1].Description);
            Assert.AreEqual(0, WorkflowVariableSources.Unreachable(wf).Count, "dato al lancio, arriva a tutti");
        }

        [TestMethod]
        public void Leave_to_the_button_the_value_it_carries_and_flag_a_step_it_cannot_reach()
        {
            var json = LaunchOnly.Replace(@"""variables"": {", @"""variables"": { ""codice"": ""Il codice scelto."",")
                .Replace(@"    { ""id"": ""rischi""", @"    { ""id"": ""dopo"", ""agent"": ""analista"", ""skill"": ""dopo"", ""trigger"": { ""reply"": ""scegli"", ""to"": ""perimetro"" }, ""start"": ""auto"", ""brief"": ""Con {codice}."" },
    { ""id"": ""rischi""")
                .Replace("Rischi di {iniziativa} con {metodo}.", "Rischi di {iniziativa} con {metodo} e {codice}.");
            var r = WorkflowParser.Parse(json);
            Assert.IsTrue(r.IsValid, string.Join("\n", r.Issues));
            var wf = r.Descriptor;
            var issues = WorkflowBinder.Bind(wf, Cards(new AgentCardReply { Id = "scegli", Label = "Scegli", Message = "Scelgo {codice}" }));

            // Il controllo del workflow lo dice, come avviso: il workflow si legge, ma il giro si fermerebbe lì.
            var warning = issues.Single();
            Assert.AreEqual(WorkflowSeverity.Warning, warning.Severity);
            StringAssert.Contains(warning.Message, "il passo 'rischi' usa {codice}");

            Assert.IsFalse(WorkflowVariableSources.AskedAtLaunch(wf).Any(v => v.Name == "codice"), "lo porta il pulsante: al lancio non si chiede");
            var gap = WorkflowVariableSources.Unreachable(wf).Single();
            Assert.AreEqual(("rischi", "codice"), (gap.StepId, gap.Variable), "«rischi» parte dopo il perimetro, non dal pulsante: {codice} non gli arriva");
            CollectionAssert.AreEqual(new[] { "perimetro" }, gap.CarriedAfter.ToArray());
        }

        [TestMethod]
        public void Read_the_values_given_at_launch_as_variables_of_the_round_before_the_buttons()
        {
            var round = new RoundState { Header = new RoundHeader { Id = "g" } };
            round.Steps["perimetro"] = new StepRecord { Step = "perimetro", Events = { new RoundEvent { Type = RoundEventType.Started, At = new DateTime(2026, 11, 30, 10, 0, 0), Values = new() { ["iniziativa"] = "Acme" } } } };
            round.Steps["scelta"] = new StepRecord { Step = "scelta", Events = { new RoundEvent { Type = RoundEventType.Replied, At = new DateTime(2026, 11, 30, 9, 0, 0), Values = new() { ["iniziativa"] = "altro", ["codice"] = "C-1" } } } };

            Assert.AreEqual("Acme", round.Variables["iniziativa"], "il lancio viene prima");
            Assert.AreEqual("C-1", round.Variables["codice"]);
        }

        [TestMethod]
        public void Call_stopped_a_round_opened_without_the_launch_values_so_it_can_be_archived()
        {
            var wf = GaraV3.Bound(LaunchOnly, Cards());
            RoundState Round(Dictionary<string, string> values)
            {
                var round = new RoundState { Header = new RoundHeader { Id = "g" } };
                round.Steps["perimetro"] = new StepRecord { Step = "perimetro", Events =
                {
                    new RoundEvent { Type = RoundEventType.Started, At = new DateTime(2026, 11, 30, 9, 0, 0), Values = values },
                    new RoundEvent { Type = RoundEventType.Done, At = new DateTime(2026, 11, 30, 9, 5, 0) },
                } };
                return round;
            }

            // Il giro aperto prima del 30/11: «rischi» aspetta per sempre {iniziativa} e {metodo}. Prima risultava «in corso».
            var without = Round(null);
            Assert.IsTrue(WorkflowScheduler.LacksLaunchValues(wf, without, wf.Step("rischi")));
            Assert.IsTrue(WorkflowScheduler.IsStopped(wf, without, WorkflowScheduler.Views(wf, without)));

            var with = Round(new() { ["iniziativa"] = "Acme", ["documenti"] = "a.md", ["metodo"] = "FMEA" });
            Assert.IsFalse(WorkflowScheduler.IsStopped(wf, with, WorkflowScheduler.Views(wf, with)), "con i valori «rischi» può ancora partire");
        }

        [TestMethod]
        public void Start_nothing_in_a_cancelled_round()
        {
            var wf = GaraV3.Bound(LaunchOnly, Cards());
            var round = new RoundState { Header = new RoundHeader { Id = "g" } };
            round.Steps["perimetro"] = new StepRecord { Step = "perimetro", Events =
            {
                new RoundEvent { Type = RoundEventType.Started, At = new DateTime(2026, 11, 30, 9, 0, 0), Values = new() { ["iniziativa"] = "Acme", ["documenti"] = "a.md", ["metodo"] = "FMEA" } },
                new RoundEvent { Type = RoundEventType.Done, At = new DateTime(2026, 11, 30, 9, 5, 0) },
            } };
            Assert.AreEqual(1, WorkflowScheduler.Decide(wf, round, (WorkflowStep _) => true).Count, "senza annullamento «rischi» parte");

            round.Cancelled = new RoundCancellation { At = new DateTime(2026, 11, 30, 10, 0, 0), By = "mario.rossi@example.com" };
            Assert.AreEqual(0, WorkflowScheduler.Decide(wf, round, (WorkflowStep _) => true).Count);
        }

        [TestMethod]
        public void Write_the_cancellation_once_in_the_ledger_and_read_it_back()
        {
            var root = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "mde-annullo-" + Guid.NewGuid().ToString("N"));
            try
            {
                RoundLedger.Open(root, new RoundHeader { Id = "g-1", Workflow = "w.workflow.json", StartedAt = DateTime.UtcNow, StartedBy = "mario.rossi@example.com" });
                Assert.IsNull(RoundLedger.Load(root, "g-1").Cancelled);

                RoundLedger.Cancel(root, "g-1", new RoundCancellation { At = DateTime.UtcNow, By = "mario.rossi@example.com", Note = "partito per sbaglio" });
                var again = RoundLedger.Cancel(root, "g-1", new RoundCancellation { At = DateTime.UtcNow, By = "altro@example.com" });

                Assert.AreEqual("mario.rossi@example.com", again.By, "il primo annullamento resta");
                var loaded = RoundLedger.Load(root, "g-1");
                Assert.AreEqual("partito per sbaglio", loaded.Cancelled.Note);
                Assert.AreEqual(0, loaded.Steps.Count, "non è un passo");
            }
            finally { if (System.IO.Directory.Exists(root)) System.IO.Directory.Delete(root, true); }
        }

        [TestMethod]
        public void Tell_who_finds_a_stopped_round_how_to_give_the_values()
        {
            var wf = GaraV3.Bound(LaunchOnly, Cards());

            StringAssert.Contains(WorkflowVariableSources.HowToProvide(wf, new[] { "documenti" }), "avvia di nuovo il workflow");
            Assert.IsNull(WorkflowVariableSources.HowToProvide(wf, Array.Empty<string>()));
        }

        [TestMethod]
        public void Plan_a_launch_keep_only_the_workflow_values_and_fill_the_first_step()
        {
            var plan = WorkflowLaunchPlan.For(GaraV3.Bound(LaunchOnly, Cards()), "Capo");
            var values = new Dictionary<string, string> { ["iniziativa"] = " Acme ", ["documenti"] = "docs/a.md", ["estraneo"] = "x" };

            CollectionAssert.AreEqual(new[] { "metodo" }, plan.Missing(values).ToArray());
            CollectionAssert.AreEquivalent(new[] { "iniziativa", "documenti" }, plan.Kept(values).Keys.ToArray());
            Assert.AreEqual("Acme", plan.Kept(values)["iniziativa"]);
            var text = plan.InputsText("it", values, "g-1");
            StringAssert.Contains(text, "Delimita Acme da docs/a.md.");
            StringAssert.Contains(text, "Giro g-1, passo «Delimitare».");
            Assert.IsNull(WorkflowLaunchPlan.For(GaraV3.Bound(LaunchOnly, Cards()), "analista"), "l'analista non apre giri");
        }
    }
}
