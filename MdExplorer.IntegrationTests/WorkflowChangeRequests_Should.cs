using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text.Json;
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
    /// «Il passo in vista», F4 e F5: una modifica fra due passi la chiede chiunque e la fa chi risponde dell'agente toccato
    /// (D7); fatta a giro aperto, vale subito per i passi non ancora partiti (D8); un cambio dei passi vale dal giro dopo.
    /// </summary>
    [TestClass]
    public class WorkflowChangeRequests_Should
    {
        private static string Workflow(string scheda = "Valuta la gara.", string sintesi = "Fai la sintesi.", string extra = "") => @"{
  ""mde_workflow"": 4, ""title"": ""Prova"",
  ""steps"": [
    { ""id"": ""incarica"", ""agent"": ""capo"", ""trigger"": { ""launch"": true } },
    { ""id"": ""scheda"", ""agent"": ""tecnico"", ""title"": ""Scheda tecnica"", ""trigger"": { ""after"": [""incarica""] },
      ""brief"": """ + scheda + @""" },
    { ""id"": ""sintesi"", ""agent"": ""revisore"", ""title"": ""Sintesi"", ""trigger"": { ""after"": [""scheda""] },
      ""brief"": """ + sintesi + @""" }" + extra + @"
  ]
}";

        /// <summary>«io» risponde di capo e revisore; del tecnico risponde <paramref name="tecnicoOwner"/>.</summary>
        private static string Setup(AgentCityContext ctx, string name, string tecnicoOwner)
        {
            var (_, path) = ctx.SeedProject(name);
            ctx.SetGitEmail(path, "io@test.local");
            var meta = ctx.Factory.Services.GetRequiredService<IProjectMetadataService>();
            meta.SetAgentCity(path, new MdExplorer.Service.Models.AgentCityConfig { Enabled = true, UseAgentWorktrees = false });
            ctx.WriteLlmCitizen(path, "capo", "Chi incarica", new[] { "user" }, jobs: AgentCityContext.CapoJobs);
            ctx.WriteLlmCitizen(path, "tecnico", "Chi scrive la scheda", new[] { "capo", "user" }, jobs: AgentCityContext.TecnicoJobs(false));
            ctx.WriteLlmCitizen(path, "revisore", "Chi fa la sintesi", new[] { "tecnico", "user" }, jobs: AgentCityContext.TecnicoJobs(false));
            ctx.IndexAgentFiles(path);
            foreach (var a in new[] { "capo", "tecnico", "revisore" }) ctx.Trust(path, a);
            ctx.OwnAgents(path, "capo", "revisore");
            File.AppendAllText(Path.Combine(path, "ownership.md"), $"| Ambito tecnico | Anna Prova | {tecnicoOwner} | tecnico |\n");

            File.WriteAllText(Path.Combine(path, "workflow.md"), "---\nmde_type: workflow\nworkflow: prova.workflow.json\n---\n# Prova\n");
            File.WriteAllText(Path.Combine(path, "prova.workflow.json"), Workflow());
            var city = meta.GetAgentCity(path);
            city.WorkflowDocs = new List<string> { "workflow.md" };
            meta.SetAgentCity(path, city);
            ctx.Runner.Behavior = (_, __) => Task.FromResult("ok");
            return path;
        }

        private static string Q(string path) => "projectPath=" + Uri.EscapeDataString(path);

        private static async Task<JsonElement[]> Changes(AgentCityContext ctx, string path)
        {
            var (status, json) = await ctx.GetJson("/api/A2A/workflow/changes?" + Q(path));
            Assert.AreEqual(HttpStatusCode.OK, status);
            return json.RootElement.EnumerateArray().ToArray();
        }

        [TestMethod]
        public async Task Reach_who_answers_for_the_touched_agent_and_come_back_decided()
        {
            using var ctx = new AgentCityContext();
            var path = Setup(ctx, "modifica-due-persone", "anna@test.local");
            var executor = ctx.Factory.Services.GetRequiredService<IAgentWorkflowExecutor>();

            // «io» lavora sulla sintesi e gli manca qualcosa dalla scheda, che è di Anna.
            var (status, body) = await ctx.PostJson("/api/A2A/workflow/changes", JsonSerializer.Serialize(new
            {
                projectPath = path, workflow = "workflow.md", step = "sintesi", other = "scheda", direction = "before",
                what = "Serve anche il punteggio stimato", why = "La sintesi lo confronta con la soglia",
            }));
            Assert.AreEqual(HttpStatusCode.OK, status, body);
            var asked = JsonDocument.Parse(body).RootElement;
            var id = asked.GetProperty("id").GetString();
            Assert.IsFalse(asked.GetProperty("mine").GetBoolean(), "non tocca a chi chiede");
            Assert.AreEqual("anna@test.local", asked.GetProperty("owners")[0].GetProperty("email").GetString());
            Assert.AreEqual("Scheda tecnica", asked.GetProperty("otherLabel").GetString());

            // Chi ha chiesto la vede fra le sue, aperta; non può deciderla lui.
            var mine = await Changes(ctx, path);
            Assert.AreEqual(1, mine.Length);
            Assert.AreEqual("pending", mine[0].GetProperty("status").GetString());
            (status, body) = await ctx.PostJson($"/api/A2A/workflow/changes/{id}/decide", JsonSerializer.Serialize(new { projectPath = path, done = true }));
            Assert.AreEqual(HttpStatusCode.BadRequest, status, "la fa chi risponde dell'agente toccato");
            StringAssert.Contains(body, "Anna Prova");

            // Nel passo da vicino il legame chiesto è tratteggiato, con chi deve farlo.
            var view = executor.WorkflowMap(path, "workflow.md", null, "sintesi", closeUp: true);
            StringAssert.Contains(view.Plantuml, "Serve anche il punteggio stimato");
            StringAssert.Contains(view.Plantuml, "Anna Prova");
            StringAssert.Contains(view.Plantuml, ",dashed].> ");

            // Sul computer di Anna: la richiesta è da fare, con chi l'ha chiesta e perché.
            ctx.SetGitEmail(path, "anna@test.local");
            var hers = await Changes(ctx, path);
            Assert.AreEqual(1, hers.Length);
            Assert.IsTrue(hers[0].GetProperty("mine").GetBoolean());
            Assert.AreEqual("io@test.local", hers[0].GetProperty("by").GetString());
            var briefing = executor.ChangeBriefing(path, id);
            StringAssert.Contains(briefing, "Serve anche il punteggio stimato");
            StringAssert.Contains(briefing, "tecnico");
            StringAssert.Contains(briefing, "prova.workflow.json");

            (status, body) = await ctx.PostJson($"/api/A2A/workflow/changes/{id}/decide", JsonSerializer.Serialize(new { projectPath = path, done = false }));
            Assert.AreEqual(HttpStatusCode.BadRequest, status, "un no senza perché non si accetta");
            (status, body) = await ctx.PostJson($"/api/A2A/workflow/changes/{id}/decide", JsonSerializer.Serialize(new { projectPath = path, done = true, note = "Aggiunto il valore punteggio" }));
            Assert.AreEqual(HttpStatusCode.OK, status, body);
            Assert.AreEqual(0, (await Changes(ctx, path)).Length, "fatta: esce dalla posta di Anna");

            // Di nuovo da chi ha chiesto: vede l'esito, poi la toglie.
            ctx.SetGitEmail(path, "io@test.local");
            var back = await Changes(ctx, path);
            Assert.AreEqual("done", back.Single().GetProperty("status").GetString());
            Assert.AreEqual("Aggiunto il valore punteggio", back.Single().GetProperty("note").GetString());
            (status, body) = await ctx.PostJson($"/api/A2A/workflow/changes/{id}/seen", JsonSerializer.Serialize(new { projectPath = path }));
            Assert.AreEqual(HttpStatusCode.OK, status, body);
            Assert.AreEqual(0, (await Changes(ctx, path)).Length);
            Assert.IsFalse(executor.WorkflowMap(path, "workflow.md", null, "sintesi", closeUp: true).Plantuml.Contains("Serve anche il punteggio"), "fatta: niente più tratteggio");
        }

        [TestMethod]
        public async Task Apply_a_change_at_once_to_the_steps_of_an_open_round_that_have_not_started()
        {
            using var ctx = new AgentCityContext();
            var path = Setup(ctx, "modifica-vale-subito", "io@test.local");
            var prompts = new List<string>();
            ctx.Runner.Behavior = (req, _) => { lock (prompts) prompts.Add(req.AgentName + "|" + req.ComposedPrompt); return Task.FromResult("ok"); };

            var (round, _) = await ctx.StartRound(path);
            var held = (await ctx.WaitForMessages(m => m.Any(x => x.ToAgent == "tecnico" && x.WorkflowRound == round))).Single(x => x.ToAgent == "tecnico");
            Assert.AreEqual(AgentMessage.DeferredReasonEnum.AwaitingOwner, held.DeferredReason);

            // Dal passo fermo si chiede una modifica; chi risponde (qui la stessa persona) cambia il workflow e dice «fatta».
            var (status, body) = await ctx.PostJson("/api/A2A/workflow/changes", JsonSerializer.Serialize(new
            {
                projectPath = path, round, step = "sintesi", other = "scheda", direction = "before", what = "La scheda guardi anche i rischi",
            }));
            Assert.AreEqual(HttpStatusCode.OK, status, body);
            var id = JsonDocument.Parse(body).RootElement.GetProperty("id").GetString();

            File.WriteAllText(Path.Combine(path, "prova.workflow.json"), Workflow(scheda: "Valuta la gara e i rischi.", sintesi: "Fai la sintesi con i rischi."));
            (status, body) = await ctx.PostJson($"/api/A2A/workflow/changes/{id}/decide", JsonSerializer.Serialize(new { projectPath = path, done = true }));
            Assert.AreEqual(HttpStatusCode.OK, status, body);
            Assert.IsTrue(JsonDocument.Parse(body).RootElement.GetProperty("adopted").GetBoolean(), body);

            // Il giro ha il workflow nuovo, e il passo non ancora partito lavora con quello.
            var ledger = ctx.Factory.Services.GetRequiredService<IRoundStore>().Root(path);
            StringAssert.Contains(RoundLedger.LoadWorkflowSnapshot(ledger, round), "Valuta la gara e i rischi.", body);
            (status, body) = await ctx.PostJson($"/api/A2A/mailbox/to-start/{held.Id}/start", "{}");
            Assert.AreEqual(HttpStatusCode.OK, status, body);
            await ctx.WaitForMessages(m => m.Any(x => x.ToAgent == "revisore" && x.WorkflowRound == round));
            lock (prompts) Assert.IsTrue(prompts.Any(p => p.StartsWith("tecnico|") && p.Contains("Valuta la gara e i rischi.")), "il tecnico parte con l'incarico nuovo: " + string.Join(" /// ", prompts));
            var next = ctx.Messages().Single(x => x.ToAgent == "revisore" && x.WorkflowRound == round);
            StringAssert.Contains(next.Body, "Fai la sintesi con i rischi.");

            // Un passo in più non entra nel giro aperto: vale dal giro dopo, e il giro resta com'è.
            File.WriteAllText(Path.Combine(path, "prova.workflow.json"), Workflow(scheda: "Valuta la gara e i rischi.", sintesi: "Fai la sintesi con i rischi.",
                extra: @",
    { ""id"": ""chiusura"", ""agent"": ""capo"", ""trigger"": { ""after"": [""sintesi""] } }"));
            (status, body) = await ctx.PostJson($"/api/A2A/workflow/rounds/{round}/adopt?" + Q(path), "{}");
            Assert.AreEqual(HttpStatusCode.OK, status, body);
            Assert.IsFalse(JsonDocument.Parse(body).RootElement.GetProperty("adopted").GetBoolean(), body);
            Assert.IsFalse(RoundLedger.LoadWorkflowSnapshot(ledger, round).Contains("chiusura"));
        }

        private static string Git(string cwd, params string[] args)
        {
            var psi = new System.Diagnostics.ProcessStartInfo("git") { WorkingDirectory = cwd, RedirectStandardOutput = true, RedirectStandardError = true };
            foreach (var x in new[] { "-c", "user.name=Io", "-c", "user.email=io@test.local", "-c", "commit.gpgsign=false" }.Concat(args)) psi.ArgumentList.Add(x);
            using var p = System.Diagnostics.Process.Start(psi);
            var o = p.StandardOutput.ReadToEnd(); p.StandardError.ReadToEnd(); p.WaitForExit();
            return o.Trim();
        }

        /// <summary>Il giro con il suo ramo (come nel demo): la modifica vale quando è pubblicata nel ramo del giro, non nella cartella.</summary>
        [TestMethod]
        public async Task Take_the_change_from_the_round_branch_when_the_round_has_its_own()
        {
            using var ctx = new AgentCityContext();
            var path = Setup(ctx, "modifica-ramo-del-giro", "io@test.local");
            var prompts = new List<string>();
            ctx.Runner.Behavior = (req, _) => { lock (prompts) prompts.Add(req.AgentName + "|" + req.ComposedPrompt); return Task.FromResult("ok"); };
            var origin = Path.Combine(ctx.Factory.DataDir, "origins", Path.GetFileName(path) + ".git");
            Directory.CreateDirectory(origin); Git(origin, "init", "-q", "--bare", "-b", "main");
            Git(path, "add", "-A"); Git(path, "commit", "-qm", "base");
            Git(path, "remote", "add", "origin", origin); Git(path, "push", "-q", "-u", "origin", "main");

            var (status, body) = await ctx.PostJson("/api/A2A/workflow/start", JsonSerializer.Serialize(new { projectPath = path, workflow = "workflow.md", values = new { }, ownBranch = true }));
            Assert.AreEqual(HttpStatusCode.OK, status, body);
            var started = JsonDocument.Parse(body).RootElement;
            var round = started.GetProperty("round").GetString();
            var branch = started.GetProperty("branch").GetString();
            var first = (await ctx.WaitForMessages(m => m.Any(x => x.ToAgent == "capo" && x.WorkflowRound == round))).Single(x => x.ToAgent == "capo" && x.WorkflowRound == round);
            if (first.DeferredReason == AgentMessage.DeferredReasonEnum.AwaitingOwner)
                Assert.AreEqual(HttpStatusCode.OK, (await ctx.PostJson($"/api/A2A/mailbox/to-start/{first.Id}/start", "{}")).Status);
            var held = (await ctx.WaitForMessages(m => m.Any(x => x.ToAgent == "tecnico" && x.WorkflowRound == round))).Single(x => x.ToAgent == "tecnico" && x.WorkflowRound == round);

            // Cambiato solo nella cartella: il giro legge il suo ramo, e lì non è cambiato niente.
            File.WriteAllText(Path.Combine(path, "prova.workflow.json"), Workflow(scheda: "Valuta la gara e i rischi."));
            (status, body) = await ctx.PostJson($"/api/A2A/workflow/rounds/{round}/adopt?" + Q(path), "{}");
            Assert.AreEqual(HttpStatusCode.OK, status, body);
            Assert.AreEqual(0, JsonDocument.Parse(body).RootElement.GetProperty("changed").GetArrayLength(), body);
            Git(path, "checkout", "-q", "--", "prova.workflow.json");

            // Pubblicato nel ramo del giro (da un'altra copia, come farebbe la copia del giro): adesso vale.
            var clone = Path.Combine(ctx.Factory.DataDir, "cloni", Path.GetFileName(path));
            Directory.CreateDirectory(Path.GetDirectoryName(clone));
            Git(Path.GetDirectoryName(clone), "clone", "-q", "--branch", branch, origin, clone);
            File.WriteAllText(Path.Combine(clone, "prova.workflow.json"), Workflow(scheda: "Valuta la gara e i rischi."));
            Git(clone, "commit", "-qam", "il criterio nuovo"); Git(clone, "push", "-q", "origin", branch);

            (status, body) = await ctx.PostJson($"/api/A2A/workflow/rounds/{round}/adopt?" + Q(path), "{}");
            Assert.AreEqual(HttpStatusCode.OK, status, body);
            Assert.IsTrue(JsonDocument.Parse(body).RootElement.GetProperty("adopted").GetBoolean(), body);
            Assert.AreEqual(1, JsonDocument.Parse(body).RootElement.GetProperty("changed").GetArrayLength(), body);

            (status, body) = await ctx.PostJson($"/api/A2A/mailbox/to-start/{held.Id}/start", "{}");
            Assert.AreEqual(HttpStatusCode.OK, status, body);
            await ctx.WaitForMessages(m => m.Any(x => x.ToAgent == "revisore" && x.WorkflowRound == round));
            lock (prompts) Assert.IsTrue(prompts.Any(p => p.StartsWith("tecnico|") && p.Contains("Valuta la gara e i rischi.")), "il tecnico parte con l'incarico nuovo");
        }
    }
}
