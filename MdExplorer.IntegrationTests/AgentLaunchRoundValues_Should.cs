using System;
using System.IO;
using System.Linq;
using System.Net;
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
    /// 30/11/2026: un workflow con le variabili date al lancio (iniziativa, documenti…) e senza pulsanti restava fermo dopo
    /// il primo passo: la finestra di lancio dava solo un testo libero, i valori si perdevano, e i passi dopo aspettavano
    /// per sempre «nel giro manca il valore di …». Ora la finestra li chiede per nome, il giro li tiene, e arrivano.
    /// </summary>
    [TestClass]
    public class AgentLaunchRoundValues_Should
    {
        private const string Workflow = @"{
  ""mde_workflow"": 3, ""title"": ""Collaudo di prova"",
  ""variables"": {
    ""iniziativa"": ""L'iniziativa da collaudare."",
    ""documenti"": ""I requisiti da cui partire.""
  },
  ""steps"": [
    { ""id"": ""incarica"", ""agent"": ""capo"", ""skill"": ""incarica"", ""title"": ""Delimitare il collaudo"", ""trigger"": { ""launch"": true }, ""start"": ""manual"",
      ""brief"": ""Delimita il collaudo di {iniziativa}."" },
    { ""id"": ""scheda"", ""agent"": ""tecnico"", ""skill"": ""scheda"", ""title"": ""Rivedere i requisiti"", ""trigger"": { ""after"": [""incarica""] }, ""start"": ""ask-owner"",
      ""brief"": ""Rivedi i requisiti di {iniziativa} in {documenti}."" }
  ]
}";

        private static string Setup(AgentCityContext ctx, string name)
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
            File.WriteAllText(Path.Combine(path, "prova.workflow.json"), Workflow);
            var city = meta.GetAgentCity(path);
            city.WorkflowDocs = new System.Collections.Generic.List<string> { "workflow.md" };
            meta.SetAgentCity(path, city);

            ctx.Runner.Behavior = (_, __) => Task.FromResult("ok");
            return path;
        }

        private static string Launch(string path, string roundValues) => System.Text.Json.JsonSerializer.Serialize(new
        {
            projectPath = path,
            agentFilePath = Path.Combine(path, "capo.agent.md"),
            prompt = "comincia il giro",
            useWorktree = false,
        }).TrimEnd('}') + (roundValues == null ? "" : ",\"roundValues\":" + roundValues) + "}";

        [TestMethod]
        public async Task Ask_the_round_values_at_launch_and_refuse_a_launch_without_them()
        {
            using var ctx = new AgentCityContext();
            var path = Setup(ctx, "valori-chiesti");
            var q = "?projectPath=" + Uri.EscapeDataString(path) + "&agentFilePath=" + Uri.EscapeDataString(Path.Combine(path, "capo.agent.md"));

            var (_, plan) = await ctx.GetJson("/api/AgentPrompts/round-values" + q);
            Assert.AreEqual("Collaudo di prova", plan.RootElement.GetProperty("workflow").GetString());
            Assert.AreEqual("Delimitare il collaudo", plan.RootElement.GetProperty("step").GetString());
            CollectionAssert.AreEqual(new[] { "iniziativa", "documenti" },
                plan.RootElement.GetProperty("variables").EnumerateArray().Select(v => v.GetProperty("name").GetString()).ToArray());
            Assert.AreEqual("I requisiti da cui partire.", plan.RootElement.GetProperty("variables")[1].GetProperty("description").GetString());

            var (status, body) = await ctx.PostJson("/api/AgentPrompts/launch", Launch(path, "{\"iniziativa\":\"Acme\"}"));
            Assert.AreEqual(HttpStatusCode.BadRequest, status, body);
            StringAssert.Contains(body, "{documenti}", "dice quale valore manca");
            Assert.AreEqual(0, ctx.Runner.Calls, "senza i valori il giro non si apre: nessun turno");

            // Un agente che non apre giri non ha niente da chiedere.
            var (_, none) = await ctx.GetJson("/api/AgentPrompts/round-values?projectPath=" + Uri.EscapeDataString(path)
                + "&agentFilePath=" + Uri.EscapeDataString(Path.Combine(path, "tecnico.agent.md")));
            Assert.AreEqual(System.Text.Json.JsonValueKind.Null, none.RootElement.GetProperty("workflow").ValueKind);
        }

        [TestMethod]
        public async Task Carry_the_values_given_at_launch_to_the_first_agent_and_to_the_steps_after()
        {
            using var ctx = new AgentCityContext();
            var path = Setup(ctx, "valori-portati");

            var (status, body) = await ctx.PostJson("/api/AgentPrompts/launch",
                Launch(path, "{\"iniziativa\":\" Acme \",\"documenti\":\"docs/requisiti.md\",\"estraneo\":\"x\"}"));
            Assert.AreEqual(HttpStatusCode.OK, status, body);

            // Prima del 30/11 il passo dopo restava fermo: «nel giro manca il valore di {iniziativa}, {documenti}».
            var messages = await ctx.WaitForMessages(m => m.Any(x => x.ToAgent == "tecnico" && x.WorkflowRound != null));
            var held = messages.Single(x => x.ToAgent == "tecnico");
            Assert.AreEqual(AgentMessage.DeferredReasonEnum.AwaitingOwner, held.DeferredReason);
            StringAssert.Contains(held.Body, "Rivedi i requisiti di Acme in docs/requisiti.md.");

            // Il primo agente (l'unico che ha lavorato: il tecnico aspetta) riceve le sue indicazioni compilate, accanto al testo.
            Assert.AreEqual(1, ctx.Runner.Calls);
            StringAssert.Contains(ctx.Runner.LastRequest.ComposedPrompt, "comincia il giro");
            StringAssert.Contains(ctx.Runner.LastRequest.ComposedPrompt, "Delimita il collaudo di Acme.");

            // Il giro tiene i valori nel suo avvio: solo quelli del workflow, ripuliti.
            var round = RoundLedger.Load(ctx.Factory.Services.GetRequiredService<IRoundStore>().Root(path), held.WorkflowRound);
            var started = round.EventsOf("incarica").Single(e => e.Type == RoundEventType.Started);
            CollectionAssert.AreEquivalent(new[] { "iniziativa", "documenti" }, started.Values.Keys.ToArray());
            Assert.AreEqual("Acme", round.Variables["iniziativa"]);
        }

        /// <summary>«Annulla il giro» (30/11/2026): lo annulla chi l'ha lanciato; l'incarico in attesa esce dalla posta, il giro si archivia.</summary>
        [TestMethod]
        public async Task Cancel_a_round_only_by_who_launched_it_and_clear_what_is_waiting()
        {
            using var ctx = new AgentCityContext();
            var path = Setup(ctx, "giro-annullato");
            var (status, body) = await ctx.PostJson("/api/AgentPrompts/launch",
                Launch(path, "{\"iniziativa\":\"Acme\",\"documenti\":\"docs/requisiti.md\"}"));
            Assert.AreEqual(HttpStatusCode.OK, status, body);
            var held = (await ctx.WaitForMessages(m => m.Any(x => x.ToAgent == "tecnico" && x.WorkflowRound != null))).Single(x => x.ToAgent == "tecnico");
            var cancel = "/api/A2A/mailbox/rounds/" + held.WorkflowRound + "/cancel?projectPath=" + Uri.EscapeDataString(path);

            // La posta mostra «Annulla il giro» solo se l'elenco dei giri dice che lo puoi annullare (01/12/2026: il
            // servizio lo calcolava ma non lo mandava, e il pulsante non compariva a nessuno).
            async Task<System.Text.Json.JsonElement> Listed()
            {
                var (_, rounds) = await ctx.GetJson("/api/A2A/workflow/rounds?projectPath=" + Uri.EscapeDataString(path));
                return rounds.RootElement.GetProperty("rounds").EnumerateArray().Single(r => r.GetProperty("id").GetString() == held.WorkflowRound).Clone();
            }
            Assert.IsTrue((await Listed()).GetProperty("canCancel").GetBoolean(), "chi l'ha lanciato lo può annullare");

            ctx.SetGitEmail(path, "altro@test.local");
            Assert.IsFalse((await Listed()).GetProperty("canCancel").GetBoolean(), "un altro no");
            (status, body) = await ctx.PostJson(cancel, "{\"note\":\"non tocca a me\"}");
            Assert.AreEqual(HttpStatusCode.Forbidden, status, body);
            StringAssert.Contains(body, "io@test.local", "dice chi lo può annullare");

            ctx.SetGitEmail(path, "io@test.local");
            (status, body) = await ctx.PostJson(cancel, "{\"note\":\"lanciato per sbaglio\"}");
            Assert.AreEqual(HttpStatusCode.OK, status, body);

            var listed = await Listed();
            Assert.IsTrue(listed.GetProperty("cancelled").GetBoolean());
            Assert.IsFalse(listed.GetProperty("canCancel").GetBoolean(), "annullato: non si annulla due volte");
            Assert.AreEqual("lanciato per sbaglio", listed.GetProperty("cancelNote").GetString());

            var after = ctx.Messages().Single(x => x.Id == held.Id);
            Assert.AreEqual(AgentMessage.StateEnum.Failed, after.State, "l'incarico da avviare esce dalla posta");
            StringAssert.Contains(after.Error, "lanciato per sbaglio");

            var workflow = ctx.Factory.Services.GetRequiredService<IAgentWorkflowExecutor>();
            var summary = workflow.Rounds(path).Single(r => r.Id == held.WorkflowRound);
            Assert.IsTrue(summary.Cancelled);
            Assert.IsFalse(summary.CanCancel, "già annullato");
            Assert.AreEqual("io@test.local", summary.CancelledBy);
            Assert.IsTrue(workflow.IsCancelled(path, held.WorkflowRound));
            Assert.ThrowsExactly<InvalidOperationException>(() => workflow.OnOwnerStarted(after), "un passo di un giro annullato non si avvia");
        }
    }
}
