using MdExplorer.Features.Commands;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;

namespace MdExplorer.Features.Tests.Commands
{
    /// <summary>
    /// Come <see cref="PlantumlRustRunner"/> tratta un plantuml-little che non funziona: finti binari scritti in sh
    /// (sprint docs-internal/Sprints/2026-12-18-PlantUML-In-Rust.md, F1, correzioni della revisione).
    /// </summary>
    [TestClass]
    public class PlantumlRustRunner_Should
    {
        private const string Diagram = "@startuml\nA -> B : ciao\n@enduml\n";
        private string _dir;

        [TestInitialize]
        public void Prepare()
        {
            if (OperatingSystem.IsWindows()) Assert.Inconclusive("i finti binari sono script sh");
            _dir = Path.Combine(Path.GetTempPath(), "mde-rust-runner-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
        }

        [TestCleanup]
        public void Clean()
        {
            if (_dir != null && Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
        }

        private string Fake(string body)
        {
            var path = Path.Combine(_dir, "plantuml-little");
            File.WriteAllText(path, "#!/bin/sh\n" + body + "\n");
            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            return path;
        }

        [TestMethod]
        public async Task Stop_an_engine_that_never_answers_and_not_launch_it_again()
        {
            using var runner = new PlantumlRustRunner(NullLogger.Instance, TimeSpan.FromSeconds(2));
            var clock = Stopwatch.StartNew();
            var result = await runner.RunAsync(Fake("exec sleep 60"), Diagram);
            Assert.IsNull(result.Svg);
            Assert.IsFalse(result.Rejected, "un motore bloccato non è un diagramma sbagliato");
            StringAssert.Contains(result.Error, "2");
            Assert.IsTrue(clock.Elapsed < TimeSpan.FromSeconds(15), $"senza rilancio: {clock.Elapsed}");
        }

        [TestMethod]
        public async Task Refuse_an_empty_svg()
        {
            using var runner = new PlantumlRustRunner(NullLogger.Instance, TimeSpan.FromSeconds(10));
            var result = await runner.RunAsync(Fake("exit 0"), Diagram);
            Assert.IsNull(result.Svg, "un SVG vuoto finirebbe nella cache");
            Assert.IsFalse(result.Rejected);
            StringAssert.Contains(result.Error, "SVG");
        }

        [TestMethod]
        public async Task Say_the_exit_code_when_the_engine_says_nothing()
        {
            using var runner = new PlantumlRustRunner(NullLogger.Instance, TimeSpan.FromSeconds(10));
            var result = await runner.RunAsync(Fake("exit 3"), Diagram);
            Assert.IsNull(result.Svg);
            Assert.IsFalse(result.Rejected);
            StringAssert.Contains(result.Error, "3");
        }

        [TestMethod]
        public async Task Report_a_rejected_diagram_as_a_discordance()
        {
            using var runner = new PlantumlRustRunner(NullLogger.Instance, TimeSpan.FromSeconds(10));
            var result = await runner.RunAsync(Fake("head -c 1 >/dev/null\nprintf 'ERROR\\n2\\nSyntax Error?\\n' >&2\nexit 200"), Diagram);
            Assert.IsNull(result.Svg);
            Assert.IsTrue(result.Rejected, "little dice che il diagramma è sbagliato");
            StringAssert.StartsWith(result.Error, "ERROR");
        }
    }
}
