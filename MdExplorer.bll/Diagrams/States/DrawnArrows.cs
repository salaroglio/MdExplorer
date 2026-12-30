using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;
using MdExplorer.Features.Services;

namespace MdExplorer.Features.Diagrams.States
{
    /// <summary>
    /// Il controllo del traduttore, senza AI: PlantUML scrive nel suo SVG quali frecce ha disegnato e da quale riga. Devono
    /// essere quelle dell'albero: una in più o in meno è un difetto nostro, non di chi ha scritto il diagramma.
    /// </summary>
    public static class DrawnArrows
    {
        private static readonly Regex Link = new(@"<!--(?<reverse>reverse )?link (?<from>.*?) to (?<to>.*?)-->\s*<g [^>]*data-source-line=""(?<line>\d+)""", RegexOptions.Compiled);

        /// <summary>Le differenze, con la riga del diagramma. Vuoto = le stesse frecce.</summary>
        /// <exception cref="InvalidOperationException">Il disegno non elenca le frecce: non si può confrontare.</exception>
        public static IReadOnlyList<StateDiagramError> Differences(StateDiagram diagram, string svg)
        {
            var drawn = Link.Matches(svg ?? "").Select(m =>
            {
                var (from, to) = (WebUtility.HtmlDecode(m.Groups["from"].Value), WebUtility.HtmlDecode(m.Groups["to"].Value));
                return (Line: int.Parse(m.Groups["line"].Value) + 1, Arrow: m.Groups["reverse"].Success ? $"{to} → {from}" : $"{from} → {to}");
            }).ToList();
            var read = Read(diagram.Members, "").ToList();
            if (drawn.Count == 0 && read.Count > 0) throw new InvalidOperationException("the drawing does not list its arrows: made by another version of PlantUML?");

            return read.Except(drawn).Select(a => new StateDiagramError(a.Line, UiText.Say($"letta ma non disegnata: {a.Arrow}", $"read but not drawn: {a.Arrow}")))
                .Concat(drawn.Except(read).Select(a => new StateDiagramError(a.Line, UiText.Say($"disegnata ma non letta: {a.Arrow}", $"drawn but not read: {a.Arrow}"))))
                .OrderBy(e => e.Line).ToList();
        }

        private static IEnumerable<(int Line, string Arrow)> Read(IEnumerable<StateMember> members, string scope) => members.SelectMany(m => m switch
        {
            TransitionDeclaration t => new[] { (t.Line, $"{t.From.State ?? "*start*" + scope} → {t.To.State ?? "*end*" + scope}") },
            StateDeclaration { Members: { } inner } s => Read(inner, s.Id),
            _ => Enumerable.Empty<(int, string)>(),
        });
    }
}
