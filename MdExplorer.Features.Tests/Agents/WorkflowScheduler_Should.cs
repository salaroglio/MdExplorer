using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MdExplorer.Features.Agents.Workflow;
using MdExplorer.Features.Agents.Workflow.Scheduler;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MdExplorer.Features.Tests.Agents
{
    /// <summary>
    /// Lo schedulatore distribuito (S2): una funzione pura che, dati workflow, giro e «quali agenti sono miei», dice che
    /// cosa fare. Gli scenari seguono un giro della gara; i «computer» sono chiamate con un <c>isMine</c> diverso: ognuno
    /// decide solo per i propri agenti, leggendo gli stessi fatti.
    /// </summary>
    [TestClass]
    public class WorkflowScheduler_Should
    {
        private const string Gara = GaraDiProva.Plain;

        private static readonly DateTime T0 = new(2026, 10, 6, 9, 0, 0, DateTimeKind.Utc);
        private int _tick;

        /// <summary>Il workflow unito alle schede della gara, più quelle che il test aggiunge.</summary>
        private static WorkflowDescriptor Parse(string json, WorkflowCardSet cards = null) => GaraDiProva.Bound(json, cards);

        private static Func<string, bool> Pc(string agent) => a => a == agent;
        private static readonly Func<string, bool> Everyone = _ => true;

        private RoundState NewRound() => new() { Header = new RoundHeader { Id = "2026-10-06-gara-abc123", Workflow = "gara/gara.workflow.json", StartedAt = T0 } };

        private void Add(RoundState round, string step, string agent, string type, int roundNo = 1, int attempt = 1,
            string note = null, string reply = null, Dictionary<string, string> values = null, List<string> files = null, string commit = null)
        {
            if (!round.Steps.TryGetValue(step, out var record))
                round.Steps[step] = record = new StepRecord { Step = step, Agent = agent };
            record.Events.Add(new RoundEvent
            {
                Type = type, At = T0.AddMinutes(++_tick), By = "io@test.local", Round = roundNo, Attempt = attempt,
                Note = note, Reply = reply, Values = values, Files = files, Commit = commit,
            });
        }

        /// <summary>La ricerca fatta e approvata, e la persona che preme «Avvia il giro» sul bando NC-1.</summary>
        private RoundState RoundStarted()
        {
            var round = NewRound();
            Add(round, "ricerca", "account-manager", RoundEventType.Started);
            Add(round, "ricerca", "account-manager", RoundEventType.Delivered, files: new() { "gara/ricerche/ricerca-2027-03-08.md" });
            Add(round, "ricerca", "account-manager", RoundEventType.Approved);
            Add(round, "ricerca", "account-manager", RoundEventType.Replied, reply: "avvia-giro", values: new() { ["codice"] = "NC-1", ["capitolato"] = "gara/documenti/NC-1-capitolato.md", ["ricerca"] = "gara/ricerche/ricerca-2027-03-08.md" });
            return round;
        }

        private void Approve(RoundState round, string step, string agent, string file, int roundNo = 1, int attempt = 1)
        {
            if (attempt == 1) Add(round, step, agent, RoundEventType.Held, roundNo, attempt);
            Add(round, step, agent, RoundEventType.Started, roundNo, attempt);
            Add(round, step, agent, RoundEventType.Delivered, roundNo, attempt, files: new() { file });
            Add(round, step, agent, RoundEventType.Approved, roundNo, attempt);
        }

        [TestMethod]
        public void Wait_for_the_persons_choice_before_starting_anything()
        {
            var wf = Parse(Gara);
            var round = NewRound();
            Add(round, "ricerca", "account-manager", RoundEventType.Started);
            Add(round, "ricerca", "account-manager", RoundEventType.Delivered, files: new() { "gara/ricerche/r.md" });
            Add(round, "ricerca", "account-manager", RoundEventType.Approved);

            Assert.AreEqual(0, WorkflowScheduler.Decide(wf, round, Everyone).Count, "senza il pulsante non parte niente");
            Assert.AreEqual(StepStatus.Finished, WorkflowScheduler.View(wf, round, wf.Step("ricerca")).Status);
        }

        /// <summary>17/12/2026: uno step mai scritto si riprende solo se è aperto («il primo disponibile»).</summary>
        [TestMethod]
        public void Resume_a_step_not_in_the_ledger_only_when_it_is_open()
        {
            var wf = Parse(Gara);
            var round = RoundStarted();
            var step = wf.Step("tecnica");
            Assert.ThrowsExactly<InvalidOperationException>(() => WorkflowScheduler.Resume(wf, round, step), "non è «da avviare» nel registro");
            var open = WorkflowScheduler.Resume(wf, round, step, open: true);
            Assert.AreEqual(SchedulerActionKind.Hold, open.Kind);
            Assert.AreEqual("Scrivi la scheda tecnica sul bando NC-1.", open.Brief);
        }

        [TestMethod]
        public void Let_each_computer_decide_only_for_its_own_agents()
        {
            var wf = Parse(Gara);
            var round = RoundStarted();

            var onTechnical = WorkflowScheduler.Decide(wf, round, Pc("responsabile-tecnico"));
            Assert.AreEqual(1, onTechnical.Count);
            Assert.AreEqual(SchedulerActionKind.Hold, onTechnical[0].Kind, "ask-owner: aspetta il responsabile");
            Assert.AreEqual("tecnica", onTechnical[0].Step.Id);
            Assert.AreEqual("Scrivi la scheda tecnica sul bando NC-1.", onTechnical[0].Brief, "il valore del pulsante arriva nel brief");

            Assert.AreEqual(0, WorkflowScheduler.Decide(wf, round, Pc("account-manager")).Count, "il computer dell'account manager non decide per il tecnico");
            Assert.AreEqual(3, WorkflowScheduler.Decide(wf, round, Everyone).Count, "un computer di cui sono tutti: tre «da avviare»");
        }

        [TestMethod]
        public void Repeat_the_same_answer_until_the_action_is_recorded()
        {
            var wf = Parse(Gara);
            var round = RoundStarted();

            var first = WorkflowScheduler.Decide(wf, round, Pc("responsabile-tecnico"));
            var again = WorkflowScheduler.Decide(wf, round, Pc("responsabile-tecnico"));
            Assert.AreEqual(first.Single().ToString(), again.Single().ToString(), "funzione pura: stesso stato, stessa azione");

            Add(round, "tecnica", "responsabile-tecnico", RoundEventType.Held);
            Assert.AreEqual(0, WorkflowScheduler.Decide(wf, round, Pc("responsabile-tecnico")).Count, "registrato «da avviare»: non si ripete");
            Assert.AreEqual(StepStatus.Held, WorkflowScheduler.View(wf, round, wf.Step("tecnica")).Status);
        }

        [TestMethod]
        public void Start_the_summary_only_when_all_three_sheets_are_approved_with_their_files()
        {
            var wf = Parse(Gara);
            var round = RoundStarted();
            Approve(round, "tecnica", "responsabile-tecnico", "gara/schede/tecnica.md");
            Approve(round, "contratto", "responsabile-legale", "gara/schede/contrattuale.md");

            Assert.AreEqual(0, WorkflowScheduler.Decide(wf, round, Pc("responsabile-offerta")).Count, "due su tre: la sintesi aspetta");

            Add(round, "delivery", "responsabile-delivery", RoundEventType.Held);
            Add(round, "delivery", "responsabile-delivery", RoundEventType.Started);
            Add(round, "delivery", "responsabile-delivery", RoundEventType.Delivered, files: new() { "gara/schede/delivery.md" });
            Assert.AreEqual(0, WorkflowScheduler.Decide(wf, round, Pc("responsabile-offerta")).Count, "consegnata non è approvata");

            Add(round, "delivery", "responsabile-delivery", RoundEventType.Approved);
            var summary = WorkflowScheduler.Decide(wf, round, Pc("responsabile-offerta")).Single();
            Assert.AreEqual(SchedulerActionKind.Hold, summary.Kind, "la avvia il responsabile del suo agente");
            Assert.AreEqual("Scrivi la sintesi sul bando NC-1.", summary.Brief);
            CollectionAssert.AreEqual(new[] { "gara/schede/tecnica.md", "gara/schede/contrattuale.md", "gara/schede/delivery.md" },
                Files(summary, "schede"), "riceve i file approvati delle uscite che il workflow gli collega");
        }

        [TestMethod]
        public void Leave_a_rejected_sheet_to_the_person_when_the_loop_restarts_manually()
        {
            var wf = Parse(Gara);
            var round = RoundStarted();
            Add(round, "tecnica", "responsabile-tecnico", RoundEventType.Held);
            Add(round, "tecnica", "responsabile-tecnico", RoundEventType.Started);
            Add(round, "tecnica", "responsabile-tecnico", RoundEventType.Delivered, files: new() { "gara/schede/tecnica.md" });
            Add(round, "tecnica", "responsabile-tecnico", RoundEventType.Rejected, note: "manca il RPO");

            Assert.AreEqual(StepStatus.Rejected, WorkflowScheduler.View(wf, round, wf.Step("tecnica")).Status);
            Assert.AreEqual(0, WorkflowScheduler.Decide(wf, round, Pc("responsabile-tecnico")).Count, "restart: manual → aspetta «Fai ripartire»");
        }

        [TestMethod]
        public void Restart_a_rejected_sheet_by_itself_up_to_the_max_when_the_author_says_so()
        {
            var wf = Parse(Gara.Replace(@"""until"": ""approved"", ""restart"": ""manual""", @"""until"": ""approved"", ""restart"": ""auto"", ""max"": 1"));
            var round = RoundStarted();
            Add(round, "tecnica", "responsabile-tecnico", RoundEventType.Held);
            Add(round, "tecnica", "responsabile-tecnico", RoundEventType.Started);
            Add(round, "tecnica", "responsabile-tecnico", RoundEventType.Delivered, files: new() { "gara/schede/tecnica.md" });
            Add(round, "tecnica", "responsabile-tecnico", RoundEventType.Rejected, note: "manca il RPO");

            var rework = WorkflowScheduler.Decide(wf, round, Pc("responsabile-tecnico")).Single();
            Assert.AreEqual(SchedulerActionKind.Start, rework.Kind, "restart: auto → riparte da solo, anche se lo step è ask-owner");
            Assert.AreEqual(2, rework.Attempt);
            Assert.AreEqual("manca il RPO", rework.ReworkNote, "l'agente riceve il motivo");

            Add(round, "tecnica", "responsabile-tecnico", RoundEventType.Started, attempt: 2);
            Add(round, "tecnica", "responsabile-tecnico", RoundEventType.Delivered, attempt: 2, files: new() { "gara/schede/tecnica.md" });
            Add(round, "tecnica", "responsabile-tecnico", RoundEventType.Rejected, attempt: 2, note: "ancora no");

            var stop = WorkflowScheduler.Decide(wf, round, Pc("responsabile-tecnico")).Single();
            Assert.AreEqual(SchedulerActionKind.Blocked, stop.Kind, "max 1: rifatto una volta, al secondo rifiuto si ferma");
            StringAssert.Contains(stop.Reason, "the most the loop «rifacimento» allows");
        }

        [TestMethod]
        public void Run_the_rounds_of_a_for_loop_and_go_on_after_the_last()
        {
            var wf = Parse(@"{ ""mde_workflow"": 4, ""title"": ""Revisione"",
              ""steps"": [
                { ""id"": ""bozza"", ""agent"": ""scrittore"", ""trigger"": { ""launch"": true } },
                { ""id"": ""revisione"", ""agent"": ""revisore"", ""trigger"": { ""after"": [""bozza""] },
                  ""brief"": ""Rivedi la bozza."" },
                { ""id"": ""pubblica"", ""agent"": ""editore"", ""trigger"": { ""after"": [""revisione""] }, ""brief"": ""Pubblica."" } ],
              ""loops"": [ { ""id"": ""giri"", ""steps"": [""revisione""], ""times"": 3 } ] }",
                new WorkflowCardSet().Job("scrittore", "bozza", "doc/b.md").Job("revisore", "rivedi", "doc/r.md").Job("editore", "pubblica"));
            var round = NewRound();
            Approve(round, "bozza", "scrittore", "doc/b.md");

            Assert.AreEqual(1, WorkflowScheduler.Decide(wf, round, Everyone).Single(a => a.Step.Id == "revisione").Round);
            for (var r = 1; r <= 3; r++)
            {
                Add(round, "revisione", "revisore", RoundEventType.Started, roundNo: r);
                Add(round, "revisione", "revisore", RoundEventType.Delivered, roundNo: r, files: new() { "doc/r.md" });
                Add(round, "revisione", "revisore", RoundEventType.Approved, roundNo: r);
                var next = WorkflowScheduler.Decide(wf, round, Everyone).Single();
                if (r < 3)
                {
                    Assert.AreEqual("revisione", next.Step.Id, $"giro {r} approvato: parte il giro {r + 1}");
                    Assert.AreEqual(r + 1, next.Round);
                }
                else
                {
                    Assert.AreEqual("pubblica", next.Step.Id, "dopo il terzo giro si va avanti");
                    Assert.AreEqual(StepStatus.Finished, WorkflowScheduler.View(wf, round, wf.Step("revisione")).Status);
                }
            }
        }

        [TestMethod]
        public void Start_on_the_first_finished_step_when_waiting_for_any()
        {
            var wf = Parse(Gara.Replace(@"""after"": [""tecnica"", ""contratto"", ""delivery""] }", @"""after"": [""tecnica"", ""contratto"", ""delivery""], ""wait"": ""any"" }"));
            var round = RoundStarted();
            Approve(round, "contratto", "responsabile-legale", "gara/schede/contrattuale.md");

            var summary = WorkflowScheduler.Decide(wf, round, Pc("responsabile-offerta")).Single();
            Assert.AreEqual("sintesi", summary.Step.Id);
            CollectionAssert.AreEqual(new[] { "gara/schede/contrattuale.md" }, Files(summary, "schede"), "«al primo»: gli altri non ci sono, ed è voluto");
        }

        [TestMethod]
        public void Keep_waiting_when_an_owner_declines_and_say_why_a_variable_is_missing()
        {
            var wf = Parse(Gara);
            var round = RoundStarted();
            Approve(round, "tecnica", "responsabile-tecnico", "gara/schede/tecnica.md");
            Approve(round, "delivery", "responsabile-delivery", "gara/schede/delivery.md");
            Add(round, "contratto", "responsabile-legale", RoundEventType.Held);
            Add(round, "contratto", "responsabile-legale", RoundEventType.Declined, note: "lo fa lo studio esterno");

            Assert.AreEqual(StepStatus.Declined, WorkflowScheduler.View(wf, round, wf.Step("contratto")).Status);
            Assert.AreEqual(0, WorkflowScheduler.Decide(wf, round, Everyone).Count, "«tutti»: senza la contrattuale la sintesi non parte");

            var noValue = NewRound();
            Add(noValue, "ricerca", "account-manager", RoundEventType.Replied, reply: "avvia-giro", values: new() { ["altro"] = "x" });
            var blocked = WorkflowScheduler.Decide(wf, noValue, Pc("responsabile-tecnico")).Single();
            Assert.AreEqual(SchedulerActionKind.Blocked, blocked.Kind);
            StringAssert.Contains(blocked.Reason, "is missing the value of {codice}");
        }

        // ---- passi facoltativi (R7 della valutazione del 07/11) ----

        private static string OptionalContract(string json) => json.Replace(
            @"""trigger"": { ""reply"": ""avvia-giro"", ""to"": ""ricerca"" },",
            @"""trigger"": { ""reply"": ""avvia-giro"", ""to"": ""ricerca"" }, ""optional"": true,");

        [TestMethod]
        public void Go_on_without_an_optional_step_that_its_owner_skipped()
        {
            var wf = Parse(OptionalContract(Gara));
            Assert.IsTrue(wf.Step("contratto").Optional);
            var round = RoundStarted();
            Approve(round, "tecnica", "responsabile-tecnico", "gara/schede/tecnica.md");
            Approve(round, "delivery", "responsabile-delivery", "gara/schede/delivery.md");
            Add(round, "contratto", "responsabile-legale", RoundEventType.Held);
            Add(round, "contratto", "responsabile-legale", RoundEventType.Declined, note: "lo fa lo studio esterno");

            var summary = WorkflowScheduler.Decide(wf, round, Pc("responsabile-offerta")).Single();
            Assert.AreEqual(SchedulerActionKind.Hold, summary.Kind, "facoltativo e scartato: la sintesi può partire");
            CollectionAssert.AreEqual(new[] { "gara/schede/tecnica.md", "gara/schede/delivery.md" }, Files(summary, "schede"), "senza la scheda scartata");
            Assert.IsFalse(WorkflowScheduler.IsStopped(wf, round, WorkflowScheduler.Views(wf, round)));
        }

        [TestMethod]
        public void Not_go_on_when_an_optional_step_fails()
        {
            var wf = Parse(OptionalContract(Gara));
            var round = RoundStarted();
            Approve(round, "tecnica", "responsabile-tecnico", "gara/schede/tecnica.md");
            Approve(round, "delivery", "responsabile-delivery", "gara/schede/delivery.md");
            Add(round, "contratto", "responsabile-legale", RoundEventType.Held);
            Add(round, "contratto", "responsabile-legale", RoundEventType.Started);
            Add(round, "contratto", "responsabile-legale", RoundEventType.Failed, note: "provider in errore");

            Assert.AreEqual(0, WorkflowScheduler.Decide(wf, round, Everyone).Count, "un errore si guarda, non si salta");
            Assert.IsTrue(WorkflowScheduler.IsStopped(wf, round, WorkflowScheduler.Views(wf, round)));
        }

        [TestMethod]
        public void Say_why_a_step_cannot_start_when_its_only_source_was_skipped()
        {
            var wf = Parse(OptionalContract(Gara).Replace(@"""from"": [""tecnica.scheda"", ""contratto.scheda"", ""delivery.scheda""]", @"""from"": [""contratto.scheda""]"));
            var round = RoundStarted();
            Approve(round, "tecnica", "responsabile-tecnico", "gara/schede/tecnica.md");
            Approve(round, "delivery", "responsabile-delivery", "gara/schede/delivery.md");
            Add(round, "contratto", "responsabile-legale", RoundEventType.Held);
            Add(round, "contratto", "responsabile-legale", RoundEventType.Declined, note: "no");

            var blocked = WorkflowScheduler.Decide(wf, round, Pc("responsabile-offerta")).Single();
            Assert.AreEqual(SchedulerActionKind.Blocked, blocked.Kind);
            StringAssert.Contains(blocked.Reason, "was skipped");
        }

        // ---- il registro su disco ----

        [TestMethod]
        public void Write_one_file_per_step_and_read_the_round_back()
        {
            var root = Path.Combine(Path.GetTempPath(), "giri-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                var id = RoundLedger.NewRoundId("gara/gara.workflow.json", T0, new Random(1));
                StringAssert.StartsWith(id, "2026-10-06-gara-");
                RoundLedger.Open(root, new RoundHeader { Id = id, Workflow = "gara/gara.workflow.json", StartedAt = T0, StartedBy = "am@test.local" });
                Assert.ThrowsExactly<InvalidOperationException>(() => RoundLedger.Open(root, new RoundHeader { Id = id }), "un giro non si riapre");

                RoundLedger.Append(root, id, "ricerca", "account-manager", new RoundEvent { Type = RoundEventType.Started, At = T0 });
                RoundLedger.Append(root, id, "ricerca", "account-manager", new RoundEvent
                {
                    Type = RoundEventType.Replied, At = T0.AddMinutes(1), Reply = "avvia-giro", Values = new() { ["codice"] = "NC-1", ["capitolato"] = "gara/documenti/NC-1-capitolato.md", ["ricerca"] = "gara/ricerche/ricerca-2027-03-08.md" },
                });
                RoundLedger.Append(root, id, "tecnica", "responsabile-tecnico", new RoundEvent { Type = RoundEventType.Held, At = T0.AddMinutes(2) });

                var files = Directory.GetFiles(RoundLedger.RoundFolder(root, id)).Select(Path.GetFileName).OrderBy(f => f).ToList();
                CollectionAssert.AreEqual(new[] { "giro.json", "ricerca.json", "tecnica.json" }, files, "un file per step: un solo scrittore ciascuno");

                var round = RoundLedger.Load(root, id);
                Assert.AreEqual(2, round.Record("ricerca").Events.Count);
                Assert.AreEqual("NC-1", round.Variables["codice"]);
                CollectionAssert.AreEqual(new[] { id }, RoundLedger.RoundIds(root).ToList());

                var tecnica = Path.Combine(RoundLedger.RoundFolder(root, id), "tecnica.json");
                File.WriteAllText(tecnica, File.ReadAllText(tecnica).Replace("\"held\"", "\"in-attesa\""));
                var ex = Assert.ThrowsExactly<InvalidDataException>(() => RoundLedger.Load(root, id));
                StringAssert.Contains(ex.Message, "'in-attesa' is not a step event");

                File.WriteAllText(tecnica, File.ReadAllText(tecnica).Replace("\"in-attesa\"", "\"held\"").Replace("\"step\"", "\"colore\": \"blu\", \"step\""));
                ex = Assert.ThrowsExactly<InvalidDataException>(() => RoundLedger.Load(root, id));
                StringAssert.Contains(ex.Message, "tecnica.json");
            }
            finally { Directory.Delete(root, true); }
        }

        /// <summary>17/12/2026: le prese di due email che differiscono per «.» e «-» non si scontrano.</summary>
        [TestMethod]
        public void Keep_apart_the_claims_of_two_similar_emails()
        {
            var root = Path.Combine(Path.GetTempPath(), "giri-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                var id = RoundLedger.NewRoundId("gara/gara.workflow.json", T0, new Random(2));
                RoundLedger.Open(root, new RoundHeader { Id = id, Workflow = "gara/gara.workflow.json", StartedAt = T0, StartedBy = "am@test.local" });
                Assert.AreNotEqual(RoundLedger.ClaimFile("tecnica", "mario.rossi@x.it"), RoundLedger.ClaimFile("tecnica", "mario-rossi@x.it"));
                Assert.AreEqual(RoundLedger.ClaimFile("tecnica", "Mario.Rossi@x.it"), RoundLedger.ClaimFile("tecnica", "mario.rossi@x.it"), "l'email non conta le maiuscole");
                var first = RoundLedger.Claim(root, id, new RoundClaim { Step = "tecnica", By = "mario.rossi@x.it", At = T0 });
                var second = RoundLedger.Claim(root, id, new RoundClaim { Step = "tecnica", By = "mario-rossi@x.it", At = T0 });
                Assert.AreEqual("mario-rossi@x.it", second.By, "la seconda è sua, non quella dell'altro");
                Assert.AreEqual("mario.rossi@x.it", RoundLedger.Claim(root, id, new RoundClaim { Step = "tecnica", By = "mario.rossi@x.it", At = T0.AddHours(1) }).By);
                CollectionAssert.AreEquivalent(new[] { "mario.rossi@x.it", "mario-rossi@x.it" }, RoundLedger.Load(root, id).Claims.Select(c => c.By).ToList());
                Assert.AreNotEqual(first.File, second.File);
            }
            finally { Directory.Delete(root, true); }
        }

        [TestMethod]
        public void Refuse_to_write_into_a_round_that_was_never_opened()
        {
            var root = Path.Combine(Path.GetTempPath(), "giri-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                var ex = Assert.ThrowsExactly<InvalidOperationException>(() =>
                    RoundLedger.Append(root, "2026-10-06-gara-000000", "tecnica", "t", new RoundEvent { Type = RoundEventType.Held, At = T0 }));
                StringAssert.Contains(ex.Message, "must be opened before");
            }
            finally { Directory.Delete(root, true); }
        }

        [TestMethod]
        public void Coordinate_two_computers_through_their_copies_without_writing_the_same_file()
        {
            // Due cloni del progetto: quello di Anna (account manager) e quello di Marco (tecnico). «git pull» = copiare i
            // file dell'altro; se nessuno scrive un file dell'altro, il pull non ha mai conflitti.
            var wf = Parse(Gara);
            var anna = Path.Combine(Path.GetTempPath(), "anna-" + Guid.NewGuid().ToString("N"));
            var marco = Path.Combine(Path.GetTempPath(), "marco-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(anna); Directory.CreateDirectory(marco);
            var written = new Dictionary<string, string>();   // file → chi l'ha scritto
            void Write(string who, string root, string id, string step, string agent, RoundEvent e)
            {
                RoundLedger.Append(root, id, step, agent, e);
                var key = step + ".json";
                if (written.TryGetValue(key, out var before)) Assert.AreEqual(before, who, $"{key} scritto da due computer");
                written[key] = who;
            }
            void Pull(string from, string to)
            {
                foreach (var f in Directory.GetFiles(Path.Combine(from, RoundLedger.Folder), "*.json", SearchOption.AllDirectories))
                {
                    var target = Path.Combine(to, Path.GetRelativePath(from, f));
                    Directory.CreateDirectory(Path.GetDirectoryName(target));
                    File.Copy(f, target, overwrite: true);
                }
            }
            try
            {
                var id = "2026-10-06-gara-a1b2c3";
                RoundLedger.Open(anna, new RoundHeader { Id = id, Workflow = "gara/gara.workflow.json", StartedAt = T0, StartedBy = "anna@test" });
                Write("anna", anna, id, "ricerca", "account-manager", new RoundEvent { Type = RoundEventType.Started, At = T0 });
                Write("anna", anna, id, "ricerca", "account-manager", new RoundEvent { Type = RoundEventType.Delivered, At = T0.AddMinutes(1), Files = new() { "gara/ricerche/r.md" } });
                Write("anna", anna, id, "ricerca", "account-manager", new RoundEvent { Type = RoundEventType.Approved, At = T0.AddMinutes(2) });
                Write("anna", anna, id, "ricerca", "account-manager", new RoundEvent { Type = RoundEventType.Replied, At = T0.AddMinutes(3), Reply = "avvia-giro", Values = new() { ["codice"] = "NC-1", ["capitolato"] = "gara/documenti/NC-1-capitolato.md", ["ricerca"] = "gara/ricerche/ricerca-2027-03-08.md" } });

                Pull(anna, marco);
                var onMarco = WorkflowScheduler.Decide(wf, RoundLedger.Load(marco, id), Pc("responsabile-tecnico")).Single();
                Assert.AreEqual(SchedulerActionKind.Hold, onMarco.Kind);
                Write("marco", marco, id, "tecnica", "responsabile-tecnico", new RoundEvent { Type = RoundEventType.Held, At = T0.AddMinutes(4) });

                Pull(marco, anna);
                var onAnna = RoundLedger.Load(anna, id);
                Assert.AreEqual(StepStatus.Held, WorkflowScheduler.View(wf, onAnna, wf.Step("tecnica")).Status, "Anna vede che la scheda aspetta Marco");
                Assert.AreEqual(0, WorkflowScheduler.Decide(wf, onAnna, Pc("account-manager")).Count, "e non fa niente al posto suo");
                Assert.AreEqual(0, WorkflowScheduler.Decide(wf, RoundLedger.Load(marco, id), Pc("responsabile-tecnico")).Count, "Marco non lo rifà");
            }
            finally { Directory.Delete(anna, true); Directory.Delete(marco, true); }
        }

        // ---- «Fai ripartire» uno step non avviato (22/12/2026) ----

        [TestMethod]
        public void Restart_a_step_its_owner_did_not_start()
        {
            var wf = Parse(Gara);
            var round = RoundStarted();
            Add(round, "contratto", "responsabile-legale", RoundEventType.Held);
            Add(round, "contratto", "responsabile-legale", RoundEventType.Declined, note: "non adesso");
            var view = WorkflowScheduler.View(wf, round, wf.Step("contratto"));
            Assert.IsTrue(WorkflowScheduler.CanRestart(view));

            var action = WorkflowScheduler.Retry(wf, round, wf.Step("contratto"));

            Assert.AreEqual(view.Attempt + 1, action.Attempt, "un tentativo nuovo, non quello rifiutato");
        }

        [TestMethod]
        public void Not_restart_an_optional_step_that_was_skipped()
        {
            var wf = Parse(Gara);
            var round = RoundStarted();
            var step = wf.Step("contratto");
            step.Optional = true;
            Add(round, "contratto", "responsabile-legale", RoundEventType.Declined, note: "non serve");

            Assert.IsFalse(WorkflowScheduler.CanRestart(WorkflowScheduler.View(wf, round, step)), "chi lo aspettava è già partito");
            Assert.ThrowsExactly<InvalidOperationException>(() => WorkflowScheduler.Retry(wf, round, step));
        }

        // ---- Giro fermo (16/10/2026): rifiuti che lasciano chi viene dopo ad aspettare per sempre ----

        [TestMethod]
        public void Call_a_round_stopped_when_declined_steps_leave_the_synthesis_waiting_forever()
        {
            // Il caso della prova del 15/10: Anna non avvia contratto e delivery, la sintesi li aspetta tutti e tre.
            var wf = Parse(Gara);
            var round = RoundStarted();
            Approve(round, "tecnica", "responsabile-tecnico", "gara/schede/tecnica.md");
            Add(round, "contratto", "responsabile-legale", RoundEventType.Held);
            Add(round, "contratto", "responsabile-legale", RoundEventType.Declined, note: "non adesso");
            Add(round, "delivery", "responsabile-delivery", RoundEventType.Held);
            Add(round, "delivery", "responsabile-delivery", RoundEventType.Declined, note: "non adesso");

            var views = WorkflowScheduler.Views(wf, round);
            Assert.IsFalse(WorkflowScheduler.CanStillFinish(wf, round, views, wf.Step("sintesi")));
            Assert.IsTrue(WorkflowScheduler.IsStopped(wf, round, views));
        }

        [TestMethod]
        public void Not_call_it_stopped_while_someone_has_a_step_in_hand()
        {
            var wf = Parse(Gara);
            var round = RoundStarted();
            Approve(round, "tecnica", "responsabile-tecnico", "gara/schede/tecnica.md");
            Add(round, "contratto", "responsabile-legale", RoundEventType.Held);
            Add(round, "contratto", "responsabile-legale", RoundEventType.Declined, note: "non adesso");
            Add(round, "delivery", "responsabile-delivery", RoundEventType.Held);   // da avviare: qualcuno ce l'ha davanti

            var views = WorkflowScheduler.Views(wf, round);
            Assert.IsFalse(WorkflowScheduler.IsStopped(wf, round, views), "delivery aspetta il suo responsabile: il giro non è fermo");
            Assert.IsFalse(WorkflowScheduler.CanStillFinish(wf, round, views, wf.Step("sintesi")),
                "ma la sintesi, che li aspetta tutti, non partirà finché contratto non riparte");
        }

        [TestMethod]
        public void Not_call_it_stopped_when_the_synthesis_can_still_start()
        {
            var wf = Parse(Gara);
            var round = RoundStarted();
            Approve(round, "tecnica", "responsabile-tecnico", "gara/schede/tecnica.md");
            Approve(round, "contratto", "responsabile-legale", "gara/schede/contrattuale.md");
            Add(round, "delivery", "responsabile-delivery", RoundEventType.Held);
            Add(round, "delivery", "responsabile-delivery", RoundEventType.Started);

            var views = WorkflowScheduler.Views(wf, round);
            Assert.IsTrue(WorkflowScheduler.CanStillFinish(wf, round, views, wf.Step("sintesi")));
            Assert.IsFalse(WorkflowScheduler.IsStopped(wf, round, views));
        }

        [TestMethod]
        public void Call_a_finished_round_stopped_too_so_nothing_is_left_to_wait_for()
        {
            // IsStopped dice «niente può più muoversi»: vale anche per un giro concluso; il riepilogo distingue i due.
            var wf = Parse(Gara);
            var round = RoundStarted();
            foreach (var (step, agent, file) in new[] { ("tecnica", "responsabile-tecnico", "gara/schede/tecnica.md"),
                         ("contratto", "responsabile-legale", "gara/schede/contrattuale.md"),
                         ("delivery", "responsabile-delivery", "gara/schede/delivery.md") })
                Approve(round, step, agent, file);
            Add(round, "sintesi", "responsabile-offerta", RoundEventType.Started);
            Add(round, "sintesi", "responsabile-offerta", RoundEventType.Delivered, files: new() { "gara/schede/sintesi.md" });
            Add(round, "sintesi", "responsabile-offerta", RoundEventType.Approved);

            Assert.IsTrue(WorkflowScheduler.IsStopped(wf, round, WorkflowScheduler.Views(wf, round)));
        }

        [TestMethod]
        public void Keep_the_workflow_a_round_was_born_with_next_to_its_steps()
        {
            var root = Path.Combine(Path.GetTempPath(), "giri-" + Guid.NewGuid().ToString("N"));
            try
            {
                var id = RoundLedger.NewRoundId("gara/gara.workflow.json", T0, new Random(2));
                Assert.ThrowsExactly<InvalidOperationException>(() => RoundLedger.SaveWorkflowSnapshot(root, id, Gara), "prima si apre il giro");
                RoundLedger.Open(root, new RoundHeader { Id = id, Workflow = "gara/gara.workflow.json", StartedAt = T0, StartedBy = "am@test.local" });
                Assert.IsNull(RoundLedger.LoadWorkflowSnapshot(root, id), "un giro di prima non ha la sua copia: vale l'attuale");

                RoundLedger.SaveWorkflowSnapshot(root, id, Gara);
                RoundLedger.SaveWorkflowSnapshot(root, id, "{ cambiato }");
                Assert.AreEqual(Gara, RoundLedger.LoadWorkflowSnapshot(root, id), "la versione del giro non cambia più");

                RoundLedger.Append(root, id, "ricerca", "account-manager", new RoundEvent { Type = RoundEventType.Started, At = T0 });
                var round = RoundLedger.Load(root, id);
                CollectionAssert.AreEqual(new[] { "ricerca" }, round.Steps.Keys.ToList(), "la copia non è uno step");
            }
            finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
        }

        private static List<string> Files(SchedulerAction action, string input)
            => action.Inputs.Single(i => i.Id == input).Files.Select(f => f.Path).ToList();

        [TestMethod]
        public void Compose_the_assignment_from_the_job_its_inputs_and_its_outputs()
        {
            // Workflow v3, F3: l'incarico lo compone MDE dalla scheda e dal workflow; il brief si aggiunge.
            var wf = Parse(Gara);
            var round = RoundStarted();
            foreach (var (step, agent, file) in new[] { ("tecnica", "responsabile-tecnico", "tecnica.md"), ("contratto", "responsabile-legale", "contrattuale.md"), ("delivery", "responsabile-delivery", "delivery.md") })
            {
                Add(round, step, agent, RoundEventType.Started);
                Add(round, step, agent, RoundEventType.Delivered, files: new() { "gara/schede/" + file, "gara/appunti.md" }, commit: "c-" + step);
                Add(round, step, agent, RoundEventType.Approved, commit: "c-" + step);
            }

            var summary = WorkflowScheduler.Decide(wf, round, Pc("responsabile-offerta")).Single();
            Assert.AreEqual("responsabile-offerta", summary.Skill, "un agente, un lavoro: il lavoro ha il nome dell'agente");
            Assert.AreEqual("NC-1", summary.Inputs.Single(i => i.Id == "codice").Text, "la variabile del giro, per nome");
            Assert.AreEqual("gara/ricerche/ricerca-2027-03-08.md", summary.Inputs.Single(i => i.Id == "ricerca").Text, "anche la ricerca arriva dal pulsante");
            Assert.AreEqual("c-contratto", summary.Inputs.Single(i => i.Id == "schede").Files[1].Commit, "ogni file con il suo commit approvato");
            CollectionAssert.AreEqual(new[] { "sintesi", "registro" }, summary.Outputs.Select(o => o.Id).ToList());

            Assert.AreEqual(@"[INCARICO]

# Sintesi della gara

## Task

Scrivi la sintesi del bando NC-1 dalla ricerca gara/ricerche/ricerca-2027-03-08.md e dalle schede gara/schede/tecnica.md, gara/schede/contrattuale.md, gara/schede/delivery.md.

I file che ricevi:
- gara/schede/tecnica.md — uscita «scheda» di «tecnica», approvata nel commit c-tecnica
- gara/schede/contrattuale.md — uscita «scheda» di «contratto», approvata nel commit c-contratto
- gara/schede/delivery.md — uscita «scheda» di «delivery», approvata nel commit c-delivery

Consegni:
- sintesi: gara/schede/sintesi.md (scrivi)
- registro: gara/registro.md (aggiorni)

Indicazioni del workflow: Scrivi la sintesi sul bando NC-1.

Giro g1, step «sintesi».".Replace("\r\n", "\n"), MdExplorer.Features.Agents.AgentTexts.Assignment("it", summary, "g1"));
        }

        [TestMethod]
        public void Give_an_output_with_a_star_the_file_delivered_in_the_round()
        {
            // Decisione 3 dello sprint: chi riceve un'uscita con «*» prende il file consegnato in quel giro, non il modello.
            const string json = @"{
  ""mde_workflow"": 4, ""title"": ""Stella"",
  ""steps"": [
    { ""id"": ""cerca"", ""agent"": ""account-manager"", ""trigger"": { ""launch"": true } },
    { ""id"": ""leggi"", ""agent"": ""lettore"", ""trigger"": { ""after"": [""cerca""] },
      ""inputs"": { ""ricerca"": { ""from"": ""cerca.ricerca"" } } }
  ]
}";
            var cards = GaraDiProva.CardSet();
            cards.Agents["lettore"] = new WorkflowCard { Path = ".github/agents/lettore.agent.md", Prompt = "Leggi <ricerca>." };
            cards.Agents["lettore"].Skills.Add(new MdExplorer.Features.Yaml.Models.AgentCardSkill
            {
                Id = "leggi", Inputs = new List<MdExplorer.Features.Yaml.Models.AgentCardInput> { new() { Id = "ricerca", Description = "la ricerca" } },
            });
            var wf = Parse(json, cards);

            var round = NewRound();
            Add(round, "cerca", "account-manager", RoundEventType.Started);
            Add(round, "cerca", "account-manager", RoundEventType.Delivered, files: new() { "gara/ricerche/ricerca-2027-03-08.md", "gara/ricerche/sub/ricerca-x.md" });
            Add(round, "cerca", "account-manager", RoundEventType.Approved);
            CollectionAssert.AreEqual(new[] { "gara/ricerche/ricerca-2027-03-08.md" }, Files(WorkflowScheduler.Decide(wf, round, Everyone).Single(), "ricerca"),
                "il «*» vale per il nome, non per le cartelle");

            var nothing = NewRound();
            Add(nothing, "cerca", "account-manager", RoundEventType.Started);
            Add(nothing, "cerca", "account-manager", RoundEventType.Delivered, files: new() { "gara/registro.md" });
            Add(nothing, "cerca", "account-manager", RoundEventType.Approved);
            var blocked = WorkflowScheduler.Decide(wf, nothing, Everyone).Single();
            Assert.AreEqual(SchedulerActionKind.Blocked, blocked.Kind, "senza il file l'agente lavorerebbe sul niente");
            StringAssert.Contains(blocked.Reason, "delivered no file for «ricerca» (gara/ricerche/ricerca-*.md)");
        }

        [TestMethod]
        public void Rework_with_the_same_inputs_and_the_reason_of_the_decline()
        {
            var wf = Parse(Gara);
            var round = RoundStarted();
            Add(round, "tecnica", "responsabile-tecnico", RoundEventType.Held);
            Add(round, "tecnica", "responsabile-tecnico", RoundEventType.Started);
            Add(round, "tecnica", "responsabile-tecnico", RoundEventType.Delivered, files: new() { "gara/schede/tecnica.md" });
            Add(round, "tecnica", "responsabile-tecnico", RoundEventType.Rejected, note: "manca il RPO");

            var again = WorkflowScheduler.Rework(wf, round, wf.Step("tecnica"), "manca il RPO");
            Assert.AreEqual(SchedulerActionKind.Start, again.Kind, "chi preme «Fai ripartire» l'ha già avviato");
            Assert.AreEqual(2, again.Attempt);
            Assert.AreEqual("manca il RPO", again.ReworkNote);
            Assert.AreEqual("NC-1", again.Inputs.Single(i => i.Id == "codice").Text, "prima ripartiva senza ingressi");
        }
        /// <summary>Il prompt della scheda del tecnico com'è nella sua copia, con i parametri dichiarati e, volendo, uno in più.</summary>
        private static string CopyPrompt(string extraParam = null, string task = "Scrivi la scheda tecnica del bando <codice> per il criterio <criterio>.")
            => "# Scheda tecnica\n\n## Parameters\n\n```params\n"
               + "# @param CODICE — il codice del bando\n# @param CAPITOLATO — il documento di gara\n"
               + "# @param RICERCA — la ricerca\n# @param CRITERIO — il criterio che ti spetta\n"
               + (extraParam == null ? "" : extraParam + "\n")
               + "```\n\n## Task\n\n" + task;

        /// <summary>La scheda tecnica consegnata nel giro sul bando NC-1: il passo da rifare nella copia.</summary>
        private (WorkflowDescriptor Wf, RoundState Round) TechnicalDelivered(string json = null)
        {
            var wf = Parse(json ?? Gara);
            var round = RoundStarted();
            Add(round, "tecnica", "responsabile-tecnico", RoundEventType.Held);
            Add(round, "tecnica", "responsabile-tecnico", RoundEventType.Started);
            Add(round, "tecnica", "responsabile-tecnico", RoundEventType.Delivered, files: new() { "gara/schede/tecnica.md" });
            return (wf, round);
        }

        [TestMethod]
        public void Redo_a_delivered_step_with_the_prompt_of_the_copy_and_the_values_of_the_round()
        {
            // «Riesegui l'agente» (04/12/2026): il prompt è quello ritoccato nella copia, i valori sono quelli del giro.
            var (wf, round) = TechnicalDelivered();
            var prompt = CopyPrompt(task: "Scrivi la scheda tecnica del bando <codice> per il criterio <criterio>, in MAIUSCOLO.");

            var redo = WorkflowScheduler.Redo(wf, round, wf.Step("tecnica"), prompt);
            Assert.AreEqual(SchedulerActionKind.Start, redo.Kind, "chi rilancia l'ha già avviato");
            Assert.AreEqual(prompt, redo.Prompt, "il prompt è quello della copia, non quello con cui il giro è nato");
            Assert.AreEqual(0, redo.MissingEntries.Count, "nessun parametro nuovo: non c'è niente da chiedere");
            Assert.AreEqual(1, redo.Attempt, "lo stesso tentativo: lo step non riparte nel registro");
            StringAssert.Contains(MdExplorer.Features.Agents.AgentTexts.Assignment("it", redo, "g1"),
                "Scrivi la scheda tecnica del bando NC-1 per il criterio 2, in MAIUSCOLO.");
        }

        [TestMethod]
        public void Ask_whoever_redoes_a_step_for_a_parameter_the_round_does_not_have()
        {
            var (wf, round) = TechnicalDelivered();
            var prompt = CopyPrompt("# @param RISCHI — i rischi da guardare", "Scheda del bando <codice>: guarda <rischi>.");

            var asked = WorkflowScheduler.Redo(wf, round, wf.Step("tecnica"), prompt);
            Assert.AreEqual("rischi", asked.MissingEntries.Single().Id, "il giro non ha un valore: lo dà chi rilancia");
            Assert.AreEqual("i rischi da guardare", asked.MissingEntries.Single().Label);
            StringAssert.Contains(MdExplorer.Features.Agents.AgentTexts.Assignment("it", asked, "g1"), "‹rischi:", "l'anteprima lo mostra da indicare");

            var given = WorkflowScheduler.Redo(wf, round, wf.Step("tecnica"), prompt, new Dictionary<string, string> { ["rischi"] = "il RPO" });
            Assert.AreEqual(0, given.MissingEntries.Count);
            StringAssert.Contains(MdExplorer.Features.Agents.AgentTexts.Assignment("it", given, "g1"), "Scheda del bando NC-1: guarda il RPO.");
        }

        [TestMethod]
        public void Keep_the_entry_points_given_when_the_step_was_started()
        {
            // Il valore dato avviando il passo è del giro: il rilancio lo tiene, anche col prompt nuovo.
            var json = Gara.Replace(@"""criterio"": ""2"" } },
    { ""id"": ""contratto""", @"""criterio"": { ""ask"": ""required"", ""label"": ""il criterio"" } } },
    { ""id"": ""contratto""");
            Assert.AreNotEqual(Gara, json, "il criterio del tecnico è diventato un entry point");
            var (wf, round) = TechnicalDelivered(json);
            round.Steps["tecnica"].Events.Single(e => e.Type == RoundEventType.Started).Inputs = new Dictionary<string, string> { ["criterio"] = "affidabilità" };

            var redo = WorkflowScheduler.Redo(wf, round, wf.Step("tecnica"), CopyPrompt());
            Assert.AreEqual(0, redo.MissingEntries.Count, "il valore dato all'avvio c'è ancora");
            StringAssert.Contains(MdExplorer.Features.Agents.AgentTexts.Assignment("it", redo, "g1"), "del bando NC-1 per il criterio affidabilità.");
        }

        [TestMethod]
        public void Refuse_to_redo_without_a_prompt()
        {
            var (wf, round) = TechnicalDelivered();
            Assert.ThrowsExactly<ArgumentException>(() => WorkflowScheduler.Redo(wf, round, wf.Step("tecnica"), "  "));
        }
            // ── «Torna al passo» (D17, 06/12/2026) ─────────────────────────────────────────────────────────────────────────────

        /// <summary>Scrittore → revisore → pubblica, e un indice che dipende solo dalla bozza: un giro finito.</summary>
        private (WorkflowDescriptor Wf, RoundState Round) ChainDone()
        {
            var wf = Parse(@"{ ""mde_workflow"": 4, ""title"": ""Catena"",
              ""steps"": [
                { ""id"": ""bozza"", ""agent"": ""scrittore"", ""trigger"": { ""launch"": true } },
                { ""id"": ""revisione"", ""agent"": ""revisore"", ""trigger"": { ""after"": [""bozza""] }, ""brief"": ""Rivedi."" },
                { ""id"": ""pubblica"", ""agent"": ""editore"", ""trigger"": { ""after"": [""revisione""] }, ""brief"": ""Pubblica."" },
                { ""id"": ""indice"", ""agent"": ""indicizzatore"", ""trigger"": { ""after"": [""bozza""] }, ""brief"": ""Indicizza."" } ] }",
                new WorkflowCardSet().Job("scrittore", "bozza", "doc/b.md").Job("revisore", "rivedi", "doc/r.md")
                                     .Job("editore", "pubblica", "doc/p.md").Job("indicizzatore", "indicizza", "doc/i.md"));
            var round = NewRound();
            Approve(round, "bozza", "scrittore", "doc/b.md");
            Approve(round, "revisione", "revisore", "doc/r.md");
            Approve(round, "indice", "indicizzatore", "doc/i.md");
            return (wf, round);
        }

        private static RoundReturn Back(string id, string from, string to, string note, Dictionary<string, int> reopened, Dictionary<string, int> affected)
            => new() { Id = id, From = from, To = to, Note = note, By = "io@test.local", Reopened = reopened, Affected = affected };

        [TestMethod]
        public void Redo_the_step_returned_to_with_the_note_and_then_the_step_returned_from()
        {
            var (wf, round) = ChainDone();
            // «pubblica» consegna; la persona torna da lì a «revisione».
            Add(round, "pubblica", "editore", RoundEventType.Started);
            Add(round, "pubblica", "editore", RoundEventType.Delivered, files: new() { "doc/p.md" });
            round.Returns.Add(Back("r1", "pubblica", "revisione", "manca la sezione dei costi",
                new() { ["revisione"] = 2, ["pubblica"] = 2 }, new()));

            Assert.AreEqual(StepStatus.NotStarted, WorkflowScheduler.View(wf, round, wf.Step("revisione")).Status, "i tentativi di prima non contano più");
            Assert.AreEqual(StepStatus.NotStarted, WorkflowScheduler.View(wf, round, wf.Step("pubblica")).Status);
            var first = WorkflowScheduler.Decide(wf, round, Everyone);
            Assert.AreEqual("revisione", first.Single().Step.Id, "prima si rifà lo step a cui si è tornati; «pubblica» aspetta");
            Assert.AreEqual(2, first[0].Attempt);
            Assert.AreEqual("manca la sezione dei costi", first[0].ReworkNote, "l'agente riceve la nota");

            var reopen = WorkflowScheduler.Reopen(wf, round, wf.Step("revisione"));
            Assert.AreEqual(SchedulerActionKind.Start, reopen.Kind, "se è di chi torna indietro parte subito");

            Add(round, "revisione", "revisore", RoundEventType.Started, attempt: 2);
            Add(round, "revisione", "revisore", RoundEventType.Delivered, attempt: 2, files: new() { "doc/r.md" });
            Add(round, "revisione", "revisore", RoundEventType.Approved, attempt: 2);
            var then = WorkflowScheduler.Decide(wf, round, Everyone).Single();
            Assert.AreEqual("pubblica", then.Step.Id);
            Assert.AreEqual(2, then.Attempt);
            StringAssert.Contains(then.ReworkNote, "manca la sezione dei costi", "chi viene dopo sa perché si rifà");
            Assert.AreEqual(StepStatus.Finished, WorkflowScheduler.View(wf, round, wf.Step("indice")).Status, "l'indice non dipende dalla revisione");
        }

        /// <summary>D17 vale anche per il passo di una persona e per quello di un programma: senza la domanda il giro restava fermo per sempre.</summary>
        [TestMethod]
        public void Ask_redo_or_keep_for_a_person_and_a_program_too()
        {
            var wf = Parse(@"{ ""mde_workflow"": 4, ""title"": ""Catena"",
              ""steps"": [
                { ""id"": ""bozza"", ""agent"": ""scrittore"", ""trigger"": { ""launch"": true } },
                { ""id"": ""controllo"", ""person"": ""Direzione"", ""task"": ""Controlla."", ""trigger"": { ""after"": [""bozza""] }, ""outcomes"": [ { ""id"": ""ok"", ""label"": ""Va bene"" } ] },
                { ""id"": ""estrai"", ""run"": ""tools/x.py"", ""owner"": ""Direzione"", ""trigger"": { ""after"": [""bozza""] } },
                { ""id"": ""pubblica"", ""agent"": ""editore"", ""trigger"": { ""after"": [""controllo"", ""estrai""] }, ""brief"": ""Pubblica."" } ] }",
                new WorkflowCardSet().Job("scrittore", "bozza", "doc/b.md").Job("editore", "pubblica", "doc/p.md"));
            var round = NewRound();
            Approve(round, "bozza", "scrittore", "doc/b.md");
            Add(round, "controllo", null, RoundEventType.Asked);
            Add(round, "controllo", null, RoundEventType.Done);
            Add(round, "estrai", null, RoundEventType.Asked);
            Add(round, "estrai", null, RoundEventType.Started);
            Add(round, "estrai", null, RoundEventType.Done);
            round.Returns.Add(Back("r1", "pubblica", "bozza", "titolo sbagliato", new() { ["bozza"] = 2, ["pubblica"] = 1 }, new() { ["controllo"] = 1, ["estrai"] = 1 }));
            Add(round, "bozza", "scrittore", RoundEventType.Started, attempt: 2);
            Add(round, "bozza", "scrittore", RoundEventType.Delivered, attempt: 2, files: new() { "doc/b.md" });
            Add(round, "bozza", "scrittore", RoundEventType.Approved, attempt: 2);

            var asked = WorkflowScheduler.Decide(wf, round, Everyone);
            CollectionAssert.AreEqual(new[] { "controllo", "estrai" }, asked.Where(a => a.Kind == SchedulerActionKind.Recheck).Select(a => a.Step.Id).OrderBy(x => x).ToArray());
            foreach (var id in new[] { "controllo", "estrai" })
            {
                Assert.AreEqual(SchedulerActionKind.Ask, WorkflowScheduler.RedoAfterReturn(wf, round, wf.Step(id)).Kind);
                Add(round, id, null, RoundEventType.Rechecked, note: "r1");
                Add(round, id, null, RoundEventType.Kept, note: "r1");
            }
            Assert.AreEqual("pubblica", WorkflowScheduler.Decide(wf, round, Everyone).Single().Step.Id, "con «Tieni» il giro prosegue");
        }

        [TestMethod]
        public void Ask_the_owner_of_a_finished_step_only_when_what_it_depends_on_has_been_redone()
        {
            var (wf, round) = ChainDone();
            Approve(round, "pubblica", "editore", "doc/p.md");
            // Da «pubblica» si torna a «bozza»: «revisione» e «indice» erano già fatti.
            round.Returns.Add(Back("r1", "pubblica", "bozza", "titolo sbagliato",
                new() { ["bozza"] = 2, ["pubblica"] = 2 }, new() { ["revisione"] = 1, ["indice"] = 1 }));

            Assert.AreEqual(StepStatus.RecheckWaiting, WorkflowScheduler.View(wf, round, wf.Step("revisione")).Status, "la bozza si sta rifacendo");
            Assert.IsFalse(WorkflowScheduler.Decide(wf, round, Everyone).Any(a => a.Kind == SchedulerActionKind.Recheck), "nessuna domanda finché la bozza non è rifatta");

            Add(round, "bozza", "scrittore", RoundEventType.Started, attempt: 2);
            Add(round, "bozza", "scrittore", RoundEventType.Delivered, attempt: 2, files: new() { "doc/b.md" });
            Add(round, "bozza", "scrittore", RoundEventType.Approved, attempt: 2);

            var asked = WorkflowScheduler.Decide(wf, round, Everyone).Where(a => a.Kind == SchedulerActionKind.Recheck).OrderBy(a => a.Step.Id).ToList();
            CollectionAssert.AreEqual(new[] { "indice", "revisione" }, asked.Select(a => a.Step.Id).ToArray(), "la domanda va a chi ne risponde, uno per step");
            Assert.AreEqual("bozza", asked[0].ChangedBy.Single().Id);
            Assert.AreEqual(1, asked[0].Attempt, "il tentativo già fatto");
            Assert.AreEqual(StepStatus.Recheck, WorkflowScheduler.View(wf, round, wf.Step("revisione")).Status);
            Assert.IsFalse(WorkflowScheduler.Decide(wf, round, Everyone).Any(a => a.Step.Id == "pubblica"), "«pubblica» aspetta la decisione su «revisione»");

            Add(round, "revisione", "revisore", RoundEventType.Rechecked, note: "r1");
            Assert.IsFalse(WorkflowScheduler.Decide(wf, round, Everyone).Any(a => a.Kind == SchedulerActionKind.Recheck && a.Step.Id == "revisione"), "la domanda si fa una volta");

            // «Tieni» sull'indice: vale com'era. «Rifai» sulla revisione: riparte dal tentativo 2, con che cosa è cambiato.
            Add(round, "indice", "indicizzatore", RoundEventType.Kept, note: "r1");
            Assert.AreEqual(StepStatus.Finished, WorkflowScheduler.View(wf, round, wf.Step("indice")).Status);
            var redo = WorkflowScheduler.RedoAfterReturn(wf, round, wf.Step("revisione"));
            Assert.AreEqual(2, redo.Attempt);
            StringAssert.Contains(redo.ReworkNote, "titolo sbagliato");
            StringAssert.Contains(redo.ReworkNote, "«bozza»");
        }

        [TestMethod]
        public void Restart_the_first_step_when_the_round_goes_back_to_it()
        {
            var (wf, round) = ChainDone();
            Add(round, "revisione", "revisore", RoundEventType.Started, attempt: 2);
            round.Returns.Add(Back("r1", "revisione", "bozza", "titolo", new() { ["bozza"] = 2, ["revisione"] = 2 }, new() { ["indice"] = 1 }));

            var bozza = WorkflowScheduler.Decide(wf, round, Pc("scrittore")).Single();
            Assert.AreEqual("bozza", bozza.Step.Id, "il primo step parte all'avvio; dopo un ritorno riparte per il ritorno");
            Assert.AreEqual(2, bozza.Attempt);
            Assert.AreEqual(SchedulerActionKind.Hold, bozza.Kind, "sul computer del suo responsabile arriva «da avviare»: lo avvia lui");
            Assert.AreEqual("titolo", bozza.ReworkNote);
        }

        [TestMethod]
        public void Ask_further_down_only_if_the_step_before_was_redone_not_if_it_was_kept()
        {
            var (wf, round) = ChainDone();
            Approve(round, "pubblica", "editore", "doc/p.md");
            // Si torna a «bozza» dall'indice: «revisione» e «pubblica» erano fatti.
            round.Returns.Add(Back("r1", "indice", "bozza", "titolo",
                new() { ["bozza"] = 2, ["indice"] = 2 }, new() { ["revisione"] = 1, ["pubblica"] = 1 }));
            Add(round, "bozza", "scrittore", RoundEventType.Started, attempt: 2);
            Add(round, "bozza", "scrittore", RoundEventType.Delivered, attempt: 2, files: new() { "doc/b.md" });
            Add(round, "bozza", "scrittore", RoundEventType.Approved, attempt: 2);

            Assert.AreEqual(StepStatus.RecheckWaiting, WorkflowScheduler.View(wf, round, wf.Step("pubblica")).Status, "aspetta la decisione su «revisione»");
            Add(round, "revisione", "revisore", RoundEventType.Kept, note: "r1");
            Assert.AreEqual(StepStatus.Finished, WorkflowScheduler.View(wf, round, wf.Step("pubblica")).Status, "revisione tenuta: il suo ingresso non è cambiato, niente domanda");
        }

        [TestMethod]
        public void Ask_further_down_when_the_step_before_was_redone()
        {
            var (wf, round) = ChainDone();
            Approve(round, "pubblica", "editore", "doc/p.md");
            round.Returns.Add(Back("r1", "indice", "bozza", "titolo",
                new() { ["bozza"] = 2, ["indice"] = 2 }, new() { ["revisione"] = 1, ["pubblica"] = 1 }));
            Add(round, "bozza", "scrittore", RoundEventType.Started, attempt: 2);
            Add(round, "bozza", "scrittore", RoundEventType.Delivered, attempt: 2, files: new() { "doc/b.md" });
            Add(round, "bozza", "scrittore", RoundEventType.Approved, attempt: 2);

            Add(round, "revisione", "revisore", RoundEventType.Started, attempt: 2);
            Assert.AreEqual(StepStatus.RecheckWaiting, WorkflowScheduler.View(wf, round, wf.Step("pubblica")).Status, "la revisione si sta rifacendo");
            Add(round, "revisione", "revisore", RoundEventType.Delivered, attempt: 2, files: new() { "doc/r.md" });
            Add(round, "revisione", "revisore", RoundEventType.Approved, attempt: 2);
            var asked = WorkflowScheduler.Decide(wf, round, Everyone).Single(a => a.Kind == SchedulerActionKind.Recheck);
            Assert.AreEqual("pubblica", asked.Step.Id);
            Assert.AreEqual("revisione", asked.ChangedBy.Single().Id);
        }

        [TestMethod]
        public void Keep_the_values_given_at_launch_when_the_launch_step_is_redone()
        {
            var wf = Parse(Gara);
            var round = RoundStarted();
            round.Steps["ricerca"].Events.Insert(0, new RoundEvent { Type = RoundEventType.Started, At = T0, Attempt = 1, Round = 1, Values = new() { ["profilo"] = "standard" } });
            round.Returns.Add(Back("r1", "tecnica", "ricerca", "cerca anche nel portale regionale", new() { ["ricerca"] = 2, ["tecnica"] = 2 }, new()));

            Assert.AreEqual("standard", round.Variables["profilo"], "il valore dato al lancio resta");
            Assert.IsFalse(round.Variables.ContainsKey("codice"), "il pulsante della ricerca di prima non vale più");
        }
    }
}
