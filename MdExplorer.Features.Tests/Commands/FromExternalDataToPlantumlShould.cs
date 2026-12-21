using MdExplorer.Abstractions.Models;
using MdExplorer.Features.Commands;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.IO;
using System.Linq;

namespace MdExplorer.Features.Tests.Commands
{
    /// <summary>
    /// ```plantuml(@json, path) must expand into a plain ```plantuml block holding the content
    /// of the external file, because everything downstream (SVG, cache, interactivity, export)
    /// only knows about ordinary PlantUML blocks.
    /// </summary>
    [TestClass]
    public class FromExternalDataToPlantumlShould
    {
        private string _projectRoot;

        private const string SampleJson = "{\n  \"fruit\": \"Apple\",\n  \"nested\": { \"a\": 1 }\n}";

        [TestInitialize]
        public void CreateProjectOnDisk()
        {
            _projectRoot = Path.Combine(Path.GetTempPath(), "mde-plantuml-include-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.Combine(_projectRoot, "docs", "data"));

            File.WriteAllText(Path.Combine(_projectRoot, "docs", "servizi.json"), SampleJson);
            File.WriteAllText(Path.Combine(_projectRoot, "docs", "data", "nested.json"), SampleJson);
            File.WriteAllText(Path.Combine(_projectRoot, "root.json"), SampleJson);
            File.WriteAllText(Path.Combine(_projectRoot, "docs", "values.yaml"), "app: MdExplorer\nservizi:\n  db: localhost");
        }

        /// <summary>Le parole del diagramma di un workflow seguono la lingua dell'interfaccia: questi test le controllano in italiano.</summary>
        private static void Italian() => MdExplorer.Features.Services.UiText.Use(new MdExplorer.Features.Services.FixedUiLanguage("it"));

        [TestCleanup]
        public void RemoveProjectFromDisk()
        {
            MdExplorer.Features.Services.UiText.Use(null);
            try { Directory.Delete(_projectRoot, recursive: true); } catch { /* best effort */ }
        }

        private static FromExternalDataToPlantuml BuildCommand()
            => new FromExternalDataToPlantuml(NullLogger<FromExternalDataToPlantuml>.Instance);

        /// <summary>The document being rendered is docs/doc.md inside the temp project.</summary>
        private RequestInfo RequestForDocsFolder() => new RequestInfo
        {
            CurrentRoot = _projectRoot,
            CurrentQueryRequest = Path.Combine("docs", "doc.md"),
        };

        /// <summary>
        /// StringAssert.Contains runs the haystack through string.Format, and the braces of a
        /// JSON payload blow it up before the assertion is even evaluated. Assert on the plain
        /// bool instead, and keep the payload out of the failure message.
        /// </summary>
        private static void AssertContains(string haystack, string needle)
            => Assert.IsTrue(haystack != null && haystack.Contains(needle),
                             "the transformed markdown was expected to contain: " + needle);

        private string Transform(string markdown)
            => BuildCommand().TransformInNewMDFromMD(markdown, RequestForDocsFolder());

        [TestMethod]
        public void WrapTheExternalJsonInAStartjsonBlock()
        {
            var transformed = Transform("prima\n\n```plantuml(@json, ./servizi.json)\n```\n\ndopo");

            AssertContains(transformed, "```plantuml");
            AssertContains(transformed, "@startjson");
            AssertContains(transformed, "\"fruit\": \"Apple\"");
            AssertContains(transformed, "@endjson");
            Assert.IsFalse(transformed.Contains("plantuml(@json"),
                "the declaration must be gone: left in place, the PlantUML command would render it as diagram source");
            AssertContains(transformed, "prima");
            AssertContains(transformed, "dopo");
        }

        [TestMethod]
        public void PutTheBodyDirectivesBeforeTheData()
        {
            var transformed = Transform(
                "```plantuml(@json, ./servizi.json)\n#highlight \"nested\" / \"a\"\n```");

            var highlightAt = transformed.IndexOf("#highlight", StringComparison.Ordinal);
            var dataAt = transformed.IndexOf("\"fruit\"", StringComparison.Ordinal);
            var openAt = transformed.IndexOf("@startjson", StringComparison.Ordinal);

            Assert.IsTrue(highlightAt > openAt, "directives go after @startjson");
            Assert.IsTrue(highlightAt < dataAt, "directives must come BEFORE the data, or PlantUML ignores them");
        }

        [TestMethod]
        public void UseStartyamlForTheYamlDirective()
        {
            var transformed = Transform("```plantuml(@yaml, ./values.yaml)\n```");

            AssertContains(transformed, "@startyaml");
            AssertContains(transformed, "app: MdExplorer");
            AssertContains(transformed, "@endyaml");
        }

        [TestMethod]
        public void ResolveAPathInASubfolderOfTheDocument()
        {
            // Regression guard for path resolution: it must work on Linux too, where joining
            // segments back with a backslash (IHelper.NormalizePath) would not find the file.
            var transformed = Transform("```plantuml(@json, ./data/nested.json)\n```");

            AssertContains(transformed, "@startjson");
            AssertContains(transformed, "\"fruit\": \"Apple\"");
        }

        [TestMethod]
        public void ResolveALeadingSlashAgainstTheProjectRoot()
        {
            var transformed = Transform("```plantuml(@json, /root.json)\n```");

            AssertContains(transformed, "@startjson");
            AssertContains(transformed, "\"fruit\": \"Apple\"");
        }

        [TestMethod]
        public void ExpandEveryBlockOfTheDocument()
        {
            var transformed = Transform(
                "# titolo\n\n```plantuml(@json, ./servizi.json)\n```\n\ntesto in mezzo\n\n```plantuml(@yaml, ./values.yaml)\n```\n");

            AssertContains(transformed, "@startjson");
            AssertContains(transformed, "@startyaml");
            AssertContains(transformed, "testo in mezzo");
            Assert.IsFalse(transformed.Contains("plantuml(@"), "no declaration may survive the transform");
        }

        [TestMethod]
        public void ProduceABlockThePlantumlCommandCanRead()
        {
            // The contract between the two commands: FromPlantumlToSvg reads ```plantuml with
            // PlantumlFence. If our expansion did not match THAT regex, the diagram would
            // simply never be generated.
            var transformed = Transform("```plantuml(@json, ./servizi.json)\n#highlight \"nested\"\n```");

            var plantumlRegex = new System.Text.RegularExpressions.Regex(
                MdExplorer.Features.Commands.PlantumlFence.Body + @"(?:(?={){([^{]*)}|)",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase |
                System.Text.RegularExpressions.RegexOptions.Singleline);

            var matches = plantumlRegex.Matches(transformed);

            Assert.AreEqual(1, matches.Count, "the expansion must be visible to the PlantUML command");
            var diagramSource = matches[0].Groups[1].Value;
            AssertContains(diagramSource, "@startjson");
            AssertContains(diagramSource, "#highlight");
            AssertContains(diagramSource, "\"fruit\": \"Apple\"");
            AssertContains(diagramSource, "@endjson");
        }

        [TestMethod]
        public void LeaveAnOrdinaryPlantumlBlockAlone()
        {
            const string markdown = "```plantuml\n@startuml\nAlice -> Bob\n@enduml\n```";

            Assert.AreEqual(markdown, Transform(markdown),
                "a plain PlantUML block has nothing to do with this command");
        }

        [TestMethod]
        public void ExplainThatTheFileIsMissing()
        {
            var transformed = Transform("```plantuml(@json, ./manca.json)\n```");

            AssertContains(transformed, "mde-plantuml-include-error");
            AssertContains(transformed, "file not found");
            Assert.IsFalse(transformed.Contains("@startjson"), "no diagram may be produced from a missing file");
        }

        [TestMethod]
        public void RefuseAPathOutsideTheProject()
        {
            var transformed = Transform("```plantuml(@json, ../../../etc/passwd)\n```");

            AssertContains(transformed, "mde-plantuml-include-error");
            AssertContains(transformed, "goes outside the project folder");
        }

        [TestMethod]
        public void ExplainAnUnknownDirective()
        {
            var transformed = Transform("```plantuml(@xml, ./servizi.json)\n```");

            AssertContains(transformed, "mde-plantuml-include-error");
            AssertContains(transformed, "@xml");
            AssertContains(transformed, "@json");
        }

        [TestMethod]
        public void ExplainThatTheJsonIsBroken()
        {
            File.WriteAllText(Path.Combine(_projectRoot, "docs", "rotto.json"), "{ \"a\": }");

            var transformed = Transform("```plantuml(@json, ./rotto.json)\n```");

            AssertContains(transformed, "mde-plantuml-include-error");
            // HttpUtility.HtmlEncode turns the accented "è" into &#232;, so match the ASCII part.
            AssertContains(transformed, "not valid JSON");
        }

        [TestMethod]
        public void RefuseContentWithALineThatClosesTheFence()
        {
            // Three backticks in a row would close the generated fence early and the diagram would
            // come out truncated with no explanation — say it instead.
            File.WriteAllText(Path.Combine(_projectRoot, "docs", "backtick.json"), "{ \"cmd\": \"```ls```\" }");

            var transformed = Transform("```plantuml(@json, ./backtick.json)\n```");

            AssertContains(transformed, "mde-plantuml-include-error");
            AssertContains(transformed, "backtick");
        }

        [TestMethod]
        public void AcceptABacktickInsideTheText()
        {
            // C4: a backtick in the middle of a value no longer closes anything.
            File.WriteAllText(Path.Combine(_projectRoot, "docs", "inline.json"), "{ \"cmd\": \"`ls`\" }");

            var transformed = Transform("```plantuml(@json, ./inline.json)\n```");

            Assert.IsFalse(transformed.Contains("mde-plantuml-include-error"), transformed);
            AssertContains(transformed, "`ls`");
        }

        [TestMethod]
        public void KeepTheCssClassSuffixWorking()
        {
            // The PlantUML command reads {...} right after the closing fence: our expansion must
            // not get between the two, otherwise sizing classes would stop working.
            var transformed = Transform("```plantuml(@json, ./servizi.json)\n```{ .fullWidth }");

            var fenceEnd = transformed.LastIndexOf("```", StringComparison.Ordinal);
            var classAt = transformed.IndexOf("{ .fullWidth }", StringComparison.Ordinal);

            Assert.IsTrue(classAt > fenceEnd, "the class suffix must stay right after the closing fence");
        }
        private const string SmallWorkflow = @"{
  ""mde_workflow"": 4, ""title"": ""Prova"",
  ""variables"": { ""codice"": { ""description"": ""il bando"", ""from"": ""launch"" } },
  ""steps"": [
    { ""id"": ""ricerca"", ""agent"": ""cercatore"", ""title"": ""Cerca i bandi"", ""trigger"": { ""launch"": true } },
    { ""id"": ""tecnica"", ""agent"": ""tecnico"", ""trigger"": { ""after"": [""ricerca""] } },
    { ""id"": ""legale"", ""agent"": ""legale"", ""trigger"": { ""after"": [""ricerca""] } },
    { ""id"": ""sintesi"", ""agent"": ""cercatore"", ""trigger"": { ""after"": [""tecnica"", ""legale""] },
      ""brief"": ""Scrivi la sintesi."" }
  ],
  ""loops"": [ { ""id"": ""rifacimento"", ""steps"": [""tecnica""], ""until"": ""approved"", ""max"": 2, ""restart"": ""manual"" } ]
}";

        /// <summary>Le schede dei tre agenti del workflow piccolo: due nel posto solito, una altrove nel progetto.</summary>
        private void WriteSmallCards()
        {
            // Un agente, un lavoro: l'interfaccia a livello di a2a, gli ingressi come parametri del prompt.
            void Card(string relative, string name, string header, params string[] parameters)
            {
                var full = Path.Combine(_projectRoot, relative.Replace('/', Path.DirectorySeparatorChar));
                Directory.CreateDirectory(Path.GetDirectoryName(full));
                File.WriteAllText(full, $"---\na2a:\n  name: {name}\n{header}---\n"
                    + MdExplorer.Features.Tests.Agents.GaraDiProva.Prompt(name, "Lavora.", parameters));
            }
            Card(".github/agents/cercatore.agent.md", "cercatore", "  outputs:\n    - { id: ricerca, path: docs/ricerche/ricerca-*.md }\n");
            Card(".github/agents/tecnico.agent.md", "tecnico", "  outputs:\n    - { id: scheda, path: docs/schede/tecnica.md }\n", "CODICE — il bando");
            Card("altrove/legale.agent.md", "legale", "", "CODICE — il bando");
        }

        [TestMethod]
        public void DrawTheWorkflowFromTopToBottomEvenWhenTheBlockAsksOtherwise()
        {
            // 27/11/2026: un workflow grande con «left to right direction» nel blocco era largo 4.000 pixel e illeggibile.
            Italian();
            File.WriteAllText(Path.Combine(_projectRoot, "docs", "gara.workflow.json"), SmallWorkflow);
            WriteSmallCards();

            var transformed = Transform("```plantuml(@workflow, ./gara.workflow.json)\ntitle Il giro\nLeft To Right Direction\n```");

            AssertContains(transformed, "```plantuml\n@startuml\ntitle Il giro\ntop to bottom direction\n");
            Assert.IsFalse(transformed.ToLowerInvariant().Contains("left to right"), "la direzione scritta nel blocco non passa");
        }

        [TestMethod]
        public void DrawTheWorkflowStartWithWhoStartsItAndTheInitialVariables()
        {
            // 15/12/2026: il giro comincia dall'avvio del workflow, con le variabili che si scrivono nella finestra di avvio.
            Italian();
            File.WriteAllText(Path.Combine(_projectRoot, "docs", "gara.workflow.json"), SmallWorkflow
                .Replace(@"""title"": ""Prova"",", @"""title"": ""Prova"", ""launch"": { ""by"": ""Account manager"" },")
                .Replace(@"""from"": ""launch"" } },", @"""from"": ""launch"" }, ""capitolato"": { ""description"": ""il capitolato"", ""from"": ""launch"", ""type"": ""file"" } },"));
            WriteSmallCards();

            var transformed = Transform("```plantuml(@workflow, ./gara.workflow.json)\n```");

            AssertContains(transformed, "**Avvio del workflow**");
            AssertContains(transformed, "<&person> Account manager");
            AssertContains(transformed, "{codice}</size> <size:10><i>un testo</i>");
            AssertContains(transformed, "{capitolato}</size> <size:10><i>un documento</i>");
            AssertContains(transformed, "w_start --> s_ricerca");
            Assert.AreEqual(1, System.Text.RegularExpressions.Regex.Matches(transformed, "w_start -->").Count, "solo lo step che parte con l'avvio");
            // 15/12/2026: l'id dello step sotto il titolo, perché è così che lo citano il JSON e MarkAgent
            AssertContains(transformed, "<b>[[mde:.github/agents/cercatore.agent.md cercatore]]</b>\\n<size:10><font:monospaced>step: ricerca</font></size>\\n<size:10><i>titolo:</i></size> <size:11>Cerca i bandi</size>");
            AssertContains(transformed, "<font:monospaced>step: sintesi</font>");
            Assert.IsFalse(transformed.Contains("lo avvia il responsabile</i>"), "lo avvia sempre il responsabile: nel riquadro non dice niente");
        }

        [TestMethod]
        public void RemoveOnlyTheDirectionLinesFromTheBlock()
        {
            var kept = MdExplorer.Features.Agents.Workflow.WorkflowPlantuml.WithoutDirection(
                "title Il giro\r\n  left to right direction  \nskinparam ArrowColor red\ntop  to  bottom direction\n", out var removed);
            Assert.AreEqual("title Il giro\nskinparam ArrowColor red", kept);
            CollectionAssert.AreEqual(new[] { "left to right direction", "top  to  bottom direction" }, removed.ToList());
            Assert.AreEqual("", MdExplorer.Features.Agents.Workflow.WorkflowPlantuml.WithoutDirection(null, out var none));
            Assert.AreEqual(0, none.Count);
        }

        [TestMethod]
        public void DrawTheAgentsWorkflowWithLinksToCardsAndArtifacts()
        {
            Italian();
            File.WriteAllText(Path.Combine(_projectRoot, "docs", "gara.workflow.json"), SmallWorkflow);
            WriteSmallCards();

            var transformed = Transform("```plantuml(@workflow, ./gara.workflow.json)\ntitle Il giro\n```");

            AssertContains(transformed, "```plantuml\n@startuml\ntitle Il giro\n");
            AssertContains(transformed, "<i>titolo:</i></size> <size:11>Cerca i bandi</size>");
            AssertContains(transformed, "<b>[[mde:.github/agents/tecnico.agent.md tecnico]]</b>");
            AssertContains(transformed, "rectangle \"<&person> responsabile di tecnico · <i>avvia e approva</i>\" <<people>> as p_tecnica");
            AssertContains(transformed, "<b>[[mde:altrove/legale.agent.md legale]]</b>");
            Assert.IsFalse(transformed.Contains("[[mde:docs/schede/tecnica.md"), "un artefatto non ancora scritto non ha link");
            AssertContains(transformed, "file \"[[mdeview:tip{docs/schede/tecnica.md} tecnica]]\" as f_tecnica_0 #FFFFFF;line.dashed");
            AssertContains(transformed, "documento non ancora scritto");

            Directory.CreateDirectory(Path.Combine(_projectRoot, "docs", "schede"));
            File.WriteAllText(Path.Combine(_projectRoot, "docs", "schede", "tecnica.md"), "# scheda");
            var written = Transform("```plantuml(@workflow, ./gara.workflow.json)\n```");
            AssertContains(written, "file \"[[mde:docs/schede/tecnica.md{docs/schede/tecnica.md} scheda]]\" as f_tecnica_0");
            Assert.IsFalse(written.Contains("non ancora scritto"), "scritto, il file si apre e la legenda non ne parla");
            AssertContains(transformed, "hexagon \"attende tutti\"");
            AssertContains(transformed, "s_tecnica -[#D93025,dashed]-> s_tecnica");
            AssertContains(transformed, "al massimo 2 volte");
            AssertContains(transformed, "s_legale --> j_sintesi : finito");
            AssertContains(transformed, "s_tecnica --> j_sintesi : approvato");
            Assert.IsFalse(transformed.Contains("[[mde:docs/ricerche/ricerca-*.md"), "una famiglia di file non ha un file solo da aprire");
            Assert.IsFalse(transformed.Contains("\r"), "il diagramma è uguale su ogni sistema");
            Assert.IsFalse(transformed.Contains("plantuml(@workflow"));
        }

        [TestMethod]
        public void ShowTheErrorsInsteadOfDrawingABrokenWorkflow()
        {
            WriteSmallCards();
            File.WriteAllText(Path.Combine(_projectRoot, "docs", "rotto.workflow.json"),
                SmallWorkflow.Replace("\"brief\": \"Scrivi la sintesi.\"", "\"strat\": \"auto\", \"brief\": \"Scrivi la sintesi.\""));

            var transformed = Transform("```plantuml(@workflow, ./rotto.workflow.json)\n```");

            AssertContains(transformed, "mde-plantuml-include-error");
            AssertContains(transformed, "steps[3].strat");
            Assert.IsFalse(transformed.Contains("@startuml"), "un workflow sbagliato non si disegna: sembrerebbe giusto");
        }

        [TestMethod]
        public void ProduceAWorkflowBlockThePlantumlCommandCanRead()
        {
            WriteSmallCards();
            File.WriteAllText(Path.Combine(_projectRoot, "docs", "gara.workflow.json"), SmallWorkflow);
            var transformed = Transform("```plantuml(@workflow, ./gara.workflow.json)\n```");

            var plantumlRegex = new System.Text.RegularExpressions.Regex(
                MdExplorer.Features.Commands.PlantumlFence.Body + @"(?:(?={){([^{]*)}|)",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Singleline);
            var matches = plantumlRegex.Matches(transformed);

            Assert.AreEqual(1, matches.Count);
            AssertContains(matches[0].Groups[1].Value, "@enduml");
        }

        /// <summary>Il documento delle responsabilità della gara: i ruoli degli omini.</summary>
        private sealed class GaraOwnership : MdExplorer.Features.Agents.IOwnershipSource
        {
            public System.Collections.Generic.IReadOnlyList<MdExplorer.Features.Agents.OwnershipEntry> GetActiveOwnership(string projectPath) =>
                throw new AssertFailedException("il diagramma legge tutte le righe dei ruoli, anche quelle non prese");

            public string GetOwnershipDocFullPath(string projectPath) => System.IO.Path.Combine(projectPath, "responsabilita.md");

            public System.Collections.Generic.IReadOnlyList<MdExplorer.Features.Agents.OwnershipEntry> GetRoleRows(string projectPath) => new[]
            {
                new MdExplorer.Features.Agents.OwnershipEntry { Role = "Account manager", GitEmail = "anna@x.it", Agents = new[] { "account-manager", "responsabile-offerta" } },
                new MdExplorer.Features.Agents.OwnershipEntry { Role = "Responsabile tecnico", GitEmail = "marco@x.it", Agents = new[] { "responsabile-tecnico", "redattore-offerta" } },
                // Un ruolo che nessuno ha ancora preso: l'omino ha comunque il suo nome.
                new MdExplorer.Features.Agents.OwnershipEntry { Role = "Responsabile legale", Agents = new[] { "responsabile-legale" } },
                new MdExplorer.Features.Agents.OwnershipEntry { Role = "Direzione", GitEmail = "dir@x.it" },
            };
        }

        /// <summary>
        /// La gara nella forma «un agente, un lavoro», ridotta a due schede di responsabili: ciò che il diagramma a
        /// mano mostrava (persone, documenti letti e scritti, pulsante, attesa, decisione) ora viene dal workflow e dalle schede.
        /// </summary>
        private const string GaraWorkflow = @"{
  ""mde_workflow"": 4, ""title"": ""Gara"",
  ""variables"": {
    ""codice"": { ""description"": ""il bando"", ""from"": ""ricerca.avvia-giro"" },
    ""capitolato"": { ""description"": ""il documento di gara"", ""from"": ""ricerca.avvia-giro"" },
    ""ricerca"": { ""description"": ""la ricerca"", ""from"": ""ricerca.avvia-giro"" } },
  ""steps"": [
    { ""id"": ""ricerca"", ""agent"": ""account-manager"", ""title"": ""Cerca i bandi"", ""trigger"": { ""launch"": true } },
    { ""id"": ""tecnica"", ""agent"": ""responsabile-tecnico"", ""title"": ""Scheda tecnica"",
      ""trigger"": { ""reply"": ""avvia-giro"", ""to"": ""ricerca"" },
      ""inputs"": { ""criterio"": ""2 — competenza"" } },
    { ""id"": ""contratto"", ""agent"": ""responsabile-legale"", ""title"": ""Scheda contrattuale"",
      ""trigger"": { ""reply"": ""avvia-giro"", ""to"": ""ricerca"" }, ""approval"": { ""by"": ""Direzione"" },
      ""inputs"": { ""criterio"": ""4 — rischio contrattuale"" } },
    { ""id"": ""sintesi"", ""agent"": ""responsabile-offerta"", ""title"": ""Sintesi per decidere"",
      ""trigger"": { ""after"": [""tecnica"", ""contratto""], ""wait"": ""all"" },
      ""inputs"": { ""schede"": { ""from"": [""tecnica.scheda"", ""contratto.scheda""] } } },
    { ""id"": ""decisione"", ""person"": ""Account manager"", ""title"": ""Decidi se partecipare"", ""trigger"": { ""after"": [""sintesi""] },
      ""task"": ""Leggi la sintesi sul bando {codice} e decidi."", ""inputs"": { ""sintesi"": { ""from"": ""sintesi.sintesi"" } },
      ""outcomes"": [ { ""id"": ""partecipa"", ""label"": ""Partecipiamo"" }, { ""id"": ""rinuncia"", ""label"": ""Non partecipiamo"" } ] },
    { ""id"": ""offerta"", ""agent"": ""redattore-offerta"", ""title"": ""Offerta tecnica"",
      ""trigger"": { ""reply"": ""partecipa"", ""to"": ""decisione"" },
      ""inputs"": { ""documento"": { ""from"": ""ricerca.ricerca"" } } }
  ],
  ""loops"": [ { ""id"": ""rifacimento"", ""steps"": [""tecnica"", ""contratto""], ""until"": ""approved"", ""restart"": ""manual"" } ]
}";

        private void WriteGara()
        {
            void Write(string relative, string text)
            {
                var full = Path.Combine(_projectRoot, relative.Replace('/', Path.DirectorySeparatorChar));
                Directory.CreateDirectory(Path.GetDirectoryName(full));
                File.WriteAllText(full, text);
            }
            Write("docs/gara.workflow.json", GaraWorkflow);
            Write("docs/registro-bandi.md", "# Registro\n");
            string Prompt(params string[] parameters) => MdExplorer.Features.Tests.Agents.GaraDiProva.Prompt("Lavoro", "Lavora.", parameters);
            Write(".github/agents/account-manager.agent.md", @"---
a2a:
  name: account-manager
  reads:
    - { path: docs/portale/bandi.md, note: i bandi del committente }
    - { path: docs/registro-bandi.md, note: i bandi già visti }
    - { path: docs/profilo.md, section: Criteri, note: i cinque criteri }
  outputs:
    - { id: ricerca, path: docs/ricerche/ricerca-*.md, note: con una domanda per ciascuno }
    - { id: capitolato, path: docs/documenti/*-capitolato.md, action: downloads, note: scaricato col programma }
  replies:
    - id: avvia-giro
      label: Avvia il giro su {codice}
      description: Parte la valutazione del bando {codice}.
      message: avvia {codice}
      values: [codice, capitolato, ricerca]
---
" + Prompt());
            Write(".github/agents/responsabile-offerta.agent.md", @"---
a2a:
  name: responsabile-offerta
  outputs:
    - { id: sintesi, path: docs/schede/sintesi.md, note: ""i cinque criteri, con la fonte"" }
    - { id: registro, path: docs/registro-bandi.md, action: updates, note: la riga del bando }
---
" + Prompt("CODICE — il bando", "SCHEDE — le schede approvate"));
            string Responsible(string name, string section, string file) => $@"---
a2a:
  name: {name}
  reads:
    - {{ path: docs/profilo.md, section: {section} }}
  outputs:
    - {{ id: scheda, path: docs/schede/{file}.md }}
---
" + Prompt("CODICE — il bando", "CAPITOLATO — il documento di gara", "CRITERIO — il tuo criterio");
            Write(".github/agents/responsabile-tecnico.agent.md", Responsible("responsabile-tecnico", "Tecnica", "tecnica"));
            Write(".github/agents/responsabile-legale.agent.md", Responsible("responsabile-legale", "Contratti", "contrattuale"));
            Write(".github/agents/redattore-offerta.agent.md", @"---
a2a:
  name: redattore-offerta
  outputs:
    - { id: offerta, path: docs/schede/offerta.md }
---
" + Prompt("CODICE — il bando", "DOCUMENTO — la ricerca"));
        }

        [TestMethod]
        public void KeepTheAgentsSkillsInOneRowThatCarriesTheirList()
        {
            // 01/12/2026: sette skill per passo nascondevano i due documenti che contano. Le skill sono affare dell'agente:
            // nel diagramma stanno in una riga; la vista apre il loro elenco in un riquadro sopra il disegno.
            Italian();
            WriteGara();
            var card = Path.Combine(_projectRoot, ".github", "agents", "account-manager.agent.md");
            var registry = "    - { path: docs/registro-bandi.md, note: i bandi già visti }";
            var text = File.ReadAllText(card);
            Assert.IsTrue(text.Contains(registry), "la scheda del test è cambiata");
            File.WriteAllText(card, text.Replace(registry, registry +
                "\n    - { path: .github/skills/mde-doc/SKILL.md, note: il formato }\n    - { path: .github/skills/acme-bandi/SKILL.md }"));
            var command = new FromExternalDataToPlantuml(NullLogger<FromExternalDataToPlantuml>.Instance, new GaraOwnership());

            var drawn = command.TransformInNewMDFromMD("```plantuml(@workflow, ./gara.workflow.json)\n```", RequestForDocsFolder());
            Assert.IsFalse(drawn.Contains("mde-plantuml-include-error"), drawn);
            Assert.IsFalse(drawn.Contains("mde:.github/skills/"), "le skill non si elencano nel diagramma");
            AssertContains(drawn, "[[mde:docs/registro-bandi.md{docs/registro-bandi.md} Registro]]");

            // La riga porta l'elenco per il riquadro che la vista apre: percorso, nome e nota di ogni skill.
            var row = System.Text.RegularExpressions.Regex.Match(drawn, @"\[\[mdeview:workflow-skills/([A-Za-z0-9_-]+)\{Mostra le skill: mde-doc, acme-bandi\} ▸ 2 skill dell'agente\]\]");
            Assert.IsTrue(row.Success, drawn);
            var data = row.Groups[1].Value.Replace('-', '+').Replace('_', '/');
            data = data.PadRight(data.Length + (4 - data.Length % 4) % 4, '=');
            using var skills = System.Text.Json.JsonDocument.Parse(System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(data)));
            Assert.AreEqual(2, skills.RootElement.GetArrayLength());
            Assert.AreEqual(".github/skills/mde-doc/SKILL.md", skills.RootElement[0].GetProperty("p").GetString());
            Assert.AreEqual("mde-doc", skills.RootElement[0].GetProperty("n").GetString());
            Assert.AreEqual("il formato", skills.RootElement[0].GetProperty("t").GetString());
            Assert.AreEqual("acme-bandi", skills.RootElement[1].GetProperty("n").GetString());
        }

        [TestMethod]
        public void DrawTheRolesTheDocumentsTheButtonsAndThePersonStepsOfTheGara()
        {
            Italian();
            WriteGara();
            var command = new FromExternalDataToPlantuml(NullLogger<FromExternalDataToPlantuml>.Instance, new GaraOwnership());
            var transformed = command.TransformInNewMDFromMD("```plantuml(@workflow, ./gara.workflow.json)\n```", RequestForDocsFolder());
            Console.WriteLine(transformed);
            Assert.IsFalse(transformed.Contains("mde-plantuml-include-error"), transformed);

            // Le persone di un passo in UN riquadro (i ruoli di responsabilita.md, con che cosa fanno), e i documenti che legge in
            // UN riquadro, uno per riga: affiancati allargavano ogni livello e il diagramma usciva orizzontale (27/11/2026).
            AssertContains(transformed, "rectangle \"<&person> Account manager · <i>avvia e approva</i>\" <<people>> as p_ricerca");
            AssertContains(transformed, "rectangle \"<&person> Responsabile tecnico · <i>avvia e approva</i>\" <<people>> as p_tecnica");
            AssertContains(transformed, "rectangle \"<&person> Responsabile legale · <i>avvia</i>\\n<&check> Direzione · <i>approva</i>\" <<people>> as p_contratto");
            AssertContains(transformed, "p_contratto --> s_contratto\n");
            AssertContains(transformed, "rectangle \"<&person> Account manager · <i>avvia e approva</i>\" <<people>> as p_sintesi");
            Assert.IsFalse(transformed.Contains("actor "), "niente omini affiancati");
            Assert.IsFalse(transformed.Contains("pa_"), "chi approva sta nel riquadro delle persone dello step");

            // In verde i documenti letti, dalla cartella del workflow, con il capitolo e la nota, ciascuno col suo link; in lilla
            // quelli consegnati, col verbo.
            AssertContains(transformed, "file \"[[mde:docs/portale/bandi.md{docs/portale/bandi.md} bandi]] <size:10><i>— i bandi del committente</i></size>\\n[[mde:docs/registro-bandi.md{docs/registro-bandi.md} Registro]]");
            AssertContains(transformed, "file \"[[mde:docs/profilo.md{docs/profilo.md} profilo]]\\n<size:10>   ↳ Tecnica</size>\" <<input>> as r_tecnica\n");
            AssertContains(transformed, "r_ricerca ..> s_ricerca : legge");
            Assert.AreEqual(1, System.Text.RegularExpressions.Regex.Matches(transformed, "r_ricerca \\.\\.>").Count, "un riquadro e una freccia per i documenti dello step");
            AssertContains(transformed, "s_ricerca ..> f_ricerca_1 : scarica");
            AssertContains(transformed, "s_sintesi ..> f_sintesi_1 : aggiorna");
            AssertContains(transformed, "file \"[[mde:docs/registro-bandi.md{docs/registro-bandi.md} Registro]]\\n<size:10><i>la riga del bando</i></size>\" as f_sintesi_1");

            // Il pulsante con la sua etichetta e chi lo preme; l'incarico sulla freccia.
            AssertContains(transformed, "hexagon \"pulsante «Avvia il giro su {codice}»\\n<size:10><font:monospaced>avvia-giro</font></size>\\n<size:10>lo preme Account manager</size>\" as b_ricerca_avvia_giro");
            AssertContains(transformed, "s_ricerca --> b_ricerca_avvia_giro");
            AssertContains(transformed, "b_ricerca_avvia_giro --> s_tecnica : incarico: criterio «2 — competenza»,\\ncodice, capitolato");

            // Le schede ricevute con «from» portano la freccia dal file approvato.
            AssertContains(transformed, "f_tecnica_0 --> j_sintesi : approvato");
            AssertContains(transformed, "j_sintesi --> s_sintesi : incarico: codice");
            AssertContains(transformed, "f_sintesi_0 --> s_decisione : approvato");

            // Il passo della persona, i suoi esiti, e ciò che parte da un esito.
            AssertContains(transformed, "rectangle \"**Decidi se partecipare**\\n<size:10><font:monospaced>step: decisione</font></size>\\n<size:11><&person> Account manager</size>");
            AssertContains(transformed, "hexagon \"esito «Non partecipiamo»\\n<size:10><font:monospaced>rinuncia</font></size>\" as o_decisione_rinuncia");
            AssertContains(transformed, "o_decisione_partecipa --> s_offerta : incarico: codice");
            AssertContains(transformed, "f_ricerca_0 ..> s_offerta : riceve");
            AssertContains(transformed, "tocca a una persona: lo chiude con un esito");
        }

        [TestMethod]
        public void DrawTheWordsOfTheDiagramInTheLanguageOfTheInterface()
        {
            MdExplorer.Features.Services.UiText.Use(new MdExplorer.Features.Services.FixedUiLanguage("en"));
            WriteGara();
            var command = new FromExternalDataToPlantuml(NullLogger<FromExternalDataToPlantuml>.Instance, new GaraOwnership());
            var transformed = command.TransformInNewMDFromMD("```plantuml(@workflow, ./gara.workflow.json)\n```", RequestForDocsFolder());
            Assert.IsFalse(transformed.Contains("mde-plantuml-include-error"), transformed);

            // Le parole di MDE in inglese; i nomi (passi, pulsanti, esiti, note) restano quelli dei file.
            AssertContains(transformed, "<&person> Account manager · <i>starts and approves</i>");
            AssertContains(transformed, "r_ricerca ..> s_ricerca : reads");
            AssertContains(transformed, "s_ricerca ..> f_ricerca_1 : downloads");
            AssertContains(transformed, "hexagon \"button «Avvia il giro su {codice}»\\n<size:10><font:monospaced>avvia-giro</font></size>\\n<size:10>pressed by Account manager</size>\"");
            AssertContains(transformed, "b_ricerca_avvia_giro --> s_tecnica : assignment: criterio «2 — competenza»,\\ncodice, capitolato");
            AssertContains(transformed, "f_tecnica_0 --> j_sintesi : approved");
            AssertContains(transformed, "hexagon \"outcome «Non partecipiamo»\\n<size:10><font:monospaced>rinuncia</font></size>\"");
            AssertContains(transformed, "a person's turn: they close it with an outcome");
            foreach (var italian in new[] { " : legge", "tocca a una persona", "incarico:", "lo preme", "attende tutti", "a mano" })
                Assert.IsFalse(transformed.Contains(italian), $"'{italian}' è rimasto in italiano:\n{transformed}");
        }

        [TestMethod]
        public void TakeTheRolesInEveryVariantTheFactoryBuilds()
        {
            // La fabbrica dei comandi passa i servizi per NOME di parametro del primo costruttore: una variante (pagina, PDF,
            // markdown) senza «ownership» disegnerebbe gli omini senza ruolo, in silenzio (visto nella prova di F8).
            var variants = typeof(FromExternalDataToPlantuml).Assembly.GetTypes()
                .Where(t => typeof(FromExternalDataToPlantuml).IsAssignableFrom(t) && !t.IsAbstract).ToList();
            Assert.IsTrue(variants.Count >= 3, "pagina, PDF e markdown");
            foreach (var t in variants)
                Assert.IsTrue(t.GetConstructors()[0].GetParameters().Any(p => p.Name == "ownership"), t.Name + " non riceve i ruoli");
        }

        [TestMethod]
        public void DrawAForLoopAsAThickBlueArrowWithItsRounds()
        {
            Italian();
            var forLoop = SmallWorkflow.Replace("\"until\": \"approved\", \"max\": 2, \"restart\": \"manual\"", "\"times\": 3");
            Assert.AreNotEqual(SmallWorkflow, forLoop, "la sostituzione del test non trova il ciclo");
            File.WriteAllText(Path.Combine(_projectRoot, "docs", "for.workflow.json"), forLoop);
            WriteSmallCards();

            var transformed = Transform("```plantuml(@workflow, ./for.workflow.json)\n```");

            AssertContains(transformed, "s_tecnica -[#1A73E8,bold]-> s_tecnica : ×3");
            AssertContains(transformed, "3 giri, ciascuno approvato");
        }
    }
}
