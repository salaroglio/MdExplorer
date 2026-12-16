using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MdExplorer.Features.Agents.Workflow;
using MdExplorer.Features.Yaml;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MdExplorer.Features.Tests.Agents
{
    /// <summary>
    /// La gara del demo nella forma «un agente, un lavoro» (mde_workflow 4): il workflow, le schede dei cinque agenti con la loro
    /// interfaccia, il documento delle responsabilità. È il caso di riferimento dei test del workflow e dello schedulatore.
    /// </summary>
    internal static class GaraDiProva
    {
        public const string Workflow = @"{
  ""mde_workflow"": 4,
  ""title"": ""Gara: dal bando alla decisione"",
  ""description"": ""Dal bando trovato sul portale alla decisione dell'account manager."",
  ""variables"": {
    ""codice"": { ""description"": ""il codice del bando, scelto con «Avvia il giro»"", ""from"": ""ricerca.avvia-giro"", ""type"": ""text"" },
    ""capitolato"": { ""description"": ""il documento di gara scaricato per quel bando"", ""from"": ""ricerca.avvia-giro"", ""type"": ""file"" },
    ""ricerca"": { ""description"": ""la ricerca dell'account manager"", ""from"": ""ricerca.avvia-giro"", ""type"": ""file"" }
  },
  ""steps"": [
    { ""id"": ""ricerca"", ""agent"": ""account-manager"", ""title"": ""Cerca i bandi"", ""trigger"": { ""launch"": true } },
    { ""id"": ""tecnica"", ""agent"": ""responsabile-tecnico"", ""title"": ""Scheda tecnica"",
      ""trigger"": { ""reply"": ""avvia-giro"", ""to"": ""ricerca"" }, ""inputs"": { ""criterio"": ""2 — competenza"" } },
    { ""id"": ""contratto"", ""agent"": ""responsabile-legale"", ""title"": ""Scheda contrattuale"",
      ""trigger"": { ""reply"": ""avvia-giro"", ""to"": ""ricerca"" }, ""inputs"": { ""criterio"": ""4 — rischio contrattuale"" } },
    { ""id"": ""delivery"", ""agent"": ""responsabile-delivery"", ""title"": ""Scheda di delivery"",
      ""trigger"": { ""reply"": ""avvia-giro"", ""to"": ""ricerca"" }, ""inputs"": { ""criterio"": ""3 — tempi di consegna"" } },
    { ""id"": ""sintesi"", ""agent"": ""responsabile-offerta"", ""title"": ""Sintesi per decidere"",
      ""trigger"": { ""after"": [""tecnica"", ""contratto"", ""delivery""], ""wait"": ""all"" },
      ""inputs"": { ""schede"": { ""from"": [""tecnica.scheda"", ""contratto.scheda"", ""delivery.scheda""] } } },
    {
      ""id"": ""decisione"",
      ""person"": ""Account manager"",
      ""title"": ""Decidi se partecipare"",
      ""trigger"": { ""after"": [""sintesi""] },
      ""task"": ""Leggi la sintesi sul bando {codice} e decidi se Pentagroup partecipa."",
      ""inputs"": { ""sintesi"": { ""from"": ""sintesi.sintesi"" } },
      ""outcomes"": [ { ""id"": ""partecipa"", ""label"": ""Partecipiamo"" }, { ""id"": ""rinuncia"", ""label"": ""Non partecipiamo"" } ]
    }
  ],
  ""loops"": [
    { ""id"": ""rifacimento"", ""steps"": [""tecnica"", ""contratto"", ""delivery""], ""until"": ""approved"", ""restart"": ""manual"" }
  ]
}";

        /// <summary>
        /// La gara senza la decisione della persona e con un brief per passo: il caso degli scenari dello schedulatore.
        /// </summary>
        public const string Plain = @"{
  ""mde_workflow"": 4, ""title"": ""Gara"",
  ""variables"": {
    ""codice"": { ""description"": ""il bando"", ""from"": ""ricerca.avvia-giro"", ""type"": ""text"" },
    ""capitolato"": { ""description"": ""il documento di gara"", ""from"": ""ricerca.avvia-giro"", ""type"": ""file"" },
    ""ricerca"": { ""description"": ""la ricerca"", ""from"": ""ricerca.avvia-giro"", ""type"": ""file"" }
  },
  ""steps"": [
    { ""id"": ""ricerca"", ""agent"": ""account-manager"", ""trigger"": { ""launch"": true } },
    { ""id"": ""tecnica"", ""agent"": ""responsabile-tecnico"", ""trigger"": { ""reply"": ""avvia-giro"", ""to"": ""ricerca"" },
      ""brief"": ""Scrivi la scheda tecnica sul bando {codice}."", ""inputs"": { ""criterio"": ""2"" } },
    { ""id"": ""contratto"", ""agent"": ""responsabile-legale"", ""trigger"": { ""reply"": ""avvia-giro"", ""to"": ""ricerca"" },
      ""brief"": ""Scrivi la scheda contrattuale sul bando {codice}."", ""inputs"": { ""criterio"": ""4"" } },
    { ""id"": ""delivery"", ""agent"": ""responsabile-delivery"", ""trigger"": { ""reply"": ""avvia-giro"", ""to"": ""ricerca"" },
      ""brief"": ""Scrivi la scheda di delivery sul bando {codice}."", ""inputs"": { ""criterio"": ""3"" } },
    { ""id"": ""sintesi"", ""agent"": ""responsabile-offerta"", ""trigger"": { ""after"": [""tecnica"", ""contratto"", ""delivery""] },
      ""brief"": ""Scrivi la sintesi sul bando {codice}."",
      ""inputs"": { ""schede"": { ""from"": [""tecnica.scheda"", ""contratto.scheda"", ""delivery.scheda""] } } }
  ],
  ""loops"": [ { ""id"": ""rifacimento"", ""steps"": [""tecnica"", ""contratto"", ""delivery""], ""until"": ""approved"", ""restart"": ""manual"" } ]
}";

        /// <summary>Il prompt in fondo a una scheda: i parametri sono gli ingressi del lavoro (<c>NOME — descrizione</c>).</summary>
        public static string Prompt(string title, string task, params string[] parameters) =>
            "\n<!-- mde:prompt-template:start -->\n## Prompt template\n\n# " + title + "\n\n## Parameters\n\n```params\n"
            + string.Concat(parameters.Select(p => "# @param " + p + "\n")) + "```\n\n## Task\n\n" + task + "\n<!-- mde:prompt-template:end -->\n";

        public static readonly string AccountManager = @"---
a2a:
  name: account-manager
  reads:
    - { path: gara/bandi.md, note: i bandi del committente }
    - { path: gara/profilo.md, section: Criteri di valutazione di un bando, note: i cinque criteri }
  outputs:
    - { id: ricerca, path: gara/ricerche/ricerca-*.md, note: con una domanda per ciascuno }
    - { id: capitolato, path: gara/documenti/*-capitolato.md, action: downloads }
  replies:
    - id: avvia-giro
      label: Avvia il giro su {codice}
      description: Parte la valutazione del bando {codice} sul documento {capitolato}, con la ricerca {ricerca}.
      message: avvia {codice}
      values: [codice, capitolato, ricerca]
---
corpo
" + Prompt("Cerca i bandi", "Confronta il portale con il registro e il profilo.");

        public static readonly string OfferLead = @"---
a2a:
  name: responsabile-offerta
  outputs:
    - { id: sintesi, path: gara/schede/sintesi.md }
    - { id: registro, path: gara/registro.md, action: updates }
---
corpo
" + Prompt("Sintesi della gara", "Scrivi la sintesi del bando <codice> dalla ricerca <ricerca> e dalle schede <schede>.",
            "CODICE — il codice del bando, type: text", "RICERCA — la ricerca dell'account manager, type: file", "SCHEDE — le schede approvate dei responsabili, type: files");

        /// <summary>La scheda di un responsabile: tutti e tre uguali, con il loro capitolo e la loro scheda.</summary>
        public static string Responsible(string name, string section, string file) => $@"---
a2a:
  name: {name}
  reads:
    - {{ path: gara/profilo.md, section: {section} }}
  outputs:
    - {{ id: scheda, path: gara/schede/{file} }}
---
corpo
" + Prompt("Scheda di un bando", "Scrivi la scheda del bando <codice> sul documento <capitolato> e la ricerca <ricerca>, per il criterio <criterio>.",
            "CODICE — il codice del bando, type: text", "CAPITOLATO — il documento di gara, type: file", "RICERCA — la ricerca dell'account manager, type: file", "CRITERIO — il criterio che ti spetta, type: text");

        public static readonly (string Name, string Text)[] Cards =
        {
            ("account-manager", AccountManager),
            ("responsabile-tecnico", Responsible("responsabile-tecnico", "Tecnica", "tecnica.md")),
            ("responsabile-legale", Responsible("responsabile-legale", "Contratto", "contrattuale.md")),
            ("responsabile-delivery", Responsible("responsabile-delivery", "Delivery", "delivery.md")),
            ("responsabile-offerta", OfferLead),
        };

        public const string Ownership = @"---
mde_type: ownership
---
| Ruolo | Responsabile | Git Email | Agenti |
|-------|--------------|-----------|--------|
| Account manager | Anna | anna@x.it | account-manager |
| Responsabile tecnico | Marco | marco@x.it | responsabile-tecnico |
| Responsabile legale | Anna | anna@x.it | responsabile-legale |
| Responsabile delivery | Anna | anna@x.it | responsabile-delivery |
| Responsabile offerta | Anna | anna@x.it | responsabile-offerta |
";

        public const string Profile = "# Profilo\n\n## Criteri di valutazione di un bando\n\n## Tecnica\n\n## Contratto\n\n## Delivery\n";

        /// <summary>Le schede lette dai testi, senza file: ciò che un giro salva.</summary>
        public static WorkflowCardSet CardSet()
        {
            var parser = new YamlAgentCardParser();
            var set = new WorkflowCardSet();
            foreach (var (name, text) in Cards)
            {
                var card = parser.GetDescriptor(text);
                Assert.IsTrue(card.IsValid, card.RegistrationError);
                set.Agents[name] = new WorkflowCard { Path = $".github/agents/{name}.agent.md", Skills = card.Card.Skills.ToList(), Replies = card.Card.Replies?.ToList() ?? new(), Prompt = card.Prompt };
            }
            return set;
        }

        /// <summary>
        /// Una scheda con il suo unico lavoro, senza ingressi, con al più un'uscita: per i workflow dei test che non sono
        /// la gara. Un agente fa un lavoro solo: una seconda chiamata per lo stesso agente è un errore del test.
        /// </summary>
        public static WorkflowCardSet Job(this WorkflowCardSet set, string agent, string skill, string output = null)
        {
            Assert.IsFalse(set.Agents.ContainsKey(agent), $"'{agent}' ha già il suo lavoro: un agente, un lavoro");
            set.Agents[agent] = new WorkflowCard
            {
                Path = $".github/agents/{agent}.agent.md",
                Prompt = "Fai " + skill + ".",
                Skills = { new MdExplorer.Features.Yaml.Models.AgentCardSkill
                {
                    Id = agent,
                    Description = skill,
                    Outputs = output == null ? null : new List<MdExplorer.Features.Yaml.Models.AgentCardOutput> { new() { Id = "out", Path = output } },
                } },
            };
            return set;
        }

        /// <summary>Il workflow letto e unito alle schede: senza problemi, o il test si ferma dicendo quali.</summary>
        public static WorkflowDescriptor Bound(string json = Workflow, WorkflowCardSet cards = null)
        {
            var r = WorkflowParser.Parse(json);
            Assert.IsTrue(r.IsValid, string.Join("\n", r.Issues));
            // Le «info» (un ingresso collegato per nome) non sono problemi.
            var issues = WorkflowBinder.Bind(r.Descriptor, cards ?? CardSet()).Where(i => i.Severity != WorkflowSeverity.Info).ToList();
            Assert.AreEqual(0, issues.Count, string.Join("\n", issues));
            return r.Descriptor;
        }

        /// <summary>
        /// Un progetto su disco con la gara: workflow, schede in <c>.github/agents</c>, responsabilità, documenti letti e
        /// cartelle delle uscite. <paramref name="change"/> riceve la radice per guastare qualcosa prima della lettura.
        /// </summary>
        public static TempProject Project(Action<string> change = null)
        {
            var root = Path.Combine(Path.GetTempPath(), "gara-" + Guid.NewGuid().ToString("N"));
            void Write(string relative, string text)
            {
                var full = Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar));
                Directory.CreateDirectory(Path.GetDirectoryName(full));
                File.WriteAllText(full, text);
            }
            Write("gara/gara.workflow.json", Workflow);
            foreach (var (name, text) in Cards) Write($".github/agents/{name}.agent.md", text);
            Write("responsabilita.md", Ownership);
            Write("gara/bandi.md", "# Bandi\n");
            Write("gara/profilo.md", Profile);
            Write("gara/registro.md", "# Registro\n");
            foreach (var folder in new[] { "gara/ricerche", "gara/documenti", "gara/schede" })
                Write(folder + "/README.md", "# " + folder + "\n");
            change?.Invoke(root);
            return new TempProject(root);
        }
    }

    internal sealed class TempProject : IDisposable
    {
        public TempProject(string root) => Root = root;
        public string Root { get; }

        public WorkflowCheckResult Check() => WorkflowFile.Check(Root, "gara/gara.workflow.json", "responsabilita.md");

        public void Dispose()
        {
            try { Directory.Delete(Root, true); } catch (IOException) { /* il sistema la ripulirà */ }
        }
    }
}
