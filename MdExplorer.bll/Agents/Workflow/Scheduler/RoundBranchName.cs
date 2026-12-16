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
    /// L'ultimo pezzo è la data dell'avvio, oppure il valore della variabile iniziale che il workflow dichiara in
    /// <c>"branch": { "from": "&lt;variabile&gt;" }</c>. Chi avvia lo può cambiare nella finestra di avvio.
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
        /// Il nome proposto. Throws <see cref="InvalidOperationException"/> se la variabile collegata non ha un valore che
        /// diventi un pezzo di nome.
        /// </summary>
        public static string Propose(string workflowPath, string branchFrom, IReadOnlyDictionary<string, string> values, DateTime when)
        {
            if (string.IsNullOrWhiteSpace(branchFrom)) return Base(workflowPath) + when.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            var value = values != null && values.TryGetValue(branchFrom, out var v) ? v : null;
            var piece = Slug(value);
            if (piece.Length == 0)
                throw new InvalidOperationException(UiText.Say(
                    $"Il nome del ramo del giro prende l'ultimo pezzo da {{{branchFrom}}}, ma il suo valore («{value}») non ha lettere né cifre: scrivi un valore, oppure il nome del ramo a mano.",
                    $"The round branch name takes its last piece from {{{branchFrom}}}, but its value («{value}») has no letters or digits: write a value, or the branch name by hand."));
            return Base(workflowPath) + piece;
        }
    }
}
