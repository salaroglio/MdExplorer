using System;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading.Tasks;
using MdExplorer.Features.Utilities;
using MdExplorer.Features.Services.Fuseki;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MdExplorer.IntegrationTests
{
    /// <summary>
    /// D19: il Fuseki del pacchetto. Il jar è quello copiato nell'output accanto a <c>Binaries/plantuml.jar</c>;
    /// Java 21 è un prerequisito della macchina: se manca il test è <b>Inconclusive dichiarato</b>, non verde.
    /// </summary>
    [TestClass]
    public class FusekiProcessManager_Should
    {
        private static readonly string BundledJar = Path.Combine(AppContext.BaseDirectory, "Binaries", "jena-fuseki-server.jar");

        private sealed class PathJavaLocator : IJavaLocator
        {
            private readonly string _path;
            public PathJavaLocator(string path) { _path = path; }
            public string ResolveJavaPath() => _path;
            public string ResolveJavaPath(Ad.Tools.Dal.Abstractions.Interfaces.ISessionDB session) => _path;
            public JavaProbe Probe(string javaPath) => new JavaLocator(null).Probe(javaPath);
            public JavaProbe FindBest(int minimumMajor) => new JavaLocator(null).FindBest(minimumMajor);
        }

        private static ManagedFusekiOptions OptionsIn(string dataDir) => new()
        {
            JarPath = BundledJar,
            DataDirectory = dataDir,
            HeapMegabytes = 256,
        };

        private static string NewDataDir()
        {
            var dir = Path.Combine(Path.GetTempPath(), "mde-fuseki-test-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(dir);
            return dir;
        }

        private static bool Java21Available(out string reason)
        {
            var probe = new JavaLocator(null).Probe("java");
            if (!probe.IsRunnable) { reason = "java non eseguibile dal PATH: " + probe.Error; return false; }
            if (probe.Major == null || probe.Major < 21) { reason = $"serve Java 21, trovato «{probe.Raw}»"; return false; }
            reason = null;
            return true;
        }

        /// <summary>Un processo appena terminato: il suo PID e la sua ora di avvio non corrispondono più a niente di vivo.</summary>
        private static (int Pid, long StartTicks) DeadProcess()
        {
            var psi = RuntimeInformation.IsOSPlatform(OSPlatform.Windows)
                ? new System.Diagnostics.ProcessStartInfo("cmd.exe", "/c exit 0") { CreateNoWindow = true, UseShellExecute = false }
                : new System.Diagnostics.ProcessStartInfo("true") { UseShellExecute = false };
            using var p = System.Diagnostics.Process.Start(psi);
            var start = p.StartTime.ToUniversalTime().Ticks;
            p.WaitForExit();
            return (p.Id, start);
        }

        /// <summary>Riscrive il proprietario nel file di Fuseki: simula che il servizio che lo ha avviato sia un altro.</summary>
        private static void PretendOwner(string dataDir, int ownerPid, long ownerStartTicks)
        {
            var file = Path.Combine(dataDir, FusekiProcessManager.OwnerFileName);
            Assert.IsTrue(File.Exists(file), "il Fuseki avviato deve lasciare il file del proprietario");
            var owner = JsonSerializer.Deserialize<FusekiProcessManager.FusekiOwner>(File.ReadAllText(file));
            owner.OwnerPid = ownerPid;
            owner.OwnerStartTicks = ownerStartTicks;
            File.WriteAllText(file, JsonSerializer.Serialize(owner));
        }

        [TestMethod]
        public async Task Stop_a_fuseki_left_running_by_a_service_that_died_and_start_again()
        {
            if (!Java21Available(out var why)) { Assert.Inconclusive(why); return; }
            var dataDir = NewDataDir();
            // Windows 12/10/2026: «Fuseki è terminato durante l'avvio (exit 1) … ProcessFileLock … another process has locked
            // a portion of the file». Il Fuseki di un servizio morto senza Dispose tiene il lock del TDB2.
            var orphanManager = new FusekiProcessManager(OptionsIn(dataDir), new PathJavaLocator("java"), NullLogger<FusekiProcessManager>.Instance);
            using var manager = new FusekiProcessManager(OptionsIn(dataDir), new PathJavaLocator("java"), NullLogger<FusekiProcessManager>.Instance);
            try
            {
                await orphanManager.EnsureRunningAsync();
                var dead = DeadProcess();
                PretendOwner(dataDir, dead.Pid, dead.StartTicks);

                var baseUri = await manager.EnsureRunningAsync();
                Assert.IsNotNull(baseUri, "l'orfano va fermato e il nuovo Fuseki deve partire");
                Assert.IsNull(orphanManager.RunningBaseUri, "l'orfano è stato fermato");
            }
            finally
            {
                await manager.StopAsync();
                await orphanManager.StopAsync();
                try { Directory.Delete(dataDir, true); } catch { }
            }
        }

        [TestMethod]
        public async Task Refuse_to_touch_the_fuseki_of_another_running_mdexplorer()
        {
            if (!Java21Available(out var why)) { Assert.Inconclusive(why); return; }
            var dataDir = NewDataDir();
            using var other = new FusekiProcessManager(OptionsIn(dataDir), new PathJavaLocator("java"), NullLogger<FusekiProcessManager>.Instance);
            using var manager = new FusekiProcessManager(OptionsIn(dataDir), new PathJavaLocator("java"), NullLogger<FusekiProcessManager>.Instance);
            var alive = System.Diagnostics.Process.Start(RuntimeInformation.IsOSPlatform(OSPlatform.Windows)
                ? new System.Diagnostics.ProcessStartInfo("cmd.exe", "/c ping -n 60 127.0.0.1 >NUL") { CreateNoWindow = true, UseShellExecute = false }
                : new System.Diagnostics.ProcessStartInfo("sleep", "60") { UseShellExecute = false });
            try
            {
                var otherUri = await other.EnsureRunningAsync();
                PretendOwner(dataDir, alive.Id, alive.StartTime.ToUniversalTime().Ticks);

                var ex = await Assert.ThrowsExactlyAsync<FusekiUnavailableException>(() => manager.EnsureRunningAsync());
                StringAssert.Contains(ex.Message, "another running MdExplorer");
                StringAssert.Contains(ex.Message, alive.Id.ToString());
                Assert.AreEqual(otherUri, other.RunningBaseUri, "il Fuseki dell'altra istanza non si tocca");
            }
            finally
            {
                try { alive.Kill(); alive.Dispose(); } catch { }
                await manager.StopAsync();
                await other.StopAsync();
                try { Directory.Delete(dataDir, true); } catch { }
            }
        }

        [TestMethod]
        public void Ship_the_jar_next_to_plantuml()
        {
            // Il jar deve arrivare nell'output della build (e quindi nel publish) come plantuml.jar.
            Assert.IsTrue(File.Exists(BundledJar), $"jar non copiato nell'output: {BundledJar}");
            Assert.IsTrue(File.Exists(Path.Combine(AppContext.BaseDirectory, "Binaries", "plantuml.jar")));
            Assert.IsTrue(new FileInfo(BundledJar).Length > 50_000_000, "il jar standalone di Fuseki 6 pesa ~57 MB");
        }

        [TestMethod]
        public async Task Start_the_bundled_fuseki_with_the_code_dataset_and_text_index()
        {
            if (!Java21Available(out var why)) { Assert.Inconclusive(why); return; }

            var dataDir = NewDataDir();
            using var manager = new FusekiProcessManager(OptionsIn(dataDir), new PathJavaLocator("java"), NullLogger<FusekiProcessManager>.Instance);
            try
            {
                var started = DateTime.UtcNow;
                var baseUri = await manager.EnsureRunningAsync();
                var startup = DateTime.UtcNow - started;
                Console.WriteLine($"Fuseki pronto in {startup.TotalSeconds:0.0} s su {baseUri}");
                StringAssert.StartsWith(baseUri, "http://127.0.0.1:");
                Assert.AreEqual(baseUri, manager.RunningBaseUri);
                Assert.AreSame(baseUri, await manager.EnsureRunningAsync(), "seconda chiamata: stessa istanza, niente riavvio");

                // La configurazione del dataset è stata scritta PRIMA dell'avvio, con la versione in testa.
                Assert.AreEqual(FusekiManagedConfig.ConfigVersion, FusekiManagedConfig.ReadVersion(dataDir));

                using var http = new HttpClient();
                var server = JsonDocument.Parse(await http.GetStringAsync(baseUri + "/$/server")).RootElement;
                var names = new System.Collections.Generic.List<string>();
                foreach (var ds in server.GetProperty("datasets").EnumerateArray()) names.Add(ds.GetProperty("ds.name").GetString());
                CollectionAssert.Contains(names, "/" + FusekiManagedConfig.CodeDataset);

                // Triple in un grafo nominato (una cartella program) e ricerca a testo pieno dentro GRAPH.
                var update = "PREFIX code: <https://mdexplorer.net/ns/code#> INSERT DATA { GRAPH <urn:mde:code:test:src> { " +
                             "<urn:mde:sym:a> code:name \"Demo.Foo.Bar(string, int)\" ; code:summary \"Calcola il totale della fattura\" . } }";
                var up = await http.PostAsync(baseUri + "/code/update", new StringContent(update, System.Text.Encoding.UTF8, "application/sparql-update"));
                Assert.IsTrue(up.IsSuccessStatusCode, "update: " + up.StatusCode);

                var query = "PREFIX code: <https://mdexplorer.net/ns/code#> PREFIX text: <http://jena.apache.org/text#> " +
                            "SELECT ?s WHERE { GRAPH <urn:mde:code:test:src> { ?s text:query (code:summary \"fattura\") } }";
                var req = new HttpRequestMessage(HttpMethod.Post, baseUri + "/code/query")
                { Content = new FormUrlEncodedContent(new[] { new System.Collections.Generic.KeyValuePair<string, string>("query", query) }) };
                req.Headers.Accept.ParseAdd("application/sparql-results+json");
                var resp = await http.SendAsync(req);
                var body = await resp.Content.ReadAsStringAsync();
                Assert.IsTrue(resp.IsSuccessStatusCode, body);
                StringAssert.Contains(body, "urn:mde:sym:a", "jena-text non ha indicizzato il summary: " + body);

                // Admin a caldo (memoria degli agenti): dataset TDB2 creato via /$/datasets, senza password da loopback.
                var create = await http.PostAsync(baseUri + "/$/datasets", new FormUrlEncodedContent(new[]
                {
                    new System.Collections.Generic.KeyValuePair<string, string>("dbName", "mem_test"),
                    new System.Collections.Generic.KeyValuePair<string, string>("dbType", "tdb2"),
                }));
                Assert.IsTrue(create.IsSuccessStatusCode, "create dataset: " + create.StatusCode);

                await manager.StopAsync();
                Assert.IsNull(manager.RunningBaseUri);
                await Task.Delay(300);
                try { await http.GetAsync(baseUri + "/$/ping"); Assert.Fail("Fuseki risponde ancora dopo StopAsync"); }
                catch (HttpRequestException) { /* fermo: giusto */ }
            }
            finally
            {
                await manager.StopAsync();
                try { Directory.Delete(dataDir, true); } catch { }
            }
        }

        [TestMethod]
        public async Task Refuse_a_java_older_than_21_with_an_actionable_message()
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows)) { Assert.Inconclusive("finto java come script sh: solo Linux/macOS"); return; }

            // Un finto java che si presenta come 17: il manager deve fermarsi PRIMA di avviare, dicendo cosa fare.
            var dataDir = NewDataDir();
            var fakeJava = Path.Combine(dataDir, "java17");
            File.WriteAllText(fakeJava, "#!/bin/sh\necho 'openjdk version \"17.0.2\" 2022-01-18' >&2\nexit 0\n");
            File.SetUnixFileMode(fakeJava, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);

            var options = OptionsIn(dataDir);
            options.SearchAlternativeJava = false; // qui si verifica il rifiuto: senza ricerca di un altro Java
            using var manager = new FusekiProcessManager(options, new PathJavaLocator(fakeJava), NullLogger<FusekiProcessManager>.Instance);
            var ex = await Assert.ThrowsExactlyAsync<FusekiUnavailableException>(() => manager.EnsureRunningAsync());
            StringAssert.Contains(ex.Message, "Java 17 found");
            StringAssert.Contains(ex.Message, "needs Java 21");
            StringAssert.Contains(ex.Message, fakeJava);
            Assert.IsNull(manager.RunningBaseUri);
            try { Directory.Delete(dataDir, true); } catch { }
        }

        [TestMethod]
        public async Task Use_a_java_21_found_elsewhere_when_JavaPath_is_too_old()
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows)) { Assert.Inconclusive("finto java come script sh: solo Linux/macOS"); return; }

            // Windows, 11/10/2026: 'JavaPath' puntava al JRE 8 di un altro programma e Temurin 21 stava in JAVA_HOME/PATH.
            // Con la ricerca accesa (default) il manager parte con il Java adatto invece di fermarsi.
            var dataDir = NewDataDir();
            var fakeJava = Path.Combine(dataDir, "java8");
            File.WriteAllText(fakeJava, "#!/bin/sh\necho 'openjdk version \"1.8.0_242\"' >&2\nexit 0\n");
            File.SetUnixFileMode(fakeJava, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);

            using var manager = new FusekiProcessManager(OptionsIn(dataDir), new PathJavaLocator(fakeJava), NullLogger<FusekiProcessManager>.Instance);
            var baseUri = await manager.EnsureRunningAsync();
            StringAssert.StartsWith(baseUri, "http://127.0.0.1:");
            Assert.IsNotNull(manager.RunningBaseUri);
            await manager.StopAsync();
            try { Directory.Delete(dataDir, true); } catch { }
        }

        [TestMethod]
        public async Task Refuse_to_start_without_the_jar_and_name_the_path()
        {
            var dataDir = NewDataDir();
            var options = OptionsIn(dataDir);
            options.JarPath = Path.Combine(dataDir, "missing", "jena-fuseki-server.jar");
            using var manager = new FusekiProcessManager(options, new PathJavaLocator("java"), NullLogger<FusekiProcessManager>.Instance);
            var ex = await Assert.ThrowsExactlyAsync<FusekiUnavailableException>(() => manager.EnsureRunningAsync());
            StringAssert.Contains(ex.Message, options.JarPath);
            StringAssert.Contains(ex.Message, "reinstall MdExplorer");
            try { Directory.Delete(dataDir, true); } catch { }
        }

        private static async Task<string> CountAsync(HttpClient http, string baseUri)
        {
            var req = new HttpRequestMessage(HttpMethod.Post, baseUri + "/code/query")
            { Content = new FormUrlEncodedContent(new[] { new System.Collections.Generic.KeyValuePair<string, string>("query", "SELECT (COUNT(*) AS ?n) WHERE { GRAPH ?g { ?s ?p ?o } }") }) };
            req.Headers.Accept.ParseAdd("application/sparql-results+json");
            using var doc = System.Text.Json.JsonDocument.Parse(await (await http.SendAsync(req)).Content.ReadAsStringAsync());
            return doc.RootElement.GetProperty("results").GetProperty("bindings")[0].GetProperty("n").GetProperty("value").GetString();
        }

        [TestMethod]
        public async Task Never_delete_a_generation_when_the_newest_does_not_come_from_a_successful_compaction()
        {
            if (!Java21Available(out var why)) { Assert.Inconclusive(why); return; }
            var dataDir = NewDataDir();
            using var manager = new FusekiProcessManager(OptionsIn(dataDir), new PathJavaLocator("java"), NullLogger<FusekiProcessManager>.Instance);
            var codeDir = Path.Combine(dataDir, "databases", FusekiManagedConfig.CodeDataset);
            try
            {
                var baseUri = await manager.EnsureRunningAsync();
                using var http = new HttpClient();
                var update = "PREFIX code: <https://mdexplorer.net/ns/code#> INSERT DATA { GRAPH <urn:mde:code:test:data> { <urn:mde:sym:a> code:name \"A\" . } }";
                Assert.IsTrue((await http.PostAsync(baseUri + "/code/update", new StringContent(update, System.Text.Encoding.UTF8, "application/sparql-update"))).IsSuccessStatusCode);
                await manager.StopAsync();

                // MDE chiuso durante una compattazione (02/12/2026, dal cliente): accanto alla generazione con i dati ne resta
                // una più alta che nessuna compattazione riuscita ha segnato, e la cartella provvisoria di Fuseki
                var good = Path.Combine(codeDir, "Data-0001");
                Directory.CreateDirectory(Path.Combine(codeDir, "Data-0002-tmp"));
                File.WriteAllText(Path.Combine(codeDir, "Data-0002-tmp", "nodes.dat"), "x");
                await manager.EnsureRunningAsync();
                Assert.IsFalse(Directory.Exists(Path.Combine(codeDir, "Data-0002-tmp")), "la cartella provvisoria si toglie: con lei Fuseki non parte");
                Assert.AreEqual("1", await CountAsync(http, manager.RunningBaseUri), "i dati ci sono");
                await manager.StopAsync();

                Directory.CreateDirectory(Path.Combine(codeDir, "Data-0002"));
                var sizeBefore = new DirectoryInfo(good).GetFiles().Sum(f => f.Length);
                await manager.EnsureRunningAsync();
                Assert.IsTrue(Directory.Exists(good), "la generazione con i dati non si cancella: la più alta non è segnata");
                Assert.AreEqual(sizeBefore, new DirectoryInfo(good).GetFiles().Sum(f => f.Length));
                CollectionAssert.AreEqual(new[] { "Data-0001", "Data-0002" }, FusekiProcessManager.Generations(codeDir).Select(g => g.Name).ToArray());
            }
            finally
            {
                await manager.StopAsync();
                try { Directory.Delete(dataDir, true); } catch { }
            }
        }

        /// <summary>
        /// Fuseki della compattazione dice solo «finita»: l'avanzamento è il peso della copia nuova contro la generazione di
        /// partenza. Con <c>MDE_COMPACT_PROBE_TRIPLES</c> (per esempio 3000000) la prova diventa una sonda su un database
        /// grande e stampa ogni misura.
        /// </summary>
        [TestMethod]
        public async Task Report_how_far_a_compaction_is_from_the_size_of_the_new_copy()
        {
            if (!Java21Available(out var why)) { Assert.Inconclusive(why); return; }
            var dataDir = NewDataDir();
            var triples = int.TryParse(Environment.GetEnvironmentVariable("MDE_COMPACT_PROBE_TRIPLES"), out var asked) ? asked : 60_000;
            var options = OptionsIn(dataDir);
            // la sonda su un database grande con la memoria che Fuseki ha in MdExplorer: con quella dei test la compattazione fallisce
            if (asked > 0) options.HeapMegabytes = new ManagedFusekiOptions().HeapMegabytes;
            using var manager = new FusekiProcessManager(options, new PathJavaLocator("java"), NullLogger<FusekiProcessManager>.Instance);
            try
            {
                var baseUri = await manager.EnsureRunningAsync();
                using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(20) };
                for (var from = 0; from < triples; from += 200_000)
                {
                    var nt = new System.Text.StringBuilder();
                    for (var i = from; i < Math.Min(triples, from + 200_000); i++)
                        nt.Append("<urn:mde:sym:").Append(i).Append("> <https://mdexplorer.net/ns/code#name> \"simbolo numero ").Append(i).Append("\" .\n");
                    var loaded = await http.PostAsync(baseUri + "/code/data?graph=urn:mde:code:test:data", new StringContent(nt.ToString(), System.Text.Encoding.UTF8, "application/n-triples"));
                    Assert.IsTrue(loaded.IsSuccessStatusCode, await loaded.Content.ReadAsStringAsync());
                }

                var seen = new System.Collections.Generic.List<FusekiCompactProgress>();
                var clock = System.Diagnostics.Stopwatch.StartNew();
                await manager.CompactAsync(FusekiManagedConfig.CodeDataset, default, p =>
                {
                    lock (seen) seen.Add(p);
                    if (asked > 0) Console.WriteLine($"{clock.Elapsed.TotalSeconds,6:0.0} s  {p.Stage}  {p.WrittenMb} / {p.SourceMb} MB");
                });

                var copying = seen.Where(p => p.Stage == FusekiCompactProgress.Copying).ToList();
                Assert.IsTrue(copying.Count >= 1, "almeno la misura di partenza");
                Assert.AreEqual(0, copying[0].WrittenMb, "si parte da zero");
                Assert.IsTrue(copying[0].SourceMb > 0, "il totale è la generazione che si compatta");
                Assert.IsTrue(copying.All(p => p.SourceMb == copying[0].SourceMb), "il totale non cambia durante la copia");
                Assert.IsTrue(copying.All(p => p.WrittenMb >= 0 && p.WrittenMb <= p.SourceMb), "mai oltre il totale: " + string.Join(", ", copying.Select(p => p.WrittenMb)));
                CollectionAssert.AreEqual(copying.Select(p => p.WrittenMb).OrderBy(x => x).ToList(), copying.Select(p => p.WrittenMb).ToList(), "non torna indietro");
                // dopo la copia può esserci solo il passo che toglie le generazioni vecchie
                Assert.IsTrue(seen.SkipWhile(p => p.Stage == FusekiCompactProgress.Copying).All(p => p.Stage == FusekiCompactProgress.RemovingOld));
            }
            finally
            {
                await manager.StopAsync();
                try { Directory.Delete(dataDir, true); } catch { }
            }
        }

        [TestMethod]
        public void Size_the_java_memory_of_fuseki_on_the_ram_of_the_computer()
        {
            const long gb = 1024L * 1024 * 1024;
            Assert.AreEqual(512, ManagedFusekiOptions.HeapFor(4 * gb), "mai sotto il minimo con cui la compattazione riesce con margine");
            Assert.AreEqual(512, ManagedFusekiOptions.HeapFor(8 * gb));
            Assert.AreEqual(1024, ManagedFusekiOptions.HeapFor(16 * gb));
            Assert.AreEqual(1536, ManagedFusekiOptions.HeapFor(32 * gb), "mai sopra il tetto");
            Assert.AreEqual(960, ManagedFusekiOptions.HeapFor(15_800L * 1024 * 1024), "16 GB nominali ne mostrano un po' meno: passi di 64 MB");
            Assert.IsTrue(new ManagedFusekiOptions().HeapMegabytes is >= 512 and <= 1536);
        }

        [TestMethod]
        public void Recognise_a_request_that_ran_out_of_java_memory()
        {
            var oom = new MdExplorer.Features.Services.KnowledgeGraph.FusekiRequestException("query", 500, "Java heap space");
            Assert.IsTrue(oom.OutOfMemory);
            StringAssert.Contains(oom.Message, "Java");
            StringAssert.Contains(oom.Message, "HTTP 500");
            Assert.IsFalse(new MdExplorer.Features.Services.KnowledgeGraph.FusekiRequestException("query", 500, "Internal error").OutOfMemory);
            // la stessa frase in un errore di sintassi (400) è il testo della query, non la memoria finita
            Assert.IsFalse(new MdExplorer.Features.Services.KnowledgeGraph.FusekiRequestException("query", 400, "Parse error near \"Java heap space\"").OutOfMemory);
            Assert.IsTrue(MdExplorer.Features.Services.KnowledgeGraph.FusekiRequestException.IsOutOfMemory("java.lang.OutOfMemoryError: Java heap space"));
        }

        /// <summary>
        /// Sonda, solo con <c>MDE_COMPACT_OOM_PROBE=1</c> (carica quattro milioni di triple, dura minuti): con 256 MB la
        /// compattazione finisce la memoria Java; MdExplorer lo dice, riavvia Fuseki e i dati restano quelli di prima.
        /// </summary>
        [TestMethod]
        public async Task Say_so_and_restart_fuseki_when_a_compaction_runs_out_of_java_memory()
        {
            if (Environment.GetEnvironmentVariable("MDE_COMPACT_OOM_PROBE") != "1") { Assert.Inconclusive("sonda: MDE_COMPACT_OOM_PROBE=1"); return; }
            if (!Java21Available(out var why)) { Assert.Inconclusive(why); return; }
            var dataDir = NewDataDir();
            var options = OptionsIn(dataDir);
            options.HeapMegabytes = 256;
            using var manager = new FusekiProcessManager(options, new PathJavaLocator("java"), NullLogger<FusekiProcessManager>.Instance);
            var codeDir = Path.Combine(dataDir, "databases", FusekiManagedConfig.CodeDataset);
            try
            {
                var baseUri = await manager.EnsureRunningAsync();
                using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(20) };
                for (var from = 0; from < 4_000_000; from += 200_000)
                {
                    var nt = new System.Text.StringBuilder();
                    for (var i = from; i < from + 200_000; i++)
                        nt.Append("<urn:mde:sym:").Append(i).Append("> <https://mdexplorer.net/ns/code#name> \"simbolo numero ").Append(i).Append("\" .\n");
                    Assert.IsTrue((await http.PostAsync(baseUri + "/code/data?graph=urn:mde:code:test:data", new StringContent(nt.ToString(), System.Text.Encoding.UTF8, "application/n-triples"))).IsSuccessStatusCode);
                }
                var before = FusekiProcessManager.Generations(codeDir).Select(g => g.Name).ToArray();

                InvalidOperationException failure = null;
                try { await manager.CompactAsync(FusekiManagedConfig.CodeDataset); }
                catch (InvalidOperationException ex) { failure = ex; }
                Assert.IsNotNull(failure, "con 256 MB la compattazione di questo database non riesce");
                Console.WriteLine(failure.Message);
                StringAssert.Contains(failure.Message, "256 MB");

                CollectionAssert.AreEqual(before, FusekiProcessManager.Generations(codeDir).Select(g => g.Name).ToArray(), "le generazioni restano come sono");
                Assert.AreEqual(0, new DirectoryInfo(codeDir).GetDirectories("Data-*-tmp").Length, "la copia a metà non resta su disco");
                var restarted = manager.RunningBaseUri;
                Assert.IsNotNull(restarted, "Fuseki è stato riavviato");
                var clock = System.Diagnostics.Stopwatch.StartNew();
                var count = await http.GetStringAsync(restarted + "/code/query?query=" + Uri.EscapeDataString("SELECT (COUNT(*) AS ?n) WHERE { GRAPH <urn:mde:code:test:data> { ?s ?p ?o } }"));
                Console.WriteLine($"conteggio dopo il riavvio in {clock.Elapsed.TotalSeconds:0.0} s");
                StringAssert.Contains(count, "4000000");
            }
            finally
            {
                await manager.StopAsync();
                try { Directory.Delete(dataDir, true); } catch { }
            }
        }

        [TestMethod]
        public async Task Keep_only_the_newest_tdb2_generation_after_compaction_and_at_start()
        {
            if (!Java21Available(out var why)) { Assert.Inconclusive(why); return; }
            var dataDir = NewDataDir();
            using var manager = new FusekiProcessManager(OptionsIn(dataDir), new PathJavaLocator("java"), NullLogger<FusekiProcessManager>.Instance);
            var codeDir = Path.Combine(dataDir, "databases", FusekiManagedConfig.CodeDataset);
            try
            {
                var baseUri = await manager.EnsureRunningAsync();
                using var http = new HttpClient();
                var update = "PREFIX code: <https://mdexplorer.net/ns/code#> INSERT DATA { GRAPH <urn:mde:code:test:data> { <urn:mde:sym:a> code:name \"A\" . } }";
                Assert.IsTrue((await http.PostAsync(baseUri + "/code/update", new StringContent(update, System.Text.Encoding.UTF8, "application/sparql-update"))).IsSuccessStatusCode);

                // la compattazione scrive una generazione nuova e alla fine ne resta una sola (su Windows col riavvio)
                await manager.CompactAsync(FusekiManagedConfig.CodeDataset);
                var gens = FusekiProcessManager.Generations(codeDir);
                Assert.AreEqual(1, gens.Count, string.Join(", ", gens.Select(g => g.Name)));
                Assert.AreEqual("Data-0002", gens[0].Name);

                // una generazione vecchia rimasta da un avvio precedente (Windows) si toglie all'avvio, la più alta resta:
                // la più alta è quella segnata dalla compattazione riuscita
                Assert.AreEqual("Data-0002", File.ReadAllLines(Path.Combine(codeDir, FusekiProcessManager.CompactedMarkerName))[0]);
                // il segno porta anche quanto pesava la generazione appena compattata e quando: la «salute del database»
                var code = manager.Storage().Datasets.Single(d => d.Name == "code");
                Assert.AreEqual("Data-0002", code.CompactedGeneration);
                Assert.AreEqual(code.GenerationDetails.Single().Mb, code.CompactedMb, "appena compattato: il peso segnato è quello di adesso");
                Assert.IsTrue(code.CompactedAt.HasValue && (DateTime.UtcNow - code.CompactedAt.Value.ToUniversalTime()).TotalMinutes < 5, "la data della compattazione");
                await manager.StopAsync();
                var stale = Directory.CreateDirectory(Path.Combine(codeDir, "Data-0001"));
                File.WriteAllText(Path.Combine(stale.FullName, "nodes.dat"), new string('x', 1024));
                var again = await manager.EnsureRunningAsync();
                CollectionAssert.AreEqual(new[] { "Data-0002" }, FusekiProcessManager.Generations(codeDir).Select(g => g.Name).ToArray());
                Assert.AreEqual("1", await CountAsync(http, again), "i dati della generazione buona ci sono ancora");
            }
            finally
            {
                await manager.StopAsync();
                try { Directory.Delete(dataDir, true); } catch { }
            }
        }
    }
}
