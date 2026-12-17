using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MdExplorer.Features.Agents.Workflow.Scheduler;
using MdExplorer.Features.Services;
using MdExplorer.Features.Utilities;

namespace MdExplorer.Services.Execution
{
    /// <summary>Come lanciare il programma di uno step: l'eseguibile, gli argomenti che vengono prima di quelli dello step, l'ambiente.</summary>
    public sealed record ProgramLaunch(string Executable, IReadOnlyList<string> Prefix, IReadOnlyDictionary<string, string> Environment);

    /// <summary>
    /// L'interprete di un programma dello step programma, dall'estensione (sprint «Lo step programma», F2): <c>.py</c> con
    /// Python, <c>.ps1</c> e <c>.sh</c> con le shell di <see cref="ShellRegistry"/>, <c>.js</c>/<c>.mjs</c> con Node (o con
    /// Electron come Node), <c>.exe</c> o un file senza estensione lanciato da sé. Un interprete che manca non si indovina:
    /// si dice che cosa installare. Un «non trovato» non si ricorda: chi installa Python lo trova al prossimo avvio.
    /// </summary>
    public static class ProgramInterpreters
    {
        /// <param name="program">Il programma, percorso completo nella copia di lavoro.</param>
        /// <param name="pathValue">Il PATH con cui cercare gli interpreti.</param>
        /// <param name="electron">L'eseguibile di Electron, se MDE gira dentro Electron (lancia i <c>.js</c> senza Node).</param>
        /// <param name="isolated">Il programma gira isolato. Su Windows l'AppContainer non può leggere <c>C:\</c> né le
        /// cartelle sopra la copia: Node, che ricostruisce il percorso dello script dalla radice, parte solo con
        /// <c>--preserve-symlinks-main</c> (e <c>--preserve-symlinks</c> per i moduli). Provato sull'host il 17/12.</param>
        public static ProgramLaunch Resolve(string program, ShellRegistry shells, string pathValue, string electron, bool isolated = false)
        {
            string Say(string it, string en) => UiText.Say(it, en);
            var ext = Path.GetExtension(program).ToLowerInvariant();
            var windows = OperatingSystem.IsWindows();
            string Find(string name) => ExecutableProbe.FindOnPath(pathValue ?? "", name);
            var none = new Dictionary<string, string>();
            switch (ext)
            {
                case ".py":
                {
                    var python = windows ? Find("python.exe") : Find("python3") ?? Find("python");
                    if (python != null) return new ProgramLaunch(python, new[] { "-X", "utf8", program }, none);
                    var py = windows ? Find("py.exe") : null;
                    if (py != null) return new ProgramLaunch(py, new[] { "-3", "-X", "utf8", program }, none);
                    throw new InvalidOperationException(Say(
                        "Python non è installato su questo computer, o non è nel PATH: installalo (python.org) e riavvia MDE.",
                        "Python is not installed on this computer, or not on the PATH: install it (python.org) and restart MDE."));
                }
                case ".ps1":
                    if (!shells.TryGet("pwsh", out var pwsh))
                        throw new InvalidOperationException(Say("PowerShell non è disponibile su questo computer.", "PowerShell is not available on this computer."));
                    return new ProgramLaunch(pwsh.Executable, new[] { "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-File", program }, none);
                case ".sh":
                    if (!shells.TryGet("bash", out var bash) || windows && !File.Exists(bash.Executable) && Find("bash.exe") == null)
                        throw new InvalidOperationException(Say("Bash non è disponibile su questo computer: su Windows installa Git for Windows.",
                                                                "Bash is not available on this computer: on Windows install Git for Windows."));
                    return new ProgramLaunch(bash.Executable, new[] { program }, none);
                case ".js":
                case ".mjs":
                {
                    var script = isolated && windows ? new[] { "--preserve-symlinks", "--preserve-symlinks-main", program } : new[] { program };
                    var node = Find(windows ? "node.exe" : "node");
                    if (node != null) return new ProgramLaunch(node, script, none);
                    if (!string.IsNullOrWhiteSpace(electron) && File.Exists(electron))
                        return new ProgramLaunch(electron, script, new Dictionary<string, string> { ["ELECTRON_RUN_AS_NODE"] = "1" });
                    throw new InvalidOperationException(Say("Node.js non è installato su questo computer: installalo (nodejs.org) e riavvia MDE.",
                                                            "Node.js is not installed on this computer: install it (nodejs.org) and restart MDE."));
                }
                case ".exe":
                case "":
                    if (!windows && ext == "" && (File.GetUnixFileMode(program) & UnixFileMode.UserExecute) == 0)
                        throw new InvalidOperationException(Say(
                            $"«{Path.GetFileName(program)}» non è eseguibile: nel repository serve il permesso di esecuzione (git update-index --chmod=+x).",
                            $"«{Path.GetFileName(program)}» is not executable: the repository needs the execute permission (git update-index --chmod=+x)."));
                    return new ProgramLaunch(program, Array.Empty<string>(), none);
                default:
                    throw new InvalidOperationException(Say($"MDE non sa lanciare un programma '{ext}'.", $"MDE does not know how to run a '{ext}' program."));
            }
        }

        /// <summary>
        /// Gli argomenti che sono percorsi nella copia diventano percorsi completi: un argomento che corrisponde a un file di
        /// <c>produces</c>, o che nomina un file o una cartella che nella copia c'è. Così il programma non dipende dalla sua
        /// cartella corrente, che isolato su Windows non sempre vede (PowerShell ripiega su <c>C:\</c>). Un'opzione
        /// (<c>-…</c>), un percorso già completo o che esce dalla copia (<c>..</c>) e ogni altro testo restano come sono.
        /// </summary>
        public static IReadOnlyList<string> Anchor(string copy, IEnumerable<string> args, IEnumerable<string> outputs)
        {
            var patterns = outputs?.ToList() ?? new List<string>();
            return args.Select(a =>
            {
                if (string.IsNullOrWhiteSpace(a) || a.StartsWith('-') || Path.IsPathRooted(a)) return a;
                var rel = a.Replace('\\', '/');
                if (rel.Split('/').Contains("..")) return a;
                try
                {
                    var full = Path.GetFullPath(Path.Combine(copy, rel));
                    return patterns.Any(o => WorkflowScheduler.Matches(o, rel)) || File.Exists(full) || Directory.Exists(full) ? full : a;
                }
                catch (Exception e) when (e is ArgumentException or NotSupportedException or PathTooLongException)
                {
                    return a; // non è un percorso
                }
            }).ToList();
        }
    }
}
