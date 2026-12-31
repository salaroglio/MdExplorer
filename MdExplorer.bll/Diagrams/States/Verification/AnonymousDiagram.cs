using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace MdExplorer.Features.Diagrams.States.Verification
{
    /// <summary>
    /// Un diagramma senza i nomi di chi l'ha scritto, per la diagnostica. Restano solo le parole di un elenco fisso, quelle della
    /// lingua dei diagrammi: ogni altra parola diventa <c>S1</c>, <c>evento1</c>, <c>dato1</c>…, e i numeri cambiano tenendo l'ordine.
    /// </summary>
    public static class AnonymousDiagram
    {
        private static readonly Regex Token = new(@"\\n|[\p{L}_][\p{L}\p{N}_]*|\p{N}+(?:[.,]\p{N}+)*", RegexOptions.Compiled);
        private static readonly HashSet<string> Language = new(StringComparer.OrdinalIgnoreCase)
        {
            "\\n", "startuml", "enduml", "state", "as", "note", "end", "endnote", "of", "on", "link", "left", "right", "top", "bottom", "up", "down", "to", "direction",
            "hide", "empty", "description", "choice", "fork", "join", "start", "history", "title", "caption", "header", "footer", "legend", "endlegend", "endtitle", "endheader", "endfooter",
            "skinparam", "scale", "style", "line", "text", "back", "dashed", "dotted", "bold", "hidden",
            "e", "o", "non", "and", "or", "not", "altrimenti", "else", "sì", "si", "vero", "yes", "true", "no", "falso", "false",
        };

        /// <param name="model">null se il diagramma non si legge: allora i nomi non si sa che cosa siano, e diventano «parola».</param>
        public static string Of(string diagram, ProcessModel model)
        {
            var kinds = new Dictionary<string, string>(StringComparer.Ordinal);
            void Know(IEnumerable<string> names, string kind) { foreach (var n in names.Where(n => !string.IsNullOrEmpty(n))) kinds.TryAdd(n, kind); }
            if (model != null)
            {
                Know(model.States.SelectMany(s => s.Id.Split('/')), "S");
                Know(model.Transitions.Select(t => t.Event), "evento");
                Know(model.Transitions.Select(t => t.Actor), "persona");
                Know(model.Decimals.Keys, "dato");
            }
            var numbers = Token.Matches(diagram).Select(m => Value(m.Value)).Where(v => v is > 0).Select(v => v.Value).Distinct().OrderBy(v => v).ToList();
            var (names, counts) = (new Dictionary<string, string>(StringComparer.Ordinal), new Dictionary<string, int>());

            return Token.Replace(diagram, m =>
            {
                var word = m.Value;
                if (Language.Contains(word)) return word;
                if (char.IsNumber(word[0])) return Number(word, numbers);
                if (names.TryGetValue(word, out var known)) return known;
                var before = diagram.Substring(0, m.Index);
                var kind = kinds.TryGetValue(word, out var k) ? k : before.LastIndexOf('[') > Math.Max(before.LastIndexOf(']'), before.LastIndexOf('\n')) ? "dato" : "parola";
                counts[kind] = counts.GetValueOrDefault(kind) + 1;
                return names[word] = kind + counts[kind];
            });
        }

        /// <summary>1.000,5 non è un numero dei diagrammi: resta la forma, spariscono le cifre.</summary>
        private static decimal? Value(string word)
            => Regex.IsMatch(word, @"^[0-9]+(?:[.,][0-9]+)?$") && decimal.TryParse(word.Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var v) ? v : null;

        private static string Number(string word, List<decimal> numbers)
        {
            if (Value(word) is not { } value) return char.IsAsciiDigit(word[0]) ? Regex.Replace(word, @"\p{N}", "1") : "1";
            var whole = value == 0 ? "0" : ((numbers.IndexOf(value) + 1) * 10).ToString(CultureInfo.InvariantCulture);
            var at = word.IndexOfAny(new[] { '.', ',' });
            return at < 0 ? whole : whole + word[at] + (value == Math.Truncate(value) ? "0" : "5") + new string('0', word.Length - at - 2);
        }

        /// <summary>La forma del Lean, senza nomi né numeri: se è la stessa, il diagramma anonimo si traduce come quello vero.</summary>
        public static string Shape(ProcessModel model)
            => model == null ? null : Regex.Replace(Regex.Replace(ProcessToLean.Definition(model with { Rules = Array.Empty<ProcessRule>(), DistinctRoles = Array.Empty<(string, string)>() }, "process"), @"""(?:[^""\\]|\\.)*""", m => m.Value.StartsWith("\"/", StringComparison.Ordinal) ? m.Value : "\"\""), @"\(-?\d+\)", "(0)");
    }
}
