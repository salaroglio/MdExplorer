using System;
using MdExplorer.Features.Agents;
using Microsoft.Extensions.Logging;

namespace MdExplorer.Services.AgentRun
{
    /// <summary>
    /// Dice all'umano che il lavoro di un agente c'è ma non è stato pubblicato. Prima questo
    /// finiva solo nel log del servizio: il run risultava riuscito e nessuna richiesta di
    /// revisione compariva, quindi sembrava che l'agente non avesse fatto nulla.
    /// </summary>
    public interface IAgentDeliveryReporter
    {
        /// <summary>
        /// Scrive all'utente, dalla posta dell'agente, perché il lavoro non è stato pubblicato e
        /// dove si trova. <paramref name="contextId"/> = conversazione in cui è nato il lavoro
        /// (null = nuovo thread).
        /// </summary>
        /// <param name="runId">Il turno di un lancio a mano: dal messaggio si può entrare nella sua copia.</param>
        void ReportNotPublished(string projectPath, string agentName, DeliveryAttempt attempt, string contextId = null, string runId = null);

        /// <summary>Un agente ha finito senza consegnare file e senza scrivere niente alla persona: lo dice MDE, con la sua ultima risposta.</summary>
        void ReportNothingDelivered(string projectPath, string agentName, string runId, string lastWords);

        /// <summary>Il turno di un agente lanciato a mano (o da una pianificazione) è finito in errore: la posta dice il motivo.</summary>
        void ReportRunFailed(string projectPath, string agentName, string runId, string why);
    }

    public class AgentDeliveryReporter : IAgentDeliveryReporter
    {
        private readonly IAgentMailbox _mailbox;
        private readonly ILogger<AgentDeliveryReporter> _logger;

        private readonly MdExplorer.Features.Services.IUiLanguage _language;

        public AgentDeliveryReporter(IAgentMailbox mailbox, ILogger<AgentDeliveryReporter> logger, MdExplorer.Features.Services.IUiLanguage language)
        {
            _language = language;
            _mailbox = mailbox;
            _logger = logger;
        }

        public void ReportNothingDelivered(string projectPath, string agentName, string runId, string lastWords)
        {
            var words = string.IsNullOrWhiteSpace(lastWords) ? null : lastWords.Trim();
            // Oltre il limite della posta l'avviso verrebbe rifiutato: si riporta la fine, e lo si dice.
            const int max = 20000;
            var partial = words?.Length > max;
            if (partial) words = words.Substring(words.Length - max);
            var body = MdExplorer.Features.Agents.AgentTexts.Pick(_language.Current,
                "[INFO] Lavoro finito senza consegnare file." + (words == null ? "" : "\n\nUltima risposta dell'agente" + (partial ? $" (solo gli ultimi {max} caratteri)" : "") + ":\n" + words),
                "[INFO] Work finished without delivering files." + (words == null ? "" : "\n\nLast answer of the agent" + (partial ? $" (only the last {max} characters)" : "") + ":\n" + words));
            var result = _mailbox.Enqueue(new EnqueueRequest
            {
                ProjectPath = projectPath, FromAgent = agentName, ToAgent = ConversationHopGuard.UserRecipient, Body = body,
                RunId = runId, TriggerSource = MdExplorer.Features.Agents.AgentTexts.NothingDeliveredSource,
            });
            if (!result.Accepted) _logger.LogError("[Delivery] '{Agent}': finito senza consegnare file, avviso rifiutato: {Why}", agentName, result.RejectionReason);
        }

        public void ReportRunFailed(string projectPath, string agentName, string runId, string why)
        {
            try
            {
                var result = _mailbox.Enqueue(new EnqueueRequest
                {
                    ProjectPath = projectPath, FromAgent = agentName, ToAgent = ConversationHopGuard.UserRecipient,
                    Body = MdExplorer.Features.Agents.AgentTexts.Pick(_language.Current, "[INFO] Lavoro non riuscito.\n\n", "[INFO] Work failed.\n\n") + why,
                    RunId = runId, TriggerSource = MdExplorer.Features.Agents.AgentTexts.RunFailedSource,
                });
                if (!result.Accepted) _logger.LogError("[Delivery] '{Agent}': turno non riuscito, avviso rifiutato: {Why}", agentName, result.RejectionReason);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[Delivery] '{Agent}': turno non riuscito, ma la posta non lo dice", agentName);
            }
        }

        public void ReportNotPublished(string projectPath, string agentName, DeliveryAttempt attempt, string contextId = null, string runId = null)
        {
            if (attempt?.Error == null) return;

            var body = MdExplorer.Features.Agents.AgentTexts.Pick(_language.Current,
                $"Ho finito il lavoro ma non sono riuscito a pubblicarlo: {attempt.Error}.\n\n" +
                $"Il lavoro non è perso: sta nella cartella `{attempt.WorktreePath}`. " +
                "Finché non viene pubblicato non compare tra le richieste da rivedere. " +
                "Di solito basta avere un `origin` su cui si può scrivere (permessi o rete) e rilanciare l'agente.",
                $"I finished the work but could not publish it: {attempt.Error}.\n\n" +
                $"The work is not lost: it is in the folder `{attempt.WorktreePath}`. " +
                "Until it is published it does not appear among the requests to review. " +
                "Usually it is enough to have an `origin` you can write to (permissions or network) and launch the agent again.");

            try
            {
                var result = _mailbox.Enqueue(new EnqueueRequest
                {
                    ProjectPath = projectPath,
                    FromAgent = agentName,
                    ToAgent = ConversationHopGuard.UserRecipient,
                    Body = body,
                    ContextId = contextId,
                    RunId = runId,
                    TriggerSource = MdExplorer.Features.Agents.AgentTexts.RunFailedSource,
                });
                if (!result.Accepted)
                    _logger.LogError("[Delivery] '{Agent}': lavoro non pubblicato ({Err}) e l'avviso all'utente è stato rifiutato: {Why}",
                        agentName, attempt.Error, result.RejectionReason);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[Delivery] '{Agent}': lavoro non pubblicato ({Err}) e l'avviso all'utente non è partito.", agentName, attempt.Error);
            }
        }
    }
}
