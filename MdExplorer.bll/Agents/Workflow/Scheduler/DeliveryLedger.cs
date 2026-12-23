using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using MdExplorer.Features.Services;

namespace MdExplorer.Features.Agents.Workflow.Scheduler
{
    /// <summary>La consegna di un agente lanciato a mano, fuori da un giro: quello che serve a un collega per deciderla.</summary>
    public class DeliveryCard
    {
        [JsonPropertyName("mde_delivery")] public int Format { get; set; } = 1;
        [JsonPropertyName("id")] public string Id { get; set; }
        [JsonPropertyName("agent")] public string Agent { get; set; }
        /// <summary>Il ramo pubblicato. Lo stesso agente lo riusa a ogni consegna: la consegna è il ramo <b>e</b> il commit.</summary>
        [JsonPropertyName("branch")] public string Branch { get; set; }
        [JsonPropertyName("commit")] public string Commit { get; set; }
        /// <summary>Il ramo in cui entra il lavoro.</summary>
        [JsonPropertyName("base")] public string Base { get; set; }
        [JsonPropertyName("run")] public string Run { get; set; }
        [JsonPropertyName("by")] public string By { get; set; }
        [JsonPropertyName("at")] public DateTime At { get; set; }
    }

    /// <summary>Che cosa ha deciso una persona di una consegna. Vale per quel commit: una consegna nuova si decide di nuovo.</summary>
    public class DeliveryDecision
    {
        public const string Approved = "approved";
        public const string Rejected = "rejected";

        [JsonPropertyName("mde_decision")] public int Format { get; set; } = 1;
        [JsonPropertyName("id")] public string Id { get; set; }
        [JsonPropertyName("branch")] public string Branch { get; set; }
        [JsonPropertyName("commit")] public string Commit { get; set; }
        /// <summary><see cref="Approved"/> (il lavoro è nel ramo di destinazione) o <see cref="Rejected"/>.</summary>
        [JsonPropertyName("outcome")] public string Outcome { get; set; }
        [JsonPropertyName("note")] public string Note { get; set; }
        [JsonPropertyName("by")] public string By { get; set; }
        [JsonPropertyName("at")] public DateTime At { get; set; }
    }

    /// <summary>Le consegne e le decisioni di un ramo, in ordine di tempo.</summary>
    public sealed class BranchDeliveries
    {
        public string Branch { get; init; }
        public IReadOnlyList<DeliveryCard> Cards { get; init; }
        public IReadOnlyList<DeliveryDecision> Decisions { get; init; }
        public DeliveryCard Last => Cards.LastOrDefault();
    }

    /// <summary>
    /// Le consegne degli agenti lanciati a mano, accanto ai giri sul ramo <c>mde/giri</c> (sprint 2026-12-23): una cartella per
    /// ramo in <c>.mde/consegne/</c>, un file nuovo per ogni consegna e per ogni decisione. Niente si riscrive, quindi due
    /// computer non scrivono mai lo stesso file, nemmeno quando due colleghi lanciano lo stesso agente. La lettura è a
    /// tolleranza zero: un file che non si capisce è un errore con il suo nome.
    /// </summary>
    public static class DeliveryLedger
    {
        public const string Folder = ".mde/consegne";
        private const string CardPrefix = "consegna-";
        private const string DecisionPrefix = "decisione-";

        private static readonly JsonSerializerOptions Strict = new()
        {
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
            WriteIndented = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        };

        public static DeliveryCard Add(string root, DeliveryCard card)
        {
            if (card == null) throw new ArgumentNullException(nameof(card));
            Require(card.Agent, "agent"); Require(card.Branch, "branch"); Require(card.Commit, "commit"); Require(card.Base, "base"); Require(card.By, "by");
            card.At = card.At.ToUniversalTime();
            card.Id = RoundLedger.NewReturnId(card.At);
            Write(root, card.Branch, CardPrefix + card.Id, JsonSerializer.Serialize(card, Strict));
            return card;
        }

        public static DeliveryDecision Decide(string root, DeliveryDecision decision)
        {
            if (decision == null) throw new ArgumentNullException(nameof(decision));
            Require(decision.Branch, "branch"); Require(decision.Commit, "commit"); Require(decision.By, "by");
            if (!IsOutcome(decision.Outcome))
                throw new ArgumentException(UiText.Say($"«{decision.Outcome}» non è una decisione su una consegna.", $"«{decision.Outcome}» is not a delivery decision."));
            decision.At = decision.At.ToUniversalTime();
            decision.Id = RoundLedger.NewReturnId(decision.At);
            Write(root, decision.Branch, DecisionPrefix + decision.Id, JsonSerializer.Serialize(decision, Strict));
            return decision;
        }

        public static IReadOnlyList<BranchDeliveries> LoadAll(string root)
        {
            var folder = Path.Combine(root, Folder.Replace('/', Path.DirectorySeparatorChar));
            if (!Directory.Exists(folder)) return Array.Empty<BranchDeliveries>();
            var result = new List<BranchDeliveries>();
            foreach (var dir in Directory.GetDirectories(folder).OrderBy(d => d, StringComparer.Ordinal))
            {
                var cards = Directory.GetFiles(dir, CardPrefix + "*.json").Select(Read<DeliveryCard>).OrderBy(c => c.At).ThenBy(c => c.Id, StringComparer.Ordinal).ToList();
                var decisions = Directory.GetFiles(dir, DecisionPrefix + "*.json").Select(Read<DeliveryDecision>).OrderBy(d => d.At).ThenBy(d => d.Id, StringComparer.Ordinal).ToList();
                if (cards.Count == 0 && decisions.Count == 0) continue;
                var branch = cards.Count > 0 ? cards[0].Branch : decisions[0].Branch;
                var name = Path.GetFileName(dir);
                if (string.IsNullOrWhiteSpace(branch) || FolderName(branch) != name
                    || cards.Any(c => c.Branch != branch || string.IsNullOrWhiteSpace(c.Commit)) || decisions.Any(d => d.Branch != branch || !IsOutcome(d.Outcome)))
                    throw new InvalidDataException(UiText.Say($"Il registro delle consegne non torna: {name}.", $"The delivery log does not add up: {name}."));
                result.Add(new BranchDeliveries { Branch = branch, Cards = cards, Decisions = decisions });
            }
            return result;
        }

        private static bool IsOutcome(string outcome) => outcome is DeliveryDecision.Approved or DeliveryDecision.Rejected;

        /// <summary>Il nome della cartella di un ramo: quello del registro dei rami, senza l'estensione.</summary>
        private static string FolderName(string branch) => Path.GetFileNameWithoutExtension(BranchLineage.FileName(branch));

        private static void Require(string value, string field)
        {
            if (string.IsNullOrWhiteSpace(value))
                throw new ArgumentException(UiText.Say($"Alla consegna manca «{field}».", $"The delivery has no «{field}»."));
        }

        private static void Write(string root, string branch, string name, string json)
        {
            var dir = Path.Combine(root, Folder.Replace('/', Path.DirectorySeparatorChar), FolderName(branch));
            Directory.CreateDirectory(dir);
            var file = Path.Combine(dir, name + ".json");
            var aside = file + ".scrittura";
            File.WriteAllText(aside, json + "\n", new UTF8Encoding(false));
            File.Move(aside, file);
        }

        private static T Read<T>(string file)
        {
            try
            {
                return JsonSerializer.Deserialize<T>(File.ReadAllText(file), Strict)
                       ?? throw new InvalidDataException(UiText.Say($"{file}: è vuoto.", $"{file}: is empty."));
            }
            catch (JsonException ex)
            {
                throw new InvalidDataException(UiText.Say($"{file}: non si legge ({ex.Message}).", $"{file}: cannot be read ({ex.Message})."), ex);
            }
        }
    }
}
