using System;
using System.Collections.Generic;
using System.Linq;

namespace MdExplorer.Features.Agents
{
    /// <summary>Skill di una Agent Card, forma neutra usata nel catalogo del registry.</summary>
    public class AgentRegistrySkill
    {
        public string Id { get; set; }
        public string Description { get; set; }
    }

    /// <summary>Una risposta dichiarata nella scheda (<c>a2a.replies</c>): vedi <c>AgentCardReply</c>.</summary>
    public class AgentRegistryReply
    {
        public string Id { get; set; }
        public string Label { get; set; }
        public string Description { get; set; }
        public string Message { get; set; }
    }

    /// <summary>
    /// Una card scoperta da una delle due sorgenti (file <c>.agent.md</c> o
    /// <c>IAlgorithmicAgent</c>) PRIMA della riconciliazione. Input del
    /// <see cref="AgentRegistryReconciler"/>.
    /// <para>
    /// <see cref="ParseError"/> non-null = questa scoperta è già invalida a monte
    /// (blocco a2a: malformato, nome non valido, ...): entrerà nel catalogo come
    /// esclusa, con quel motivo — salvo che la regola dei duplicati non lo sovrascriva.
    /// </para>
    /// </summary>
    public class DiscoveredAgentCard
    {
        /// <summary>
        /// La scheda di un agente LLM letta da <paramref name="agentFilePath"/>: cittadina se valida, esclusa con il motivo se
        /// no; null se non ha il blocco <c>a2a:</c> (non è un cittadino). La stessa lettura per la cartella del progetto e per il
        /// ramo di un giro (D16).
        /// </summary>
        public static DiscoveredAgentCard FromLlmCard(MdExplorer.Features.Yaml.Models.AgentCardParseResult parsed, string agentFilePath)
        {
            if (!parsed.HasA2aBlock) return null;
            if (!parsed.IsValid)
                return new DiscoveredAgentCard { Name = parsed.Card?.Name, Kind = "llm", AgentFilePath = agentFilePath, ParseError = parsed.RegistrationError };
            return new DiscoveredAgentCard
            {
                Name = parsed.Card.Name,
                Kind = "llm",
                AgentFilePath = agentFilePath,
                Role = parsed.Card.Role,
                Skills = parsed.Card.Skills?
                    .Select(s => new AgentRegistrySkill { Id = s.Id, Description = s.Description })
                    .ToList() ?? new List<AgentRegistrySkill>(),
                Tools = parsed.Tools ?? new List<string>(),
                RuntimeProvider = parsed.Runtime?.Provider,
                RuntimeModel = parsed.Runtime?.Model,
                AcceptsMessagesFrom = parsed.Card.AcceptsMessagesFrom ?? new List<string>(),
                MaxHops = parsed.Card.MaxHops,
                OnApprovalNotify = (parsed.Card.OnApprovalNotify ?? new List<string>())
                    .Select(n => n?.Trim()).Where(n => !string.IsNullOrEmpty(n))
                    .Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
                Summary = parsed.Card.Summary,
                DeclaresReplies = parsed.Card.Replies != null,
                Replies = (parsed.Card.Replies ?? new List<MdExplorer.Features.Yaml.Models.AgentCardReply>())
                    .Where(r => !string.IsNullOrWhiteSpace(r?.Id))
                    .Select(r => new AgentRegistryReply { Id = r.Id.Trim(), Label = r.Label, Description = r.Description, Message = r.Message })
                    .ToList(),
                // R3: impronta del blocco a2a: + tools: per la decadenza del trust.
                CurrentA2ABlockHash = AgentTrustHasher.ComputeHash(parsed.Card, parsed.Tools),
            };
        }

        /// <summary>Nome dichiarato (può essere null se il parsing è fallito prima del nome).</summary>
        public string Name { get; set; }

        /// <summary>"llm" | "algorithmic" (<c>AgentIdentity.KindEnum</c>).</summary>
        public string Kind { get; set; }

        /// <summary>Path del <c>.agent.md</c>; null per gli agenti algoritmici.</summary>
        public string AgentFilePath { get; set; }

        public string Role { get; set; }
        public IList<AgentRegistrySkill> Skills { get; set; } = new List<AgentRegistrySkill>();

        /// <summary>Motivo di invalidità già noto a monte; null se la scoperta è pulita.</summary>
        public string ParseError { get; set; }

        /// <summary>
        /// Hash CORRENTE del blocco <c>a2a:</c> + <c>tools:</c> (R3). Confrontato con
        /// quello memorizzato al trust: se differisce, il trust decade.
        /// </summary>
        public string CurrentA2ABlockHash { get; set; }

        /// <summary>Campo <c>tools:</c> dichiarato (per il dialog di trust: cosa CHIEDE l'agente).</summary>
        public IList<string> Tools { get; set; } = new List<string>();
        /// <summary>Provider richiesto dal blocco <c>runtime:</c> della card (vuoto = predefinito).</summary>
        public string RuntimeProvider { get; set; }

        /// <summary>Modello richiesto dal blocco <c>runtime:</c> della card (vuoto = predefinito).</summary>
        public string RuntimeModel { get; set; }


        /// <summary>Whitelist mittenti (<c>a2a.accepts_messages_from</c>); <c>["*"]</c> = chiunque.</summary>
        public IList<string> AcceptsMessagesFrom { get; set; } = new List<string>();

        /// <summary>Override del limite hop del destinatario (<c>a2a.max_hops</c>); null = default.</summary>
        public int? MaxHops { get; set; }

        /// <summary>
        /// Agenti che «Approva» può avvisare dopo una consegna di questo agente
        /// (<c>a2a.on_approval_notify</c>); vuota = nessun avviso.
        /// </summary>
        public IList<string> OnApprovalNotify { get; set; } = new List<string>();

        /// <summary>Che cosa fa l'agente, dalla sua scheda (<c>a2a.summary</c>): dichiarazione dell'autore, non verificata.</summary>
        public string Summary { get; set; }

        /// <summary>Le risposte che la persona può dare a questo agente (<c>a2a.replies</c>); vuota = nessuna.</summary>
        public IList<AgentRegistryReply> Replies { get; set; } = new List<AgentRegistryReply>();

        /// <summary>
        /// La scheda ha la voce <c>a2a.replies</c>, anche vuota (<c>replies: []</c> = «non chiedo niente alla persona»).
        /// Chi la dichiara non ha il campo libero di risposta: solo i suoi pulsanti, o nessuno.
        /// </summary>
        public bool DeclaresReplies { get; set; }

    }

    /// <summary>
    /// Identità già persistita in <c>AgentIdentity</c>, in forma neutra: il reconciler
    /// non tocca NHibernate, riceve solo i dati che gli servono per il merge del trust.
    /// </summary>
    public class ExistingIdentity
    {
        public Guid Id { get; set; }
        public string Name { get; set; }
        public bool Trusted { get; set; }
        public bool Enabled { get; set; }
        public string A2ABlockHash { get; set; }
    }

    /// <summary>
    /// Una voce del catalogo del registry (le "Pagine Gialle" del progetto): la card
    /// scoperta più lo stato di trust persistito. Se <see cref="RegistrationError"/> è
    /// non-null la voce è ESCLUSA dalla cittadinanza attiva (ma resta visibile in UI,
    /// fail-loud).
    /// </summary>
    public class AgentRegistryEntry
    {
        public string Name { get; set; }
        public string Kind { get; set; }
        public string AgentFilePath { get; set; }
        public string Role { get; set; }
        public IList<AgentRegistrySkill> Skills { get; set; } = new List<AgentRegistrySkill>();

        /// <summary>Tool dichiarati (<c>tools:</c>): il dialog di trust li mostra, evidenziando i pericolosi.</summary>
        public IList<string> Tools { get; set; } = new List<string>();
        /// <summary>Provider richiesto dal blocco <c>runtime:</c> della card (vuoto = predefinito).</summary>
        public string RuntimeProvider { get; set; }

        /// <summary>Modello richiesto dal blocco <c>runtime:</c> della card (vuoto = predefinito).</summary>
        public string RuntimeModel { get; set; }


        /// <summary>
        /// Whitelist dei mittenti che questo destinatario accetta (<c>accepts_messages_from</c>);
        /// <c>["*"]</c> = chiunque nel progetto. Enforce al send autenticato (§6): un mittente
        /// non in lista viene rifiutato. Vuota = nessuno (default-deny, la cittadinanza è read-only).
        /// </summary>
        public IList<string> AcceptsMessagesFrom { get; set; } = new List<string>();

        /// <summary>Override del limite hop conversazione del destinatario (<c>max_hops</c>); null = default.</summary>
        public int? MaxHops { get; set; }

        /// <summary>
        /// Agenti che «Approva» può avvisare dopo una consegna di questo agente
        /// (<c>a2a.on_approval_notify</c>); vuota = nessun avviso.
        /// </summary>
        public IList<string> OnApprovalNotify { get; set; } = new List<string>();

        /// <summary>Che cosa fa l'agente, dalla sua scheda (<c>a2a.summary</c>): dichiarazione dell'autore, non verificata.</summary>
        public string Summary { get; set; }

        /// <summary>Le risposte che la persona può dare a questo agente (<c>a2a.replies</c>); vuota = nessuna.</summary>
        public IList<AgentRegistryReply> Replies { get; set; } = new List<AgentRegistryReply>();

        /// <summary>
        /// La scheda ha la voce <c>a2a.replies</c>, anche vuota (<c>replies: []</c> = «non chiedo niente alla persona»).
        /// Chi la dichiara non ha il campo libero di risposta: solo i suoi pulsanti, o nessuno.
        /// </summary>
        public bool DeclaresReplies { get; set; }

        /// <summary>
        /// Cosa può fare sul computer, <b>calcolato dagli strumenti dichiarati</b> (gli unici che l'app fa rispettare).
        /// La finestra di fiducia lo mostra distinto dal riassunto scritto dall'autore.
        /// </summary>
        public IList<AgentEffect> Effects => AgentEffects.For(Tools);


        /// <summary>Trust confermato dall'umano (dal record <c>AgentIdentity</c>).</summary>
        public bool Trusted { get; set; }

        /// <summary>Abilitato (vincolo Enabled ⇒ Trusted).</summary>
        public bool Enabled { get; set; }

        /// <summary>Hash del blocco a2a:+tools: MEMORIZZATO al momento del trust (R3).</summary>
        public string A2ABlockHash { get; set; }

        /// <summary>Hash CORRENTE del blocco a2a:+tools: (dalla sorgente, ora).</summary>
        public string CurrentA2ABlockHash { get; set; }

        /// <summary>
        /// True se il trust è DECADUTO in questa riconciliazione perché il blocco
        /// <c>a2a:</c>/<c>tools:</c> è cambiato dall'ultima conferma (R3): l'umano deve
        /// riconfermare. <see cref="Trusted"/> è già stato riportato a false.
        /// </summary>
        public bool TrustDecayed { get; set; }

        /// <summary>Motivo fail-loud dell'esclusione; null = cittadino valido.</summary>
        public string RegistrationError { get; set; }

        /// <summary>Id stabile dell'identità persistita; null finché non c'è una riga.</summary>
        public Guid? IdentityId { get; set; }

        public bool IsCitizen => string.IsNullOrEmpty(RegistrationError);
        public bool IsExcluded => !IsCitizen;
    }
}
