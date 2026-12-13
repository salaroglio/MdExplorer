using System;
using MdExplorer.Features.Okf;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MdExplorer.Features.Tests.Okf
{
    /// <summary>Gli attributi OKF cambiati dalla barra degli strumenti (F4 di 2026-12-13-Progetti-Conformi-A-OKF).</summary>
    [TestClass]
    public class OkfAttributesEditor_Should
    {
        private static OkfAttributes A(string type, string status = null, string description = null, params string[] tags)
            => new OkfAttributes(type, status, description, tags);

        [TestMethod]
        public void Change_only_the_lines_of_its_keys_and_leave_the_rest_as_written()
        {
            const string doc = "---\ntype: Document   # scelto a mano\ntitle: \"Piano: seconda parte\"\n# un commento\nmde:\n  author: Ada\n---\n# Piano\n\ntesto\n";
            var result = OkfAttributesEditor.Write(doc, A("Decision", "draft", "Che cosa si decide", "gara", "prezzi"));
            Assert.AreEqual("---\ntype: Decision\ntitle: \"Piano: seconda parte\"\n# un commento\nstatus: draft\ndescription: Che cosa si decide\ntags:\n- gara\n- prezzi\nmde:\n  author: Ada\n---\n# Piano\n\ntesto\n", result);

            var read = OkfAttributesEditor.Read(result);
            Assert.AreEqual("Decision", read.Type);
            Assert.AreEqual("draft", read.Status);
            Assert.AreEqual("Che cosa si decide", read.Description);
            CollectionAssert.AreEqual(new[] { "gara", "prezzi" }, (System.Collections.ICollection)read.Tags);
        }

        [TestMethod]
        public void Remove_a_key_whose_value_is_emptied_and_replace_a_list()
        {
            const string doc = "---\ntype: Document\nstatus: stable\ndescription: vecchia\ntags: [a, b]\nmde:\n  author: Ada\n---\ntesto\n";
            Assert.AreEqual("---\ntype: Document\ntags:\n- c\nmde:\n  author: Ada\n---\ntesto\n", OkfAttributesEditor.Write(doc, A("Document", "", " ", "c")));
            Assert.AreEqual("---\ntype: Document\nmde:\n  author: Ada\n---\ntesto\n", OkfAttributesEditor.Write(doc, A("Document")));
        }

        [TestMethod]
        public void Save_twice_without_changing_anything_more()
        {
            const string doc = "---\ntitle: T\nauthor: Ada\n---\ntesto\n";
            var once = OkfAttributesEditor.Write(doc, A("Document", "stable", "d: con due punti", "x"));
            Assert.AreEqual("---\ntype: Document\ntitle: T\nauthor: Ada\nstatus: stable\ndescription: 'd: con due punti'\ntags:\n- x\n---\ntesto\n", once);
            Assert.AreEqual(once, OkfAttributesEditor.Write(once, OkfAttributesEditor.Read(once)));
        }

        [TestMethod]
        public void Give_front_matter_to_a_document_that_has_none_and_keep_windows_line_endings()
        {
            Assert.AreEqual("---\ntype: Document\n---\n\n# Titolo\n", OkfAttributesEditor.Write("# Titolo\n", A("Document")));
            Assert.AreEqual("---\r\ntype: Slide\r\ntitle: T\r\nstatus: draft\r\n---\r\n# Uno\r\n",
                OkfAttributesEditor.Write("---\r\ntitle: T\r\n---\r\n# Uno\r\n", A("Slide", "draft")));
        }

        [TestMethod]
        public void Refuse_an_empty_type_a_status_outside_the_three_words_and_front_matter_that_cannot_be_read()
        {
            Assert.ThrowsExactly<InvalidOperationException>(() => OkfAttributesEditor.Write("# T\n", A(" ")));
            Assert.ThrowsExactly<InvalidOperationException>(() => OkfAttributesEditor.Write("# T\n", A("Document", "in corso")));
            Assert.ThrowsExactly<InvalidOperationException>(() => OkfAttributesEditor.Write("---\ntitle: a: b\n---\n# T\n", A("Document")));
        }

        [TestMethod]
        public void Read_nothing_from_a_document_without_front_matter()
        {
            var read = OkfAttributesEditor.Read("# T\n");
            Assert.IsNull(read.Type);
            Assert.AreEqual(0, read.Tags.Count);
        }
    }
}
