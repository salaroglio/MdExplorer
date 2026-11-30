using System;
using System.Linq;
using System.Text.Json;
using MdExplorer.Features.Agents;
using MdExplorer.Features.Services;
using MdExplorer.Features.Services.AI;
using MdExplorer.Features.Services.AI.ChatHistory;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MdExplorer.Features.Tests.Agents
{
    /// <summary>
    /// 30/11/2026: il diario di un agente della città era illeggibile — nomi interni degli strumenti con percorsi interi
    /// («view · /…/docs/note.md») e, a parte, un «↳ ok» per ogni fine, senza dire di che cosa. Ora una frase per strumento,
    /// uguale per i quattro motori, e la fine aggiorna la voce dell'inizio.
    /// </summary>
    [TestClass]
    public class AgentToolPhrase_Should
    {
        private const string Wd = "/p/proj";

        [TestInitialize]
        public void Italian() => UiText.Use(new FixedUiLanguage("it"));

        [TestCleanup]
        public void Reset() => UiText.Use(null);

        private static JsonElement Args(string json) => JsonDocument.Parse(json).RootElement.Clone();

        private static string Say(string tool, string json, string mcpServer = null)
            => AgentToolPhrase.Describe(tool, json == null ? null : Args(json), Wd, mcpServer).Phrase;

        [TestMethod]
        public void Say_the_same_reading_for_the_four_engines_with_the_path_relative_to_the_project()
        {
            Assert.AreEqual("Legge docs/note.md", Say("view", "{\"path\":\"/p/proj/docs/note.md\"}"), "Copilot");
            Assert.AreEqual("Legge docs/note.md", Say("Read", "{\"file_path\":\"/p/proj/docs/note.md\"}"), "Claude Code");
            Assert.AreEqual("Legge docs/note.md", Say("read", "{\"filePath\":\"/p/proj/docs/note.md\"}"), "opencode");
            Assert.AreEqual("Legge /altrove/nota.md", Say("view", "{\"path\":\"/altrove/nota.md\"}"), "fuori dal progetto resta com'è");
        }

        [TestMethod]
        public void Say_searches_commands_and_changes_in_words()
        {
            Assert.AreEqual("Cerca i file docs/**/*.md", Say("glob", "{\"pattern\":\"docs/**/*.md\"}"));
            Assert.AreEqual("Cerca «TODO» in src", Say("Grep", "{\"pattern\":\"TODO\",\"path\":\"/p/proj/src\"}"));
            Assert.AreEqual("Esegue: npm test", Say("bash", "{\"command\":\"npm test\",\"description\":\"Run tests\"}"));
            Assert.AreEqual("Esegue: git status", Say("shell", "{\"command\":[\"git\",\"status\"]}"), "Codex manda il comando a parole");
            Assert.AreEqual("Crea riassunto.md", Say("create", "{\"path\":\"/p/proj/riassunto.md\",\"file_text\":\"testo lungo\"}"));
            Assert.AreEqual("Modifica docs/a.md, b.md", Say("edit", "{\"changes\":[{\"path\":\"/p/proj/docs/a.md\"},{\"path\":\"/p/proj/b.md\"}]}"), "Codex");
            Assert.AreEqual("Modifica src/x.cs", Say("apply_patch", "{\"input\":\"*** Begin Patch\\n*** Update File: src/x.cs\\n@@\\n*** End Patch\"}"));
            Assert.AreEqual("Legge la pagina https://example.com", Say("WebFetch", "{\"url\":\"https://example.com\",\"prompt\":\"riassumi\"}"));
            Assert.AreEqual("Ora: Exploring the documents", Say("report_intent", "{\"intent\":\"Exploring the documents\"}"));
            Assert.AreEqual("Affida un compito a un sotto-agente: Trova i test", Say("Task", "{\"description\":\"Trova i test\",\"prompt\":\"…\"}"));
        }

        [TestMethod]
        public void Name_the_mcp_server_however_the_engine_writes_it()
        {
            Assert.AreEqual("Usa mdexplorer/search_documents", Say("mcp__mdexplorer__search_documents", "{}"), "Claude Code");
            Assert.AreEqual("Usa mdexplorer/search_documents", Say("mdexplorer/search_documents", null), "Codex");
            Assert.AreEqual("Usa mdexplorer/search_documents", Say("search_documents", "{}", mcpServer: "mdexplorer"), "Copilot");
        }

        [TestMethod]
        public void Still_say_something_for_a_tool_it_does_not_know()
        {
            Assert.AreEqual("Usa lo strumento quota · /tmp/x", Say("quota", "{\"path\":\"/tmp/x\"}"));
            Assert.AreEqual("Usa lo strumento senza nome", Say(null, null));
        }

        [TestMethod]
        public void Speak_the_language_of_the_interface()
        {
            UiText.Use(new FixedUiLanguage("en"));
            Assert.AreEqual("Reads docs/note.md", Say("view", "{\"path\":\"/p/proj/docs/note.md\"}"));
        }

        [TestMethod]
        public void Tell_only_what_went_wrong_at_the_end()
        {
            Assert.IsNull(AgentToolPhrase.Outcome(false, "./docs/note.md\n./docs/a.md"), "un successo: la spunta basta");
            Assert.AreEqual("Path does not exist", AgentToolPhrase.Outcome(true, "\n Path does not exist\nstack…"));
        }

        [TestMethod]
        public void Turn_the_records_of_claude_codex_and_opencode_into_start_and_end_of_the_same_call()
        {
            var start = AgentToolPhrase.EventOf(ChatToolRecord.Call("Read", "c1", Args("{\"file_path\":\"/p/proj/a.md\"}")), Wd).Value;
            var end = AgentToolPhrase.EventOf(ChatToolRecord.Result("Read", "c1", "Errore: file mancante", null, isError: true), Wd).Value;

            Assert.AreEqual((AgentTurnEvent.KindTool, "Legge a.md", "c1", AgentTurnEvent.StatusRunning, AgentToolPhrase.GroupRead),
                (start.Kind, start.Text, start.CallId, start.Status, start.Group));
            Assert.AreEqual((AgentTurnEvent.KindToolEnd, "c1", AgentTurnEvent.StatusFailed, "Errore: file mancante"),
                (end.Kind, end.CallId, end.Status, end.Detail));
            Assert.IsNull(AgentToolPhrase.EventOf(null, Wd));
        }
    }

    [TestClass]
    public class AgentTurnDiaryTools_Should
    {
        [TestInitialize]
        public void Italian() => UiText.Use(new FixedUiLanguage("it"));

        [TestCleanup]
        public void Reset() => UiText.Use(null);

        private static (AgentTurnDiary diary, AgentActivity turn) Open()
        {
            var diary = new AgentTurnDiary(null);
            var turn = new AgentActivity { Id = Guid.NewGuid(), AgentName = "riassunto", ProjectPath = "/p/proj", Engine = "Copilot", StartedAtUtc = DateTime.UtcNow };
            diary.Open(turn);
            return (diary, turn);
        }

        private static string Show(AgentTurnDiaryView view)
            => string.Join(";", view.Entries.Select(e => e.Kind + "|" + e.Text + (e.Status != null ? "|" + e.Status : "") + (e.Detail != null ? "|" + e.Detail : "")));

        [TestMethod]
        public void Put_the_outcome_on_the_entry_of_the_tool_instead_of_a_line_of_its_own()
        {
            var (diary, turn) = Open();
            diary.Append(turn.Id, AgentTurnEvent.ToolStarted("a", "Legge docs/note.md", AgentToolPhrase.GroupRead));
            diary.Append(turn.Id, AgentTurnEvent.ToolStarted("b", "Legge docs/offerta.md", AgentToolPhrase.GroupRead));
            var before = diary.Read(turn.Id, 0).Version;
            // Finiscono in ordine diverso da come sono partiti: ognuno trova il suo.
            diary.Append(turn.Id, AgentTurnEvent.ToolFinished("b", failed: true, detail: "Path does not exist"));
            diary.Append(turn.Id, AgentTurnEvent.ToolFinished("a", failed: false, detail: null));

            Assert.AreEqual("tool|Legge docs/note.md|done;tool|Legge docs/offerta.md|failed|Path does not exist", Show(diary.Read(turn.Id, 0)));
            Assert.AreEqual(2, diary.Read(turn.Id, before).Entries.Count, "chi rilegge «dopo la versione N» riceve le voci aggiornate");
            Assert.AreEqual(AgentToolPhrase.GroupRead, diary.Read(turn.Id, 0).Entries[0].Group);
        }

        [TestMethod]
        public void Show_an_end_without_its_start_only_when_it_failed()
        {
            var (diary, turn) = Open();
            diary.Append(turn.Id, AgentTurnEvent.ToolFinished(null, failed: false, detail: null));
            diary.Append(turn.Id, AgentTurnEvent.ToolFinished("ignota", failed: true, detail: "permesso negato"));

            Assert.AreEqual("tool|Uno strumento non è riuscito: permesso negato|failed", Show(diary.Read(turn.Id, 0)));
        }

        [TestMethod]
        public void Keep_accepting_the_plain_lines_of_before()
        {
            var (diary, turn) = Open();
            diary.Append(turn.Id, AgentTurnEvent.KindTool, "glob · *.md");

            Assert.AreEqual("tool|glob · *.md", Show(diary.Read(turn.Id, 0)), "nessuno stato: il pannello la mostra come prima");
        }

        /// <summary>
        /// Gli eventi veri di un turno di Copilot CLI 1.0.117 (30/11/2026: «leggi i documenti in docs/ e scrivi un riassunto»),
        /// con percorsi e nomi inventati: prima davano «glob · …», «↳ ok», «view · …», «view · …», «↳ ok», «↳ ok»…
        /// </summary>
        [TestMethod]
        public void Read_a_real_copilot_turn()
        {
            var lines = new[]
            {
                "{\"type\":\"tool.execution_start\",\"data\":{\"toolCallId\":\"t1\",\"toolName\":\"glob\",\"arguments\":{\"pattern\":\"docs/**/*.md\"},\"toolTitle\":\"Finding files\"}}",
                "{\"type\":\"tool.execution_complete\",\"data\":{\"toolCallId\":\"t1\",\"success\":true,\"result\":{\"content\":\"./docs/note.md\\n./docs/clienti/offerta.md\"}}}",
                "{\"type\":\"tool.execution_start\",\"data\":{\"toolCallId\":\"t2\",\"toolName\":\"view\",\"arguments\":{\"path\":\"/p/proj/docs/note.md\"}}}",
                "{\"type\":\"tool.execution_start\",\"data\":{\"toolCallId\":\"t3\",\"toolName\":\"view\",\"arguments\":{\"path\":\"/p/proj/docs/clienti/offerta.md\"}}}",
                "{\"type\":\"tool.execution_complete\",\"data\":{\"toolCallId\":\"t3\",\"success\":true,\"result\":\"{\\\"content\\\":\\\"# Offerta\\\"}\"}}",
                "{\"type\":\"tool.execution_complete\",\"data\":{\"toolCallId\":\"t2\",\"success\":true,\"result\":\"{\\\"content\\\":\\\"# Note\\\"}\"}}",
                "{\"type\":\"tool.execution_start\",\"data\":{\"toolCallId\":\"t4\",\"toolName\":\"create\",\"arguments\":{\"path\":\"/p/proj/riassunto.md\",\"file_text\":\"Offerta per Acme.\"}}}",
                "{\"type\":\"tool.execution_complete\",\"data\":{\"toolCallId\":\"t4\",\"success\":true,\"fileEdits\":[{\"path\":\"/p/proj/riassunto.md\",\"kind\":\"create\"}]}}",
                "{\"type\":\"assistant.message_delta\",\"data\":{\"deltaContent\":\"Ho creato riassunto.md.\"}}",
            };
            var (diary, turn) = Open();
            foreach (var line in lines)
                if (CopilotCliProvider.TurnEventOf(line, "/p/proj") is { } e) diary.Append(turn.Id, e);

            Assert.AreEqual(
                "tool|Cerca i file docs/**/*.md|done;tool|Legge docs/note.md|done;tool|Legge docs/clienti/offerta.md|done;tool|Crea riassunto.md|done;message|Ho creato riassunto.md.",
                Show(diary.Read(turn.Id, 0)));
        }
    }
}
