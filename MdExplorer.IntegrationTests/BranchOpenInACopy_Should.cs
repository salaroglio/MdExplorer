using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using MdExplorer.IntegrationTests.Infrastructure;
using MdExplorer.Services.Git.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MdExplorer.IntegrationTests
{
    /// <summary>
    /// Un ramo aperto in un'altra cartella dello stesso repository (la copia di un giro, o un'altra copia di git worktree) non si
    /// apre nella cartella del progetto: git rifiuta con «it is the current HEAD of a linked repository». L'elenco dei rami dice
    /// dove è aperto e di quale giro è la copia; il cambio di ramo si ferma con un messaggio che dice dove ci si lavora.
    /// <para>Richiede <c>git</c> nel PATH.</para>
    /// </summary>
    [TestClass]
    public class BranchOpenInACopy_Should
    {
        [TestMethod]
        public async Task Tell_which_branches_are_open_in_a_round_copy_or_another_copy_and_not_switch_to_them()
        {
            if (!GitAvail()) { Assert.Inconclusive("git non disponibile."); return; }

            using var ctx = new AgentCityContext();
            var repo = Path.Combine(ctx.Factory.DataDir, "progetto-con-copie");
            Directory.CreateDirectory(repo);
            Assert.AreEqual(0, Git(repo, "init -q -b main").Code);
            Git(repo, "config user.email prova@example.com"); Git(repo, "config user.name Prova");
            File.WriteAllText(Path.Combine(repo, "a.md"), "# a\n");
            Git(repo, "add -A"); Assert.AreEqual(0, Git(repo, "commit -q -m primo").Code);
            Git(repo, "branch workflow/r1"); Git(repo, "branch a-mano"); Git(repo, "branch libero");
            var roundCopy = Path.Combine(repo, ".worktrees", "giro-r1");
            var otherCopy = Path.Combine(ctx.Factory.DataDir, "altra-copia");
            Assert.AreEqual(0, Git(repo, $"worktree add -q \"{roundCopy}\" workflow/r1").Code);
            Assert.AreEqual(0, Git(repo, $"worktree add -q \"{otherCopy}\" a-mano").Code);

            using var scope = ctx.Factory.Services.CreateScope();
            var git = scope.ServiceProvider.GetRequiredService<IModernGitService>();

            var branches = (await git.GetBranchesAsync(repo, includeRemote: false)).ToDictionary(b => b.Name);
            Assert.AreEqual("r1", branches["workflow/r1"].RoundId, "il ramo del giro è aperto nella sua copia");
            Assert.IsNotNull(branches["workflow/r1"].OpenIn);
            Assert.IsNull(branches["a-mano"].RoundId, "una copia fatta a mano non è la copia di un giro");
            StringAssert.Contains(branches["a-mano"].OpenIn, "altra-copia");
            Assert.IsNull(branches["main"].OpenIn, "il ramo della cartella del progetto non è «altrove»");
            Assert.IsNull(branches["libero"].OpenIn);

            var toRound = await git.CheckoutBranchAsync(repo, "workflow/r1");
            Assert.IsFalse(toRound.Success);
            StringAssert.Contains(toRound.ErrorMessage, "r1");
            Assert.IsFalse(toRound.ErrorMessage.Contains("linked repository"), "niente errore grezzo di git: " + toRound.ErrorMessage);

            var toOther = await git.CheckoutBranchAsync(repo, "a-mano");
            Assert.IsFalse(toOther.Success);
            StringAssert.Contains(toOther.ErrorMessage, "altra-copia");

            var free = await git.CheckoutBranchAsync(repo, "libero");
            Assert.IsTrue(free.Success, free.ErrorMessage);
            Assert.AreEqual("libero", Git(repo, "branch --show-current").Out.Trim());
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
            p.WaitForExit(60000);
            return (p.ExitCode, o);
        }

        private static bool GitAvail() => Git(Path.GetTempPath(), "--version").Code == 0;
    }
}
