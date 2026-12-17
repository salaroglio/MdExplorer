using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json.Nodes;
using Json.Schema;
using MdExplorer.Features.Agents.Workflow;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MdExplorer.Features.Tests.Agents
{
    /// <summary>
    /// Lo schema JSON del workflow e il parser dicono le stesse cose (sprint 2026-12-15-Tipo-Di-Dato-Obbligatorio, F3):
    /// le stesse chiavi in ogni punto, e lo stesso sì o no su un workflow completo e sulle sue varianti sbagliate.
    /// Il parser resta l'autorità (D7): qui si controlla che lo schema non lo contraddica.
    /// </summary>
    [TestClass]
    public class WorkflowSchema_Should
    {
        private static readonly JsonSchema Schema = JsonSchema.FromText(WorkflowSchema.Json);

        /// <summary>Un workflow che usa ogni forma del formato 4.</summary>
        private const string Full = @"{
  ""mde_workflow"": 4,
  ""title"": ""Collaudo"",
  ""description"": ""Dal perimetro alla decisione."",
  ""launch"": { ""by"": [""Test Leader"", ""Responsabile""] },
  ""branch"": { ""from"": [""iniziativa"", ""@date""] },
  ""variables"": {
    ""iniziativa"": { ""description"": ""l'iniziativa"", ""from"": ""launch"", ""type"": ""text"", ""default"": ""Acme"" },
    ""documenti"": { ""description"": ""i documenti guida"", ""from"": ""launch"", ""type"": ""dir"" },
    ""allegati"": { ""description"": ""gli allegati"", ""from"": ""launch"", ""type"": ""files"" },
    ""rischio"": { ""description"": ""il rischio calcolato"", ""from"": ""rischi"", ""type"": ""text"" },
    ""decisione"": { ""description"": ""la decisione"", ""from"": ""decidi.procedi"", ""type"": ""text"" },
    ""verbale"": { ""description"": ""il verbale"", ""from"": ""decidi.procedi"", ""type"": ""file"" }
  },
  ""steps"": [
    { ""id"": ""perimetro"", ""agent"": ""capo"", ""title"": ""Delimitare"", ""trigger"": { ""launch"": true },
      ""brief"": ""Delimita {iniziativa}."", ""approval"": { ""by"": ""Responsabile"" },
      ""inputs"": { ""taglio"": { ""ask"": ""required"", ""label"": ""Quale taglio"" }, ""nota"": { ""ask"": ""optional"" }, ""fonti"": ""{documenti}"" } },
    { ""id"": ""rischi"", ""agent"": ""analista"", ""trigger"": { ""after"": [""perimetro""], ""wait"": ""any"" }, ""optional"": true,
      ""inputs"": { ""perimetro"": { ""from"": ""perimetro.report"" }, ""altro"": { ""from"": [""perimetro.report"", ""perimetro.note""] } },
      ""values"": { ""livello"": ""rischio"" } },
    { ""id"": ""decidi"", ""person"": ""Responsabile"", ""title"": ""Decidere"", ""task"": ""Decidi con rischio {rischio}."",
      ""trigger"": { ""after"": [""rischi""] },
      ""outcomes"": [ { ""id"": ""procedi"", ""label"": ""Procedi"", ""values"": [""decisione"", ""verbale""] }, { ""id"": ""ferma"", ""label"": ""Ferma"" } ],
      ""produces"": [ { ""id"": ""verbale"", ""path"": ""collaudo/verbali/verbale-*.md"", ""note"": ""il verbale"" } ] },
    { ""id"": ""comunica"", ""agent"": ""capo"", ""trigger"": { ""reply"": ""procedi"", ""to"": ""decidi"" }, ""brief"": ""Comunica: {decisione}."" },
    { ""id"": ""estrai"", ""title"": ""Estrarre"", ""run"": ""tools/estrai.py"", ""args"": [""--iniziativa"", ""{iniziativa}"", ""--fonti={documenti}""],
      ""owner"": ""Test Leader"", ""sandbox"": ""network"", ""trigger"": { ""after"": [""perimetro""] },
      ""produces"": [ { ""id"": ""requisiti"", ""path"": ""collaudo/requisiti.md"" } ] }
  ],
  ""loops"": [
    { ""id"": ""rifai"", ""steps"": [""perimetro""], ""until"": ""approved"", ""max"": 3, ""restart"": ""manual"" },
    { ""id"": ""tre-giri"", ""steps"": [""rischi""], ""times"": 3 }
  ]
}";

        private static bool SchemaAccepts(string json) => Schema.Evaluate(JsonNode.Parse(json)).IsValid;

        /// <summary>Che cosa dice MDE: il parser, più il tipo obbligatorio delle variabili (F1).</summary>
        private static (bool Valid, string Why) MdeAccepts(string json)
        {
            var r = WorkflowParser.Parse(json);
            var issues = r.Issues.Where(i => i.Severity == WorkflowSeverity.Error).ToList();
            if (r.Descriptor != null) issues.AddRange(WorkflowBinder.MissingTypes(r.Descriptor));
            return (issues.Count == 0, string.Join("\n", issues));
        }

        private static string Change(Action<JsonObject> change)
        {
            var root = JsonNode.Parse(Full)!.AsObject();
            change(root);
            return root.ToJsonString();
        }

        private static JsonObject Step(JsonObject root, string id) => root["steps"]!.AsArray().Select(s => s!.AsObject()).Single(s => (string)s["id"]! == id);
        private static JsonObject Variable(JsonObject root, string name) => root["variables"]![name]!.AsObject();
        private static JsonObject Loop(JsonObject root, string id) => root["loops"]!.AsArray().Select(s => s!.AsObject()).Single(s => (string)s["id"]! == id);

        [TestMethod]
        public void Accept_the_complete_workflow_like_the_parser()
        {
            var mde = MdeAccepts(Full);
            Assert.IsTrue(mde.Valid, mde.Why);
            Assert.IsTrue(SchemaAccepts(Full), Schema.Evaluate(JsonNode.Parse(Full), new EvaluationOptions { OutputFormat = OutputFormat.List }).Details.Where(d => !d.IsValid).Select(d => d.InstanceLocation + " " + string.Join(", ", d.Errors?.Values ?? Array.Empty<string>())).Aggregate("", (a, b) => a + "\n" + b));
            Assert.IsTrue(SchemaAccepts(GaraDiProva.Workflow), "la gara di prova");
        }

        public static IEnumerable<object[]> Wrong() => new (string Name, Action<JsonObject> Change)[]
        {
            ("versione 3", r => r["mde_workflow"] = 3),
            ("chiave in cima sconosciuta", r => r["autore"] = "io"),
            ("senza titolo", r => r.Remove("title")),
            ("titolo vuoto", r => r["title"] = " "),
            ("senza step", r => r["steps"] = new JsonArray()),
            ("launch senza by", r => r["launch"] = new JsonObject()),
            ("branch senza from", r => r["branch"] = new JsonObject()),
            ("branch con una chiave sconosciuta", r => r["branch"]!["date"] = true),
            ("branch come testo", r => r["branch"] = "iniziativa"),
            ("pezzo del ramo che non esiste come forma", r => r["branch"]!["from"] = new JsonArray("iniziativa", "@data")),
            ("pezzi del ramo vuoti", r => r["branch"]!["from"] = new JsonArray()),
            ("nome di variabile maiuscolo", r => r["variables"]!["Codice"] = new JsonObject { ["description"] = "x", ["from"] = "launch", ["type"] = "text" }),
            ("variabile senza tipo", r => Variable(r, "documenti").Remove("type")),
            ("tipo che non esiste", r => Variable(r, "documenti")["type"] = "folder"),
            ("variabile senza descrizione", r => Variable(r, "documenti").Remove("description")),
            ("chiave di variabile sconosciuta", r => Variable(r, "documenti")["obbligatoria"] = true),
            ("origine scritta male", r => Variable(r, "documenti")["from"] = "a.b.c"),
            ("valore proposto su una variabile non iniziale", r => Variable(r, "rischio")["default"] = "alto"),
            ("chiave di step sconosciuta", r => Step(r, "perimetro")["colore"] = "blu"),
            ("skill della versione 3", r => Step(r, "perimetro")["skill"] = "capo"),
            ("start della versione 3", r => Step(r, "perimetro")["start"] = "manual"),
            ("id non kebab-case", r => Step(r, "comunica")["id"] = "Comunica"),
            ("step di nessuno", r => Step(r, "comunica").Remove("agent")),
            ("step di agente e persona", r => Step(r, "comunica")["person"] = "Responsabile"),
            ("persona con brief", r => Step(r, "decidi")["brief"] = "x"),
            ("persona senza esiti", r => Step(r, "decidi").Remove("outcomes")),
            ("persona lanciata", r => Step(r, "decidi")["trigger"] = new JsonObject { ["launch"] = true }),
            ("agente con esiti", r => Step(r, "comunica")["outcomes"] = new JsonArray(new JsonObject { ["id"] = "ok", ["label"] = "Ok" })),
            ("optional non booleano", r => Step(r, "rischi")["optional"] = "sì"),
            ("senza trigger", r => Step(r, "comunica").Remove("trigger")),
            ("trigger con due forme", r => Step(r, "comunica")["trigger"]!["after"] = new JsonArray("rischi")),
            ("launch falso", r => Step(r, "perimetro")["trigger"] = new JsonObject { ["launch"] = false }),
            ("wait su reply", r => Step(r, "comunica")["trigger"]!["wait"] = "all"),
            ("wait che non esiste", r => Step(r, "rischi")["trigger"]!["wait"] = "some"),
            ("after vuoto", r => Step(r, "rischi")["trigger"]!["after"] = new JsonArray()),
            ("ingresso entry point sconosciuto", r => Step(r, "perimetro")["inputs"]!["taglio"] = new JsonObject { ["ask"] = "maybe" }),
            ("ingresso vuoto", r => Step(r, "perimetro")["inputs"]!["fonti"] = " "),
            ("ingresso da un'uscita scritta male", r => Step(r, "rischi")["inputs"]!["perimetro"] = new JsonObject { ["from"] = "perimetro" }),
            ("nome di ingresso maiuscolo", r => Step(r, "perimetro")["inputs"]!["Fonti"] = "x"),
            ("valore verso un nome con le graffe", r => Step(r, "rischi")["values"]!["livello"] = "{rischio}"),
            ("esito senza etichetta", r => Step(r, "decidi")["outcomes"]![1]!.AsObject().Remove("label")),
            ("documento della persona fuori dal progetto", r => Step(r, "decidi")["produces"]![0]!["path"] = "../fuori.md"),
            ("documento con la barra rovescia", r => Step(r, "decidi")["produces"]![0]!["path"] = "collaudo\\verbale.md"),
            ("asterisco in una cartella", r => Step(r, "decidi")["produces"]![0]!["path"] = "collaudo/*/verbale.md"),
            ("ciclo until e times insieme", r => Loop(r, "rifai")["times"] = 2),
            ("ciclo senza tipo", r => { Loop(r, "rifai").Remove("until"); Loop(r, "rifai").Remove("restart"); Loop(r, "rifai").Remove("max"); }),
            ("until diverso da approved", r => Loop(r, "rifai")["until"] = "done"),
            ("until senza restart", r => Loop(r, "rifai").Remove("restart")),
            ("max zero", r => Loop(r, "rifai")["max"] = 0),
            ("times uno", r => Loop(r, "tre-giri")["times"] = 1),
            ("times con restart", r => Loop(r, "tre-giri")["restart"] = "auto"),
            ("chiave di ciclo sconosciuta", r => Loop(r, "tre-giri")["pausa"] = 1),
            ("programma senza responsabile", r => Step(r, "estrai").Remove("owner")),
            ("programma e agente", r => Step(r, "estrai")["agent"] = "capo"),
            ("programma e persona", r => Step(r, "estrai")["person"] = "Responsabile"),
            ("programma .cmd", r => Step(r, "estrai")["run"] = "tools/estrai.cmd"),
            ("programma .bat maiuscolo", r => Step(r, "estrai")["run"] = "tools/ESTRAI.BAT"),
            ("programma fuori dal progetto", r => Step(r, "estrai")["run"] = "../estrai.py"),
            ("programma dalla radice del disco", r => Step(r, "estrai")["run"] = "/usr/bin/python3"),
            ("programma con la barra rovescia", r => Step(r, "estrai")["run"] = "tools\\estrai.py"),
            ("programma con l'asterisco", r => Step(r, "estrai")["run"] = "tools/*.py"),
            ("programma vuoto", r => Step(r, "estrai")["run"] = ""),
            ("isolamento che non esiste", r => Step(r, "estrai")["sandbox"] = "full"),
            ("argomenti non testi", r => Step(r, "estrai")["args"] = new JsonArray(1, 2)),
            ("argomenti come testo", r => Step(r, "estrai")["args"] = "--iniziativa {iniziativa}"),
            ("programma con brief", r => Step(r, "estrai")["brief"] = "x"),
            ("programma con esiti", r => Step(r, "estrai")["outcomes"] = new JsonArray(new JsonObject { ["id"] = "ok", ["label"] = "Ok" })),
            ("programma con ingressi", r => Step(r, "estrai")["inputs"] = new JsonObject { ["fonti"] = "{documenti}" }),
            ("programma facoltativo", r => Step(r, "estrai")["optional"] = true),
            ("agente con responsabile del programma", r => Step(r, "comunica")["owner"] = "Test Leader"),
            ("agente con argomenti", r => Step(r, "comunica")["args"] = new JsonArray("x")),
            ("persona con isolamento", r => Step(r, "decidi")["sandbox"] = "off"),
        }.Select(c => new object[] { c.Name, Change(c.Change) });

        [TestMethod]
        [DynamicData(nameof(Wrong))]
        public void Refuse_what_the_parser_refuses(string name, string json)
        {
            Assert.IsFalse(MdeAccepts(json).Valid, $"{name}: il parser doveva rifiutarlo (il caso di prova è sbagliato)");
            Assert.IsFalse(SchemaAccepts(json), $"{name}: lo schema lo accetta, il parser no");
        }

        [TestMethod]
        public void Know_the_same_keys_as_the_parser()
        {
            string[] Parser(string field) => (string[])typeof(WorkflowParser).GetField(field, BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null)!;
            var schema = JsonNode.Parse(WorkflowSchema.Json)!.AsObject();
            string[] Keys(JsonNode node) => node["properties"]!.AsObject().Select(p => p.Key).OrderBy(k => k).ToArray();
            JsonNode Def(string name) => schema["$defs"]![name]!;

            CollectionAssert.AreEqual(Parser("TopKeys").OrderBy(k => k).ToArray(), Keys(schema), "in cima");
            CollectionAssert.AreEqual(Parser("VariableKeys").OrderBy(k => k).ToArray(), Keys(Def("variable")), "variabile");
            // «skill» e «start» il parser le conosce solo per dire che non ci sono più.
            CollectionAssert.AreEqual(Parser("StepKeys").Except(new[] { "skill", "start" }).OrderBy(k => k).ToArray(), Keys(Def("step")), "step");
            CollectionAssert.AreEqual(Parser("OutcomeKeys").OrderBy(k => k).ToArray(), Keys(Def("outcome")), "esito");
            CollectionAssert.AreEqual(Parser("PersonOutputKeys").OrderBy(k => k).ToArray(), Keys(Def("personOutput")), "documento della persona");
            CollectionAssert.AreEqual(Parser("TriggerKeys").OrderBy(k => k).ToArray(), Keys(Def("trigger")), "trigger");
            CollectionAssert.AreEqual(Parser("LoopKeys").OrderBy(k => k).ToArray(), Keys(Def("loop")), "ciclo");
            CollectionAssert.AreEqual(WorkflowDescriptor.VariableTypeNames.OrderBy(k => k).ToArray(),
                Def("variable")["properties"]!["type"]!["enum"]!.AsArray().Select(x => (string)x!).OrderBy(k => k).ToArray(), "tipi di dato");
            Assert.AreEqual(WorkflowParser.SupportedVersion, (int)schema["properties"]!["mde_workflow"]!["const"]!);
        }

        [TestMethod]
        public void Write_its_copy_in_the_project_only_when_missing_or_different()
        {
            var root = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "mde-schema-" + Guid.NewGuid().ToString("N"));
            System.IO.Directory.CreateDirectory(root);
            try
            {
                Assert.IsTrue(WorkflowSchema.WriteProjectCopy(root));
                Assert.AreEqual(WorkflowSchema.Json, System.IO.File.ReadAllText(System.IO.Path.Combine(root, ".md", "schemas", "workflow-4.schema.json")));
                Assert.IsFalse(WorkflowSchema.WriteProjectCopy(root), "uguale: non la riscrive");
                System.IO.File.WriteAllText(WorkflowSchema.ProjectCopyPath(root), "{}");
                Assert.IsTrue(WorkflowSchema.WriteProjectCopy(root), "diversa: la aggiorna");
            }
            finally { System.IO.Directory.Delete(root, true); }
        }
    }
}
