using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using MdExplorer.Features.Agents.Workflow.Scheduler;
using UiText = MdExplorer.Features.Services.UiText;

namespace MdExplorer.Features.Agents.Workflow
{
    /// <summary>
    /// Una richiesta di modifica fra due passi di un workflow («Il passo in vista», D7): chi lavora su un passo chiede a chi
    /// risponde del passo vicino di dargli di più, o di ricevere di più. Vive nel registro dei giri (git), così arriva al
    /// computer dell'altra persona: un file per richiesta, riscritto solo quando viene decisa o archiviata.
    /// </summary>
    public class WorkflowChangeRequest
    {
        [JsonPropertyName("mde_change")] public int Format { get; set; } = 1;
        [JsonPropertyName("id")] public string Id { get; set; }
        /// <summary>Il documento del workflow, dalla radice del progetto; null se la richiesta nasce da un giro.</summary>
        [JsonPropertyName("workflow")] public string Workflow { get; set; }
        /// <summary>Il giro in cui è nata, se è nata in un giro: la modifica, fatta, entra in quel giro (D8).</summary>
        [JsonPropertyName("round")] public string Round { get; set; }
        /// <summary>Il passo di chi chiede.</summary>
        [JsonPropertyName("step")] public string Step { get; set; }
        /// <summary>Il passo vicino, di cui risponde chi deve fare la modifica.</summary>
        [JsonPropertyName("other")] public string Other { get; set; }
        /// <summary><see cref="Before"/>: mi manca qualcosa da chi viene prima; <see cref="After"/>: devo dare di più a chi viene dopo.</summary>
        [JsonPropertyName("direction")] public string Direction { get; set; }
        [JsonPropertyName("what")] public string What { get; set; }
        [JsonPropertyName("why")] public string Why { get; set; }
        [JsonPropertyName("by")] public string By { get; set; }
        [JsonPropertyName("at")] public DateTime At { get; set; }
        /// <summary><see cref="Pending"/>, <see cref="Done"/>, <see cref="Declined"/>.</summary>
        [JsonPropertyName("status")] public string Status { get; set; } = Pending;
        [JsonPropertyName("decided_by")] public string DecidedBy { get; set; }
        [JsonPropertyName("decided_at")] public DateTime? DecidedAt { get; set; }
        /// <summary>Che cosa è stato fatto, o perché no.</summary>
        [JsonPropertyName("note")] public string Note { get; set; }
        /// <summary>Chi ha chiesto ha visto l'esito: la richiesta esce dalla sua posta.</summary>
        [JsonPropertyName("seen")] public bool Seen { get; set; }

        public const string Pending = "pending", Done = "done", Declined = "declined";
        public const string Before = "before", After = "after";
    }

    /// <summary>Le richieste di modifica nel registro: <c>.mde/modifiche/&lt;id&gt;.json</c>, fuori dalle cartelle dei giri.</summary>
    public static class WorkflowChangeLedger
    {
        public const string Folder = ".mde/modifiche";
        private static readonly Regex IdShape = new(@"^[a-z0-9][a-z0-9\-]{5,60}$", RegexOptions.Compiled);
        private static readonly JsonSerializerOptions Json = new() { WriteIndented = true, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };

        public static string NewId(DateTime when, Random random = null)
            => when.ToString("yyyy-MM-dd") + "-modifica-" + (random ?? Random.Shared).Next(0x100000, 0xFFFFFF).ToString("x6");

        /// <summary>Il percorso del file di una richiesta, relativo alla radice del registro (con <c>/</c>).</summary>
        public static string RelativePath(string id) => Folder + "/" + id + ".json";

        public static void Save(string ledgerRoot, WorkflowChangeRequest request)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            if (string.IsNullOrWhiteSpace(request.Id) || !IdShape.IsMatch(request.Id))
                throw new ArgumentException(UiText.Say($"'{request.Id}' non è l'id di una richiesta di modifica.", $"'{request.Id}' is not the id of a change request."));
            var folder = Path.Combine(ledgerRoot, Folder.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(folder);
            var file = Path.Combine(folder, request.Id + ".json");
            var temporary = file + ".tmp";
            File.WriteAllText(temporary, JsonSerializer.Serialize(request, Json), new UTF8Encoding(false));
            File.Move(temporary, file, overwrite: true);
        }

        /// <summary>Tutte le richieste, dalla più recente. Un file che non si legge solleva, con il suo nome: non si salta in silenzio.</summary>
        public static IReadOnlyList<WorkflowChangeRequest> All(string ledgerRoot)
        {
            var folder = Path.Combine(ledgerRoot, Folder.Replace('/', Path.DirectorySeparatorChar));
            if (!Directory.Exists(folder)) return Array.Empty<WorkflowChangeRequest>();
            var all = new List<WorkflowChangeRequest>();
            foreach (var file in Directory.GetFiles(folder, "*.json"))
            {
                try { all.Add(JsonSerializer.Deserialize<WorkflowChangeRequest>(File.ReadAllText(file), Json) ?? throw new JsonException("empty")); }
                catch (JsonException ex)
                {
                    throw new InvalidOperationException(UiText.Say($"La richiesta di modifica '{Path.GetFileName(file)}' non si legge: {ex.Message}",
                                                                   $"The change request '{Path.GetFileName(file)}' cannot be read: {ex.Message}"), ex);
                }
            }
            return all.OrderByDescending(r => r.At).ToList();
        }

        public static WorkflowChangeRequest Find(string ledgerRoot, string id)
            => string.IsNullOrWhiteSpace(id) || !IdShape.IsMatch(id) ? null : All(ledgerRoot).FirstOrDefault(r => r.Id == id);
    }

    /// <summary>Che cosa cambia per un giro aperto se prende il workflow com'è adesso («vale subito», D8).</summary>
    public class WorkflowAdoption
    {
        /// <summary>Perché il giro non può prenderlo; null = può.</summary>
        public string Refused { get; set; }
        /// <summary>I passi i cui ingressi, consegne o valori cambiano.</summary>
        public List<WorkflowStep> Changed { get; } = new();
        /// <summary>Fra quelli, i passi già partiti o finiti: il giro li tiene come sono, e per avere il nuovo si rifanno.</summary>
        public List<WorkflowStep> AlreadyDone { get; } = new();
        public bool Any => Changed.Count > 0;
    }

    public static class WorkflowAdoptions
    {
        /// <summary>
        /// Confronta il workflow con cui il giro è nato e quello di adesso. Un giro aperto accoglie legami e interfacce nuovi
        /// (ingressi, consegne, valori dei passi); non accoglie un cambio dei passi o di ciò che li fa partire, che vale dal
        /// giro dopo (A3).
        /// </summary>
        public static WorkflowAdoption Check(WorkflowDescriptor born, WorkflowDescriptor now, IReadOnlyDictionary<string, StepView> views)
        {
            if (born == null) throw new ArgumentNullException(nameof(born));
            if (now == null) throw new ArgumentNullException(nameof(now));
            var result = new WorkflowAdoption();
            var before = born.Steps.Where(s => s.Id != null).ToList();
            var after = now.Steps.Where(s => s.Id != null).ToList();
            var added = after.Select(s => s.Id).Except(before.Select(s => s.Id)).ToList();
            var removed = before.Select(s => s.Id).Except(after.Select(s => s.Id)).ToList();
            if (added.Count > 0 || removed.Count > 0)
            {
                result.Refused = UiText.Say(
                    "gli step del workflow sono cambiati (" + string.Join(", ", added.Select(a => "+" + a).Concat(removed.Select(r => "−" + r))) + "): vale dal giro dopo",
                    "the steps of the workflow changed (" + string.Join(", ", added.Select(a => "+" + a).Concat(removed.Select(r => "−" + r))) + "): it applies from the next round");
                return result;
            }
            foreach (var old in before)
            {
                var current = now.Step(old.Id);
                if (!string.Equals(old.Agent, current.Agent, StringComparison.OrdinalIgnoreCase) || old.Kind != current.Kind || !string.Equals(old.Run, current.Run, StringComparison.Ordinal) || Trigger(old) != Trigger(current))
                {
                    result.Refused = UiText.Say($"è cambiato chi fa lo step «{old.Label}» o che cosa lo fa partire: vale dal giro dopo",
                                                $"who does the step «{old.Label}», or what starts it, changed: it applies from the next round");
                    return result;
                }
                if (Interface(old) == Interface(current)) continue;
                result.Changed.Add(current);
                if (views != null && views.TryGetValue(old.Id, out var view) && view.Status != StepStatus.NotStarted && view.Status != StepStatus.Held)
                    result.AlreadyDone.Add(current);
            }
            return result;
        }

        private static string Trigger(WorkflowStep s)
            => s.Trigger == null ? "" : $"{s.Trigger.Kind}|{s.Trigger.FromStep}|{s.Trigger.ReplyId}|{string.Join(",", s.Trigger.After)}|{s.Trigger.Wait}";

        /// <summary>Ciò che un passo riceve e dà, in una riga: due passi con la stessa riga hanno la stessa interfaccia.</summary>
        private static string Interface(WorkflowStep s)
        {
            var sb = new StringBuilder();
            foreach (var i in s.Inputs.OrderBy(i => i.Key, StringComparer.Ordinal))
                sb.Append("in:").Append(i.Key).Append('=').Append(i.Value.Text).Append('|').Append(string.Join(",", i.Value.From)).Append('|').Append(i.Value.Ask).Append(';');
            foreach (var o in s.Outputs) sb.Append("out:").Append(o.Id).Append('=').Append(o.Path).Append('|').Append(o.Action).Append(';');
            foreach (var c in s.Computes.OrderBy(c => c.Key, StringComparer.Ordinal)) sb.Append("val:").Append(c.Key).Append('=').Append(c.Value).Append(';');
            sb.Append("brief:").Append(s.Brief).Append(";task:").Append(s.Task);
            return sb.ToString();
        }
    }
}
