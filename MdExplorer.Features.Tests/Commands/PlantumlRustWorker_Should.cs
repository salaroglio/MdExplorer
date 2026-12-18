using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using MdExplorer.Features.Commands;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MdExplorer.Features.Tests.Commands
{
    /// <summary>
    /// plantuml-little acceso, guidato dallo stesso <see cref="PlantumlPipeWorker"/> che guida il jar (sprint
    /// docs-internal/Sprints/2026-12-18-PlantUML-In-Rust.md, D7). Gira se il binario è in
    /// <c>MdExplorer/Binaries/plantuml-rs/&lt;sistema&gt;/</c> (si compila dal fork); senza, è inconcludente.
    /// </summary>
    [TestClass]
    public class PlantumlRustWorker_Should
    {
        private const string Arguments = "-pipe -charset UTF-8 -tsvg";
        private const string Good = "@startuml\nAlice -> Bob : ciao àè\n@enduml\n";
        /// <summary>Uno dei diagrammi sbagliati che anche plantuml-little riconosce.</summary>
        private const string Broken = "@startuml\nA -> B : ciao\n|| 45 ||\nB -> A\n@enduml\n";

        private static string Binary()
        {
            for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
            {
                var path = PlantumlEngineChoice.RustBinaryPath(Path.Combine(dir.FullName, "MdExplorer"));
                if (File.Exists(path)) return path;
            }
            Assert.Inconclusive("plantuml-little non trovato in MdExplorer/Binaries/plantuml-rs/");
            return null;
        }

        [TestMethod]
        public async Task Draw_one_diagram_after_the_other_with_the_same_process()
        {
            using var worker = new PlantumlPipeWorker();
            var binary = Binary();
            var first = Encoding.UTF8.GetString(await worker.RenderAsync(binary, Arguments, Good));
            var pid = worker.ProcessId;
            var second = Encoding.UTF8.GetString(await worker.RenderAsync(binary, Arguments, Good.Replace("ciao", "salve")));
            StringAssert.Contains(first, "<svg");
            StringAssert.Contains(second, "salve");
            Assert.AreEqual(pid, worker.ProcessId, "lo stesso processo acceso");
        }

        [TestMethod]
        public async Task Report_a_wrong_diagram_like_java_and_stay_alive()
        {
            using var worker = new PlantumlPipeWorker();
            var binary = Binary();
            var ex = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => worker.RenderAsync(binary, Arguments, Broken));
            StringAssert.StartsWith(ex.Message, "PlantUML rendering failed");
            StringAssert.Contains(ex.Message, "ERROR");
            var after = Encoding.UTF8.GetString(await worker.RenderAsync(binary, Arguments, Good));
            StringAssert.Contains(after, "<svg", "il diagramma dopo quello sbagliato si disegna");
        }
    }
}
