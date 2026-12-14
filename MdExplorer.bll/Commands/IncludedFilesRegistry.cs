using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace MdExplorer.Features.Commands
{
    /// <summary>
    /// Which files a rendered document is made of, besides its own .md: what ```text(path), ```html(path) and
    /// ```plantuml(@json|@yaml|@workflow, path) read while rendering it (and, for a workflow, the agents' cards and
    /// the responsibilities document the diagram is drawn from).
    ///
    /// The file watcher asks it when a file changes: a document on screen (or detached in its own window) must be
    /// drawn again when one of the files it shows changes, not only when its own .md does. Without it, changing
    /// <c>x.workflow.json</c> left the diagram of <c>x.workflow.md</c> as it was until a manual refresh.
    ///
    /// Exact, not accumulated: every render of a document REPLACES what was known about it, so a file a document
    /// no longer includes stops refreshing it. Kept in memory: after a restart a document is known again the first
    /// time it is rendered, which is before anyone can be looking at it.
    /// </summary>
    public static class IncludedFilesRegistry
    {
        private static readonly object Gate = new object();

        // document (full path) -> the files it included at its last render
        private static readonly Dictionary<string, HashSet<string>> ByDocument =
            new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);

        /// <summary>What <paramref name="documentFullPath"/> included at this render; replaces the previous answer.</summary>
        public static void Set(string documentFullPath, IEnumerable<string> includedFullPaths)
        {
            if (string.IsNullOrWhiteSpace(documentFullPath)) return;
            var document = Normalize(documentFullPath);
            var included = new HashSet<string>(
                (includedFullPaths ?? Enumerable.Empty<string>())
                    .Where(p => !string.IsNullOrWhiteSpace(p))
                    .Select(Normalize)
                    .Where(p => !string.Equals(p, document, StringComparison.OrdinalIgnoreCase)),
                StringComparer.OrdinalIgnoreCase);

            lock (Gate)
            {
                if (included.Count == 0) ByDocument.Remove(document);
                else ByDocument[document] = included;
            }
        }

        /// <summary>The documents that showed <paramref name="changedFullPath"/> at their last render.</summary>
        public static IReadOnlyList<string> DocumentsIncluding(string changedFullPath)
        {
            if (string.IsNullOrWhiteSpace(changedFullPath)) return Array.Empty<string>();
            var changed = Normalize(changedFullPath);
            lock (Gate)
            {
                return ByDocument.Where(pair => pair.Value.Contains(changed)).Select(pair => pair.Key).ToList();
            }
        }

        private static string Normalize(string path) => Path.GetFullPath(path);
    }
}
