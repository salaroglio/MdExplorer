using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using MdExplorer.Features.Services;
using MdExplorer.Features.Yaml;
using YamlDotNet.Core.Events;
using YamlDotNet.RepresentationModel;

namespace MdExplorer.Features.Okf
{
    public enum OkfMigrationOutcome
    {
        /// <summary>Niente da spostare: nessun blocco di metadati, o nessuna chiave di MDE al primo livello.</summary>
        Unchanged,
        /// <summary>Le chiavi di MDE sono passate sotto <c>mde:</c>.</summary>
        Migrated,
        /// <summary>Il documento non si sposta da solo: <see cref="OkfMigrationResult.Reason"/> dice perché. Nulla è cambiato.</summary>
        Refused,
    }

    public sealed record OkfMigrationResult(OkfMigrationOutcome Outcome, string NewText, string Reason, IReadOnlyList<string> MovedKeys)
    {
        /// <summary>Le righe dei metadati (da 1) il cui valore è stato chiuso fra apici perché YAML non lo leggeva.</summary>
        public IReadOnlyList<int> RepairedLines { get; init; } = Array.Empty<int>();

        /// <summary>Il <c>type</c> aggiunto; null quando il documento lo aveva già o è un file riservato.</summary>
        public string AddedType { get; init; }

        internal static OkfMigrationResult Same() => new(OkfMigrationOutcome.Unchanged, null, null, Array.Empty<string>());
        internal static OkfMigrationResult No(string reason) => new(OkfMigrationOutcome.Refused, null, reason, Array.Empty<string>());
    }

    public sealed record OkfMigrationItem(string Path, OkfMigrationResult Result);

    /// <summary>La prova a secco della migrazione di un progetto.</summary>
    public sealed record OkfMigrationPlan(IReadOnlyList<OkfMigrationItem> Items)
    {
        public IEnumerable<OkfMigrationItem> ToMigrate => Items.Where(i => i.Result.Outcome == OkfMigrationOutcome.Migrated);
        public IEnumerable<OkfMigrationItem> Refused => Items.Where(i => i.Result.Outcome == OkfMigrationOutcome.Refused);
        public int Unchanged => Items.Count(i => i.Result.Outcome == OkfMigrationOutcome.Unchanged);

        /// <summary>Quanti documenti per ogni chiave spostata, dalla più frequente.</summary>
        public IReadOnlyList<(string Key, int Documents)> MovedKeys => ToMigrate
            .SelectMany(i => i.Result.MovedKeys).GroupBy(k => k, StringComparer.Ordinal)
            .OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => (g.Key, g.Count())).ToList();
    }

    /// <summary>
    /// La migrazione di un documento alla forma compatibile con OKF (sprint
    /// docs-internal/Sprints/2026-12-13-Progetti-Conformi-A-OKF.md, F2): le chiavi di MDE (<see cref="MdeFrontMatter.MdeKeys"/>)
    /// passano dal primo livello dei metadati sotto <c>mde:</c>, con il testo come è scritto (commenti, virgolette, valori su
    /// più righe) e i nomi identici. Il resto del file non cambia di un carattere.
    /// <para>
    /// È un algoritmo, non un LLM: lo spostamento è meccanico. Prima di rendere il testo nuovo lo rilegge, e se una chiave
    /// di MDE, una chiave del primo livello o il testo dopo i metadati non sono quelli di prima, il documento è rifiutato
    /// con il motivo: niente si ripara in silenzio. Questa classe non scrive file.
    /// </para>
    /// </summary>
    public static class OkfMigration
    {
        /// <summary>
        /// Che cosa farebbe la migrazione su tutti i file del pacchetto, senza scrivere nulla: per ogni file l'esito, e per
        /// quelli che cambiano il testo nuovo.
        /// </summary>
        public static OkfMigrationPlan Plan(IEnumerable<OkfFile> files)
            => new((files ?? Enumerable.Empty<OkfFile>()).Select(f => new OkfMigrationItem(f.Path, Migrate(f))).ToList());

        /// <summary>
        /// La migrazione completa di un file: ripara i metadati che YAML non legge (<see cref="Repair"/>), porta le chiavi di
        /// MDE sotto <c>mde:</c> (<see cref="MoveUnderMde"/>) e aggiunge <c>type</c> a chi non lo ha, con i metadati se
        /// mancano (<see cref="TypeFor"/>). <c>index.md</c> e <c>log.md</c> sono riservati da OKF e non si toccano: li
        /// segnala la verifica. Alla fine il documento deve risultare conforme, altrimenti è rifiutato.
        /// </summary>
        public static OkfMigrationResult Migrate(OkfFile file)
        {
            var name = file.Path.Substring(file.Path.LastIndexOf('/') + 1);
            if (OkfConformance.ReservedNames.Contains(name)) return OkfMigrationResult.Same();

            var text = file.Text ?? string.Empty;
            var repaired = Repair(text, out var repairedLines);
            if (repaired == null)
                return OkfMigrationResult.No(UiText.Say("i metadati non si leggono e non si riparano da soli: ", "the front matter cannot be read and cannot be repaired automatically: ")
                                             + MdeFrontMatter.Read(text).Error);

            var move = MoveUnderMde(repaired);
            if (move.Outcome == OkfMigrationOutcome.Refused) return move;
            var moved = move.NewText ?? repaired;

            var front = MdeFrontMatter.Read(moved);
            string added = null;
            var typed = moved;
            if (string.IsNullOrWhiteSpace(front.Scalar("type")))
            {
                added = TypeFor(file.Path, front);
                typed = WithType(moved, front, added);
            }

            var check = OkfConformance.Check(new[] { new OkfFile(file.Path, typed) });
            if (!check.IsConformant)
                return OkfMigrationResult.No(UiText.Say("dopo la migrazione il documento non risulta conforme: ", "after the migration the document is not conformant: ")
                                             + (check.Documents.FirstOrDefault()?.Detail ?? check.Findings.FirstOrDefault(f => !f.IsWarning)?.Message));
            if (Body(typed, MdeFrontMatter.Read(typed)).TrimStart('\r', '\n') != Body(text, MdeFrontMatter.Read(text)).TrimStart('\uFEFF').TrimStart('\r', '\n'))
                return OkfMigrationResult.No(UiText.Say("il testo dopo i metadati non è più lo stesso.", "the text after the front matter is no longer the same."));

            return typed == text
                ? OkfMigrationResult.Same()
                : new OkfMigrationResult(OkfMigrationOutcome.Migrated, typed, null, move.MovedKeys) { RepairedLines = repairedLines, AddedType = added };
        }

        /// <summary>
        /// Il <c>type</c> di un documento che non lo dice, dedotto da ciò che MDE sa già: una presentazione, un test e2e, un
        /// documento del workflow o delle responsabilità; il valore di <c>kind</c> quando c'è (il wiki dei demo); altrimenti
        /// <c>Document</c>.
        /// </summary>
        public static string TypeFor(string path, MdeFrontMatter front)
        {
            var mdeType = front.MdeScalar("mde_type")?.Trim().ToLowerInvariant();
            if (mdeType == "ownership") return "Ownership";
            if (mdeType == "workflow") return "Workflow";
            var documentType = front.MdeScalar("document_type")?.Trim().ToLowerInvariant();
            if (documentType is "slides" or "slide") return "Slide";
            if (front.MdeNode("e2e") != null || path.EndsWith(".e2e.md", StringComparison.OrdinalIgnoreCase)) return "Test";
            var kind = front.Scalar("kind")?.Trim();
            if (!string.IsNullOrEmpty(kind) && Regex.IsMatch(kind, @"^[\w][\w -]*$")) return kind;
            return "Document";
        }

        /// <summary><paramref name="text"/> con <c>type</c> come prima chiave dei metadati; i metadati si creano se mancano.</summary>
        private static string WithType(string text, MdeFrontMatter front, string type)
        {
            var bom = text.StartsWith("\uFEFF", StringComparison.Ordinal) ? "\uFEFF" : string.Empty;
            var rest = text.Substring(bom.Length);
            var nl = rest.Contains("\r\n") ? "\r\n" : "\n";
            if (!front.Present)
                return bom + "---" + nl + "type: " + type + nl + "---" + nl + (rest.Length == 0 || rest.StartsWith("\n", StringComparison.Ordinal) || rest.StartsWith("\r", StringComparison.Ordinal) ? rest : nl + rest);

            var lines = rest.Split('\n').ToList();
            var cr = lines[0].EndsWith("\r", StringComparison.Ordinal) ? "\r" : string.Empty;
            var empty = lines.FindIndex(1, front.BodyLine - 2, l => Regex.IsMatch(l, @"^type[ \t]*:[ \t]*(#.*)?\r?$"));
            if (empty >= 0) lines[empty] = "type: " + type + cr;      // un «type:» vuoto
            else lines.Insert(1, "type: " + type + cr);
            return bom + string.Join("\n", lines);
        }

        private static readonly Regex OneLineValue = new(@"^(?<head>\s*(?:-[ \t]+)?[^\s:#'""\[{][^:]*:[ \t]+)(?<value>\S.*?)[ \t]*(?<cr>\r?)$", RegexOptions.Compiled);

        /// <summary>
        /// I metadati resi leggibili: dove YAML si ferma su una riga <c>chiave: valore</c>, il valore viene chiuso fra apici
        /// senza cambiarne una lettera (<c>title: Piano: seconda parte</c>, <c>title: "Uno" — due</c>). Rende il testo com'è
        /// quando si legge già o non ha metadati; null quando non basta (blocco non chiuso, errore di un altro tipo).
        /// </summary>
        public static string Repair(string text, out IReadOnlyList<int> repairedLines)
        {
            var done = new List<int>();
            repairedLines = done;
            var current = text ?? string.Empty;
            for (var round = 0; round < 50; round++)
            {
                var front = MdeFrontMatter.Read(current);
                if (!front.Present || front.Error == null) return current;
                if (front.ErrorLine == null) return null;

                string next = null;
                foreach (var line in new[] { front.ErrorLine.Value, front.ErrorLine.Value - 1 })
                {
                    if (line < 2 || line >= front.BodyLine - 1 || done.Contains(line)) continue;
                    var lines = current.Split('\n');
                    var m = OneLineValue.Match(lines[line - 1]);
                    if (!m.Success) continue;
                    lines[line - 1] = m.Groups["head"].Value + "'" + m.Groups["value"].Value.Replace("'", "''") + "'" + m.Groups["cr"].Value;
                    var candidate = string.Join("\n", lines);
                    var after = MdeFrontMatter.Read(candidate);
                    if (after.Error != null && (after.ErrorLine ?? 0) <= front.ErrorLine.Value) continue;
                    next = candidate;
                    done.Add(line);
                    break;
                }
                if (next == null) return null;
                current = next;
            }
            return null;
        }

        private static readonly Regex Fence = new(@"^---[ \t]*\r?$", RegexOptions.Compiled);

        public static OkfMigrationResult MoveUnderMde(string text)
        {
            var before = MdeFrontMatter.Read(text);
            if (!before.Present) return OkfMigrationResult.Same();
            if (before.Error != null)
                return OkfMigrationResult.No(UiText.Say("i metadati non si leggono: ", "the front matter cannot be read: ") + before.Error);
            if (before.Form is MdeFrontMatterForm.None or MdeFrontMatterForm.Namespaced) return OkfMigrationResult.Same();
            if (before.Duplicates.Count > 0)
                return OkfMigrationResult.No(UiText.Say(
                    $"'{string.Join("', '", before.Duplicates)}' è scritta sia sotto 'mde:' sia al primo livello: togli una delle due.",
                    $"'{string.Join("', '", before.Duplicates)}' is written both under 'mde:' and at the top level: remove one of the two."));

            // Le righe con il loro fine riga: quelle che non si toccano tornano identiche.
            var lines = (text ?? string.Empty).Split('\n');
            var close = Array.FindIndex(lines, 1, l => Fence.IsMatch(l));
            var root = Root(before.Yaml);
            // Mark.Line conta da 1 dentro il blocco, che nel file inizia alla riga di indice 1.
            var keys = root.Children.Keys.OfType<YamlScalarNode>().Select(k => (Name: k.Value, Line: (int)k.Start.Line)).OrderBy(k => k.Line).ToList();
            if (keys.Count != root.Children.Count)
                return OkfMigrationResult.No(UiText.Say("una chiave dei metadati non è un testo semplice.", "a key of the front matter is not plain text."));

            var mdeNode = root.Children.TryGetValue(new YamlScalarNode(MdeFrontMatter.Namespace), out var existing) ? existing : null;
            var mdeIsEmpty = mdeNode is YamlScalarNode { Value: null or "" };
            if (mdeNode != null && !mdeIsEmpty && (mdeNode is not YamlMappingNode mapping || mapping.Style == MappingStyle.Flow))
                return OkfMigrationResult.No(UiText.Say(
                    "'mde:' non è scritta con una chiave per riga: riscrivila così e riprova.",
                    "'mde:' is not written with one key per line: rewrite it that way and try again."));
            var indent = mdeNode is YamlMappingNode { Children.Count: > 0 } has
                ? new string(' ', (int)has.Children.Keys.First().Start.Column - 1)
                : "  ";

            var kept = new List<string>(lines.Take(keys[0].Line));           // '---' e ciò che precede la prima chiave
            var moved = new List<string>();
            var movedKeys = new List<string>();
            var mdeEnd = -1;
            var ending = lines[0].EndsWith("\r", StringComparison.Ordinal) ? "\r" : string.Empty;
            for (var i = 0; i < keys.Count; i++)
            {
                var end = i + 1 < keys.Count ? keys[i + 1].Line : close;
                var segment = lines.Skip(keys[i].Line).Take(end - keys[i].Line);
                if (MdeFrontMatter.MdeKeys.Contains(keys[i].Name))
                {
                    movedKeys.Add(keys[i].Name);
                    moved.AddRange(segment.Select(l => l.Trim().Length == 0 ? l : indent + l));
                }
                else
                {
                    kept.AddRange(segment);
                    if (keys[i].Name == MdeFrontMatter.Namespace) mdeEnd = kept.Count;
                }
            }
            if (mdeEnd < 0)
            {
                kept.Add(MdeFrontMatter.Namespace + ":" + ending);
                kept.AddRange(moved);
            }
            else
            {
                kept.InsertRange(mdeEnd, moved);
            }
            var newText = string.Join("\n", kept.Concat(lines.Skip(close)));

            var problem = Difference(before, MdeFrontMatter.Read(newText), text, newText);
            return problem != null
                ? OkfMigrationResult.No(UiText.Say("spostando le chiavi cambierebbe altro: ", "moving the keys would change something else: ") + problem)
                : new OkfMigrationResult(OkfMigrationOutcome.Migrated, newText, null, movedKeys);
        }

        /// <summary>Che cosa non torna fra il documento di prima e quello spostato; null quando torna tutto.</summary>
        private static string Difference(MdeFrontMatter before, MdeFrontMatter after, string oldText, string newText)
        {
            if (after.Error != null) return after.Error;
            if (after.Form != MdeFrontMatterForm.Namespaced)
                return UiText.Say("restano chiavi di MDE al primo livello.", "MDE keys are left at the top level.");
            foreach (var key in MdeFrontMatter.MdeKeys)
                if (Describe(before.MdeNode(key)) != Describe(after.MdeNode(key)))
                    return UiText.Say($"il valore di '{key}' non è più lo stesso.", $"the value of '{key}' is no longer the same.");
            var others = before.Keys.Where(k => !MdeFrontMatter.MdeKeys.Contains(k) && k != MdeFrontMatter.Namespace).ToList();
            var now = after.Keys.Where(k => k != MdeFrontMatter.Namespace).ToList();
            if (!others.SequenceEqual(now))
                return UiText.Say("le chiavi del primo livello non sono più le stesse.", "the top-level keys are no longer the same.");
            foreach (var key in others)
                if (Describe(before.Top(key)) != Describe(after.Top(key)))
                    return UiText.Say($"il valore di '{key}' non è più lo stesso.", $"the value of '{key}' is no longer the same.");
            foreach (var key in before.NamespacedKeys.Where(k => !MdeFrontMatter.MdeKeys.Contains(k)))
                if (!after.NamespacedKeys.Contains(key))
                    return UiText.Say($"'{key}' sotto 'mde:' è sparita.", $"'{key}' under 'mde:' is gone.");
            if (Body(oldText, before) != Body(newText, after))
                return UiText.Say("il testo dopo i metadati non è più lo stesso.", "the text after the front matter is no longer the same.");
            return null;
        }

        private static string Body(string text, MdeFrontMatter front)
            => string.Join("\n", (text ?? string.Empty).Split('\n').Skip(front.BodyLine - 1));

        private static YamlMappingNode Root(string yaml)
        {
            var stream = new YamlStream();
            stream.Load(new System.IO.StringReader(yaml));
            return (YamlMappingNode)stream.Documents[0].RootNode;
        }

        private static string Describe(YamlNode node) => node switch
        {
            null => "∅",
            YamlScalarNode s => "«" + s.Value + "»",
            YamlMappingNode m => "{" + string.Concat(m.Children.Select(c => Describe(c.Key) + ":" + Describe(c.Value) + ";")) + "}",
            YamlSequenceNode q => "[" + string.Join(",", q.Children.Select(Describe)) + "]",
            _ => node.ToString(),
        };
    }
}
