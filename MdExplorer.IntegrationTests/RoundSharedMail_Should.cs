using Ad.Tools.Dal.Extensions;
using System.Collections.Generic;
using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Text.Json;
using System.Threading.Tasks;
using MdExplorer.Abstractions.DB;
using MdExplorer.Abstractions.Entities.UserDB;
using MdExplorer.IntegrationTests.Infrastructure;
using MdExplorer.Services;
using MdExplorer.Services.AgentRun;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MdExplorer.IntegrationTests
{
    /// <summary>
    /// Messaggi e archivio dei giri tra due computer (sprint 2026-12-22): due cloni dello stesso origin. Ciò che l'agente scrive
    /// sul primo si legge intero sul secondo; chi archivia lo fa per tutti, e chi non ha un ruolo nel giro non può.
    /// </summary>
    [TestClass]
    public class RoundSharedMail_Should
    {
        private const string Workflow = @"{
  ""mde_workflow"": 4, ""title"": ""Prova"",
  ""steps"": [
    { ""id"": ""incarica"", ""agent"": ""capo"", ""trigger"": { ""launch"": true } },
    { ""id"": ""scheda"", ""agent"": ""tecnico"", ""title"": ""Scheda"", ""trigger"": { ""after"": [""incarica""] }, ""brief"": ""Scrivi."" }
  ]
}";

        private static string Git(string cwd, params string[] args)
        {
            var psi = new System.Diagnostics.ProcessStartInfo("git") { WorkingDirectory = cwd, RedirectStandardOutput = true, RedirectStandardError = true };
            foreach (var x in new[] { "-c", "user.name=Io", "-c", "commit.gpgsign=false" }.Concat(args)) psi.ArgumentList.Add(x);
            using var p = System.Diagnostics.Process.Start(psi);
            var err = p.StandardError.ReadToEndAsync();
            var o = p.StandardOutput.ReadToEnd(); p.WaitForExit();
            Assert.AreEqual(0, p.ExitCode, string.Join(" ", args) + ": " + err.Result);
            return o.Trim();
        }

        private static string Q(string path) => "?projectPath=" + Uri.EscapeDataString(path);

        /// <summary>L'agente scrive alla persona; la sua scheda dichiara risposte, e qui dice che non ce n'è da scegliere.</summary>
        private static async Task<(HttpStatusCode Status, string Body)> Send(AgentCityContext ctx, string token, string message)
        {
            using var req = new System.Net.Http.HttpRequestMessage(System.Net.Http.HttpMethod.Post, "/api/A2A/messages/send")
            {
                Content = new System.Net.Http.StringContent(JsonSerializer.Serialize(new { toAgent = "user", message, replies = Array.Empty<object>() }),
                    System.Text.Encoding.UTF8, "application/json"),
            };
            req.Headers.Add("X-MDE-Run-Token", token);
            var resp = await ctx.Client.SendAsync(req);
            return (resp.StatusCode, await resp.Content.ReadAsStringAsync());
        }

        private static async Task<JsonElement> Round(AgentCityContext ctx, string path)
            => (await ctx.GetJson("/api/A2A/workflow/rounds" + Q(path))).Json.RootElement.GetProperty("rounds")[0].Clone();

        private static async Task<int> Mail(AgentCityContext ctx, string path, bool archived = false)
            => (await ctx.GetJson("/api/A2A/mailbox/inbox" + Q(path) + "&includeRead=true&archived=" + archived)).Json.RootElement.GetProperty("messages")
                .EnumerateArray().Count(m => m.GetProperty("fromAgent").GetString() == "capo");

        [TestMethod]
        public async Task Share_the_messages_and_the_archive_between_two_computers()
        {
            using var ctx = new AgentCityContext();
            var (_, mine) = ctx.SeedProject("posta-uno");
            ctx.SetGitEmail(mine, "io@test.local");
            var meta = ctx.Factory.Services.GetRequiredService<IProjectMetadataService>();
            meta.SetAgentCity(mine, new MdExplorer.Service.Models.AgentCityConfig
                { Enabled = true, UseAgentWorktrees = false });
            ctx.WriteLlmCitizen(mine, "capo", "Chi incarica", new[] { "user" }, jobs: AgentCityContext.CapoJobs);
            ctx.WriteLlmCitizen(mine, "tecnico", "Chi scrive", new[] { "user" }, jobs: AgentCityContext.TecnicoJobs(false));
            ctx.IndexAgentFiles(mine);
            ctx.Trust(mine, "capo"); ctx.Trust(mine, "tecnico");
            ctx.OwnAgents(mine, "capo", "tecnico");
            File.WriteAllText(Path.Combine(mine, "workflow.md"), "---\nmde_type: workflow\nworkflow: prova.workflow.json\n---\n# Prova\n");
            File.WriteAllText(Path.Combine(mine, "prova.workflow.json"), Workflow);
            var city = meta.GetAgentCity(mine);
            city.WorkflowDocs = new System.Collections.Generic.List<string> { "workflow.md" };
            meta.SetAgentCity(mine, city);
            var origin = Path.Combine(ctx.Factory.DataDir, "origins", "posta.git");
            Directory.CreateDirectory(origin);
            Git(origin, "init", "-q", "--bare", "-b", "main");
            Git(mine, "remote", "add", "origin", origin);

            // Il capo scrive alla persona un messaggio molto lungo, mentre lavora il suo step.
            var body = string.Concat(Enumerable.Repeat("blocco trovato nella review\n", 1100)) + "FINE";
            (HttpStatusCode Status, string Body) sent = default;
            ctx.Runner.Behavior = async (turn, _) =>
            {
                if (turn.AgentName == "capo") sent = await Send(ctx, turn.Environment["MDE_RUN_TOKEN"], body);
                return "ok";
            };
            var (round, _) = await ctx.StartRound(mine);
            var held = (await ctx.WaitForMessages(m => m.Any(x => x.ToAgent == "tecnico"))).Single(x => x.ToAgent == "tecnico");
            Assert.AreEqual(HttpStatusCode.OK, sent.Status, sent.Body);

            // Il secondo computer: un altro clone, un'altra persona, senza ruolo nel giro.
            var (_, other) = ctx.SeedProject("posta-due");
            Git(Path.GetDirectoryName(other), "clone", "-q", origin, other);
            ctx.SetGitEmail(other, "anna@test.local");
            var workflow = ctx.Factory.Services.GetRequiredService<IAgentWorkflowExecutor>();
            workflow.RefreshLedger(other);
            Assert.AreEqual(0, await Mail(ctx, other), "non è un messaggio nuovo per chi arriva dopo");
            var there = (await ctx.GetJson($"/api/A2A/workflow/rounds/{round}/messages" + Q(other))).Json.RootElement.GetProperty("messages")[0];
            Assert.AreEqual(body, there.GetProperty("body").GetString(), "intero, mai tagliato");
            Assert.AreEqual("incarica", there.GetProperty("step").GetString());
            Assert.IsFalse(there.GetProperty("here").GetBoolean());
            Assert.IsTrue(there.GetProperty("longKb").GetInt32() >= 16, "ma lo si segnala");
            var here = (await ctx.GetJson($"/api/A2A/workflow/rounds/{round}/messages" + Q(mine))).Json.RootElement.GetProperty("messages")[0];
            Assert.IsTrue(here.GetProperty("here").GetBoolean(), "dove è nato è già in posta");

            // Giro fermo. Anna non ha un ruolo: non lo archivia per tutti.
            var (st, text) = await ctx.PostJson($"/api/A2A/mailbox/to-start/{held.Id}/decline", "{\"reason\":\"non adesso\"}");
            Assert.AreEqual(HttpStatusCode.OK, st, text);
            workflow.RefreshLedger(other);
            (st, text) = await ctx.PostJson($"/api/A2A/mailbox/rounds/{round}/archive" + Q(other), "{}");
            Assert.AreEqual(HttpStatusCode.Forbidden, st, text);
            StringAssert.Contains(text, "io@test.local");

            // Un segno di prima, solo di questo computer: vale qui, e «Archivia i giri chiusi» lo porta a tutti.
            using (var scope = ctx.Factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<IUserSettingsDB>();
                db.BeginTransaction();
                db.GetDal<ArchivedRound>().Save(new ArchivedRound { ProjectPath = mine, RoundId = round, ArchivedAt = DateTime.UtcNow });
                db.Commit();
            }
            Assert.IsTrue((await Round(ctx, mine)).GetProperty("archived").GetBoolean());
            Assert.IsFalse((await Round(ctx, other)).GetProperty("archived").GetBoolean());
            (st, text) = await ctx.PostJson("/api/A2A/mailbox/rounds/archive-closed" + Q(mine), "{}");
            Assert.AreEqual(HttpStatusCode.OK, st, text);
            StringAssert.Contains(text, "\"rounds\":1");
            workflow.RefreshLedger(other);
            var seen = await Round(ctx, other);
            Assert.IsTrue(seen.GetProperty("archived").GetBoolean(), "archiviato anche per chi arriva dopo");
            Assert.AreEqual("io@test.local", seen.GetProperty("archivedBy").GetString());
            Assert.AreEqual(0, await Mail(ctx, mine), "i messaggi seguono il giro");
            Assert.AreEqual(1, await Mail(ctx, mine, archived: true));

            // Riportato in posta: torna per tutti, con i messaggi, anche dove c'era il segno di prima.
            (st, text) = await ctx.PostJson($"/api/A2A/mailbox/rounds/{round}/unarchive" + Q(mine), "{}");
            Assert.AreEqual(HttpStatusCode.OK, st, text);
            workflow.RefreshLedger(other);
            Assert.IsFalse((await Round(ctx, other)).GetProperty("archived").GetBoolean());
            Assert.IsFalse((await Round(ctx, mine)).GetProperty("archived").GetBoolean());
            Assert.AreEqual(1, await Mail(ctx, mine));
        }
    }
}
