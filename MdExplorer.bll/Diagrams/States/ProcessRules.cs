using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using MdExplorer.Features.Services;

namespace MdExplorer.Features.Diagrams.States
{
    // Le regole prese dal testo di una specifica, come albero: ciò che è scritto, con la sua riga. Una regola per riga.

    /// <param name="When">null = in ogni caso; altrimenti la regola parla solo delle pratiche che la rispettano.</param>
    public abstract record RuleNode(int Line, GuardNode When) : AstNode(Line);
    /// <summary><c>arrivaSempre A B</c>: ogni percorso passa da A o da B.</summary>
    public sealed record AlwaysReachesRule(int Line, IReadOnlyList<string> States, GuardNode When) : RuleNode(Line, When);
    /// <summary><c>puoArrivare A</c>: almeno un percorso ci arriva.</summary>
    public sealed record CanReachRule(int Line, string State, GuardNode When) : RuleNode(Line, When);
    /// <summary><c>maiSenzaPrima X Y</c>: X non succede se prima non è successo Y. Eventi o stati.</summary>
    public sealed record NeverWithoutRule(int Line, string Step, string Before, GuardNode When) : RuleNode(Line, When);
    /// <summary><c>maiStesso X Y</c>: chi fa X non può fare Y sulla stessa pratica.</summary>
    public sealed record NeverSameRule(int Line, string First, string Second, GuardNode When) : RuleNode(Line, When);
    /// <summary><c>soloSe X [condizione]</c>: X succede solo quando la condizione è vera.</summary>
    public sealed record OnlyIfRule(int Line, string Step, GuardNode Condition, GuardNode When) : RuleNode(Line, When);

    public abstract record AssumptionNode(int Line) : AstNode(Line);
    /// <summary><c>ipotesi giriFiniti</c>: da un giro prima o poi si esce, se un'uscita c'è.</summary>
    public sealed record FiniteLoopsAssumption(int Line) : AssumptionNode(Line);
    /// <summary><c>ipotesi ruoliDistinti A B</c>: nessuno ha tutti e due i ruoli.</summary>
    public sealed record DistinctRolesAssumption(int Line, string First, string Second) : AssumptionNode(Line);

    public sealed record ProcessRuleSet(IReadOnlyList<RuleNode> Rules, IReadOnlyList<AssumptionNode> Assumptions)
    {
        public static readonly ProcessRuleSet Empty = new(Array.Empty<RuleNode>(), Array.Empty<AssumptionNode>());
    }

    public static class ProcessRuleParser
    {
        private static readonly Regex Shape = new(@"^(?<names>[^\[\]]*?)(?:\[(?<guard>[^\[\]]*)\])?\s*(?:\b(?:quando|when)\s*\[(?<when>[^\[\]]*)\])?$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex Name = new(@"\G\s*(?:""(?<n>[^""]+)""|«(?<n>[^»]+)»|(?<n>[\p{L}_][\p{L}\p{N}_]*))", RegexOptions.Compiled);

        public static (ProcessRuleSet Rules, IReadOnlyList<StateDiagramError> Errors) Parse(string text)
        {
            var (rules, assumptions, errors) = (new List<RuleNode>(), new List<AssumptionNode>(), new List<StateDiagramError>());
            var lines = (text ?? "").Replace("\r\n", "\n").Split('\n');
            for (var i = 0; i < lines.Length; i++)
            {
                if (lines[i].Trim().Length == 0) continue;
                try
                {
                    var node = One(lines[i].Trim(), i + 1);
                    if (node is RuleNode rule) rules.Add(rule); else assumptions.Add((AssumptionNode)node);
                }
                catch (FormatException ex) { errors.Add(new StateDiagramError(i + 1, ex.Message, InRules: true)); }
            }
            return (new ProcessRuleSet(rules, assumptions), errors);
        }

        private static AstNode One(string text, int line)
        {
            var m = Shape.Match(text);
            if (!m.Success) throw Unclear(text);
            var names = Names(m.Groups["names"].Value, text);
            var condition = m.Groups["guard"].Success ? Guard(m.Groups["guard"].Value, line) : null;
            var when = m.Groups["when"].Success ? Guard(m.Groups["when"].Value, line) : null;
            var word = names.Count == 0 ? "" : names[0].ToLowerInvariant();
            var rest = names.Skip(1).ToList();

            if (word is "ipotesi" or "assume")
            {
                var kind = rest.Count == 0 ? "" : rest[0].ToLowerInvariant();
                if (condition != null || when != null) throw Unclear(text);
                if (kind is "girifiniti" or "finiteloops" && rest.Count == 1) return new FiniteLoopsAssumption(line);
                if (kind is "ruolidistinti" or "distinctroles" && rest.Count == 3) return new DistinctRolesAssumption(line, rest[1], rest[2]);
                throw Unclear(text);
            }
            if (condition != null && word is not ("solose" or "onlyif")) throw new FormatException(UiText.Say("per dire in quali casi vale la regola scrivi «quando [condizione]»", "to say in which cases the rule applies write «when [condition]»"));
            return (word, rest.Count) switch
            {
                ("arrivasempre" or "alwaysreaches", >= 1) => new AlwaysReachesRule(line, rest, when),
                ("puoarrivare" or "puòarrivare" or "canreach", 1) => new CanReachRule(line, rest[0], when),
                ("maisenzaprima" or "neverwithoutprior", 2) => new NeverWithoutRule(line, rest[0], rest[1], when),
                ("maistesso" or "neversame", 2) => new NeverSameRule(line, rest[0], rest[1], when),
                ("solose" or "onlyif", 1) when condition != null => new OnlyIfRule(line, rest[0], condition, when),
                _ => throw Unclear(text),
            };
        }

        private static List<string> Names(string text, string whole)
        {
            var names = new List<string>();
            for (var at = 0; text.Substring(at).Trim().Length > 0;)
            {
                var m = Name.Match(text, at);
                if (!m.Success) throw Unclear(whole);
                names.Add(m.Groups["n"].Value.Trim());
                at = m.Index + m.Length;
            }
            return names;
        }

        private static GuardNode Guard(string text, int line)
        {
            var guard = GuardParser.Parse(text, line);
            return guard is ElseGuard ? throw new FormatException(UiText.Say("«altrimenti» vale solo nelle frecce", "«else» is only for arrows")) : guard;
        }

        private static FormatException Unclear(string text) => new(UiText.Say(
            $"regola non capita: «{text}». Le regole sono: arrivaSempre A B, puoArrivare A, maiSenzaPrima X Y, maiStesso X Y, soloSe X [condizione]; le ipotesi: ipotesi giriFiniti, ipotesi ruoliDistinti A B. Un nome con spazi va fra virgolette",
            $"rule not understood: «{text}». The rules are: alwaysReaches A B, canReach A, neverWithoutPrior X Y, neverSame X Y, onlyIf X [condition]; the assumptions: assume finiteLoops, assume distinctRoles A B. A name with spaces goes in quotes"));
    }

    /// <summary>Che cosa dice una regola, in una frase fissa: è il significato che MdExplorer le dà, senza AI.</summary>
    public static class ProcessRuleText
    {
        public static string Of(AstNode node) => node switch
        {
            AlwaysReachesRule r => When(r) + UiText.Say($"ogni pratica arriva a {List(r.States, "o")}", $"every case reaches {List(r.States, "or")}"),
            CanReachRule r => When(r) + UiText.Say($"almeno una pratica può arrivare a «{r.State}»", $"at least one case can reach «{r.State}»"),
            NeverWithoutRule r => When(r) + UiText.Say($"«{r.Step}» non succede mai se prima non c'è stato «{r.Before}»", $"«{r.Step}» never happens unless «{r.Before}» happened before"),
            NeverSameRule r => When(r) + UiText.Say($"chi fa «{r.First}» non può fare «{r.Second}» sulla stessa pratica", $"who does «{r.First}» cannot do «{r.Second}» on the same case"),
            OnlyIfRule r => When(r) + UiText.Say($"«{r.Step}» succede solo se {Guard(r.Condition)}", $"«{r.Step}» happens only if {Guard(r.Condition)}"),
            FiniteLoopsAssumption => UiText.Say("si dà per certo che da un giro prima o poi si esce", "it is taken for granted that a loop is left sooner or later"),
            DistinctRolesAssumption a => UiText.Say($"si dà per certo che nessuno è insieme «{a.First}» e «{a.Second}»", $"it is taken for granted that nobody is both «{a.First}» and «{a.Second}»"),
            _ => throw new InvalidOperationException(node.GetType().Name),
        };

        private static string When(RuleNode r) => r.When == null ? "" : UiText.Say($"quando {Guard(r.When)}, ", $"when {Guard(r.When)}, ");
        private static string List(IReadOnlyList<string> names, string or) => string.Join(", ", names.SkipLast(1).Select(n => $"«{n}»")) + (names.Count > 1 ? $" {or} " : "") + $"«{names[^1]}»";

        public static string Guard(GuardNode guard) => guard switch
        {
            NumberGuard n => $"{n.Variable} {Operator(n.Operator)} {n.Value.ToString("0.############################", System.Globalization.CultureInfo.CurrentCulture)}",
            WordGuard w => $"{w.Variable} = {w.Value}",
            FlagGuard f => f.Variable,
            NotGuard { Inner: WordGuard w } => $"{w.Variable} ≠ {w.Value}",
            NotGuard n => UiText.Say("non ", "not ") + Inside(n.Inner),
            AndGuard a => Inside(a.Left) + UiText.Say(" e ", " and ") + Inside(a.Right),
            OrGuard o => Inside(o.Left) + UiText.Say(" o ", " or ") + Inside(o.Right),
            _ => throw new InvalidOperationException(guard.GetType().Name),
        };
        private static string Inside(GuardNode guard) => guard is AndGuard or OrGuard ? $"({Guard(guard)})" : Guard(guard);
        private static string Operator(GuardOperator op) => op switch
        {
            GuardOperator.Less => "<", GuardOperator.LessOrEqual => "≤", GuardOperator.Equal => "=",
            GuardOperator.NotEqual => "≠", GuardOperator.GreaterOrEqual => "≥", _ => ">",
        };
    }
}
