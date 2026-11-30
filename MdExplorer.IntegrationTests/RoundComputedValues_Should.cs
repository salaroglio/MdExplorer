using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using MdExplorer.Features.Agents.Workflow.Scheduler;
using MdExplorer.IntegrationTests.Infrastructure;
using MdExplorer.Services;
using MdExplorer.Services.AgentRun;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MdExplorer.IntegrationTests
{
    /// <summary>
    /// I valori calcolati da un agente (metodo del 30/11/2026, F3): il passo li dichiara, l'agente li consegna con
    /// <c>SetRoundValue</c> durante il turno, MDE li scrive alla fine nel registro e i passi dopo li ricevono. Senza un
    /// valore dichiarato il passo non finisce, e lo dice.
    /// </summary>
    [TestClass]
    public class RoundComputedValues_Should
    {
        private const string Workflow = @"{
  ""mde_workflow"": 4, ""title"": ""Valori calcolati"",
  ""variables"": {
    ""iniziativa"": { ""description"": ""L'iniziativa"", ""from"": ""launch"" },
    ""esito"":      { ""description"": ""L'esito della scheda"", ""from"": ""scheda"" }
  },
  ""steps"": [
    { ""id"": ""incarica"", ""agent"": ""capo"", ""skill"": ""incarica"", ""trigger"": { ""launch"": true }, ""start"": ""manual"",
      ""brief"": ""Delimita {iniziativa}."" },
    { ""id"": ""scheda"", ""agent"": ""tecnico"", ""skill"": ""scheda"", ""trigger"": { ""after"": [""incarica""] }, ""start"": ""auto"",
      ""brief"": ""Valuta {iniziativa}."" },
    { ""id"": ""sintesi"", ""agent"": ""capo"", ""skill"": ""sintesi"", ""trigger"": { ""after"": [""scheda""] }, ""start"": ""auto"",
      ""brief"": ""Sintesi con esito {esito}."" }
  ]
}";

        private const string TecnicoJobs =
            "  skills:\n" +
            "    - id: scheda\n" +
            "      values:\n" +
            "        - { id: esito, description: verde giallo o rosso }\n";

        private static string Setup(AgentCityContext ctx, string name)
        {
            var (_, path) = ctx.SeedProject(name);
            ctx.SetGitEmail(path, "io@test.local");
            var meta = ctx.Factory.Services.GetRequiredService<IProjectMetadataService>();
            meta.SetAgentCity(path, new MdExplorer.Service.Models.AgentCityConfig { Enabled = true, UseAgentWorktrees = false });
            ctx.WriteLlmCitizen(path, "capo", "Chi incarica", new[] { "user" }, jobs: AgentCityContext.CapoJobs);
            ctx.WriteLlmCitizen(path, "tecnico", "Chi valuta", new[] { "capo", "user" }, jobs: TecnicoJobs);
            ctx.IndexAgentFiles(path);
            ctx.Trust(path, "capo");
            ctx.Trust(path, "tecnico");
            ctx.OwnAgents(path, "capo", "tecnico");
            File.WriteAllText(Path.Combine(path, "workflow.md"), "---\nmde_type: workflow\nworkflow: prova.workflow.json\n---\n# Prova\n");
            File.WriteAllText(Path.Combine(path, "prova.workflow.json"), Workflow);
            var city = meta.GetAgentCity(path);
            city.WorkflowDocs = new System.Collections.Generic.List<string> { "workflow.md" };
            meta.SetAgentCity(path, city);
            return path;
        }

        private static Task<(HttpStatusCode Status, string Body)> Launch(AgentCityContext ctx, string path) => ctx.PostJson("/api/AgentPrompts/launch",
            System.Text.Json.JsonSerializer.Serialize(new
            {
                projectPath = path, agentFilePath = Path.Combine(path, "capo.agent.md"), prompt = "comincia", useWorktree = false,
                roundValues = new { iniziativa = "Acme" },
            }));

        /// <summary>Quello che farebbe lo strumento MCP: il RunToken dell'ambiente del turno, nell'intestazione.</summary>
        private static async Task<(HttpStatusCode Status, string Body)> SetValue(AgentCityContext ctx, MdExplorer.Features.Agents.AgentTurnRequest turn, string name, string value)
        {
            using var req = new HttpRequestMessage(HttpMethod.Post, "/api/A2A/workflow/round-value")
            {
                Content = new StringContent(System.Text.Json.JsonSerializer.Serialize(new { name, value }), Encoding.UTF8, "application/json"),
            };
            req.Headers.Add("X-MDE-Run-Token", turn.Environment["MDE_RUN_TOKEN"]);
            var resp = await ctx.Client.SendAsync(req);
            return (resp.StatusCode, await resp.Content.ReadAsStringAsync());
        }

        private static RoundState Round(AgentCityContext ctx, string path, string id)
            => RoundLedger.Load(ctx.Factory.Services.GetRequiredService<IRoundStore>().Root(path), id);

        [TestMethod]
        public async Task Carry_a_value_the_agent_computed_to_the_step_after()
        {
            using var ctx = new AgentCityContext();
            var path = Setup(ctx, "valore-calcolato");
            string refused = null, accepted = null, assignment = null;
            ctx.Runner.Behavior = async (turn, _) =>
            {
                if (turn.AgentName != "tecnico") return "ok";
                assignment = turn.ComposedPrompt;
                refused = (await SetValue(ctx, turn, "colore", "verde")).Body;
                accepted = (await SetValue(ctx, turn, "esito", " verde ")).Body;
                return "ok";
            };

            var (status, body) = await Launch(ctx, path);
            Assert.AreEqual(HttpStatusCode.OK, status, body);

            var messages = await ctx.WaitForMessages(m => m.Any(x => x.ToAgent == "capo" && x.WorkflowStep == "sintesi"));
            StringAssert.Contains(messages.Single(x => x.WorkflowStep == "sintesi").Body, "Sintesi con esito verde.");

            StringAssert.Contains(assignment, "SetRoundValue", "l'incarico dice come consegnarlo");
            StringAssert.Contains(assignment, "esito: verde giallo o rosso");
            // Un nome sbagliato torna all'agente con i nomi giusti (il testo segue la lingua dell'interfaccia).
            StringAssert.Contains(refused, "«colore»");
            StringAssert.Contains(refused, "esito");
            StringAssert.Contains(accepted, "\"delivered\":true");

            var round = Round(ctx, path, messages.Single(x => x.WorkflowStep == "sintesi").WorkflowRound);
            var done = round.EventsOf("scheda").Single(e => e.Type == RoundEventType.Done);
            Assert.AreEqual("verde", done.Values["esito"]);
            Assert.AreEqual("verde", round.Variables["esito"]);
        }

        [TestMethod]
        public async Task Fail_the_step_that_finishes_without_its_value()
        {
            using var ctx = new AgentCityContext();
            var path = Setup(ctx, "valore-mancante");
            ctx.Runner.Behavior = (_, __) => Task.FromResult("ok");

            var (status, body) = await Launch(ctx, path);
            Assert.AreEqual(HttpStatusCode.OK, status, body);

            var scheda = (await ctx.WaitForMessages(m => m.Any(x => x.ToAgent == "tecnico" && x.WorkflowRound != null))).Single(x => x.ToAgent == "tecnico");
            RoundEvent failed = null;
            for (var i = 0; i < 100 && failed == null; i++)
            {
                failed = Round(ctx, path, scheda.WorkflowRound).EventsOf("scheda").FirstOrDefault(e => e.Type == RoundEventType.Failed);
                if (failed == null) await Task.Delay(100);
            }
            Assert.IsNotNull(failed, "il passo doveva fallire");
            StringAssert.Contains(failed.Note, "esito");
            StringAssert.Contains(failed.Note, "SetRoundValue");
            Assert.IsFalse(ctx.Messages().Any(x => x.WorkflowStep == "sintesi"), "la sintesi non parte sul vuoto");
        }

        /// <summary>Ha consegnato il documento ma non il valore: la consegna si rifiuta con il perché, e si può far ripartire.</summary>
        [TestMethod]
        public async Task Reject_a_delivery_that_came_without_its_value()
        {
            using var ctx = new AgentCityContext();
            var path = Setup(ctx, "consegna-senza-valore");
            File.WriteAllText(Path.Combine(path, "tecnico.agent.md"), File.ReadAllText(Path.Combine(path, "tecnico.agent.md"))
                .Replace("      values:\n", "      outputs:\n        - { id: scheda, path: schede/tecnica.md }\n      values:\n"));
            File.WriteAllText(Path.Combine(path, "prova.workflow.json"), Workflow.Replace(@"""trigger"": { ""after"": [""incarica""] }, ""start"": ""auto""", @"""trigger"": { ""after"": [""incarica""] }, ""start"": ""ask-owner"""));
            Directory.CreateDirectory(Path.Combine(path, "schede"));   // la cartella di un'uscita esiste, con il suo README
            File.WriteAllText(Path.Combine(path, "schede", "README.md"), "# Schede\n");
            ctx.IndexAgentFiles(path);
            ctx.Trust(path, "tecnico");
            ctx.Runner.Behavior = (_, __) => Task.FromResult("ok");

            var (status, body) = await Launch(ctx, path);
            Assert.AreEqual(HttpStatusCode.OK, status, body);
            var held = (await ctx.WaitForMessages(m => m.Any(x => x.ToAgent == "tecnico" && x.WorkflowRound != null))).Single(x => x.ToAgent == "tecnico");

            // Il turno del tecnico, come lo chiude la posta: parte, consegna il documento, non il valore.
            var workflow = ctx.Factory.Services.GetRequiredService<IAgentWorkflowExecutor>();
            workflow.OnOwnerStarted(held);
            var run = Guid.NewGuid().ToString("N");
            var request = ctx.Factory.Services.GetRequiredService<IAgentMergeRequestService>().Open(path, "tecnico", "agent/tecnico/prova", "agent/tecnico/prova", "abc123",
                new[] { new ChangedFile { Change = "added", Path = "schede/tecnica.md" } }, run);
            workflow.OnRunEnded(path, "tecnico", run, held.Id, request, true, null);

            var round = Round(ctx, path, held.WorkflowRound);
            var events = round.EventsOf("scheda").Select(e => e.Type).ToList();
            CollectionAssert.AreEqual(new[] { RoundEventType.Held, RoundEventType.Started, RoundEventType.Delivered, RoundEventType.Rejected }, events, string.Join(",", events));
            StringAssert.Contains(round.EventsOf("scheda").Last().Note, "esito");

            var decided = ctx.Factory.Services.GetRequiredService<IAgentMergeRequestService>().Get(request.Id);
            Assert.AreEqual(MdExplorer.Abstractions.Entities.UserDB.AgentMergeRequest.StatusEnum.Rejected, decided.Status);
            StringAssert.Contains(decided.Note, "SetRoundValue", "chi la fa ripartire vede perché, e l'agente lo riceve");
        }

        [TestMethod]
        public async Task Refuse_a_value_without_a_run_token()
        {
            using var ctx = new AgentCityContext();
            var (status, body) = await ctx.PostJson("/api/A2A/workflow/round-value", "{\"name\":\"esito\",\"value\":\"verde\"}");

            Assert.AreEqual(HttpStatusCode.Unauthorized, status, body);
        }
    }
}
