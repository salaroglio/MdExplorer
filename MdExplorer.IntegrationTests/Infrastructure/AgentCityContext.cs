using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Ad.Tools.Dal.Extensions;
using MdExplorer.Abstractions.DB;
using MdExplorer.Abstractions.Entities.EngineDB;
using MdExplorer.Abstractions.Entities.UserDB;
using MdExplorer.Features.Agents;
using MdExplorer.Services.AgentRegistry;
using MdExplorer.Services.DatabaseManager;
using Microsoft.Extensions.DependencyInjection;

namespace MdExplorer.IntegrationTests.Infrastructure
{
    /// <summary>
    /// Contesto di un test A2A: ospita il Service (<see cref="AgentCityFactory"/>), espone un
    /// client HTTP per esercitare gli endpoint come farebbe un agente, e helper white-box per
    /// il setup (seed di un progetto, trust di un cittadino, conio di un RunToken) e per le
    /// asserzioni sullo stato della mailbox (poll dello stato dei messaggi, che il dispatcher
    /// aggiorna in modo asincrono).
    /// </summary>
    public sealed class AgentCityContext : IDisposable
    {
        public AgentCityFactory Factory { get; }
        public HttpClient Client { get; }
        public FakeAgentTurnRunner Runner => Factory.Runner;
        public FakeAgentRunGate Gate => Factory.Gate;
        public FakeFederationSender FederationSender => Factory.FederationSender;

        public AgentCityContext() : this(null) { }

        /// <param name="settings">Impostazioni in più per il servizio (vedi <see cref="AgentCityFactory"/>).</param>
        public AgentCityContext(System.Collections.Generic.IDictionary<string, string> settings)
        {
            Factory = new AgentCityFactory(settings);
            Client = Factory.CreateClient();
        }

        // ---- setup white-box ----

        /// <summary>Crea una directory di progetto temp e la registra nella UserDB; ritorna (Id, path).</summary>
        public (Guid Id, string Path) SeedProject(string name)
        {
            var path = Path.Combine(Factory.DataDir, "projects", name);
            Directory.CreateDirectory(path);

            using var scope = Factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUserSettingsDB>();
            db.BeginTransaction();
            var project = new Project { Name = name, Path = path, LastUpdate = DateTime.UtcNow };
            db.GetDal<Project>().Save(project);   // Id GuidComb assegnato al Save
            db.Commit();
            return (project.Id, path);
        }

        /// <summary>
        /// Chi è la persona di questo computer per il progetto: la sua email git (crea il repository se
        /// manca). Nella città un agente lavora solo sul computer di chi ne risponde, e «chi sei» è questa.
        /// </summary>
        public void SetGitEmail(string projectPath, string email)
        {
            if (!Directory.Exists(Path.Combine(projectPath, ".git")) && !File.Exists(Path.Combine(projectPath, ".git")))
                RunGit(projectPath, "init -b main");
            RunGit(projectPath, $"config user.email {email}");
        }

        /// <summary>
        /// Dichiara che la persona di questo computer risponde di questi agenti: una riga ciascuno nel
        /// documento delle responsabilità del progetto (creato e collegato alla città se manca). Senza,
        /// in una città accesa un agente è di nessuno e non parte.
        /// </summary>
        public void OwnAgents(string projectPath, params string[] agents)
        {
            var email = RunGit(projectPath, "config user.email").Trim();
            if (email.Length == 0)
            {
                email = "padrone@test.local";
                SetGitEmail(projectPath, email);
            }

            var meta = Factory.Services.GetRequiredService<MdExplorer.Services.IProjectMetadataService>();
            var city = meta.GetAgentCity(projectPath) ?? new MdExplorer.Service.Models.AgentCityConfig();
            if (string.IsNullOrWhiteSpace(city.OwnershipDoc))
            {
                city.OwnershipDoc = "ownership.md";
                meta.SetAgentCity(projectPath, city);
            }
            var doc = Path.Combine(projectPath, city.OwnershipDoc);
            if (!File.Exists(doc))
                File.WriteAllText(doc, "---\nmde_type: ownership\n---\n| Ruolo | Responsabile | Git Email | Agenti |\n|--------|--------------|-----------|--------|\n");
            File.AppendAllText(doc, string.Concat(agents.Select(a => $"| Ambito di {a} | Io | {email} | {a} |\n")));
        }

        private static string RunGit(string cwd, string args)
        {
            var p = new System.Diagnostics.Process
            {
                StartInfo = new System.Diagnostics.ProcessStartInfo
                {
                    FileName = "git", Arguments = args, WorkingDirectory = cwd,
                    UseShellExecute = false, RedirectStandardOutput = true,
                    RedirectStandardError = true, CreateNoWindow = true,
                }
            };
            p.Start();
            var output = p.StandardOutput.ReadToEnd();
            p.StandardError.ReadToEnd();
            p.WaitForExit(20000);
            return output;
        }

        /// <summary>
        /// Il lavoro di «capo» nei workflow di prova dei giri (lo stesso agente in più passi: incarica, ricerca, sintesi,
        /// revisione), con il pulsante «avvia-giro», senza uscite: i suoi passi si chiudono senza approvazione.
        /// </summary>
        public const string CapoJobs =
            "  replies:\n" +
            "    - id: avvia-giro\n" +
            "      label: Avvia il giro su {codice}\n" +
            "      message: avvia {codice}\n" +
            "      values: [codice]\n";

        /// <summary>Il lavoro «scheda» di «tecnico»: con l'uscita <c>schede/tecnica.md</c> si approva, senza si chiude.</summary>
        public static string TecnicoJobs(bool produces) =>
            produces ? "  outputs:\n    - { id: scheda, path: schede/tecnica.md }\n" : "";

        /// <summary>
        /// Scrive un <c>&lt;name&gt;.agent.md</c> con blocco a2a: su disco (autorità del
        /// contenuto). Da solo NON rende l'agente un cittadino: chiama poi
        /// <see cref="IndexAgentFiles"/> per popolare l'indice Engine DB da cui il registry
        /// scopre gli agenti.
        /// </summary>
        /// <param name="jobs">
        /// L'interfaccia del suo unico lavoro: righe YAML (<c>outputs:</c>, <c>values:</c>, <c>replies:</c>…) dentro
        /// <c>a2a:</c>, già indentate di due spazi. Non null = l'agente sta in un workflow: la scheda riceve anche un prompt
        /// (senza parametri), perché un agente senza prompt non si unisce al workflow.
        /// </param>
        public void WriteLlmCitizen(string projectPath, string name, string role,
            IEnumerable<string> acceptsMessagesFrom, int? maxHops = null, string jobs = null)
        {
            // Ogni voce quotata: in YAML un '*' nudo è un alias e romperebbe il blocco a2a:.
            var accepts = string.Join(", ",
                (acceptsMessagesFrom ?? Enumerable.Empty<string>()).Select(a => $"\"{a}\""));
            var hops = maxHops.HasValue ? $"\n  max_hops: {maxHops.Value}" : string.Empty;
            var md = $@"---
a2a:
  name: {name}
  role: {role}
  accepts_messages_from: [{accepts}]{hops}
{jobs ?? string.Empty}---
# {name}

Sei l'agente {name}.";
            if (jobs != null)
                md += "\n\n<!-- mde:prompt-template:start -->\n## Prompt template\n\n# " + name + "\n\n## Task\n\nFai il tuo lavoro.\n<!-- mde:prompt-template:end -->\n";
            File.WriteAllText(Path.Combine(projectPath, $"{name}.agent.md"), md);
        }

        /// <summary>
        /// Indicizza nell'Engine DB tutti gli <c>.agent.md</c> presenti su disco nel progetto,
        /// in <b>una sola sessione</b> (aperta e chiusa) — è così che il registry li scopre
        /// (indice → rilettura da disco). Idempotente: non duplica righe già presenti.
        /// </summary>
        public void IndexAgentFiles(string projectPath)
        {
            var dbm = Factory.Services.GetRequiredService<IDatabaseManager>();
            using var engine = dbm.CreateIsolatedEngineDBForProjectPath(projectPath);
            engine.BeginTransaction();
            var dal = engine.GetDal<MarkdownFile>();
            var existing = dal.GetList().Select(m => m.Path).ToList();
            // Niente pattern "*.agent.md": il doppio punto non matcha in modo affidabile.
            var agentFiles = Directory.EnumerateFiles(projectPath)
                .Where(f => f.EndsWith(".agent.md", System.StringComparison.OrdinalIgnoreCase));
            foreach (var file in agentFiles)
            {
                if (existing.Any(p => string.Equals(p, file, System.StringComparison.OrdinalIgnoreCase)))
                    continue;
                dal.Save(new MarkdownFile
                {
                    FileName = Path.GetFileName(file),
                    Path = file,
                    FileType = ".md",
                });
            }
            engine.Commit();
        }

        /// <summary>Conferma il trust di un cittadino (ri-discovery + trust via registry).</summary>
        public void Trust(string projectPath, string agentName)
        {
            using var scope = Factory.Services.CreateScope();
            var registry = scope.ServiceProvider.GetRequiredService<IAgentRegistryService>();
            registry.RefreshCatalog(projectPath);
            registry.TrustAgent(projectPath, agentName);
        }

        /// <summary>Abilita Fuseki per un progetto puntando a un dataset dato (memoria, Fase 5).</summary>
        public void EnableFuseki(Guid projectId, string uri, string dataset)
        {
            using var scope = Factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUserSettingsDB>();
            db.BeginTransaction();
            var project = db.GetDal<Project>().GetList().First(p => p.Id == projectId);
            var dal = db.GetDal<ProjectFusekiSettings>();
            var settings = dal.GetList().FirstOrDefault(s => s.Project.Id == projectId)
                ?? new ProjectFusekiSettings { Project = project };
            settings.Enabled = true;
            settings.Uri = uri;
            settings.Dataset = dataset;
            settings.Username = string.Empty;
            dal.Save(settings);
            db.Commit();
        }

        /// <summary>Abilita Fuseki GESTITO per un progetto (il Service avvia l'istanza; Uri ignorato).</summary>
        public void EnableManagedFuseki(Guid projectId, string dataset)
        {
            using var scope = Factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUserSettingsDB>();
            db.BeginTransaction();
            var project = db.GetDal<Project>().GetList().First(p => p.Id == projectId);
            var dal = db.GetDal<ProjectFusekiSettings>();
            var settings = dal.GetList().FirstOrDefault(s => s.Project.Id == projectId)
                ?? new ProjectFusekiSettings { Project = project };
            settings.Enabled = true;
            settings.Managed = true;
            settings.Dataset = dataset;
            settings.Username = string.Empty;
            dal.Save(settings);
            db.Commit();
        }

        /// <summary>Conia un RunToken legato a queste claim (per esercitare il canale autenticato).</summary>
        public string MintRunToken(string agentName, string projectPath, string conversationId)
        {
            var store = Factory.Services.GetRequiredService<IRunTokenStore>();
            return store.Mint(new RunTokenClaims
            {
                RunId = Guid.NewGuid(),
                AgentName = agentName,
                ProjectPath = projectPath,
                ConversationId = conversationId,
            });
        }

        /// <summary>
        /// POST autenticato a <c>/api/A2A/messages/send</c> col RunToken nell'header
        /// <c>X-MDE-Run-Token</c> (il mittente è certificato dal token, non dal body).
        /// </summary>
        public async Task<(System.Net.HttpStatusCode Status, string Body)> SendAuthenticated(
            string runToken, string toAgent, string message, IEnumerable<string> topics = null)
        {
            var payload = new Dictionary<string, object> { ["toAgent"] = toAgent, ["message"] = message };
            if (topics != null) payload["topics"] = topics;

            var content = new StringContent(
                System.Text.Json.JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
            var req = new HttpRequestMessage(HttpMethod.Post, "/api/A2A/messages/send") { Content = content };
            if (runToken != null) req.Headers.Add("X-MDE-Run-Token", runToken);

            var resp = await Client.SendAsync(req);
            return (resp.StatusCode, await resp.Content.ReadAsStringAsync());
        }

        // ---- porta dell'umano sulla mailbox (Fase 4a, /api/A2A/mailbox) ----

        /// <summary>GET della inbox dell'umano (messaggi to:user). Ritorna il JSON grezzo.</summary>
        public async Task<(System.Net.HttpStatusCode Status, System.Text.Json.JsonDocument Json)> GetInbox(
            string projectPath, bool includeRead = false)
        {
            var url = $"/api/A2A/mailbox/inbox?projectPath={Uri.EscapeDataString(projectPath)}&includeRead={includeRead}";
            var resp = await Client.GetAsync(url);
            var body = await resp.Content.ReadAsStringAsync();
            return (resp.StatusCode, System.Text.Json.JsonDocument.Parse(body));
        }

        /// <summary>Marca letto un messaggio to:user.</summary>
        public async Task<System.Net.HttpStatusCode> MarkRead(Guid messageId)
        {
            var resp = await Client.PostAsync($"/api/A2A/mailbox/inbox/{messageId}/read", null);
            return resp.StatusCode;
        }

        /// <summary>L'umano risponde in un thread: POST /api/A2A/mailbox/reply.</summary>
        public async Task<(System.Net.HttpStatusCode Status, string Body)> Reply(string conversationId, string body)
        {
            var payload = System.Text.Json.JsonSerializer.Serialize(
                new { conversationId, body });
            var content = new StringContent(payload, Encoding.UTF8, "application/json");
            var resp = await Client.PostAsync("/api/A2A/mailbox/reply", content);
            return (resp.StatusCode, await resp.Content.ReadAsStringAsync());
        }

        // ---- helper HTTP generici ----

        public async Task<(System.Net.HttpStatusCode Status, System.Text.Json.JsonDocument Json)> GetJson(string url)
        {
            var resp = await Client.GetAsync(url);
            var body = await resp.Content.ReadAsStringAsync();
            return (resp.StatusCode, System.Text.Json.JsonDocument.Parse(string.IsNullOrWhiteSpace(body) ? "{}" : body));
        }

        public async Task<(System.Net.HttpStatusCode Status, string Body)> PostJson(string url, string json)
        {
            HttpContent content = json == null ? null
                : new StringContent(json, Encoding.UTF8, "application/json");
            var resp = await Client.PostAsync(url, content);
            return (resp.StatusCode, await resp.Content.ReadAsStringAsync());
        }

        // ---- coda differita: pausa utente locale (Fase 6c) ----

        /// <summary>Mette in pausa un agente su questa "macchina" (riga AgentPause in UserDB).</summary>
        public void PauseAgent(string projectPath, string agentName, string reason = null)
        {
            using var scope = Factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUserSettingsDB>();
            db.BeginTransaction();
            db.GetDal<AgentPause>().Save(new AgentPause
            {
                ProjectPath = projectPath,
                AgentName = agentName,
                Reason = reason,
                CreatedAt = DateTime.UtcNow,
            });
            db.Commit();
        }

        /// <summary>Toglie la pausa (elimina le righe AgentPause del progetto+agente).</summary>
        public void ResumeAgent(string projectPath, string agentName)
        {
            using var scope = Factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUserSettingsDB>();
            db.BeginTransaction();
            var dal = db.GetDal<AgentPause>();
            var rows = dal.GetList().ToList()
                .Where(p => string.Equals(p.AgentName, agentName, StringComparison.OrdinalIgnoreCase)
                            && string.Equals(p.ProjectPath, projectPath, StringComparison.OrdinalIgnoreCase))
                .ToList();
            foreach (var r in rows) dal.Delete(r);
            db.Commit();
        }

        // ---- governance dei thread (Fase 4b) ----

        /// <summary>White-box: crea una conversazione (per esercitare gli hop d'origine) e ne ritorna l'Id.</summary>
        public Guid SeedConversation(string projectPath, string startedBy = "external", int hopLimit = 8)
        {
            using var scope = Factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUserSettingsDB>();
            db.BeginTransaction();
            var conv = new AgentConversation
            {
                ProjectPath = projectPath,
                StartedBy = startedBy,
                Status = AgentConversation.StatusEnum.Active,
                HopCount = 0,
                HopLimit = hopLimit,
                StartedAt = DateTime.UtcNow,
                LastActivityAt = DateTime.UtcNow,
            };
            db.GetDal<AgentConversation>().Save(conv);
            db.Commit();
            return conv.Id;
        }

        /// <summary>White-box: forza lo stato (ed eventualmente l'hopCount) di una conversazione.</summary>
        public void SetConversationStatus(Guid id, string status, int? hopCount = null)
        {
            using var scope = Factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUserSettingsDB>();
            db.BeginTransaction();
            var dal = db.GetDal<AgentConversation>();
            var conv = dal.GetList().First(c => c.Id == id);
            conv.Status = status;
            if (hopCount.HasValue) conv.HopCount = hopCount.Value;
            dal.Save(conv);
            db.Commit();
        }

        /// <summary>White-box: imposta la RequestId di una conversazione (ponte 7a lato destinazione).</summary>
        public void SetConversationRequestId(Guid id, Guid requestId)
        {
            using var scope = Factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUserSettingsDB>();
            db.BeginTransaction();
            var dal = db.GetDal<AgentConversation>();
            var conv = dal.GetList().First(c => c.Id == id);
            conv.RequestId = requestId;
            dal.Save(conv);
            db.Commit();
        }

        /// <summary>White-box: le righe del ledger d'origine (FederationDispatch, Fase 7a).</summary>
        public List<FederationDispatch> Dispatches()
        {
            using var scope = Factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUserSettingsDB>();
            db.BeginTransaction();
            var list = db.GetDal<FederationDispatch>().GetList().ToList();
            db.Commit();
            return list;
        }

        /// <summary>White-box: marca una conversazione come federata (correlazione §12.6).</summary>
        public void MarkConversationFederated(Guid id, Guid federationId, string remoteOwner, string remoteAgent)
        {
            using var scope = Factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUserSettingsDB>();
            db.BeginTransaction();
            var dal = db.GetDal<AgentConversation>();
            var conv = dal.GetList().First(c => c.Id == id);
            conv.FederationId = federationId;
            conv.RemoteOwner = remoteOwner;
            conv.RemoteAgent = remoteAgent;
            dal.Save(conv);
            db.Commit();
        }

        public async Task<(System.Net.HttpStatusCode Status, System.Text.Json.JsonDocument Json)> GetConversations(string projectPath)
        {
            var url = $"/api/A2A/mailbox/conversations?projectPath={Uri.EscapeDataString(projectPath)}";
            var resp = await Client.GetAsync(url);
            var body = await resp.Content.ReadAsStringAsync();
            return (resp.StatusCode, System.Text.Json.JsonDocument.Parse(body));
        }

        public async Task<(System.Net.HttpStatusCode Status, System.Text.Json.JsonDocument Json)> GetConversationMessages(Guid id)
        {
            var resp = await Client.GetAsync($"/api/A2A/mailbox/conversations/{id}/messages");
            var body = await resp.Content.ReadAsStringAsync();
            return (resp.StatusCode, System.Text.Json.JsonDocument.Parse(body));
        }

        public async Task<System.Net.HttpStatusCode> Kill(Guid id)
            => (await Client.PostAsync($"/api/A2A/mailbox/conversations/{id}/kill", null)).StatusCode;

        public async Task<(System.Net.HttpStatusCode Status, string Body)> Reopen(Guid id)
        {
            var resp = await Client.PostAsync($"/api/A2A/mailbox/conversations/{id}/reopen", null);
            return (resp.StatusCode, await resp.Content.ReadAsStringAsync());
        }

        // ---- asserzioni sulla mailbox ----

        public List<AgentMessage> Messages()
        {
            using var scope = Factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUserSettingsDB>();
            db.BeginTransaction();
            var list = db.GetDal<AgentMessage>().GetList().ToList();
            db.Commit();
            return list;
        }

        public List<AgentConversation> Conversations()
        {
            using var scope = Factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUserSettingsDB>();
            db.BeginTransaction();
            var list = db.GetDal<AgentConversation>().GetList().ToList();
            db.Commit();
            return list;
        }

        /// <summary>
        /// Attende (poll ogni 250ms) che una condizione sui messaggi sia vera, entro il timeout.
        /// Il dispatcher lavora in background: le transizioni di stato sono asincrone.
        /// </summary>
        public async Task<List<AgentMessage>> WaitForMessages(
            Func<List<AgentMessage>, bool> predicate, int timeoutMs = 15000)
        {
            var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
            List<AgentMessage> last = Messages();
            while (DateTime.UtcNow < deadline)
            {
                last = Messages();
                if (predicate(last)) return last;
                await Task.Delay(250);
            }
            return last;
        }

        public void Dispose()
        {
            Client.Dispose();
            Factory.Dispose();
        }

        /// <summary>Il turno in cui ha lavorato l'agente del passo, letto dal registro del giro quando il passo è finito.</summary>
        public async Task<string> RunOf(AgentMessage step)
        {
            var root = Factory.Services.GetRequiredService<MdExplorer.Services.AgentRun.IRoundStore>().Root(step.ProjectPath);
            for (var i = 0; i < 150; i++)
            {
                var events = MdExplorer.Features.Agents.Workflow.Scheduler.RoundLedger.Load(root, step.WorkflowRound).EventsOf(step.WorkflowStep);
                var run = events.LastOrDefault(e => e.Run != null)?.Run;
                if (run != null && events.Any(e => e.Type == MdExplorer.Features.Agents.Workflow.Scheduler.RoundEventType.Done
                                                || e.Type == MdExplorer.Features.Agents.Workflow.Scheduler.RoundEventType.Delivered))
                    return run;
                await Task.Delay(100);
            }
            throw new InvalidOperationException("il passo non ha finito il suo turno");
        }

        /// <summary>I passi di questi agenti partono da soli (la scelta del responsabile nella posta).</summary>
        public async Task AutoStart(string projectPath, params string[] agents)
        {
            foreach (var agent in agents)
            {
                var (status, body) = await PostJson("/api/A2A/mailbox/to-start/auto",
                    System.Text.Json.JsonSerializer.Serialize(new { projectPath, agent, enabled = true }));
                if (status != System.Net.HttpStatusCode.OK) throw new InvalidOperationException($"avvio automatico di {agent}: {status} {body}");
            }
        }

        /// <summary>
        /// Apre un giro come fa la persona: salva il progetto in un commit (il giro parte da un commit), avvia il workflow e,
        /// se il primo passo aspetta il suo responsabile, lo avvia. Restituisce il giro e il messaggio del primo passo.
        /// </summary>
        public async Task<(string Round, AgentMessage First)> StartRound(string projectPath, string firstAgent = "capo",
            string workflow = "workflow.md", object values = null)
        {
            if (RunGit(projectPath, "status --porcelain").Trim().Length > 0)
            {
                RunGit(projectPath, "add -A");
                RunGit(projectPath, "-c user.name=Io -c commit.gpgsign=false commit -q -m prova");
                // Con un origin il giro parte da quello che è pubblicato: si pubblica anche il commit.
                if (RunGit(projectPath, "remote").Split('\n').Any(r => r.Trim() == "origin"))
                    RunGit(projectPath, "push -q origin HEAD");
            }
            var (status, body) = await PostJson("/api/A2A/workflow/start", System.Text.Json.JsonSerializer.Serialize(new { projectPath, workflow, values }));
            if (status != System.Net.HttpStatusCode.OK)
                throw new InvalidOperationException($"il workflow non è partito: {status} {body}");
            var round = System.Text.Json.JsonDocument.Parse(body).RootElement.GetProperty("round").GetString();

            bool Mine(AgentMessage x) => x.ToAgent == firstAgent && x.WorkflowRound == round;
            var first = (await WaitForMessages(m => m.Any(Mine))).Single(Mine);
            if (first.DeferredReason == AgentMessage.DeferredReasonEnum.AwaitingOwner)
            {
                (status, body) = await PostJson($"/api/A2A/mailbox/to-start/{first.Id}/start", "{}");
                if (status != System.Net.HttpStatusCode.OK)
                    throw new InvalidOperationException($"il primo passo non è partito: {status} {body}");
            }
            return (round, first);
        }
    }
}
