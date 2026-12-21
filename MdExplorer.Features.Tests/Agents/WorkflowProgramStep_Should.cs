using System;
using System.Collections.Generic;
using System.Linq;
using MdExplorer.Features.Agents.Workflow;
using MdExplorer.Features.Agents.Workflow.Scheduler;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MdExplorer.Features.Tests.Agents
{
    /// <summary>
    /// Lo step programma, F1 dello sprint «Lo step programma» (17/12/2026): il tipo dello step, la lettura, i controlli che
    /// lo schema non sa dire, il controllo sul progetto, il diagramma, e lo schedulatore che lo ferma finché manca F2.
    /// </summary>
    [TestClass]
    public class WorkflowProgramStep_Should
    {
        private static string Workflow(string programStep, string extraVariables = "") => @"{
  ""mde_workflow"": 4,
  ""title"": ""Estrazione"",
  ""variables"": {
    ""codice"": { ""description"": ""il codice"", ""from"": ""launch"", ""type"": ""text"" },
    ""allegati"": { ""description"": ""gli allegati"", ""from"": ""launch"", ""type"": ""files"" }" + extraVariables + @"
  },
  ""steps"": [
    " + programStep + @",
    { ""id"": ""leggi"", ""person"": ""Test Leader"", ""task"": ""Leggi i requisiti di {codice}."", ""trigger"": { ""after"": [""estrai""] },
      ""outcomes"": [ { ""id"": ""ok"", ""label"": ""Ok"" } ] }
  ]
}";

        private const string Estrai = @"{ ""id"": ""estrai"", ""title"": ""Estrai i requisiti"", ""run"": ""tools/estrai.py"",
      ""args"": [""--codice"", ""{codice}"", ""--uscita"", ""esiti/{codice}.md""], ""owner"": ""Test Leader"",
      ""trigger"": { ""launch"": true }, ""produces"": [ { ""id"": ""requisiti"", ""path"": ""esiti/requisiti.md"" } ] }";

        private static WorkflowCheckResult Parse(string json) => WorkflowParser.Parse(json);

        [TestMethod]
        public void Start_from_an_outcome_and_hand_its_files_to_a_later_step()
        {
            // Come lo descrive la skill mde-workflow: lo step programma parte anche dall'esito di una persona, e uno step
            // dopo riceve i suoi file con { "from": "<step>.<produces>" }.
            var r = Parse(@"{
  ""mde_workflow"": 4,
  ""title"": ""Estrazione"",
  ""variables"": { ""codice"": { ""description"": ""il codice"", ""from"": ""launch"", ""type"": ""text"" } },
  ""steps"": [
    { ""id"": ""prepara"", ""run"": ""tools/prepara.py"", ""owner"": ""Test Leader"", ""trigger"": { ""launch"": true } },
    { ""id"": ""scegli"", ""person"": ""Test Leader"", ""task"": ""Conferma {codice}."", ""trigger"": { ""after"": [""prepara""] },
      ""outcomes"": [ { ""id"": ""ok"", ""label"": ""Ok"" } ] },
    { ""id"": ""estrai"", ""run"": ""tools/estrai.py"", ""args"": [""{codice}""], ""owner"": ""Test Leader"",
      ""trigger"": { ""reply"": ""ok"", ""to"": ""scegli"" }, ""produces"": [ { ""id"": ""requisiti"", ""path"": ""esiti/requisiti.md"" } ] },
    { ""id"": ""leggi"", ""person"": ""Test Leader"", ""task"": ""Leggi i requisiti di {codice}."", ""trigger"": { ""after"": [""estrai""] },
      ""inputs"": { ""requisiti"": { ""from"": ""estrai.requisiti"" } }, ""outcomes"": [ { ""id"": ""fatto"", ""label"": ""Fatto"" } ] }
  ]
}");
            Assert.IsFalse(r.Issues.Any(i => i.Severity == WorkflowSeverity.Error), string.Join("\n", r.Issues));
        }

        [TestMethod]
        public void Draw_its_files_as_done_not_approved_and_keep_a_leading_star()
        {
            // Visto nel demo (17/12/2026): «*-capitolato.md» diventava un elenco puntato, e la freccia dal file di un programma
            // diceva «approvato», ma un programma non si approva.
            var wf = Parse(@"{
  ""mde_workflow"": 4,
  ""title"": ""Estrazione"",
  ""variables"": { ""codice"": { ""description"": ""il codice"", ""from"": ""launch"", ""type"": ""text"" } },
  ""steps"": [
    { ""id"": ""estrai"", ""run"": ""tools/estrai.py"", ""args"": [""{codice}""], ""owner"": ""Test Leader"",
      ""trigger"": { ""launch"": true }, ""produces"": [ { ""id"": ""requisiti"", ""path"": ""*-requisiti.md"" } ] },
    { ""id"": ""leggi"", ""person"": ""Test Leader"", ""task"": ""Leggi {codice}."", ""trigger"": { ""after"": [""estrai""] },
      ""inputs"": { ""requisiti"": { ""from"": ""estrai.requisiti"" } }, ""outcomes"": [ { ""id"": ""fatto"", ""label"": ""Fatto"" } ] }
  ]
}").Descriptor;
            var diagram = WorkflowPlantuml.Render(wf, _ => null);
            StringAssert.Contains(diagram, "file \"[[mdeview:tip{*-requisiti.md} … requisiti]]\"");
            StringAssert.Contains(diagram, "f_estrai_0 --> s_leggi : done");
        }

        private static void AssertError(WorkflowCheckResult r, string path, string fragment)
            => Assert.IsTrue(r.Issues.Any(i => i.Severity == WorkflowSeverity.Error && i.Path == path && i.Message.Contains(fragment)),
                $"atteso un errore in '{path}' con «{fragment}». Trovati:\n" + string.Join("\n", r.Issues));

        [TestMethod]
        public void Read_a_program_step()
        {
            var r = Parse(Workflow(Estrai));
            Assert.IsFalse(r.Issues.Any(i => i.Severity == WorkflowSeverity.Error), string.Join("\n", r.Issues));
            var step = r.Descriptor.Step("estrai");
            Assert.AreEqual(WorkflowStepKind.Program, step.Kind);
            Assert.IsTrue(step.IsProgram);
            Assert.IsFalse(step.IsAgent);
            Assert.IsFalse(step.IsPerson);
            Assert.IsFalse(step.RequiresApproval, "i file di un programma entrano con l'esito");
            Assert.AreEqual("tools/estrai.py", step.Run);
            CollectionAssert.AreEqual(new[] { "--codice", "{codice}", "--uscita", "esiti/{codice}.md" }, step.Args);
            Assert.AreEqual("Test Leader", step.Owner);
            Assert.AreEqual("Test Leader", step.Role);
            Assert.AreEqual(WorkflowSandbox.Strict, step.Sandbox, "isolato di partenza");
            CollectionAssert.AreEqual(new[] { "esiti/requisiti.md" }, step.Produces);
            Assert.AreEqual(WorkflowStepKind.Person, r.Descriptor.Step("leggi").Kind);
        }

        [TestMethod]
        public void Refuse_what_the_schema_cannot_say()
        {
            // Una variabile non dichiarata in un argomento.
            AssertError(Parse(Workflow(Estrai.Replace("{codice}\", \"--uscita\"", "{sigla}\", \"--uscita\""))), "steps[0].args[1]", "{sigla}");
            // Più documenti in un argomento solo.
            AssertError(Parse(Workflow(Estrai.Replace("\"{codice}\", \"--uscita\"", "\"{allegati}\", \"--uscita\""))), "steps[0].args[1]", "«files»");
            // Un'estensione che MDE non sa lanciare.
            AssertError(Parse(Workflow(Estrai.Replace("tools/estrai.py", "tools/estrai.txt"))), "steps[0].run", "'.txt'");
            // Il .cmd lo dice con il perché.
            AssertError(Parse(Workflow(Estrai.Replace("tools/estrai.py", "tools/estrai.cmd"))), "steps[0].run", "cmd");
        }

        [TestMethod]
        public void Give_no_variables_and_no_buttons()
        {
            var fromProgram = @",
    ""numero"": { ""description"": ""quanti requisiti"", ""from"": ""estrai"", ""type"": ""text"" }";
            AssertError(Parse(Workflow(Estrai, fromProgram)), "variables.numero.from", "program step");

            var reply = Workflow(Estrai).Replace(@"""trigger"": { ""after"": [""estrai""] }", @"""trigger"": { ""reply"": ""ok"", ""to"": ""estrai"" }");
            AssertError(Parse(reply), "steps[1].trigger.reply", "no buttons");

            var loop = Workflow(Estrai).Replace("\n  ]\n}", "\n  ],\n  \"loops\": [ { \"id\": \"tre\", \"steps\": [\"estrai\"], \"times\": 3 } ]\n}");
            AssertError(Parse(loop), "loops[0].steps[0]", "program step");
        }

        [TestMethod]
        public void Check_the_program_and_its_owner_in_the_project()
        {
            var wf = Parse(Workflow(Estrai)).Descriptor;
            var issues = WorkflowProjectCheck.Check(wf, _ => true, _ => null, new[] { "Responsabile" }, _ => false);
            Assert.IsTrue(issues.Any(i => i.Path == "steps[0].run" && i.Message.Contains("tools/estrai.py")), string.Join("\n", issues));
            Assert.IsTrue(issues.Any(i => i.Path == "steps[0].owner" && i.Message.Contains("Test Leader")), string.Join("\n", issues));

            var clean = WorkflowProjectCheck.Check(wf, _ => true, _ => null, new[] { "Test Leader" }, f => f == "tools/estrai.py");
            Assert.IsFalse(clean.Any(), string.Join("\n", clean));
        }

        [TestMethod]
        public void Draw_the_program_step()
        {
            var wf = Parse(Workflow(Estrai.Replace("\"owner\"", "\"sandbox\": \"off\", \"owner\""))).Descriptor;
            var diagram = WorkflowPlantuml.Render(wf, _ => null);
            StringAssert.Contains(diagram, "<<program>>");
            StringAssert.Contains(diagram, "<&terminal> <font:monospaced>tools/estrai.py</font>");
            StringAssert.Contains(diagram, "<&person> Test Leader");
            StringAssert.Contains(diagram, "not isolated");

            var map = WorkflowPlantuml.RenderMap(wf);
            StringAssert.Contains(map, "<<program>>");
            StringAssert.Contains(map, "tools/estrai.py");
        }

        private static RoundState NewRound(Dictionary<string, string> values) => new()
        {
            Header = new RoundHeader { Id = "2026-12-17-estrazione-abc123", Workflow = "estrazione.workflow.json", StartedAt = DateTime.UtcNow, Values = values },
        };

        [TestMethod]
        public void Ask_its_owner_with_the_arguments_filled_in()
        {
            var wf = Parse(Workflow(Estrai)).Descriptor;
            var action = WorkflowScheduler.Decide(wf, NewRound(new Dictionary<string, string> { ["codice"] = "X 1 & y" }), (WorkflowStep _) => true)
                .Single(a => a.Step.Id == "estrai");
            Assert.AreEqual(SchedulerActionKind.Ask, action.Kind, action.Reason);
            CollectionAssert.AreEqual(new[] { "--codice", "X 1 & y", "--uscita", "esiti/X 1 & y.md" }, action.Args.ToArray(), "un argomento per voce, il valore intero");
            CollectionAssert.AreEqual(new[] { "requisiti" }, action.Outputs.Select(o => o.Id).ToArray());
        }

        [TestMethod]
        public void Stop_when_a_variable_of_the_arguments_is_missing()
        {
            var wf = Parse(Workflow(Estrai)).Descriptor;
            var action = WorkflowScheduler.Decide(wf, NewRound(new Dictionary<string, string>()), (WorkflowStep _) => true).Single(a => a.Step.Id == "estrai");
            Assert.AreEqual(SchedulerActionKind.Blocked, action.Kind);
            CollectionAssert.AreEqual(new[] { "codice" }, action.Missing.ToArray());
        }

        [TestMethod]
        public void Close_on_done_without_approval_and_restart_after_a_failure()
        {
            var wf = Parse(Workflow(Estrai)).Descriptor;
            var round = NewRound(new Dictionary<string, string> { ["codice"] = "X" });
            var step = wf.Step("estrai");
            void Add(string type, int attempt = 1) => (round.Steps.TryGetValue("estrai", out var r) ? r : round.Steps["estrai"] = new StepRecord { Step = "estrai" })
                .Events.Add(new RoundEvent { Type = type, At = DateTime.UtcNow, By = "io@test.local", Attempt = attempt, Files = type == RoundEventType.Done ? new List<string> { "esiti/requisiti.md" } : null });
            Add(RoundEventType.Asked);
            Add(RoundEventType.Started);
            Add(RoundEventType.Failed);
            var retry = WorkflowScheduler.Retry(wf, round, step);
            Assert.AreEqual(SchedulerActionKind.Ask, retry.Kind, "torna da avviare");
            Assert.AreEqual(2, retry.Attempt);
            Add(RoundEventType.Asked, 2);
            Add(RoundEventType.Started, 2);
            Add(RoundEventType.Done, 2);
            var view = WorkflowScheduler.View(wf, round, step);
            Assert.AreEqual(StepStatus.Finished, view.Status, "completato senza approvazione");
            CollectionAssert.AreEqual(new[] { "esiti/requisiti.md" }, view.ApprovedFiles.ToArray(), "i suoi file valgono per chi viene dopo");
        }

        [TestMethod]
        public void Count_and_rename_the_variables_of_the_arguments()
        {
            var json = Workflow(Estrai);
            var wf = Parse(json).Descriptor;
            var uses = WorkflowVariableEdit.Uses(wf, "codice").Where(u => u.Step == "estrai").ToList();
            CollectionAssert.AreEqual(new[] { "2", "4" }, uses.Where(u => u.Kind == WorkflowVariableUse.Argument).Select(u => u.Detail).ToArray());

            var root = System.Text.Json.Nodes.JsonNode.Parse(json)!.AsObject();
            WorkflowVariableEdit.Rename(root, wf, "codice", "sigla");
            var renamed = Parse(root.ToJsonString()).Descriptor;
            CollectionAssert.AreEqual(new[] { "--codice", "{sigla}", "--uscita", "esiti/{sigla}.md" }, renamed.Step("estrai").Args);
        }
    }
}
