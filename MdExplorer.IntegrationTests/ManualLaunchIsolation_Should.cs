using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using MdExplorer.IntegrationTests.Infrastructure;
using MdExplorer.Services.AgentRun;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MdExplorer.IntegrationTests
{
    /// <summary>
    /// Dove lavora un agente lanciato a mano: la spunta del dialogo decide il singolo lancio,
    /// l'impostazione del progetto fa il default.
    /// <para>
    /// Prima il lancio manuale ignorava l'isolamento e scriveva sempre nel progetto, sul ramo
    /// dell'utente. Il difetto non era «l'agente scrive nel progetto» — per un ritocco veloce è
    /// comodo — ma che <b>un flag governasse solo metà dei percorsi</b>: acceso l'isolamento, un
    /// agente svegliato da un messaggio finiva in un worktree e lo stesso agente lanciato dal
    /// pulsante finiva sul tuo ramo, senza che niente lo dicesse.
    /// </para>
    /// <para>Richiede <c>git</c> nel PATH.</para>
    /// </summary>
    [TestClass]
    public class ManualLaunchIsolation_Should
    {
        [TestMethod]
        public async Task Follow_the_project_setting_when_nobody_ticks_anything()
        {
            if (!GitAvail()) { Assert.Inconclusive("git non disponibile."); return; }

            using var ctx = new AgentCityContext();
            var path = SetupGitProject(ctx, "lancio-default");
            var agentFile = WriteAgent(path, "curatore");
            Pref(ctx).Set(path, true);

            await Launch(ctx, path, agentFile, useWorktree: null);

            // Isolamento acceso e nessuna spunta esplicita: lavora nel suo posto, non nel progetto.
            StringAssert.StartsWith(ctx.Runner.LastRequest.WorkingDirectory, Path.Combine(path, ".worktrees"));
        }

        [TestMethod]
        public async Task Let_the_tick_win_over_the_setting()
        {
            if (!GitAvail()) { Assert.Inconclusive("git non disponibile."); return; }

            using var ctx = new AgentCityContext();
            var path = SetupGitProject(ctx, "lancio-spunta");
            var agentFile = WriteAgent(path, "curatore");
            Pref(ctx).Set(path, true);

            // «Lancia e guarda cosa fa»: voglio il risultato qui, sotto gli occhi, anche se di
            // solito questo progetto lavora isolato.
            await Launch(ctx, path, agentFile, useWorktree: false);

            Assert.AreEqual(path, ctx.Runner.LastRequest.WorkingDirectory,
                "la spunta decide questo lancio, l'impostazione dice come si lavora di solito");
        }

        [TestMethod]
        public async Task Isolate_on_request_even_where_it_is_not_the_habit()
        {
            if (!GitAvail()) { Assert.Inconclusive("git non disponibile."); return; }

            using var ctx = new AgentCityContext();
            var path = SetupGitProject(ctx, "lancio-isola");
            var agentFile = WriteAgent(path, "curatore");
            Pref(ctx).Set(path, false);

            await Launch(ctx, path, agentFile, useWorktree: true);

            StringAssert.StartsWith(ctx.Runner.LastRequest.WorkingDirectory, Path.Combine(path, ".worktrees"));

            // Le claim e l'ambiente restano sul progetto vero: cambia solo dove scrive, non chi è.
            Assert.AreEqual(path, ctx.Runner.LastRequest.ProjectPath,
                "l'agente parla a nome del progetto, non del posto di lavoro");
        }

        [TestMethod]
        public async Task Refuse_rather_than_fall_back_onto_your_branch()
        {
            using var ctx = new AgentCityContext();
            // Progetto SENZA git: un posto di lavoro non è preparabile.
            var (_, path) = ctx.SeedProject("lancio-senza-git");
            var agentFile = WriteAgent(path, "curatore");

            await Launch(ctx, path, agentFile, useWorktree: true);

            // Chi ha chiesto l'isolamento non deve ritrovarsi l'agente dentro il proprio ramo
            // perché un git è andato storto: meglio un run fallito che un ripiego silenzioso.
            Assert.IsNull(ctx.Runner.LastRequest,
                "nessun turno deve partire se il posto di lavoro non è preparabile");
        }

        [TestMethod]
        public async Task Start_the_isolated_desk_from_the_branch_given_at_launch()
        {
            if (!GitAvail()) { Assert.Inconclusive("git non disponibile."); return; }

            using var ctx = new AgentCityContext();
            var path = SetupGitProject(ctx, "lancio-ramo");
            var agentFile = WriteAgent(path, "curatore");
            // La casella di «Prima di avviare» (B1): ramo nuovo con dentro il lavoro non registrato, pubblicato.
            Git(path, "switch -c 2026-11-25-per-agente");
            File.WriteAllText(Path.Combine(path, "bozza.md"), "lavoro non ancora registrato\n");
            Git(path, "add -A");
            Git(path, "commit -m bozza");
            Git(path, "push -u origin 2026-11-25-per-agente");

            await Launch(ctx, path, agentFile, useWorktree: true, baseBranch: "2026-11-25-per-agente");

            var desk = ctx.Runner.LastRequest.WorkingDirectory;
            StringAssert.StartsWith(desk, Path.Combine(path, ".worktrees"));
            Assert.IsTrue(File.Exists(Path.Combine(desk, "bozza.md")), "l'agente parte dal ramo con dentro il lavoro");
        }

        [TestMethod]
        public async Task Put_the_message_among_the_things_to_do_when_no_file_is_delivered()
        {
            if (!GitAvail()) { Assert.Inconclusive("git non disponibile."); return; }

            using var ctx = new AgentCityContext();
            var path = SetupGitProject(ctx, "lancio-vuoto");
            var agentFile = WriteAgent(path, "curatore");
            async Task<(int Todo, System.Text.Json.JsonElement[] Messages)> Mail()
            {
                var q = "projectPath=" + Uri.EscapeDataString(path);
                var r = (await ctx.GetJson("/api/A2A/mailbox/inbox?includeRead=true&" + q)).Json.RootElement;
                return (r.GetProperty("todo").GetInt32(), System.Linq.Enumerable.ToArray(r.GetProperty("messages").EnumerateArray()));
            }

            // Non scrive file e non dice niente: lo dice MDE.
            await Launch(ctx, path, agentFile, useWorktree: true);
            var mail = await Mail();
            Assert.AreEqual(1, mail.Messages.Length);
            Assert.IsTrue(mail.Messages[0].GetProperty("nothingDelivered").GetBoolean());
            Assert.AreEqual(1, mail.Todo, "conta tra le cose da fare");
            await ctx.PostJson($"/api/A2A/mailbox/inbox/{mail.Messages[0].GetProperty("id").GetString()}/read", "{}");
            Assert.AreEqual(0, (await Mail()).Todo, "aperto, non aspetta più");

            // Ha scritto alla persona: è il suo messaggio a dover essere visto, non uno in più.
            await Task.Delay(2100);   // la posta scarta due messaggi uguali per mittente entro 2 secondi
            var run = Guid.NewGuid();
            ctx.Factory.Services.GetRequiredService<IAgentMailbox>().Enqueue(new EnqueueRequest
            {
                ProjectPath = path, FromAgent = "curatore", ToAgent = "user", Body = "[ESITO] manca il documento", RunId = run.ToString("N"),
            });
            await Launch(ctx, path, agentFile, useWorktree: true, runId: run);
            mail = await Mail();
            Assert.AreEqual(2, mail.Messages.Length);
            Assert.AreEqual(1, mail.Todo);
            Assert.IsTrue(System.Linq.Enumerable.Single(mail.Messages, m => m.GetProperty("body").GetString().StartsWith("[ESITO]")).GetProperty("nothingDelivered").GetBoolean());
        }

        [TestMethod]
        public async Task Tell_a_failed_turn_in_the_mail_with_its_reason()
        {
            if (!GitAvail()) { Assert.Inconclusive("git non disponibile."); return; }

            using var ctx = new AgentCityContext();
            var path = SetupGitProject(ctx, "lancio-fallito");
            var agentFile = WriteAgent(path, "curatore");
            ctx.Factory.Runner.FailWith = MdExplorer.Features.Agents.AgentTurnOutcome.ProviderError;
            await Launch(ctx, path, agentFile, useWorktree: true);

            var mail = (await ctx.GetJson("/api/A2A/mailbox/inbox?includeRead=true&projectPath=" + Uri.EscapeDataString(path))).Json.RootElement;
            var only = System.Linq.Enumerable.Single(mail.GetProperty("messages").EnumerateArray());
            Assert.IsTrue(only.GetProperty("failed").GetBoolean());
            Assert.IsFalse(only.GetProperty("nothingDelivered").GetBoolean());
            Assert.AreEqual(1, mail.GetProperty("todo").GetInt32());
        }

        [TestMethod]
        public async Task Give_the_isolated_agent_paths_inside_its_own_copy()
        {
            if (!GitAvail()) { Assert.Inconclusive("git non disponibile."); return; }

            using var ctx = new AgentCityContext();
            var path = SetupGitProject(ctx, "lancio-percorsi");
            var agentFile = WriteAgent(path, "curatore");
            var prompt = "Leggi " + Path.Combine(path, "README.md") + " e rispondi";
            await Launch(ctx, path, agentFile, useWorktree: true, prompt: prompt);
            StringAssert.Contains(ctx.Factory.Runner.LastRequest.ComposedPrompt, "Leggi README.md e rispondi");

            await Launch(ctx, path, agentFile, useWorktree: false, prompt: prompt);
            StringAssert.Contains(ctx.Factory.Runner.LastRequest.ComposedPrompt, prompt, "nel progetto il percorso assoluto è giusto");
        }

        [TestMethod]
        public async Task Say_before_the_launch_what_would_stop_the_agent_or_hide_its_documents()
        {
            if (!GitAvail()) { Assert.Inconclusive("git non disponibile."); return; }

            using var ctx = new AgentCityContext();
            var path = SetupGitProject(ctx, "lancio-controlli");
            var agentFile = WriteAgent(path, "curatore");
            File.WriteAllText(Path.Combine(path, ".gitignore"), "scarti/\n");
            Directory.CreateDirectory(Path.Combine(path, "scarti"));
            File.WriteAllText(Path.Combine(path, "scarti", "a.md"), "x");
            const string prompt = "## Parameters\n\n```params\n# @param DOC — il documento, type: file\n```\n\n## Task\n\nLeggi <doc>.\n";
            async Task<string[]> Codes(string doc, bool isolated = true)
            {
                var r = System.Text.Json.JsonDocument.Parse((await ctx.PostJson("/api/AgentWorkspace/launch-check", System.Text.Json.JsonSerializer.Serialize(new
                {
                    projectPath = path, agentFilePath = agentFile, agentName = "curatore", manual = true, isolated, prompt,
                    parameterValues = new System.Collections.Generic.Dictionary<string, string> { ["DOC"] = doc },
                }))).Body).RootElement;
                // Il motore dipende dal computer che esegue i test: non è l'oggetto di questa prova.
                return System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Where(System.Linq.Enumerable.Select(
                    r.GetProperty("problems").EnumerateArray(), p => p.GetProperty("code").GetString()), c => c != "engine"));
            }

            CollectionAssert.AreEqual(new string[0], await Codes("README.md"));
            CollectionAssert.AreEqual(new string[0], await Codes(Path.Combine(path, "README.md")), "assoluto nel progetto: diventa relativo al lancio");
            CollectionAssert.AreEqual(new[] { "missing" }, await Codes("docs/altro-ramo.md"));
            CollectionAssert.AreEqual(new[] { "outside" }, await Codes(Path.Combine(Path.GetTempPath(), "fuori.md")));
            CollectionAssert.AreEqual(new[] { "ignored" }, await Codes("scarti/a.md"));
            CollectionAssert.AreEqual(new string[0], await Codes("scarti/a.md", isolated: false), "nel progetto il file c'è");

            Git(path, "checkout -q -b solo-qui");
            CollectionAssert.AreEqual(new[] { "unpublished" }, await Codes("README.md"));
            Git(path, "checkout -q --detach");
            CollectionAssert.AreEqual(new[] { "detached" }, await Codes("README.md"));
            Git(path, "checkout -q main");
            Git(path, "remote set-url origin /non/esiste.git");
            CollectionAssert.AreEqual(new[] { "origin" }, await Codes("README.md"));
        }

        // ---- infrastruttura ----

        private static IAgentWorktreePreference Pref(AgentCityContext ctx)
            => ctx.Factory.Services.GetRequiredService<IAgentWorktreePreference>();

        private static Task Launch(AgentCityContext ctx, string path, string agentFile, bool? useWorktree, string baseBranch = null, Guid? runId = null, string prompt = "fai qualcosa")
            => ctx.Factory.Services.GetRequiredService<IAgentRunJobService>().RunAsync(new AgentRunRequestModel
            {
                RunId = runId ?? Guid.NewGuid(),
                ProjectPath = path,
                AgentFilePath = agentFile,
                PreparedPrompt = prompt,
                TriggerSource = "manual",
                UseWorktree = useWorktree,
                BaseBranch = baseBranch,
            });

        private static string WriteAgent(string projectPath, string name)
        {
            var dir = Path.Combine(projectPath, ".github", "agents");
            Directory.CreateDirectory(dir);
            var file = Path.Combine(dir, name + ".agent.md");
            File.WriteAllText(file, string.Join("\n", new[]
            {
                "---", "description: agente di prova", "tools: [read, write]",
                "a2a:", "  name: " + name, "  role: prova", "  accepts_messages_from: [\"*\"]",
                "---", "", "# " + name, "", "Fai quello che ti si chiede.",
            }));
            return file;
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

        private static string SetupGitProject(AgentCityContext ctx, string name)
        {
            var (_, path) = ctx.SeedProject(name);
            var origin = Path.Combine(ctx.Factory.DataDir, "origins", name + ".git");
            Directory.CreateDirectory(origin);
            Git(origin, "init --bare");
            Git(origin, "symbolic-ref HEAD refs/heads/main");

            Git(path, "init -b main");
            Git(path, "config user.email carlo@test.local");
            Git(path, "config user.name Test");
            Git(path, "config commit.gpgsign false");
            File.WriteAllText(Path.Combine(path, "README.md"), "# doc\n");
            Git(path, "add -A");
            Git(path, "commit -m base");
            Git(path, $"remote add origin \"{origin}\"");
            Git(path, "push -u origin main");
            return path;
        }
    }
}
