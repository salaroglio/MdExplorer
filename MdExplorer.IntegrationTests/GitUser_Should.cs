using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using MdExplorer.IntegrationTests.Infrastructure;

namespace MdExplorer.IntegrationTests
{
    /// <summary>
    /// Nome ed email di git che mancano (11/12/2026, diagnostica di un cliente): il progetto è un repository ma git non ha
    /// <c>user.name</c> né <c>user.email</c>. Il documento nuovo nasce lo stesso (prima: errore, nessun file), MDE dice
    /// che mancano e li scrive in git quando la persona li dà.
    /// </summary>
    [TestClass]
    public class GitUser_Should
    {
        /// <summary>Toglie la sezione [user] dalla configurazione globale di git dei test, e la rimette alla fine.</summary>
        private sealed class NoGlobalUser : IDisposable
        {
            private readonly string _file = Environment.GetEnvironmentVariable("GIT_CONFIG_GLOBAL");
            private readonly string _before;
            public NoGlobalUser()
            {
                _before = File.ReadAllText(_file);
                File.WriteAllText(_file, Regex.Replace(_before, @"\[user\]\n(\t[^\n]*\n)*", ""));
                // La libreria git non segue GIT_CONFIG_GLOBAL: legge la configurazione vera di chi esegue i test. Qui deve
                // vedere anche lei un computer senza utente, com'era dal cliente.
                var empty = Path.Combine(Path.GetDirectoryName(_file), "nessuna-configurazione");
                Directory.CreateDirectory(empty);
                foreach (var level in Levels) LibGit2Sharp.GlobalSettings.SetConfigSearchPaths(level, empty);
            }
            private static readonly LibGit2Sharp.ConfigurationLevel[] Levels =
                { LibGit2Sharp.ConfigurationLevel.Global, LibGit2Sharp.ConfigurationLevel.Xdg, LibGit2Sharp.ConfigurationLevel.System };
            public string Now => File.ReadAllText(_file);
            public void Dispose()
            {
                File.WriteAllText(_file, _before);
                foreach (var level in Levels) LibGit2Sharp.GlobalSettings.SetConfigSearchPaths(level, null);
            }
        }

        private static async Task<(AgentCityContext Ctx, string Root, string Conn)> OpenProject(string name)
        {
            var ctx = new AgentCityContext();
            var (_, root) = ctx.SeedProject(name);
            Directory.CreateDirectory(Path.Combine(root, "docs"));
            var conn = name + "-" + Guid.NewGuid().ToString("N");
            var (status, body) = await ctx.PostJson("/api/MdProjects/SetFolderProject?ConnectionId=" + conn, JsonSerializer.Serialize(new { path = root }));
            Assert.AreEqual(HttpStatusCode.OK, status, body);
            return (ctx, root, conn);
        }

        [TestMethod]
        public async Task Create_the_new_document_when_git_has_no_name_and_email()
        {
            var (ctx, root, conn) = await OpenProject("senza-utente-git");
            using var _ = ctx;
            using var noUser = new NoGlobalUser();
            ctx.SetGitEmail(root, "x@test.local");
            AgentCityContextGit(root, "config", "--unset", "user.email");

            var (status, body) = await ctx.PostJson("/api/mdfiles/CreateNewMd?ConnectionId=" + conn, JsonSerializer.Serialize(new
            {
                title = "risorse", directoryPath = Path.Combine(root, "docs"), directoryLevel = 1, documentTypeId = 0, documentType = "document",
            }));
            Assert.AreEqual(HttpStatusCode.OK, status, body);
            Assert.IsTrue(File.Exists(Path.Combine(root, "docs", "risorse.md")), "il documento c'è anche senza nome ed email di git");
        }

        [TestMethod]
        public async Task Say_that_name_and_email_are_missing_and_write_them_in_git()
        {
            var (ctx, root, _) = await OpenProject("chiede-utente-git");
            using var __ = ctx;
            using var noUser = new NoGlobalUser();
            ctx.SetGitEmail(root, "x@test.local");
            AgentCityContextGit(root, "config", "--unset", "user.email");
            var q = "?projectPath=" + Uri.EscapeDataString(root);

            var (_, user) = await ctx.GetJson("/api/ModernGitToolbar/git-user" + q);
            Assert.IsTrue(user.RootElement.GetProperty("repository").GetBoolean());
            Assert.IsTrue(user.RootElement.GetProperty("missing").GetBoolean());

            // Un'email non valida non si scrive.
            var (status, body) = await ctx.PostJson("/api/ModernGitToolbar/git-user",
                JsonSerializer.Serialize(new { projectPath = root, name = "Mario Rossi", email = "mario" }));
            Assert.AreEqual(HttpStatusCode.BadRequest, status, body);

            // Solo per questo progetto: la configurazione globale resta senza utente.
            (status, body) = await ctx.PostJson("/api/ModernGitToolbar/git-user",
                JsonSerializer.Serialize(new { projectPath = root, name = "Mario Rossi", email = "mario.rossi@example.com", onlyThisProject = true }));
            Assert.AreEqual(HttpStatusCode.OK, status, body);
            StringAssert.Contains(body, "\"missing\":false");
            Assert.IsFalse(noUser.Now.Contains("Mario Rossi"), "il globale non è toccato");
            Assert.AreEqual("Mario Rossi", AgentCityContextGit(root, "config", "user.name").Trim());

            // Per tutto il computer: finisce nella configurazione globale.
            (status, body) = await ctx.PostJson("/api/ModernGitToolbar/git-user",
                JsonSerializer.Serialize(new { projectPath = root, name = "Anna Bianchi", email = "anna.bianchi@example.com" }));
            Assert.AreEqual(HttpStatusCode.OK, status, body);
            StringAssert.Contains(noUser.Now, "Anna Bianchi");
            StringAssert.Contains(noUser.Now, "anna.bianchi@example.com");
        }

        [TestMethod]
        public async Task Not_ask_anything_outside_a_repository()
        {
            using var ctx = new AgentCityContext();
            var folder = Path.Combine(Path.GetTempPath(), "mde-senza-git-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            var (_, user) = await ctx.GetJson("/api/ModernGitToolbar/git-user?projectPath=" + Uri.EscapeDataString(folder));
            Assert.IsFalse(user.RootElement.GetProperty("repository").GetBoolean());
            Assert.IsFalse(user.RootElement.GetProperty("missing").GetBoolean());
        }

        private static string AgentCityContextGit(string where, params string[] args)
        {
            var psi = new System.Diagnostics.ProcessStartInfo("git") { WorkingDirectory = where, RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
            foreach (var a in args) psi.ArgumentList.Add(a);
            using var p = System.Diagnostics.Process.Start(psi);
            var o = p.StandardOutput.ReadToEnd(); p.WaitForExit();
            return o;
        }
    }
}
