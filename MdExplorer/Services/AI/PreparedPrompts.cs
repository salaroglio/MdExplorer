using System;
using System.Collections.Concurrent;
using System.Linq;
using MdExplorer.Features.Services;

namespace MdExplorer.Services.AI
{
    /// <summary>
    /// I prompt che il servizio prepara per il motore del tab (11/12/2026). Restano qui: alla finestra va solo l'id, e
    /// la finestra chiede di mandarlo con <c>AiChatHub.SendPreparedMessage</c>. Prima il testo andava alla finestra e
    /// tornava indietro sul canale SignalR della chat, che ha un tetto di dimensione: «Impara da questa attività» su una
    /// chat lunga (38.268 caratteri, da una diagnostica) chiudeva la connessione. Un prompt si prende una volta sola.
    /// </summary>
    public sealed class PreparedPrompts
    {
        /// <summary>Dopo quanto un prompt mai preso (finestra chiusa prima di mandarlo) viene tolto.</summary>
        public static readonly TimeSpan Kept = TimeSpan.FromMinutes(10);

        private readonly ConcurrentDictionary<string, (string Prompt, DateTime At)> _prompts = new(StringComparer.Ordinal);
        private readonly Func<DateTime> _now;

        public PreparedPrompts() : this(() => DateTime.UtcNow) { }
        public PreparedPrompts(Func<DateTime> now) { _now = now; }

        /// <summary>Tiene il prompt e ne dà l'id da consegnare alla finestra.</summary>
        public string Keep(string prompt)
        {
            if (string.IsNullOrWhiteSpace(prompt)) throw new ArgumentException("prompt vuoto", nameof(prompt));
            var now = _now();
            foreach (var old in _prompts.Where(p => now - p.Value.At > Kept).Select(p => p.Key).ToList()) _prompts.TryRemove(old, out _);
            var id = Guid.NewGuid().ToString("N");
            _prompts[id] = (prompt, now);
            return id;
        }

        /// <summary>Il prompt con questo id, che da qui non c'è più. Throws, col perché per l'utente, se non c'è (già mandato o scaduto).</summary>
        public string Take(string id)
        {
            if (id != null && _prompts.TryRemove(id, out var kept) && _now() - kept.At <= Kept) return kept.Prompt;
            throw new InvalidOperationException(UiText.Say(
                $"La richiesta preparata non c'è più (già inviata, oppure sono passati più di {(int)Kept.TotalMinutes} minuti): ripeti il comando.",
                $"The prepared request is no longer there (already sent, or more than {(int)Kept.TotalMinutes} minutes have passed): repeat the command."));
        }
    }
}
