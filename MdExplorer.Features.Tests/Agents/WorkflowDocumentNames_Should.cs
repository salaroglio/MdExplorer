using System.IO;
using MdExplorer.Features.Agents.Workflow;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MdExplorer.Features.Tests.Agents
{
    /// <summary>
    /// Il nome breve di un documento nei diagrammi del workflow (21/12/2026): il titolo del documento, altrimenti il nome
    /// del file ripulito; il percorso vero sta nel suggerimento.
    /// </summary>
    [TestClass]
    public class WorkflowDocumentNames_Should
    {
        [TestMethod]
        public void Prefer_the_title_of_the_document()
            => Assert.AreEqual("Strategia di prodotto", WorkflowDocumentNames.Of("risorse/Product-Strategy_v0.1.020261116144258.md", _ => "Strategia di prodotto"));

        [TestMethod]
        public void Clean_the_file_name_when_the_document_has_no_title()
        {
            Assert.AreEqual("ACME Blueprint Operativo v0.7.0 TBA",
                WorkflowDocumentNames.Of("risorse/ACME-Blueprint_Operativo_v0.7.0_TBA2026111614585820261118095629.md", _ => null));
            Assert.AreEqual("Product Strategy v0.1", WorkflowDocumentNames.Of("risorse/Product-Strategy_v0.1.020261116144258.md"));
            Assert.AreEqual("20261116.md", WorkflowDocumentNames.Of("a/20261116.md"), "un nome di sole cifre resta com'è");
        }

        [TestMethod]
        public void Show_a_family_of_files_without_asking_its_title()
            => Assert.AreEqual("requirements review …",
                WorkflowDocumentNames.Of("docs/progetti/x/output-agenti/requirements-review-*.md", _ => throw new AssertFailedException("una famiglia non ha titolo")));

        [TestMethod]
        public void Cut_a_long_name()
        {
            var name = WorkflowDocumentNames.Of("a.md", _ => new string('x', 80));
            Assert.AreEqual(WorkflowDocumentNames.MaxLength, name.Length);
            Assert.IsTrue(name.EndsWith("…"));
        }

        [TestMethod]
        public void Read_the_title_from_the_front_matter_or_the_first_heading()
        {
            var root = Path.Combine(Path.GetTempPath(), "mde-docnames-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.Combine(root, "docs"));
            try
            {
                File.WriteAllText(Path.Combine(root, "docs", "a.md"), "---\ntitle: Dal front matter\n---\n# Titolo\n");
                File.WriteAllText(Path.Combine(root, "docs", "b.md"), "testo\n\n# Dal titolo\n");
                File.WriteAllText(Path.Combine(root, "docs", "c.md"), "solo testo\n");
                var titles = WorkflowDocumentNames.TitlesFrom(root);
                Assert.AreEqual("Dal front matter", WorkflowDocumentNames.Of("docs/a.md", titles));
                Assert.AreEqual("Dal titolo", WorkflowDocumentNames.Of("docs/b.md", titles));
                Assert.AreEqual("c", WorkflowDocumentNames.Of("docs/c.md", titles));
                Assert.AreEqual("manca", WorkflowDocumentNames.Of("docs/manca.md", titles), "un file che non c'è: il nome del file");
            }
            finally { Directory.Delete(root, true); }
        }

        [TestMethod]
        public void Draw_a_document_read_for_several_sections_once_with_the_path_in_the_tip()
        {
            var wf = new WorkflowDescriptor();
            var step = new WorkflowStep { Id = "review", Agent = "revisore" };
            step.Reads.Add(new WorkflowRead { Path = "risorse/Blueprint_v0.7.0_20261116144258.md", Section = "B1. Review", Note = "il servizio" });
            step.Reads.Add(new WorkflowRead { Path = "risorse/Blueprint_v0.7.0_20261116144258.md", Section = "P3 - Testing" });
            wf.Steps.Add(step);

            var diagram = WorkflowPlantuml.Render(wf, _ => null);

            StringAssert.Contains(diagram, "[[mde:risorse/Blueprint_v0.7.0_20261116144258.md{risorse/Blueprint_v0.7.0_20261116144258.md} Blueprint v0.7.0]]");
            StringAssert.Contains(diagram, "↳ B1. Review <i>— il servizio</i>");
            StringAssert.Contains(diagram, "↳ P3 - Testing</size>");
            Assert.AreEqual(1, System.Text.RegularExpressions.Regex.Matches(diagram, @"\} Blueprint v0\.7\.0\]\]").Count, "il documento si scrive una volta");
        }
    }
}
