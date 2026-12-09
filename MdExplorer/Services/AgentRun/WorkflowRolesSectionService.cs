using System;
using System.Collections.Concurrent;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using MdExplorer.Features.Agents;
using MdExplorer.Features.Agents.Workflow;
using Microsoft.Extensions.Logging;

namespace MdExplorer.Services.AgentRun
{
    /// <summary>Tiene aggiornata nel documento delle responsabilità la sezione «Chi avvia i workflow e chi approva».</summary>
    public interface IWorkflowRolesSectionService
    {
        /// <summary>Riscrive la sezione se è cambiata. true = il documento è stato scritto.</summary>
        bool Refresh(string projectPath);
        /// <summary>Come <see cref="Refresh"/>, dopo un attimo e una volta sola per una raffica di eventi del watcher.</summary>
        void RefreshSoon(string projectPath);
        /// <summary>Il file cambiato può cambiare la sezione: un workflow (documento o JSON) o il documento delle responsabilità.</summary>
        bool Concerns(string projectPath, string fullPath);
    }

    public sealed class WorkflowRolesSectionService : IWorkflowRolesSectionService
    {
        private static readonly TimeSpan Coalesce = TimeSpan.FromMilliseconds(1500);
        private readonly IProjectMetadataService _metadata;
        private readonly ILogger<WorkflowRolesSectionService> _logger;
        private readonly ConcurrentDictionary<string, object> _locks = new(StringComparer.OrdinalIgnoreCase);
        private readonly ConcurrentDictionary<string, byte> _pending = new(StringComparer.OrdinalIgnoreCase);

        public WorkflowRolesSectionService(IProjectMetadataService metadata, ILogger<WorkflowRolesSectionService> logger)
        {
            _metadata = metadata;
            _logger = logger;
        }

        public bool Concerns(string projectPath, string fullPath)
        {
            if (string.IsNullOrWhiteSpace(projectPath) || string.IsNullOrWhiteSpace(fullPath)) return false;
            if (fullPath.EndsWith(".workflow.json", StringComparison.OrdinalIgnoreCase)) return true;
            var city = _metadata.GetAgentCity(projectPath);
            if (city == null || !city.Enabled) return false;
            string Rel(string p) => Path.GetRelativePath(projectPath, p).Replace('\\', '/');
            var rel = Rel(fullPath);
            bool Same(string a) => !string.IsNullOrWhiteSpace(a) && string.Equals(a.Replace('\\', '/').TrimStart('/'), rel,
                OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
            return Same(city.OwnershipDoc) || (city.WorkflowDocs?.Any(Same) ?? false);
        }

        public void RefreshSoon(string projectPath)
        {
            if (string.IsNullOrWhiteSpace(projectPath) || !_pending.TryAdd(projectPath, 0)) return;
            _ = Task.Run(async () =>
            {
                await Task.Delay(Coalesce);
                _pending.TryRemove(projectPath, out _);
                try { Refresh(projectPath); }
                catch (Exception ex) { _logger.LogError(ex, "[Responsabilità] sezione dei workflow non aggiornata in {Project}", projectPath); }
            });
        }

        public bool Refresh(string projectPath)
        {
            var city = _metadata.GetAgentCity(projectPath);
            if (city == null || !city.Enabled || string.IsNullOrWhiteSpace(city.OwnershipDoc)) return false;
            var docPath = Path.Combine(projectPath, city.OwnershipDoc.Replace('\\', '/').TrimStart('/'));
            lock (_locks.GetOrAdd(projectPath, _ => new object()))
            {
                if (!File.Exists(docPath)) return false;
                var bytes = File.ReadAllBytes(docPath);
                var bom = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF;
                var markdown = new UTF8Encoding(false).GetString(bom ? bytes.Skip(3).ToArray() : bytes);
                var parsed = OwnershipDocParser.Parse(markdown);
                // Un documento che non si legge come responsabilità non si tocca: l'errore lo segnala già chi lo legge.
                if (!parsed.IsOwnershipDoc || parsed.HasErrors) return false;
                var workflows = (city.WorkflowDocs?.Count ?? 0) == 0
                    ? Array.Empty<WorkflowDescriptor>()
                    : WorkflowDocument.LoadAll(projectPath, city.WorkflowDocs, city.OwnershipDoc, out _).Select(w => w.Descriptor).ToArray();
                var section = WorkflowRolesSection.Render(workflows, parsed.Entries.Concat(parsed.OpenRoles).ToList(), WorkflowRolesSection.IsItalian(markdown));
                var updated = WorkflowRolesSection.Apply(markdown, section);
                if (updated == markdown) return false;
                var encoded = new UTF8Encoding(false).GetBytes(updated);
                File.WriteAllBytes(docPath, bom ? new byte[] { 0xEF, 0xBB, 0xBF }.Concat(encoded).ToArray() : encoded);
                _logger.LogInformation("[Responsabilità] sezione dei workflow aggiornata in {Doc}", docPath);
                return true;
            }
        }
    }
}
