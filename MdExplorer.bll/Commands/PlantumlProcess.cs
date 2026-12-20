using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading.Tasks;

namespace MdExplorer.Features.Commands
{
    /// <summary>Il lancio singolo di un motore PlantUML (il jar o plantuml-little): il diagramma su stdin, il disegno su stdout.</summary>
    public static class PlantumlProcess
    {
        /// <summary>
        /// Runs java with the given arguments, feeding the diagram on stdin, and returns exit
        /// code, stdout and stderr. A process still running after <see cref="PlantumlPipeWorker.RenderTimeout"/> is
        /// killed with its children and becomes a <see cref="PlantumlTimeoutException"/>. Shared by the renderers and by <see cref="PlantumlServer.CheckAsync"/>: the
        /// renderers turn a non-zero exit into an exception, the check reports it as its answer.
        /// </summary>
        public static async Task<(int ExitCode, byte[] Stdout, string Stderr)> RunAsync(
            string javaPath, string arguments, string plantumlCode, TimeSpan? timeout = null)
        {
            var startInfo = new ProcessStartInfo(javaPath)
            {
                Arguments = arguments,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
                StandardErrorEncoding = Encoding.UTF8,
            };

            var limit = timeout ?? PlantumlPipeWorker.RenderTimeout;
            using (var process = new Process { StartInfo = startInfo })
            {
                process.Start();

                // Start draining both pipes before writing stdin: a diagram large
                // enough to make java emit output while still reading input would
                // otherwise fill a pipe buffer and deadlock.
                var stdoutTask = ReadAllBytesAsync(process.StandardOutput.BaseStream);
                var stderrTask = process.StandardError.ReadToEndAsync();

                var inputBytes = new UTF8Encoding(false).GetBytes(plantumlCode);
                try
                {
                    await process.StandardInput.BaseStream.WriteAsync(inputBytes, 0, inputBytes.Length).ConfigureAwait(false);
                    process.StandardInput.Close();
                }
                catch (IOException)
                {
                    // Il processo è uscito senza leggere tutto il diagramma: il perché lo dicono il codice d'uscita e
                    // stderr, non la pipe chiusa.
                }

                using (var expiry = new System.Threading.CancellationTokenSource(limit))
                {
                    try
                    {
                        await process.WaitForExitAsync(expiry.Token).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException)
                    {
                        try { process.Kill(entireProcessTree: true); } catch (InvalidOperationException) { }
                        throw new PlantumlTimeoutException(MdExplorer.Features.Services.UiText.Say(
                            $"'{Path.GetFileName(javaPath)}' non ha risposto entro {limit.TotalSeconds:0} secondi: il processo è stato fermato.",
                            $"'{Path.GetFileName(javaPath)}' did not answer within {limit.TotalSeconds:0} seconds: the process was stopped."));
                    }
                }
                var output = await stdoutTask.ConfigureAwait(false);
                var error = await stderrTask.ConfigureAwait(false);

                return (process.ExitCode, output, error);
            }
        }

        private static async Task<byte[]> ReadAllBytesAsync(Stream stream)
        {
            using (var memoryStream = new MemoryStream())
            {
                await stream.CopyToAsync(memoryStream).ConfigureAwait(false);
                return memoryStream.ToArray();
            }
        }
    }
}
