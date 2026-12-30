using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using LibGit2Sharp;
using MdExplorer.Features.Diagrams.States;
using MdExplorer.Features.Diagrams.States.Verification;
using MdExplorer.Features.Services;
using MdExplorer.Features.Services.Lean;
using MdExplorer.Services.Execution;
using MdExplorer.Services.Lean;
using MdExplorer.Services.Verification;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MdExplorer.IntegrationTests
{
    /// <summary>«Verifica» e «Conferma» con Lean vero (<c>MDE_LEAN_HOME</c>), isolato, e con il PlantUML del prodotto.</summary>
    [TestClass]
    public class ProcessVerification_Should
    {
        private const string Text = "# Spese\n\n```plantuml\n\n@startuml\n[*] --> Bozza\nBozza --> DalCapo : invia [importo <= 1000] / richiedente\nBozza --> DalDirettore : invia [importo > 1000] / richiedente\nDalCapo --> Approvata : approva / capo\nDalCapo --> Rifiutata : rifiuta / capo\nDalDirettore --> Approvata : approva / direttore\nApprovata --> [*]\nRifiutata --> [*]\n@enduml\n```\n\n"
            + "```lean-regola\narrivaSempre Approvata Rifiutata\n---\nOgni richiesta arriva a una decisione.\n```\n\n```lean-regola\nmaiStesso invia approva\n---\nChi chiede non approva.\n```\n";
        private string _root, _path;

        [TestInitialize]
        public void Setup()
        {
            UiText.Use(new FixedUiLanguage("it"));
            _root = Directory.CreateTempSubdirectory("mde-verifica-").FullName;
            File.WriteAllText(_path = Path.Combine(_root, "spese.verifica.md"), Text);
        }
        [TestCleanup] public void Cleanup() { UiText.Use(null); Directory.Delete(_root, true); }

        private ProcessVerificationService Service(Func<string, Task<byte[]>> draw = null)
        {
            var home = Environment.GetEnvironmentVariable(LeanToolchain.HomeVariable);
            if (string.IsNullOrWhiteSpace(home)) Assert.Inconclusive("MDE_LEAN_HOME non indica Lean: test non eseguito.");
            return new(Lean(home), draw ?? Jar);
        }
        private LeanRunner Lean(string home) => new LeanRunner(new LeanToolchainStore(_root, () => home), ProcessSandbox.ForThisSystem(), new ShellRunner(null, NullLogger<ShellRunner>.Instance), NullLogger<LeanRunner>.Instance);

        private static async Task<byte[]> Jar(string code)
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "MdExplorer", "Binaries", "plantuml.jar"))) dir = dir.Parent;
            if (dir == null) Assert.Inconclusive("plantuml.jar non trovato");
            using var p = Process.Start(new ProcessStartInfo("java", new[] { "-Djava.awt.headless=true", "-jar", Path.Combine(dir.FullName, "MdExplorer", "Binaries", "plantuml.jar"), "-pipe", "-charset", "UTF-8", "-tsvg" }) { RedirectStandardInput = true, RedirectStandardOutput = true, UseShellExecute = false });
            await p.StandardInput.BaseStream.WriteAsync(Encoding.UTF8.GetBytes(code));
            p.StandardInput.Close();
            var svg = await p.StandardOutput.ReadToEndAsync();
            await p.WaitForExitAsync();
            return Encoding.UTF8.GetBytes(svg);
        }

        [TestMethod]
        public async Task Write_the_outcomes_next_to_the_document()
        {
            var page = await Service().VerifyAsync(_root, _path, CancellationToken.None);
            var record = VerificationRecord.Load(_path);
            Assert.IsNull(record.Processes.Values.Single().Reason, record.Processes.Values.Single().Reason);
            CollectionAssert.AreEquivalent(new[] { RuleVerdict.True, RuleVerdict.Violated }, record.Outcomes.Values.Select(o => o.Verdict).ToArray());
            StringAssert.Contains(page.Rows[0], "Vera");
            StringAssert.Contains(page.Rows[1], "Violata");
            StringAssert.Contains(page.Bars.Single(), "❓");
            Assert.AreEqual(Text, File.ReadAllText(_path), "il documento non si tocca");
        }

        [TestMethod]
        public async Task Give_no_outcome_when_the_diagram_read_is_not_the_one_drawn()
        {
            await Service().VerifyAsync(_root, _path, CancellationToken.None);
            var page = await Service(code => Jar(code.Replace("DalCapo --> Rifiutata : rifiuta / capo\n", "\n"))).VerifyAsync(_root, _path, CancellationToken.None);
            StringAssert.Contains(page.Bars.Single(), "difetto di MdExplorer");
            StringAssert.Contains(page.Bars.Single(), "riga 10");
            Assert.AreEqual(0, VerificationRecord.Load(_path).Outcomes.Count);
            page = await Service(_ => throw new InvalidOperationException("manca java")).VerifyAsync(_root, _path, CancellationToken.None);
            StringAssert.Contains(page.Bars.Single(), "manca java");
        }

        [TestMethod]
        public async Task Confirm_only_what_the_person_has_read()
        {
            Repository.Init(_root);
            using (var git = new Repository(_root)) git.Config.Set("user.name", "Anna Prova");
            var (service, block) = (Service(), VerificationDocument.Parse(Text).Blocks.First());
            StringAssert.Contains((await service.ConfirmAsync(_root, _path, block.Confirmation, true, CancellationToken.None)).Rows[0], "Confermata da Anna Prova");
            StringAssert.Contains((await service.ConfirmAsync(_root, _path, block.Confirmation, false, CancellationToken.None)).Rows[0], "Da confermare");
            File.WriteAllText(_path, Text.Replace("Ogni richiesta arriva a una decisione.", "Quasi ogni richiesta."));
            Assert.IsNull(await service.ConfirmAsync(_root, _path, block.Confirmation, true, CancellationToken.None));
        }

        [TestMethod]
        public async Task Tell_markagent_the_outcomes_and_the_lean_of_a_diagram_in_the_specification()
        {
            var start = Text.IndexOf("```plantuml", StringComparison.Ordinal);
            var end = Text.IndexOf("```lean-regola", StringComparison.Ordinal);
            File.WriteAllText(Path.Combine(_root, "spese.md"), "# Spese\n\n" + Text.Substring(start, end - start));
            File.WriteAllText(_path, "```plantuml(@md, spese.md)\n```\n\n" + Text.Substring(end));
            var report = System.Text.Json.JsonSerializer.SerializeToElement(await Service().ReportAsync(_root, _path, CancellationToken.None)).GetProperty("processes")[0];
            Assert.IsTrue(report.GetProperty("verified").GetBoolean(), report.ToString());
            Assert.AreEqual("spese.md", report.GetProperty("inFile").GetString());
            CollectionAssert.AreEqual(new[] { "true", "violated" }, report.GetProperty("rules").EnumerateArray().Select(r => r.GetProperty("outcome").GetString()).ToArray());
            StringAssert.Contains(report.GetProperty("lean").GetString(), ".neverSame \"invia\" \"approva\"");
            Assert.AreEqual("Bozza --> DalDirettore : invia [importo > 1000] / richiedente", File.ReadAllLines(Path.Combine(_root, "spese.md"))[report.GetProperty("problems")[0].GetProperty("line").GetInt32() - 1]);

            File.WriteAllText(Path.Combine(_root, "spese.md"), "# Spese");
            report = System.Text.Json.JsonSerializer.SerializeToElement(await Service().ReportAsync(_root, _path, CancellationToken.None)).GetProperty("processes")[0];
            Assert.IsFalse(report.GetProperty("verified").GetBoolean());
            StringAssert.Contains(report.GetProperty("notVerifiedBecause").GetString(), "non c'è un diagramma di stato");
        }

        [TestMethod]
        public async Task Verify_a_diagram_without_startuml()
        {
            File.WriteAllText(_path, Text.Replace("@startuml\n", "").Replace("@enduml\n", ""));
            Assert.IsFalse(File.ReadAllText(_path).Contains("@startuml"));
            var report = System.Text.Json.JsonSerializer.SerializeToElement(await Service().ReportAsync(_root, _path, CancellationToken.None)).GetProperty("processes")[0];
            Assert.IsTrue(report.GetProperty("verified").GetBoolean(), report.ToString());
        }

        [TestMethod]
        public async Task Keep_the_outcomes_when_the_page_is_left_during_the_verification()
        {
            await Service().VerifyAsync(_root, _path, CancellationToken.None);
            var before = File.ReadAllText(VerificationRecord.PathFor(_path));
            using var left = new CancellationTokenSource();
            var service = new ProcessVerificationService(Lean(Environment.GetEnvironmentVariable(LeanToolchain.HomeVariable)), async code => { var svg = await Jar(code); left.CancelAfter(1); return svg; });
            var stopped = false;
            try { await service.VerifyAsync(_root, _path, left.Token); } catch (OperationCanceledException) { stopped = true; }
            Assert.IsTrue(stopped);
            Assert.AreEqual(before, File.ReadAllText(VerificationRecord.PathFor(_path)));
        }

        [TestMethod]
        public async Task Note_a_doubt_without_names_and_send_it_with_the_diagnostics()
        {
            var logs = Directory.CreateDirectory(Path.Combine(_root, "log")).FullName;
            var service = new ProcessVerificationService(null, code => Jar(code.Replace("DalCapo --> Rifiutata : rifiuta / capo\n", "\n")), new TranslatorDoubts(logs));
            Assert.IsNull(await service.DoubtAsync(_root, _path, 0, 8, "condition", CancellationToken.None));
            Assert.IsNull(await service.DoubtAsync(_root, _path, 0, 8, "condition", CancellationToken.None));
            StringAssert.Contains(await service.DoubtAsync(_root, _path, 0, 8, "il capo Mario", CancellationToken.None), "kind:");
            Assert.IsNotNull(await service.DoubtAsync(_root, _path, 0, 40, "person", CancellationToken.None));
            Assert.IsNotNull(await service.DoubtAsync(_root, _path, 3, 8, "person", CancellationToken.None));
            await service.VerifyAsync(_root, _path, CancellationToken.None);   // il disegno non torna: si annota da solo, senza arrivare a Lean

            var file = new MdExplorer.Services.Diagnostics.DiagnosticsPackageService(logs, null, () => new()).Collect().Single(f => f.Name.EndsWith(TranslatorDoubts.FileName));
            var rows = file.Text.Trim().Split('\n');
            Assert.AreEqual(2, rows.Length, file.Text);
            StringAssert.Contains(rows[0], "\"by\":\"markagent\",\"kind\":\"condition\",\"line\":5");
            StringAssert.Contains(rows[1], "\"by\":\"mdexplorer\",\"kind\":\"arrow\"");
            StringAssert.Contains(rows[0], "\"same\":true");
            foreach (var name in new[] { "Bozza", "Capo", "Direttore", "importo", "approva", "invia", "1000", "richiedente", _root })
                Assert.IsFalse(file.Text.Contains(name, StringComparison.OrdinalIgnoreCase), name + "\n" + file.Text);
        }
    }
}
