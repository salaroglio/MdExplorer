using System.IO;
using MdExplorer.Features.Configuration.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MdExplorer.Features.Tests.Ocr
{
    [TestClass]
    public class CsvOpensLikeExcel_Should
    {
        [DataTestMethod]
        [DataRow("xlsx", true)]
        [DataRow("pdf", false)]
        public void FollowWhatTheProjectSaysOfExcelFiles(string listed, bool csvOpensOutside)
        {
            var project = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "mde-csv-" + Path.GetRandomFileName())).FullName;
            try
            {
                File.WriteAllText(Path.Combine(project, ".mdapplicationtoopen"), "supportedExtensions:\n  - " + listed + "\n");
                var configuration = new ApplicationExtensionConfigurationService(NullLogger<ApplicationExtensionConfigurationService>.Instance);
                configuration.SetProjectPath(project);

                Assert.AreEqual(csvOpensOutside, configuration.IsExtensionSupported(".csv"));
                Assert.AreEqual(csvOpensOutside, configuration.GetSupportedExtensions().Contains("csv"));
            }
            finally
            {
                Directory.Delete(project, true);
            }
        }
    }
}
