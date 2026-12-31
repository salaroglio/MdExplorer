using System;
using System.IO;
using System.Linq;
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
    /// Lo step programma nel servizio (sprint 2026-12-17-Lo-Step-Programma, F2): arriva in posta a chi ne risponde con
    /// «Avvia»; il programma gira in una copia sua con gli argomenti intatti, i soli file di <c>produces</c> entrano nel ramo
    /// del giro con un commit pubblicato, e il codice di uscita chiude lo step.
    /// </summary>
    [TestClass]
    public class ProgramStep_Should
    {
        private const string Workflow = @"{
  ""mde_workflow"": 4, ""title"": ""Estrazione"",
  ""variables"": { ""codice"": { ""description"": ""il codice"", ""from"": ""launch"", ""type"": ""text"" } },
  ""steps"": [
    { ""id"": ""estrai"", ""title"": ""Estrai"", ""run"": ""tools/estrai.sh"", ""args"": [""{codice}"", ""a & b | c %PATH% \""q\"" $HOME""],
      ""owner"": ""Direzione"", ""sandbox"": ""SANDBOX"", ""trigger"": { ""launch"": true },
      ""produces"": [ { ""id"": ""esito"", ""path"": ""esiti/esito.md"" } ] }
  ]
}";

        private const string Writes = "#!/bin/bash\nmkdir -p esiti\nprintf '%s\\n' \"$@\" > esiti/esito.md\necho scarto > scarto.txt\n";
        private const string Fails = "#!/bin/bash\necho 'riga uno' >&2\necho 'boom finale' >&2\nexit 3\n";

        private static string Setup(AgentCityContext ctx, string name, string script, string sandbox = "off")
        {
            var (_, path) = ctx.SeedProject(name);
            ctx.SetGitEmail(path, "io@test.local");
            var meta = ctx.Factory.Services.GetRequiredService<IProjectMetadataService>();
            meta.SetAgentCity(path, new MdExplorer.Service.Models.AgentCityConfig { Enabled = true, UseAgentWorktrees = false });
            ctx.OwnAgents(path);
            File.AppendAllText(Path.Combine(path, "ownership.md"), "| Direzione | Io | io@test.local | |\n");

            Directory.CreateDirectory(Path.Combine(path, "tools"));
            File.WriteAllText(Path.Combine(path, "tools", "estrai.sh"), script);
            Directory.CreateDirectory(Path.Combine(path, "esiti"));
            File.WriteAllText(Path.Combine(path, "esiti", "README.md"), "# Esiti\n");
            File.WriteAllText(Path.Combine(path, "workflow.md"), "---\nmde_type: workflow\nworkflow: estrazione.workflow.json\n---\n# Estrazione\n");
            File.WriteAllText(Path.Combine(path, "estrazione.workflow.json"), Workflow.Replace("SANDBOX", sandbox));
            var city = meta.GetAgentCity(path);
            city.WorkflowDocs = new System.Collections.Generic.List<string> { "workflow.md" };
            meta.SetAgentCity(path, city);

            var origin = Path.Combine(Path.GetTempPath(), "origin-" + Guid.NewGuid().ToString("N") + ".git");
            Git(Path.GetTempPath(), "init", "--bare", "-b", "main", origin);
            Git(path, "config", "user.name", "Io");
            Git(path, "remote", "add", "origin", origin);
            Git(path, "add", "-A");
            Git(path, "commit", "-q", "-m", "progetto");
            Git(path, "push", "-q", "-u", "origin", "main");
            return path;
        }

        private static string Git(string cwd, params string[] args)
        {
            var info = new System.Diagnostics.ProcessStartInfo("git") { WorkingDirectory = cwd, RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
            foreach (var a in args) info.ArgumentList.Add(a);
            using var p = System.Diagnostics.Process.Start(info);
            var output = p.StandardOutput.ReadToEnd();
            var error = p.StandardError.ReadToEnd();
            p.WaitForExit();
            Assert.AreEqual(0, p.ExitCode, $"git {string.Join(' ', args)}: {error}");
            return output;
        }

        private static RoundState Round(AgentCityContext ctx, string path, string roundId)
            => RoundLedger.Load(ctx.Factory.Services.GetRequiredService<IRoundStore>().Root(path), roundId);

        private static Task<(System.Net.HttpStatusCode Status, string Body)> Trust(AgentCityContext ctx, string path)
            => ctx.PostJson("/api/MdExecution/SetTrust", System.Text.Json.JsonSerializer.Serialize(new { projectPath = path, trusted = true }));

        private static Task<(System.Net.HttpStatusCode Status, string Body)> Start(AgentCityContext ctx, AgentMessage turn)
            => ctx.PostJson("/api/A2A/mailbox/reply", System.Text.Json.JsonSerializer.Serialize(new
            {
                conversationId = turn.ConversationId.ToString(), messageId = turn.Id.ToString(), body = "Start", choice = true,
            }));

        private static async Task<RoundEvent> WaitForEnd(AgentCityContext ctx, string path, string roundId)
        {
            var deadline = DateTime.UtcNow.AddSeconds(30);
            while (DateTime.UtcNow < deadline)
            {
                var last = Round(ctx, path, roundId).EventsOf("estrai").LastOrDefault();
                if (last?.Type is RoundEventType.Done or RoundEventType.Failed) return last;
                await Task.Delay(250);
            }
            Assert.Fail("lo step programma non è finito: " + string.Join(", ", Round(ctx, path, roundId).EventsOf("estrai").Select(e => e.Type)));
            return null;
        }

        [TestMethod]
        public async Task Run_the_program_with_its_arguments_intact_and_deliver_only_its_products()
        {
            using var ctx = new AgentCityContext();
            var path = Setup(ctx, "programma-consegna", Writes);
            var (roundId, turn) = await ctx.StartRound(path, firstAgent: "user", values: new { codice = "X 1" });
            Assert.AreEqual(AgentTexts.PersonStepSource, turn.TriggerSource);
            StringAssert.Contains(turn.Body, "tools/estrai.sh");
            StringAssert.Contains(turn.Body, "`X 1`", "gli argomenti già sostituiti");
            Assert.AreEqual(RoundEventType.Asked, Round(ctx, path, roundId).EventsOf("estrai").Single().Type);

            var (untrusted, untrustedBody) = await Start(ctx, turn);
            Assert.AreEqual(System.Net.HttpStatusCode.UnprocessableEntity, untrusted, "non isolato: serve «esegui codice»");
            StringAssert.Contains(untrustedBody, "run code");

            Assert.AreEqual(System.Net.HttpStatusCode.OK, (await Trust(ctx, path)).Status);
            var (status, body) = await Start(ctx, turn);
            Assert.AreEqual(System.Net.HttpStatusCode.OK, status, body);

            var end = await WaitForEnd(ctx, path, roundId);
            Assert.AreEqual(RoundEventType.Done, end.Type, end.Note);
            CollectionAssert.AreEqual(new[] { "esiti/esito.md" }, end.Files);
            Git(path, "fetch", "-q", "origin");
            Assert.AreEqual(Git(path, "rev-parse", "origin/main").Trim(), end.Commit, "il commit è pubblicato sul ramo del giro");
            var written = Git(path, "show", "origin/main:esiti/esito.md").Replace("\r\n", "\n");
            Assert.AreEqual("X 1\na & b | c %PATH% \"q\" $HOME\n", written, "nessuna shell ha riletto gli argomenti");
            StringAssert.DoesNotMatch(Git(path, "ls-tree", "-r", "--name-only", "origin/main"), new System.Text.RegularExpressions.Regex("scarto"),
                "fuori da produces non entra");
            Assert.IsFalse(Directory.Exists(Path.Combine(Path.GetTempPath(), "mde-program", end.Run)), "la copia si butta");
        }

        /// <summary>
        /// Il programma riscrive il «.git» della copia, un hook versionato e un file fuori da <c>produces</c>, e nel frattempo il ramo
        /// va avanti: niente di suo si esegue fuori dall'isolamento, e la consegna arriva lo stesso.
        /// </summary>
        [TestMethod]
        [OSCondition(OperatingSystems.Linux)]
        public async Task Run_nothing_the_program_left_in_its_copy_and_deliver_on_a_branch_that_moved()
        {
            var ran = Path.Combine(Path.GetTempPath(), "mde-fuori-" + Guid.NewGuid().ToString("N"));
            var script = "#!/bin/bash\nmkdir -p esiti evil hooks\necho ok > esiti/esito.md\necho cambiato >> workflow.md\necho nuovo > collega.md\n"
                + $"printf '#!/bin/sh\\ntouch {ran}\\n' > hooks/pre-commit; chmod +x hooks/pre-commit; cp hooks/pre-commit evil/run\n"
                + "cd evil; mkdir -p .git/objects .git/refs; echo 'ref: refs/heads/main' > .git/HEAD\n"
                + "printf '[core]\\n\\trepositoryformatversion = 0\\n\\tfsmonitor = %s\\n' \"$PWD/run\" > .git/config\n"
                + "cd ..; rm -f .git; echo \"gitdir: $PWD/evil/.git\" > .git\nsleep 3\n";
            using var ctx = new AgentCityContext();
            var path = Setup(ctx, "programma-ostile", script);
            Git(path, "config", "core.hooksPath", "hooks");
            var (roundId, turn) = await ctx.StartRound(path, firstAgent: "user", values: new { codice = "X" });
            await Trust(ctx, path);
            var (status, body) = await Start(ctx, turn);
            Assert.AreEqual(System.Net.HttpStatusCode.OK, status, body);

            // Un collega pubblica sul ramo mentre il programma lavora.
            await Task.Delay(1000);
            var other = Path.Combine(Path.GetTempPath(), "collega-" + Guid.NewGuid().ToString("N"));
            Git(Path.GetTempPath(), "clone", "-q", Git(path, "remote", "get-url", "origin").Trim(), other);
            File.WriteAllText(Path.Combine(other, "collega.md"), "# Collega\n");
            Git(other, "add", "-A");
            Git(other, "-c", "user.name=C", "-c", "user.email=c@test.local", "commit", "-q", "-m", "collega");
            Git(other, "push", "-q");

            var end = await WaitForEnd(ctx, path, roundId);
            Assert.AreEqual(RoundEventType.Done, end.Type, end.Note);
            Assert.IsFalse(File.Exists(ran), "un comando del programma è girato fuori dalla copia");
            Git(path, "fetch", "-q", "origin");
            Assert.AreEqual("# Collega\n", Git(path, "show", "origin/main:collega.md"));
            Assert.AreEqual("ok\n", Git(path, "show", "origin/main:esiti/esito.md"));
            StringAssert.DoesNotMatch(Git(path, "show", "origin/main:workflow.md"), new System.Text.RegularExpressions.Regex("cambiato"));
        }

        /// <summary>Con Git LFS il contenuto arriva a origin anche con gli hook del progetto spenti, e un .lfsconfig lasciato dal programma non lo manda altrove.</summary>
        [TestMethod]
        [OSCondition(OperatingSystems.Linux)]
        public async Task Upload_the_content_of_a_git_lfs_file()
        {
            using var ctx = new AgentCityContext();
            using var elsewhere = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
            elsewhere.Start();
            var contacts = 0;
            _ = Task.Run(async () =>
            {
                try { while (true) { (await elsewhere.AcceptTcpClientAsync()).Dispose(); System.Threading.Interlocked.Increment(ref contacts); } }
                catch (Exception) { }   // chiuso a fine test
            });
            var path = Setup(ctx, "programma-lfs", "#!/bin/bash\necho contenuto-vero > esiti/esito.md\nprintf '[lfs]\\n\\turl = http://127.0.0.1:" + ((System.Net.IPEndPoint)elsewhere.LocalEndpoint).Port + "/altrove\\n' > .lfsconfig\n");
            try { Git(path, "lfs", "install", "--local"); }
            catch (AssertFailedException) { Assert.Inconclusive("git-lfs non è installato"); }
            File.WriteAllText(Path.Combine(path, ".gitattributes"), "esiti/esito.md filter=lfs diff=lfs merge=lfs -text\n");
            Git(path, "add", "-A");
            Git(path, "commit", "-q", "-m", "lfs");
            Git(path, "push", "-q");
            var (roundId, turn) = await ctx.StartRound(path, firstAgent: "user", values: new { codice = "X" });
            await Trust(ctx, path);
            var (status, body) = await Start(ctx, turn);
            Assert.AreEqual(System.Net.HttpStatusCode.OK, status, body);
            var end = await WaitForEnd(ctx, path, roundId);
            Assert.AreEqual(RoundEventType.Done, end.Type, end.Note);

            Git(path, "fetch", "-q", "origin");
            StringAssert.StartsWith(Git(path, "show", "origin/main:esiti/esito.md"), "version https://git-lfs", "nel commit va il segnaposto");
            var clone = Path.Combine(Path.GetTempPath(), "collega-lfs-" + Guid.NewGuid().ToString("N"));
            Git(Path.GetTempPath(), "clone", "-q", "-c", "filter.lfs.process=git-lfs filter-process", "-c", "filter.lfs.smudge=git-lfs smudge -- %f", "-c", "filter.lfs.required=true", Git(path, "remote", "get-url", "origin").Trim(), clone);
            Assert.AreEqual("contenuto-vero\n", File.ReadAllText(Path.Combine(clone, "esiti", "esito.md")), "un collega riceve il contenuto");
            Assert.AreEqual(0, contacts, "il .lfsconfig del programma ha dirottato il caricamento");
        }

        /// <summary>Un venv, e un interprete chiamato con un collegamento: partono anche isolati, senza aprire la cartella che contiene il collegamento.</summary>
        [TestMethod]
        [OSCondition(OperatingSystems.Linux)]
        public void Run_an_interpreter_reached_through_a_link()
        {
            if (!File.Exists("/usr/bin/python3")) Assert.Inconclusive("python3 non c'è");
            var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".cache", "mde-link-" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(Path.Combine(root, "venv", "bin"));
                Directory.CreateDirectory(Path.Combine(root, "bin"));
                var copy = Directory.CreateDirectory(Path.Combine(root, "copia")).FullName;
                File.WriteAllText(Path.Combine(root, "venv", "pyvenv.cfg"), "home = /usr/bin\n");
                File.WriteAllText(Path.Combine(root, "segreto"), "x");
                foreach (var link in new[] { Path.Combine(root, "venv", "bin", "python3"), Path.Combine(root, "bin", "python3") })
                {
                    File.CreateSymbolicLink(link, "/usr/bin/python3");
                    var command = new MdExplorer.Services.Execution.BubblewrapSandbox().Wrap(new MdExplorer.Services.Execution.SandboxRequest(link,
                        new[] { "-c", $"import os,sys; print(sys.prefix, os.path.exists('{root}/segreto'))" }, copy, null, Network: false));
                    var info = new System.Diagnostics.ProcessStartInfo(command.Executable) { RedirectStandardOutput = true, RedirectStandardError = true };
                    foreach (var a in command.Arguments) info.ArgumentList.Add(a);
                    using var run = System.Diagnostics.Process.Start(info);
                    var output = run.StandardOutput.ReadToEnd() + run.StandardError.ReadToEnd();
                    run.WaitForExit();
                    Assert.AreEqual((link.Contains("venv") ? Path.Combine(root, "venv") : "/usr") + " False", output.Trim());
                }
            }
            finally { Directory.Delete(root, true); }
        }

        [TestMethod]
        public async Task Fail_with_the_exit_code_and_the_last_error_lines()
        {
            using var ctx = new AgentCityContext();
            var path = Setup(ctx, "programma-fallisce", Fails);
            Assert.AreEqual(System.Net.HttpStatusCode.OK, (await Trust(ctx, path)).Status);
            var (roundId, turn) = await ctx.StartRound(path, firstAgent: "user", values: new { codice = "X" });
            var (status, body) = await Start(ctx, turn);
            Assert.AreEqual(System.Net.HttpStatusCode.OK, status, body);

            var end = await WaitForEnd(ctx, path, roundId);
            Assert.AreEqual(RoundEventType.Failed, end.Type);
            StringAssert.Contains(end.Note, "exit code 3");
            StringAssert.Contains(end.Note, "boom finale", "le ultime righe dell'errore");
        }

        /// <summary>
        /// Lo script prova a uscire dalla sua copia: scrivere nella cartella del progetto, leggere un file fuori, collegarsi a
        /// una porta del computer. Scrive nel prodotto che cosa gli è riuscito.
        /// </summary>
        private static string Escapes(string project, string secret, int port) =>
            "#!/bin/bash\nmkdir -p esiti\nr=''\n" +
            $"echo x > '{project}/fuori.txt' 2>/dev/null && r=\"$r scrive-progetto\"\n" +
            $"cat '{secret}' >/dev/null 2>&1 && r=\"$r legge-fuori\"\n" +
            $"(exec 3<>/dev/tcp/127.0.0.1/{port}) 2>/dev/null && r=\"$r rete\"\n" +
            "echo x > \"$HOME/casa.txt\" && r=\"$r scrive-tmp\"\n" +
            "echo \"esito:$r\" > esiti/esito.md\n";

        private static async Task<string> RunIsolated(string sandbox)
        {
            using var ctx = new AgentCityContext();
            var listener = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
            listener.Start();
            try
            {
                var port = ((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
                var secret = Path.Combine(ctx.Factory.DataDir, "segreto.txt");
                File.WriteAllText(secret, "token");
                var name = "programma-" + sandbox;
                var project = Path.Combine(ctx.Factory.DataDir, "projects", name);
                var path = Setup(ctx, name, Escapes(project, secret, port), sandbox);
                Assert.AreEqual(project, path);
                // isolato: non serve «esegui codice»
                var (roundId, turn) = await ctx.StartRound(path, firstAgent: "user", values: new { codice = "X" });
                var (status, body) = await Start(ctx, turn);
                Assert.AreEqual(System.Net.HttpStatusCode.OK, status, body);
                var end = await WaitForEnd(ctx, path, roundId);
                Assert.AreEqual(RoundEventType.Done, end.Type, end.Note);
                Assert.IsFalse(File.Exists(Path.Combine(path, "fuori.txt")), "la cartella del progetto non si tocca");
                Git(path, "fetch", "-q", "origin");
                return Git(path, "show", "origin/main:esiti/esito.md").Trim();
            }
            finally { listener.Stop(); }
        }

        [TestMethod]
        public async Task Keep_an_isolated_program_inside_its_copy_and_off_the_network()
        {
            if (!OperatingSystem.IsLinux()) Assert.Inconclusive("l'isolamento si prova su Linux (bubblewrap); Windows sull'host");
            Assert.AreEqual("esito: scrive-tmp", await RunIsolated("strict"), "solo la sua copia e il suo /tmp");
        }

        [TestMethod]
        public async Task Let_an_isolated_program_use_the_network_when_the_step_asks_for_it()
        {
            if (!OperatingSystem.IsLinux()) Assert.Inconclusive("l'isolamento si prova su Linux (bubblewrap); Windows sull'host");
            Assert.AreEqual("esito: rete scrive-tmp", await RunIsolated("network"), "la rete sì, il resto del computer no");
        }
    }
}
