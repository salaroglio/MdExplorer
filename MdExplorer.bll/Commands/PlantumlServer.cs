using Ad.Tools.Dal.Abstractions.Interfaces;
using Ad.Tools.Dal.Extensions;
using MdExplorer.Abstractions.DB;
using MdExplorer.Abstractions.Entities.UserDB;
using Microsoft.Extensions.Logging;
using NHibernate;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace MdExplorer.Features.Commands
{
    public class PlantumlServer : IDisposable
    {
        // Un PlantUML acceso per formato: il formato si sceglie all'avvio del processo.
        private readonly PlantumlPipeWorker _svgWorker = new PlantumlPipeWorker();
        private readonly PlantumlPipeWorker _pngWorker = new PlantumlPipeWorker();
        // Per i documenti che chiedono Rust: plantuml-little acceso che disegna (il controllo lo fa _svgWorker).
        private readonly PlantumlRustRunner _rust;

        public void Dispose()
        {
            _svgWorker.Dispose();
            _pngWorker.Dispose();
            _rust.Dispose();
        }

        private readonly IDALFactory<IUserSettingsDB> _dalFactory;
        private readonly ILogger<PlantumlServer> _logger;
        private readonly Utilities.IJavaLocator _javaLocator;

        public PlantumlServer(IDALFactory<IUserSettingsDB> dalFactory, ILogger<PlantumlServer> logger, Utilities.IJavaLocator javaLocator)
        {
            _dalFactory = dalFactory;
            _logger = logger;
            _javaLocator = javaLocator;
            _rust = new PlantumlRustRunner(logger);
        }

        public async Task<byte[]> GetSvgFromJar(string plantumlcode)
        {
            using (var session = _dalFactory.OpenSession())
            {
                var paths = ResolvePlantumlPaths(session);
                return await RunPlantumlAsync(paths.JavaPath, paths.JarPath, paths.GraphvizDotPath, plantumlcode, "-tsvg");
            }
        }

        /// <summary>
        /// L'SVG di un diagramma con il motore che chiede il documento (<see cref="PlantumlEngineChoice"/>).
        /// <para>
        /// Con Rust (sprint docs-internal/Sprints/2026-12-18-PlantUML-In-Rust.md, D6 e D10): Java controlla la
        /// sintassi, perché plantuml-little salta in silenzio le righe che non capisce; se Java trova un errore, l'errore
        /// è quello di Java, come per un documento Java. Se il diagramma è valido disegna plantuml-little; se lo
        /// rifiuta, l'errore lo dice, senza ripiegare su Java. Ogni volta che i due non sono d'accordo, il registro lo
        /// scrive con <c>[PlantumlRust] discordanza</c>: sono i casi per correggere il fork.
        /// </para>
        /// </summary>
        public async Task<byte[]> GetSvg(string plantumlcode, PlantumlEngine engine)
        {
            if (engine == PlantumlEngine.Java) return await GetSvgFromJar(plantumlcode).ConfigureAwait(false);

            var rustPath = PlantumlEngineChoice.RustBinaryPath(AppContext.BaseDirectory);
            if (!File.Exists(rustPath))
                throw new InvalidOperationException(MdExplorer.Features.Services.UiText.Say(
                    $"Il documento chiede 'mde: render: plantuml: rust', ma plantuml-little non c'è: cercato in '{rustPath}'.",
                    $"The document asks for 'mde: render: plantuml: rust', but plantuml-little is missing: looked in '{rustPath}'."));

            PlantumlSyntaxException javaError;
            using (var session = _dalFactory.OpenSession())
            {
                var paths = ResolvePlantumlPaths(session);
                javaError = await JavaSyntaxErrorAsync(paths, plantumlcode).ConfigureAwait(false);
            }

            var rust = await _rust.RunAsync(rustPath, plantumlcode).ConfigureAwait(false);
            if (javaError != null)
            {
                if (rust.Error == null)
                    LogDiscordance("Java trova un errore, plantuml-little disegna", javaError.Detail, plantumlcode);
                throw javaError;
            }
            if (rust.Error != null && rust.Rejected)
            {
                LogDiscordance("Java lo considera valido, plantuml-little lo rifiuta", rust.Error, plantumlcode);
                throw new InvalidOperationException(MdExplorer.Features.Services.UiText.Say(
                    $"plantuml-little non disegna questo diagramma, che per Java è valido: {rust.Error}",
                    $"plantuml-little does not draw this diagram, which Java considers valid: {rust.Error}"));
            }
            if (rust.Error != null)
            {
                _logger.LogWarning("[PlantumlRust] plantuml-little non ha disegnato: {Error}", rust.Error);
                throw new InvalidOperationException(MdExplorer.Features.Services.UiText.Say(
                    $"plantuml-little non ha disegnato il diagramma: {rust.Error}",
                    $"plantuml-little did not draw the diagram: {rust.Error}"));
            }
            return rust.Svg;
        }

        /// <summary>
        /// L'errore di sintassi che Java trova nel diagramma; null se è valido. Ogni altro errore di Java (memoria, tempo
        /// scaduto, processo chiuso) non dice niente del diagramma e arriva com'è a chi chiama. Lo trova disegnandolo con lo stesso
        /// processo acceso dei documenti Java, non con <c>-checkonly</c>: misurato il 18/12 su 40 diagrammi in un
        /// processo, il solo controllo costa 2,7 s, il disegno 1,6 s. Gli errori sono gli stessi.
        /// </summary>
        private async Task<PlantumlSyntaxException> JavaSyntaxErrorAsync((string JavaPath, string JarPath, string GraphvizDotPath) paths, string plantumlCode)
        {
            if (string.IsNullOrEmpty(paths.JarPath) || !File.Exists(paths.JarPath))
                throw new InvalidOperationException(MdExplorer.Features.Services.UiText.Say(
                    $"plantuml.jar non trovato: serve anche ai documenti Rust, per controllare la sintassi. Cercato nell'impostazione 'PlantumlLocalPath' e in '{Path.Combine(AppContext.BaseDirectory, "Binaries")}'.",
                    $"plantuml.jar not found: Rust documents need it too, to check the syntax. Looked in the 'PlantumlLocalPath' setting and in '{Path.Combine(AppContext.BaseDirectory, "Binaries")}'."));
            try
            {
                await RunPlantumlAsync(paths.JavaPath, paths.JarPath, paths.GraphvizDotPath, plantumlCode, "-tsvg").ConfigureAwait(false);
                return null;
            }
            catch (PlantumlSyntaxException ex)
            {
                return ex;
            }
        }


        private void LogDiscordance(string kind, string error, string plantumlCode)
            => _logger.LogWarning("[PlantumlRust] discordanza: {Kind}. {Error}\n{Code}", kind, error,
                plantumlCode.Length > 4000 ? plantumlCode.Substring(0, 4000) + "\n…" : plantumlCode);

        public async Task<byte[]> GetPngFromJar(string plantumlcode)
        {
            using (var session = _dalFactory.OpenSession())
            {
                var paths = ResolvePlantumlPaths(session);
                return await RunPlantumlAsync(paths.JavaPath, paths.JarPath, paths.GraphvizDotPath, plantumlcode, "-tpng");
            }
        }

        /// <summary>
        /// Runs plantuml.jar in <c>-checkonly</c> mode: validates the source WITHOUT rendering
        /// it, and surfaces what the renderers throw away — the exit code and stderr.
        /// <para>
        /// Contract measured on the bundled jar (1.2026.1): a valid diagram exits 0 with empty
        /// stderr; a broken one exits 200 and writes three lines to stderr — the marker
        /// <c>ERROR</c>, the line number, the message.
        /// </para>
        /// <para>
        /// An invalid diagram is NOT an exception here: it is the answer the caller asked for.
        /// A missing java or jar IS different, and comes back in
        /// <see cref="PlantumlCheckOutcome.ToolUnavailable"/> — telling a caller "your diagram is
        /// wrong" when the truth is "java is not installed" would send it correcting a source
        /// that has nothing wrong with it.
        /// </para>
        /// </summary>
        public async Task<PlantumlCheckOutcome> CheckAsync(string plantumlCode)
        {
            using (var session = _dalFactory.OpenSession())
            {
                var paths = ResolvePlantumlPaths(session);

                if (string.IsNullOrEmpty(paths.JarPath) || !File.Exists(paths.JarPath))
                {
                    return PlantumlCheckOutcome.Unavailable(
                        MdExplorer.Features.Services.UiText.Say(
                            $"plantuml.jar non trovato. Cercato nell'impostazione 'PlantumlLocalPath' e in '{Path.Combine(AppContext.BaseDirectory, "Binaries")}'.",
                            $"plantuml.jar not found. Looked in the 'PlantumlLocalPath' setting and in '{Path.Combine(AppContext.BaseDirectory, "Binaries")}'."));
                }

                var arguments = new StringBuilder();
                arguments.Append("-Dfile.encoding=UTF-8 -jar \"").Append(paths.JarPath)
                    .Append("\" -pipe -charset UTF-8 -checkonly");

                try
                {
                    var run = await PlantumlProcess.RunAsync(paths.JavaPath, arguments.ToString(), plantumlCode)
                        .ConfigureAwait(false);
                    return PlantumlCheckOutcome.FromProcess(run.ExitCode, run.Stderr);
                }
                catch (PlantumlTimeoutException ex)
                {
                    return PlantumlCheckOutcome.Unavailable(ex.Message);
                }
                catch (System.ComponentModel.Win32Exception ex)
                {
                    // Java non eseguibile: il messaggio deve dire COSA manca e DOVE si e' guardato,
                    // altrimenti chi chiama lo scambia per un diagramma sbagliato.
                    _logger.LogWarning(ex, "[PlantumlServer] java non eseguibile: {JavaPath}", paths.JavaPath);
                    return PlantumlCheckOutcome.Unavailable(
                        MdExplorer.Features.Services.UiText.Say(
                            $"java non eseguibile ('{paths.JavaPath}'). Impostane il percorso in 'JavaPath' oppure installa un JRE e rendilo raggiungibile dal PATH.",
                            $"java cannot be run ('{paths.JavaPath}'). Set its path in 'JavaPath' or install a JRE and make it reachable from the PATH."));
                }
            }
        }

        /// <summary>
        /// Invokes plantuml.jar via java in -pipe mode.
        /// </summary>
        /// <remarks>
        /// This deliberately does NOT use PlantUml.Net's local renderer: its
        /// ProcessHelper reads process output inside a fire-and-forget Task.Run
        /// with no exception handling and accesses Process.ExitCode without first
        /// calling WaitForExit — if that getter races the runtime's child-exit
        /// observation it throws, the TaskCompletionSource is never completed and
        /// the render hangs forever. Reproduced deterministically in the headless
        /// Linux container. Here we drain stdout/stderr concurrently and only read
        /// ExitCode after WaitForExitAsync, so it is always safe.
        /// </remarks>
        private async Task<byte[]> RunPlantumlAsync(string javaPath, string jarPath, string graphvizDotPath,
            string plantumlCode, string formatFlag)
        {
            var arguments = new StringBuilder();
            arguments.Append("-Dfile.encoding=UTF-8 -jar \"").Append(jarPath).Append("\" -pipe -charset UTF-8 ")
                .Append(formatFlag);
            if (!string.IsNullOrEmpty(graphvizDotPath))
            {
                arguments.Append(" -graphvizdot \"").Append(graphvizDotPath).Append('"');
            }

            // Il processo che resta acceso, quando il diagramma lo permette: avviare un Java per diagramma è ciò che
            // rendeva lenta la pagina. Se il processo acceso non parte o non risponde, si rende col lancio singolo —
            // e lo si scrive nel registro: non è un ripiego muto.
            if (PlantumlPipeWorker.CanRender(plantumlCode))
            {
                var worker = formatFlag == "-tpng" ? _pngWorker : _svgWorker;
                try
                {
                    return await worker.RenderAsync(javaPath, arguments.ToString(), plantumlCode).ConfigureAwait(false);
                }
                catch (Exception ex) when (ex is PlantumlSyntaxException || ex is PlantumlTimeoutException)
                {
                    throw;   // il diagramma è sbagliato, o blocca il motore: il lancio singolo darebbe lo stesso esito
                }
                catch (Exception ex) when (ex is InvalidOperationException || ex is System.ComponentModel.Win32Exception || ex is IOException)
                {
                    _logger.LogWarning(ex, "[PlantUML] il processo acceso non ha reso il diagramma: lo rendo con un lancio singolo");
                }
            }

            var run = await PlantumlProcess.RunAsync(javaPath, arguments.ToString(), plantumlCode).ConfigureAwait(false);

            if (run.ExitCode == 200 && run.Stderr.TrimStart().StartsWith("ERROR", StringComparison.Ordinal))
                throw new PlantumlSyntaxException(run.Stderr.Trim());
            if (run.ExitCode != 0)
            {
                throw new InvalidOperationException(
                    $"PlantUML rendering failed (java exit code {run.ExitCode}): {run.Stderr}");
            }

            return run.Stdout;
        }


        private (string JavaPath, string JarPath, string GraphvizDotPath) ResolvePlantumlPaths(ISessionDB session)
        {
            var settingDal = session.GetDal<Setting>();
            var currentApplicationPath = AppContext.BaseDirectory;

            // Get settings from database
            var plantumlPathSetting = settingDal.GetList().Where(_ => _.Name == "PlantumlLocalPath").FirstOrDefault()?.ValueString;
            string javaPath;
            var graphvizPathSetting = settingDal.GetList().Where(_ => _.Name == "LocalGraphvizDotPath").FirstOrDefault()?.ValueString;

            // Build full paths - handle both relative and absolute paths
            string plantumlPath = null;
            if (!string.IsNullOrEmpty(plantumlPathSetting))
            {
                if (Path.IsPathRooted(plantumlPathSetting))
                {
                    plantumlPath = plantumlPathSetting;
                }
                else
                {
                    plantumlPath = Path.Combine(currentApplicationPath, plantumlPathSetting);
                }
            }

            // Handle Graphviz path based on OS
            string localGraphvizDotPath = null;
            if (System.Runtime.InteropServices.RuntimeInformation.IsOSPlatform(System.Runtime.InteropServices.OSPlatform.Windows))
            {
                // Windows: use the configured path or default to Graphviz\windows\dot.exe
                if (!string.IsNullOrEmpty(graphvizPathSetting))
                {
                    if (Path.IsPathRooted(graphvizPathSetting))
                    {
                        localGraphvizDotPath = graphvizPathSetting;
                    }
                    else
                    {
                        localGraphvizDotPath = Path.Combine(currentApplicationPath, graphvizPathSetting);
                    }
                }
                else
                {
                    localGraphvizDotPath = Path.Combine(currentApplicationPath, "Binaries", "Graphviz", "windows", "dot.exe");
                }
            }
            else if (System.Runtime.InteropServices.RuntimeInformation.IsOSPlatform(System.Runtime.InteropServices.OSPlatform.Linux))
            {
                // Linux: use the bundled Linux binaries
                localGraphvizDotPath = Path.Combine(currentApplicationPath, "Binaries", "Graphviz", "linux", "dot");
            }

            // Java: lo stesso di Fuseki (impostazione JavaPath → JavaDiscovery → "java"), un punto solo.
            javaPath = _javaLocator.ResolveJavaPath(session);

            // If PlantUML path is not set or doesn't exist, try to find it
            if (string.IsNullOrEmpty(plantumlPath) || !File.Exists(plantumlPath))
            {
                // Try common locations
                var possiblePaths = new[]
                {
                    Path.Combine(currentApplicationPath, "Binaries", "plantuml.jar"),
                    Path.Combine(currentApplicationPath, "..", "..", "..", "..", "Binaries", "plantuml.jar")
                };

                foreach (var path in possiblePaths)
                {
                    if (File.Exists(path))
                    {
                        plantumlPath = path;
                        break;
                    }
                }
            }

            // Make the Linux dot executable if needed
            if (System.Runtime.InteropServices.RuntimeInformation.IsOSPlatform(System.Runtime.InteropServices.OSPlatform.Linux) &&
                !string.IsNullOrEmpty(localGraphvizDotPath) && File.Exists(localGraphvizDotPath))
            {
                try
                {
                    // Make sure the dot file is executable
                    var chmod = System.Diagnostics.Process.Start("chmod", $"+x {localGraphvizDotPath}");
                    chmod?.WaitForExit();
                }
                catch { }
            }

            return (javaPath, plantumlPath, localGraphvizDotPath);
        }
    }
}
