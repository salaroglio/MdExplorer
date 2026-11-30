using Microsoft.Copilot;
using MdExplorer.Features.Services.AI.CopilotAcp;

namespace MdExplorer.Features.Services.AI.CopilotSdk
{
    /// <summary>
    /// The one place where MdExplorer builds a <see cref="CopilotClient"/>. The chat, the list of models and the check of
    /// the agentic environment all talk to the same CLI in the same way; when the SDK changes its options again (v1 → v2
    /// on 30/11/2026 moved all of them), this is the file that changes.
    /// </summary>
    public static class CopilotSdkClients
    {
        /// <summary>
        /// A client on the Copilot CLI installed by the user (<see cref="CopilotProcessLauncher.ResolveStdioTarget"/>), not
        /// the one the NuGet package could bundle: the user's CLI carries the user's login, and the bundled one would weigh
        /// over 300 MB in the build output (<c>CopilotSkipCliDownload</c>).
        /// </summary>
        public static CopilotClient ForInstalledCli()
        {
            var (cliPath, prefixArgs) = CopilotProcessLauncher.ResolveStdioTarget();
            return new CopilotClient(new CopilotClientOptions
            {
                // CodingAgent = the CLI's own tools and defaults: what SDK v1 did without being asked (v2 wants it said).
                Mode = CopilotClientMode.CodingAgent,
                // A spawned child process on stdio, never the SDK v2 default (the runtime loaded inside MdExplorer's own
                // process, where a crash of the runtime would take the service down with it).
                Runtime = RuntimeConnection.ForSpawnedStdio(cliPath, prefixArgs),
                GitHub = new ClientGitHubOptions { UseLoggedInUser = true },
            });
        }
    }
}
