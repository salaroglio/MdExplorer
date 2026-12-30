using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace MdExplorer.Features.Diagrams.States.Verification
{
    /// <summary>
    /// Esiti e conferme di un documento di verifica, in un file accanto (<c>spese.verifica.json</c>) che va in git: il
    /// documento lo scrivono le persone, questo MdExplorer. Ogni voce è legata all'impronta di ciò di cui parla, quindi un
    /// esito vecchio non passa mai per attuale.
    /// </summary>
    public sealed class VerificationRecord
    {
        public sealed record Problem(bool Question, int Line, string Message, string Path);
        /// <param name="Reason">Perché non è stato provato; null = provato.</param>
        public sealed record Process(DateTime At, string Reason, List<Problem> Problems);
        public sealed record Outcome(string Rule, RuleVerdict Verdict, string Message, string Path, DateTime At);
        public sealed record Confirmation(string Rule, string By, DateTime At);

        public int Version { get; set; } = 1;
        public SortedDictionary<string, Process> Processes { get; set; } = new(StringComparer.Ordinal);
        public SortedDictionary<string, Outcome> Outcomes { get; set; } = new(StringComparer.Ordinal);
        public SortedDictionary<string, Confirmation> Confirmations { get; set; } = new(StringComparer.Ordinal);

        private static readonly JsonSerializerOptions Json = new()
        {
            WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
        };

        /// <summary>Ogni documento ha il suo: <c>spese.md</c> con delle regole usa <c>spese.md.verifica.json</c>, non quello di <c>spese.verifica.md</c>.</summary>
        public static string PathFor(string document)
            => document.EndsWith(".verifica.md", StringComparison.OrdinalIgnoreCase) ? document[..^3] + ".json" : document + ".verifica.json";

        /// <exception cref="InvalidDataException">Il file c'è ma non si legge, per esempio per un conflitto di git.</exception>
        public static VerificationRecord Load(string document)
        {
            var path = PathFor(document);
            if (!File.Exists(path)) return new VerificationRecord();
            try { return JsonSerializer.Deserialize<VerificationRecord>(File.ReadAllText(path), Json) ?? throw new JsonException("null"); }
            catch (JsonException ex) { throw new InvalidDataException($"{System.IO.Path.GetFileName(path)}: {ex.Message}", ex); }
        }

        public void Save(string document) => File.WriteAllText(PathFor(document), JsonSerializer.Serialize(this, Json).Replace("\r\n", "\n") + "\n", new UTF8Encoding(false));

        /// <summary>Toglie ciò che non riguarda più il documento. Una conferma resta finché la sua regola c'è: serve a dire «va riconfermata».</summary>
        public void Prune(VerificationDocument document)
        {
            void Keep<T>(SortedDictionary<string, T> of, Func<string, T, bool> keep) { foreach (var k in of.Where(p => !keep(p.Key, p.Value)).Select(p => p.Key).ToList()) of.Remove(k); }
            var rules = document.Blocks.Select(b => b.Rule).ToHashSet();
            var prints = document.Sections.SelectMany(s => s.Blocks.Select(s.RulePrint)).ToHashSet();
            Keep(Processes, (k, _) => document.Sections.Any(s => s.DiagramPrint == k));
            Keep(Outcomes, (k, _) => prints.Contains(k));
            Keep(Confirmations, (_, c) => rules.Contains(c.Rule));
        }
    }
}
