using System;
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
    /// La migrazione di un progetto a OKF (sprint 2026-12-13-Progetti-Conformi-A-OKF, F2c): scrive nei documenti, quindi su
    /// un ramo nuovo, in una sola registrazione, solo senza modifiche in sospeso, e o tutti o nessuno.
    /// </summary>
    [TestClass]
    public class OkfProjectMigration_Should
    {
        private string _dir;
        private ProjectMetadataService _metadata;

        [TestInitialize]
        public void Init()
        {
            _dir = Path.Combine(Path.GetTempPath(), "okf-migra-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.Combine(_dir, "docs"));
            Directory.CreateDirectory(Path.Combine(_dir, ".hidden"));
            _metadata = new ProjectMetadataService(NullLogger<ProjectMetadataService>.Instance);
            Git("init", "-q", "-b", "main");
            Git("config", "user.email", "prova@example.com");
            Git("config", "user.name", "Prova");
            Git("config", "commit.gpgsign", "false");
            File.WriteAllText(Path.Combine(_dir, "README.md"), "# Progetto\n");
            File.WriteAllBytes(Path.Combine(_dir, "docs", "piano.md"), new byte[] { 0xEF, 0xBB, 0xBF }.Concat(System.Text.Encoding.UTF8.GetBytes("---\r\ntitle: Piano: seconda parte\r\nauthor: Ada\r\n---\r\n# Piano\r\n")).ToArray());
            File.WriteAllText(Path.Combine(_dir, "docs", "deck.md"), "---\ntitle: T\ndocument_type: slides\n---\n# Uno\n");
            File.WriteAllText(Path.Combine(_dir, "docs", "index.md"), "# Indice\n");
            File.WriteAllText(Path.Combine(_dir, ".hidden", "note.md"), "# fuori dal pacchetto\n");
            Git("add", "-A");
            Git("commit", "-q", "-m", "inizio");
        }

        [TestCleanup]
        public void Cleanup()
        {
            try
            {
                foreach (var f in Directory.EnumerateFiles(_dir, "*", SearchOption.AllDirectories)) File.SetAttributes(f, FileAttributes.Normal);
                Directory.Delete(_dir, true);
            }
            catch { }
        }

        private string Git(params string[] args)
        {
            var r = GitCli.Run(_dir, args);
            Assert.AreEqual(0, r.Code, string.Join(" ", args) + ": " + r.Err);
            return r.Out.Trim();
        }

        private OkfProjectMigrationResult Apply() => OkfProjectMigration.Apply(_dir, _ => false, _metadata, new DateTime(2026, 12, 13));

        [TestMethod]
        public void Migrate_on_a_new_branch_in_one_commit_and_leave_the_old_branch_as_it_was()
        {
            var result = Apply();

            Assert.IsTrue(result.Migrated, result.Error);
            Assert.AreEqual("chore/2026-12-13-migrazione-okf", result.Branch);
            Assert.AreEqual("main", result.PreviousBranch);
            Assert.AreEqual(3, result.Documents);
            Assert.AreEqual(1, result.Repaired);
            Assert.AreEqual(result.Branch, Git("rev-parse", "--abbrev-ref", "HEAD"));
            Assert.AreEqual("1", Git("rev-list", "--count", "main..HEAD"), "una sola registrazione");
            Assert.AreEqual(string.Empty, Git("status", "--porcelain"), "niente in sospeso");
            Assert.AreEqual("# Progetto\n", Git("show", "main:README.md") + "\n", "il ramo di prima resta com'era");

            var piano = File.ReadAllBytes(Path.Combine(_dir, "docs", "piano.md"));
            CollectionAssert.AreEqual(new byte[] { 0xEF, 0xBB, 0xBF }, piano.Take(3).ToArray(), "il BOM resta");
            Assert.AreEqual("---\r\ntype: Document\r\ntitle: 'Piano: seconda parte'\r\nmde:\r\n  author: Ada\r\n---\r\n# Piano\r\n", System.Text.Encoding.UTF8.GetString(piano, 3, piano.Length - 3));
            Assert.AreEqual("---\ntype: Slide\ntitle: T\nmde:\n  document_type: slides\n---\n# Uno\n", File.ReadAllText(Path.Combine(_dir, "docs", "deck.md")));
            Assert.AreEqual("# Indice\n", File.ReadAllText(Path.Combine(_dir, "docs", "index.md")), "index.md è riservato");
            Assert.AreEqual("# fuori dal pacchetto\n", File.ReadAllText(Path.Combine(_dir, ".hidden", "note.md")));

            var okf = _metadata.GetOkf(_dir);
            Assert.IsTrue(okf.Migrated && okf.Enabled);
            Assert.IsTrue(OkfConformance.Check(OkfConformance.BundleFiles(_dir, _ => false)).IsConformant);

            Assert.IsTrue(Apply().NothingToDo, "una seconda volta non fa nulla");
        }

        [TestMethod]
        public void Not_start_with_uncommitted_changes_except_mdes_own_configuration()
        {
            File.AppendAllText(Path.Combine(_dir, "README.md"), "modifica\n");
            var refused = Apply();
            Assert.IsFalse(refused.Migrated);
            Assert.IsNotNull(refused.Error);
            CollectionAssert.AreEqual(new[] { "README.md" }, refused.Details.ToList());
            Assert.AreEqual("main", Git("rev-parse", "--abbrev-ref", "HEAD"), "nessun ramo creato");

            Git("checkout", "--", "README.md");
            _metadata.SetOkfEnabled(_dir, true);      // lascia .development.yml in sospeso
            var result = Apply();
            Assert.IsTrue(result.Migrated, result.Error);
            Assert.AreEqual(string.Empty, Git("status", "--porcelain"));
        }

        [TestMethod]
        public void Write_nothing_when_one_document_cannot_be_migrated()
        {
            File.WriteAllText(Path.Combine(_dir, "docs", "rotto.md"), "---\nauthor: Ada\n# non si chiude\n");
            Git("add", "-A");
            Git("commit", "-q", "-m", "un documento rotto");

            var result = Apply();

            Assert.IsFalse(result.Migrated);
            StringAssert.StartsWith(result.Details.Single(), "docs/rotto.md: ");
            Assert.AreEqual("main", Git("rev-parse", "--abbrev-ref", "HEAD"));
            Assert.AreEqual(string.Empty, Git("status", "--porcelain"), "nemmeno un file scritto");
        }

        [TestMethod]
        public void Shape_new_documents_only_in_a_project_born_okf_or_migrated()
        {
            const string fresh = "---\r\nauthor: Ada\r\ndocument_type: slides\r\n---\r\n# Titolo\r\n";
            Assert.AreEqual(fresh, OkfNewDocument.Shape(_metadata, _dir, "docs/nuovo.md", fresh), "progetto di prima: forma di prima");

            _metadata.SetOkfEnabled(_dir, true);
            Assert.AreEqual(fresh, OkfNewDocument.Shape(_metadata, _dir, "docs/nuovo.md", fresh), "OKF solo attivo: forma di prima");

            _metadata.SetOkfNative(_dir);
            Assert.AreEqual("---\r\ntype: Slide\r\nmde:\r\n  author: Ada\r\n  document_type: slides\r\n---\r\n# Titolo\r\n",
                OkfNewDocument.Shape(_metadata, _dir, "\\docs\\nuovo.md", fresh));
            Assert.AreEqual("---\ntype: Document\n---\n\n# Senza metadati\n", OkfNewDocument.Shape(_metadata, _dir, "a.md", "# Senza metadati\n"));
            var okf = _metadata.GetOkf(_dir);
            Assert.IsTrue(okf.Native && okf.Enabled && !okf.Migrated);
        }

        [TestMethod]
        public void Shape_the_documents_mde_writes_by_itself_in_a_project_born_okf()
        {
            var ownership = MdExplorer.Features.Agents.OwnershipDocWriter.AddRow(null, "analista", "Ada", "ada@example.com");
            var converted = Path.Combine(_dir, "docs", "convertito.md");
            File.WriteAllText(converted, "# Convertito\n\ntesto\n");

            Assert.AreEqual(ownership, OkfNewDocument.Shape(_dir, "chi-risponde.md", ownership), "progetto di prima");
            OkfNewDocument.ShapeFile(_dir, converted);
            Assert.AreEqual("# Convertito\n\ntesto\n", File.ReadAllText(converted), "progetto di prima");

            _metadata.SetOkfNative(_dir);
            var shaped = OkfNewDocument.Shape(_dir, "chi-risponde.md", ownership);
            StringAssert.StartsWith(shaped, "---\ntype: Ownership\n");
            StringAssert.Contains(shaped, "mde:\n  mde_type: ownership\n");
            var table = MdExplorer.Features.Agents.OwnershipDocParser.Parse(shaped);
            Assert.AreEqual(MdExplorer.Features.Agents.OwnershipDocParser.Parse(ownership).Entries.Count, table.Entries.Count, "la tabella si legge come prima");
            Assert.IsTrue(table.IsOwnershipDoc && table.Entries.Count > 0);

            OkfNewDocument.ShapeFile(_dir, converted);
            Assert.AreEqual("---\ntype: Document\n---\n\n# Convertito\n\ntesto\n", File.ReadAllText(converted));
            OkfNewDocument.ShapeFile(_dir, converted);
            Assert.AreEqual("---\ntype: Document\n---\n\n# Convertito\n\ntesto\n", File.ReadAllText(converted), "una seconda volta non cambia");
        }

        [TestMethod]
        public void Give_the_skills_their_okf_part_only_while_okf_is_on_without_raising_their_version()
        {
            var layout = MdExplorer.Utilities.HarnessLayout.Claude;
            MdExplorer.Utilities.MdeSkillUpdater.EnsureCatalogsInstalled(_dir, layout);
            var doc = layout.SkillFullPath(_dir, "mde-doc");
            var readme = layout.SkillFullPath(_dir, "mde-readme");
            var baseDoc = File.ReadAllText(doc);
            var baseReadme = File.ReadAllText(readme);
            var version = MdExplorer.Utilities.MdeSkillUpdater.ExtractMdeMarker(baseDoc).Version;
            Assert.IsFalse(baseDoc.Contains("OKF"), "senza OKF la skill non ne parla");

            _metadata.SetOkfEnabled(_dir, true);
            var okfDoc = File.ReadAllText(doc);
            var marker = MdExplorer.Utilities.MdeSkillUpdater.ExtractMdeMarker(okfDoc);
            Assert.IsTrue(marker.Okf);
            Assert.AreEqual(version, marker.Version, "la versione non sale");
            Assert.AreEqual("mdexplorer", marker.Origin);
            StringAssert.Contains(okfDoc, "  okf: true\n---");
            StringAssert.Contains(okfDoc, "## This project keeps its documents in OKF");
            Assert.IsTrue(okfDoc.StartsWith(baseDoc.Substring(0, baseDoc.IndexOf("mde:"))), "il resto dei metadati non cambia");
            Assert.IsTrue(MdExplorer.Utilities.MdeSkillUpdater.ExtractMdeMarker(File.ReadAllText(layout.SkillFullPath(_dir, "mde-slide"))).Okf);
            Assert.IsTrue(MdExplorer.Utilities.MdeSkillUpdater.ExtractMdeMarker(File.ReadAllText(layout.SkillFullPath(_dir, "mde-e2e"))).Okf);
            Assert.AreEqual(baseReadme, File.ReadAllText(readme), "le altre skill non si toccano");
            Assert.IsFalse(Directory.Exists(Path.Combine(_dir, ".github", "skills")), "nessuna cartella di un altro motore");

            MdExplorer.Utilities.MdeSkillUpdater.EnsureCatalogsInstalled(_dir, layout);
            Assert.AreEqual(okfDoc, File.ReadAllText(doc), "una nuova apertura la lascia com'è");

            // chi l'ha fatta sua (origin tolto) resta padrone anche con OKF acceso
            var slide = layout.SkillFullPath(_dir, "mde-slide");
            var mine = File.ReadAllText(slide).Replace("origin: mdexplorer", "origin: mio");
            File.WriteAllText(slide, mine);

            _metadata.SetOkfEnabled(_dir, false);
            Assert.AreEqual(baseDoc, File.ReadAllText(doc), "spento OKF torna il testo base");
            Assert.AreEqual(mine, File.ReadAllText(slide));
        }

        [TestMethod]
        public void Refuse_a_folder_that_is_not_in_git()
        {
            var plain = Path.Combine(Path.GetTempPath(), "okf-nogit-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(plain);
            try
            {
                File.WriteAllText(Path.Combine(plain, "a.md"), "# a\n");
                var result = OkfProjectMigration.Apply(plain, _ => false, _metadata, DateTime.Now);
                Assert.IsFalse(result.Migrated);
                Assert.IsNotNull(result.Error);
                Assert.AreEqual("# a\n", File.ReadAllText(Path.Combine(plain, "a.md")));
            }
            finally { Directory.Delete(plain, true); }
        }
    }
}
