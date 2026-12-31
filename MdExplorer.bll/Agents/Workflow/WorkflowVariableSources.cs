using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using MdExplorer.Features.Services;

namespace MdExplorer.Features.Agents.Workflow
{
    /// <summary>
    /// Da dove arriva il valore di ogni variabile di un workflow: dal LANCIO (chi lancia a mano il passo che apre il giro
    /// lo scrive nella finestra di lancio) o da un PULSANTE (i valori di una risposta di un agente, dichiarati nella sua
    /// scheda, o di un esito del passo di una persona).
    ///
    /// <para>
    /// 30/11/2026: un workflow con le variabili e senza pulsanti (iniziativa, documenti, mandato… date al lancio) restava
    /// fermo dopo il primo passo: i valori del lancio servivano solo a scrivere il prompt del primo agente, il giro si
    /// apriva senza variabili, e i passi dopo aspettavano per sempre «nel giro manca il valore di …».
    /// </para>
    ///
    /// La regola: si chiede al lancio ogni variabile che nessun pulsante porta. Una variabile portata da un pulsante arriva
    /// solo ai passi che partono da quel pulsante o vengono dopo; un passo che la usa prima non la avrà mai (<see cref="Unreachable"/>).
    ///
    /// <para>
    /// Workflow v4 (metodo del 30/11/2026): l'origine non si deduce più, la dice il workflow (<c>variables.&lt;nome&gt;.from</c>):
    /// lancio, pulsante o valore CALCOLATO da un passo, che arriva ai passi che vengono dopo di lui.
    /// </para>
    /// </summary>
    public static class WorkflowVariableSources
    {
        private static readonly Regex Placeholder = WorkflowParser.Placeholder;

        /// <summary>Una variabile da chiedere al lancio: il nome e che cos'è (dal blocco <c>variables</c> del workflow).</summary>
        public sealed class LaunchVariable
        {
            public string Name { get; init; }
            public string Description { get; init; }
            /// <summary><c>text</c>, <c>file</c>, <c>dir</c> o <c>files</c>: quale campo offrire a chi avvia (01/12/2026).</summary>
            public string Type { get; init; } = "text";
            /// <summary>Il valore proposto, scritto nel workflow; null = nessuno.</summary>
            public string Default { get; init; }
        }

        /// <summary>Un parametro di un agente che riceve la variabile intera, con il tipo che aspetta.</summary>
        public sealed record Receiver(string Step, string Agent, string Parameter, string Type);

        /// <summary>
        /// I parametri che ricevono la variabile intera — <c>"{x}"</c> o lo stesso nome senza un valore scritto — con il
        /// tipo di variabile che aspettano (<c>out-file</c> → <c>file</c>). Sono gli stessi che confronta
        /// <see cref="WorkflowBinder.ParameterTypes"/>; un parametro senza <c>type:</c> non dice niente.
        /// </summary>
        public static IReadOnlyList<Receiver> Receivers(WorkflowDescriptor wf, string name)
        {
            var found = new List<Receiver>();
            if (wf?.Cards == null) return found;
            foreach (var step in wf.Steps.Where(s => s.IsAgent && s.Agent != null && wf.Cards.Agents.ContainsKey(s.Agent)))
            {
                var card = wf.Cards.Agents[step.Agent];
                var skill = step.Skill != null ? card.Skill(step.Skill) : card.Skills.Count == 1 ? card.Skills[0] : null;
                foreach (var input in skill?.Inputs ?? new List<MdExplorer.Features.Yaml.Models.AgentCardInput>())
                {
                    var receives = step.Inputs.TryGetValue(input.Id, out var given)
                        ? WholeVariable(given?.Text) == name
                        : input.Id == name;
                    if (receives && input.DeclaredType != null)
                        found.Add(new Receiver(step.Id, step.Agent, input.Id.ToUpperInvariant(), WorkflowBinder.VariableTypeFor(input.DeclaredType)));
                }
            }
            return found;
        }

        /// <summary>
        /// Il tipo ricavato dai parametri che ricevono la variabile: quello su cui sono tutti d'accordo; <c>text</c> se
        /// nessuno la riceve con un tipo; null se non sono d'accordo (va deciso dalla persona o corretta una scheda).
        /// </summary>
        public static string DerivedType(WorkflowDescriptor wf, string name)
        {
            var types = Receivers(wf, name).Select(r => r.Type).Distinct().ToList();
            return types.Count switch { 0 => "text", 1 => types[0], _ => null };
        }

        /// <summary>
        /// Che cosa si scrive in una variabile: il tipo dichiarato nel workflow, oppure quello ricavato dai parametri che la
        /// ricevono (<see cref="DerivedType"/>; se non sono d'accordo, il primo), oppure un testo.
        /// </summary>
        public static string TypeOf(WorkflowDescriptor wf, string name)
        {
            if (wf.VariableTypes.TryGetValue(name, out var declared)) return declared;
            return DerivedType(wf, name) ?? Receivers(wf, name).First().Type;
        }

        /// <summary>Il nome della variabile se il testo è solo <c>{x}</c>; null se c'è dell'altro intorno.</summary>
        internal static string WholeVariable(string text)
        {
            var m = Regex.Match(text?.Trim() ?? "", @"^\{([A-Za-z_][A-Za-z0-9_]*)\}$");
            return m.Success ? m.Groups[1].Value : null;
        }

        /// <summary>Un passo che usa una variabile che non può arrivargli.</summary>
        public sealed class Gap
        {
            public string StepId { get; init; }
            public string Variable { get; init; }
            /// <summary>Gli id dei passi i cui pulsanti la portano; vuoto se nessuno la porta (e il workflow non ha lancio).</summary>
            public IReadOnlyList<string> CarriedAfter { get; init; }
            /// <summary>v4: l'origine dichiarata della variabile. Null in v3.</summary>
            public WorkflowVariableOrigin Origin { get; init; }
        }

        /// <summary>
        /// Le variabili da chiedere a chi lancia il passo che apre il giro, nell'ordine in cui il workflow le dichiara: tutte
        /// quelle che nessun pulsante porta. Vuoto se il workflow non si apre con un lancio.
        /// </summary>
        public static IReadOnlyList<LaunchVariable> AskedAtLaunch(WorkflowDescriptor wf)
        {
            if (wf == null || !wf.Steps.Any(s => s.Trigger?.Kind == WorkflowTriggerKind.Launch)) return Array.Empty<LaunchVariable>();
            return wf.Variables.Where(kv => wf.Origins.TryGetValue(kv.Key, out var o) && o.Kind == WorkflowVariableOriginKind.Launch)
                .Select(kv => new LaunchVariable { Name = kv.Key, Description = kv.Value, Type = TypeOf(wf, kv.Key), Default = wf.VariableDefaults.TryGetValue(kv.Key, out var proposed) ? proposed : null })
                .ToList();
        }

        /// <summary>
        /// I passi che usano (nel compito, nel brief, negli ingressi) una variabile che non può arrivargli: nessuno la chiede
        /// al lancio, e nessun pulsante la porta prima di loro. Il giro si fermerebbe lì.
        /// </summary>
        public static IReadOnlyList<Gap> Unreachable(WorkflowDescriptor wf)
        {
            var gaps = new List<Gap>();
            if (wf == null) return gaps;
            var atLaunch = AskedAtLaunch(wf).Select(v => v.Name).ToHashSet(StringComparer.Ordinal);
            var byButton = DeclaredSources(wf);
            foreach (var step in wf.Steps)
                foreach (var name in Used(step).Distinct(StringComparer.Ordinal))
                {
                    if (!wf.Variables.ContainsKey(name) || atLaunch.Contains(name)) continue;   // non dichiarata: la segnala già il parser
                    var sources = byButton.TryGetValue(name, out var s) ? s : new List<ButtonSource>();
                    if (sources.Any(b => Reaches(wf, b, step.Id))) continue;
                    gaps.Add(new Gap
                    {
                        StepId = step.Id, Variable = name, CarriedAfter = sources.Select(b => b.ButtonStep).Distinct().ToList(),
                        Origin = wf.Origins.TryGetValue(name, out var origin) ? origin : null,
                    });
                }
            return gaps;
        }

        /// <summary>I nomi tra graffe nei testi di un passo: compito, brief, ingressi scritti, argomenti di un programma.</summary>
        public static IEnumerable<string> Used(WorkflowStep step)
        {
            var texts = new[] { step.Task, step.Brief }.Concat(step.Inputs.Values.Where(v => v.Text != null).Select(v => v.Text)).Concat(step.Args);
            return texts.Where(t => t != null).SelectMany(t => Placeholder.Matches(t).Select(m => m.Groups[1].Value));
        }

        /// <summary>
        /// Un pulsante che porta una variabile. <see cref="FirstStep"/> è il primo passo che la riceve: per la risposta di un
        /// agente il passo che parte da lei; per l'esito di una persona i passi dopo il suo (null: tutti quelli dopo).
        /// </summary>
        private sealed class ButtonSource
        {
            public string ButtonStep { get; init; }
            public string FirstStep { get; init; }
            /// <summary>L'id della risposta o dell'esito.</summary>
            public string Button { get; init; }
        }

        /// <summary>
        /// v4: le fonti dalle origini dichiarate. Un esito di una persona e un valore calcolato arrivano ai passi dopo quel
        /// passo; la risposta di un agente ai passi che partono da lei (se nessuno parte da lei, il valore non entra nel giro).
        /// </summary>
        private static Dictionary<string, List<ButtonSource>> DeclaredSources(WorkflowDescriptor wf)
        {
            var result = new Dictionary<string, List<ButtonSource>>(StringComparer.Ordinal);
            foreach (var (name, origin) in wf.Origins)
            {
                if (origin.Kind == WorkflowVariableOriginKind.Launch) continue;
                var list = result[name] = new List<ButtonSource>();
                var step = wf.Step(origin.Step);
                if (step == null) continue;
                if (origin.Kind == WorkflowVariableOriginKind.Step || !step.IsAgent)
                {
                    list.Add(new ButtonSource { ButtonStep = step.Id, Button = origin.Button });
                    continue;
                }
                foreach (var started in StartedBy(wf, step.Id, origin.Button))
                    list.Add(new ButtonSource { ButtonStep = step.Id, FirstStep = started.Id, Button = origin.Button });
            }
            return result;
        }

        /// <summary>I passi che partono dal pulsante <paramref name="replyId"/> sotto il messaggio di <paramref name="stepId"/>.</summary>
        public static IEnumerable<WorkflowStep> StartedBy(WorkflowDescriptor wf, string stepId, string replyId)
            => wf.Steps.Where(s => s.Trigger?.Kind == WorkflowTriggerKind.Reply && s.Trigger.FromStep == stepId
                                   && string.Equals(s.Trigger.ReplyId, replyId, StringComparison.OrdinalIgnoreCase));

        /// <summary>Il valore del pulsante arriva a <paramref name="stepId"/>: è il passo che parte dal pulsante, o viene dopo.</summary>
        private static bool Reaches(WorkflowDescriptor wf, ButtonSource b, string stepId)
        {
            if (b.FirstStep != null && b.FirstStep == stepId) return true;
            var from = b.FirstStep ?? b.ButtonStep;
            return Downstream(wf, from).Contains(stepId);
        }

        /// <summary>I passi che vengono dopo <paramref name="stepId"/> seguendo i trigger (esclusi lui stesso, salvo cicli).</summary>
        private static HashSet<string> Downstream(WorkflowDescriptor wf, string stepId)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var queue = new Queue<string>(new[] { stepId });
            while (queue.Count > 0)
            {
                var current = queue.Dequeue();
                foreach (var next in wf.Steps.Where(s => s.Trigger != null && s.Trigger.Sources.Contains(current)))
                    if (seen.Add(next.Id)) queue.Enqueue(next.Id);
            }
            return seen;
        }

        /// <summary>
        /// Il messaggio da dare a chi trova un giro fermo per valori mancanti: che cosa fare per averli. Null se le variabili
        /// non si conoscono.
        /// </summary>
        public static string HowToProvide(WorkflowDescriptor wf, IEnumerable<string> missing)
        {
            if (wf == null || missing == null) return null;
            var names = missing.Distinct(StringComparer.Ordinal).ToList();
            if (names.Count == 0) return null;
            var atLaunch = AskedAtLaunch(wf).Select(v => v.Name).ToHashSet(StringComparer.Ordinal);
            var launch = wf.Steps.FirstOrDefault(s => s.Trigger?.Kind == WorkflowTriggerKind.Launch);
            // v4: un valore calcolato manca se il passo che lo calcola non l'ha consegnato.
            var computedBy = names.Select(n => wf.Origins.TryGetValue(n, out var o) && o.Kind == WorkflowVariableOriginKind.Step ? wf.Step(o.Step) : null)
                                  .Where(s => s != null).Select(s => s.Label).Distinct().ToList();
            if (computedBy.Count > 0 && names.All(n => wf.Origins.TryGetValue(n, out var o) && o.Kind == WorkflowVariableOriginKind.Step))
                return UiText.Say(
                    $"li calcola «{string.Join("», «", computedBy)}»: lo step è finito senza consegnarli. Fallo ripartire",
                    $"they are computed by «{string.Join("», «", computedBy)}»: the step finished without delivering them. Restart it");
            if (launch != null && names.All(atLaunch.Contains))
                return UiText.Say(
                    "questi valori si danno all'avvio del workflow: il giro è stato aperto senza. Annulla il giro («Annulla il giro», nella posta degli agenti) e avvia di nuovo il workflow compilando i valori iniziali",
                    "these values are given when the workflow starts: the round was opened without them. Cancel the round («Cancel the round», in the agents' mail) and start the workflow again, filling in the initial values");
            return UiText.Say(
                "arrivano dai pulsanti di uno step precedente: controlla che il pulsante sia stato premuto e che porti questi valori",
                "they come from the buttons of an earlier step: check that the button was pressed and that it carries these values");
        }
    }
}
