using System;
using MdExplorer.Services.AI;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MdExplorer.IntegrationTests
{
    /// <summary>I prompt preparati dal servizio (11/12/2026): si tengono, si prendono una volta, scadono.</summary>
    [TestClass]
    public class PreparedPrompts_Should
    {
        [TestMethod]
        public void Give_back_a_kept_prompt_once_whatever_its_size()
        {
            var prompts = new PreparedPrompts();
            var big = new string('x', 2_000_000);
            var id = prompts.Keep(big);
            Assert.AreEqual(big, prompts.Take(id));
            Assert.ThrowsExactly<InvalidOperationException>(() => prompts.Take(id));
        }

        [TestMethod]
        public void Refuse_an_unknown_id_and_an_empty_prompt()
        {
            var prompts = new PreparedPrompts();
            Assert.ThrowsExactly<InvalidOperationException>(() => prompts.Take("non-esiste"));
            Assert.ThrowsExactly<InvalidOperationException>(() => prompts.Take(null));
            Assert.ThrowsExactly<ArgumentException>(() => prompts.Keep(" "));
        }

        [TestMethod]
        public void Drop_a_prompt_nobody_took_in_time()
        {
            var now = new DateTime(2026, 12, 11, 10, 0, 0, DateTimeKind.Utc);
            var prompts = new PreparedPrompts(() => now);
            var id = prompts.Keep("uno");
            now += PreparedPrompts.Kept + TimeSpan.FromSeconds(1);
            Assert.ThrowsExactly<InvalidOperationException>(() => prompts.Take(id), "scaduto");
            var fresh = prompts.Keep("due");
            Assert.AreEqual("due", prompts.Take(fresh));
        }
    }
}
