using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using MdExplorer.Features.Services;
using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;

namespace MdExplorer.Features.Yaml
{
    /// <summary>Dove un documento tiene le chiavi di MDE.</summary>
    public enum MdeFrontMatterForm
    {
        /// <summary>Nessun blocco di metadati, o nessuna chiave di MDE.</summary>
        None,
        /// <summary>Al primo livello, come le scrive MDE fino a oggi.</summary>
        TopLevel,
        /// <summary>Sotto <c>mde:</c>, la forma compatibile con OKF.</summary>
        Namespaced,
        /// <summary>In tutti e due i posti.</summary>
        Mixed,
    }

    /// <summary>Dove sta una chiave nel file.</summary>
    public sealed record MdeFrontMatterKey(string Name, bool UnderMde, int Line, int EndLine, int Indent);

    /// <summary>
    /// Il lettore unico dei metadati YAML in testa a un documento (sprint
    /// docs-internal/Sprints/2026-12-13-Progetti-Conformi-A-OKF.md, F1).
    /// <para>
    /// Una chiave di MDE (<see cref="MdeKeys"/>) si cerca prima sotto <c>mde:</c> e poi al primo livello: così lo stesso
    /// codice legge i documenti di oggi e quelli migrati. Quando sta in tutti e due i posti vale quella sotto <c>mde:</c>
    /// (<see cref="Duplicates"/> le elenca, la verifica OKF le segnala). Le altre chiavi, quelle di OKF comprese, si
    /// leggono solo al primo livello.
    /// </para>
    /// <para>
    /// Il blocco è quello di OKF (§4): <c>---</c> da solo sulla prima riga, chiuso da un altro <c>---</c> da solo su una riga.
    /// Non scrive nulla.
    /// </para>
    /// </summary>
    public sealed class MdeFrontMatter
    {
        /// <summary>Il ramo delle chiavi di MDE.</summary>
        public const string Namespace = "mde";

        /// <summary>
        /// Le chiavi che MDE scrive o interpreta nei documenti dell'utente e che non hanno un corrispondente in OKF.
        /// <c>title</c>, <c>description</c> e <c>tags</c> non ci sono: in OKF hanno lo stesso significato e restano al primo livello.
        /// </summary>
        public static readonly IReadOnlyList<string> MdeKeys = new[]
        {
            "author", "date", "email", "document_type", "word_section", "reveal", "e2e", "mde_type", "workflow",
        };

        /// <summary>
        /// Le chiavi di MDE nate dopo OKF (<c>render</c>): valgono solo sotto <c>mde:</c>. Al primo livello sono chiavi
        /// qualunque, che MDE non legge e la migrazione OKF non sposta: spostarle le renderebbe attive.
        /// </summary>
        public static readonly IReadOnlyList<string> NamespacedOnlyKeys = new[] { "render" };

        private static readonly Regex Fence = new(@"^---[ \t]*$", RegexOptions.Compiled);
        private static readonly HashSet<string> MdeKeySet = new(MdeKeys, StringComparer.Ordinal);
        private static readonly HashSet<string> NamespacedKeySet = new(MdeKeys.Concat(NamespacedOnlyKeys), StringComparer.Ordinal);

        /// <summary>C'è il blocco di metadati (anche se non si legge).</summary>
        public bool Present { get; private init; }

        /// <summary>Perché non si legge; null quando si legge o non c'è.</summary>
        public string Error { get; private init; }

        /// <summary>La riga del file (da 1) dove YAML si ferma; null quando si legge, manca, o non si chiude.</summary>
        public int? ErrorLine { get; private init; }

        /// <summary>Il testo YAML fra le due righe <c>---</c>; null quando il blocco manca o non si chiude.</summary>
        public string Yaml { get; private init; }

        /// <summary>La riga del file (da 1) dove inizia il testo dopo il blocco; 1 quando il blocco manca o non si chiude.</summary>
        public int BodyLine { get; private init; } = 1;

        internal YamlMappingNode Root { get; private init; }
        private YamlMappingNode Mde { get; init; }

        /// <summary>Le chiavi del primo livello, nell'ordine del file.</summary>
        public IEnumerable<string> Keys => KeysOf(Root);

        /// <summary>Le chiavi sotto <c>mde:</c>, nell'ordine del file.</summary>
        public IEnumerable<string> NamespacedKeys => KeysOf(Mde);

        /// <summary>Le chiavi di MDE scritte in tutti e due i posti.</summary>
        public IReadOnlyList<string> Duplicates =>
            NamespacedKeys.Where(k => MdeKeySet.Contains(k) && Top(k) != null).ToList();

        public MdeFrontMatterForm Form
        {
            get
            {
                var top = Keys.Any(MdeKeySet.Contains);
                var under = NamespacedKeys.Any(NamespacedKeySet.Contains);
                return top && under ? MdeFrontMatterForm.Mixed
                     : under ? MdeFrontMatterForm.Namespaced
                     : top ? MdeFrontMatterForm.TopLevel
                     : MdeFrontMatterForm.None;
            }
        }

        /// <summary>C'è la chiave al primo livello.</summary>
        public bool Has(string key) => Top(key) != null;

        /// <summary>Il nodo di una chiave del primo livello; null se manca.</summary>
        public YamlNode Top(string key) => Child(Root, key);

        /// <summary>Le chiavi del primo livello nell'ordine in cui sono scritte, con la riga del file (da 1) dove iniziano.</summary>
        public IReadOnlyList<(string Name, int Line)> TopKeyLines()
            => Root == null ? new List<(string, int)>()
                : Root.Children.Keys.OfType<YamlScalarNode>().OrderBy(k => k.Start.Line).Select(k => (k.Value, (int)k.Start.Line + 1)).ToList();

        /// <summary>Il valore di una chiave del primo livello quando è un testo; null se manca o è una lista o una mappa.</summary>
        public string Scalar(string key) => (Top(key) as YamlScalarNode)?.Value;

        /// <summary>Il nodo di una chiave di MDE: sotto <c>mde:</c>, altrimenti al primo livello; null se manca.</summary>
        public YamlNode MdeNode(string key) => Child(Mde, key) ?? Top(key);

        /// <summary>
        /// La stessa regola per chi ha già la mappa dei metadati in mano: la chiave di MDE sotto <c>mde:</c>, altrimenti
        /// al primo livello; null se manca.
        /// </summary>
        public static YamlNode MdeNodeIn(YamlMappingNode root, string key)
            => Child(Child(root, Namespace) as YamlMappingNode, key) ?? Child(root, key);

        /// <summary>
        /// Il nodo di una chiave che si legge SOLO sotto <c>mde:</c> (le chiavi nate dopo OKF, come <c>render</c>): null
        /// se manca, anche quando c'è al primo livello.
        /// </summary>
        public YamlNode NamespacedNode(string key) => Child(Mde, key);

        /// <summary>Il valore di una chiave di MDE quando è un testo; null se manca o è una lista o una mappa.</summary>
        public string MdeScalar(string key) => (MdeNode(key) as YamlScalarNode)?.Value;

        /// <summary>
        /// Dove sta nel file la chiave di MDE che <see cref="MdeNode"/> legge: le righe (da 1, la fine è esclusa) e il
        /// rientro. Null se manca. Serve a chi scrive per posizione.
        /// </summary>
        public MdeFrontMatterKey Locate(string key)
        {
            var under = Child(Mde, key) != null;
            var owner = under ? Mde : Root;
            if (owner == null) return null;
            var keys = owner.Children.Keys.OfType<YamlScalarNode>().OrderBy(k => k.Start.Line).ToList();
            var at = keys.FindIndex(k => k.Value == key);
            if (at < 0) return null;

            // Mark.Line conta da 1 dentro il blocco, che nel file inizia alla riga 2.
            var line = (int)keys[at].Start.Line + 1;
            int end;
            if (at + 1 < keys.Count) end = (int)keys[at + 1].Start.Line + 1;
            else if (under) end = NextTopKeyLineAfter(line) ?? BodyLine - 1;
            else end = BodyLine - 1;
            return new MdeFrontMatterKey(key, under, line, end, (int)keys[at].Start.Column - 1);
        }

        private int? NextTopKeyLineAfter(int line)
        {
            var next = Root.Children.Keys.OfType<YamlScalarNode>().Select(k => (int)k.Start.Line + 1).Where(l => l > line).OrderBy(l => l).ToList();
            return next.Count > 0 ? next[0] : null;
        }

        public static MdeFrontMatter Read(string text)
        {
            var lines = (text ?? string.Empty).TrimStart('﻿').Replace("\r\n", "\n").Split('\n');
            if (!Fence.IsMatch(lines[0]))
                return new MdeFrontMatter { Present = false };

            var close = Array.FindIndex(lines, 1, l => Fence.IsMatch(l));
            if (close < 0)
                return new MdeFrontMatter
                {
                    Present = true,
                    Error = UiText.Say("il blocco dei metadati non si chiude con '---'.", "the front matter block is not closed by '---'."),
                };

            var yaml = string.Join("\n", lines.Skip(1).Take(close - 1));
            var bodyLine = close + 2;
            try
            {
                var stream = new YamlStream();
                stream.Load(new StringReader(yaml));
                if (stream.Documents.Count == 0)
                    return new MdeFrontMatter { Present = true, Yaml = yaml, BodyLine = bodyLine };
                if (stream.Documents[0].RootNode is YamlMappingNode mapping)
                    return new MdeFrontMatter
                    {
                        Present = true, Yaml = yaml, BodyLine = bodyLine, Root = mapping,
                        Mde = Child(mapping, Namespace) as YamlMappingNode,
                    };
                return new MdeFrontMatter
                {
                    Present = true, Yaml = yaml, BodyLine = bodyLine,
                    Error = UiText.Say("i metadati non sono un elenco di chiavi e valori.", "the front matter is not a set of keys and values."),
                };
            }
            catch (YamlException ex)
            {
                // La riga è contata nel file: il blocco inizia alla riga 2.
                var line = ex.Start.Line + 1;
                var reason = ex.InnerException?.Message ?? ex.Message;
                return new MdeFrontMatter
                {
                    Present = true, Yaml = yaml, BodyLine = bodyLine, ErrorLine = (int)line,
                    Error = UiText.Say($"YAML non valido alla riga {line}: {reason}", $"invalid YAML at line {line}: {reason}"),
                };
            }
        }

        private static IEnumerable<string> KeysOf(YamlMappingNode node) =>
            node?.Children.Keys.OfType<YamlScalarNode>().Select(k => k.Value) ?? Enumerable.Empty<string>();

        private static YamlNode Child(YamlMappingNode node, string key) =>
            node != null && node.Children.TryGetValue(new YamlScalarNode(key), out var child) ? child : null;
    }
}
