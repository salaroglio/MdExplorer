using System;
using System.Collections.Generic;
using System.Linq;
using Ad.Tools.Dal.Extensions;
using MdExplorer.Abstractions.DB;
using MdExplorer.Abstractions.Entities.UserDB;
using MdExplorer.IntegrationTests.Infrastructure;
using MdExplorer.Services.AgentRun;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MdExplorer.IntegrationTests
{
    /// <summary>22/12/2026: ciò che un agente scrive alla persona non si cancella più dopo 14 giorni; gli avvisi sì.</summary>
    [TestClass]
    public class MessageRetention_Should
    {
        [TestMethod]
        public void Keep_the_work_and_drop_only_old_notices()
        {
            using var ctx = new AgentCityContext();
            var (_, path) = ctx.SeedProject("retention");
            var now = DateTime.UtcNow;
            var old = now.AddDays(-60);

            AgentMessage Msg(string body, string from, string to, DateTime at, string run = null, string replies = null,
                string state = AgentMessage.StateEnum.Processed) => new AgentMessage
            {
                ConversationId = Guid.NewGuid(), FromAgent = from, ToAgent = to, ProjectPath = path, Body = body, State = state,
                CreatedAt = at, ProcessedAt = state == AgentMessage.StateEnum.Pending ? null : at, RunId = run, Replies = replies,
                // In coda ma non da consegnare adesso: il dispatcher del test non deve prenderlo.
                NextAttemptAt = state == AgentMessage.StateEnum.Pending ? now.AddYears(1) : null,
            };
            var archived = Msg("agente, archiviato", "review", "user", old, run: "r1");
            archived.ReadAt = archived.ArchivedAt = old;

            using var scope = ctx.Factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUserSettingsDB>();
            db.BeginTransaction();
            foreach (var m in new List<AgentMessage>
            {
                archived,
                Msg("agente, mai letto", "review", "user", old, run: "r2"),
                Msg("domanda con pulsanti", "mde", "user", old, replies: "[]"),
                Msg("risposta della persona", "user", "review", old),
                Msg("avviso recente", "review", "user", now.AddDays(-1)),
                Msg("in coda", "a", "b", old, state: AgentMessage.StateEnum.Pending),
                Msg("avviso vecchio", "review", "user", old),
                Msg("tra agenti, vecchio", "a", "b", old, run: "r3"),
                Msg("tra agenti, fallito", "a", "b", old, state: AgentMessage.StateEnum.Failed),
            }) db.GetDal<AgentMessage>().Save(m);
            db.Commit();

            var purged = AgentMessageRetention.Purge(db, now);

            db.BeginTransaction();
            var left = db.GetDal<AgentMessage>().GetList().ToList().Where(m => m.ProjectPath == path).Select(m => m.Body).ToList();
            db.Commit();
            Assert.AreEqual(3, purged);
            CollectionAssert.AreEquivalent(new[]
            {
                "agente, archiviato", "agente, mai letto", "domanda con pulsanti", "risposta della persona", "avviso recente", "in coda",
            }, left);
        }
    }
}
