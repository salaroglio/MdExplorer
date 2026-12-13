using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.Json.Serialization;
using MdExplorer.Features.Agents.Workflow;
using MdExplorer.Features.Agents.Workflow.Scheduler;
using MdExplorer.Features.Configuration;
using MdExplorer.Features.Federation;
using MdExplorer.Services;
using MdExplorer.Services.Federation;
using MdExplorer.Utilities;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MdExplorer.IntegrationTests
{
    /// <summary>
    /// N7 della valutazione del 07/11, deciso con l'utente: la città degli agenti lavora solo tra MDE che gestiscono la stessa versione
    /// di <c>.development.yml</c>. Chi ne gestisce una più bassa ha la città spenta e l'invito ad aggiornare MDE all'ultima versione;
    /// chi ne gestisce una più alta la scrive nel file. Il registro dei giri e i messaggi fra i computer cambiano con quella versione:
    /// un test ferma chi li cambia senza alzarla.
    /// </summary>
    [TestClass]
    public class CityVersionAlignment_Should
    {
        private string _dir;

        [TestInitialize]
        public void Create() { _dir = Path.Combine(Path.GetTempPath(), "citta-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(_dir); }

        [TestCleanup]
        public void Remove() { if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true); }

        private string Yml => Path.Combine(_dir, ".development.yml");

        private const string Body = "folders: []\nharness:\n  target: claude\nagentCity:\n  enabled: true\n  roomSecret: SEGRETO\n";

        [TestMethod]
        public void Switch_the_city_off_for_an_mde_that_handles_a_lower_version()
        {
            var newer = DevelopmentSchemaSnapshots.Current + 1;
            var check = DevelopmentSchemaCheck.Run($"# mde-schema: {newer}\n" + Body);

            Assert.IsTrue(check.IsOff("agentCity"), "la città resta spenta");
            Assert.IsFalse(check.IsOff("harness"), "il resto funziona");
            var notice = check.Describe((it, en) => it);
            StringAssert.Contains(notice, $"Questo progetto usa la versione {newer} di .development.yml, il tuo MDE gestisce fino alla {DevelopmentSchemaSnapshots.Current}");
            StringAssert.Contains(notice, "per lavorare nella città degli agenti aggiorna MDE all'ultima versione");

            File.WriteAllText(Yml, $"# mde-schema: {newer}\n" + Body);
            var metadata = new ProjectMetadataService(NullLogger<ProjectMetadataService>.Instance);
            Assert.ThrowsExactly<DevelopmentConfigOffException>(() => metadata.EnsureRoomSecret(_dir), "nemmeno la stanza della chat");

            Assert.IsFalse(DevelopmentSchemaCheck.Run($"# mde-schema: {DevelopmentSchemaSnapshots.Current}\n" + Body).IsOff("agentCity"), "stessa versione: la città va");
        }

        [TestMethod]
        public void Raise_the_version_in_the_file_when_the_city_is_on()
        {
            File.WriteAllText(Yml, "# mde-schema: 1\n" + Body);
            Assert.IsTrue(DevelopmentConfigWriter.AlignForCity(Yml));
            Assert.AreEqual($"# mde-schema: {DevelopmentSchemaSnapshots.CityFileNumber}\n" + Body, File.ReadAllText(Yml), "solo il numero, il resto byte per byte");
            Assert.IsFalse(DevelopmentConfigWriter.AlignForCity(Yml), "già allineato");

            File.WriteAllText(Yml, Body);
            Assert.IsTrue(DevelopmentConfigWriter.AlignForCity(Yml), "senza numero = versione 1");
            StringAssert.StartsWith(File.ReadAllText(Yml), $"# mde-schema: {DevelopmentSchemaSnapshots.CityFileNumber}\n");

            var off = Body.Replace("enabled: true", "enabled: false");
            File.WriteAllText(Yml, off);
            Assert.IsFalse(DevelopmentConfigWriter.AlignForCity(Yml), "città spenta: nessuno da avvisare");
            Assert.AreEqual(off, File.ReadAllText(Yml));
        }

        // ---- il numero nel file è quello che il progetto richiede (D12 e D13, 13/12/2026) ----

        private const string NoCity = "folders: []\nharness:\n  target: claude\n";

        private static IReadOnlyList<SchemaSnapshot> Distributed => DevelopmentSchemaSnapshots.All.Where(s => s.Version <= 8).ToList();

        [TestMethod]
        public void Leave_the_number_alone_in_a_project_that_turns_nothing_new_on()
        {
            File.WriteAllText(Yml, $"# mde-schema: {DevelopmentSchemaSnapshots.BaseFileNumber}\n" + NoCity);
            var metadata = new ProjectMetadataService(NullLogger<ProjectMetadataService>.Instance);

            metadata.SetAgentCards(_dir, new MdExplorer.Service.Models.AgentCardsConfig { RequireToolsAndRuntime = true });

            var text = File.ReadAllText(Yml);
            StringAssert.StartsWith(text, $"# mde-schema: {DevelopmentSchemaSnapshots.BaseFileNumber}\n", "il MDE nuovo non alza il numero da solo");
            Assert.IsTrue(DevelopmentSchemaCheck.Run(text, Distributed).AllGood, "un MDE già distribuito non si accorge di niente");
        }

        [TestMethod]
        public void Raise_the_number_when_okf_is_turned_on_and_bring_it_back_when_it_is_turned_off()
        {
            File.WriteAllText(Yml, $"# mde-schema: {DevelopmentSchemaSnapshots.BaseFileNumber}\n" + NoCity);
            var metadata = new ProjectMetadataService(NullLogger<ProjectMetadataService>.Instance);

            var saved = metadata.SetOkfEnabled(_dir, true);

            Assert.IsTrue(saved.Enabled);
            Assert.IsFalse(saved.Native);
            var on = File.ReadAllText(Yml);
            StringAssert.StartsWith(on, $"# mde-schema: {DevelopmentSchemaSnapshots.OkfFileNumber}\n", "il progetto ora richiede il numero di OKF");
            StringAssert.Contains(on, "okf:\n  enabled: true\n  native: false\n");
            Assert.IsTrue(DevelopmentSchemaCheck.Run(on).AllGood, "il MDE di oggi lo gestisce");
            Assert.IsTrue(metadata.GetOkf(_dir).Enabled);

            metadata.SetOkfEnabled(_dir, false);
            StringAssert.StartsWith(File.ReadAllText(Yml), $"# mde-schema: {DevelopmentSchemaSnapshots.BaseFileNumber}\n", "spento di nuovo: il numero torna quello di prima");
        }

        [TestMethod]
        public void Ask_a_distributed_mde_to_update_only_in_a_project_with_okf_on()
        {
            File.WriteAllText(Yml, $"# mde-schema: {DevelopmentSchemaSnapshots.BaseFileNumber}\n" + NoCity);
            new ProjectMetadataService(NullLogger<ProjectMetadataService>.Instance).SetOkfEnabled(_dir, true);

            var check = DevelopmentSchemaCheck.Run(File.ReadAllText(Yml), Distributed);

            Assert.IsTrue(check.WrittenByNewerMde);
            Assert.IsTrue(check.IsOff("okf"), "spegne il gruppo che non conosce");
            Assert.IsFalse(check.IsOff("harness"), "il resto funziona");
            StringAssert.Contains(check.Describe((it, en) => it), "aggiorna MDE all'ultima versione");
        }

        // ---- i formati condivisi della città ----

        /// <summary>
        /// L'impronta dei formati che i computer della città si scambiano, per numero scritto in testa a .development.yml. Cambi la
        /// forma di uno di questi tipi? Alza <c>DevelopmentSchemaSnapshots.Current</c> (con l'istantanea nuova, anche identica), porta
        /// <c>DevelopmentSchemaSnapshots.CityFileNumber</c> allo stesso numero e aggiungi qui l'impronta: così chi è indietro ha la
        /// città spenta invece di bloccarsi su un giro o un messaggio che non capisce. Un cambio che la città non la tocca alza
        /// solo <c>Current</c>: il numero dei progetti con la città accesa resta fermo (D12, 13/12/2026).
        /// </summary>
        private static readonly Dictionary<int, string> CityFormats = new()
        {
            [2] = "d415107d2c0c4165",
            [3] = "d415107d2c0c4165",   // la città non è cambiata: lo schema 3 aggiunge solo agentCards
            [4] = "d415107d2c0c4165",   // la città non è cambiata nemmeno con lo schema 4
            [5] = "d415107d2c0c4165",   // nemmeno con il 5 (codex): misurato il 30/11 sul codice di prima dello sprint del metodo
            [6] = "a7b114d2b000c7de",   // schede con i valori calcolati (30/11) e «il workflow al centro» (01/12): variabili iniziali nel giro, entry point, prompt nella scheda
            [7] = "07c21a79390e6f78",   // il tipo delle variabili del workflow e dei parametri (testo, documento, cartella, più documenti), 01/12
            [8] = "07c21a79390e6f78",   // i tipi non cambiano: lo schema 8 aggiunge la voce «default» delle variabili del workflow, che un MDE indietro rifiuterebbe
            [9] = "244d6ba7ec3505b4",   // ramo del workflow, «Torna a uno step precedente», forma vecchia tolta (04-11/12/2026): cambiati senza alzare il numero, registrati il 13/12
        };

        private static readonly Type[] Shared =
        {
            typeof(RoundHeader), typeof(StepRecord), typeof(WorkflowCardSet), typeof(CityPresence),
            typeof(FederatedRequestPayload), typeof(FederatedResultPayload), typeof(WorkflowNewsPayload),
        };

        private static string Shape()
        {
            var sb = new StringBuilder();
            var seen = new HashSet<Type>();
            void Walk(Type t)
            {
                t = Nullable.GetUnderlyingType(t) ?? t;
                if (t.IsPrimitive || t == typeof(string) || t == typeof(decimal) || t == typeof(DateTime) || t == typeof(DateTimeOffset) || t == typeof(Guid) || t == typeof(TimeSpan)) return;
                if (!seen.Add(t)) return;
                if (t.IsEnum) { sb.Append(t.Name).Append(" enum ").Append(string.Join(",", Enum.GetNames(t))).Append('\n'); return; }
                if (t.IsGenericType && typeof(IEnumerable).IsAssignableFrom(t)) { foreach (var a in t.GetGenericArguments()) Walk(a); return; }
                if (t.IsArray) { Walk(t.GetElementType()); return; }
                sb.Append(t.Name).Append(" {");
                foreach (var p in t.GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(p => p.GetCustomAttribute<JsonIgnoreAttribute>() == null).OrderBy(p => p.Name, StringComparer.Ordinal))
                    sb.Append(' ').Append(p.GetCustomAttribute<JsonPropertyNameAttribute>()?.Name ?? p.Name).Append(':').Append(Name(p.PropertyType));
                sb.Append(" }\n");
                foreach (var p in t.GetProperties(BindingFlags.Public | BindingFlags.Instance)) Walk(p.PropertyType);
            }
            static string Name(Type t) => t.IsGenericType ? t.Name.Split('`')[0] + "<" + string.Join(",", t.GetGenericArguments().Select(Name)) + ">" : t.Name;
            foreach (var t in Shared) Walk(t);
            return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString())))[..16].ToLowerInvariant();
        }

        [TestMethod]
        public void Never_write_a_number_higher_than_the_schema()
        {
            Assert.IsTrue(DevelopmentSchemaSnapshots.RequiredFileNumber(cityOn: true, okfOn: true) <= DevelopmentSchemaSnapshots.Current,
                "Il numero scritto nel file non può superare quello dello schema: questo MDE spegnerebbe la città che ha appena scritto.");
            Assert.AreEqual(DevelopmentSchemaSnapshots.BaseFileNumber, DevelopmentSchemaSnapshots.RequiredFileNumber(cityOn: false, okfOn: false));
        }

        [TestMethod]
        public void Raise_the_version_when_a_shared_city_format_changes()
        {
            var now = Shape();
            var current = DevelopmentSchemaSnapshots.CityFileNumber;
            Assert.IsTrue(CityFormats.TryGetValue(current, out var known),
                $"Manca l'impronta dei formati della città per il numero {current}: aggiungi [{current}] = \"{now}\" a CityFormats.");
            Assert.AreEqual(known, now,
                $"Un formato condiviso della città (registro dei giri, schede, messaggi fra i computer) è cambiato con la versione {current}: " +
                $"alza DevelopmentSchemaSnapshots.Current, aggiungi l'istantanea, porta CityFileNumber allo stesso numero e aggiungi la sua impronta \"{now}\" a CityFormats. " +
                "Altrimenti un MDE indietro resta nella città e si blocca su ciò che non capisce.");
        }
    }
}
