using Ad.Tools.Dal;
using Ad.Tools.Dal.Concrete;
using Ad.Tools.Dal.Extensions;
using Ad.Tools.FluentMigrator.Interfaces;
using FluentMigrator.Runner;
using LibGit2Sharp;
using MdExplorer.Abstractions.DB;
using MdExplorer.Abstractions.Entities.UserDB;
using MdExplorer.Abstractions.Interfaces;
using MdExplorer.Abstractions.Models;
using MdExplorer.DataAccess.Engine;
using MdExplorer.DataAccess.Project.Mapping;
using MdExplorer.Features.Utilities;
using MdExplorer.Migrations;
using MdExplorer.Migrations.EngineDb.Version202107;
using MdExplorer.Migrations.ProjectDb.Version202109;
using MdExplorer.Migrations.ProjectDb.Version2022;
using MDExplorer.DataAccess.Mapping;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using static Ad.Tools.FluentMigrator.FluentMigratorDI;
using MdExplorer.Utilities;

namespace MdExplorer.Service
{
    public class ProjectsManager
    {
        /// <param name="requestedHarness">
        /// Harness chosen right now by the creation dialog. <c>null</c> — the normal case when
        /// re-opening a project — means "read it from the project": the choice lives in
        /// .development.yml, not in the request. See HarnessSettings.Resolve.
        /// </param>
        /// <summary>
        /// Si entra da ospiti nella copia di lavoro di un agente (o si torna al progetto): stesse basi dati e stesso
        /// indice di un progetto aperto, ma <b>nessun file tracciato viene scritto</b>. L'apertura normale
        /// distribuisce skill e configurazione dell'ambiente agentico e può riscrivere <c>.development.yml</c>: in
        /// una copia quel file finirebbe nel commit dell'agente. Qui si portano solo i file per-installazione, che
        /// git ignora (modelli di esportazione, elenchi delle cartelle da ignorare), copiandoli dal progetto.
        /// </summary>
        public static void PointAtWorkingCopy(IServiceProvider serviceProvider, string copyPath, string projectPath)
        {
            if (!string.Equals(Path.GetFullPath(copyPath), Path.GetFullPath(projectPath), StringComparison.Ordinal))
            {
                foreach (var name in new[] { ".mdFoldersIgnore", ".mdapplicationtoopen", ".mdchangeignore" })
                {
                    var from = Path.Combine(projectPath, name);
                    var to = Path.Combine(copyPath, name);
                    if (File.Exists(from) && !File.Exists(to)) File.Copy(from, to);
                }
                CopyPerInstallFolder(Path.Combine(projectPath, ".md"), Path.Combine(copyPath, ".md"));
            }

            var appdata = CrossPlatformPath.GetAppDataPath();
            var hash = Helper.HGetHashString(copyPath);
            var databasePath = $"Data Source = {Path.Combine(appdata, "MdExplorer.db")}";
            var databasePathEngine = $"Data Source = {Path.Combine(appdata, $"MdEngine_{hash}.db")}";
            var databasePathProject = $"Data Source = {Path.Combine(copyPath, ".md", $"MdProject_{hash}.db")}";
            Directory.CreateDirectory(Path.Combine(copyPath, ".md"));
            UpgradeDatabases(null, databasePathEngine, databasePathProject);

            serviceProvider.ReplaceDalFeatures(typeof(SettingsMap).Assembly, new DatabaseSQLite(), typeof(IUserSettingsDB), databasePath);
            serviceProvider.ReplaceDalFeatures(typeof(MarkdownFileMap).Assembly, new DatabaseSQLite(), typeof(IEngineDB), databasePathEngine);
            serviceProvider.ReplaceDalFeatures(typeof(SemanticClusterMap).Assembly, new DatabaseSQLite(), typeof(IProjectDB), databasePathProject);

            var extensionConfig = serviceProvider.GetService<Features.Configuration.Interfaces.IApplicationExtensionConfiguration>();
            extensionConfig?.SetProjectPath(copyPath);
        }

        /// <summary>Copia una cartella per-installazione, senza le basi dati (ogni cartella ha la sua) e senza sovrascrivere.</summary>
        private static void CopyPerInstallFolder(string from, string to)
        {
            if (!Directory.Exists(from)) return;
            Directory.CreateDirectory(to);
            foreach (var file in Directory.GetFiles(from))
            {
                var name = Path.GetFileName(file);
                if (name.StartsWith("MdProject_", StringComparison.OrdinalIgnoreCase)) continue;
                var target = Path.Combine(to, name);
                if (!File.Exists(target)) File.Copy(file, target);
            }
            foreach (var dir in Directory.GetDirectories(from))
                CopyPerInstallFolder(dir, Path.Combine(to, Path.GetFileName(dir)));
        }

        public static bool SetNewProject(IServiceProvider serviceProvider, string pathFromParameter, bool initializeGit = true, HarnessTarget? requestedHarness = null)
        {
            // Sonde dei tempi (PerfTrace): spente costano un confronto per fase.
            using var perf = PerfTrace.Phases("SetNewProject");
            // Fuseki/Jena skills are deployed only for projects configured for Fuseki.
            var fusekiEnabled = IsFusekiEnabled(serviceProvider, pathFromParameter);
            perf.Mark("IsFusekiEnabled (DB utente)");
            // I gruppi di funzionalita' MCP accesi per questo progetto: finiscono nelle
            // configurazioni degli ambienti agentici come `--groups`, e da li' nel contesto
            // della chat. Vedi McpToolGroupsSettings.
            var mcpGroups = McpGroupsArgument(serviceProvider, pathFromParameter);
            perf.Mark("McpGroupsArgument (DB utente)");
            ConfigTemplates(pathFromParameter, null, requestedHarness, fusekiEnabled, mcpGroups);
            perf.Mark("ConfigTemplates (file, skill, configurazioni MCP)");

            // Initialize Git repository only if requested
            bool gitInitialized = false;
            if (initializeGit)
            {
                gitInitialized = InitializeGitRepository(pathFromParameter);
                perf.Mark("InitializeGitRepository");
            }

            // Ensure the per-install MDE artifacts are git-ignored. Runs for BOTH freshly
            // initialized and pre-existing repositories (e.g. a documentation repo shared
            // across clients), unlike InitializeGitRepository which bails out when .git exists.
            EnsureGitignoreEntries(pathFromParameter);
            perf.Mark("EnsureGitignoreEntries");
            EnsureGitattributesEntries(pathFromParameter);
            perf.Mark("EnsureGitattributesEntries");

            // For repositories where those artifacts were already committed (the typical
            // shared-docs case), .gitignore alone is not enough — stop tracking them so they
            // stop being versioned. Files are kept on disk; the staged removal is committed
            // with the client's next commit.
            UntrackPerInstallArtifacts(pathFromParameter);
            perf.Mark("UntrackPerInstallArtifacts (git)");

            // Mark Search answer documents are session artifacts: previous sessions'
            // files are meaningless (their chat context is gone), so start clean.
            CleanMarkSearchArtifacts(pathFromParameter);
            perf.Mark("CleanMarkSearchArtifacts");

            var appdata = CrossPlatformPath.GetAppDataPath();
            var databasePath = $"Data Source = {Path.Combine(appdata, "MdExplorer.db")}";
            var currentDirectory = pathFromParameter;
            var hash = Helper.HGetHashString(currentDirectory);
            var databasePathEngine = $"Data Source = {Path.Combine(appdata, $"MdEngine_{hash}.db")}";
            var databasePathProject = $"Data Source = {Path.Combine(currentDirectory, ".md", $"MdProject_{hash}.db")}";

            // NOTE: Don't migrate MdExplorer.db here - it's already migrated at startup in SetProjectInitialization
            // Only migrate the project-specific databases (Engine and Project)
            UpgradeDatabases(null, databasePathEngine, databasePathProject);
            perf.Mark("UpgradeDatabases (migrazioni engine+progetto)");

            serviceProvider.ReplaceDalFeatures(typeof(SettingsMap).Assembly,
                                    new DatabaseSQLite(), typeof(IUserSettingsDB),
                                    databasePath);
            serviceProvider.ReplaceDalFeatures(typeof(MarkdownFileMap).Assembly,
                                   new DatabaseSQLite(), typeof(IEngineDB),
                                   databasePathEngine);
            serviceProvider.ReplaceDalFeatures(typeof(SemanticClusterMap).Assembly,
                                   new DatabaseSQLite(), typeof(IProjectDB),
                                   databasePathProject);
            perf.Mark("ReplaceDalFeatures x3 (session factory)");

            // Update application extension configuration with new project path
            var extensionConfig = serviceProvider.GetService<Features.Configuration.Interfaces.IApplicationExtensionConfiguration>();
            extensionConfig?.SetProjectPath(pathFromParameter);
            perf.Mark("SetProjectPath estensioni");

            // Migration complete
            return gitInitialized;
        }

        /// <summary>
        /// Reads the global UserDB to tell whether the project at <paramref name="projectPath"/>
        /// has the Apache Jena Fuseki integration enabled. Used to gate the deployment
        /// of the Fuseki/Jena skills. Safe: returns false on any error or when the
        /// project / settings row does not exist yet.
        /// </summary>
        internal static bool IsFusekiEnabled(IServiceProvider serviceProvider, string projectPath)
        {
            if (serviceProvider == null || string.IsNullOrWhiteSpace(projectPath))
                return false;
            try
            {
                var db = serviceProvider.GetService<IUserSettingsDB>();
                if (db == null) return false;

                db.BeginTransaction();
                try
                {
                    var project = FindProjectByPath(db, projectPath);
                    if (project == null) return false;

                    var settings = db.GetDal<ProjectFusekiSettings>().GetList()
                        .FirstOrDefault(s => s.Project.Id == project.Id);
                    return settings?.Enabled ?? false;
                }
                finally
                {
                    db.Commit();
                }
            }
            catch (Exception ex)
            {
                // Un progetto senza riga di impostazioni torna `false` dal percorso normale, qui
                // sopra: se si arriva in questo catch è andato storto qualcosa che nessuno aveva
                // previsto. Per questo il messaggio dice la CONSEGUENZA e non solo l'errore: dal
                // 04/06/2026 al 22/09/2026 un "check failed" scarno ha nascosto una query che non
                // si traduceva in SQL, e nel frattempo le skill Fuseki non le aggiornava nessuno.
                // Non si solleva: aprire un progetto non deve fallire per la scelta di installare
                // tre skill — ma non deve nemmeno succedere di nascosto.
                Console.WriteLine($"[ProjectsManager] ⚠️ Non si è potuto sapere se Fuseki è attivo per " +
                                  $"{projectPath}: {ex.Message}. Le skill Fuseki/Jena (TBox/ABox/SHACL) NON " +
                                  "verranno installate né aggiornate per questo progetto.");
                return false;
            }
        }

        /// <summary>
        /// Il progetto con questo percorso, o null.
        /// <para>
        /// ⚠️ <b>Due passaggi, e il secondo dopo <c>.ToList()</c></b>: <c>GetList()</c> è un
        /// <c>IQueryable</c>, quindi quello che gli si scrive dentro deve diventare SQL, e NHibernate
        /// <b>non traduce</b> né <c>string.Equals(a, b, StringComparison)</c> né <c>TrimEnd</c> —
        /// solleva <c>NotSupportedException</c>. Prima l'uguaglianza esatta, che il database sa fare
        /// e che risolve il caso normale senza leggere la tabella; poi, solo se non ha trovato nulla,
        /// il confronto tollerante in memoria (la tabella dei progetti è di poche righe).
        /// </para>
        /// <para>
        /// Sta qui, in un posto solo, perché la stessa riga scritta a mano una quarta volta
        /// rifarebbe lo stesso errore: è successo per davvero (22/09/2026).
        /// </para>
        /// </summary>
        private static Project FindProjectByPath(IUserSettingsDB db, string projectPath)
        {
            if (db == null || string.IsNullOrWhiteSpace(projectPath)) return null;

            var dal = db.GetDal<Project>();
            var exact = dal.GetList().FirstOrDefault(p => p.Path == projectPath);
            if (exact != null) return exact;

            var normalized = projectPath.TrimEnd('/', '\\');
            var all = dal.GetList().ToList();
            Project ByPath(string path) => all.FirstOrDefault(p => p.Path != null &&
                string.Equals(p.Path.TrimEnd('/', '\\'), path, StringComparison.OrdinalIgnoreCase));

            // La copia di lavoro di un agente ({progetto}/.worktrees/slot-N) non è un progetto registrato: le
            // impostazioni (motore, gruppi MCP, accesso al web) sono quelle del progetto a cui appartiene. Senza,
            // MarkAgent dentro la copia lavorava con i valori di fabbrica.
            return ByPath(normalized) ?? ByPath(ProjectOfWorkingCopy(normalized));
        }

        /// <summary>
        /// Il progetto a cui appartiene la copia di lavoro di un agente (<c>{progetto}/.worktrees/slot-N</c>), oppure
        /// <c>null</c> se il percorso non è una copia.
        /// </summary>
        public static string ProjectOfWorkingCopy(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return null;
            var copy = path.TrimEnd('/', '\\');
            var pool = Path.GetDirectoryName(copy);
            if (pool == null || !string.Equals(Path.GetFileName(pool),
                    Services.FoldersIgnoreService.AgentWorktreesFolder, StringComparison.OrdinalIgnoreCase))
                return null;
            return Path.GetDirectoryName(pool);
        }

        /// <summary>
        /// This is a function called when a new Folder is selected.
        /// When a new folder is selected i need reinitialize all dbs and prepare eventually new one or migrate them
        /// </summary>
        /// <param name="services"></param>
        /// <param name="pathFromParameter"></param>
        public static void SetProjectInitialization(IServiceCollection services, string pathFromParameter)
        {

            var appdata = CrossPlatformPath.GetAppDataPath();
            var databasePath = $"Data Source = {Path.Combine(appdata, "MdExplorer.db")}";
            var currentDirectory = ConfigFileSystemWatchers(services, pathFromParameter);

            // Only configure templates if we have a valid project path (not the app directory)
            // This prevents writing to Program Files which requires admin permissions
            if (!string.IsNullOrEmpty(pathFromParameter) && Directory.Exists(pathFromParameter))
            {
                ConfigTemplates(currentDirectory, services);
            }
            var hash = Helper.HGetHashString(currentDirectory);
            var databasePathEngine = $"Data Source = {Path.Combine(appdata, $"MdEngine_{hash}.db")}";
            var databasePathProject = $"Data Source = {Path.Combine(appdata, $"MdProject_{hash}.db")}";

            UpgradeDatabases(databasePath, databasePathEngine, databasePathProject);

            services.AddDalFeatures(typeof(SettingsMap).Assembly,
                                    new DatabaseSQLite(), typeof(IUserSettingsDB),
                                    databasePath);

            services.AddDalFeatures(typeof(MarkdownFileMap).Assembly,
                                   new DatabaseSQLite(), typeof(IEngineDB),
                                   databasePathEngine);

            services.AddDalFeatures(typeof(SemanticClusterMap).Assembly,
                                   new DatabaseSQLite(), typeof(IProjectDB),
                                   databasePathProject);
        }

        /// <summary>
        /// Migrate database is done using "custom" serviceCollection.
        /// </summary>
        /// <param name="databasePath">Main MdExplorer.db path (can be null to skip migration)</param>
        /// <param name="databasePathEngine">Engine database path (optional)</param>
        /// <param name="databaseProject">Project database path (optional)</param>
        private static void UpgradeDatabases(string databasePath, string databasePathEngine = null, string databaseProject = null)
        {
            // Migrate main database (MdExplorer.db) only if path is provided
            if (databasePath != null)
            {
                IServiceCollection localServices = new ServiceCollection();
                localServices.AddFluentMigratorFeatures(
                                                (rb) =>
                                                {
                                                    rb.AddSQLite()
                                                    .WithGlobalConnectionString(databasePath)
                                                    .ScanIn(typeof(M2021_06_23_001).Assembly)
                                                    .For.Migrations();
                                                }, "SQLite");
                var builder = localServices.BuildServiceProvider();
                Migrate(builder);
            }
            if (databasePathEngine!=null)
            {
                IServiceCollection engineServices = new ServiceCollection();
                engineServices.AddFluentMigratorFeatures(
                                              (rb) =>
                                              {
                                                  rb.AddSQLite()
                                                  .WithGlobalConnectionString(databasePathEngine)
                                                  .ScanIn(typeof(ME2021_07_23_001).Assembly)
                                                  .For.Migrations();
                                              }, "SQLite");
                var engineBuilder = engineServices.BuildServiceProvider();
                Migrate(engineBuilder);
            }
            if (databaseProject != null)
            {
                IServiceCollection projectServices = new ServiceCollection();
                projectServices.AddFluentMigratorFeatures(
                                              (rb) =>
                                              {
                                                  rb.AddSQLite()
                                                  .WithGlobalConnectionString(databaseProject)
                                                  .ScanIn(typeof(MP2022_10_09_001).Assembly)
                                                  .For.Migrations();
                                              }, "SQLite");
                var projectBuilder = projectServices.BuildServiceProvider();
                Migrate(projectBuilder);
            }

        }

        private static void Migrate(ServiceProvider builder)
        {
            var scope = builder.CreateScope();
            var migrateUserSettings = scope.ServiceProvider.GetService<IEngineMigrator>();
            migrateUserSettings.UpgradeDatabase();
            scope.Dispose();
            builder.Dispose();
        }

/// <summary>
/// Validates and resolves the effective project path.
/// If the provided path is invalid, defaults to the application's base directory.
/// </summary>
/// <param name="services">Service collection (kept for backward compatibility but no longer used)</param>
/// <param name="pathFromParameter">The path parameter to validate</param>
/// <returns>The validated effective path</returns>
private static string ConfigFileSystemWatchers(IServiceCollection services, string pathFromParameter)
{
    string effectivePath = pathFromParameter;

    // Check if pathFromParameter is null, empty, or not a valid directory path.
    // Path.GetDirectoryName on a simple string like "5000" returns an empty string.
    if (string.IsNullOrEmpty(effectivePath) || !Directory.Exists(effectivePath))
    {
        // If pathFromParameter is not a valid directory, default to the application's base directory.
        effectivePath = AppDomain.CurrentDomain.BaseDirectory;
    }

    // NOTE: Legacy FileSystemWatcher singleton has been removed.
    // Multi-client support now uses IFileSystemWatcherManager for per-connection watchers.
    // The FileSystemWatcherManager is registered in Startup.cs.

    return effectivePath; // Return the path that was actually used.
}

        public static void ConfigTemplates(string mdPath, IServiceCollection services = null, HarnessTarget? requestedHarness = null, bool fusekiEnabled = false, string mcpGroupsArgument = null)
        {
            //var directory = $"{Path.GetDirectoryName(mdPath)}{Path.DirectorySeparatorChar}.md";
            var directory = $"{mdPath}{Path.DirectorySeparatorChar}.md";
            var directoryEmoji = $"{directory}{Path.DirectorySeparatorChar}EmojiForPandoc";
            Directory.CreateDirectory(directory);
            Directory.CreateDirectory($"{directory}{Path.DirectorySeparatorChar}templates");
            Directory.CreateDirectory(directoryEmoji);
            // Lo schema JSON del workflow, per gli editor esterni (sprint 2026-12-15-Tipo-Di-Dato-Obbligatorio, F3).
            if (Directory.Exists(mdPath))
                MdExplorer.Features.Agents.Workflow.WorkflowSchema.WriteProjectCopy(mdPath);

            // Copy configuration files to project root if they don't exist
            CopyConfigurationFilesToProject(mdPath, requestedHarness, fusekiEnabled, mcpGroupsArgument);

            var assembly = Assembly.GetExecutingAssembly();
            var embeddedSubfolder = "MdExplorer.Service.EmojiForPandoc.";
            var embeddedEmojies = assembly.GetManifestResourceNames();
            var selectedEmojies = embeddedEmojies.Where(_ => _.Contains(embeddedSubfolder))
                    .Select(_ => new { EmbeddedName = _, Name = _.Replace(embeddedSubfolder, string.Empty) }).ToArray();
            if (services != null)
            {
                services.AddSingleton(typeof(IServerCache), new ServerCache { Emojies = selectedEmojies.Select(_ => _.Name).ToArray() });
            }            
            
            foreach (var itemEmoj in selectedEmojies)
            {
                FileUtil.ExtractResFile(itemEmoj.EmbeddedName, $@"{directoryEmoji}{Path.DirectorySeparatorChar}{itemEmoj.Name}");
            }
            //Directory.CreateDirectory(@".md");
            Directory.CreateDirectory($@"{directory}{
                Path.DirectorySeparatorChar}templates");
            Directory.CreateDirectory($@"{directory}{
                Path.DirectorySeparatorChar}templates{
                Path.DirectorySeparatorChar}pdf");
            Directory.CreateDirectory($@"{directory}{
                Path.DirectorySeparatorChar}templates{
                Path.DirectorySeparatorChar}word");

            FileUtil.ExtractResFile("MdExplorer.Service.templates.pdf.eisvogel.tex", $@"{
                directory}{
                Path.DirectorySeparatorChar}templates{
                Path.DirectorySeparatorChar}pdf{
                Path.DirectorySeparatorChar}eisvogel.tex");
            // Crea template reference.docx (template di default)
            var referencePath = $@"{directory}{Path.DirectorySeparatorChar}templates{Path.DirectorySeparatorChar}word{Path.DirectorySeparatorChar}reference.docx";
            if (!File.Exists(referencePath))
            {
                FileUtil.ExtractResFile("MdExplorer.Service.templates.word.reference.docx", referencePath);
            }
            
            var minutePath = $@"{directory}{Path.DirectorySeparatorChar}templates{Path.DirectorySeparatorChar}word{Path.DirectorySeparatorChar}minute.docx";
            if (!File.Exists(minutePath))
            {
                FileUtil.ExtractResFile("MdExplorer.Service.templates.word.reference.docx", minutePath);
            }
            var projectPath = $@"{directory}{Path.DirectorySeparatorChar}templates{Path.DirectorySeparatorChar}word{Path.DirectorySeparatorChar}project.docx";
            if (!File.Exists(projectPath))
            {
                FileUtil.ExtractResFile("MdExplorer.Service.templates.word.reference.docx", projectPath);
            }
            
            // NUOVO: Crea directory per template pages
            Directory.CreateDirectory($"{directory}{Path.DirectorySeparatorChar}templates{Path.DirectorySeparatorChar}word{Path.DirectorySeparatorChar}pages");
            Directory.CreateDirectory($"{directory}{Path.DirectorySeparatorChar}templates{Path.DirectorySeparatorChar}word{Path.DirectorySeparatorChar}pages{Path.DirectorySeparatorChar}covers");
            Directory.CreateDirectory($"{directory}{Path.DirectorySeparatorChar}templates{Path.DirectorySeparatorChar}word{Path.DirectorySeparatorChar}pages{Path.DirectorySeparatorChar}disclaimers");
            Directory.CreateDirectory($"{directory}{Path.DirectorySeparatorChar}templates{Path.DirectorySeparatorChar}word{Path.DirectorySeparatorChar}pages{Path.DirectorySeparatorChar}appendices");

            // NUOVO: Copia template pages da embedded resources
            CopyPageTemplates(directory);

            // External apps documentation
            var directoryExternalApps = $"{directory}{Path.DirectorySeparatorChar}external-apps";
            Directory.CreateDirectory(directoryExternalApps);

            var dualModeGuidePath = $"{directoryExternalApps}{Path.DirectorySeparatorChar}MdE-Dual-Mode-App-Guide.md";
            if (!File.Exists(dualModeGuidePath))
            {
                FileUtil.ExtractResFile("MdExplorer.Service.external_apps.MdE-Dual-Mode-App-Guide.md", dualModeGuidePath);
            }

            var protocolDocPath = $"{directoryExternalApps}{Path.DirectorySeparatorChar}MdE-External-App-Protocol.md";
            if (!File.Exists(protocolDocPath))
            {
                FileUtil.ExtractResFile("MdExplorer.Service.external_apps.MdE-External-App-Protocol.md", protocolDocPath);
            }

        }
        
        private static void CopyPageTemplates(string mdDirectory)
        {
            var pageTemplates = new[]
            {
                ("covers.standard.md", $@"templates{Path.DirectorySeparatorChar}word{Path.DirectorySeparatorChar}pages{Path.DirectorySeparatorChar}covers{Path.DirectorySeparatorChar}standard.md"),
                ("covers.project.md", $@"templates{Path.DirectorySeparatorChar}word{Path.DirectorySeparatorChar}pages{Path.DirectorySeparatorChar}covers{Path.DirectorySeparatorChar}project.md"),
                ("disclaimers.confidential.md", $@"templates{Path.DirectorySeparatorChar}word{Path.DirectorySeparatorChar}pages{Path.DirectorySeparatorChar}disclaimers{Path.DirectorySeparatorChar}confidential.md"),
                ("appendices.signatures.md", $@"templates{Path.DirectorySeparatorChar}word{Path.DirectorySeparatorChar}pages{Path.DirectorySeparatorChar}appendices{Path.DirectorySeparatorChar}signatures.md")
            };

            foreach (var (resourceName, destinationPath) in pageTemplates)
            {
                var fullPath = $"{mdDirectory}{Path.DirectorySeparatorChar}{destinationPath}";
                if (!File.Exists(fullPath))
                {
                    FileUtil.ExtractResFile($"MdExplorer.Service.templates.word.pages.{resourceName}", fullPath);
                }
            }
        }
        
        private static void CopyConfigurationFilesToProject(string projectPath, HarnessTarget? requestedHarness = null, bool fusekiEnabled = false, string mcpGroupsArgument = null)
        {
            try
            {
                using var perf = PerfTrace.Phases("SetNewProject › ConfigTemplates");
                EnsureBaseConfigurationFiles(projectPath);
                perf.Mark("EnsureBaseConfigurationFiles");

                // L'harness si risolve DOPO i file base: la scelta vive in .development.yml, che
                // deve gia' esistere perche' ci si possa scrivere dentro senza perdere i default
                // del template embedded.
                var harness = HarnessSettings.Resolve(projectPath, requestedHarness);
                perf.Mark("HarnessSettings.Resolve");
                InstallHarnessAssets(projectPath, harness, fusekiEnabled);
                perf.Mark("InstallHarnessAssets (skill, agenti, istruzioni)");
                AlignTemplateSkills(projectPath, harness);
                perf.Mark("AlignTemplateSkills");
                AlignMdeAssets(projectPath, harness);
                perf.Mark("AlignMdeAssets");

                RegisterMcpServerForHarness(projectPath, harness, mcpGroupsArgument);
                perf.Mark("RegisterMcpServerForHarness");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error copying configuration files: {ex.Message}");
                // Non-critical error, continue without the files
            }
        }

        /// <summary>
        /// Switches an EXISTING project to the given harness: persists the choice, installs the
        /// instructions and the three catalogs where the new harness wants them, registers the MCP
        /// server and updates the .gitignore.
        /// <para>
        /// The previous harness folder keeps the group's own files (instructions, their skills), but
        /// loses the copies MDE made there: the <c>mde-*</c> skills, agents and prompts and the
        /// template skills (09/11/2026, the user's decision: no doubt about which harness is in use).
        /// MDE can remake those whenever it wants; the removal is committed like the rest.
        /// </para>
        /// </summary>
        public static void ApplyHarness(IServiceProvider serviceProvider, string projectPath, HarnessTarget harness,
            string model = null, bool setModel = false)
        {
            if (string.IsNullOrWhiteSpace(projectPath) || !Directory.Exists(projectPath))
                throw new DirectoryNotFoundException($"Project path does not exist: {projectPath}");

            // .development.yml deve esistere prima che ci si scriva l'harness dentro.
            EnsureBaseConfigurationFiles(projectPath);
            HarnessSettings.Write(projectPath, harness, model, setModel);

            var fusekiEnabled = IsFusekiEnabled(serviceProvider, projectPath);
            InstallHarnessAssets(projectPath, harness, fusekiEnabled);
            AlignTemplateSkills(projectPath, harness);
            AlignMdeAssets(projectPath, harness);
            RegisterMcpServerForHarness(projectPath, harness, McpGroupsArgument(serviceProvider, projectPath));
            EnsureGitignoreEntries(projectPath);
            EnsureGitattributesEntries(projectPath);
        }

        /// <summary>
        /// Le skill, gli agenti e i prompt <c>mde-*</c> fanno parte del repository (09/11/2026, decisione dell'utente). All'apertura e al
        /// cambio di motore:
        /// <list type="number">
        /// <item>le copie nelle cartelle di un motore che il progetto non usa si tolgono (un progetto passato da Copilot a Claude aveva
        /// ancora <c>.github/skills/mde-*</c>, prima nascoste da <c>.gitignore</c>); quelle di un motore personale, escluse da git
        /// su questa macchina, restano;</item>
        /// <item>quelle del motore del progetto non ancora salvate (nuove, cambiate, o escluse dalla riga che MDE scriveva nel
        /// <c>.gitignore</c>) si segnalano al commit automatico: un progetto aperto per la prima volta con questo MDE le ha già sul
        /// disco, aggiornate, e MdeSkillUpdater non le riscrive.</item>
        /// </list>
        /// </summary>
        private static void AlignMdeAssets(string projectPath, HarnessTarget harness)
        {
            if (harness == HarnessTarget.None) return;
            try
            {
                var layout = HarnessLayout.For(harness);
                var why = new MdeWhy($"skill, agenti e prompt di MDE nel repository, nella cartella di {layout.Id}; tolte le copie dei motori che il progetto non usa",
                                     $"MDE skills, agents and prompts in the repository, in the {layout.Id} folder; removed the copies of the engines the project does not use");
                var excludeFile = Path.Combine(projectPath, ".git", "info", "exclude");
                var excluded = File.Exists(excludeFile)
                    ? File.ReadAllLines(excludeFile).Select(l => l.Trim()).ToHashSet(StringComparer.Ordinal)
                    : new HashSet<string>(StringComparer.Ordinal);

                foreach (var other in HarnessLayout.All.Where(l => l.Target != layout.Target))
                {
                    if (other.GitignorePatterns.Any(p => IsMdeAssetPattern(p) && excluded.Contains(p))) continue;   // motore personale
                    foreach (var folder in new[] { other.SkillsFolder, other.AgentsFolder, other.PromptsFolder })
                    {
                        var dir = Path.Combine(projectPath, folder.Replace('/', Path.DirectorySeparatorChar));
                        if (!Directory.Exists(dir)) continue;
                        foreach (var entry in Directory.EnumerateFileSystemEntries(dir, "mde-*").ToList())
                        {
                            if (Directory.Exists(entry)) Directory.Delete(entry, recursive: true); else File.Delete(entry);
                            MdeRepoWriter.NotifyWritten(entry, why);
                            Console.WriteLine($"[ProjectsManager] {projectPath}: tolto {Path.GetRelativePath(projectPath, entry)} (motore {other.Id}, il progetto usa {layout.Id})");
                        }
                        if (!Directory.EnumerateFileSystemEntries(dir).Any()) Directory.Delete(dir);
                    }
                    var root = Path.Combine(projectPath, other.RootFolder);
                    if (Directory.Exists(root) && !Directory.EnumerateFileSystemEntries(root).Any()) Directory.Delete(root);
                }

                if (!Repository.IsValid(projectPath)) return;
                using var repo = new Repository(projectPath);
                var folders = new[] { layout.SkillsFolder, layout.AgentsFolder, layout.PromptsFolder };
                var status = repo.RetrieveStatus(new StatusOptions
                {
                    IncludeIgnored = true, RecurseIgnoredDirs = true, RecurseUntrackedDirs = true, PathSpec = folders.Select(f => f + "/").ToArray(),
                });
                var pending = status
                    .Where(e => e.State != FileStatus.Unaltered && e.State != FileStatus.Nonexistent)
                    .Select(e => e.FilePath.Replace('\\', '/'))
                    .Where(MdeOwnedFiles.IsMdeAsset)
                    .ToList();
                foreach (var file in pending)
                    MdeRepoWriter.NotifyWritten(Path.Combine(projectPath, file.Replace('/', Path.DirectorySeparatorChar)), why);
                if (pending.Count > 0)
                    Console.WriteLine($"[ProjectsManager] {projectPath}: {pending.Count} file mde-* di {layout.Id} da salvare nel repository");
            }
            catch (Exception ex)
            {
                // Come l'installazione dell'harness: il progetto si apre lo stesso, il motivo resta nel log.
                Console.WriteLine($"[ProjectsManager] {projectPath}: file mde-* non riallineati: {ex.Message}");
            }
        }

        /// <summary>
        /// Le skill dei template nella cartella del motore del progetto, e nessuna copia nelle cartelle degli altri motori
        /// (09/11/2026, decisione dell'utente: nessun dubbio su quale harness si usa). Vale all'apertura e al cambio di motore: un
        /// progetto creato quando MDE le copiava in <c>.claude/skills/</c> si sistema da solo, con il commit automatico «MDE: …».
        /// Le copie di un motore personale (escluse da git) restano. Senza motore non si tocca niente.
        /// </summary>
        private static void AlignTemplateSkills(string projectPath, HarnessTarget harness)
        {
            if (harness == HarnessTarget.None) return;
            try
            {
                var skills = MdExplorer.Services.Templates.TemplateSkillFolders.Declared(projectPath);
                if (skills.Count == 0) return;
                var layout = HarnessLayout.For(harness);
                var placement = MdExplorer.Services.Templates.TemplateSkillFolders.Place(projectPath, skills, layout);
                if (!placement.Changed) return;
                var why = new MdeWhy($"le skill dei template nella cartella delle skill di {layout.Id} ({layout.SkillsFolder}/), tolte dalle cartelle degli altri motori",
                                     $"the template skills in the {layout.Id} skills folder ({layout.SkillsFolder}/), removed from the other engines' folders");
                foreach (var file in placement.Written)
                    MdeRepoWriter.NotifyWritten(Path.Combine(projectPath, file.Replace('/', Path.DirectorySeparatorChar)), why);
                foreach (var folder in placement.Removed)
                    MdeRepoWriter.NotifyWritten(Path.Combine(projectPath, folder.Replace('/', Path.DirectorySeparatorChar)), why);
                Console.WriteLine($"[ProjectsManager] {projectPath}: skill dei template in {layout.SkillsFolder}/ ({string.Join(", ", placement.Names)}); tolte: {string.Join(", ", placement.Removed)}");
            }
            catch (Exception ex)
            {
                // Come l'installazione dell'harness: il progetto si apre lo stesso, il motivo resta nel log.
                Console.WriteLine($"[ProjectsManager] {projectPath}: skill dei template non riallineate: {ex.Message}");
            }
        }

        /// <summary>
        /// Il motore scelto su QUESTA macchina, quando è diverso dal predefinito del progetto (16/10/2026,
        /// P7): riceve le skill, gli agenti e i prompt <c>mde-*</c> nelle sue cartelle e la registrazione del
        /// server MCP, così MarkAgent ha gli stessi strumenti che avrebbe col predefinito. Il file di
        /// istruzioni no: è del team, sta in git, e lo decide il predefinito.
        /// <para>
        /// Le cartelle <c>mde-*</c> di quel layout vanno in <c>.git/info/exclude</c>, che resta su questa
        /// macchina: il <c>.gitignore</c> del team non deve cambiare per una scelta personale, e senza
        /// l'esclusione quei file comparirebbero in attesa di commit.
        /// </para>
        /// </summary>
        public static void ApplyPersonalEngine(IServiceProvider serviceProvider, string projectPath, MdExplorer.Utilities.MarkAgentEngine engine)
        {
            try
            {
                var harness = MdExplorer.Utilities.MarkAgentEngines.HarnessFor(engine);
                var declared = HarnessSettings.Read(projectPath) ?? HarnessTarget.None;
                if (harness == HarnessTarget.None || harness == declared) return;

                var layout = HarnessLayout.For(harness);
                PreparePersonalEngineFiles(projectPath, layout, IsFusekiEnabled(serviceProvider, projectPath));
                RegisterMcpServerForHarness(projectPath, harness, McpGroupsArgument(serviceProvider, projectPath));
                Console.WriteLine($"[ProjectsManager] Motore personale {layout.Id} (predefinito del progetto: {HarnessSettings.IdOf(declared)}): skill mde-* e MCP installati, esclusi da git in .git/info/exclude.");
            }
            catch (Exception ex)
            {
                // Come l'installazione dell'harness: il progetto si apre lo stesso, il motivo resta nel log.
                Console.WriteLine($"[ProjectsManager] Impossibile preparare il motore personale per {projectPath}: {ex.Message}");
            }
        }

        /// <summary>
        /// La parte su disco di <see cref="ApplyPersonalEngine"/>: prima l'esclusione locale, poi i cataloghi
        /// <c>mde-*</c> (così nessun file compare in attesa di commit nemmeno per un istante). Senza file di istruzioni.
        /// </summary>
        public static void PreparePersonalEngineFiles(string projectPath, HarnessLayout layout, bool fusekiEnabled)
        {
            ExcludeLocally(projectPath, layout.GitignorePatterns);
            MdeSkillUpdater.EnsureCatalogsInstalled(projectPath, layout, fusekiEnabled);

            // Le skill dei template anche per il motore personale (09/11/2026), escluse da git come le mde-*: il repository del
            // gruppo non cambia. Prima l'esclusione, poi la copia; la copia del motore del progetto resta.
            var skills = MdExplorer.Services.Templates.TemplateSkillFolders.Declared(projectPath);
            if (skills.Count == 0) return;
            ExcludeLocally(projectPath, skills.Select(s => MdExplorer.Services.Templates.TemplateSkillFolders.ExcludeLine(layout, s.Name)));
            var declared = HarnessSettings.Read(projectPath) ?? HarnessTarget.None;
            var keep = declared == HarnessTarget.None ? Array.Empty<HarnessLayout>() : new[] { HarnessLayout.For(declared) };
            MdExplorer.Services.Templates.TemplateSkillFolders.Place(projectPath, skills, layout, keep);
        }

        /// <summary>Aggiunge a <c>.git/info/exclude</c> i pattern che mancano. Niente <c>.git</c> come cartella = niente da fare.</summary>
        private static void ExcludeLocally(string projectPath, IEnumerable<string> patterns)
        {
            var gitDir = Path.Combine(projectPath, ".git");
            if (!Directory.Exists(gitDir))
            {
                Console.WriteLine($"[ProjectsManager] {projectPath}: .git non è una cartella, nessuna esclusione locale scritta.");
                return;
            }
            var excludePath = Path.Combine(gitDir, "info", "exclude");
            Directory.CreateDirectory(Path.GetDirectoryName(excludePath));
            var existing = File.Exists(excludePath) ? File.ReadAllText(excludePath) : string.Empty;
            var lines = existing.Split('\n').Select(l => l.Trim()).ToHashSet();
            var missing = patterns.Where(p => !lines.Contains(p)).ToList();
            if (missing.Count == 0) return;

            var block = new StringBuilder();
            if (existing.Length > 0 && !existing.EndsWith("\n")) block.AppendLine();
            block.AppendLine("# MdExplorer: skill mde-* e dei template del motore scelto su questa macchina (non del progetto)");
            foreach (var p in missing) block.AppendLine(p);
            File.AppendAllText(excludePath, block.ToString());
        }

        /// <summary>
        /// The project configuration files that do not depend on the agent harness. Idempotent:
        /// every file is written only when missing, so calling this twice costs nothing.
        /// </summary>
        /// <summary>
        /// Un progetto creato da template (P5): ciò che la prima apertura scriverebbe nei file tracciati va nel commit della
        /// creazione, altrimenti il progetto nasce con modifiche in attesa di commit (che fermano aggiornamenti e metodi). Una base
        /// che porta già questi file (la demo) resta com'è: il suo motore è il predefinito del gruppo.
        /// </summary>
        /// <returns>Il motore del progetto, e se l'ha deciso la richiesta (false = c'era già nella base).</returns>
        public static (HarnessTarget Harness, bool Chosen) PrepareTemplateProject(string projectPath, HarnessTarget? requested)
        {
            EnsureBaseConfigurationFiles(projectPath);
            var declared = HarnessSettings.Read(projectPath);
            var harness = declared ?? requested ?? HarnessTarget.None;
            if (declared == null) HarnessSettings.Write(projectPath, harness);
            EnsureGitignoreEntries(projectPath);
            EnsureGitattributesEntries(projectPath);

            // I tre file di configurazione di questa installazione: git li ignora, come nella demo.
            var gitignore = Path.Combine(projectPath, ".gitignore");
            var lines = File.ReadAllLines(gitignore).Select(l => l.Trim()).ToHashSet(StringComparer.Ordinal);
            var missing = new[] { ".mdapplicationtoopen", ".mdchangeignore", ".mdFoldersIgnore" }.Where(f => !lines.Contains(f)).ToList();
            if (missing.Count > 0)
                File.AppendAllText(gitignore, "# MDE — configurazione di questa installazione\n" + string.Join("\n", missing) + "\n");
            return (harness, declared == null);
        }

        private static void EnsureBaseConfigurationFiles(string projectPath)
        {
            // Copy .mdapplicationtoopen file
            var mdApplicationToOpenPath = Path.Combine(projectPath, ".mdapplicationtoopen");
            if (!File.Exists(mdApplicationToOpenPath))
            {
                FileUtil.ExtractResFile("MdExplorer.Service..mdapplicationtoopen", mdApplicationToOpenPath);
                Console.WriteLine($"Created configuration file: {mdApplicationToOpenPath}");
            }

            // Copy .mdchangeignore file
            var mdChangeIgnorePath = Path.Combine(projectPath, ".mdchangeignore");
            if (!File.Exists(mdChangeIgnorePath))
            {
                FileUtil.ExtractResFile("MdExplorer.Service..mdchangeignore", mdChangeIgnorePath);
                Console.WriteLine($"Created configuration file: {mdChangeIgnorePath}");
            }

            // Copy .mdFoldersIgnore file
            var mdFoldersIgnorePath = Path.Combine(projectPath, ".mdFoldersIgnore");
            if (!File.Exists(mdFoldersIgnorePath))
            {
                FileUtil.ExtractResFile("MdExplorer.Service..mdFoldersIgnore", mdFoldersIgnorePath);
                Console.WriteLine($"Created folders ignore configuration file: {mdFoldersIgnorePath}");
            }

            // Copy .development.yml file — deve esistere prima che si scriva harness.target.
            var developmentConfigPath = Path.Combine(projectPath, ".development.yml");
            if (!File.Exists(developmentConfigPath))
            {
                FileUtil.ExtractResFile("MdExplorer.Service..development.yml", developmentConfigPath);
                Console.WriteLine($"Created development configuration file: {developmentConfigPath}");
                MdeRepoWriter.NotifyWritten(developmentConfigPath, new MdeWhy("creata la configurazione del progetto", "project configuration created"));
            }
        }

        /// <summary>
        /// Installs the project instructions and the three catalogs (skills, agents, prompts) at
        /// the places the project's harness prescribes. A project that declares no harness gets
        /// none of them — and that is said out loud, not guessed away.
        /// </summary>
        private static void InstallHarnessAssets(string projectPath, HarnessTarget harness, bool fusekiEnabled)
        {
            if (harness == HarnessTarget.None)
            {
                Console.WriteLine("[ProjectsManager] harness.target = none: no instructions, skills, agents or prompts installed.");
                return;
            }

            var layout = HarnessLayout.For(harness);

            var instructionsPath = layout.InstructionsFullPath(projectPath);
            Directory.CreateDirectory(Path.GetDirectoryName(instructionsPath));
            if (!File.Exists(instructionsPath))
            {
                FileUtil.ExtractResFile(layout.InstructionsResource, instructionsPath);
                Console.WriteLine($"Created project instructions file ({layout.Id}): {instructionsPath}");
                MdeRepoWriter.NotifyWritten(instructionsPath, new MdeWhy(
                    $"create le istruzioni per {layout.Id}, con il blocco di MDE sulle sue skill",
                    $"instructions for {layout.Id} created, with the MDE block about its skills"));
            }
            else
            {
                // Il file nasce una volta sola ed è del gruppo: di MDE è solo il blocco sulle skill (MdeInstructionsBlock, sprint «File di
                // sistema di MDE» S4), che si porta alla versione di oggi; il paragrafo delle versioni precedenti diventa il blocco.
                try
                {
                    if (MdeInstructionsBlock.ApplyToFile(instructionsPath, layout.SkillRelativePath("mde-doc")))
                        Console.WriteLine($"[ProjectsManager] MDE block updated in {instructionsPath}");
                }
                catch (InvalidOperationException ex)
                {
                    Console.WriteLine($"[ProjectsManager] {instructionsPath}: {ex.Message}");
                }
            }

            // Version-aware install/update. Each MdE-managed asset has an `mde:` block in its
            // frontmatter; the updater upgrades it on every project open if the embedded version
            // is newer, but leaves user-customized files alone (when `origin` differs or is missing).
            MdeSkillUpdater.EnsureCatalogsInstalled(projectPath, layout, fusekiEnabled);
        }


        /// <summary>
        /// Gli argomenti che portano i gruppi di funzionalità al server MCP, o <c>null</c> quando
        /// non c'è niente da restringere (tutti i gruppi accesi: la riga di comando resta quella
        /// di sempre).
        /// </summary>
        private static System.Text.Json.Nodes.JsonArray McpGroupsArgs(string mcpGroupsArgument)
            => string.IsNullOrWhiteSpace(mcpGroupsArgument)
                ? null
                : new System.Text.Json.Nodes.JsonArray("--groups", mcpGroupsArgument);

        /// <summary>L'argv di opencode (eseguibile + argomenti), che vuole un array unico.</summary>
        private static System.Text.Json.Nodes.JsonArray McpArgv(string mcpExePath, string mcpGroupsArgument)
            => string.IsNullOrWhiteSpace(mcpGroupsArgument)
                ? new System.Text.Json.Nodes.JsonArray(mcpExePath)
                : new System.Text.Json.Nodes.JsonArray(mcpExePath, "--groups", mcpGroupsArgument);

        /// <summary>
        /// Gli argomenti della forma <c>dotnet run</c> (solo dev box). Il <c>--</c> separa gli
        /// argomenti di <c>dotnet run</c> da quelli del programma: senza, <c>--groups</c> lo
        /// mangerebbe <c>dotnet</c>.
        /// </summary>
        private static System.Text.Json.Nodes.JsonArray McpDotnetRunArgs(string mcpProjectPath, string mcpGroupsArgument)
            => string.IsNullOrWhiteSpace(mcpGroupsArgument)
                ? new System.Text.Json.Nodes.JsonArray("run", "--project", mcpProjectPath)
                : new System.Text.Json.Nodes.JsonArray("run", "--project", mcpProjectPath, "--", "--groups", mcpGroupsArgument);

        private static System.Text.Json.Nodes.JsonArray McpDotnetRunArgv(string mcpProjectPath, string mcpGroupsArgument)
            => string.IsNullOrWhiteSpace(mcpGroupsArgument)
                ? new System.Text.Json.Nodes.JsonArray("dotnet", "run", "--project", mcpProjectPath)
                : new System.Text.Json.Nodes.JsonArray("dotnet", "run", "--project", mcpProjectPath, "--", "--groups", mcpGroupsArgument);

        /// <summary>
        /// I gruppi di funzionalità MCP del progetto, pronti per <c>--groups</c>. <c>null</c> = non
        /// restringere niente.
        /// <para>
        /// Se il catalogo dei gruppi non si riesce a leggere (il server MCP non c'è, o non risponde)
        /// <b>non si indovina</b>: si scrive perché in console e si lascia la configurazione senza
        /// <c>--groups</c>, cioè con tutti i tool — il comportamento di sempre. Spegnerne a caso
        /// sarebbe peggio: l'AI non saprebbe di avere strumenti che invece esistono.
        /// </para>
        /// </summary>
        /// <summary>
        /// The engine and model of the project (sprint 2026-09-29-Motore-LLM-Unico, D1): <c>Project.MarkAgentEngine</c>
        /// (NULL = the harness of the repository) and the model chosen for it in the MarkAgent tab, or the engine's default.
        /// <see cref="MarkAgentEngine.None"/> when the project is not registered.
        /// </summary>
        internal static (MdExplorer.Utilities.MarkAgentEngine Engine, string Model) ProjectEngine(IUserSettingsDB db, string projectPath)
        {
            if (db == null || string.IsNullOrWhiteSpace(projectPath)) return (MdExplorer.Utilities.MarkAgentEngine.None, null);
            db.BeginTransaction();
            try
            {
                var project = FindProjectByPath(db, projectPath);
                if (project == null) return (MdExplorer.Utilities.MarkAgentEngine.None, null);
                var engine = MdExplorer.Utilities.MarkAgentEngines.Resolve(project.MarkAgentEngine, projectPath, out _);
                return (engine, MdExplorer.Utilities.MarkAgentEngines.ModelOf(project, engine));
            }
            finally
            {
                db.Commit();
            }
        }

        /// <summary>
        /// Il motore e il modello di «Descrivi con Mark»: il motore del progetto (lo stesso di MarkAgent) e il modello scelto
        /// per descrivere con quel motore; se non è stato scelto, il predefinito per descrivere del motore, altrimenti quello
        /// del tab (22/10/2026).
        /// </summary>
        internal static (MdExplorer.Utilities.MarkAgentEngine Engine, string Model) CodeDescriptionEngine(IUserSettingsDB db, string projectPath)
        {
            if (db == null || string.IsNullOrWhiteSpace(projectPath)) return (MdExplorer.Utilities.MarkAgentEngine.None, null);
            db.BeginTransaction();
            try
            {
                var project = FindProjectByPath(db, projectPath);
                if (project == null) return (MdExplorer.Utilities.MarkAgentEngine.None, null);
                var engine = MdExplorer.Utilities.MarkAgentEngines.Resolve(project.MarkAgentEngine, projectPath, out _);
                return (engine, MdExplorer.Utilities.MarkAgentEngines.CodeDescriptionModelOf(project, engine)
                                ?? MdExplorer.Utilities.MarkAgentEngines.CodeDescriptionDefaultModelOf(engine)
                                ?? MdExplorer.Utilities.MarkAgentEngines.ModelOf(project, engine));
            }
            finally
            {
                db.Commit();
            }
        }

        /// <summary>Per la combo della finestra Ambiente di sviluppo: il motore, il modello scelto per descrivere (o null) e quello del tab.</summary>
        internal static (MdExplorer.Utilities.MarkAgentEngine Engine, string Chosen, string TabModel) CodeDescriptionChoice(IUserSettingsDB db, string projectPath)
        {
            Project project;
            db.Clear();
            db.BeginTransaction();
            try { project = FindProjectByPath(db, projectPath); }
            finally { db.Commit(); }
            // il messaggio fuori dalla transazione: UiText legge la lingua dal DB
            if (project == null) throw new InvalidOperationException(MdExplorer.Features.Services.UiText.Say($"Progetto non registrato: {projectPath}", $"Project not registered: {projectPath}"));
            var engine = MdExplorer.Utilities.MarkAgentEngines.Resolve(project.MarkAgentEngine, projectPath, out _);
            return (engine, MdExplorer.Utilities.MarkAgentEngines.CodeDescriptionModelOf(project, engine), MdExplorer.Utilities.MarkAgentEngines.ModelOf(project, engine));
        }

        /// <summary>Salva il modello di «Descrivi con Mark» per il motore in vigore; null o vuoto = come il tab MarkAgent.</summary>
        internal static void SaveCodeDescriptionModel(IUserSettingsDB db, string projectPath, string model)
        {
            // motore e messaggi fuori dalla transazione: UiText legge la lingua dal DB
            var (engine, _, _) = CodeDescriptionChoice(db, projectPath);
            if (engine == MdExplorer.Utilities.MarkAgentEngine.None)
                throw new InvalidOperationException(MdExplorer.Features.Services.UiText.Say(
                    "Il progetto non ha un motore di MarkAgent: sceglilo nelle impostazioni del progetto.",
                    "The project has no MarkAgent engine: choose it in the project settings."));
            db.Clear();
            db.BeginTransaction();
            try
            {
                var project = FindProjectByPath(db, projectPath);
                MdExplorer.Utilities.MarkAgentEngines.SetCodeDescriptionModel(project, engine, model);
                db.GetDal<Project>().Save(project);
                db.Commit();
            }
            catch
            {
                db.Rollback();
                throw;
            }
        }

        /// <summary>
        /// «Analizza il codice» del grafo del codice (D28): scegliere un linguaggio da analizzare è chiedere gli strumenti
        /// <c>code_*</c>. Se il progetto ha una lista di gruppi MCP salvata (che vince su quelli automatici) e non contiene
        /// <c>code</c>, lo aggiunge. Restituisce l'argomento <c>--groups</c> da registrare, o null se il progetto non è
        /// fra quelli registrati (nessuna sessione da aggiornare).
        /// </summary>
        internal static string TurnOnCodeMcpGroup(IUserSettingsDB db, string projectPath) => TurnOnMcpGroup(db, projectPath, "code");

        /// <summary>
        /// Come <see cref="TurnOnCodeMcpGroup"/> per un gruppo qualunque: collegare una radice remota (sprint
        /// 2026-10-21-Cartella-Remota-Via-SSH, F4) è chiedere gli strumenti <c>remote_*</c>.
        /// </summary>
        internal static string TurnOnMcpGroup(IUserSettingsDB db, string projectPath, string group)
        {
            db.Clear();
            db.BeginTransaction();
            try
            {
                var project = FindProjectByPath(db, projectPath);
                if (project == null) { db.Commit(); return null; }
                if (!string.IsNullOrWhiteSpace(project.McpToolGroups) &&
                    !project.McpToolGroups.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                        .Contains(group, StringComparer.OrdinalIgnoreCase))
                {
                    project.McpToolGroups = project.McpToolGroups.TrimEnd(',') + "," + group;
                    db.GetDal<Project>().Save(project);
                }
                var argument = McpToolGroupsSettings.ToArgument(McpToolGroupsSettings.Resolve(project, db, out _));
                db.Commit();
                return argument;
            }
            catch
            {
                db.Rollback();
                throw;
            }
        }

        /// <summary>
        /// L'utente ha acceso «Consenti alla chat l'accesso al web» in questo progetto (<c>Project.ChatWebAccessEnabled</c>)?
        /// Si legge a ogni messaggio della chat, in una transazione propria e corta. Un progetto che non c'è, o un DB che non
        /// risponde, vale «spento»: si nega, che è com'era prima, e il log dice perché.
        /// </summary>
        public static bool ChatWebAccessEnabled(IUserSettingsDB db, string projectPath)
        {
            if (db == null || string.IsNullOrWhiteSpace(projectPath)) return false;
            try
            {
                db.BeginTransaction();
                try
                {
                    return FindProjectByPath(db, projectPath)?.ChatWebAccessEnabled ?? false;
                }
                finally
                {
                    db.Commit();
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[ProjectsManager] accesso web della chat non letto per {projectPath}: {ex.Message}. Resta spento.");
                return false;
            }
        }

        internal static string McpGroupsArgument(IServiceProvider serviceProvider, string projectPath)
            => McpGroupsArgument(serviceProvider?.GetService<IUserSettingsDB>(), projectPath);

        /// <inheritdoc cref="McpGroupsArgument(IServiceProvider, string)"/>
        internal static string McpGroupsArgument(IUserSettingsDB db, string projectPath)
        {
            if (db == null || string.IsNullOrWhiteSpace(projectPath))
                return null;

            // Il DB si apre con BEGIN IMMEDIATE: dentro la transazione solo le righe, i file (.development.yml) dopo.
            // Il 06/11/2026 (Windows, primo avvio dopo un aggiornamento) tutto dentro ha tenuto il lock 6,5 s: l'apertura
            // del progetto ferma e AgentMessageDispatcher in coda. Le fasi dicono quale pezzo costa (MDE_PERF_TRACE=1).
            using var perf = PerfTrace.Phases("McpGroupsArgument");
            try
            {
                string chosenGroups, path;
                McpToolGroupsSettings.DefaultInputs inputs = null;
                db.BeginTransaction();
                try
                {
                    var project = FindProjectByPath(db, projectPath);
                    perf.Mark("FindProjectByPath (DB)");
                    if (project == null) return null;

                    chosenGroups = project.McpToolGroups;
                    path = project.Path;
                    inputs = string.IsNullOrWhiteSpace(chosenGroups)
                        ? McpToolGroupsSettings.ReadDefaultInputs(project, db, perf)
                        : McpToolGroupsSettings.ReadAgentsInputs(project, db);   // gli strumenti degli agenti non seguono la scelta
                }
                finally
                {
                    db.Commit();
                }
                perf.Mark("Commit");

                return McpToolGroupsSettings.ToArgument(McpToolGroupsSettings.Resolve(chosenGroups, inputs, path, perf));
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[ProjectsManager] gruppi MCP non determinati per {projectPath}: {ex.Message}. " +
                                  "La configurazione resta con tutti i tool.");
                return null;
            }
        }

        /// <summary>
        /// Riscrive la registrazione del server MCP per il progetto, con i gruppi dati.
        /// <para>
        /// Serve quando i gruppi cambiano dalle impostazioni: senza, la scelta resterebbe nel
        /// database e nessun ambiente agentico la vedrebbe. Vale dalla sessione di chat successiva.
        /// </para>
        /// </summary>
        public static void RefreshMcpRegistration(string projectPath, string mcpGroupsArgument)
        {
            if (string.IsNullOrWhiteSpace(projectPath)) return;
            RegisterMcpServerForHarness(projectPath, MarkAgentEngines.HarnessOf(projectPath), mcpGroupsArgument);
        }

        /// <summary>
        /// Registers the MdExplorer MCP server where the project's harness looks for it.
        /// Copilot reads <c>.vscode/mcp.json</c> and <c>~/.copilot/mcp-config.json</c>; opencode
        /// reads its own config. A project with no harness gets no registration: the choice is
        /// exclusive, so we do not scatter configuration for a tool this project does not use.
        /// </summary>
        private static void RegisterMcpServerForHarness(string projectPath, HarnessTarget harness, string mcpGroupsArgument = null)
        {
            switch (harness)
            {
                case HarnessTarget.Copilot:
                    // Create .vscode folder with MCP server configuration
                    CreateVsCodeMcpConfig(projectPath, mcpGroupsArgument);
                    // Create .copilot folder with MCP server configuration (for Copilot CLI)
                    CreateCopilotCliMcpConfig(projectPath, mcpGroupsArgument);
                    break;

                case HarnessTarget.OpenCode:
                    CreateOpenCodeMcpConfig(mcpGroupsArgument);
                    break;

                case HarnessTarget.Claude:
                    // User scope through Claude Code's own CLI: same reasoning as Copilot and opencode (the
                    // entry holds THIS installation's executable path, so it does not belong in the project).
                    ClaudeCodeMcp.RegisterInstallationForUser(mcpGroupsArgument);
                    break;

                case HarnessTarget.Codex:
                    // User scope through Codex's own config writer: same reasoning as Claude Code.
                    CodexMcp.RegisterInstallationForUser(mcpGroupsArgument);
                    break;

                default:
                    Console.WriteLine("[ProjectsManager] harness.target = none: no MCP server registration.");
                    break;
            }
        }

        /// <summary>
        /// La cartella della configurazione globale di opencode, dove opencode la LEGGE: <c>$XDG_CONFIG_HOME/opencode</c> se la
        /// variabile è impostata, altrimenti <c>~/.config/opencode</c> (anche su Windows). Prima MDE scriveva sempre la seconda:
        /// con <c>XDG_CONFIG_HOME</c> impostata opencode non vedeva il server di MDE (provato il 27/11/2026 con `opencode mcp list`:
        /// «No MCP servers configured»; senza la variabile «mdexplorer connected»). Pura: si prova senza toccare l'ambiente.
        /// </summary>
        public static string OpenCodeConfigDirectory(string xdgConfigHome, string userHome)
            => Path.Combine(!string.IsNullOrWhiteSpace(xdgConfigHome) && Path.IsPathRooted(xdgConfigHome)
                ? xdgConfigHome
                : Path.Combine(userHome, ".config"), "opencode");

        /// <summary>
        /// Adds the MdExplorer server to opencode's global config
        /// (<see cref="OpenCodeConfigDirectory"/>/<c>opencode.json</c>, key <c>mcp</c>).
        /// <para>
        /// Global and not the project's own <c>opencode.json</c> on purpose: the entry carries the
        /// absolute path of THIS installation's MCP executable, which committed in a project file
        /// would be noise — or a broken path — for everyone else on the team. Same reasoning as
        /// <see cref="CreateCopilotCliMcpConfig"/>.
        /// </para>
        /// <para>
        /// The file is merged, never rewritten: only the <c>mcp.mdexplorer</c> entry is touched,
        /// so a user's own opencode configuration survives untouched.
        /// </para>
        /// </summary>
        private static void CreateOpenCodeMcpConfig(string mcpGroupsArgument = null)
        {
            try
            {
                var configDir = OpenCodeConfigDirectory(Environment.GetEnvironmentVariable("XDG_CONFIG_HOME"),
                    Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
                Directory.CreateDirectory(configDir);

                var configPath = Path.Combine(configDir, "opencode.json");
                const string serverKey = "mdexplorer";

                var baseDir = AppDomain.CurrentDomain.BaseDirectory;
                var mcpExePath = ResolveMcpExecutable(baseDir);

                // In opencode `command` is an ARRAY (argv), not a string.
                System.Text.Json.Nodes.JsonObject serverEntry;
                if (mcpExePath != null)
                {
                    serverEntry = new System.Text.Json.Nodes.JsonObject
                    {
                        ["type"] = "local",
                        ["command"] = McpArgv(mcpExePath, mcpGroupsArgument),
                        ["enabled"] = true
                    };
                }
                else
                {
                    // Dev box with sources but nothing built yet — last resort, same caveat as
                    // the Copilot CLI path (see ResolveMcpExecutable).
                    var mcpProjectPath = FindMcpProjectPath(baseDir);
                    serverEntry = new System.Text.Json.Nodes.JsonObject
                    {
                        ["type"] = "local",
                        ["command"] = McpDotnetRunArgv(mcpProjectPath, mcpGroupsArgument),
                        ["enabled"] = true
                    };
                }

                System.Text.Json.Nodes.JsonObject root;
                if (File.Exists(configPath))
                {
                    root = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(configPath))?.AsObject()
                           ?? new System.Text.Json.Nodes.JsonObject();
                }
                else
                {
                    root = new System.Text.Json.Nodes.JsonObject
                    {
                        ["$schema"] = "https://opencode.ai/config.json"
                    };
                }

                if (root["mcp"] is not System.Text.Json.Nodes.JsonObject servers)
                {
                    servers = new System.Text.Json.Nodes.JsonObject();
                    root["mcp"] = servers;
                }

                // Write when missing, or heal an entry whose launch target no longer resolves —
                // never replace a working user customization.
                var entryMissing = !servers.ContainsKey(serverKey);
                var entryBroken = servers[serverKey] is System.Text.Json.Nodes.JsonObject existing
                                  && OpenCodeMcpEntryLaunchTargetMissing(existing);
                // Stessa ragione del writer di Copilot: la nostra voce con gruppi vecchi va riscritta.
                var entryGroupsStale = mcpExePath != null
                                  && servers[serverKey] is System.Text.Json.Nodes.JsonObject groupsEntry
                                  && groupsEntry["command"] is System.Text.Json.Nodes.JsonArray argv
                                  && argv.Count > 0
                                  && McpEntryGroupsStale(argv[0]?.GetValue<string>(),
                                                         new System.Text.Json.Nodes.JsonArray(
                                                             argv.Skip(1).Select(n => (System.Text.Json.Nodes.JsonNode)n.GetValue<string>()).ToArray()),
                                                         mcpExePath, mcpGroupsArgument);
                var entryOtherInstall = mcpExePath != null
                                  && servers[serverKey] is System.Text.Json.Nodes.JsonObject otherEntry
                                  && otherEntry["command"] is System.Text.Json.Nodes.JsonArray otherArgv
                                  && otherArgv.Count > 0
                                  && PointsAtAnotherMdExplorerMcp(otherArgv[0]?.GetValue<string>(), mcpExePath);
                if (entryOtherInstall)
                    Console.WriteLine($"opencode MCP: la voce '{serverKey}' lanciava un altro MdExplorer.Mcp; ora punta a {mcpExePath}.");
                if (entryMissing || (mcpExePath != null && (entryBroken || entryGroupsStale || entryOtherInstall)))
                {
                    servers[serverKey] = serverEntry;
                }

                var json = root.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(configPath, json);
                Console.WriteLine($"opencode MCP configuration ensured: {configPath}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error creating opencode MCP configuration: {ex.Message}");
            }
        }

        /// <summary>
        /// True when an opencode <c>mcp</c> entry points at an executable that is not there any
        /// more (an install path that changed between versions), or at the fragile
        /// "dotnet run" form. Both mean the server will fail to start.
        /// </summary>
        private static bool OpenCodeMcpEntryLaunchTargetMissing(System.Text.Json.Nodes.JsonObject entry)
        {
            if (entry["command"] is not System.Text.Json.Nodes.JsonArray command || command.Count == 0)
            {
                return true;
            }

            var head = command[0]?.GetValue<string>();
            if (string.IsNullOrWhiteSpace(head)) return true;

            // "dotnet run --project ..." self-locks its bin folder and fails to launch: treat it
            // as broken so a real executable replaces it as soon as one exists.
            if (string.Equals(head, "dotnet", StringComparison.OrdinalIgnoreCase)) return true;

            return !File.Exists(head);
        }

        private static void CreateVsCodeMcpConfig(string projectPath, string mcpGroupsArgument = null)
        {
            try
            {
                var vscodePath = Path.Combine(projectPath, ".vscode");
                Directory.CreateDirectory(vscodePath);

                var mcpJsonPath = Path.Combine(vscodePath, "mcp.json");

                // Build the MdExplorer server entry.
                // NOTE: the MCP server does NOT take a launch-time project argument — tools
                // receive the project name per call (the LLM discovers it via GetProjects).
                var baseDir = AppDomain.CurrentDomain.BaseDirectory;
                // ResolveMcpExecutable already prefers the isolated "mcp/" subfolder next to the
                // Service (where the self-contained publish lands, its 10.x closure kept apart from
                // the Service's 8.x), then falls back to a pre-built exe on a dev box.
                var mcpExePath = ResolveMcpExecutable(baseDir);

                System.Text.Json.Nodes.JsonObject serverEntry;
                if (mcpExePath != null)
                {
                    serverEntry = new System.Text.Json.Nodes.JsonObject
                    {
                        ["type"] = "stdio",
                        ["command"] = mcpExePath
                    };
                    if (McpGroupsArgs(mcpGroupsArgument) is { } vsCodeArgs)
                        serverEntry["args"] = vsCodeArgs;
                }
                else
                {
                    // No pre-built exe found (dev box with sources but nothing built yet).
                    // Last resort only — see ResolveMcpExecutable for why "dotnet run" is unreliable.
                    var mcpProjectPath = FindMcpProjectPath(baseDir);
                    serverEntry = new System.Text.Json.Nodes.JsonObject
                    {
                        ["type"] = "stdio",
                        ["command"] = "dotnet",
                        ["args"] = McpDotnetRunArgs(mcpProjectPath, mcpGroupsArgument)
                    };
                }

                System.Text.Json.Nodes.JsonObject root;

                if (File.Exists(mcpJsonPath))
                {
                    // Parse existing mcp.json and always update mdexplorer entry
                    var existingJson = File.ReadAllText(mcpJsonPath);
                    root = System.Text.Json.Nodes.JsonNode.Parse(existingJson)?.AsObject()
                           ?? new System.Text.Json.Nodes.JsonObject();

                    if (root["servers"] is not System.Text.Json.Nodes.JsonObject servers)
                    {
                        servers = new System.Text.Json.Nodes.JsonObject();
                        root["servers"] = servers;
                    }

                    servers["mdexplorer"] = serverEntry;
                }
                else
                {
                    // Create new mcp.json
                    root = new System.Text.Json.Nodes.JsonObject
                    {
                        ["servers"] = new System.Text.Json.Nodes.JsonObject
                        {
                            ["mdexplorer"] = serverEntry
                        }
                    };
                }

                var json = root.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(mcpJsonPath, json);
                Console.WriteLine($"Updated VS Code MCP configuration: {mcpJsonPath}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error creating VS Code MCP configuration: {ex.Message}");
            }
        }

        /// <summary>
        /// Prima di un turno di un agente su Copilot: la voce «mdexplorer» di ~/.copilot/mcp-config.json deve lanciare
        /// il MdExplorer.Mcp di QUESTA installazione. Copilot non riceve l'MCP dal servizio, lo legge da lì; e quella voce
        /// si scrive solo aprendo un progetto il cui motore è Copilot. Un agente lanciato su Copilot in un progetto con
        /// un altro motore, o dopo un aggiornamento, usava così un MCP vecchio: strumenti senza i parametri nuovi.
        /// Si corregge solo il comando (voce mancante, rotta o di un'altra installazione): argomenti e gruppi restano.
        /// </summary>
        /// <returns>Cosa è stato fatto, per il log; null se la voce era già giusta.</returns>
        public static string EnsureCopilotMcpPointsHere()
        {
            var mcpExePath = ResolveMcpExecutable(AppDomain.CurrentDomain.BaseDirectory);
            if (mcpExePath == null)
                throw new InvalidOperationException(
                    "MdExplorer.Mcp non trovato accanto al servizio: l'agente su Copilot partirebbe senza gli strumenti " +
                    "di MdExplorer (send_agent_message). Reinstalla MdExplorer.");

            var copilotPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".copilot");
            Directory.CreateDirectory(copilotPath);
            var mcpJsonPath = Path.Combine(copilotPath, "mcp-config.json");
            const string serverKey = "mdexplorer";

            var root = File.Exists(mcpJsonPath)
                ? System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(mcpJsonPath))?.AsObject() ?? new System.Text.Json.Nodes.JsonObject()
                : new System.Text.Json.Nodes.JsonObject();
            if (root["mcpServers"] is not System.Text.Json.Nodes.JsonObject servers)
            {
                servers = new System.Text.Json.Nodes.JsonObject();
                root["mcpServers"] = servers;
            }

            string done;
            if (servers[serverKey] is not System.Text.Json.Nodes.JsonObject entry)
            {
                servers[serverKey] = new System.Text.Json.Nodes.JsonObject
                {
                    ["command"] = mcpExePath,
                    ["tools"] = new System.Text.Json.Nodes.JsonArray("*")
                };
                done = $"voce '{serverKey}' aggiunta: {mcpExePath}";
            }
            else
            {
                var command = entry["command"]?.GetValue<string>();
                if (!McpEntryLaunchTargetMissing(entry) && !IsDotnetRunEntry(entry)
                    && !PointsAtAnotherMdExplorerMcp(command, mcpExePath))
                    return null;
                if (IsDotnetRunEntry(entry))
                {
                    // «dotnet run --project …»: gli argomenti sono quelli di dotnet, non del server. Si tengono i gruppi.
                    var groups = (entry["args"] as System.Text.Json.Nodes.JsonArray)?
                        .Select(n => n?.GetValue<string>()).ToList() ?? new List<string>();
                    var at = groups.IndexOf("--groups");
                    entry.Remove("args");
                    if (at >= 0 && at + 1 < groups.Count)
                        entry["args"] = new System.Text.Json.Nodes.JsonArray("--groups", groups[at + 1]);
                }
                entry["command"] = mcpExePath;
                done = $"voce '{serverKey}' corretta: lanciava {command ?? "(niente)"}, ora {mcpExePath}";
            }

            File.WriteAllText(mcpJsonPath, root.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
            return done;
        }

        /// <summary>
        /// Creates/updates the global ~/.copilot/mcp-config.json with the MdExplorer MCP server
        /// for the given project. Copilot CLI only supports user-level config (not per-project).
        /// Server key includes project name to avoid conflicts between projects.
        /// </summary>
        private static void CreateCopilotCliMcpConfig(string projectPath, string mcpGroupsArgument = null)
        {
            try
            {
                // Copilot CLI only reads ~/.copilot/mcp-config.json (global, not per-project)
                var userHome = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                var copilotPath = Path.Combine(userHome, ".copilot");
                Directory.CreateDirectory(copilotPath);

                var mcpJsonPath = Path.Combine(copilotPath, "mcp-config.json");

                // Single global "mdexplorer" entry - no --project arg needed.
                // The MCP server connects to the running MdExplorer instance and
                // works with whatever project is currently open.
                const string serverKey = "mdexplorer";

                // Copilot CLI requires "tools" array (empty = allow all tools discovered at runtime)
                var baseDir = AppDomain.CurrentDomain.BaseDirectory;
                // ResolveMcpExecutable already prefers the isolated "mcp/" subfolder next to the
                // Service (where the self-contained publish lands, its 10.x closure kept apart from
                // the Service's 8.x), then falls back to a pre-built exe on a dev box.
                var mcpExePath = ResolveMcpExecutable(baseDir);

                System.Text.Json.Nodes.JsonObject serverEntry;
                if (mcpExePath != null)
                {
                    serverEntry = new System.Text.Json.Nodes.JsonObject
                    {
                        ["command"] = mcpExePath,
                        ["tools"] = new System.Text.Json.Nodes.JsonArray("*")
                    };
                    if (McpGroupsArgs(mcpGroupsArgument) is { } copilotArgs)
                        serverEntry["args"] = copilotArgs;
                }
                else
                {
                    // No pre-built exe found (dev box with sources but nothing built yet).
                    // Last resort only — see ResolveMcpExecutable for why "dotnet run" is unreliable.
                    var mcpProjectPath = FindMcpProjectPath(baseDir);
                    serverEntry = new System.Text.Json.Nodes.JsonObject
                    {
                        ["command"] = "dotnet",
                        ["args"] = McpDotnetRunArgs(mcpProjectPath, mcpGroupsArgument),
                        ["tools"] = new System.Text.Json.Nodes.JsonArray("*")
                    };
                }

                System.Text.Json.Nodes.JsonObject root;

                if (File.Exists(mcpJsonPath))
                {
                    var existingJson = File.ReadAllText(mcpJsonPath);
                    root = System.Text.Json.Nodes.JsonNode.Parse(existingJson)?.AsObject()
                           ?? new System.Text.Json.Nodes.JsonObject();

                    if (root["mcpServers"] is not System.Text.Json.Nodes.JsonObject servers)
                    {
                        servers = new System.Text.Json.Nodes.JsonObject();
                        root["mcpServers"] = servers;
                    }

                    // Write if the entry is missing, OR self-heal a stale/broken entry whose
                    // launch target no longer resolves (old install path that changed between
                    // installs, or a "dotnet run --project ..." fallback written on a client
                    // that has neither the .NET SDK nor the sources). A working user
                    // customization (an existing, resolvable command) is left untouched.
                    // Only heal when we actually have a real MdExplorer.Mcp.exe to point at,
                    // so we never replace an entry with another broken fallback.
                    // Heal when the entry is missing, when a real exe is available and the current
                    // entry is broken (stale/unresolvable path), OR when a real exe is available and
                    // the current entry still uses the fragile "dotnet run" form (self-locks its bin
                    // and fails to launch — the root cause of the "Failed to connect" symptom).
                    bool entryMissing = !servers.ContainsKey(serverKey);
                    bool haveRealExe = mcpExePath != null;
                    bool entryBroken = servers[serverKey] is System.Text.Json.Nodes.JsonObject existingEntry
                                       && McpEntryLaunchTargetMissing(existingEntry);
                    bool entryIsDotnetRun = servers[serverKey] is System.Text.Json.Nodes.JsonObject dotnetRunEntry
                                       && IsDotnetRunEntry(dotnetRunEntry);
                    // ...e quando la voce e' la NOSTRA (stesso eseguibile) ma porta gruppi diversi da
                    // quelli scelti adesso: altrimenti su un'installazione che ha gia' la voce la
                    // scelta dei gruppi non arriverebbe mai. Una voce che punta altrove resta com'e':
                    // quella e' una personalizzazione dell'utente.
                    bool entryGroupsStale = haveRealExe
                                       && servers[serverKey] is System.Text.Json.Nodes.JsonObject groupsEntry
                                       && McpEntryGroupsStale(groupsEntry["command"]?.GetValue<string>(),
                                                              groupsEntry["args"] as System.Text.Json.Nodes.JsonArray,
                                                              mcpExePath, mcpGroupsArgument);
                    // Una voce che lancia un ALTRO MdExplorer.Mcp (un'installazione precedente, una build di sviluppo)
                    // non è una personalizzazione: è un MCP vecchio, e gli agenti userebbero i suoi strumenti per sempre.
                    bool entryOtherInstall = haveRealExe
                                       && servers[serverKey] is System.Text.Json.Nodes.JsonObject otherEntry
                                       && PointsAtAnotherMdExplorerMcp(otherEntry["command"]?.GetValue<string>(), mcpExePath);
                    if (entryOtherInstall)
                        Console.WriteLine($"Copilot CLI MCP: la voce '{serverKey}' lanciava un altro MdExplorer.Mcp " +
                                          $"({servers[serverKey]?["command"]}); ora punta a {mcpExePath}.");
                    if (entryMissing || (haveRealExe && (entryBroken || entryIsDotnetRun || entryGroupsStale || entryOtherInstall)))
                    {
                        servers[serverKey] = serverEntry;
                    }
                }
                else
                {
                    root = new System.Text.Json.Nodes.JsonObject
                    {
                        ["mcpServers"] = new System.Text.Json.Nodes.JsonObject
                        {
                            [serverKey] = serverEntry
                        }
                    };
                }

                var json = root.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(mcpJsonPath, json);
                Console.WriteLine($"Copilot CLI MCP configuration ensured: {mcpJsonPath}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error creating Copilot CLI MCP configuration: {ex.Message}");
            }
        }

        /// <summary>
        /// True quando la voce è la NOSTRA (punta all'eseguibile di questa installazione) ma i
        /// gruppi che porta non sono quelli che il progetto vuole adesso: va riscritta.
        /// <para>
        /// Una voce che punta altrove non si tocca: è una personalizzazione dell'utente, e i suoi
        /// gruppi sono affari suoi.
        /// </para>
        /// </summary>
        private static bool McpEntryGroupsStale(string command, System.Text.Json.Nodes.JsonArray args,
                                                string mcpExePath, string mcpGroupsArgument)
        {
            if (string.IsNullOrWhiteSpace(command) || !string.Equals(command, mcpExePath, StringComparison.OrdinalIgnoreCase))
                return false;

            string current = null;
            if (args != null)
            {
                for (var i = 0; i < args.Count - 1; i++)
                {
                    if (args[i]?.GetValue<string>() == "--groups")
                    {
                        current = args[i + 1]?.GetValue<string>();
                        break;
                    }
                }
            }

            return !string.Equals(current ?? string.Empty, mcpGroupsArgument ?? string.Empty, StringComparison.Ordinal);
        }

        /// <summary>
        /// True quando la voce lancia un MdExplorer.Mcp che non è quello accanto a questo servizio: un'installazione
        /// precedente o una build di sviluppo ancora presenti su disco. Il percorso esiste, quindi le altre regole la
        /// lasciavano stare, e gli agenti continuavano a usare strumenti vecchi dopo ogni aggiornamento.
        /// </summary>
        public static bool PointsAtAnotherMdExplorerMcp(string? command, string? currentExe)
        {
            if (string.IsNullOrWhiteSpace(command) || string.IsNullOrWhiteSpace(currentExe))
                return false;
            // Il nome intero: su Linux l'eseguibile è «MdExplorer.Mcp», e togliere l'estensione toglierebbe «.Mcp».
            var name = Path.GetFileName(command.Trim().Trim('"'));
            if (!string.Equals(name, "MdExplorer.Mcp", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(name, "MdExplorer.Mcp.exe", StringComparison.OrdinalIgnoreCase))
                return false;
            var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
            return !string.Equals(Path.GetFullPath(command.Trim().Trim('"')), Path.GetFullPath(currentExe), comparison);
        }

        /// <summary>
        /// Returns true when an existing "mdexplorer" MCP entry cannot actually launch because
        /// its configured command does not resolve on this machine: a direct exe path that no
        /// longer exists (e.g. the install moved), or a "dotnet run --project &lt;path&gt;" fallback
        /// pointing at sources that are not present (a client without the SDK/repo). Such entries
        /// are safe to overwrite; a working command path is treated as a deliberate customization.
        /// </summary>
        private static bool McpEntryLaunchTargetMissing(System.Text.Json.Nodes.JsonObject entry)
        {
            var command = entry?["command"]?.GetValue<string>();
            if (string.IsNullOrWhiteSpace(command))
                return true;

            // Fallback form: { "command": "dotnet", "args": ["run", "--project", "<path>"] }.
            // This only works where the project source exists (a dev machine).
            if (string.Equals(command, "dotnet", StringComparison.OrdinalIgnoreCase)
                || string.Equals(command, "dotnet.exe", StringComparison.OrdinalIgnoreCase))
            {
                if (entry["args"] is System.Text.Json.Nodes.JsonArray args)
                {
                    for (int i = 0; i < args.Count - 1; i++)
                    {
                        if (string.Equals(args[i]?.GetValue<string>(), "--project", StringComparison.OrdinalIgnoreCase))
                        {
                            var projArg = args[i + 1]?.GetValue<string>();
                            if (string.IsNullOrWhiteSpace(projArg))
                                return true;
                            var csproj = projArg.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase)
                                ? projArg
                                : Path.Combine(projArg, "MdExplorer.Mcp.csproj");
                            return !File.Exists(csproj) && !Directory.Exists(projArg);
                        }
                    }
                }
                // "dotnet" with no resolvable --project target -> unusable.
                return true;
            }

            // Direct form: the command is a path to MdExplorer.Mcp.exe.
            return !File.Exists(command);
        }

        /// <summary>
        /// Resolves a ready-to-launch MdExplorer.Mcp executable to point the MCP client config at.
        /// Returns the full path of a pre-built exe, or null if none can be found.
        ///
        /// A DIRECT exe is required. The old fallback launched the stdio server via
        /// "dotnet run --project ...", which rebuilds the project into bin/ on every start and then
        /// runs from there; a still-running (or orphaned) server instance keeps those bin DLLs
        /// locked, so the rebuild of the next launch fails and the server never comes up — Copilot
        /// CLI then reports "taking longer than expected / Failed to connect". "dotnet run" also
        /// pollutes stdout with build output, corrupting the JSON-RPC stdio channel.
        /// </summary>
        public static string? ResolveMcpExecutable(string baseDir)
        {
            var exeName = OperatingSystem.IsWindows() ? "MdExplorer.Mcp.exe" : "MdExplorer.Mcp";

            // 1) Next to the running service (installed client, publish at payload root).
            var atRoot = Path.Combine(baseDir, exeName);
            if (File.Exists(atRoot))
                return atRoot;

            // 2) Isolated "mcp/" subfolder next to the running service (isolated publish layout).
            var atMcpSub = Path.Combine(baseDir, "mcp", exeName);
            if (File.Exists(atMcpSub))
                return atMcpSub;

            // 3) Dev machine: the MCP project's own build output. Its bin folder carries an isolated
            //    dependency closure, so the exe launches cleanly on its own. Prefer the most recently
            //    built exe (Release or Debug, any target-framework subfolder).
            var mcpProjectDir = FindMcpProjectPath(baseDir);
            var built = new[] { "Release", "Debug" }
                .Select(cfg => Path.Combine(mcpProjectDir, "bin", cfg))
                .Where(Directory.Exists)
                .SelectMany(dir => Directory.EnumerateFiles(dir, exeName, SearchOption.AllDirectories))
                .OrderByDescending(File.GetLastWriteTimeUtc)
                .FirstOrDefault();

            return built;
        }

        /// <summary>
        /// True when an MCP entry uses the fragile "dotnet run" launch form (command == dotnet).
        /// Such an entry rebuilds and self-locks the server's bin output on every launch, so it is
        /// always replaced with a direct exe path whenever one is available.
        /// </summary>
        private static bool IsDotnetRunEntry(System.Text.Json.Nodes.JsonObject entry)
        {
            var command = entry?["command"]?.GetValue<string>();
            return string.Equals(command, "dotnet", StringComparison.OrdinalIgnoreCase)
                || string.Equals(command, "dotnet.exe", StringComparison.OrdinalIgnoreCase);
        }

        private static string FindMcpProjectPath(string baseDir)
        {
            // Walk up from bin/Debug/net10.0-windows/win-x64/ to find MdExplorer.Mcp
            var dir = new DirectoryInfo(baseDir);
            while (dir != null)
            {
                var candidate = Path.Combine(dir.FullName, "MdExplorer.Mcp", "MdExplorer.Mcp.csproj");
                if (File.Exists(candidate))
                    return Path.Combine(dir.FullName, "MdExplorer.Mcp");
                dir = dir.Parent;
            }
            // Fallback: return a relative path that the user can fix
            return "MdExplorer.Mcp";
        }

        /// <summary>
        /// Initializes a Git repository in the project folder if not already present
        /// </summary>
        /// <param name="projectPath">Path to the project folder</param>
        /// <returns>True if Git was initialized, false if it already existed</returns>
        public static bool InitializeGitRepository(string projectPath)
        {
            try
            {
                var gitPath = Path.Combine(projectPath, ".git");

                // Check if Git repository already exists
                if (Directory.Exists(gitPath))
                {
                    Console.WriteLine($"Git repository already exists at: {projectPath}");
                    return false;
                }

                // Initialize Git repository
                Repository.Init(projectPath);
                Console.WriteLine($"Git repository initialized at: {projectPath}");

                // Set initial branch to "main" (modern standard)
                using (var repo = new Repository(projectPath))
                {
                    // Create initial empty commit to establish the branch
                    var signature = new Signature("MdExplorer", "noreply@mdexplorer.net", DateTimeOffset.Now);
                    repo.Commit("Initial commit", signature, signature, new CommitOptions { AllowEmptyCommit = true });

                    // Rename branch from master to main
                    var currentBranch = repo.Head;
                    if (currentBranch.FriendlyName == "master")
                    {
                        repo.Branches.Rename(currentBranch, "main");
                        Console.WriteLine($"Branch renamed from 'master' to 'main'");
                    }
                }

                // Create .gitignore file with MdExplorer specific patterns
                var gitignorePath = Path.Combine(projectPath, ".gitignore");
                if (!File.Exists(gitignorePath))
                {
                    var gitignoreContent = new StringBuilder();
                    gitignoreContent.AppendLine("# MdExplorer specific files and folders");
                    gitignoreContent.AppendLine(".md/");
                    gitignoreContent.AppendLine(".mdword/");
                    // Posti di lavoro degli agenti: vivono dentro il progetto ma sono aree di
                    // lavoro, non contenuto. Senza questa riga comparirebbero come non tracciati
                    // e un 'add -A' di un agente tenterebbe di committarsi dentro il proprio
                    // worktree.
                    gitignoreContent.AppendLine(".worktrees/");
                    gitignoreContent.AppendLine("");
                    gitignoreContent.AppendLine("# P2P shared files (metadata.json is tracked for P2P info sharing)");
                    gitignoreContent.AppendLine(".p2pshare/files/");
                    gitignoreContent.AppendLine(".p2pshare/received/");
                    gitignoreContent.AppendLine("");
                    gitignoreContent.AppendLine("# Database files");
                    gitignoreContent.AppendLine("*.db");
                    gitignoreContent.AppendLine("*.db-shm");
                    gitignoreContent.AppendLine("*.db-wal");
                    gitignoreContent.AppendLine("");
                    gitignoreContent.AppendLine("# Temporary files");
                    gitignoreContent.AppendLine("*.tmp");
                    gitignoreContent.AppendLine("*.temp");
                    gitignoreContent.AppendLine("~*");
                    gitignoreContent.AppendLine("");
                    gitignoreContent.AppendLine("# Log files");
                    gitignoreContent.AppendLine("*.log");
                    gitignoreContent.AppendLine("");
                    gitignoreContent.AppendLine("# OS specific files");
                    gitignoreContent.AppendLine(".DS_Store");
                    gitignoreContent.AppendLine("Thumbs.db");
                    gitignoreContent.AppendLine("desktop.ini");

                    File.WriteAllText(gitignorePath, gitignoreContent.ToString());
                    Console.WriteLine($"Created .gitignore file at: {gitignorePath}");
                }

                return true;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error initializing Git repository: {ex.Message}");
                // Non-critical error, project can continue without Git
                return false;
            }
        }

        /// <summary>
        /// Ensures the project's .gitignore excludes the per-install artifacts that MdExplorer
        /// generates for the harness the project targets (skills/prompts/agents named mde-*, and
        /// the instance-specific MCP config). These depend on the installed MDE version —
        /// different per client — so they must never be committed to a documentation repository
        /// shared across clients.
        /// <para>
        /// Which patterns those are comes from the project's <see cref="HarnessLayout"/>: an
        /// opencode project needs <c>.opencode/**/mde-*</c>, and writing the Copilot patterns
        /// there would exclude nothing while cluttering someone else's .gitignore.
        /// </para>
        /// Idempotent: every pattern is appended at most once, and only when the folder is a Git repo.
        /// </summary>
        /// <param name="projectPath">Path to the project folder</param>
        public static void EnsureGitignoreEntries(string projectPath)
        {
            try
            {
                // A .gitignore is only meaningful inside a Git working tree; a plain folder
                // has nothing to track, so there's nothing to exclude.
                if (!Directory.Exists(Path.Combine(projectPath, ".git")))
                {
                    return;
                }

                var gitignorePath = Path.Combine(projectPath, ".gitignore");
                var existing = File.Exists(gitignorePath) ? File.ReadAllText(gitignorePath) : string.Empty;

                // Le skill, gli agenti e i prompt mde-* sono nel repository dal 09/11/2026 (decisione dell'utente): le righe
                // <motore>/**/mde-* che MDE scriveva qui, con il loro commento, se ne vanno.
                existing = RemoveMdeAssetLines(gitignorePath, existing);

                var block = new StringBuilder();

                // Un progetto che non dichiara un harness non genera artefatti per-install:
                // non c'e' niente da escludere e non si scrive nulla a nome suo.
                var declaredHarness = HarnessSettings.Read(projectPath) ?? HarnessTarget.None;
                if (declaredHarness != HarnessTarget.None)
                {
                    var layout = HarnessLayout.For(declaredHarness);
                    var missing = layout.GitignorePatterns
                        .Where(pattern => !IsMdeAssetPattern(pattern))
                        .Where(pattern => !existing.Split('\n').Any(l => l.Trim() == pattern))
                        .ToList();

                    if (missing.Count > 0)
                    {
                        block.AppendLine("# MDE — configurazione MCP di questa macchina (percorsi locali)");
                        foreach (var pattern in missing)
                        {
                            block.AppendLine(pattern);
                        }
                    }
                }

                // La cartella .md e' l'area di appoggio dell'applicazione — cache HTML dei
                // documenti, database di progetto, template rigenerabili — non contenuto del
                // progetto. Il .gitignore scritto alla creazione la esclude gia' (vedi
                // InitializeGitRepository), ma quel blocco non tocca mai i progetti aperti su un
                // repository Git preesistente: erano proprio quelli a ritrovarsi .md/ tracciabile.
                //
                // Il confronto e' riga per riga e non un Contains(".md/"): quest'ultimo sarebbe
                // soddisfatto anche dalla sola voce ".md/mark-search/" scritta dalle versioni
                // precedenti, e la cartella resterebbe scoperta.
                var hasMdFolderEntry = existing
                    .Split('\n')
                    .Select(line => line.Trim())
                    .Any(line => line == ".md/" || line == ".md"
                              || line == "/.md/" || line == "/.md");

                if (!hasMdFolderEntry)
                {
                    block.AppendLine("# MDE — cartella di appoggio dell'applicazione (cache, database, template)");
                    block.AppendLine(".md/");
                }

                // NOTA: le versioni precedenti scrivevano qui la sola ".md/mark-search/".
                // Ora e' superflua in entrambi i casi — o la .md/ e' gia' esclusa, o l'abbiamo
                // appena esclusa qui sopra — quindi non la si aggiunge piu'. Quella gia'
                // presente nei progetti esistenti resta dov'e': e' innocua.

                // Idem per i posti di lavoro degli agenti: la cartella e' nata dopo, quindi i
                // progetti gia' esistenti — che sono la maggioranza — non hanno la riga e senza
                // questo blocco vedrebbero apparire migliaia di file non tracciati al primo
                // risveglio di un agente.
                if (!existing.Contains(".worktrees/"))
                {
                    block.AppendLine("# MDE — posti di lavoro degli agenti: aree di lavoro, non contenuto");
                    block.AppendLine(".worktrees/");
                }

                if (block.Length == 0)
                {
                    return;
                }

                // Separate from any pre-existing content if it doesn't already end with a newline.
                if (existing.Length > 0 && !existing.EndsWith("\n") && !existing.EndsWith("\r\n"))
                {
                    block.Insert(0, Environment.NewLine);
                }

                File.AppendAllText(gitignorePath, block.ToString());
                Console.WriteLine($"Ensured MDE per-install .gitignore entries at: {gitignorePath}");
                // .gitignore è dell'utente (sprint «File di sistema di MDE», Q6): niente commit automatico, ma lo si dice, con il motivo.
                var added = block.ToString().Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0 && !l.StartsWith("#")).ToList();
                MdeRepoWriter.NotifyWritten(gitignorePath, new MdeWhy(
                    $"aggiunte le righe {string.Join(", ", added)}: sono file di MDE di questa macchina (skill, configurazione MCP, cache, posti di lavoro degli agenti) e non vanno nel repository",
                    $"added the lines {string.Join(", ", added)}: they are MDE files of this computer (skills, MCP configuration, cache, agent workspaces) and do not belong in the repository"));
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error ensuring .gitignore entries: {ex.Message}");
                // Non-critical: the project can continue without the .gitignore update.
            }
        }

        /// <summary>Il commento che precede le righe di MDE nel <c>.gitattributes</c>.</summary>
        private const string GitattributesHeader = "# MDE — skill, agenti e prompt di MDE: file generati, GitHub li comprime nelle pull request";

        /// <summary>Le righe del <c>.gitattributes</c> per le <c>mde-*</c> di un motore: i file e il contenuto delle cartelle.</summary>
        private static IEnumerable<string> GitattributesLines(HarnessLayout layout)
            => new[] { layout.SkillsFolder, layout.AgentsFolder, layout.PromptsFolder }.Distinct()
                .SelectMany(f => new[] { $"{f}/mde-* linguist-generated=true", $"{f}/mde-*/** linguist-generated=true" });

        /// <summary>
        /// Le skill, gli agenti e i prompt <c>mde-*</c> sono nel repository (09/11/2026): nel <c>.gitattributes</c> MDE li segna come
        /// generati (<c>linguist-generated=true</c>), così GitHub li comprime nelle pull request e chi rivede vede le modifiche del
        /// gruppo. Solo per il motore del progetto: le righe di MDE per gli altri motori se ne vanno, quelle del gruppo restano. È un
        /// file dell'utente, come il <c>.gitignore</c>: niente commit automatico, solo l'avviso.
        /// </summary>
        public static void EnsureGitattributesEntries(string projectPath)
        {
            try
            {
                if (!Directory.Exists(Path.Combine(projectPath, ".git"))) return;
                var harness = HarnessSettings.Read(projectPath) ?? HarnessTarget.None;
                var wanted = harness == HarnessTarget.None ? new List<string>() : GitattributesLines(HarnessLayout.For(harness)).ToList();
                var ours = HarnessLayout.All.SelectMany(GitattributesLines).Append(GitattributesHeader).ToHashSet(StringComparer.Ordinal);

                var path = Path.Combine(projectPath, ".gitattributes");
                var existing = File.Exists(path) ? File.ReadAllText(path) : string.Empty;
                var newline = existing.Contains("\r\n") ? "\r\n" : "\n";
                var lines = existing.Length == 0 ? new List<string>() : existing.Replace("\r\n", "\n").TrimEnd('\n').Split('\n').ToList();
                var group = lines.Where(l => !ours.Contains(l.Trim())).ToList();          // le righe del gruppo, com'erano
                var kept = lines.Where(l => ours.Contains(l.Trim()) && (wanted.Contains(l.Trim()) || l.Trim() == GitattributesHeader)).Select(l => l.Trim()).ToList();
                if (wanted.Count == 0) kept.Clear();
                var block = wanted.Count == 0 ? new List<string>() : new[] { GitattributesHeader }.Concat(wanted).ToList();
                if (kept.SequenceEqual(block)) return;                                       // già come deve essere

                var all = group.Concat(group.Count > 0 && block.Count > 0 && group[^1].Trim().Length > 0 ? new[] { "" } : Array.Empty<string>()).Concat(block).ToList();
                var text = all.Count == 0 ? string.Empty : string.Join(newline, all) + newline;
                if (text == existing) return;
                File.WriteAllText(path, text);
                Console.WriteLine($"[ProjectsManager] {projectPath}: .gitattributes allineato ({block.Count - (block.Count > 0 ? 1 : 0)} righe di MDE)");
                MdeRepoWriter.NotifyWritten(path, new MdeWhy(
                    "segnate come generate le skill, gli agenti e i prompt di MDE: GitHub li comprime nelle pull request",
                    "marked MDE skills, agents and prompts as generated: GitHub collapses them in pull requests"));
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[ProjectsManager] {projectPath}: .gitattributes non aggiornato: {ex.Message}");
            }
        }

        /// <summary>Una riga <c>&lt;motore&gt;/**/mde-*</c>: oggi serve solo all'esclusione locale del motore personale.</summary>
        private static bool IsMdeAssetPattern(string pattern) => pattern.Contains("mde-", StringComparison.Ordinal);

        /// <summary>
        /// Toglie dal <c>.gitignore</c> le righe <c>&lt;motore&gt;/**/mde-*</c> e il commento che MDE scriveva con loro. Le altre righe
        /// restano come sono. Restituisce il testo di adesso; se è cambiato lo scrive e lo dice (è un file dell'utente: niente commit).
        /// </summary>
        private static string RemoveMdeAssetLines(string gitignorePath, string existing)
        {
            if (string.IsNullOrEmpty(existing)) return existing;
            var patterns = HarnessLayout.All.SelectMany(l => l.GitignorePatterns).Where(IsMdeAssetPattern).ToHashSet(StringComparer.Ordinal);
            var comments = new[] { "# MDE per-install artifacts", "# (skill/prompt/agent files generated under", "#  installed MDE version" };
            var newline = existing.Contains("\r\n") ? "\r\n" : "\n";
            var lines = existing.Replace("\r\n", "\n").Split('\n').ToList();
            var kept = lines.Where(l => !patterns.Contains(l.Trim()) && !comments.Any(c => l.TrimEnd().StartsWith(c, StringComparison.Ordinal))).ToList();
            if (kept.Count == lines.Count) return existing;
            var removed = lines.Where(l => patterns.Contains(l.Trim())).Select(l => l.Trim()).ToList();
            var text = string.Join(newline, kept);
            File.WriteAllText(gitignorePath, text);
            if (removed.Count > 0)
                MdeRepoWriter.NotifyWritten(gitignorePath, new MdeWhy(
                    $"tolte le righe {string.Join(", ", removed)}: le skill, gli agenti e i prompt di MDE ora fanno parte del repository",
                    $"removed the lines {string.Join(", ", removed)}: MDE skills, agents and prompts are now part of the repository"));
            return text;
        }

        /// <summary>
        /// Deletes the temporary Mark Search answer documents ({project}/.md/mark-search/*).
        /// They are per-session artifacts: the AI conversation that produced them does not
        /// survive a project re-open, so stale answers would only be confusing. Non-critical:
        /// failures are logged and ignored.
        /// </summary>
        /// <param name="projectPath">Path to the project folder</param>
        public static void CleanMarkSearchArtifacts(string projectPath)
        {
            try
            {
                var folder = Path.Combine(projectPath, ".md", "mark-search");
                if (!Directory.Exists(folder))
                {
                    return;
                }

                foreach (var file in Directory.GetFiles(folder))
                {
                    File.Delete(file);
                }
                Console.WriteLine($"Cleaned Mark Search temporary answers at: {folder}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error cleaning Mark Search artifacts: {ex.Message}");
            }
        }

        /// <summary>
        /// Stops tracking the per-install MDE artifacts (the same set covered by
        /// <see cref="EnsureGitignoreEntries"/>) that were already committed to the repository,
        /// equivalent to <c>git rm --cached</c>: the index entries are removed but the files
        /// are left on disk. This is what actually frees a shared documentation repo from the
        /// instance-specific artifacts; .gitignore alone never untracks already-committed files.
        /// Idempotent: once untracked there is nothing left to remove on subsequent opens.
        /// </summary>
        /// <param name="projectPath">Path to the project folder</param>
        public static void UntrackPerInstallArtifacts(string projectPath)
        {
            try
            {
                if (!Directory.Exists(Path.Combine(projectPath, ".git")))
                {
                    return;
                }

                using var repo = new Repository(projectPath);

                // Collect tracked paths first, then remove — never mutate the index while
                // enumerating it. IndexEntry.Path is repo-relative with '/' separators.
                var toRemove = repo.Index
                    .Select(e => e.Path)
                    .Where(IsPerInstallArtifact)
                    .ToList();

                if (toRemove.Count == 0)
                {
                    return;
                }

                foreach (var path in toRemove)
                {
                    // removeFromWorkingDirectory: false => keep the file on disk (git rm --cached).
                    Commands.Remove(repo, path, false);
                    MdeRepoWriter.NotifyWritten(Path.Combine(projectPath, path), new MdeWhy(
                        "tolto dal versionamento (resta sul disco): è un file di MDE di questa macchina, ora escluso da .gitignore",
                        "removed from version control (it stays on disk): it is an MDE file of this computer, now excluded by .gitignore"));
                }

                Console.WriteLine($"Untracked {toRemove.Count} per-install MDE artifact(s) in: {projectPath}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error untracking per-install artifacts: {ex.Message}");
                // Non-critical: the project can continue.
            }
        }

        /// <summary>
        /// True when a repo-relative path is a per-install MDE artifact: only the instance-specific
        /// <c>.vscode/mcp.json</c>. Until 09/11/2026 the <c>mde-*</c> skills, agents and prompts were too;
        /// now they belong to the repository (the user's decision), and an older MDE is asked to update.
        /// </summary>
        private static bool IsPerInstallArtifact(string relativePath)
        {
            if (string.IsNullOrEmpty(relativePath))
            {
                return false;
            }

            var p = relativePath.Replace('\\', '/');

            // Le skill, gli agenti e i prompt mde-* NON sono più artefatti di questa macchina (09/11/2026, decisione dell'utente):
            // fanno parte del repository. Resta solo la configurazione MCP, che ha i percorsi locali.
            return string.Equals(p, ".vscode/mcp.json", StringComparison.OrdinalIgnoreCase);
        }
    }
}
