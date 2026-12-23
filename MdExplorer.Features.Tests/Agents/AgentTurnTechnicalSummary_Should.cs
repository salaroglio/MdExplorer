using System;
using System.IO;
using System.Linq;
using MdExplorer.Features.Agents;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MdExplorer.Features.Tests.Agents
{
    /// <summary>La riga tecnica di un turno nel log: dice che cosa non ha funzionato, mai di che cosa parlava il lavoro.</summary>
    [TestClass]
    public class AgentTurnTechnicalSummary_Should
    {
        [TestMethod]
        public void Tell_what_failed_without_names_paths_or_texts()
        {
            var diary = new AgentTurnDiary(null);
            var a = new AgentActivity { Id = Guid.NewGuid(), AgentName = "revisore-rossi", ProjectPath = "/lavoro/ClienteRossi", Engine = "Copilot", StartedAtUtc = DateTime.UtcNow, RunId = "r1" };
            diary.Open(a);
            diary.Append(a.Id, AgentTurnEvent.ToolStarted("1", "Legge docs/ClienteRossi/contratto.md", AgentToolPhrase.GroupRead));
            diary.Append(a.Id, AgentTurnEvent.ToolFinished("1", true, "ENOENT: no such file or directory, open 'docs/ClienteRossi/contratto.md'"));
            diary.Append(a.Id, AgentTurnEvent.ToolStarted("2", "Legge altro.md", AgentToolPhrase.GroupRead));
            diary.Append(a.Id, AgentTurnEvent.ToolFinished("2", false, null));
            diary.Append(a.Id, AgentTurnEvent.ToolStarted("3", "Esegue: paga --iban IT60", AgentToolPhrase.GroupShell));
            diary.Append(a.Id, AgentTurnEvent.ToolFinished("3", true, "qualcosa di ClienteRossi, exit code 3"));
            diary.Append(a.Id, AgentTurnEvent.KindMessage, "Mi fermo: il file contratto.md di ClienteRossi non esiste.");
            diary.Close(a.Id, "Completed", null, null);

            var line = AgentTurnTechnicalSummary.Describe(diary.Read(a.Id, 0), null, ownCopy: true);

            StringAssert.Contains(line, "read 2 (falliti 1: file-non-trovato [ENOENT] x1)");
            StringAssert.Contains(line, "ultimo strumento fallito: shell, non-classificato [exit code 3]");
            StringAssert.Contains(line, "indizi nella risposta: file-non-trovato");
            foreach (var secret in new[] { "Rossi", "contratto", "IBAN", "IT60", "docs/" })
                Assert.IsFalse(line.Contains(secret, StringComparison.OrdinalIgnoreCase), secret + " in: " + line);
        }

        [TestMethod]
        public void Tell_a_document_the_agent_cannot_see_in_its_copy()
        {
            var root = Directory.CreateTempSubdirectory("mde-tecnico-").FullName;
            try
            {
                var copy = Path.Combine(root, ".worktrees", "slot-1");
                Directory.CreateDirectory(Path.Combine(copy, "docs"));
                Directory.CreateDirectory(Path.Combine(root, "docs"));
                foreach (var f in new[] { Path.Combine(root, "docs", "a.md"), Path.Combine(copy, "docs", "a.md"), Path.Combine(root, "docs", "nuovo doc.md") })
                    File.WriteAllText(f, "x");

                var files = AgentTurnTechnicalSummary.FilesIn(
                    $"Leggi docs/a.md e `{Path.Combine(root, "docs", "nuovo doc.md")}`, scrivi docs/out/esito.md. Vedi https://x.it/p.html e docs/*.md", root, copy);

                Assert.AreEqual(1, files.InWorkFolder);
                Assert.AreEqual(1, files.OnlyInProject);
                Assert.AreEqual(1, files.Nowhere);
                CollectionAssert.AreEqual(new[] { ".md" }, files.OnlyInProjectTypes.ToArray());
            }
            finally { Directory.Delete(root, true); }
        }

        [TestMethod]
        [DataRow("Non trovo il documento dei requisiti: lavoro fermo.", "file-non-trovato")]
        [DataRow("Access to the path 'C:\\x' is denied.", "permesso-negato")]
        [DataRow("'pandoc' is not recognized as an internal or external command", "comando-non-trovato")]
        [DataRow("Unknown skill: revisione", "skill-mancante")]
        [DataRow("Ho finito la revisione, tutto in ordine.", "")]
        public void Recognise_the_kind_of_difficulty(string text, string expected)
            => Assert.AreEqual(expected, string.Join(",", AgentTurnTechnicalSummary.Classify(text)));
    }
}
