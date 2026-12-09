using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using MdExplorer.Abstractions.Entities.UserDB;
using MdExplorer.Features.Agents;
using MdExplorer.Features.Agents.Workflow.Scheduler;
using MdExplorer.IntegrationTests.Infrastructure;
using MdExplorer.Services;
using MdExplorer.Services.AgentRun;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MdExplorer.IntegrationTests
{
    /// <summary>
    /// D20 (sprint 2026-12-04-Ramo-Del-Workflow, F4b): un giro con il suo ramo ha la sua copia, <c>.worktrees/giro-&lt;id&gt;</c>. Il
    /// passo di una persona si chiude da lì: quello che lei scrive nella copia entra nel ramo del giro con il suo commit, dopo
    /// la sua autorizzazione; la cartella del progetto resta sul suo ramo. Alla fine del giro la copia si chiude, ma non con
    /// lavoro non salvato dentro.
    /// </summary>
    [TestClass]
    public class RoundCopy_Should
    {
        private const string Workflow = @"{
  ""mde_workflow"": 4, ""title"": ""Valutazione"",
  ""steps"": [
    { ""id"": ""prepara"", ""agent"": ""capo"", ""title"": ""Prepara"", ""trigger"": { ""launch"": true } },
    { ""id"": ""valuta"", ""person"": ""Direzione"", ""title"": ""Valuta"", ""trigger"": { ""after"": [""prepara""] },
      ""task"": ""Scrivi la valutazione."",
      ""produces"": [ { ""id"": ""valutazione"", ""path"": ""valutazioni/valutazione-*.md"" } ],
      ""outcomes"": [ { ""id"": ""ok"", ""label"": ""Approvato"" } ] }
  ]
}";

        private static string Git(string cwd, params string[] args)
        {
            var psi = new System.Diagnostics.ProcessStartInfo("git") { WorkingDirectory = cwd, RedirectStandardOutput = true, RedirectStandardError = true };
            foreach (var x in new[] { "-c", "user.name=Io", "-c", "user.email=io@test.local", "-c", "commit.gpgsign=false" }.Concat(args)) psi.ArgumentList.Add(x);
            using var p = System.Diagnostics.Process.Start(psi);
            var o = p.StandardOutput.ReadToEnd(); p.StandardError.ReadToEnd(); p.WaitForExit();
            return o.Trim();
        }

        private static string Json(object o) => System.Text.Json.JsonSerializer.Serialize(o);

        /// <summary>Il progetto con il workflow, la persona che valuta, un origin e main pubblicato.</summary>
        private static (string Path, string Origin) Setup(AgentCityContext ctx, string name, bool agentCopies = false)
        {
            var (_, path) = ctx.SeedProject(name);
            ctx.SetGitEmail(path, "io@test.local");
            var meta = ctx.Factory.Services.GetRequiredService<IProjectMetadataService>();
            meta.SetAgentCity(path, new MdExplorer.Service.Models.AgentCityConfig { Enabled = true, UseAgentWorktrees = agentCopies });
            ctx.WriteLlmCitizen(path, "capo", "Chi prepara", new[] { "user" });
            File.AppendAllText(Path.Combine(path, "capo.agent.md"),
                "\n<!-- mde:prompt-template:start -->\n## Prompt template\n\n# Prepara\n\n## Task\n\nPrepara la valutazione.\n<!-- mde:prompt-template:end -->\n");
            ctx.IndexAgentFiles(path);
            ctx.Trust(path, "capo");
            ctx.OwnAgents(path, "capo");
            File.AppendAllText(Path.Combine(path, "ownership.md"), "| Direzione | Io | io@test.local | |\n");
            Directory.CreateDirectory(Path.Combine(path, "valutazioni"));
            File.WriteAllText(Path.Combine(path, "valutazioni", "README.md"), "# Valutazioni\n");
            File.WriteAllText(Path.Combine(path, "workflow.md"), "---\nmde_type: workflow\nworkflow: prova.workflow.json\n---\n# Prova\n");
            File.WriteAllText(Path.Combine(path, "prova.workflow.json"), Workflow);
            var city = meta.GetAgentCity(path);
            city.WorkflowDocs = new System.Collections.Generic.List<string> { "workflow.md" };
            meta.SetAgentCity(path, city);
            ctx.Runner.Behavior = (_, __) => Task.FromResult("ok");

            var origin = Path.Combine(ctx.Factory.DataDir, "origins", Path.GetFileName(path) + ".git");
            Directory.CreateDirectory(origin); Git(origin, "init", "-q", "--bare", "-b", "main");
            Git(path, "add", "-A"); Git(path, "commit", "-qm", "base");
            Git(path, "remote", "add", "origin", origin); Git(path, "push", "-q", "-u", "origin", "main");
            return (path, origin);
        }

        private static async Task<(string Round, string Branch, AgentMessage Turn)> StartAndWaitForTurn(AgentCityContext ctx, string path)
        {
            var (status, body) = await ctx.PostJson("/api/A2A/workflow/start", Json(new { projectPath = path, workflow = "workflow.md", values = new { }, ownBranch = true }));
            Assert.AreEqual(HttpStatusCode.OK, status, body);
            var root = System.Text.Json.JsonDocument.Parse(body).RootElement;
            var roundId = root.GetProperty("round").GetString();
            bool Capo(AgentMessage x) => x.ToAgent == "capo" && x.WorkflowRound == roundId;
            var held = (await ctx.WaitForMessages(m => m.Any(Capo))).Single(Capo);
            if (held.DeferredReason == AgentMessage.DeferredReasonEnum.AwaitingOwner)
            {
                var (st, b) = await ctx.PostJson($"/api/A2A/mailbox/to-start/{held.Id}/start", "{}");
                Assert.AreEqual(HttpStatusCode.OK, st, b);
            }
            var messages = await ctx.WaitForMessages(m => m.Any(x => x.TriggerSource == AgentTexts.PersonStepSource && x.WorkflowRound == roundId));
            return (roundId, root.GetProperty("branch").GetString(), messages.Single(x => x.TriggerSource == AgentTexts.PersonStepSource && x.WorkflowRound == roundId));
        }

        private static Task<(HttpStatusCode Status, string Body)> Press(AgentCityContext ctx, AgentMessage turn, string label)
            => ctx.PostJson("/api/A2A/mailbox/reply", Json(new { conversationId = turn.ConversationId.ToString(), messageId = turn.Id.ToString(), body = label, choice = true }));

        [TestMethod]
        public async Task Close_the_persons_step_from_the_round_copy_and_bring_what_she_wrote_into_the_round_branch()
        {
            using var ctx = new AgentCityContext();
            var (path, origin) = Setup(ctx, "copia-del-giro");
            var (roundId, branch, turn) = await StartAndWaitForTurn(ctx, path);
            var copy = AgentWorkflowExecutor.RoundCopyPath(path, roundId);

            var (_, inbox) = await ctx.GetJson("/api/A2A/mailbox/inbox?projectPath=" + Uri.EscapeDataString(path));
            var item = inbox.RootElement.GetProperty("messages").EnumerateArray().Single(m => m.GetProperty("id").GetString() == turn.Id.ToString());
            Assert.IsTrue(item.GetProperty("roundCopy").GetBoolean(), "il passo si chiude dalla copia del giro");
            Assert.AreEqual(roundId, item.GetProperty("workflowRound").GetString());

            // Scritto nella cartella del progetto: il giro non lo vede, e il passo non si chiude finché la copia non c'è.
            File.WriteAllText(Path.Combine(path, "valutazioni", "valutazione-1.md"), "# Scritta fuori\n");
            var (st, body) = await Press(ctx, turn, "Approvato");
            Assert.AreEqual(HttpStatusCode.UnprocessableEntity, st, body);
            StringAssert.Contains(body, "Enter the round");
            File.Delete(Path.Combine(path, "valutazioni", "valutazione-1.md"));

            // Entra nel giro: la copia nasce sul ramo del giro; la cartella resta su main.
            (st, body) = await ctx.PostJson("/api/AgentWorkspace/round-enter", Json(new { projectPath = path, roundId, connectionId = "prova" }));
            Assert.AreEqual(HttpStatusCode.OK, st, body);
            Assert.AreEqual(branch, Git(copy, "branch", "--show-current"));
            Assert.AreEqual("main", Git(path, "branch", "--show-current"), "la cartella non cambia ramo");
            var (_, current) = await ctx.GetJson("/api/AgentWorkspace/current?projectPath=" + Uri.EscapeDataString(path));
            Assert.AreEqual(roundId, current.RootElement.GetProperty("round").GetProperty("roundId").GetString(), "la finestra ricaricata lo riprende");

            // Lei scrive nella copia: prima di chiudere, MDE mostra che cosa entra e, autorizzato, lo salva nel ramo del giro.
            File.WriteAllText(Path.Combine(copy, "valutazioni", "valutazione-1.md"), "# Valutazione\n\nVa bene.\n");
            (st, body) = await ctx.PostJson("/api/AgentWorkspace/round-pending", Json(new { projectPath = path, roundId }));
            Assert.AreEqual(HttpStatusCode.OK, st, body);
            StringAssert.Contains(body, "valutazioni/valutazione-1.md");
            (st, body) = await ctx.PostJson("/api/AgentWorkspace/round-save", Json(new { projectPath = path, roundId, commitMessage = "la mia valutazione" }));
            Assert.AreEqual(HttpStatusCode.OK, st, body);
            Assert.AreEqual("la mia valutazione|io@test.local", Git(origin, "log", "-1", "--format=%s|%ae", branch), "nel ramo del giro, a suo nome");

            (st, body) = await Press(ctx, turn, "Approvato");
            Assert.AreEqual(HttpStatusCode.OK, st, body);
            var done = RoundLedger.Load(ctx.Factory.Services.GetRequiredService<IRoundStore>().Root(path), roundId).EventsOf("valuta").Last();
            Assert.AreEqual(RoundEventType.Done, done.Type);
            CollectionAssert.AreEqual(new[] { "valutazioni/valutazione-1.md" }, done.Files.ToArray());
            Assert.AreEqual(Git(origin, "rev-parse", branch), done.Commit);
            Assert.IsFalse(File.Exists(Path.Combine(path, "valutazioni", "valutazione-1.md")), "main non è toccato");

            (st, body) = await ctx.PostJson("/api/AgentWorkspace/round-leave", Json(new { projectPath = path, connectionId = "prova" }));
            Assert.AreEqual(HttpStatusCode.OK, st, body);
            Assert.IsTrue(Directory.Exists(copy), "uscire non chiude la copia");
        }

        [TestMethod]
        public async Task Close_the_round_copy_with_the_round_branch_but_not_with_unsaved_work_inside()
        {
            using var ctx = new AgentCityContext();
            var (path, origin) = Setup(ctx, "copia-chiusa");
            var q = $"?projectPath={Uri.EscapeDataString(path)}";
            var (roundId, branch, turn) = await StartAndWaitForTurn(ctx, path);
            var copy = AgentWorkflowExecutor.RoundCopyPath(path, roundId);
            var executor = ctx.Factory.Services.GetRequiredService<IAgentWorkflowExecutor>();
            executor.EnsureRoundCopy(path, roundId);
            File.WriteAllText(Path.Combine(copy, "valutazioni", "valutazione-1.md"), "# Valutazione\n");
            var (st, body) = await ctx.PostJson("/api/AgentWorkspace/round-save", Json(new { projectPath = path, roundId, commitMessage = "valutazione" }));
            Assert.AreEqual(HttpStatusCode.OK, st, body);
            (st, body) = await Press(ctx, turn, "Approvato");
            Assert.AreEqual(HttpStatusCode.OK, st, body);

            // Lavoro non salvato nella copia: «Fondi» si ferma e dice che cosa.
            File.WriteAllText(Path.Combine(copy, "appunti.md"), "# A metà\n");
            (st, body) = await ctx.PostJson($"/api/A2A/workflow/rounds/{roundId}/merge{q}", "{}");
            Assert.AreNotEqual(HttpStatusCode.OK, st, body);
            StringAssert.Contains(body, "appunti.md");
            Assert.AreNotEqual(string.Empty, Git(origin, "branch", "--list", branch), "il ramo del giro c'è ancora");

            File.Delete(Path.Combine(copy, "appunti.md"));
            // La finestra mostrava un documento della copia: la resa mette lì la cartella di lavoro del processo. Tolta la copia,
            // il processo deve poter avviare ancora git (prima della correzione: FileNotFoundException da getcwd).
            var before = Directory.GetCurrentDirectory();
            Directory.SetCurrentDirectory(copy);
            try
            {
                (st, body) = await ctx.PostJson($"/api/A2A/workflow/rounds/{roundId}/merge{q}", "{}");
                Assert.AreEqual(HttpStatusCode.OK, st, body);
                Assert.AreEqual(Git(origin, "rev-parse", "main"), Git(path, "rev-parse", "HEAD"), "la cartella su main va avanti da sola, fino al commit della fusione");
            }
            finally { Directory.SetCurrentDirectory(before); }
            StringAssert.Contains(Git(origin, "ls-tree", "-r", "--name-only", "main"), "valutazioni/valutazione-1.md", "la valutazione è in main");
            Assert.IsFalse(Directory.Exists(copy), "la copia del giro è chiusa");
            Assert.AreEqual(string.Empty, Git(path, "branch", "--list", branch), "e il suo ramo locale");
        }

        /// <summary>
        /// Trovati nella prova con agenti veri (F6): prima di avviare un agente di un giro con la sua copia si guarda la copia del
        /// giro, non la cartella del progetto, e il salvataggio va nel ramo del giro; un documento che il giro ha scritto si trova
        /// nel ramo del giro («inRound»), non «non trovato».
        /// </summary>
        [TestMethod]
        public async Task Look_at_the_round_copy_before_starting_an_agent_and_find_the_round_documents_there()
        {
            using var ctx = new AgentCityContext();
            var (path, origin) = Setup(ctx, "avvio-dalla-copia");
            var (roundId, branch, _) = await StartAndWaitForTurn(ctx, path);
            var copy = AgentWorkflowExecutor.RoundCopyPath(path, roundId);
            ctx.Factory.Services.GetRequiredService<IAgentWorkflowExecutor>().EnsureRoundCopy(path, roundId);

            // Nella cartella del progetto un appunto che col giro non c'entra; nella copia del giro la scheda corretta e un documento.
            File.WriteAllText(Path.Combine(path, "appunti.md"), "# Miei\n");
            File.AppendAllText(Path.Combine(copy, "capo.agent.md"), "\nRegola nuova.\n");
            File.WriteAllText(Path.Combine(copy, "valutazioni", "nota.md"), "# Nota\n");

            var (st, body) = await ctx.PostJson("/api/AgentWorkspace/project-pending", Json(new { projectPath = path, roundId }));
            Assert.AreEqual(HttpStatusCode.OK, st, body);
            StringAssert.Contains(body, "capo.agent.md");
            Assert.IsFalse(body.Contains("appunti.md"), "il lavoro della cartella del progetto il giro non lo vede: non si propone di salvarlo: " + body);
            (st, body) = await ctx.PostJson("/api/AgentWorkspace/project-pending", Json(new { projectPath = path }));
            StringAssert.Contains(body, "appunti.md", "senza giro resta la cartella del progetto");

            (st, body) = await ctx.PostJson("/api/AgentWorkspace/project-save", Json(new { projectPath = path, roundId, commitMessage = "scheda corretta nel giro" }));
            Assert.AreEqual(HttpStatusCode.OK, st, body);
            Assert.AreEqual("scheda corretta nel giro", Git(origin, "log", "-1", "--format=%s", branch), "il salvataggio va nel ramo del giro");
            Assert.AreEqual("base", Git(origin, "log", "-1", "--format=%s", "main"), "main non cambia");
            StringAssert.Contains(Git(path, "status", "--porcelain"), "appunti.md", "l'appunto resta nella cartella del progetto, non salvato");

            (st, body) = await ctx.PostJson("/api/AgentReview/artifacts", Json(new { projectPath = path, agent = "capo", paths = new[] { "valutazioni/nota.md" }, roundId }));
            Assert.AreEqual(HttpStatusCode.OK, st, body);
            StringAssert.Contains(body, "\"inRound\"", body);
            (st, body) = await ctx.PostJson("/api/AgentReview/artifacts", Json(new { projectPath = path, agent = "capo", paths = new[] { "valutazioni/nota.md" } }));
            StringAssert.Contains(body, "\"missing\"", "senza il giro il documento non è nel progetto");
        }

        /// <summary>
        /// La barra di git dentro la copia del giro: la copia è un repository (in una copia di lavoro «.git» è un file), il ramo
        /// è quello del giro, e il commit fatto dalla barra va nel ramo del giro con l'identità del progetto, non in main.
        /// </summary>
        [TestMethod]
        public async Task Show_and_commit_the_round_copy_from_the_git_bar()
        {
            using var ctx = new AgentCityContext();
            var (path, _) = Setup(ctx, "barra-nella-copia");
            var (roundId, branch, _) = await StartAndWaitForTurn(ctx, path);
            var copy = AgentWorkflowExecutor.RoundCopyPath(path, roundId);
            var (st, body) = await ctx.PostJson("/api/AgentWorkspace/round-enter", Json(new { projectPath = path, roundId, connectionId = "prova" }));
            Assert.AreEqual(HttpStatusCode.OK, st, body);
            Assert.IsTrue(File.Exists(Path.Combine(copy, ".git")), "nella copia «.git» è un file");

            var (_, remote) = await ctx.GetJson("/api/ModernGit/remote-status?repositoryPath=" + Uri.EscapeDataString(copy));
            Assert.IsTrue(remote.RootElement.GetProperty("isGitRepository").GetBoolean(), remote.RootElement.ToString());
            var (_, status) = await ctx.GetJson("/api/ModernGitToolbar/branch-status?projectPath=" + Uri.EscapeDataString(copy));
            Assert.AreEqual(branch, status.RootElement.GetProperty("name").GetString());

            Git(path, "config", "user.name", "Mario Rossi");
            File.WriteAllText(Path.Combine(copy, "valutazioni", "nota.md"), "# Nota\n");
            (st, body) = await ctx.PostJson("/api/ModernGitToolbar/commit", Json(new { projectPath = copy, commitMessage = "nota dalla barra" }));
            Assert.AreEqual(HttpStatusCode.OK, st, body);
            Assert.AreEqual("nota dalla barra|Mario Rossi|io@test.local", Git(copy, "log", "-1", "--format=%s|%an|%ae"),
                "nel ramo del giro, con l'identità del repository (che nella copia sta nella cartella comune)");
            Assert.AreEqual("base", Git(path, "log", "-1", "--format=%s", "main"), "main non cambia");
        }

        /// <summary>
        /// Il sottomenu «Worktree» della barra di git divide le copie per giro: il giro (titolo, ramo, copia del giro) con la copia
        /// dell'agente che lavora per un suo passo, con il passo e lo stato; la copia di un agente lanciato a mano sta fuori dai giri.
        /// </summary>
        [TestMethod]
        public async Task List_the_agent_copies_by_round_with_their_step_and_state()
        {
            using var ctx = new AgentCityContext();
            var (path, _) = Setup(ctx, "copie-per-giro", agentCopies: true);
            ctx.Runner.Behavior = (req, _) =>
            {
                File.WriteAllText(Path.Combine(req.WorkingDirectory, "valutazioni", "bozza.md"), "# Bozza\n");
                return Task.FromResult("ok");
            };
            var connectionId = "conn-" + Guid.NewGuid().ToString("N").Substring(0, 8);
            ctx.Factory.Services.GetRequiredService<MdExplorer.Services.DatabaseManager.IDatabaseManager>().RegisterConnection(connectionId, path);

            var (status, body) = await ctx.PostJson("/api/A2A/workflow/start", Json(new { projectPath = path, workflow = "workflow.md", values = new { }, ownBranch = true }));
            Assert.AreEqual(HttpStatusCode.OK, status, body);
            var start = System.Text.Json.JsonDocument.Parse(body).RootElement;
            var roundId = start.GetProperty("round").GetString();
            bool Capo(AgentMessage x) => x.ToAgent == "capo" && x.WorkflowRound == roundId;
            var held = (await ctx.WaitForMessages(m => m.Any(Capo))).Single(Capo);
            if (held.DeferredReason == AgentMessage.DeferredReasonEnum.AwaitingOwner)
            {
                var (st, b) = await ctx.PostJson($"/api/A2A/mailbox/to-start/{held.Id}/start", "{}");
                Assert.AreEqual(HttpStatusCode.OK, st, b);
            }
            // Il capo consegna nella sua copia: c'è la sua richiesta di approvazione.
            var executor = ctx.Factory.Services.GetRequiredService<IAgentWorkflowExecutor>();
            var delivered = false;
            for (var i = 0; i < 100 && !delivered; i++)
            {
                await Task.Delay(200);
                var (_, reqs) = await ctx.GetJson("/api/AgentReview/requests?projectPath=" + Uri.EscapeDataString(path));
                delivered = reqs.RootElement.GetProperty("requests").EnumerateArray().Any(r => r.GetProperty("agentName").GetString() == "capo");
            }
            Assert.IsTrue(delivered, "il capo ha consegnato nella sua copia");
            var state = executor.Rounds(path).Single(r => r.Id == roundId).Steps.Single(p => p.Step == "prepara").State;
            executor.EnsureRoundCopy(path, roundId);
            // Un agente lanciato a mano, fuori dai giri.
            var prep = await ctx.Factory.Services.GetRequiredService<IAgentWorktreeManager>().PrepareForRunAsync(path, "revisore", "amano1", baseBranch: "main");
            Assert.IsTrue(prep.Success, prep.Error);

            var (ls, list) = await ctx.GetJson($"/api/MdExplorerWorktree/list?connectionId={connectionId}");
            Assert.AreEqual(HttpStatusCode.OK, ls);
            var copies = list.RootElement.GetProperty("worktrees").EnumerateArray().ToList();
            var capo = copies.Single(w => w.GetProperty("agent").GetString() == "capo");
            Assert.AreEqual(roundId, capo.GetProperty("roundId").GetString(), "la copia del capo lavora per il giro");
            Assert.AreEqual("prepara", capo.GetProperty("step").GetString());
            Assert.AreEqual("Prepara", capo.GetProperty("stepLabel").GetString());
            Assert.AreEqual(state, capo.GetProperty("state").GetString(), "lo stato è quello della posta");
            var revisore = copies.Single(w => w.GetProperty("agent").GetString() == "revisore");
            Assert.AreEqual(System.Text.Json.JsonValueKind.Null, revisore.GetProperty("roundId").ValueKind, "il lancio a mano non è di un giro");
            var round = list.RootElement.GetProperty("rounds").EnumerateArray().Single();
            Assert.AreEqual(roundId, round.GetProperty("id").GetString());
            Assert.AreEqual("Valutazione", round.GetProperty("title").GetString());
            Assert.AreEqual(start.GetProperty("branch").GetString(), round.GetProperty("branch").GetString());
            Assert.IsTrue(round.GetProperty("hasCopy").GetBoolean(), "c'è la copia del giro e ci si può entrare");
        }
    }
}
