using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using MdExplorer.Features.Services;

namespace MdExplorer.Features.Diagrams.States.Verification
{
    /// <summary>
    /// Come si vede un documento di verifica: regola a sinistra, significato a destra, esito sulla riga. La stessa lettura
    /// serve alla pagina, all'aggiornamento dopo «Verifica» e all'esportazione in Word e PDF.
    /// </summary>
    public sealed class VerificationView
    {
        private enum Look { Ok, Bad, Empty, Assumed, Error, Todo }
        private sealed record State(Look Look, string Label, string Detail, string Path);

        private readonly VerificationRecord _record;
        private readonly string _broken;
        private readonly string _specification, _specificationName;
        private readonly bool _buttons;

        /// <param name="documentPath">Il file, anche se il testo reso è un altro (una versione di prima): il registro sta accanto a lui.</param>
        public VerificationView(string documentPath, bool buttons)
        {
            _buttons = buttons;
            try { _record = VerificationRecord.Load(documentPath); }
            catch (InvalidDataException ex) { _record = new VerificationRecord(); _broken = ex.Message; }
            // «spese.verifica.md» nasce da «spese.md»: le frasi citate devono esserci ancora.
            var specification = Regex.Replace(documentPath, @"\.verifica\.md$", ".md", RegexOptions.IgnoreCase);
            if (specification != documentPath && File.Exists(specification)) (_specification, _specificationName) = (Plain(File.ReadAllText(specification)), System.IO.Path.GetFileName(specification));
        }

        // ── Che cosa si sa ───────────────────────────────────────────────────────

        private State Of(VerificationSection section, RuleBlock block)
        {
            if (block.Error != null) return new(Look.Error, UiText.Say("Da correggere", "To fix"), block.Error, "");
            if (block.IsAssumption) return new(Look.Assumed, UiText.Say("Ipotesi", "Assumption"), UiText.Say("data per certa, non dimostrata", "taken for granted, not proven"), "");
            if (section.Model != null && _record.Outcomes.TryGetValue(section.RulePrint(block), out var o))
                return o.Verdict switch
                {
                    RuleVerdict.True => new(Look.Ok, UiText.Say("Vera", "True"), "", ""),
                    RuleVerdict.Violated => new(Look.Bad, UiText.Say("Violata", "Violated"), o.Message, o.Path),
                    _ => new(Look.Empty, UiText.Say("Vuota", "Empty"), o.Message, ""),
                };
            return new(Look.Todo, _record.Outcomes.Values.Any(p => p.Rule == block.Rule) ? UiText.Say("Da ricontrollare", "To check again") : UiText.Say("Da verificare", "To verify"), "", "");
        }

        private (string Text, bool Done) Confirmed(RuleBlock block)
        {
            if (_record.Confirmations.TryGetValue(block.Confirmation, out var c)) return (UiText.Say($"Confermata da {c.By}, {Day(c.At)}", $"Confirmed by {c.By}, {Day(c.At)}"), true);
            return (_record.Confirmations.Values.Any(p => p.Rule == block.Rule) ? UiText.Say("Cambiata: da riconfermare", "Changed: to confirm again") : UiText.Say("Da confermare", "To confirm"), false);
        }

        private string QuoteNote(RuleBlock block)
            => block.Quote == "" ? UiText.Say("senza una frase del testo", "without a sentence of the text")
             : _specification != null && !_specification.Contains(Plain(block.Quote), StringComparison.Ordinal) ? UiText.Say($"questa frase non è in {_specificationName}", $"this sentence is not in {_specificationName}")
             : null;

        /// <summary>Senza i segni del grassetto e del codice, che qui si vedrebbero come asterischi.</summary>
        private static string Unmarked(string text) => Regex.Replace(text, @"\*{1,3}(?=\S)([^*]+?)(?<=\S)\*{1,3}|`([^`]+)`", "$1$2");
        private static string Sentence(string text) => text == "" ? "" : char.ToUpper(text[0]) + text.Substring(1);
        private static string Plain(string text) => Regex.Replace(Regex.Replace(text, @"[*_`>«»""“”]", ""), @"\s+", " ").Trim().ToLowerInvariant();
        private static string Day(DateTime at) => at.ToLocalTime().ToString("d MMMM yyyy", CultureInfo.GetCultureInfo(UiText.Say("it", "en")));

        /// <summary>Il processo da solo: titolo, righe da mostrare, tutto a posto?</summary>
        private (Look Look, string Title, List<string> Lines) Process(VerificationSection section)
        {
            string At(int line, string message) => UiText.Say($"riga {line}: {message}", $"line {line}: {message}");
            if (_broken != null) return (Look.Error, UiText.Say("Il file degli esiti non si legge", "The file of the outcomes cannot be read"), new() { _broken });
            if (section.Model == null) return (Look.Error, UiText.Say("Il diagramma non si può verificare", "The diagram cannot be verified"), section.Errors.Select(e => At(e.Line, e.Message)).ToList());
            if (!_record.Processes.TryGetValue(section.DiagramPrint, out var p))
                return (Look.Todo, _record.Processes.Count > 0 ? UiText.Say("Il diagramma è cambiato: da ricontrollare", "The diagram has changed: to check again") : UiText.Say("Processo da verificare", "Process to verify"), new());
            if (p.Reason != null) return (Look.Empty, UiText.Say("Non si sa", "Unknown"), new() { p.Reason });
            var lines = p.Problems.Select(x => (x.Question ? "❓ " : "❌ ") + At(x.Line + section.Line - 1, x.Message) + (string.IsNullOrEmpty(x.Path) ? "" : UiText.Say($" Percorso: {x.Path}", $" Path: {x.Path}"))).ToList();
            var wrong = p.Problems.Count(x => !x.Question);
            var when = UiText.Say($", verificato il {Day(p.At)}", $", verified on {Day(p.At)}");
            return wrong == 0
                ? (Look.Ok, UiText.Say("Il processo arriva sempre in fondo e non ha casi scoperti", "The process can always reach its end and has no unhandled cases") + when, lines)
                : (Look.Bad, UiText.Say(wrong == 1 ? "Un problema nel processo" : $"{wrong} problemi nel processo", wrong == 1 ? "One problem in the process" : $"{wrong} problems in the process") + when, lines);
        }

        // ── La pagina ────────────────────────────────────────────────────────────

        private static string E(string text) => WebUtility.HtmlEncode(text ?? "");
        private static string Class(Look look) => "is-" + look.ToString().ToLowerInvariant();
        private static string Icon(Look look) => look switch { Look.Ok => "✅", Look.Bad => "❌", Look.Empty => "⚪", Look.Assumed => "📌", Look.Error => "⚠️", _ => "🕓" };

        /// <summary>Il Lean della riga. Senza un modello valido, o con la regola da correggere, non c'è.</summary>
        private static string Lean(VerificationSection section, RuleBlock block) => section.Model == null || block.Error != null || block.Node == null ? null : ProcessToLean.Of(section.Model, block.Node);

        public string Bar(VerificationSection section)
        {
            var (look, title, lines) = Process(section);
            var html = new StringBuilder($@"<div class=""mde-verify-bar {Class(look)}"" data-section=""{section.Index}""><div class=""mde-verify-bar-head""><span class=""mde-verify-title"">{Icon(look)} {E(title)}</span>");
            if (_buttons && section.Model != null && _broken == null)
                html.Append($@"<button type=""button"" class=""mde-verify-run"" data-busy=""{E(UiText.Say("Verifica in corso…", "Verifying…"))}"">{E(UiText.Say("Verifica", "Verify"))}</button>");
            html.Append("</div>");
            if (lines.Count > 0) html.Append("<ul>").Append(string.Concat(lines.Select(l => $"<li>{E(l)}</li>"))).Append("</ul>");
            if (section.Model != null)
                html.Append($@"<details class=""mde-verify-all""><summary>{E(UiText.Say("Mostra tutto il Lean", "Show all the Lean"))}</summary><pre><code class=""mde-verify-question"">{E(ProcessToLean.Question(section.Model))}</code></pre>")
                    .Append($@"<details><summary>{E(UiText.Say("La libreria di MdExplorer, uguale per tutti i diagrammi", "The MdExplorer library, the same for every diagram"))}</summary><pre><code class=""mde-verify-library"">{E(ProcessToLean.Library())}</code></pre></details></details>");
            return html.Append(@"<div class=""mde-verify-message"" hidden=""hidden""></div></div>").ToString();
        }

        public string Row(VerificationSection section, RuleBlock block)
        {
            var state = Of(section, block);
            var (confirmed, done) = Confirmed(block);
            var note = QuoteNote(block);
            var html = new StringBuilder($@"<div class=""mde-verify-rule {Class(state.Look)}"" data-rule=""{block.Index}"">");
            html.Append($@"<div class=""mde-verify-lean""><code>{E(block.Rule)}</code>");
            if (block.Node != null) html.Append($@"<div class=""mde-verify-reads"">{E(UiText.Say("Si legge: ", "It reads: ") + ProcessRuleText.Of(block.Node))}</div>");
            if (Lean(section, block) is { } lean) html.Append($@"<div class=""mde-verify-source""><span>Lean</span> <code>{E(lean)}</code></div>");
            html.Append($@"</div><div class=""mde-verify-words""><div class=""mde-verify-meaning"">{E(Unmarked(block.Meaning))}</div>");
            if (block.Quote != "") html.Append($"<blockquote>{E(Unmarked(block.Quote))}</blockquote>");
            if (note != null) html.Append($@"<div class=""mde-verify-note"">⚠️ {E(note)}</div>");
            html.Append($@"</div><div class=""mde-verify-outcome""><div class=""mde-verify-verdict"">{Icon(state.Look)} {E(state.Label)}</div>");
            if (state.Detail != "") html.Append($"<div>{E(Sentence(state.Detail))}</div>");
            if (!string.IsNullOrEmpty(state.Path)) html.Append($@"<div class=""mde-verify-path"">{E(state.Path)}</div>");
            if (block.Error == null)
            {
                html.Append($@"<div class=""mde-verify-confirmed{(done ? " is-done" : "")}"">{E(confirmed)}");
                if (_buttons && _broken == null) html.Append($@" <button type=""button"" class=""mde-verify-confirm"" data-confirmation=""{block.Confirmation}"" data-done=""{(done ? "1" : "0")}"">{E(done ? UiText.Say("Annulla", "Undo") : UiText.Say("Conferma", "Confirm"))}</button>");
                html.Append("</div>");
            }
            return html.Append("</div></div>").ToString();
        }

        // ── Word e PDF ───────────────────────────────────────────────────────────

        private static string Cell(string text) => Regex.Replace(Regex.Replace(text ?? "", @"([\\`*_{}\[\]<>|#$~^])", @"\$1"), @"\s*\n\s*", " ");

        public string BarText(VerificationSection section)
        {
            var (look, title, lines) = Process(section);
            return $"\n\n**{Icon(look)} {Cell(title)}**\n\n" + string.Concat(lines.Select(l => $"- {Cell(l)}\n")) + "\n";
        }

        public string RowText(VerificationSection section, RuleBlock block)
        {
            var state = Of(section, block);
            var outcome = new[] { $"{Icon(state.Look)} **{Cell(state.Label)}**", Cell(Sentence(state.Detail)), Cell(state.Path), block.Error == null ? Cell(Confirmed(block).Text) : "" };
            return $"\n\n| {UiText.Say("Regola", "Rule")} | {UiText.Say("Significato", "Meaning")} | {UiText.Say("Esito", "Outcome")} |\n| ---------- | ---------- | ---------- |\n"
                 + $"| {Cell(block.Rule)}{(Lean(section, block) is { } lean ? " Lean: " + Cell(lean) : "")} | {Cell(Unmarked(block.Meaning))}{(block.Quote == "" ? "" : $" *«{Cell(Unmarked(block.Quote))}»*")} | {string.Join(". ", outcome.Where(o => o != ""))} |\n\n";
        }
    }
}
