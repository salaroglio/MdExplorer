using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using MdExplorer.Features.Agents.Workflow;
using MdExplorer.Features.Agents.Workflow.Lean;
using MdExplorer.Features.Services.Lean;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MdExplorer.Features.Tests.Agents
{
    /// <summary>Il risultato di Lean detto alla persona, e Lean come add-on.</summary>
    [TestClass]
    public class WorkflowRoundProblems_Should
    {
        [TestMethod]
        public void Tell_who_stays_stuck_and_after_which_button()
        {
            var issues = WorkflowRoundProblems.Read(GaraDiProva.Bound(), new[] { "stuck\tsintesi\tcodice\tdecisione.rinuncia\tdelivery", "end" });
            Assert.AreEqual(1, issues.Count);
            Assert.AreEqual(WorkflowSeverity.Warning, issues[0].Severity);
            Assert.AreEqual("steps[4]", issues[0].Path);
            foreach (var part in new[] { "«Sintesi per decidere»", "«codice»", "«Non partecipiamo» in «Decidi se partecipare»", "«Scheda di delivery»" })
                StringAssert.Contains(issues[0].Message, part);
        }

        [TestMethod]
        public void Say_once_what_a_step_waits_for_from_the_same_source()
        {
            var issues = WorkflowRoundProblems.Read(GaraDiProva.Bound(), new[] { "early\tsintesi\tschede\ttecnica", "early\tsintesi\tcodice\ttecnica", "end" });
            Assert.AreEqual(1, issues.Count);
            StringAssert.Contains(issues[0].Message, "«schede», «codice»");
        }

        [TestMethod]
        public void Never_take_an_incomplete_result_for_a_good_one()
        {
            foreach (var output in new[] { Array.Empty<string>(), new[] { "never\tsintesi" }, new[] { "boh\tsintesi", "end" }, new[] { "never\tnon-esiste", "end" } })
                Assert.ThrowsExactly<InvalidOperationException>(() => WorkflowRoundProblems.Read(GaraDiProva.Bound(), output));
            Assert.AreEqual(0, WorkflowRoundProblems.Read(GaraDiProva.Bound(), new[] { "end" }).Count);
        }

        [TestMethod]
        public void Install_lean_only_when_the_zip_is_complete_and_of_this_version()
        {
            var root = Path.Combine(Path.GetTempPath(), "mde-lean-test-" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(root);
                var store = new LeanToolchainStore(root, () => null);
                string Zip(params string[] entries)
                {
                    var path = Path.Combine(root, Guid.NewGuid().ToString("N") + ".zip");
                    using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
                    foreach (var e in entries) using (var w = new StreamWriter(zip.CreateEntry(e).Open())) w.Write(e);
                    return path;
                }
                var program = LeanToolchain.Program(store.Rid);
                Assert.ThrowsExactly<InvalidOperationException>(() => store.InstallFromZip(Zip(program), LeanToolchain.Version, "x"), "manca Init");
                Assert.ThrowsExactly<InvalidOperationException>(() => store.InstallFromZip(Zip(program, LeanToolchain.ProbeLibrary), "0.0.0", "x"), "altra versione");
                Assert.ThrowsExactly<InvalidOperationException>(() => store.InstallFromZip(Zip(program, LeanToolchain.ProbeLibrary, "../fuori.txt"), LeanToolchain.Version, "x"), "esce dalla cartella");
                Assert.IsFalse(store.IsInstalled);
                store.InstallFromZip(Zip(program, LeanToolchain.ProbeLibrary), LeanToolchain.Version, "x");
                Assert.IsTrue(store.IsInstalled, store.Missing());
                if (!OperatingSystem.IsWindows()) Assert.IsTrue(File.GetUnixFileMode(store.Program).HasFlag(UnixFileMode.UserExecute));
                store.Remove();
                Assert.IsFalse(store.IsInstalled);
            }
            finally { Directory.Delete(root, true); }
        }
    }
}
