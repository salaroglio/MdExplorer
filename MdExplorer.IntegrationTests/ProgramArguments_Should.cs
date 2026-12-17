using System;
using System.IO;
using MdExplorer.Services.Execution;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MdExplorer.IntegrationTests
{
    /// <summary>
    /// Gli argomenti dello step programma che sono percorsi nella copia arrivano completi (sprint «Lo step programma», F3
    /// Windows): isolato, PowerShell non vede la sua cartella corrente e i percorsi relativi falliscono.
    /// </summary>
    [TestClass]
    public class ProgramArguments_Should
    {
        [TestMethod]
        public void Anchor_the_paths_of_the_copy_and_leave_the_rest_as_it_is()
        {
            var copy = Path.Combine(Path.GetTempPath(), "mde-anchor-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.Combine(copy, "dati"));
            File.WriteAllText(Path.Combine(copy, "dati", "requisiti.md"), "x");
            try
            {
                var args = ProgramInterpreters.Anchor(copy,
                    new[] { "esiti/esito.md", "dati\\requisiti.md", "dati", "X 1", "--verbose", "../fuori.txt", "a & b", "" },
                    new[] { "esiti/esito.md" });
                Assert.AreEqual(Path.GetFullPath(Path.Combine(copy, "esiti/esito.md")), args[0], "il file prodotto, anche se ancora non c'è");
                Assert.AreEqual(Path.GetFullPath(Path.Combine(copy, "dati/requisiti.md")), args[1], "un file che nella copia c'è");
                Assert.AreEqual(Path.GetFullPath(Path.Combine(copy, "dati")), args[2], "una cartella che nella copia c'è");
                CollectionAssert.AreEqual(new[] { "X 1", "--verbose", "../fuori.txt", "a & b", "" }, System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Skip(args, 3)),
                    "testo, opzioni e percorsi che escono dalla copia restano come sono");
            }
            finally { Directory.Delete(copy, true); }
        }
    }
}
