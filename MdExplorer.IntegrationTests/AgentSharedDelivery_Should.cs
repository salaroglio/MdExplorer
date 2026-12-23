using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Text.Json;
using System.Threading.Tasks;
using Ad.Tools.Dal.Extensions;
using MdExplorer.Abstractions.DB;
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
    /// Le consegne degli agenti lanciati a mano, fra computer diversi (sprint 2026-12-23): cloni dello stesso origin, in un
    /// progetto senza workflow. Bruno lancia; Anna ha lo stesso ruolo e decide con il proprio nome; Carla non ha un ruolo.
    /// </summary>
    [TestClass]
    public class AgentSharedDelivery_Should
    {
        private const string Bruno = "bruno@test.local", Anna = "anna@test.local", Carla = "carla@test.local";
        private const string Branch = "agent/main/worker";

        private static (int Code, string Out) Try(string cwd, params string[] args)
        {
            var r = GitCli.Run(cwd, new[] { "-c", "user.name=Prova", "-c", "commit.gpgsign=false" }.Concat(args).ToArray());
            return (r.Code, r.Out.Trim() + r.Err.Trim());
        }

        private static string Git(string cwd, params string[] args)
        {
            var r = Try(cwd, args);
            Assert.AreEqual(0, r.Code, string.Join(" ", args) + ": " + r.Out);
            return r.Out;
        }

        private sealed class Team : IDisposable
        {
            public AgentCityContext Ctx = new();
            public string B, A, C, Origin;
            public IAgentDeliveryShare Share => Ctx.Factory.Services.GetRequiredService<IAgentDeliveryShare>();
            public IAgentMergeRequestService Requests => Ctx.Factory.Services.GetRequiredService<IAgentMergeRequestService>();

            public Team(string name, string owners = Bruno + "," + Anna)
            {
                B = Ctx.SeedProject(name + "-b").Path;
                Origin = Path.Combine(Ctx.Factory.DataDir, "origins", name + ".git");
                Directory.CreateDirectory(Origin);
                Git(Origin, "init", "-q", "--bare", "-b", "main");
                Ctx.SetGitEmail(B, Bruno);
                Ctx.Factory.Services.GetRequiredService<IProjectMetadataService>().SetAgentCity(B, new AgentCityConfig { Enabled = true, OwnershipDoc = "ownership.md" });
                Ctx.WriteLlmCitizen(B, "worker", "Lavoratore", new[] { "user" });
                File.WriteAllText(Path.Combine(B, "ownership.md"), "---\nmde_type: ownership\n---\n# Responsabilità\n\n| Responsabile | Git Email | Ruolo | Agenti |\n| --- | --- | --- | --- |\n"
                    + string.Concat(owners.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(o => $"| {o.Split('@')[0]} | {o} | Capo | worker |\n")));
                if (Try(B, "rev-parse", "--verify", "main").Code != 0) Git(B, "checkout", "-q", "-B", "main");
                Git(B, "add", "-A"); Git(B, "commit", "-q", "-m", "progetto");
                Git(B, "remote", "add", "origin", Origin); Git(B, "push", "-q", "-u", "origin", "HEAD:main");
                A = Clone(name + "-a", Anna); C = Clone(name + "-c", Carla);
            }

            private string Clone(string name, string email)
            {
                var path = Ctx.SeedProject(name).Path;
                Git(Path.GetDirectoryName(path), "clone", "-q", "-b", "main", Origin, path);
                Ctx.SetGitEmail(path, email);
                return path;
            }

            /// <summary>L'agente consegna sul computer di Bruno: il suo ramo su origin e la richiesta nel database.</summary>
            public AgentMergeRequest Deliver(string file, string text)
            {
                var desk = B + "-desk";
                if (!Directory.Exists(desk)) Git(B, "worktree", "add", "-q", "-b", Branch, desk, "main");
                File.WriteAllText(Path.Combine(desk, file), text);
                Git(desk, "add", "-A"); Git(desk, "commit", "-q", "-m", "lavoro");
                Git(desk, "push", "-q", "origin", Branch);
                return Requests.Open(B, "worker", Branch, Branch, Git(desk, "rev-parse", "HEAD"),
                    new[] { new ChangedFile { Change = "added", Path = file } }, Guid.NewGuid().ToString("N"), baseBranch: "main");
            }

            public AgentMergeRequest Last(string path)
            {
                using var scope = Ctx.Factory.Services.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<IUserSettingsDB>();
                db.BeginTransaction();
                var r = db.GetDal<AgentMergeRequest>().GetList().ToList().SingleOrDefault(x => x.ProjectPath == path);
                db.Commit();
                return r;
            }

            public string[] Mail(string path)
            {
                using var scope = Ctx.Factory.Services.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<IUserSettingsDB>();
                db.BeginTransaction();
                var m = db.GetDal<AgentMessage>().GetList().ToList().Where(x => x.ProjectPath == path && x.ToAgent == "user").Select(x => x.Body).ToArray();
                db.Commit();
                return m;
            }

            public async Task<JsonElement[]> Page(string path)
                => (await Ctx.GetJson("/api/AgentReview/requests?projectPath=" + Uri.EscapeDataString(path))).Json.RootElement.GetProperty("requests").EnumerateArray().ToArray();

            public async Task<int> Todo(string path)
                => (await Ctx.GetJson("/api/A2A/mailbox/inbox/count?projectPath=" + Uri.EscapeDataString(path))).Json.RootElement.GetProperty("todo").GetInt32();

            public void Dispose() => Ctx.Dispose();
        }

        [TestMethod]
        public async Task Let_a_colleague_with_the_same_role_approve_and_close_it_for_everyone()
        {
            using var t = new Team("cons-si");
            var mine = t.Deliver("nota.md", "# nota\n");
            await t.Share.SyncAsync(t.B); await t.Share.SyncAsync(t.A); await t.Share.SyncAsync(t.C);

            Assert.IsNull(t.Last(t.C), "chi non ha il ruolo non la riceve");
            var there = (await t.Page(t.A)).Single();
            Assert.AreEqual(Bruno, there.GetProperty("launchedBy").GetString());
            Assert.AreEqual(JsonValueKind.Null, there.GetProperty("cannotDecide").ValueKind);
            Assert.AreEqual("nota.md", there.GetProperty("files")[0].GetProperty("path").GetString());
            Assert.AreEqual(1, await t.Todo(t.A), "aspetta anche Anna");
            await t.Share.SyncAsync(t.A);
            Assert.AreEqual(1, (await t.Page(t.A)).Length, "una volta sola");

            var (st, text) = await t.Ctx.PostJson($"/api/AgentReview/requests/{there.GetProperty("id").GetString()}/approve", JsonSerializer.Serialize(new { commit = mine.HeadSha, nobody = true }));
            Assert.AreEqual(HttpStatusCode.OK, st, text);
            Git(t.C, "fetch", "-q", "origin");
            Assert.AreEqual(0, Try(t.C, "cat-file", "-e", "origin/main:nota.md").Code, "il lavoro è nel ramo di destinazione");
            Assert.AreEqual(Anna, Git(t.C, "log", "-1", "--format=%ae", "origin/main"), "unito con il nome di chi ha deciso");

            // Bruno prova a decidere senza sapere niente: gli si dice chi l'ha già fatto.
            (st, text) = await t.Ctx.PostJson($"/api/AgentReview/requests/{mine.Id}/approve", JsonSerializer.Serialize(new { commit = mine.HeadSha, nobody = true }));
            Assert.AreEqual(HttpStatusCode.Conflict, st, text);
            StringAssert.Contains(text, Anna);
            Assert.AreEqual(AgentMergeRequest.StatusEnum.Merged, t.Last(t.B).Status);
            Assert.AreEqual(Anna, t.Last(t.B).DecidedBy);
            Assert.AreEqual(1, t.Mail(t.B).Count(m => m.Contains(Anna)), "chi l'ha lanciata lo sa");
            Assert.AreEqual(0, await t.Todo(t.B));
        }

        [TestMethod]
        public async Task Open_again_for_everyone_when_the_agent_delivers_after_a_rejection()
        {
            using var t = new Team("cons-no");
            t.Deliver("nota.md", "# nota\n");
            await t.Share.SyncAsync(t.B); await t.Share.SyncAsync(t.A);
            var (st, text) = await t.Ctx.PostJson($"/api/AgentReview/requests/{t.Last(t.A).Id}/reject", "{\"note\":\"manca il capitolo 2\"}");
            Assert.AreEqual(HttpStatusCode.OK, st, text);
            await t.Share.SyncAsync(t.B);
            Assert.AreEqual(AgentMergeRequest.StatusEnum.Rejected, t.Last(t.B).Status);
            Assert.AreEqual("manca il capitolo 2", t.Last(t.B).Note);
            Assert.IsTrue(t.Mail(t.B).Any(m => m.Contains("manca il capitolo 2")));

            var again = t.Deliver("nota.md", "# nota\n\n## Capitolo 2\n");
            await t.Share.SyncAsync(t.B); await t.Share.SyncAsync(t.A);
            Assert.AreEqual(AgentMergeRequest.StatusEnum.Pending, t.Last(t.A).Status);
            Assert.AreEqual(again.HeadSha, t.Last(t.A).HeadSha);
            Assert.AreEqual(Bruno, t.Last(t.A).LaunchedBy);
        }

        [TestMethod]
        public async Task Close_a_delivery_merged_outside_MdExplorer()
        {
            using var t = new Team("cons-pr");
            t.Deliver("nota.md", "# nota\n");
            await t.Share.SyncAsync(t.B); await t.Share.SyncAsync(t.A);
            Git(t.C, "fetch", "-q", "origin");
            Git(t.C, "merge", "-q", "--no-ff", "-m", "pull request", "origin/" + Branch);
            Git(t.C, "push", "-q", "origin", "main");
            foreach (var p in new[] { t.B, t.A })
            {
                Git(p, "fetch", "-q", "origin");
                await t.Share.SyncAsync(p);
                Assert.AreEqual(AgentMergeRequest.StatusEnum.Merged, t.Last(p).Status, p);
                Assert.IsNull(t.Last(p).DecidedBy, "chi l'ha unita non si sa");
            }
        }

        [TestMethod]
        public async Task Keep_the_approval_when_someone_rejects_at_the_same_time()
        {
            using var t = new Team("cons-insieme");
            var mine = t.Deliver("nota.md", "# nota\n");
            await t.Share.SyncAsync(t.B); await t.Share.SyncAsync(t.A);
            Assert.AreEqual(AgentMergeRequest.StatusEnum.Merged, (await t.Requests.ApproveAsync(t.Last(t.A).Id, mine.HeadSha)).Status);
            t.Requests.Reject(mine.Id, "non va");   // Bruno non ha ancora visto l'autorizzazione
            await t.Share.SyncAsync(t.B); await t.Share.SyncAsync(t.A);
            Assert.AreEqual(AgentMergeRequest.StatusEnum.Merged, t.Last(t.B).Status, "il lavoro è già nel ramo di destinazione");
            Assert.AreEqual(AgentMergeRequest.StatusEnum.Merged, t.Last(t.A).Status);
            Assert.AreEqual(1, t.Mail(t.B).Count(m => m.Contains(Anna)), "e lo si dice a chi l'aveva rifiutata");
        }

        [TestMethod]
        public async Task Refuse_the_decision_of_who_launched_it_without_the_role()
        {
            using var t = new Team("cons-ruolo", owners: Anna);
            var mine = t.Deliver("nota.md", "# nota\n");
            StringAssert.Contains((await t.Page(t.B)).Single().GetProperty("cannotDecide").GetString(), Anna);
            Assert.AreEqual(0, await t.Todo(t.B));
            var (st, text) = await t.Ctx.PostJson($"/api/AgentReview/requests/{mine.Id}/approve", JsonSerializer.Serialize(new { commit = mine.HeadSha, nobody = true }));
            Assert.AreEqual(HttpStatusCode.UnprocessableEntity, st, text);
            StringAssert.Contains(text, Anna);
            Assert.AreEqual(AgentMergeRequest.StatusEnum.Pending, t.Last(t.B).Status);
        }

        [TestMethod]
        public async Task Publish_later_what_could_not_leave_and_never_create_an_empty_log()
        {
            using var t = new Team("cons-rete");
            await t.Share.SyncAsync(t.C);
            Assert.AreNotEqual(0, Try(t.C, "rev-parse", "--verify", "refs/heads/mde/giri").Code, "senza consegne il registro non nasce");

            t.Deliver("nota.md", "# nota\n");
            Directory.Move(t.Origin, t.Origin + ".via");
            await t.Share.SyncAsync(t.B);
            Directory.Move(t.Origin + ".via", t.Origin);
            await t.Share.SyncAsync(t.B); await t.Share.SyncAsync(t.A);
            Assert.AreEqual(AgentMergeRequest.StatusEnum.Pending, t.Last(t.A)?.Status);

            // Anche una decisione presa senza rete arriva dopo.
            Directory.Move(t.Origin, t.Origin + ".via");
            t.Requests.Reject(t.Last(t.A).Id, "rivedi");
            Directory.Move(t.Origin + ".via", t.Origin);
            await t.Share.SyncAsync(t.A); await t.Share.SyncAsync(t.B);
            Assert.AreEqual("rivedi", t.Last(t.B).Note);
            Assert.AreEqual(Anna, t.Last(t.B).DecidedBy);
        }
    }
}
