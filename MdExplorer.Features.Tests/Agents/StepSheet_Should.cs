using System;
using System.Collections.Generic;
using System.Linq;
using MdExplorer.Features.Agents;
using MdExplorer.Features.Agents.Workflow;
using MdExplorer.Features.Agents.Workflow.Scheduler;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MdExplorer.Features.Tests.Agents
{
    /// <summary>La scheda del passo per chi ne risponde («Il passo in vista», F1), sul workflow della gara.</summary>
    [TestClass]
    public class StepSheet_Should
    {
        private static readonly DateTime T0 = new(2026, 12, 11, 9, 0, 0, DateTimeKind.Utc);
        private int _tick;

        private static readonly OwnershipEntry[] Ownership =
        {
            new() { Role = "Responsabile tecnico", Responsible = "Mario Rossi", GitEmail = "mario.rossi@example.com", Agents = new[] { "responsabile-tecnico" } },
            new() { Role = "Responsabile offerta", Responsible = "Anna Bianchi", GitEmail = "anna.bianchi@example.com", Agents = new[] { "responsabile-offerta" } },
        };

        private void Add(RoundState round, string step, string agent, string type, string reply = null,
            Dictionary<string, string> values = null, List<string> files = null, string commit = null)
        {
            if (!round.Steps.TryGetValue(step, out var record))
                round.Steps[step] = record = new StepRecord { Step = step, Agent = agent };
            record.Events.Add(new RoundEvent
            {
                Type = type, At = T0.AddMinutes(++_tick), By = "io@test.local", Round = 1, Attempt = 1,
                Reply = reply, Values = values, Files = files, Commit = commit,
            });
        }

        private RoundState RoundStarted()
        {
            var round = new RoundState { Header = new RoundHeader { Id = "2026-12-11-gara-abc123", Workflow = "gara/gara.workflow.json", StartedAt = T0 } };
            Add(round, "ricerca", "account-manager", RoundEventType.Started);
            Add(round, "ricerca", "account-manager", RoundEventType.Delivered, files: new() { "gara/ricerche/ricerca-2027-03-08.md" });
            Add(round, "ricerca", "account-manager", RoundEventType.Approved);
            Add(round, "ricerca", "account-manager", RoundEventType.Replied, reply: "avvia-giro", values: new()
            {
                ["codice"] = "NC-1", ["capitolato"] = "gara/documenti/NC-1-capitolato.md", ["ricerca"] = "gara/ricerche/ricerca-2027-03-08.md",
            });
            return round;
        }

        private void Approve(RoundState round, string step, string agent, string file, string commit)
        {
            Add(round, step, agent, RoundEventType.Held);
            Add(round, step, agent, RoundEventType.Started);
            Add(round, step, agent, RoundEventType.Delivered, files: new() { file }, commit: commit);
            Add(round, step, agent, RoundEventType.Approved);
        }

        [TestMethod]
        public void Say_who_passes_the_work_where_each_input_comes_from_and_who_uses_the_delivery()
        {
            var wf = GaraDiProva.Bound();
            var round = RoundStarted();
            Add(round, "tecnica", "responsabile-tecnico", RoundEventType.Held);

            var sheet = StepSheets.Of(wf, WorkflowScheduler.Resume(wf, round, wf.Step("tecnica")), Ownership, round, "MARIO.ROSSI@example.com");

            Assert.AreEqual("Scheda tecnica", sheet.Label);
            Assert.AreEqual("io@test.local", sheet.PressedBy.Email, "chi ha premuto il pulsante, dal registro del giro");
            Assert.IsTrue(sheet.Approval.People.Single().Me, "chi guarda è chi approva");
            Assert.IsTrue(sheet.Reads.Count > 0, "i documenti che il lavoro legge sempre");
            Assert.AreEqual("Cerca i bandi", sheet.From.Single().Label, "il lavoro lo passa il passo del pulsante");
            Assert.AreEqual("account-manager", sheet.From.Single().Who);
            Assert.IsNotNull(sheet.Button, "parte da un pulsante: si dice quale");
            Assert.IsFalse(sheet.Button.Contains("{codice}"), "con i valori con cui è stato premuto, non i segnaposto: " + sheet.Button);
            Assert.IsNull(sheet.Blocked);

            var criterio = sheet.Inputs.Single(i => i.Id == "criterio");
            Assert.AreEqual("text", criterio.Kind);
            Assert.AreEqual("2 — competenza", criterio.Value);
            Assert.AreEqual(0, criterio.Variables.Count, "scritto fisso nel workflow");

            var fromButton = sheet.Inputs.Where(i => i.Variables.Any()).ToList();
            Assert.IsTrue(fromButton.Count > 0, "gli ingressi che vengono da una variabile del giro dicono da dove");
            foreach (var v in fromButton.SelectMany(i => i.Variables))
            {
                Assert.AreEqual("button", v.Origin, v.Name);
                Assert.AreEqual("Cerca i bandi", v.StepLabel, v.Name);
            }
            Assert.IsTrue(fromButton.All(i => i.Value != null), "con il valore di questo giro");

            var scheda = sheet.Deliveries.Single(d => d.Id == "scheda");
            Assert.AreEqual("Sintesi per decidere", scheda.UsedBy.Single().Label, "la consegna la riceve la sintesi");
            Assert.AreEqual("responsabile-offerta", scheda.UsedBy.Single().Who);
            Assert.AreEqual("schede", scheda.UsedBy.Single().Input, "e in quale parametro");

            Assert.AreEqual("Responsabile tecnico", sheet.Approval.Role);
            Assert.IsFalse(sheet.Approval.ByWorkflow);
            Assert.AreEqual("mario.rossi@example.com", sheet.Approval.People.Single().Email);
        }

        [TestMethod]
        public void List_the_approved_files_with_their_step_and_commit()
        {
            var wf = GaraDiProva.Bound();
            var round = RoundStarted();
            Approve(round, "tecnica", "responsabile-tecnico", "gara/schede/tecnica.md", "aaa1111");
            Approve(round, "contratto", "responsabile-legale", "gara/schede/contrattuale.md", "bbb2222");
            Approve(round, "delivery", "responsabile-delivery", "gara/schede/delivery.md", "ccc3333");
            Add(round, "sintesi", "responsabile-offerta", RoundEventType.Held);

            var sheet = StepSheets.Of(wf, WorkflowScheduler.Resume(wf, round, wf.Step("sintesi")), Ownership);

            CollectionAssert.AreEqual(new[] { "Scheda tecnica", "Scheda contrattuale", "Scheda di delivery" }, sheet.From.Select(f => f.Label).ToList());
            Assert.IsFalse(sheet.AnyOfFrom, "le aspetta tutte e tre");
            var schede = sheet.Inputs.Single(i => i.Id == "schede");
            Assert.AreEqual("files", schede.Kind);
            CollectionAssert.AreEqual(new[] { "gara/schede/tecnica.md", "gara/schede/contrattuale.md", "gara/schede/delivery.md" },
                schede.Files.Select(f => f.Path).ToList());
            Assert.AreEqual("Scheda tecnica", schede.Files[0].StepLabel);
            Assert.AreEqual("aaa1111", schede.Files[0].Commit);

            var sintesi = sheet.Deliveries.Single(d => d.Id == "sintesi");
            Assert.AreEqual("Decidi se partecipare", sintesi.UsedBy.Single().Label);
            Assert.IsTrue(sintesi.UsedBy.Single().Person, "la riceve una persona");
            Assert.AreEqual("Account manager", sintesi.UsedBy.Single().Who);
        }

        [TestMethod]
        public void Name_the_role_the_workflow_gives_the_approval_to()
        {
            var wf = GaraDiProva.Bound(GaraDiProva.Workflow.Replace(
                @"""title"": ""Scheda tecnica"",", @"""title"": ""Scheda tecnica"", ""approval"": { ""by"": ""Responsabile offerta"" },"));
            var round = RoundStarted();
            Add(round, "tecnica", "responsabile-tecnico", RoundEventType.Held);

            var sheet = StepSheets.Of(wf, WorkflowScheduler.Resume(wf, round, wf.Step("tecnica")), Ownership);

            Assert.IsTrue(sheet.Approval.ByWorkflow);
            Assert.AreEqual("Responsabile offerta", sheet.Approval.Role);
            Assert.AreEqual("Anna Bianchi", sheet.Approval.People.Single().Name);
        }
    }
}
