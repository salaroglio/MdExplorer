using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using MdExplorer.Features.Diagrams.States;
using MdExplorer.Features.Diagrams.States.Verification;

namespace MdExplorer.Services.Verification
{
    /// <summary>
    /// Dove il Lean ricavato da un diagramma non sembra dire quello che dice il disegno. Il registro parte con «Invia
    /// diagnostica» e serve a correggere il traduttore: ci va il diagramma anonimo (<see cref="AnonymousDiagram"/>), mai il testo
    /// di una persona o dell'AI.
    /// </summary>
    public sealed class TranslatorDoubts
    {
        public const string FileName = "verifica-traduttore.jsonl";
        /// <summary>Che cosa non torna: un elenco chiuso, così non può passare testo libero.</summary>
        public static readonly IReadOnlyList<string> Kinds = new[] { "arrow", "condition", "otherwise", "person", "event", "composite", "start-end" };
        private const int Most = 200;
        private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, DefaultIgnoreCondition = JsonIgnoreCondition.Never };

        private readonly string _path;
        private readonly object _gate = new();
        public TranslatorDoubts(string directory) => _path = directory == null ? null : Path.Combine(directory, FileName);

        /// <param name="By"><c>mdexplorer</c> = confronto con il disegno, certo; <c>markagent</c> = un sospetto.</param>
        /// <param name="Line">Dentro il diagramma, da 1.</param>
        /// <param name="Same">Il diagramma anonimo si traduce nella stessa forma: basta quello per rivedere il difetto.</param>
        public sealed record Doubt(string By, string Kind, int Line, string Diagram, string Lean, bool Same, string Version);

        /// <returns>false se c'era già.</returns>
        public bool Add(string by, string kind, string diagram, int line)
        {
            if (!Kinds.Contains(kind)) throw new ArgumentException(string.Join(", ", Kinds), nameof(kind));
            var model = Model(diagram);
            var text = AnonymousDiagram.Of(diagram, model);
            var again = Model(text);
            var row = JsonSerializer.Serialize(new Doubt(by, kind, line, text, again == null ? null : ProcessToLean.Definition(again, "process"),
                AnonymousDiagram.Shape(model) == AnonymousDiagram.Shape(again), typeof(TranslatorDoubts).Assembly.GetName().Version?.ToString()), Json);
            if (_path == null) return false;
            lock (_gate)
            {
                var rows = File.Exists(_path) ? File.ReadAllLines(_path).ToList() : new List<string>();
                if (rows.Contains(row)) return false;
                rows.Add(row);
                File.WriteAllLines(_path, rows.Skip(Math.Max(0, rows.Count - Most)), new UTF8Encoding(false));
                return true;
            }
        }

        private static ProcessModel Model(string diagram)
        {
            var parse = StateDiagramParser.Parse(diagram);
            return parse.IsValid ? ProcessModelBuilder.Build(parse.Diagram, ProcessRuleSet.Empty).Model : null;
        }
    }
}
