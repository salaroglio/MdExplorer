using System;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using MdExplorer.Features.Services.CodeGraph.Clang;
using MdExplorer.Features.Services.CodeGraph.Grammars;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MdExplorer.Features.Tests.CodeGraph
{
    /// <summary>
    /// Sprint 2026-12-03-Grafo-Del-Codice-C-Cpp, F1: il compilatore C/C++ è un add-on (librerie native + intestazioni
    /// interne di Clang) scaricato con il contratto delle grammatiche. «Installato» vuol dire librerie E intestazioni E
    /// marcatore; uno zip incompleto o di un'altra versione non lascia niente; la cartella indicata dalla variabile
    /// comanda e non viene mai toccata.
    /// </summary>
    [TestClass]
    public class ClangToolchainShould
    {
        private sealed class Factory : IHttpClientFactory { public HttpClient CreateClient(string name) => new HttpClient(); }

        private string _root, _site, _baseUrl, _variable;
        private HttpListener _listener;
        private ClangToolchainStore _store;

        [TestInitialize]
        public void Setup()
        {
            _root = Path.Combine(Path.GetTempPath(), "mde-clang-dl", Guid.NewGuid().ToString("N"));
            _site = Path.Combine(_root, "site");
            Directory.CreateDirectory(_site);
            _variable = null;
            _store = new ClangToolchainStore(Path.Combine(_root, "appdata"), () => _variable);
            var port = 18000 + new Random().Next(1000, 9000);
            _baseUrl = $"http://127.0.0.1:{port}/api/addons";
            _listener = new HttpListener();
            _listener.Prefixes.Add($"http://127.0.0.1:{port}/");
            _listener.Start();
            _ = Task.Run(Serve);
        }

        [TestCleanup]
        public void Cleanup() { try { _listener.Stop(); Directory.Delete(_root, true); } catch { } }

        private async Task Serve()
        {
            while (_listener.IsListening)
            {
                HttpListenerContext ctx;
                try { ctx = await _listener.GetContextAsync(); } catch { return; }
                var rel = ctx.Request.Url!.AbsolutePath.Replace("/api/addons/", string.Empty).TrimStart('/');
                var file = Path.Combine(_site, rel.Replace('/', Path.DirectorySeparatorChar));
                if (File.Exists(file)) { var bytes = await File.ReadAllBytesAsync(file); ctx.Response.StatusCode = 200; await ctx.Response.OutputStream.WriteAsync(bytes); }
                else ctx.Response.StatusCode = 404;
                ctx.Response.Close();
            }
        }

        /// <summary>Un add-on finto: i nomi dei file sono quelli veri, il contenuto no.</summary>
        private string Publish(string version, params string[] entries)
        {
            var id = ClangToolchain.AddonId(_store.Rid);
            var dir = Path.Combine(_site, id); Directory.CreateDirectory(dir);
            var zip = Path.Combine(dir, id + ".zip");
            if (File.Exists(zip)) File.Delete(zip);
            using (var z = ZipFile.Open(zip, ZipArchiveMode.Create))
                foreach (var e in entries)
                    using (var w = new StreamWriter(z.CreateEntry(e).Open())) w.Write("fake " + e);
            var sum = AddonArchive.Sha256File(zip);
            File.WriteAllText(Path.Combine(dir, "manifest"),
                $"{{\"name\":\"clang\",\"version\":\"{version}\",\"downloadUrl\":\"{id}/{id}.zip\",\"size\":{new FileInfo(zip).Length},\"checksum\":\"{sum}\"}}");
            return sum;
        }

        private string[] CompleteEntries() => new[]
        {
            ClangToolchain.LibClangFile(_store.Rid), ClangToolchain.LibClangSharpFile(_store.Rid),
            "include/stddef.h", "include/stdarg.h", "include/ppc_wrappers/mmintrin.h",
        };

        private ClangToolchainDownloader Downloader() => new(new Factory(), _store, new CodeGraphOptions { GrammarApiUrl = _baseUrl }, NullLogger<ClangToolchainDownloader>.Instance);

        [TestMethod]
        public async Task Download_and_install_libraries_and_headers_with_the_marker_last()
        {
            var sum = Publish(ClangToolchain.Version, CompleteEntries());
            Assert.IsFalse(_store.IsInstalled);
            StringAssert.Contains(_store.Missing(), "not downloaded");

            var installed = await Downloader().DownloadAsync();

            Assert.IsNull(_store.Missing());
            Assert.AreEqual(ClangToolchain.Version, installed.Version);
            Assert.AreEqual(sum, installed.Checksum);
            Assert.AreEqual(_store.DownloadHome, installed.Home);
            Assert.IsTrue(File.Exists(Path.Combine(_store.ResourceDir, "include", "ppc_wrappers", "mmintrin.h")), "le sottocartelle delle intestazioni ci sono");
            Assert.AreEqual(sum, _store.Installed().Checksum, "il marcatore si rilegge dal disco");

            // senza una delle intestazioni interne i tipi escono sbagliati: non è «installato»
            File.Delete(Path.Combine(_store.Home, "include", "stddef.h"));
            StringAssert.Contains(_store.Missing(), "stddef.h");

            _store.Remove();
            Assert.IsFalse(Directory.Exists(_store.DownloadHome));
        }

        [TestMethod]
        public async Task Leave_nothing_installed_from_an_incomplete_zip_or_another_version()
        {
            Publish(ClangToolchain.Version, ClangToolchain.LibClangFile(_store.Rid), ClangToolchain.LibClangSharpFile(_store.Rid));
            var ex = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => Downloader().DownloadAsync());
            StringAssert.Contains(ex.Message, "include/stddef.h");
            Assert.IsFalse(_store.IsInstalled);
            Assert.IsFalse(Directory.Exists(_store.DownloadHome), "i file estratti a metà non restano");

            Publish("1.0.0", CompleteEntries());
            var ex2 = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => Downloader().DownloadAsync());
            StringAssert.Contains(ex2.Message, ClangToolchain.Version);
            Assert.IsFalse(_store.IsInstalled);

            Publish(ClangToolchain.Version, ClangToolchain.LibClangFile(_store.Rid), ClangToolchain.LibClangSharpFile(_store.Rid), "include/stddef.h", "../fuori.txt");
            var ex3 = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => Downloader().DownloadAsync());
            StringAssert.Contains(ex3.Message, "fuori.txt");
            Assert.IsFalse(File.Exists(Path.Combine(Path.GetDirectoryName(_store.DownloadHome), "fuori.txt")));
        }

        [TestMethod]
        public void Use_the_folder_named_by_the_variable_and_never_touch_it()
        {
            var home = Path.Combine(_root, "pronta");
            Directory.CreateDirectory(Path.Combine(home, "include"));
            foreach (var f in new[] { ClangToolchain.LibClangFile(_store.Rid), ClangToolchain.LibClangSharpFile(_store.Rid), Path.Combine("include", "stddef.h") })
                File.WriteAllText(Path.Combine(home, f), "x");

            _variable = home;
            Assert.IsNull(_store.Missing(), "non serve il marcatore: la cartella è di chi l'ha indicata");
            Assert.AreEqual(home, _store.Home);
            Assert.IsTrue(_store.Installed().FromVariable);

            _store.Remove();
            Assert.IsTrue(File.Exists(Path.Combine(home, "include", "stddef.h")), "Remove toglie solo l'add-on scaricato");

            _variable = Path.Combine(_root, "non-esiste");
            StringAssert.Contains(_store.Missing(), "non-esiste");
        }
    }
}
