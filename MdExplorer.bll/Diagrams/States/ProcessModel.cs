using System;
using System.Collections.Generic;
using System.Linq;
using MdExplorer.Features.Services;

namespace MdExplorer.Features.Diagrams.States
{
    /// <summary>Uno stato in cui una pratica può trovarsi. <see cref="IsPoint"/>: è un <c>[*]</c>, non un nome dato da chi disegna.</summary>
    public sealed record ProcessState(string Id, string Label, bool IsPoint, int Line);

    /// <param name="Declaration">La freccia disegnata: una freccia che esce da uno stato composto ne dà una per ogni stato interno.</param>
    /// <param name="Depth">Quanto è interno lo stato da cui è disegnata: a parità di evento vince la più interna.</param>
    /// <param name="Guard">null = sempre. Senza <see cref="ElseGuard"/>: è già stato sciolto.</param>
    public sealed record ProcessTransition(int Declaration, int Line, string From, string To, string Event, GuardNode Guard, string Actor, int Depth);

    /// <param name="Decimals">Per ogni dato numerico, quante cifre decimali servono a scriverne i confronti come interi.</param>
    public sealed record ProcessModel(string Start, string End, IReadOnlyList<ProcessState> States, IReadOnlyList<ProcessTransition> Transitions, IReadOnlyDictionary<string, int> Decimals);

    public sealed record ProcessModelBuild(ProcessModel Model, IReadOnlyList<StateDiagramError> Errors)
    {
        public bool IsValid => Errors.Count == 0;
    }

    /// <summary>
    /// Dall'albero al processo: gli stati composti si sciolgono, <c>[*]</c> diventa un inizio o una fine, «altrimenti» diventa
    /// la condizione che vuol dire. Maiuscole e minuscole non contano nei nomi di eventi, dati e persone.
    /// </summary>
    public sealed class ProcessModelBuilder
    {
        private sealed class Node
        {
            public string Id, Label; public Node Parent; public int Line; public bool Composite, HasStart, HasEnd;
            public List<Node> Children = new();
            public int Depth => Parent == null ? 0 : Parent.Depth + 1;
            public string Start => Id + "/start";
            public string End => Id + "/end";
        }

        private readonly List<StateDiagramError> _errors = new();
        private readonly Dictionary<string, Node> _nodes = new(StringComparer.Ordinal);
        private readonly List<(Node Scope, TransitionDeclaration Arrow)> _arrows = new();
        private readonly Dictionary<string, string> _names = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, Type> _kinds = new(StringComparer.Ordinal);
        private readonly Dictionary<string, int> _decimals = new(StringComparer.Ordinal);
        private readonly Node _root = new() { Id = "", Composite = true, Line = 1 };

        private ProcessModelBuilder() { }

        public static ProcessModelBuild Build(StateDiagram diagram) => new ProcessModelBuilder().Run(diagram);

        /// <summary>Dal testo al processo, con gli errori di tutti e due i passaggi.</summary>
        public static ProcessModelBuild Read(string plantuml)
        {
            var parse = StateDiagramParser.Parse(plantuml);
            return parse.IsValid ? Build(parse.Diagram) : new ProcessModelBuild(null, parse.Errors);
        }

        private ProcessModelBuild Run(StateDiagram diagram)
        {
            Declare(diagram.Members, _root);
            if (!_root.HasStart) Error(1, "manca l'inizio: aggiungi «[*] --> » verso il primo stato", "the start is missing: add «[*] --> » to the first state");
            if (!_root.HasEnd) Error(1, "manca la fine: aggiungi « --> [*]» dagli stati in cui il processo è concluso", "the end is missing: add « --> [*]» from the states where the process is over");

            var transitions = _arrows.SelectMany((a, i) => Transitions(a.Scope, a.Arrow, i)).ToList();
            transitions = transitions.Select(t => t with { Guard = Resolve(t, transitions) }).ToList();
            if (_errors.Count > 0) return new ProcessModelBuild(null, _errors.OrderBy(e => e.Line).ToList());
            return new ProcessModelBuild(new ProcessModel(_root.Start, _root.End, States(_root).ToList(), transitions, _decimals), _errors);
        }

        private void Declare(IEnumerable<StateMember> members, Node scope)
        {
            foreach (var member in members)
                switch (member)
                {
                    case StateDeclaration s:
                        var node = Mention(s.Id, scope, s.Line);
                        node.Label = s.Label ?? node.Label;
                        if (s.Members == null) break;
                        if (node.Parent != scope)
                            Error(s.Line, $"lo stato «{s.Id}» è già nominato in un altro punto (riga {node.Line}): aprilo prima di usarlo", $"state «{s.Id}» is already named elsewhere (line {node.Line}): open it before using it");
                        node.Composite |= s.Members.Count > 0;   // con le graffe vuote è uno stato come gli altri
                        Declare(s.Members, node);
                        break;
                    case TransitionDeclaration t:
                        if (t.From.IsPoint) scope.HasStart = true; else Mention(t.From.State, scope, t.Line);
                        if (t.To.IsPoint) scope.HasEnd = true; else Mention(t.To.State, scope, t.Line);
                        _arrows.Add((scope, t));
                        break;
                    default: throw new InvalidOperationException(member.GetType().Name);
                }
        }

        private Node Mention(string id, Node scope, int line)
        {
            if (_nodes.TryGetValue(id, out var node)) return node;
            node = _nodes[id] = new Node { Id = id, Label = id, Parent = scope, Line = line };
            scope.Children.Add(node);
            return node;
        }

        private static IEnumerable<ProcessState> States(Node node)
        {
            if (!node.Composite) return new[] { new ProcessState(node.Id, node.Label, false, node.Line) };
            var of = node.Parent == null ? "" : UiText.Say($" di «{node.Label}»", $" of «{node.Label}»");
            return new[] { (node.HasStart, node.Start, UiText.Say("l'inizio", "the start") + of), (node.HasEnd, node.End, UiText.Say("la fine", "the end") + of) }
                .Where(p => p.Item1).Select(p => new ProcessState(p.Item2, p.Item3, true, node.Line)).Concat(node.Children.SelectMany(States));
        }

        private IEnumerable<ProcessTransition> Transitions(Node scope, TransitionDeclaration arrow, int index)
        {
            var from = arrow.From.IsPoint ? null : _nodes[arrow.From.State];
            var to = arrow.To.IsPoint ? null : _nodes[arrow.To.State];
            var (name, actor) = (Name("e:", arrow.Label.Event), Name("p:", arrow.Label.Actor));
            if (from == null && name != "")
                Error(arrow.Line, "la freccia che esce da [*] non può avere un evento: il processo è appena iniziato", "the arrow leaving [*] cannot have an event: the process has just started");
            if (to is { Composite: true, HasStart: false })
                Error(arrow.Line, $"«{to.Label}» contiene altri stati ma non dice da quale si comincia: aggiungi «[*] --> » al suo interno", $"«{to.Label}» contains other states but does not say where to begin: add «[*] --> » inside it");
            if (from is { Composite: true, HasEnd: false } && name == "")
                Error(arrow.Line, $"non si capisce quando si esce da «{from.Label}»: dai un evento alla freccia, o aggiungi « --> [*]» al suo interno", $"it is unclear when «{from.Label}» is left: give the arrow an event, or add « --> [*]» inside it");

            var target = to == null ? scope.End : to.Composite ? to.Start : to.Id;
            var guard = arrow.Label.Guard == null ? null : Names(arrow.Label.Guard);
            var sources = from == null ? new[] { scope.Start }
                : !from.Composite ? new[] { from.Id }
                : name == "" ? new[] { from.End }                                        // esce quando la parte interna è finita
                : States(from).Select(s => s.Id).Where(id => !id.EndsWith("/start", StringComparison.Ordinal)).ToArray();   // in qualunque momento
            return sources.Select(s => new ProcessTransition(index, arrow.Line, s, target, name, guard, actor, (from ?? scope).Depth));
        }

        /// <summary>La prima grafia vale per tutte: «Approva» e «approva» sono lo stesso evento.</summary>
        private string Name(string family, string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            if (!_names.TryGetValue(family + text, out var name)) _names[family + text] = name = text;
            return name;
        }

        private GuardNode Names(GuardNode guard)
        {
            switch (guard)
            {
                case NumberGuard n:
                    n = n with { Variable = Variable(n.Variable, typeof(NumberGuard), n.Line) };
                    var decimals = n.Value.ToString("0.############################", System.Globalization.CultureInfo.InvariantCulture).SkipWhile(c => c != '.').Skip(1).Count();
                    _decimals[n.Variable] = Math.Max(decimals, _decimals.GetValueOrDefault(n.Variable));
                    return n;
                case WordGuard w:
                    var name = Variable(w.Variable, typeof(WordGuard), w.Line);
                    return w with { Variable = name, Value = Name("v:" + name + "=", w.Value) };
                case FlagGuard f: return f with { Variable = Variable(f.Variable, typeof(FlagGuard), f.Line) };
                case NotGuard n: return n with { Inner = Names(n.Inner) };
                case AndGuard a: return a with { Left = Names(a.Left), Right = Names(a.Right) };
                case OrGuard o: return o with { Left = Names(o.Left), Right = Names(o.Right) };
                case ElseGuard e: return e;
                default: throw new InvalidOperationException(guard.GetType().Name);
            }
        }

        private string Variable(string text, Type kind, int line)
        {
            var name = Name("d:", text);
            if (_kinds.TryGetValue(name, out var before) && before != kind)
                Error(line, $"«{name}» qui è confrontato in un modo e altrove in un altro: deve essere sempre un numero, sempre un valore o sempre sì/no", $"«{name}» is compared one way here and another way elsewhere: it must always be a number, always a value or always yes/no");
            _kinds[name] = kind;
            return name;
        }

        private GuardNode Resolve(ProcessTransition t, List<ProcessTransition> all)
        {
            if (t.Guard is not ElseGuard) return t.Guard;
            // Le frecce di un'altra persona non contano: «altrimenti» parla di ciò che può fare chi ce l'ha scritto.
            var others = all.Where(o => o.From == t.From && o.Event == t.Event && o.Depth == t.Depth && o.Declaration != t.Declaration
                && (o.Actor == t.Actor || o.Actor == "" || t.Actor == "")).ToList();
            if (others.Count == 0 || others.Any(o => o.Guard is null or ElseGuard))
            {
                Error(t.Line, "«altrimenti» vuole almeno un'altra freccia con lo stesso evento, e tutte le altre con una condizione", "«else» needs at least another arrow with the same event, and all the others with a condition");
                return null;
            }
            return new NotGuard(t.Line, others.Select(o => o.Guard).Aggregate((a, b) => new OrGuard(t.Line, a, b)));
        }

        private void Error(int line, string it, string en)
        {
            var error = new StateDiagramError(line, UiText.Say(it, en));
            if (!_errors.Contains(error)) _errors.Add(error);
        }
    }
}
