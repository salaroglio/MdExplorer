using MdExplorer.Features.Services.Fuseki;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MdExplorer.Features.Tests.CodeGraph
{
    /// <summary>
    /// 14/12/2026: la compattazione automatica parte a fine lavoro solo se il database è cresciuto oltre la soglia dall'ultima
    /// compattazione. Prima partiva a ogni caricamento da 100 script, ed è una copia integrale del database.
    /// </summary>
    [TestClass]
    public class FusekiCompactThresholdShould
    {
        [TestMethod]
        public void Measure_the_growth_from_the_size_left_by_the_last_compaction()
        {
            Assert.AreEqual(700, FusekiProcessManager.GrowthSinceCompactionMb(17300, "Data-0018", "Data-0018", 16600));
            Assert.AreEqual(0, FusekiProcessManager.GrowthSinceCompactionMb(16000, "Data-0018", "Data-0018", 16600), "più piccolo di allora: nessuna crescita, non un numero negativo");
        }

        [TestMethod]
        public void Count_everything_as_growth_when_this_generation_was_never_compacted()
        {
            Assert.AreEqual(47000, FusekiProcessManager.GrowthSinceCompactionMb(47000, "Data-0001", null, null), "mai compattato");
            Assert.AreEqual(47000, FusekiProcessManager.GrowthSinceCompactionMb(47000, "Data-0003", "Data-0002", 9000), "il segno è di un'altra generazione");
            Assert.AreEqual(47000, FusekiProcessManager.GrowthSinceCompactionMb(47000, "Data-0002", "Data-0002", null), "un segno di prima che portasse i MB");
        }

        [TestMethod]
        public void Ask_for_ten_gigabytes_of_growth()
        {
            Assert.AreEqual(10 * 1024, FusekiProcessManager.CompactGrowthMb);
        }
    }
}
