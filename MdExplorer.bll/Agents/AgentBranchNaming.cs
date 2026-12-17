using System;
using System.Text;

namespace MdExplorer.Features.Agents
{
    /// <summary>
    /// Il nome del ramo in cui lavora un agente (16/12/2026): lo stesso in locale e su origin,
    /// <c>agent/&lt;ramo in cui entrerà il lavoro&gt;/&lt;agente&gt;</c>. Per un giro con un ramo suo il ramo di destinazione
    /// è quello del giro, senza il <c>workflow/</c> iniziale:
    /// <code>
    /// workflow/collaudo/migrazione-sepa  →  agent/collaudo/migrazione-sepa/perimetro
    /// main                               →  agent/main/perimetro
    /// </code>
    /// Un secondo giro ha un ramo diverso, quindi anche i rami dei suoi agenti. Se il nome è già occupato da una consegna
    /// non ancora entrata nel ramo di destinazione, chi crea il ramo aggiunge -2, -3…
    /// </summary>
    public static class AgentBranchNaming
    {
        public const string Prefix = "agent/";
        private const string RoundPrefix = "workflow/";
        private const int MaxAgentLength = 60;

        /// <summary>Il nome del ramo di lavoro di <paramref name="agentName"/> per il lavoro che entrerà in <paramref name="targetBranch"/>.</summary>
        public static string WorkBranch(string targetBranch, string agentName)
        {
            var target = (targetBranch ?? "").Trim().Trim('/');
            if (target.StartsWith(RoundPrefix, StringComparison.Ordinal)) target = target[RoundPrefix.Length..];
            if (target.Length == 0)
                throw new InvalidOperationException(MdExplorer.Features.Services.UiText.Say(
                    "Manca il ramo in cui entrerà il lavoro dell'agente: il ramo dell'agente non ha nome.",
                    "The branch the agent's work goes into is missing: the agent's branch has no name."));
            var agent = Sanitize(agentName);
            if (agent.Length == 0) agent = "agente";
            return Prefix + target + "/" + agent;
        }

        /// <summary>Un pezzo di nome: minuscole, cifre e trattini.</summary>
        public static string Sanitize(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return string.Empty;

            var sb = new StringBuilder(value.Length);
            foreach (var c in value.Trim().ToLowerInvariant())
            {
                if (char.IsLetterOrDigit(c) && c < 128) sb.Append(c);
                else if (sb.Length > 0 && sb[^1] != '-') sb.Append('-');
            }

            var result = sb.ToString().Trim('-');
            if (result.Length > MaxAgentLength) result = result.Substring(0, MaxAgentLength).Trim('-');
            return result;
        }
    }
}
