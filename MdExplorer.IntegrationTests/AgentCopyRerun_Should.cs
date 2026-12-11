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
    /// «Rilancia l'agente qui» (02/12/2026): la consegna di un agente non piace, la persona entra nella sua copia,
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
