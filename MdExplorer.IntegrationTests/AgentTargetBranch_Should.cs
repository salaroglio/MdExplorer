using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using MdExplorer.IntegrationTests.Infrastructure;
using MdExplorer.Services.AgentRun;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MdExplorer.IntegrationTests
{
    /// <summary>
    /// Il ramo di destinazione (sprint 2026-12-04-Ramo-Del-Workflow, F0): il lavoro di un agente entra nel ramo da cui è
    /// partito, il ramo corrente del progetto, non nel ramo predefinito del repository. Dopo «Autorizza» la cartella del
    /// progetto, se è su quel ramo, va avanti da sola quando si può senza fondere né toccare le modifiche in corso (D11).
    /// <para>Il progetto lavora sul ramo <c>lavoro</c>; il predefinito resta <c>main</c>. Richiede <c>git</c> nel PATH.</para>
    /// </summary>
    [TestClass]
    public class AgentTargetBranch_Should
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

        private static bool GitAvail() => Git(Path.GetTempPath(), "--version").Code == 0;

        /// <summary>Un progetto con origin: <c>main</c> predefinito, e la persona che lavora su <c>lavoro</c>, pubblicato.</summary>
        private static string SetupOnWorkBranch(AgentCityContext ctx, string name)
        {
            var (_, path) = ctx.SeedProject(name);
            var origin = Path.Combine(ctx.Factory.DataDir, "origins", name + ".git");
            Directory.CreateDirectory(origin); Git(origin, "init --bare -b main");
            Git(path, "init -b main");
            Git(path, "config user.email agent@test.local"); Git(path, "config user.name Test"); Git(path, "config commit.gpgsign false");
            File.WriteAllText(Path.Combine(path, "README.md"), "# base\n");
            Git(path, "add -A"); Git(path, "commit -m base");
            Git(path, $"remote add origin \"{origin}\""); Git(path, "push -u origin main");
            Git(path, "remote set-head origin main");
            Git(path, "checkout -b lavoro"); Git(path, "push -u origin lavoro");
            return path;
        }

        /// <summary>Un agente lavora partendo da <c>lavoro</c>, consegna, e la consegna si autorizza.</summary>
        private static async Task<(IAgentMergeRequestService Svc, MdExplorer.Abstractions.Entities.UserDB.AgentMergeRequest Request, string Into)>
            DeliverAndApprove(AgentCityContext ctx, string path, string file, string content)
        {
            var m = ctx.Factory.Services.GetRequiredService<IAgentWorktreeManager>();
            var svc = ctx.Factory.Services.GetRequiredService<IAgentMergeRequestService>();
            var prep = await m.PrepareForRunAsync(path, "worker", "act1", baseBranch: "lavoro");
            Assert.IsTrue(prep.Success, prep.Error);
            File.WriteAllText(Path.Combine(prep.WorktreePath, file), content);
            var pushed = await m.CommitAndPushBranchAsync(path, "worker", "deliverable");
            Assert.IsNotNull(pushed);
            Assert.AreEqual("lavoro", pushed.Base, "la consegna sa dove entrerà");

            var request = svc.Open(path, "worker", pushed.Branch, pushed.LocalBranch, pushed.HeadSha,
                await m.ChangedFilesAsync(path, "worker"), baseBranch: pushed.Base);
            var decided = await svc.ApproveAsync(request.Id, pushed.HeadSha);
            Assert.AreEqual(MdExplorer.Abstractions.Entities.UserDB.AgentMergeRequest.StatusEnum.Merged, decided.Status, decided.Note);
            return (svc, decided, await svc.IntoBranchAsync(decided));
        }

        [TestMethod]
        public async Task Bring_the_approved_work_into_the_branch_it_started_from_and_move_the_folder_forward()
        {
            if (!GitAvail()) { Assert.Inconclusive("git non disponibile."); return; }
            using var ctx = new AgentCityContext();
            var path = SetupOnWorkBranch(ctx, "dest-lavoro");

            var (svc, request, into) = await DeliverAndApprove(ctx, path, "deliverable.md", "# dall'agente\n");
            Assert.AreEqual("lavoro", into);
            Git(path, "fetch origin");
            Assert.AreEqual(0, Git(path, "cat-file -e origin/lavoro:deliverable.md").Code, "il lavoro è entrato nel ramo da cui era partito");
            Assert.AreNotEqual(0, Git(path, "cat-file -e origin/main:deliverable.md").Code, "e non nel ramo predefinito");

            // D11: la cartella è su «lavoro», pulita: va avanti da sola, e il lavoro si vede subito.
            var folder = await svc.BringFolderForwardAsync(request, into);
            Assert.IsTrue(folder.Done, folder.Problem);
            Assert.IsTrue(File.Exists(Path.Combine(path, "deliverable.md")), "il lavoro autorizzato è nella cartella");
        }

        [TestMethod]
        public async Task Leave_the_folder_alone_when_your_changes_touch_the_same_file_or_you_are_on_another_branch()
        {
            if (!GitAvail()) { Assert.Inconclusive("git non disponibile."); return; }
            using var ctx = new AgentCityContext();
            var path = SetupOnWorkBranch(ctx, "dest-modifiche");

            // La persona sta scrivendo nello stesso file che l'agente ha cambiato: la cartella non si tocca.
            File.WriteAllText(Path.Combine(path, "README.md"), "# base\nmia modifica in corso\n");
            var (svc, request, into) = await DeliverAndApprove(ctx, path, "README.md", "# base\ndall'agente\n");
            var folder = await svc.BringFolderForwardAsync(request, into);
            Assert.IsFalse(folder.Done, "le modifiche in corso sugli stessi file fermano l'avanzamento");
            Assert.IsTrue(folder.SameBranch);
            Assert.IsFalse(string.IsNullOrWhiteSpace(folder.Problem), "e si dice il perché");
            StringAssert.Contains(File.ReadAllText(Path.Combine(path, "README.md")), "mia modifica in corso", "la modifica in corso è rimasta");

            // Su un altro ramo la cartella non si tocca, e non c'è niente da dire.
            Git(path, "stash"); Git(path, "checkout main");
            var other = await svc.BringFolderForwardAsync(request, into);
            Assert.IsFalse(other.Done);
            Assert.IsFalse(other.SameBranch);
        }

        [TestMethod]
        public async Task Refuse_to_start_from_a_branch_that_is_not_on_origin()
        {
            if (!GitAvail()) { Assert.Inconclusive("git non disponibile."); return; }
            using var ctx = new AgentCityContext();
            var path = SetupOnWorkBranch(ctx, "dest-non-pubblicato");
            Git(path, "checkout -b solo-qui");
            var m = ctx.Factory.Services.GetRequiredService<IAgentWorktreeManager>();

            var prep = await m.PrepareForRunAsync(path, "worker", "act1", baseBranch: "solo-qui");
            Assert.IsFalse(prep.Success, "il lavoro partirebbe da un ramo che l'autorizzazione non saprebbe dove pubblicare");
            StringAssert.Contains(prep.Error, "solo-qui");

            var none = await m.PrepareForRunAsync(path, "worker", "act2", baseBranch: null);
            Assert.IsFalse(none.Success, "senza ramo di destinazione non si indovina");
        }

        [TestMethod]
        public async Task Keep_bringing_into_the_default_branch_a_request_born_before()
        {
            if (!GitAvail()) { Assert.Inconclusive("git non disponibile."); return; }
            using var ctx = new AgentCityContext();
            var path = SetupOnWorkBranch(ctx, "dest-prima");
            var svc = ctx.Factory.Services.GetRequiredService<IAgentMergeRequestService>();

            // Una richiesta nata prima del 04/12/2026: niente ramo di destinazione, né nella richiesta né nel ramo.
            var old = svc.Open(path, "worker", "agent/worker/vecchio-pubblicato", "agent/worker/vecchio", "abc",
                Array.Empty<ChangedFile>());
            Assert.AreEqual("main", await svc.IntoBranchAsync(old), "il suo lavoro partiva dal ramo predefinito, e lì entra");
        }

        [TestMethod]
        public async Task Clean_up_an_agent_branch_merged_into_its_own_target_branch()
        {
            if (!GitAvail()) { Assert.Inconclusive("git non disponibile."); return; }
            using var ctx = new AgentCityContext();
            var path = SetupOnWorkBranch(ctx, "dest-pulizia");
            var m = ctx.Factory.Services.GetRequiredService<IAgentWorktreeManager>();

            var (_, request, _) = await DeliverAndApprove(ctx, path, "deliverable.md", "# x\n");
            Git(path, "fetch origin");
            var merged = await m.ListMergedAgentBranchesAsync(path, null);
            CollectionAssert.Contains(merged.ToList(), request.LocalBranch, "fuso nel suo ramo di destinazione, anche se non nel predefinito");
        }
    }
}
