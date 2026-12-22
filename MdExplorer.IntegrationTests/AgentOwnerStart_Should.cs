using System.IO;
using System.Linq;
using System.Threading.Tasks;
using MdExplorer.Abstractions.Entities.UserDB;
using MdExplorer.Features.Agents.Workflow.Scheduler;
using MdExplorer.IntegrationTests.Infrastructure;
using MdExplorer.Services;
using MdExplorer.Services.AgentRun;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MdExplorer.IntegrationTests
{
    /// <summary>
    /// Lo schedulatore nel servizio (S3), sul percorso che il responsabile vede: il capo viene lanciato a mano e si apre un
    /// giro; finito il suo turno, lo schedulatore mette la scheda del tecnico «da avviare» (start: ask-owner) nella posta,
    /// con il brief; il responsabile la avvia (indicazioni, motore, modello) o la rifiuta con un motivo. Ogni gesto va nel
    /// registro del giro. Un workflow rotto ferma i passaggi e lo dice.
    /// </summary>
    [TestClass]
    public class AgentOwnerStart_Should
    {
        private const string Workflow = @"{
  ""mde_workflow"": 4, ""title"": ""Prova"",
  ""steps"": [
    { ""id"": ""incarica"", ""agent"": ""capo"", ""trigger"": { ""launch"": true } },
    { ""id"": ""scheda"", ""agent"": ""tecnico"", ""title"": ""Scheda tecnica"", ""trigger"": { ""after"": [""incarica""] },
      ""brief"": ""Scrivi la scheda tecnica."" }
  ]
}";

        private static string Setup(AgentCityContext ctx, string name, string workflowJson = Workflow)
        {
            var (_, path) = ctx.SeedProject(name);
            ctx.SetGitEmail(path, "io@test.local");
            var meta = ctx.Factory.Services.GetRequiredService<IProjectMetadataService>();
            meta.SetAgentCity(path, new MdExplorer.Service.Models.AgentCityConfig { Enabled = true, UseAgentWorktrees = false });

            ctx.WriteLlmCitizen(path, "capo", "Chi incarica", new[] { "user" }, jobs: AgentCityContext.CapoJobs);
            ctx.WriteLlmCitizen(path, "tecnico", "Chi scrive la scheda", new[] { "capo", "user" }, jobs: AgentCityContext.TecnicoJobs(false));
            ctx.IndexAgentFiles(path);
            ctx.Trust(path, "capo");
            ctx.Trust(path, "tecnico");
            ctx.OwnAgents(path, "capo", "tecnico");

            File.WriteAllText(Path.Combine(path, "workflow.md"), "---\nmde_type: workflow\nworkflow: prova.workflow.json\n---\n# Prova\n");
            File.WriteAllText(Path.Combine(path, "prova.workflow.json"), workflowJson);
            var city = meta.GetAgentCity(path);
            city.WorkflowDocs = new System.Collections.Generic.List<string> { "workflow.md" };
            meta.SetAgentCity(path, city);

            ctx.Runner.Behavior = (_, __) => Task.FromResult("ok");
            return path;
        }

        /// <summary>Il capo lanciato a mano: apre il giro; quando finisce, la scheda del tecnico deve essere «da avviare».</summary>
        private static async Task<AgentMessage> LaunchAndWaitForHold(AgentCityContext ctx, string path)
        {
            await ctx.StartRound(path);

            var messages = await ctx.WaitForMessages(m => m.Any(x => x.ToAgent == "tecnico" && x.WorkflowRound != null));
            var held = messages.SingleOrDefault(x => x.ToAgent == "tecnico");
            Assert.IsNotNull(held, "lo schedulatore doveva far partire la scheda del tecnico");
            Assert.AreEqual(AgentMessage.DeferredReasonEnum.AwaitingOwner, held.DeferredReason, "ask-owner: aspetta il responsabile");
            Assert.AreEqual("scheda", held.WorkflowStep);
            StringAssert.Contains(held.Body, "Scrivi la scheda tecnica.", "l'agente riceve il brief del workflow");
            // Il messaggio entra in posta un attimo prima che il registro lo scriva: chi legge il giro deve aspettarlo.
            await WaitFor(() => Events(RoundLedger.Load(ctx.Factory.Services.GetRequiredService<IRoundStore>().Root(path), held.WorkflowRound), "scheda").Contains(RoundEventType.Held));
            return held;
        }

        private static RoundState Round(string path, AgentMessage held) => RoundLedger.Load(Ledger(path), held.WorkflowRound);

        /// <summary>Il registro dei giri: sul ramo mde/giri, nella sua copia di lavoro.</summary>
        private static string Ledger(string path) => _ctx.Factory.Services.GetRequiredService<IRoundStore>().Root(path);
        private static AgentCityContext _ctx;   // i test di questa classe girano uno alla volta

        private static string[] Events(RoundState round, string step) => round.EventsOf(step).Select(e => e.Type).ToArray();

        [TestMethod]
        public async Task Hold_the_next_step_until_its_owner_starts_it_and_record_every_gesture()
        {
            using var ctx = new AgentCityContext();
            _ctx = ctx;
            var path = Setup(ctx, "sched-avvia");

            var held = await LaunchAndWaitForHold(ctx, path);
            Assert.AreEqual(1, ctx.Runner.Calls, "solo il capo ha lavorato: il tecnico aspetta");
            var round = Round(path, held);
            CollectionAssert.AreEqual(new[] { RoundEventType.Held, RoundEventType.Started, RoundEventType.Done }, Events(round, "incarica"),
                "anche il primo step lo avvia il suo responsabile");
            CollectionAssert.AreEqual(new[] { RoundEventType.Held }, Events(round, "scheda"));

            var (_, inbox) = await ctx.GetJson("/api/A2A/mailbox/inbox?projectPath=" + System.Uri.EscapeDataString(path));
            Assert.AreEqual("Scheda tecnica", inbox.RootElement.GetProperty("toStart")[0].GetProperty("step").GetString());

            // «Il passo in vista» (11/12/2026): la posta riceve il passo diviso per la persona, non solo il testo per l'agente.
            var sheet = inbox.RootElement.GetProperty("toStart")[0].GetProperty("sheet");
            Assert.AreEqual("Scheda tecnica", sheet.GetProperty("label").GetString());
            Assert.AreEqual(1, sheet.GetProperty("from").GetArrayLength(), "chi passa il lavoro: lo step che viene prima");
            Assert.IsTrue(sheet.GetProperty("button").ValueKind == System.Text.Json.JsonValueKind.Null, "parte dopo uno step, non da un pulsante");
            Assert.AreEqual(System.Text.Json.JsonValueKind.Array, sheet.GetProperty("inputs").ValueKind, "gli ingressi dell'agente (qui il lavoro non ne ha)");
            Assert.AreEqual("Scrivi la scheda tecnica.", sheet.GetProperty("brief").GetString(), "che cosa il workflow aggiunge al lavoro");
            Assert.IsTrue(sheet.GetProperty("approval").GetProperty("people")[0].GetProperty("me").GetBoolean(), "chi approva: chi risponde dell'agente, cioè chi guarda");
            Assert.IsTrue(sheet.GetProperty("blocked").ValueKind == System.Text.Json.JsonValueKind.Null, "l'incarico si compone");

            var (status, body) = await ctx.PostJson($"/api/A2A/mailbox/to-start/{held.Id}/start",
                "{\"note\":\"guarda prima il capitolo 3\",\"provider\":\"claude\",\"model\":\"opus\"}");
            Assert.AreEqual(System.Net.HttpStatusCode.OK, status, body);

            await ctx.WaitForMessages(m => m.Any(x => x.Id == held.Id && x.State == AgentMessage.StateEnum.Processed));
            Assert.AreEqual(2, ctx.Runner.Calls);
            StringAssert.Contains(ctx.Runner.LastRequest.ComposedPrompt, "guarda prima il capitolo 3");
            Assert.AreEqual("claude", ctx.Runner.LastRequest.RequestedProvider);
            Assert.AreEqual("opus", ctx.Runner.LastRequest.RequestedModel);

            // Il turno del tecnico finito senza artefatto (il passo non ne dichiara): concluso.
            await WaitFor(() => Events(Round(path, held), "scheda").LastOrDefault() == RoundEventType.Done);
            var started = Round(path, held).EventsOf("scheda").Single(e => e.Type == RoundEventType.Started);
            Assert.AreEqual("guarda prima il capitolo 3", started.Note, "il registro dice con quali indicazioni è partito");
            Assert.AreEqual("claude", started.Engine);
            Assert.AreEqual("io@test.local", started.By);

            // L'agente finto non scrive mai alla persona: il passo concluso lo dice («senza messaggio»).
            var (_, roundsJson) = await ctx.GetJson("/api/A2A/workflow/rounds?projectPath=" + System.Uri.EscapeDataString(path));
            var scheda = roundsJson.RootElement.GetProperty("rounds")[0].GetProperty("steps").EnumerateArray().Single(x => x.GetProperty("step").GetString() == "scheda");
            Assert.AreEqual("done", scheda.GetProperty("state").GetString());
            Assert.IsTrue(scheda.GetProperty("silent").GetBoolean(), "il turno ha concluso senza scrivere alla persona");

            // Il giro è concluso: si archivia (F3) e torna in posta.
            var roundId = roundsJson.RootElement.GetProperty("rounds")[0].GetProperty("id").GetString();
            var q = "?projectPath=" + System.Uri.EscapeDataString(path);
            var (archived, archivedBody) = await ctx.PostJson($"/api/A2A/mailbox/rounds/{roundId}/archive{q}", "{}");
            Assert.AreEqual(System.Net.HttpStatusCode.OK, archived, archivedBody);
            var (_, after) = await ctx.GetJson("/api/A2A/workflow/rounds" + q);
            Assert.IsTrue(after.RootElement.GetProperty("rounds")[0].GetProperty("archived").GetBoolean());
            var (back, _) = await ctx.PostJson($"/api/A2A/mailbox/rounds/{roundId}/unarchive{q}", "{}");
            Assert.AreEqual(System.Net.HttpStatusCode.OK, back);
            var (_, again) = await ctx.GetJson("/api/A2A/workflow/rounds" + q);
            Assert.IsFalse(again.RootElement.GetProperty("rounds")[0].GetProperty("archived").GetBoolean());
        }

        [TestMethod]
        public async Task Not_archive_a_round_still_in_progress()
        {
            using var ctx = new AgentCityContext();
            _ctx = ctx;
            var path = Setup(ctx, "sched-archivio");
            var held = await LaunchAndWaitForHold(ctx, path);
            var (status, body) = await ctx.PostJson($"/api/A2A/mailbox/rounds/{held.WorkflowRound}/archive?projectPath={System.Uri.EscapeDataString(path)}", "{}");
            Assert.AreEqual(System.Net.HttpStatusCode.Conflict, status, "un giro con step che aspettano qualcuno non sparisce dalla posta");
            StringAssert.Contains(body, "still in progress");
        }

        private const string WorkflowWithSynthesis = @"{
  ""mde_workflow"": 4, ""title"": ""Prova"",
  ""steps"": [
    { ""id"": ""incarica"", ""agent"": ""capo"", ""trigger"": { ""launch"": true } },
    { ""id"": ""scheda"", ""agent"": ""tecnico"", ""title"": ""Scheda tecnica"", ""trigger"": { ""after"": [""incarica""] },
      ""brief"": ""Scrivi la scheda tecnica."" },
    { ""id"": ""sintesi"", ""agent"": ""capo"", ""title"": ""Sintesi"", ""trigger"": { ""after"": [""scheda""] },
      ""brief"": ""Scrivi la sintesi."" }
  ]
}";

        [TestMethod]
        public async Task Archive_a_round_stopped_by_a_step_its_owner_did_not_start()
        {
            // 15/10/2026: la sintesi aspettava passi non avviati e il giro restava in posta per sempre, senza «Archivia».
            using var ctx = new AgentCityContext();
            _ctx = ctx;
            var path = Setup(ctx, "sched-fermo", WorkflowWithSynthesis);
            var held = await LaunchAndWaitForHold(ctx, path);
            var q = "?projectPath=" + System.Uri.EscapeDataString(path);

            var (_, before) = await ctx.GetJson("/api/A2A/workflow/rounds" + q);
            Assert.IsFalse(before.RootElement.GetProperty("rounds")[0].GetProperty("stopped").GetBoolean(), "la scheda è da avviare: il giro è in corso");

            var (declined, declinedBody) = await ctx.PostJson($"/api/A2A/mailbox/to-start/{held.Id}/decline", "{\"reason\":\"non adesso\"}");
            Assert.AreEqual(System.Net.HttpStatusCode.OK, declined, declinedBody);

            var (_, after) = await ctx.GetJson("/api/A2A/workflow/rounds" + q);
            var round = after.RootElement.GetProperty("rounds")[0];
            Assert.IsFalse(round.GetProperty("finished").GetBoolean(), "la sintesi non è mai partita");
            Assert.IsTrue(round.GetProperty("stopped").GetBoolean(), "la sintesi aspetta una scheda non avviata: fermo");

            var (archived, archivedBody) = await ctx.PostJson($"/api/A2A/mailbox/rounds/{held.WorkflowRound}/archive{q}", "{}");
            Assert.AreEqual(System.Net.HttpStatusCode.OK, archived, archivedBody);
        }

        [TestMethod]
        public async Task Archive_everything_closed_and_say_what_is_left()
        {
            // 15/10/2026: archive-all rispose 0 con giri e incarichi ancora in posta (archiviava solo i messaggi a te).
            using var ctx = new AgentCityContext();
            _ctx = ctx;
            var path = Setup(ctx, "sched-archivia-tutto", WorkflowWithSynthesis);
            var held = await LaunchAndWaitForHold(ctx, path);
            var q = "?projectPath=" + System.Uri.EscapeDataString(path);

            // Tre messaggi a me: uno del giro in corso, uno con pulsanti da premere, uno qualunque. Si archivia solo il terzo.
            var (_, open) = await ctx.GetJson("/api/A2A/workflow/rounds" + q);
            var roundRun = open.RootElement.GetProperty("rounds")[0].GetProperty("runs")[0].GetString();
            var mailbox = ctx.Factory.Services.GetRequiredService<IAgentMailbox>();
            EnqueueResult Mail(string body, string run = null, string replies = null)
            {
                var r = mailbox.Enqueue(new EnqueueRequest { ProjectPath = path, FromAgent = "capo", ToAgent = "user", Body = body, RunId = run, Replies = replies });
                Assert.IsTrue(r.Accepted, r.RejectionReason);
                return r;
            }
            Mail("[INFO] dal giro in corso", roundRun);
            await Task.Delay(2200);   // la posta rifiuta due messaggi dello stesso agente a meno di 2 s (anti-raffica)
            Mail("[DOMANDA] procedo?", replies: System.Text.Json.JsonSerializer.Serialize(new[] { new MdExplorer.Features.Agents.ResolvedReply
                { Id = "si", Label = "Sì", Description = "vai", Message = "sì" } }));
            await Task.Delay(2200);
            Mail("[INFO] un avviso qualunque");

            var (status, body) = await ctx.PostJson("/api/A2A/mailbox/inbox/archive-all" + q, "{}");
            Assert.AreEqual(System.Net.HttpStatusCode.OK, status, body);
            using (var first = System.Text.Json.JsonDocument.Parse(body))
            {
                Assert.AreEqual(0, first.RootElement.GetProperty("rounds").GetInt32(), "il giro è in corso: resta");
                Assert.AreEqual(1, first.RootElement.GetProperty("messages").GetInt32(), "solo l'avviso qualunque");
                var left = first.RootElement.GetProperty("remaining");
                Assert.AreEqual(1, left.GetProperty("messagesInRoundsInProgress").GetInt32(), "il messaggio del giro in corso resta");
                Assert.AreEqual(1, left.GetProperty("messagesAwaitingChoice").GetInt32(), "la domanda coi pulsanti resta");
                Assert.AreEqual(1, left.GetProperty("roundsInProgress").GetInt32());
                Assert.AreEqual(1, left.GetProperty("toStart").GetInt32(), "la scheda da avviare resta, e lo dice");
            }
            var (_, rounds) = await ctx.GetJson("/api/A2A/workflow/rounds" + q);
            Assert.IsFalse(rounds.RootElement.GetProperty("rounds")[0].GetProperty("archived").GetBoolean());

            await ctx.PostJson($"/api/A2A/mailbox/to-start/{held.Id}/decline", "{\"reason\":\"non adesso\"}");
            var (status2, body2) = await ctx.PostJson("/api/A2A/mailbox/inbox/archive-all" + q, "{}");
            Assert.AreEqual(System.Net.HttpStatusCode.OK, status2, body2);
            using (var second = System.Text.Json.JsonDocument.Parse(body2))
            {
                Assert.AreEqual(1, second.RootElement.GetProperty("rounds").GetInt32(), "ora il giro è fermo: si archivia");
                Assert.AreEqual(0, second.RootElement.GetProperty("remaining").GetProperty("roundsInProgress").GetInt32());
                Assert.AreEqual(0, second.RootElement.GetProperty("remaining").GetProperty("toStart").GetInt32());
            }
            var (_, after) = await ctx.GetJson("/api/A2A/workflow/rounds" + q);
            Assert.IsTrue(after.RootElement.GetProperty("rounds")[0].GetProperty("archived").GetBoolean());
        }

        [TestMethod]
        public async Task Let_the_owner_start_a_step_held_under_the_email_they_had_before()
        {
            // 15/10/2026: Marco cambia email con la scheda «da avviare»; il passo restava della vecchia e «avvia» rifiutava.
            using var ctx = new AgentCityContext();
            _ctx = ctx;
            var path = Setup(ctx, "sched-email-cambiata");
            var held = await LaunchAndWaitForHold(ctx, path);
            Assert.AreEqual("io@test.local", Round(path, held).EventsOf("scheda").Single().By);

            // Nuova email: in git e nella tabella delle responsabilità.
            ctx.SetGitEmail(path, "io-nuovo@test.local");
            var doc = Path.Combine(path, "ownership.md");
            File.WriteAllText(doc, File.ReadAllText(doc).Replace("io@test.local", "io-nuovo@test.local"));
            ctx.Factory.Services.GetRequiredService<IAgentWorkflowExecutor>().Reconcile(path, refresh: false);

            var (status, body) = await ctx.PostJson($"/api/A2A/mailbox/to-start/{held.Id}/start", "{}");
            Assert.AreEqual(System.Net.HttpStatusCode.OK, status, body);
            await WaitFor(() => Events(Round(path, held), "scheda").LastOrDefault() == RoundEventType.Done);
            Assert.AreEqual("io-nuovo@test.local", Round(path, held).EventsOf("scheda").Single(e => e.Type == RoundEventType.Started).By);
        }

        [TestMethod]
        public async Task Let_one_of_the_team_take_a_step_held_by_someone_who_no_longer_answers_for_it()
        {
            using var ctx = new AgentCityContext();
            _ctx = ctx;
            var path = Setup(ctx, "sched-prendo-io");
            var held = await LaunchAndWaitForHold(ctx, path);
            var q = "?projectPath=" + System.Uri.EscapeDataString(path);

            // Il tecnico ora è di un team: io con l'email nuova e una collega. La vecchia email non c'è più.
            ctx.SetGitEmail(path, "io-nuovo@test.local");
            var doc = Path.Combine(path, "ownership.md");
            File.WriteAllText(doc, File.ReadAllText(doc).Replace("| Ambito di tecnico | Io | io@test.local | tecnico |",
                "| Ambito di tecnico | Io | io-nuovo@test.local | tecnico |\n| Collaudo tecnico | Lia | lia@test.local | tecnico |"));
            ctx.Factory.Services.GetRequiredService<IAgentWorkflowExecutor>().Reconcile(path, refresh: false);

            var (_, rounds) = await ctx.GetJson("/api/A2A/workflow/rounds" + q);
            var roundId = rounds.RootElement.GetProperty("rounds")[0].GetProperty("id").GetString();
            var scheda = rounds.RootElement.GetProperty("rounds")[0].GetProperty("steps").EnumerateArray().Single(x => x.GetProperty("step").GetString() == "scheda");
            Assert.IsTrue(scheda.GetProperty("canTake").GetBoolean(), "rispondo dell'agente: posso prenderlo");

            var (refused, _) = await ctx.PostJson($"/api/A2A/mailbox/to-start/{held.Id}/start", "{}");
            Assert.AreEqual(System.Net.HttpStatusCode.Conflict, refused, "prima di prenderlo non è mio");

            var (taken, takenBody) = await ctx.PostJson($"/api/A2A/workflow/rounds/{roundId}/steps/scheda/take{q}", "{}");
            Assert.AreEqual(System.Net.HttpStatusCode.OK, taken, takenBody);
            var assigned = Round(path, held).EventsOf("scheda").Last(e => e.Type == RoundEventType.Assigned);
            Assert.AreEqual("io-nuovo@test.local", assigned.Owner, "il registro dice chi l'ha preso");

            var (again, _) = await ctx.PostJson($"/api/A2A/workflow/rounds/{roundId}/steps/scheda/take{q}", "{}");
            Assert.AreEqual(System.Net.HttpStatusCode.Conflict, again, "ormai è di qualcuno");

            // Il vecchio incarico è stato ritirato quando il passo è rimasto senza responsabile; preso, ne nasce uno mio.
            var mine = (await ctx.WaitForMessages(m => m.Any(x => x.ToAgent == "tecnico" && x.Id != held.Id
                && x.State == AgentMessage.StateEnum.Pending && x.DeferredReason == AgentMessage.DeferredReasonEnum.AwaitingOwner)))
                .Single(x => x.ToAgent == "tecnico" && x.Id != held.Id && x.State == AgentMessage.StateEnum.Pending);
            var (started, startedBody) = await ctx.PostJson($"/api/A2A/mailbox/to-start/{mine.Id}/start", "{}");
            Assert.AreEqual(System.Net.HttpStatusCode.OK, started, startedBody);
        }

        [TestMethod]
        public async Task Run_two_workflows_side_by_side_each_round_with_its_own()
        {
            // PW (18/10/2026): un progetto con due workflow. Ogni lancio apre il giro del workflow che ha quel lancio, e ogni
            // giro va avanti con il suo; la posta e l'elenco dei giri dicono di quale workflow sono.
            using var ctx = new AgentCityContext();
            _ctx = ctx;
            var path = Setup(ctx, "sched-due-workflow");
            Directory.CreateDirectory(Path.Combine(path, "revisione"));
            File.WriteAllText(Path.Combine(path, "revisione", "workflow.md"), "---\nmde_type: workflow\nworkflow: revisione.workflow.json\n---\n# Revisione\n");
            File.WriteAllText(Path.Combine(path, "revisione", "revisione.workflow.json"), @"{
  ""mde_workflow"": 4, ""title"": ""Revisione"",
  ""steps"": [
    { ""id"": ""rivedi"", ""agent"": ""tecnico"", ""trigger"": { ""launch"": true } },
    { ""id"": ""nota"", ""agent"": ""capo"", ""title"": ""Nota di revisione"", ""trigger"": { ""after"": [""rivedi""] },
      ""brief"": ""Scrivi la nota di revisione."" }
  ]
}");
            var meta = ctx.Factory.Services.GetRequiredService<IProjectMetadataService>();
            var city = meta.GetAgentCity(path);
            city.WorkflowDocs = new System.Collections.Generic.List<string> { "workflow.md", "revisione/workflow.md" };
            meta.SetAgentCity(path, city);

            var gara = await LaunchAndWaitForHold(ctx, path);
            await ctx.StartRound(path, "tecnico", "revisione/workflow.md");
            var messages = await ctx.WaitForMessages(m => m.Any(x => x.ToAgent == "capo" && x.WorkflowStep == "nota"));
            var nota = messages.Single(x => x.ToAgent == "capo" && x.WorkflowStep == "nota");

            Assert.AreEqual("nota", nota.WorkflowStep);
            Assert.AreNotEqual(gara.WorkflowRound, nota.WorkflowRound, "due giri, uno per workflow");
            Assert.AreEqual("revisione/revisione.workflow.json", Round(path, nota).Header.Workflow);
            Assert.AreEqual("prova.workflow.json", Round(path, gara).Header.Workflow);
            StringAssert.Contains(nota.Body, "Scrivi la nota di revisione.", "il brief del suo workflow");

            var q = "?projectPath=" + System.Uri.EscapeDataString(path);
            var (_, inbox) = await ctx.GetJson("/api/A2A/mailbox/inbox" + q);
            CollectionAssert.AreEquivalent(new[] { "Scheda tecnica", "Nota di revisione" },
                inbox.RootElement.GetProperty("toStart").EnumerateArray().Select(x => x.GetProperty("step").GetString()).ToList());
            var (_, rounds) = await ctx.GetJson("/api/A2A/workflow/rounds" + q);
            CollectionAssert.AreEquivalent(new[] { "Prova", "Revisione" },
                rounds.RootElement.GetProperty("rounds").EnumerateArray().Select(x => x.GetProperty("title").GetString()).ToList());

            // Il giro della revisione va avanti con il suo workflow.
            var (status, body) = await ctx.PostJson($"/api/A2A/mailbox/to-start/{nota.Id}/start", "{}");
            Assert.AreEqual(System.Net.HttpStatusCode.OK, status, body);
            await WaitFor(() => Events(Round(path, nota), "nota").LastOrDefault() == RoundEventType.Done);
            CollectionAssert.AreEqual(new[] { RoundEventType.Held }, Events(Round(path, gara), "scheda"), "l'altro giro non si è mosso");
        }

        [TestMethod]
        public async Task Finish_an_open_round_with_the_workflow_it_was_born_with()
        {
            // 15/10/2026: il workflow cambiato a giro aperto aggiungeva variabili ai brief e i passi rimasti si fermavano.
            using var ctx = new AgentCityContext();
            _ctx = ctx;
            var path = Setup(ctx, "sched-versione", WorkflowWithSynthesis);
            var held = await LaunchAndWaitForHold(ctx, path);
            Assert.IsNotNull(RoundLedger.LoadWorkflowSnapshot(Ledger(path), held.WorkflowRound), "il giro salva il workflow con cui nasce");

            // Il workflow cambia: la sintesi ora vuole {bando}, che questo giro non ha.
            File.WriteAllText(Path.Combine(path, "prova.workflow.json"), WorkflowWithSynthesis
                .Replace("\"title\": \"Prova\",", "\"title\": \"Prova\", \"variables\": { \"bando\": { \"description\": \"il bando\", \"from\": \"launch\" } },")
                .Replace("Scrivi la sintesi.", "Scrivi la sintesi sul bando {bando}."));

            var (status, body) = await ctx.PostJson($"/api/A2A/mailbox/to-start/{held.Id}/start", "{}");
            Assert.AreEqual(System.Net.HttpStatusCode.OK, status, body);
            var sintesi = (await ctx.WaitForMessages(m => m.Any(x => x.WorkflowStep == "sintesi"))).Single(x => x.WorkflowStep == "sintesi");
            (status, body) = await ctx.PostJson($"/api/A2A/mailbox/to-start/{sintesi.Id}/start", "{}");
            Assert.AreEqual(System.Net.HttpStatusCode.OK, status, body);
            await WaitFor(() => Events(Round(path, held), "sintesi").LastOrDefault() == RoundEventType.Done, 30000);
            StringAssert.Contains(ctx.Runner.LastRequest.ComposedPrompt, "Scrivi la sintesi.", "il brief di quando il giro è nato");
        }

        [TestMethod]
        public async Task Record_the_reason_when_the_owner_does_not_start_the_step()
        {
            using var ctx = new AgentCityContext();
            _ctx = ctx;
            var path = Setup(ctx, "sched-rifiuta");
            var held = await LaunchAndWaitForHold(ctx, path);

            var (noReason, _) = await ctx.PostJson($"/api/A2A/mailbox/to-start/{held.Id}/decline", "{\"reason\":\"  \"}");
            Assert.AreEqual(System.Net.HttpStatusCode.BadRequest, noReason, "chi l'ha chiesto deve sapere perché");

            var (status, body) = await ctx.PostJson($"/api/A2A/mailbox/to-start/{held.Id}/decline", "{\"reason\":\"lo fa lo studio esterno\"}");
            Assert.AreEqual(System.Net.HttpStatusCode.OK, status, body);

            var declined = Round(path, held).EventsOf("scheda").Last();
            Assert.AreEqual(RoundEventType.Declined, declined.Type);
            Assert.AreEqual("lo fa lo studio esterno", declined.Note);
            await Task.Delay(2500);
            Assert.AreEqual(1, ctx.Runner.Calls, "non avviato: il tecnico non parte");
        }

        [TestMethod]
        public async Task Refuse_a_message_between_agents_and_say_why_when_the_configured_workflow_is_broken()
        {
            using var ctx = new AgentCityContext();
            _ctx = ctx;
            var path = Setup(ctx, "sched-rotto", Workflow.Replace("\"brief\": \"Scrivi la scheda tecnica.\"", "\"strat\": \"ask-owner\", \"brief\": \"Scrivi la scheda tecnica.\""));

            var token = ctx.MintRunToken("capo", path, null);
            var (status, body) = await ctx.SendAuthenticated(token, "tecnico", "[INCARICO] scrivi la scheda tecnica");

            Assert.AreEqual(System.Net.HttpStatusCode.Conflict, status, body);
            StringAssert.Contains(body, "cannot be read");
            StringAssert.Contains(body, "strat");
            Assert.IsFalse(ctx.Messages().Any(m => m.ToAgent == "tecnico"));
        }

        private const string WithReply = @"{
  ""mde_workflow"": 4, ""title"": ""Gara"",
  ""variables"": { ""codice"": { ""description"": ""il bando"", ""from"": ""ricerca.avvia-giro"", ""type"": ""text"" } },
  ""steps"": [
    { ""id"": ""ricerca"", ""agent"": ""capo"", ""trigger"": { ""launch"": true } },
    { ""id"": ""scheda"", ""agent"": ""tecnico"", ""title"": ""Scheda tecnica"", ""trigger"": { ""reply"": ""avvia-giro"", ""to"": ""ricerca"" }, ""brief"": ""Scrivi la scheda tecnica sul bando {codice}."" }
  ]
}";

        [TestMethod]
        public async Task Open_one_round_per_pressed_button_with_its_own_value()
        {
            // W19: la ricerca trova due bandi, l'agente propone due pulsanti; ogni pulsante premuto apre il suo giro.
            using var ctx = new AgentCityContext();
            _ctx = ctx;
            var path = Setup(ctx, "sched-pulsanti", WithReply);
            // Si avvia il workflow e la ricerca lavora nel primo giro.
            var (_, search0) = await ctx.StartRound(path);
            var runId = await ctx.RunOf(search0);
            Assert.AreEqual(0, ctx.Messages().Count(m => m.ToAgent == "tecnico"), "senza la scelta della persona non parte niente");

            // Il messaggio della ricerca, con i due pulsanti che l'agente ha proposto.
            var conversation = SeedSearchMessage(ctx, path, runId);
            var (_, before) = await ctx.GetJson("/api/A2A/mailbox/inbox/count?projectPath=" + System.Uri.EscapeDataString(path));
            Assert.AreEqual(1, before.RootElement.GetProperty("todo").GetInt32(), "un messaggio con pulsanti non ancora premuti aspetta una decisione");
            foreach (var codice in new[] { "NC-1", "NC-2", "NC-1" })
            {
                var (status, body) = await ctx.PostJson("/api/A2A/mailbox/reply",
                    $"{{\"conversationId\":\"{conversation}\",\"body\":\"avvia {codice}\",\"choice\":true}}");
                Assert.AreEqual(System.Net.HttpStatusCode.OK, status, body);
            }

            var held = (await ctx.WaitForMessages(m => m.Count(x => x.ToAgent == "tecnico") >= 2)).Where(x => x.ToAgent == "tecnico").ToList();
            Assert.AreEqual(2, held.Count, "due bandi, due giri; lo stesso pulsante premuto due volte non ne apre un terzo");
            Assert.AreEqual(2, held.Select(h => h.WorkflowRound).Distinct().Count(), "ogni pulsante il suo giro");
            CollectionAssert.AreEquivalent(new[] { "NC-1", "NC-2" },
                held.Select(h => h.Body.Contains("NC-1") ? "NC-1" : h.Body.Contains("NC-2") ? "NC-2" : "?").ToList(), "ogni giro con il suo {codice}");
            // L'incarico della ricerca è del giro; il pulsante non manda al capo nessun altro messaggio.
            Assert.AreEqual(0, ctx.Messages().Count(m => m.ToAgent == "capo" && m.FromAgent == "user" && m.WorkflowRound == null),
                "il pulsante lo esegue lo schedulatore: il capo non riceve il messaggio");
            Assert.AreEqual(2, RoundLedger.RoundIds(Ledger(path)).Count);

            // Chi ha premuto segue i giri dal messaggio della ricerca: una riga per passo e per giro, letta dal registro.
            var (_, inbox) = await ctx.GetJson("/api/A2A/mailbox/inbox?includeRead=true&projectPath=" + System.Uri.EscapeDataString(path));
            var search = inbox.RootElement.GetProperty("messages").EnumerateArray().Single(m => m.GetProperty("fromAgent").GetString() == "capo");
            var rows = search.GetProperty("awaited").EnumerateArray().ToList();
            Assert.AreEqual(2, rows.Count, "due giri, una scheda ciascuno");
            Assert.IsTrue(rows.All(r => r.GetProperty("state").GetString() == "tostart" && r.GetProperty("label").GetString() == "Scheda tecnica"));
            Assert.IsTrue(search.GetProperty("answered").GetBoolean(), "il pulsante è stato premuto: il messaggio non è più da fare");
            Assert.AreEqual(2, inbox.RootElement.GetProperty("todo").GetInt32(), "da fare: solo i due «da avviare»");

            // La posta mostra i giri come voci: uno per bando, con i suoi passi e i turni dei suoi messaggi.
            var (_, roundsJson) = await ctx.GetJson("/api/A2A/workflow/rounds?projectPath=" + System.Uri.EscapeDataString(path));
            var rounds = roundsJson.RootElement.GetProperty("rounds").EnumerateArray().ToList();
            Assert.AreEqual(2, rounds.Count);
            CollectionAssert.AreEquivalent(new[] { "NC-1", "NC-2" }, rounds.Select(r => r.GetProperty("values")[0].GetString()).ToList());
            Assert.IsTrue(rounds.All(r => r.GetProperty("title").GetString() == "Gara" && r.GetProperty("stepsTotal").GetInt32() == 2
                                          && !r.GetProperty("finished").GetBoolean()));
            Assert.IsTrue(rounds.All(r => r.GetProperty("runs").EnumerateArray().Any(x => x.GetString() == runId)),
                "il messaggio della ricerca è di tutti e due i giri: li ha aperti lui");
        }

        private static System.Guid SeedSearchMessage(AgentCityContext ctx, string path, string runId)
        {
            var replies = System.Text.Json.JsonSerializer.Serialize(new[] { "NC-1", "NC-2" }.Select(c => new MdExplorer.Features.Agents.ResolvedReply
            {
                Id = "avvia-giro", Label = "Avvia il giro su " + c, Description = "le schede su " + c, Message = "avvia " + c,
                Values = new System.Collections.Generic.Dictionary<string, string> { ["codice"] = c },
            }).ToList());
            var mailbox = ctx.Factory.Services.GetRequiredService<IAgentMailbox>();
            var r = mailbox.Enqueue(new EnqueueRequest
            {
                ProjectPath = path, FromAgent = "capo", ToAgent = "user", Body = "[ESITO] due bandi compatibili", RunId = runId, Replies = replies,
            });
            Assert.IsTrue(r.Accepted, r.RejectionReason);
            return r.ConversationId;
        }

        private static async Task WaitFor(System.Func<bool> condition, int timeoutMs = 15000)
        {
            var deadline = System.DateTime.UtcNow.AddMilliseconds(timeoutMs);
            while (System.DateTime.UtcNow < deadline)
            {
                if (condition()) return;
                await Task.Delay(250);
            }
            Assert.IsTrue(condition(), "la condizione non si è avverata in tempo");
        }
    }
}
