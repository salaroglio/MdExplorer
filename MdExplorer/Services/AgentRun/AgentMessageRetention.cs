using System;
using System.Linq;
using Ad.Tools.Dal.Extensions;
using MdExplorer.Abstractions.DB;
using MdExplorer.Abstractions.Entities.UserDB;
using MdExplorer.Features.Agents;

namespace MdExplorer.Services.AgentRun
{
    /// <summary>
    /// Che cosa resta nella posta e che cosa scade. Fino al 22/12/2026 dopo 14 giorni si cancellava ogni messaggio
    /// consegnato, anche archiviato o mai letto: si perdeva ciò che un agente aveva scritto alla persona.
    /// <para>Non scadono:</para>
    /// <list type="bullet">
    /// <item>i messaggi scritti da un agente alla persona durante un turno (hanno il <c>RunId</c>);</item>
    /// <item>le domande con i pulsanti, di un agente o di un giro (hanno le <c>Replies</c>);</item>
    /// <item>i messaggi della persona: dicono anche che a una domanda si è risposto, e senza di loro la domanda
    /// tornerebbe tra le cose da fare.</item>
    /// </list>
    /// Scadono gli avvisi di MDE alla persona e i messaggi tra agenti, conclusi da più di <see cref="Window"/>. Ciò che è
    /// ancora in coda o in lavoro non si tocca mai.
    /// </summary>
    public static class AgentMessageRetention
    {
        public static readonly TimeSpan Window = TimeSpan.FromDays(14);

        /// <summary>Cancella i messaggi scaduti e dice quanti erano. Il filtro è tutto in SQL: la tabella ora cresce.</summary>
        public static int Purge(IUserSettingsDB db, DateTime nowUtc)
        {
            var cutoff = nowUtc - Window;
            db.BeginTransaction();
            var dal = db.GetDal<AgentMessage>();
            var expired = dal.GetList()
                .Where(m => (m.State == AgentMessage.StateEnum.Processed || m.State == AgentMessage.StateEnum.Failed)
                            && m.ProcessedAt != null && m.ProcessedAt < cutoff
                            && m.FromAgent != ConversationHopGuard.UserRecipient
                            && (m.ToAgent != ConversationHopGuard.UserRecipient || (m.RunId == null && m.Replies == null)))
                .ToList();
            foreach (var m in expired) dal.Delete(m);
            db.Commit();
            return expired.Count;
        }
    }
}
