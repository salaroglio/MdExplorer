using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using MdExplorer.Abstractions.Entities.UserDB;
using MdExplorer.IntegrationTests.Infrastructure;
using MdExplorer.Service.Models;
using MdExplorer.Services;
using MdExplorer.Services.AgentRun;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MdExplorer.IntegrationTests
{
    /// <summary>
    /// «Riesegui l'agente» (02/12/2026): la consegna di un agente non piace, la persona entra nella sua copia,
    /// ritocca la scheda e lo rilancia lì.
    /// <para>
    /// L'agente rifà lo stesso incarico con la scheda <b>della copia</b>, sopra ciò che c'è; il lavoro nuovo va sullo
    /// stesso ramo, la richiesta di approvazione resta una, e il progetto non cambia finché non si autorizza.
    /// </para>
    /// <para>Richiede <c>git</c> nel PATH.</para>
    /// </summary>
    [TestClass]
    public class AgentCopyRerun_Should
    {
        [TestInitialize]
        public void ResetCwd() => Directory.SetCurrentDirectory(AppContext.BaseDirectory);

        [TestMethod]
        public async Task Redo_the_assignment_in_the_copy_with_the_card_of_the_copy()
        {
            if (!GitAvail()) { Assert.Inconclusive("git non disponibile."); return; }

            using var ctx = new AgentCityContext();
            var (key, path, request) = await DeliverOnce(ctx, "rilancio-copia");
            var svc = ctx.Factory.Services.GetRequiredService<IAgentMergeRequestService>();
            var worktrees = ctx.Factory.Services.GetRequiredService<IAgentWorktreeManager>();
            var dispatcher = ctx.Factory.Services.GetRequiredService<AgentMessageDispatcher>();

            // Fuori dalla copia non si rilancia: è il gesto di chi ci è dentro.
            Assert.IsNotNull(await dispatcher.StartCopyRerunAsync(path, "worker", null, false), "senza la persona nella copia non parte");
            Assert.AreEqual(1, ctx.Runner.Calls, "e l'agente non ha lavorato una seconda volta");

            // «Ci metto mano»: la persona tiene la copia e ritocca la scheda LÌ (il prompt, non gli strumenti).
            ctx.Factory.Services.GetRequiredService<IAgentWorktreeHoldService>().Open(path, "worker", "lavoro nella copia dell'agente");
            var desk = (await worktrees.ListSlotsAsync(path)).Single(s => s.Agent == "worker");
            var card = Path.Combine(desk.Path, "worker.agent.md");
            File.WriteAllText(card, File.ReadAllText(card) + "\nScrivi sempre il titolo in MAIUSCOLO.\n");

            var plan = await dispatcher.PlanCopyRerunAsync(path, "worker");
            Assert.IsNull(plan.WhyNot, plan.WhyNot);
            Assert.AreEqual(request.Id, plan.RequestId);
            Assert.AreEqual("worker.agent.md", plan.CardPath);
            Assert.IsFalse(plan.CardChanged, "il solo prompt non tocca la fiducia");

            ctx.Runner.Behavior = (req, _) =>
            {
                File.WriteAllText(Path.Combine(req.WorkingDirectory, "deliverable.md"), "# DOPO\n");
                return Task.FromResult("rifatto");
            };
            var calls = ctx.Runner.Calls;

            Assert.IsNull(await dispatcher.StartCopyRerunAsync(path, "worker", "solo il titolo", false));
            var deadline = DateTime.UtcNow.AddSeconds(30);
            while (DateTime.UtcNow < deadline && (dispatcher.IsRerunningInCopy(path, "worker") || ctx.Runner.Calls == calls))
                await Task.Delay(300);
            Assert.IsFalse(dispatcher.IsRerunningInCopy(path, "worker"), "il rilancio deve finire");

            // L'agente ha lavorato nella copia, con la scheda ritoccata e lo stesso incarico, più le indicazioni.
            var turn = ctx.Runner.LastRequest;
            Assert.AreEqual(desk.Path, turn.WorkingDirectory, "lavora nella copia, non nel progetto");
            StringAssert.Contains(turn.ComposedPrompt, "MAIUSCOLO", "la scheda è quella della copia");
            StringAssert.Contains(turn.ComposedPrompt, "produci", "l'incarico è lo stesso dello step");
            StringAssert.Contains(turn.ComposedPrompt, "solo il titolo", "le indicazioni di chi rilancia arrivano all'agente");

            // La richiesta resta UNA, con la versione nuova; il turno e l'incarico che ricorda sono quelli di prima.
            var after = svc.Pending(path).Single();
            Assert.AreEqual(request.Id, after.Id, "la stessa richiesta, aggiornata");
            Assert.AreNotEqual(request.HeadSha, after.HeadSha, "c'è una versione nuova da approvare");
            Assert.AreEqual(request.RunId, after.RunId, "il giro va avanti dal turno dello step");
            Assert.AreEqual(request.TriggerMessageId, after.TriggerMessageId);

            // Sul ramo pubblicato ci sono il lavoro rifatto E la scheda ritoccata; nel ramo principale niente.
            Git(path, "fetch origin");
            StringAssert.Contains(Git(path, $"show origin/{after.PublishedBranch}:deliverable.md").Out, "# DOPO");
            StringAssert.Contains(Git(path, $"show origin/{after.PublishedBranch}:worker.agent.md").Out, "MAIUSCOLO");
            Assert.AreNotEqual(0, Git(path, "cat-file -e origin/main:deliverable.md").Code, "il progetto non cambia finché non si autorizza");
            Assert.IsFalse(File.ReadAllText(Path.Combine(path, "worker.agent.md")).Contains("MAIUSCOLO"), "la scheda del progetto è quella di prima");

            // Autorizzando entrano insieme scheda e lavoro.
            var approved = await svc.ApproveAsync(after.Id, after.HeadSha);
            Assert.AreEqual(AgentMergeRequest.StatusEnum.Merged, approved.Status, approved.Note);
            Git(path, "fetch origin");
            StringAssert.Contains(Git(path, "show origin/main:deliverable.md").Out, "# DOPO");
            StringAssert.Contains(Git(path, "show origin/main:worker.agent.md").Out, "MAIUSCOLO");
        }

        /// <summary>
        /// «Ci metto mano» su una consegna, poi MdExplorer si ricarica: si è ancora nella copia (28/12/2026). Prima la finestra
        /// tornava al progetto e l'agente restava bloccato.
        /// </summary>
        [TestMethod]
        public async Task Find_the_copy_of_a_delivery_again_after_a_reload()
        {
            if (!GitAvail()) { Assert.Inconclusive("git non disponibile."); return; }

            using var ctx = new AgentCityContext();
            var (_, path, request) = await DeliverOnce(ctx, "ricarica-copia");
            async Task<string> Current() => System.Text.Json.JsonDocument.Parse(
                await ctx.Client.GetStringAsync("/api/AgentWorkspace/current?projectPath=" + Uri.EscapeDataString(path))).RootElement.GetProperty("agent").GetString();

            Assert.IsNull(await Current(), "nessuno è entrato");
            var (status, body) = await ctx.PostJson($"/api/AgentReview/requests/{request.Id}/take", "{}");
            Assert.AreEqual(System.Net.HttpStatusCode.OK, status, body);
            Assert.AreEqual("worker", await Current());

            ctx.Factory.Services.GetRequiredService<IAgentWorktreeHoldService>().Close(path, "worker", discardWork: false);
            Assert.IsNull(await Current(), "uscito");
        }

        [TestMethod]
        public async Task Ask_before_running_a_card_that_wants_other_tools()
        {
            if (!GitAvail()) { Assert.Inconclusive("git non disponibile."); return; }

            using var ctx = new AgentCityContext();
            var (key, path, request) = await DeliverOnce(ctx, "rilancio-strumenti");
            var worktrees = ctx.Factory.Services.GetRequiredService<IAgentWorktreeManager>();
            var dispatcher = ctx.Factory.Services.GetRequiredService<AgentMessageDispatcher>();
            ctx.Factory.Services.GetRequiredService<IAgentWorktreeHoldService>().Open(path, "worker", "lavoro nella copia dell'agente");
            var desk = (await worktrees.ListSlotsAsync(path)).Single(s => s.Agent == "worker");

            // Nella copia la scheda chiede uno strumento in più: è la parte di cui la persona si era fidata.
            var card = Path.Combine(desk.Path, "worker.agent.md");
            File.WriteAllText(card, File.ReadAllText(card).Replace("---\na2a:", "---\ntools: [read, shell]\na2a:"));

            var plan = await dispatcher.PlanCopyRerunAsync(path, "worker");
            Assert.IsNull(plan.WhyNot, plan.WhyNot);
            Assert.IsTrue(plan.CardChanged, "strumenti diversi: va detto a chi rilancia");
            CollectionAssert.Contains(plan.ToolsNow.ToList(), "shell");

            var calls = ctx.Runner.Calls;
            var refused = await dispatcher.StartCopyRerunAsync(path, "worker", null, acceptCardChanges: false);
            Assert.IsNotNull(refused, "senza conferma non parte");
            Assert.AreEqual(calls, ctx.Runner.Calls);
            Assert.IsFalse(dispatcher.IsRerunningInCopy(path, "worker"));

            Assert.IsNull(await dispatcher.StartCopyRerunAsync(path, "worker", null, acceptCardChanges: true));
            var deadline = DateTime.UtcNow.AddSeconds(30);
            while (DateTime.UtcNow < deadline && (dispatcher.IsRerunningInCopy(path, "worker") || ctx.Runner.Calls == calls))
                await Task.Delay(300);
            CollectionAssert.Contains(ctx.Runner.LastRequest.DeclaredTools.ToList(), "shell", "gli strumenti sono quelli della scheda della copia");
        }

        /// <summary>
        /// Un agente si mette a punto PRIMA del workflow: lanciato a mano, la sua consegna si riesegue nella copia con gli stessi
        /// valori (28/12/2026). Qui l'agente non è fidato e la bozza della finestra è già cambiata: non contano.
        /// </summary>
        [TestMethod]
        public async Task Run_a_manual_launch_again_with_its_own_values()
        {
            if (!GitAvail()) { Assert.Inconclusive("git non disponibile."); return; }

            using var ctx = new AgentCityContext();
            var (_, path) = SetupGitProject(ctx, "riesegui-a-mano");
            ctx.WriteLlmCitizen(path, "worker", "Lavoratore", new[] { "*" });
            var cardFile = Path.Combine(path, "worker.agent.md");
            File.WriteAllText(cardFile, MdExplorer.Features.Execution.AgentPromptComposer.UpsertPromptTemplate(File.ReadAllText(cardFile), "Leggi <documento>, versione vecchia."));
            File.WriteAllText(Path.Combine(path, "a.md"), "# a\n");
            ctx.Factory.Services.GetRequiredService<IProjectMetadataService>().SetAgentCity(path, new AgentCityConfig { Enabled = true });
            ctx.OwnAgents(path, "worker");
            Git(path, "add -A"); Git(path, "commit -m scheda"); Git(path, "push origin main");
            ctx.IndexAgentFiles(path);

            var text = "# prima\n";
            ctx.Runner.Behavior = (req, _) =>
            {
                File.WriteAllText(Path.Combine(req.WorkingDirectory, "deliverable.md"), text);
                return Task.FromResult("fatto");
            };
            const string prompt = "Leggi <documento> e scrivi la sintesi.";
            var (status, body) = await ctx.PostJson("/api/AgentPrompts/launch", System.Text.Json.JsonSerializer.Serialize(new
            {
                projectPath = path, agentFilePath = cardFile, prompt, useWorktree = true, engine = "claude", model = "sonnet",
                parameterValues = new { DOCUMENTO = Path.Combine(path, "a.md") },
            }));
            Assert.AreEqual(System.Net.HttpStatusCode.OK, status, body);
            var svc = ctx.Factory.Services.GetRequiredService<IAgentMergeRequestService>();
            for (var i = 0; i < 60 && svc.Pending(path).Count == 0; i++) await Task.Delay(300);
            var request = svc.Pending(path).Single();
            Assert.IsNull(request.TriggerMessageId, "un lancio a mano non ha un messaggio");

            var dispatcher = ctx.Factory.Services.GetRequiredService<AgentMessageDispatcher>();
            async Task Again(System.Collections.Generic.Dictionary<string, string> values = null)
            {
                var calls = ctx.Runner.Calls;
                Assert.IsNull(await dispatcher.StartCopyRerunAsync(path, "worker", "più corta", false, values));
                for (var i = 0; i < 100 && (dispatcher.IsRerunningInCopy(path, "worker") || ctx.Runner.Calls == calls); i++) await Task.Delay(300);
                Assert.IsFalse(dispatcher.IsRerunningInCopy(path, "worker"), "deve finire");
            }

            // Un altro lancio in preparazione cambia la bozza della finestra: la riesecuzione non la guarda.
            await ctx.Client.PutAsync("/api/AgentPrompts/draft", new System.Net.Http.StringContent(System.Text.Json.JsonSerializer.Serialize(new
            { projectPath = path, agentFilePath = cardFile, prompt = "altro", parameterValues = new { DOCUMENTO = "b.md" } }), System.Text.Encoding.UTF8, "application/json"));

            ctx.Factory.Services.GetRequiredService<IAgentWorktreeHoldService>().Open(path, "worker", "lavoro nella copia dell'agente");
            var desk = (await ctx.Factory.Services.GetRequiredService<IAgentWorktreeManager>().ListSlotsAsync(path)).Single(s => s.Agent == "worker");

            // La scheda della copia ha il prompt di prima, che nessuno ha toccato: vale quello lanciato.
            var plan = await dispatcher.PlanCopyRerunAsync(path, "worker");
            Assert.IsNull(plan.WhyNot, plan.WhyNot);
            Assert.IsTrue(plan.Manual);
            Assert.IsFalse(plan.PromptFromCard);
            Assert.IsFalse(plan.CardChanged);
            Assert.AreEqual("DOCUMENTO=a.md", string.Join(";", plan.Values.Select(v => v.Key + "=" + v.Value)));

            text = "# DOPO\n";
            await Again();
            var turn = ctx.Runner.LastRequest;
            Assert.AreEqual(desk.Path, turn.WorkingDirectory);
            StringAssert.Contains(turn.ComposedPrompt, "Leggi a.md e scrivi la sintesi.");
            StringAssert.Contains(turn.ComposedPrompt, "più corta");
            StringAssert.Contains(turn.ComposedPrompt, "# Task", "è un compito, come al lancio");
            Assert.IsFalse(turn.ComposedPrompt.Contains("Messaggio ricevuto"), "non il messaggio di un altro agente");
            Assert.AreEqual("claude", turn.RequestedProvider);
            Assert.AreEqual("sonnet", turn.RequestedModel);

            // Il prompt ritoccato nella copia vince, e il parametro nuovo si chiede una volta sola.
            var copyCard = Path.Combine(desk.Path, "worker.agent.md");
            File.WriteAllText(copyCard, MdExplorer.Features.Execution.AgentPromptComposer.UpsertPromptTemplate(File.ReadAllText(copyCard), "Leggi <documento> per <taglio>."));
            plan = await dispatcher.PlanCopyRerunAsync(path, "worker");
            Assert.IsTrue(plan.PromptFromCard);
            Assert.AreEqual(1, plan.Missing.Count);
            Assert.IsNotNull(await dispatcher.StartCopyRerunAsync(path, "worker", null, false), "senza il valore nuovo non parte");
            text = "# TERZA\n";
            await Again(new System.Collections.Generic.Dictionary<string, string> { [plan.NewValues.Single().Id] = "tecnici" });
            StringAssert.Contains(ctx.Runner.LastRequest.ComposedPrompt, "Leggi a.md per tecnici.");
            Assert.AreEqual(0, (await dispatcher.PlanCopyRerunAsync(path, "worker")).Missing.Count, "il valore resta con il lancio");

            // La consegna resta una, sullo stesso ramo, e autorizzando entrano scheda e lavoro.
            var after = svc.Pending(path).Single();
            Assert.AreEqual(request.Id, after.Id);
            Assert.AreEqual(request.PublishedBranch, after.PublishedBranch);
            Assert.AreEqual(request.RunId, after.RunId);
            var approved = await svc.ApproveAsync(after.Id, after.HeadSha);
            Assert.AreEqual(AgentMergeRequest.StatusEnum.Merged, approved.Status, approved.Note);
            Git(path, "fetch origin");
            StringAssert.Contains(Git(path, "show origin/main:deliverable.md").Out, "# TERZA");
            StringAssert.Contains(Git(path, "show origin/main:worker.agent.md").Out, "per <taglio>");
        }

        /// <summary>
        /// Finito senza consegnare file (28/12/2026): dalla posta si entra nella sua copia, aggiornata al progetto di adesso, e
        /// lo si riesegue con i suoi valori. La consegna nasce solo quando l'agente produce file, non per i ritocchi alla scheda.
        /// </summary>
        [TestMethod]
        public async Task Run_again_a_manual_launch_that_delivered_nothing()
        {
            if (!GitAvail()) { Assert.Inconclusive("git non disponibile."); return; }

            using var ctx = new AgentCityContext();
            var (_, path) = SetupGitProject(ctx, "riesegui-vuoto");
            ctx.WriteLlmCitizen(path, "worker", "Lavoratore", new[] { "*" });
            var cardFile = Path.Combine(path, "worker.agent.md");
            ctx.Factory.Services.GetRequiredService<IProjectMetadataService>().SetAgentCity(path, new AgentCityConfig { Enabled = true });
            ctx.OwnAgents(path, "worker");
            Git(path, "add -A"); Git(path, "commit -m scheda"); Git(path, "push origin main");
            ctx.IndexAgentFiles(path);
            var svc = ctx.Factory.Services.GetRequiredService<IAgentMergeRequestService>();
            var worktrees = ctx.Factory.Services.GetRequiredService<IAgentWorktreeManager>();
            var dispatcher = ctx.Factory.Services.GetRequiredService<AgentMessageDispatcher>();

            async Task<System.Collections.Generic.List<System.Text.Json.JsonElement>> Red()
            {
                var json = await ctx.Client.GetStringAsync("/api/A2A/mailbox/inbox?projectPath=" + Uri.EscapeDataString(path));
                var root = System.Text.Json.JsonDocument.Parse(json).RootElement;
                var list = root.ValueKind == System.Text.Json.JsonValueKind.Array ? root : root.GetProperty("messages");
                return list.EnumerateArray().Where(m => m.GetProperty("nothingDelivered").GetBoolean()).ToList();
            }
            async Task<string> LaunchEmpty()
            {
                var before = (await Red()).Count;
                var (launched, answer) = await ctx.PostJson("/api/AgentPrompts/launch", System.Text.Json.JsonSerializer.Serialize(new
                { projectPath = path, agentFilePath = cardFile, prompt = "Leggi <doc>.", useWorktree = true, parameterValues = new { doc = "manca.md" } }));
                Assert.AreEqual(System.Net.HttpStatusCode.OK, launched, answer);
                for (var i = 0; i < 60 && (await Red()).Count == before; i++) await Task.Delay(300);
                var red = await Red();
                Assert.AreEqual(before + 1, red.Count);
                return red.Select(m => m.GetProperty("launchRun").GetString())
                    .First(r => r == worktrees.ListSlotsAsync(path).Result.Single(s => s.Agent == "worker").Activity);
            }
            Task<(System.Net.HttpStatusCode, string)> Take(string run)
                => ctx.PostJson("/api/AgentWorkspace/take-launch", System.Text.Json.JsonSerializer.Serialize(new { projectPath = path, run }));

            ctx.Runner.Behavior = (_, _) => Task.FromResult("manca il documento");
            var first = await LaunchEmpty();
            var run = await LaunchEmpty();
            Assert.AreNotEqual(first, run);
            Assert.AreEqual(0, svc.Pending(path).Count);

            // Il ramo vuoto l'ha ripreso il secondo lancio: nella copia del primo non si entra più, e lo si dice.
            var (status, body) = await Take(first);
            Assert.AreEqual(System.Net.HttpStatusCode.UnprocessableEntity, status, body);

            // Il documento che mancava adesso c'è nel progetto: entrando, c'è anche nella copia.
            File.WriteAllText(Path.Combine(path, "manca.md"), "# eccolo\n");
            Git(path, "add -A"); Git(path, "commit -m documento"); Git(path, "push origin main");
            (status, body) = await Take(run);
            Assert.AreEqual(System.Net.HttpStatusCode.OK, status, body);
            var desk = (await worktrees.ListSlotsAsync(path)).Single(s => s.Agent == "worker");
            Assert.IsTrue(desk.Held); Assert.IsFalse(desk.Running);
            Assert.IsTrue(File.Exists(Path.Combine(desk.Path, "manca.md")), "la copia è quella del progetto di adesso");

            var plan = await dispatcher.PlanCopyRerunAsync(path, "worker");
            Assert.IsNull(plan.WhyNot, plan.WhyNot);
            Assert.IsTrue(plan.NothingDelivered);
            Assert.AreEqual("manca.md", plan.Values.Single().Value);

            async Task Again()
            {
                var calls = ctx.Runner.Calls;
                Assert.IsNull(await dispatcher.StartCopyRerunAsync(path, "worker", null, false));
                for (var i = 0; i < 100 && (dispatcher.IsRerunningInCopy(path, "worker") || ctx.Runner.Calls == calls); i++) await Task.Delay(300);
            }

            // Scheda ritoccata, ma ancora nessun file: niente consegna con i soli ritocchi, e la posta lo ridice.
            File.AppendAllText(Path.Combine(desk.Path, "worker.agent.md"), "\nScrivi sempre un file.\n");
            var said = (await Red()).Count;
            await Again();
            Assert.AreEqual(0, svc.Pending(path).Count, "i ritocchi della persona non sono il lavoro dell'agente");
            var red = await Red();
            Assert.AreEqual(said + 1, red.Count);
            Assert.AreEqual(2, red.Count(m => m.GetProperty("launchRun").GetString() == run), "anche il nuovo messaggio porta alla stessa copia");

            // Questa volta il file c'è: nasce la consegna, legata al lancio, e si può ancora rieseguire.
            ctx.Runner.Behavior = (req, _) =>
            {
                File.WriteAllText(Path.Combine(req.WorkingDirectory, "sintesi.md"), "# fatto\n");
                return Task.FromResult("fatto");
            };
            await Again();
            var request = svc.Pending(path).Single();
            Assert.AreEqual(run, request.RunId);
            Assert.IsTrue(svc.FilesOf(request).Any(f => f.Path == "sintesi.md"));
            Assert.IsFalse((await Red()).Any(m => m.TryGetProperty("launchRun", out var r) && r.GetString() == run), "non è più «senza file»");
            plan = await dispatcher.PlanCopyRerunAsync(path, "worker");
            Assert.IsNull(plan.WhyNot, plan.WhyNot);
            Assert.AreEqual(request.Id, plan.RequestId);
            Assert.AreEqual("manca.md", plan.Values.Single().Value);
        }

        /// <summary>
        /// Un lavoro finito in errore (28/12/2026): si entra nella sua copia, i file lasciati a metà sono salvati a nome
        /// dell'agente, e rieseguendolo la consegna li contiene.
        /// </summary>
        [TestMethod]
        public async Task Run_again_a_manual_launch_that_failed()
        {
            if (!GitAvail()) { Assert.Inconclusive("git non disponibile."); return; }

            using var ctx = new AgentCityContext();
            var (_, path) = SetupGitProject(ctx, "riesegui-errore");
            ctx.WriteLlmCitizen(path, "worker", "Lavoratore", new[] { "*" });
            var cardFile = Path.Combine(path, "worker.agent.md");
            ctx.Factory.Services.GetRequiredService<IProjectMetadataService>().SetAgentCity(path, new AgentCityConfig { Enabled = true });
            ctx.OwnAgents(path, "worker");
            Git(path, "add -A"); Git(path, "commit -m scheda"); Git(path, "push origin main");
            ctx.IndexAgentFiles(path);
            var svc = ctx.Factory.Services.GetRequiredService<IAgentMergeRequestService>();
            var dispatcher = ctx.Factory.Services.GetRequiredService<AgentMessageDispatcher>();
            async Task<System.Collections.Generic.List<System.Text.Json.JsonElement>> Failed()
                => System.Text.Json.JsonDocument.Parse(await ctx.Client.GetStringAsync("/api/A2A/mailbox/inbox?projectPath=" + Uri.EscapeDataString(path)))
                    .RootElement.GetProperty("messages").EnumerateArray().Where(m => m.GetProperty("failed").GetBoolean()).ToList();

            ctx.Runner.Behavior = (req, _) =>
            {
                File.WriteAllText(Path.Combine(req.WorkingDirectory, "meta.md"), "# a metà\n");
                throw new InvalidOperationException("motore caduto");
            };
            await ctx.PostJson("/api/AgentPrompts/launch", System.Text.Json.JsonSerializer.Serialize(new
            { projectPath = path, agentFilePath = cardFile, prompt = "Leggi <doc>.", useWorktree = true, parameterValues = new { doc = "a.md" } }));
            for (var i = 0; i < 60 && (await Failed()).Count == 0; i++) await Task.Delay(300);
            var run = (await Failed()).Single().GetProperty("launchRun").GetString();
            Assert.IsNotNull(run, "dal messaggio si entra nella copia");

            var (status, body) = await ctx.PostJson("/api/AgentWorkspace/take-launch", System.Text.Json.JsonSerializer.Serialize(new { projectPath = path, run }));
            Assert.AreEqual(System.Net.HttpStatusCode.OK, status, body);
            var worktrees = ctx.Factory.Services.GetRequiredService<IAgentWorktreeManager>();
            var desk = (await worktrees.ListSlotsAsync(path)).Single(s => s.Agent == "worker");
            Assert.AreEqual("# a metà\n", File.ReadAllText(Path.Combine(desk.Path, "meta.md")), "niente va perso");
            Assert.AreEqual(0, (await worktrees.UncommittedAsync(desk.Path)).Count);
            Assert.IsTrue(await worktrees.HasAgentCommitsAsync(path, "worker", desk.Path), "a nome dell'agente");

            // Già dentro, con un ritocco non salvato: ripremere il pulsante non lo attribuisce all'agente.
            File.WriteAllText(Path.Combine(desk.Path, "ritocco.md"), "mio\n");
            await ctx.PostJson("/api/AgentWorkspace/take-launch", System.Text.Json.JsonSerializer.Serialize(new { projectPath = path, run }));
            Assert.AreEqual(1, (await worktrees.UncommittedAsync(desk.Path)).Count, "resta della persona");
            File.Delete(Path.Combine(desk.Path, "ritocco.md"));

            ctx.Runner.Behavior = (req, _) =>
            {
                File.WriteAllText(Path.Combine(req.WorkingDirectory, "finito.md"), "# finito\n");
                return Task.FromResult("fatto");
            };
            Assert.IsNull(await dispatcher.StartCopyRerunAsync(path, "worker", null, false));
            for (var i = 0; i < 100 && (dispatcher.IsRerunningInCopy(path, "worker") || svc.Pending(path).Count == 0); i++) await Task.Delay(300);
            StringAssert.Contains(ctx.Runner.LastRequest.ComposedPrompt, "Leggi a.md.");
            var request = svc.Pending(path).Single();
            Assert.AreEqual(run, request.RunId);
            CollectionAssert.IsSubsetOf(new[] { "meta.md", "finito.md" }, svc.FilesOf(request).Select(f => f.Path).ToList());
            Assert.AreEqual(0, (await Failed()).Count, "non è più rosso: c'è la consegna");
        }

        /// <summary>Provato due volte, l'agente ha due consegne: si riesegue quella in cui si è entrati, con i SUOI valori.</summary>
        [TestMethod]
        public async Task Run_again_the_delivery_of_the_copy_not_the_latest_one()
        {
            if (!GitAvail()) { Assert.Inconclusive("git non disponibile."); return; }

            using var ctx = new AgentCityContext();
            var (_, path) = SetupGitProject(ctx, "riesegui-due");
            ctx.WriteLlmCitizen(path, "worker", "Lavoratore", new[] { "*" });
            var cardFile = Path.Combine(path, "worker.agent.md");
            ctx.Factory.Services.GetRequiredService<IProjectMetadataService>().SetAgentCity(path, new AgentCityConfig { Enabled = true });
            ctx.OwnAgents(path, "worker");
            Git(path, "add -A"); Git(path, "commit -m scheda"); Git(path, "push origin main");
            ctx.IndexAgentFiles(path);
            var svc = ctx.Factory.Services.GetRequiredService<IAgentMergeRequestService>();
            foreach (var doc in new[] { "uno", "due" })
            {
                ctx.Runner.Behavior = (req, _) =>
                {
                    File.WriteAllText(Path.Combine(req.WorkingDirectory, doc + ".md"), "# " + doc + "\n");
                    return Task.FromResult("fatto");
                };
                var before = svc.Pending(path).Count;
                await ctx.PostJson("/api/AgentPrompts/launch", System.Text.Json.JsonSerializer.Serialize(new
                { projectPath = path, agentFilePath = cardFile, prompt = "Scrivi <doc>.", useWorktree = true, parameterValues = new { doc } }));
                for (var i = 0; i < 60 && svc.Pending(path).Count == before; i++) await Task.Delay(300);
                await Task.Delay(500);
            }
            var pending = svc.Pending(path).OrderBy(r => r.CreatedAt).ToList();
            Assert.AreEqual(2, pending.Count);

            var (status, body) = await ctx.PostJson($"/api/AgentReview/requests/{pending[0].Id}/take", "{}");
            Assert.AreEqual(System.Net.HttpStatusCode.OK, status, body);
            var plan = await ctx.Factory.Services.GetRequiredService<AgentMessageDispatcher>().PlanCopyRerunAsync(path, "worker");
            Assert.IsNull(plan.WhyNot, plan.WhyNot);
            Assert.AreEqual(pending[0].Id, plan.RequestId, "la consegna in cui si è entrati");
            Assert.AreEqual("uno", plan.Values.Single().Value);
        }

        [TestMethod]
        public async Task Say_why_a_launch_of_an_earlier_version_cannot_run_again()
        {
            if (!GitAvail()) { Assert.Inconclusive("git non disponibile."); return; }

            using var ctx = new AgentCityContext();
            var (_, path) = SetupGitProject(ctx, "riesegui-vecchio");
            ctx.Factory.Services.GetRequiredService<IAgentMergeRequestService>().Open(path, "worker", "agent/main/x", "agent/x", "abc",
                Array.Empty<ChangedFile>(), Guid.NewGuid().ToString("N"));

            var plan = await ctx.Factory.Services.GetRequiredService<AgentMessageDispatcher>().PlanCopyRerunAsync(path, "worker");
            StringAssert.Contains(plan.WhyNot, "earlier version");
        }

        // ---- infrastruttura ----

        /// <summary>Un agente fidato riceve un incarico, lavora nella sua copia e lascia una consegna da approvare.</summary>
        private static async Task<(Guid Key, string Path, AgentMergeRequest Request)> DeliverOnce(AgentCityContext ctx, string name)
        {
            var (key, path) = SetupGitProject(ctx, name);
            ctx.WriteLlmCitizen(path, "worker", "Lavoratore", new[] { "*" });
            // La scheda è nel repository: è così che la copia dell'agente ce l'ha.
            Git(path, "add worker.agent.md"); Git(path, "commit -m scheda"); Git(path, "push origin main");
            ctx.IndexAgentFiles(path);
            ctx.Trust(path, "worker");
            ctx.Factory.Services.GetRequiredService<IProjectMetadataService>()
                .SetAgentCity(path, new AgentCityConfig { Enabled = true });
            ctx.OwnAgents(path, "worker");
            // Anche le responsabilità e la configurazione sono nel repository: nel rilancio nella copia si leggono da lì (D15, 06/12/2026).
            Git(path, "add -A"); Git(path, "commit -m responsabilita"); Git(path, "push origin main");
            ctx.Factory.Services.GetRequiredService<IAgentWorktreePreference>().Set(path, true);

            ctx.Runner.Behavior = (req, _) =>
            {
                File.WriteAllText(Path.Combine(req.WorkingDirectory, "deliverable.md"), "# prima\n");
                return Task.FromResult("fatto");
            };
            var rpc = await GatewayRpc.SendMessage(ctx.Client, key, "worker", "produci");
            Assert.IsFalse(rpc.IsError, $"{rpc.ErrorCode} {rpc.ErrorMessage}");
            await ctx.WaitForMessages(m => m.Any(x => x.ToAgent == "worker" && x.State == AgentMessage.StateEnum.Processed));

            var svc = ctx.Factory.Services.GetRequiredService<IAgentMergeRequestService>();
            var deadline = DateTime.UtcNow.AddSeconds(20);
            while (DateTime.UtcNow < deadline && svc.Pending(path).Count == 0)
                await Task.Delay(500);
            return (key, path, svc.Pending(path).Single());
        }

        private static (int Code, string Out) Git(string cwd, string args)
        {
            var p = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = "git", Arguments = args, WorkingDirectory = cwd,
                    UseShellExecute = false, RedirectStandardOutput = true,
                    RedirectStandardError = true, CreateNoWindow = true,
                }
            };
            p.StartInfo.EnvironmentVariables["GIT_TERMINAL_PROMPT"] = "0";
            p.Start();
            var o = p.StandardOutput.ReadToEnd();
            p.StandardError.ReadToEnd();
            p.WaitForExit(20000);
            return (p.ExitCode, o);
        }

        private static bool GitAvail() => Git(Path.GetTempPath(), "--version").Code == 0;

        private static (Guid Key, string Path) SetupGitProject(AgentCityContext ctx, string name)
        {
            var (key, path) = ctx.SeedProject(name);
            var origin = Path.Combine(ctx.Factory.DataDir, "origins", name + ".git");
            Directory.CreateDirectory(origin); Git(origin, "init --bare");
            Git(path, "init -b main");
            Git(path, "config user.email carlo@test.local"); Git(path, "config user.name Test");
            Git(path, "config commit.gpgsign false");
            File.WriteAllText(Path.Combine(path, "README.md"), "# base\n");
            Git(path, "add README.md"); Git(path, "commit -m base");
            Git(path, $"remote add origin \"{origin}\""); Git(path, "push -u origin main");
            return (key, path);
        }
    }
}
