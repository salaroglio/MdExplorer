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
    /// lancio, pulsante o valore CALCOLATO da un passo, che arriva ai passi che vengono dopo di lui. Per la v3 si deduce come
    /// prima, e <see cref="DeducedOrigins"/> la scrive per la conversione.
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

        /// <summary>
        /// Che cosa si scrive in una variabile: il tipo dichiarato nel workflow, oppure quello del parametro di un agente
        /// con lo stesso nome (<c>type: dir</c> nel suo prompt → una cartella), oppure un testo. Dichiarato una volta sola.
        /// </summary>
        public static string TypeOf(WorkflowDescriptor wf, string name)
        {
            if (wf.VariableTypes.TryGetValue(name, out var declared)) return declared;
            if (wf.Cards != null)
                foreach (var step in wf.Steps.Where(s => s.Agent != null && wf.Cards.Agents.ContainsKey(s.Agent)))
                {
                    var card = wf.Cards.Agents[step.Agent];
                    var skill = step.Skill != null ? card.Skill(step.Skill) : card.Skills.Count == 1 ? card.Skills[0] : null;
                    var type = skill?.Inputs?.FirstOrDefault(i => i.Id == name)?.Type;
                    if (type == "dir") return "dir";
                    if (type == "file" || type == "out-file") return "file";
                }
            return "text";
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
            if (wf.Version >= 4)
                return wf.Variables.Where(kv => wf.Origins.TryGetValue(kv.Key, out var o) && o.Kind == WorkflowVariableOriginKind.Launch)
                    .Select(kv => new LaunchVariable { Name = kv.Key, Description = kv.Value, Type = TypeOf(wf, kv.Key), Default = wf.VariableDefaults.TryGetValue(kv.Key, out var proposed) ? proposed : null })
                    .ToList();
            var byButton = CarriedByButtons(wf);
            return wf.Variables.Where(kv => !byButton.ContainsKey(kv.Key))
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
            var byButton = wf.Version >= 4 ? DeclaredSources(wf) : CarriedByButtons(wf);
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

        /// <summary>I nomi tra graffe nei testi di un passo: compito, brief, ingressi scritti.</summary>
        public static IEnumerable<string> Used(WorkflowStep step)
        {
            var texts = new[] { step.Task, step.Brief }.Concat(step.Inputs.Values.Where(v => v.Text != null).Select(v => v.Text));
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
                if (origin.Kind == WorkflowVariableOriginKind.Step || step.IsPerson)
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

        /// <summary>
        /// v3: l'origine che MDE deduce per ogni variabile, scritta come in v4 (<c>from</c>), per proporre la conversione.
        /// Null per una variabile senza origine possibile (nessun lancio, nessun pulsante); più origini: la prima, e il
        /// secondo elemento lo dice.
        /// </summary>
        public static IReadOnlyList<(string Name, string Description, string From, bool Ambiguous)> DeducedOrigins(WorkflowDescriptor wf)
        {
            var atLaunch = AskedAtLaunch(wf).Select(v => v.Name).ToHashSet(StringComparer.Ordinal);
            var byButton = CarriedByButtons(wf);
            return wf.Variables.Select(kv =>
            {
                if (atLaunch.Contains(kv.Key)) return (kv.Key, kv.Value, "launch", false);
                if (!byButton.TryGetValue(kv.Key, out var sources) || sources.Count == 0) return (kv.Key, kv.Value, (string)null, false);
                var distinct = sources.Select(b => b.ButtonStep + "." + b.Button).Distinct(StringComparer.Ordinal).ToList();
                return (kv.Key, kv.Value, distinct[0], distinct.Count > 1);
            }).ToList();
        }

        private static Dictionary<string, List<ButtonSource>> CarriedByButtons(WorkflowDescriptor wf)
        {
            var result = new Dictionary<string, List<ButtonSource>>(StringComparer.Ordinal);
            void Add(string name, ButtonSource source)
            {
                if (!result.TryGetValue(name, out var list)) result[name] = list = new List<ButtonSource>();
                list.Add(source);
            }

            foreach (var step in wf.Steps)
            {
                // L'esito di una persona: i suoi valori vanno ai passi che vengono dopo di lei.
                foreach (var outcome in step.Outcomes)
                    foreach (var name in outcome.Values)
                        Add(name, new ButtonSource { ButtonStep = step.Id, FirstStep = null, Button = outcome.Id });

                // La risposta di un agente (dalla sua scheda): arriva al passo che parte da quel pulsante, e a quelli dopo.
                var t = step.Trigger;
                if (t?.Kind != WorkflowTriggerKind.Reply || t.ReplyId == null || t.FromStep == null || wf.Cards == null) continue;
                var source = wf.Step(t.FromStep);
                if (source?.Agent == null || !wf.Cards.Agents.TryGetValue(source.Agent, out var card)) continue;
                var reply = card.Reply(t.ReplyId);
                if (reply == null) continue;
                var carried = (reply.Values ?? new List<string>())
                    .Concat(new[] { reply.Label, reply.Description, reply.Message }
                        .Where(x => !string.IsNullOrEmpty(x))
                        .SelectMany(x => Placeholder.Matches(x).Select(m => m.Groups[1].Value)))
                    .Distinct(StringComparer.Ordinal);
                foreach (var name in carried)
                    Add(name, new ButtonSource { ButtonStep = source.Id, FirstStep = step.Id, Button = reply.Id });
            }
            return result;
        }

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
                    $"li calcola «{string.Join("», «", computedBy)}»: il passo è finito senza consegnarli. Fallo ripartire",
                    $"they are computed by «{string.Join("», «", computedBy)}»: the step finished without delivering them. Restart it");
            if (launch != null && names.All(atLaunch.Contains))
                return UiText.Say(
                    $"questi valori si danno al lancio: il giro è stato aperto senza. Rilancia «{launch.Label}» e compilali nella sezione «Valori del workflow» della finestra di lancio (o nei parametri dell'agente con lo stesso nome)",
                    $"these values are given at launch: the round was opened without them. Launch «{launch.Label}» again and fill them in the «Workflow values» section of the launch window (or in the agent's parameters with the same name)");
            return UiText.Say(
                "arrivano dai pulsanti di un passo precedente: controlla che il pulsante sia stato premuto e che porti questi valori",
                "they come from the buttons of an earlier step: check that the button was pressed and that it carries these values");
        }
    }
}
