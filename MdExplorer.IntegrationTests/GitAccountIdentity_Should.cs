using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using MdExplorer.Services.Git;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MdExplorer.IntegrationTests
{
    /// <summary>
    /// Chi firma i commit è l'account di accesso: nome ed email del repository si confrontano con quelli
    /// che dà il server dell'account, si scrivono nella configurazione locale se sono diversi, e dopo il
    /// primo confronto riuscito non si chiede più niente. git vero, credential helper <c>store</c> su un
    /// file del test (la lista dei helper della macchina è azzerata nel repository), server finto.
    /// </summary>
    [TestClass]
    public class GitAccountIdentity_Should
    {
        private sealed class FakeProfiles : IGitAccountProfileSource
        {
            public AccountProfile Answer = new AccountProfile { Name = "Mario Rossi", Email = "mario.rossi@example.com" };
            public readonly List<string> Tokens = new List<string>();
            public bool Supports(string host) => host == "github.com";
            public Task<AccountProfile> FetchAsync(string host, string token, CancellationToken ct = default)
            {
                Tokens.Add(token);
                return Task.FromResult(Answer);
            }
        }

        private string _dir;
        private FakeProfiles _profiles;
        private GitAccountIdentityService _service;

        [TestInitialize]
        public void Setup()
        {
            _dir = Path.Combine(Path.GetTempPath(), "mde-identita-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            _profiles = new FakeProfiles();
            var runner = new NativeGitRunner(NullLogger<NativeGitRunner>.Instance);
            _service = new GitAccountIdentityService(runner, new NativeGitTransport(runner, NullLogger<NativeGitTransport>.Instance),
                _profiles, NullLogger<GitAccountIdentityService>.Instance);
        }

        [TestCleanup]
        public void Cleanup()
        {
            try
            {
                foreach (var f in Directory.EnumerateFiles(_dir, "*", SearchOption.AllDirectories)) File.SetAttributes(f, FileAttributes.Normal);
                Directory.Delete(_dir, true);
            }
            catch { }
        }

        [TestMethod]
        public async Task Diversi_LiScrive_PoiCoincidono_Segna_ESmetteDiChiedere()
        {
            var repo = NewRepository("prova", "https://github.com/acme/prova.git", account: "mario-rossi", token: "tok-mario");

            var first = await _service.EnsureAsync(repo);

            Assert.AreEqual(AccountIdentityOutcome.Updated, first.Outcome, first.Detail);
            Assert.AreEqual("Mario Rossi", Git(repo, "config", "--local", "user.name"));
            Assert.AreEqual("mario.rossi@example.com", Git(repo, "config", "--local", "user.email"));
            Assert.AreEqual(string.Empty, Git(repo, false, "config", "--local", "--get", GitAccountIdentityService.MarkerKey), "il segno arriva solo col confronto riuscito");
            CollectionAssert.AreEqual(new[] { "tok-mario" }, _profiles.Tokens, "al server ci si presenta con la credenziale di git");

            var second = await _service.EnsureAsync(repo);

            Assert.AreEqual(AccountIdentityOutcome.Matched, second.Outcome, second.Detail);
            Assert.AreEqual("github.com/mario-rossi", Git(repo, "config", "--local", "--get", GitAccountIdentityService.MarkerKey));

            var third = await _service.EnsureAsync(repo);

            Assert.AreEqual(AccountIdentityOutcome.AlreadyChecked, third.Outcome);
            Assert.AreEqual(2, _profiles.Tokens.Count, "dopo il confronto riuscito al server non si chiede più niente");
        }

        [TestMethod]
        public async Task DopoIlSegno_UnaModificaAManoResta()
        {
            var repo = NewRepository("prova", "https://github.com/acme/prova.git", account: "mario-rossi", token: "tok-mario");
            await _service.EnsureAsync(repo);
            await _service.EnsureAsync(repo);
            Git(repo, "config", "user.email", "altro@example.com");

            var r = await _service.EnsureAsync(repo);

            Assert.AreEqual(AccountIdentityOutcome.AlreadyChecked, r.Outcome);
            Assert.AreEqual("altro@example.com", Git(repo, "config", "--local", "user.email"));
        }

        [TestMethod]
        public async Task CambioDiAccount_IlConfrontoRiparte()
        {
            var repo = NewRepository("prova", "https://github.com/acme/prova.git", account: "mario-rossi", token: "tok-mario");
            await _service.EnsureAsync(repo);
            await _service.EnsureAsync(repo);
            AddCredential(repo, "anna-bianchi", "tok-anna");
            Git(repo, "config", "credential.https://github.com.username", "anna-bianchi");
            _profiles.Answer = new AccountProfile { Name = "Anna Bianchi", Email = "anna.bianchi@example.com" };

            var r = await _service.EnsureAsync(repo);

            Assert.AreEqual(AccountIdentityOutcome.Updated, r.Outcome, r.Detail);
            Assert.AreEqual("tok-anna", _profiles.Tokens.Last());
            Assert.AreEqual("anna.bianchi@example.com", Git(repo, "config", "--local", "user.email"));
        }

        [TestMethod]
        public async Task SenzaCredenziale_NonToccaNiente()
        {
            var repo = NewRepository("prova", "https://github.com/acme/prova.git", account: "mario-rossi", token: null);

            var r = await _service.EnsureAsync(repo);

            Assert.AreEqual(AccountIdentityOutcome.NoCredential, r.Outcome);
            Assert.AreEqual(0, _profiles.Tokens.Count);
            Assert.AreEqual("Prima", Git(repo, "config", "--local", "user.name"));
        }

        [TestMethod]
        public async Task IlServerNonDaLEmail_NonToccaNiente_ERiprova()
        {
            var repo = NewRepository("prova", "https://github.com/acme/prova.git", account: "mario-rossi", token: "tok-mario");
            _profiles.Answer = new AccountProfile { Error = "GET /user/emails: HTTP 404" };

            var r = await _service.EnsureAsync(repo);

            Assert.AreEqual(AccountIdentityOutcome.Unavailable, r.Outcome);
            Assert.AreEqual("prima@example.com", Git(repo, "config", "--local", "user.email"));
            Assert.AreEqual(string.Empty, Git(repo, false, "config", "--local", "--get", GitAccountIdentityService.MarkerKey));

            _profiles.Answer = new AccountProfile { Name = "Mario Rossi", Email = "mario.rossi@example.com" };
            Assert.AreEqual(AccountIdentityOutcome.Updated, (await _service.EnsureAsync(repo)).Outcome);
        }

        [TestMethod]
        public async Task RemotoDiUnAltroServer_OSsh_NienteDaConfrontare()
        {
            var other = NewRepository("altro", "https://git.example.com/acme/prova.git", account: "mario-rossi", token: "tok-mario");
            var ssh = NewRepository("ssh", "git@github.com:acme/prova.git", account: null, token: null);
            var none = NewRepository("senza", null, account: null, token: null);

            Assert.AreEqual(AccountIdentityOutcome.NotApplicable, (await _service.EnsureAsync(other)).Outcome);
            Assert.AreEqual(AccountIdentityOutcome.NotApplicable, (await _service.EnsureAsync(ssh)).Outcome);
            Assert.AreEqual(AccountIdentityOutcome.NotApplicable, (await _service.EnsureAsync(none)).Outcome);
            Assert.AreEqual(0, _profiles.Tokens.Count);
        }

        [TestMethod]
        public async Task Progetto_ConSubmodule_UnAvvisoPerRepositoryAggiornato()
        {
            var source = NewRepository("sorgente-docs", null, account: null, token: null);
            File.WriteAllText(Path.Combine(source, "a.md"), "# a");
            Git(source, "add", "-A");
            Git(source, "commit", "-q", "-m", "primo");
            var repo = NewRepository("prova", "https://github.com/acme/prova.git", account: "mario-rossi", token: "tok-mario");
            Git(repo, "-c", "protocol.file.allow=always", "submodule", "add", "-q", source, "docs");
            var sub = Path.Combine(repo, "docs");
            Git(sub, "remote", "set-url", "origin", "https://github.com/acme/docs.git");
            Configure(sub, "mario-rossi", "tok-mario");

            var notices = await _service.EnsureProjectAsync(repo);

            Assert.AreEqual(2, notices.Count, string.Join(" | ", notices));
            StringAssert.Contains(notices[0], "Mario Rossi <mario.rossi@example.com>");
            StringAssert.Contains(notices[1], "«docs»");
            Assert.AreEqual("mario.rossi@example.com", Git(sub, "config", "--local", "user.email"));

            Assert.AreEqual(0, (await _service.EnsureProjectAsync(repo)).Count, "la seconda volta coincidono: niente da dire");
            Assert.AreEqual(0, (await _service.EnsureProjectAsync(Path.Combine(_dir, "non-esiste"))).Count);
        }

        [TestMethod]
        public void EmailDiGitHub_PrincipaleVerificata_ONoReplySeEPrivata()
        {
            JsonElement Emails(string json) => JsonDocument.Parse(json).RootElement;

            Assert.AreEqual("mario.rossi@example.com", GitHubAccountProfileSource.ChooseEmail(Emails(
                "[{\"email\":\"vecchia@example.com\",\"primary\":false,\"verified\":true,\"visibility\":null}," +
                "{\"email\":\"mario.rossi@example.com\",\"primary\":true,\"verified\":true,\"visibility\":\"public\"}]"), "42", "mario-rossi"));
            Assert.AreEqual("42+mario-rossi@users.noreply.github.com", GitHubAccountProfileSource.ChooseEmail(Emails(
                "[{\"email\":\"mario.rossi@example.com\",\"primary\":true,\"verified\":true,\"visibility\":\"private\"}," +
                "{\"email\":\"42+mario-rossi@users.noreply.github.com\",\"primary\":false,\"verified\":true,\"visibility\":null}]"), "42", "mario-rossi"));
            Assert.AreEqual("42+mario-rossi@users.noreply.github.com", GitHubAccountProfileSource.ChooseEmail(Emails(
                "[{\"email\":\"mario.rossi@example.com\",\"primary\":true,\"verified\":true,\"visibility\":\"private\"}]"), "42", "mario-rossi"));
            Assert.IsNull(GitHubAccountProfileSource.ChooseEmail(Emails(
                "[{\"email\":\"mario.rossi@example.com\",\"primary\":true,\"verified\":false,\"visibility\":null}]"), "42", "mario-rossi"), "non verificata: non si usa");
        }

        [TestMethod]
        public void ElencoDeiSubmodule_SoloQuelliPopolati_AncheConSpazi()
        {
            var paths = GitAccountIdentityService.ParseSubmoduleStatus(
                " 5a162b8289088d0cc6d7368dae343f7df51e9763 Electron App (v3.15.237)\n" +
                "+0757b096805acda606aa87323143b234cb4037b2 docs-internal (heads/master)\r\n" +
                "-dc75b8644e57b987b9130bd1e2474e65393769e2 non/popolato\n");

            CollectionAssert.AreEqual(new[] { "Electron App", "docs-internal" }, paths.ToList());
        }

        // ---------------------------------------------------------------- attrezzi

        private string NewRepository(string name, string originUrl, string account, string token)
        {
            var path = Path.Combine(_dir, name);
            Directory.CreateDirectory(path);
            Git(path, "init", "-q");
            Git(path, "config", "user.name", "Prima");
            Git(path, "config", "user.email", "prima@example.com");
            Git(path, "config", "commit.gpgsign", "false");
            if (originUrl != null) Git(path, "remote", "add", "origin", originUrl);
            Configure(path, account, token);
            return path;
        }

        /// <summary>Solo il helper del test: la riga vuota azzera quelli della macchina, così nessuna credenziale vera entra nel test.</summary>
        private void Configure(string repo, string account, string token)
        {
            Git(repo, "config", "user.name", "Prima");
            Git(repo, "config", "user.email", "prima@example.com");
            Git(repo, "config", "--replace-all", "credential.helper", "");
            Git(repo, "config", "--add", "credential.helper", "store --file=" + CredentialFile(repo).Replace('\\', '/'));
            if (account != null) Git(repo, "config", "credential.https://github.com.username", account);
            if (account != null && token != null) AddCredential(repo, account, token);
        }

        private string CredentialFile(string repo) => Path.Combine(_dir, "credenziali-" + Path.GetFileName(repo) + ".txt");

        private void AddCredential(string repo, string account, string token)
        {
            var host = Git(repo, false, "remote", "get-url", "origin").Contains("git.example.com") ? "git.example.com" : "github.com";
            File.AppendAllText(CredentialFile(repo), $"https://{account}:{token}@{host}\n");
        }

        private static string Git(string cwd, params string[] args) => Git(cwd, true, args);

        private static string Git(string cwd, bool mustSucceed, params string[] args)
        {
            var psi = new ProcessStartInfo("git") { WorkingDirectory = cwd, RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
            foreach (var a in args) psi.ArgumentList.Add(a);
            using var p = Process.Start(psi);
            var stdout = p.StandardOutput.ReadToEnd();
            var stderr = p.StandardError.ReadToEnd();
            p.WaitForExit();
            if (mustSucceed && p.ExitCode != 0) throw new InvalidOperationException($"git {string.Join(' ', args)} → {p.ExitCode}: {stderr}");
            return stdout.Trim();
        }
    }
}
