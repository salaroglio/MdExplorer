using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using MdExplorer.Features.Services;
using MdExplorer.Features.Services.Lean;
using MdExplorer.Services.Execution;
using Microsoft.Extensions.Logging;

namespace MdExplorer.Services.Lean
{
    /// <param name="Done">Falso = non eseguito fino in fondo, e <paramref name="Reason"/> dice perché.</param>
    public sealed record LeanRun(bool Done, string Reason, IReadOnlyList<string> Output)
    {
        public static LeanRun Not(string reason) => new(false, reason, Array.Empty<string>());
    }

    /// <summary>
    /// Esegue un programma Lean scritto da MDE. Lean può eseguire comandi: gira solo isolato, senza rete e con un limite di
    /// tempo e memoria. Una prova non riuscita si dice, non passa per «tutto a posto».
    /// </summary>
    public sealed class LeanRunner
    {
        private static readonly TimeSpan Limit = TimeSpan.FromSeconds(30);
        private readonly LeanToolchainStore _lean;
        private readonly IProcessSandbox _sandbox;
        private readonly ShellRunner _runner;
        private readonly ILogger<LeanRunner> _logger;

        public LeanRunner(LeanToolchainStore lean, IProcessSandbox sandbox, ShellRunner runner, ILogger<LeanRunner> logger)
        {
            _lean = lean; _sandbox = sandbox; _runner = runner; _logger = logger;
        }

        /// <summary>Che cosa manca per usarlo; null = c'è.</summary>
        public string Missing() => _lean.Missing();

        public async Task<LeanRun> RunAsync(string program, CancellationToken ct = default)
        {
            if (Missing() is { } missing) return LeanRun.Not(missing);

            var folder = Path.Combine(_lean.RunFolder, Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(folder);
                var file = Path.Combine(folder, "program.lean");
                await File.WriteAllTextAsync(file, program, new UTF8Encoding(false), ct);
                var command = _sandbox.Wrap(new SandboxRequest(_lean.Program, new[] { "-j", "1", "-M", "2048", file }, folder, new Dictionary<string, string>(), Network: false));

                var (output, errors) = (new List<string>(), new List<string>());
                var run = await _runner.RunProgramAsync(command.Executable, command.Arguments, folder, command.Environment,
                    line => { lock (output) output.Add(line); return Task.CompletedTask; },
                    line => { lock (errors) errors.Add(line); return Task.CompletedTask; }, Limit, ct);
                ct.ThrowIfCancellationRequested();   // chi l'ha chiesto se n'è andato: non è un errore di Lean
                if (run.TimedOut)
                    return Failed(UiText.Say($"i casi possibili sono troppi: la prova non è finita in {Limit.TotalSeconds:0} secondi",
                                             $"there are too many possible cases: the test did not finish in {Limit.TotalSeconds:0} seconds"));
                if (run.ExitCode != 0)
                    return Failed(UiText.Say($"Lean si è fermato con un errore ({run.ExitCode}): ", $"Lean stopped with an error ({run.ExitCode}): ") + string.Join(" ", errors.Count > 0 ? errors : output));
                return new LeanRun(true, null, output);
            }
            catch (Exception ex) when (ex is InvalidOperationException or IOException or UnauthorizedAccessException or Win32Exception)
            {
                return Failed(ex.Message);
            }
            finally
            {
                try { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { _logger.LogDebug(ex, "[Lean] cartella della prova non tolta"); }
            }
        }

        private LeanRun Failed(string reason)
        {
            _logger.LogWarning("[Lean] prova non riuscita: {Reason}", reason);
            return LeanRun.Not(reason);
        }
    }
}
