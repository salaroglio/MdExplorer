using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using MdExplorer.Features.Services;
using MdExplorer.Features.Yaml;
using YamlDotNet.RepresentationModel;

namespace MdExplorer.Features.Okf
{
    /// <summary>Un'etichetta della fascia sopra il documento: che cosa dice (<c>Kind</c>), il testo già nella lingua dell'interfaccia, il tono.</summary>
    public sealed record DocumentLabel(string Kind, string Text, string Tone);

    /// <summary>
    /// Le etichette che MDE mostra sopra un documento aperto (sprint 2026-12-13-Progetti-Conformi-A-OKF, F4). Sola lettura dei
    /// metadati, con il lettore unico: in ogni progetto il tipo, l'autore e la data che MDE scrive da sempre; nei progetti con
    /// OKF acceso anche <c>type</c>, <c>status</c>, la verifica (<c>generated</c>, <c>verified</c>) e la scadenza
    /// (<c>stale_after</c>), con il significato della specifica v0.2 (§5.2-5.5). Un documento senza metadati in un progetto
    /// senza OKF non ha etichette.
    /// </summary>
    public static class DocumentLabels
    {
        public const string Neutral = "neutral", Ok = "ok", Warn = "warn";

        public static IReadOnlyList<DocumentLabel> For(string relativePath, string text, bool okfOn, DateTimeOffset now)
        {
            var labels = new List<DocumentLabel>();
            var front = MdeFrontMatter.Read(text ?? string.Empty);
            var name = (relativePath ?? string.Empty).Replace('\\', '/').Split('/').Last();
            var reserved = OkfConformance.ReservedNames.Contains(name, StringComparer.OrdinalIgnoreCase);

            if (!front.Present || front.Error != null)
            {
                if (okfOn && !reserved)
                    labels.Add(new DocumentLabel("warning", front.Present
                        ? UiText.Say("metadati illeggibili", "front matter cannot be read")
                        : UiText.Say("senza metadati", "no front matter"), Warn));
                return labels;
            }

            if (okfOn)
            {
                var type = front.Scalar("type");
                if (!string.IsNullOrWhiteSpace(type)) labels.Add(new DocumentLabel("type", type.Trim(), Neutral));
                else if (!reserved) labels.Add(new DocumentLabel("warning", UiText.Say("senza «type»", "no «type»"), Warn));
            }
            else
            {
                labels.Add(new DocumentLabel("type", TypeWord(OkfMigration.TypeFor(relativePath ?? string.Empty, front)), Neutral));
            }

            var author = front.MdeScalar("author");
            if (!string.IsNullOrWhiteSpace(author) && author.Trim() != "<not available>") labels.Add(new DocumentLabel("author", author.Trim(), Neutral));
            var date = front.MdeScalar("date");
            if (!string.IsNullOrWhiteSpace(date)) labels.Add(new DocumentLabel("date", date.Trim(), Neutral));

            if (!okfOn) return labels;

            var status = front.Scalar("status");
            if (!string.IsNullOrWhiteSpace(status))
                labels.Add(status.Trim() switch
                {
                    "draft" => new DocumentLabel("status", UiText.Say("bozza", "draft"), Warn),
                    "stable" => new DocumentLabel("status", UiText.Say("stabile", "stable"), Ok),
                    "deprecated" => new DocumentLabel("status", UiText.Say("ritirato", "deprecated"), Warn),
                    var other => new DocumentLabel("status", other, Neutral),
                });

            // §5.3: nessun verified = non verificato; verified solo da non-persone = confermato da una macchina; da una persona = rivisto.
            var verifiers = Actors(front.Top("verified"));
            var authors = Actors(front.Top("generated"));
            if (verifiers.Any(IsHuman)) labels.Add(new DocumentLabel("trust", UiText.Say("verificato da una persona", "reviewed by a person"), Ok));
            else if (verifiers.Count > 0) labels.Add(new DocumentLabel("trust", UiText.Say("verificato da un agente", "confirmed by an agent"), Neutral));
            else if (authors.Count > 0 && !authors.Any(IsHuman)) labels.Add(new DocumentLabel("trust", UiText.Say("scritto da un agente, non verificato", "written by an agent, not verified"), Warn));

            var stale = front.Scalar("stale_after");
            if (!string.IsNullOrWhiteSpace(stale))
            {
                if (DateTimeOffset.TryParse(stale, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var when))
                {
                    var day = when.ToLocalTime().ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
                    labels.Add(now >= when
                        ? new DocumentLabel("stale", UiText.Say($"scaduto il {day}", $"stale since {day}"), Warn)
                        : new DocumentLabel("stale", UiText.Say($"valido fino al {day}", $"valid until {day}"), Neutral));
                }
                else labels.Add(new DocumentLabel("warning", UiText.Say($"«stale_after» non è una data: {stale}", $"«stale_after» is not a date: {stale}"), Warn));
            }
            return labels;
        }

        private static string TypeWord(string type) => type switch
        {
            "Document" => UiText.Say("Documento", "Document"),
            "Slide" => UiText.Say("Presentazione", "Presentation"),
            "Test" => UiText.Say("Test e2e", "E2E test"),
            "Ownership" => UiText.Say("Responsabilità", "Ownership"),
            _ => type,
        };

        // generated è una mappa { by, at }; verified una mappa oppure un elenco di mappe (§5.2).
        private static List<string> Actors(YamlNode node)
        {
            var maps = node switch
            {
                YamlMappingNode one => new[] { one },
                YamlSequenceNode many => many.Children.OfType<YamlMappingNode>().ToArray(),
                _ => Array.Empty<YamlMappingNode>(),
            };
            return maps.Select(m => m.Children.TryGetValue(new YamlScalarNode("by"), out var by) ? (by as YamlScalarNode)?.Value : null)
                .Where(by => !string.IsNullOrWhiteSpace(by)).ToList();
        }

        private static bool IsHuman(string actor) => actor.TrimStart().StartsWith("human:", StringComparison.OrdinalIgnoreCase);
    }
}
