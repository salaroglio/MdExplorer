using System;
using System.IO;
using MdExplorer.Features.Agents.Workflow.Scheduler;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MdExplorer.Features.Tests.Agents
{
    /// <summary>
    /// Il registro della parentela dei rami (sprint 2026-12-04-Ramo-Del-Workflow, F1): un file per ramo, un nome di file che
    /// vale su ogni sistema e da cui si torna al ramo, lettura a tolleranza zero.
    /// </summary>
    [TestClass]
    public class BranchLineage_Should
    {
        private string _root;

        [TestInitialize]
        public void Setup() { _root = Path.Combine(Path.GetTempPath(), "rami_" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(_root); }

        [TestCleanup]
        public void Cleanup() { try { Directory.Delete(_root, recursive: true); } catch { /* best effort */ } }

        private static BranchOrigin O(string branch, string from = "develop-2026") => new()
        {
            Branch = branch, From = from, Commit = "0123456789abcdef0123456789abcdef01234567", By = "mario.rossi@example.com",
            At = new DateTime(2026, 12, 4, 10, 0, 0, DateTimeKind.Utc), Kind = BranchKind.TitleBar,
        };

        [TestMethod]
        public void Name_the_file_of_a_branch_so_that_it_is_valid_everywhere_and_never_clashes()
        {
            Assert.AreEqual("feat~2026-12-04-prova.json", BranchLineage.FileName("feat/2026-12-04-prova"));
            Assert.AreEqual("cliente~acme.json", BranchLineage.FileName("cliente/acme"));
            Assert.AreEqual("a%3Cb%22c%7Cd.json", BranchLineage.FileName("a<b\"c|d"), "caratteri che Windows non ammette");
            Assert.AreEqual("caff%C3%A8.json", BranchLineage.FileName("caffè"));
            Assert.AreNotEqual(BranchLineage.FileName("a/b"), BranchLineage.FileName("a~b"), "git non ammette ~, quindi / → ~ non si confonde");
        }

        [TestMethod]
        public void Read_back_what_was_written_and_keep_the_last_birth_of_a_branch()
        {
            BranchLineage.Write(_root, O("feat/uno"));
            BranchLineage.Write(_root, O("cliente/acme", from: null));
            BranchLineage.Write(_root, O("feat/uno", from: "master"));

            var all = BranchLineage.LoadAll(_root);
            Assert.AreEqual(2, all.Count);
            Assert.AreEqual("master", all["feat/uno"].From, "un ramo ricreato con lo stesso nome: conta l'ultima nascita");
            Assert.IsNull(all["cliente/acme"].From, "nato da un commit fuori da ogni ramo");
            Assert.AreEqual(BranchKind.TitleBar, all["cliente/acme"].Kind);
        }

        [TestMethod]
        public void Refuse_an_origin_without_commit_or_with_an_unknown_kind()
        {
            var noCommit = O("x"); noCommit.Commit = null;
            Assert.ThrowsExactly<ArgumentException>(() => BranchLineage.Write(_root, noCommit));
            var odd = O("y"); odd.Kind = "boh";
            Assert.ThrowsExactly<ArgumentException>(() => BranchLineage.Write(_root, odd));
        }

        [TestMethod]
        public void Say_which_file_is_wrong_instead_of_skipping_it()
        {
            var folder = Path.Combine(_root, ".mde", "rami");
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "rotto.json"), "{ non è json");
            var ex = Assert.ThrowsExactly<InvalidOperationException>(() => BranchLineage.LoadAll(_root));
            StringAssert.Contains(ex.Message, "rotto.json");

            File.Delete(Path.Combine(folder, "rotto.json"));
            BranchLineage.Write(_root, O("vero"));
            File.Move(Path.Combine(folder, "vero.json"), Path.Combine(folder, "altro.json"));
            ex = Assert.ThrowsExactly<InvalidOperationException>(() => BranchLineage.LoadAll(_root));
            StringAssert.Contains(ex.Message, "altro.json", "un file che non è quello del suo ramo");
        }
    }
}
