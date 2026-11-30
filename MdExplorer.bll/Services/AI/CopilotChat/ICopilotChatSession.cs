using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace MdExplorer.Features.Services.AI.CopilotChat
{
    /// <summary>
    /// How the chat talks to the Copilot CLI.
    /// </summary>
    public enum CopilotChatTransport
    {
        /// <summary>The official .NET SDK (<c>Microsoft.Copilot.SDK</c>). The default.</summary>
        Sdk,

        /// <summary>
        /// The hand-written ACP adapter (<c>copilot --acp</c>). Kept reachable on purpose: the SDK
        /// is in public preview, and when it breaks the way back must not wait for a release.
        /// </summary>
        Acp
    }

    /// <summary>
    /// One chunk of a streamed answer, whatever transport produced it.
    /// </summary>
    public readonly struct CopilotChatChunk
    {
        public string Kind { get; }
        public string Text { get; }
        /// <summary>For <see cref="KindTool"/>: the whole call or result, for the chat history. May be missing; Text may then be null.</summary>
        public MdExplorer.Features.Services.AI.ChatHistory.ChatToolRecord Record { get; }
        public CopilotChatChunk(string kind, string text) { Kind = kind; Text = text; Record = null; }
        public CopilotChatChunk(string kind, string text, MdExplorer.Features.Services.AI.ChatHistory.ChatToolRecord record)
        { Kind = kind; Text = text; Record = record; }

        /// <summary>Text the user is meant to read.</summary>
        public const string KindMessage = "message";

        /// <summary>Reasoning: shown apart, and never mixed into the answer.</summary>
        public const string KindThinking = "thinking";

        /// <summary>
        /// What the agent is doing — reading a file, running a command, a sub-agent at work. A
        /// status line, not part of the answer: it is what tells "working" from "stuck".
        /// </summary>
        public const string KindTool = "tool";
    }

    /// <summary>
    /// A live Copilot conversation, as the chat hub sees it. The hub holds this and nothing more
    /// specific, which is what lets the transport change underneath it without the hub learning
    /// anything new.
    /// </summary>
    public interface ICopilotChatSession : IAsyncDisposable
    {
        CopilotChatTransport Transport { get; }
        string SessionId { get; }
        string WorkingDirectory { get; }
        string ModelId { get; }
        bool IsAlive { get; }
        DateTime LastUsedUtc { get; }

        /// <summary>
        /// The model that ACTUALLY answered the last turn, as the agent reports it; <c>null</c>
        /// until a turn has answered, or when the transport cannot tell.
        /// <para>
        /// Not the same thing as <see cref="ModelId"/>, which is only what was asked for: a model
        /// the installation does not have is NOT an error — the CLI silently answers with another
        /// one (measured 10/09/2026: <c>claude-sonnet-5</c> requested, <c>gpt-5.6-luna</c> answered).
        /// This is the only honest value to show the user.
        /// </para>
        /// </summary>
        string AnsweredModel { get; }

        /// <summary>
        /// The e2e test configuration the session started with (F4c); null for a normal chat and for
        /// the transports that cannot run tests.
        /// </summary>
        string ProfileKey => null;

        /// <summary>
        /// Le radici di codice esterne a cui la sessione può accedere (radici esterne F3), in una stringa confrontabile:
        /// cambiate → il pool riavvia la sessione riprendendo la conversazione. Vuota per i trasporti che non le gestiscono.
        /// </summary>
        string ExtraRootsKey => string.Empty;

        /// <summary>
        /// La chat può leggere pagine web (<c>Project.ChatWebAccessEnabled</c>). L'hub la imposta a ogni messaggio, così un
        /// cambio nella rotella vale dal messaggio dopo senza riavviare la sessione. Il trasporto ACP non la gestisce: resta
        /// com'era (le sue regole le dà la riga di comando del CLI).
        /// </summary>
        bool WebAccess { get => false; set { } }

        public static string RootsKey(IReadOnlyList<string> roots) => roots == null ? string.Empty : string.Join("\n", roots);

        /// <summary>
        /// Whether <see cref="SetModelAsync"/> changes the model of the live conversation, keeping
        /// its memory. When false, the only way to change model is a new session — and the
        /// conversation goes with the old one.
        /// </summary>
        bool CanSwitchModelLive { get; }

        /// <summary>
        /// Account quota, the share this conversation took, how full the context is — for the bar
        /// next to the model choice. <c>null</c> when the transport cannot tell (ACP).
        /// </summary>
        Task<CopilotUsageSnapshot> GetUsageAsync(CancellationToken ct = default);

        Task StartAsync(CancellationToken ct = default);

        /// <summary>
        /// Changes the model without losing the conversation. Only valid when
        /// <see cref="CanSwitchModelLive"/> is true.
        /// </summary>
        Task SetModelAsync(string modelId, CancellationToken ct = default);

        /// <summary>Sends the prompt and yields the answer as it arrives.</summary>
        IAsyncEnumerable<CopilotChatChunk> PromptAsync(string text, CancellationToken ct = default);

        /// <summary>Aborts the turn in flight; a no-op when nothing is running.</summary>
        Task CancelAsync(CancellationToken ct = default);
    }
}
