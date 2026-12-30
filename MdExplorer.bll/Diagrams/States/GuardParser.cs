using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using MdExplorer.Features.Services;

namespace MdExplorer.Features.Diagrams.States
{
    /// <summary>
    /// La condizione di una freccia, a discesa ricorsiva: <c>o</c> lega meno di <c>e</c>, che lega meno di <c>non</c>.
    /// Si scrive in italiano, in inglese o con i simboli.
    /// </summary>
    internal sealed class GuardParser
    {
        private static readonly Regex Token = new(@"\G\s*(?:(?<number>-?\d+(?:[.,]\d+)*)|""(?<text>[^""]*)""|(?<op><=|>=|<>|!=|==|=|<|>|≤|≥|≠)|(?<sym>&&|\|\||!|\(|\))|(?<word>[\p{L}_][\p{L}\p{N}_]*))", RegexOptions.Compiled);

        private readonly List<(string Kind, string Text)> _tokens = new();
        private readonly int _line;
        private int _at;

        private GuardParser(string text, int line)
        {
            _line = line;
            var at = 0;
            while (text.Substring(at).Trim().Length > 0)
            {
                var m = Token.Match(text, at);
                if (!m.Success) throw Unclear(text.Substring(at).Trim());
                var kind = new[] { "number", "text", "op", "sym", "word" }.First(k => m.Groups[k].Success);
                _tokens.Add((kind, m.Groups[kind].Value));
                at = m.Index + m.Length;
            }
        }

        /// <exception cref="FormatException">Il motivo, già scritto per la persona.</exception>
        public static GuardNode Parse(string text, int line)
        {
            var p = new GuardParser(text, line);
            if (p._tokens.Count == 1 && p.Word("altrimenti", "else")) return new ElseGuard(line);
            var guard = p.Or();
            if (p._at < p._tokens.Count) throw p.Unclear(p._tokens[p._at].Text);
            return guard;
        }

        private GuardNode Or()
        {
            var left = And();
            while (Word("o", "or") || Symbol("||")) left = new OrGuard(_line, left, And());
            return left;
        }

        private GuardNode And()
        {
            var left = Not();
            while (Word("e", "and") || Symbol("&&")) left = new AndGuard(_line, left, Not());
            return left;
        }

        private GuardNode Not()
        {
            if (Word("non", "not") || Symbol("!")) return new NotGuard(_line, Not());
            if (!Symbol("(")) return Comparison();
            var inner = Or();
            if (!Symbol(")")) throw new FormatException(UiText.Say("nella condizione manca una parentesi chiusa", "the condition has no closing bracket"));
            return inner;
        }

        private GuardNode Comparison()
        {
            var (kind, name) = Next();
            if (kind != "word" || new[] { "e", "o", "non", "and", "or", "not", "altrimenti", "else" }.Contains(name, StringComparer.OrdinalIgnoreCase)) throw Unclear(name);
            if (_at >= _tokens.Count || _tokens[_at].Kind != "op") return new FlagGuard(_line, name);

            var op = Next().Text switch
            {
                "<" => GuardOperator.Less, "<=" or "≤" => GuardOperator.LessOrEqual, ">" => GuardOperator.Greater,
                ">=" or "≥" => GuardOperator.GreaterOrEqual, "=" or "==" => GuardOperator.Equal, _ => GuardOperator.NotEqual,
            };
            var (valueKind, value) = Next();
            if (valueKind == "number") return new NumberGuard(_line, name, op, Number(value));
            if (valueKind is not ("word" or "text")) throw Unclear(value);
            if (op is not (GuardOperator.Equal or GuardOperator.NotEqual))
                throw new FormatException(UiText.Say($"«{name}» si può confrontare solo con un numero, non con «{value}»", $"«{name}» can only be compared with a number, not with «{value}»"));
            var isYes = valueKind == "word" && new[] { "sì", "si", "vero", "yes", "true" }.Contains(value, StringComparer.OrdinalIgnoreCase);
            var isNo = valueKind == "word" && new[] { "no", "falso", "false" }.Contains(value, StringComparer.OrdinalIgnoreCase);
            GuardNode guard = isYes ? new FlagGuard(_line, name) : isNo ? new NotGuard(_line, new FlagGuard(_line, name)) : new WordGuard(_line, name, value);
            return op == GuardOperator.Equal ? guard : new NotGuard(_line, guard);
        }

        private static decimal Number(string text)
        {
            // «1.000» è mille per un italiano e uno per un programma: meglio chiedere.
            if (Regex.IsMatch(text, @"[.,].*[.,]|[.,]\d{3}$"))
                throw new FormatException(UiText.Say($"«{text}» si può leggere in due modi: scrivi il numero senza separatore delle migliaia", $"«{text}» can be read in two ways: write the number without thousands separator"));
            return decimal.TryParse(text.Replace(',', '.'), NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var n)
                ? n : throw new FormatException(UiText.Say($"«{text}» è un numero troppo grande", $"«{text}» is too large a number"));
        }

        private (string Kind, string Text) Next() => _at < _tokens.Count ? _tokens[_at++]
            : throw new FormatException(UiText.Say("la condizione non è finita", "the condition is not complete"));

        private bool Word(params string[] words) => Take("word", words);
        private bool Symbol(string symbol) => Take("sym", symbol);
        private bool Take(string kind, params string[] texts)
        {
            if (_at >= _tokens.Count || _tokens[_at].Kind != kind || !texts.Contains(_tokens[_at].Text, StringComparer.OrdinalIgnoreCase)) return false;
            _at++;
            return true;
        }

        private FormatException Unclear(string text) => new(UiText.Say(
            $"nella condizione non si capisce «{text}»: scrivila come «importo <= 1000», «tipo = urgente» o «completa», unite da «e», «o», «non»",
            $"the condition is unclear at «{text}»: write it like «amount <= 1000», «type = urgent» or «complete», joined by «and», «or», «not»"));
    }
}
