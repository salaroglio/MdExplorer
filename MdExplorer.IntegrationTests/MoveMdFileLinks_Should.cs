using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Ad.Tools.Dal.Extensions;
using MdExplorer.Abstractions.Entities.EngineDB;
using MdExplorer.IntegrationTests.Infrastructure;
using MdExplorer.Services.DatabaseManager;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MdExplorer.IntegrationTests
{
    /// <summary>
    /// Spostamento di un documento dall'albero (sprint 2026-11-25-Spostamento-File-E-Link): <c>POST api/mdfiles/MoveMdFile</c>,
    /// la stessa chiamata del trascinamento, su un progetto vero aperto e indicizzato. Dopo lo spostamento ogni link deve
    /// portare dove portava prima: quelli DENTRO il file spostato verso gli stessi bersagli, quelli degli ALTRI file verso il
    /// posto nuovo. Il resto del testo non cambia: il testo visibile dei link, i blocchi di codice, i titoli, le ancore.
    /// <para>Nata dalla prova sulla VM del 25/11/2026, che su Linux ha trovato i link distrutti e non seguiti.</para>
    /// </summary>
    [TestClass]
    public class MoveMdFileLinks_Should
    {
        private string _cwd;

        [TestInitialize]
        public void Init() => _cwd = Directory.GetCurrentDirectory();

        [TestCleanup]
        public void Done() => Directory.SetCurrentDirectory(_cwd);

        // ---- i link DENTRO il file spostato ----

        /// <summary>
        /// 09/12/2026: un documento di workflow rinominato e poi spostato in un'altra cartella: l'elenco dei workflow
        /// (.development.yml) segue il file, e il suo «workflow:» punta ancora al JSON rimasto al suo posto.
        /// </summary>
        [TestMethod]
        public async Task Follow_a_workflow_document_renamed_and_moved()
        {
            using var p = await Project.Open("mv-workflow",
                ("gara/workflow.md", "---\nmde_type: workflow\nworkflow: gara.workflow.json\n---\n# Gara\n"),
                ("gara/gara.workflow.json", "{}"), ("processi/leggimi.md", "# Processi\n"));
            var meta = p.Services.GetRequiredService<MdExplorer.Services.IProjectMetadataService>();
            var city = meta.GetAgentCity(p.Root) ?? new MdExplorer.Service.Models.AgentCityConfig();
            city.WorkflowDocs = new System.Collections.Generic.List<string> { "gara/workflow.md" };
            meta.SetAgentCity(p.Root, city);

            var (status, body) = await p.Rename("gara/workflow.md", "gara.workflow.md");
            Assert.AreEqual(System.Net.HttpStatusCode.OK, status, body);
            CollectionAssert.AreEqual(new[] { "gara/gara.workflow.md" }, meta.GetAgentCity(p.Root).WorkflowDocs);
            StringAssert.Contains(p.Read("gara/gara.workflow.md"), "workflow: gara.workflow.json", "stessa cartella: invariato");

            await p.Move("gara/gara.workflow.md", "processi");
            CollectionAssert.AreEqual(new[] { "processi/gara.workflow.md" }, meta.GetAgentCity(p.Root).WorkflowDocs);
            StringAssert.Contains(p.Read("processi/gara.workflow.md"), "workflow: ../gara/gara.workflow.json");
        }

        [TestMethod]
        public async Task Keep_the_links_inside_the_moved_file_pointing_to_the_same_targets()
        {
            using var p = await Project.Open("mv-dentro", ("index.md", "# Indice\n"), ("docs/other.md", "# Other\n"),
                ("docs/img.png", "PNG"), ("docs/sub/README.md", "# Sub\n"),
                ("docs/a.md", "# A\n\nTorna all'[indice](../index.md), vedi [other](other.md#x).\n\n![figura](img.png)\n"));

            await p.Move("docs/a.md", "docs/sub");

            Assert.AreEqual("# A\n\nTorna all'[indice](../../index.md), vedi [other](../other.md#x).\n\n![figura](../img.png)\n",
                p.Read("docs/sub/a.md"));
        }

        [TestMethod]
        public async Task Keep_a_root_relative_link_inside_the_moved_file_as_it_is()
        {
            using var p = await Project.Open("mv-radice-dentro", ("index.md", "# Indice\n"), ("docs/sub/README.md", "# Sub\n"),
                ("docs/a.md", "Vedi la [radice](/index.md).\n"));

            await p.Move("docs/a.md", "docs/sub");

            Assert.AreEqual("Vedi la [radice](/index.md).\n", p.Read("docs/sub/a.md"), "dalla radice il bersaglio è lo stesso ovunque sia il file");
        }

        /// <summary>Un file di assets che il sistema non lascia spostare (aperto in Word; qui una cartella in sola lettura) resta dov'è, e i link reggono.</summary>
        [TestMethod]
        [OSCondition(OperatingSystems.Linux)]
        public async Task Move_the_document_and_its_links_when_an_asset_is_blocked()
        {
            using var p = await Project.Open("mv-bloccato", ("docs/a.md", "# A\n\n![f](assets/f.png)\n"), ("docs/assets/f.png", "PNG"),
                ("docs/assets/a.md.reference.docx", "W"), ("index.md", "[a](docs/a.md)\n"), ("sub/README.md", "# S\n"));
            var assets = Path.Combine(p.Root, "docs", "assets");
            var mode = File.GetUnixFileMode(assets);
            File.SetUnixFileMode(assets, UnixFileMode.UserRead | UnixFileMode.UserExecute);
            string body;
            try { body = await p.Move("docs/a.md", "sub"); }
            finally { File.SetUnixFileMode(assets, mode); }
            Assert.AreEqual("# A\n\n![f](../docs/assets/f.png)\n", p.Read("sub/a.md"));
            Assert.AreEqual("[a](sub/a.md)\n", p.Read("index.md"));
            CollectionAssert.AreEquivalent(new[] { "docs/assets/f.png", "docs/assets/a.md.reference.docx" },
                JsonDocument.Parse(body).RootElement.GetProperty("assetsNotMoved").EnumerateArray().Select(x => x.GetString()).ToArray());
        }

        // ---- i link degli ALTRI file verso il file spostato ----

        [TestMethod]
        public async Task Keep_the_bytes_of_a_document_that_is_not_utf8()
        {
            using var p = await Project.Open("mv-1252", ("a.md", "# A\n"), ("note.md", "x"), ("sub/README.md", "# Sub\n"));
            var latin = System.Text.Encoding.Latin1;
            File.WriteAllBytes(Path.Combine(p.Root, "note.md"), latin.GetBytes("Perché città \u0080: [a](a.md)\n"));
            await p.Move("a.md", "sub");
            CollectionAssert.AreEqual(latin.GetBytes("Perché città \u0080: [a](sub/a.md)\n"), File.ReadAllBytes(Path.Combine(p.Root, "note.md")));
        }

        [TestMethod]
        [DataRow("C#", "C%23")]
        [DataRow("100% (bis)", "100%25%20%28bis%29")]
        public async Task Follow_a_file_into_a_folder_with_special_characters_and_back(string folder, string written)
        {
            using var p = await Project.Open("mv-speciali", ("docs/a.md", "# A\n\n[i](../index.md)\n"), ("index.md", "[a](docs/a.md#x) <a href=\"docs/a.md\">a</a> [b](<docs/a.md>)\n"), (folder + "/README.md", "# X\n"));
            await p.Move("docs/a.md", folder);
            Assert.AreEqual($"[a]({written}/a.md#x) <a href=\"{written.Replace("%28", "(").Replace("%29", ")")}/a.md\">a</a> [b](<{written.Replace("%28", "(").Replace("%29", ")").Replace("%20", " ")}/a.md>)\n", p.Read("index.md"));
            await p.Move(folder + "/a.md", "docs");
            Assert.AreEqual("[a](docs/a.md#x) <a href=\"docs/a.md\">a</a> [b](<docs/a.md>)\n", p.Read("index.md"), "e ritorno");
        }

        [TestMethod]
        public async Task Follow_the_moved_file_from_the_other_documents()
        {
            using var p = await Project.Open("mv-fuori", ("docs/a.md", "# A\n"), ("docs/sub/README.md", "# Sub\n"),
                ("index.md", "Testo con [A](docs/a.md) in mezzo e [la sezione](docs/a.md#sezione).\n"),
                ("docs/other.md", "Vicino: [A](a.md) e [A2](./a.md)\n"));

            await p.Move("docs/a.md", "docs/sub");

            Assert.AreEqual("Testo con [A](docs/sub/a.md) in mezzo e [la sezione](docs/sub/a.md#sezione).\n", p.Read("index.md"));
            Assert.AreEqual("Vicino: [A](sub/a.md) e [A2](sub/a.md)\n", p.Read("docs/other.md"));
        }

        [TestMethod]
        public async Task Follow_a_link_on_the_first_line_of_a_document()
        {
            using var p = await Project.Open("mv-prima-riga", ("docs/a.md", "# A\n"), ("docs/sub/README.md", "# Sub\n"),
                ("index.md", "[A all'inizio](docs/a.md)\n"));

            await p.Move("docs/a.md", "docs/sub");

            Assert.AreEqual("[A all'inizio](docs/sub/a.md)\n", p.Read("index.md"));
        }

        [TestMethod]
        public async Task Follow_a_root_relative_link_and_keep_it_root_relative()
        {
            using var p = await Project.Open("mv-radice-fuori", ("docs/a.md", "# A\n"), ("docs/sub/README.md", "# Sub\n"),
                ("guide/intro.md", "Vedi [A](/docs/a.md).\n"));

            await p.Move("docs/a.md", "docs/sub");

            Assert.AreEqual("Vedi [A](/docs/sub/a.md).\n", p.Read("guide/intro.md"));
        }

        [TestMethod]
        public async Task Follow_a_link_with_a_title_or_angle_brackets_and_keep_them()
        {
            using var p = await Project.Open("mv-titolo", ("docs/a.md", "# A\n"), ("docs/sub/README.md", "# Sub\n"),
                ("index.md", "Con titolo [A](docs/a.md \"il titolo\") e angolari [A](<docs/a.md>).\n"));

            await p.Move("docs/a.md", "docs/sub");

            Assert.AreEqual("Con titolo [A](docs/sub/a.md \"il titolo\") e angolari [A](<docs/sub/a.md>).\n", p.Read("index.md"));
        }

        [TestMethod]
        public async Task Leave_the_visible_text_of_a_link_alone_even_when_it_looks_like_the_path()
        {
            using var p = await Project.Open("mv-testo", ("docs/a.md", "# A\n"), ("docs/sub/README.md", "# Sub\n"),
                ("index.md", "Leggi [docs/a.md](docs/a.md).\n"));

            await p.Move("docs/a.md", "docs/sub");

            Assert.AreEqual("Leggi [docs/a.md](docs/sub/a.md).\n", p.Read("index.md"));
        }

        [TestMethod]
        public async Task Leave_code_blocks_alone()
        {
            using var p = await Project.Open("mv-codice", ("docs/a.md", "# A\n"), ("docs/sub/README.md", "# Sub\n"),
                ("index.md", "Vedi [A](docs/a.md).\n\n```bash\n# esempio: [A](docs/a.md)\n```\n\nIn riga `[A](docs/a.md)`.\n"));

            await p.Move("docs/a.md", "docs/sub");

            Assert.AreEqual("Vedi [A](docs/sub/a.md).\n\n```bash\n# esempio: [A](docs/a.md)\n```\n\nIn riga `[A](docs/a.md)`.\n",
                p.Read("index.md"));
        }

        [TestMethod]
        public async Task Follow_a_reference_style_link_from_its_definition()
        {
            using var p = await Project.Open("mv-riferimento", ("docs/a.md", "# A\n"), ("docs/sub/README.md", "# Sub\n"),
                ("index.md", "Vedi [A][r] e di nuovo [A][r].\n\n[r]: docs/a.md \"A\"\n"));

            await p.Move("docs/a.md", "docs/sub");

            Assert.AreEqual("Vedi [A][r] e di nuovo [A][r].\n\n[r]: docs/sub/a.md \"A\"\n", p.Read("index.md"));
        }

        [TestMethod]
        public async Task Follow_a_file_with_a_space_in_its_name_moved_up_to_the_root()
        {
            using var p = await Project.Open("mv-spazio", ("docs/sub/il file.md", "Torna a [B](../b.md).\n"), ("docs/b.md", "Vedi [F](sub/il%20file.md) e [G](<sub/il file.md>).\n"));

            await p.Move("docs/sub/il file.md", "");

            Assert.AreEqual("Torna a [B](docs/b.md).\n", p.Read("il file.md"));
            Assert.AreEqual("Vedi [F](../il%20file.md) e [G](<../il file.md>).\n", p.Read("docs/b.md"));
        }

        // ---- l'indice dopo lo spostamento ----

        [TestMethod]
        public async Task Keep_the_index_true_so_that_a_second_move_works_too()
        {
            using var p = await Project.Open("mv-due-volte", ("docs/sub/README.md", "# Sub\n"), ("docs/sub2/README.md", "# Sub2\n"),
                ("index.md", "# Indice\n"),
                ("docs/a.md", "Torna all'[indice](../index.md).\n"),
                ("guide.md", "Vedi [A](docs/a.md).\n"));

            await p.Move("docs/a.md", "docs/sub");
            await p.Move("docs/sub/a.md", "docs/sub2");

            Assert.AreEqual("Torna all'[indice](../../index.md).\n", p.Read("docs/sub2/a.md"));
            Assert.AreEqual("Vedi [A](docs/sub2/a.md).\n", p.Read("guide.md"));
        }

        // ---- più documenti insieme (Ctrl/Shift nell'albero) ----

        [TestMethod]
        public async Task Move_several_documents_together_keeping_the_links_between_them_and_to_them()
        {
            using var p = await Project.Open("mv-insieme", ("docs/arrivo/README.md", "# Arrivo\n"),
                ("docs/a.md", "Vedi [B](b.md) e l'[indice](../index.md).\n"),
                ("docs/b.md", "Torna ad [A](./a.md#inizio).\n"),
                ("index.md", "[A](docs/a.md) e [B](docs/b.md)\n"));

            var (status, body) = await p.MoveMany("docs/arrivo", "docs/a.md", "docs/b.md");

            Assert.AreEqual(System.Net.HttpStatusCode.OK, status, body);
            Assert.AreEqual("Vedi [B](b.md) e l'[indice](../../index.md).\n", p.Read("docs/arrivo/a.md"));
            Assert.AreEqual("Torna ad [A](a.md#inizio).\n", p.Read("docs/arrivo/b.md"));
            Assert.AreEqual("[A](docs/arrivo/a.md) e [B](docs/arrivo/b.md)\n", p.Read("index.md"));
        }

        [TestMethod]
        public async Task Move_nothing_when_a_name_is_already_in_the_destination()
        {
            using var p = await Project.Open("mv-nome-preso", ("docs/arrivo/b.md", "# Il b che c'era\n"),
                ("docs/a.md", "# A\n"), ("docs/b.md", "# B\n"), ("index.md", "[A](docs/a.md)\n"));

            var (status, body) = await p.MoveMany("docs/arrivo", "docs/a.md", "docs/b.md");

            Assert.AreEqual(System.Net.HttpStatusCode.Conflict, status, body);
            StringAssert.Contains(body, "b.md");
            Assert.AreEqual("# Il b che c'era\n", p.Read("docs/arrivo/b.md"), "il documento che c'era non è stato cancellato");
            Assert.IsTrue(File.Exists(Path.Combine(p.Root, "docs", "a.md")), "nemmeno a.md si è mosso");
            Assert.AreEqual("[A](docs/a.md)\n", p.Read("index.md"));
        }

        [TestMethod]
        public async Task Move_nothing_when_two_chosen_documents_have_the_same_name()
        {
            using var p = await Project.Open("mv-stesso-nome", ("arrivo/README.md", "# Arrivo\n"),
                ("uno/note.md", "# Uno\n"), ("due/note.md", "# Due\n"));

            var (status, body) = await p.MoveMany("arrivo", "uno/note.md", "due/note.md");

            Assert.AreEqual(System.Net.HttpStatusCode.Conflict, status, body);
            Assert.IsTrue(File.Exists(Path.Combine(p.Root, "uno", "note.md")) && File.Exists(Path.Combine(p.Root, "due", "note.md")));
        }

        // ---- cartelle ----

        [TestMethod]
        public async Task Move_a_whole_folder_and_keep_every_link_right()
        {
            using var p = await Project.Open("mv-cartella", ("archivio/README.md", "# Archivio\n"),
                ("docs/guida/a.md", "Torna all'[indice](../../index.md), vedi [B](b.md) e ![figura](img/schema.png).\n"),
                ("docs/guida/b.md", "Torna ad [A](./a.md).\n"),
                ("docs/guida/img/schema.png", "PNG"),
                ("docs/altro.md", "Vedi la [guida](guida/a.md).\n"),
                ("index.md", "[A](docs/guida/a.md) e ![schema](docs/guida/img/schema.png) e [radice](/docs/guida/b.md)\n"));

            var (status, body) = await p.MoveMany("archivio", "docs/guida");

            Assert.AreEqual(System.Net.HttpStatusCode.OK, status, body);
            Assert.AreEqual("Torna all'[indice](../../index.md), vedi [B](b.md) e ![figura](img/schema.png).\n", p.Read("archivio/guida/a.md"),
                "dentro la cartella: i link restano relativi fra loro; l'indice è ancora due livelli su");
            Assert.AreEqual("Torna ad [A](./a.md).\n", p.Read("archivio/guida/b.md"), "un link fra documenti della cartella non cambia");
            Assert.AreEqual("Vedi la [guida](../archivio/guida/a.md).\n", p.Read("docs/altro.md"));
            Assert.AreEqual("[A](archivio/guida/a.md) e ![schema](archivio/guida/img/schema.png) e [radice](/archivio/guida/b.md)\n", p.Read("index.md"),
                "anche le immagini dentro la cartella si seguono");
            Assert.IsTrue(p.IndexedPaths().Any(x => x.EndsWith(Path.Combine("archivio", "guida", "a.md"))), "l'indice ha il percorso nuovo");
            Assert.IsFalse(p.IndexedPaths().Any(x => x.Contains(Path.Combine("docs", "guida"))), "l'indice non ha più il vecchio");
        }

        [TestMethod]
        public async Task Refuse_to_move_a_folder_inside_itself()
        {
            using var p = await Project.Open("mv-dentro-se", ("docs/guida/a.md", "# A\n"), ("docs/guida/sotto/README.md", "# Sotto\n"));

            var (status, body) = await p.MoveMany("docs/guida/sotto", "docs/guida");

            Assert.AreEqual(System.Net.HttpStatusCode.Conflict, status, body);
            Assert.IsTrue(File.Exists(Path.Combine(p.Root, "docs", "guida", "a.md")));
        }

        [TestMethod]
        public async Task Let_a_chosen_file_inside_a_chosen_folder_travel_with_the_folder()
        {
            using var p = await Project.Open("mv-cartella-e-file", ("arrivo/README.md", "# Arrivo\n"),
                ("docs/guida/a.md", "# A\n"), ("index.md", "[A](docs/guida/a.md)\n"));

            var (status, body) = await p.MoveMany("arrivo", "docs/guida", "docs/guida/a.md");

            Assert.AreEqual(System.Net.HttpStatusCode.OK, status, body);
            Assert.IsTrue(File.Exists(Path.Combine(p.Root, "arrivo", "guida", "a.md")), "a.md è dentro la cartella spostata");
            Assert.AreEqual("[A](arrivo/guida/a.md)\n", p.Read("index.md"));
        }

        // ---- rinomina di un documento ----

        [TestMethod]
        public async Task Rename_a_document_and_follow_it_from_every_link_without_touching_similar_names()
        {
            using var p = await Project.Open("rn-documento",
                ("docs/a.md", "# A\n\nVedi [i dati](data.md).\n"), ("docs/data.md", "# Dati\n"),
                ("index.md", "[a.md](docs/a.md), [sezione](docs/a.md#s), [radice](/docs/a.md), [dati](docs/data.md), [r][r]\n\n[r]: docs/a.md\n"));

            var (status, body) = await p.Rename("docs/a.md", "nuovo");

            Assert.AreEqual(System.Net.HttpStatusCode.OK, status, body);
            StringAssert.Contains(body, "nuovo.md", "il .md si aggiunge da sé");
            Assert.IsFalse(File.Exists(Path.Combine(p.Root, "docs", "a.md")));
            Assert.AreEqual("# A\n\nVedi [i dati](data.md).\n", p.Read("docs/nuovo.md"), "i suoi link restano: è nella stessa cartella");
            Assert.AreEqual("[a.md](docs/nuovo.md), [sezione](docs/nuovo.md#s), [radice](/docs/nuovo.md), [dati](docs/data.md), [r][r]\n\n[r]: docs/nuovo.md\n",
                p.Read("index.md"), "testo visibile intatto, data.md non toccato anche se contiene «a.md»");
        }

        [TestMethod]
        public async Task Refuse_a_rename_onto_an_existing_name_or_with_a_folder_in_it()
        {
            using var p = await Project.Open("rn-rifiuti", ("docs/a.md", "# A\n"), ("docs/b.md", "# B che c'era\n"), ("index.md", "[A](docs/a.md)\n"));

            var (taken, takenBody) = await p.Rename("docs/a.md", "b.md");
            var (slash, _) = await p.Rename("docs/a.md", "altra/c.md");

            Assert.AreEqual(System.Net.HttpStatusCode.Conflict, taken, takenBody);
            Assert.AreEqual(System.Net.HttpStatusCode.Conflict, slash);
            Assert.AreEqual("# B che c'era\n", p.Read("docs/b.md"), "il documento che c'era non è stato cancellato");
            Assert.AreEqual("[A](docs/a.md)\n", p.Read("index.md"));
        }

        // ---- rinomina di una cartella ----

        [TestMethod]
        public async Task Rename_a_folder_and_keep_every_link_right()
        {
            using var p = await Project.Open("rn-cartella",
                ("docs/guida/a.md", "Torna all'[indice](../../index.md) e a [B](./b.md).\n"), ("docs/guida/b.md", "# B\n"),
                ("docs/guida/img/schema.png", "PNG"),
                ("index.md", "[A](docs/guida/a.md), ![s](docs/guida/img/schema.png), [radice](/docs/guida/b.md)\n"));

            var (status, body) = await p.Rename("docs/guida", "manuale");

            Assert.AreEqual(System.Net.HttpStatusCode.OK, status, body);
            Assert.IsTrue(Directory.Exists(Path.Combine(p.Root, "docs", "manuale")) && !Directory.Exists(Path.Combine(p.Root, "docs", "guida")),
                "la cartella è davvero rinominata sul disco");
            Assert.IsFalse(File.Exists(Path.Combine(p.Root, "docs", "manuale.md")), "a una cartella non si aggiunge .md");
            Assert.AreEqual("Torna all'[indice](../../index.md) e a [B](./b.md).\n", p.Read("docs/manuale/a.md"));
            Assert.AreEqual("[A](docs/manuale/a.md), ![s](docs/manuale/img/schema.png), [radice](/docs/manuale/b.md)\n", p.Read("index.md"));
            Assert.IsTrue(p.IndexedPaths().Any(x => x.EndsWith(Path.Combine("docs", "manuale", "a.md"))), "l'indice ha il percorso nuovo");
        }

        [TestMethod]
        public async Task Refuse_a_folder_rename_onto_an_existing_name()
        {
            using var p = await Project.Open("rn-cartella-presa", ("docs/guida/a.md", "# A\n"), ("docs/manuale/x.md", "# X\n"));

            var (status, body) = await p.Rename("docs/guida", "manuale");

            Assert.AreEqual(System.Net.HttpStatusCode.Conflict, status, body);
            Assert.IsTrue(File.Exists(Path.Combine(p.Root, "docs", "guida", "a.md")) && File.Exists(Path.Combine(p.Root, "docs", "manuale", "x.md")));
        }

        // ---- infrastruttura ----

        /// <summary>Un progetto vero: file scritti, aperto con SetFolderProject, indicizzato fino ai link.</summary>
        // ---- Gli altri link e i file di assets (26/11) ----

        [TestMethod]
        public async Task Follow_every_kind_of_link_inside_the_moved_document_and_towards_it()
        {
            using var p = await Project.Open("mv-tipi", ("archivio/README.md", "# Archivio\n"), ("src/a.cs", "class A {}\n"),
                ("docs/c.md", "# C\n"),
                ("docs/nota.md",
                    "```text(../src/a.cs)\n```\n\n" +
                    "```plantuml\n@startuml\nA : [[c.md Vai]]\n@enduml\n```\n\n" +
                    "<a href=\"c.md#s\">C</a>\n"),
                ("index.md", "```plantuml\n@startuml\nN : [[docs/nota.md Nota]]\n@enduml\n```\n\n<a href=\"docs/nota.md\">Nota</a> mdShowMd(docs/nota.md)\n"));

            await p.Move("docs/nota.md", "archivio");

            Assert.AreEqual(
                "```text(../src/a.cs)\n```\n\n" +
                "```plantuml\n@startuml\nA : [[../docs/c.md Vai]]\n@enduml\n```\n\n" +
                "<a href=\"../docs/c.md#s\">C</a>\n", p.Read("archivio/nota.md"), "text() è alla stessa profondità: resta");
            Assert.AreEqual("```plantuml\n@startuml\nN : [[archivio/nota.md Nota]]\n@enduml\n```\n\n<a href=\"archivio/nota.md\">Nota</a> mdShowMd(archivio/nota.md)\n",
                p.Read("index.md"));
        }

        [TestMethod]
        public async Task Carry_the_assets_only_the_moved_document_uses_and_its_word_reference()
        {
            using var p = await Project.Open("mv-assets", ("archivio/README.md", "# Archivio\n"),
                ("docs/assets/foto.png", "png"), ("docs/assets/schema.png", "png"), ("docs/assets/nota.md.reference.docx", "docx"),
                ("docs/assets/nota_img/img1.png", "png"),
                ("docs/nota.md", "![f](assets/foto.png) ![s](/docs/assets/schema.png) ![w](assets/nota_img/img1.png)\n\n" +
                                 "```plantuml\n@startuml\nA : <img:assets/schema.png>\n@enduml\n```\n"));

            var (status, body) = await p.MoveMany("archivio", "docs/nota.md");

            Assert.AreEqual(System.Net.HttpStatusCode.OK, status, body);
            foreach (var f in new[] { "foto.png", "schema.png", "nota.md.reference.docx", "nota_img/img1.png" })
                Assert.IsTrue(p.Exists("archivio/assets/" + f), f + " è andato con il documento");
            Assert.IsFalse(p.Exists("docs/assets"), "la vecchia assets, rimasta vuota, non c'è più");
            Assert.AreEqual("![f](assets/foto.png) ![s](/archivio/assets/schema.png) ![w](assets/nota_img/img1.png)\n\n" +
                            "```plantuml\n@startuml\nA : <img:assets/schema.png>\n@enduml\n```\n", p.Read("archivio/nota.md"),
                "i link relativi restano uguali, quello dalla radice porta al posto nuovo");
        }

        [TestMethod]
        public async Task Leave_a_shared_asset_where_it_is_and_reach_it_from_the_new_place()
        {
            using var p = await Project.Open("mv-condiviso", ("archivio/README.md", "# Archivio\n"),
                ("docs/assets/logo.png", "png"), ("docs/assets/solo.png", "png"),
                ("docs/a.md", "![l](assets/logo.png) ![s](assets/solo.png)\n"),
                ("docs/b.md", "<img src=\"assets/logo.png\">\n"));

            await p.Move("docs/a.md", "archivio");

            Assert.IsTrue(p.Exists("docs/assets/logo.png"), "lo usa anche b.md: resta");
            Assert.IsTrue(p.Exists("archivio/assets/solo.png"), "lo usava solo a.md: va con lui");
            Assert.AreEqual("![l](../docs/assets/logo.png) ![s](assets/solo.png)\n", p.Read("archivio/a.md"));
            Assert.AreEqual("<img src=\"assets/logo.png\">\n", p.Read("docs/b.md"));
        }

        [TestMethod]
        public async Task Carry_an_asset_shared_only_by_documents_moved_together_to_the_same_folder()
        {
            using var p = await Project.Open("mv-gruppo", ("archivio/README.md", "# Archivio\n"),
                ("docs/assets/logo.png", "png"),
                ("docs/a.md", "![l](assets/logo.png)\n"), ("docs/b.md", "![l](assets/logo.png)\n"));

            var (status, body) = await p.MoveMany("archivio", "docs/a.md", "docs/b.md");

            Assert.AreEqual(System.Net.HttpStatusCode.OK, status, body);
            Assert.IsTrue(p.Exists("archivio/assets/logo.png"));
            Assert.AreEqual("![l](assets/logo.png)\n", p.Read("archivio/a.md"));
            Assert.AreEqual("![l](assets/logo.png)\n", p.Read("archivio/b.md"));
        }

        [TestMethod]
        public async Task Rename_the_word_reference_with_the_document()
        {
            using var p = await Project.Open("rn-reference", ("docs/assets/nota.md.reference.docx", "docx"), ("docs/nota.md", "# Nota\n"));

            var (status, body) = await p.Rename("docs/nota.md", "verbale");

            Assert.AreEqual(System.Net.HttpStatusCode.OK, status, body);
            Assert.IsTrue(p.Exists("docs/assets/verbale.md.reference.docx"));
            Assert.IsFalse(p.Exists("docs/assets/nota.md.reference.docx"));
        }

        private sealed class Project : IDisposable
        {
            private AgentCityContext _ctx;
            private string _conn;
            public string Root { get; private set; }

            public static async Task<Project> Open(string name, params (string Path, string Text)[] files)
            {
                var p = new Project { _ctx = new AgentCityContext(), _conn = name + "-" + Guid.NewGuid().ToString("N") };
                var (_, root) = p._ctx.SeedProject(name);
                p.Root = root;
                foreach (var (rel, text) in files)
                {
                    var full = Path.Combine(root, rel.Replace('/', Path.DirectorySeparatorChar));
                    Directory.CreateDirectory(Path.GetDirectoryName(full));
                    File.WriteAllText(full, text);
                }

                var (status, body) = await p._ctx.PostJson("/api/MdProjects/SetFolderProject?ConnectionId=" + p._conn,
                    JsonSerializer.Serialize(new { path = root }));
                Assert.AreEqual(System.Net.HttpStatusCode.OK, status, body);
                var shallow = await p._ctx.Client.GetAsync("/api/mdfiles/GetShallowStructure?ConnectionId=" + p._conn);
                Assert.IsTrue(shallow.IsSuccessStatusCode, "GetShallowStructure: " + shallow.StatusCode);
                await p.WaitIndexed(files.Count(f => f.Path.EndsWith(".md")));
                return p;
            }

            /// <summary>Aspetta che ogni documento abbia i suoi link nell'indice (LinksHash scritto dalla pipeline).</summary>
            private async Task WaitIndexed(int documents)
            {
                var dbm = _ctx.Factory.Services.GetRequiredService<IDatabaseManager>();
                int Done()
                {
                    using var engine = dbm.CreateIsolatedEngineDB(_conn);
                    return engine.GetDal<MarkdownFile>().GetList().Count(m => m.LinksHash != null);
                }
                var deadline = DateTime.UtcNow.AddSeconds(60);
                while (Done() < documents && DateTime.UtcNow < deadline) await Task.Delay(300);
                Assert.AreEqual(documents, Done(), "documenti indicizzati prima dello spostamento");
            }

            /// <summary>Come il trascinamento nell'albero: il percorso relativo del file e la cartella di arrivo, assoluta.</summary>
            public async Task<string> Move(string relativeFile, string relativeFolder)
            {
                var json = JsonSerializer.Serialize(new
                {
                    sourceRelativePath = "/" + relativeFile,
                    sourceFileName = Path.GetFileName(relativeFile),
                    destinationPath = Path.Combine(Root, relativeFolder.Replace('/', Path.DirectorySeparatorChar)),
                });
                var (status, body) = await _ctx.PostJson("/api/mdfiles/MoveMdFile?ConnectionId=" + _conn, json);
                Assert.AreEqual(System.Net.HttpStatusCode.OK, status, body);
                Assert.IsTrue(File.Exists(Path.Combine(Root, relativeFolder, Path.GetFileName(relativeFile))), "il file è arrivato");
                return body;
            }

            /// <summary>Più documenti scelti nell'albero e trascinati insieme; restituisce la risposta senza pretendere che sia riuscita.</summary>
            public Task<(System.Net.HttpStatusCode Status, string Body)> MoveMany(string relativeFolder, params string[] relativeFiles)
                => _ctx.PostJson("/api/mdfiles/MoveMdFiles?ConnectionId=" + _conn, JsonSerializer.Serialize(new
                {
                    sourceRelativePaths = relativeFiles.Select(f => "/" + f).ToArray(),
                    destinationPath = Path.Combine(Root, relativeFolder.Replace('/', Path.DirectorySeparatorChar)),
                }));

            /// <summary>I percorsi dei documenti nell'indice dei file.</summary>
            public System.Collections.Generic.List<string> IndexedPaths()
            {
                using var engine = _ctx.Factory.Services.GetRequiredService<IDatabaseManager>().CreateIsolatedEngineDB(_conn);
                return engine.GetDal<MarkdownFile>().GetList().Select(m => m.Path).ToList();
            }

            public Task<(System.Net.HttpStatusCode Status, string Body)> Rename(string relativeFile, string newName)
                => _ctx.PostJson("/api/mdfiles/RenameMdFile?ConnectionId=" + _conn,
                    JsonSerializer.Serialize(new { sourcePath = "/" + relativeFile, newName }));

            public IServiceProvider Services => _ctx.Factory.Services;

            public bool Exists(string relative)
            {
                var full = Path.Combine(Root, relative.Replace('/', Path.DirectorySeparatorChar));
                return File.Exists(full) || Directory.Exists(full);
            }

            public string Read(string relative) => File.ReadAllText(Path.Combine(Root, relative.Replace('/', Path.DirectorySeparatorChar)));

            public void Dispose()
            {
                try { _ctx.Factory.Services.GetRequiredService<IDatabaseManager>().UnregisterConnection(_conn); } catch { }
                _ctx.Dispose();
            }
        }
    }
}
