using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using MdExplorer.Features.Services;

namespace MdExplorer.Features.Agents.Workflow.Scheduler
{
    /// <summary>
    /// Il registro dei giri su disco, dentro il progetto (quindi in git, W16):
    /// <code>
    /// .mde/giri/&lt;giro&gt;/giro.json      chi ha lanciato: id, workflow, quando, chi
    /// .mde/giri/&lt;giro&gt;/&lt;passo&gt;.json   gli eventi di quel passo
    /// .mde/giri/&lt;giro&gt;/&lt;passo&gt;.approvazione   le decisioni di chi approva per ruolo (approval.by)
    /// .mde/giri/&lt;giro&gt;/annullato.giro      chi l'ha annullato, quando e perché (se è annullato)
    /// .mde/giri/&lt;giro&gt;/messaggio-&lt;id&gt;.giro   ciò che un agente ha scritto alla persona durante uno step
    /// .mde/giri/&lt;giro&gt;/archivio-&lt;id&gt;.giro    chi l'ha archiviato o riportato in posta, e quando
    /// </code>
    /// Un file per passo perché ogni file abbia <b>un solo scrittore</b>, il computer del responsabile del passo: due
    /// computer non scrivono mai lo stesso file, e git unisce i loro commit senza conflitti. Gli eventi si aggiungono
    /// soltanto. La lettura è a tolleranza zero: un file che non si capisce è un errore con il suo nome, mai ignorato.
    /// </summary>
    public static class RoundLedger
    {
        public const string Folder = ".mde/giri";
        public const string HeaderFile = "giro.json";
        /// <summary>
        /// Il workflow con cui il giro è nato, testo com'era (16/10/2026): il giro va avanti con quello anche se il workflow
        /// cambia. Non è <c>.json</c> di proposito: i passi sono i <c>*.json</c> della cartella, e un computer con una versione
        /// di MdExplorer di prima questo file lo ignora senza confonderlo con un passo.
        /// </summary>
        public const string WorkflowSnapshotFile = "workflow.snapshot";
        /// <summary>
        /// Le interfacce delle schede con cui il giro è nato (workflow v3, 17/10/2026): uscite, documenti letti e ingressi
        /// dei lavori, uniti al workflow. Una scheda cambiata a giro aperto non cambia il giro.
        /// </summary>
        public const string CardsSnapshotFile = "schede.snapshot";

        /// <summary>
        /// Le decisioni sul passo di chi lo approva per ruolo (<c>approval.by</c>, workflow v3 F5): chi approva non è chi
        /// risponde dell'agente, e scrive un suo file perché ogni file abbia un solo scrittore. Non è <c>.json</c>: i passi sono
        /// i <c>*.json</c> della cartella. Alla lettura le decisioni entrano negli eventi del passo.
        /// </summary>
        public const string DecisionsExtension = ".approvazione";

        /// <summary>
        /// L'annullamento del giro (30/11/2026). Non è <c>.json</c> per la stessa ragione delle copie: i passi sono i
        /// <c>*.json</c> della cartella, e un MdExplorer di prima lo ignora invece di prenderlo per un passo.
        /// </summary>
        public const string CancellationFile = "annullato.giro";

        /// <summary>
        /// Come è finito il ramo di un giro che ne aveva uno suo (F5 del ramo del workflow, 06/12/2026): fuso nel ramo di
        /// partenza, o tenuto come ramo di progetto. Non è <c>.json</c> per la stessa ragione dell'annullamento.
        /// </summary>
        public const string EndingFile = "fine.giro";

        /// <summary>La presa di uno step aperto: <c>&lt;step&gt;.&lt;persona&gt;.presa</c>, una per persona (17/12/2026).</summary>
        public const string ClaimExtension = ".presa";

        /// <summary>
        /// Il nome del file della presa di <paramref name="email"/> sullo step: <c>&lt;step&gt;.&lt;impronta&gt;.presa</c>, con le
        /// prime 12 cifre dello SHA-256 dell'email in minuscolo. Due email diverse non danno lo stesso nome (con i caratteri
        /// sostituiti, «mario.rossi» e «mario-rossi» si scontravano).
        /// </summary>
        public static string ClaimFile(string stepId, string email)
        {
            if (string.IsNullOrWhiteSpace(email)) throw new ArgumentException(UiText.Say("Manca chi prende lo step.", "Who takes the step is missing."));
            return stepId + "." + MdExplorer.Features.Federation.FederationRoom.ComputeUserId(email) + ClaimExtension;
        }

        /// <summary>Scrive la presa di <paramref name="claim"/>.By sullo step. Se c'è già, resta quella di prima.</summary>
        public static RoundClaim Claim(string projectRoot, string roundId, RoundClaim claim)
        {
            if (claim == null) throw new ArgumentNullException(nameof(claim));
            var folder = RoundFolder(projectRoot, roundId);
            if (!File.Exists(Path.Combine(folder, HeaderFile)))
                throw new InvalidOperationException(UiText.Say($"Il giro '{roundId}' non esiste: va aperto prima di scriverci.", $"The round '{roundId}' does not exist: it must be opened before writing to it."));
            if (string.IsNullOrWhiteSpace(claim.Step) || !RoundId.IsMatch(claim.Step))
                throw new ArgumentException(UiText.Say($"'{claim.Step}' non è l'id di uno step.", $"'{claim.Step}' is not a step id."));
            var file = Path.Combine(folder, ClaimFile(claim.Step, claim.By));
            if (File.Exists(file)) { var old = Read<RoundClaim>(file); old.File = Path.GetFileName(file); return old; }
            WriteAtomically(file, JsonSerializer.Serialize(claim, Strict));
            claim.File = Path.GetFileName(file);
            return claim;
        }

        /// <summary>I ritorni a un passo precedente (D17): <c>ritorno-&lt;id&gt;.giro</c>, uno per ritorno, scritti da chi torna indietro.</summary>
        public const string ReturnPrefix = "ritorno-";
        public const string ReturnExtension = ".giro";

        /// <summary>Le archiviazioni del giro (22/12/2026). Un MdExplorer di prima le ignora, come i messaggi.</summary>
        public const string ArchivingPrefix = "archivio-";
        /// <summary>I messaggi degli agenti alla persona (22/12/2026).</summary>
        public const string MessagePrefix = "messaggio-";

        /// <summary>Un id ordinabile nel tempo, unico anche fra due computer nello stesso istante.</summary>
        public static string NewReturnId(DateTime when, Random random = null)
            => when.ToUniversalTime().ToString("yyyyMMdd't'HHmmssfff", System.Globalization.CultureInfo.InvariantCulture)
               + "-" + (random ?? Random.Shared).Next(0x10000).ToString("x4");

        private static readonly Regex RoundId = new(@"^[a-z0-9]+(-[a-z0-9]+)*$", RegexOptions.Compiled);

        private static readonly JsonSerializerOptions Strict = new()
        {
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
            WriteIndented = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        };

        /// <summary>La cartella di un giro, assoluta.</summary>
        public static string RoundFolder(string projectRoot, string roundId)
        {
            if (string.IsNullOrWhiteSpace(roundId) || !RoundId.IsMatch(roundId))
                throw new ArgumentException(UiText.Say($"'{roundId}' non è l'id di un giro (minuscole, cifre e trattini).", $"'{roundId}' is not a round id (lowercase letters, digits and hyphens)."));
            return Path.Combine(projectRoot, Folder.Replace('/', Path.DirectorySeparatorChar), roundId);
        }

        /// <summary>
        /// Un id nuovo, leggibile nella cartella e nella storia di git: data, nome del workflow, sei caratteri a caso
        /// (due giri dello stesso workflow nello stesso giorno, su due computer, non si scontrano).
        /// </summary>
        public static string NewRoundId(string workflowPath, DateTime when, Random random = null)
        {
            var name = Path.GetFileName(workflowPath ?? "giro");
            name = name.EndsWith(WorkflowFile.Extension, StringComparison.OrdinalIgnoreCase) ? name[..^WorkflowFile.Extension.Length] : Path.GetFileNameWithoutExtension(name);
            var slug = Regex.Replace(name.ToLowerInvariant(), "[^a-z0-9]+", "-").Trim('-');
            if (slug.Length == 0) slug = "giro";
            random ??= Random.Shared;
            var suffix = string.Concat(Enumerable.Range(0, 6).Select(_ => "0123456789abcdef"[random.Next(16)]));
            return $"{when:yyyy-MM-dd}-{slug}-{suffix}";
        }

        /// <summary>Apre un giro: scrive <c>giro.json</c>. Un giro che esiste già non si riapre.</summary>
        public static RoundHeader Open(string projectRoot, RoundHeader header)
        {
            var folder = RoundFolder(projectRoot, header.Id);
            var file = Path.Combine(folder, HeaderFile);
            if (File.Exists(file))
                throw new InvalidOperationException(UiText.Say($"Il giro '{header.Id}' esiste già.", $"The round '{header.Id}' already exists."));
            Directory.CreateDirectory(folder);
            WriteAtomically(file, JsonSerializer.Serialize(header, Strict));
            return header;
        }

        /// <summary>Salva il workflow con cui nasce il giro. Una volta sola: la versione del giro non cambia più.</summary>
        public static void SaveWorkflowSnapshot(string projectRoot, string roundId, string workflowJson) =>
            SaveSnapshot(projectRoot, roundId, WorkflowSnapshotFile, workflowJson);

        /// <summary>Il workflow con cui il giro è nato, o null per un giro aperto prima che si salvasse (vale quello attuale).</summary>
        public static string LoadWorkflowSnapshot(string projectRoot, string roundId) =>
            LoadSnapshot(projectRoot, roundId, WorkflowSnapshotFile);

        /// <summary>Salva le schede con cui nasce il giro, accanto al workflow. Una volta sola, come il workflow.</summary>
        public static void SaveCardsSnapshot(string projectRoot, string roundId, string cardsJson) =>
            SaveSnapshot(projectRoot, roundId, CardsSnapshotFile, cardsJson);

        /// <summary>Le schede con cui il giro è nato, o null se il giro non le ha salvate.</summary>
        public static string LoadCardsSnapshot(string projectRoot, string roundId) =>
            LoadSnapshot(projectRoot, roundId, CardsSnapshotFile);

        /// <summary>
        /// Sostituisce workflow e schede del giro con quelli di adesso («Il passo in vista», D8): l'unico caso in cui la
        /// versione del giro cambia, quando chi risponde di un passo fa una modifica chiesta a giro aperto.
        /// </summary>
        public static void ReplaceSnapshots(string projectRoot, string roundId, string workflowJson, string cardsJson)
        {
            SaveSnapshot(projectRoot, roundId, WorkflowSnapshotFile, workflowJson, replace: true);
            SaveSnapshot(projectRoot, roundId, CardsSnapshotFile, cardsJson, replace: true);
        }

        private static void SaveSnapshot(string projectRoot, string roundId, string name, string text, bool replace = false)
        {
            var folder = RoundFolder(projectRoot, roundId);
            if (!File.Exists(Path.Combine(folder, HeaderFile)))
                throw new InvalidOperationException(UiText.Say($"Il giro '{roundId}' non esiste: va aperto prima di salvarne il workflow.", $"The round '{roundId}' does not exist: it must be opened before saving its workflow."));
            var file = Path.Combine(folder, name);
            if (File.Exists(file) && !replace) return;
            // Il testo esatto, senza l'a capo che gli altri file del registro aggiungono: è una copia, non un file nostro.
            var aside = file + ".scrittura";
            File.WriteAllText(aside, text ?? throw new ArgumentNullException(nameof(text)), new UTF8Encoding(false));
            File.Move(aside, file, overwrite: true);
        }

        private static string LoadSnapshot(string projectRoot, string roundId, string name)
        {
            var file = Path.Combine(RoundFolder(projectRoot, roundId), name);
            return File.Exists(file) ? File.ReadAllText(file) : null;
        }

        /// <summary>
        /// Aggiunge un evento al file del passo (creandolo se serve). Chi chiama deve essere il computer del responsabile del
        /// passo: è ciò che tiene un solo scrittore per file.
        /// </summary>
        public static StepRecord Append(string projectRoot, string roundId, string stepId, string agent, RoundEvent evt)
        {
            if (evt == null) throw new ArgumentNullException(nameof(evt));
            if (!RoundEventType.All.Contains(evt.Type))
                throw new ArgumentException(UiText.Say($"'{evt.Type}' non è un evento di uno step.", $"'{evt.Type}' is not a step event."));
            var folder = RoundFolder(projectRoot, roundId);
            if (!File.Exists(Path.Combine(folder, HeaderFile)))
                throw new InvalidOperationException(UiText.Say($"Il giro '{roundId}' non esiste: va aperto prima di scriverci.", $"The round '{roundId}' does not exist: it must be opened before writing to it."));
            if (string.IsNullOrWhiteSpace(stepId) || !RoundId.IsMatch(stepId) || stepId + ".json" == HeaderFile)
                throw new ArgumentException(UiText.Say($"'{stepId}' non è l'id di uno step.", $"'{stepId}' is not a step id."));

            var file = Path.Combine(folder, stepId + ".json");
            var record = File.Exists(file) ? ReadStep(file) : new StepRecord { Step = stepId, Agent = agent };
            record.Events.Add(evt);
            WriteAtomically(file, JsonSerializer.Serialize(record, Strict));
            return record;
        }

        /// <summary>
        /// Aggiunge una decisione (approvato o rifiutato) al file delle approvazioni del passo. Chi chiama è il computer di chi
        /// approva per ruolo: il file del passo resta del responsabile dell'agente.
        /// </summary>
        public static StepRecord AppendDecision(string projectRoot, string roundId, string stepId, RoundEvent evt)
        {
            if (evt == null) throw new ArgumentNullException(nameof(evt));
            if (evt.Type != RoundEventType.Approved && evt.Type != RoundEventType.Rejected)
                throw new ArgumentException(UiText.Say($"'{evt.Type}' non è una decisione: chi approva scrive solo approvato o rifiutato.", $"'{evt.Type}' is not a decision: the approver writes only approved or rejected."));
            var folder = RoundFolder(projectRoot, roundId);
            if (!File.Exists(Path.Combine(folder, HeaderFile)))
                throw new InvalidOperationException(UiText.Say($"Il giro '{roundId}' non esiste: va aperto prima di scriverci.", $"The round '{roundId}' does not exist: it must be opened before writing to it."));
            if (string.IsNullOrWhiteSpace(stepId) || !RoundId.IsMatch(stepId))
                throw new ArgumentException(UiText.Say($"'{stepId}' non è l'id di uno step.", $"'{stepId}' is not a step id."));
            var file = Path.Combine(folder, stepId + DecisionsExtension);
            var record = File.Exists(file) ? ReadDecisions(file) : new StepRecord { Step = stepId };
            record.Events.Add(evt);
            WriteAtomically(file, JsonSerializer.Serialize(record, Strict));
            return record;
        }

        /// <summary>
        /// Annulla il giro: scrive <c>annullato.giro</c>. Una volta sola: se è già annullato resta l'annullamento di prima,
        /// che viene restituito.
        /// </summary>
        public static RoundCancellation Cancel(string projectRoot, string roundId, RoundCancellation cancellation)
        {
            if (cancellation == null) throw new ArgumentNullException(nameof(cancellation));
            var folder = RoundFolder(projectRoot, roundId);
            if (!File.Exists(Path.Combine(folder, HeaderFile)))
                throw new InvalidOperationException(UiText.Say($"Il giro '{roundId}' non esiste: non c'è niente da annullare.", $"The round '{roundId}' does not exist: there is nothing to cancel."));
            var file = Path.Combine(folder, CancellationFile);
            if (File.Exists(file)) return Read<RoundCancellation>(file);
            WriteAtomically(file, JsonSerializer.Serialize(cancellation, Strict));
            return cancellation;
        }

        /// <summary>Scrive come è finito il ramo del giro. Una volta sola: se c'è già, resta quella di prima, che viene restituita.</summary>
        public static RoundEnding End(string projectRoot, string roundId, RoundEnding ending)
        {
            if (ending == null) throw new ArgumentNullException(nameof(ending));
            var folder = RoundFolder(projectRoot, roundId);
            if (!File.Exists(Path.Combine(folder, HeaderFile)))
                throw new InvalidOperationException(UiText.Say($"Il giro '{roundId}' non esiste.", $"The round '{roundId}' does not exist."));
            var file = Path.Combine(folder, EndingFile);
            if (File.Exists(file)) return Read<RoundEnding>(file);
            WriteAtomically(file, JsonSerializer.Serialize(ending, Strict));
            return ending;
        }

        /// <summary>Scrive un ritorno a un passo precedente (D17). Un file nuovo per ritorno: niente si riscrive.</summary>
        public static RoundReturn Return(string projectRoot, string roundId, RoundReturn back)
        {
            if (back == null) throw new ArgumentNullException(nameof(back));
            if (string.IsNullOrWhiteSpace(back.Id) || !RoundId.IsMatch(back.Id))
                throw new ArgumentException(UiText.Say($"'{back.Id}' non è l'id di un ritorno.", $"'{back.Id}' is not a return id."));
            var folder = RoundFolder(projectRoot, roundId);
            if (!File.Exists(Path.Combine(folder, HeaderFile)))
                throw new InvalidOperationException(UiText.Say($"Il giro '{roundId}' non esiste.", $"The round '{roundId}' does not exist."));
            var file = Path.Combine(folder, ReturnPrefix + back.Id + ReturnExtension);
            if (File.Exists(file)) throw new InvalidOperationException(UiText.Say($"Il ritorno '{back.Id}' c'è già.", $"The return '{back.Id}' already exists."));
            WriteAtomically(file, JsonSerializer.Serialize(back, Strict));
            return back;
        }

        /// <summary>Archivia il giro per tutto il progetto, o lo riporta in posta. Un file nuovo ogni volta: niente si riscrive.</summary>
        public static RoundArchiving Archive(string projectRoot, string roundId, string by, bool archived, DateTime when)
        {
            var state = Load(projectRoot, roundId);
            // Sempre dopo l'ultima che si conosce, anche se l'orologio di questo computer è indietro.
            var last = state.Archivings.LastOrDefault();
            var at = when.ToUniversalTime();
            if (last != null && at <= last.At) at = last.At.AddMilliseconds(1);
            var mark = new RoundArchiving { Id = NewReturnId(at), At = at, By = by, Archived = archived, Events = state.EventCount };
            WriteAtomically(Path.Combine(RoundFolder(projectRoot, roundId), ArchivingPrefix + mark.Id + ReturnExtension), JsonSerializer.Serialize(mark, Strict));
            return mark;
        }

        /// <summary>Il giro è stato archiviato o riportato in posta almeno una volta (senza leggere il giro).</summary>
        public static bool HasArchivings(string projectRoot, string roundId)
            => Directory.EnumerateFiles(RoundFolder(projectRoot, roundId), ArchivingPrefix + "*" + ReturnExtension).Any();

        /// <summary>Scrive nel giro ciò che un agente ha detto alla persona, intero. Lo stesso messaggio non si scrive due volte.</summary>
        public static void AddMessage(string projectRoot, string roundId, RoundMessage message)
        {
            if (message == null) throw new ArgumentNullException(nameof(message));
            if (message.Id == Guid.Empty) throw new ArgumentException(UiText.Say("Il messaggio non ha un id.", "The message has no id."));
            if (string.IsNullOrWhiteSpace(message.Step) || !RoundId.IsMatch(message.Step))
                throw new ArgumentException(UiText.Say($"'{message.Step}' non è l'id di uno step.", $"'{message.Step}' is not a step id."));
            var folder = RoundFolder(projectRoot, roundId);
            if (!File.Exists(Path.Combine(folder, HeaderFile)))
                throw new InvalidOperationException(UiText.Say($"Il giro '{roundId}' non esiste.", $"The round '{roundId}' does not exist."));
            var file = Path.Combine(folder, MessagePrefix + message.Id.ToString("D") + ReturnExtension);
            if (!File.Exists(file)) WriteAtomically(file, JsonSerializer.Serialize(message, Strict));
        }

        /// <summary>I messaggi del giro, dal primo all'ultimo. A parte da <see cref="Load"/>, che si chiama di continuo.</summary>
        public static IReadOnlyList<RoundMessage> Messages(string projectRoot, string roundId)
        {
            var folder = RoundFolder(projectRoot, roundId);
            if (!Directory.Exists(folder)) return Array.Empty<RoundMessage>();
            return Directory.EnumerateFiles(folder, MessagePrefix + "*" + ReturnExtension).Select(Read<RoundMessage>)
                .OrderBy(m => m.At).ThenBy(m => m.Id).ToList();
        }

        /// <summary>Legge un giro intero. Un file che non si capisce solleva, con il suo nome.</summary>
        public static RoundState Load(string projectRoot, string roundId)
        {
            var folder = RoundFolder(projectRoot, roundId);
            var headerFile = Path.Combine(folder, HeaderFile);
            if (!File.Exists(headerFile))
                throw new InvalidOperationException(UiText.Say($"Il giro '{roundId}' non esiste ({Relative(projectRoot, headerFile)}).", $"The round '{roundId}' does not exist ({Relative(projectRoot, headerFile)})."));

            var state = new RoundState { Header = Read<RoundHeader>(headerFile) };
            var cancelFile = Path.Combine(folder, CancellationFile);
            if (File.Exists(cancelFile)) state.Cancelled = Read<RoundCancellation>(cancelFile);
            var endFile = Path.Combine(folder, EndingFile);
            if (File.Exists(endFile)) state.Ended = Read<RoundEnding>(endFile);
            foreach (var file in Directory.EnumerateFiles(folder, ReturnPrefix + "*" + ReturnExtension).OrderBy(f => f, StringComparer.Ordinal))
            {
                var back = Read<RoundReturn>(file);
                if (ReturnPrefix + back.Id + ReturnExtension != Path.GetFileName(file))
                    throw new InvalidDataException(UiText.Say($"{Relative(projectRoot, file)}: l'id dentro ('{back.Id}') non è quello del nome del file.", $"{Relative(projectRoot, file)}: the id inside ('{back.Id}') is not the one in the file name."));
                state.Returns.Add(back);
            }
            foreach (var file in Directory.EnumerateFiles(folder, ArchivingPrefix + "*" + ReturnExtension).OrderBy(f => f, StringComparer.Ordinal))
                state.Archivings.Add(Read<RoundArchiving>(file));
            if (state.Header.Id != roundId)
                throw new InvalidDataException(UiText.Say($"{Relative(projectRoot, headerFile)}: l'id dentro ('{state.Header.Id}') non è quello della cartella ('{roundId}').", $"{Relative(projectRoot, headerFile)}: the id inside ('{state.Header.Id}') is not the folder's ('{roundId}')."));
            foreach (var file in Directory.EnumerateFiles(folder, "*.json").Where(f => Path.GetFileName(f) != HeaderFile).OrderBy(f => f, StringComparer.Ordinal))
            {
                var record = ReadStep(file);
                var expected = Path.GetFileNameWithoutExtension(file);
                if (record.Step != expected)
                    throw new InvalidDataException(UiText.Say($"{Relative(projectRoot, file)}: lo step dentro ('{record.Step}') non è quello del nome del file.", $"{Relative(projectRoot, file)}: the step inside ('{record.Step}') is not the one in the file name."));
                state.Steps[record.Step] = record;
            }
            foreach (var file in Directory.EnumerateFiles(folder, "*" + ClaimExtension).OrderBy(f => f, StringComparer.Ordinal))
            {
                var claim = Read<RoundClaim>(file);
                claim.File = Path.GetFileName(file);
                if (claim.File != ClaimFile(claim.Step ?? "", claim.By))
                    throw new InvalidDataException(UiText.Say($"{Relative(projectRoot, file)}: la presa dentro ('{claim.Step}', {claim.By}) non è quella del nome del file.", $"{Relative(projectRoot, file)}: the claim inside ('{claim.Step}', {claim.By}) does not match the file name."));
                state.Claims.Add(claim);
            }
            foreach (var file in Directory.EnumerateFiles(folder, "*" + DecisionsExtension).OrderBy(f => f, StringComparer.Ordinal))
            {
                var decisions = ReadDecisions(file);
                var expected = Path.GetFileName(file)[..^DecisionsExtension.Length];
                if (decisions.Step != expected)
                    throw new InvalidDataException(UiText.Say($"{Relative(projectRoot, file)}: lo step dentro ('{decisions.Step}') non è quello del nome del file.", $"{Relative(projectRoot, file)}: the step inside ('{decisions.Step}') is not the one in the file name."));
                if (!state.Steps.TryGetValue(expected, out var record))
                    throw new InvalidDataException(UiText.Say($"{Relative(projectRoot, file)}: decisioni su uno step che non ha consegnato niente.", $"{Relative(projectRoot, file)}: decisions on a step that has delivered nothing."));
                foreach (var decision in decisions.Events)
                {
                    // Subito dopo la consegna che giudica (stesso giro e tentativo): gli orologi di due computer non decidono l'ordine.
                    var delivered = record.Events.FindLastIndex(e => e.Type == RoundEventType.Delivered && e.Round == decision.Round && e.Attempt == decision.Attempt);
                    if (delivered < 0)
                        throw new InvalidDataException(UiText.Say($"{Relative(projectRoot, file)}: una decisione sul tentativo {decision.Attempt} del giro {decision.Round}, che non ha una consegna.", $"{Relative(projectRoot, file)}: a decision on attempt {decision.Attempt} of round {decision.Round}, which has no delivery."));
                    record.Events.Insert(delivered + 1, decision);
                }
            }
            return state;
        }

        /// <summary>Gli id dei giri presenti nel progetto.</summary>
        public static IReadOnlyList<string> RoundIds(string projectRoot)
        {
            var root = Path.Combine(projectRoot, Folder.Replace('/', Path.DirectorySeparatorChar));
            if (!Directory.Exists(root)) return Array.Empty<string>();
            return Directory.EnumerateDirectories(root)
                .Where(d => File.Exists(Path.Combine(d, HeaderFile)))
                .Select(Path.GetFileName)
                .Where(id => RoundId.IsMatch(id))
                .OrderBy(id => id, StringComparer.Ordinal)
                .ToList();
        }

        private static StepRecord ReadStep(string file)
        {
            var record = Read<StepRecord>(file);
            var unknown = record.Events?.FirstOrDefault(e => !RoundEventType.All.Contains(e?.Type));
            if (unknown != null)
                throw new InvalidDataException(UiText.Say($"{file}: '{unknown.Type}' non è un evento di uno step.", $"{file}: '{unknown.Type}' is not a step event."));
            record.Events ??= new List<RoundEvent>();
            return record;
        }

        private static StepRecord ReadDecisions(string file)
        {
            var record = Read<StepRecord>(file);
            record.Events ??= new List<RoundEvent>();
            var other = record.Events.FirstOrDefault(e => e?.Type != RoundEventType.Approved && e?.Type != RoundEventType.Rejected);
            if (other != null)
                throw new InvalidDataException(UiText.Say($"{file}: '{other?.Type}' non è una decisione di chi approva.", $"{file}: '{other?.Type}' is not an approver's decision."));
            return record;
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

        /// <summary>Scritto a parte e spostato al suo posto: chi osserva i file non lo vede mai a metà.</summary>
        private static void WriteAtomically(string file, string content)
        {
            var aside = file + ".scrittura";
            File.WriteAllText(aside, content + "\n", new UTF8Encoding(false));
            // Su Windows lo spostamento fallisce se in quell'istante un altro processo tiene aperto il file (git che
            // allinea il registro, un antivirus): è questione di millisecondi, quindi si riprova per un paio di secondi.
            // Finito il tempo l'errore sale: chi ha chiesto la scrittura deve saperlo.
            for (var attempt = 0; ; attempt++)
            {
                try { File.Move(aside, file, overwrite: true); return; }
                catch (Exception ex) when ((ex is UnauthorizedAccessException || ex is IOException) && attempt < 20)
                {
                    System.Threading.Thread.Sleep(100);
                }
            }
        }

        private static string Relative(string projectRoot, string file)
            => Path.GetRelativePath(projectRoot, file).Replace('\\', '/');
    }
}
