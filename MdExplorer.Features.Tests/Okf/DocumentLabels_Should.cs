using System;
using System.Linq;
using MdExplorer.Features.Okf;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MdExplorer.Features.Tests.Okf
{
    /// <summary>Le etichette sopra il documento aperto (F4 di 2026-12-13-Progetti-Conformi-A-OKF).</summary>
    [TestClass]
    public class DocumentLabels_Should
    {
        private static readonly DateTimeOffset Now = new DateTimeOffset(2026, 12, 13, 12, 0, 0, TimeSpan.Zero);

        private static string Kinds(string path, string text, bool okf)
            => string.Join(" | ", DocumentLabels.For(path, text, okf, Now).Select(l => $"{l.Kind}:{l.Tone}"));

        private static string TextOf(string kind, string path, string text, bool okf)
            => DocumentLabels.For(path, text, okf, Now).FirstOrDefault(l => l.Kind == kind)?.Text;

        [TestMethod]
        public void Read_type_author_and_date_from_mdes_own_keys_in_a_project_without_okf()
        {
            const string deck = "---\nauthor: Ada\ndate: 01/02/2026\ndocument_type: slides\nstatus: in corso\n---\n# T\n";
            Assert.AreEqual("type:neutral | author:neutral | date:neutral", Kinds("a/deck.md", deck, false));
            Assert.AreEqual("Ada", TextOf("author", "a/deck.md", deck, false));
            Assert.AreEqual("01/02/2026", TextOf("date", "a/deck.md", deck, false));
            Assert.AreNotEqual("slides", TextOf("type", "a/deck.md", deck, false), "il tipo è una parola per chi legge, non la chiave");
        }

        [TestMethod]
        public void Show_nothing_for_a_document_without_front_matter_in_a_project_without_okf()
        {
            Assert.AreEqual(0, DocumentLabels.For("a.md", "# Solo testo\n", false, Now).Count);
            Assert.AreEqual(0, DocumentLabels.For("a.md", "---\ntitle: a: b\n---\n# rotto\n", false, Now).Count);
        }

        [TestMethod]
        public void Skip_an_author_that_is_missing_or_not_available()
        {
            Assert.AreEqual("type:neutral", Kinds("a.md", "---\nauthor: <not available>\ndate: ''\n---\n# T\n", false));
        }

        [TestMethod]
        public void Read_the_same_keys_under_mde_and_the_okf_ones_at_the_top_when_okf_is_on()
        {
            const string doc = "---\ntype: Slide\nstatus: draft\nstale_after: 2026-09-23T00:00:00Z\n" +
                "generated: { by: reference_agent/x, at: 2026-06-20T22:53:05Z }\nverified: { by: human:ada, at: 2026-06-25T09:00:00Z }\n" +
                "mde:\n  author: Ada\n  date: 01/02/2026\n---\n# T\n";
            Assert.AreEqual("type:neutral | author:neutral | date:neutral | status:warn | trust:ok | stale:warn", Kinds("deck.md", doc, true));
            Assert.AreEqual("Slide", TextOf("type", "deck.md", doc, true));
            StringAssert.Contains(TextOf("stale", "deck.md", doc, true), "23/09/2026");
        }

        [TestMethod]
        public void Derive_the_trust_tier_as_the_specification_says()
        {
            const string head = "---\ntype: Document\n";
            Assert.AreEqual("type:neutral", Kinds("a.md", head + "---\n# T\n", true), "nessuna informazione, nessuna etichetta");
            Assert.AreEqual("type:neutral", Kinds("a.md", head + "generated: { by: human:ada }\n---\n# T\n", true));
            Assert.AreEqual("type:neutral | trust:warn", Kinds("a.md", head + "generated: { by: agent/x }\n---\n# T\n", true));
            Assert.AreEqual("type:neutral | trust:neutral", Kinds("a.md", head + "verified:\n  - { by: agent/checker }\n---\n# T\n", true));
            Assert.AreEqual("type:neutral | trust:ok", Kinds("a.md", head + "verified:\n  - { by: agent/checker }\n  - { by: human:ada }\n---\n# T\n", true));
        }

        [TestMethod]
        public void Tell_a_future_deadline_from_a_past_one_and_a_free_status_from_the_three_words()
        {
            Assert.AreEqual("type:neutral | status:ok | stale:neutral", Kinds("a.md", "---\ntype: Document\nstatus: stable\nstale_after: 2027-01-01T00:00:00Z\n---\n", true));
            Assert.AreEqual("type:neutral | status:neutral | warning:warn", Kinds("a.md", "---\ntype: Document\nstatus: in corso\nstale_after: presto\n---\n", true));
        }

        [TestMethod]
        public void Warn_about_a_document_that_is_not_conformant_only_when_okf_is_on_and_never_for_reserved_names()
        {
            Assert.AreEqual("warning:warn | author:neutral", Kinds("a.md", "---\nauthor: Ada\n---\n# T\n", true));
            Assert.AreEqual("warning:warn", Kinds("a.md", "# Solo testo\n", true));
            Assert.AreEqual("warning:warn", Kinds("a.md", "---\ntitle: a: b\n---\n# rotto\n", true));
            Assert.AreEqual(string.Empty, Kinds("docs/index.md", "# Indice\n", true));
            Assert.AreEqual(string.Empty, Kinds("docs/log.md", "---\ntitle: Log\n---\n", true));
        }
    }
}
