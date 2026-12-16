using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using MdExplorer.Features.Services;

namespace MdExplorer.Features.Agents.Workflow.Scheduler
{
    /// <summary>
    /// Il nome proposto per il ramo di un giro (16/12/2026): <c>workflow/&lt;nome-del-workflow&gt;/&lt;ultimo pezzo&gt;</c>.
    /// L'ultima parte è la data dell'avvio, oppure i pezzi che il workflow dichiara in <c>"branch": { "from": [ … ] }</c>:
    /// variabili iniziali di testo e <c>@date</c>, uniti da «-». Chi avvia può cambiare il nome nella finestra di avvio.
    /// </summary>
    public static class RoundBranchName
    {
        public const string Prefix = "workflow/";
        private const int MaxPiece = 60;

        /// <summary>Un pezzo di nome: minuscole, cifre e trattini; le lettere accentate perdono l'accento.</summary>
        public static string Slug(string text)
        {
            var plain = new string((text ?? "").Normalize(NormalizationForm.FormD)
                .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).ToArray());
            var slug = Regex.Replace(plain.ToLowerInvariant(), "[^a-z0-9]+", "-").Trim('-');
            return slug.Length <= MaxPiece ? slug : slug[..MaxPiece].Trim('-');
        }

        /// <summary>Il nome del workflow nel ramo: il nome del suo file, senza <c>.workflow.json</c>.</summary>
        public static string WorkflowSlug(string workflowPath)
        {
            var name = Path.GetFileName(workflowPath ?? "");
            name = name.EndsWith(WorkflowFile.Extension, StringComparison.OrdinalIgnoreCase) ? name[..^WorkflowFile.Extension.Length] : Path.GetFileNameWithoutExtension(name);
            var slug = Slug(name);
            return slug.Length == 0 ? "giro" : slug;
        }

        /// <summary>La parte fissa del nome: <c>workflow/&lt;nome-del-workflow&gt;/</c>.</summary>
        public static string Base(string workflowPath) => Prefix + WorkflowSlug(workflowPath) + "/";

        /// <summary>
        /// L'ultima parte proposta: i pezzi uniti da «-» (il valore di ogni variabile, <c>@date</c> = la data); senza pezzi, la
        /// data. Throws <see cref="InvalidOperationException"/> se una variabile non ha un valore che diventi un pezzo di nome.
        /// </summary>
        public static string Last(IReadOnlyList<string> pieces, IReadOnlyDictionary<string, string> values, DateTime when)
        {
            var date = when.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            if (pieces == null || pieces.Count == 0) return date;
            var parts = new List<string>();
            foreach (var piece in pieces)
            {
                if (piece == WorkflowParser.RoundBranchDate) { parts.Add(date); continue; }
                var value = values != null && values.TryGetValue(piece, out var v) ? v : null;
                var slug = Slug(value);
                if (slug.Length == 0)
                    throw new InvalidOperationException(UiText.Say(
                        $"Il nome del ramo del giro prende un pezzo da {{{piece}}}, ma il suo valore («{value}») non ha lettere né cifre: scrivi un valore, oppure il nome del ramo a mano.",
                        $"The round branch name takes a piece from {{{piece}}}, but its value («{value}») has no letters or digits: write a value, or the branch name by hand."));
                parts.Add(slug);
            }
            return string.Join("-", parts);
        }

        /// <summary>Il nome proposto: <c>workflow/&lt;workflow&gt;/&lt;ultima parte&gt;</c>.</summary>
        public static string Propose(string workflowPath, IReadOnlyList<string> pieces, IReadOnlyDictionary<string, string> values, DateTime when)
            => Base(workflowPath) + Last(pieces, values, when);
    }
}
