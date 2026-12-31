using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using MdExplorer.Features.Agents.Workflow;
using MdExplorer.Features.Services.Lean;
using MdExplorer.Features.Yaml.Models;
using MdExplorer.Services.AgentRun;
using MdExplorer.Services.Execution;
using MdExplorer.Services.Lean;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MdExplorer.IntegrationTests
{
    /// <summary>
    /// La prova dei giri con Lean vero dentro l'isolamento vero. Lean si prende da <c>MDE_LEAN_HOME</c>; senza, i test che lo
    /// eseguono risultano «non eseguiti».
    /// </summary>
    [TestClass]
    public class WorkflowRoundCheck_Should
    {
        private string _root;
        [TestInitialize] public void Setup() => Directory.CreateDirectory(_root = Path.Combine(Path.GetTempPath(), "mde-rounds-" + Guid.NewGuid().ToString("N")));
        [TestCleanup] public void Cleanup() => Directory.Delete(_root, true);

        private static string Home => Environment.GetEnvironmentVariable(LeanToolchain.HomeVariable);

        private WorkflowRoundCheck Checker(string home) => new(new LeanRunner(new LeanToolchainStore(_root, () => home), ProcessSandbox.ForThisSystem(),
            new ShellRunner(null, NullLogger<ShellRunner>.Instance), NullLogger<LeanRunner>.Instance), NullLogger<WorkflowRoundCheck>.Instance);

        /// <summary>Una persona sceglie «avanti» (che porta un valore) o «ferma»; il report parte da <paramref name="button"/>.</summary>
        private static WorkflowCheckResult Workflow(string button)
        {
            var result = WorkflowParser.Parse(@"{ ""mde_workflow"": 4, ""title"": ""Prova"",
  ""variables"": { ""ambito"": { ""description"": ""che cosa fare"", ""from"": ""decide.avanti"", ""type"": ""text"" } },
  ""steps"": [
    { ""id"": ""bozza"", ""agent"": ""scrittore"", ""trigger"": { ""launch"": true } },
    { ""id"": ""decide"", ""person"": ""Capo"", ""title"": ""Decisione"", ""task"": ""Decidi"", ""trigger"": { ""after"": [""bozza""] },
      ""outcomes"": [ { ""id"": ""avanti"", ""label"": ""Avanti"", ""values"": [""ambito""] }, { ""id"": ""ferma"", ""label"": ""Ferma"" } ] },
    { ""id"": ""report"", ""agent"": ""relatore"", ""title"": ""Report"", ""brief"": ""Fai {ambito}"", ""trigger"": { ""reply"": """ + button + @""", ""to"": ""decide"" } }
  ] }");
            var cards = new WorkflowCardSet();
            foreach (var agent in new[] { "scrittore", "relatore" })
                cards.Agents[agent] = new WorkflowCard { Path = agent, Prompt = "p", Skills = { new AgentCardSkill { Id = agent, Description = "d" } } };
            result.Issues.AddRange(WorkflowBinder.Bind(result.Descriptor, cards));
            Assert.IsTrue(result.IsValid, string.Join("\n", result.Issues));
            return result;
        }

        [TestMethod]
        public async Task Say_that_the_rounds_were_not_tried_without_lean()
        {
            var r = await Checker(null).CheckAsync(Workflow("avanti"));
            Assert.IsFalse(r.Checked);
            StringAssert.Contains(r.Reason, "Lean");
        }

        [TestMethod]
        public async Task Find_the_step_that_starts_from_the_wrong_button()
        {
            if (string.IsNullOrWhiteSpace(Home)) Assert.Inconclusive("MDE_LEAN_HOME non indica dove sta Lean: test non eseguito.");
            var good = await Checker(Home).CheckAsync(Workflow("avanti"));
            Assert.IsTrue(good.Checked, good.Reason);
            Assert.AreEqual(0, good.Issues.Count, string.Join("\n", good.Issues));

            var bad = await Checker(Home).CheckAsync(Workflow("ferma"));
            Assert.IsTrue(bad.Checked, bad.Reason);
            StringAssert.Contains(bad.Issues.Single().Message, "«Ferma»");
            StringAssert.Contains(bad.Issues.Single().Message, "«ambito»");
            Assert.AreEqual(0, Directory.GetDirectories(Path.Combine(_root, "lean", "run")).Length, "la cartella provvisoria non resta");
        }

        [TestMethod]
        public async Task Say_why_when_lean_does_not_work()
        {
            if (!OperatingSystem.IsLinux()) Assert.Inconclusive("usa uno script al posto di lean");
            var home = Path.Combine(_root, "rotto");
            Directory.CreateDirectory(Path.Combine(home, "bin")); Directory.CreateDirectory(Path.Combine(home, "lib", "lean"));
            File.WriteAllText(Path.Combine(home, "lib", "lean", "Init.olean"), "");
            var program = Path.Combine(home, "bin", "lean");
            File.WriteAllText(program, "#!/bin/sh\necho guasto >&2\nexit 3\n");
            File.SetUnixFileMode(program, UnixFileMode.UserRead | UnixFileMode.UserExecute);
            var r = await Checker(home).CheckAsync(Workflow("avanti"));
            Assert.IsFalse(r.Checked);
            StringAssert.Contains(r.Reason, "guasto");
        }
    }
}
