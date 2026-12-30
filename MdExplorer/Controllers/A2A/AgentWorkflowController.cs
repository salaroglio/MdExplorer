using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MdExplorer.Services.AgentRun;
using Ad.Tools.Dal.Extensions;
using MdExplorer.Abstractions.DB;
using MdExplorer.Abstractions.Entities.UserDB;
using System.IO;
using System.Linq;
using MdExplorer.Features.Agents.Workflow;
using MdExplorer.Services.AgentRegistry;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using MdExplorer.Features.Services.Lean;
using MdExplorer.Features.Services;

namespace MdExplorer.Controllers.A2A
{
    /// <summary>
    /// Il workflow degli agenti (<c>*.workflow.json</c>, standard v2). Per ora la verifica: la usa chi lo scrive, una persona
    /// o un LLM con la skill <c>mde-workflow</c>, per sapere in un giro solo tutto ciò che non va e dove.
    /// </summary>
    [ApiController]
    [Route("api/A2A/workflow")]
    public class AgentWorkflowController : ControllerBase
    {
        private readonly MdExplorer.Services.IProjectMetadataService _metadata;
        private readonly MdExplorer.Services.AgentRun.IAgentWorkflowExecutor _executor;
        private readonly IUserSettingsDB _session;
        private readonly MdExplorer.Features.Agents.IRunTokenStore _tokens;
        private readonly MdExplorer.Services.AgentRun.IBranchFamilyService _branches;
        private readonly Microsoft.AspNetCore.SignalR.IHubContext<MdExplorer.Hubs.MonitorMDHub> _hub;
        private readonly MdExplorer.Services.AgentRun.IAgentWorktreeHoldService _holds;

        public const string RunTokenHeader = "X-MDE-Run-Token";

        public AgentWorkflowController(MdExplorer.Services.IProjectMetadataService metadata, MdExplorer.Services.AgentRun.IAgentWorkflowExecutor executor, IUserSettingsDB session,
            MdExplorer.Features.Agents.IRunTokenStore tokens, MdExplorer.Services.AgentRun.IBranchFamilyService branches,
            Microsoft.AspNetCore.SignalR.IHubContext<MdExplorer.Hubs.MonitorMDHub> hub,
            MdExplorer.Services.AgentRun.IAgentWorktreeHoldService holds)
        {
            _holds = holds;
            _hub = hub;
            _branches = branches;
            _tokens = tokens;
            _session = session;
            _metadata = metadata;
            _executor = executor;
        }

        /// <summary>
        /// Un agente consegna un valore che il suo passo calcola per il giro (metodo del 30/11/2026, strumento MCP
        /// <c>SetRoundValue</c>). Chi è e quale passo fa lo dice il RunToken, non il corpo: un agente non consegna per un altro.
        /// </summary>
        [HttpPost("round-value")]
        public IActionResult SetRoundValue([FromBody] RoundValueRequest body)
        {
            var token = Request.Headers[RunTokenHeader].ToString();
            var claims = string.IsNullOrWhiteSpace(token) ? null : _tokens.Validate(token);
            if (claims == null)
                return Unauthorized(new { error = UiText.Say("RunToken assente o non valido: i valori del giro li consegna l'agente che fa lo step, durante il suo turno.", "RunToken missing or invalid: round values are delivered by the agent doing the step, during its turn.") });
            try { return Ok(new { delivered = true, message = _executor.SetRoundValue(claims, body?.Name, body?.Value) }); }
            catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
        }

        /// <summary>
        /// I workflow del progetto che si possono avviare, con le variabili iniziali da chiedere (sprint
        /// 2026-12-01-Il-Workflow-Al-Centro, D1): si avvia il workflow, non un agente.
        /// </summary>
        /// <summary>I passi dei workflow del progetto in cui lavora un agente: per aprire la mappa con «sei qui».</summary>
        [HttpGet("agent-steps")]
        public IActionResult AgentSteps([FromQuery] string? projectPath, [FromQuery] string? agent)
        {
            if (string.IsNullOrWhiteSpace(projectPath) || string.IsNullOrWhiteSpace(agent))
                return BadRequest(new { error = UiText.Say("projectPath e agent sono obbligatori.", "projectPath and agent are required.") });
            return Ok(_executor.StepsOf(projectPath, agent).Select(s => new { document = s.Document, workflow = s.Workflow, step = s.Step, label = s.Label }));
        }

        private static object Dto(MdExplorer.Services.AgentRun.ChangeRequestView v) => new
        {
            id = v.Request.Id, workflow = v.Request.Workflow, workflowTitle = v.WorkflowTitle, round = v.Request.Round,
            step = v.Request.Step, stepLabel = v.StepLabel, other = v.Request.Other, otherLabel = v.OtherLabel, otherAgent = v.OtherAgent,
            direction = v.Request.Direction, what = v.Request.What, why = v.Request.Why, by = v.Request.By, byName = v.ByName, at = v.Request.At,
            status = v.Request.Status, decidedBy = v.Request.DecidedBy, decidedAt = v.Request.DecidedAt, note = v.Request.Note, seen = v.Request.Seen,
            owners = v.Owners.Select(o => new { name = o.Name, email = o.Email, role = o.Role }), mine = v.Mine, askedByMe = v.AskedByMe,
        };

        /// <summary>Le richieste di modifica del progetto che riguardano chi guarda: da fare, oppure chieste da lui e non ancora viste.</summary>
        [HttpGet("changes")]
        public IActionResult Changes([FromQuery] string? projectPath)
        {
            if (string.IsNullOrWhiteSpace(projectPath)) return BadRequest(new { error = UiText.Say("projectPath è obbligatorio.", "projectPath is required.") });
            try
            {
                return Ok(_executor.ChangeRequests(projectPath)
                    .Where(v => (v.Mine && v.Request.Status == MdExplorer.Features.Agents.Workflow.WorkflowChangeRequest.Pending) || (v.AskedByMe && !v.Request.Seen))
                    .Select(Dto));
            }
            catch (InvalidOperationException ex) { return UnprocessableEntity(new { error = ex.Message }); }
        }

        public class AskChangeRequest
        {
            public string? ProjectPath { get; set; }
            public string? Workflow { get; set; }
            public string? Round { get; set; }
            public string? Step { get; set; }
            public string? Other { get; set; }
            public string? Direction { get; set; }
            public string? What { get; set; }
            public string? Why { get; set; }
        }

        /// <summary>«Chiedi una modifica»: a chi risponde del passo vicino.</summary>
        [HttpPost("changes")]
        public IActionResult AskChange([FromBody] AskChangeRequest? body)
        {
            if (body == null || string.IsNullOrWhiteSpace(body.ProjectPath)) return BadRequest(new { error = UiText.Say("projectPath è obbligatorio.", "projectPath is required.") });
            try { return Ok(Dto(_executor.AskChange(body.ProjectPath, body.Workflow, body.Round, body.Step, body.Other, body.Direction, body.What, body.Why))); }
            catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
        }

        public class DecideChangeRequest
        {
            public string? ProjectPath { get; set; }
            public bool Done { get; set; }
            public string? Note { get; set; }
            /// <summary>La finestra di MarkAgent a cui dare il contesto («Falla con MarkAgent»).</summary>
            public string? ConnectionId { get; set; }
        }

        /// <summary>Chi risponde del passo vicino: «Fatta» (il giro, se c'è, la prende subito) o «Non la faccio» con il perché.</summary>
        [HttpPost("changes/{id}/decide")]
        public IActionResult DecideChange(string id, [FromBody] DecideChangeRequest? body)
        {
            if (body == null || string.IsNullOrWhiteSpace(body.ProjectPath)) return BadRequest(new { error = UiText.Say("projectPath è obbligatorio.", "projectPath is required.") });
            try
            {
                var (request, adoption) = _executor.DecideChange(body.ProjectPath, id, body.Done, body.Note);
                return Ok(new { request = Dto(request), adopted = adoption?.Adopted, message = adoption?.Message });
            }
            catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
        }

        /// <summary>Chi ha chiesto ha visto l'esito.</summary>
        [HttpPost("changes/{id}/seen")]
        public IActionResult SeenChange(string id, [FromBody] DecideChangeRequest? body)
        {
            if (body == null || string.IsNullOrWhiteSpace(body.ProjectPath)) return BadRequest(new { error = UiText.Say("projectPath è obbligatorio.", "projectPath is required.") });
            try { _executor.MarkChangeSeen(body.ProjectPath, id); return Ok(new { }); }
            catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
        }

        /// <summary>«Falla con MarkAgent»: il contesto della richiesta va alla sua finestra, davanti al prossimo messaggio.</summary>
        [HttpPost("changes/{id}/brief")]
        public IActionResult BriefChange(string id, [FromBody] DecideChangeRequest? body)
        {
            if (body == null || string.IsNullOrWhiteSpace(body.ProjectPath) || string.IsNullOrWhiteSpace(body.ConnectionId))
                return BadRequest(new { error = UiText.Say("projectPath e connectionId sono obbligatori.", "projectPath and connectionId are required.") });
            try
            {
                var briefings = (MdExplorer.Services.MarkDiagram.MarkAgentBriefings)HttpContext.RequestServices.GetService(typeof(MdExplorer.Services.MarkDiagram.MarkAgentBriefings))!;
                briefings.Add(body.ConnectionId, _executor.ChangeBriefing(body.ProjectPath, id), 4000);
                return Ok(new { });
            }
            catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
        }

        /// <summary>«Vale subito»: il giro aperto prende legami e interfacce del workflow com'è adesso.</summary>
        [HttpPost("rounds/{roundId}/adopt")]
        public IActionResult Adopt(string roundId, [FromQuery] string? projectPath)
        {
            if (string.IsNullOrWhiteSpace(projectPath)) return BadRequest(new { error = UiText.Say("projectPath è obbligatorio.", "projectPath is required.") });
            try { var a = _executor.AdoptWorkflow(projectPath, roundId); return Ok(new { adopted = a.Adopted, message = a.Message, changed = a.Changed, toRedo = a.ToRedo }); }
            catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
        }

        [HttpGet("startable")]
        public IActionResult Startable([FromQuery] string? projectPath, [FromQuery] string? branch)
        {
            if (string.IsNullOrWhiteSpace(projectPath))
                return BadRequest(new { error = UiText.Say("projectPath è obbligatorio.", "projectPath is required.") });
            var current = _executor.CurrentBranchOf(projectPath);
            var fromCurrent = string.IsNullOrWhiteSpace(branch) || branch.Trim() == current;
            System.Collections.Generic.IReadOnlyList<MdExplorer.Services.AgentRun.StartableWorkflow> startable;
            System.Collections.Generic.IReadOnlyList<string> changes;
            try
            {
                startable = _executor.Startable(projectPath, branch);
                // Le modifiche non salvate (D13): contano solo se si parte dal ramo corrente.
                changes = fromCurrent && current != null ? _executor.PendingChanges(projectPath) : System.Array.Empty<string>();
            }
            catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
            return Ok(new
            {
                // Il ramo di partenza proposto (D2): quello corrente.
                currentBranch = current,
                changes,
                workflows = startable.Select(w => new
                {
                    document = w.Document, title = w.Title, description = w.Description, firstSteps = w.FirstSteps,
                    launchBy = w.LaunchBy, canLaunch = w.CanLaunch, launchNote = w.LaunchNote, branchBase = w.BranchBase, branchPieces = w.BranchPieces,
                    variables = w.Variables.Select(v => new { name = v.Name, description = v.Description, type = v.Type, @default = v.Default }).ToList(),
                    choices = w.Choices.Select(c => new { step = c.Step, label = c.Label, agent = c.Agent,
                        owners = c.Owners.Select(o => new { email = o.Email, name = o.Name }).ToList() }).ToList(),
                }).ToList(),
            });
        }

        /// <summary>
        /// I rami da cui può partire un giro, con la loro parentela certa, dedotta o ambigua (sprint 2026-12-04-Ramo-Del-Workflow,
        /// F2): l'elenco con la gerarchia e la ricerca della finestra di avvio.
        /// </summary>
        [HttpGet("branches")]
        public IActionResult Branches([FromQuery] string? projectPath)
        {
            if (string.IsNullOrWhiteSpace(projectPath))
                return BadRequest(new { error = UiText.Say("projectPath è obbligatorio.", "projectPath is required.") });
            try
            {
                var view = _branches.List(projectPath);
                return Ok(new
                {
                    root = view.Root, current = view.Current, lineageProblem = view.LineageProblem,
                    branches = view.Branches.Select(b => new
                    {
                        name = b.Name, parent = b.Parent, certainty = b.Certainty, candidates = b.Candidates, evidence = b.Evidence,
                        published = b.Published, current = b.Current, kind = b.Kind, createdBy = b.CreatedBy, createdAt = b.CreatedAt,
                    }).ToList(),
                });
            }
            catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
        }

        /// <summary>Avvia un workflow: apre un giro con le variabili iniziali; i primi passi toccano ai loro responsabili.</summary>
        /// <summary>
        /// MarkAgent propone l'avvio di un workflow coi valori che ha ricavato dalla chat (strumento MCP
        /// <c>ProposeWorkflowStart</c>, 15/12/2026): la pagina apre la finestra di avvio già compilata. Non avvia niente:
        /// «Avvia» lo preme la persona. Risponde con ciò che è compilato e ciò che resta da scrivere.
        /// </summary>
        [HttpPost("propose-start")]
        public async Task<IActionResult> ProposeStart([FromBody] ProposeStartRequest body)
        {
            if (string.IsNullOrWhiteSpace(body?.ProjectPath) || string.IsNullOrWhiteSpace(body.Workflow))
                return BadRequest(new { error = UiText.Say("projectPath e workflow sono obbligatori.", "projectPath and workflow are required.") });
            try
            {
                var startable = _executor.Startable(body.ProjectPath, null);
                string Same(string p) => (p ?? "").Replace('\\', '/').TrimStart('/').ToLowerInvariant();
                // Il workflow si nomina col suo documento; chi lavora sul piano scrive il .workflow.json: vale lo stesso.
                var asked = Same(body.Workflow);
                if (asked.EndsWith(".workflow.json")) asked = asked.Substring(0, asked.Length - ".json".Length) + ".md";
                var workflow = startable.FirstOrDefault(w => Same(w.Document) == asked);
                if (workflow == null)
                {
                    var list = startable.Count > 0 ? string.Join(", ", startable.Select(w => w.Document)) : "—";
                    return BadRequest(new { error = UiText.Say(
                        $"{body.Workflow} non è tra i workflow che si possono avviare (non è registrato, o il controllo segnala errori). Si possono avviare: {list}.",
                        $"{body.Workflow} is not among the workflows that can be started (not registered, or the check reports errors). These can be started: {list}.") });
                }
                if (!workflow.CanLaunch)
                    return BadRequest(new { error = workflow.LaunchNote });

                var proposal = WorkflowStartProposal.Build(workflow.Variables, body.Values);
                await _hub.Clients.All.SendAsync("workflowStartProposed", new
                {
                    projectPath = body.ProjectPath, document = workflow.Document, values = proposal.Values,
                });
                return Ok(new
                {
                    document = workflow.Document,
                    title = workflow.Title,
                    filled = proposal.Values.Keys.ToList(),
                    fromWorkflow = proposal.FromWorkflow,
                    missing = proposal.Missing,
                    message = UiText.Say(
                        "La finestra di avvio è stata aperta in MdExplorer già compilata. Il workflow NON è partito: lo avvia la persona premendo «Avvia».",
                        "The start window was opened in MdExplorer already filled in. The workflow has NOT started: the person starts it by pressing «Start»."),
                });
            }
            catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
        }

        [HttpPost("start")]
        public IActionResult Start([FromBody] StartWorkflowRequest body)
        {
            if (string.IsNullOrWhiteSpace(body?.ProjectPath) || string.IsNullOrWhiteSpace(body.Workflow))
                return BadRequest(new { error = UiText.Say("projectPath e workflow sono obbligatori.", "projectPath and workflow are required.") });
            try
            {
                // «Ricorda questi valori nel workflow»: diventano quelli proposti la prossima volta. Si scrivono PRIMA dell'avvio,
                // nella cartella, così con le modifiche non salvate (D13) entrano anche loro nel ramo da cui il giro parte. Vale solo
                // partendo dal ramo corrente: un altro ramo non è nella cartella.
                if (body.Remember && body.Values != null)
                {
                    var current = _executor.CurrentBranchOf(body.ProjectPath);
                    if (!string.IsNullOrWhiteSpace(body.BaseBranch) && body.BaseBranch.Trim() != current)
                        return BadRequest(new { error = UiText.Say("«Ricorda questi valori» vale solo partendo dal ramo corrente.", "«Remember these values» only works when starting from the current branch.") });
                    MdExplorer.Services.AgentRun.WorkflowSettings.SetDefaults(body.ProjectPath, body.Workflow, body.Values);
                }
                var started = _executor.StartWorkflow(body.ProjectPath, body.Workflow, body.Values, body.OwnBranch, body.BaseBranch, body.CarryChanges, body.BranchName, body.Assign);
                return Ok(new { started = true, round = started.Round, branch = started.Branch, ownBranch = started.OwnBranch, notes = started.Notes });
            }
            catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
        }

        // ---- Le impostazioni del workflow: variabili iniziali e legami dei parametri (sprint 2026-12-01, D6) ----

        /// <summary>I documenti dei workflow del progetto: ciò che si può configurare, anche se ha errori.</summary>
        [HttpGet("settings/list")]
        public IActionResult SettingsList([FromQuery] string? projectPath)
        {
            if (string.IsNullOrWhiteSpace(projectPath))
                return BadRequest(new { error = UiText.Say("projectPath è obbligatorio.", "projectPath is required.") });
            return Ok(new { documents = _metadata.GetAgentCity(projectPath)?.WorkflowDocs ?? new System.Collections.Generic.List<string>() });
        }

        /// <summary>Un workflow com'è adesso: variabili, passi, parametri di ogni agente con il loro legame, e il controllo.</summary>
        [HttpGet("settings")]
        public IActionResult Settings([FromQuery] string? projectPath, [FromQuery] string? document)
        {
            if (string.IsNullOrWhiteSpace(projectPath) || string.IsNullOrWhiteSpace(document))
                return BadRequest(new { error = UiText.Say("projectPath e document sono obbligatori.", "projectPath and document are required.") });
            try { return Ok(MdExplorer.Services.AgentRun.WorkflowSettings.Read(projectPath, document, _metadata.GetAgentCity(projectPath)?.OwnershipDoc)); }
            catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
            catch (IOException ex) { return BadRequest(new { error = ex.Message }); }
        }

        /// <summary>Lega un parametro di un passo: lo scrive nel <c>*.workflow.json</c> e torna il workflow aggiornato.</summary>
        [HttpPost("settings/input")]
        public IActionResult SetInput([FromBody] SetInputRequest body)
        {
            if (string.IsNullOrWhiteSpace(body?.ProjectPath) || string.IsNullOrWhiteSpace(body.Document))
                return BadRequest(new { error = UiText.Say("projectPath e document sono obbligatori.", "projectPath and document are required.") });
            try
            {
                MdExplorer.Services.AgentRun.WorkflowSettings.SetInput(body.ProjectPath, body.Document, body.Step, body.Input, body.Kind, body.Value, body.Label);
                return Ok(MdExplorer.Services.AgentRun.WorkflowSettings.Read(body.ProjectPath, body.Document, _metadata.GetAgentCity(body.ProjectPath)?.OwnershipDoc));
            }
            catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
        }

        /// <summary>Aggiunge, cambia o toglie una variabile iniziale del workflow.</summary>
        [HttpPost("settings/variable")]
        public IActionResult SetVariable([FromBody] SetVariableRequest body)
        {
            if (string.IsNullOrWhiteSpace(body?.ProjectPath) || string.IsNullOrWhiteSpace(body.Document))
                return BadRequest(new { error = UiText.Say("projectPath e document sono obbligatori.", "projectPath and document are required.") });
            try
            {
                MdExplorer.Services.AgentRun.WorkflowSettings.SetInitialVariable(body.ProjectPath, body.Document, body.Name, body.Description, body.Remove, body.Type);
                return Ok(MdExplorer.Services.AgentRun.WorkflowSettings.Read(body.ProjectPath, body.Document, _metadata.GetAgentCity(body.ProjectPath)?.OwnershipDoc));
            }
            catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
        }

        /// <summary>Scrive il tipo di dato di una variabile, qualunque sia la sua origine.</summary>
        /// <summary>I pezzi dell'ultima parte del nome del ramo dei giri (16/12/2026); nessuno = la data.</summary>
        [HttpPost("settings/branch")]
        public IActionResult SetBranch([FromBody] SetBranchRequest body)
        {
            if (string.IsNullOrWhiteSpace(body?.ProjectPath) || string.IsNullOrWhiteSpace(body.Document))
                return BadRequest(new { error = UiText.Say("projectPath e document sono obbligatori.", "projectPath and document are required.") });
            try
            {
                MdExplorer.Services.AgentRun.WorkflowSettings.SetBranchPieces(body.ProjectPath, body.Document, body.Pieces);
                return Ok(MdExplorer.Services.AgentRun.WorkflowSettings.Read(body.ProjectPath, body.Document, _metadata.GetAgentCity(body.ProjectPath)?.OwnershipDoc));
            }
            catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
        }

        public class SetBranchRequest
        {
            public string? ProjectPath { get; set; }
            public string? Document { get; set; }
            public System.Collections.Generic.List<string>? Pieces { get; set; }
        }

        [HttpPost("settings/variable/type")]
        public IActionResult SetVariableType([FromBody] SetVariableRequest body)
        {
            if (string.IsNullOrWhiteSpace(body?.ProjectPath) || string.IsNullOrWhiteSpace(body.Document))
                return BadRequest(new { error = UiText.Say("projectPath e document sono obbligatori.", "projectPath and document are required.") });
            try
            {
                MdExplorer.Services.AgentRun.WorkflowSettings.SetVariableType(body.ProjectPath, body.Document, body.Name, body.Type);
                return Ok(MdExplorer.Services.AgentRun.WorkflowSettings.Read(body.ProjectPath, body.Document, _metadata.GetAgentCity(body.ProjectPath)?.OwnershipDoc));
            }
            catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
        }

        /// <summary>«Scrivi i tipi ricavati»: il tipo di ogni variabile che non lo dichiara, ricavato dai parametri degli agenti.</summary>
        [HttpPost("settings/variable/derived-types")]
        public IActionResult WriteDerivedTypes([FromBody] SetVariableRequest body)
        {
            if (string.IsNullOrWhiteSpace(body?.ProjectPath) || string.IsNullOrWhiteSpace(body.Document))
                return BadRequest(new { error = UiText.Say("projectPath e document sono obbligatori.", "projectPath and document are required.") });
            try
            {
                var ownership = _metadata.GetAgentCity(body.ProjectPath)?.OwnershipDoc;
                var written = MdExplorer.Services.AgentRun.WorkflowSettings.WriteDerivedTypes(body.ProjectPath, body.Document, ownership);
                return Ok(new { written = written.Select(w => new { name = w.Name, type = w.Type }), settings = MdExplorer.Services.AgentRun.WorkflowSettings.Read(body.ProjectPath, body.Document, ownership) });
            }
            catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
        }

        /// <summary>Crea una variabile con la sua origine: iniziale, da un pulsante, o calcolata da un agente.</summary>
        [HttpPost("settings/variable/create")]
        public IActionResult CreateVariable([FromBody] CreateVariableRequest body)
        {
            if (string.IsNullOrWhiteSpace(body?.ProjectPath) || string.IsNullOrWhiteSpace(body.Document))
                return BadRequest(new { error = UiText.Say("projectPath e document sono obbligatori.", "projectPath and document are required.") });
            try
            {
                var ownership = _metadata.GetAgentCity(body.ProjectPath)?.OwnershipDoc;
                var card = MdExplorer.Services.AgentRun.WorkflowSettings.CreateVariable(body.ProjectPath, body.Document, body.Name, body.Description, body.From, body.Type, ownership);
                return Ok(new { view = MdExplorer.Services.AgentRun.WorkflowSettings.Read(body.ProjectPath, body.Document, ownership), card });
            }
            catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
        }

        /// <summary>Rinomina una variabile in tutto il workflow; le schede degli agenti restano come sono.</summary>
        [HttpPost("settings/variable/rename")]
        public IActionResult RenameVariable([FromBody] RenameVariableRequest body)
        {
            if (string.IsNullOrWhiteSpace(body?.ProjectPath) || string.IsNullOrWhiteSpace(body.Document))
                return BadRequest(new { error = UiText.Say("projectPath e document sono obbligatori.", "projectPath and document are required.") });
            try
            {
                var ownership = _metadata.GetAgentCity(body.ProjectPath)?.OwnershipDoc;
                MdExplorer.Services.AgentRun.WorkflowSettings.RenameVariable(body.ProjectPath, body.Document, body.Name, body.NewName, ownership);
                return Ok(MdExplorer.Services.AgentRun.WorkflowSettings.Read(body.ProjectPath, body.Document, ownership));
            }
            catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
        }

        /// <summary>«Sistema con MarkAgent»: il contesto (controllo, schede, rinomina) va alla sua finestra, davanti al prossimo messaggio.</summary>
        [HttpPost("settings/brief")]
        public IActionResult BriefSettings([FromBody] BriefSettingsRequest body)
        {
            if (string.IsNullOrWhiteSpace(body?.ProjectPath) || string.IsNullOrWhiteSpace(body.Document) || string.IsNullOrWhiteSpace(body.ConnectionId))
                return BadRequest(new { error = UiText.Say("projectPath, document e connectionId sono obbligatori.", "projectPath, document and connectionId are required.") });
            try
            {
                var text = MdExplorer.Services.AgentRun.WorkflowSettings.HarmonizeBriefing(body.ProjectPath, body.Document,
                    _metadata.GetAgentCity(body.ProjectPath)?.OwnershipDoc, body.Name, body.NewName);
                var briefings = (MdExplorer.Services.MarkDiagram.MarkAgentBriefings)HttpContext.RequestServices.GetService(typeof(MdExplorer.Services.MarkDiagram.MarkAgentBriefings))!;
                briefings.Add(body.ConnectionId, text, 6000);
                return Ok(new { });
            }
            catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
        }

        /// <summary>I valori proposti delle variabili iniziali: scritti nel workflow, vuoto = tolto.</summary>
        [HttpPost("settings/defaults")]
        public IActionResult SetDefaults([FromBody] StartWorkflowRequest body)
        {
            if (string.IsNullOrWhiteSpace(body?.ProjectPath) || string.IsNullOrWhiteSpace(body.Workflow))
                return BadRequest(new { error = UiText.Say("projectPath e workflow sono obbligatori.", "projectPath and workflow are required.") });
            try
            {
                MdExplorer.Services.AgentRun.WorkflowSettings.SetDefaults(body.ProjectPath, body.Workflow, body.Values);
                return Ok(MdExplorer.Services.AgentRun.WorkflowSettings.Read(body.ProjectPath, body.Workflow, _metadata.GetAgentCity(body.ProjectPath)?.OwnershipDoc));
            }
            catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
        }

        public class SetInputRequest
        {
            public string? ProjectPath { get; set; }
            public string? Document { get; set; }
            public string? Step { get; set; }
            public string? Input { get; set; }
            /// <summary>name, variable, text, from, ask-required, ask-optional, none.</summary>
            public string? Kind { get; set; }
            public string? Value { get; set; }
            public string? Label { get; set; }
        }

        public class ProposeStartRequest
        {
            public string? ProjectPath { get; set; }
            /// <summary>Il documento del workflow (o il suo .workflow.json), dalla radice del progetto.</summary>
            public string? Workflow { get; set; }
            /// <summary>I valori proposti, per variabile iniziale.</summary>
            public Dictionary<string, string>? Values { get; set; }
        }

        public class BriefSettingsRequest
        {
            public string? ProjectPath { get; set; }
            public string? Document { get; set; }
            public string? ConnectionId { get; set; }
            /// <summary>Una rinomina che tocca anche una scheda: la variabile e il nome nuovo. Vuoti = solo ciò che dice il controllo.</summary>
            public string? Name { get; set; }
            public string? NewName { get; set; }
        }

        public class RenameVariableRequest
        {
            public string? ProjectPath { get; set; }
            public string? Document { get; set; }
            public string? Name { get; set; }
            public string? NewName { get; set; }
        }

        public class CreateVariableRequest
        {
            public string? ProjectPath { get; set; }
            public string? Document { get; set; }
            public string? Name { get; set; }
            public string? Description { get; set; }
            /// <summary><c>launch</c>, <c>&lt;step&gt;.&lt;pulsante&gt;</c> o <c>&lt;step&gt;</c>.</summary>
            public string? From { get; set; }
            /// <summary>Solo per una variabile iniziale: text, file, dir, files.</summary>
            public string? Type { get; set; }
        }

        public class SetVariableRequest
        {
            public string? ProjectPath { get; set; }
            public string? Document { get; set; }
            public string? Name { get; set; }
            public string? Description { get; set; }
            /// <summary>text, file, dir, files; vuoto = non dichiarato (si ricava dai parametri degli agenti).</summary>
            public string? Type { get; set; }
            public bool Remove { get; set; }
        }

        public class StartWorkflowRequest
        {
            public string? ProjectPath { get; set; }
            /// <summary>Il documento del workflow, dalla radice del progetto (come in <c>agentCity.workflowDocs</c>).</summary>
            public string? Workflow { get; set; }
            public System.Collections.Generic.Dictionary<string, string>? Values { get; set; }
            /// <summary>Scrive i valori nel workflow come valori proposti per i prossimi avvii.</summary>
            public bool Remember { get; set; }
            /// <summary>Il giro lavora in un ramo suo, che nasce dal ramo di partenza (F3 del ramo del workflow, D1).</summary>
            public bool OwnBranch { get; set; }
            /// <summary>Il ramo di partenza; assente = il ramo corrente del progetto (D2).</summary>
            public string? BaseBranch { get; set; }
        /// <summary>D13: le modifiche non salvate si spostano nel ramo del giro, o si salvano nel ramo corrente. La finestra la spunta.</summary>
        public bool CarryChanges { get; set; }
            /// <summary>A chi va ogni step che parte con l'avvio e ha più responsabili: email, o «@any» / assente = il primo disponibile.</summary>
            public System.Collections.Generic.Dictionary<string, string>? Assign { get; set; }
            /// <summary>Il nome del ramo del giro scritto nella finestra; assente = quello proposto (16/12/2026).</summary>
            public string? BranchName { get; set; }
        }

        public class RoundValueRequest
        {
            public string? Name { get; set; }
            public string? Value { get; set; }
        }

        /// <summary>I giri che la persona ha archiviato nella sua posta.</summary>
        private System.Collections.Generic.HashSet<string> ArchivedRounds(string projectPath)
        {
            _session.BeginTransaction();
            var all = _session.GetDal<ArchivedRound>().GetList().ToList();
            _session.Commit();
            return all.Where(a => MdExplorer.Features.Agents.AgentPathComparer.Equals(a.ProjectPath, projectPath)).Select(a => a.RoundId)
                      .ToHashSet(StringComparer.Ordinal);
        }

        /// <summary>I giri del progetto, per la posta: ogni giro è una voce con i suoi passi e i turni dei suoi messaggi.</summary>
        [HttpGet("rounds")]
        public IActionResult Rounds([FromQuery] string? projectPath)
        {
            if (string.IsNullOrWhiteSpace(projectPath))
                return BadRequest(new { error = UiText.Say("projectPath è obbligatorio.", "projectPath is required.") });
            // L'archivio condiviso, e i segni di prima del 22/12/2026 (solo di questo computer) dove il registro non dice niente.
            var archived = _executor.ArchivedRounds(projectPath, ArchivedRounds(projectPath)).Ids;
            // Uno step che lavora ma il cui agente ha una sessione d'intervento aperta non parte finché non si esce dalla
            // copia (18/12/2026): la posta lo dice, con la data, invece di un «sta lavorando» che non è vero.
            var held = new System.Collections.Generic.Dictionary<string, DateTime?>(StringComparer.OrdinalIgnoreCase);
            DateTime? HeldSince(string agent, string state)
            {
                if (state != "working" || string.IsNullOrWhiteSpace(agent)) return null;
                if (!held.TryGetValue(agent, out var since)) held[agent] = since = _holds.HeldSince(projectPath, agent);
                return since;
            }
            return Ok(new
            {
                rounds = _executor.Rounds(projectPath).Select(r => new
                {
                    archived = archived.Contains(r.Id),
                    archivedBy = r.ArchivedBy?.By, archivedAt = r.ArchivedBy?.At, whyNotArchive = r.WhyNotArchive,
                    // Chiuso e non ancora archiviato per tutti: lo conta «Archivia i giri chiusi».
                    toArchive = (r.Finished || r.Stopped || r.Cancelled) && r.ArchivedBy == null && r.WhyNotArchive == null,
                    id = r.Id, title = r.Title, values = r.Values, namedValues = r.NamedValues.Select(v => new { name = v.Key, value = v.Value }), startedAt = r.StartedAt, startedBy = r.StartedBy,
                    lastActivityAt = r.LastActivityAt, finished = r.Finished, stopped = r.Stopped, stepsDone = r.StepsDone, stepsTotal = r.StepsTotal,
                    // Annullamento (30/11/2026): senza canCancel la posta non mostra «Annulla il giro» a chi l'ha avviato.
                    cancelled = r.Cancelled, cancelledBy = r.CancelledBy, cancelNote = r.CancelNote, canCancel = r.CanCancel, whyNotCancel = r.WhyNotCancel,
                    // Il ramo del giro (F5): ownBranch = nato con la spunta; endedHow/endedBranch = fuso o tenuto come ramo di progetto.
                    branch = r.Branch, baseBranch = r.BaseBranch, ownBranch = r.BaseBranch != null, endedHow = r.EndedHow, endedBranch = r.EndedBranch,
                    runs = r.Runs,
                    steps = r.Steps.Select(p => new { messageId = p.Id, step = p.Step, label = p.Label, agent = p.Agent, person = p.Person, owner = p.Owner, state = p.State, note = p.Note, silent = p.Silent, canTake = p.CanTake, canRestart = p.CanRestart, heldSince = HeldSince(p.Agent, p.State) }),
                }),
            });
        }

        /// <summary>
        /// Ciò che gli agenti hanno scritto alla persona nel giro, dal registro (22/12/2026). <c>here</c> = il messaggio è anche nella
        /// posta di questo computer, e la posta lo mostra già.
        /// </summary>
        [HttpGet("rounds/{roundId}/messages")]
        public IActionResult RoundMessages(string roundId, [FromQuery] string? projectPath)
        {
            if (string.IsNullOrWhiteSpace(projectPath))
                return BadRequest(new { error = UiText.Say("projectPath è obbligatorio.", "projectPath is required.") });
            System.Collections.Generic.IReadOnlyList<MdExplorer.Features.Agents.Workflow.Scheduler.RoundMessage> messages;
            try { messages = _executor.RoundMessages(projectPath, roundId); }
            catch (ArgumentException ex) { return BadRequest(new { error = ex.Message }); }
            catch (System.IO.InvalidDataException ex) { return Conflict(new { error = ex.Message }); }
            var ids = messages.Select(m => m.Id).ToList();
            _session.BeginTransaction();
            var here = _session.GetDal<AgentMessage>().GetList().Where(m => ids.Contains(m.Id)).Select(m => new { m.Id, m.ProjectPath }).ToList()
                .Where(m => MdExplorer.Features.Agents.AgentPathComparer.Equals(m.ProjectPath, projectPath)).Select(m => m.Id).ToHashSet();
            _session.Commit();
            return Ok(new
            {
                messages = messages.Select(m => new
                {
                    id = m.Id, at = m.At, step = m.Step, attempt = m.Attempt, agent = m.Agent, body = m.Body,
                    replies = m.Replies ?? new System.Collections.Generic.List<string>(),
                    longKb = MdExplorer.Features.Agents.Workflow.Scheduler.RoundMessage.LongKb(m.Body), here = here.Contains(m.Id),
                }),
            });
        }

        /// <summary>D19: i file che definiscono il workflow cambiati nel ramo del giro rispetto al ramo scelto (di default quello di partenza).</summary>
        [HttpGet("rounds/{roundId}/structure")]
        public IActionResult Structure(string roundId, [FromQuery] string? projectPath, [FromQuery] string? target, [FromQuery] string[]? extra)
        {
            if (string.IsNullOrWhiteSpace(projectPath))
                return BadRequest(new { error = UiText.Say("projectPath è obbligatorio.", "projectPath is required.") });
            try { return Ok(_executor.Structure(projectPath, roundId, target, extra)); }
            catch (InvalidOperationException ex) { return Conflict(new { error = ex.Message }); }
        }

        [HttpGet("rounds/{roundId}/structure/diff")]
        public IActionResult StructureDiff(string roundId, [FromQuery] string? projectPath, [FromQuery] string? target, [FromQuery] string? path)
        {
            if (string.IsNullOrWhiteSpace(projectPath) || string.IsNullOrWhiteSpace(path))
                return BadRequest(new { error = UiText.Say("projectPath e path sono obbligatori.", "projectPath and path are required.") });
            try { return Ok(new { diff = _executor.StructureDiff(projectPath, roundId, target, path) }); }
            catch (InvalidOperationException ex) { return Conflict(new { error = ex.Message }); }
        }

        public class CarryStructureRequest
        {
            public string? ProjectPath { get; set; }
            public string? Target { get; set; }
            public List<StructureChoice>? Files { get; set; }
            /// <summary>Nella stessa finestra: tieni il ramo del giro come ramo di progetto con questo nome (vuoto: no).</summary>
            public string? KeepAs { get; set; }
        }

        /// <summary>D19: porta i file scelti nel ramo scelto; poi, se chiesto, tiene il ramo del giro come ramo di progetto.</summary>
        [HttpPost("rounds/{roundId}/structure")]
        public async Task<IActionResult> CarryStructure(string roundId, [FromBody] CarryStructureRequest body)
        {
            if (string.IsNullOrWhiteSpace(body?.ProjectPath))
                return BadRequest(new { error = UiText.Say("projectPath è obbligatorio.", "projectPath is required.") });
            StructureCarried carried = null;
            try
            {
                if (body.Files is { Count: > 0 })
                    carried = await _executor.CarryStructureAsync(body.ProjectPath, roundId, body.Target, body.Files, HttpContext.RequestAborted);
                var kept = string.IsNullOrWhiteSpace(body.KeepAs) ? null : _executor.KeepAsProject(body.ProjectPath, roundId, body.KeepAs);
                if (carried == null && kept == null)
                    return BadRequest(new { error = UiText.Say("Non hai scelto niente: nessun file da portare e nessun ramo da tenere.", "You chose nothing: no file to bring and no branch to keep.") });
                return Ok(new { carried, kept });
            }
            catch (InvalidOperationException ex)
            {
                // I file portati restano portati: lo si dice insieme a ciò che non è andato.
                return Conflict(new { error = ex.Message, carried });
            }
        }

        /// <summary>«Fondi nel ramo di partenza»: in conflitto non cambia niente e restituisce i file in conflitto.</summary>
        [HttpPost("rounds/{roundId}/merge")]
        public async Task<IActionResult> MergeRound(string roundId, [FromQuery] string? projectPath)
        {
            if (string.IsNullOrWhiteSpace(projectPath))
                return BadRequest(new { error = UiText.Say("projectPath è obbligatorio.", "projectPath is required.") });
            try
            {
                var ended = await _executor.MergeRoundAsync(projectPath, roundId, HttpContext.RequestAborted);
                return ended.How == null ? Conflict(new { error = UiText.Say(
                        $"Il ramo del giro non si fonde in «{ended.Branch}»: questi file sono cambiati in tutti e due i rami in modo diverso. Non ho cambiato niente: {string.Join(", ", ended.Conflicts)}.",
                        $"The round branch cannot be merged into «{ended.Branch}»: these files changed differently in both branches. I changed nothing: {string.Join(", ", ended.Conflicts)}."), conflicts = ended.Conflicts })
                    : Ok(ended);
            }
            catch (InvalidOperationException ex) { return Conflict(new { error = ex.Message }); }
        }

        /// <summary>
        /// La sezione «Chi avvia i workflow e chi approva» del documento delle responsabilità, calcolata dai workflow e dalle righe
        /// dei ruoli (09/12/2026). MDE non la scrive: la scrive MarkAgent fra i marcatori (skill mde-ownership, strumento
        /// workflow_roles_section).
        /// </summary>
        [HttpGet("roles-section")]
        public IActionResult RolesSection([FromQuery] string? projectPath)
        {
            if (string.IsNullOrWhiteSpace(projectPath))
                return BadRequest(new { error = UiText.Say("projectPath è obbligatorio.", "projectPath is required.") });
            var roles = HttpContext.RequestServices.GetService(typeof(MdExplorer.Services.AgentRun.IWorkflowRolesSectionService))
                as MdExplorer.Services.AgentRun.IWorkflowRolesSectionService;
            try
            {
                var r = roles.Compose(projectPath);
                return Ok(new
                {
                    document = r.Document, section = r.Section, upToDate = r.UpToDate, hasSection = r.HasSection,
                    startMarker = MdExplorer.Features.Agents.Workflow.WorkflowRolesSection.Start,
                    endMarker = MdExplorer.Features.Agents.Workflow.WorkflowRolesSection.End,
                });
            }
            catch (InvalidOperationException ex) { return Conflict(new { error = ex.Message }); }
        }

        /// <summary>
        /// «Prendo io»: il passo era di chi non risponde più dell'agente (email cambiata, uscito dal team) e l'agente ha più
        /// responsabili. Lo prende chi lo chiede, se ne risponde; il registro lo scrive e il passo riparte da questo computer.
        /// </summary>
        [HttpPost("rounds/{roundId}/steps/{stepId}/take")]
        public IActionResult Take(string roundId, string stepId, [FromQuery] string? projectPath)
        {
            if (string.IsNullOrWhiteSpace(projectPath))
                return BadRequest(new { error = UiText.Say("projectPath è obbligatorio.", "projectPath is required.") });
            try { _executor.TakeOver(projectPath, roundId, stepId); }
            catch (InvalidOperationException ex) { return Conflict(new { error = ex.Message }); }
            return Ok(new { roundId, stepId, taken = true });
        }

        /// <param name="projectPath">La cartella del progetto.</param>
        /// <param name="path">Il file, dalla radice del progetto (per esempio <c>citta-degli-agenti/gara/gara.workflow.json</c>).</param>
        [HttpGet("check")]
        public async Task<IActionResult> Check([FromQuery] string? projectPath, [FromQuery] string? path, System.Threading.CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(projectPath))
                return BadRequest(new { error = UiText.Say("projectPath è obbligatorio.", "projectPath is required.") });
            WorkflowCheckResult result;
            try
            {
                result = WorkflowFile.Check(projectPath, path, _metadata.GetAgentCity(projectPath)?.OwnershipDoc);
            }
            catch (FileNotFoundException ex) { return NotFound(new { error = ex.Message }); }
            catch (ArgumentException ex) { return BadRequest(new { error = ex.Message }); }

            // I giri possibili, se su questo computer c'è Lean: i suoi avvisi stanno con gli altri, e «rounds» dice se è stato fatto.
            var rounds = await HttpContext.RequestServices.GetRequiredService<WorkflowRoundCheck>().CheckAsync(result, ct);
            result.Issues.AddRange(rounds.Issues);

            object Shown(WorkflowIssue i) => new
            {
                severity = i.Severity switch { WorkflowSeverity.Error => "error", WorkflowSeverity.Warning => "warning", _ => "info" },
                path = i.Path,
                message = i.Message,
                fix = i.Fix,
            };
            return Ok(new
            {
                valid = result.IsValid,
                errors = result.Issues.Count(i => i.Severity == WorkflowSeverity.Error),
                warnings = result.Issues.Count(i => i.Severity == WorkflowSeverity.Warning),
                infos = result.Issues.Count(i => i.Severity == WorkflowSeverity.Info),
                issues = result.Issues.Select(Shown),
                rounds = new { @checked = rounds.Checked, reason = rounds.Reason, issues = rounds.Issues.Select(Shown) },
                steps = result.Descriptor?.Steps.Count ?? 0,
            });
        }

        /// <summary>Lean su questo computer: serve a provare i giri possibili di un workflow (<see cref="Check"/>).</summary>
        [HttpGet("round-tool")]
        public IActionResult RoundTool() => Ok(Tool(HttpContext.RequestServices.GetRequiredService<LeanToolchainStore>()));

        /// <summary>Lo scarica da mdexplorer.net: può durare minuti.</summary>
        [HttpPost("round-tool/download")]
        public async Task<IActionResult> DownloadRoundTool(System.Threading.CancellationToken ct)
        {
            try { await HttpContext.RequestServices.GetRequiredService<LeanToolchainDownloader>().DownloadAsync(ct); }
            catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
            catch (System.Net.Http.HttpRequestException ex) { return BadRequest(new { error = UiText.Say($"Rete: {ex.Message}", $"Network: {ex.Message}") }); }
            return RoundTool();
        }

        [HttpDelete("round-tool")]
        public IActionResult RemoveRoundTool()
        {
            HttpContext.RequestServices.GetRequiredService<LeanToolchainStore>().Remove();
            return RoundTool();
        }

        private static object Tool(LeanToolchainStore store) => new
        {
            installed = store.IsInstalled, missing = store.Missing(), version = LeanToolchain.Version,
            removable = store.IsInstalled && !store.FromVariable, approxDownloadMb = LeanToolchain.ApproxDownloadMb,
        };
    }
}
