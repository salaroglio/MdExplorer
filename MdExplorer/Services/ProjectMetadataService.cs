using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MdExplorer.Service.Models;
using Microsoft.Extensions.Logging;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace MdExplorer.Services
{
    /// <summary>
    /// Reads and writes project-level metadata that is shared across users
    /// (persisted in .development.yml at the project root). Stores the project
    /// description and the MdE Team participants list; the project name stays in
    /// UserDB because it is a per-user local label.
    /// </summary>
    public interface IProjectMetadataService
    {
        string GetDescription(string projectPath);
        void SetDescription(string projectPath, string description);
        IList<ProjectParticipant> GetParticipants(string projectPath);
        void SetParticipants(string projectPath, IList<ProjectParticipant> participants);
        AgentCityConfig GetAgentCity(string projectPath);

        /// <summary>
        /// La città degli agenti da un testo di <c>.development.yml</c>, con le stesse regole del file (voci ritirate e gruppi
        /// spenti tolti): quella di un ramo a un commit (F4a del ramo del workflow). Null se il testo non ce l'ha. Un testo
        /// che non si legge è un errore, non una città spenta.
        /// </summary>
        AgentCityConfig AgentCityFromText(string developmentYml);
        AgentCityConfig SetAgentCity(string projectPath, AgentCityConfig config);

        /// <summary>Il gruppo <c>okf:</c>; null se il file o la sezione non ci sono (il progetto non usa OKF).</summary>
        OkfConfig GetOkf(string projectPath);

        /// <summary>Accende o spegne OKF per il progetto, per tutto il team (con git). <c>native</c> non si tocca.</summary>
        OkfConfig SetOkfEnabled(string projectPath, bool enabled);

        /// <summary>Segna il progetto come migrato a OKF (e attivo): lo chiama la migrazione dopo aver scritto i documenti.</summary>
        OkfConfig SetOkfMigrated(string projectPath);

        /// <summary>Segna il progetto come nato OKF (e attivo): lo chiama la creazione del progetto, quando è stato chiesto.</summary>
        OkfConfig SetOkfNative(string projectPath);

        /// <summary>Le regole delle schede degli agenti (<c>agentCards:</c>); null se il file o la sezione non ci sono.</summary>
        AgentCardsConfig GetAgentCards(string projectPath);

        /// <summary>Scrive le regole delle schede degli agenti, per tutto il team (con git).</summary>
        AgentCardsConfig SetAgentCards(string projectPath, AgentCardsConfig config);

        /// <summary>
        /// Il segreto del PROGETTO (<c>agentCity.roomSecret</c>), che apre la sua stanza sul relay per la
        /// città e per la chat. Se manca lo genera e lo scrive in <c>.development.yml</c> senza accendere la
        /// città: <c>Created</c> = true vuol dire che servono commit e push perché i colleghi lo abbiano.
        /// </summary>
        (string Secret, bool Created) EnsureRoomSecret(string projectPath);

        /// <summary>
        /// Il segreto della stanza scritto in <c>.development.yml</c>, letto <b>senza indulgenza</b>: null solo se il
        /// file o la voce non ci sono. Un file che non si legge (YAML rotto, segni di un conflitto git) è un errore che
        /// lo dice, mai «nessun segreto»: chi riceve null ne crea uno nuovo e chiude fuori i colleghi.
        /// </summary>
        string ReadRoomSecret(string projectPath);
        ProjectIconConfig GetIcon(string projectPath);
        string GetIconAbsolutePath(string projectPath);
        void SetIcon(string projectPath, byte[] pngBytes);
        void RemoveIcon(string projectPath);
    }

    public class ProjectMetadataService : IProjectMetadataService
    {
        private const string FileName = ".development.yml";

        /// <summary>
        /// Il testo del file con le righe ritirate già tolte e quelle diventate un elenco già convertite
        /// (<see cref="MdExplorer.Features.Configuration.RetiredConfigKeys"/>): chi legge e poi riscrive il file non
        /// perde un valore solo perché il progetto non è stato ancora riaperto.
        /// </summary>
        /// <summary>Il testo usabile: senza voci ritirate e senza i gruppi spenti dallo schema (il cancello di lettura, F2).</summary>
        private static string ReadConfigText(string filePath)
            => MdExplorer.Features.Configuration.DevelopmentConfigText.ReadFile(filePath).Text;
        // Icon lives in .mdMetadata/ (NOT .md/) because .md/ is the working
        // folder ignored by .gitignore — committable artifacts must live in a
        // folder that follows the project on clone/share.
        private const string IconRelativePath = ".mdMetadata/project-icon.png";
        // Legacy path used by the very first iteration of this feature; kept
        // as a fallback in GetIcon and cleaned up on Set/Remove so the two
        // projects that already saved an icon migrate transparently.
        private const string LegacyIconRelativePath = ".md/project-icon.png";
        private readonly ILogger<ProjectMetadataService> _logger;

        public ProjectMetadataService(ILogger<ProjectMetadataService> logger)
        {
            _logger = logger;
        }

        public string GetDescription(string projectPath)
        {
            if (string.IsNullOrEmpty(projectPath) || !Directory.Exists(projectPath))
            {
                return null;
            }

            var filePath = Path.Combine(projectPath, FileName);
            if (!File.Exists(filePath))
            {
                return null;
            }

            try
            {
                var yaml = ReadConfigText(filePath);
                if (string.IsNullOrWhiteSpace(yaml))
                {
                    return null;
                }

                var deserializer = new DeserializerBuilder()
                    .WithNamingConvention(CamelCaseNamingConvention.Instance)
                    .IgnoreUnmatchedProperties()
                    .Build();

                var config = deserializer.Deserialize<DevelopmentConfig>(yaml);
                return config?.Project?.Description;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to read project description from {FilePath}", filePath);
                return null;
            }
        }

        public void SetDescription(string projectPath, string description)
        {
            if (string.IsNullOrEmpty(projectPath))
            {
                throw new ArgumentException("projectPath is required", nameof(projectPath));
            }
            if (!Directory.Exists(projectPath))
            {
                throw new DirectoryNotFoundException($"Project path does not exist: {projectPath}");
            }

            var filePath = Path.Combine(projectPath, FileName);
            var deserializer = new DeserializerBuilder()
                .WithNamingConvention(CamelCaseNamingConvention.Instance)
                .IgnoreUnmatchedProperties()
                .Build();

            DevelopmentConfig config;
            if (File.Exists(filePath))
            {
                var yaml = ReadConfigText(filePath);
                config = string.IsNullOrWhiteSpace(yaml)
                    ? new DevelopmentConfig()
                    : (deserializer.Deserialize<DevelopmentConfig>(yaml) ?? new DevelopmentConfig());
            }
            else
            {
                config = new DevelopmentConfig();
            }

            config.Project ??= new ProjectConfig();
            var trimmed = description?.Trim();
            config.Project.Description = string.IsNullOrEmpty(trimmed) ? null : trimmed;

            MdExplorer.Utilities.MdeRepoWriter.WriteDevelopmentConfig(filePath, config, new MdExplorer.Utilities.MdeWhy("aggiornata la descrizione del progetto", "project description updated"));
            _logger.LogInformation("Project description updated in {FilePath}", filePath);
        }

        public IList<ProjectParticipant> GetParticipants(string projectPath)
        {
            if (string.IsNullOrEmpty(projectPath) || !Directory.Exists(projectPath))
            {
                return new List<ProjectParticipant>();
            }

            var filePath = Path.Combine(projectPath, FileName);
            if (!File.Exists(filePath))
            {
                return new List<ProjectParticipant>();
            }

            try
            {
                var yaml = ReadConfigText(filePath);
                if (string.IsNullOrWhiteSpace(yaml))
                {
                    return new List<ProjectParticipant>();
                }

                var deserializer = new DeserializerBuilder()
                    .WithNamingConvention(CamelCaseNamingConvention.Instance)
                    .IgnoreUnmatchedProperties()
                    .Build();

                var config = deserializer.Deserialize<DevelopmentConfig>(yaml);
                return config?.Project?.Participants ?? new List<ProjectParticipant>();
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to read project participants from {FilePath}", filePath);
                return new List<ProjectParticipant>();
            }
        }

        public void SetParticipants(string projectPath, IList<ProjectParticipant> participants)
        {
            if (string.IsNullOrEmpty(projectPath))
            {
                throw new ArgumentException("projectPath is required", nameof(projectPath));
            }
            if (!Directory.Exists(projectPath))
            {
                throw new DirectoryNotFoundException($"Project path does not exist: {projectPath}");
            }

            var filePath = Path.Combine(projectPath, FileName);
            var deserializer = new DeserializerBuilder()
                .WithNamingConvention(CamelCaseNamingConvention.Instance)
                .IgnoreUnmatchedProperties()
                .Build();

            DevelopmentConfig config;
            if (File.Exists(filePath))
            {
                var yaml = ReadConfigText(filePath);
                config = string.IsNullOrWhiteSpace(yaml)
                    ? new DevelopmentConfig()
                    : (deserializer.Deserialize<DevelopmentConfig>(yaml) ?? new DevelopmentConfig());
            }
            else
            {
                config = new DevelopmentConfig();
            }

            config.Project ??= new ProjectConfig();

            var normalized = (participants ?? new List<ProjectParticipant>())
                .Where(p => p != null && !string.IsNullOrWhiteSpace(p.GitEmail))
                .Select(p => new ProjectParticipant
                {
                    GitEmail = p.GitEmail.Trim().ToLowerInvariant(),
                    GitName = p.GitName?.Trim(),
                    DisplayName = string.IsNullOrWhiteSpace(p.DisplayName) ? null : p.DisplayName.Trim(),
                    ChatEmail = string.IsNullOrWhiteSpace(p.ChatEmail) ? p.GitEmail.Trim().ToLowerInvariant() : p.ChatEmail.Trim(),
                    Manual = p.Manual
                })
                // Deduplicate by GitEmail — last write wins
                .GroupBy(p => p.GitEmail)
                .Select(g => g.Last())
                .ToList();

            config.Project.Participants = normalized;

            MdExplorer.Utilities.MdeRepoWriter.WriteDevelopmentConfig(filePath, config, new MdExplorer.Utilities.MdeWhy("aggiornati i partecipanti del progetto", "project participants updated"));
            _logger.LogInformation("Project participants updated in {FilePath} ({Count} entries)", filePath, normalized.Count);
        }

        public OkfConfig GetOkf(string projectPath) => ReadOkf(projectPath);

        /// <summary>Il gruppo <c>okf:</c> letto dal file, per chi non ha il servizio a portata di mano (chi scrive un documento nuovo).</summary>
        public static OkfConfig ReadOkf(string projectPath)
        {
            if (string.IsNullOrEmpty(projectPath) || !Directory.Exists(projectPath)) return null;
            var filePath = Path.Combine(projectPath, FileName);
            if (!File.Exists(filePath)) return null;
            var yaml = ReadConfigText(filePath);
            if (string.IsNullOrWhiteSpace(yaml)) return null;
            var deserializer = new DeserializerBuilder().WithNamingConvention(CamelCaseNamingConvention.Instance).IgnoreUnmatchedProperties().Build();
            return deserializer.Deserialize<DevelopmentConfig>(yaml)?.Okf;
        }

        public OkfConfig SetOkfEnabled(string projectPath, bool enabled)
            => WriteOkf(projectPath, old => new OkfConfig { Enabled = enabled, Native = old?.Native == true, Migrated = old?.Migrated == true },
                enabled
                    ? new MdExplorer.Utilities.MdeWhy("attivato OKF per il progetto", "OKF turned on for the project")
                    : new MdExplorer.Utilities.MdeWhy("disattivato OKF per il progetto", "OKF turned off for the project"));

        public OkfConfig SetOkfMigrated(string projectPath)
            => WriteOkf(projectPath, old => new OkfConfig { Enabled = true, Native = old?.Native == true, Migrated = true },
                new MdExplorer.Utilities.MdeWhy("progetto migrato a OKF", "project migrated to OKF"));

        /// <summary>Il testo di <c>.development.yml</c> con il progetto segnato come migrato, senza scrivere il file.</summary>
        public static string WithOkfMigrated(string original)
        {
            var deserializer = new DeserializerBuilder().WithNamingConvention(CamelCaseNamingConvention.Instance).IgnoreUnmatchedProperties().Build();
            var root = (string.IsNullOrWhiteSpace(original) ? null : deserializer.Deserialize<DevelopmentConfig>(original)) ?? new DevelopmentConfig();
            root.Okf = new OkfConfig { Enabled = true, Native = root.Okf?.Native == true, Migrated = true };
            return MdExplorer.Utilities.DevelopmentConfigWriter.Compose(original, root);
        }

        public OkfConfig SetOkfNative(string projectPath)
            => WriteOkf(projectPath, old => new OkfConfig { Enabled = true, Native = true, Migrated = old?.Migrated == true },
                new MdExplorer.Utilities.MdeWhy("progetto nato OKF", "project born OKF"));

        private OkfConfig WriteOkf(string projectPath, Func<OkfConfig, OkfConfig> change, MdExplorer.Utilities.MdeWhy why)
        {
            if (string.IsNullOrEmpty(projectPath)) throw new ArgumentException("projectPath is required", nameof(projectPath));
            if (!Directory.Exists(projectPath)) throw new DirectoryNotFoundException($"Project path does not exist: {projectPath}");

            var filePath = Path.Combine(projectPath, FileName);
            var deserializer = new DeserializerBuilder().WithNamingConvention(CamelCaseNamingConvention.Instance).IgnoreUnmatchedProperties().Build();
            DevelopmentConfig root = new DevelopmentConfig();
            if (File.Exists(filePath))
            {
                var yaml = ReadConfigText(filePath);
                if (!string.IsNullOrWhiteSpace(yaml)) root = deserializer.Deserialize<DevelopmentConfig>(yaml) ?? new DevelopmentConfig();
            }
            root.Okf = change(root.Okf);
            MdExplorer.Utilities.MdeRepoWriter.WriteDevelopmentConfig(filePath, root, why);
            // Le skill che hanno una variante OKF seguono subito la scelta, senza aspettare la prossima apertura.
            MdExplorer.Utilities.MdeSkillUpdater.SyncOkfVariant(projectPath);
            return root.Okf;
        }

        public AgentCardsConfig GetAgentCards(string projectPath)
        {
            if (string.IsNullOrEmpty(projectPath) || !Directory.Exists(projectPath)) return null;
            var filePath = Path.Combine(projectPath, FileName);
            if (!File.Exists(filePath)) return null;
            try
            {
                var yaml = ReadConfigText(filePath);
                if (string.IsNullOrWhiteSpace(yaml)) return null;
                var deserializer = new DeserializerBuilder().WithNamingConvention(CamelCaseNamingConvention.Instance).IgnoreUnmatchedProperties().Build();
                return deserializer.Deserialize<DevelopmentConfig>(yaml)?.AgentCards;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to read agentCards config from {FilePath}", filePath);
                return null;
            }
        }

        public AgentCardsConfig SetAgentCards(string projectPath, AgentCardsConfig config)
        {
            if (string.IsNullOrEmpty(projectPath)) throw new ArgumentException("projectPath is required", nameof(projectPath));
            if (!Directory.Exists(projectPath)) throw new DirectoryNotFoundException($"Project path does not exist: {projectPath}");
            if (config == null) throw new ArgumentNullException(nameof(config));

            var filePath = Path.Combine(projectPath, FileName);
            var deserializer = new DeserializerBuilder().WithNamingConvention(CamelCaseNamingConvention.Instance).IgnoreUnmatchedProperties().Build();
            DevelopmentConfig root = new DevelopmentConfig();
            if (File.Exists(filePath))
            {
                var yaml = ReadConfigText(filePath);
                if (!string.IsNullOrWhiteSpace(yaml)) root = deserializer.Deserialize<DevelopmentConfig>(yaml) ?? new DevelopmentConfig();
            }
            root.AgentCards = new AgentCardsConfig { RequireToolsAndRuntime = config.RequireToolsAndRuntime };
            MdExplorer.Utilities.MdeRepoWriter.WriteDevelopmentConfig(filePath, root,
                new MdExplorer.Utilities.MdeWhy("aggiornate le regole delle schede degli agenti", "agent card rules updated"));
            return root.AgentCards;
        }

        public AgentCityConfig AgentCityFromText(string developmentYml)
        {
            if (string.IsNullOrWhiteSpace(developmentYml)) return null;
            var usable = MdExplorer.Features.Configuration.DevelopmentConfigText.Prune(developmentYml);
            if (usable.Check.Unreadable != null)
                throw new InvalidOperationException(MdExplorer.Features.Services.UiText.Say(
                    $".development.yml non si legge (riga {usable.Check.Unreadable.Line}): {usable.Check.Unreadable.Detail}", $".development.yml cannot be read (line {usable.Check.Unreadable.Line}): {usable.Check.Unreadable.Detail}"));
            if (string.IsNullOrWhiteSpace(usable.Text)) return null;
            var deserializer = new DeserializerBuilder()
                .WithNamingConvention(CamelCaseNamingConvention.Instance)
                .IgnoreUnmatchedProperties()
                .Build();
            return deserializer.Deserialize<DevelopmentConfig>(usable.Text)?.AgentCity;
        }

        public AgentCityConfig GetAgentCity(string projectPath)
        {
            if (string.IsNullOrEmpty(projectPath) || !Directory.Exists(projectPath))
                return null;

            var filePath = Path.Combine(projectPath, FileName);
            if (!File.Exists(filePath))
                return null;

            try
            {
                var yaml = ReadConfigText(filePath);
                if (string.IsNullOrWhiteSpace(yaml))
                    return null;

                var deserializer = new DeserializerBuilder()
                    .WithNamingConvention(CamelCaseNamingConvention.Instance)
                    .IgnoreUnmatchedProperties()
                    .Build();

                var config = deserializer.Deserialize<DevelopmentConfig>(yaml);
                return config?.AgentCity;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to read agentCity config from {FilePath}", filePath);
                return null;
            }
        }

        /// <summary>
        /// Git <b>con un remoto <c>origin</c></b>. Non basta la presenza di <c>.git</c>: il
        /// worktree di un agente si prepara con un <c>fetch</c> e prende il branch base da
        /// <c>origin/HEAD</c>, e la consegna <b>pusha</b>. Su un repo solo locale il default
        /// acceso farebbe fallire ogni run al prepare — un default che rompe non è un default.
        /// <para>Lettura testuale di <c>.git/config</c>: questo metodo sta su un percorso caldo
        /// (il dispatcher lo interroga per ogni messaggio), aprire il repo sarebbe sproporzionato.</para>
        /// </summary>
        private static bool IsGitWithOrigin(string projectPath)
        {
            try
            {
                var gitPath = Path.Combine(projectPath, ".git");
                string configPath;

                if (Directory.Exists(gitPath))
                {
                    configPath = Path.Combine(gitPath, "config");
                }
                else if (File.Exists(gitPath))
                {
                    // worktree/submodule: '.git' è un file con "gitdir: <percorso>"
                    var line = File.ReadAllText(gitPath).Trim();
                    const string prefix = "gitdir:";
                    if (!line.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return false;
                    var dir = line.Substring(prefix.Length).Trim();
                    if (!Path.IsPathRooted(dir)) dir = Path.GetFullPath(Path.Combine(projectPath, dir));
                    configPath = Path.Combine(dir, "config");
                }
                else return false;

                return File.Exists(configPath)
                       && File.ReadAllText(configPath).Contains("[remote \"origin\"]", StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                // In dubbio, spento: un default che accende cose senza esserne certo è peggio
                // di un default che chiede all'utente di spuntare una casella.
                return false;
            }
        }

        /// <summary>
        /// Persist the federation activation (§12.4). When enabling for the first time and
        /// no room secret exists yet, one is generated (shared via git). Returns the config
        /// as persisted (with the generated secret, if any). Disabling keeps the secret so
        /// re-enabling reuses the same room key.
        /// </summary>
        public AgentCityConfig SetAgentCity(string projectPath, AgentCityConfig config)
        {
            if (string.IsNullOrEmpty(projectPath))
                throw new ArgumentException("projectPath is required", nameof(projectPath));
            if (!Directory.Exists(projectPath))
                throw new DirectoryNotFoundException($"Project path does not exist: {projectPath}");
            if (config == null)
                throw new ArgumentNullException(nameof(config));

            var filePath = Path.Combine(projectPath, FileName);
            var deserializer = new DeserializerBuilder()
                .WithNamingConvention(CamelCaseNamingConvention.Instance)
                .IgnoreUnmatchedProperties()
                .Build();

            DevelopmentConfig root;
            if (File.Exists(filePath))
            {
                var yaml = ReadConfigText(filePath);
                root = string.IsNullOrWhiteSpace(yaml)
                    ? new DevelopmentConfig()
                    : (deserializer.Deserialize<DevelopmentConfig>(yaml) ?? new DevelopmentConfig());
            }
            else
            {
                root = new DevelopmentConfig();
            }

            // Preserve an existing room secret (it is a shared credential): a caller that
            // did not carry it forward must not silently rotate the key for the whole team.
            var existingSecret = root.AgentCity?.RoomSecret;
            var secret = string.IsNullOrWhiteSpace(config.RoomSecret) ? existingSecret : config.RoomSecret.Trim();

            // First activation with no secret anywhere → generate one (fail-loud principle:
            // an enabled city without a room key is a broken precondition, so we fix it here).
            if (config.Enabled && string.IsNullOrWhiteSpace(secret))
                secret = GenerateRoomSecret();

            // La lista di manutenzione è preservata se il chiamante non la porta (una save di
            // enabled/ownership dalla UI non deve azzerare i WIP segnalati dal team).
            var maintenance = NormalizeMaintenance(config.Maintenance ?? root.AgentCity?.Maintenance);

            // Come il room secret: il relay URL è una scelta di squadra committata nel yml
            // (relay self-hosted); un caller che non lo porta non deve riportare la città
            // sul relay di default.
            var relayUrl = string.IsNullOrWhiteSpace(config.RelayUrl)
                ? root.AgentCity?.RelayUrl
                : config.RelayUrl.Trim();

            root.AgentCity = new AgentCityConfig
            {
                Enabled = config.Enabled,
                OwnershipDoc = string.IsNullOrWhiteSpace(config.OwnershipDoc) ? null : config.OwnershipDoc.Trim(),
                WorkflowDocs = NormalizeWorkflowDocs(config.WorkflowDocs),
                RoomSecret = string.IsNullOrWhiteSpace(secret) ? null : secret,
                RelayUrl = string.IsNullOrWhiteSpace(relayUrl) ? null : relayUrl,
                Maintenance = maintenance,
                UseAgentWorktrees = config.UseAgentWorktrees,   // Fase 7c: opt-in isolamento worktree
            };

            MdExplorer.Utilities.MdeRepoWriter.WriteDevelopmentConfig(filePath, root, new MdExplorer.Utilities.MdeWhy("aggiornata la configurazione della città degli agenti", "agent city configuration updated"));
            _logger.LogInformation("AgentCity config updated in {FilePath} (enabled={Enabled})", filePath, config.Enabled);
            return root.AgentCity;
        }

        /// <summary>
        /// L'elenco dei workflow com'è scritto: percorsi con '/', senza righe vuote; vuoto = nessuno (null, la riga sparisce).
        /// Lo stesso documento due volte è un errore detto, non un doppione tolto in silenzio.
        /// </summary>
        private static List<string> NormalizeWorkflowDocs(IEnumerable<string> docs)
        {
            var list = (docs ?? Enumerable.Empty<string>())
                .Where(d => !string.IsNullOrWhiteSpace(d))
                .Select(d => d.Trim().Replace('\\', '/').TrimStart('/'))
                .ToList();
            var twin = list.GroupBy(d => d, StringComparer.OrdinalIgnoreCase).FirstOrDefault(g => g.Count() > 1);
            if (twin != null)
                throw new InvalidOperationException(MdExplorer.Features.Services.UiText.Say(
                    $"Il documento del workflow '{twin.Key}' è nell'elenco due volte.", $"The workflow document '{twin.Key}' is listed twice."));
            return list.Count == 0 ? null : list;
        }

        public (string Secret, bool Created) EnsureRoomSecret(string projectPath)
        {
            if (string.IsNullOrEmpty(projectPath))
                throw new ArgumentException("projectPath is required", nameof(projectPath));
            if (!Directory.Exists(projectPath))
                throw new DirectoryNotFoundException($"Project path does not exist: {projectPath}");

            // Un gruppo spento non vuol dire «nessun segreto»: crearne uno aprirebbe una stanza diversa da quella dei colleghi.
            var filePath = Path.Combine(projectPath, FileName);
            var read = MdExplorer.Utilities.DevelopmentConfigFile.Read(filePath);
            if (read.IsOff("agentCity"))
                throw new MdExplorer.Utilities.DevelopmentConfigOffException(read.Check.Describe(MdExplorer.Features.Services.UiText.Say));
            var root = read.Config;
            var existing = root.AgentCity?.RoomSecret;
            if (!string.IsNullOrWhiteSpace(existing))
                return (existing.Trim(), false);

            // Solo il segreto: la città resta com'è (spenta se non c'era).
            root.AgentCity ??= new AgentCityConfig { Enabled = false };
            root.AgentCity.RoomSecret = GenerateRoomSecret();

            MdExplorer.Utilities.MdeRepoWriter.WriteDevelopmentConfig(filePath, root, new MdExplorer.Utilities.MdeWhy("aggiunto il segreto della chat del progetto: senza, la chat del team non si apre", "added the project chat secret: without it the team chat does not open"));
            _logger.LogInformation("Room secret del progetto creato in {FilePath}: servono commit e push", filePath);
            return (root.AgentCity.RoomSecret, true);
        }

        public string ReadRoomSecret(string projectPath)
        {
            if (string.IsNullOrEmpty(projectPath))
                throw new ArgumentException("projectPath is required", nameof(projectPath));
            var filePath = Path.Combine(projectPath, FileName);
            if (!File.Exists(filePath)) return null;
            // «Spento» non è «non c'è» (23/10): chi riceve null crea o sceglie un altro segreto.
            var read = MdExplorer.Utilities.DevelopmentConfigFile.Read(filePath);
            if (read.IsOff("agentCity"))
                throw new MdExplorer.Utilities.DevelopmentConfigOffException(read.Check.Describe(MdExplorer.Features.Services.UiText.Say));
            var secret = read.Config.AgentCity?.RoomSecret;
            return string.IsNullOrWhiteSpace(secret) ? null : secret.Trim();
        }

        /// <summary>
        /// Il segreto della stanza in un testo di <c>.development.yml</c> che non è sul disco (la versione pubblicata
        /// sull'origin). Passa dal controllo dello schema: se lì la città è spenta (scritta da un MDE più nuovo) è un errore che dice di
        /// aggiornare, perché un segreto letto a metà aprirebbe un'altra stanza. Null se la voce non c'è.
        /// </summary>
        public static string RoomSecretIn(string yaml, string where)
        {
            if (string.IsNullOrWhiteSpace(yaml)) return null;
            var deserializer = new DeserializerBuilder()
                .WithNamingConvention(CamelCaseNamingConvention.Instance)
                .IgnoreUnmatchedProperties()
                .Build();
            var usable = MdExplorer.Features.Configuration.DevelopmentConfigText.Prune(yaml);
            if (usable.Check.IsOff("agentCity"))
                throw new MdExplorer.Utilities.DevelopmentConfigOffException(usable.Check.Describe(MdExplorer.Features.Services.UiText.Say));
            try
            {
                var secret = deserializer.Deserialize<DevelopmentConfig>(usable.Text)?.AgentCity?.RoomSecret;
                return string.IsNullOrWhiteSpace(secret) ? null : secret.Trim();
            }
            catch (YamlDotNet.Core.YamlException ex)
            {
                throw new InvalidOperationException(MdExplorer.Features.Services.UiText.Say(
                    $"{FileName} in {where} non si legge (riga {ex.Start.Line}: {ex.InnerException?.Message ?? ex.Message}).",
                    $"{FileName} in {where} cannot be read (line {ex.Start.Line}: {ex.InnerException?.Message ?? ex.Message})."), ex);
            }
        }

        // Lista manutenzione normalizzata: trim, niente vuoti/duplicati (case-insensitive),
        // null se non resta nulla (così la sezione resta pulita nel YAML).
        private static List<string> NormalizeMaintenance(IEnumerable<string> names)
        {
            if (names == null) return null;
            var list = names
                .Where(n => !string.IsNullOrWhiteSpace(n))
                .Select(n => n.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            return list.Count == 0 ? null : list;
        }

        // Room secret = 32 random bytes, base64url (URL/YAML-safe, no padding). Shared via git.
        /// <summary>Un segreto della stanza nuovo (anche per la creazione da template: nasce nel suo commit).</summary>
        internal static string GenerateRoomSecret()
        {
            var bytes = System.Security.Cryptography.RandomNumberGenerator.GetBytes(32);
            return Convert.ToBase64String(bytes)
                .Replace('+', '-').Replace('/', '_').TrimEnd('=');
        }

        public ProjectIconConfig GetIcon(string projectPath)
        {
            if (string.IsNullOrEmpty(projectPath) || !Directory.Exists(projectPath))
            {
                return null;
            }

            var filePath = Path.Combine(projectPath, FileName);
            if (!File.Exists(filePath))
            {
                return null;
            }

            try
            {
                var yaml = ReadConfigText(filePath);
                if (string.IsNullOrWhiteSpace(yaml))
                {
                    return null;
                }

                var deserializer = new DeserializerBuilder()
                    .WithNamingConvention(CamelCaseNamingConvention.Instance)
                    .IgnoreUnmatchedProperties()
                    .Build();

                var config = deserializer.Deserialize<DevelopmentConfig>(yaml);
                var icon = config?.Project?.Icon;
                if (icon == null || string.IsNullOrWhiteSpace(icon.File))
                {
                    return null;
                }

                // Drop the reference if the PNG file no longer exists on disk —
                // a stale yaml would otherwise mislead the client into requesting it.
                // Resolve via the path stored in yaml first, then fall back to the
                // current canonical location (handles legacy entries that still
                // point to .md/project-icon.png).
                var iconAbs = Path.Combine(projectPath, icon.File.Replace('/', Path.DirectorySeparatorChar));
                if (File.Exists(iconAbs))
                {
                    return icon;
                }
                var canonicalAbs = Path.Combine(projectPath, IconRelativePath.Replace('/', Path.DirectorySeparatorChar));
                if (File.Exists(canonicalAbs))
                {
                    icon.File = IconRelativePath;
                    return icon;
                }
                return null;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to read project icon from {FilePath}", filePath);
                return null;
            }
        }

        public string GetIconAbsolutePath(string projectPath)
        {
            var icon = GetIcon(projectPath);
            if (icon == null) return null;
            return Path.Combine(projectPath, icon.File.Replace('/', Path.DirectorySeparatorChar));
        }

        public void SetIcon(string projectPath, byte[] pngBytes)
        {
            if (string.IsNullOrEmpty(projectPath))
            {
                throw new ArgumentException("projectPath is required", nameof(projectPath));
            }
            if (!Directory.Exists(projectPath))
            {
                throw new DirectoryNotFoundException($"Project path does not exist: {projectPath}");
            }
            if (pngBytes == null || pngBytes.Length == 0)
            {
                throw new ArgumentException("pngBytes is required", nameof(pngBytes));
            }

            // Create .mdMetadata/ on demand — it's a new folder introduced for
            // committable artifacts and most projects won't have it yet.
            var iconAbs = Path.Combine(projectPath, IconRelativePath.Replace('/', Path.DirectorySeparatorChar));
            var iconDir = Path.GetDirectoryName(iconAbs);
            if (!string.IsNullOrEmpty(iconDir) && !Directory.Exists(iconDir))
            {
                Directory.CreateDirectory(iconDir);
            }

            File.WriteAllBytes(iconAbs, pngBytes);

            // Cleanup the legacy location so the project doesn't keep an orphan
            // icon in the gitignored .md/ folder after migration.
            TryDeleteLegacyIcon(projectPath);

            var filePath = Path.Combine(projectPath, FileName);
            var deserializer = new DeserializerBuilder()
                .WithNamingConvention(CamelCaseNamingConvention.Instance)
                .IgnoreUnmatchedProperties()
                .Build();

            DevelopmentConfig config;
            if (File.Exists(filePath))
            {
                var yaml = ReadConfigText(filePath);
                config = string.IsNullOrWhiteSpace(yaml)
                    ? new DevelopmentConfig()
                    : (deserializer.Deserialize<DevelopmentConfig>(yaml) ?? new DevelopmentConfig());
            }
            else
            {
                config = new DevelopmentConfig();
            }

            config.Project ??= new ProjectConfig();
            config.Project.Icon = new ProjectIconConfig
            {
                File = IconRelativePath,
                UpdatedAt = DateTime.UtcNow.ToString("o")
            };

            MdExplorer.Utilities.MdeRepoWriter.WriteDevelopmentConfig(filePath, config, new MdExplorer.Utilities.MdeWhy("aggiornata l'icona del progetto", "project icon updated"));
            _logger.LogInformation("Project icon updated at {IconPath} ({Bytes} bytes)", iconAbs, pngBytes.Length);
        }

        private void TryDeleteLegacyIcon(string projectPath)
        {
            var legacyAbs = Path.Combine(projectPath, LegacyIconRelativePath.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(legacyAbs)) return;
            try
            {
                File.Delete(legacyAbs);
                _logger.LogInformation("Removed legacy icon at {LegacyPath}", legacyAbs);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to remove legacy icon at {LegacyPath}", legacyAbs);
            }
        }

        public void RemoveIcon(string projectPath)
        {
            if (string.IsNullOrEmpty(projectPath))
            {
                throw new ArgumentException("projectPath is required", nameof(projectPath));
            }
            if (!Directory.Exists(projectPath))
            {
                return;
            }

            var iconAbs = Path.Combine(projectPath, IconRelativePath.Replace('/', Path.DirectorySeparatorChar));
            try
            {
                if (File.Exists(iconAbs))
                {
                    File.Delete(iconAbs);
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to delete project icon at {IconPath}", iconAbs);
            }

            // Also wipe the legacy .md/ copy if it's still there from the
            // pre-migration version of the feature.
            TryDeleteLegacyIcon(projectPath);

            var filePath = Path.Combine(projectPath, FileName);
            if (!File.Exists(filePath))
            {
                return;
            }

            try
            {
                var yaml = ReadConfigText(filePath);
                if (string.IsNullOrWhiteSpace(yaml)) return;

                var deserializer = new DeserializerBuilder()
                    .WithNamingConvention(CamelCaseNamingConvention.Instance)
                    .IgnoreUnmatchedProperties()
                    .Build();
                var config = deserializer.Deserialize<DevelopmentConfig>(yaml);
                if (config?.Project?.Icon == null) return;

                config.Project.Icon = null;

                MdExplorer.Utilities.MdeRepoWriter.WriteDevelopmentConfig(filePath, config, new MdExplorer.Utilities.MdeWhy("tolta l'icona del progetto", "project icon removed"));
                _logger.LogInformation("Project icon reference removed from {FilePath}", filePath);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to clear project icon reference in {FilePath}", filePath);
            }
        }
    }
}
