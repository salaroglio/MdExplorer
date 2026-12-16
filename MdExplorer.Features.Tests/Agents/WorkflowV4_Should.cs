using System;
using System.Collections.Generic;
using System.Linq;
using MdExplorer.Features.Agents.Workflow;
using MdExplorer.Features.Agents.Workflow.Scheduler;
using MdExplorer.Features.Services;
using MdExplorer.Features.Yaml;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MdExplorer.Features.Tests.Agents
{
    /// <summary>
    /// Il formato del metodo «prima il workflow, poi gli agenti» (sprint 2026-11-30, F1): <c>mde_workflow: 4</c>, ogni
    /// variabile dice da dove viene, la scheda dichiara i valori che un lavoro calcola, e lo stesso nome collega da solo
    /// (il controllo lo mostra come info). La v3 e la forma di prima non si leggono più (08/12/2026).
    /// </summary>
    [TestClass]
    public class WorkflowV4_Should
    {
        [TestInitialize]
        public void Italian() => UiText.Use(new FixedUiLanguage("it"));

        [TestCleanup]
        public void Reset() => UiText.Use(null);

        private const string Workflow = @"{
  ""mde_workflow"": 4, ""title"": ""Collaudo"",
  ""variables"": {
    ""iniziativa"": { ""description"": ""L'iniziativa da collaudare"", ""from"": ""launch"" },
    ""documenti"":  { ""description"": ""I requisiti"", ""from"": ""launch"" },
    ""rischio"":    { ""description"": ""Il livello di rischio"", ""from"": ""rischi"" },
    ""soglia"":     { ""description"": ""La soglia di accettazione"", ""from"": ""rischi"" },
    ""decisione"":  { ""description"": ""Che cosa si fa"", ""from"": ""decidi.procedi"" }
  },
  ""steps"": [
    { ""id"": ""perimetro"", ""agent"": ""capo"", ""title"": ""Delimitare"", ""trigger"": { ""launch"": true },
      ""inputs"": { ""requisiti"": ""{documenti}"" } },
    { ""id"": ""rischi"", ""agent"": ""analista"", ""trigger"": { ""after"": [""perimetro""] },
      ""values"": { ""livello"": ""soglia"" } },
    { ""id"": ""decidi"", ""person"": ""Responsabile"", ""title"": ""Decidere"", ""task"": ""Decidi con rischio {rischio} e soglia {soglia}."",
      ""trigger"": { ""after"": [""rischi""] },
      ""outcomes"": [ { ""id"": ""procedi"", ""label"": ""Procedi"", ""values"": [""decisione""] } ] },
    { ""id"": ""comunica"", ""person"": ""Responsabile"", ""task"": ""Comunica la decisione: {decisione}."",
      ""trigger"": { ""reply"": ""procedi"", ""to"": ""decidi"" },
      ""outcomes"": [ { ""id"": ""fatto"", ""label"": ""Fatto"" } ] }
  ]
}";

        private static readonly string Capo = @"---
a2a:
  name: capo
---
# Capo
" + GaraDiProva.Prompt("Delimita il collaudo", "Delimita <iniziativa> sui requisiti <requisiti>.", "INIZIATIVA — l'iniziativa", "REQUISITI — i documenti dei requisiti");

        private static readonly string Analista = @"---
a2a:
  name: analista
  values:
    - { id: rischio, description: ""il livello di rischio: basso, medio o alto"" }
    - { id: livello, description: la soglia proposta }
---
# Analista
" + GaraDiProva.Prompt("Valuta i rischi", "Valuta i rischi di <iniziativa>.", "INIZIATIVA — l'iniziativa");

        private static WorkflowCardSet Cards(string analista = null)
        {
            var parser = new YamlAgentCardParser();
            var set = new WorkflowCardSet();
            foreach (var (name, text) in new[] { ("capo", Capo), ("analista", analista ?? Analista) })
            {
                var card = parser.GetDescriptor(text);
                Assert.IsTrue(card.IsValid, card.RegistrationError);
                set.Agents[name] = new WorkflowCard { Path = $".github/agents/{name}.agent.md", Skills = card.Card.Skills.ToList(), Replies = card.Card.Replies?.ToList() ?? new(), Prompt = card.Prompt };
            }
            return set;
        }

        private static (WorkflowDescriptor Wf, IList<WorkflowIssue> Issues) Bind(string json, WorkflowCardSet cards = null)
        {
            var r = WorkflowParser.Parse(json);
            Assert.IsTrue(r.IsValid, string.Join("\n", r.Issues));
            return (r.Descriptor, WorkflowBinder.Bind(r.Descriptor, cards ?? Cards()));
        }

        private static WorkflowIssue OnlyError(string json)
        {
            var r = WorkflowParser.Parse(json);
            Assert.IsFalse(r.IsValid, "doveva essere rifiutato");
            return r.Issues.Single(i => i.Severity == WorkflowSeverity.Error);
        }

        [TestMethod]
        public void Read_where_each_variable_comes_from()
        {
            var wf = WorkflowParser.Parse(Workflow).Descriptor;

            Assert.AreEqual(4, wf.Version);
            Assert.AreEqual("L'iniziativa da collaudare", wf.Variables["iniziativa"]);
            Assert.AreEqual(WorkflowVariableOriginKind.Launch, wf.Origins["iniziativa"].Kind);
            Assert.AreEqual((WorkflowVariableOriginKind.Step, "rischi"), (wf.Origins["rischio"].Kind, wf.Origins["rischio"].Step));
            Assert.AreEqual("decidi.procedi", wf.Origins["decisione"].ToString());
            Assert.AreEqual("soglia", wf.Step("rischi").Values["livello"]);
        }

        /// <summary>16/12/2026: l'ultima parte del nome del ramo del giro si compone di variabili iniziali di testo e della data.</summary>
        [TestMethod]
        public void Read_the_pieces_of_the_round_branch_name_and_refuse_the_others()
        {
            string With(string branch) => Workflow.Replace(@"""mde_workflow"": 4,", @"""mde_workflow"": 4, ""branch"": " + branch + ",");
            Assert.AreEqual(0, WorkflowParser.Parse(Workflow).Descriptor.BranchPieces.Count, "senza la chiave: la data");
            CollectionAssert.AreEqual(new[] { "iniziativa" }, WorkflowParser.Parse(With(@"{ ""from"": ""iniziativa"" }")).Descriptor.BranchPieces, "una sola variabile anche come testo");
            CollectionAssert.AreEqual(new[] { "iniziativa", "@date" }, WorkflowParser.Parse(With(@"{ ""from"": [""iniziativa"", ""@date""] }")).Descriptor.BranchPieces);

            var notInitial = OnlyError(With(@"{ ""from"": [""iniziativa"", ""rischio""] }"));
            Assert.AreEqual("branch.from", notInitial.Path);
            StringAssert.Contains(notInitial.Message, "non è una variabile iniziale");
            StringAssert.Contains(notInitial.Fix, "documenti, iniziativa");
            var path = OnlyError(With(@"{ ""from"": [""documenti""] }").Replace(@"""I requisiti"", ""from"": ""launch""", @"""I requisiti"", ""from"": ""launch"", ""type"": ""dir"""));
            StringAssert.Contains(path.Message, "«dir»");
            foreach (var bad in new[] { @"""iniziativa""", @"{ }", @"{ ""from"": [] }", @"{ ""from"": [""@date"", ""@date""] }", @"{ ""from"": ""iniziativa"", ""date"": true }", @"{ ""from"": [""nessuna""] }" })
            {
                var r = WorkflowParser.Parse(With(bad));
                Assert.IsTrue(r.Issues.Any(i => i.Severity == WorkflowSeverity.Error && i.Path.StartsWith("branch")), bad + "\n" + string.Join("\n", r.Issues));
            }
        }

        /// <summary>16/12/2026: rinominare o togliere una variabile tiene allineati i pezzi del nome del ramo; un tipo non di testo si rifiuta.</summary>
        [TestMethod]
        public void Keep_the_round_branch_pieces_in_step_with_a_renamed_or_removed_variable()
        {
            var json = Workflow.Replace(@"""mde_workflow"": 4,", @"""mde_workflow"": 4, ""branch"": { ""from"": [""iniziativa"", ""@date""] },");
            var root = System.Text.Json.Nodes.JsonNode.Parse(json)!.AsObject();
            WorkflowVariableEdit.Rename(root, WorkflowParser.Parse(json).Descriptor, "iniziativa", "progetto");
            CollectionAssert.AreEqual(new[] { "progetto", "@date" }, WorkflowBranchPieces.Of(root));
            var renamed = WorkflowParser.Parse(root.ToJsonString());
            Assert.IsFalse(renamed.Issues.Any(i => i.Path.StartsWith("branch")), string.Join("\n", renamed.Issues));

            var refused = Assert.ThrowsExactly<InvalidOperationException>(() => WorkflowBranchPieces.RefuseNonText(root, "progetto", "dir"));
            StringAssert.Contains(refused.Message, "Ramo del giro");
            WorkflowBranchPieces.RefuseNonText(root, "progetto", "text");
            WorkflowBranchPieces.RefuseNonText(root, "documenti", "dir");

            WorkflowBranchPieces.Remove(root, "progetto");
            CollectionAssert.AreEqual(new[] { "@date" }, WorkflowBranchPieces.Of(root));
            WorkflowBranchPieces.Remove(root, "@date");
            Assert.IsFalse(root.ContainsKey("branch"), "senza pezzi la chiave si toglie");
        }

        /// <summary>16/12/2026: il nome proposto per il ramo del giro.</summary>
        [TestMethod]
        public void Propose_the_round_branch_name_from_its_pieces_or_from_the_date()
        {
            var when = new DateTime(2026, 12, 16, 9, 0, 0);
            var values = new Dictionary<string, string> { ["iniziativa"] = "  Qualità: SEPA ", ["mandato"] = "Fase 2" };
            const string Path = "citta/workflows/collaudo-banca.workflow.json";
            Assert.AreEqual("workflow/collaudo-banca/2026-12-16", RoundBranchName.Propose(Path, Array.Empty<string>(), values, when));
            Assert.AreEqual("workflow/collaudo-banca/qualita-sepa", RoundBranchName.Propose(Path, new[] { "iniziativa" }, values, when));
            Assert.AreEqual("workflow/collaudo-banca/qualita-sepa-fase-2-2026-12-16", RoundBranchName.Propose(Path, new[] { "iniziativa", "mandato", "@date" }, values, when));
            Assert.AreEqual("workflow/collaudo-banca/2026-12-16-fase-2", RoundBranchName.Propose(Path, new[] { "@date", "mandato" }, values, when));
            var empty = Assert.ThrowsExactly<InvalidOperationException>(() => RoundBranchName.Propose(Path, new[] { "iniziativa" }, new Dictionary<string, string> { ["iniziativa"] = "!!" }, when));
            StringAssert.Contains(empty.Message, "{iniziativa}");
            Assert.AreEqual(60, RoundBranchName.Slug(new string('a', 80)).Length, "un pezzo non supera 60 caratteri");
        }

        /// <summary>09/12/2026: chi avvia il workflow è un ruolo (o più), mai una persona: la persona la dice responsabilita.md.</summary>
        [TestMethod]
        public void Read_the_roles_that_start_the_workflow_and_refuse_a_bad_shape()
        {
            string With(string launch) => Workflow.Replace(@"""mde_workflow"": 4,", @"""mde_workflow"": 4, ""launch"": " + launch + ",");
            Assert.AreEqual(0, WorkflowParser.Parse(Workflow).Descriptor.LaunchBy.Count, "senza la chiave: chiunque");
            CollectionAssert.AreEqual(new[] { "Test Leader" }, WorkflowParser.Parse(With(@"{ ""by"": ""Test Leader"" }")).Descriptor.LaunchBy);
            CollectionAssert.AreEqual(new[] { "Test Leader", "Responsabile" }, WorkflowParser.Parse(With(@"{ ""by"": [""Test Leader"", ""Responsabile""] }")).Descriptor.LaunchBy);
            foreach (var bad in new[] { @"""Test Leader""", @"{ }", @"{ ""by"": """" }", @"{ ""by"": [] }", @"{ ""by"": ""x"", ""who"": ""y"" }" })
            {
                var r = WorkflowParser.Parse(With(bad));
                Assert.IsTrue(r.Issues.Any(i => i.Severity == WorkflowSeverity.Error && i.Path.StartsWith("launch")), bad + "\n" + string.Join("\n", r.Issues));
            }
        }

        [TestMethod]
        public void Link_by_name_what_is_not_written_and_show_it()
        {
            var (wf, issues) = Bind(Workflow);

            Assert.IsFalse(issues.Any(i => i.Severity != WorkflowSeverity.Info), string.Join("\n", issues));
            var perimetro = wf.Step("perimetro");
            Assert.IsTrue(perimetro.Inputs["iniziativa"].Implicit);
            Assert.AreEqual("{iniziativa}", perimetro.Inputs["iniziativa"].Text);
            Assert.IsFalse(perimetro.Inputs["requisiti"].Implicit, "scritto: nomi diversi");

            // Il valore che ha il nome della variabile va da solo; quello con un altro nome lo collega il passo.
            CollectionAssert.AreEquivalent(new[] { "rischio→rischio", "livello→soglia" },
                wf.Step("rischi").Computes.Select(kv => kv.Key + "→" + kv.Value).ToArray());

            var shown = issues.Select(i => i.Path + ": " + i.Message).ToList();
            Assert.AreEqual(3, shown.Count, string.Join("\n", shown));
            Assert.IsTrue(shown.Any(m => m.StartsWith("steps[0].inputs") && m.Contains("{iniziativa}")));
            Assert.IsTrue(shown.Any(m => m.StartsWith("steps[1].values") && m.Contains("'rischio'")));
        }

        /// <summary>14/12/2026: la variabile dice un tipo, il parametro dell'agente che la riceve per nome ne dice un altro.</summary>
        [TestMethod]
        public void Refuse_a_variable_whose_type_differs_from_the_parameter_that_receives_it()
        {
            var capoConCartella = Capo.Replace("INIZIATIVA — l'iniziativa", "INIZIATIVA — la cartella dell'iniziativa, type: dir");
            WorkflowCardSet WithCapo()
            {
                var set = Cards();
                var card = new YamlAgentCardParser().GetDescriptor(capoConCartella);
                Assert.IsTrue(card.IsValid, card.RegistrationError);
                set.Agents["capo"] = new WorkflowCard { Path = ".github/agents/capo.agent.md", Skills = card.Card.Skills.ToList(), Replies = card.Card.Replies?.ToList() ?? new(), Prompt = card.Prompt };
                return set;
            }
            const string plain = "\"L'iniziativa da collaudare\", \"from\": \"launch\"";
            string Typed(string type) => Workflow.Replace(plain, plain + ", \"type\": \"" + type + "\"");

            // Il disegno e i giri aperti non si fermano: l'unione non dice niente (D4).
            var (wf, disagree) = Bind(Typed("file"), WithCapo());
            Assert.IsFalse(disagree.Any(i => i.Severity != WorkflowSeverity.Info && i.Path.StartsWith("variables.iniziativa")), string.Join("\n", disagree));
            // Il controllo sì: è un errore, con il rimedio.
            var error = WorkflowBinder.ParameterTypes(wf).Single(i => i.Path == "variables.iniziativa.type");
            Assert.AreEqual(WorkflowSeverity.Error, error.Severity);
            StringAssert.Contains(error.Message, "'capo'");
            StringAssert.Contains(error.Fix, "\"type\": \"dir\"");

            Assert.IsFalse(WorkflowBinder.ParameterTypes(Bind(Typed("dir"), WithCapo()).Wf).Any(i => i.Path == "variables.iniziativa.type"));
        }

        [TestMethod]
        public void Require_the_data_type_of_every_parameter_of_the_agents()
        {
            // Le schede di prova non scrivono type: — un errore per parametro, una volta sola anche se l'agente torna.
            var errors = WorkflowBinder.ParameterTypes(Bind(Workflow).Wf);
            var capo = errors.Where(e => e.Message.Contains("'capo'")).ToList();
            Assert.AreEqual(2, capo.Count, string.Join("\n", errors));
            Assert.IsTrue(capo.All(e => e.Severity == WorkflowSeverity.Error));
            StringAssert.Contains(capo[0].Message, "INIZIATIVA");
            StringAssert.Contains(capo[0].Fix, "type: text|file|dir|out-file|files");
        }

        private static WorkflowCardSet Typed(string capoTypes, string analistaTypes)
        {
            var set = Cards(Analista.Replace("INIZIATIVA — l'iniziativa", "INIZIATIVA — l'iniziativa, type: " + analistaTypes));
            var capo = new YamlAgentCardParser().GetDescriptor(Capo
                .Replace("INIZIATIVA — l'iniziativa", "INIZIATIVA — l'iniziativa, type: " + capoTypes)
                .Replace("REQUISITI — i documenti dei requisiti", "REQUISITI — i documenti dei requisiti, type: dir"));
            set.Agents["capo"] = new WorkflowCard { Path = ".github/agents/capo.agent.md", Skills = capo.Card.Skills.ToList(), Replies = capo.Card.Replies?.ToList() ?? new(), Prompt = capo.Prompt };
            return set;
        }

        [TestMethod]
        public void Derive_the_type_from_every_parameter_that_receives_the_variable_also_under_another_name()
        {
            // «requisiti»: "{documenti}" — il parametro REQUISITI (type: dir) riceve {documenti} con un altro nome.
            var wf = Bind(Workflow, Typed("text", "text")).Wf;
            Assert.AreEqual("dir", WorkflowVariableSources.DerivedType(wf, "documenti"));
            Assert.AreEqual("dir", WorkflowVariableSources.TypeOf(wf, "documenti"));
            StringAssert.Contains(WorkflowBinder.MissingTypes(wf).Single(i => i.Path == "variables.documenti.type").Fix, "\"type\": \"dir\"");
            Assert.AreEqual("text", WorkflowVariableSources.DerivedType(wf, "iniziativa"), "capo e analista: tutti e due testo");
        }

        [TestMethod]
        public void Leave_the_choice_to_the_person_when_the_agents_that_receive_the_variable_disagree()
        {
            var wf = Bind(Workflow, Typed("dir", "text")).Wf;
            Assert.IsNull(WorkflowVariableSources.DerivedType(wf, "iniziativa"), "una cartella per capo, un testo per analista");
            var issue = WorkflowBinder.MissingTypes(wf).Single(i => i.Path == "variables.iniziativa.type");
            StringAssert.Contains(issue.Fix, "INIZIATIVA di 'capo' (step perimetro) aspetta una cartella");
            StringAssert.Contains(issue.Fix, "INIZIATIVA di 'analista' (step rischi) aspetta un testo");
        }

        [TestMethod]
        public void Match_out_file_with_a_document_and_files_with_several_documents()
        {
            Assert.AreEqual("file", WorkflowBinder.VariableTypeFor("out-file"));
            Assert.AreEqual("files", WorkflowBinder.VariableTypeFor("files"));
            var p = MdExplorer.Features.Execution.ParameterExtractor.Extract("# @param ALLEGATI — i documenti, type: files\n# @param NOTE — le note, type: text\n# @param VECCHIO — senza tipo\n", "markdown");
            Assert.AreEqual("files", p.Single(x => x.Name == "ALLEGATI").DeclaredType);
            Assert.IsNull(p.Single(x => x.Name == "ALLEGATI").Picker, "più documenti: una riga per documento, niente selettore");
            Assert.AreEqual("i documenti", p.Single(x => x.Name == "ALLEGATI").Description);
            Assert.AreEqual("text", p.Single(x => x.Name == "NOTE").DeclaredType);
            Assert.IsNull(p.Single(x => x.Name == "VECCHIO").DeclaredType);
        }

        [TestMethod]
        public void Give_the_implied_input_its_value_when_the_step_starts()
        {
            var (wf, _) = Bind(Workflow);
            var round = new RoundState { Header = new RoundHeader { Id = "g" } };
            round.Steps["perimetro"] = new StepRecord { Step = "perimetro", Events =
            {
                new RoundEvent { Type = RoundEventType.Started, At = new DateTime(2026, 11, 30, 9, 0, 0), Values = new() { ["iniziativa"] = "Acme", ["documenti"] = "docs/a.md" } },
                new RoundEvent { Type = RoundEventType.Done, At = new DateTime(2026, 11, 30, 9, 5, 0) },
            } };

            var start = WorkflowScheduler.Decide(wf, round, (WorkflowStep s) => s.Id == "rischi").Single();

            Assert.AreEqual(SchedulerActionKind.Hold, start.Kind, start.Reason);
            Assert.AreEqual("Acme", start.Inputs.Single(i => i.Id == "iniziativa").Text);
        }

        [TestMethod]
        public void Refuse_a_version_4_variable_without_its_origin()
        {
            var error = OnlyError(Workflow.Replace(@"""soglia"":     { ""description"": ""La soglia di accettazione"", ""from"": ""rischi"" }", @"""soglia"": ""La soglia"""));

            Assert.AreEqual("variables.soglia", error.Path);
            StringAssert.Contains(error.Fix, "\"from\"");
        }

        [TestMethod]
        public void Refuse_an_origin_that_names_what_is_not_there()
        {
            Assert.AreEqual("variables.rischio.from", OnlyError(Workflow.Replace(@"""from"": ""rischi"" },
    ""soglia""", @"""from"": ""valuta"" },
    ""soglia""")).Path);
            StringAssert.Contains(OnlyError(Workflow.Replace(@"""from"": ""decidi.procedi""", @"""from"": ""decidi.ferma""")).Message, "non ha l'esito 'ferma'");
            StringAssert.Contains(OnlyError(Workflow.Replace(@"""from"": ""decidi.procedi""", @"""from"": ""decidi""")).Message, "step di una persona");
        }

        [TestMethod]
        public void Refuse_two_origins_for_one_variable()
        {
            var error = OnlyError(Workflow.Replace(@"""soglia"":     { ""description"": ""La soglia di accettazione"", ""from"": ""rischi"" }",
                                                   @"""soglia"":     { ""description"": ""La soglia di accettazione"", ""from"": ""launch"" }"));

            Assert.AreEqual("steps[1].values.livello", error.Path);
            StringAssert.Contains(error.Message, "«launch»");
        }

        [TestMethod]
        public void Refuse_a_written_link_that_the_name_already_makes()
        {
            var error = OnlyError(Workflow.Replace(@"""values"": { ""livello"": ""soglia"" }", @"""values"": { ""livello"": ""soglia"", ""rischio"": ""rischio"" }"));

            Assert.AreEqual("steps[1].values.rischio", error.Path);
            Assert.AreEqual("togli la riga", error.Fix);
        }

        [TestMethod]
        public void Refuse_a_link_to_a_value_the_job_does_not_compute()
        {
            var (_, issues) = Bind(Workflow, Cards(Analista.Replace("    - { id: livello, description: la soglia proposta }\n", "")));

            var error = issues.Single(i => i.Severity == WorkflowSeverity.Error);
            Assert.AreEqual("steps[1].values.livello", error.Path);
            StringAssert.Contains(error.Fix, "rischio");
        }

        [TestMethod]
        public void Tell_an_older_mde_to_update_when_the_workflow_is_newer()
        {
            var error = OnlyError(Workflow.Replace(@"""mde_workflow"": 4", @"""mde_workflow"": 5"));

            Assert.AreEqual("aggiorna MdExplorer", error.Fix);
        }

        [TestMethod]
        public void Refuse_a_card_value_without_description_or_named_like_an_input()
        {
            var parser = new YamlAgentCardParser();

            var noDescription = parser.GetDescriptor(Analista.Replace("{ id: livello, description: la soglia proposta }", "{ id: livello }"));
            Assert.IsFalse(noDescription.IsValid);
            StringAssert.Contains(noDescription.RegistrationError, "'livello'");

            var twice = parser.GetDescriptor(Analista.Replace("{ id: livello,", "{ id: iniziativa,"));
            Assert.IsFalse(twice.IsValid);
            StringAssert.Contains(twice.RegistrationError, "un nome, una cosa sola");
        }

        // ---- F2: le origini dichiarate e i controlli del metodo ----

        /// <summary>Una variabile portata dal pulsante di un agente, e il passo che parte da lì.</summary>
        private const string ReplyWorkflow = @"{
  ""mde_workflow"": 4, ""title"": ""Scelta"",
  ""variables"": {
    ""iniziativa"": { ""description"": ""L'iniziativa"", ""from"": ""launch"" },
    ""codice"":     { ""description"": ""Il codice scelto"", ""from"": ""perimetro.scegli"" }
  },
  ""steps"": [
    { ""id"": ""perimetro"", ""agent"": ""capo"", ""trigger"": { ""launch"": true },
      ""inputs"": { ""requisiti"": ""i requisiti"" } },
    { ""id"": ""scheda"", ""agent"": ""analista"", ""trigger"": { ""reply"": ""scegli"", ""to"": ""perimetro"" },
      ""brief"": ""Scrivi la scheda su {codice}."" }
  ]
}";

        private static WorkflowCardSet ReplyCards()
        {
            var cards = Cards("---\na2a:\n  name: analista\n---\n# Analista\n" + GaraDiProva.Prompt("Scheda", "Scrivi la scheda."));
            cards.Agents["capo"].Skills[0].Replies = new List<string> { "scegli" };
            cards.Agents["capo"].Replies.Add(new MdExplorer.Features.Yaml.Models.AgentCardReply
            {
                Id = "scegli", Label = "Scegli {codice}", Description = "Parte la scheda su {codice}", Message = "scelgo {codice}", Values = new List<string> { "codice" },
            });
            return cards;
        }

        private static IList<WorkflowIssue> Problems(string json, WorkflowCardSet cards = null)
            => Bind(json, cards).Issues.Where(i => i.Severity != WorkflowSeverity.Info).ToList();

        [TestMethod]
        public void Accept_a_workflow_that_follows_the_method()
        {
            Assert.AreEqual(0, Problems(Workflow).Count, string.Join("\n", Problems(Workflow)));
            Assert.AreEqual(0, Problems(ReplyWorkflow, ReplyCards()).Count, string.Join("\n", Problems(ReplyWorkflow, ReplyCards())));
        }

        [TestMethod]
        public void Ask_at_launch_only_what_the_workflow_says_comes_from_the_launch()
        {
            var (wf, _) = Bind(Workflow);

            CollectionAssert.AreEqual(new[] { "iniziativa", "documenti" }, WorkflowVariableSources.AskedAtLaunch(wf).Select(v => v.Name).ToArray(),
                "{rischio} lo calcola un agente: al lancio non si chiede");
        }

        [TestMethod]
        public void Refuse_a_step_that_uses_a_computed_value_before_it_is_computed()
        {
            var problem = Problems(Workflow.Replace(@"""task"": ""Decidi con rischio {rischio} e soglia {soglia}."",
      ""trigger"": { ""after"": [""rischi""] }", @"""task"": ""Decidi con rischio {rischio} e soglia {soglia}."",
      ""trigger"": { ""after"": [""perimetro""] }")).Where(i => i.Severity == WorkflowSeverity.Error).ToList();

            Assert.AreEqual(2, problem.Count, "rischio e soglia: " + string.Join("\n", problem));
            Assert.AreEqual("steps[2]", problem[0].Path);
            StringAssert.Contains(problem[0].Message, "che calcola 'rischi'");
            StringAssert.Contains(problem[0].Fix, "\"after\": [\"rischi\"]");
        }

        [TestMethod]
        public void Tell_which_value_of_the_job_to_link_when_the_origin_step_computes_nothing_for_it()
        {
            var problem = Problems(Workflow.Replace(@",
      ""values"": { ""livello"": ""soglia"" }", "")).Single(i => i.Severity == WorkflowSeverity.Error);

            Assert.AreEqual("variables.soglia.from", problem.Path);
            StringAssert.Contains(problem.Fix, "\"values\": { \"livello\": \"soglia\" }");
        }

        [TestMethod]
        public void Warn_about_a_value_nobody_receives_and_a_variable_nobody_uses()
        {
            var cards = Cards(Analista.Replace("    - { id: livello, description: la soglia proposta }",
                "    - { id: livello, description: la soglia proposta }\n    - { id: nota, description: una nota }"));
            var json = Workflow.Replace(@"""decisione"":  {", @"""inutile"": { ""description"": ""non serve"", ""from"": ""launch"" },
    ""decisione"":  {");

            var warnings = Problems(json, cards);

            Assert.IsTrue(warnings.All(w => w.Severity == WorkflowSeverity.Warning), string.Join("\n", warnings));
            CollectionAssert.AreEquivalent(new[] { "steps[1].values", "variables.inutile" }, warnings.Select(w => w.Path).ToArray());
            StringAssert.Contains(warnings.Single(w => w.Path == "steps[1].values").Fix, "\"from\": \"rischi\"");
        }

        [TestMethod]
        public void Refuse_a_button_origin_no_step_starts_from()
        {
            var problem = Problems(ReplyWorkflow.Replace(@"""trigger"": { ""reply"": ""scegli"", ""to"": ""perimetro"" }", @"""trigger"": { ""after"": [""perimetro""] }"), ReplyCards())
                .Single(i => i.Severity == WorkflowSeverity.Error);

            Assert.AreEqual("variables.codice.from", problem.Path);
            StringAssert.Contains(problem.Fix, "\"reply\": \"scegli\", \"to\": \"perimetro\"");
        }

        [TestMethod]
        public void Refuse_a_button_that_carries_a_variable_with_another_origin()
        {
            var problem = Problems(ReplyWorkflow.Replace(@"""from"": ""perimetro.scegli""", @"""from"": ""launch"""), ReplyCards())
                .Single(i => i.Severity == WorkflowSeverity.Error);

            Assert.AreEqual("steps[1].trigger.reply", problem.Path);
            StringAssert.Contains(problem.Fix, "\"from\": \"perimetro.scegli\"");
        }

        [TestMethod]
        public void Say_who_should_have_delivered_a_missing_computed_value()
        {
            var (wf, _) = Bind(Workflow);

            StringAssert.Contains(WorkflowVariableSources.HowToProvide(wf, new[] { "rischio" }), "li calcola «rischi»");
            StringAssert.Contains(WorkflowVariableSources.HowToProvide(wf, new[] { "iniziativa" }), "avvia di nuovo il workflow");
        }

        [TestMethod]
        public void Refuse_version_3_and_the_keys_of_the_old_form_and_say_how_to_convert()
        {
            var v3 = OnlyError(Workflow.Replace(@"""mde_workflow"": 4", @"""mde_workflow"": 3"));
            StringAssert.Contains(v3.Message, "3");
            StringAssert.Contains(v3.Fix, "mde-workflow");

            var r = WorkflowParser.Parse(Workflow.Replace(@"""agent"": ""capo"",", @"""agent"": ""capo"", ""skill"": ""delimita"", ""start"": ""manual"","));
            Assert.IsFalse(r.IsValid);
            Assert.IsTrue(r.Issues.Any(i => i.Path == "steps[0].skill" && i.Severity == WorkflowSeverity.Error), string.Join("\n", r.Issues));
            Assert.IsTrue(r.Issues.Any(i => i.Path == "steps[0].start" && i.Severity == WorkflowSeverity.Error), string.Join("\n", r.Issues));
        }

        // ---- F3: i valori calcolati nel giro ----

        [TestMethod]
        public void Count_a_computed_value_only_once_the_step_is_finished_and_keep_the_last_approved()
        {
            var round = new RoundState { Header = new RoundHeader { Id = "g" } };
            var at = new DateTime(2026, 11, 30, 10, 0, 0);
            round.Steps["rischi"] = new StepRecord { Step = "rischi", Events =
            {
                new RoundEvent { Type = RoundEventType.Delivered, At = at, Attempt = 1, Values = new() { ["rischio"] = "alto" } },
            } };
            Assert.IsFalse(round.Variables.ContainsKey("rischio"), "consegnato ma non approvato: non vale ancora");

            round.Steps["rischi"].Events.Add(new RoundEvent { Type = RoundEventType.Rejected, At = at.AddMinutes(1), Attempt = 1 });
            round.Steps["rischi"].Events.Add(new RoundEvent { Type = RoundEventType.Delivered, At = at.AddMinutes(2), Attempt = 2, Values = new() { ["rischio"] = "medio" } });
            round.Steps["rischi"].Events.Add(new RoundEvent { Type = RoundEventType.Approved, At = at.AddMinutes(3), Attempt = 2 });
            Assert.AreEqual("medio", round.Variables["rischio"], "vale il tentativo approvato, non quello rifiutato");

            round.Steps["altro"] = new StepRecord { Step = "altro", Events = { new RoundEvent { Type = RoundEventType.Done, At = at, Values = new() { ["soglia"] = "3" } } } };
            Assert.AreEqual("3", round.Variables["soglia"], "senza documenti, vale alla conclusione");
        }

        [TestMethod]
        public void List_in_the_assignment_the_values_to_deliver()
        {
            var (wf, _) = Bind(Workflow);
            var round = new RoundState { Header = new RoundHeader { Id = "g" } };
            round.Steps["perimetro"] = new StepRecord { Step = "perimetro", Events =
            {
                new RoundEvent { Type = RoundEventType.Started, At = new DateTime(2026, 11, 30, 9, 0, 0), Values = new() { ["iniziativa"] = "Acme", ["documenti"] = "a.md" } },
                new RoundEvent { Type = RoundEventType.Done, At = new DateTime(2026, 11, 30, 9, 5, 0) },
            } };
            var action = WorkflowScheduler.Decide(wf, round, (WorkflowStep s) => s.Id == "rischi").Single();

            CollectionAssert.AreEqual(new[] { "rischio", "livello" }, action.Values.Select(v => v.Id).ToArray());
            var text = MdExplorer.Features.Agents.AgentTexts.Assignment("it", action, "g");
            StringAssert.Contains(text, "SetRoundValue");
            StringAssert.Contains(text, "- rischio: il livello di rischio: basso, medio o alto");
        }

        [TestMethod]
        public void Let_every_citizen_report_its_own_step()
        {
            var decision = MdExplorer.Features.Agents.AgentToolCatalog.Decide(new[] { "set_round_value" }, Array.Empty<string>(), trusted: false).Single();

            Assert.AreEqual(MdExplorer.Features.Agents.ToolAccess.Allowed, decision.Access, "senza, lo step non potrebbe finire");
        }

        [TestMethod]
        public void Point_a_wrong_computed_origin_to_the_step_that_already_computes_it()
        {
            var problem = Problems(Workflow.Replace(@"""rischio"":    { ""description"": ""Il livello di rischio"", ""from"": ""rischi"" }",
                                                    @"""rischio"":    { ""description"": ""Il livello di rischio"", ""from"": ""perimetro"" }"))
                .Single(i => i.Severity == WorkflowSeverity.Error);

            Assert.AreEqual("variables.rischio.from", problem.Path);
            StringAssert.Contains(problem.Fix, "\"from\": \"rischi\"", "non «aggiungilo alla scheda del capo»");
        }

        // ---- le variabili dalla maschera: dove sono usate, e la rinomina (sprint 2026-12-15) ----

        private static System.Text.Json.Nodes.JsonObject Renamed(string name, string newName)
        {
            var root = System.Text.Json.Nodes.JsonNode.Parse(Workflow).AsObject();
            WorkflowVariableEdit.Rename(root, Bind(Workflow).Wf, name, newName);
            return root;
        }

        /// <summary>Il workflow rinominato deve restare buono: nessun errore e nessun avviso, con le stesse schede.</summary>
        private static void StillGood(System.Text.Json.Nodes.JsonObject root)
        {
            var (_, issues) = Bind(root.ToJsonString());
            var problems = issues.Where(i => i.Severity != WorkflowSeverity.Info).ToList();
            Assert.AreEqual(0, problems.Count, string.Join("\n", problems));
        }

        [TestMethod]
        public void Say_where_a_variable_is_used_before_it_is_removed()
        {
            var wf = Bind(Workflow).Wf;

            var iniziativa = WorkflowVariableEdit.Uses(wf, "iniziativa");
            CollectionAssert.AreEqual(new[] { "perimetro/parameter/iniziativa", "rischi/parameter/iniziativa" },
                iniziativa.Select(u => $"{u.Step}/{u.Kind}/{u.Detail}").ToArray());
            Assert.AreEqual(".github/agents/capo.agent.md", iniziativa[0].Card);

            CollectionAssert.AreEqual(new[] { "perimetro/input/requisiti" },
                WorkflowVariableEdit.Uses(wf, "documenti").Select(u => $"{u.Step}/{u.Kind}/{u.Detail}").ToArray());
            CollectionAssert.AreEqual(new[] { "rischi/computed/livello", "decidi/task/" },
                WorkflowVariableEdit.Uses(wf, "soglia").Select(u => $"{u.Step}/{u.Kind}/{u.Detail}").ToArray());
            CollectionAssert.AreEqual(new[] { "rischi/computed/rischio", "decidi/task/" },
                WorkflowVariableEdit.Uses(wf, "rischio").Select(u => $"{u.Step}/{u.Kind}/{u.Detail}").ToArray());
            CollectionAssert.AreEqual(new[] { "decidi/outcome/procedi", "comunica/task/" },
                WorkflowVariableEdit.Uses(wf, "decisione").Select(u => $"{u.Step}/{u.Kind}/{u.Detail}").ToArray());
        }

        [TestMethod]
        public void Rename_an_initial_variable_and_keep_the_agents_receiving_it()
        {
            var root = Renamed("iniziativa", "progetto");

            // Al suo posto nell'elenco, e gli agenti che la ricevevano per nome ora hanno il legame scritto: le schede non cambiano.
            CollectionAssert.AreEqual(new[] { "progetto", "documenti", "rischio", "soglia", "decisione" },
                root["variables"].AsObject().Select(kv => kv.Key).ToArray());
            Assert.AreEqual("{progetto}", (string)root["steps"][0]["inputs"]["iniziativa"]);
            Assert.AreEqual("{documenti}", (string)root["steps"][0]["inputs"]["requisiti"]);
            Assert.AreEqual("{progetto}", (string)root["steps"][1]["inputs"]["iniziativa"]);
            StillGood(root);
        }

        [TestMethod]
        public void Rename_a_variable_cited_in_an_input_and_in_a_task()
        {
            var documenti = Renamed("documenti", "requisiti_approvati");
            Assert.AreEqual("{requisiti_approvati}", (string)documenti["steps"][0]["inputs"]["requisiti"]);
            StillGood(documenti);

            var decisione = Renamed("decisione", "scelta");
            Assert.AreEqual("scelta", (string)decisione["steps"][2]["outcomes"][0]["values"][0]);
            Assert.AreEqual("Comunica la decisione: {scelta}.", (string)decisione["steps"][3]["task"]);
            StillGood(decisione);
        }

        [TestMethod]
        public void Rename_a_computed_variable_without_touching_the_card()
        {
            // Con il legame scritto cambia la destinazione; per nome, lo step scrive il legame con il valore della scheda.
            var soglia = Renamed("soglia", "limite");
            Assert.AreEqual("limite", (string)soglia["steps"][1]["values"]["livello"]);
            Assert.AreEqual("Decidi con rischio {rischio} e soglia {limite}.", (string)soglia["steps"][2]["task"]);
            StillGood(soglia);

            var rischio = Renamed("rischio", "livello_di_rischio");
            Assert.AreEqual("livello_di_rischio", (string)rischio["steps"][1]["values"]["rischio"]);
            StillGood(rischio);
        }

        [TestMethod]
        public void Refuse_a_rename_that_cannot_be_done_in_the_workflow_alone()
        {
            var taken = Assert.ThrowsExactly<InvalidOperationException>(() => Renamed("iniziativa", "documenti"));
            StringAssert.Contains(taken.Message, "c'è già");
            StringAssert.Contains(Assert.ThrowsExactly<InvalidOperationException>(() => Renamed("iniziativa", "Progetto 1")).Message, "non è un nome di variabile");
            StringAssert.Contains(Assert.ThrowsExactly<InvalidOperationException>(() => Renamed("manca", "altro")).Message, "non è una variabile");

            // La porta la risposta di un agente: il nome è nella sua scheda, quindi da qui non si rinomina.
            var gara = System.Text.Json.Nodes.JsonNode.Parse(GaraDiProva.Workflow).AsObject();
            var inCard = Assert.ThrowsExactly<InvalidOperationException>(() => WorkflowVariableEdit.Rename(gara, GaraDiProva.Bound(), "codice", "bando"));
            StringAssert.Contains(inCard.Message, "account-manager");
            StringAssert.Contains(inCard.Message, "scheda");
            Assert.AreEqual("reply", WorkflowVariableEdit.Uses(GaraDiProva.Bound(), "codice").First().Kind);
        }

        [TestMethod]
        public void Give_MarkAgent_the_exact_list_after_a_variable_is_removed()
        {
            // Tolta {iniziativa}, i parametri che la ricevevano per nome restano senza valore: il controllo lo dice, step per step.
            var (wf, issues) = Bind(Workflow.Replace(@"""iniziativa"": { ""description"": ""L'iniziativa da collaudare"", ""from"": ""launch"" },", ""));
            var problems = issues.Where(i => i.Severity != WorkflowSeverity.Info).ToList();
            Assert.IsTrue(problems.Count > 0, "il controllo doveva segnalare i parametri rimasti senza valore");

            CollectionAssert.AreEqual(new[] { ".github/agents/capo.agent.md", ".github/agents/analista.agent.md" }, WorkflowHarmonizeBriefing.CardsOf(wf, issues));
            var text = WorkflowHarmonizeBriefing.Build(wf, "collaudo.workflow.md", "collaudo.workflow.json", issues.ToList(), null);
            StringAssert.Contains(text, "collaudo.workflow.json");
            StringAssert.Contains(text, problems[0].Message);
            StringAssert.Contains(text, ".github/agents/capo.agent.md, .github/agents/analista.agent.md");
            StringAssert.Contains(text, "check_workflow");
            StringAssert.Contains(text, "fidate");
        }

        [TestMethod]
        public void Give_MarkAgent_the_rename_that_also_touches_a_card()
        {
            var gara = GaraDiProva.Bound();
            var text = WorkflowHarmonizeBriefing.Build(gara, "gara.workflow.md", "gara.workflow.json", new List<WorkflowIssue>(), ("codice", "bando"));

            StringAssert.Contains(text, "{codice} in {bando}");
            StringAssert.Contains(text, "- step ricerca (account-manager): reply avvia-giro — .github/agents/account-manager.agent.md");
            StringAssert.Contains(text, "- step decisione (persona): task");
            StringAssert.Contains(text, ".github/agents/responsabile-tecnico.agent.md");

            StringAssert.Contains(Assert.ThrowsExactly<InvalidOperationException>(() =>
                WorkflowHarmonizeBriefing.Build(gara, "d", "j", new List<WorkflowIssue>(), ("codice", "ricerca"))).Message, "c'è già");
        }

        [TestMethod]
        public void List_the_initial_variables_first_and_then_the_others_as_the_round_meets_them()
        {
            // Dichiarate apposta in disordine: quella della decisione prima di quelle dei rischi, un'iniziale in fondo.
            var json = Workflow.Replace(
                @"""variables"": {", @"""variables"": {
    ""decisione"":  { ""description"": ""Che cosa si fa"", ""from"": ""decidi.procedi"" },")
                .Replace(@"    ""decisione"":  { ""description"": ""Che cosa si fa"", ""from"": ""decidi.procedi"" }
  },", @"    ""cliente"": { ""description"": ""Il cliente"", ""from"": ""launch"" }
  },");
            var order = WorkflowVariableEdit.InRoundOrder(Bind(json).Wf);
            CollectionAssert.AreEqual(new[] { "iniziativa", "documenti", "cliente", "rischio", "soglia", "decisione" }, order,
                string.Join(", ", order));
        }

        // ── Creare una variabile con la sua origine (15/12/2026) ──

        private static (System.Text.Json.Nodes.JsonObject Root, string Card) Created(string name, string from, string type = "text")
        {
            var root = System.Text.Json.Nodes.JsonNode.Parse(Workflow).AsObject();
            var card = WorkflowVariableEdit.Create(root, Bind(Workflow).Wf, name, "che cos'è", from, type);
            return (root, card);
        }

        [TestMethod]
        public void Create_an_initial_variable_and_one_carried_by_a_persons_button_in_the_json_alone()
        {
            var (initial, card1) = Created("cliente", "launch", "file");
            Assert.IsNull(card1);
            Assert.AreEqual("launch", (string)initial["variables"]["cliente"]["from"]);
            Assert.AreEqual("file", (string)initial["variables"]["cliente"]["type"]);

            var (button, card2) = Created("nota", "comunica.fatto");
            Assert.IsNull(card2, "l'esito di una persona è scritto nel workflow: nessuna scheda da toccare");
            Assert.AreEqual("comunica.fatto", (string)button["variables"]["nota"]["from"]);
            Assert.AreEqual("nota", (string)button["steps"][3]["outcomes"][0]["values"][0], "il pulsante porta il valore");
            Assert.IsFalse(Bind(button.ToJsonString()).Issues.Any(i => i.Severity == WorkflowSeverity.Error), "il workflow resta senza errori");
        }

        [TestMethod]
        public void Create_a_variable_computed_by_an_agent_and_name_the_card_to_update()
        {
            var (root, card) = Created("priorita", "rischi");
            Assert.AreEqual("rischi", (string)root["variables"]["priorita"]["from"]);
            Assert.IsNotNull(card, "il valore va dichiarato nella scheda dell'agente: la sistema MarkAgent");
            StringAssert.Contains(card, "analista");
        }

        [TestMethod]
        public void Refuse_to_create_a_variable_with_an_origin_that_cannot_be()
        {
            string Why(string name, string from) => Assert.ThrowsExactly<InvalidOperationException>(() => Created(name, from)).Message;
            StringAssert.Contains(Why("soglia", "launch"), "c'è già");
            StringAssert.Contains(Why("nuova", "sparito"), "non è uno step");
            StringAssert.Contains(Why("nuova", "decidi"), "è di una persona");
            StringAssert.Contains(Why("nuova", "decidi.boh"), "procedi");
            StringAssert.Contains(Why("nuova", "rischi.boh"), "non è una risposta dichiarata");
            StringAssert.Contains(Why("Nuova", "launch"), "non è un nome di variabile");
            // Il tipo di dato è obbligatorio per ogni origine (sprint 2026-12-15-Tipo-Di-Dato-Obbligatorio, F1).
            StringAssert.Contains(Assert.ThrowsExactly<InvalidOperationException>(() => Created("nuova", "comunica.fatto", null)).Message, "tipo di dato");
            StringAssert.Contains(Assert.ThrowsExactly<InvalidOperationException>(() => Created("nuova", "launch", "numero")).Message, "non è un tipo di dato");
        }

        [TestMethod]
        public void Require_the_data_type_of_every_variable_and_propose_the_one_derived_from_the_agents()
        {
            var wf = Bind(Workflow).Wf;
            var missing = WorkflowBinder.MissingTypes(wf);
            var untyped = wf.Variables.Keys.Where(n => !wf.VariableTypes.ContainsKey(n)).ToList();
            Assert.IsTrue(untyped.Count > 0, "il workflow di prova ha variabili senza tipo");
            CollectionAssert.AreEquivalent(untyped.Select(n => $"variables.{n}.type").ToList(), missing.Select(i => i.Path).ToList());
            Assert.IsTrue(missing.All(i => i.Severity == WorkflowSeverity.Error), "senza tipo è un errore");
            foreach (var issue in missing)
            {
                var name = issue.Path.Split('.')[1];
                StringAssert.Contains(issue.Fix, $"\"type\": \"{WorkflowVariableSources.TypeOf(wf, name)}\"", "il rimedio propone il tipo ricavato");
            }
            // Una variabile con il tipo scritto non dà errore.
            var typed = System.Text.Json.Nodes.JsonNode.Parse(Workflow).AsObject();
            foreach (var v in (System.Text.Json.Nodes.JsonObject)typed["variables"]) ((System.Text.Json.Nodes.JsonObject)v.Value)["type"] ??= "text";
            Assert.AreEqual(0, WorkflowBinder.MissingTypes(Bind(typed.ToJsonString()).Wf).Count);
        }

        // ── L'avvio proposto da MarkAgent (15/12/2026) ──────────────────────────────────────────────

        private static List<WorkflowVariableSources.LaunchVariable> StartVariables() => new()
        {
            new() { Name = "mercato", Description = "il mercato", Type = "text" },
            new() { Name = "brief", Description = "il documento di partenza", Type = "file", Default = "docs/brief.md" },
            new() { Name = "allegati", Description = "i documenti da leggere", Type = "files" },
            new() { Name = "cartella", Description = "dove scrivere", Type = "dir" },
        };

        [TestMethod]
        public void Tell_what_a_proposed_start_fills_and_what_is_left_to_write()
        {
            var p = WorkflowStartProposal.Build(StartVariables(), new Dictionary<string, string>
            {
                ["mercato"] = "  paesi nordici ",
                ["allegati"] = "a.md\r\n\r\n  b.md \n",
                ["cartella"] = "   ",
            });

            Assert.AreEqual("paesi nordici", p.Values["mercato"]);
            Assert.AreEqual("a.md\nb.md", p.Values["allegati"], "più documenti: uno per riga, senza righe vuote");
            Assert.IsFalse(p.Values.ContainsKey("cartella"), "un valore vuoto non è un valore");
            CollectionAssert.AreEqual(new[] { "brief" }, p.FromWorkflow.ToList(), "resta al valore proposto dal workflow");
            CollectionAssert.AreEqual(new[] { "cartella" }, p.Missing.ToList(), "né proposto né scritto nel workflow");
        }

        [TestMethod]
        public void Refuse_a_proposed_start_that_names_something_that_is_not_an_initial_variable()
        {
            var ex = Assert.ThrowsExactly<InvalidOperationException>(() =>
                WorkflowStartProposal.Build(StartVariables(), new Dictionary<string, string> { ["Mercato"] = "x", ["brief"] = "y" }));
            StringAssert.Contains(ex.Message, "Mercato");
            StringAssert.Contains(ex.Message, "mercato, brief, allegati, cartella");
        }
}
}
