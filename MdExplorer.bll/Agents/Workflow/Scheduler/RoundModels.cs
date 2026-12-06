using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

namespace MdExplorer.Features.Agents.Workflow.Scheduler
{
    /// <summary>
    /// Che cosa è successo a un passo di un giro. Gli eventi si aggiungono soltanto: lo stato di un passo si ricava
    /// rileggendoli, e un computer che li legge in ritardo arriva alla stessa conclusione degli altri.
    /// </summary>
    public static class RoundEventType
    {
        /// <summary>Il passo aspetta che il responsabile del suo agente lo avvii (<c>ask-owner</c>).</summary>
        public const string Held = "held";
        /// <summary>Il passo è partito (dal responsabile, da solo, o da «Fai ripartire»).</summary>
        public const string Started = "started";
        /// <summary>L'agente ha consegnato un artefatto da approvare.</summary>
        public const string Delivered = "delivered";
        public const string Approved = "approved";
        public const string Rejected = "rejected";
        /// <summary>L'agente ha finito un passo che non produce artefatti.</summary>
        public const string Done = "done";
        /// <summary>Il responsabile non ha avviato il passo, e ha detto perché.</summary>
        public const string Declined = "declined";
        public const string Failed = "failed";
        /// <summary>La persona ha premuto un pulsante sotto il messaggio di questo passo, con i suoi valori.</summary>
        public const string Replied = "replied";
        /// <summary>
        /// Chi ne risponde passa il passo a un altro responsabile dello stesso agente (W22: un collega del team, per esempio
        /// perché va in ferie). Lo scrive solo chi ne risponde adesso; da lì il passo è del nuovo.
        /// </summary>
        public const string Assigned = "assigned";
        /// <summary>
        /// Il passo di una persona: il suo computer le ha messo in posta «tocca a te» (workflow v3, F4). Porta il commit del
        /// progetto in quel momento: i documenti che la persona scrive sono quelli cambiati da lì.
        /// </summary>
        public const string Asked = "asked";

        public static readonly string[] All = { Held, Started, Delivered, Approved, Rejected, Done, Declined, Failed, Replied, Assigned, Asked };
    }

    public class RoundEvent
    {
        [JsonPropertyName("type")] public string Type { get; set; }
        [JsonPropertyName("at")] public DateTime At { get; set; }
        /// <summary>Chi: l'email git della persona sul cui computer è successo.</summary>
        [JsonPropertyName("by")] public string By { get; set; }
        /// <summary>Il giro del passo (1, 2, 3 per un ciclo «for»).</summary>
        [JsonPropertyName("round")] public int Round { get; set; } = 1;
        /// <summary>Il tentativo dentro il giro (2 e oltre: rifatto dopo un rifiuto).</summary>
        [JsonPropertyName("attempt")] public int Attempt { get; set; } = 1;
        /// <summary>Motivo di un rifiuto o di un «non lo avvio», indicazioni del responsabile all'avvio, errore.</summary>
        [JsonPropertyName("note")] public string Note { get; set; }
        /// <summary><see cref="RoundEventType.Replied"/>: l'id della risposta.</summary>
        [JsonPropertyName("reply")] public string Reply { get; set; }
        /// <summary>
        /// <see cref="RoundEventType.Replied"/>: i valori che porta (le variabili del giro). <see cref="RoundEventType.Started"/>
        /// del passo di lancio: i valori dati al lancio. <see cref="RoundEventType.Done"/> e <see cref="RoundEventType.Delivered"/>
        /// (v4): i valori che l'agente ha calcolato, per variabile; valgono a passo finito.
        /// </summary>
        [JsonPropertyName("values")] public Dictionary<string, string> Values { get; set; }
        /// <summary>
        /// <see cref="RoundEventType.Started"/>: gli <b>entry point</b> del passo, cioè i valori che il responsabile ha dato
        /// avviandolo (01/12/2026), per ingresso. Sono del passo, non variabili del giro; un rifacimento li riusa.
        /// </summary>
        [JsonPropertyName("inputs")] public Dictionary<string, string> Inputs { get; set; }
        /// <summary>
        /// <see cref="RoundEventType.Replied"/>: a chi va ogni passo che il pulsante fa partire (id del passo → email), quando
        /// il suo agente ha più responsabili e chi preme ha scelto (W22).
        /// </summary>
        [JsonPropertyName("assign")] public Dictionary<string, string> Assign { get; set; }
        /// <summary><see cref="RoundEventType.Assigned"/>: l'email della persona che ora ne risponde.</summary>
        [JsonPropertyName("owner")] public string Owner { get; set; }
        /// <summary><see cref="RoundEventType.Delivered"/>: il ramo pubblicato dell'agente.</summary>
        [JsonPropertyName("branch")] public string Branch { get; set; }
        /// <summary>
        /// <see cref="RoundEventType.Delivered"/>: i file consegnati, dalla radice del progetto. <see cref="RoundEventType.Done"/>
        /// del passo di una persona: i documenti che ha scritto.
        /// </summary>
        [JsonPropertyName("files")] public List<string> Files { get; set; }
        /// <summary>
        /// <see cref="RoundEventType.Delivered"/>, <see cref="RoundEventType.Approved"/>, <see cref="RoundEventType.Rejected"/>:
        /// il commit consegnato, cioè la versione esatta che la persona ha visto e giudicato. <see cref="RoundEventType.Asked"/>:
        /// il commit del progetto quando il passo è toccato alla persona; <see cref="RoundEventType.Done"/> di una persona:
        /// il commit dei documenti che ha scritto.
        /// </summary>
        [JsonPropertyName("commit")] public string Commit { get; set; }
        /// <summary><see cref="RoundEventType.Approved"/>: il commit del ramo principale in cui la versione approvata è entrata.</summary>
        [JsonPropertyName("merge")] public string Merge { get; set; }
        /// <summary>Il turno dell'agente (RunId) che ha prodotto l'evento: lega consegna e approvazione al passo.</summary>
        [JsonPropertyName("run")] public string Run { get; set; }
        /// <summary>
        /// <see cref="RoundEventType.Done"/> del passo di una persona: i file che ha ricevuto, come <c>percorso@commit</c>.
        /// L'esito vale per quelle versioni (un'approvazione pura dice che cosa ha approvato).
        /// </summary>
        [JsonPropertyName("received")] public List<string> Received { get; set; }
        [JsonPropertyName("engine")] public string Engine { get; set; }
        [JsonPropertyName("model")] public string Model { get; set; }
    }

    /// <summary>Gli eventi di un passo in un giro. Un file per passo, scritto solo dal computer del suo responsabile.</summary>
    public class StepRecord
    {
        [JsonPropertyName("mde_round_step")] public int Format { get; set; } = 1;
        [JsonPropertyName("step")] public string Step { get; set; }
        [JsonPropertyName("agent")] public string Agent { get; set; }
        [JsonPropertyName("events")] public List<RoundEvent> Events { get; set; } = new();
    }

    /// <summary>L'apertura di un giro: scritta una volta, da chi lancia.</summary>
    public class RoundHeader
    {
        [JsonPropertyName("mde_round")] public int Format { get; set; } = 1;
        [JsonPropertyName("id")] public string Id { get; set; }
        /// <summary>Il workflow, dalla radice del progetto.</summary>
        [JsonPropertyName("workflow")] public string Workflow { get; set; }
        [JsonPropertyName("started_at")] public DateTime StartedAt { get; set; }
        [JsonPropertyName("started_by")] public string StartedBy { get; set; }
        /// <summary>
        /// Le <b>variabili iniziali</b> del workflow, date da chi lo avvia (sprint 2026-12-01-Il-Workflow-Al-Centro, D1). Non
        /// null (anche vuoto) dice che il giro è nato dall'avvio del workflow: i suoi passi di lancio partono con lui. Null
        /// per un giro aperto, come prima, lanciando a mano l'agente del primo passo.
        /// </summary>
        [JsonPropertyName("values")] public Dictionary<string, string> Values { get; set; }
        /// <summary>
        /// Il ramo in cui entra il lavoro del giro quando lo si autorizza (sprint 2026-12-04-Ramo-Del-Workflow, F0): il ramo
        /// corrente del progetto quando il giro si è aperto. Null per un giro nato prima: i suoi passi entravano nel ramo
        /// predefinito del repository.
        /// </summary>
        [JsonPropertyName("branch")] public string Branch { get; set; }
        /// <summary>
        /// Il ramo di partenza di un giro che ha il suo ramo (F3 del ramo del workflow): <see cref="Branch"/> è nato da qui, e
        /// alla fine del giro ci si fonde o resta come ramo di progetto. Null per un giro che lavora nel ramo corrente.
        /// </summary>
        [JsonPropertyName("base_branch")] public string BaseBranch { get; set; }
    }

    /// <summary>
    /// L'annullamento di un giro (30/11/2026): scritto una volta, da chi l'ha lanciato. Da lì nessun computer fa partire più
    /// niente in quel giro: gli incarichi in coda escono dalla posta, i turni in corso si fermano, il giro si archivia.
    /// </summary>
    public class RoundCancellation
    {
        [JsonPropertyName("mde_round_cancel")] public int Format { get; set; } = 1;
        [JsonPropertyName("at")] public DateTime At { get; set; }
        /// <summary>L'email git di chi l'ha annullato.</summary>
        [JsonPropertyName("by")] public string By { get; set; }
        /// <summary>Perché, se chi annulla l'ha scritto.</summary>
        [JsonPropertyName("note")] public string Note { get; set; }
    }

    /// <summary>Un giro: l'apertura e i passi che hanno già un evento.</summary>
    /// <summary>Come è finito il ramo di un giro (F5 del ramo del workflow, 06/12/2026).</summary>
    public class RoundEnding
    {
        public const string Merged = "fuso";
        public const string KeptAsProject = "ramo-di-progetto";

        [JsonPropertyName("mde_round_end")] public int Format { get; set; } = 1;
        [JsonPropertyName("at")] public DateTime At { get; set; }
        [JsonPropertyName("by")] public string By { get; set; }
        /// <summary><see cref="Merged"/> o <see cref="KeptAsProject"/>.</summary>
        [JsonPropertyName("how")] public string How { get; set; }
        /// <summary>Fuso: il ramo in cui è entrato. Tenuto: il nome del ramo di progetto.</summary>
        [JsonPropertyName("branch")] public string Branch { get; set; }
        /// <summary>Il commit: la fusione, o la punta del ramo tenuto.</summary>
        [JsonPropertyName("commit")] public string Commit { get; set; }
    }

    public class RoundState
    {
        /// <summary>Come è finito il ramo del giro; null finché non è finito.</summary>
        public RoundEnding Ended { get; set; }

        public RoundHeader Header { get; set; }
        /// <summary>Null finché il giro non è annullato.</summary>
        public RoundCancellation Cancelled { get; set; }
        public Dictionary<string, StepRecord> Steps { get; } = new();

        public StepRecord Record(string stepId) => Steps.TryGetValue(stepId, out var r) ? r : null;

        /// <summary>Il giro è nato dall'avvio del workflow (01/12/2026), non dal lancio a mano di un agente.</summary>
        public bool StartedFromWorkflow => Header?.Values != null;

        /// <summary>Gli entry point dati l'ultima volta che il passo è stato avviato; null se non ne ha.</summary>
        public IReadOnlyDictionary<string, string> EntriesOf(string stepId)
            => EventsOf(stepId).LastOrDefault(e => e.Type == RoundEventType.Started && e.Inputs != null)?.Inputs;

        /// <summary>L'evento chiude il passo: una conclusione, o una consegna approvata (stesso giro e tentativo).</summary>
        private static bool Finishes(StepRecord record, RoundEvent e)
            => e.Type == RoundEventType.Done
               || e.Type == RoundEventType.Delivered && record.Events.Any(a => a.Type == RoundEventType.Approved && a.Round == e.Round && a.Attempt == e.Attempt);

        public IEnumerable<RoundEvent> EventsOf(string stepId) => Record(stepId)?.Events ?? Enumerable.Empty<RoundEvent>();

        /// <summary>
        /// Le variabili del giro: i valori dati al lancio (evento <see cref="RoundEventType.Started"/> del passo che apre il
        /// giro, dal 30/11/2026) e quelli dei pulsanti premuti. Se lo stesso nome arriva due volte vince il primo: un giro
        /// è su un bando, e un secondo pulsante apre un altro giro (lo decide l'esecutore), non cambia questo.
        /// </summary>
        public IReadOnlyDictionary<string, string> Variables
        {
            get
            {
                var values = new Dictionary<string, string>(StringComparer.Ordinal);
                // Le variabili iniziali, date all'avvio del workflow, vengono prima di tutto.
                foreach (var kv in Header?.Values ?? new Dictionary<string, string>())
                    values.TryAdd(kv.Key, kv.Value);
                foreach (var e in Steps.Values.SelectMany(s => s.Events)
                                              .Where(e => (e.Type == RoundEventType.Replied || e.Type == RoundEventType.Started) && e.Values != null)
                                              .OrderBy(e => e.Type == RoundEventType.Started ? 0 : 1)
                                              .ThenBy(e => e.At))
                    foreach (var kv in e.Values)
                        values.TryAdd(kv.Key, kv.Value);

                // I valori calcolati (v4, 30/11/2026): valgono a passo finito — una conclusione, o una consegna approvata — e
                // in un rifacimento vale l'ultimo tentativo approvato.
                var computed = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (var e in Steps.Values.SelectMany(s => s.Events.Where(e => e.Values != null && Finishes(s, e)))
                                              .OrderBy(e => e.Round).ThenBy(e => e.Attempt).ThenBy(e => e.At))
                    foreach (var kv in e.Values)
                        computed[kv.Key] = kv.Value;
                foreach (var kv in computed) values.TryAdd(kv.Key, kv.Value);
                return values;
            }
        }
    }
}
