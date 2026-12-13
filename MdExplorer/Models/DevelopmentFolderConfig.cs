using System;
using System.Collections.Generic;
using MdExplorer.Features.Configuration.Models;

namespace MdExplorer.Service.Models
{
    /// <summary>
    /// Root configuration model for .development.yml file
    /// Contains all folders marked with development tags and compatibility settings
    /// </summary>
    public class DevelopmentConfig
    {
        /// <summary>
        /// List of folders with their associated tags
        /// </summary>
        public List<DevelopmentFolder> Folders { get; set; } = new List<DevelopmentFolder>();

        /// <summary>
        /// Markdown compatibility mode configuration
        /// </summary>
        public CompatibilityConfig Compatibility { get; set; } = new CompatibilityConfig();

        /// <summary>
        /// YAML auto-generation configuration
        /// </summary>
        public YamlAutoGenerationConfig YamlAutoGeneration { get; set; } = new YamlAutoGenerationConfig();

        /// <summary>
        /// External browser configuration (reserved for future use)
        /// Allows backward compatibility with .development.yml files that contain this section
        /// </summary>
        public ExternalBrowserConfig ExternalBrowser { get; set; } = new ExternalBrowserConfig();

        /// <summary>
        /// Project metadata shared across users (e.g., description).
        /// Name is intentionally NOT stored here — it is a per-user local label in UserDB.
        /// </summary>
        public ProjectConfig Project { get; set; } = new ProjectConfig();

        /// <summary>
        /// Shared, non-secret Atlassian (Jira/Confluence) configuration. Null when
        /// the project does not use the integration (omitted from the YAML). The
        /// per-user API token is NEVER stored here — it lives encrypted in UserDB.
        /// </summary>
        public AtlassianConfig Atlassian { get; set; }

        /// <summary>
        /// La configurazione condivisa di Redmine (docs-internal/Sprints/2026-10-27-Redmine.md, RM2): indirizzo, progetti e
        /// formato del testo, su Git per tutto il gruppo; la chiave API personale sta cifrata nello UserDB, mai qui.
        /// Null = Redmine non configurato. DEVE stare nel modello tipizzato: una sezione non modellata viene cancellata al
        /// primo salvataggio.
        /// </summary>
        public RedmineConfig Redmine { get; set; }

        /// <summary>
        /// Federation activation of the agent city (§12.4 Agent-Harness-A2A). Null/absent
        /// or <c>Enabled=false</c> → the city and federation stay OFF (full retrocompat).
        /// Travels with the repo via git so the whole team shares the same activation and
        /// the same room secret. MUST live in this typed model: a section not modelled here
        /// would be WIPED on the next participants/description write (they go through the
        /// typed round-trip).
        /// </summary>
        public AgentCityConfig AgentCity { get; set; }

        /// <summary>
        /// Harness agentico per cui MdExplorer installa skill, agent e prompt
        /// (vedi docs-internal/Sprints/2026-08-31-Opencode-Harness-Support.md).
        /// Null/assente = progetto creato prima che la scelta esistesse: la prima apertura la
        /// deduce dal disco una volta sola e la scrive qui. Da lì in poi questa è l'unica fonte
        /// di verità.
        /// <para>DEVE stare in questo modello tipizzato: una sezione non modellata qui viene
        /// CANCELLATA al primo salvataggio che passa dal round-trip (vedi la nota su
        /// <see cref="AgentCity"/>).</para>
        /// </summary>
        public HarnessConfig Harness { get; set; }

        /// <summary>
        /// Le regole delle schede degli agenti (<c>*.agent.md</c>), uguali per il team (R8 della valutazione del 07/11).
        /// Null = le regole di sempre: <c>tools:</c> e <c>runtime:</c> facoltativi (se ci sono, scritti bene).
        /// </summary>
        public AgentCardsConfig AgentCards { get; set; }

        /// <summary>
        /// Il progetto e OKF (Open Knowledge Format, sprint docs-internal/Sprints/2026-12-13-Progetti-Conformi-A-OKF.md, D10).
        /// Null = il progetto non usa OKF. Schema 9; il numero in testa al file non sale (D12).
        /// </summary>
        public OkfConfig Okf { get; set; }

        /// <summary>
        /// Le radici di codice ESTERNE alla radice del progetto (sprint 2026-10-12-Radici-Di-Codice-Esterne, R1): qui solo
        /// l'IDENTITÀ (alias, repository, sottocartella), su Git e uguale per il team; dove sta la cartella su ogni
        /// macchina lo dice lo UserDB (<c>CodeRootBinding</c>), mai questo file. Null/assente = nessuna radice esterna.
        /// <para>DEVE stare nel modello tipizzato: una sezione non modellata viene cancellata al primo salvataggio.</para>
        /// </summary>
        public List<CodeRootConfig> CodeRoots { get; set; }

        /// <summary>
        /// I semi del grafo del codice (F3b del piano 2026-11-10-Analisi-Di-Programmi-Singoli, S14-S15): i file da cui l'utente
        /// analizza un programma, ognuno con le potature scelte nell'anteprima. Su Git, uguali per il team. La chiusura non si
        /// scrive qui: si ricalcola dai semi, e cambia solo con la conferma dell'utente. Null/assente = nessun seme.
        /// </summary>
        public List<CodeSeedConfig> Seeds { get; set; }

        /// <summary>
        /// I template da cui viene il progetto (docs-internal/Sprints/2026-10-17-Template-Di-Progetto.md): in git, così tutto il
        /// gruppo sa da dove arriva il metodo di lavoro; i remoti <c>template-&lt;id&gt;</c> invece MDE li ricrea su ogni computer
        /// da qui. Null/assente = un progetto che non viene da un template.
        /// <para>DEVE stare nel modello tipizzato: una sezione non modellata viene cancellata al primo salvataggio.</para>
        /// </summary>
        public List<ProjectTemplateConfig> Templates { get; set; }
    }

    /// <summary>Una riga di <c>templates:</c> in <c>.development.yml</c>.</summary>
    public class ProjectTemplateConfig
    {
        /// <summary>L'id del manifesto: nome della zona e del remoto <c>template-&lt;id&gt;</c>.</summary>
        public string Id { get; set; }
        public string Url { get; set; }
        /// <summary><c>project</c> per la demo, <c>foundation</c> per lo strato comune; assente per un metodo.</summary>
        public string Kind { get; set; }
        /// <summary>La lingua scelta: col manifesto dice da quale ramo arrivano gli aggiornamenti.</summary>
        public string Language { get; set; }
        /// <summary>Vero se si è preso l'esempio compilato invece della sola struttura.</summary>
        public bool? Example { get; set; }
        /// <summary>Vero se la teoria del template è nel progetto (MC5): gli aggiornamenti portano anche la sua.</summary>
        public bool? Theory { get; set; }
        /// <summary>L'ultima versione del template unita nel progetto.</summary>
        public string Version { get; set; }
        /// <summary>La data (aaaa-mm-gg) in cui il gruppo si è staccato: niente più aggiornamenti, la riga resta come storia.</summary>
        public string Detached { get; set; }
    }

    /// <summary>
    /// Una radice di codice esterna in <c>.development.yml</c>. Il percorso logico dei suoi file è <c>@alias/…</c>,
    /// relativo alla sottocartella <see cref="Subpath"/> del repository: lo stesso su ogni macchina.
    /// </summary>
    /// <summary>Un seme (sezione <c>seeds:</c>): il file, col percorso logico come le cartelle (<c>@alias/…</c> o del progetto).</summary>
    public class CodeSeedConfig
    {
        public string Path { get; set; }
        /// <summary>I file che l'utente ha tolto dalla chiusura nell'anteprima (percorsi logici).</summary>
        public List<string> Pruned { get; set; }
        /// <summary>
        /// Le implementazioni scelte dall'utente (F4c): classi da seguire quando un metodo di interfaccia ne ha più d'una e il
        /// codice non dice quale (percorsi logici).
        /// </summary>
        public List<string> Included { get; set; }
    }

    public class CodeRootConfig
    {
        /// <summary>Il nome della radice nei percorsi logici (<c>@backend/…</c>): minuscole, cifre, «.», «_», «-».</summary>
        public string Alias { get; set; }

        /// <summary>
        /// Il <c>remote</c> del repository, così come l'ha dato chi ha collegato per primo: è l'identità che fa
        /// riconoscere la cartella giusta sulle altre macchine (R7). Null per una cartella fuori da git.
        /// </summary>
        public string Repository { get; set; }

        /// <summary>La sottocartella del repository che si analizza, con «/»; vuota = tutto il repository.</summary>
        public string Subpath { get; set; }

        public string Description { get; set; }

        /// <summary>Come per le cartelle interne: <c>program</c> = perimetro del grafo del codice.</summary>
        public List<string> Tags { get; set; } = new List<string>();

        /// <summary>I linguaggi da analizzare, come per le cartelle interne.</summary>
        public FolderCodeGraphConfig CodeGraph { get; set; }

        /// <summary>
        /// I contesti (P2 di 2026-10-27-Grafo-Di-Progetti-Enormi, G3): sottocartelle della radice marcate <c>program</c>
        /// dall'utente, ognuna con i suoi linguaggi, per analizzare a pezzi una radice enorme. Solo quando la radice intera NON
        /// è un programma, e mai uno dentro l'altro (<c>CodeRootContexts</c>). Null = nessuno.
        /// </summary>
        public List<CodeRootProgramConfig> Programs { get; set; }

        /// <summary>
        /// Le codifiche dei file per estensione (sprint 2026-10-21-Cartella-Remota-Via-SSH: «.cbl, .cpy → CP-850»), dal menu
        /// della radice. Su Git: la codifica è del codice, uguale per tutti. Un'estensione non elencata: UTF-8, e se il file
        /// non lo è la stima.
        /// </summary>
        public List<CodeRootEncodingRule> Encodings { get; set; }
    }

    /// <summary>Un contesto di una radice: la sottocartella, relativa alla radice con «/», e i suoi linguaggi.</summary>
    public class CodeRootProgramConfig
    {
        public string Path { get; set; }
        public FolderCodeGraphConfig CodeGraph { get; set; }
    }

    public class CodeRootEncodingRule
    {
        /// <summary>Con il punto, minuscole: <c>.cbl</c>.</summary>
        public List<string> Extensions { get; set; } = new List<string>();
        /// <summary><c>ibm850</c>, <c>windows-1252</c>, <c>utf-8</c>, <c>utf-16</c>, <c>utf-16BE</c>.</summary>
        public string Encoding { get; set; }
    }

    /// <summary>
    /// Sezione <c>harness:</c> di <c>.development.yml</c>. Committata col repository: la scelta
    /// dell'harness è una caratteristica del progetto condivisa dal team, non una preferenza
    /// della singola macchina.
    /// </summary>
    public class HarnessConfig
    {
        /// <summary>
        /// <c>copilot</c>, <c>opencode</c>, <c>claude</c>, <c>codex</c> oppure <c>none</c> (i valori di <c>HarnessLayout.AllowedIds</c>). Resta uno scalare: la scelta è
        /// esclusiva, e modellarla come lista prima che serva davvero sarebbe prematuro.
        /// </summary>
        public string Target { get; set; }

        /// <summary>
        /// Il modello predefinito del progetto per il motore di <see cref="Target"/> (es. <c>sonnet</c>,
        /// <c>gpt-5</c>). Vuoto = il default del motore. Come <c>Target</c> è del team; ogni macchina può
        /// scegliere altro nella sua scelta personale (UserDB), e la scheda di un agente altro ancora.
        /// </summary>
        public string Model { get; set; }
    }

    /// <summary>Sezione <c>okf:</c> di <c>.development.yml</c>.</summary>
    public class OkfConfig
    {
        /// <summary>OKF è attivo per questo progetto, per tutto il team: la scheda «OKF» mostra la verifica di conformità.</summary>
        public bool Enabled { get; set; }

        /// <summary>
        /// Il progetto è nato OKF: lo ha creato un MDE che scrive già nella forma compatibile, quindi non ha niente da
        /// migrare e la scheda «OKF» è disabilitata. Lo scriverà la creazione del progetto (F3); oggi resta false.
        /// </summary>
        public bool Native { get; set; }

        /// <summary>
        /// Il progetto è stato migrato alla forma compatibile con OKF (<c>OkfProjectMigration</c>): i documenti tengono le
        /// chiavi di MDE sotto <c>mde:</c> e hanno <c>type</c>. Lo scrive la migrazione, nella stessa registrazione.
        /// </summary>
        public bool Migrated { get; set; }
    }

    /// <summary>Sezione <c>agentCards:</c> di <c>.development.yml</c>.</summary>
    public class AgentCardsConfig
    {
        /// <summary>
        /// Ogni scheda deve scrivere <c>tools:</c> (cosa può fare l'agente) e <c>runtime:</c> (motore e modello): una scheda
        /// senza non parte. Spento (il predefinito) = facoltativi, ma se ci sono vanno scritti bene.
        /// </summary>
        public bool RequireToolsAndRuntime { get; set; }
    }

    /// <summary>
    /// Per-project federation activation, committed in <c>.development.yml</c> (§12.4).
    /// Shared across the team via git; the room secret is a shared credential (room key +
    /// payload-encryption key), NOT the common MdChat API key.
    /// </summary>
    public class AgentCityConfig
    {
        /// <summary>Master switch: when false/absent, the city and federation are OFF.</summary>
        public bool Enabled { get; set; }

        /// <summary>
        /// Relative path (from project root) of the ownership markdown doc
        /// (<c>mde_type: ownership</c>) — routing hint "who owns which scope, with which
        /// agents". Optional: absent → no ownership table injected.
        /// </summary>
        public string OwnershipDoc { get; set; }

        /// <summary>
        /// La cartella della città, dalla radice del progetto (<c>citta</c>, <c>agent-city</c>; schema 6, 30/11/2026): dentro
        /// stanno <c>agenti/</c>, <c>workflows/</c> e il documento delle responsabilità (le skill degli agenti restano nella
        /// cartella del motore, l'unica dove il motore le cerca). Vuota per una città accesa prima: le sue cose restano dove sono.
        /// </summary>
        public string Folder { get; set; }

        /// <summary>
        /// I documenti dei workflow degli agenti (<c>mde_type: workflow</c>), dalla radice del progetto: ognuno nomina nel
        /// front matter il suo <c>*.workflow.json</c> (<c>workflow:</c>). Un progetto può averne più d'uno (PW, 18/10/2026:
        /// la gara e il DDD, due processi dello stesso gruppo); ogni giro sa di quale workflow è. Quando ce n'è almeno uno,
        /// MdExplorer li applica: per esempio un incarico aspetta che il responsabile lo avvii.
        /// Assente o vuoto → nessun workflow: gli incarichi partono come sempre. Prima era <c>workflowDoc</c>, un valore solo:
        /// la riga vecchia diventa questo elenco (<see cref="MdExplorer.Features.Configuration.RetiredConfigKeys.BecameList"/>).
        /// </summary>
        public List<string> WorkflowDocs { get; set; }

        /// <summary>
        /// Per-project room secret, generated on first activation. Doubles as the relay
        /// room credential and the seed of the payload-encryption key (HKDF, §12.6/6b).
        /// Shared via git so every city on the same repo derives the same key.
        /// </summary>
        public string RoomSecret { get; set; }

        /// <summary>
        /// Optional override of the federation relay URL. Null → the built-in default
        /// (errantia.net) is used. Kept here so a team can point at a self-hosted relay.
        /// </summary>
        public string RelayUrl { get; set; }

        /// <summary>
        /// Agenti in <b>manutenzione (WIP)</b>, per <c>a2a.name</c> (§12.5 coda differita). È
        /// una condizione da segnalare a TUTTO il team, quindi vive qui (git) e NON nel blocco
        /// <c>a2a:</c> del file agente — modificarlo lì cambierebbe l'A2ABlockHash e farebbe
        /// decadere il trust (R3). Un agente in questa lista → le richieste per lui sono
        /// <c>deferred:maintenance</c> (parcheggiate, non fallite) finché non esce dalla lista.
        /// </summary>
        public List<string> Maintenance { get; set; }

        /// <summary>
        /// Isolamento d'esecuzione per-agente (Fase 7c): quando <c>true</c>, ogni risveglio LLM
        /// gira in un <b>worktree git persistente</b> fuori dal progetto (branch fresco per
        /// attività, reset "prepara-prima-di-eseguire"), invece che nella working tree dell'umano.
        /// <b>Opt-in, default false</b>: assente/false → comportamento storico (cwd = progetto).
        /// Richiede che il progetto sia un repo git con remote <c>origin</c>.
        /// </summary>
        /// <summary>
        /// <c>null</c> = <b>non deciso</b>: si applica il default, che è <c>true</c> quando il
        /// progetto è un repo git (l'isolamento serve, e può funzionare) e <c>false</c> quando
        /// non lo è (senza git non esistono worktree). Distinguere "assente" da "false" è ciò
        /// che permette di avere un default sensato senza impedire di spegnerlo a mano.
        /// </summary>
        public bool? UseAgentWorktrees { get; set; }
    }

    /// <summary>La sezione <c>redmine:</c> di .development.yml (sprint 2026-10-27-Redmine).</summary>
    public class RedmineConfig
    {
        /// <summary>La radice di Redmine, es. https://redmine.example.com (senza /projects).</summary>
        public string BaseUrl { get; set; }

        /// <summary>
        /// Gli identificativi dei progetti di questo progetto MDE, es. ["banca-esempio"]: le ricerche partono da qui, e si
        /// crea e si aggiorna SOLO in questi (una issue di un altro progetto si legge, non si tocca). Vuoto = nessuna scrittura.
        /// </summary>
        public List<string> Projects { get; set; } = new List<string>();

        /// <summary>
        /// Il formato del testo del server, <c>markdown</c> o <c>textile</c> (RM6): l'API non lo dice, MarkAgent scrive in
        /// questo. Null = non scelto, e allora non si scrivono descrizioni né note.
        /// </summary>
        public string TextFormatting { get; set; }

        /// <summary>I valori ammessi di <see cref="TextFormatting"/> (li usano il controller e lo schema del file).</summary>
        public static readonly IReadOnlyList<string> TextFormats = new[] { "markdown", "textile" };
    }

    /// <summary>
    /// Shared Atlassian config committed in .development.yml. Travels with the
    /// repo so a colleague who clones the project only has to add their own token.
    /// </summary>
    public class AtlassianConfig
    {
        /// <summary>Jira/Confluence Cloud site, e.g. https://acme.atlassian.net.</summary>
        public string JiraBaseUrl { get; set; }

        /// <summary>Project keys the triage search is scoped to, e.g. ["BCO", "OFELIA"].</summary>
        public List<string> JiraProjectKeys { get; set; } = new List<string>();

        /// <summary>
        /// Optional override for the Confluence base URL. On Atlassian Cloud
        /// Confluence lives on the same site as Jira under /wiki, so when this is
        /// null the base is derived as {JiraBaseUrl}/wiki. Set it explicitly only
        /// for the rare case where Confluence sits on a different site.
        /// </summary>
        public string ConfluenceBaseUrl { get; set; }

        /// <summary>
        /// Confluence space keys the search/browse is scoped to, e.g. ["DEV", "ARCH"].
        /// Optional — used as a hint for the agent; CQL queries may target any space.
        /// </summary>
        public List<string> ConfluenceSpaceKeys { get; set; } = new List<string>();
    }

    /// <summary>
    /// Project-level metadata committed with the repository (.development.yml).
    /// </summary>
    public class ProjectConfig
    {
        /// <summary>
        /// Shared description explaining purpose, context, participants and goals.
        /// </summary>
        public string Description { get; set; }

        /// <summary>
        /// Team participants — shared across users so that MdE Team gems and
        /// Teams chat shortcuts are consistent regardless of who opens the project.
        /// The canonical key is GitEmail (lowercased); ChatEmail may differ when
        /// the git commit email is not the company Teams address.
        /// </summary>
        public List<ProjectParticipant> Participants { get; set; } = new List<ProjectParticipant>();

        /// <summary>
        /// Optional custom project icon. The PNG sits beside the project (relative
        /// path stored in File). UpdatedAt drives URL cache busting on the client.
        /// </summary>
        public ProjectIconConfig Icon { get; set; }
    }

    /// <summary>
    /// Reference to a custom project icon stored on disk. The PNG file is
    /// committed with the repository so the icon follows the project across users.
    /// </summary>
    public class ProjectIconConfig
    {
        /// <summary>
        /// Relative path of the PNG from project root, e.g. ".md/project-icon.png".
        /// </summary>
        public string File { get; set; }

        /// <summary>
        /// ISO-8601 UTC timestamp of the last save. Used as cache-busting query
        /// parameter when the client requests the icon.
        /// </summary>
        public string UpdatedAt { get; set; }
    }

    /// <summary>
    /// A single project participant. GitEmail is the stable identity key;
    /// ChatEmail is what the MdE Team button opens in MS Teams.
    /// </summary>
    public class ProjectParticipant
    {
        /// <summary>
        /// Canonical identity (lowercased). For manual entries it may coincide
        /// with ChatEmail when there is no matching git author.
        /// </summary>
        public string GitEmail { get; set; }

        /// <summary>
        /// Last known display name from git log (informational only).
        /// </summary>
        public string GitName { get; set; }

        /// <summary>
        /// User-editable display name for the participant strip / popovers.
        /// Falls back to GitName when empty.
        /// </summary>
        public string DisplayName { get; set; }

        /// <summary>
        /// Email used to open the Teams chat (msteams://.../users=...).
        /// Defaults to GitEmail until the user overrides it with the
        /// actual company email.
        /// </summary>
        public string ChatEmail { get; set; }

        /// <summary>
        /// True when the entry was added manually (no matching git author).
        /// Manual entries can be removed from the UI; git-matched entries
        /// stay because the commit history keeps carrying them.
        /// </summary>
        public bool Manual { get; set; }
    }

    /// <summary>
    /// Configuration for a single folder
    /// </summary>
    public class DevelopmentFolder
    {
        /// <summary>
        /// Relative path of the folder from project root
        /// </summary>
        public string Path { get; set; }

        /// <summary>
        /// List of tags associated with this folder (e.g., "program", "tests", "docs")
        /// </summary>
        public List<string> Tags { get; set; } = new List<string>();

        /// <summary>
        /// Optional description of the folder's purpose
        /// </summary>
        public string Description { get; set; }

        /// <summary>
        /// Optional Knowledge Graph configuration for this folder. Preserved on
        /// .development.yml round-trips so ProjectMetadataService writes
        /// (description, participants, icon) do not strip the KG namespace.
        /// </summary>
        public FolderKnowledgeGraphConfig KnowledgeGraph { get; set; }

        /// <summary>
        /// Il grafo del codice (sprint 2026-10-09, D16): i linguaggi scelti nella finestra «Ambiente di sviluppo».
        /// Null = la cartella è <c>program</c> ma nessun linguaggio è stato scelto: niente analisi.
        /// </summary>
        public FolderCodeGraphConfig CodeGraph { get; set; }
    }

    /// <summary>Per-folder code graph settings stored in .development.yml.</summary>
    public class FolderCodeGraphConfig
    {
        /// <summary>Gli id del catalogo (<c>csharp</c>, <c>typescript</c>, …): solo questi linguaggi si analizzano.</summary>
        public List<string> Languages { get; set; } = new List<string>();

        /// <summary>
        /// La descrizione del codice (punto 2b del 14/10/2026): `codeGraph.describe`: <c>all</c> = parte da sola dopo una scansione che ha riletto
        /// dei file, o finché la cartella non è descritta tutta; <c>onDemand</c> = solo quando la chiede l'utente. Assente =
        /// <c>onDemand</c>, il comportamento di prima. Vedi <see cref="CodeDescriptionModes"/>.
        /// </summary>
        public string Describe { get; set; }
    }

    public static class CodeDescriptionModes
    {
        public const string All = "all";
        public const string OnDemand = "onDemand";

        /// <summary>Il modo scritto nel .development.yml; un valore sconosciuto è un errore che dice che cosa scrivere.</summary>
        public static string Parse(string value, string where)
        {
            if (string.IsNullOrWhiteSpace(value)) return OnDemand;
            if (value == All || value == OnDemand) return value;
            throw new System.InvalidOperationException(MdExplorer.Features.Services.UiText.Say($"{where}: codeGraph.describe vale «{value}», ma può essere solo «{All}» o «{OnDemand}». Correggilo nel .development.yml o dalla finestra «Ambiente di sviluppo».", $"{where}: codeGraph.describe is «{value}», but it can only be «{All}» or «{OnDemand}». Fix it in .development.yml or from the «Development environment» window."));
        }
    }

    /// <summary>
    /// Per-folder Knowledge Graph settings stored in .development.yml.
    /// </summary>
    public class FolderKnowledgeGraphConfig
    {
        /// <summary>
        /// Neo4j graph namespace the folder's .kg.cypher files ingest into.
        /// </summary>
        public string Namespace { get; set; }

        /// <summary>
        /// Whether KG sync is enabled for this folder.
        /// </summary>
        public bool Enabled { get; set; }
    }

    /// <summary>
    /// Configuration for YAML front matter auto-generation.
    /// NOTA: L'auto-generazione YAML ora avviene on-demand (Export Word, Document Settings)
    /// e non più automaticamente alla visualizzazione del documento.
    /// Questa configurazione è mantenuta per backward compatibility e usi futuri.
    /// </summary>
    public class YamlAutoGenerationConfig
    {
        /// <summary>
        /// Se true, abilita globalmente l'auto-generazione YAML.
        /// Default: false (on-demand). Impostare a true per abilitare sempre.
        /// </summary>
        public bool Enabled { get; set; } = false;

        /// <summary>
        /// Lista di path esclusi dall'auto-generazione (legacy, mantenuto per backward compatibility).
        /// </summary>
        public List<string> ExcludePaths { get; set; } = new List<string>();
    }

    /// <summary>
    /// Configuration for external browser URL handling (reserved for future use)
    /// Allows backward compatibility with .development.yml files that contain this section
    /// </summary>
    public class ExternalBrowserConfig
    {
        /// <summary>
        /// Enable or disable external browser handling
        /// </summary>
        public bool Enabled { get; set; } = false;

        /// <summary>
        /// If true, ALL external https:// links open in system browser
        /// </summary>
        public bool OpenAllExternal { get; set; } = false;

        /// <summary>
        /// URL patterns to open in external browser
        /// </summary>
        public List<string> UrlPatterns { get; set; } = new List<string>();
    }
}
