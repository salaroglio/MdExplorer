using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using MdExplorer.Features.Services;

namespace MdExplorer.Features.Agents.Workflow
{
    /// <summary>
    /// I file del progetto da cui si leggono workflow, schede e responsabilità: la cartella sul disco, o un commit di git
    /// (sprint 2026-12-04-Ramo-Del-Workflow, F4a: il giro si fotografa dal commit da cui nasce, non dalla cartella). I
    /// percorsi sono relativi alla radice del progetto, con <c>/</c>.
    /// </summary>
    public abstract class ProjectFiles
    {
        /// <summary>Che cosa si sta leggendo, per i messaggi: la cartella o il ramo al commit.</summary>
        public abstract string Where { get; }
        public abstract bool FileExists(string relative);
        public abstract bool DirectoryExists(string relative);
        /// <summary>Il testo del file, null se non c'è.</summary>
        public abstract string ReadText(string relative);
        /// <summary>
        /// I file che si chiamano <paramref name="fileName"/>, ovunque nel progetto, saltando le cartelle che si chiamano come
        /// <paramref name="skip"/>; si ferma a <paramref name="max"/>.
        /// </summary>
        public abstract IReadOnlyList<string> FindByName(string fileName, IReadOnlyCollection<string> skip, int max);

        public static ProjectFiles Disk(string projectRoot) => new DiskProjectFiles(projectRoot);

        /// <summary>
        /// Il progetto com'è a un commit. <paramref name="label"/> è il nome da dire nei messaggi (il ramo). Se il progetto è
        /// una sottocartella del repository, si leggono i file sotto quella sottocartella.
        /// </summary>
        public static ProjectFiles AtCommit(string projectRoot, string commit, string label) => new GitCommitFiles(projectRoot, commit, label);

        protected static string Normalize(string relative) => (relative ?? "").Trim().Replace('\\', '/').TrimStart('/');
    }

    internal sealed class DiskProjectFiles : ProjectFiles
    {
        private readonly string _root;
        public DiskProjectFiles(string root) => _root = root;
        public override string Where => _root;
        private string Full(string relative) => Path.Combine(_root ?? "", Normalize(relative).Replace('/', Path.DirectorySeparatorChar));
        public override bool FileExists(string relative) => File.Exists(Full(relative));
        public override bool DirectoryExists(string relative) => Directory.Exists(Full(relative));
        public override string ReadText(string relative) => File.Exists(Full(relative)) ? File.ReadAllText(Full(relative)) : null;

        public override IReadOnlyList<string> FindByName(string fileName, IReadOnlyCollection<string> skip, int max)
        {
            var found = new List<string>();
            if (string.IsNullOrWhiteSpace(_root) || !Directory.Exists(_root)) return found;
            var pending = new Stack<string>();
            pending.Push(_root);
            while (pending.Count > 0 && found.Count < max)
            {
                var dir = pending.Pop();
                try
                {
                    found.AddRange(Directory.EnumerateFiles(dir, fileName).Select(f => Path.GetRelativePath(_root, f).Replace('\\', '/')));
                    foreach (var sub in Directory.EnumerateDirectories(dir))
                        if (!skip.Contains(Path.GetFileName(sub), StringComparer.OrdinalIgnoreCase)) pending.Push(sub);
                }
                catch (UnauthorizedAccessException) { /* una cartella che non si legge non ha file da trovare */ }
            }
            return found.Take(max).ToList();
        }
    }

    /// <summary>
    /// I file del progetto a un commit: l'albero si legge una volta (<c>git ls-tree</c>), i testi a richiesta
    /// (<c>git cat-file</c>). Un comando di git che non riesce è un errore con il suo messaggio, mai un file «che non c'è».
    /// </summary>
    internal sealed class GitCommitFiles : ProjectFiles
    {
        private readonly string _root;
        private readonly string _commit;
        private readonly string _label;
        private readonly string _prefix;
        private readonly HashSet<string> _files = new(StringComparer.Ordinal);
        private readonly HashSet<string> _dirs = new(StringComparer.Ordinal);

        public GitCommitFiles(string root, string commit, string label)
        {
            if (string.IsNullOrWhiteSpace(commit))
                throw new ArgumentException(UiText.Say("Manca il commit da cui leggere il progetto.", "The commit to read the project from is missing."));
            _root = root;
            _commit = commit.Trim();
            _label = string.IsNullOrWhiteSpace(label) ? _commit : label;
            _prefix = Git(false, "rev-parse", "--show-prefix").Trim();
            var listing = Git(false, "ls-tree", "-r", "-t", "-z", "--full-tree", "--name-only", _commit);
            foreach (var path in listing.Split('\0', StringSplitOptions.RemoveEmptyEntries))
            {
                if (!path.StartsWith(_prefix, StringComparison.Ordinal)) continue;
                var relative = path.Substring(_prefix.Length);
                if (relative.Length == 0) continue;
                _files.Add(relative);
            }
            // ls-tree -t elenca anche le cartelle: quelle che hanno qualcosa sotto lo sono.
            foreach (var path in _files.ToList())
                for (var i = path.IndexOf('/'); i > 0; i = path.IndexOf('/', i + 1)) _dirs.Add(path.Substring(0, i));
            _files.ExceptWith(_dirs);
        }

        public override string Where => _label;
        public override bool FileExists(string relative) => _files.Contains(Normalize(relative));
        public override bool DirectoryExists(string relative) => Normalize(relative) is var r && (r.Length == 0 || _dirs.Contains(r.TrimEnd('/')));

        public override string ReadText(string relative)
        {
            var r = Normalize(relative);
            if (!_files.Contains(r)) return null;
            return Git(true, "cat-file", "blob", _commit + ":" + _prefix + r);
        }

        public override IReadOnlyList<string> FindByName(string fileName, IReadOnlyCollection<string> skip, int max)
            => _files.Where(f => (f.Contains('/') ? f.Substring(f.LastIndexOf('/') + 1) : f) == fileName)
                     .Where(f => !f.Split('/').SkipLast(1).Any(d => skip.Contains(d, StringComparer.OrdinalIgnoreCase)))
                     .OrderBy(f => f, StringComparer.Ordinal).Take(max).ToList();

        private string Git(bool text, params string[] args)
        {
            var psi = new ProcessStartInfo("git")
            {
                WorkingDirectory = _root, RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true,
                StandardOutputEncoding = new UTF8Encoding(false), StandardErrorEncoding = new UTF8Encoding(false),
            };
            psi.ArgumentList.Add("-c"); psi.ArgumentList.Add("core.quotepath=false");
            foreach (var a in args) psi.ArgumentList.Add(a);
            psi.Environment["GIT_TERMINAL_PROMPT"] = "0";
            using var p = Process.Start(psi);
            var errTask = p.StandardError.ReadToEndAsync();
            var output = p.StandardOutput.ReadToEnd();
            p.WaitForExit();
            if (p.ExitCode != 0)
                throw new InvalidOperationException(UiText.Say(
                    $"Il progetto al ramo «{_label}» non si legge: git {string.Join(" ", args)} → {errTask.Result.Trim()}",
                    $"The project at the branch «{_label}» cannot be read: git {string.Join(" ", args)} → {errTask.Result.Trim()}"));
            // Un BOM in testa al file si toglie, come fa File.ReadAllText sul disco.
            return text && output.Length > 0 && output[0] == '﻿' ? output.Substring(1) : output;
        }
    }
}
