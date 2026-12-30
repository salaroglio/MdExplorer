using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Markdig;
using Markdig.Syntax;
using MdExplorer.Features.Services;

namespace MdExplorer.Features.Diagrams.States.Verification
{
    /// <summary>
    /// <c>```plantuml(@md, spese.md)</c>: il diagramma di stato sta nella specifica, e qui lo si mostra e lo si verifica senza
    /// copiarlo. Con più diagrammi di stato nella specifica, il corpo del blocco dice sotto quale titolo guardare.
    /// </summary>
    public static class SpecificationDiagram
    {
        public const string Directive = "md";
        private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder().UseYamlFrontMatter().Build();
        private static readonly Regex Head = new(@"^plantuml\(\s*@md\s*,\s*(?<path>[^)]+?)\s*\)$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        /// <param name="Line">La riga della specifica in cui comincia <paramref name="Code"/>.</param>
        public sealed record Found(string Code, int Line, string Error);

        /// <returns>Il file indicato dalla prima riga di un blocco; null se il blocco è un altro.</returns>
        public static string PathOf(FencedCodeBlock fence) => Head.Match($"{fence.Info} {fence.Arguments}".Trim()) is { Success: true } m ? m.Groups["path"].Value : null;

        /// <summary>Un blocco vuoto non ha nemmeno l'elenco delle righe.</summary>
        internal static string TextOf(FencedCodeBlock fence) => fence.Lines.Lines == null ? "" : string.Join("\n", fence.Lines.Lines.Take(fence.Lines.Count).Select(l => l.ToString()));

        /// <param name="heading">Il titolo sotto cui guardare; vuoto = tutta la specifica.</param>
        public static Found In(string specification, string heading)
        {
            heading = Title(heading ?? "");
            var (under, level, seen) = (heading == "", 0, heading == "");
            var diagrams = new List<Found>();
            foreach (var block in Markdown.Parse(specification ?? "", Pipeline).Descendants<LeafBlock>())
            {
                if (block is HeadingBlock h && heading != "")
                {
                    var text = specification.Substring(h.Span.Start, h.Span.Length).Split('\n')[0];
                    if (!under && Title(text) == heading) (under, level, seen) = (true, h.Level, true);
                    else if (under && h.Level <= level) under = false;
                }
                if (!under || block is not FencedCodeBlock { Info: "plantuml", Arguments: null or "" } fence) continue;
                var code = TextOf(fence);
                if (Regex.IsMatch(code, @"\[\*\]|^\s*state\s", RegexOptions.Multiline | RegexOptions.IgnoreCase)) diagrams.Add(new Found(code, fence.Line + 2, null));
            }
            if (!seen) return new(null, 0, UiText.Say($"nella specifica non c'è il titolo «{heading}»", $"the specification has no heading «{heading}»"));
            return diagrams.Count switch
            {
                1 => diagrams[0],
                0 => new(null, 0, UiText.Say("nella specifica non c'è un diagramma di stato", "the specification has no state diagram")),
                _ => new(null, 0, UiText.Say($"nella specifica ci sono {diagrams.Count} diagrammi di stato: nel corpo del blocco va il titolo del paragrafo di quello giusto", $"the specification has {diagrams.Count} state diagrams: write in the body of the block the heading of the right one")),
            };
        }

        private static string Title(string text) => Regex.Replace(Regex.Replace(text, @"^\s*#+|#+\s*$|[*_`]", ""), @"\s+", " ").Trim().ToLowerInvariant();
    }
}
