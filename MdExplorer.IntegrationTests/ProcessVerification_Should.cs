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
            return new(new LeanRunner(new LeanToolchainStore(_root, () => home), ProcessSandbox.ForThisSystem(), new ShellRunner(null, NullLogger<ShellRunner>.Instance), NullLogger<LeanRunner>.Instance), draw ?? Jar);
        }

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
            var page = await Service().VerifyAsync(_path, CancellationToken.None);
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
            await Service().VerifyAsync(_path, CancellationToken.None);
            var page = await Service(code => Jar(code.Replace("DalCapo --> Rifiutata : rifiuta / capo\n", "\n"))).VerifyAsync(_path, CancellationToken.None);
            StringAssert.Contains(page.Bars.Single(), "difetto di MdExplorer");
            StringAssert.Contains(page.Bars.Single(), "riga 10");
            Assert.AreEqual(0, VerificationRecord.Load(_path).Outcomes.Count);
            page = await Service(_ => throw new InvalidOperationException("manca java")).VerifyAsync(_path, CancellationToken.None);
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
    }
}
