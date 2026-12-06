using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using MdExplorer.Abstractions.Entities.UserDB;
using MdExplorer.Features.Agents;
using MdExplorer.Features.Agents.Workflow;
using MdExplorer.Features.Agents.Workflow.Scheduler;
using MdExplorer.IntegrationTests.Infrastructure;
using MdExplorer.Services;
using MdExplorer.Services.AgentRun;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MdExplorer.IntegrationTests
{
    /// <summary>
    /// «Torna al passo» (D17 del ramo del workflow, 06/12/2026): dalla consegna della scheda si torna alla ricerca con una
    /// nota. La consegna si chiude, la ricerca riparte con la nota; la scheda si rifà dopo; la sintesi, già fatta e figlia
    /// della ricerca, la decide chi ne risponde: «Rifai» o «Tieni il mio lavoro».
    /// </summary>
    [TestClass]
    public class RoundReturn_Should
    {
        private const string Me = "io@test.local";

        private const string Workflow = @"{
  ""mde_workflow"": 3, ""title"": ""Gara"",
  ""steps"": [
    { ""id"": ""ricerca"", ""agent"": ""capo"", ""skill"": ""ricerca"", ""title"": ""Ricerca"", ""trigger"": { ""launch"": true }, ""start"": ""manual"" },
    { ""id"": ""scheda"", ""agent"": ""tecnico"", ""skill"": ""scheda"", ""title"": ""Scheda tecnica"", ""trigger"": { ""after"": [""ricerca""] },
      ""start"": ""ask-owner"", ""brief"": ""Scrivi la scheda tecnica."" },
    { ""id"": ""sintesi"", ""agent"": ""capo"", ""skill"": ""sintesi"", ""title"": ""Sintesi"", ""trigger"": { ""after"": [""ricerca""] },
      ""start"": ""ask-owner"", ""brief"": ""Scrivi la sintesi."" }
  ]
}";

        private static string Setup(AgentCityContext ctx, string name)
        {
            var (_, path) = ctx.SeedProject(name);
            var origin = Path.Combine(ctx.Factory.DataDir, "origins", name + ".git");
            Directory.CreateDirectory(origin);
            Git(origin, "init", "--bare", "-b", "main");
            Git(path, "init", "-b", "main");
            Git(path, "config", "user.email", Me);
            Git(path, "config", "user.name", "Io");
            Git(path, "config", "commit.gpgsign", "false");
            Git(path, "remote", "add", "origin", origin);

            var meta = ctx.Factory.Services.GetRequiredService<IProjectMetadataService>();
            meta.SetAgentCity(path, new MdExplorer.Service.Models.AgentCityConfig
            {
                Enabled = true, UseAgentWorktrees = false, OwnershipDoc = "responsabilita.md", WorkflowDocs = new System.Collections.Generic.List<string> { "workflow.md" },
            });
            ctx.WriteLlmCitizen(path, "capo", "Chi cerca i bandi", new[] { "user" }, jobs: AgentCityContext.CapoJobs);
            ctx.WriteLlmCitizen(path, "tecnico", "Chi scrive la scheda", new[] { "capo", "user" }, jobs: AgentCityContext.TecnicoJobs(true));
            ctx.IndexAgentFiles(path);
            ctx.Trust(path, "capo");
            ctx.Trust(path, "tecnico");
            File.WriteAllText(Path.Combine(path, "responsabilita.md"),
                "---\nmde_type: ownership\n---\n# Chi risponde\n\n| Ruolo | Responsabile | Git Email | Agenti |\n|---|---|---|---|\n" +
                $"| Commerciale | Io | {Me} | capo, tecnico |\n");
            File.WriteAllText(Path.Combine(path, "workflow.md"), "---\nmde_type: workflow\nworkflow: prova.workflow.json\n---\n# Prova\n");
            File.WriteAllText(Path.Combine(path, "prova.workflow.json"), Workflow);
            Directory.CreateDirectory(Path.Combine(path, "schede"));
            File.WriteAllText(Path.Combine(path, "schede", ".gitkeep"), "");
            Git(path, "add", "-A");
            Git(path, "commit", "-m", "base");
            Git(path, "push", "-u", "origin", "main");
            ctx.Runner.Behavior = (_, __) => Task.FromResult("ok");
            return path;
        }

        private static string Ledger(AgentCityContext ctx, string path) => ctx.Factory.Services.GetRequiredService<IRoundStore>().Root(path);

        /// <summary>Ricerca e sintesi fatte, la scheda consegnata e da approvare (con il ramo su origin).</summary>
        private static string Delivered(AgentCityContext ctx, string path, bool corrections = false)
        {
            const string branch = "agent/tecnico/2027-03-08-scheda";
            Git(path, "checkout", "-q", "-b", "consegna");
            File.WriteAllText(Path.Combine(path, "schede", "tecnica.md"), "# Scheda tecnica\n");
            if (corrections)
            {
                // Le correzioni della persona nella copia dell'agente: la sua scheda e una skill nuova.
                File.AppendAllText(Path.Combine(path, "tecnico.agent.md"), "\nIncludi sempre la tabella dei costi.\n");
                Directory.CreateDirectory(Path.Combine(path, ".claude", "skills", "costi"));
                File.WriteAllText(Path.Combine(path, ".claude", "skills", "costi", "SKILL.md"), "---\nname: costi\ndescription: i costi\n---\n# Costi\n");
            }
            Git(path, "add", "-A");
            Git(path, "commit", "-m", "la scheda del tecnico");
            Git(path, "push", "--quiet", "origin", "consegna:" + branch);
            Git(path, "checkout", "-q", "main");
            Git(path, "branch", "-D", "consegna");

            var ledger = Ledger(ctx, path);
            var json = WorkflowDocument.JsonPathOf(path, "workflow.md");
            var now = DateTime.UtcNow.AddMinutes(-30);
            var id = RoundLedger.NewRoundId(json, now);
            RoundLedger.Open(ledger, new RoundHeader { Id = id, Workflow = json, StartedAt = now, StartedBy = Me, Branch = "main" });
            foreach (var (step, agent) in new[] { ("ricerca", "capo"), ("sintesi", "capo") })
            {
                RoundLedger.Append(ledger, id, step, agent, new RoundEvent { Type = RoundEventType.Started, At = now, By = Me, Run = Guid.NewGuid().ToString("N") });
                RoundLedger.Append(ledger, id, step, agent, new RoundEvent { Type = RoundEventType.Done, At = now, By = Me });
            }
            var run = Guid.NewGuid().ToString("N");
            RoundLedger.Append(ledger, id, "scheda", "tecnico", new RoundEvent { Type = RoundEventType.Started, At = now, By = Me, Run = run });
            RoundLedger.Append(ledger, id, "scheda", "tecnico", new RoundEvent { Type = RoundEventType.Delivered, At = now, By = Me, Run = run, Branch = branch, Files = new() { "schede/tecnica.md" } });
            return id;
        }

        private static async Task<RoundState> WaitForRound(AgentCityContext ctx, string path, string id, Func<RoundState, bool> until)
        {
            var deadline = DateTime.UtcNow.AddSeconds(20);
            RoundState round;
            do
            {
                round = RoundLedger.Load(Ledger(ctx, path), id);
                if (until(round)) return round;
                await Task.Delay(250);
            } while (DateTime.UtcNow < deadline);
            return round;
        }

        [TestMethod]
        public async Task Go_back_to_an_earlier_step_redo_it_with_the_note_and_ask_the_owner_of_a_step_already_done()
        {
            using var ctx = new AgentCityContext();
            var path = Setup(ctx, "torna-al-passo");
            var id = Delivered(ctx, path);
            var q = "?projectPath=" + Uri.EscapeDataString(path);
            ctx.Factory.Services.GetRequiredService<IAgentWorkflowExecutor>().Reconcile(path);
            var (_, list) = await ctx.GetJson("/api/AgentReview/requests" + q);
            var request = list.RootElement.GetProperty("requests").EnumerateArray().Single().GetProperty("id").GetString();

            // A che cosa si può tornare: solo ai passi di un agente prima della scheda (la sintesi non viene prima).
            var (_, targets) = await ctx.GetJson($"/api/AgentReview/requests/{request}/return-targets");
            var only = targets.RootElement.EnumerateArray().Single();
            Assert.AreEqual("ricerca", only.GetProperty("step").GetString());
            Assert.IsTrue(only.GetProperty("mine").GetBoolean());

            var (status, body) = await ctx.PostJson($"/api/AgentReview/requests/{request}/return", Json(new { step = "ricerca", note = "  " }));
            Assert.AreEqual(HttpStatusCode.UnprocessableEntity, status, "senza nota non si torna indietro");

            (status, body) = await ctx.PostJson($"/api/AgentReview/requests/{request}/return", Json(new { step = "ricerca", note = "cerca anche nel portale regionale" }));
            Assert.AreEqual(HttpStatusCode.OK, status, body);
            StringAssert.Contains(body, "Sintesi", "la sintesi è fra quelli da decidere");

            // La consegna si chiude, con il perché; il registro ha il ritorno.
            var closed = ctx.Factory.Services.GetRequiredService<IAgentMergeRequestService>().Get(Guid.Parse(request));
            Assert.AreEqual(AgentMergeRequest.StatusEnum.Rejected, closed.Status);
            StringAssert.Contains(closed.Note, "cerca anche nel portale regionale");
            var round = RoundLedger.Load(Ledger(ctx, path), id);
            var back = round.Returns.Single();
            Assert.AreEqual(2, back.Reopened["ricerca"]);
            Assert.AreEqual(2, back.Reopened["scheda"]);
            Assert.AreEqual(1, back.Affected["sintesi"]);

            // La ricerca è mia: riparte subito, con la nota.
            var redo = (await ctx.WaitForMessages(m => m.Any(x => x.ToAgent == "capo" && x.WorkflowStep == "ricerca" && x.WorkflowAttempt == 2)))
                .Single(x => x.ToAgent == "capo" && x.WorkflowStep == "ricerca" && x.WorkflowAttempt == 2);
            Assert.AreEqual("cerca anche nel portale regionale", redo.ReworkNote);
            Assert.AreNotEqual(AgentMessage.DeferredReasonEnum.AwaitingOwner, redo.DeferredReason, "chi torna indietro l'ha appena chiesto");

            // Finita la ricerca: la scheda torna «da avviare» con la nota, e sulla sintesi arriva la domanda.
            round = await WaitForRound(ctx, path, id, r => r.EventsOf("ricerca").Any(e => e.Attempt == 2 && e.Type == RoundEventType.Done));
            Assert.IsTrue(round.EventsOf("ricerca").Any(e => e.Attempt == 2 && e.Type == RoundEventType.Done), "la ricerca rifatta si è chiusa");
            var messages = await ctx.WaitForMessages(m => m.Any(x => x.TriggerSource == AgentTexts.RecheckSource)
                                                          && m.Any(x => x.ToAgent == "tecnico" && x.WorkflowAttempt == 2));
            var scheda = messages.Single(x => x.ToAgent == "tecnico" && x.WorkflowAttempt == 2);
            StringAssert.Contains(scheda.ReworkNote, "cerca anche nel portale regionale");
            var question = messages.Single(x => x.TriggerSource == AgentTexts.RecheckSource);
            Assert.AreEqual("sintesi", question.WorkflowStep);
            StringAssert.Contains(question.Body, "«Ricerca»"); StringAssert.Contains(question.Body, "cerca anche nel portale regionale");

            var (_, inbox) = await ctx.GetJson("/api/A2A/mailbox/inbox" + q);
            var item = inbox.RootElement.GetProperty("messages").EnumerateArray().Single(m => m.GetProperty("id").GetString() == question.Id.ToString());
            Assert.AreEqual(2, item.GetProperty("replies").GetArrayLength(), "Rifai e Tieni il mio lavoro");

            // «Tieni il mio lavoro»: la sintesi resta com'era, finita.
            (status, body) = await ctx.PostJson("/api/A2A/mailbox/reply", Json(new
            {
                conversationId = question.ConversationId.ToString(), messageId = question.Id.ToString(), body = AgentTexts.RecheckKeep, choice = true,
            }));
            Assert.AreEqual(HttpStatusCode.OK, status, body);
            round = RoundLedger.Load(Ledger(ctx, path), id);
            Assert.AreEqual(StepStatus.Finished, WorkflowScheduler.View(Wf(path), round, Wf(path).Step("sintesi")).Status);
            Assert.AreEqual(1, ctx.Messages().Count(x => x.TriggerSource == AgentTexts.RecheckSource), "la domanda si fa una volta");
        }

        /// <summary>
        /// D18 (F4e, 06/12/2026): rifiutando una consegna, le correzioni spuntate entrano prima nel ramo del giro; quelle
        /// lasciate fuori si perdono con la consegna, e un avviso dice quali. Gli output non sono correzioni.
        /// </summary>
        [TestMethod]
        public async Task Save_the_chosen_corrections_before_declining_and_tell_which_ones_are_lost()
        {
            using var ctx = new AgentCityContext();
            var path = Setup(ctx, "correzioni-del-rifiuto");
            Delivered(ctx, path, corrections: true);
            var q = "?projectPath=" + Uri.EscapeDataString(path);
            ctx.Factory.Services.GetRequiredService<IAgentWorkflowExecutor>().Reconcile(path);
            var (_, list) = await ctx.GetJson("/api/AgentReview/requests" + q);
            var item = list.RootElement.GetProperty("requests").EnumerateArray().Single();
            Assert.IsTrue(item.GetProperty("inRound").GetBoolean());
            var request = item.GetProperty("id").GetString();

            var (status, structure) = await ctx.GetJson($"/api/AgentReview/requests/{request}/structure");
            Assert.AreEqual(HttpStatusCode.OK, status);
            Assert.AreEqual("main", structure.RootElement.GetProperty("target").GetString());
            var files = structure.RootElement.GetProperty("files").EnumerateArray().Select(f => f.GetProperty("path").GetString()).ToList();
            CollectionAssert.AreEquivalent(new[] { "tecnico.agent.md", ".claude/skills/costi/SKILL.md" }, files, "le correzioni, non l'output");

            var (st, body) = await ctx.PostJson($"/api/AgentReview/requests/{request}/reject", Json(new
            {
                note = "manca la tabella dei costi", carry = new[] { new { path = "tecnico.agent.md", overwrite = false } },
            }));
            Assert.AreEqual(HttpStatusCode.OK, st, body);

            var origin = Path.Combine(ctx.Factory.DataDir, "origins", "correzioni-del-rifiuto.git");
            StringAssert.Contains(Git(origin, "show", "main:tecnico.agent.md"), "Includi sempre la tabella dei costi.", "la correzione spuntata è nel ramo del giro");
            var inMain = Git(origin, "ls-tree", "-r", "--name-only", "main");
            Assert.IsFalse(inMain.Contains("skills/costi"), "la skill senza spunta no");
            Assert.IsFalse(inMain.Contains("schede/tecnica.md"), "l'output no");
            var notice = ctx.Messages().SingleOrDefault(m => m.ToAgent == "user" && m.Body.StartsWith("[INFO]") && m.Body.Contains("corrections"));
            Assert.IsNotNull(notice, "l'avviso delle correzioni perse");
            StringAssert.Contains(notice.Body, ".claude/skills/costi/SKILL.md");
            Assert.IsFalse(notice.Body.Contains("tecnico.agent.md"), "la correzione salvata non è fra le perse");
        }

        private static string Json(object o) => System.Text.Json.JsonSerializer.Serialize(o);

        private static WorkflowDescriptor Wf(string path)
        {
            var r = WorkflowFile.ReadBound(path, File.ReadAllText(Path.Combine(path, "prova.workflow.json")));
            Assert.IsTrue(r.IsValid, string.Join("\n", r.Issues));
            return r.Descriptor;
        }

        private static string Git(string cwd, params string[] args)
        {
            var r = GitCli.Run(cwd, args);
            if (r.Code != 0) throw new InvalidOperationException($"git {string.Join(" ", args)}: {r.Err}");
            return r.Out;
        }
    }
}
