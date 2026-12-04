using System.Diagnostics;
using System.Text;

namespace MdExplorer.Services.AgentRun
{
    /// <summary>Git nativo, una riga alla volta: il registro dei giri e il documento delle responsabilità si committano così.</summary>
    public static class GitCli
    {
        public static (int Code, string Out, string Err) Run(string cwd, params string[] args) => RunWith(cwd, null, null, args);

        /// <summary>Come <see cref="Run"/>, con variabili d'ambiente in più e un testo da dare a git sullo standard input.</summary>
        public static (int Code, string Out, string Err) RunWith(string cwd, System.Collections.Generic.IReadOnlyDictionary<string, string> env, string stdin, params string[] args)
        {
            var psi = new ProcessStartInfo("git")
            {
                WorkingDirectory = cwd, RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true,
                StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8,
                RedirectStandardInput = stdin != null,
            };
            if (stdin != null) psi.StandardInputEncoding = new UTF8Encoding(false);
            if (env != null) foreach (var kv in env) psi.Environment[kv.Key] = kv.Value;
            // N2 (QA 07/11): i nomi con lettere accentate in chiaro, non in ottale fra virgolette.
            foreach (var a in MdExplorer.Services.Git.GitPaths.QuotePathOff) psi.ArgumentList.Add(a);
            foreach (var a in args) psi.ArgumentList.Add(a);
            psi.Environment["GIT_TERMINAL_PROMPT"] = "0";
            var caller = MdExplorer.Services.Git.GitNetworkLog.Caller(args);
            var clock = Stopwatch.StartNew();
            using var p = Process.Start(psi);
            var outTask = p.StandardOutput.ReadToEndAsync();
            var errTask = p.StandardError.ReadToEndAsync();
            // Dopo aver cominciato a leggere: un output grande non blocca git mentre legge l'input.
            if (stdin != null) { p.StandardInput.Write(stdin); p.StandardInput.Close(); }
            if (!p.WaitForExit(60000))
            {
                try { p.Kill(true); } catch { }
                MdExplorer.Services.Git.GitNetworkLog.Done(caller, cwd, args, -1, "timeout 60 s", clock.Elapsed);
                return (-1, "", MdExplorer.Features.Services.UiText.Say("git non ha risposto in 60 secondi", "git did not answer within 60 seconds"));
            }
            MdExplorer.Services.Git.GitNetworkLog.Done(caller, cwd, args, p.ExitCode, errTask.Result, clock.Elapsed);
            return (p.ExitCode, outTask.Result, errTask.Result);
        }

        /// <summary>Committa solo <paramref name="pathspec"/> (mai il resto del lavoro della persona) e prova a pubblicarlo.</summary>
        /// <returns>Null se committato e pubblicato; altrimenti cosa non è andato (il commit, se c'è, resta).</returns>
        public static string CommitOnlyAndPush(string projectPath, string pathspec, string message)
        {
            var add = Run(projectPath, "add", "--", pathspec);
            if (add.Code != 0) return "git add: " + add.Err.Trim();
            var commit = Run(projectPath, "commit", "-m", message, "--", pathspec);
            if (commit.Code != 0 && !commit.Out.Contains("nothing to commit") && !commit.Err.Contains("nothing to commit"))
                return "commit: " + (commit.Err.Trim().Length > 0 ? commit.Err.Trim() : commit.Out.Trim());
            var push = Run(projectPath, "push", "--quiet");
            return push.Code != 0 ? MdExplorer.Features.Services.UiText.Say("commit fatto ma non pubblicato: ", "committed but not pushed: ") + push.Err.Trim() : null;
        }
    }
}
