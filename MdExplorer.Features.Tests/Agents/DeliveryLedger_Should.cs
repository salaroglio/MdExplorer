using System;
using System.IO;
using System.Linq;
using MdExplorer.Features.Agents.Workflow.Scheduler;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MdExplorer.Features.Tests.Agents
{
    /// <summary>Il registro delle consegne degli agenti lanciati a mano (sprint 2026-12-23).</summary>
    [TestClass]
    public class DeliveryLedger_Should
    {
        private string _root;
        [TestInitialize] public void Up() => _root = Directory.CreateTempSubdirectory("mde-consegne-").FullName;
        [TestCleanup] public void Down() => Directory.Delete(_root, true);

        private static DeliveryCard Card(string branch, string commit, int minute) => new()
        {
            Agent = "worker", Branch = branch, Commit = commit, Base = "main", By = "bruno@test.local", At = new DateTime(2026, 12, 23, 10, minute, 0, DateTimeKind.Utc),
        };

        [TestMethod]
        public void Keep_every_delivery_of_a_branch_in_order_in_a_file_of_its_own()
        {
            DeliveryLedger.Add(_root, Card("agent/main/worker", "bbb", 5));
            DeliveryLedger.Add(_root, Card("agent/main/worker", "aaa", 1));
            DeliveryLedger.Add(_root, Card("agent/v1.2/worker", "ccc", 3));   // un punto nel nome del ramo non è un'estensione
            DeliveryLedger.Add(_root, Card("agent/v1.3/worker", "ddd", 3));
            DeliveryLedger.Decide(_root, new DeliveryDecision { Branch = "agent/main/worker", Commit = "aaa", Outcome = DeliveryDecision.Rejected, Note = "no", By = "anna@test.local", At = DateTime.UtcNow });

            var all = DeliveryLedger.LoadAll(_root);
            Assert.AreEqual(3, all.Count);
            var main = all.Single(b => b.Branch == "agent/main/worker");
            CollectionAssert.AreEqual(new[] { "aaa", "bbb" }, main.Cards.Select(c => c.Commit).ToArray());
            Assert.AreEqual("bbb", main.Last.Commit);
            Assert.AreEqual("no", main.Decisions.Single().Note);
        }

        [TestMethod]
        public void Name_the_file_it_cannot_read()
        {
            DeliveryLedger.Add(_root, Card("agent/main/worker", "aaa", 1));
            var file = Directory.GetFiles(_root, "consegna-*.json", SearchOption.AllDirectories).Single();
            File.WriteAllText(file, "{ \"altro\": 1 }");
            StringAssert.Contains(Assert.ThrowsExactly<InvalidDataException>(() => DeliveryLedger.LoadAll(_root)).Message, Path.GetFileName(file));
        }

        [TestMethod]
        public void Refuse_a_card_without_a_commit_and_an_unknown_outcome()
        {
            Assert.ThrowsExactly<ArgumentException>(() => DeliveryLedger.Add(_root, Card("agent/main/worker", null, 1)));
            Assert.ThrowsExactly<ArgumentException>(() => DeliveryLedger.Decide(_root, new DeliveryDecision { Branch = "b", Commit = "c", By = "x", Outcome = "forse" }));
            Assert.AreEqual(0, DeliveryLedger.LoadAll(_root).Count);
        }
    }
}
