using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using MdExplorer.Features.Services;
using MdExplorer.Features.Utilities;

namespace MdExplorer.Services.Execution
{
    /// <summary>
    /// Un processo da lanciare isolato (sprint «Lo step programma», F3): scrive solo in <see cref="WritableDirectory"/> e in
    /// una cartella temporanea sua, legge il sistema e l'interprete, la rete solo se <see cref="Network"/>.
    /// </summary>
    public sealed record SandboxRequest(string Executable, IReadOnlyList<string> Arguments, string WritableDirectory,
        IReadOnlyDictionary<string, string> Environment, bool Network);

    /// <summary>Il lancio vero: chi lanciare, con quali argomenti e con quale ambiente in più.</summary>
    public sealed record SandboxedCommand(string Executable, IReadOnlyList<string> Arguments, IReadOnlyDictionary<string, string> Environment);

    /// <summary>
    /// L'isolamento di un processo, per sistema operativo. Pensata anche per gli agenti con <c>shell</c> e per i blocchi
    /// eseguibili; in questo sprint la usa lo step programma. Se l'isolamento non si può avere, throw con il motivo:
    /// mai un lancio senza (D8).
    /// </summary>
    public interface IProcessSandbox
    {
        /// <summary>Throws con il motivo se qui l'isolamento non si può avere: per dirlo prima di avviare, non dopo.</summary>
        void Check();
        SandboxedCommand Wrap(SandboxRequest request);
    }

    public static class ProcessSandbox
    {
        public static IProcessSandbox ForThisSystem()
            => OperatingSystem.IsLinux() ? new BubblewrapSandbox()
             : OperatingSystem.IsWindows() ? new AppContainerSandbox()
             : new UnavailableSandbox();
    }

    /// <summary>Dove l'isolamento non c'è (macOS): lo step isolato non parte.</summary>
    public sealed class UnavailableSandbox : IProcessSandbox
    {
        public SandboxedCommand Wrap(SandboxRequest request) { Check(); return null; }

        public void Check() => throw new InvalidOperationException(UiText.Say(
            "L'isolamento dei programmi non è ancora disponibile su questo sistema: lo step non parte senza. In alternativa: \"sandbox\": \"off\" nel workflow, con «esegui codice» attivo nel progetto.",
            "Program isolation is not available on this system yet: the step does not start without it. Alternatively: \"sandbox\": \"off\" in the workflow, with «run code» enabled in the project."));
    }

    /// <summary>
    /// Linux con bubblewrap: un mount namespace nuovo in cui esistono solo il sistema in lettura (<c>/usr</c>, <c>/etc</c>,
    /// le librerie), la cartella dell'interprete in lettura, la copia dello step in scrittura e un <c>/tmp</c> in memoria.
    /// La home, il progetto e le altre copie non ci sono. Senza <c>network</c> anche la rete è nuova: solo il suo loopback.
    /// L'ambiente si azzera: passano PATH, la lingua e quello che l'interprete chiede, non i token della sessione.
    /// </summary>
    public sealed class BubblewrapSandbox : IProcessSandbox
    {
        private static readonly string[] SystemFolders = { "/usr", "/etc", "/opt", "/bin", "/sbin", "/lib", "/lib32", "/lib64", "/libx32" };
        private static readonly string[] PassedVariables = { "PATH", "LANG", "LC_ALL", "LC_CTYPE", "TZ" };

        public void Check() => Probe(Bwrap());

        private static string Bwrap() => ExecutableProbe.FindOnPath(Environment.GetEnvironmentVariable("PATH") ?? "", "bwrap")
            ?? throw new InvalidOperationException(UiText.Say(
                "Per isolare il programma serve bubblewrap, che non è installato: sudo apt install bubblewrap (o il pacchetto della distribuzione), poi «Avvia».",
                "Isolating the program needs bubblewrap, which is not installed: sudo apt install bubblewrap (or your distribution's package), then «Start»."));

        public SandboxedCommand Wrap(SandboxRequest request)
        {
            var bwrap = Bwrap();
            Probe(bwrap);

            var copy = Path.GetFullPath(request.WritableDirectory);
            var a = new List<string> { "--die-with-parent", "--new-session", "--unshare-all" };
            if (request.Network) a.Add("--share-net");
            foreach (var folder in SystemFolders) Mount(a, folder);
            if (request.Network) a.AddRange(new[] { "--ro-bind-try", "/run/systemd/resolve", "/run/systemd/resolve" });   // il DNS di systemd
            a.AddRange(new[] { "--proc", "/proc", "--dev", "/dev", "--tmpfs", "/tmp" });
            // l'interprete fuori dal sistema (nvm, un venv, Electron): la sua cartella, in lettura
            var interpreter = InstallFolder(request.Executable);
            if (interpreter != null && interpreter != "/" && !SystemFolders.Any(f => Under(interpreter, f)) && !Under(interpreter, copy))
                a.AddRange(new[] { "--ro-bind", interpreter, interpreter });
            AddLink(a, request.Executable, interpreter, copy);
            a.AddRange(new[] { "--bind", copy, copy, "--chdir", copy, "--clearenv" });
            foreach (var name in PassedVariables)
                if (Environment.GetEnvironmentVariable(name) is string value) a.AddRange(new[] { "--setenv", name, value });
            a.AddRange(new[] { "--setenv", "HOME", "/tmp", "--setenv", "TMPDIR", "/tmp" });
            foreach (var kv in request.Environment ?? new Dictionary<string, string>()) a.AddRange(new[] { "--setenv", kv.Key, kv.Value ?? "" });
            a.Add("--");
            a.Add(request.Executable);
            a.AddRange(request.Arguments ?? Array.Empty<string>());
            return new SandboxedCommand(bwrap, a, new Dictionary<string, string>());
        }

        /// <summary>Una cartella di sistema: un collegamento (<c>/bin → usr/bin</c>) resta un collegamento, una cartella si monta in lettura.</summary>
        private static void Mount(List<string> a, string folder)
        {
            var info = new DirectoryInfo(folder);
            if (!info.Exists && info.LinkTarget == null) return;
            if (info.LinkTarget != null) a.AddRange(new[] { "--symlink", info.LinkTarget, folder });
            else a.AddRange(new[] { "--ro-bind", folder, folder });
        }

        /// <summary>
        /// L'interprete chiamato con un collegamento fuori dal sistema: di un venv serve tutta la cartella (i suoi pacchetti);
        /// altrimenti solo il collegamento, non la cartella che lo contiene (per <c>~/bin</c> sarebbe la home).
        /// </summary>
        private static void AddLink(List<string> a, string executable, string interpreter, string copy)
        {
            if (string.IsNullOrEmpty(executable) || !Path.IsPathRooted(executable)) return;
            var path = Path.GetFullPath(executable);
            if (SystemFolders.Any(f => Under(path, f)) || Under(path, copy) || interpreter != null && Under(path, interpreter)) return;
            var above = Path.GetDirectoryName(Path.GetDirectoryName(path));
            if (above != null && File.Exists(Path.Combine(above, "pyvenv.cfg"))) a.AddRange(new[] { "--ro-bind", above, above });
            else if (new FileInfo(path).ResolveLinkTarget(true) is { } real) a.AddRange(new[] { "--symlink", real.FullName, path });
        }

        /// <summary>La cartella da rendere leggibile per un interprete: quella sopra <c>bin/</c> (nvm, venv), o la sua.</summary>
        private static string InstallFolder(string executable)
        {
            if (string.IsNullOrEmpty(executable) || !Path.IsPathRooted(executable)) return null;
            var real = new FileInfo(executable).ResolveLinkTarget(true)?.FullName ?? Path.GetFullPath(executable);
            // anche la cartella può essere un collegamento: /bin/bash è /usr/bin/bash (sopra /bin c'è «/», mai da montare)
            var dir = Path.GetDirectoryName(real);
            dir = new DirectoryInfo(dir).ResolveLinkTarget(true)?.FullName ?? dir;
            return Path.GetFileName(dir) == "bin" ? Path.GetDirectoryName(dir) : dir;
        }

        private static bool Under(string path, string folder)
            => path == folder || path.StartsWith(folder.TrimEnd('/') + "/", StringComparison.Ordinal);

        /// <summary>
        /// bubblewrap c'è ma il sistema non gli concede i namespace (Ubuntu 24.04 con AppArmor, un container): il programma
        /// uscirebbe con un errore di bwrap scambiato per il suo. Lo si prova prima e lo si dice.
        /// </summary>
        private static void Probe(string bwrap)
        {
            var psi = new ProcessStartInfo(bwrap) { RedirectStandardError = true, RedirectStandardOutput = true, UseShellExecute = false };
            foreach (var x in new[] { "--ro-bind", "/", "/", "--unshare-all", "--", "/bin/true" }) psi.ArgumentList.Add(x);
            using var p = Process.Start(psi)!;
            var err = p.StandardError.ReadToEnd();
            p.WaitForExit();
            if (p.ExitCode != 0)
                throw new InvalidOperationException(UiText.Say(
                    $"bubblewrap non riesce a isolare il programma su questo computer ({err.Trim()}): di solito i namespace utente sono disattivati (kernel.apparmor_restrict_unprivileged_userns, o un container). Lo step non parte senza isolamento.",
                    $"bubblewrap cannot isolate the program on this computer ({err.Trim()}): usually user namespaces are disabled (kernel.apparmor_restrict_unprivileged_userns, or a container). The step does not start without isolation."));
        }
    }
}
