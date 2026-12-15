using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using MdExplorer.Features.Services;

namespace MdExplorer.Features.Agents.Workflow
{
    /// <summary>
    /// Il contesto che la maschera delle impostazioni passa a MarkAgent quando workflow e schede degli agenti non tornano
    /// più (sprint 2026-12-15, variabili del workflow). L'elenco è esatto e lo fa l'algoritmo: che cosa dice il controllo,
    /// quali schede sono coinvolte, quale rinomina è chiesta. Le schede le cambia MarkAgent, con le sue skill.
    /// </summary>
    public static class WorkflowHarmonizeBriefing
    {
        private static readonly Regex StepIndex = new(@"^steps\[(\d+)\]", RegexOptions.Compiled);

        /// <summary>Le schede degli agenti degli step che il controllo segnala, senza ripetizioni, nell'ordine degli step.</summary>
        public static List<string> CardsOf(WorkflowDescriptor wf, IEnumerable<WorkflowIssue> issues)
        {
            var cards = new List<string>();
            if (wf?.Cards == null) return cards;
            foreach (var issue in issues.Where(i => i.Severity != WorkflowSeverity.Info))
            {
                var m = StepIndex.Match(issue.Path ?? "");
                if (!m.Success || !int.TryParse(m.Groups[1].Value, out var index) || index >= wf.Steps.Count) continue;
                var agent = wf.Steps[index].Agent;
                if (agent != null && wf.Cards.Agents.TryGetValue(agent, out var card) && card.Path != null && !cards.Contains(card.Path)) cards.Add(card.Path);
            }
            return cards;
        }

        /// <param name="rename">La variabile da rinominare anche nelle schede e il nome nuovo; null se non è una rinomina.</param>
        public static string Build(WorkflowDescriptor wf, string document, string jsonPath, IReadOnlyList<WorkflowIssue> issues, (string From, string To)? rename)
        {
            var problems = issues.Where(i => i.Severity != WorkflowSeverity.Info).ToList();
            var text = new StringBuilder();
            text.AppendLine(UiText.Say(
                $"L'utente ha cambiato le VARIABILI DEL WORKFLOW «{wf?.Title ?? document}» dalla maschera delle impostazioni, e ora vanno armonizzate le schede degli agenti. Aiutalo a farlo, e non fare altro.",
                $"The user changed the VARIABLES OF THE WORKFLOW «{wf?.Title ?? document}» from the settings window, and the agent cards must now be brought in line. Help them do it, and do nothing else."));
            text.AppendLine(UiText.Say($"Workflow: {jsonPath} (documento {document}).", $"Workflow: {jsonPath} (document {document})."));

            var cards = CardsOf(wf, problems);
            if (rename is { } r)
            {
                if (!WorkflowVariableEdit.Name.IsMatch(r.To ?? ""))
                    throw new InvalidOperationException(UiText.Say($"'{r.To}' non è un nome di variabile: minuscole, cifre e '_', comincia con una lettera.", $"'{r.To}' is not a variable name: lowercase letters, digits and '_', starting with a letter."));
                if (wf == null || !wf.Variables.ContainsKey(r.From ?? ""))
                    throw new InvalidOperationException(UiText.Say($"{{{r.From}}} non è una variabile del workflow.", $"{{{r.From}}} is not a variable of the workflow."));
                if (wf.Variables.ContainsKey(r.To))
                    throw new InvalidOperationException(UiText.Say($"{{{r.To}}} c'è già nel workflow: scegli un altro nome.", $"{{{r.To}}} is already in the workflow: choose another name."));
                var uses = WorkflowVariableEdit.Uses(wf, r.From);
                text.AppendLine(UiText.Say(
                    $"Richiesta: rinominare la variabile {{{r.From}}} in {{{r.To}}}. Il nome è scritto anche in una scheda, quindi vanno cambiati INSIEME il workflow e le schede. Dove è usata:",
                    $"Request: rename the variable {{{r.From}}} to {{{r.To}}}. The name is also written in a card, so the workflow and the cards must change TOGETHER. Where it is used:"));
                foreach (var u in uses)
                    text.AppendLine($"- step {u.Step} ({u.Agent ?? UiText.Say("persona", "person")}): {u.Kind}{(u.Detail != null ? " " + u.Detail : "")}{(u.Card != null ? " — " + u.Card : "")}");
                foreach (var card in uses.Select(u => u.Card).Where(c => c != null))
                    if (!cards.Contains(card)) cards.Add(card);
            }

            if (problems.Count > 0)
            {
                text.AppendLine(UiText.Say("Che cosa dice il controllo del workflow adesso:", "What the workflow check says now:"));
                foreach (var i in problems)
                    text.AppendLine($"- [{(i.Severity == WorkflowSeverity.Error ? "error" : "warning")}] {i.Path}: {i.Message}{(string.IsNullOrEmpty(i.Fix) ? "" : UiText.Say(" — rimedio: ", " — fix: ") + i.Fix)}");
            }
            if (cards.Count > 0)
                text.AppendLine(UiText.Say("Schede degli agenti coinvolte: ", "Agent cards involved: ") + string.Join(", ", cards));

            text.AppendLine(UiText.Say(
                "Come procedere: segui le skill mde-workflow e mde-agent. PRIMA elenca all'utente che cosa cambieresti e in quali file, e aspetta il suo via. Cambia solo ciò che serve a far tornare workflow e schede. Alla fine richiama check_workflow e riporta l'esito, ed elenca le schede cambiate: l'utente le deve confermare di nuovo come fidate.",
                "How to proceed: follow the mde-workflow and mde-agent skills. FIRST list to the user what you would change and in which files, and wait for their go. Change only what is needed to bring workflow and cards in line. At the end call check_workflow and report the outcome, and list the changed cards: the user must confirm them as trusted again."));
            return text.ToString();
        }
    }
}
