using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using MdExplorer.IntegrationTests.Infrastructure;
using MdExplorer.Services.Templates;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static MdExplorer.IntegrationTests.ProjectTemplateCreator_Should;

namespace MdExplorer.IntegrationTests
{
    /// <summary>
    /// Più template in un progetto (P2 di docs-internal/Sprints/2026-10-17-Template-Di-Progetto.md): un metodo si unisce
    /// con la sua storia, porta solo la sua zona, e MDE scrive per lui nei file comuni — la riga e i workflow in
    /// <c>.development.yml</c>, i ruoli aperti nelle responsabilità, le istruzioni nel blocco del metodo.
    /// <para>Richiede <c>git</c> nel PATH.</para>
    /// </summary>
    [TestClass]
    public class ProjectTemplateMethods_Should
    {
        [TestInitialize]
        public void ResetCwd() => Directory.SetCurrentDirectory(System.AppContext.BaseDirectory);

        internal const string Card = "---\na2a:\n  name: ddd-analista\n  role: Analista DDD\n  accepts_messages_from: [\"user\"]\n---\n# ddd-analista\n\nSei l'analista DDD.\n\n<!-- mde:prompt-template:start -->\n## Prompt template\n\n# Modella il dominio\n\n## Task\n\nModella il dominio.\n<!-- mde:prompt-template:end -->\n";

        internal const string DddWorkflow = @"{
  ""mde_workflow"": 4, ""title"": ""Modello del dominio"",
  ""steps"": [ { ""id"": ""modella"", ""agent"": ""ddd-analista"", ""trigger"": { ""launch"": true } } ]
}";

        internal static string Ddd(string requires = null) => $@"mde_template: 1
id: ddd
kind: method
title: ""Sviluppo con DDD""
version: 1.0.0
{(requires == null ? "" : $"requires:\n  templates: [{requires}]\n")}languages:
  it: {{ structure: main }}
roles:
  - {{ role: Analista DDD, agents: [ddd-analista] }}
  - {{ role: Product owner }}
workflows:
  - .mde-template/ddd/workflows/ddd.md
instructions: .mde-template/ddd/istruzioni.md
";

        internal static Dictionary<string, Dictionary<string, string>> DddBranches(string requires = null, string workflow = DddWorkflow, string extraFile = null) => new()
        {
            ["main"] = new Dictionary<string, string>
            {
                [".mde-template/ddd/mde-template.yml"] = Ddd(requires),
                [".mde-template/ddd/agents/ddd-analista.agent.md"] = Card,
                [".mde-template/ddd/workflows/ddd.md"] = "---\nmde_type: workflow\nworkflow: ddd.workflow.json\n---\n# Modello del dominio\n",
                [".mde-template/ddd/workflows/ddd.workflow.json"] = workflow,
                [".mde-template/ddd/istruzioni.md"] = "Il linguaggio del dominio sta in .mde-template/ddd/glossario.md.\n",
                [".claude/skills/ddd-modella/SKILL.md"] = "---\nname: ddd-modella\ndescription: modella il dominio\n---\n# Modella\n",
            }.Concat(extraFile == null ? new Dictionary<string, string>() : new Dictionary<string, string> { [extraFile] = "fuori\n" })
             .ToDictionary(kv => kv.Key, kv => kv.Value),
        };

        /// <summary>La base: la demo dei test di P1, con un CLAUDE.md del gruppo.</summary>
        internal static Dictionary<string, Dictionary<string, string>> Base()
        {
            var b = DemoBranches();
            b["main"]["CLAUDE.md"] = "# Istruzioni del gruppo\n\nRispondi in italiano.\n";
            return b;
        }

        internal static async Task<TemplateAddOutcome> Add(AgentCityContext ctx, string path, string url)
        {
            using var scope = ctx.Factory.Services.CreateScope();
            return await scope.ServiceProvider.GetRequiredService<IProjectTemplateCreator>()
                .AddMethodAsync(new TemplateAddRequest { ProjectPath = path, TemplateUrl = url, Language = "it", MdeVersion = Mde });
        }

        internal static async Task<string> Project(AgentCityContext ctx, string name)
        {
            Directory.CreateDirectory(Path.Combine(ctx.Factory.DataDir, "progetti"));
            var path = NewFolder(ctx, name);
            await Create(ctx, new TemplateCreateRequest { Path = path, TemplateUrl = Template(ctx, "demo", Base()), Language = "it", MdeVersion = Mde });
            Git(path, "config user.email io@test.local"); Git(path, "config user.name Io"); Git(path, "config commit.gpgsign false");
            return path;
        }

        internal static string Read(string path, string file) => File.ReadAllText(Path.Combine(path, file));

        [TestMethod]
        public async Task Add_a_method_to_a_project_and_write_for_it_in_the_common_files()
        {
            if (!GitAvail()) { Assert.Inconclusive("git non disponibile."); return; }
            using var ctx = new AgentCityContext();
            var path = await Project(ctx, "con-ddd");
            var before = Git(path, "rev-list --count HEAD").Out;

            var outcome = await Add(ctx, path, Template(ctx, "ddd", DddBranches()));

            Assert.AreEqual("ddd", outcome.Id);
            Assert.IsTrue(File.Exists(Path.Combine(path, ".mde-template", "ddd", "agents", "ddd-analista.agent.md")), "la zona del metodo è nel progetto");
            // 09/11/2026: le skill del metodo (qui formato 1, arrivate con il ramo in .claude/skills/) vanno solo nella cartella
            // del motore del progetto, che è Copilot; nessuna cartella .claude/ resta, né su disco né nel repository.
            Assert.IsTrue(File.Exists(Path.Combine(path, ".github", "skills", "ddd-modella", "SKILL.md")), "le skill del metodo, nella cartella di Copilot");
            Assert.IsFalse(Directory.Exists(Path.Combine(path, ".claude", "skills")), "nessuna cartella delle skill di un motore che il progetto non usa");
            Assert.AreEqual("", Git(path, "ls-files .claude/skills").Out, "e niente nel repository");

            var yml = Read(path, ".development.yml");
            StringAssert.Contains(yml, "- id: ddd\n");
            StringAssert.Contains(yml, "workflowDocs:\n  - .mde-template/ddd/workflows/ddd.md");
            StringAssert.Contains(yml, "ownershipDoc: responsabilita.md");

            var ownership = Read(path, "responsabilita.md");
            StringAssert.Contains(ownership, "mde_type: ownership", "il progetto non aveva il documento: nasce");
            StringAssert.Contains(ownership, "| Analista DDD |  |  | ddd-analista |");
            StringAssert.Contains(ownership, "| Product owner |  |  |  |");

            var claude = Read(path, "CLAUDE.md");
            StringAssert.StartsWith(claude, "# Istruzioni del gruppo\n\nRispondi in italiano.\n", "il testo del gruppo resta");
            StringAssert.Contains(claude, "<!-- mde-template:ddd -->\nIl linguaggio del dominio sta in .mde-template/ddd/glossario.md.\n<!-- /mde-template:ddd -->");
            StringAssert.Contains(Read(path, ".github/copilot-instructions.md"), "<!-- mde-template:ddd -->", "anche il file del motore del progetto");

            Assert.AreEqual("", Git(path, "status --porcelain").Out, "tutto in un commit");
            Assert.AreEqual((int.Parse(before) + 2).ToString(), Git(path, "rev-list --count HEAD").Out, "il commit del metodo più l'unione della sua storia");
            Assert.AreEqual("2", Git(path, "rev-list --parents -n 1 HEAD").Out.Split(' ').Length - 1 + "", "un commit di unione: due genitori");
            Assert.IsTrue(outcome.Notes.Any(n => n.Contains("Open roles added in responsabilita.md: Analista DDD, Product owner")), string.Join("\n", outcome.Notes));

            // Il metodo c'è già: non si aggiunge una seconda volta.
            var again = await Assert.ThrowsExactlyAsync<System.InvalidOperationException>(() => Add(ctx, path, Template(ctx, "ddd-bis", DddBranches())));
            StringAssert.Contains(again.Message, "already has the template 'ddd'");
        }

        [TestMethod]
        public async Task Create_a_project_from_the_common_layer_and_a_method()
        {
            if (!GitAvail()) { Assert.Inconclusive("git non disponibile."); return; }
            using var ctx = new AgentCityContext();
            Directory.CreateDirectory(Path.Combine(ctx.Factory.DataDir, "progetti"));
            var path = NewFolder(ctx, "strato-e-ddd");

            var outcome = await Create(ctx, new TemplateCreateRequest
            {
                Path = path, TemplateUrl = Template(ctx, "documenti", ProjectTemplateComposition_Should.Foundation()), Language = "it", MdeVersion = Mde,
                Harness = "claude", Methods = new[] { Template(ctx, "ddd", DddBranches(requires: "documenti")) },
            });

            Assert.AreEqual("documenti", outcome.Id);
            Assert.AreEqual("ddd", outcome.Methods.Single().Id, "requires.templates soddisfatto dallo strato comune");
            StringAssert.Contains(Read(path, ".development.yml"), "- id: ddd\n");
            Assert.AreEqual(Git(path, "rev-parse HEAD").Out, Git(path, "rev-parse origin/main").Out, "pubblicato con il metodo");
            StringAssert.Contains(Read(path, "CLAUDE.md"), "<!-- mde-template:ddd -->");
            Assert.AreEqual("", Git(path, "status --porcelain").Out);
        }

        [TestMethod]
        public async Task Create_a_project_from_the_common_layer_and_a_method_with_the_engine_chosen_and_nothing_left_to_commit()
        {
            if (!GitAvail()) { Assert.Inconclusive("git non disponibile."); return; }
            using var ctx = new AgentCityContext();
            Directory.CreateDirectory(Path.Combine(ctx.Factory.DataDir, "progetti"));
            var path = NewFolder(ctx, "solo-ddd");

            var outcome = await Create(ctx, new TemplateCreateRequest
            {
                Path = path, TemplateUrl = Strato(ctx), Methods = new[] { Template(ctx, "ddd", DddBranches()) }, Language = "it", MdeVersion = Mde, Harness = "claude",
            });

            Assert.AreEqual("ddd", outcome.Methods.Single().Id);
            StringAssert.Contains(Read(path, ".development.yml"), "harness:\n  target: claude");
            StringAssert.Contains(Read(path, ".development.yml"), "agentCity:\n  enabled: true", "il metodo porta un workflow: la città si accende");
            Assert.IsTrue(outcome.Notes.Any(n => n.Contains("Agent city turned on: the workflows of «Sviluppo con DDD» run there")), string.Join("\n", outcome.Notes));
            StringAssert.Contains(Read(path, "CLAUDE.md"), "<!-- mde-template:ddd -->", "le istruzioni nel file del motore scelto");
            var gitignore = Read(path, ".gitignore");
            foreach (var line in new[] { ".md/", ".mdapplicationtoopen", ".mdchangeignore", ".mdFoldersIgnore" })
                StringAssert.Contains(gitignore, line + "\n");
            Assert.IsTrue(File.Exists(Path.Combine(path, ".mdFoldersIgnore")), "i file di MDE ci sono, ignorati");
            Assert.AreEqual("", Git(path, "status --porcelain --untracked-files=all").Out, "appena creato, niente da committare");
            Assert.IsTrue(outcome.Notes.Any(n => n.Contains("Project engine: claude")), string.Join("\n", outcome.Notes));

            var bad = await Assert.ThrowsExactlyAsync<System.InvalidOperationException>(() => Create(ctx, new TemplateCreateRequest
            {
                Path = NewFolder(ctx, "motore-strano"), TemplateUrl = Strato(ctx), Methods = new[] { Template(ctx, "ddd-2", DddBranches()) }, Language = "it", MdeVersion = Mde, Harness = "vim",
            }));
            StringAssert.Contains(bad.Message, "The engine 'vim' does not exist");
        }

        [TestMethod]
        public async Task Say_that_fuseki_is_off_when_the_method_needs_it_and_leave_the_setting_alone()
        {
            if (!GitAvail()) { Assert.Inconclusive("git non disponibile."); return; }
            using var ctx = new AgentCityContext();
            var path = await Project(ctx, "con-fuseki");
            var branches = DddBranches();
            branches["main"][".mde-template/ddd/mde-template.yml"] = Ddd().Replace("languages:", "requires:\n  features: [fuseki]\nlanguages:");

            var outcome = await Add(ctx, path, Template(ctx, "ddd", branches));

            Assert.IsTrue(outcome.Notes.Any(n => n.Contains("uses Fuseki, which is off for this project") && n.Contains("Fuseki tab")),
                          string.Join("\n", outcome.Notes));
            Assert.AreEqual("", Git(path, "status --porcelain").Out, "il metodo entra lo stesso, con la nota");
        }

        [TestMethod]
        public async Task Mark_the_code_folders_of_a_template_or_say_that_there_is_none()
        {
            if (!GitAvail()) { Assert.Inconclusive("git non disponibile."); return; }
            using var ctx = new AgentCityContext();

            // Senza cartelle di codice: la nota dice come segnarne una.
            var path = await Project(ctx, "senza-codice");
            var plain = DddBranches();
            plain["main"][".mde-template/ddd/mde-template.yml"] = Ddd().Replace("languages:", "requires:\n  features: [code]\nlanguages:");
            var outcome = await Add(ctx, path, Template(ctx, "ddd", plain));
            Assert.IsTrue(outcome.Notes.Any(n => n.Contains("has no code folder yet") && n.Contains("Development environment")), string.Join("\n", outcome.Notes));

            // Con l'esempio: il codice arriva come seme e la cartella si segna.
            var other = await Project(ctx, "con-codice");
            var example = DddBranches();
            example["main"][".mde-template/ddd/semi/Ticket.cs"] = "namespace Alpina; public class Ticket { }\n";
            example["main"][".mde-template/ddd/mde-template.yml"] = Ddd().Replace("languages:", "requires:\n  features: [code]\nlanguages:") +
                "seeds:\n  - { from: .mde-template/ddd/semi/Ticket.cs, to: codice/Tickets/Ticket.cs }\n" +
                "programs:\n  - { path: codice, languages: [csharp] }\n";
            var marked = await Add(ctx, other, Template(ctx, "ddd-esempio", example));

            var yml = Read(other, ".development.yml");
            StringAssert.Contains(yml, "- path: codice\n  tags:\n  - program\n");
            StringAssert.Contains(yml, "codeGraph:\n    languages:\n    - csharp");
            Assert.IsTrue(marked.Notes.Any(n => n.Contains("Code folders marked for the code graph: codice (csharp)")), string.Join("\n", marked.Notes));
            Assert.IsFalse(marked.Notes.Any(n => n.Contains("has no code folder yet")), "la cartella c'è: niente nota");
            Assert.AreEqual("", Git(other, "status --porcelain").Out);
        }

        [TestMethod]
        public async Task Say_how_many_starting_files_and_where_when_they_are_many()
        {
            if (!GitAvail()) { Assert.Inconclusive("git non disponibile."); return; }
            using var ctx = new AgentCityContext();
            var path = await Project(ctx, "tanti-semi");
            var branches = DddBranches();
            var seeds = "seeds:\n";
            foreach (var to in new[] { "modello/a.md", "modello/b.md", "modello/c/d.md", "dati/e.md", "LEGGIMI-DDD.md" })
            {
                var from = ".mde-template/ddd/semi/" + to.Replace('/', '-');
                branches["main"][from] = "# " + to + "\n";
                seeds += $"  - {{ from: {from}, to: {to} }}\n";
            }
            branches["main"][".mde-template/ddd/mde-template.yml"] = Ddd() + seeds;

            var outcome = await Add(ctx, path, Template(ctx, "ddd", branches));

            Assert.IsTrue(outcome.Notes.Any(n => n.Contains("starting files, now the group's: 5 files in modello/, dati/, LEGGIMI-DDD.md.")),
                          string.Join("\n", outcome.Notes));
            Assert.IsTrue(File.Exists(Path.Combine(path, "modello", "c", "d.md")));
        }

        [TestMethod]
        public async Task Leave_the_project_as_it_was_when_the_method_cannot_be_added()
        {
            if (!GitAvail()) { Assert.Inconclusive("git non disponibile."); return; }
            using var ctx = new AgentCityContext();
            var path = await Project(ctx, "rifiuti");
            var head = Git(path, "rev-parse HEAD").Out;
            async Task<string> Refused(string url)
            {
                var ex = await Assert.ThrowsExactlyAsync<System.InvalidOperationException>(() => Add(ctx, path, url));
                Assert.AreEqual(head, Git(path, "rev-parse HEAD").Out, ex.Message);
                Assert.AreEqual("", Git(path, "status --porcelain").Out, "niente lasciato indietro: " + ex.Message);
                Assert.AreEqual("origin\ntemplate-demo", Git(path, "remote").Out, "nessun remoto in più: " + ex.Message);
                return ex.Message;
            }

            StringAssert.Contains(await Refused(Template(ctx, "fuori", DddBranches(extraFile: "README.md"))), "has files outside its folder (README.md)");
            StringAssert.Contains(await Refused(Template(ctx, "dipende", DddBranches(requires: "iso-base"))), "needs iso-base, which the project does not have");
            StringAssert.Contains(await Refused(Template(ctx, "rotto", DddBranches(workflow: DddWorkflow.Replace("\"agent\": \"ddd-analista\"", "\"agent\": \"ddd-inesistente\"")))),
                "the project's workflows cannot be read");
            StringAssert.Contains(await Refused(Template(ctx, "demo-bis", DemoBranches())), "already has the template 'demo'");
            Assert.IsFalse(File.Exists(Path.Combine(path, "responsabilita.md")), "il documento nato per il metodo rifiutato non resta");

            File.AppendAllText(Path.Combine(path, "README.md"), "una modifica\n");
            var dirty = await Assert.ThrowsExactlyAsync<System.InvalidOperationException>(() => Add(ctx, path, Template(ctx, "ddd", DddBranches())));
            StringAssert.Contains(dirty.Message, "uncommitted changes");
        }
    }
}
