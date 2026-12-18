using System;
using System.Linq;
using Ad.Tools.Dal.Extensions;
using MdExplorer.Abstractions.DB;
using MdExplorer.Abstractions.Entities.UserDB;
using MdExplorer.Features.Agents;
using MdExplorer.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace MdExplorer.Services.AgentRun
{
    /// <summary>
    /// Decide se un agente è <b>indisponibile adesso</b> per una causa <i>di politica</i>
    /// (non di risorsa): <c>maintenance</c> (WIP condiviso via git in <c>.development.yml</c>)
    /// o <c>user</c> (pausa temporanea locale in UserDB). È il primo cancello della coda
    /// differita (§12.5), valutato PRIMA del tetto risorse: se torna un motivo, la richiesta è
    /// parcheggiata senza nemmeno provare ad acquisire uno slot Copilot.
    /// </summary>
    public interface IAgentAvailabilityPolicy
    {
        /// <summary>Motivo di parcheggio (<see cref="AgentMessage.DeferredReasonEnum"/>) o <c>null</c> se disponibile.</summary>
        string CheckDeferral(string projectPath, string agentName);
    }

    public class AgentAvailabilityPolicy : IAgentAvailabilityPolicy
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly IProjectMetadataService _metadata;
        private readonly ISubmoduleGateService _submoduleGate;
        private readonly ILogger<AgentAvailabilityPolicy> _logger;

        public AgentAvailabilityPolicy(
            IServiceScopeFactory scopeFactory,
            IProjectMetadataService metadata,
            ISubmoduleGateService submoduleGate,
            ILogger<AgentAvailabilityPolicy> logger)
        {
            _scopeFactory = scopeFactory;
            _metadata = metadata;
            _submoduleGate = submoduleGate;
            _logger = logger;
        }

        public string CheckDeferral(string projectPath, string agentName)
        {
            if (string.IsNullOrWhiteSpace(agentName)) return null;

            // 1) Manutenzione (team-wide, via git): ha precedenza — è una condizione condivisa.
            try
            {
                var maintenance = _metadata.GetAgentCity(projectPath)?.Maintenance;
                if (maintenance != null &&
                    maintenance.Any(n => string.Equals(n?.Trim(), agentName, StringComparison.OrdinalIgnoreCase)))
                    return AgentMessage.DeferredReasonEnum.Maintenance;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "[Availability] lettura manutenzione fallita per '{Project}'", projectPath);
            }

            // 2) Pausa utente locale (UserDB): esiste una riga progetto+agente?
            bool Mine(string path, string name) => string.Equals(name?.Trim(), agentName, StringComparison.OrdinalIgnoreCase)
                                                   && AgentPathComparer.Equals(path, projectPath);
            var pausedFound = false;
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<IUserSettingsDB>();
                db.BeginTransaction();
                try
                {
                    var pauses = db.GetDal<AgentPause>();
                    var paused = pauses.GetList().ToList().Where(p => Mine(p.ProjectPath, p.AgentName)).ToList();
                    pausedFound = paused.Count > 0;
                    // La pausa la mette solo la sessione d'intervento (AgentWorktreeHoldService) e la toglie la sua chiusura.
                    // Una pausa senza la sua sessione è rimasta indietro (18/12/2026): l'incarico aspetterebbe per sempre.
                    if (pausedFound && !db.GetDal<AgentWorktreeHold>().GetList().ToList().Any(h => Mine(h.ProjectPath, h.AgentName)))
                    {
                        foreach (var p in paused) pauses.Delete(p);
                        _logger.LogInformation("[Availability] '{Agent}' ({Project}): pausa senza sessione d'intervento tolta", agentName, projectPath);
                        pausedFound = false;
                    }
                    db.Commit();
                }
                catch
                {
                    db.Rollback();
                    throw;
                }
                if (pausedFound) return AgentMessage.DeferredReasonEnum.User;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "[Availability] lettura pausa utente fallita per '{Agent}'", agentName);
                // Trovata una pausa ma non si è potuto capire se la sua sessione c'è: resta in pausa. Nel dubbio
                // l'agente non parte, perché una persona potrebbe lavorare nella sua copia.
                if (pausedFound) return AgentMessage.DeferredReasonEnum.User;
            }

            // 3) Gate del codice (Fase 7e): un agente ha toccato il submodule non ancora pushato →
            // differisci finché l'umano non committa. Project-level (§6bis): la catena si ferma.
            var codeGate = _submoduleGate?.CheckAwaitingPush(projectPath);
            if (codeGate != null) return codeGate;

            return null;
        }
    }
}
