using MdExplorer.Features.Utilities;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MdExplorer.Features.Tests.Utilities
{
    [TestClass]
    public class MarkdownTitleExtractor_Should
    {
        [TestMethod]
        public void Take_the_title_of_the_front_matter()
        {
            Assert.AreEqual("Piano", MarkdownTitleExtractor.ExtractTitle("---\ntitle: Piano\nauthor: Ada\n---\n# Altro\n"));
            Assert.AreEqual("Piano di gara", MarkdownTitleExtractor.ExtractTitle("---\r\ntitle: \"Piano di gara\"  \r\nauthor: Ada\r\n---\r\n# Altro\r\n"));
        }

        [TestMethod]
        public void Fall_back_to_the_first_heading_when_the_title_is_empty()
        {
            // Prima un "title:" vuoto prendeva come titolo la riga successiva dei metadati.
            Assert.AreEqual("Documentazione", MarkdownTitleExtractor.ExtractTitle("---\nauthor: Ada\ntitle: \ndate: 17/10/2025\n---\n\n# Documentazione\n"));
            Assert.AreEqual("Documentazione", MarkdownTitleExtractor.ExtractTitle("---\ntitle:\nmde:\n  author: Ada\n---\n# Documentazione\n"));
            Assert.IsNull(MarkdownTitleExtractor.ExtractTitle("---\ntitle:\ndate: 17/10/2025\n---\ntesto\n"));
        }

        [TestMethod]
        public void Read_a_title_between_apostrophes_as_yaml_does()
        {
            Assert.AreEqual("Piano: l'idea", MarkdownTitleExtractor.ExtractTitle("---\ntitle: 'Piano: l''idea'\n---\n"));
            Assert.AreEqual("\"Uno\" — due", MarkdownTitleExtractor.ExtractTitle("---\ntitle: '\"Uno\" — due'\n---\n"));
            Assert.AreEqual("Piano", MarkdownTitleExtractor.ExtractTitle("---\ntitle: 'Piano'\n---\n"));
        }

        [TestMethod]
        public void Not_take_a_title_written_under_another_key()
        {
            Assert.AreEqual("Vero", MarkdownTitleExtractor.ExtractTitle("---\nmde:\n  title: Finto\n---\n# Vero\n"));
        }
    }
}
