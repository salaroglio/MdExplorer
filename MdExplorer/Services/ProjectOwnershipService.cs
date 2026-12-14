using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MdExplorer.Features.Agents;
using Microsoft.Extensions.Logging;

namespace MdExplorer.Services
{
    /// <summary>
    /// Carica la tabella di ownership del progetto (§12.3) quando la <b>federazione è
    /// attiva</b>. È un <b>routing hint</b> (chi è responsabile di quale ambito, con quali
    /// agenti), iniettato nella rubrica del prompt — mai un permesso (il gate umano §12.6
    /// resta il guardrail). Legge sempre da disco (mai stantìo); ritorna <c>null</c> quando
    /// la città è spenta, non c'è doc, o il doc è invalido (fail-loud: logga il motivo).
    /// </summary>
    public interface IProjectOwnershipService : IOwnershipSource
    {
        /// <summary>
        /// Come <see cref="IOwnershipSource.GetActiveOwnership"/>, ma dal progetto com'è in <paramref name="files"/>: il ramo di
        /// un giro al suo ultimo commit (D16 del ramo del workflow), o la copia di un agente (D15). La configurazione
        /// (<c>.development.yml</c>) e il documento si leggono da lì, non dalla cartella.
        /// </summary>
        IReadOnlyList<OwnershipEntry> GetActiveOwnership(string projectPath, MdExplorer.Features.Agents.Workflow.ProjectFiles files);
    }

    public class ProjectOwnershipService : IProjectOwnershipService
    {
        private readonly IProjectMetadataService _metadata;
        private readonly ILogger<ProjectOwnershipService> _logger;

        public ProjectOwnershipService(IProjectMetadataService metadata, ILogger<ProjectOwnershipService> logger)
        {
            _metadata = metadata;
            _logger = logger;
        }

        public IReadOnlyList<OwnershipEntry> GetActiveOwnership(string projectPath)
        {
            var parsed = Read(projectPath);
            return parsed != null && parsed.Entries.Count > 0 ? parsed.Entries : null;
        }

        public IReadOnlyList<OwnershipEntry> GetActiveOwnership(string projectPath, MdExplorer.Features.Agents.Workflow.ProjectFiles files)
        {
            if (files == null) return GetActiveOwnership(projectPath);
            var city = _metadata.AgentCityFromText(files.ReadText(MdExplorer.Features.Configuration.DevelopmentConfigText.FileName));
            if (city == null || !city.Enabled || string.IsNullOrWhiteSpace(city.OwnershipDoc)) return null;
            var markdown = files.ReadText(city.OwnershipDoc);
            if (markdown == null)
            {
                _logger.LogWarning("[Ownership] doc dichiarato ma assente in {Where}: '{Doc}'", files.Where, city.OwnershipDoc);
                return null;
            }
            var parsed = OwnershipDocParser.Parse(markdown);
            if (!parsed.IsOwnershipDoc || parsed.HasErrors)
            {
                _logger.LogWarning("[Ownership] '{Doc}' in {Where} rifiutato: {Errors}", city.OwnershipDoc, files.Where,
                    parsed.IsOwnershipDoc ? string.Join(" | ", parsed.Errors) : "manca 'mde_type: ownership'");
                return null;
            }
            return parsed.Entries.Count > 0 ? parsed.Entries : null;
        }

        public IReadOnlyList<OwnershipEntry> GetRoleRows(string projectPath)
        {
            var parsed = Read(projectPath);
            if (parsed == null) return null;
            var rows = parsed.Entries.Concat(parsed.OpenRoles).ToList();
            return rows.Count > 0 ? rows : null;
        }

        public string GetOwnershipDocFullPath(string projectPath)
        {
            if (string.IsNullOrWhiteSpace(projectPath)) return null;
            var city = _metadata.GetAgentCity(projectPath);
            if (city == null || !city.Enabled || string.IsNullOrWhiteSpace(city.OwnershipDoc)) return null;
            return Path.GetFullPath(Path.Combine(projectPath, city.OwnershipDoc.Replace('/', Path.DirectorySeparatorChar)));
        }

        /// <summary>Il documento letto, o null (con il motivo nel log) se non si applica o non si legge.</summary>
        private OwnershipParseResult Read(string projectPath)
        {
            if (string.IsNullOrWhiteSpace(projectPath))
                return null;

            var city = _metadata.GetAgentCity(projectPath);
            if (city == null || !city.Enabled)
                return null;                       // federazione spenta → nessuna iniezione

            if (string.IsNullOrWhiteSpace(city.OwnershipDoc))
                return null;                       // nessun doc dichiarato

            var docPath = Path.Combine(projectPath, city.OwnershipDoc.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(docPath))
            {
                _logger.LogWarning("[Ownership] doc dichiarato ma assente: '{Doc}' (progetto '{Project}')", city.OwnershipDoc, projectPath);
                return null;
            }

            string markdown;
            try { markdown = File.ReadAllText(docPath); }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "[Ownership] lettura del doc '{Doc}' fallita", docPath);
                return null;
            }

            var parsed = OwnershipDocParser.Parse(markdown);
            if (!parsed.IsOwnershipDoc)
            {
                _logger.LogWarning("[Ownership] '{Doc}' non ha 'mde_type: ownership' nel frontmatter.", city.OwnershipDoc);
                return null;
            }
            if (parsed.HasErrors)
            {
                // Fail-loud: doc rifiutato (non iniettiamo una tabella malformata), motivo nei log.
                _logger.LogWarning("[Ownership] '{Doc}' rifiutato: {Errors}", city.OwnershipDoc, string.Join(" | ", parsed.Errors));
                return null;
            }

            return parsed;
        }
    }
}
