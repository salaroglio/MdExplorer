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
    /// Fase 7g — cancello del merge. Il deliverable-doc pushato viene auto-fuso nel default e
    /// pushato (gate meccanico che auto-approva); un
    /// conflitto → not-ready (l'agente rilavora). Il merge gira nel worktree in detached HEAD.
    /// <para>Richiede <c>git</c> nel PATH.</para>
    /// </summary>
    [TestClass]
    public class AgentAutoMerge_Should
    {
        [TestInitialize]
        public void ResetCwd() => Directory.SetCurrentDirectory(AppContext.BaseDirectory);

        private static (int Code, string Out) Git(string cwd, string args)
        {
            var p = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = "git", Arguments = args, WorkingDirectory = cwd,
                    UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true,
                }
            };
            p.StartInfo.EnvironmentVariables["GIT_TERMINAL_PROMPT"] = "0";
            p.Start();
            var o = p.StandardOutput.ReadToEnd();
            p.StandardError.ReadToEnd();
            p.WaitForExit(60000);
            return (p.ExitCode, o);
        }

        private static (Guid Key, string Path) SetupGitProject(AgentCityContext ctx, string name)
        {
            var (key, path) = ctx.SeedProject(name);
            var origin = Path.Combine(ctx.Factory.DataDir, "origins", name + ".git");
            Directory.CreateDirectory(origin); Git(origin, "init --bare");
            Git(path, "init -b main");
            Git(path, "config user.email agent@test.local"); Git(path, "config user.name Test"); Git(path, "config commit.gpgsign false");
            File.WriteAllText(Path.Combine(path, "README.md"), "# base\n");
            Git(path, "add -A"); Git(path, "commit -m base");
            Git(path, $"remote add origin \"{origin}\""); Git(path, "push -u origin main");
            return (key, path);
        }

        private static bool GitAvail() => Git(Path.GetTempPath(), "--version").Code == 0;

        [TestMethod]
        public async Task Auto_merge_a_clean_deliverable_into_default()
        {
            if (!GitAvail()) { Assert.Inconclusive("git non disponibile."); return; }
            using var ctx = new AgentCityContext();
            var (_, path) = SetupGitProject(ctx, "am-clean");
            var m = ctx.Factory.Services.GetRequiredService<IAgentWorktreeManager>();

            var prep = await m.PrepareForRunAsync(path, "worker", "act1", baseBranch: "main");
            Assert.IsTrue(prep.Success, prep.Error);
            File.WriteAllText(Path.Combine(prep.WorktreePath, "deliverable.md"), "# out\n");
            var pushed = await m.CommitAndPushBranchAsync(path, "worker", "deliverable");
            Assert.IsNotNull(pushed);

            // Il merge è locale: vuole il ref locale, non il nome pubblicato su origin.
            var outcome = (await m.MergeDeliverableAsync(path, "worker", pushed.LocalBranch, pushed.HeadSha, "main")).Outcome;
            Assert.AreEqual(DeliverableMergeOutcome.Merged, outcome);

            // Il deliverable è ora nel default di origin.
            Git(path, "fetch origin");
            Assert.AreEqual(0, Git(path, "cat-file -e origin/main:deliverable.md").Code, "il deliverable è in origin/main");
        }

        [TestMethod]
        public async Task Merge_in_a_temporary_copy_when_a_window_works_in_the_agent_copy()
        {
            // Diagnostica 87W9-EZ (18/12/2026): la persona era ancora nella copia dell'agente («Ci metto mano») quando ha
            // autorizzato; la fusione fatta lì ha lasciato la copia senza ramo e la toolbar mostrava «no branch».
            if (!GitAvail()) { Assert.Inconclusive("git non disponibile."); return; }
            using var ctx = new AgentCityContext();
            var (_, path) = SetupGitProject(ctx, "am-finestra");
            var m = ctx.Factory.Services.GetRequiredService<IAgentWorktreeManager>();

            var prep = await m.PrepareForRunAsync(path, "worker", "act1", baseBranch: "main");
            Assert.IsTrue(prep.Success, prep.Error);
            File.WriteAllText(Path.Combine(prep.WorktreePath, "deliverable.md"), "# out\n");
            var pushed = await m.CommitAndPushBranchAsync(path, "worker", "deliverable");
            Assert.IsNotNull(pushed);
            var branchBefore = Git(prep.WorktreePath, "rev-parse --abbrev-ref HEAD").Out.Trim();

            var windows = ctx.Factory.Services.GetRequiredService<MdExplorer.Services.DatabaseManager.IDatabaseManager>();
            windows.RegisterConnection("finestra-nella-copia", prep.WorktreePath);
            try
            {
                var outcome = (await m.MergeDeliverableAsync(path, "worker", pushed.LocalBranch, pushed.HeadSha, "main")).Outcome;
                Assert.AreEqual(DeliverableMergeOutcome.Merged, outcome);
            }
            finally { windows.UnregisterConnection("finestra-nella-copia"); }

            Assert.AreEqual(branchBefore, Git(prep.WorktreePath, "rev-parse --abbrev-ref HEAD").Out.Trim(),
                "la copia in cui lavora la finestra resta sul suo ramo");
            Git(path, "fetch origin");
            Assert.AreEqual(0, Git(path, "cat-file -e origin/main:deliverable.md").Code, "il lavoro è comunque fuso in origin/main");
        }

        [TestMethod]
        public async Task Follow_the_published_branch_when_the_person_pushes_corrections_from_the_copy()
        {
            // Diagnostica ENGM-CE (21/12/2026): nella copia dell'agente la persona ha fatto commit e push con la toolbar
            // git; la richiesta restava sulla consegna vecchia e «Autorizza» rispondeva per sempre «il lavoro è cambiato».
            if (!GitAvail()) { Assert.Inconclusive("git non disponibile."); return; }
            using var ctx = new AgentCityContext();
            var (_, path) = SetupGitProject(ctx, "am-segue");
            var m = ctx.Factory.Services.GetRequiredService<IAgentWorktreeManager>();
            var svc = ctx.Factory.Services.GetRequiredService<IAgentMergeRequestService>();

            var prep = await m.PrepareForRunAsync(path, "worker", "act1", baseBranch: "main");
            Assert.IsTrue(prep.Success, prep.Error);
            File.WriteAllText(Path.Combine(prep.WorktreePath, "deliverable.md"), "# out\n");
            var pushed = await m.CommitAndPushBranchAsync(path, "worker", "deliverable");
            Assert.IsNotNull(pushed);
            var request = svc.Open(path, "worker", pushed.Branch, pushed.LocalBranch, pushed.HeadSha,
                await m.ChangedFilesAsync(path, "worker"), baseBranch: pushed.Base);

            // La persona corregge nella copia e pubblica dalla toolbar: push diretto, la richiesta non lo sa.
            File.WriteAllText(Path.Combine(prep.WorktreePath, "correzione.md"), "# corretto\n");
            Git(prep.WorktreePath, "add -A"); Git(prep.WorktreePath, "commit -m correzione");
            Assert.AreEqual(0, Git(prep.WorktreePath, $"push origin HEAD:{pushed.Branch}").Code);
            var corrected = Git(prep.WorktreePath, "rev-parse HEAD").Out.Trim();

            // Il pannello si carica: la richiesta segue il ramo e mostra la versione nuova, con il file nuovo.
            var (status, json) = await ctx.GetJson("/api/AgentReview/requests?projectPath=" + Uri.EscapeDataString(path));
            Assert.AreEqual(System.Net.HttpStatusCode.OK, status);
            var shown = json.RootElement.GetProperty("requests").EnumerateArray()
                .Single(r => r.GetProperty("id").GetString() == request.Id.ToString());
            Assert.AreEqual(corrected, shown.GetProperty("headSha").GetString(), "la pagina mostra la versione corretta");
            Assert.IsTrue(svc.FilesOf(svc.Get(request.Id)).Any(f => f.Path == "correzione.md"), "i file sono quelli della versione nuova");

            // Si autorizza ciò che si è visto: la fusione riesce e porta anche la correzione.
            var decided = await svc.ApproveAsync(request.Id, corrected);
            Assert.AreEqual(AgentMergeRequest.StatusEnum.Merged, decided.Status, decided.Note);
            Git(path, "fetch origin");
            Assert.AreEqual(0, Git(path, "cat-file -e origin/main:correzione.md").Code, "la correzione è in origin/main");
        }

        [TestMethod]
        public async Task Sign_the_agent_work_as_its_author_with_the_responsible_person_as_committer_and_the_approval_as_the_person()
        {
            if (!GitAvail()) { Assert.Inconclusive("git non disponibile."); return; }
            using var ctx = new AgentCityContext();
            var (_, path) = SetupGitProject(ctx, "am-firme");
            var m = ctx.Factory.Services.GetRequiredService<IAgentWorktreeManager>();

            var prep = await m.PrepareForRunAsync(path, "worker", "act1", baseBranch: "main");
            Assert.IsTrue(prep.Success, prep.Error);
            File.WriteAllText(Path.Combine(prep.WorktreePath, "deliverable.md"), "# out\n");
            var pushed = await m.CommitAndPushBranchAsync(path, "worker", "deliverable");
            Assert.IsNotNull(pushed);
            Git(path, "fetch origin");
            Assert.AreEqual("worker <worker@agents.mde> | Test <agent@test.local>",
                Git(path, $"log -1 --format=\"%an <%ae> | %cn <%ce>\" {pushed.HeadSha}").Out.Trim(), "autore l'agente, committer chi ne risponde");

            var outcome = (await m.MergeDeliverableAsync(path, "worker", pushed.LocalBranch, pushed.HeadSha, "main")).Outcome;
            Assert.AreEqual(DeliverableMergeOutcome.Merged, outcome);
            Git(path, "fetch origin");
            Assert.AreEqual("Test <agent@test.local> | Test <agent@test.local>",
                Git(path, "log -1 --format=\"%an <%ae> | %cn <%ce>\" origin/main").Out.Trim(), "la fusione la firma chi approva");
            Assert.AreEqual(2, Git(path, "log -1 --format=%p origin/main").Out.Trim().Split(' ').Length,
                "l'approvazione è un commit di fusione anche senza novità su main");
            StringAssert.Contains(Git(path, "log -1 --format=%s origin/main").Out, "worker");
        }

        [TestMethod]
        public async Task Report_conflict_when_the_deliverable_clashes_with_main()
        {
            if (!GitAvail()) { Assert.Inconclusive("git non disponibile."); return; }
            using var ctx = new AgentCityContext();
            var (_, path) = SetupGitProject(ctx, "am-conflict");
            var m = ctx.Factory.Services.GetRequiredService<IAgentWorktreeManager>();

            // Branch d'attività del reviewer che cambia README (partendo da base).
            var wt = await m.EnsureWorktreeAsync(path, "reviewer");
            Git(wt, "checkout -B agent/reviewer/actB");
            File.WriteAllText(Path.Combine(wt, "README.md"), "# reviewer-side\n");
            Git(wt, "add -A"); Git(wt, "commit -m reviewer-change");

            // Nel frattempo il default avanza in modo conflittuale (stessa riga di README).
            File.WriteAllText(Path.Combine(path, "README.md"), "# main-side\n");
            Git(path, "add -A"); Git(path, "commit -m main-change"); Git(path, "push origin main");

            var outcome = (await m.MergeDeliverableAsync(path, "reviewer", "agent/reviewer/actB", "agent/reviewer/actB", "main")).Outcome;
            Assert.AreEqual(DeliverableMergeOutcome.Conflict, outcome, "il merge conflittuale → not-ready, niente merge");
        }

        [TestMethod]
        public async Task Not_merge_by_itself_anymore_even_with_the_old_flag_on()
        {
            if (!GitAvail()) { Assert.Inconclusive("git non disponibile."); return; }
            using var ctx = new AgentCityContext();
            var (key, path) = SetupGitProject(ctx, "am-e2e");
            ctx.WriteLlmCitizen(path, "worker", "Lavoratore", new[] { "*" });
            ctx.IndexAgentFiles(path);
            ctx.Trust(path, "worker");
            ctx.Factory.Services.GetRequiredService<IProjectMetadataService>()
                .SetAgentCity(path, new AgentCityConfig { Enabled = true });
            ctx.Factory.Services.GetRequiredService<MdExplorer.Services.AgentRun.IAgentWorktreePreference>().Set(path, true);

            // Il fake agente scrive un deliverable nel suo worktree.
            ctx.Runner.Behavior = (req, _) =>
            {
                File.WriteAllText(Path.Combine(req.WorkingDirectory, "from-agent.md"), "# agent output\n");
                return Task.FromResult("ok");
            };

            var rpc = await GatewayRpc.SendMessage(ctx.Client, key, "worker", "produci");
            Assert.IsFalse(rpc.IsError, $"{rpc.ErrorCode} {rpc.ErrorMessage}");
            await ctx.WaitForMessages(msgs => msgs.Any(x => x.ToAgent == "worker" && x.State == AgentMessage.StateEnum.Processed));

            // Si attende comunque, per dare a un eventuale (indesiderato) auto-merge il tempo
            // di manifestarsi: un test che non aspetta non dimostra un'assenza.
            var deadline = DateTime.UtcNow.AddSeconds(20);
            bool merged = false;
            while (DateTime.UtcNow < deadline)
            {
                Git(path, "fetch origin");
                if (Git(path, "cat-file -e origin/main:from-agent.md").Code == 0) { merged = true; break; }
                await Task.Delay(500);
            }
            // Il merge automatico e' RITIRATO: il deliverable propone, non entra da solo.
            // Questo test resta come guardia — se un giorno tornasse a fondere in silenzio,
            // qui si accorgerebbe qualcuno.
            Assert.IsFalse(merged,
                "il deliverable non deve entrare in main da solo: ora apre una richiesta");
        }
    }
}
