using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace MdExplorer.Features.Agents.Workflow
{
    /// <summary>Uno spostamento fatto da MDE, dalla radice del progetto con le barre «/».</summary>
    public sealed record ProjectMove(string From, string To, bool IsFolder);

    /// <summary>
    /// Che cosa cambia nell'elenco dei workflow quando un documento si sposta: la riga nuova di
    /// <c>agentCity.workflowDocs</c> e, se il JSON non è più dove il documento lo cercava, il valore nuovo di
    /// «workflow:» nel suo front matter (che è relativo al documento).
    /// </summary>
    public sealed record WorkflowDocFollow(string OldEntry, string NewEntry, string NewWorkflowValue);

    /// <summary>
    /// 09/12/2026: spostando o rinominando da MDE un documento di workflow (o la cartella che lo contiene, o quella del suo
    /// JSON), l'elenco dei workflow in .development.yml e il «workflow:» del documento seguono lo spostamento: prima
    /// il progetto restava con un workflow che non si trovava più.
    /// </summary>
    public static class WorkflowDocsFollow
    {
        /// <summary>
        /// Dove sono i workflow adesso: riga dell'elenco → JSON (null se il documento non si legge). Va chiamato PRIMA di
        /// spostare: per sapere dov'è il JSON bisogna leggere il documento al suo posto.
        /// </summary>
        public static IReadOnlyDictionary<string, string> Locate(ProjectFiles files, IReadOnlyList<string> documents)
        {
            var located = new Dictionary<string, string>();
            foreach (var entry in documents ?? Array.Empty<string>())
            {
                if (entry == null || Norm(entry).Length == 0 || located.ContainsKey(entry)) continue;
                try { located[entry] = WorkflowDocument.JsonPathOf(files, Norm(entry)); }
                catch (InvalidOperationException) { located[entry] = null; } // non si legge: si sposta solo la riga
            }
            return located;
        }

        /// <summary>Che cosa cambia dopo gli spostamenti <paramref name="moves"/> (quelli fatti davvero).</summary>
        public static IReadOnlyList<WorkflowDocFollow> Plan(IReadOnlyDictionary<string, string> located, IReadOnlyList<ProjectMove> moves)
        {
            var result = new List<WorkflowDocFollow>();
            if (located == null || moves == null || moves.Count == 0) return result;
            foreach (var (entry, json) in located)
            {
                var doc = Norm(entry);
                var newDoc = Apply(doc, moves);
                var newJson = json == null ? null : Apply(json, moves);
                if (newDoc == doc && newJson == json) continue;
                // Si riscrive «workflow:» solo se il JSON visto dal documento è cambiato (cartella spostata intera: no).
                string value = null;
                if (json != null && Relative(FolderOf(newDoc), newJson) != Relative(FolderOf(doc), json))
                    value = Relative(FolderOf(newDoc), newJson);
                result.Add(new WorkflowDocFollow(entry, newDoc, value));
            }
            return result;
        }

        private static readonly Regex FrontMatter = new(@"\A(﻿?---\r?\n)(.*?)(\r?\n---)", RegexOptions.Singleline);
        private static readonly Regex WorkflowLine = new(@"^(\s*workflow\s*:\s*).*$", RegexOptions.Multiline);

        /// <summary>Il testo del documento con «workflow:» nuovo nel front matter; il resto resta com'era.</summary>
        public static string WithWorkflowValue(string text, string value)
        {
            var m = FrontMatter.Match(text ?? "");
            if (!m.Success) return text;
            var head = WorkflowLine.Replace(m.Groups[2].Value, mm => mm.Groups[1].Value + value.TrimEnd('\r'), 1);
            return text.Substring(0, m.Groups[2].Index) + head + text.Substring(m.Groups[2].Index + m.Groups[2].Length);
        }

        private static string Apply(string path, IReadOnlyList<ProjectMove> moves)
        {
            foreach (var move in moves)
            {
                var from = Norm(move.From); var to = Norm(move.To);
                if (move.IsFolder)
                {
                    if (path.StartsWith(from + "/", StringComparison.OrdinalIgnoreCase)) path = to + path.Substring(from.Length);
                }
                else if (string.Equals(path, from, StringComparison.OrdinalIgnoreCase)) path = to;
            }
            return path;
        }

        private static string FolderOf(string path) => path.Contains('/') ? path.Substring(0, path.LastIndexOf('/')) : "";

        /// <summary>Il percorso di <paramref name="target"/> visto dalla cartella <paramref name="folder"/>.</summary>
        private static string Relative(string folder, string target)
        {
            var a = folder.Length == 0 ? Array.Empty<string>() : folder.Split('/');
            var b = target.Split('/');
            var common = 0;
            while (common < a.Length && common < b.Length - 1 && string.Equals(a[common], b[common], StringComparison.OrdinalIgnoreCase)) common++;
            return string.Join("/", Enumerable.Repeat("..", a.Length - common).Concat(b.Skip(common)));
        }

        private static string Norm(string p) => (p ?? "").Trim().Replace('\\', '/').Trim('/');
    }
}
