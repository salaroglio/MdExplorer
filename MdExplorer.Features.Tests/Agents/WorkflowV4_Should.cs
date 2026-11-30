using System;
using System.Collections.Generic;
using System.Linq;
using MdExplorer.Features.Agents.Workflow;
using MdExplorer.Features.Agents.Workflow.Scheduler;
using MdExplorer.Features.Services;
using MdExplorer.Features.Yaml;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MdExplorer.Features.Tests.Agents
{
    /// <summary>
    /// Il formato del metodo «prima il workflow, poi gli agenti» (sprint 2026-11-30, F1): <c>mde_workflow: 4</c>, ogni
    /// variabile dice da dove viene, la scheda dichiara i valori che un lavoro calcola, e lo stesso nome collega da solo
    /// (il controllo lo mostra come info). La v3 si legge come prima.
    /// </summary>
    [TestClass]
    public class WorkflowV4_Should
    {
        [TestInitialize]
        public void Italian() => UiText.Use(new FixedUiLanguage("it"));

        [TestCleanup]
        public void Reset() => UiText.Use(null);

        private const string Workflow = @"{
  ""mde_workflow"": 4, ""title"": ""Collaudo"",
  ""variables"": {
    ""iniziativa"": { ""description"": ""L'iniziativa da collaudare"", ""from"": ""launch"" },
    ""documenti"":  { ""description"": ""I requisiti"", ""from"": ""launch"" },
    ""rischio"":    { ""description"": ""Il livello di rischio"", ""from"": ""rischi"" },
    ""soglia"":     { ""description"": ""La soglia di accettazione"", ""from"": ""rischi"" },
    ""decisione"":  { ""description"": ""Che cosa si fa"", ""from"": ""decidi.procedi"" }
  },
  ""steps"": [
    { ""id"": ""perimetro"", ""agent"": ""capo"", ""skill"": ""delimita"", ""title"": ""Delimitare"", ""trigger"": { ""launch"": true }, ""start"": ""manual"",
      ""inputs"": { ""requisiti"": ""{documenti}"" } },
    { ""id"": ""rischi"", ""agent"": ""analista"", ""skill"": ""rischi"", ""trigger"": { ""after"": [""perimetro""] }, ""start"": ""auto"",
      ""values"": { ""livello"": ""soglia"" } },
    { ""id"": ""decidi"", ""person"": ""Responsabile"", ""title"": ""Decidere"", ""task"": ""Decidi con rischio {rischio} e soglia {soglia}."",
      ""trigger"": { ""after"": [""rischi""] },
      ""outcomes"": [ { ""id"": ""procedi"", ""label"": ""Procedi"", ""values"": [""decisione""] } ] }
  ]
}";

        private const string Capo = @"---
a2a:
  name: capo
  skills:
    - id: delimita
      description: Delimita il collaudo
      inputs:
        - { id: iniziativa, description: l'iniziativa }
        - { id: requisiti, description: i documenti dei requisiti }
---
# Capo
";

        private const string Analista = @"---
a2a:
  name: analista
  skills:
    - id: rischi
      description: Valuta i rischi
      inputs:
        - { id: iniziativa, description: l'iniziativa }
      values:
        - { id: rischio, description: ""il livello di rischio: basso, medio o alto"" }
        - { id: livello, description: la soglia proposta }
---
# Analista
";

        private static WorkflowCardSet Cards(string analista = Analista)
        {
            var parser = new YamlAgentCardParser();
            var set = new WorkflowCardSet();
            foreach (var (name, text) in new[] { ("capo", Capo), ("analista", analista) })
            {
                var card = parser.GetDescriptor(text);
                Assert.IsTrue(card.IsValid, card.RegistrationError);
                set.Agents[name] = new WorkflowCard { Path = $".github/agents/{name}.agent.md", Skills = card.Card.Skills.ToList(), Replies = card.Card.Replies?.ToList() ?? new() };
            }
            return set;
        }

        private static (WorkflowDescriptor Wf, IList<WorkflowIssue> Issues) Bind(string json, WorkflowCardSet cards = null)
        {
            var r = WorkflowParser.Parse(json);
            Assert.IsTrue(r.IsValid, string.Join("\n", r.Issues));
            return (r.Descriptor, WorkflowBinder.Bind(r.Descriptor, cards ?? Cards()));
        }

        private static WorkflowIssue OnlyError(string json)
        {
            var r = WorkflowParser.Parse(json);
            Assert.IsFalse(r.IsValid, "doveva essere rifiutato");
            return r.Issues.Single(i => i.Severity == WorkflowSeverity.Error);
        }

        [TestMethod]
        public void Read_where_each_variable_comes_from()
        {
            var wf = WorkflowParser.Parse(Workflow).Descriptor;

            Assert.AreEqual(4, wf.Version);
            Assert.AreEqual("L'iniziativa da collaudare", wf.Variables["iniziativa"]);
            Assert.AreEqual(WorkflowVariableOriginKind.Launch, wf.Origins["iniziativa"].Kind);
            Assert.AreEqual((WorkflowVariableOriginKind.Step, "rischi"), (wf.Origins["rischio"].Kind, wf.Origins["rischio"].Step));
            Assert.AreEqual("decidi.procedi", wf.Origins["decisione"].ToString());
            Assert.AreEqual("soglia", wf.Step("rischi").Values["livello"]);
        }

        [TestMethod]
        public void Link_by_name_what_is_not_written_and_show_it()
        {
            var (wf, issues) = Bind(Workflow);

            Assert.IsFalse(issues.Any(i => i.Severity != WorkflowSeverity.Info), string.Join("\n", issues));
            var perimetro = wf.Step("perimetro");
            Assert.IsTrue(perimetro.Inputs["iniziativa"].Implicit);
            Assert.AreEqual("{iniziativa}", perimetro.Inputs["iniziativa"].Text);
            Assert.IsFalse(perimetro.Inputs["requisiti"].Implicit, "scritto: nomi diversi");

            // Il valore che ha il nome della variabile va da solo; quello con un altro nome lo collega il passo.
            CollectionAssert.AreEquivalent(new[] { "rischio→rischio", "livello→soglia" },
                wf.Step("rischi").Computes.Select(kv => kv.Key + "→" + kv.Value).ToArray());

            var shown = issues.Select(i => i.Path + ": " + i.Message).ToList();
            Assert.AreEqual(3, shown.Count, string.Join("\n", shown));
            Assert.IsTrue(shown.Any(m => m.StartsWith("steps[0].inputs") && m.Contains("{iniziativa}")));
            Assert.IsTrue(shown.Any(m => m.StartsWith("steps[1].values") && m.Contains("'rischio'")));
        }

        [TestMethod]
        public void Give_the_implied_input_its_value_when_the_step_starts()
        {
            var (wf, _) = Bind(Workflow);
            var round = new RoundState { Header = new RoundHeader { Id = "g" } };
            round.Steps["perimetro"] = new StepRecord { Step = "perimetro", Events =
            {
                new RoundEvent { Type = RoundEventType.Started, At = new DateTime(2026, 11, 30, 9, 0, 0), Values = new() { ["iniziativa"] = "Acme", ["documenti"] = "docs/a.md" } },
                new RoundEvent { Type = RoundEventType.Done, At = new DateTime(2026, 11, 30, 9, 5, 0) },
            } };

            var start = WorkflowScheduler.Decide(wf, round, (WorkflowStep s) => s.Id == "rischi").Single();

            Assert.AreEqual(SchedulerActionKind.Start, start.Kind, start.Reason);
            Assert.AreEqual("Acme", start.Inputs.Single(i => i.Id == "iniziativa").Text);
        }

        [TestMethod]
        public void Keep_reading_version_3_and_say_the_new_keys_belong_to_version_4()
        {
            var v3 = Workflow.Replace(@"""mde_workflow"": 4", @"""mde_workflow"": 3");
            var r = WorkflowParser.Parse(v3);

            Assert.IsTrue(r.Issues.Any(i => i.Path == "variables.iniziativa" && i.Fix == "\"mde_workflow\": 4"), string.Join("\n", r.Issues));
            Assert.IsTrue(r.Issues.Any(i => i.Path == "steps[1].values" && i.Message.Contains("versione 4")));
        }

        [TestMethod]
        public void Suggest_the_same_name_variable_to_a_version_3_input_left_empty()
        {
            var v3 = @"{ ""mde_workflow"": 3, ""title"": ""t"", ""variables"": { ""iniziativa"": ""l'iniziativa"" },
  ""steps"": [ { ""id"": ""perimetro"", ""agent"": ""capo"", ""skill"": ""delimita"", ""trigger"": { ""launch"": true }, ""start"": ""manual"",
    ""inputs"": { ""requisiti"": ""docs"" } } ] }";
            var (_, issues) = Bind(v3);

            var error = issues.Single();
            Assert.AreEqual(WorkflowSeverity.Error, error.Severity, "in v3 il collegamento per nome non c'è");
            StringAssert.Contains(error.Fix, "\"iniziativa\": \"{iniziativa}\"");
        }

        [TestMethod]
        public void Refuse_a_version_4_variable_without_its_origin()
        {
            var error = OnlyError(Workflow.Replace(@"""soglia"":     { ""description"": ""La soglia di accettazione"", ""from"": ""rischi"" }", @"""soglia"": ""La soglia"""));

            Assert.AreEqual("variables.soglia", error.Path);
            StringAssert.Contains(error.Fix, "\"from\"");
        }

        [TestMethod]
        public void Refuse_an_origin_that_names_what_is_not_there()
        {
            Assert.AreEqual("variables.rischio.from", OnlyError(Workflow.Replace(@"""from"": ""rischi"" },
    ""soglia""", @"""from"": ""valuta"" },
    ""soglia""")).Path);
            StringAssert.Contains(OnlyError(Workflow.Replace(@"""from"": ""decidi.procedi""", @"""from"": ""decidi.ferma""")).Message, "non ha l'esito 'ferma'");
            StringAssert.Contains(OnlyError(Workflow.Replace(@"""from"": ""decidi.procedi""", @"""from"": ""decidi""")).Message, "passo di una persona");
        }

        [TestMethod]
        public void Refuse_two_origins_for_one_variable()
        {
            var error = OnlyError(Workflow.Replace(@"""soglia"":     { ""description"": ""La soglia di accettazione"", ""from"": ""rischi"" }",
                                                   @"""soglia"":     { ""description"": ""La soglia di accettazione"", ""from"": ""launch"" }"));

            Assert.AreEqual("steps[1].values.livello", error.Path);
            StringAssert.Contains(error.Message, "«launch»");
        }

        [TestMethod]
        public void Refuse_a_written_link_that_the_name_already_makes()
        {
            var error = OnlyError(Workflow.Replace(@"""values"": { ""livello"": ""soglia"" }", @"""values"": { ""livello"": ""soglia"", ""rischio"": ""rischio"" }"));

            Assert.AreEqual("steps[1].values.rischio", error.Path);
            Assert.AreEqual("togli la riga", error.Fix);
        }

        [TestMethod]
        public void Refuse_a_link_to_a_value_the_job_does_not_compute()
        {
            var (_, issues) = Bind(Workflow, Cards(Analista.Replace("        - { id: livello, description: la soglia proposta }\n", "")));

            var error = issues.Single(i => i.Severity == WorkflowSeverity.Error);
            Assert.AreEqual("steps[1].values.livello", error.Path);
            StringAssert.Contains(error.Fix, "rischio");
        }

        [TestMethod]
        public void Tell_an_older_mde_to_update_when_the_workflow_is_newer()
        {
            var error = OnlyError(Workflow.Replace(@"""mde_workflow"": 4", @"""mde_workflow"": 5"));

            Assert.AreEqual("aggiorna MdExplorer", error.Fix);
        }

        [TestMethod]
        public void Refuse_a_card_value_without_description_or_named_like_an_input()
        {
            var parser = new YamlAgentCardParser();

            var noDescription = parser.GetDescriptor(Analista.Replace("{ id: livello, description: la soglia proposta }", "{ id: livello }"));
            Assert.IsFalse(noDescription.IsValid);
            StringAssert.Contains(noDescription.RegistrationError, "'livello'");

            var twice = parser.GetDescriptor(Analista.Replace("{ id: livello,", "{ id: iniziativa,"));
            Assert.IsFalse(twice.IsValid);
            StringAssert.Contains(twice.RegistrationError, "un nome, una cosa sola");
        }
    }
}
