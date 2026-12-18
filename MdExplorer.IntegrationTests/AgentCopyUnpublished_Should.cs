using System;
using System.IO;
using System.Threading.Tasks;
using MdExplorer.Services.AgentRun;
using MdExplorer.Services.Git;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MdExplorer.IntegrationTests
{
    /// <summary>
    /// 18/12/2026: la copia di un agente era su un ramo partito da un ramo di giro che su origin non c'è più
    /// (giro annullato). Contare i commit non pubblicati faceva «origin/&lt;ramo del giro&gt;..HEAD» → git usciva con 128,
    /// e uscire dalla copia andava in errore: la sessione d'intervento restava aperta e l'agente in pausa.
    /// </summary>
    [TestClass]
    public class AgentCopyUnpublished_Should
    {
        private string _dir;

        [TestInitialize]
        public void Init()
        {
            _dir = Path.Combine(Path.GetTempPath(), "copy-unpub-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
        }

        [TestCleanup]
        public void Cleanup()
        {
            try { Directory.Delete(_dir, true); } catch { }
        }

        [TestMethod]
        public async Task RamoDiDestinazioneSparitoDaOrigin_ContaICommitCheOriginNonHa()
        {
            var origin = Path.Combine(_dir, "origin.git");
            var work = Path.Combine(_dir, "lavoro");
            Directory.CreateDirectory(origin);
            Directory.CreateDirectory(work);
            GitCli.Run(origin, "init", "--bare", "-b", "main");
            GitCli.Run(work, "init", "-b", "main");
            GitCli.Run(work, "config", "user.email", "test@test.local");
            GitCli.Run(work, "config", "user.name", "Test");
            GitCli.Run(work, "remote", "add", "origin", origin);
            File.WriteAllText(Path.Combine(work, "a.md"), "a");
            GitCli.Run(work, "add", "-A");
            GitCli.Run(work, "commit", "-m", "base");
            GitCli.Run(work, "push", "-q", "origin", "main");
            GitCli.Run(work, "fetch", "-q", "origin");

            // Il ramo dell'agente parte da un ramo di giro mai arrivato su origin (o cancellato).
            GitCli.Run(work, "checkout", "-q", "-b", "agent/giro-x/perimetro");
            GitCli.Run(work, "config", "branch.agent/giro-x/perimetro.mdeBase", "workflow/giro-x");
            File.WriteAllText(Path.Combine(work, "b.md"), "b");
            GitCli.Run(work, "add", "-A");
            GitCli.Run(work, "commit", "-m", "lavoro dell'agente");

            var manager = new AgentWorktreeManager(NullLogger<AgentWorktreeManager>.Instance, null, null, null);

            var n = await manager.UnpublishedCommitsAsync(work, "agent/giro-x/perimetro");

            Assert.AreEqual(1, n, "il commit dell'agente non è su nessun ramo di origin");
            // Il ramo di destinazione manca su origin: chi pubblica non apre una richiesta verso di lui.
            Assert.AreEqual("workflow/giro-x", await manager.TargetMissingOnOriginAsync(work, "agent/giro-x/perimetro"));

            GitCli.Run(work, "push", "-q", "origin", "main:refs/heads/workflow/giro-x");
            GitCli.Run(work, "fetch", "-q", "origin");
            Assert.IsNull(await manager.TargetMissingOnOriginAsync(work, "agent/giro-x/perimetro"), "il ramo ora c'è");
        }
    }
}
