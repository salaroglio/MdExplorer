using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using MdExplorer.Abstractions.Entities.UserDB;
using MdExplorer.Features.Agents;
using MdExplorer.Features.Agents.Workflow;
using MdExplorer.Features.Agents.Workflow.Scheduler;
using MdExplorer.IntegrationTests.Infrastructure;
using MdExplorer.Services;
using MdExplorer.Services.AgentRun;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MdExplorer.IntegrationTests
{
    /// <summary>
    /// Un agente di un team (W20-W22). Il tecnico risponde a me e a Marco: chi preme «Avvia il giro» sceglie chi fa la scheda,
    /// e da lì il passo è di quella persona, sul suo computer. Chi ce l'ha lo può passare a un collega del team. Il registro dei
    /// giri sta sul ramo mde/giri, non nel ramo su cui lavora la persona.
    /// </summary>
    [TestClass]
    public class AgentTeam_Should
    {
        private const string Me = "io@test.local";
        private const string Marco = "marco@test.local";

        private const string Workflow = @"{
  ""mde_workflow"": 4, ""title"": ""Gara"",
  ""variables"": { ""codice"": { ""description"": ""il bando"", ""from"": ""ricerca.avvia-giro"", ""type"": ""text"" } },
  ""steps"": [
    { ""id"": ""ricerca"", ""agent"": ""capo"", ""trigger"": { ""launch"": true } },
    { ""id"": ""scheda"", ""agent"": ""tecnico"", ""title"": ""Scheda tecnica"", ""trigger"": { ""reply"": ""avvia-giro"", ""to"": ""ricerca"" }, ""brief"": ""Scrivi la scheda tecnica sul bando {codice}."" }
  ]
}";

        private static string Setup(AgentCityContext ctx, string name, bool produces = false, bool capoTeam = false)
        {
            var (_, path) = ctx.SeedProject(name);
            var origin = Path.Combine(ctx.Factory.DataDir, "origins", name + ".git");
            Directory.CreateDirectory(origin);
            Git(origin, "init", "--bare", "-b", "main");
            Git(path, "init", "-b", "main");
            Git(path, "config", "user.email", Me);
            Git(path, "config", "user.name", "Io");
            Git(path, "config", "commit.gpgsign", "false");
            Git(path, "remote", "add", "origin", origin);

            var meta = ctx.Factory.Services.GetRequiredService<IProjectMetadataService>();
            meta.SetAgentCity(path, new MdExplorer.Service.Models.AgentCityConfig
            {
                Enabled = true, UseAgentWorktrees = false, OwnershipDoc = "responsabilita.md", WorkflowDocs = new System.Collections.Generic.List<string> { "workflow.md" },
            });
            ctx.WriteLlmCitizen(path, "capo", "Chi cerca i bandi", new[] { "user" }, jobs: AgentCityContext.CapoJobs);
            ctx.WriteLlmCitizen(path, "tecnico", "Chi scrive la scheda", new[] { "capo", "user" }, jobs: AgentCityContext.TecnicoJobs(produces));
            ctx.IndexAgentFiles(path);
            ctx.Trust(path, "capo");
            ctx.Trust(path, "tecnico");

            File.WriteAllText(Path.Combine(path, "responsabilita.md"),
                "---\nmde_type: ownership\n---\n# Chi risponde\n\n| Ruolo | Responsabile | Git Email | Agenti |\n|---|---|---|---|\n" +
                $"| Commerciale | Io | {Me} | capo |\n| Tecnica | Io | {Me} | tecnico |\n| Tecnica (2) | Marco | {Marco} | tecnico |\n" +
                (capoTeam ? $"| Commerciale (2) | Marco | {Marco} | capo |\n" : ""));
            File.WriteAllText(Path.Combine(path, "workflow.md"), "---\nmde_type: workflow\nworkflow: prova.workflow.json\n---\n# Prova\n");
            File.WriteAllText(Path.Combine(path, "prova.workflow.json"),
                Workflow);
            Directory.CreateDirectory(Path.Combine(path, "schede"));
            File.WriteAllText(Path.Combine(path, "schede", ".gitkeep"), "");
            Git(path, "add", "-A");
            Git(path, "commit", "-m", "base");
            Git(path, "push", "-u", "origin", "main");

            ctx.Runner.Behavior = (_, __) => Task.FromResult("ok");
            return path;
        }

        private static string Ledger(AgentCityContext ctx, string path) => ctx.Factory.Services.GetRequiredService<IRoundStore>().Root(path);

        /// <summary>Si avvia il workflow, il capo cerca nel giro, e il suo messaggio ha il pulsante del bando NC-1.</summary>
        private static async Task<(Guid Conversation, Guid Message)> Search(AgentCityContext ctx, string path)
        {
            var (_, first) = await ctx.StartRound(path);
            var runId = await ctx.RunOf(first);
            var replies = System.Text.Json.JsonSerializer.Serialize(new[]
            {
                new ResolvedReply
                {
                    Id = "avvia-giro", Label = "Avvia il giro su NC-1", Description = "le schede su NC-1", Message = "avvia NC-1",
                    Values = new System.Collections.Generic.Dictionary<string, string> { ["codice"] = "NC-1" },
                },
            });
            var r = ctx.Factory.Services.GetRequiredService<IAgentMailbox>().Enqueue(new EnqueueRequest
            {
                ProjectPath = path, FromAgent = "capo", ToAgent = "user", Body = "[ESITO] un bando compatibile",
                RunId = runId, Replies = replies,
            });
            Assert.IsTrue(r.Accepted, r.RejectionReason);
            var message = ctx.Messages().Single(m => m.ToAgent == "user" && m.FromAgent == "capo" && m.Replies != null);
            return (r.ConversationId, message.Id);
        }

        private static Task<(System.Net.HttpStatusCode, string)> Press(AgentCityContext ctx, Guid conversation, string assignTo)
            => ctx.PostJson("/api/A2A/mailbox/reply",
                $"{{\"conversationId\":\"{conversation}\",\"body\":\"avvia NC-1\",\"choice\":true" +
                (assignTo == null ? "" : $",\"assign\":{{\"scheda\":\"{assignTo}\"}}") + "}");

        [TestMethod]
        public async Task Let_whoever_presses_the_button_choose_who_in_the_team_does_the_step()
        {
            using var ctx = new AgentCityContext();
            var path = Setup(ctx, "team-sceglie");
            var (conversation, message) = await Search(ctx, path);

            var (_, targets) = await ctx.GetJson($"/api/A2A/mailbox/reply-targets?messageId={message}&replyId=avvia-giro");
            var target = targets.RootElement.GetProperty("targets").EnumerateArray().Single();
            Assert.IsTrue(target.GetProperty("needsChoice").GetBoolean(), "il tecnico ha un team: si sceglie");
            CollectionAssert.AreEquivalent(new[] { Me, Marco },
                target.GetProperty("owners").EnumerateArray().Select(o => o.GetProperty("email").GetString()).ToList());

            var (status, body) = await Press(ctx, conversation, Marco);
            Assert.AreEqual(System.Net.HttpStatusCode.OK, status, body);
            await Task.Delay(2000);
            Assert.IsFalse(ctx.Messages().Any(m => m.ToAgent == "tecnico"), "la scheda è di Marco: sul mio computer non parte");

            var round = RoundLedger.Load(Ledger(ctx, path), RoundLedger.RoundIds(Ledger(ctx, path)).Single());
            Assert.AreEqual(Marco, round.EventsOf("ricerca").Single(e => e.Type == RoundEventType.Replied).Assign["scheda"],
                "la scelta è nel registro: il computer di Marco la legge e fa partire la sua scheda");

            // Il registro sta sul suo ramo, pubblicato; il ramo della persona non lo vede.
            Assert.IsFalse(Directory.Exists(Path.Combine(path, ".mde", "giri")), "niente registro nella copia della persona");
            StringAssert.Contains(Git(path, "ls-tree", "-r", "--name-only", "origin/mde/giri"), "/ricerca.json");
            Assert.AreEqual("", Git(path, "status", "--porcelain", "--", ".mde").Trim());
        }

        /// <summary>17/12/2026, «il primo disponibile»: senza scelta lo step è di tutti, chi lo avvia per primo lo prende.</summary>
        [TestMethod]
        public async Task Give_an_unchosen_step_to_the_first_who_starts_it()
        {
            using var ctx = new AgentCityContext();
            var path = Setup(ctx, "team-primo");
            var (conversation, _) = await Search(ctx, path);
            var (status, body) = await Press(ctx, conversation, null);
            Assert.AreEqual(System.Net.HttpStatusCode.OK, status, body);

            var held = (await ctx.WaitForMessages(m => m.Any(x => x.ToAgent == "tecnico"))).Single(x => x.ToAgent == "tecnico");
            var (_, inbox) = await ctx.GetJson("/api/A2A/mailbox/inbox?projectPath=" + Uri.EscapeDataString(path));
            var entry = inbox.RootElement.GetProperty("toStart").EnumerateArray().Single(t => t.GetProperty("id").GetGuid() == held.Id);
            // 22/12/2026: uno step aperto arrivava senza scheda, quindi senza «Vedi dove sei nel workflow».
            Assert.AreEqual("scheda", entry.GetProperty("sheet").GetProperty("step").GetString(), "la scheda c'è come per uno step di una persona sola");
            var (_, rounds) = await ctx.GetJson("/api/A2A/workflow/rounds?projectPath=" + Uri.EscapeDataString(path));
            var state = rounds.RootElement.GetProperty("rounds")[0].GetProperty("steps").EnumerateArray().Single(x => x.GetProperty("step").GetString() == "scheda");
            Assert.AreEqual("tostart", state.GetProperty("state").GetString(), "aspetta chi lo avvii, non gli step prima");
            var openTo = entry.GetProperty("openTo");
            CollectionAssert.AreEquivalent(new[] { Me, Marco }, openTo.EnumerateArray().Select(o => o.GetProperty("email").GetString()).ToList(), "la posta dice a chi è aperto");
            Assert.AreEqual("Marco", openTo.EnumerateArray().Single(o => o.GetProperty("email").GetString() == Marco).GetProperty("name").GetString());
            var root = Ledger(ctx, path);
            var round = RoundLedger.Load(root, held.WorkflowRound);
            Assert.AreEqual(StepOwners.AnyOne, round.EventsOf("ricerca").Single(e => e.Type == RoundEventType.Replied).Assign["scheda"]);
            Assert.IsFalse(round.EventsOf("scheda").Any(), "finché è aperto il file dello step non lo scrive nessuno");

            var (started, startBody) = await ctx.PostJson($"/api/A2A/mailbox/to-start/{held.Id}/start", "{}");
            Assert.AreEqual(System.Net.HttpStatusCode.OK, started, startBody);
            round = RoundLedger.Load(root, held.WorkflowRound);
            Assert.AreEqual(Me, round.Claims.Single().By, "la mia presa");
            Assert.AreEqual(Me, round.EventsOf("scheda").Single(e => e.Type == RoundEventType.Started).By);
            StringAssert.Contains(Git(path, "ls-tree", "-r", "--name-only", "origin/mde/giri"), "scheda." , "la presa è pubblicata");
        }

        /// <summary>17/12/2026: la finestra di avvio chiede a chi va un primo step con più responsabili.</summary>
        [TestMethod]
        public async Task Let_whoever_starts_the_workflow_choose_who_gets_a_first_step_or_leave_it_to_the_first_available()
        {
            using var ctx = new AgentCityContext();
            var path = Setup(ctx, "team-avvio", capoTeam: true);
            var (_, startable) = await ctx.GetJson("/api/A2A/workflow/startable?projectPath=" + Uri.EscapeDataString(path));
            var choice = startable.RootElement.GetProperty("workflows")[0].GetProperty("choices").EnumerateArray().Single();
            Assert.AreEqual("ricerca", choice.GetProperty("step").GetString());
            CollectionAssert.AreEquivalent(new[] { Me, Marco }, choice.GetProperty("owners").EnumerateArray().Select(o => o.GetProperty("email").GetString()).ToList());

            // A Marco: il registro lo dice, e sul mio computer non parte niente.
            var (status, body) = await ctx.PostJson("/api/A2A/workflow/start", System.Text.Json.JsonSerializer.Serialize(new
            {
                projectPath = path, workflow = "workflow.md", values = new { }, assign = new System.Collections.Generic.Dictionary<string, string> { ["ricerca"] = Marco },
            }));
            Assert.AreEqual(System.Net.HttpStatusCode.OK, status, body);
            var roundId = System.Text.Json.JsonDocument.Parse(body).RootElement.GetProperty("round").GetString();
            var assigned = RoundLedger.Load(Ledger(ctx, path), roundId).EventsOf("ricerca").Single();
            Assert.AreEqual(RoundEventType.Assigned, assigned.Type);
            Assert.AreEqual(Marco, assigned.Owner);
            await Task.Delay(1500);
            Assert.IsFalse(ctx.Messages().Any(m => m.ToAgent == "capo" && m.WorkflowRound == roundId), "è di Marco");

            // Una persona che non ne risponde: si dice.
            var (bad, badBody) = await ctx.PostJson("/api/A2A/workflow/start", System.Text.Json.JsonSerializer.Serialize(new
            {
                projectPath = path, workflow = "workflow.md", values = new { }, assign = new System.Collections.Generic.Dictionary<string, string> { ["ricerca"] = "paolo@test.local" },
            }));
            Assert.AreEqual(System.Net.HttpStatusCode.BadRequest, bad, badBody);
            StringAssert.Contains(badBody, "does not answer for agent 'capo'");

            // Il primo disponibile: nella mia posta, da avviare, e nel registro ancora niente.
            var (any, anyBody) = await ctx.PostJson("/api/A2A/workflow/start", System.Text.Json.JsonSerializer.Serialize(new
            {
                projectPath = path, workflow = "workflow.md", values = new { }, assign = new System.Collections.Generic.Dictionary<string, string> { ["ricerca"] = StepOwners.AnyOne },
            }));
            Assert.AreEqual(System.Net.HttpStatusCode.OK, any, anyBody);
            var open = System.Text.Json.JsonDocument.Parse(anyBody).RootElement.GetProperty("round").GetString();
            var held = (await ctx.WaitForMessages(m => m.Any(x => x.ToAgent == "capo" && x.WorkflowRound == open))).Single(x => x.ToAgent == "capo" && x.WorkflowRound == open);
            Assert.AreEqual(AgentMessage.DeferredReasonEnum.AwaitingOwner, held.DeferredReason);
            Assert.IsFalse(RoundLedger.Load(Ledger(ctx, path), open).EventsOf("ricerca").Any());
        }

        /// <summary>Una presa da un'altra copia di origin: Marco la scrive e la pubblica (il mio registro non la ha ancora).</summary>
        private static void ClaimFromAnotherComputer(string root, string roundId, string step, string by)
        {
            var other = Path.Combine(Path.GetTempPath(), "mde-altro-" + Guid.NewGuid().ToString("N")[..8]);
            Git(Path.GetTempPath(), "clone", "--quiet", "--branch", "mde/giri", Git(root, "remote", "get-url", "origin").Trim(), other);
            try
            {
                Git(other, "config", "user.email", by);
                Git(other, "config", "user.name", "Altro");
                RoundLedger.Claim(other, roundId, new RoundClaim { Step = step, By = by, At = DateTime.UtcNow });
                Git(other, "add", "-A");
                Git(other, "commit", "--quiet", "-m", "presa di " + by);
                Git(other, "push", "--quiet", "origin", "mde/giri");
            }
            finally { try { Directory.Delete(other, true); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
        }

        /// <summary>
        /// Revisione del 17/12: la presa di Marco è già arrivata nel mio registro, la mia richiesta non è ancora stata ritirata.
        /// «Avvia» non deve far partire l'agente anche qui.
        /// </summary>
        [TestMethod]
        public async Task Refuse_to_start_an_open_step_already_taken_by_a_colleague()
        {
            using var ctx = new AgentCityContext();
            var path = Setup(ctx, "team-gia-preso");
            var (conversation, _) = await Search(ctx, path);
            var (status, body) = await Press(ctx, conversation, null);
            Assert.AreEqual(System.Net.HttpStatusCode.OK, status, body);
            var held = (await ctx.WaitForMessages(m => m.Any(x => x.ToAgent == "tecnico"))).Single(x => x.ToAgent == "tecnico");
            var root = Ledger(ctx, path);
            ClaimFromAnotherComputer(root, held.WorkflowRound, "scheda", Marco);
            Git(root, "pull", "--quiet", "--rebase", "origin", "mde/giri");
            Assert.AreEqual(Marco, RoundLedger.Load(root, held.WorkflowRound).Claims.Single().By, "la presa di Marco è arrivata");
            Assert.AreEqual(AgentMessage.StateEnum.Pending, ctx.Messages().Single(m => m.Id == held.Id).State, "la mia richiesta è ancora lì");

            var (late, lateBody) = await ctx.PostJson($"/api/A2A/mailbox/to-start/{held.Id}/start", "{}");
            Assert.AreEqual(System.Net.HttpStatusCode.Conflict, late, lateBody);
            StringAssert.Contains(lateBody, "already claimed by " + Marco);
            var taken = System.Text.Json.JsonDocument.Parse(lateBody).RootElement.GetProperty("taken");
            Assert.AreEqual(Marco, taken.GetProperty("by").GetString());
            Assert.AreEqual("Marco", taken.GetProperty("name").GetString());
            Assert.AreEqual(System.Text.Json.JsonValueKind.String, taken.GetProperty("at").ValueKind, "l'ora della sua presa");
            Assert.IsFalse(RoundLedger.Load(root, held.WorkflowRound).EventsOf("scheda").Any(), "nessun «avviato» mio");
            Assert.AreEqual(1, RoundLedger.Load(root, held.WorkflowRound).Claims.Count, "nessuna presa mia");
            StringAssert.Contains(ctx.Messages().Single(m => m.Id == held.Id).Error, "claimed by " + Marco);
        }

        /// <summary>Revisione del 17/12: la presa è già mia da un tentativo di prima; «Non lo avvio» va comunque nel registro.</summary>
        [TestMethod]
        public async Task Write_the_decline_of_an_open_step_already_claimed_by_me()
        {
            using var ctx = new AgentCityContext();
            var path = Setup(ctx, "team-rifiuto");
            var (conversation, _) = await Search(ctx, path);
            var (status, body) = await Press(ctx, conversation, null);
            Assert.AreEqual(System.Net.HttpStatusCode.OK, status, body);
            var held = (await ctx.WaitForMessages(m => m.Any(x => x.ToAgent == "tecnico"))).Single(x => x.ToAgent == "tecnico");
            var root = Ledger(ctx, path);
            ClaimFromAnotherComputer(root, held.WorkflowRound, "scheda", Me);   // la mia presa di prima, pubblicata
            Git(root, "pull", "--quiet", "--rebase", "origin", "mde/giri");

            var (declined, declinedBody) = await ctx.PostJson($"/api/A2A/mailbox/to-start/{held.Id}/decline", "{\"reason\":\"non è il mio bando\"}");
            Assert.AreEqual(System.Net.HttpStatusCode.OK, declined, declinedBody);
            var ev = RoundLedger.Load(root, held.WorkflowRound).EventsOf("scheda").Single();
            Assert.AreEqual(RoundEventType.Declined, ev.Type);
            Assert.AreEqual(Me, ev.By);
        }

        /// <summary>
        /// Revisione del 17/12: una presa rimasta locale (push fallito) non vale. Intanto Marco prende lo step su origin: al
        /// secondo «Avvia» vince lui, e qui l'agente non parte.
        /// </summary>
        [TestMethod]
        public async Task Not_count_a_claim_that_never_reached_origin()
        {
            using var ctx = new AgentCityContext();
            var path = Setup(ctx, "team-offline");
            var (conversation, _) = await Search(ctx, path);
            var (status, body) = await Press(ctx, conversation, null);
            Assert.AreEqual(System.Net.HttpStatusCode.OK, status, body);
            var held = (await ctx.WaitForMessages(m => m.Any(x => x.ToAgent == "tecnico"))).Single(x => x.ToAgent == "tecnico");
            var root = Ledger(ctx, path);
            var origin = Git(root, "remote", "get-url", "origin").Trim();

            Git(path, "remote", "set-url", "origin", origin + "-non-raggiungibile");
            var (offline, offlineBody) = await ctx.PostJson($"/api/A2A/mailbox/to-start/{held.Id}/start", "{}");
            Git(path, "remote", "set-url", "origin", origin);
            Assert.AreEqual(System.Net.HttpStatusCode.Conflict, offline, offlineBody);
            Assert.IsTrue(System.Text.Json.JsonDocument.Parse(offlineBody).RootElement.GetProperty("offline").GetBoolean(), offlineBody);
            Assert.AreEqual(Me, RoundLedger.Load(root, held.WorkflowRound).Claims.Single().By, "la mia presa è rimasta scritta qui");

            ClaimFromAnotherComputer(root, held.WorkflowRound, "scheda", Marco);
            var (late, lateBody) = await ctx.PostJson($"/api/A2A/mailbox/to-start/{held.Id}/start", "{}");
            Assert.AreEqual(System.Net.HttpStatusCode.Conflict, late, lateBody);
            StringAssert.Contains(lateBody, "already claimed by " + Marco);
            Assert.IsFalse(RoundLedger.Load(root, held.WorkflowRound).EventsOf("scheda").Any(), "qui non è partito niente");
        }

        /// <summary>Revisione del 17/12: «Esegui ora» nella coda dell'agente non avvia uno step di un workflow.</summary>
        [TestMethod]
        public async Task Refuse_to_force_a_workflow_step_from_the_agent_queue()
        {
            using var ctx = new AgentCityContext();
            var path = Setup(ctx, "team-forza");
            var (conversation, _) = await Search(ctx, path);
            var (status, body) = await Press(ctx, conversation, null);
            Assert.AreEqual(System.Net.HttpStatusCode.OK, status, body);
            var held = (await ctx.WaitForMessages(m => m.Any(x => x.ToAgent == "tecnico"))).Single(x => x.ToAgent == "tecnico");

            var (_, queue) = await ctx.GetJson("/api/A2A/agents/tecnico/queue?projectPath=" + Uri.EscapeDataString(path));
            var item = queue.RootElement.GetProperty("messages").EnumerateArray().Single(m => m.GetProperty("id").GetGuid() == held.Id);
            Assert.IsTrue(item.GetProperty("workflowStep").GetBoolean(), "la coda dice che parte dalla posta");
            var (forced, forcedBody) = await ctx.PostJson($"/api/A2A/agents/queue/{held.Id}/force", "{}");
            Assert.AreEqual(System.Net.HttpStatusCode.Conflict, forced, forcedBody);
            var still = ctx.Messages().Single(m => m.Id == held.Id);
            Assert.AreEqual(AgentMessage.DeferredReasonEnum.AwaitingOwner, still.DeferredReason, "resta da avviare");
            Assert.IsNull(still.ForcedAt);
        }

        [TestMethod]
        public async Task Withdraw_an_unchosen_step_that_a_colleague_took_first()
        {
            using var ctx = new AgentCityContext();
            var path = Setup(ctx, "team-preso");
            var (conversation, _) = await Search(ctx, path);
            var (status, body) = await Press(ctx, conversation, null);
            Assert.AreEqual(System.Net.HttpStatusCode.OK, status, body);
            var held = (await ctx.WaitForMessages(m => m.Any(x => x.ToAgent == "tecnico"))).Single(x => x.ToAgent == "tecnico");

            // Marco lo prende per primo dal suo computer: la sua presa arriva su origin, il mio registro non la ha ancora.
            var root = Ledger(ctx, path);
            var marco = Path.Combine(Path.GetTempPath(), "mde-marco-" + Guid.NewGuid().ToString("N")[..8]);
            Git(Path.GetTempPath(), "clone", "--quiet", "--branch", "mde/giri", Git(root, "remote", "get-url", "origin").Trim(), marco);
            try
            {
                Git(marco, "config", "user.email", Marco);
                Git(marco, "config", "user.name", "Marco");
                RoundLedger.Claim(marco, held.WorkflowRound, new RoundClaim { Step = "scheda", By = Marco, At = DateTime.UtcNow });
                Git(marco, "add", "-A");
                Git(marco, "commit", "--quiet", "-m", "presa di Marco");
                Git(marco, "push", "--quiet", "origin", "mde/giri");
            }
            finally { try { Directory.Delete(marco, true); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
            Assert.IsFalse(RoundLedger.Load(root, held.WorkflowRound).Claims.Any(), "qui la presa di Marco non è ancora arrivata");

            var (late, lateBody) = await ctx.PostJson($"/api/A2A/mailbox/to-start/{held.Id}/start", "{}");
            Assert.AreEqual(System.Net.HttpStatusCode.Conflict, late, lateBody);
            StringAssert.Contains(lateBody, "already claimed by " + Marco);
            var gone = ctx.Messages().Single(m => m.Id == held.Id);
            Assert.AreEqual(AgentMessage.StateEnum.Failed, gone.State, "esce dalla mia posta");
            StringAssert.Contains(gone.Error, "claimed by " + Marco);
            var round = RoundLedger.Load(root, held.WorkflowRound);
            Assert.IsFalse(round.EventsOf("scheda").Any(), "non è partito niente qui");
            Assert.AreEqual(2, round.Claims.Count, "le due prese restano scritte: vince la prima della storia");
        }

        [TestMethod]
        public async Task Pass_a_held_step_to_a_colleague_of_the_team_and_take_one_passed_to_me()
        {
            using var ctx = new AgentCityContext();
            var path = Setup(ctx, "team-passa");
            var (conversation, _) = await Search(ctx, path);
            var (status, body) = await Press(ctx, conversation, Me);
            Assert.AreEqual(System.Net.HttpStatusCode.OK, status, body);
            var held = (await ctx.WaitForMessages(m => m.Any(x => x.ToAgent == "tecnico"))).Single(x => x.ToAgent == "tecnico");

            var (_, inbox) = await ctx.GetJson("/api/A2A/mailbox/inbox?projectPath=" + Uri.EscapeDataString(path));
            Assert.AreEqual(Marco, inbox.RootElement.GetProperty("toStart")[0].GetProperty("passTo")[0].GetProperty("email").GetString());

            var (stranger, _) = await ctx.PostJson($"/api/A2A/mailbox/to-start/{held.Id}/pass", "{\"to\":\"paolo@test.local\"}");
            Assert.AreEqual(System.Net.HttpStatusCode.Conflict, stranger, "si passa solo a chi risponde dello stesso agente");

            var (passed, passBody) = await ctx.PostJson($"/api/A2A/mailbox/to-start/{held.Id}/pass", $"{{\"to\":\"{Marco}\",\"note\":\"vado in ferie\"}}");
            Assert.AreEqual(System.Net.HttpStatusCode.OK, passed, passBody);
            var gone = ctx.Messages().Single(m => m.Id == held.Id);
            Assert.AreEqual(AgentMessage.StateEnum.Failed, gone.State, "esce dalla mia posta");
            StringAssert.Contains(gone.Error, Marco);
            var (late, _) = await ctx.PostJson($"/api/A2A/mailbox/to-start/{held.Id}/start", "{}");
            Assert.AreEqual(System.Net.HttpStatusCode.Conflict, late);
            var assigned = RoundLedger.Load(Ledger(ctx, path), held.WorkflowRound).EventsOf("scheda").Last();
            Assert.AreEqual(RoundEventType.Assigned, assigned.Type);
            Assert.AreEqual(Marco, assigned.Owner);
            Assert.AreEqual("vado in ferie", assigned.Note);

            // Marco me lo ripassa dal suo computer: il suo evento arriva nel registro, e la ripresa me lo rimette in posta.
            RoundLedger.Append(Ledger(ctx, path), held.WorkflowRound, "scheda", "tecnico", new RoundEvent
            {
                Type = RoundEventType.Assigned, At = DateTime.UtcNow, By = Marco, Owner = Me, Note = "rientrato tu",
            });
            ctx.Factory.Services.GetRequiredService<IAgentWorkflowExecutor>().Reconcile(path);
            var back = ctx.Messages().Where(m => m.ToAgent == "tecnico" && m.State == AgentMessage.StateEnum.Pending).ToList();
            Assert.AreEqual(1, back.Count, "il «da avviare» torna da me, una volta sola");
            StringAssert.Contains(back[0].Body, "Scrivi la scheda tecnica sul bando NC-1.", "con lo stesso incarico");
        }

        [TestMethod]
        public async Task Let_the_colleague_who_receives_the_step_approve_what_was_delivered_on_the_other_computer()
        {
            using var ctx = new AgentCityContext();
            var path = Setup(ctx, "team-approva", produces: true);

            // Il tecnico di Marco ha consegnato dal suo computer: il suo ramo è su origin; poi Marco passa la scheda a me.
            const string branch = "agent/marco/tecnico/2027-03-08-scheda";
            Git(path, "checkout", "-q", "-b", "consegna");
            File.WriteAllText(Path.Combine(path, "schede", "tecnica.md"), "# Scheda tecnica\n");
            Git(path, "add", "-A");
            Git(path, "commit", "-m", "la scheda del tecnico");
            Git(path, "push", "--quiet", "origin", "consegna:" + branch);
            Git(path, "checkout", "-q", "main");
            Git(path, "branch", "-D", "consegna");

            var ledger = Ledger(ctx, path);
            var json = WorkflowDocument.JsonPathOf(path, "workflow.md");
            var now = DateTime.UtcNow.AddMinutes(-30);
            var id = RoundLedger.NewRoundId(json, now);
            var run = Guid.NewGuid().ToString("N");
            RoundLedger.Open(ledger, new RoundHeader { Id = id, Workflow = json, StartedAt = now, StartedBy = Me });
            RoundLedger.Append(ledger, id, "ricerca", "capo", new RoundEvent { Type = RoundEventType.Started, At = now, By = Me });
            RoundLedger.Append(ledger, id, "ricerca", "capo", new RoundEvent { Type = RoundEventType.Done, At = now, By = Me });
            RoundLedger.Append(ledger, id, "ricerca", "capo", new RoundEvent
            {
                Type = RoundEventType.Replied, At = now, By = Me, Reply = "avvia-giro",
                Values = new() { ["codice"] = "NC-1" }, Assign = new() { ["scheda"] = Marco },
            });
            RoundLedger.Append(ledger, id, "scheda", "tecnico", new RoundEvent { Type = RoundEventType.Started, At = now, By = Marco, Run = run });
            RoundLedger.Append(ledger, id, "scheda", "tecnico", new RoundEvent { Type = RoundEventType.Delivered, At = now, By = Marco, Run = run, Branch = branch, Files = new() { "schede/tecnica.md" } });
            RoundLedger.Append(ledger, id, "scheda", "tecnico", new RoundEvent { Type = RoundEventType.Assigned, At = now, By = Marco, Owner = Me, Note = "ferie" });

            ctx.Factory.Services.GetRequiredService<IAgentWorkflowExecutor>().Reconcile(path);

            var (_, list) = await ctx.GetJson("/api/AgentReview/requests?projectPath=" + Uri.EscapeDataString(path));
            var request = list.RootElement.GetProperty("requests").EnumerateArray().Single();
            Assert.AreEqual("tecnico", request.GetProperty("agentName").GetString());
            var headSha = request.GetProperty("headSha").GetString();
            var (status, body) = await ctx.PostJson($"/api/AgentReview/requests/{request.GetProperty("id").GetString()}/approve",
                "{\"nobody\":true,\"commit\":\"" + headSha + "\"}");
            Assert.AreEqual(System.Net.HttpStatusCode.OK, status, body);

            Git(path, "fetch", "--quiet", "origin");
            StringAssert.Contains(Git(path, "show", "origin/main:schede/tecnica.md"), "# Scheda tecnica", "il lavoro fatto da Marco è entrato");
            var approved = RoundLedger.Load(ledger, id).EventsOf("scheda").Last();
            Assert.AreEqual(RoundEventType.Approved, approved.Type);
            Assert.AreEqual(Me, approved.By);
            Assert.AreEqual(headSha, approved.Commit, "il registro dice quale versione è stata approvata");
            Assert.AreEqual(Git(path, "rev-parse", "origin/main").Trim(), approved.Merge, "e in quale commit di main è entrata");
            StringAssert.Contains(Git(path, "log", "-1", "--format=%s", "origin/mde/giri"), "approvato",
                "il registro si pubblica anche dopo che l'approvazione ha fatto avanzare main su origin");
        }

        private static string Git(string cwd, params string[] args)
        {
            var r = GitCli.Run(cwd, args);
            if (r.Code != 0) throw new InvalidOperationException($"git {string.Join(" ", args)}: {r.Err}");
            return r.Out;
        }
    }
}
