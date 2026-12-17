using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ad.Tools.Dal.Extensions;
using MdExplorer.Abstractions.DB;
using MdExplorer.Abstractions.Entities.UserDB;
using MdExplorer.Features.Agents;
using Microsoft.Extensions.DependencyInjection;

namespace MdExplorer.Services.AgentRun
{
    /// <summary>Il giro e il passo per cui lavora la copia di un agente (sottomenu «Worktree»).</summary>
    public sealed class CopyRoundStep
    {
        public string RoundId { get; init; }
        public string StepId { get; init; }
    }

    public partial class AgentWorkflowExecutor
    {
        /// <summary>
        /// Da attività (l'ultima parte del ramo <c>agent/&lt;agente&gt;/&lt;attività&gt;</c>) a giro e passo. L'attività è il
        /// RequestId della conversazione o l'Id del messaggio che ha fatto partire l'agente (come in ResolveRunContext del
        /// dispatcher): quel messaggio porta giro e passo. Le attività che non vengono da un giro non compaiono.
        /// </summary>
        public IReadOnlyDictionary<string, CopyRoundStep> RoundStepsOfActivities(string projectPath, IEnumerable<string> activityIds)
        {
            var wanted = new HashSet<string>((activityIds ?? Enumerable.Empty<string>()).Where(a => !string.IsNullOrWhiteSpace(a)),
                StringComparer.OrdinalIgnoreCase);
            var result = new Dictionary<string, CopyRoundStep>(StringComparer.OrdinalIgnoreCase);
            if (wanted.Count == 0) return result;
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUserSettingsDB>();
            db.BeginTransaction();
            var messages = db.GetDal<AgentMessage>().GetList()
                .Where(m => m.WorkflowRound != null && m.WorkflowStep != null)
                .Select(m => new { m.Id, m.ConversationId, m.WorkflowRound, m.WorkflowStep, m.ProjectPath, m.CreatedAt })
                .ToList();
            var requests = db.GetDal<AgentConversation>().GetList()
                .Where(c => c.RequestId != null)
                .Select(c => new { c.Id, c.RequestId })
                .ToList()
                .ToDictionary(c => c.Id, c => c.RequestId.Value.ToString("N"));
            db.Commit();
            foreach (var m in messages.Where(m => AgentPathComparer.Equals(m.ProjectPath, projectPath)).OrderBy(m => m.CreatedAt))
            {
                var activity = requests.TryGetValue(m.ConversationId, out var r) ? r : m.Id.ToString("N");
                if (wanted.Contains(activity))
                    result[activity] = new CopyRoundStep { RoundId = m.WorkflowRound, StepId = m.WorkflowStep };
            }
            return result;
        }

        /// <summary>
        /// L'ultimo step del giro <paramref name="roundId"/> dato a <paramref name="agent"/>, dai messaggi del giro. Serve alle
        /// copie nate il 16/12/2026, con il ramo <c>agent/&lt;ramo del giro&gt;/&lt;agente&gt;</c> ma senza l'attività salvata.
        /// </summary>
        public CopyRoundStep LatestRoundStepOf(string projectPath, string agent, string roundId)
        {
            if (string.IsNullOrWhiteSpace(agent) || string.IsNullOrWhiteSpace(roundId)) return null;
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IUserSettingsDB>();
            db.BeginTransaction();
            var messages = db.GetDal<AgentMessage>().GetList()
                .Where(m => m.WorkflowRound == roundId && m.WorkflowStep != null && m.ToAgent == agent)
                .Select(m => new { m.WorkflowStep, m.ProjectPath, m.CreatedAt })
                .ToList();
            db.Commit();
            var last = messages.Where(m => AgentPathComparer.Equals(m.ProjectPath, projectPath)).OrderBy(m => m.CreatedAt).LastOrDefault();
            return last == null ? null : new CopyRoundStep { RoundId = roundId, StepId = last.WorkflowStep };
        }

        /// <summary>I giri che hanno la loro copia su questo computer (<c>.worktrees/giro-&lt;id&gt;</c>).</summary>
        public IReadOnlyList<string> RoundsWithCopy(string projectPath)
        {
            var root = Path.Combine(projectPath ?? "", MdExplorer.Service.Services.FoldersIgnoreService.AgentWorktreesFolder);
            if (!Directory.Exists(root)) return Array.Empty<string>();
            return Directory.GetDirectories(root, RoundCopyFolderPrefix + "*")
                .Select(d => Path.GetFileName(d).Substring(RoundCopyFolderPrefix.Length))
                .ToList();
        }
    }
}
