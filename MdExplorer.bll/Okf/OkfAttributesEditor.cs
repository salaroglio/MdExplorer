using System;
using System.Collections.Generic;
using System.Linq;
using MdExplorer.Features.Services;
using MdExplorer.Features.Yaml;
using YamlDotNet.RepresentationModel;
using YamlDotNet.Serialization;

namespace MdExplorer.Features.Okf
{
    /// <summary>Gli attributi OKF di un documento che si cambiano dalla barra degli strumenti (F4): tutti al primo livello dei metadati.</summary>
    public sealed record OkfAttributes(string Type, string Status, string Description, IReadOnlyList<string> Tags);

    /// <summary>
    /// Legge e scrive <c>type</c>, <c>status</c>, <c>description</c> e <c>tags</c> di un documento (sprint
    /// 2026-12-13-Progetti-Conformi-A-OKF, F4). Scrive per posizione: cambia solo le righe di quelle chiavi, il resto dei
    /// metadati e il testo restano come sono scritti. Un valore vuoto toglie la chiave; <c>type</c> non può essere vuoto.
    /// </summary>
    public static class OkfAttributesEditor
    {
        public static readonly string[] Statuses = { "draft", "stable", "deprecated" };

        public static OkfAttributes Read(string text)
        {
            var front = MdeFrontMatter.Read(text ?? string.Empty);
            if (!front.Present || front.Error != null) return new OkfAttributes(null, null, null, Array.Empty<string>());
            var tags = front.Top("tags") switch
            {
                YamlSequenceNode list => list.Children.OfType<YamlScalarNode>().Select(n => n.Value).Where(v => !string.IsNullOrWhiteSpace(v)).ToList(),
                YamlScalarNode one when !string.IsNullOrWhiteSpace(one.Value) => one.Value.Split(',').Select(v => v.Trim()).Where(v => v.Length > 0).ToList(),
                _ => new List<string>(),
            };
            return new OkfAttributes(front.Scalar("type"), front.Scalar("status"), front.Scalar("description"), tags);
        }

        public static string Write(string text, OkfAttributes wanted)
        {
            text ??= string.Empty;
            if (wanted == null) throw new ArgumentNullException(nameof(wanted));
            if (string.IsNullOrWhiteSpace(wanted.Type))
                throw new InvalidOperationException(UiText.Say("«type» non può essere vuoto: OKF lo chiede a ogni documento.", "«type» cannot be empty: OKF requires it in every document."));
            var status = wanted.Status?.Trim();
            if (!string.IsNullOrEmpty(status) && !Statuses.Contains(status))
                throw new InvalidOperationException(UiText.Say($"«status» può essere solo draft, stable o deprecated, non «{status}».", $"«status» can only be draft, stable or deprecated, not «{status}»."));

            var before = MdeFrontMatter.Read(text);
            if (before.Present && before.Error != null)
                throw new InvalidOperationException(UiText.Say($"I metadati del documento non si leggono (riga {before.ErrorLine}): vanno sistemati prima.", $"The front matter of the document cannot be read (line {before.ErrorLine}): fix it first."));

            var newline = text.Contains("\r\n") ? "\r\n" : "\n";
            var result = text;
            if (!before.Present)
            {
                // confronto per carattere: StartsWith con la cultura considera il BOM una stringa vuota e risponde sempre sì
                var bom = result.Length > 0 && result[0] == (char)0xFEFF ? ((char)0xFEFF).ToString() : string.Empty;
                result = bom + "---" + newline + "---" + newline + newline + result.Substring(bom.Length);
            }
            var body = Body(result);

            var tags = (wanted.Tags ?? Array.Empty<string>()).Select(t => t?.Trim()).Where(t => !string.IsNullOrEmpty(t)).Distinct().ToList();
            result = Set(result, "type", wanted.Type.Trim(), newline);
            result = Set(result, "status", string.IsNullOrEmpty(status) ? null : status, newline);
            result = Set(result, "description", string.IsNullOrWhiteSpace(wanted.Description) ? null : wanted.Description.Trim(), newline);
            result = Set(result, "tags", tags.Count == 0 ? null : tags, newline);

            var after = MdeFrontMatter.Read(result);
            if (after.Error != null || Body(result) != body)
                throw new InvalidOperationException("OkfAttributesEditor produced a document that does not read back: nothing was written.");
            return result;
        }

        private static string Body(string text)
        {
            var front = MdeFrontMatter.Read(text);
            var lines = text.Split('\n');
            return string.Join("\n", lines.Skip(front.Present ? front.BodyLine - 1 : 0));
        }

        // Le righe contano da 1; la riga 1 è il primo «---», BodyLine - 1 quello di chiusura.
        private static string Set(string text, string key, object value, string newline)
        {
            var front = MdeFrontMatter.Read(text);
            var lines = text.Split('\n').ToList();   // le righe tengono il loro \r, se c'è
            var cr = newline == "\r\n" ? "\r" : string.Empty;
            var top = front.TopKeyLines().ToList();
            var at = top.FindIndex(k => k.Name == key);
            var rendered = value == null ? new List<string>() : Render(key, value).Select(l => l + cr).ToList();

            if (at >= 0)
            {
                var start = top[at].Line;
                var end = at + 1 < top.Count ? top[at + 1].Line : front.BodyLine - 1;
                // i commenti e le righe vuote in coda alla chiave appartengono a chi viene dopo
                while (end - 1 > start && (lines[end - 2].Trim().Length == 0 || lines[end - 2].TrimStart().StartsWith("#"))) end--;
                lines.RemoveRange(start - 1, end - start);
                lines.InsertRange(start - 1, rendered);
            }
            else if (rendered.Count > 0)
            {
                int where;
                if (key == "type") where = 2;
                else
                {
                    var mde = top.FindIndex(k => k.Name == "mde");
                    where = mde >= 0 ? top[mde].Line : front.BodyLine - 1;
                }
                lines.InsertRange(where - 1, rendered);
            }
            return string.Join("\n", lines);
        }

        private static IEnumerable<string> Render(string key, object value)
        {
            var yaml = new SerializerBuilder().Build().Serialize(new Dictionary<string, object> { [key] = value });
            return yaml.Replace("\r\n", "\n").TrimEnd('\n').Split('\n');
        }
    }
}
