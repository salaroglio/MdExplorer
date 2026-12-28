using MdExplorer.Features.Commands;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MdExplorer.Features.Tests.Commands
{
    /// <summary>
    /// A link inside a diagram carries the window that opens it, so the service can tell that window
    /// which document is on screen (the title-bar history).
    /// </summary>
    [TestClass]
    public class DiagramLinkShould
    {
        [DataTestMethod]
        [DataRow("altro.md", "altro.md?connectionId=ID")]
        [DataRow("altro.md#titolo", "altro.md?connectionId=ID#titolo")]
        [DataRow("/docs/altro.md#titolo", "/api/mdexplorer/docs/altro.md?connectionId=ID#titolo")]
        [DataRow("deck.md?pages=2", "deck.md?pages=2&connectionId=ID")]
        [DataRow("https://example.com/README.md", "https://example.com/README.md")]
        [DataRow("pagina.html", "pagina.html")]
        public void CarryTheWindowAndKeepTheSection(string href, string expected)
            => Assert.AreEqual(expected, FromPlantumlToSvg.WithConnectionId(href, "ID"));
    }
}
