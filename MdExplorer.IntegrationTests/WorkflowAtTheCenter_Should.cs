using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using MdExplorer.Abstractions.Entities.UserDB;
using MdExplorer.Features.Agents.Workflow.Scheduler;
using MdExplorer.Features.Agents.Workflow;
using MdExplorer.IntegrationTests.Infrastructure;
using MdExplorer.Services;
using MdExplorer.Services.AgentRun;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MdExplorer.IntegrationTests
{
    /// <summary>
    /// Il workflow al centro (sprint 2026-12-01): si avvia il workflow con le sue variabili iniziali; un agente fa un lavoro
    /// solo e lavora col suo prompt, che il workflow riempie (variabili, entry point del responsabile); il lancio a mano di
    /// un agente non apre giri; il responsabile può scegliere l'avvio automatico.
    /// </summary>
    [TestClass]
    public class WorkflowAtTheCenter_Should
    {
        private const string Workflow = @"{
  ""mde_workflow"": 4, ""title"": ""Collaudo"",
  ""variables"": {
    ""iniziativa"": { ""description"": ""L'iniziativa da collaudare"", ""from"": ""launch"", ""type"": ""text"" },
    ""documenti"":  { ""description"": ""I documenti guida"", ""from"": ""launch"", ""type"": ""dir"" }
  },
  ""steps"": [
    { ""id"": ""perimetro"", ""agent"": ""capo"", ""title"": ""Delimitare"", ""trigger"": { ""launch"": true },
      ""inputs"": { ""taglio"": { ""ask"": ""required"", ""label"": ""Quale taglio dare al perimetro"" }, ""nota"": { ""ask"": ""optional"" } } },
    { ""id"": ""rischi"", ""agent"": ""tecnico"", ""title"": ""Rischi"", ""trigger"": { ""after"": [""perimetro""] } }
  ]
}";

        private static string Prompt(string title, string parameters, string task) =>
            "\n<!-- mde:prompt-template:start -->\n## Prompt template\n\n# " + title + "\n\n## Parameters\n\n```params\n" + parameters + "```\n\n## Task\n\n" + task + "\n<!-- mde:prompt-template:end -->\n";

        private static string Setup(AgentCityContext ctx, string name, bool trust = true)
        {
            var (_, path) = ctx.SeedProject(name);
            ctx.SetGitEmail(path, "io@test.local");
            var meta = ctx.Factory.Services.GetRequiredService<IProjectMetadataService>();
            meta.SetAgentCity(path, new MdExplorer.Service.Models.AgentCityConfig { Enabled = true, UseAgentWorktrees = false });
            // Un agente, un lavoro: niente skills; gli ingressi sono i parametri del prompt.
            ctx.WriteLlmCitizen(path, "capo", "Chi delimita", new[] { "user" });
            ctx.WriteLlmCitizen(path, "tecnico", "Chi valuta", new[] { "user" });
            File.AppendAllText(Path.Combine(path, "capo.agent.md"), Prompt("Delimita il collaudo",
                "# @param INIZIATIVA — l'iniziativa, type: text\n# @param DOCUMENTI — i documenti guida, type: dir\n# @param TAGLIO — il taglio del perimetro, type: text\n# @param NOTA — una nota, type: text\n",
                "Delimita il collaudo di <iniziativa> leggendo <documenti>, con taglio <taglio>. Nota: <nota>."));
            File.AppendAllText(Path.Combine(path, "tecnico.agent.md"), Prompt("Valuta i rischi",
                "# @param INIZIATIVA — l'iniziativa, type: text\n", "Valuta i rischi di <iniziativa>."));
            ctx.IndexAgentFiles(path);
            if (trust)
            {
                ctx.Trust(path, "capo");
                ctx.Trust(path, "tecnico");
            }
            ctx.OwnAgents(path, "capo", "tecnico");
            File.WriteAllText(Path.Combine(path, "workflow.md"), "---\nmde_type: workflow\nworkflow: prova.workflow.json\n---\n# Prova\n");
            File.WriteAllText(Path.Combine(path, "prova.workflow.json"), Workflow);
            var city = meta.GetAgentCity(path);
            city.WorkflowDocs = new System.Collections.Generic.List<string> { "workflow.md" };
            meta.SetAgentCity(path, city);
            ctx.Runner.Behavior = (_, __) => Task.FromResult("ok");
            // Il giro parte da un commit, non dalla cartella (F4a del ramo del workflow, 04/12/2026).
            GitIn(path, "add", "-A"); GitIn(path, "commit", "-qm", "base");
            return path;
        }

        private static string Json(object o) => System.Text.Json.JsonSerializer.Serialize(o);

        [TestMethod]
        public async Task Start_the_workflow_with_its_initial_values_and_fill_the_agents_prompt()
        {
            using var ctx = new AgentCityContext();
            var path = Setup(ctx, "workflow-al-centro");
            var q = "?projectPath=" + Uri.EscapeDataString(path);

            // Si avvia il workflow: la sua finestra chiede le variabili iniziali, e solo quelle.
            var (_, startable) = await ctx.GetJson("/api/A2A/workflow/startable" + q);
            var wf = startable.RootElement.GetProperty("workflows")[0];
            Assert.AreEqual("workflow.md", wf.GetProperty("document").GetString());
            CollectionAssert.AreEqual(new[] { "iniziativa", "documenti" }, wf.GetProperty("variables").EnumerateArray().Select(v => v.GetProperty("name").GetString()).ToArray());

            var (status, body) = await ctx.PostJson("/api/A2A/workflow/start", Json(new { projectPath = path, workflow = "workflow.md", values = new { iniziativa = "Acme" } }));
            Assert.AreEqual(HttpStatusCode.BadRequest, status, body);
            StringAssert.Contains(body, "{documenti}");

            (status, body) = await ctx.PostJson("/api/A2A/workflow/start", Json(new { projectPath = path, workflow = "workflow.md", values = new { iniziativa = " Acme ", documenti = "docs/guida" } }));
            Assert.AreEqual(HttpStatusCode.OK, status, body);

            // Il primo passo tocca al responsabile: «da avviare», con i suoi entry point.
            var held = (await ctx.WaitForMessages(m => m.Any(x => x.ToAgent == "capo" && x.WorkflowRound != null))).Single(x => x.ToAgent == "capo");
            Assert.AreEqual(AgentMessage.DeferredReasonEnum.AwaitingOwner, held.DeferredReason);
            Assert.AreEqual(0, ctx.Runner.Calls, "nessun agente è partito da solo");
            var (_, inbox) = await ctx.GetJson("/api/A2A/mailbox/inbox" + q);
            var entries = inbox.RootElement.GetProperty("toStart")[0].GetProperty("entries").EnumerateArray().ToList();
            Assert.AreEqual("taglio|Quale taglio dare al perimetro|True", $"{entries[0].GetProperty("id").GetString()}|{entries[0].GetProperty("label").GetString()}|{entries[0].GetProperty("required").GetBoolean()}");
            Assert.AreEqual("nota|una nota|False", $"{entries[1].GetProperty("id").GetString()}|{entries[1].GetProperty("label").GetString()}|{entries[1].GetProperty("required").GetBoolean()}");

            // Senza l'entry point obbligatorio non parte.
            (status, body) = await ctx.PostJson($"/api/A2A/mailbox/to-start/{held.Id}/start", "{}");
            Assert.AreEqual(HttpStatusCode.BadRequest, status, body);
            StringAssert.Contains(body, "Quale taglio dare al perimetro");

            (status, body) = await ctx.PostJson($"/api/A2A/mailbox/to-start/{held.Id}/start", Json(new { entries = new { taglio = "funzionale" } }));
            Assert.AreEqual(HttpStatusCode.OK, status, body);

            // L'agente lavora col SUO prompt, riempito dal workflow: variabili per nome, entry point del responsabile.
            var next = (await ctx.WaitForMessages(m => m.Any(x => x.ToAgent == "tecnico" && x.WorkflowRound != null))).Single(x => x.ToAgent == "tecnico");
            var started = ctx.Messages().Single(x => x.Id == held.Id);
            StringAssert.Contains(started.Body, "Delimita il collaudo di Acme leggendo docs/guida, con taglio funzionale.");
            Assert.IsFalse(started.Body.Contains("@param"), "la dichiarazione dei parametri non va all'agente");
            StringAssert.Contains(next.Body, "Valuta i rischi di Acme.");

            var round = RoundLedger.Load(ctx.Factory.Services.GetRequiredService<IRoundStore>().Root(path), held.WorkflowRound);
            Assert.AreEqual("Acme", round.Header.Values["iniziativa"]);
            Assert.AreEqual("main", round.Header.Branch, "il giro ricorda il ramo in cui entra il suo lavoro: quello corrente all'avvio (F0, 04/12/2026)");
            Assert.AreEqual("funzionale", round.EventsOf("perimetro").Single(e => e.Type == RoundEventType.Started).Inputs["taglio"]);
        }

        private static string GitIn(string cwd, params string[] args)
        {
            var psi = new System.Diagnostics.ProcessStartInfo("git") { WorkingDirectory = cwd, RedirectStandardOutput = true, RedirectStandardError = true };
            foreach (var x in new[] { "-c", "user.name=Io", "-c", "user.email=io@test.local", "-c", "commit.gpgsign=false" }.Concat(args)) psi.ArgumentList.Add(x);
            using var p = System.Diagnostics.Process.Start(psi);
            var o = p.StandardOutput.ReadToEnd(); p.StandardError.ReadToEnd(); p.WaitForExit();
            return o.Trim();
        }

        /// <summary>Il progetto con un origin e main pubblicato.</summary>
        private static string Publish(AgentCityContext ctx, string path)
        {
            var origin = Path.Combine(ctx.Factory.DataDir, "origins", Path.GetFileName(path) + ".git");
            Directory.CreateDirectory(origin); GitIn(origin, "init", "-q", "--bare", "-b", "main");
            GitIn(path, "add", "-A"); GitIn(path, "commit", "-qm", "base");
            GitIn(path, "remote", "add", "origin", origin); GitIn(path, "push", "-q", "-u", "origin", "main");
            return origin;
        }

        /// <summary>Un commit su un ramo di origin fatto da un'altra copia del repository: come la correzione autorizzata da un collega.</summary>
        private static void CommitOnOrigin(AgentCityContext ctx, string origin, string branch, string message, params (string File, Func<string, string> Change)[] changes)
        {
            var other = Path.Combine(ctx.Factory.DataDir, "altri", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.GetDirectoryName(other));
            GitIn(Path.GetDirectoryName(other), "clone", "-q", "-b", branch, origin, other);
            foreach (var (file, change) in changes)
            {
                var full = Path.Combine(other, file);
                Directory.CreateDirectory(Path.GetDirectoryName(full));
                File.WriteAllText(full, change(File.Exists(full) ? File.ReadAllText(full) : null));
            }
            GitIn(other, "add", "-A"); GitIn(other, "commit", "-qm", message); GitIn(other, "push", "-q", "origin", branch);
        }

        private static async Task<AgentMessage> StartWhenHeld(AgentCityContext ctx, string agent, object entries = null, string roundId = null)
        {
            bool Mine(AgentMessage x) => x.ToAgent == agent && x.WorkflowRound != null && (roundId == null || x.WorkflowRound == roundId);
            var held = (await ctx.WaitForMessages(m => m.Any(Mine))).Single(Mine);
            if (held.DeferredReason == AgentMessage.DeferredReasonEnum.AwaitingOwner)
            {
                var (status, body) = await ctx.PostJson($"/api/A2A/mailbox/to-start/{held.Id}/start", entries == null ? "{}" : Json(new { entries }));
                Assert.AreEqual(HttpStatusCode.OK, status, body);
            }
            return held;
        }

        /// <summary>
        /// D16 del ramo del workflow (06/12/2026): una scheda corretta e autorizzata nel ramo del giro vale subito per l'agente
        /// del passo dopo, prompt e istruzioni, anche se la cartella ha ancora quella di prima.
        /// </summary>
        [TestMethod]
        public async Task Use_for_the_next_step_the_agent_card_corrected_in_the_round_branch()
        {
            using var ctx = new AgentCityContext();
            var path = Setup(ctx, "scheda-dal-ramo-del-giro");
            var origin = Publish(ctx, path);
            var asked = new System.Collections.Concurrent.ConcurrentDictionary<string, string>();
            ctx.Runner.Behavior = (r, _) => { asked[r.AgentName] = r.ComposedPrompt; return Task.FromResult("ok"); };

            var (status, body) = await ctx.PostJson("/api/A2A/workflow/start", Json(new
            {
                projectPath = path, workflow = "workflow.md", values = new { iniziativa = "Acme", documenti = "docs/guida" }, ownBranch = true,
            }));
            Assert.AreEqual(HttpStatusCode.OK, status, body);
            var branch = System.Text.Json.JsonDocument.Parse(body).RootElement.GetProperty("branch").GetString();

            // Nel ramo del giro la scheda di «tecnico» è corretta: il lavoro e le istruzioni. Strumenti e interfaccia no.
            CommitOnOrigin(ctx, origin, branch, "tecnico corretto",
                ("tecnico.agent.md", t => t.Replace("Valuta i rischi di <iniziativa>.", "Valuta SOLO i rischi tecnici di <iniziativa>.")
                                          .Replace("Sei l'agente tecnico.", "Sei l'agente tecnico, corretto nel ramo del giro.")));

            await StartWhenHeld(ctx, "capo", new { taglio = "funzionale" });
            var next = await StartWhenHeld(ctx, "tecnico");
            for (var i = 0; i < 100 && !asked.ContainsKey("tecnico"); i++) await Task.Delay(100);

            StringAssert.Contains(ctx.Messages().Single(x => x.Id == next.Id).Body, "Valuta SOLO i rischi tecnici di Acme.", "il prompt viene dal ramo del giro");
            Assert.IsTrue(asked.TryGetValue("tecnico", out var prompt), "l'agente è partito");
            StringAssert.Contains(prompt, "corretto nel ramo del giro", "le istruzioni vengono dal ramo del giro");
            StringAssert.Contains(File.ReadAllText(Path.Combine(path, "tecnico.agent.md")), "Valuta i rischi di <iniziativa>.", "la cartella non si tocca");
            Assert.IsFalse(ctx.Messages().Any(m => m.ToAgent == "user" && m.Body.Contains("tecnico") && m.Body.Contains("[INFO]")),
                "strumenti e interfaccia uguali: la fiducia data resta, nessun avviso");
        }

        /// <summary>
        /// D14 e D16 (06/12/2026): un agente che esiste solo nel ramo del giro lavora, se le responsabilità del ramo lo
        /// assegnano a chi lavora qui; la fiducia è automatica, e lo si dice.
        /// </summary>
        [TestMethod]
        public async Task Run_an_agent_that_exists_only_in_the_round_branch_when_its_responsibilities_assign_it_to_me()
        {
            using var ctx = new AgentCityContext();
            var path = Setup(ctx, "agente-solo-nel-ramo");
            var origin = Publish(ctx, path);
            var asked = new System.Collections.Concurrent.ConcurrentDictionary<string, string>();
            ctx.Runner.Behavior = (r, _) => { asked[r.AgentName] = r.ComposedPrompt; return Task.FromResult("ok"); };

            // Il ramo del cliente: un agente in più, il suo passo nel workflow e la sua riga nelle responsabilità.
            GitIn(path, "checkout", "-q", "-b", "cliente");
            ctx.WriteLlmCitizen(path, "revisore", "Chi rilegge", new[] { "user" });
            File.AppendAllText(Path.Combine(path, "revisore.agent.md"), Prompt("Rileggi", "# @param INIZIATIVA — l'iniziativa, type: text\n", "Rileggi il perimetro di <iniziativa>."));
            File.WriteAllText(Path.Combine(path, "prova.workflow.json"), Workflow.Replace(
                "{ \"id\": \"rischi\"",
                "{ \"id\": \"revisione\", \"agent\": \"revisore\", \"title\": \"Revisione\", \"trigger\": { \"after\": [\"perimetro\"] } },\n    { \"id\": \"rischi\""));
            File.AppendAllText(Path.Combine(path, "ownership.md"), "| Ambito di revisore | Io | io@test.local | revisore |\n");
            GitIn(path, "add", "-A"); GitIn(path, "commit", "-qm", "revisore del cliente"); GitIn(path, "push", "-q", "origin", "cliente");
            GitIn(path, "checkout", "-q", "main");
            Assert.IsFalse(File.Exists(Path.Combine(path, "revisore.agent.md")), "nella cartella il revisore non c'è");

            var (status, body) = await ctx.PostJson("/api/A2A/workflow/start", Json(new
            {
                projectPath = path, workflow = "workflow.md", values = new { iniziativa = "Acme", documenti = "docs/guida" }, ownBranch = true, baseBranch = "cliente",
            }));
            Assert.AreEqual(HttpStatusCode.OK, status, body);

            await StartWhenHeld(ctx, "capo", new { taglio = "funzionale" });
            await StartWhenHeld(ctx, "revisore");
            for (var i = 0; i < 100 && !asked.ContainsKey("revisore"); i++) await Task.Delay(100);

            Assert.IsTrue(asked.TryGetValue("revisore", out var prompt), "il revisore ha lavorato: " + string.Join(" | ", ctx.Messages().Where(m => m.ToAgent == "revisore").Select(m => m.State + " " + m.Error)));
            StringAssert.Contains(prompt, "Rileggi il perimetro di Acme.");
            var notice = ctx.Messages().SingleOrDefault(m => m.ToAgent == "user" && m.FromAgent == "revisore" && m.Body.StartsWith("[INFO]"));
            Assert.IsNotNull(notice, "la fiducia automatica si dice");
            StringAssert.Contains(notice.Body, "has not had your trust yet");
        }

        /// <summary>
        /// D14 anche nel giro senza il suo ramo (08/12/2026, prova della demo): un agente che le responsabilità assegnano a me
        /// lavora con la fiducia del giro anche se su questo computer non ha mai avuto la fiducia. Prima il passo falliva con
        /// «non è fidato su questo computer», perché la fiducia automatica valeva solo per i giri col loro ramo.
        /// </summary>
        [TestMethod]
        public async Task Trust_my_agents_for_the_round_also_when_the_round_has_no_branch_of_its_own()
        {
            using var ctx = new AgentCityContext();
            var path = Setup(ctx, "fiducia-senza-ramo", trust: false);
            Publish(ctx, path);
            var asked = new System.Collections.Concurrent.ConcurrentDictionary<string, string>();
            ctx.Runner.Behavior = (r, _) => { asked[r.AgentName] = r.ComposedPrompt; return Task.FromResult("ok"); };

            var (status, body) = await ctx.PostJson("/api/A2A/workflow/start", Json(new
            {
                projectPath = path, workflow = "workflow.md", values = new { iniziativa = "Acme", documenti = "docs/guida" },
            }));
            Assert.AreEqual(HttpStatusCode.OK, status, body);
            await StartWhenHeld(ctx, "capo", new { taglio = "funzionale" });
            for (var i = 0; i < 100 && !asked.ContainsKey("capo"); i++) await Task.Delay(100);

            Assert.IsTrue(asked.ContainsKey("capo"), "il capo ha lavorato: " + string.Join(" | ", ctx.Messages().Where(m => m.ToAgent == "capo").Select(m => m.State + " " + m.Error)));
            var notice = ctx.Messages().SingleOrDefault(m => m.ToAgent == "user" && m.FromAgent == "capo" && m.Body.StartsWith("[INFO]"));
            Assert.IsNotNull(notice, "la fiducia automatica si dice");
        }

        /// <summary>
        /// «Fai ripartire» un passo non riuscito (08/12/2026, prova della demo): prima l'errore diceva «fai ripartire il lavoro»
        /// ma l'unica strada era annullare il giro. Ora il passo torna «da avviare» con un tentativo nuovo e gli stessi valori.
        /// </summary>
        [TestMethod]
        public async Task Restart_a_failed_step_as_a_new_attempt_to_start()
        {
            using var ctx = new AgentCityContext();
            var path = Setup(ctx, "ripartire-dopo-errore");
            Publish(ctx, path);
            // Il motore non risponde: il turno non finisce da solo, e il dispatcher non ritenta mentre il test lavora.
            var release = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            ctx.Runner.Behavior = (r, _) => release.Task;

            var (status, body) = await ctx.PostJson("/api/A2A/workflow/start", Json(new
            {
                projectPath = path, workflow = "workflow.md", values = new { iniziativa = "Acme", documenti = "docs/guida" },
            }));
            Assert.AreEqual(HttpStatusCode.OK, status, body);
            var round = System.Text.Json.JsonDocument.Parse(body).RootElement.GetProperty("round").GetString();
            var first = await StartWhenHeld(ctx, "capo", new { taglio = "funzionale" });
            for (var i = 0; i < 100 && ctx.Runner.Calls == 0; i++) await Task.Delay(100);

            // Dopo tre tentativi (30 s e 60 s di attesa) il dispatcher si arrende e lo dice al giro: qui lo si fa subito, come lui.
            var executor = ctx.Factory.Services.GetRequiredService<IAgentWorkflowExecutor>();
            executor.OnRunEnded(path, "capo", null, first.Id, null, false, "Fallito dopo 3 tentativi: motore spento");
            Assert.AreEqual("failed", executor.Rounds(path).Single(r => r.Id == round).Steps.Single(w => w.Step == "perimetro").State);

            var url = $"/api/A2A/mailbox/rounds/{round}/steps/perimetro/retry?projectPath={Uri.EscapeDataString(path)}";
            var (retry, retryBody) = await ctx.PostJson(url, "{}");
            Assert.AreEqual(HttpStatusCode.OK, retry, retryBody);
            var again = (await ctx.WaitForMessages(m => m.Any(x => x.ToAgent == "capo" && x.Id != first.Id && x.WorkflowRound == round)))
                .Single(x => x.ToAgent == "capo" && x.Id != first.Id);
            Assert.AreEqual(AgentMessage.DeferredReasonEnum.AwaitingOwner, again.DeferredReason, "torna «da avviare» al responsabile");
            Assert.AreEqual(2, again.WorkflowAttempt, "un tentativo nuovo");

            var (twice, _) = await ctx.PostJson(url, "{}");
            Assert.AreEqual(HttpStatusCode.Conflict, twice, "uno step che non è fallito non si fa ripartire");
            release.TrySetResult("ok");
        }

        private static async Task<(string Round, string Branch)> StartOnOwnBranch(AgentCityContext ctx, string path, string baseBranch = null)
        {
            var (status, body) = await ctx.PostJson("/api/A2A/workflow/start", Json(new
            {
                projectPath = path, workflow = "workflow.md", values = new { iniziativa = "Acme", documenti = "docs/guida" }, ownBranch = true, baseBranch,
            }));
            Assert.AreEqual(HttpStatusCode.OK, status, body);
            var root = System.Text.Json.JsonDocument.Parse(body).RootElement;
            return (root.GetProperty("round").GetString(), root.GetProperty("branch").GetString());
        }

        /// <summary>Il giro fatto fino in fondo: i due agenti lavorano e consegnano.</summary>
        private static async Task FinishRound(AgentCityContext ctx, string path, string roundId)
        {
            await StartWhenHeld(ctx, "capo", new { taglio = "funzionale" }, roundId);
            await StartWhenHeld(ctx, "tecnico", null, roundId);
            var executor = ctx.Factory.Services.GetRequiredService<IAgentWorkflowExecutor>();
            for (var i = 0; i < 200 && executor.Rounds(path).Single(r => r.Id == roundId) is var r && !r.Finished; i++) await Task.Delay(100);
            Assert.IsTrue(executor.Rounds(path).Single(r => r.Id == roundId).Finished, "il giro è concluso");
        }

        /// <summary>
        /// D19 (06/12/2026): dal ramo del giro si portano in main solo i file che definiscono il workflow, scelti; un file
        /// cambiato anche in main non si sovrascrive senza la scelta della persona; gli output restano nel ramo del giro.
        /// </summary>
        [TestMethod]
        public async Task Bring_into_main_only_the_chosen_workflow_files_and_ask_for_those_changed_in_both_branches()
        {
            using var ctx = new AgentCityContext();
            var path = Setup(ctx, "porta-la-struttura");
            var origin = Publish(ctx, path);
            var (roundId, branch) = await StartOnOwnBranch(ctx, path);

            // Nel ramo del giro: agenti, una skill, una skill di MDE, le responsabilità, le istruzioni generali, un output.
            CommitOnOrigin(ctx, origin, branch, "lavoro del giro",
                ("tecnico.agent.md", t => t.Replace("Sei l'agente tecnico.", "Sei l'agente tecnico, migliorato nel giro.")),
                ("capo.agent.md", t => t.Replace("Sei l'agente capo.", "Sei l'agente capo, versione del giro.")),
                (".claude/skills/costi/SKILL.md", _ => "---\nname: costi\ndescription: i costi\n---\n# Costi\n"),
                (".claude/skills/mde-doc/SKILL.md", _ => "---\nname: mde-doc\ndescription: di MDE\n---\n"),
                ("ownership.md", t => t + "| Ambito di revisore | Io | io@test.local | revisore |\n"),
                ("CLAUDE.md", _ => "# Istruzioni\n"),
                ("offerta.md", _ => "# L'offerta per Acme\n"));
            // Intanto in main la scheda di capo cambia in un altro modo.
            File.WriteAllText(Path.Combine(path, "capo.agent.md"), File.ReadAllText(Path.Combine(path, "capo.agent.md")).Replace("Sei l'agente capo.", "Sei l'agente capo, versione di main."));
            GitIn(path, "commit", "-qam", "capo in main"); GitIn(path, "push", "-q", "origin", "main");

            var q = $"?projectPath={Uri.EscapeDataString(path)}";
            var (status, structure) = await ctx.GetJson($"/api/A2A/workflow/rounds/{roundId}/structure{q}");
            Assert.AreEqual(HttpStatusCode.OK, status);
            var files = structure.RootElement.GetProperty("files").EnumerateArray()
                .Select(f => $"{f.GetProperty("path").GetString()}|{f.GetProperty("kind").GetString()}|{f.GetProperty("change").GetString()}|{f.GetProperty("changedInTarget").GetBoolean()}|{f.GetProperty("checked").GetBoolean()}")
                .ToList();
            CollectionAssert.AreEqual(new[]
            {
                "capo.agent.md|agent|modified|True|False",
                "tecnico.agent.md|agent|modified|False|True",
                ".claude/skills/costi/SKILL.md|skill|added|False|True",
                "ownership.md|ownership|modified|False|True",
                "CLAUDE.md|instructions|added|False|False",
            }, files, string.Join("\n", files));
            Assert.AreEqual("main", structure.RootElement.GetProperty("target").GetString(), "di default il ramo di partenza");

            // Senza scegliere per il file cambiato in tutti e due i rami, non si porta niente.
            string Choices(bool overwriteCapo) => Json(new
            {
                projectPath = path,
                files = new object[]
                {
                    new { path = "capo.agent.md", overwrite = overwriteCapo }, new { path = "tecnico.agent.md" },
                    new { path = ".claude/skills/costi/SKILL.md" }, new { path = "ownership.md" },
                },
            });
            var before = GitIn(origin, "rev-parse", "main");
            var (st, body) = await ctx.PostJson($"/api/A2A/workflow/rounds/{roundId}/structure", Choices(false));
            Assert.AreEqual(HttpStatusCode.Conflict, st, body);
            StringAssert.Contains(body, "capo.agent.md");
            Assert.AreEqual(before, GitIn(origin, "rev-parse", "main"), "main non cambia");

            (st, body) = await ctx.PostJson($"/api/A2A/workflow/rounds/{roundId}/structure", Choices(true));
            Assert.AreEqual(HttpStatusCode.OK, st, body);
            var tree = GitIn(origin, "ls-tree", "-r", "--name-only", "main");
            StringAssert.Contains(tree, ".claude/skills/costi/SKILL.md");
            Assert.IsFalse(tree.Contains("offerta.md"), "gli output restano nel ramo del giro");
            Assert.IsFalse(tree.Contains("mde-doc"), "le skill di MDE non viaggiano");
            Assert.IsFalse(tree.Contains("CLAUDE.md"), "le istruzioni generali solo se scelte");
            StringAssert.Contains(GitIn(origin, "show", "main:capo.agent.md"), "versione del giro");
            StringAssert.Contains(GitIn(origin, "show", "main:tecnico.agent.md"), "migliorato nel giro");
            StringAssert.Contains(GitIn(origin, "show", "main:ownership.md"), "revisore");
            Assert.AreEqual(before, GitIn(origin, "rev-parse", "main~1"), "un commit solo, sopra main");
            StringAssert.Contains(File.ReadAllText(Path.Combine(path, "tecnico.agent.md")), "migliorato nel giro", "la cartella su main va avanti da sola");
            Assert.AreEqual(GitIn(origin, "rev-parse", branch), GitIn(origin, "rev-parse", branch), "il ramo del giro resta");
        }

        /// <summary>F5 (06/12/2026): il ramo di un giro concluso si fonde nel ramo di partenza, o si tiene come ramo di progetto; annullare il giro lo cancella.</summary>
        [TestMethod]
        public async Task Merge_keep_or_delete_the_round_branch_at_the_end_of_the_round()
        {
            using var ctx = new AgentCityContext();
            var path = Setup(ctx, "fine-del-giro");
            var origin = Publish(ctx, path);
            var q = $"?projectPath={Uri.EscapeDataString(path)}";
            var root = ctx.Factory.Services.GetRequiredService<IRoundStore>().Root(path);

            // Fondi: il giro è ancora in corso, quindi no; concluso, sì.
            var (first, firstBranch) = await StartOnOwnBranch(ctx, path);
            CommitOnOrigin(ctx, origin, firstBranch, "output", ("offerta.md", _ => "# Offerta\n"));
            var (st, body) = await ctx.PostJson($"/api/A2A/workflow/rounds/{first}/merge{q}", "{}");
            Assert.AreEqual(HttpStatusCode.Conflict, st, body);
            StringAssert.Contains(body, "in progress");
            await FinishRound(ctx, path, first);
            (st, body) = await ctx.PostJson($"/api/A2A/workflow/rounds/{first}/merge{q}", "{}");
            Assert.AreEqual(HttpStatusCode.OK, st, body);
            StringAssert.Contains(GitIn(origin, "ls-tree", "-r", "--name-only", "main"), "offerta.md", "il lavoro del giro è in main");
            Assert.AreEqual(string.Empty, GitIn(origin, "branch", "--list", firstBranch), "il ramo del giro non c'è più");
            Assert.AreEqual(RoundEnding.Merged, RoundLedger.Load(root, first).Ended.How);
            Assert.IsTrue(File.Exists(Path.Combine(path, "offerta.md")), "la cartella su main va avanti da sola");

            // Tienilo come ramo di progetto.
            var (second, secondBranch) = await StartOnOwnBranch(ctx, path);
            await FinishRound(ctx, path, second);
            (st, body) = await ctx.PostJson($"/api/A2A/workflow/rounds/{second}/structure", Json(new { projectPath = path, keepAs = "cliente/nordica" }));
            Assert.AreEqual(HttpStatusCode.OK, st, body);
            Assert.AreEqual(string.Empty, GitIn(origin, "branch", "--list", secondBranch));
            Assert.AreNotEqual(string.Empty, GitIn(origin, "branch", "--list", "cliente/nordica"));
            var kept = ctx.Factory.Services.GetRequiredService<IBranchLineage>().All(path)["cliente/nordica"];
            Assert.AreEqual("main", kept.From);
            Assert.AreEqual(BranchKind.Project, kept.Kind);
            Assert.AreEqual(second, kept.Round);
            Assert.AreEqual("cliente/nordica", RoundLedger.Load(root, second).Ended.Branch);
            (st, body) = await ctx.PostJson($"/api/A2A/workflow/rounds/{second}/merge{q}", "{}");
            Assert.AreEqual(HttpStatusCode.Conflict, st, "un ramo già finito non si fonde più");

            // Annulla: il ramo sparisce, con l'avviso.
            var (third, thirdBranch) = await StartOnOwnBranch(ctx, path);
            (st, body) = await ctx.PostJson($"/api/A2A/mailbox/rounds/{third}/cancel{q}", "{}");
            Assert.AreEqual(HttpStatusCode.OK, st, body);
            Assert.AreEqual(string.Empty, GitIn(origin, "branch", "--list", thirdBranch));
            Assert.IsTrue(ctx.Messages().Any(m => m.ToAgent == "user" && m.Body.Contains(thirdBranch) && m.Body.Contains("deleted")), "l'avviso c'è");
        }

        /// <summary>
        /// 09/12/2026: cancellando da MDE il JSON di un workflow, il suo documento esce anche dall'elenco dei workflow di
        /// .development.yml, e la risposta lo dice: altrimenti il progetto nominerebbe un workflow che non c'è più.
        /// </summary>
        [TestMethod]
        public async Task Remove_the_workflow_from_the_project_list_when_its_file_is_deleted()
        {
            using var ctx = new AgentCityContext();
            var path = Setup(ctx, "cancella-il-workflow");
            var json = Path.Combine(path, "prova.workflow.json");

            var (status, body) = await ctx.PostJson("/api/mdfiles/DeleteFile", Json(new { fullPath = json, name = "prova.workflow.json", path = json }));

            Assert.AreEqual(HttpStatusCode.OK, status, body);
            Assert.IsFalse(File.Exists(json));
            StringAssert.Contains(body, "workflow.md");
            var meta = ctx.Factory.Services.GetRequiredService<IProjectMetadataService>();
            Assert.AreEqual(0, meta.GetAgentCity(path).WorkflowDocs?.Count ?? 0, ".development.yml non lo nomina più");

            // Un documento qualunque non tocca l'elenco.
            File.WriteAllText(Path.Combine(path, "appunti.md"), "# appunti\n");
            (status, body) = await ctx.PostJson("/api/mdfiles/DeleteFile", Json(new { fullPath = Path.Combine(path, "appunti.md") }));
            Assert.AreEqual(HttpStatusCode.OK, status, body);
            StringAssert.Contains(body, "\"workflowDocsRemoved\":[]");
        }

        /// <summary>
        /// 09/12/2026: il workflow dice il ruolo che lo avvia (<c>launch.by</c>), il documento delle responsabilità chi ce l'ha.
        /// Chi non ce l'ha vede «Avvia» spento con il motivo, e l'avvio è rifiutato senza aprire un giro.
        /// </summary>
        [TestMethod]
        public async Task Start_the_workflow_only_for_who_has_the_role_that_launches_it()
        {
            using var ctx = new AgentCityContext();
            var path = Setup(ctx, "chi-avvia");
            var q = "?projectPath=" + Uri.EscapeDataString(path);
            var wf = Path.Combine(path, "prova.workflow.json");
            File.WriteAllText(wf, File.ReadAllText(wf).Replace(@"""title"": ""Collaudo"",", @"""title"": ""Collaudo"", ""launch"": { ""by"": ""Test Leader"" },"));
            File.AppendAllText(Path.Combine(path, "ownership.md"), "| Test Leader | Anna Bianchi | anna@test.local | tecnico |\n");
            GitIn(path, "add", "-A"); GitIn(path, "commit", "-qm", "chi avvia");

            var (_, startable) = await ctx.GetJson("/api/A2A/workflow/startable" + q);
            var w = startable.RootElement.GetProperty("workflows")[0];
            Assert.IsFalse(w.GetProperty("canLaunch").GetBoolean());
            Assert.AreEqual("Test Leader", w.GetProperty("launchBy")[0].GetString());
            StringAssert.Contains(w.GetProperty("launchNote").GetString(), "Anna Bianchi");

            var start = Json(new { projectPath = path, workflow = "workflow.md", values = new { iniziativa = "Acme", documenti = "docs/guida" } });
            var (status, body) = await ctx.PostJson("/api/A2A/workflow/start", start);
            Assert.AreNotEqual(HttpStatusCode.OK, status, body);
            StringAssert.Contains(body, "Test Leader");
            Assert.AreEqual(0, RoundLedger.RoundIds(ctx.Factory.Services.GetRequiredService<IRoundStore>().Root(path)).Count, "nessun giro aperto");

            // Il ruolo passa anche a me: si avvia.
            File.AppendAllText(Path.Combine(path, "ownership.md"), "| Test Leader | Io | io@test.local | tecnico |\n");
            GitIn(path, "add", "-A"); GitIn(path, "commit", "-qm", "anche io");
            (_, startable) = await ctx.GetJson("/api/A2A/workflow/startable" + q);
            Assert.IsTrue(startable.RootElement.GetProperty("workflows")[0].GetProperty("canLaunch").GetBoolean());
            (status, body) = await ctx.PostJson("/api/A2A/workflow/start", start);
            Assert.AreEqual(HttpStatusCode.OK, status, body);
        }

        /// <summary>
        /// 11/12/2026: un giro aperto lo annulla chi l'ha avviato o chi ha OGGI il ruolo che avvia quel workflow. Agli altri
        /// la posta dice chi può (pulsante spento) e il servizio rifiuta.
        /// </summary>
        [TestMethod]
        public async Task Cancel_the_round_for_who_started_it_or_has_the_role_that_launches_it()
        {
            using var ctx = new AgentCityContext();
            var path = Setup(ctx, "chi-annulla");
            var q = "?projectPath=" + Uri.EscapeDataString(path);
            var wf = Path.Combine(path, "prova.workflow.json");
            File.WriteAllText(wf, File.ReadAllText(wf).Replace(@"""title"": ""Collaudo"",", @"""title"": ""Collaudo"", ""launch"": { ""by"": ""Test Leader"" },"));
            File.AppendAllText(Path.Combine(path, "ownership.md"),
                "| Test Leader | Io | io@test.local | tecnico |\n| Test Leader | Anna Bianchi | anna@test.local | tecnico |\n");
            GitIn(path, "add", "-A"); GitIn(path, "commit", "-qm", "chi avvia");
            var (status, body) = await ctx.PostJson("/api/A2A/workflow/start",
                Json(new { projectPath = path, workflow = "workflow.md", values = new { iniziativa = "Acme", documenti = "docs/guida" } }));
            Assert.AreEqual(HttpStatusCode.OK, status, body);

            async Task<System.Text.Json.JsonElement> Round()
            {
                var (_, rounds) = await ctx.GetJson("/api/A2A/workflow/rounds" + q);
                return rounds.RootElement.GetProperty("rounds")[0].Clone();
            }
            var r = await Round();
            var id = r.GetProperty("id").GetString();
            Assert.IsTrue(r.GetProperty("canCancel").GetBoolean(), "chi l'ha avviato");

            // Un altro senza il ruolo: pulsante spento con chi può, e rifiuto.
            GitIn(path, "config", "user.email", "marco@test.local");
            r = await Round();
            Assert.IsFalse(r.GetProperty("canCancel").GetBoolean());
            StringAssert.Contains(r.GetProperty("whyNotCancel").GetString(), "io@test.local");
            StringAssert.Contains(r.GetProperty("whyNotCancel").GetString(), "Anna Bianchi");
            (status, body) = await ctx.PostJson($"/api/A2A/mailbox/rounds/{id}/cancel" + q, "{}");
            Assert.AreEqual(HttpStatusCode.Forbidden, status, body);
            StringAssert.Contains(body, "Test Leader");

            // Chi ha il ruolo che avvia, anche se non l'ha avviato lui: annulla.
            GitIn(path, "config", "user.email", "anna@test.local");
            r = await Round();
            Assert.IsTrue(r.GetProperty("canCancel").GetBoolean(), "ha il ruolo che avvia");
            Assert.AreEqual(System.Text.Json.JsonValueKind.Null, r.GetProperty("whyNotCancel").ValueKind);
            (status, body) = await ctx.PostJson($"/api/A2A/mailbox/rounds/{id}/cancel" + q, "{}");
            Assert.AreEqual(HttpStatusCode.OK, status, body);
            r = await Round();
            Assert.IsTrue(r.GetProperty("cancelled").GetBoolean());
            Assert.AreEqual(System.Text.Json.JsonValueKind.Null, r.GetProperty("whyNotCancel").ValueKind, "un giro chiuso non ha il pulsante spento");
        }

        /// <summary>
        /// 11/12/2026: un giro nato quando il workflow non diceva ancora chi lo avvia. Il ruolo si aggiunge dopo: chi ce l'ha
        /// oggi annulla il giro, anche se la fotografia del workflow con cui il giro è nato non lo nomina.
        /// </summary>
        [TestMethod]
        public async Task Cancel_a_round_born_before_the_workflow_said_who_launches_it()
        {
            using var ctx = new AgentCityContext();
            var path = Setup(ctx, "chi-annulla-dopo");
            var q = "?projectPath=" + Uri.EscapeDataString(path);
            var (status, body) = await ctx.PostJson("/api/A2A/workflow/start",
                Json(new { projectPath = path, workflow = "workflow.md", values = new { iniziativa = "Acme", documenti = "docs/guida" } }));
            Assert.AreEqual(HttpStatusCode.OK, status, body);

            async Task<System.Text.Json.JsonElement> Round()
            {
                var (_, rounds) = await ctx.GetJson("/api/A2A/workflow/rounds" + q);
                return rounds.RootElement.GetProperty("rounds")[0].Clone();
            }
            var id = (await Round()).GetProperty("id").GetString();

            // Un'altra persona, e il workflow non dice chi lo avvia: annulla solo chi ha avviato il giro.
            File.AppendAllText(Path.Combine(path, "ownership.md"), "| Test Leader | Anna Bianchi | anna@test.local | tecnico |\n");
            GitIn(path, "add", "-A"); GitIn(path, "commit", "-qm", "anna");
            GitIn(path, "config", "user.email", "anna@test.local");
            var r = await Round();
            Assert.IsFalse(r.GetProperty("canCancel").GetBoolean());
            StringAssert.Contains(r.GetProperty("whyNotCancel").GetString(), "io@test.local");

            // Il workflow di oggi dice che lo avvia il Test Leader: Anna, che lo è, annulla.
            var wf = Path.Combine(path, "prova.workflow.json");
            File.WriteAllText(wf, File.ReadAllText(wf).Replace(@"""title"": ""Collaudo"",", @"""title"": ""Collaudo"", ""launch"": { ""by"": ""Test Leader"" },"));
            GitIn(path, "add", "-A"); GitIn(path, "commit", "-qm", "chi avvia");
            r = await Round();
            Assert.IsTrue(r.GetProperty("canCancel").GetBoolean(), "ha oggi il ruolo che avvia");
            (status, body) = await ctx.PostJson($"/api/A2A/mailbox/rounds/{id}/cancel" + q, "{}");
            Assert.AreEqual(HttpStatusCode.OK, status, body);
        }

        /// <summary>
        /// 09/12/2026: la sezione «Chi avvia i workflow e chi approva» delle responsabilità la calcola MDE (strumento
        /// workflow_roles_section) e la scrive MarkAgent: il ruolo dal workflow, la persona dalle righe dei ruoli. MDE non tocca il
        /// documento; la risposta dice se quello che c'è è già aggiornato.
        /// </summary>
        [TestMethod]
        public async Task Compute_who_starts_the_workflow_for_the_responsibilities_without_writing_the_document()
        {
            using var ctx = new AgentCityContext();
            var path = Setup(ctx, "ruoli-nelle-responsabilita");
            var doc = Path.Combine(path, "ownership.md");
            var wf = Path.Combine(path, "prova.workflow.json");
            File.WriteAllText(wf, File.ReadAllText(wf).Replace(@"""title"": ""Collaudo"",", @"""title"": ""Collaudo"", ""launch"": { ""by"": ""Test Leader"" },"));
            File.AppendAllText(doc, "| Test Leader | Anna Bianchi | anna@test.local | tecnico |\n");
            var before = File.ReadAllText(doc);
            var url = "/api/A2A/workflow/roles-section?projectPath=" + Uri.EscapeDataString(path);

            var (status, json) = await ctx.GetJson(url);
            Assert.AreEqual(HttpStatusCode.OK, status);
            var r = json.RootElement;
            var section = r.GetProperty("section").GetString();
            StringAssert.Contains(section, WorkflowRolesSection.Start);
            StringAssert.Contains(section, "### Collaudo");
            StringAssert.Contains(section, "| Collaudo | Test Leader | Anna Bianchi |", "il ruolo dal workflow, la persona dalle responsabilità");
            Assert.IsFalse(r.GetProperty("upToDate").GetBoolean());
            Assert.IsFalse(r.GetProperty("hasSection").GetBoolean());
            Assert.AreEqual(before, File.ReadAllText(doc), "MDE non scrive il documento");

            // MarkAgent la scrive: ora è aggiornata, e la tabella dei ruoli si legge come prima.
            File.WriteAllText(doc, WorkflowRolesSection.Apply(before, section));
            (_, json) = await ctx.GetJson(url);
            Assert.IsTrue(json.RootElement.GetProperty("upToDate").GetBoolean());
            Assert.IsTrue(json.RootElement.GetProperty("hasSection").GetBoolean());

            // Il ruolo passa anche a me: la sezione da scrivere lo dice.
            File.WriteAllText(doc, File.ReadAllText(doc).Replace("| Test Leader | Anna Bianchi | anna@test.local | tecnico |\n",
                "| Test Leader | Anna Bianchi | anna@test.local | tecnico |\n| Test Leader | Io | io@test.local | tecnico |\n"));
            (_, json) = await ctx.GetJson(url);
            Assert.IsFalse(json.RootElement.GetProperty("upToDate").GetBoolean());
            StringAssert.Contains(json.RootElement.GetProperty("section").GetString(), "| Collaudo | Test Leader | Anna Bianchi, Io |");
            GitIn(path, "add", "-A"); GitIn(path, "commit", "-qm", "ruoli");
            var (_, startable) = await ctx.GetJson("/api/A2A/workflow/startable?projectPath=" + Uri.EscapeDataString(path));
            Assert.IsTrue(startable.RootElement.GetProperty("workflows")[0].GetProperty("canLaunch").GetBoolean(), "la tabella dei ruoli si legge come prima");
        }

        /// <summary>
        /// 09/12/2026: un giro partito da un ramo di progetto si fonde in quel ramo, non in main; se intanto il ramo di partenza
        /// è sparito da origin, «Fondi» lo dice con il suo nome e non cambia niente.
        /// </summary>
        [TestMethod]
        public async Task Merge_the_round_into_its_starting_branch_and_say_so_when_that_branch_is_gone()
        {
            using var ctx = new AgentCityContext();
            var path = Setup(ctx, "fondi-nel-ramo-di-partenza");
            var origin = Publish(ctx, path);
            var q = $"?projectPath={Uri.EscapeDataString(path)}";
            GitIn(origin, "branch", "cliente/acme", "main");
            GitIn(path, "fetch", "--quiet", "origin");
            var main = GitIn(origin, "rev-parse", "main");

            var (first, firstBranch) = await StartOnOwnBranch(ctx, path, "cliente/acme");
            CommitOnOrigin(ctx, origin, firstBranch, "output", ("offerta-acme.md", _ => "# Offerta\n"));
            await FinishRound(ctx, path, first);
            var (st, body) = await ctx.PostJson($"/api/A2A/workflow/rounds/{first}/merge{q}", "{}");
            Assert.AreEqual(HttpStatusCode.OK, st, body);
            StringAssert.Contains(GitIn(origin, "ls-tree", "-r", "--name-only", "cliente/acme"), "offerta-acme.md", "il lavoro del giro è nel ramo di partenza");
            Assert.AreEqual(main, GitIn(origin, "rev-parse", "main"), "main non cambia");
            Assert.AreEqual("cliente/acme", RoundLedger.Load(ctx.Factory.Services.GetRequiredService<IRoundStore>().Root(path), first).Ended.Branch);

            var (second, secondBranch) = await StartOnOwnBranch(ctx, path, "cliente/acme");
            await FinishRound(ctx, path, second);
            GitIn(origin, "branch", "-D", "cliente/acme");
            (st, body) = await ctx.PostJson($"/api/A2A/workflow/rounds/{second}/merge{q}", "{}");
            Assert.AreEqual(HttpStatusCode.Conflict, st, body);
            StringAssert.Contains(body, "cliente/acme");
            StringAssert.Contains(body, "no longer on origin");
            Assert.AreNotEqual(string.Empty, GitIn(origin, "branch", "--list", secondBranch), "il ramo del giro resta");
        }

        /// <summary>
        /// D18 (F4e, 06/12/2026): annullando un giro con il suo ramo, le correzioni spuntate entrano prima nel ramo di partenza;
        /// le altre si perdono con il ramo, e l'avviso dice quali.
        /// </summary>
        [TestMethod]
        public async Task Save_the_chosen_corrections_before_cancelling_the_round_and_tell_which_ones_are_lost()
        {
            using var ctx = new AgentCityContext();
            var path = Setup(ctx, "correzioni-dell-annullamento");
            var origin = Publish(ctx, path);
            var q = $"?projectPath={Uri.EscapeDataString(path)}";
            var (roundId, branch) = await StartOnOwnBranch(ctx, path);
            CommitOnOrigin(ctx, origin, branch, "correzioni e output",
                ("tecnico.agent.md", t => t.Replace("Sei l'agente tecnico.", "Sei l'agente tecnico, corretto nel giro.")),
                (".claude/skills/costi/SKILL.md", _ => "---\nname: costi\ndescription: i costi\n---\n# Costi\n"),
                ("offerta.md", _ => "# L'offerta per Acme\n"));

            var (st, body) = await ctx.PostJson($"/api/A2A/mailbox/rounds/{roundId}/cancel{q}", Json(new
            {
                note = "si rifà", carry = new[] { new { path = "tecnico.agent.md", overwrite = false } },
            }));
            Assert.AreEqual(HttpStatusCode.OK, st, body);

            StringAssert.Contains(GitIn(origin, "show", "main:tecnico.agent.md"), "corretto nel giro", "la correzione spuntata è nel ramo di partenza");
            var inMain = GitIn(origin, "ls-tree", "-r", "--name-only", "main");
            Assert.IsFalse(inMain.Contains("skills/costi"), "la skill senza spunta no");
            Assert.IsFalse(inMain.Contains("offerta.md"), "l'output no");
            Assert.AreEqual(string.Empty, GitIn(origin, "branch", "--list", branch), "il ramo del giro non c'è più");
            var notice = ctx.Messages().Single(m => m.ToAgent == "user" && m.Body.Contains(branch) && m.Body.Contains("deleted"));
            StringAssert.Contains(notice.Body, ".claude/skills/costi/SKILL.md");
            Assert.IsFalse(notice.Body.Contains("tecnico.agent.md"), "la correzione salvata non è fra le perse");
        }

        /// <summary>F3 del ramo del workflow (04/12/2026): con la spunta il giro nasce su un ramo suo, pubblicato, senza toccare la cartella.</summary>
        [TestMethod]
        public async Task Start_the_round_on_its_own_branch_born_from_the_starting_branch()
        {
            using var ctx = new AgentCityContext();
            var path = Setup(ctx, "giro-sul-suo-ramo");
            var origin = Publish(ctx, path);
            var q = "?projectPath=" + Uri.EscapeDataString(path);

            var (_, startable) = await ctx.GetJson("/api/A2A/workflow/startable" + q);
            Assert.AreEqual("main", startable.RootElement.GetProperty("currentBranch").GetString(), "si propone il ramo corrente");

            var (status, body) = await ctx.PostJson("/api/A2A/workflow/start", Json(new
            {
                projectPath = path, workflow = "workflow.md", values = new { iniziativa = "Acme", documenti = "docs/guida" }, ownBranch = true,
            }));
            Assert.AreEqual(HttpStatusCode.OK, status, body);
            using var started = System.Text.Json.JsonDocument.Parse(body);
            var roundId = started.RootElement.GetProperty("round").GetString();
            var branch = started.RootElement.GetProperty("branch").GetString();
            Assert.AreEqual("workflow/prova/" + DateTime.Now.ToString("yyyy-MM-dd"), branch, "workflow/<workflow>/<data>");
            Assert.IsTrue(started.RootElement.GetProperty("ownBranch").GetBoolean());
            Assert.AreEqual(0, started.RootElement.GetProperty("notes").GetArrayLength(), body);

            Assert.AreEqual(GitIn(path, "rev-parse", "main"), GitIn(origin, "rev-parse", branch), "il ramo del giro nasce da main, su origin");
            Assert.AreEqual("main", GitIn(path, "branch", "--show-current"), "la cartella non cambia ramo");
            Assert.AreEqual(string.Empty, GitIn(path, "branch", "--list", branch), "nessun ramo locale in più");

            var round = RoundLedger.Load(ctx.Factory.Services.GetRequiredService<IRoundStore>().Root(path), roundId);
            Assert.AreEqual(branch, round.Header.Branch, "il lavoro del giro entra nel suo ramo");
            Assert.AreEqual("main", round.Header.BaseBranch);
            var origins = ctx.Factory.Services.GetRequiredService<IBranchLineage>().All(path);
            Assert.AreEqual("main", origins[branch].From);
            Assert.AreEqual(BranchKind.Round, origins[branch].Kind);
            Assert.AreEqual(roundId, origins[branch].Round);
        }

        /// <summary>
        /// 16/12/2026: l'ultima parte del nome del ramo del giro si compone nelle impostazioni del workflow (variabili iniziali di
        /// testo e data) e si scrive nel workflow; nella finestra di avvio il nome si può riscrivere. Un nome che c'è già si
        /// rifiuta, quello proposto prende -2.
        /// </summary>
        [TestMethod]
        public async Task Name_the_round_branch_from_its_pieces_or_as_written()
        {
            using var ctx = new AgentCityContext();
            var path = Setup(ctx, "giro-ramo-col-nome");
            var origin = Publish(ctx, path);
            var q = "?projectPath=" + Uri.EscapeDataString(path);
            var today = DateTime.Now.ToString("yyyy-MM-dd");
            var values = new { iniziativa = "Migrazione SEPA", documenti = "docs/guida" };

            var (status, body) = await ctx.PostJson("/api/A2A/workflow/settings/branch", Json(new { projectPath = path, document = "workflow.md", pieces = new[] { "iniziativa", "@date" } }));
            Assert.AreEqual(HttpStatusCode.OK, status, body);
            using (var view = System.Text.Json.JsonDocument.Parse(body))
            {
                Assert.AreEqual("workflow/prova/", view.RootElement.GetProperty("branchBase").GetString());
                CollectionAssert.AreEqual(new[] { "iniziativa", "@date" }, view.RootElement.GetProperty("branchPieces").EnumerateArray().Select(x => x.GetString()).ToArray());
                CollectionAssert.AreEqual(new[] { "iniziativa" }, view.RootElement.GetProperty("branchChoices").EnumerateArray().Select(x => x.GetString()).ToArray(), "solo le iniziali di testo");
            }
            StringAssert.Contains(File.ReadAllText(Path.Combine(path, "prova.workflow.json")), "\"branch\": {", "i pezzi sono nel workflow");
            (status, body) = await ctx.PostJson("/api/A2A/workflow/settings/branch", Json(new { projectPath = path, document = "workflow.md", pieces = new[] { "documenti" } }));
            Assert.AreEqual(HttpStatusCode.BadRequest, status, "una cartella non va nel nome di un ramo");

            var (_, startable) = await ctx.GetJson("/api/A2A/workflow/startable" + q);
            var wf = startable.RootElement.GetProperty("workflows")[0];
            Assert.AreEqual("workflow/prova/", wf.GetProperty("branchBase").GetString());
            Assert.AreEqual(2, wf.GetProperty("branchPieces").GetArrayLength());

            (status, body) = await ctx.PostJson("/api/A2A/workflow/start", Json(new { projectPath = path, workflow = "workflow.md", values, ownBranch = true, branchName = "workflow/prova/scritto-a-mano" }));
            Assert.AreEqual(HttpStatusCode.OK, status, body);
            using (var started = System.Text.Json.JsonDocument.Parse(body))
                Assert.AreEqual("workflow/prova/scritto-a-mano", started.RootElement.GetProperty("branch").GetString());
            Assert.AreEqual(GitIn(path, "rev-parse", "main"), GitIn(origin, "rev-parse", "workflow/prova/scritto-a-mano"));

            (status, body) = await ctx.PostJson("/api/A2A/workflow/start", Json(new { projectPath = path, workflow = "workflow.md", values, ownBranch = true, branchName = "workflow/prova/scritto-a-mano" }));
            Assert.AreEqual(HttpStatusCode.BadRequest, status, body);
            StringAssert.Contains(body, "already exists on origin");
            (status, body) = await ctx.PostJson("/api/A2A/workflow/start", Json(new { projectPath = path, workflow = "workflow.md", values, ownBranch = true, branchName = "workflow/prova/con spazi" }));
            Assert.AreEqual(HttpStatusCode.BadRequest, status, body);
            StringAssert.Contains(body, "is not a valid git branch name");
            (status, body) = await ctx.PostJson("/api/A2A/workflow/start", Json(new { projectPath = path, workflow = "workflow.md", values, ownBranch = true, branchName = "collaudo-dicembre" }));
            Assert.AreEqual(HttpStatusCode.BadRequest, status, body);
            StringAssert.Contains(body, "starts with «workflow/»");
            (status, body) = await ctx.PostJson("/api/A2A/workflow/start", Json(new { projectPath = path, workflow = "workflow.md", values, ownBranch = true, branchName = "workflow/prova/scritto-a-mano/bis" }));
            Assert.AreEqual(HttpStatusCode.BadRequest, status, body);
            StringAssert.Contains(body, "clashes with the branch «workflow/prova/scritto-a-mano»");

            // Un pezzo del nome non diventa una cartella.
            (status, body) = await ctx.PostJson("/api/A2A/workflow/settings/variable/type", Json(new { projectPath = path, document = "workflow.md", name = "iniziativa", type = "dir" }));
            Assert.AreEqual(HttpStatusCode.BadRequest, status, body);
            StringAssert.Contains(body, "piece of the round branch name");

            // Il giro parte dal workflow pubblicato: i pezzi valgono per il nome proposto quando sono su origin.
            GitIn(path, "commit", "-q", "-am", "ramo dal valore di iniziativa e dalla data");
            GitIn(path, "push", "-q", "origin", "main");
            foreach (var expected in new[] { $"workflow/prova/migrazione-sepa-{today}", $"workflow/prova/migrazione-sepa-{today}-2" })
            {
                (status, body) = await ctx.PostJson("/api/A2A/workflow/start", Json(new { projectPath = path, workflow = "workflow.md", values, ownBranch = true }));
                Assert.AreEqual(HttpStatusCode.OK, status, body);
                using var proposed = System.Text.Json.JsonDocument.Parse(body);
                Assert.AreEqual(expected, proposed.RootElement.GetProperty("branch").GetString(), "il nome proposto; se c'è già prende -2");
            }
        }

        /// <summary>D13 (04/12/2026): con il ramo del giro, le modifiche non salvate si spostano lì; la cartella resta pulita.</summary>
        [TestMethod]
        public async Task Move_the_unsaved_changes_into_the_round_branch_and_take_them_out_of_the_folder()
        {
            using var ctx = new AgentCityContext();
            var path = Setup(ctx, "sposta-modifiche");
            var origin = Publish(ctx, path);
            var q = "?projectPath=" + Uri.EscapeDataString(path);
            var main = GitIn(path, "rev-parse", "main");

            File.WriteAllText(Path.Combine(path, "nuovo.md"), "# preparato prima di avviare\n");
            File.AppendAllText(Path.Combine(path, "workflow.md"), "\nUna riga in più.\n");
            var (_, startable) = await ctx.GetJson("/api/A2A/workflow/startable" + q);
            CollectionAssert.AreEquivalent(new[] { "nuovo.md", "workflow.md" },
                startable.RootElement.GetProperty("changes").EnumerateArray().Select(c => c.GetString()).ToArray(), "la finestra le elenca");

            var (status, body) = await ctx.PostJson("/api/A2A/workflow/start", Json(new
            {
                projectPath = path, workflow = "workflow.md", values = new { iniziativa = "Acme", documenti = "docs/guida" }, ownBranch = true, carryChanges = true,
            }));
            Assert.AreEqual(HttpStatusCode.OK, status, body);
            using var started = System.Text.Json.JsonDocument.Parse(body);
            var roundId = started.RootElement.GetProperty("round").GetString();
            var branch = started.RootElement.GetProperty("branch").GetString();

            var tip = GitIn(origin, "rev-parse", branch);
            Assert.AreEqual(main, GitIn(origin, "rev-parse", branch + "^"), "un commit sopra il ramo di partenza");
            Assert.AreEqual("# preparato prima di avviare\n", GitIn(origin, "show", branch + ":nuovo.md") + "\n");
            StringAssert.Contains(GitIn(origin, "show", branch + ":workflow.md"), "Una riga in più.");
            Assert.AreEqual(main, GitIn(origin, "rev-parse", "main"), "main su origin non cambia");

            Assert.AreEqual(string.Empty, GitIn(path, "status", "--porcelain"), "la cartella è pulita: le modifiche sono uscite");
            Assert.IsFalse(File.Exists(Path.Combine(path, "nuovo.md")));
            Assert.IsFalse(File.ReadAllText(Path.Combine(path, "workflow.md")).Contains("Una riga in più."));
            Assert.AreEqual(main, GitIn(path, "rev-parse", "HEAD"), "e resta sul suo commit");
            Assert.AreEqual(tip, GitIn(path, "rev-parse", AgentWorkflowExecutor.MovedRefPrefix + roundId), "la copia di sicurezza");
            Assert.IsTrue(body.Contains("spostat") || body.Contains("moved"), body);
        }

        /// <summary>D13: senza il ramo del giro, le modifiche non salvate diventano un commit nel ramo corrente, pubblicato.</summary>
        [TestMethod]
        public async Task Save_the_unsaved_changes_in_the_current_branch_when_the_round_has_no_branch_of_its_own()
        {
            using var ctx = new AgentCityContext();
            var path = Setup(ctx, "salva-modifiche");
            var origin = Publish(ctx, path);
            var main = GitIn(path, "rev-parse", "main");
            File.WriteAllText(Path.Combine(path, "nuovo.md"), "# preparato\n");

            var (status, body) = await ctx.PostJson("/api/A2A/workflow/start", Json(new
            {
                projectPath = path, workflow = "workflow.md", values = new { iniziativa = "Acme", documenti = "docs/guida" }, carryChanges = true,
            }));
            Assert.AreEqual(HttpStatusCode.OK, status, body);
            Assert.AreEqual(main, GitIn(origin, "rev-parse", "main^"), "un commit in più su main, pubblicato");
            Assert.AreEqual(GitIn(path, "rev-parse", "HEAD"), GitIn(origin, "rev-parse", "main"));
            Assert.AreEqual("# preparato", GitIn(origin, "show", "main:nuovo.md"));
            Assert.IsTrue(File.Exists(Path.Combine(path, "nuovo.md")), "nella cartella restano");
            Assert.AreEqual(string.Empty, GitIn(path, "status", "--porcelain"), "e risultano salvate");
        }

        /// <summary>F4a: il giro si fotografa dal commit del ramo di partenza, non dalla cartella; la finestra legge il ramo scelto.</summary>
        [TestMethod]
        public async Task Read_the_workflow_from_the_starting_branch_not_from_the_folder()
        {
            using var ctx = new AgentCityContext();
            var path = Setup(ctx, "workflow-dal-ramo");
            var origin = Publish(ctx, path);
            var q = "?projectPath=" + Uri.EscapeDataString(path);

            // Un ramo del cliente con il workflow che si chiama in un altro modo, pubblicato; la cartella torna su main.
            GitIn(path, "checkout", "-q", "-b", "cliente");
            File.WriteAllText(Path.Combine(path, "prova.workflow.json"), Workflow.Replace("\"Collaudo\"", "\"Collaudo del cliente\""));
            GitIn(path, "commit", "-qam", "workflow del cliente"); GitIn(path, "push", "-q", "origin", "cliente");
            GitIn(path, "checkout", "-q", "main");
            // Nella cartella, una modifica non salvata al workflow: senza «Sposta» il giro non la vede.
            File.WriteAllText(Path.Combine(path, "prova.workflow.json"), Workflow.Replace("\"Collaudo\"", "\"Collaudo non salvato\""));

            var (status, body) = await ctx.GetJson("/api/A2A/workflow/startable" + q + "&branch=cliente");
            Assert.AreEqual("Collaudo del cliente", body.RootElement.GetProperty("workflows")[0].GetProperty("title").GetString(), "la finestra legge il ramo scelto");
            Assert.AreEqual(0, body.RootElement.GetProperty("changes").GetArrayLength(), "le modifiche della cartella non c'entrano con un altro ramo");

            var (st, started) = await ctx.PostJson("/api/A2A/workflow/start", Json(new
            {
                projectPath = path, workflow = "workflow.md", values = new { iniziativa = "Acme", documenti = "docs/guida" }, ownBranch = true, baseBranch = "cliente",
            }));
            Assert.AreEqual(HttpStatusCode.OK, st, started);
            var roundId = System.Text.Json.JsonDocument.Parse(started).RootElement.GetProperty("round").GetString();
            var root = ctx.Factory.Services.GetRequiredService<IRoundStore>().Root(path);
            StringAssert.Contains(RoundLedger.LoadWorkflowSnapshot(root, roundId), "Collaudo del cliente", "il giro nasce dal ramo del cliente");
            StringAssert.Contains(File.ReadAllText(Path.Combine(path, "prova.workflow.json")), "Collaudo non salvato", "la cartella non si tocca");

            // Dal ramo corrente, senza «Sposta»: il commit, non la modifica non salvata.
            (st, started) = await ctx.PostJson("/api/A2A/workflow/start", Json(new
            {
                projectPath = path, workflow = "workflow.md", values = new { iniziativa = "Acme", documenti = "docs/guida" }, ownBranch = true,
            }));
            Assert.AreEqual(HttpStatusCode.OK, st, started);
            roundId = System.Text.Json.JsonDocument.Parse(started).RootElement.GetProperty("round").GetString();
            var snapshot = RoundLedger.LoadWorkflowSnapshot(root, roundId);
            StringAssert.Contains(snapshot, "\"Collaudo\"");
            Assert.IsFalse(snapshot.Contains("non salvato"));
        }

        [TestMethod]
        public async Task Refuse_a_round_branch_from_a_branch_that_is_not_on_origin_and_leave_nothing_behind()
        {
            using var ctx = new AgentCityContext();
            var path = Setup(ctx, "giro-senza-origin");
            var origin = Publish(ctx, path);
            GitIn(path, "checkout", "-q", "-b", "solo-qui");

            var (status, body) = await ctx.PostJson("/api/A2A/workflow/start", Json(new
            {
                projectPath = path, workflow = "workflow.md", values = new { iniziativa = "Acme", documenti = "docs/guida" }, ownBranch = true,
            }));
            Assert.AreEqual(HttpStatusCode.BadRequest, status, body);
            StringAssert.Contains(body, "solo-qui");
            Assert.AreEqual(string.Empty, GitIn(origin, "branch", "--list", "workflow/*"));

            // Senza spunta il giro lavora nel ramo scelto, anche se non è su origin: il controllo lo fa ogni agente quando parte.
            (status, body) = await ctx.PostJson("/api/A2A/workflow/start", Json(new
            {
                projectPath = path, workflow = "workflow.md", values = new { iniziativa = "Acme", documenti = "docs/guida" },
            }));
            Assert.AreEqual(HttpStatusCode.OK, status, body);
            StringAssert.Contains(body, "\"branch\":\"solo-qui\"");
        }

        [TestMethod]
        public async Task Say_what_is_written_in_each_initial_variable_declared_or_taken_from_the_agents_parameter()
        {
            using var ctx = new AgentCityContext();
            var path = Setup(ctx, "tipi-delle-variabili");
            var q = "?projectPath=" + Uri.EscapeDataString(path);
            string[] Types(System.Text.Json.JsonDocument d) => d.RootElement.GetProperty("workflows")[0].GetProperty("variables").EnumerateArray()
                .Select(v => v.GetProperty("name").GetString() + "=" + v.GetProperty("type").GetString()).ToArray();

            // Non dichiarato: «documenti» è una cartella perché lo dice il parametro dell'agente (type: dir); il resto è testo.
            var (_, startable) = await ctx.GetJson("/api/A2A/workflow/startable" + q);
            CollectionAssert.AreEqual(new[] { "iniziativa=text", "documenti=dir" }, Types(startable));

            // Dichiarato dalle impostazioni: finisce nel JSON del workflow e vince.
            var (status, body) = await ctx.PostJson("/api/A2A/workflow/settings/variable", Json(new { projectPath = path, document = "workflow.md", name = "documenti", description = "I documenti guida", type = "files" }));
            Assert.AreEqual(HttpStatusCode.OK, status, body);
            StringAssert.Contains(File.ReadAllText(Path.Combine(path, "prova.workflow.json")), "\"type\": \"files\"");
            (_, startable) = await ctx.GetJson("/api/A2A/workflow/startable" + q);
            CollectionAssert.AreEqual(new[] { "iniziativa=text", "documenti=files" }, Types(startable));

            // Un tipo che non esiste si rifiuta, dicendo quali ci sono.
            (status, body) = await ctx.PostJson("/api/A2A/workflow/settings/variable", Json(new { projectPath = path, document = "workflow.md", name = "documenti", description = "I documenti guida", type = "elenco" }));
            Assert.AreEqual(HttpStatusCode.BadRequest, status, body);
            StringAssert.Contains(body, "text, file, dir");
        }

        [TestMethod]
        public async Task Remember_the_values_given_at_the_start_as_the_ones_the_workflow_proposes()
        {
            using var ctx = new AgentCityContext();
            var path = Setup(ctx, "valori-proposti");
            var q = "?projectPath=" + Uri.EscapeDataString(path);
            string[] Proposed(System.Text.Json.JsonDocument d) => d.RootElement.GetProperty("workflows")[0].GetProperty("variables").EnumerateArray()
                .Select(v => v.GetProperty("name").GetString() + "=" + (v.GetProperty("default").ValueKind == System.Text.Json.JsonValueKind.Null ? "" : v.GetProperty("default").GetString())).ToArray();

            var (_, startable) = await ctx.GetJson("/api/A2A/workflow/startable" + q);
            CollectionAssert.AreEqual(new[] { "iniziativa=", "documenti=" }, Proposed(startable));

            // Avvio con «ricorda»: il giro parte e i valori restano nel workflow.
            var (status, body) = await ctx.PostJson("/api/A2A/workflow/start", Json(new { projectPath = path, workflow = "workflow.md", remember = true, values = new { iniziativa = "Acme", documenti = "docs/guida" } }));
            Assert.AreEqual(HttpStatusCode.OK, status, body);
            (_, startable) = await ctx.GetJson("/api/A2A/workflow/startable" + q);
            CollectionAssert.AreEqual(new[] { "iniziativa=Acme", "documenti=docs/guida" }, Proposed(startable));

            // Dalle impostazioni: uno si cambia, uno vuoto si toglie; cambiare il tipo non lo perde.
            (status, body) = await ctx.PostJson("/api/A2A/workflow/settings/defaults", Json(new { projectPath = path, workflow = "workflow.md", values = new { iniziativa = "", documenti = "docs" } }));
            Assert.AreEqual(HttpStatusCode.OK, status, body);
            (status, body) = await ctx.PostJson("/api/A2A/workflow/settings/variable", Json(new { projectPath = path, document = "workflow.md", name = "documenti", description = "I documenti guida", type = "dir" }));
            Assert.AreEqual(HttpStatusCode.OK, status, body);
            (_, startable) = await ctx.GetJson("/api/A2A/workflow/startable" + q);
            CollectionAssert.AreEqual(new[] { "iniziativa=", "documenti=docs" }, Proposed(startable));

            // Una variabile che non è iniziale non ha un valore proposto.
            (status, body) = await ctx.PostJson("/api/A2A/workflow/settings/defaults", Json(new { projectPath = path, workflow = "workflow.md", values = new { inesistente = "x" } }));
            Assert.AreEqual(HttpStatusCode.BadRequest, status, body);
        }

        [TestMethod]
        public async Task Open_no_round_when_an_agent_is_launched_by_hand()
        {
            using var ctx = new AgentCityContext();
            var path = Setup(ctx, "lancio-a-mano");

            var (status, body) = await ctx.PostJson("/api/AgentPrompts/launch", Json(new
            {
                projectPath = path, agentFilePath = Path.Combine(path, "capo.agent.md"), prompt = "fai una prova", useWorktree = false,
            }));
            Assert.AreEqual(HttpStatusCode.OK, status, body);
            for (var i = 0; i < 50 && ctx.Runner.Calls == 0; i++) await Task.Delay(100);

            Assert.AreEqual(1, ctx.Runner.Calls, "l'agente ha lavorato");
            await Task.Delay(500);
            Assert.AreEqual(0, ctx.Factory.Services.GetRequiredService<IAgentWorkflowExecutor>().Rounds(path).Count, "il lancio a mano non fa partire niente");
        }

        /// <summary>
        /// «Rilancia l'agente qui» (04/12/2026): l'incarico si ricompone dal prompt della scheda DELLA COPIA, con i valori del
        /// giro di allora (variabili e entry point dati all'avvio); un parametro nuovo lo dà chi rilancia.
        /// </summary>
        [TestMethod]
        public async Task Recompose_the_assignment_from_the_prompt_of_the_copy_with_the_values_of_the_round()
        {
            using var ctx = new AgentCityContext();
            var path = Setup(ctx, "rilancio-prompt-copia");
            var (status, body) = await ctx.PostJson("/api/A2A/workflow/start", Json(new { projectPath = path, workflow = "workflow.md", values = new { iniziativa = "Acme", documenti = "docs/guida" } }));
            Assert.AreEqual(HttpStatusCode.OK, status, body);
            var held = (await ctx.WaitForMessages(m => m.Any(x => x.ToAgent == "capo" && x.WorkflowRound != null))).Single(x => x.ToAgent == "capo");
            (status, body) = await ctx.PostJson($"/api/A2A/mailbox/to-start/{held.Id}/start", Json(new { entries = new { taglio = "funzionale" } }));
            Assert.AreEqual(HttpStatusCode.OK, status, body);
            await ctx.WaitForMessages(m => m.Any(x => x.ToAgent == "tecnico" && x.WorkflowRound != null));
            var started = ctx.Messages().Single(x => x.Id == held.Id);
            var executor = ctx.Factory.Services.GetRequiredService<IAgentWorkflowExecutor>();

            // La scheda com'è nella copia: il task ritoccato e un parametro in più.
            var original = File.ReadAllText(Path.Combine(path, "capo.agent.md"));
            var head = original.Substring(0, original.IndexOf("<!-- mde:prompt-template:start -->", StringComparison.Ordinal));
            var copy = head + Prompt("Delimita il collaudo",
                "# @param INIZIATIVA — l'iniziativa, type: text\n# @param DOCUMENTI — i documenti guida, type: dir\n# @param TAGLIO — il taglio del perimetro, type: text\n# @param NOTA — una nota, type: text\n# @param ESCLUSI — che cosa resta fuori, type: text\n",
                "Delimita SOLO il collaudo di <iniziativa> leggendo <documenti>, con taglio <taglio>, lasciando fuori <esclusi>.");

            var asked = executor.RedoInCopy(started, copy, null);
            Assert.AreEqual("esclusi", asked.NewValues.Single().Id, "il giro non ha il parametro nuovo: lo dà chi rilancia");
            Assert.AreEqual("che cosa resta fuori", asked.Missing.Single());

            var redo = executor.RedoInCopy(started, copy, new System.Collections.Generic.Dictionary<string, string> { ["esclusi"] = "la parte mobile" });
            Assert.AreEqual(0, redo.Missing.Count);
            StringAssert.Contains(redo.Body, "Delimita SOLO il collaudo di Acme leggendo docs/guida, con taglio funzionale, lasciando fuori la parte mobile.",
                "il prompt della copia, con le variabili del giro e l'entry point dato all'avvio");

            // Una scheda della copia senza un lavoro solo, o senza prompt: non si rilancia, e si dice che cosa sistemare.
            var noPrompt = Assert.ThrowsExactly<InvalidOperationException>(() => executor.RedoInCopy(started, head, null));
            StringAssert.Contains(noPrompt.Message, "Prompt template");
            var twoJobs = Assert.ThrowsExactly<InvalidOperationException>(() => executor.RedoInCopy(started,
                head.Replace("---\n# capo", "  skills:\n    - id: scheda\n---\n# capo"), null));
            StringAssert.Contains(twoJobs.Message, "skills");

            // Un incarico che non viene da un giro resta il suo testo.
            Assert.IsNull(executor.RedoInCopy(new AgentMessage { ProjectPath = path, ToAgent = "capo", Body = "fai" }, copy, null));
        }

        [TestMethod]
        public async Task Start_by_itself_the_steps_of_an_agent_whose_owner_chose_so_unless_an_entry_point_is_missing()
        {
            using var ctx = new AgentCityContext();
            var path = Setup(ctx, "avvio-automatico");
            foreach (var agent in new[] { "capo", "tecnico" })
                await ctx.PostJson("/api/A2A/mailbox/to-start/auto", Json(new { projectPath = path, agent, enabled = true }));

            var (status, body) = await ctx.PostJson("/api/A2A/workflow/start", Json(new { projectPath = path, workflow = "workflow.md", values = new { iniziativa = "Acme", documenti = "docs" } }));
            Assert.AreEqual(HttpStatusCode.OK, status, body);

            // «capo» ha un entry point obbligatorio: resta da avviare anche con l'avvio automatico.
            var held = (await ctx.WaitForMessages(m => m.Any(x => x.ToAgent == "capo" && x.WorkflowRound != null))).Single(x => x.ToAgent == "capo");
            Assert.AreEqual(AgentMessage.DeferredReasonEnum.AwaitingOwner, held.DeferredReason);
            (status, body) = await ctx.PostJson($"/api/A2A/mailbox/to-start/{held.Id}/start", Json(new { entries = new { taglio = "funzionale" } }));
            Assert.AreEqual(HttpStatusCode.OK, status, body);

            // «tecnico» non ne ha: parte da solo.
            for (var i = 0; i < 100 && ctx.Runner.Calls < 2; i++) await Task.Delay(100);
            Assert.AreEqual(2, ctx.Runner.Calls, "lo step del tecnico è partito senza «Avvia»");
            Assert.IsNull(ctx.Messages().Single(x => x.ToAgent == "tecnico").DeferredReason);
        }

        /// <summary>Le impostazioni del workflow: i legami dei parametri si vedono e si cambiano, e finiscono nel JSON.</summary>
        [TestMethod]
        public async Task Show_and_change_in_the_workflow_settings_where_each_parameter_gets_its_value()
        {
            using var ctx = new AgentCityContext();
            var path = Setup(ctx, "impostazioni");
            var q = "?projectPath=" + Uri.EscapeDataString(path) + "&document=workflow.md";

            var (status, view) = await ctx.GetJson("/api/A2A/workflow/settings" + q);
            Assert.AreEqual(HttpStatusCode.OK, status);
            Assert.IsTrue(view.RootElement.GetProperty("valid").GetBoolean());
            CollectionAssert.AreEqual(new[] { "iniziativa:True", "documenti:True" },
                view.RootElement.GetProperty("variables").EnumerateArray().Select(v => v.GetProperty("name").GetString() + ":" + v.GetProperty("initial").GetBoolean()).ToArray());
            string Kinds(System.Text.Json.JsonDocument d, int step) => string.Join(" ", d.RootElement.GetProperty("steps")[step].GetProperty("parameters").EnumerateArray()
                .Select(p => p.GetProperty("id").GetString() + "=" + p.GetProperty("kind").GetString()));
            Assert.AreEqual("iniziativa=name documenti=name taglio=ask-required nota=ask-optional", Kinds(view, 0));

            // «nota» da entry point a testo fisso; «documenti» da «per nome» a entry point: il JSON li riceve.
            var (s1, b1) = await ctx.PostJson("/api/A2A/workflow/settings/input", Json(new { projectPath = path, document = "workflow.md", step = "perimetro", input = "nota", kind = "text", value = "nessuna nota" }));
            Assert.AreEqual(HttpStatusCode.OK, s1, b1);
            var (s2, b2) = await ctx.PostJson("/api/A2A/workflow/settings/input", Json(new { projectPath = path, document = "workflow.md", step = "perimetro", input = "documenti", kind = "ask-required", label = "Quali documenti" }));
            Assert.AreEqual(HttpStatusCode.OK, s2, b2);
            var json = File.ReadAllText(Path.Combine(path, "prova.workflow.json"));
            StringAssert.Contains(json, "\"nota\": \"nessuna nota\"");
            StringAssert.Contains(json, "\"label\": \"Quali documenti\"");
            (_, view) = await ctx.GetJson("/api/A2A/workflow/settings" + q);
            Assert.AreEqual("iniziativa=name documenti=ask-required taglio=ask-required nota=text", Kinds(view, 0));
            // {documenti} ora non la usa nessuno: il controllo lo dice, nelle impostazioni.
            Assert.IsTrue(view.RootElement.GetProperty("issues").EnumerateArray().Any(i => i.GetProperty("path").GetString() == "variables.documenti"));

            // Una variabile iniziale in più, e poi tolta.
            var (s3, b3) = await ctx.PostJson("/api/A2A/workflow/settings/variable", Json(new { projectPath = path, document = "workflow.md", name = "release", description = "La release" }));
            Assert.AreEqual(HttpStatusCode.OK, s3, b3);
            StringAssert.Contains(File.ReadAllText(Path.Combine(path, "prova.workflow.json")), "\"release\"");
            var (s4, b4) = await ctx.PostJson("/api/A2A/workflow/settings/variable", Json(new { projectPath = path, document = "workflow.md", name = "release", remove = true }));
            Assert.AreEqual(HttpStatusCode.OK, s4, b4);
            Assert.IsFalse(File.ReadAllText(Path.Combine(path, "prova.workflow.json")).Contains("\"release\""));
        }
    }
}
