using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MdExplorer.Features.Okf;
using MdExplorer.Services;
using MdExplorer.Services.AgentRun;
using MdExplorer.Services.Okf;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MdExplorer.IntegrationTests
{
    /// <summary>
    /// La fine della migrazione a OKF: il ramo di partenza è scritto nel commit, e «Unisci» e «Abbandona» tornano lì. Un
    /// repository vero, con un origin e il computer di un collega.
    /// </summary>
    [TestClass]
    public class OkfMigrationBranch_Should
    {
        private const string Mig = "chore/2026-12-29-migrazione-okf";
        private string _home, _dir, _mate;
        private ProjectMetadataService _metadata;

        [TestInitialize]
        public void Init()
        {
            _home = Path.Combine(Path.GetTempPath(), "okf-fine-" + Guid.NewGuid().ToString("N"));
            _dir = Path.Combine(_home, "io");
            _mate = Path.Combine(_home, "collega");
            Directory.CreateDirectory(_dir);
            _metadata = new ProjectMetadataService(NullLogger<ProjectMetadataService>.Instance);
            Git(_home, "init", "-q", "--bare", "-b", "main", "origin.git");
            Git(_dir, "init", "-q", "-b", "main");
            Identity(_dir);
            Write(_dir, "a.md", "---\nauthor: Ada\n---\n# A\n\ntesto\n\nfine\n");
            Write(_dir, "b.md", "---\nauthor: Ada\n---\n# B\n");
            Write(_dir, "c.md", "---\nauthor: Ada\n---\n# C\n\nuno\ndue\ntre\nquattro\ncinque\n");
            Save(_dir, "inizio");
            Git(_dir, "remote", "add", "origin", Path.Combine(_home, "origin.git"));
            Git(_dir, "push", "-q", "-u", "origin", "main");
            Git(_dir, "switch", "-q", "-c", "sviluppo");
            Git(_dir, "push", "-q", "-u", "origin", "sviluppo");
            Git(_home, "clone", "-q", "-b", "sviluppo", "origin.git", "collega");
            Identity(_mate);
        }

        [TestCleanup]
        public void Cleanup()
        {
            try
            {
                foreach (var f in Directory.EnumerateFiles(_home, "*", SearchOption.AllDirectories)) File.SetAttributes(f, FileAttributes.Normal);
                Directory.Delete(_home, true);
            }
            catch { }
        }

        private static string Git(string cwd, params string[] args)
        {
            var r = GitCli.Run(cwd, args);
            Assert.AreEqual(0, r.Code, string.Join(" ", args) + ": " + r.Err);
            return r.Out.Trim();
        }

        private static void Identity(string dir)
        {
            Git(dir, "config", "user.email", "prova@example.com");
            Git(dir, "config", "user.name", "Prova");
            Git(dir, "config", "commit.gpgsign", "false");
        }

        private static void Write(string dir, string path, string text) => File.WriteAllText(Path.Combine(dir, path), text);
        private string Read(string path) => File.ReadAllText(Path.Combine(_dir, path));
        private static void Save(string dir, string message) { Git(dir, "add", "-A"); Git(dir, "commit", "-q", "-m", message); }

        private void MateChanges(Action change)
        {
            change();
            Save(_mate, "lavoro del collega");
            Git(_mate, "push", "-q");
        }

        private void Migrate()
        {
            var result = OkfProjectMigration.Apply(_dir, _ => false, _metadata, new DateTime(2026, 12, 29));
            Assert.IsTrue(result.Migrated, result.Error);
        }

        private OkfMigrationEnded Merge(string chosen = null) => OkfMigrationBranch.Merge(_dir, Mig, chosen, _ => false);

        private void AssertNothingChanged(string head, string sviluppo)
        {
            Assert.AreEqual(Mig, OkfMigrationBranch.Current(_dir));
            Assert.AreEqual(head, Git(_dir, "rev-parse", "HEAD"));
            Assert.AreEqual(sviluppo, Git(_dir, "rev-parse", "sviluppo"));
            Assert.AreEqual(string.Empty, Git(_dir, "status", "--porcelain"));
            Assert.AreEqual(1, Git(_dir, "worktree", "list").Split('\n').Length, "nessuna cartella temporanea rimasta");
        }

        [TestMethod]
        public void Remember_the_starting_branch_and_merge_back_into_it()
        {
            Migrate();
            var open = OkfMigrationBranch.Open(_dir).Single();
            Assert.AreEqual("sviluppo", open.Base);
            Assert.AreEqual(3, open.Documents);
            Assert.AreEqual(0, open.OtherCommits.Count);
            Git(_dir, "switch", "-q", "main");
            Assert.AreEqual(1, OkfMigrationBranch.Open(_dir).Count, "si vede anche da un altro ramo");

            var ended = Merge();

            Assert.IsNull(ended.Error);
            Assert.AreEqual("sviluppo", OkfMigrationBranch.Current(_dir));
            Assert.AreEqual(string.Empty, Git(_dir, "status", "--porcelain"));
            Assert.AreEqual(0, OkfMigrationBranch.Open(_dir).Count);
            Assert.AreNotEqual(0, GitCli.Run(_dir, "rev-parse", "--verify", "--quiet", "refs/heads/" + Mig).Code, "il ramo non serve più");
            Assert.IsTrue(OkfConformance.Check(OkfConformance.BundleFiles(_dir, _ => false)).IsConformant);
            Assert.AreEqual("---\nauthor: Ada\n---\n# A\n\ntesto\n\nfine", Git(_dir, "show", "main:a.md"), "main non c'entra");
            Assert.AreNotEqual(Git(_dir, "rev-parse", "sviluppo"), Git(_dir, "rev-parse", "origin/sviluppo"), "niente si pubblica da solo");
        }

        [TestMethod]
        public void Migrate_again_what_colleagues_changed_and_what_they_added()
        {
            Migrate();
            MateChanges(() =>
            {
                Write(_mate, "a.md", "---\nauthor: Bruno\n---\n# A\n\ntesto\n\nfine nuova\n");   // metadati: conflitto
                Write(_mate, "b.md", "---\nauthor: Ada\n---\n# B\n\naltro testo\n");
                Git(_mate, "mv", "c.md", "d.md");
                Write(_mate, "d.md", "---\nauthor: Bruno\n---\n# C\n\nuno\ndue\ntre\nquattro\ncinque\n");     // rinominato, e metadati
                Write(_mate, "nuovo.md", "# Nuovo\n");
            });

            var ended = Merge();

            Assert.IsNull(ended.Error, ended.Error);
            Assert.AreEqual("---\ntype: Document\nmde:\n  author: Bruno\n---\n# A\n\ntesto\n\nfine nuova\n", Read("a.md"));
            Assert.AreEqual("---\ntype: Document\nmde:\n  author: Ada\n---\n# B\n\naltro testo\n", Read("b.md"));
            Assert.AreEqual("---\ntype: Document\nmde:\n  author: Bruno\n---\n# C\n\nuno\ndue\ntre\nquattro\ncinque\n", Read("d.md"));
            Assert.IsFalse(File.Exists(Path.Combine(_dir, "c.md")), "tolto dal collega");
            CollectionAssert.AreEquivalent(new[] { "a.md", "b.md", "d.md" }, ended.Remigrated.ToList());
            CollectionAssert.AreEquivalent(new[] { "nuovo.md" }, ended.Added.ToList());
            Assert.IsTrue(OkfConformance.Check(OkfConformance.BundleFiles(_dir, _ => false)).IsConformant);
            Assert.IsTrue(_metadata.GetOkf(_dir).Migrated);
            Git(_dir, "push", "-q", "origin", "sviluppo");
        }

        [TestMethod]
        public void Stop_without_changing_anything_when_a_conflicting_document_was_edited_by_hand()
        {
            Migrate();
            Write(_dir, "a.md", Read("a.md").Replace("author: Ada", "author: Carla"));
            Save(_dir, "ritocco a mano");
            MateChanges(() => Write(_mate, "a.md", "---\nauthor: Bruno\n---\n# A\n\ntesto\n\nfine\n"));
            var head = Git(_dir, "rev-parse", "HEAD");
            var sviluppo = Git(_dir, "rev-parse", "sviluppo");

            var ended = Merge();

            Assert.IsNotNull(ended.Error);
            CollectionAssert.AreEqual(new[] { "a.md" }, ended.Details.ToList());
            AssertNothingChanged(head, sviluppo);
        }

        [TestMethod]
        public void Keep_the_work_done_on_the_branch_after_the_migration()
        {
            Migrate();
            Write(_dir, "a.md", Read("a.md").Replace("fine", "fine ritoccata"));
            Save(_dir, "ritocco a mano");
            MateChanges(() => Write(_mate, "b.md", "---\nauthor: Bruno\n---\n# B\n"));

            var ended = Merge();

            Assert.IsNull(ended.Error, ended.Error);
            StringAssert.Contains(Read("a.md"), "fine ritoccata");
            StringAssert.Contains(Read("b.md"), "  author: Bruno");
        }

        [TestMethod]
        public void Say_which_documents_cannot_be_migrated_and_let_them_in_as_they_are()
        {
            const string broken = "---\nauthor: Ada\n# non si chiude\n";
            Migrate();
            MateChanges(() => Write(_mate, "rotto.md", broken));

            var ended = Merge();

            Assert.IsNull(ended.Error, ended.Error);
            StringAssert.StartsWith(ended.Left.Single(), "rotto.md: ");
            Assert.AreEqual(broken, Read("rotto.md"));
        }

        [TestMethod]
        public void Not_start_with_uncommitted_changes_or_when_origin_does_not_answer()
        {
            Migrate();
            var head = Git(_dir, "rev-parse", "HEAD");
            var sviluppo = Git(_dir, "rev-parse", "sviluppo");
            File.AppendAllText(Path.Combine(_dir, "a.md"), "in sospeso\n");
            CollectionAssert.AreEqual(new[] { "a.md" }, Merge().Details.ToList());
            Git(_dir, "checkout", "--", "a.md");

            Git(_dir, "remote", "set-url", "origin", Path.Combine(_home, "non-c-e.git"));
            Assert.IsNotNull(Merge().Error);
            AssertNothingChanged(head, sviluppo);
        }

        [TestMethod]
        public void Say_that_the_starting_branch_is_gone()
        {
            Migrate();
            Git(_dir, "branch", "-D", "sviluppo");
            Git(_dir, "push", "-q", "origin", "--delete", "sviluppo");

            Assert.IsTrue(OkfMigrationBranch.Open(_dir).Single().BaseMissing);
            StringAssert.Contains(Merge().Error, "sviluppo");
            Assert.AreEqual(Mig, OkfMigrationBranch.Current(_dir));
        }

        [TestMethod]
        public void Ask_the_starting_branch_only_when_an_older_migration_did_not_write_it()
        {
            Migrate();
            Git(_dir, "commit", "-q", "--amend", "-m", OkfMigrationBranch.Subject + "\n\n3 documenti: come prima.");

            var open = OkfMigrationBranch.Open(_dir).Single();
            Assert.IsNull(open.Base);
            CollectionAssert.AreEquivalent(new[] { "main", "sviluppo" }, open.Candidates.ToList());
            Assert.IsNotNull(Merge().Error);
            Assert.IsNotNull(Merge("inventato").Error);
            Assert.IsNull(Merge("sviluppo").Error);
            Assert.AreEqual("sviluppo", OkfMigrationBranch.Current(_dir));
        }

        [TestMethod]
        public void Close_a_migration_already_merged_elsewhere()
        {
            Migrate();
            Git(_dir, "push", "-q", "origin", Mig);
            Git(_mate, "fetch", "-q");
            Git(_mate, "merge", "-q", "--no-ff", "-m", "unito su GitHub", "origin/" + Mig);
            Git(_mate, "push", "-q");

            var ended = Merge();

            Assert.IsNull(ended.Error, ended.Error);
            Assert.AreEqual(Git(_mate, "rev-parse", "HEAD"), Git(_dir, "rev-parse", "sviluppo"), "nessuna seconda unione");
            Assert.AreEqual(1, ended.Notes.Count, "il ramo resta su origin");
        }

        [TestMethod]
        public void Abandon_only_what_the_person_has_seen()
        {
            Migrate();
            var seen = OkfMigrationBranch.Open(_dir).Single();
            Write(_dir, "altro.md", "---\ntype: Document\n---\n# Altro\n");
            Save(_dir, "altro lavoro");

            var refused = OkfMigrationBranch.Abandon(_dir, Mig, null, seen.Tip);
            Assert.IsNotNull(refused.Error);
            StringAssert.Contains(refused.Details.Single(), "altro lavoro");
            Assert.AreEqual(Mig, OkfMigrationBranch.Current(_dir));

            Assert.IsNull(OkfMigrationBranch.Abandon(_dir, Mig, null, OkfMigrationBranch.Open(_dir).Single().Tip).Error);
            Assert.AreEqual("sviluppo", OkfMigrationBranch.Current(_dir));
            Assert.AreEqual("---\nauthor: Ada\n---\n# B\n", Read("b.md"));
            Assert.AreEqual(0, OkfMigrationBranch.Open(_dir).Count);
        }

        [TestMethod]
        public void Update_the_starting_branch_before_migrating_and_list_the_ones_to_start_from()
        {
            MateChanges(() => Write(_mate, "nuovo.md", "# Nuovo\n"));
            Migrate();
            StringAssert.StartsWith(Read("nuovo.md"), "---\ntype: Document\n");
            Git(_dir, "branch", "mde/giri");
            CollectionAssert.AreEqual(new[] { "main", "sviluppo" }, OkfMigrationBranch.StartingBranches(_dir).ToList());

            Git(_dir, "switch", "-q", "--detach");
            Assert.IsNotNull(OkfProjectMigration.Apply(_dir, _ => false, _metadata, DateTime.Now).Error, "senza un ramo non si saprebbe dove tornare");
        }
    }
}
