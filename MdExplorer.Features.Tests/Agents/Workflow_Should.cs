using System.IO;
using System.Linq;
using MdExplorer.Features.Agents.Workflow;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MdExplorer.Features.Tests.Agents
{
    /// <summary>
    /// Il compendio delle dinamiche tra persone e agenti (mde_workflow 4): la lettura è a tolleranza zero e raccoglie tutti i
    /// problemi con il loro percorso; l'unione con le schede dice quali puntini non combaciano; la verifica di progetto dice
    /// ciò che non esiste; la regola dei passi trova chi avvia cosa; i rifacimenti hanno un limite solo se l'autore lo
    /// scrive. Il caso di riferimento è la gara del demo (<see cref="GaraDiProva"/>).
    /// </summary>
    [TestClass]
    public class Workflow_Should
    {
        private static string Issues(WorkflowCheckResult r) => string.Join("\n", r.Issues);

        private static string Gara(string from, string to)
        {
            Assert.IsTrue(GaraDiProva.Workflow.Contains(from), "la sostituzione del test non trova: " + from);
            return GaraDiProva.Workflow.Replace(from, to);
        }

        private static WorkflowCheckResult ParseGaraWith(string from, string to) => WorkflowParser.Parse(Gara(from, to));

        private static void AssertError(WorkflowCheckResult r, string path, string fragment)
        {
            Assert.IsTrue(r.Issues.Any(i => i.Severity == WorkflowSeverity.Error && i.Path == path && i.Message.Contains(fragment)),
                $"atteso un errore in '{path}' con «{fragment}». Trovati:\n{Issues(r)}");
            Assert.IsFalse(r.IsValid);
        }

        /// <summary>Il workflow (cambiato o no) unito alle schede della gara, cambiate o no.</summary>
        private static WorkflowCheckResult Bind(string json, System.Func<string, string> cards = null)
        {
            var r = WorkflowParser.Parse(json);
            Assert.IsTrue(r.IsValid, Issues(r));
            var set = GaraDiProva.CardSet();
            if (cards != null)
            {
                var parser = new MdExplorer.Features.Yaml.YamlAgentCardParser();
                var text = cards(GaraDiProva.AccountManager);
                var card = parser.GetDescriptor(text);
                Assert.IsTrue(card.IsValid, card.RegistrationError);
                set.Agents["account-manager"] = new WorkflowCard { Path = "x", Skills = card.Card.Skills.ToList(), Replies = card.Card.Replies?.ToList() ?? new(), Prompt = card.Prompt };
            }
            r.Issues.AddRange(WorkflowBinder.Bind(r.Descriptor, set));
            return r;
        }

        // ---- lettura ----

        [TestMethod]
        public void Read_the_gara_workflow_without_issues()
        {
            var r = WorkflowParser.Parse(GaraDiProva.Workflow);

            Assert.AreEqual(0, r.Issues.Count, Issues(r));
            var wf = r.Descriptor;
            Assert.AreEqual(4, wf.Version);
            Assert.AreEqual(6, wf.Steps.Count);
            Assert.AreEqual("2 — competenza", wf.Step("tecnica").Inputs["criterio"].Text, "un testo con un punto resta un testo");
            CollectionAssert.AreEqual(new[] { "tecnica.scheda", "contratto.scheda", "delivery.scheda" }, wf.Step("sintesi").Inputs["schede"].From);
            var decision = wf.Step("decisione");
            Assert.IsTrue(decision.IsPerson);
            Assert.AreEqual("Account manager", decision.Person);
            CollectionAssert.AreEqual(new[] { "partecipa", "rinuncia" }, decision.Outcomes.Select(o => o.Id).ToList());
            var loop = wf.LoopOf("tecnica", WorkflowLoopKind.UntilApproved);
            Assert.IsNull(loop.Max, "senza max: nessun limite");
            Assert.AreEqual(WorkflowStart.Manual, loop.Restart);
            Assert.AreEqual(0, wf.Step("tecnica").Outputs.Count, "le uscite di un agente arrivano dalla scheda, non dalla lettura");
        }

        [TestMethod]
        public void Read_an_optional_agent_step_and_refuse_it_on_a_person_or_with_a_wrong_value()
        {
            var ok = ParseGaraWith(@"""title"": ""Cerca i bandi"",", @"""title"": ""Cerca i bandi"", ""optional"": true,");
            Assert.IsTrue(ok.IsValid, Issues(ok));
            Assert.IsTrue(ok.Descriptor.Steps[0].Optional);
            Assert.IsFalse(WorkflowParser.Parse(GaraDiProva.Workflow).Descriptor.Steps[0].Optional, "senza la voce: non facoltativo");

            AssertError(ParseGaraWith(@"""title"": ""Cerca i bandi"",", @"""title"": ""Cerca i bandi"", ""optional"": ""si"","), "steps[0].optional", "true or false");
            AssertError(ParseGaraWith(@"""person"": ""Account manager"",", @"""person"": ""Account manager"", ""optional"": true,"), "steps[5].optional", "agent's step");
        }

        [TestMethod]
        public void Refuse_an_unknown_key_with_its_path()
        {
            var r = ParseGaraWith(@"""title"": ""Cerca i bandi"",", @"""title"": ""Cerca i bandi"", ""strat"": ""manual"",");
            AssertError(r, "steps[0].strat", "unknown key 'strat'");
            Assert.AreEqual(1, r.Issues.Count(i => i.Severity == WorkflowSeverity.Error), string.Join("\n", r.Issues));
        }

        [TestMethod]
        [DataRow(1, "version 1 is no longer supported", "\"after\"")]
        [DataRow(2, "version 2 is no longer supported", "\"skill\"")]
        [DataRow(3, "version 3 is no longer supported", "\"start\"")]
        public void Explain_how_to_convert_an_older_version(int version, string message, string fix)
        {
            var r = ParseGaraWith(@"""mde_workflow"": 4", $@"""mde_workflow"": {version}");
            AssertError(r, "mde_workflow", message);
            StringAssert.Contains(r.Issues.Single().Fix, fix);
        }

        [TestMethod]
        public void Refuse_the_keys_of_the_old_form_and_say_what_to_do()
        {
            var r = ParseGaraWith(@"""title"": ""Cerca i bandi"",", @"""title"": ""Cerca i bandi"", ""skill"": ""cerca-bandi"", ""start"": ""manual"",");
            AssertError(r, "steps[0].skill", "«skill» is gone");
            AssertError(r, "steps[0].start", "«start» is gone");
            Assert.AreEqual(2, r.Issues.Count(i => i.Severity == WorkflowSeverity.Error), "non anche «chiave sconosciuta»: " + Issues(r));
        }

        [TestMethod]
        public void Say_who_does_a_step()
        {
            AssertError(ParseGaraWith(@"""person"": ""Account manager"",", ""), "steps[5]", "does not say who does it");
            AssertError(ParseGaraWith(@"""person"": ""Account manager"",", @"""person"": ""Account manager"", ""agent"": ""account-manager"","),
                "steps[5]", "not both");
        }

        [TestMethod]
        public void Send_the_outputs_of_an_agent_to_its_card()
        {
            var r = ParseGaraWith(@"""title"": ""Cerca i bandi"",", @"""title"": ""Cerca i bandi"", ""produces"": [""gara/x.md""],");
            AssertError(r, "steps[0].produces", "declared by its card");
        }

        [TestMethod]
        public void Keep_a_person_step_for_people()
        {
            AssertError(ParseGaraWith(@"""trigger"": { ""after"": [""sintesi""] },", @"""trigger"": { ""launch"": true },"),
                "steps[5].trigger.launch", "is not launched");
            AssertError(ParseGaraWith(@"""task"": ""Leggi", @"""start"": ""auto"", ""task"": ""Leggi"), "steps[5].start", "«start» is gone");
            AssertError(ParseGaraWith(@"""outcomes"": [ { ""id"": ""partecipa"", ""label"": ""Partecipiamo"" }, { ""id"": ""rinuncia"", ""label"": ""Non partecipiamo"" } ]", @"""outcomes"": []"),
                "steps[5].outcomes", "at least one outcome");
            AssertError(ParseGaraWith(@"""until"": ""approved""", @"""until"": ""approved"" }, { ""id"": ""decidi"", ""steps"": [""decisione""], ""times"": 2"),
                "loops[1].steps[0]", "is a person's step");
        }

        [TestMethod]
        public void Start_after_a_person_only_from_one_of_her_outcomes()
        {
            var r = WorkflowParser.Parse(Gara(@"    }
  ],
  ""loops""", @"    },
    { ""id"": ""offerta"", ""agent"": ""account-manager"", ""trigger"": { ""reply"": ""forse"", ""to"": ""decisione"" },
      ""inputs"": { ""codice"": ""{codice}"", ""ricerca"": ""{ricerca}"", ""schede"": ""-"" } }
  ],
  ""loops"""));
            AssertError(r, "steps[6].trigger.reply", "'forse' is not an outcome of step 'decisione'");
        }

        [TestMethod]
        public void Refuse_an_input_from_a_step_that_does_not_come_before()
        {
            var r = ParseGaraWith(@"""inputs"": { ""criterio"": ""2 — competenza"" }", @"""inputs"": { ""ricerca"": { ""from"": ""contratto.scheda"" }, ""criterio"": ""2 — competenza"" }");
            AssertError(r, "steps[1].inputs.ricerca.from", "'contratto' does not come before 'tecnica'");
        }

        [TestMethod]
        public void Refuse_an_undeclared_variable_in_inputs_and_tasks()
        {
            AssertError(ParseGaraWith(@"""criterio"": ""2 — competenza""", @"""criterio"": ""{scadenza}"""), "steps[1].inputs.criterio", "'{scadenza}' is not a declared variable");
            AssertError(ParseGaraWith("sul bando {codice} e decidi", "sul bando {lotto} e decidi"), "steps[5].task", "'{lotto}' is not a declared variable");
        }

        [TestMethod]
        public void Refuse_a_reference_to_a_missing_step_and_steps_that_start_each_other()
        {
            AssertError(ParseGaraWith(@"""after"": [""tecnica"", ""contratto"", ""delivery""]", @"""after"": [""tecnica"", ""contratti"", ""delivery""]"),
                "steps[4].trigger.after", "'contratti' is not the id of any step");

            var cycle = ParseGaraWith(@"""trigger"": { ""reply"": ""avvia-giro"", ""to"": ""ricerca"" }, ""inputs"": { ""criterio"": ""2 — competenza"" }",
                @"""trigger"": { ""after"": [""sintesi""] }, ""inputs"": { ""criterio"": ""2 — competenza"" }");
            Assert.IsTrue(cycle.Issues.Any(i => i.Message.Contains("start each other")), Issues(cycle));
        }

        [TestMethod]
        public void Accept_both_loop_kinds_as_the_author_writes_them()
        {
            var forLoop = ParseGaraWith(@"""until"": ""approved"", ""restart"": ""manual""", @"""times"": 3");
            Assert.IsTrue(forLoop.IsValid, Issues(forLoop));
            Assert.AreEqual(3, forLoop.Descriptor.LoopOf("tecnica", WorkflowLoopKind.Times).Times);

            var capped = ParseGaraWith(@"""restart"": ""manual""", @"""max"": 3, ""restart"": ""auto""");
            Assert.IsTrue(capped.IsValid, Issues(capped));
            Assert.AreEqual(3, capped.Descriptor.LoopOf("tecnica", WorkflowLoopKind.UntilApproved).Max);
            Assert.AreEqual(WorkflowStart.Auto, capped.Descriptor.LoopOf("tecnica", WorkflowLoopKind.UntilApproved).Restart);
        }

        [TestMethod]
        public void Refuse_loops_that_mix_kinds_or_miss_their_values()
        {
            AssertError(ParseGaraWith(@"""restart"": ""manual""", @"""restart"": ""manual"", ""times"": 2"), "loops[0]", "not both");
            AssertError(ParseGaraWith(@"""until"": ""approved"", ""restart"": ""manual""", @"""until"": ""approved"""), "loops[0].restart", "'restart' is missing");
            AssertError(ParseGaraWith(@"""until"": ""approved"", ""restart"": ""manual""", @"""times"": 1"), "loops[0].times", "from 2 up");
            AssertError(ParseGaraWith(@"""restart"": ""manual""", @"""restart"": ""manual"", ""max"": 0"), "loops[0].max", "from 1 up");
        }

        [TestMethod]
        public void Refuse_paths_of_a_person_that_leave_the_project_or_use_backslashes()
        {
            const string anchor = @"""inputs"": { ""sintesi"": { ""from"": ""sintesi.sintesi"" } },";
            AssertError(ParseGaraWith(anchor, anchor + @" ""produces"": [ { ""id"": ""verbale"", ""path"": ""gara\\verbale.md"" } ],"), "steps[5].produces[0].path", "slash '/'");
            AssertError(ParseGaraWith(anchor, anchor + @" ""produces"": [ { ""id"": ""verbale"", ""path"": ""../verbale.md"" } ],"), "steps[5].produces[0].path", "goes outside the project");
        }

        [TestMethod]
        public void Collect_every_problem_in_one_pass()
        {
            var r = WorkflowParser.Parse(@"{ ""mde_workflow"": 4, ""steps"": [
                { ""id"": ""Ricerca"", ""agent"": ""x"", ""trigger"": { ""launch"": true }, ""colore"": ""blu"" } ] }");
            AssertError(r, "title", "'title' is missing");
            AssertError(r, "steps[0].id", "is not kebab-case");
            AssertError(r, "steps[0].colore", "unknown key");
        }

        // ---- unione con le schede ----

        [TestMethod]
        public void Take_outputs_and_reads_from_the_skill_of_each_step()
        {
            var r = Bind(GaraDiProva.Workflow);

            Assert.IsTrue(r.IsValid, Issues(r));
            var wf = r.Descriptor;
            CollectionAssert.AreEqual(new[] { "gara/schede/tecnica.md" }, wf.Step("tecnica").Produces);
            CollectionAssert.AreEqual(new[] { "ricerca", "capitolato" }, wf.Step("ricerca").Outputs.Select(o => o.Id).ToList());
            Assert.AreEqual("downloads", wf.Step("ricerca").Outputs[1].Action);
            Assert.AreEqual("writes", wf.Step("ricerca").Outputs[0].Action, "senza action vale writes");
            Assert.AreEqual("Criteri di valutazione di un bando", wf.Step("ricerca").Reads[1].Section);
            Assert.IsNotNull(wf.Cards, "il workflow unito porta le schede, che il giro salva");
        }

        [TestMethod]
        public void Want_one_value_for_every_input_of_the_skill_and_no_more()
        {
            AssertError(Bind(Gara(@", ""inputs"": { ""criterio"": ""2 — competenza"" }", "")), "steps[1].inputs", "the input 'criterio' of job 'responsabile-tecnico' receives nothing");
            AssertError(Bind(Gara(@"""criterio"": ""2 — competenza""", @"""criterio"": ""2 — competenza"", ""lotto"": ""1""")), "steps[1].inputs.lotto", "has no input 'lotto'");
        }

        [TestMethod]
        public void Refuse_an_output_the_step_does_not_deliver()
        {
            AssertError(Bind(Gara(@"""contratto.scheda""", @"""contratto.verbale""")), "steps[4].inputs.schede.from[1]", "step 'contratto' has no output 'verbale'");
        }

        [TestMethod]
        public void Want_the_reply_declared_proposed_by_the_skill_and_its_values_in_the_round()
        {
            AssertError(Bind(GaraDiProva.Workflow, card => card.Substring(0, card.IndexOf("  replies:", System.StringComparison.Ordinal)) + card.Substring(card.IndexOf("---\ncorpo", System.StringComparison.Ordinal))),
                "steps[1].trigger.reply", "does not declare the reply 'avvia-giro'");
            AssertError(Bind(GaraDiProva.Workflow, card => card.Replace("values: [codice, capitolato, ricerca]", "values: [codice, capitolato, ricerca, lotto]")),
                "steps[1].trigger.reply", "'{lotto}', which is not a workflow variable");
        }

        [TestMethod]
        public void Want_something_to_approve_in_a_loop_or_an_approval()
        {
            var noOutputs = GaraDiProva.Responsible("responsabile-tecnico", "Tecnica", "tecnica.md")
                .Replace("  outputs:\n    - { id: scheda, path: gara/schede/tecnica.md }\n", "");
            var parser = new MdExplorer.Features.Yaml.YamlAgentCardParser();
            var card = parser.GetDescriptor(noOutputs);
            Assert.IsTrue(card.IsValid, card.RegistrationError);
            var set = GaraDiProva.CardSet();
            set.Agents["responsabile-tecnico"] = new WorkflowCard { Path = "x", Skills = card.Card.Skills.ToList(), Replies = new(), Prompt = card.Prompt };
            var r = WorkflowParser.Parse(Gara(@"""inputs"": { ""criterio"": ""2 — competenza"" }",
                @"""approval"": { ""by"": ""Account manager"" }, ""inputs"": { ""criterio"": ""2 — competenza"" }")
                .Replace(@"""tecnica.scheda"", ", ""));
            Assert.IsTrue(r.IsValid, Issues(r));
            r.Issues.AddRange(WorkflowBinder.Bind(r.Descriptor, set));
            AssertError(r, "steps[1].approval", "there is nothing to approve");
            AssertError(r, "loops[0].steps[0]", "an approval that would never come");
        }

        // ---- progetto ----

        [TestMethod]
        public void Check_the_gara_in_its_project_without_issues()
        {
            using var project = GaraDiProva.Project();
            var r = project.Check();
            Assert.IsTrue(r.IsValid, Issues(r));
            Assert.AreEqual(0, r.Issues.Count(i => i.Severity != WorkflowSeverity.Info), Issues(r));
            Assert.AreEqual(".github/agents/responsabile-tecnico.agent.md", r.Descriptor.Cards.Agents["responsabile-tecnico"].Path);
        }

        [TestMethod]
        public void Report_in_the_project_what_does_not_exist()
        {
            using var project = GaraDiProva.Project(root =>
            {
                File.Delete(Path.Combine(root, ".github", "agents", "responsabile-legale.agent.md"));
                Directory.Delete(Path.Combine(root, "gara", "ricerche"), true);
                File.Delete(Path.Combine(root, "gara", "bandi.md"));
                File.WriteAllText(Path.Combine(root, "gara", "profilo.md"), "# Profilo\n\n## Tecnica\n\n## Delivery\n");
                File.WriteAllText(Path.Combine(root, "responsabilita.md"), GaraDiProva.Ownership.Replace("| Account manager |", "| Commerciale |"));
            });
            var r = project.Check();

            AssertError(r, "steps[2].agent", "the project has no card 'responsabile-legale.agent.md'");
            AssertError(r, "steps[0].skill", "the folder 'gara/ricerche' of output 'ricerca' does not exist");
            AssertError(r, "steps[0].skill", "reads 'gara/bandi.md', which does not exist");
            AssertError(r, "steps[0].skill", "has no chapter 'Criteri di valutazione di un bando'");
            AssertError(r, "steps[5].person", "'Account manager' is not a role in responsabilita.md");
        }

        [TestMethod]
        public void Ask_for_the_responsibilities_when_a_step_names_a_role()
        {
            using var project = GaraDiProva.Project();
            var r = WorkflowFile.Check(project.Root, "gara/gara.workflow.json", ownershipDoc: null);
            AssertError(r, "steps[5].person", "which the project does not have");

            File.WriteAllText(Path.Combine(project.Root, "responsabilita.md"), GaraDiProva.Ownership.Replace("| Ruolo |", "| Ambito |"));
            AssertError(project.Check(), "", "«Ruolo»");
        }

        [TestMethod]
        public void Go_on_with_the_cards_a_round_was_born_with()
        {
            using var project = GaraDiProva.Project();
            var cards = project.Check().Descriptor.Cards.ToJson();
            File.WriteAllText(Path.Combine(project.Root, ".github", "agents", "responsabile-tecnico.agent.md"),
                GaraDiProva.Responsible("responsabile-tecnico", "Tecnica", "tecnica.md").Replace("gara/schede/tecnica.md", "gara/schede/tecnica-v2.md"));

            Assert.AreEqual("gara/schede/tecnica-v2.md", project.Check().Descriptor.Step("tecnica").Produces.Single(), "il workflow di adesso vede la scheda di adesso");
            var round = WorkflowFile.ReadSnapshot(GaraDiProva.Workflow, cards);
            Assert.IsTrue(round.IsValid, Issues(round));
            Assert.AreEqual("gara/schede/tecnica.md", round.Descriptor.Step("tecnica").Produces.Single(), "il giro va avanti con la scheda con cui è nato");

            AssertError(WorkflowFile.ReadSnapshot(GaraDiProva.Workflow, null), "", "did not save the cards");
        }

        // ---- regola dei passi ----

        [TestMethod]
        public void Find_the_step_a_message_starts_and_who_starts_it()
        {
            var wf = GaraDiProva.Bound();

            var sintesi = WorkflowStartPolicy.StepFor(wf, "responsabile-tecnico", "responsabile-offerta", isApproval: false);
            Assert.AreEqual("sintesi", sintesi?.Id);
            Assert.AreEqual("sintesi", WorkflowStartPolicy.StepFor(wf, "user", "responsabile-offerta", isApproval: true)?.Id);
            Assert.IsNull(WorkflowStartPolicy.StepFor(wf, "user", "responsabile-offerta", isApproval: false), "la persona ha già deciso");
            Assert.IsNull(WorkflowStartPolicy.StepFor(wf, "responsabile-legale", "responsabile-tecnico", isApproval: false), "non previsto");
        }

        [TestMethod]
        public void Know_the_foreseen_approval_notices_and_assignees()
        {
            var wf = GaraDiProva.Bound();

            Assert.AreEqual("sintesi", WorkflowStartPolicy.ApprovalStepFor(wf, "responsabile-legale", "responsabile-offerta")?.Id);
            Assert.IsNull(WorkflowStartPolicy.ApprovalStepFor(wf, "responsabile-offerta", "responsabile-legale"));
            CollectionAssert.AreEqual(new string[0], WorkflowStartPolicy.AssigneesOf(wf, "responsabile-offerta").ToList(), "dopo la sintesi c'è una persona, non un agente");
            StringAssert.Contains(WorkflowStartPolicy.NotForeseen(wf, "responsabile-tecnico", "responsabile-legale"), "responsabile-offerta");
        }

        [TestMethod]
        public void Limit_reworks_only_when_the_author_writes_a_max()
        {
            var wf = GaraDiProva.Bound();
            Assert.IsNull(WorkflowStartPolicy.ReworksLeft(wf, wf.Step("tecnica"), 5, out _), "ciclo senza max: nessun limite");
            Assert.IsNull(WorkflowStartPolicy.ReworksLeft(wf, wf.Step("sintesi"), 5, out _), "nessun ciclo: nessun limite (W9)");

            var capped = GaraDiProva.Bound(Gara(@"""restart"": ""manual""", @"""max"": 2, ""restart"": ""manual"""));
            Assert.AreEqual(2, WorkflowStartPolicy.ReworksLeft(capped, capped.Step("tecnica"), 1, out _));
            Assert.AreEqual(1, WorkflowStartPolicy.ReworksLeft(capped, capped.Step("tecnica"), 2, out _));
            Assert.AreEqual(0, WorkflowStartPolicy.ReworksLeft(capped, capped.Step("tecnica"), 3, out var why));
            StringAssert.Contains(why, "has already been redone 2 times");
        }

        [TestMethod]
        public void Read_the_workflow_file_named_by_the_document()
        {
            var root = Path.Combine(Path.GetTempPath(), "wfdoc-" + System.Guid.NewGuid().ToString("N"));
            var folder = Path.Combine(root, "gara");
            Directory.CreateDirectory(folder);
            try
            {
                File.WriteAllText(Path.Combine(folder, "workflow.md"),
                    "---\nmde_type: workflow\ntitle: x\nworkflow: ./gara.workflow.json\n---\n# x\n");
                Assert.AreEqual("gara/gara.workflow.json", WorkflowDocument.JsonPathOf(root, "gara/workflow.md"));

                // La forma compatibile con OKF: le chiavi di MDE sotto mde: (sprint 2026-12-13, F1b).
                File.WriteAllText(Path.Combine(folder, "nuovo.md"),
                    "---\ntype: Workflow\ntitle: x\nmde:\n  mde_type: workflow\n  workflow: ./gara.workflow.json\n---\n# x\n");
                Assert.AreEqual("gara/gara.workflow.json", WorkflowDocument.JsonPathOf(root, "gara/nuovo.md"));

                File.WriteAllText(Path.Combine(folder, "altro.md"), "---\nmde_type: ownership\n---\n");
                var ex = Assert.ThrowsExactly<System.InvalidOperationException>(() => WorkflowDocument.JsonPathOf(root, "gara/altro.md"));
                StringAssert.Contains(ex.Message, "mde_type: workflow");
            }
            finally { Directory.Delete(root, true); }
        }

        // ---- più workflow per progetto (PW) ----

        private const string Review = @"{
  ""mde_workflow"": 4, ""title"": ""Revisione"",
  ""steps"": [ { ""id"": ""rivedi"", ""agent"": ""responsabile-tecnico"", ""title"": ""Rivedi la scheda"",
                 ""trigger"": { ""launch"": true },
                 ""inputs"": { ""codice"": ""il bando"", ""capitolato"": ""il capitolato"", ""ricerca"": ""la ricerca"", ""criterio"": ""2"" } } ]
}";

        private static void WorkflowDoc(string root, string relative, string json)
        {
            var full = Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(full));
            File.WriteAllText(full, $"---\nmde_type: workflow\ntitle: x\nworkflow: {json}\n---\n# x\n");
        }

        [TestMethod]
        public void Read_several_workflows_of_a_project()
        {
            using var project = GaraDiProva.Project(root =>
            {
                WorkflowDoc(root, "gara/workflow.md", "gara.workflow.json");
                WorkflowDoc(root, "revisione/workflow.md", "revisione.workflow.json");
                File.WriteAllText(Path.Combine(root, "revisione", "revisione.workflow.json"), Review);
            });

            var set = WorkflowDocument.LoadAll(project.Root, new[] { "gara/workflow.md", "/revisione/workflow.md" }, "responsabilita.md", out var problem);

            Assert.IsNull(problem, problem);
            CollectionAssert.AreEqual(new[] { "gara/gara.workflow.json", "revisione/revisione.workflow.json" }, set.Select(w => w.JsonPath).ToList());
            CollectionAssert.AreEqual(new[] { "gara/workflow.md", "revisione/workflow.md" }, set.Select(w => w.Document).ToList());
            Assert.AreEqual("Revisione", set[1].Descriptor.Title);
            Assert.AreEqual(0, WorkflowDocument.LoadAll(project.Root, null, "responsabilita.md", out problem).Count, "nessun workflow: elenco vuoto");
            Assert.IsNull(problem);

            // La regola di chi avvia vale su tutti: l'approvazione che sveglia il responsabile dell'offerta è nella gara.
            var found = WorkflowStartPolicy.StepFor(set, "user", "responsabile-offerta", isApproval: true);
            Assert.AreEqual("sintesi", found.Step?.Id);
            Assert.AreEqual("gara/gara.workflow.json", found.Workflow.JsonPath);
            StringAssert.Contains(WorkflowStartPolicy.NotForeseen(set, "responsabile-legale", "responsabile-tecnico"),
                "None of the project's workflows («Gara: dal bando alla decisione», «Revisione»)");
        }

        [TestMethod]
        public void Refuse_workflows_that_do_not_go_together()
        {
            using var project = GaraDiProva.Project(root =>
            {
                WorkflowDoc(root, "gara/workflow.md", "gara.workflow.json");
                WorkflowDoc(root, "gara/copia.md", "gara.workflow.json");
                WorkflowDoc(root, "bis/workflow.md", "bis.workflow.json");
                File.WriteAllText(Path.Combine(root, "bis", "bis.workflow.json"), GaraDiProva.Workflow.Replace("Gara: dal bando alla decisione", "Gara bis"));
            });
            // 09/12/2026: quello che non va con gli altri resta fuori e si dice perché; il primo resta.
            string Problem(params string[] docs)
            {
                var set = WorkflowDocument.LoadAll(project.Root, docs, "responsabilita.md", out var problem);
                CollectionAssert.AreEqual(new[] { "gara/workflow.md" }, set.Select(w => w.Document).ToList());
                return problem;
            }

            StringAssert.Contains(Problem("gara/workflow.md", "gara/workflow.md"), "is listed twice");
            StringAssert.Contains(Problem("gara/workflow.md", "gara/copia.md"), "name the same workflow 'gara/gara.workflow.json'");
            StringAssert.Contains(Problem("gara/workflow.md", "bis/workflow.md"), "'account-manager' opens a round both in «Gara: dal bando alla decisione» and in «Gara bis»");
            StringAssert.Contains(Problem("gara/workflow.md", "manca/workflow.md"), "does not exist");
        }

        /// <summary>
        /// 09/12/2026: un esempio rimasto nella forma vecchia (versione 3) fermava tutti i workflow del progetto. Ora resta
        /// fuori lui solo, con il motivo; e cancellando un documento o il suo JSON si sa quale riga togliere dall'elenco.
        /// </summary>
        [TestMethod]
        public void Keep_the_valid_workflows_when_one_has_errors_and_know_which_row_a_deleted_file_removes()
        {
            using var project = GaraDiProva.Project(root =>
            {
                WorkflowDoc(root, "citta/ciao.md", "ciao.workflow.json");
                File.WriteAllText(Path.Combine(root, "citta", "ciao.workflow.json"), Review.Replace(@"""mde_workflow"": 4", @"""mde_workflow"": 3"));
                WorkflowDoc(root, "gara/workflow.md", "gara.workflow.json");
            });
            var docs = new[] { "citta/ciao.md", "gara/workflow.md" };

            var set = WorkflowDocument.LoadAll(project.Root, docs, "responsabilita.md", out var problem);

            CollectionAssert.AreEqual(new[] { "gara/workflow.md" }, set.Select(w => w.Document).ToList(), "la gara si legge lo stesso");
            StringAssert.Contains(problem, "version 3 is no longer supported");

            var files = ProjectFiles.Disk(project.Root);
            CollectionAssert.AreEqual(new[] { "citta/ciao.md" }, WorkflowDocument.ListedFor(files, docs, "citta/ciao.md").ToList(), "il documento");
            CollectionAssert.AreEqual(new[] { "gara/workflow.md" }, WorkflowDocument.ListedFor(files, docs, "gara/gara.workflow.json").ToList(), "il suo JSON");
            Assert.AreEqual(0, WorkflowDocument.ListedFor(files, docs, "gara/capitolato.md").Count, "un altro file");
        }

        /// <summary>
        /// 09/12/2026: spostando o rinominando un documento di workflow (o una cartella), la riga dell'elenco segue il file
        /// e il «workflow:» del documento cambia solo se il JSON, visto dal documento, non è più allo stesso posto.
        /// </summary>
        [TestMethod]
        public void Follow_a_moved_or_renamed_workflow_document()
        {
            using var project = GaraDiProva.Project(root => WorkflowDoc(root, "gara/workflow.md", "gara.workflow.json"));
            var located = WorkflowDocsFollow.Locate(ProjectFiles.Disk(project.Root), new[] { "gara/workflow.md" });
            WorkflowDocFollow One(params ProjectMove[] moves) => WorkflowDocsFollow.Plan(located, moves).Single();

            var renamed = One(new ProjectMove("gara/workflow.md", "gara/gara.workflow.md", false));
            Assert.AreEqual("gara/gara.workflow.md", renamed.NewEntry);
            Assert.IsNull(renamed.NewWorkflowValue, "stessa cartella: il JSON si trova come prima");

            var moved = One(new ProjectMove("gara/workflow.md", "workflows/gara.md", false));
            Assert.AreEqual("workflows/gara.md", moved.NewEntry);
            Assert.AreEqual("../gara/gara.workflow.json", moved.NewWorkflowValue);

            var folder = One(new ProjectMove("gara", "processi/gara", true));
            Assert.AreEqual("processi/gara/workflow.md", folder.NewEntry);
            Assert.IsNull(folder.NewWorkflowValue, "cartella intera: documento e JSON insieme");

            Assert.AreEqual(0, WorkflowDocsFollow.Plan(located, new[] { new ProjectMove("altro.md", "x/altro.md", false) }).Count);

            var text = "---\nmde_type: workflow\nworkflow: gara.workflow.json\n---\n# workflow: resta\n";
            Assert.AreEqual("---\nmde_type: workflow\nworkflow: ../gara/gara.workflow.json\n---\n# workflow: resta\n",
                WorkflowDocsFollow.WithWorkflowValue(text, "../gara/gara.workflow.json"));
        }

        [TestMethod]
        public void Allow_a_for_loop_and_an_until_loop_on_the_same_step_but_not_two_of_a_kind()
        {
            // «Tre giri voluti, ciascuno approvato; se rifiutata si rifà al massimo due volte»: due cicli, uno per tipo.
            var both = ParseGaraWith(@"""restart"": ""manual"" }", @"""restart"": ""manual"", ""max"": 2 },
    { ""id"": ""giri"", ""steps"": [""tecnica""], ""times"": 3 }");
            Assert.IsTrue(both.IsValid, Issues(both));
            Assert.AreEqual(3, both.Descriptor.LoopOf("tecnica", WorkflowLoopKind.Times).Times);
            Assert.AreEqual(2, WorkflowStartPolicy.ReworksLeft(both.Descriptor, both.Descriptor.Step("tecnica"), 1, out _));

            var twice = ParseGaraWith(@"""restart"": ""manual"" }", @"""restart"": ""manual"" },
    { ""id"": ""ancora"", ""steps"": [""tecnica""], ""until"": ""approved"", ""restart"": ""auto"" }");
            Assert.IsTrue(twice.Issues.Any(i => i.Path == "loops[1].steps[0]" && i.Message.Contains("of the same kind")), Issues(twice));
        }

        [TestMethod]
        public void Write_who_starts_and_approves_each_workflow_in_the_responsibilities_section()
        {
            var json = @"{ ""mde_workflow"": 4, ""title"": ""Gara"", ""launch"": { ""by"": [""Commerciale"", ""Direzione""] },
  ""steps"": [
    { ""id"": ""cerca"", ""agent"": ""cercatore"", ""title"": ""Cerca i bandi"", ""trigger"": { ""launch"": true }, ""approval"": { ""by"": ""Direzione"" } },
    { ""id"": ""decide"", ""person"": ""Direzione"", ""title"": ""Decisione"", ""trigger"": { ""after"": [""cerca""] },
      ""task"": ""Decidi."", ""outcomes"": [ { ""id"": ""ok"", ""label"": ""Si va"" } ] } ] }";
            var wf = WorkflowParser.Parse(json).Descriptor;
            var entries = new[]
            {
                new MdExplorer.Features.Agents.OwnershipEntry { Role = "Commerciale", Responsible = "Mario Rossi", GitEmail = "mario@example.com", Agents = new[] { "cercatore" } },
                new MdExplorer.Features.Agents.OwnershipEntry { Role = "Direzione", Responsible = "Anna Bianchi", GitEmail = "anna@example.com" },
            };
            var section = WorkflowRolesSection.Render(new[] { wf }, entries, italian: true);
            // Chi avvia sta in una tabella sua, una riga per ruolo; niente testo di contorno.
            StringAssert.Contains(section, "## Chi avvia i workflow\n\n| Workflow | Ruolo | Persone |".Replace("\n", System.Environment.NewLine));
            StringAssert.Contains(section, "| Gara | Commerciale | Mario Rossi |");
            StringAssert.Contains(section, "| Gara | Direzione | Anna Bianchi |");
            Assert.IsFalse(section.Contains("> "), "nessuna nota di contorno");
            StringAssert.Contains(section, "| Cerca i bandi | `cercatore` — Commerciale (Mario Rossi) | Direzione (Anna Bianchi) |");
            StringAssert.Contains(section, "| Decisione | Direzione (Anna Bianchi) | — |");

            // Fra i marcatori si sostituisce, il resto resta, gli a capo restano quelli del documento.
            var doc = "---\r\nmde_type: ownership\r\n---\r\n| Ruolo | Responsabile | Git Email | Agenti |\r\n|---|---|---|---|\r\n";
            var once = WorkflowRolesSection.Apply(doc, section);
            Assert.IsTrue(once.StartsWith(doc));
            Assert.IsFalse(once.Replace("\r\n", "").Contains("\n"), "a capo del documento");
            var other = WorkflowRolesSection.Render(new[] { wf }, entries.Take(1).ToArray(), italian: true);
            var twice = WorkflowRolesSection.Apply(once, other);
            Assert.AreEqual(1, twice.Split(WorkflowRolesSection.Start).Length - 1);
            StringAssert.Contains(twice, "| Gara | Direzione | nessuno ha il ruolo |");
            Assert.AreEqual(doc.TrimEnd('\r', '\n') + "\r\n", WorkflowRolesSection.Apply(twice, null), "senza workflow la sezione si toglie");
            Assert.IsNull(WorkflowRolesSection.Render(System.Array.Empty<WorkflowDescriptor>(), entries, true));
        }
    }
}
