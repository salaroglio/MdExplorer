using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using MdExplorer.IntegrationTests.Infrastructure;
using MdExplorer.Utilities;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MdExplorer.IntegrationTests
{
    /// <summary>
    /// La finestra di creazione compare una volta sola, quindi cambiare harness a un progetto già
    /// esistente deve poterlo fare la pagina delle impostazioni. Qui si verifica che gli endpoint
    /// facciano davvero le due cose che servono — scrivere la scelta <b>e</b> installare i file
    /// dove il nuovo harness li vuole — senza fare quella che non va fatta: cancellare i file
    /// dell'harness precedente.
    /// <para>Sprint: docs-internal/Sprints/2026-08-31-Opencode-Harness-Support.md, fase F5.</para>
    /// </summary>
    [TestClass]
    public class HarnessSettingsEndpoint_Should
    {
        private static StringContent Json(object body)
            => new(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");

        private static async Task<JsonElement> ReadJson(HttpResponseMessage res)
            => JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement;

        [TestMethod]
        public async Task Install_the_opencode_files_when_the_harness_is_switched()
        {
            using var ctx = new AgentCityContext();
            var (_, path) = ctx.SeedProject("cambio-harness");

            // Il progetto nasce Copilot, come un qualunque progetto esistente.
            MdExplorer.Service.ProjectsManager.ConfigTemplates(path, null, HarnessTarget.Copilot);
            Assert.IsTrue(File.Exists(Path.Combine(path, ".github", "skills", "mde-doc", "SKILL.md")));

            var res = await ctx.Client.PostAsync("/api/ProjectSettings/SetHarness",
                Json(new { projectPath = path, target = "opencode" }));
            Assert.AreEqual(HttpStatusCode.OK, res.StatusCode, await res.Content.ReadAsStringAsync());

            Assert.IsTrue(File.Exists(Path.Combine(path, ".opencode", "skills", "mde-doc", "SKILL.md")),
                "cambiare harness deve installare subito i file, non aspettare la riapertura");
            Assert.IsTrue(File.Exists(Path.Combine(path, "AGENTS.md")));
            Assert.AreEqual(HarnessTarget.OpenCode, HarnessSettings.Read(path));
        }

        /// <summary>
        /// Al cambio di motore i file di MDE seguono il motore (decisione dell'utente del 09/11/2026: «non ci deve essere alcun
        /// dubbio su quale harness sta venendo usato»), ma quelli dell'utente restano dove sono: sono file del suo repository,
        /// magari personalizzati, e cancellarli per un cambio di impostazione sarebbe un danno non richiesto. Prima del 09/11
        /// il test voleva che anche le copie di MDE restassero (01/09/2026).
        /// </summary>
        [TestMethod]
        public async Task Move_the_mde_files_to_the_new_engine_and_leave_the_users_files_where_they_are()
        {
            using var ctx = new AgentCityContext();
            var (_, path) = ctx.SeedProject("niente-cancellazioni");
            MdExplorer.Service.ProjectsManager.ConfigTemplates(path, null, HarnessTarget.Copilot);
            var mine = Path.Combine(path, ".github", "skills", "mia-skill", "SKILL.md");
            Directory.CreateDirectory(Path.GetDirectoryName(mine));
            const string text = "---\nname: mia-skill\ndescription: una skill mia\n---\n# Mia\n";
            File.WriteAllText(mine, text);
            Assert.IsTrue(File.Exists(Path.Combine(path, ".github", "skills", "mde-doc", "SKILL.md")), "con Copilot le skill di MDE stanno in .github");

            await ctx.Client.PostAsync("/api/ProjectSettings/SetHarness",
                Json(new { projectPath = path, target = "opencode" }));

            var opencode = HarnessLayout.For(HarnessTarget.OpenCode);
            Assert.IsTrue(File.Exists(Path.Combine(path, opencode.SkillRelativePath("mde-doc").Replace('/', Path.DirectorySeparatorChar))),
                "le skill di MDE ora stanno nella cartella di opencode");
            Assert.IsFalse(File.Exists(Path.Combine(path, ".github", "skills", "mde-doc", "SKILL.md")),
                "e non più in quella di un motore che il progetto non usa");
            Assert.AreEqual(text, File.ReadAllText(mine), "la skill dell'utente resta dov'è, intatta");
        }

        [TestMethod]
        public async Task Report_a_harness_that_the_project_has_not_declared_yet()
        {
            using var ctx = new AgentCityContext();
            var (_, path) = ctx.SeedProject("non-dichiarato");
            // Progetto vecchio stile: ha la cartella ma non la voce nel yml.
            Directory.CreateDirectory(Path.Combine(path, ".github", "skills"));

            var res = await ctx.Client.GetAsync("/api/ProjectSettings/GetHarness?projectPath=" + Uri.EscapeDataString(path));
            Assert.AreEqual(HttpStatusCode.OK, res.StatusCode);

            var body = await ReadJson(res);
            Assert.AreEqual("copilot", body.GetProperty("target").GetString());
            Assert.IsFalse(body.GetProperty("declared").GetBoolean(),
                "la UI deve poter dire che la scelta e' dedotta e non ancora scritta");

            // Leggere le impostazioni non deve cambiare il progetto.
            Assert.IsNull(HarnessSettings.Read(path));
        }

        [TestMethod]
        public async Task Let_a_project_be_opened_without_naming_a_harness()
        {
            // IL DIFETTO, in forma di test. Aprire un progetto manda solo { path }: nessun
            // harness, perche' lo decide il progetto. Con <Nullable>annotations</Nullable> una
            // string NON nullable nel DTO diventa un [Required] implicito, quindi il binding
            // falliva e [ApiController] rispondeva 400 PRIMA di entrare nel metodo — per tutti i
            // progetti, e senza che il client potesse dire niente di piu' di "non succede nulla".
            using var ctx = new AgentCityContext();

            // Senza ConnectionId l'endpoint risponde 400 di suo: e' proprio quello che serve,
            // perche' quel messaggio si puo' produrre SOLO se il binding e' andato a buon fine e
            // il corpo del metodo e' stato eseguito.
            var res = await ctx.Client.PostAsync("/api/MdProjects/SetFolderProject",
                Json(new { path = "/tmp/qualsiasi" }));

            var body = await res.Content.ReadAsStringAsync();
            StringAssert.Contains(body, "ConnectionId",
                "il metodo deve essere stato eseguito: se si vede un errore di validazione, il DTO e' tornato non nullable");
            Assert.IsFalse(body.Contains("Harness", StringComparison.OrdinalIgnoreCase),
                "un errore di validazione su Harness significa che il campo e' tornato [Required] implicito");
        }

        [TestMethod]
        public async Task Refuse_a_harness_it_does_not_know()
        {
            using var ctx = new AgentCityContext();
            var (_, path) = ctx.SeedProject("harness-inventato");

            var res = await ctx.Client.PostAsync("/api/ProjectSettings/SetHarness",
                Json(new { projectPath = path, target = "cursor" }));

            Assert.AreEqual(HttpStatusCode.BadRequest, res.StatusCode);
            StringAssert.Contains(await res.Content.ReadAsStringAsync(), "opencode",
                "l'errore deve elencare i valori ammessi");
        }
    }
}
