namespace MdExplorer.Hubs
{
    /// <summary>I tetti dei canali SignalR del servizio. Uguali nel client: <c>client2/src/app/signalR/signalr-limits.ts</c>.</summary>
    public static class SignalrLimits
    {
        /// <summary>
        /// Il messaggio più grande che un canale accetta dal client: 1 MB. Quello di fabbrica (32 KB) chiudeva la connessione
        /// a chi incollava in chat un testo lungo (11/12/2026).
        /// </summary>
        public const long MaximumMessageBytes = 1024 * 1024;
    }
}
