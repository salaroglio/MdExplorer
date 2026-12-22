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
        /// <summary>Il passo aspetta che il responsabile del suo agente lo avvii.</summary>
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
        /// <summary>
        /// «Torna al passo» (D17, 06/12/2026): un passo che dipende da un passo rifatto ha chiesto al suo responsabile «Rifai o
        /// tieni?». Porta il ritorno in <see cref="RoundEvent.Note"/> e il tentativo già fatto.
        /// </summary>
        public const string Rechecked = "rechecked";
        /// <summary>D17: il responsabile ha risposto «Tieni il mio lavoro»: il tentativo già fatto vale anche dopo il ritorno.</summary>
        public const string Kept = "kept";

        public static readonly string[] All = { Held, Started, Delivered, Approved, Rejected, Done, Declined, Failed, Replied, Assigned, Asked, Rechecked, Kept };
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
    /// <summary>
    /// «Torna al passo» (D17, 06/12/2026): dalla consegna di <see cref="From"/> si torna a <see cref="To"/>, con una nota. Scritto
    /// una volta, da chi torna indietro, in un file suo: i file dei passi restano di chi ne risponde.
    /// </summary>
    public class RoundReturn
    {
        [JsonPropertyName("mde_round_return")] public int Format { get; set; } = 1;
        /// <summary>Ordinabile nel tempo (è anche il nome del file).</summary>
        [JsonPropertyName("id")] public string Id { get; set; }
        [JsonPropertyName("at")] public DateTime At { get; set; }
        [JsonPropertyName("by")] public string By { get; set; }
        /// <summary>Il passo dalla cui consegna si è tornati indietro.</summary>
        [JsonPropertyName("from")] public string From { get; set; }
        /// <summary>Il passo che si rifà.</summary>
        [JsonPropertyName("to")] public string To { get; set; }
        [JsonPropertyName("note")] public string Note { get; set; }
        /// <summary>
        /// I passi che ricominciano (quello a cui si torna, quello da cui si torna, quelli dopo che erano in corso), con il primo
        /// tentativo che conta: i tentativi di prima non valgono più.
        /// </summary>
        [JsonPropertyName("reopened")] public Dictionary<string, int> Reopened { get; set; } = new();
        /// <summary>I passi dopo, già fatti: il tentativo fatto. Li decide chi ne risponde, se un loro ingresso cambia.</summary>
        [JsonPropertyName("affected")] public Dictionary<string, int> Affected { get; set; } = new();
    }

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

    /// <summary>
    /// La presa di uno step aperto (17/12/2026, «il primo disponibile»): chi risponde dell'agente ha premuto «Avvia». Un file per
    /// persona (<c>&lt;step&gt;.&lt;persona&gt;.presa</c>), perché ogni file del registro abbia un solo scrittore; vince la prima presa
    /// entrata nella storia del registro.
    /// </summary>
    public class RoundClaim
    {
        public string Step { get; set; }
        public string By { get; set; }
        public DateTime At { get; set; }
        /// <summary>Il nome del file, per ordinarle come la storia del registro.</summary>
        [System.Text.Json.Serialization.JsonIgnore]
        public string File { get; set; }
    }

    /// <summary>
    /// Il giro archiviato, o riportato in posta (22/12/2026): vale per tutto il progetto, con chi e quando. Un file nuovo ogni
    /// volta (<c>archivio-&lt;id&gt;.giro</c>), così due persone non scrivono mai lo stesso; vale l'ultimo.
    /// </summary>
    public class RoundArchiving
    {
        [JsonPropertyName("mde_round_archive")] public int Format { get; set; } = 1;
        /// <summary>Ordinabile nel tempo (è anche nel nome del file).</summary>
        [JsonPropertyName("id")] public string Id { get; set; }
        [JsonPropertyName("at")] public DateTime At { get; set; }
        [JsonPropertyName("by")] public string By { get; set; }
        /// <summary>Vero = archiviato; falso = riportato in posta.</summary>
        [JsonPropertyName("archived")] public bool Archived { get; set; }
        /// <summary>
        /// Quanti eventi aveva il giro in quel momento: se poi ne ha di più è ripartito, e torna in posta. Si conta invece di
        /// confrontare le ore, perché gli orologi di due computer non sono d'accordo.
        /// </summary>
        [JsonPropertyName("events")] public int Events { get; set; }
    }

    /// <summary>
    /// Ciò che un agente ha scritto alla persona durante uno step (22/12/2026), intero: il registro non taglia mai un
    /// messaggio, al più segnala che è lungo (<see cref="IsLong"/>). Un file per messaggio, <c>messaggio-&lt;id&gt;.giro</c>.
    /// </summary>
    public class RoundMessage
    {
        /// <summary>Da qui in su (byte) il messaggio si segnala come molto lungo. Si salva lo stesso, intero. La posta ne rifiuta uno oltre i 32.768 caratteri.</summary>
        public const int LongFrom = 16 * 1024;

        [JsonPropertyName("mde_round_message")] public int Format { get; set; } = 1;
        /// <summary>L'id del messaggio nella posta del computer su cui è nato: lì non si mostra due volte.</summary>
        [JsonPropertyName("id")] public Guid Id { get; set; }
        [JsonPropertyName("at")] public DateTime At { get; set; }
        [JsonPropertyName("step")] public string Step { get; set; }
        [JsonPropertyName("round")] public int Round { get; set; } = 1;
        [JsonPropertyName("attempt")] public int Attempt { get; set; } = 1;
        [JsonPropertyName("run")] public string Run { get; set; }
        [JsonPropertyName("agent")] public string Agent { get; set; }
        [JsonPropertyName("body")] public string Body { get; set; }
        /// <summary>I testi dei pulsanti proposti. Quello premuto è nell'evento <see cref="RoundEventType.Replied"/>.</summary>
        [JsonPropertyName("replies")] public List<string> Replies { get; set; }

        [JsonIgnore] public int Bytes => System.Text.Encoding.UTF8.GetByteCount(Body ?? "");
        [JsonIgnore] public bool IsLong => Bytes >= LongFrom;

        /// <summary>I KB di un testo molto lungo; null se non lo è.</summary>
        public static int? LongKb(string body)
            => System.Text.Encoding.UTF8.GetByteCount(body ?? "") is var bytes && bytes >= LongFrom ? bytes / 1024 : null;
    }

    public class RoundState
    {
        /// <summary>Le archiviazioni del giro, dalla prima all'ultima.</summary>
        public List<RoundArchiving> Archivings { get; } = new();

        /// <summary>Tutti gli eventi scritti finora: serve a capire se un giro archiviato è ripartito.</summary>
        public int EventCount => Steps.Values.Sum(s => s.Events.Count) + Returns.Count;

        /// <summary>
        /// L'archiviazione in vigore; null se il giro è in posta: mai archiviato, riportato in posta o ripartito dopo. Un giro
        /// annullato non riparte: un evento arrivato tardi non lo riporta in posta.
        /// </summary>
        public RoundArchiving ArchivedBy
            => Archivings.LastOrDefault() is { Archived: true } last && (Cancelled != null || EventCount <= last.Events) ? last : null;

        /// <summary>Come è finito il ramo del giro; null finché non è finito.</summary>
        public RoundEnding Ended { get; set; }

        public RoundHeader Header { get; set; }
        /// <summary>Null finché il giro non è annullato.</summary>
        public RoundCancellation Cancelled { get; set; }
        /// <summary>I file dei passi così come sono scritti: tutti i tentativi, anche quelli che un ritorno ha superato.</summary>
        public Dictionary<string, StepRecord> Steps { get; } = new();
        /// <summary>I ritorni a un passo precedente (D17), dal primo all'ultimo.</summary>
        public List<RoundReturn> Returns { get; } = new();

        /// <summary>Le prese degli step aperti, nell'ordine in cui sono entrate nella storia del registro (chi le carica le ordina).</summary>
        public List<RoundClaim> Claims { get; } = new();
        /// <summary>
        /// Le prese sono già filtrate (solo quelle pubblicate) e in ordine di storia: chi le ordina lo segna, e non si rifà
        /// per lo stesso giro caricato. Non si scrive.
        /// </summary>
        [System.Text.Json.Serialization.JsonIgnore] public bool ClaimsOrdered { get; set; }

        public StepRecord Record(string stepId) => Steps.TryGetValue(stepId, out var r) ? r : null;

        /// <summary>Il primo tentativo che conta per il passo: 1, o quello da cui l'ultimo ritorno l'ha fatto ricominciare.</summary>
        public int FloorOf(string stepId)
            => Returns.Select(r => r.Reopened.TryGetValue(stepId, out var f) ? f : 1).DefaultIfEmpty(1).Max();

        /// <summary>L'ultimo ritorno che riguarda il passo (lo fa ricominciare, o lo trova già fatto); null se nessuno.</summary>
        public RoundReturn LastReturnFor(string stepId)
            => Returns.LastOrDefault(r => r.Reopened.ContainsKey(stepId) || r.Affected.ContainsKey(stepId));

        /// <summary>Il tentativo più alto scritto per il passo, anche fra quelli superati (0 se nessuno).</summary>
        public int MaxAttemptOf(string stepId) => Record(stepId)?.Events.Select(e => e.Attempt).DefaultIfEmpty(0).Max() ?? 0;

        /// <summary>Il giro è nato dall'avvio del workflow (01/12/2026), non dal lancio a mano di un agente.</summary>
        public bool StartedFromWorkflow => Header?.Values != null;

        /// <summary>Gli entry point dati l'ultima volta che il passo è stato avviato; null se non ne ha.</summary>
        public IReadOnlyDictionary<string, string> EntriesOf(string stepId)
            => EventsOf(stepId).LastOrDefault(e => e.Type == RoundEventType.Started && e.Inputs != null)?.Inputs;

        /// <summary>L'evento chiude il passo: una conclusione, o una consegna approvata (stesso giro e tentativo).</summary>
        private static bool Finishes(IReadOnlyCollection<RoundEvent> events, RoundEvent e)
            => e.Type == RoundEventType.Done
               || e.Type == RoundEventType.Delivered && events.Any(a => a.Type == RoundEventType.Approved && a.Round == e.Round && a.Attempt == e.Attempt);

        /// <summary>Gli eventi del passo che contano: quelli dei tentativi superati da un ritorno (D17) restano scritti ma non valgono.</summary>
        public IEnumerable<RoundEvent> EventsOf(string stepId)
        {
            var floor = FloorOf(stepId);
            return (Record(stepId)?.Events ?? Enumerable.Empty<RoundEvent>()).Where(e => e.Attempt >= floor);
        }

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
                // I valori dati al lancio restano anche se un ritorno rifà il passo di lancio; i pulsanti e i valori calcolati
                // valgono solo per i tentativi che contano (D17).
                foreach (var e in Steps.Values.SelectMany(s => s.Events.Where(e => e.Type == RoundEventType.Started)
                                                               .Concat(EventsOf(s.Step).Where(e => e.Type == RoundEventType.Replied)))
                                              .Where(e => e.Values != null)
                                              .OrderBy(e => e.Type == RoundEventType.Started ? 0 : 1)
                                              .ThenBy(e => e.At))
                    foreach (var kv in e.Values)
                        values.TryAdd(kv.Key, kv.Value);

                // I valori calcolati (v4, 30/11/2026): valgono a passo finito — una conclusione, o una consegna approvata — e
                // in un rifacimento vale l'ultimo tentativo approvato.
                var computed = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (var e in Steps.Values.Select(s => EventsOf(s.Step).ToList()).SelectMany(list => list.Where(e => e.Values != null && Finishes(list, e)))
                                              .OrderBy(e => e.Round).ThenBy(e => e.Attempt).ThenBy(e => e.At))
                    foreach (var kv in e.Values)
                        computed[kv.Key] = kv.Value;
                foreach (var kv in computed) values.TryAdd(kv.Key, kv.Value);
                return values;
            }
        }
    }
}
