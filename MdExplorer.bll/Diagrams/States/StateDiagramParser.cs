using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using MdExplorer.Features.Services;

namespace MdExplorer.Features.Diagrams.States
{
    public sealed record StateDiagramParse(StateDiagram Diagram, IReadOnlyList<StateDiagramError> Errors)
    {
        public bool IsValid => Errors.Count == 0;
    }

    /// <summary>
    /// Da PlantUML all'albero. Si salta solo ciò che è nell'elenco noto di quello che non cambia il significato (stile, note,
    /// titoli): ogni altra riga che non si capisce è un errore, perché un diagramma letto a metà sembrerebbe a posto.
    /// </summary>
    public static class StateDiagramParser
    {
        private const string Id = @"[\p{L}_][\p{L}\p{N}_]*";
        private const string End = @"\[\*\]|" + Id;
        // «#pink», «##[dashed]blue», «#line:red;text:blue», «#pink;line:red»: i due punti dello stile non aprono un'etichetta.
        private const string Property = @"(?:line|text|back|header)[:.][\w#\[\]-]+(?:\.[\w-]+)*";
        private const string Style = @"\s*\#(?:" + Property + @"|(?!(?:line|text|back|header)[:.])\#?(?:\[\w+\])?[\w|\\/-]*)(?:;" + Property + ")*";
        private const string Look = @"(?:\s*<<(?<kind>[^>]*)>>)?(?:" + Style + ")?";
        private const string NoteAt = @"^note(?:\s+(?:left|right|top|bottom))?(?:\s+(?:of\s+" + Id + @"|on\s+link))?(?:" + Style + @")?\s*";
        private static readonly Regex Arrow = new($@"^(?<a>{End})\s*(?<back><)?-(?:[a-z]+|\[(?<style>[^\]]*)\]|-)*(?<forth>>)?\s*(?<b>{End})(?:{Style})?\s*(?::(?<label>.*))?$", RegexOptions.Compiled);
        private static readonly Regex State = new($@"^state\s+(?:""(?<label>[^""]*)""\s+as\s+(?<id>{Id})|(?<id>{Id})(?:\s+as\s+""(?<label>[^""]*)"")?){Look}\s*(?:(?<open>\{{)|:.*)?$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex Description = new($@"^(?<id>{Id})\s*:.*$", RegexOptions.Compiled);
        private static readonly Regex Label = new(@"^(?<event>[^\[\]/]*)(?:\[(?<guard>[^\[\]]*)\])?\s*(?:/(?<actor>[^\[\]/]*))?$", RegexOptions.Compiled);
        private static readonly Regex NoMeaning = new(@"^(?:@startuml\b.*|@enduml|skinparam\s.*|title\s.*|caption\s.*|header\s.*|footer\s.*|scale\s.*|!theme\s.*|!pragma\s.*|hide\s+empty\s+description|(?:left to right|top to bottom) direction)$|" + NoteAt + @":.*$|^note\s+""[^""]*""\s+as\s+" + Id + "(?:" + Style + @")?$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly (Regex Open, Regex Close)[] Blocks =
        {
            (Rx(NoteAt + "$"), Rx(@"^end\s?note$")), (Rx(@"^note\s+as\s+" + Id + "(?:" + Style + ")?$"), Rx(@"^end\s?note$")), (Rx(@"^<style>$"), Rx(@"^</style>$")), (Rx(@"^skinparam\b[^{]*\{$"), Rx(@"^\}$")),
            (Rx(@"^title$"), Rx(@"^end\s?title$")), (Rx(@"^legend\b.*$"), Rx(@"^end\s?legend$")),
            (Rx(@"^header$"), Rx(@"^end\s?header$")), (Rx(@"^footer$"), Rx(@"^end\s?footer$")),
        };
        private static Regex Rx(string pattern) => new(pattern, RegexOptions.IgnoreCase);

        public static StateDiagramParse Parse(string source)
        {
            var errors = new List<StateDiagramError>();
            var top = new List<StateMember>();
            var open = new Stack<(List<StateMember> Members, int Line, string Id, string Label)>();
            open.Push((top, 1, null, null));
            (Regex Close, int Line)? block = null;

            var lines = WithoutComments(source ?? "", errors).Split('\n');
            for (var i = 0; i < lines.Length; i++)
            {
                var (text, line) = (lines[i].Trim(), i + 1);
                void Error(string it, string en) => errors.Add(new StateDiagramError(line, UiText.Say(it, en)));
                if (block is { } inside) { if (inside.Close.IsMatch(text)) block = null; continue; }
                if (text.Length == 0 || text[0] == '\'') continue;
                // Prima le frecce: uno stato si può chiamare «Note» o «Title», e la sua riga comincia come una nota o un titolo.
                var a = Arrow.Match(text);
                var directed = a.Success && a.Groups["back"].Success != a.Groups["forth"].Success;
                if (!directed && Blocks.FirstOrDefault(b => b.Open.IsMatch(text)) is { Open: not null } b) { block = (b.Close, line); continue; }
                if (!directed && NoMeaning.IsMatch(text)) continue;

                var members = open.Peek().Members;
                if (text == "}")
                {
                    if (open.Count == 1) { Error("una parentesi graffa chiusa di troppo", "one closing brace too many"); continue; }
                    var done = open.Pop();
                    open.Peek().Members.Add(new StateDeclaration(done.Line, done.Id, done.Label, done.Members));
                }
                else if (State.Match(text) is { Success: true } s)
                {
                    if (s.Groups["kind"].Success && !s.Groups["kind"].Value.Trim().Equals("choice", StringComparison.OrdinalIgnoreCase))
                        Error($"lo stato «{s.Groups["id"].Value}» è di tipo «{s.Groups["kind"].Value}», che non si sa verificare: solo «choice»; inizio e fine si scrivono [*]",
                              $"state «{s.Groups["id"].Value}» is of kind «{s.Groups["kind"].Value}», which cannot be verified: only «choice»; write start and end as [*]");
                    var (id, label) = (s.Groups["id"].Value, s.Groups["label"].Success ? Clean(s.Groups["label"].Value) : null);
                    if (s.Groups["open"].Success) open.Push((new List<StateMember>(), line, id, label));
                    else members.Add(new StateDeclaration(line, id, label, null));
                }
                else if (a.Success)
                {
                    if (!directed) { Error("la freccia non ha un verso, o ne ha due", "the arrow has no direction, or two"); continue; }
                    if (a.Groups["style"].Value.Contains("hidden", StringComparison.OrdinalIgnoreCase)) continue;   // serve solo a disporre
                    Endpoint At(string g) => new(line, a.Groups[g].Value == "[*]" ? null : a.Groups[g].Value);
                    var (from, to) = a.Groups["forth"].Success ? (At("a"), At("b")) : (At("b"), At("a"));
                    try { members.Add(new TransitionDeclaration(line, from, to, ReadLabel(a.Groups["label"].Value, line))); }
                    catch (FormatException ex) { errors.Add(new StateDiagramError(line, ex.Message)); }
                }
                else if (Description.Match(text) is { Success: true } d) members.Add(new StateDeclaration(line, d.Groups["id"].Value, null, null));
                else if (text is "--" or "||") Error("due parti in parallelo nello stesso stato non si sanno ancora verificare", "parallel regions in one state cannot be verified yet");
                else Error($"riga non capita: «{text}»", $"line not understood: «{text}»");
            }

            if (block is { } left) errors.Add(new StateDiagramError(left.Line, UiText.Say("questo blocco non si chiude", "this block is never closed")));
            foreach (var o in open.Where(o => o.Id != null)) errors.Add(new StateDiagramError(o.Line, UiText.Say($"lo stato «{o.Id}» non si chiude", $"state «{o.Id}» is never closed")));
            return new StateDiagramParse(new StateDiagram(top), errors.OrderBy(e => e.Line).ToList());
        }

        private static TransitionLabel ReadLabel(string text, int line)
        {
            var m = Label.Match(Clean(text));
            if (!m.Success) throw new FormatException(UiText.Say($"l'etichetta «{text.Trim()}» non si legge come «evento [condizione] / chi»", $"the label «{text.Trim()}» does not read as «event [condition] / who»"));
            return new TransitionLabel(line, Clean(m.Groups["event"].Value), m.Groups["guard"].Success ? GuardParser.Parse(m.Groups["guard"].Value, line) : null, Clean(m.Groups["actor"].Value));
        }

        private static string Clean(string text) => Regex.Replace(text.Replace("\\n", " "), @"\s+", " ").Trim();

        /// <summary>Toglie i commenti <c>/' … '/</c> lasciando le righe al loro posto.</summary>
        private static string WithoutComments(string source, List<StateDiagramError> errors)
        {
            var lines = source.Replace("\r\n", "\n").Split('\n');
            int? opened = null;
            for (var i = 0; i < lines.Length; i++)
            {
                var text = lines[i].TrimStart();
                if (opened == null && text.StartsWith('\'')) { lines[i] = ""; continue; }   // commento di riga: un «/'» lì dentro non apre niente
                // Su più righe un commento comincia solo a inizio riga; in mezzo a una riga vale se si chiude lì.
                if (opened == null && text.StartsWith("/'", StringComparison.Ordinal)) { opened = i + 1; text = text.Substring(2); }
                if (opened != null)
                {
                    var close = text.IndexOf("'/", StringComparison.Ordinal);
                    if (close < 0) { lines[i] = ""; continue; }
                    (opened, text) = (null, text.Substring(close + 2));
                }
                lines[i] = Regex.Replace(text, @"/'.*?'/", "");
            }
            if (opened is { } line) errors.Add(new StateDiagramError(line, UiText.Say("il commento non si chiude", "the comment is never closed")));
            return string.Join("\n", lines);
        }
    }
}
