using MdExplorer.Features.Execution;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MdExplorer.Features.Tests.Agents
{
    [TestClass]
    public class AgentPromptPaths_Should
    {
        [DataTestMethod]
        [DataRow(@"Leggi C:\lavoro\il progetto\docs\a.md ora", @"C:\lavoro\il progetto", @"Leggi docs\a.md ora")]
        [DataRow(@"Leggi c:/Lavoro/il progetto/docs/a.md", @"C:\lavoro\il progetto\", "Leggi docs/a.md")]
        [DataRow("in `/home/u/p/docs/a b.md`", "/home/u/p", "in `docs/a b.md`")]
        [DataRow("cartella `/home/u/p` e basta", "/home/u/p", "cartella `.` e basta")]
        [DataRow("/home/u/p2/a.md", "/home/u/p", "/home/u/p2/a.md")]
        [DataRow("/altro/home/u/p/a.md", "/home/u/p", "/altro/home/u/p/a.md")]
        [DataRow("fuori: /dati/x.md", "/home/u/p", "fuori: /dati/x.md")]
        public void Keep_inside_the_copy_what_belongs_to_the_project(string prompt, string project, string expected)
            => Assert.AreEqual(expected, AgentPromptPaths.RelativeToProject(prompt, project));
    }
}
