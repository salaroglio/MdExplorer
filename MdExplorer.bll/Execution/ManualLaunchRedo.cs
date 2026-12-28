using System;
using System.Collections.Generic;
using System.Linq;

namespace MdExplorer.Features.Execution
{
    /// <summary>
    /// L'incarico di un lancio a mano, ricomposto per rieseguirlo nella copia dell'agente (28/12/2026): i valori sono quelli
    /// del lancio, il prompt è quello della scheda della copia <b>se lì è stato ritoccato</b>, altrimenti quello lanciato.
    /// <para>
    /// «Ritoccato» si misura sulla copia, non sul prompt lanciato: la finestra di lancio salva il prompt nella scheda del
    /// progetto senza commit, quindi la copia può averne ancora uno più vecchio che nessuno ha toccato.
    /// </para>
    /// </summary>
    public sealed class ManualLaunchRedo
    {
        public string Body { get; private init; }
        /// <summary>Il prompt viene dalla scheda ritoccata nella copia; false = è quello lanciato.</summary>
        public bool FromCard { get; private init; }
        /// <summary>I valori del lancio che il prompt usa, nell'ordine in cui li dichiara.</summary>
        public IReadOnlyList<KeyValuePair<string, string>> Values { get; private init; }
        /// <summary>I parametri che il lancio non aveva: il valore lo dà chi riesegue.</summary>
        public IReadOnlyList<(string Id, string Label, string Value)> NewValues { get; private init; }

        public static ManualLaunchRedo Compose(string launchedPrompt, string copyPromptAtLaunch, IReadOnlyDictionary<string, string> launchedValues,
            string copyCardContent, IReadOnlyDictionary<string, string> newValues = null)
        {
            if (string.IsNullOrWhiteSpace(launchedPrompt)) throw new ArgumentException("the launch has no prompt.", nameof(launchedPrompt));
            var now = AgentPromptComposer.ExtractPromptTemplate(copyCardContent);
            var fromCard = now != null && Plain(now) != Plain(copyPromptAtLaunch);
            var prompt = fromCard ? now : launchedPrompt;

            var values = new Dictionary<string, string>();
            var names = new Dictionary<string, string>();
            foreach (var kv in launchedValues ?? new Dictionary<string, string>())
            {
                var key = ParameterExtractor.NormalizeKey(kv.Key);
                values[key] = kv.Value ?? string.Empty;
                names[key] = kv.Key;
            }

            var labels = new Dictionary<string, string>();
            foreach (var p in ParameterExtractor.Extract(prompt, "markdown"))
                labels.TryAdd(ParameterExtractor.NormalizeKey(p.Name), p.Description);
            // Il blocco dei parametri non arriva all'agente: contano i segnaposto del testo, come al lancio.
            var used = AgentPromptComposer.FindUnresolvedPlaceholders(AgentPromptComposer.Substitute(prompt, new Dictionary<string, string>()));

            var given = (newValues ?? new Dictionary<string, string>())
                .Where(kv => !string.IsNullOrWhiteSpace(kv.Value))
                .GroupBy(kv => ParameterExtractor.NormalizeKey(kv.Key))
                .ToDictionary(g => g.Key, g => g.First().Value.Trim());
            var added = used.Where(k => !values.ContainsKey(k))
                .Select(k => (k, labels.GetValueOrDefault(k) ?? k, given.GetValueOrDefault(k))).ToList();

            var all = new Dictionary<string, string>(values);
            foreach (var (id, _, value) in added) if (value != null) all[id] = value;
            return new ManualLaunchRedo
            {
                Body = AgentPromptComposer.Substitute(prompt, all).Trim(),
                FromCard = fromCard,
                Values = used.Where(values.ContainsKey).Select(k => new KeyValuePair<string, string>(names[k], values[k])).ToList(),
                NewValues = added,
            };
        }

        private static string Plain(string prompt) => (prompt ?? string.Empty).Replace("\r\n", "\n").Trim();
    }
}
