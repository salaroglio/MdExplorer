using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using MdExplorer.Features.Services;

namespace MdExplorer.Features.Diagrams.States
{
    public enum ProcessProblemKind { DeadEnd, Loop, Gap, Overlap, Again, Unreached, NeverTaken, Missing }

    /// <param name="IsQuestion">Potrebbe essere voluto: lo sa una persona.</param>
    /// <param name="Path">Come ci si arriva, dall'inizio; vuoto se non serve.</param>
    public sealed record ProcessProblem(ProcessProblemKind Kind, bool IsQuestion, int Line, string Message, string Path);

    /// <param name="Checked">Falso = non provato («non so»), e <see cref="Reason"/> dice perché: non vale come «tutto a posto».</param>
    public sealed record ProcessVerdict(bool Checked, string Reason, IReadOnlyList<ProcessProblem> Problems, IReadOnlyList<RuleOutcome> Rules);

    /// <summary><c>Empty</c>: ciò di cui parla la regola non succede mai, quindi essere vera non dice niente.</summary>
    public enum RuleVerdict { True, Violated, Empty }

    /// <param name="Message">Perché; vuoto se è vera.</param>
    public sealed record RuleOutcome(RuleNode Rule, RuleVerdict Verdict, string Message, string Path);

    /// <summary>Le righe di <c>report</c> (<c>MdeProcess.lean</c>) dette alla persona.</summary>
    public static class ProcessProblems
    {
        /// <exception cref="InvalidOperationException">Il risultato non è completo o non si capisce: non vale come «tutto a posto».</exception>
        public static ProcessVerdict Read(ProcessModel model, IEnumerable<string> output)
        {
            var lines = output.Select(l => l.TrimEnd('\r', '\n')).Where(l => l.Length > 0).ToList();
            if (lines.LastOrDefault() != "end") throw new InvalidOperationException("Lean gave no complete result: " + string.Join(" | ", lines.Take(5)));
            var problems = lines.SkipLast(1).Select(l => l.Split('\t')).ToList();
            if (problems.FirstOrDefault(p => p[0] == "tooMany") is { } many)
                return new ProcessVerdict(false, UiText.Say($"i casi da provare sono troppi ({many[1]}, su {model.States.Count} stati): dividi il processo, o togli qualche condizione",
                    $"there are too many cases to try ({many[1]}, over {model.States.Count} states): split the process, or remove some conditions"), Array.Empty<ProcessProblem>(), Array.Empty<RuleOutcome>());
            var rules = problems.Where(p => p[0] == "rule").Select(p => Rule(model, p)).ToList();
            if (!rules.Select(r => r.Rule).SequenceEqual(model.Rules.Select(r => r.Written))) throw new InvalidOperationException("Lean did not answer every rule.");
            problems.RemoveAll(p => p[0] == "rule");
            // Lo stesso giro, visto in casi diversi, può contenere più o meno stati: si dice una volta, il più largo.
            var rings = problems.Where(p => p[0] == "again" && p.Length > 1).Select(p => p[1].Split(',').ToHashSet()).ToList();
            problems.RemoveAll(p => p[0] == "again" && p.Length > 1 && rings.Any(r => r.IsProperSupersetOf(p[1].Split(','))));
            return new ProcessVerdict(true, null, problems.Select(p => One(model, p)).Where(p => p != null)
                .Distinct().OrderBy(p => p.IsQuestion).ThenBy(p => p.Line).ToList(), rules);
        }

        private static RuleOutcome Rule(ProcessModel m, string[] p)
        {
            if (p.Length != 6) throw new InvalidOperationException("Lean gave an unknown line: " + string.Join(" ", p));
            var rule = m.Rules[int.Parse(p[1], CultureInfo.InvariantCulture)].Written;
            var (detail, when, path) = (p[3].Split('\x1f'), Case(m, p[4]), Path(m, p[5]));
            if (p[2] == "holds") return new RuleOutcome(rule, RuleVerdict.True, "", path);
            if (p[2] == "empty") return new RuleOutcome(rule, RuleVerdict.Empty, UiText.Say("ciò di cui parla non succede mai: la regola non dice niente", "what it talks about never happens: the rule says nothing"), "");
            if (p[2] != "violated") throw new InvalidOperationException("Lean gave an unknown verdict: " + p[2]);
            string Role(string r) => r == "" ? UiText.Say("qualcuno che il diagramma non nomina", "someone the diagram does not name") : $"«{r}»";
            var message = rule switch
            {
                AlwaysReachesRule when detail[0] == "loop" => UiText.Say($"si può restare a girare in {Called(State(m, detail[1]))}{when}; se è certo che prima o poi si esce, scrivi «ipotesi giriFiniti»", $"it can keep going round in {Called(State(m, detail[1]))}{when}; if it is certain that it is left sooner or later, write «assume finiteLoops»"),
                AlwaysReachesRule when detail[0] == "final" => UiText.Say($"il processo può finire senza passare di lì{when}", $"the process can end without going there{when}"),
                AlwaysReachesRule => UiText.Say($"da {Called(State(m, detail[1]))} non ci si arriva più{when}", $"from {Called(State(m, detail[1]))} it can no longer be reached{when}"),
                CanReachRule => UiText.Say("nessun percorso ci arriva", "no path gets there"),
                NeverWithoutRule r => UiText.Say($"«{r.Step}» può succedere senza «{r.Before}»{when}", $"«{r.Step}» can happen without «{r.Before}»{when}"),
                NeverSameRule r when detail[0] == detail[1] && detail[0] != "" => UiText.Say($"sia «{r.First}» sia «{r.Second}» toccano a «{detail[0]}»{when}: può farle la stessa persona", $"both «{r.First}» and «{r.Second}» are up to «{detail[0]}»{when}: the same person can do them"),
                NeverSameRule => UiText.Say($"se la stessa persona è {Role(detail[0])} e {Role(detail[1])}, può fare tutte e due le cose{when}", $"if the same person is {Role(detail[0])} and {Role(detail[1])}, they can do both{when}"),
                OnlyIfRule r => UiText.Say($"«{r.Step}» può succedere anche{when}", $"«{r.Step}» can also happen{when}"),
                _ => throw new InvalidOperationException(rule.GetType().Name),
            };
            return new RuleOutcome(rule, RuleVerdict.Violated, message, path);
        }

        private static ProcessProblem One(ProcessModel m, string[] p)
        {
            var known = new Dictionary<string, int> { ["deadEnd"] = 4, ["loop"] = 4, ["gap"] = 5, ["overlap"] = 6, ["again"] = 4, ["unreached"] = 4, ["neverTaken"] = 4, ["missing"] = 6 };
            if (!known.TryGetValue(p[0], out var count) || p.Length != count) throw new InvalidOperationException("Lean gave an unknown line: " + string.Join(" ", p));
            var (when, path) = (Case(m, p[^2]), Path(m, p[^1]));
            ProcessProblem Say(ProcessProblemKind kind, int line, string it, string en, bool question = false) => new(kind, question, line, UiText.Say(it, en), path);
            string Names(string ids) => string.Join(", ", ids.Split(',').Select(id => State(m, id)).Where(s => !s.IsPoint).Select(s => $"«{s.Label}»"));

            switch (p[0])
            {
                case "deadEnd":
                    var dead = State(m, p[1]);
                    // Le frecce ci sono, ma in questo caso nessuna vale: il rimedio è nelle condizioni, non una freccia che manca.
                    if (m.Transitions.Any(t => t.From == dead.Id))
                        return Say(ProcessProblemKind.DeadEnd, dead.Line, $"il processo si blocca in {Called(dead)}{when}: nessuna delle sue frecce prevede questo caso", $"the process gets stuck in {Called(dead)}{when}: none of its arrows covers this case");
                    return Say(ProcessProblemKind.DeadEnd, dead.Line, $"il processo si blocca in {Called(dead)}{when}: da lì non si esce", $"the process gets stuck in {Called(dead)}{when}: there is no way out");
                case "loop":
                    return Say(ProcessProblemKind.Loop, State(m, p[1].Split(',')[0]).Line, $"si gira per sempre fra {Names(p[1])}{when}: la fine non si raggiunge più", $"it goes round for ever among {Names(p[1])}{when}: the end can no longer be reached");
                case "gap":
                    var at = State(m, p[1]);
                    return Say(ProcessProblemKind.Gap, at.Line, $"in {Called(at)} {Event(p[2])} non è previsto{when}", $"in {Called(at)} {Event(p[2])} is not handled{when}");
                case "overlap":
                    var (a, b) = (Arrow(m, p[2]), Arrow(m, p[3]));
                    return Say(ProcessProblemKind.Overlap, b.Line, $"in {Called(State(m, p[1]))} {Event(a.Event)} porta sia a {Called(State(m, a.To))} sia a {Called(State(m, b.To))}{when}: quale delle due?",
                        $"in {Called(State(m, p[1]))} {Event(a.Event)} leads both to {Called(State(m, a.To))} and to {Called(State(m, b.To))}{when}: which one?");
                case "again":
                    return Say(ProcessProblemKind.Again, State(m, p[1].Split(',')[0]).Line, $"si può ripassare per {Names(p[1])} senza un limite: è voluto?", $"it can go through {Names(p[1])} again without a limit: is it intended?", question: true);
                case "unreached":
                    var lost = State(m, p[1]);
                    return lost.IsPoint ? null : Say(ProcessProblemKind.Unreached, lost.Line, $"in «{lost.Label}» non si arriva mai", $"«{lost.Label}» is never reached");
                case "neverTaken":
                    var arrow = m.Transitions.First(t => t.Declaration == int.Parse(p[1], CultureInfo.InvariantCulture));
                    if (arrow.Guard == null)   // da uno stato composto: gli stati interni hanno tutti una loro freccia per lo stesso evento
                        return Say(ProcessProblemKind.NeverTaken, arrow.Line, $"la freccia verso {Called(State(m, arrow.To))} non si prende mai: per {Event(arrow.Event)} vince sempre quella degli stati interni", $"the arrow to {Called(State(m, arrow.To))} is never taken: for {Event(arrow.Event)} the one of the inner states always wins");
                    return Say(ProcessProblemKind.NeverTaken, arrow.Line, $"la freccia verso {Called(State(m, arrow.To))} non si prende mai: la sua condizione non può essere vera", $"the arrow to {Called(State(m, arrow.To))} is never taken: its condition cannot be true");
                default:
                    var (here, there) = (State(m, p[1]), State(m, p[3]));
                    return Say(ProcessProblemKind.Missing, here.Line, $"in {Called(there)} è previsto anche {Event(p[2])}, in {Called(here)} no: è voluto?", $"{Called(there)} also handles {Event(p[2])}, {Called(here)} does not: is it intended?", question: true);
            }
        }

        private static string Event(string name) => name == "" ? UiText.Say("il passaggio senza evento", "the step without an event") : $"«{name}»";
        private static string Called(ProcessState s) => s.IsPoint ? s.Label : $"«{s.Label}»";
        private static ProcessState State(ProcessModel m, string id) => m.States.FirstOrDefault(s => s.Id == id) ?? throw new InvalidOperationException($"Lean named an unknown state: '{id}'.");
        private static ProcessTransition Arrow(ProcessModel m, string id) => m.Transitions[int.Parse(id, CultureInfo.InvariantCulture)];

        private static string Path(ProcessModel m, string ids)
        {
            if (ids == "") return "";
            var steps = ids.Split(',').Select(i => Arrow(m, i)).ToList();
            var text = "";
            foreach (var t in steps)
            {
                var to = State(m, t.To);
                if (t.Event != "") text += $" → {t.Event}";
                if (!to.IsPoint) text += $" → {to.Label}";
            }
            return text.Length > 3 ? text.Substring(3) : "";
        }

        /// <summary>« con importo minore di 1000 e tipo = urgente», oppure niente se succede in ogni caso.</summary>
        private static string Case(ProcessModel m, string text)
        {
            if (text == "") return "";
            var parts = text.Split('\x1f').Select(p =>
            {
                var cut = p.IndexOf('=');
                var (name, kind, value) = (p.Substring(0, cut), p[cut + 1], p.Substring(cut + 3));
                return kind switch
                {
                    'n' => Number(m, name, BigInteger.Parse(value, CultureInfo.InvariantCulture)),
                    'w' => $"{name} = {value}",
                    'o' => UiText.Say($"{name} diverso dai valori nominati", $"{name} other than the named values"),
                    'b' => value == "true" ? name : UiText.Say($"non {name}", $"not {name}"),
                    _ => throw new InvalidOperationException($"Lean gave an unknown value: '{p}'."),
                };
            });
            return UiText.Say(" con ", " with ") + string.Join(UiText.Say(" e ", " and "), parts);
        }

        private static string Number(ProcessModel m, string name, BigInteger twice)
        {
            var scale = BigInteger.Pow(10, m.Decimals[name]) * 2;
            string Show(BigInteger n) => ((decimal)n / (decimal)scale).ToString("0.############################", CultureInfo.CurrentCulture);
            if (twice.IsEven) return $"{name} = {Show(twice)}";
            // «In mezzo»: il numero citato subito sotto e quello subito sopra.
            var cited = m.Transitions.Select(t => t.Guard).Concat(m.Rules.SelectMany(r => new[] { r.Condition, r.When })).Where(g => g != null).SelectMany(Numbers).Where(n => n.Variable == name)
                .Select(n => new BigInteger(n.Value * (decimal)scale)).Distinct().OrderBy(n => n).ToList();
            var (below, above) = (cited.Where(n => n < twice).ToList(), cited.Where(n => n > twice).ToList());
            if (below.Count == 0) return UiText.Say($"{name} minore di {Show(above[0])}", $"{name} below {Show(above[0])}");
            if (above.Count == 0) return UiText.Say($"{name} maggiore di {Show(below[^1])}", $"{name} above {Show(below[^1])}");
            return UiText.Say($"{name} fra {Show(below[^1])} e {Show(above[0])}", $"{name} between {Show(below[^1])} and {Show(above[0])}");
        }

        private static IEnumerable<NumberGuard> Numbers(GuardNode guard) => guard switch
        {
            NumberGuard n => new[] { n },
            NotGuard n => Numbers(n.Inner),
            AndGuard a => Numbers(a.Left).Concat(Numbers(a.Right)),
            OrGuard o => Numbers(o.Left).Concat(Numbers(o.Right)),
            _ => Enumerable.Empty<NumberGuard>(),
        };
    }
}
