using System;
using System.Collections.Generic;
using System.Linq;
using MdExplorer.Features.Services;

namespace MdExplorer.Features.Diagrams.States
{
    /// <summary>Uno stato in cui una pratica può trovarsi. <see cref="IsPoint"/>: è un <c>[*]</c>, non un nome dato da chi disegna.</summary>
    public sealed record ProcessState(string Id, string Label, bool IsPoint, int Line);

    /// <param name="Declaration">La freccia disegnata: una freccia che esce da uno stato composto ne dà una per ogni stato interno.</param>
    /// <param name="Depth">Quanto è interno lo stato da cui è disegnata: a parità di evento e di persona vince la più interna.</param>
    /// <param name="Guard">null = sempre. Senza <see cref="ElseGuard"/>: è già stato sciolto.</param>
    public sealed record ProcessTransition(int Declaration, int Line, string From, string To, string Event, GuardNode Guard, string Actor, int Depth);

    /// <param name="Decimals">Per ogni dato numerico, quante cifre decimali servono a scriverne i confronti come interi.</param>
    public sealed record ProcessModel(string Start, string End, IReadOnlyList<ProcessState> States, IReadOnlyList<ProcessTransition> Transitions, IReadOnlyDictionary<string, int> Decimals,
        IReadOnlyList<ProcessRule> Rules, bool FiniteLoops, IReadOnlyList<(string, string)> DistinctRoles);

    /// <summary>Una regola con i nomi risolti sul diagramma.</summary>
    /// <param name="Written">Com'era scritta.</param>
    /// <param name="Steps">Nell'ordine della regola; per <c>arrivaSempre</c> uno solo, con tutti gli stati.</param>
    public sealed record ProcessRule(RuleNode Written, IReadOnlyList<ProcessStep> Steps, GuardNode Condition, GuardNode When);

    /// <summary>Un evento, oppure uno stato: se ne contiene altri, essere in uno di quelli.</summary>
    public sealed record ProcessStep(string Event, IReadOnlyList<string> States);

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

        private bool _inRules;
        private int _ruleLine;   // le condizioni di una regola non hanno una riga loro: vale quella della regola

        private ProcessModelBuilder() { }

        public static ProcessModelBuild Build(StateDiagram diagram, ProcessRuleSet rules = null) => new ProcessModelBuilder().Run(diagram, rules ?? ProcessRuleSet.Empty);

        /// <summary>Dal testo al processo, con gli errori di tutti e due i passaggi.</summary>
        public static ProcessModelBuild Read(string plantuml, string rules = null)
        {
            var parse = StateDiagramParser.Parse(plantuml);
            var (set, errors) = ProcessRuleParser.Parse(rules);
            return parse.IsValid && errors.Count == 0 ? Build(parse.Diagram, set) : new ProcessModelBuild(null, parse.Errors.Concat(errors).ToList());
        }

        private ProcessModelBuild Run(StateDiagram diagram, ProcessRuleSet written)
        {
            Declare(diagram.Members, _root);
            if (!_root.HasStart) Error(1, "manca l'inizio: aggiungi «[*] --> » verso il primo stato", "the start is missing: add «[*] --> » to the first state");
            if (!_root.HasEnd) Error(1, "manca la fine: aggiungi « --> [*]» dagli stati in cui il processo è concluso", "the end is missing: add « --> [*]» from the states where the process is over");

            var transitions = _arrows.SelectMany((a, i) => Transitions(a.Scope, a.Arrow, i)).ToList();
            transitions = transitions.Select(t => t with { Guard = Resolve(t, transitions) }).ToList();
            if (_errors.Count > 0) return new ProcessModelBuild(null, _errors.OrderBy(e => e.Line).ToList());
            _inRules = true;
            var rules = written.Rules.Select(r => Rule(r, transitions)).ToList();
            var distinct = written.Assumptions.OfType<DistinctRolesAssumption>().Select(a => Roles(a, transitions)).ToList();
            if (_errors.Count > 0) return new ProcessModelBuild(null, _errors.OrderBy(e => e.Line).ToList());
            return new ProcessModelBuild(new ProcessModel(_root.Start, _root.End, States(_root).ToList(), transitions, _decimals,
                rules, written.Assumptions.Any(a => a is FiniteLoopsAssumption), distinct), _errors);
        }

        private ProcessRule Rule(RuleNode rule, List<ProcessTransition> transitions)
        {
            _ruleLine = rule.Line;
            GuardNode Known(GuardNode guard)
            {
                if (guard == null) return null;
                foreach (var name in Data(guard).Where(n => !_names.ContainsKey("d:" + n)))
                    Error(rule.Line, $"il diagramma non nomina il dato «{name}»", $"the diagram does not mention the data «{name}»");
                return Names(guard);
            }
            ProcessStep StateOnly(string name) => StateStep(name) ?? Unknown(rule.Line, name, "lo stato", "state");
            ProcessStep EventOnly(string name) => EventStep(name, transitions) ?? Unknown(rule.Line, name, "l'evento", "event");
            ProcessStep Any(string name)
            {
                var (e, s) = (EventStep(name, transitions), StateStep(name));
                if (e != null && s != null) Error(rule.Line, $"«{name}» è sia un evento sia uno stato: non si capisce di quale parla la regola", $"«{name}» is both an event and a state: it is unclear which one the rule means");
                return e ?? s ?? Unknown(rule.Line, name, "né l'evento né lo stato", "event or state");
            }
            var (steps, condition) = rule switch
            {
                AlwaysReachesRule r => (new[] { new ProcessStep(null, r.States.SelectMany(s => StateOnly(s).States).Distinct().ToList()) }, null),
                CanReachRule r => (new[] { StateOnly(r.State) }, null),
                NeverWithoutRule r => (new[] { Any(r.Step), Any(r.Before) }, null),
                NeverSameRule r => (new[] { EventOnly(r.First), EventOnly(r.Second) }, null),
                OnlyIfRule r => (new[] { Any(r.Step) }, Known(r.Condition)),
                _ => throw new InvalidOperationException(rule.GetType().Name),
            };
            if (rule is NeverWithoutRule && (steps[0].Event != null ? steps[0].Event == steps[1].Event : steps[1].States != null && steps[0].States.Count > 0 && steps[0].States.SequenceEqual(steps[1].States)))
                Error(rule.Line, "la regola nomina due volte la stessa cosa: la prima volta non può essercene stata una prima", "the rule names the same thing twice: the first time there cannot have been one before");
            return new ProcessRule(rule, steps, condition, Known(rule.When));
        }

        private (string, string) Roles(DistinctRolesAssumption a, List<ProcessTransition> transitions)
        {
            _ruleLine = a.Line;
            string Role(string name)
            {
                if (_names.TryGetValue("p:" + name, out var known)) return known;
                Error(a.Line, $"nel diagramma nessuno si chiama «{name}»", $"nobody is called «{name}» in the diagram");
                return "";
            }
            var (first, second) = (Role(a.First), Role(a.Second));
            if (first != "" && first == second) Error(a.Line, "i due ruoli sono lo stesso", "the two roles are the same");
            return (first, second);
        }

        private ProcessStep Unknown(int line, string name, string it, string en)
        {
            Error(line, $"nel diagramma non c'è {it} «{name}»", $"the diagram has no {en} «{name}»");
            return new ProcessStep(null, Array.Empty<string>());
        }

        private ProcessStep EventStep(string name, List<ProcessTransition> transitions)
            => _names.TryGetValue("e:" + name, out var known) && transitions.Any(t => t.Event == known) ? new ProcessStep(known, null) : null;

        /// <summary>Per nome o per etichetta. «fine» è la fine del processo, se nessuno stato si chiama così. Due stati con lo stesso nome non si scelgono a caso: è un errore.</summary>
        private ProcessStep StateStep(string name)
        {
            var exact = _nodes.GetValueOrDefault(name);
            var called = _nodes.Values.Where(n => n == exact || (exact != null ? n.Label == name
                : n.Id.Equals(name, StringComparison.OrdinalIgnoreCase) || n.Label.Equals(name, StringComparison.OrdinalIgnoreCase))).ToList();
            if (called.Count > 1)
            {
                var ids = string.Join(", ", called.Select(n => n.Id));
                Error(0, $"«{name}» indica più stati ({ids}): non si capisce di quale parla la regola", $"«{name}» means more than one state ({ids}): it is unclear which one the rule is about");
            }
            var node = called.FirstOrDefault();
            if (node != null) return new ProcessStep(null, States(node).Select(s => s.Id).ToList());
            return name.ToLowerInvariant() is "fine" or "end" ? new ProcessStep(null, new[] { _root.End }) : null;
        }

        private static IEnumerable<string> Data(GuardNode guard) => guard switch
        {
            NumberGuard n => new[] { n.Variable }, WordGuard w => new[] { w.Variable }, FlagGuard f => new[] { f.Variable },
            NotGuard n => Data(n.Inner), AndGuard a => Data(a.Left).Concat(Data(a.Right)), OrGuard o => Data(o.Left).Concat(Data(o.Right)),
            _ => Enumerable.Empty<string>(),
        };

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
            _kinds.TryAdd(name, kind);   // vale il primo uso: chi viene dopo e non torna è quello sbagliato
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
            var error = new StateDiagramError(_inRules ? _ruleLine : line, UiText.Say(it, en), _inRules);
            if (!_errors.Contains(error)) _errors.Add(error);
        }
    }
}
