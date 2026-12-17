using MdExplorer.Services.Execution;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MdExplorer.IntegrationTests
{
    /// <summary>
    /// La riga di comando con cui il lanciatore AppContainer avvia il programma (sprint «Lo step programma», F3 Windows): ogni
    /// argomento deve tornare intero a CommandLineToArgvW e al C runtime, come lo passa ArgumentList fuori dall'isolamento.
    /// </summary>
    [TestClass]
    public class WindowsCommandLine_Should
    {
        [DataTestMethod]
        [DataRow("semplice", "semplice")]
        [DataRow("", "\"\"")]
        [DataRow("X 1", "\"X 1\"")]
        [DataRow("a & b | c %PATH%", "\"a & b | c %PATH%\"")]
        [DataRow("dice \"ciao\"", "\"dice \\\"ciao\\\"\"")]
        [DataRow(@"C:\cartella con spazi\", "\"C:\\cartella con spazi\\\\\"")]
        [DataRow(@"C:\senza\spazi\", @"C:\senza\spazi\")]
        [DataRow("a\\\"b", "\"a\\\\\\\"b\"")]
        public void Quote_each_argument_so_that_it_comes_back_whole(string argument, string quoted)
            => Assert.AreEqual(quoted, AppContainerSandbox.Quote(argument));
    }
}
