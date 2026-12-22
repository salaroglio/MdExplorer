using System;
using System.IO;
using System.Linq;
using MdExplorer.Features.Agents.Workflow.Scheduler;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MdExplorer.Features.Tests.Agents
{
    /// <summary>Messaggi e archivio nel registro dei giri (sprint 2026-12-22): i file, e quando un giro archiviato torna in posta.</summary>
    [TestClass]
    public class RoundArchive_Should
    {
        private const string Id = "2026-12-22-prova-abc123";
        private string _root;

        [TestInitialize]
        public void Open()
        {
            _root = Path.Combine(Path.GetTempPath(), "mde-archivio-" + Guid.NewGuid().ToString("N"));
            var folder = RoundLedger.RoundFolder(_root, Id);
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "giro.json"),
                "{\"mde_round\":1,\"id\":\"" + Id + "\",\"workflow\":\"w.md\",\"started_at\":\"2026-12-22T08:00:00Z\",\"started_by\":\"io@test.local\"}");
            Step(1);
        }

        [TestCleanup]
        public void Close() => Directory.Delete(_root, true);

        private void Step(int events) => File.WriteAllText(Path.Combine(RoundLedger.RoundFolder(_root, Id), "review.json"),
            "{\"mde_round_step\":1,\"step\":\"review\",\"events\":[" + string.Join(",", Enumerable.Range(1, events)
                .Select(i => "{\"type\":\"started\",\"at\":\"2026-12-22T0" + (7 + i) + ":00:00Z\",\"attempt\":" + i + "}")) + "]}");

        private RoundState Load() => RoundLedger.Load(_root, Id);

        [TestMethod]
        public void Bring_an_archived_round_back_when_it_restarts()
        {
            Assert.IsNull(Load().ArchivedBy);
            RoundLedger.Archive(_root, Id, "io@test.local", true, new DateTime(2026, 12, 22, 23, 0, 0, DateTimeKind.Utc));
            Assert.AreEqual("io@test.local", Load().ArchivedBy.By);

            Step(2);   // un evento nuovo, con un'ora più vecchia dell'archiviazione: gli orologi non contano
            Assert.IsNull(Load().ArchivedBy, "il giro è ripartito");
        }

        [TestMethod]
        public void Let_the_last_gesture_win_even_with_a_clock_that_is_behind()
        {
            var noon = new DateTime(2026, 12, 22, 12, 0, 0, DateTimeKind.Utc);
            RoundLedger.Archive(_root, Id, "io@test.local", true, noon);
            RoundLedger.Archive(_root, Id, "anna@test.local", false, noon.AddHours(-3));
            Assert.IsNull(Load().ArchivedBy, "riportato in posta");
            RoundLedger.Archive(_root, Id, "anna@test.local", true, noon.AddHours(-2));
            Assert.AreEqual("anna@test.local", Load().ArchivedBy.By);
            Assert.AreEqual(3, Load().Archivings.Count, "ogni gesto è un file suo");
        }

        [TestMethod]
        public void Keep_a_very_long_message_whole()
        {
            var body = string.Concat(Enumerable.Repeat("il requisito è contraddittorio\n", 10000)) + "FINE";
            var message = new RoundMessage { Id = Guid.NewGuid(), At = DateTime.UtcNow, Step = "review", Agent = "capo", Body = body };
            Assert.IsTrue(message.IsLong);
            RoundLedger.AddMessage(_root, Id, message);
            RoundLedger.AddMessage(_root, Id, message);
            Assert.AreEqual(body, RoundLedger.Messages(_root, Id).Single().Body);
            Assert.IsNotNull(Load(), "il giro si legge come prima");
        }
    }
}
