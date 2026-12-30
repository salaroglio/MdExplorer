using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Markdig;
using Markdig.Syntax;
using MdExplorer.Abstractions.Models;
using MdExplorer.Features.Commands;
using MdExplorer.Features.Services;

namespace MdExplorer.Features.Diagrams.States.Verification
{
    /// <summary>Un blocco <c>```lean-regola</c>: la regola, che cosa vuol dire, la frase del testo da cui nasce.</summary>
    /// <param name="Written">Il blocco com'è scritto: serve a ritrovarlo nella pagina.</param>
    /// <param name="Node">La regola o l'ipotesi letta; null se <paramref name="Error"/> dice che cosa non va.</param>
    public sealed record RuleBlock(int Index, int Line, string Written, string Rule, string Meaning, string Quote, AstNode Node, string Error)
    {
        public bool IsAssumption => Node is AssumptionNode;
        /// <summary>Cambia se cambia una delle due colonne: la conferma vale per ciò che la persona ha letto.</summary>
        public string Confirmation => VerificationDocument.Hash(Rule, Meaning, Quote);
    }

    /// <summary>Un diagramma con le regole che lo seguono nel documento.</summary>
    /// <param name="Model">null se il diagramma non si legge (<paramref name="Errors"/>).</param>
    /// <param name="Line">La riga in cui comincia il diagramma, nel file in cui sta.</param>
    /// <param name="Errors">Del diagramma, con la riga del file in cui sta.</param>
    /// <param name="Source">Il nome della specifica, se il diagramma sta lì (<see cref="SpecificationDiagram"/>); null = in questo documento.</param>
    public sealed record VerificationSection(int Index, string Diagram, int Line, ProcessModel Model, IReadOnlyList<StateDiagramError> Errors, IReadOnlyList<RuleBlock> Blocks, string Source = null)
    {
        /// <summary>Un messaggio con il posto a cui si riferisce.</summary>
        public string At(int line, string message) => Source == null ? UiText.Say($"riga {line}: {message}", $"line {line}: {message}") : UiText.Say($"{Source}, riga {line}: {message}", $"{Source}, line {line}: {message}");

        /// <summary>Di che cosa parla l'esito sul processo: il diagramma, come MdExplorer lo ha tradotto e la libreria che risponde.
        /// Se correggiamo il traduttore, gli esiti di prima vanno ricontrollati.</summary>
        public string DiagramPrint => VerificationDocument.Hash(ProcessToLean.Library(), Diagram,
            Model == null ? "" : ProcessToLean.Definition(Model with { Rules = Array.Empty<ProcessRule>(), FiniteLoops = false, DistinctRoles = Array.Empty<(string, string)>() }, "process"));
        /// <summary>L'esito di una regola dipende anche dalle ipotesi scritte.</summary>
        public string RulePrint(RuleBlock block) => VerificationDocument.Hash(new[] { DiagramPrint, block.Rule, Model == null || block.Node == null ? "" : ProcessToLean.Of(Model, block.Node) }
            .Concat(Blocks.Where(b => b.IsAssumption).Select(b => b.Rule).OrderBy(r => r, StringComparer.Ordinal)).ToArray());
    }

    public sealed record VerificationDocument(IReadOnlyList<VerificationSection> Sections)
    {
        public const string Fence = "lean-regola";
        private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder().UseYamlFrontMatter().Build();

        public IEnumerable<RuleBlock> Blocks => Sections.SelectMany(s => s.Blocks);

        /// <summary>Legge i file del progetto indicati da un documento, come gli altri blocchi che includono un file.</summary>
        public static Func<string, (string Text, string Error)> Reader(RequestInfo request) => path =>
        {
            var text = ExternalFileResolver.ReadInsideProject(path, request, 512_000, out _, out var error);
            return (text, error);
        };

        private sealed record Diagram(string Code, int Line, string Source = null, string Error = null);

        /// <param name="read">Il testo di una specifica, o perché non si legge (<see cref="Reader"/>).</param>
        public static VerificationDocument Parse(string markdown, Func<string, (string Text, string Error)> read = null)
        {
            var sections = new List<VerificationSection>();
            if (markdown == null || !markdown.Contains("```" + Fence, StringComparison.Ordinal) && !markdown.Contains("~~~" + Fence, StringComparison.Ordinal)) return new VerificationDocument(sections);

            Diagram diagram = null;
            var blocks = new List<(string Text, int Line)>();
            var index = 0;
            void Close()
            {
                if (blocks.Count > 0) sections.Add(Section(sections.Count, diagram, blocks, ref index));
                blocks.Clear();
            }
            foreach (var fence in Markdown.Parse(markdown, Pipeline).Descendants<FencedCodeBlock>())
            {
                var text = SpecificationDiagram.TextOf(fence);
                if (fence.Info == "plantuml") { Close(); diagram = new(text, fence.Line + 2); }
                else if (SpecificationDiagram.PathOf(fence) is { } path) { Close(); diagram = Included(path, text, fence.Line + 1, read); }
                else if (fence.Info == Fence) blocks.Add((text, fence.Line + 1));
            }
            Close();
            return new VerificationDocument(sections);
        }

        private static Diagram Included(string path, string heading, int line, Func<string, (string Text, string Error)> read)
        {
            var (text, error) = read == null ? (null, UiText.Say("la specifica non si può leggere da qui", "the specification cannot be read from here")) : read(path);
            if (text == null) return new("", line, null, error);
            var found = SpecificationDiagram.In(text, heading);
            return found.Error != null ? new("", line, null, found.Error) : new(found.Code, found.Line, path.Split('/', '\\').Last());
        }

        private static VerificationSection Section(int number, Diagram diagram, List<(string Text, int Line)> texts, ref int index)
        {
            var blocks = new List<RuleBlock>();
            foreach (var (text, line) in texts) blocks.Add(Read(index++, line, text));
            if (diagram is not { } d)
                return new VerificationSection(number, "", texts[0].Line, null, new[] { new StateDiagramError(texts[0].Line, UiText.Say("prima delle regole serve il diagramma di stato, in un blocco plantuml", "the state diagram must come before the rules, in a plantuml block")) }, blocks);

            if (d.Error != null) return new VerificationSection(number, "", d.Line, null, new[] { new StateDiagramError(d.Line, d.Error) }, blocks);

            var parse = StateDiagramParser.Parse(d.Code);
            ProcessModelBuild build = null;
            if (parse.IsValid)
            {
                build = Build(parse.Diagram, blocks);
                foreach (var e in build.Errors.Where(e => e.InRules))   // la riga di una regola è il suo numero
                {
                    var at = blocks.FindIndex(b => b.Index == e.Line);
                    blocks[at] = blocks[at] with { Node = null, Error = e.Message };
                }
                if (build.Errors.Any(e => e.InRules)) build = Build(parse.Diagram, blocks);
            }
            var errors = (build?.Errors ?? parse.Errors).Select(e => e with { Line = e.Line + d.Line - 1 }).ToList();
            return new VerificationSection(number, d.Code, d.Line, build?.Model, errors, blocks, d.Source);
        }

        private static ProcessModelBuild Build(StateDiagram diagram, IEnumerable<RuleBlock> blocks)
        {
            var nodes = blocks.Where(b => b.Node != null).Select(b => b.Node).ToList();
            return ProcessModelBuilder.Build(diagram, new ProcessRuleSet(nodes.OfType<RuleNode>().ToList(), nodes.OfType<AssumptionNode>().ToList()));
        }

        private static RuleBlock Read(int index, int line, string text)
        {
            var lines = text.Split('\n');
            var cut = Array.FindIndex(lines, l => Regex.IsMatch(l, @"^\s*-{3,}\s*$"));
            var rule = lines.Take(cut < 0 ? lines.Length : cut).Select(l => l.Trim()).Where(l => l.Length > 0).ToList();
            var words = cut < 0 ? new List<string>() : lines.Skip(cut + 1).Select(l => l.Trim()).ToList();
            string Join(IEnumerable<string> of) => string.Join(" ", of.Where(l => l.Length > 0));
            var block = new RuleBlock(index, line, text, string.Join("\n", rule), Join(words.Where(w => !w.StartsWith('>'))), Join(words.Where(w => w.StartsWith('>')).Select(w => w.TrimStart('>').Trim())), null, null);

            if (rule.Count != 1) return block with { Error = UiText.Say("in un blocco va una regola sola, su una riga; sotto «---» il suo significato", "a block holds one rule, on one line; its meaning goes below «---»") };
            var (set, errors) = ProcessRuleParser.Parse(rule[0]);
            if (errors.Count > 0) return block with { Error = errors[0].Message };
            AstNode node = set.Rules.Count == 1 ? set.Rules[0] with { Line = index } : set.Assumptions[0] with { Line = index };
            return block with { Node = node, Error = block.Meaning == "" ? UiText.Say("manca il significato, sotto «---»", "the meaning is missing, below «---»") : null };
        }

        internal static string Hash(params string[] parts)
            => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join("\u0001", parts.Select(p => Regex.Replace(p ?? "", @"[ \t]+", " ").Trim()))))).Substring(0, 16).ToLowerInvariant();
    }
}
