using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using MdExplorer.Features.Services;

namespace MdExplorer.Features.Agents.Workflow
{
    /// <summary>
    /// Il diagramma di un workflow, generato e mai scritto a mano: stesso workflow e stesse schede, stesso PlantUML. Si legge
    /// dall'alto in basso nell'ordine in cui le cose succedono. I riquadri per agente non funzionano: un agente che lavora
    /// all'inizio e alla fine (l'account manager) tira la fine in alto e le frecce risalgono. L'agente sta dentro il passo, il
    /// colore dice chi lo avvia; gli omini sono i ruoli di <c>responsabilita.md</c> (chi lancia, avvia, approva); in verde i
    /// documenti che un lavoro legge, in lilla quelli che consegna; i pulsanti e gli esiti sono esagoni. Un documento che
    /// un passo riceve con <c>from</c> porta la freccia dal file, non dal passo. I link portano alla scheda e al documento.
    /// Le parole del diagramma seguono la lingua dell'interfaccia (<see cref="UiText"/>); i nomi vengono dai file.
    /// </summary>
    public static class WorkflowPlantuml
    {
        /// <summary>Prefisso dei link interni: il visualizzatore li apre in MdExplorer (percorso dalla radice del progetto).</summary>
        public const string LinkScheme = "mde:";

        /// <summary>
        /// Il link della riga «N skill» nel riquadro di ciò che un passo legge (01/12/2026): non è un file del progetto. Dopo
        /// la barra porta l'elenco delle skill (JSON in base64 per URL: <c>p</c> percorso, <c>n</c> nome, <c>t</c> nota);
        /// la vista del documento lo intercetta e apre un riquadro con l'elenco sopra il diagramma, senza ridisegnarlo.
        /// </summary>
        public const string SkillsToggleLink = "mdeview:workflow-skills/";

        private static string SkillsPayload(IEnumerable<WorkflowRead> skills)
        {
            var json = System.Text.Json.JsonSerializer.Serialize(skills.Select(r => new { p = r.Path.Replace('\\', '/').TrimStart('/'), n = SkillName(r.Path), t = r.Note ?? "" }));
            return Convert.ToBase64String(Encoding.UTF8.GetBytes(json)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        }

        /// <summary>Una skill del motore: un SKILL.md nella cartella delle skill. Affare dell'agente, non del workflow.</summary>
        public static bool IsSkill(string path) =>
            System.Text.RegularExpressions.Regex.IsMatch((path ?? "").Replace('\\', '/'), @"(^|/)skills/[^/]+/SKILL\.md$", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        private static string SkillName(string path)
        {
            var parts = path.Replace('\\', '/').Split('/');
            return parts.Length >= 2 ? parts[parts.Length - 2] : path;
        }

        private static readonly System.Text.RegularExpressions.Regex DirectionLine = new(
            @"^\s*(left\s+to\s+right|top\s+to\s+bottom)\s+direction\s*$",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Multiline);

        /// <summary>
        /// Il contenuto del blocco <c>plantuml(@workflow, …)</c> senza le righe di direzione: il diagramma di un workflow si legge
        /// SEMPRE dall'alto in basso (27/11/2026: un workflow grande disegnato con «left to right direction» nel blocco era
        /// largo 4.000 pixel, «inguardabile e non analizzabile»). Titolo e stile restano. <paramref name="removed"/> = le righe
        /// tolte, da dire nel log.
        /// </summary>
        public static string WithoutDirection(string directives, out IReadOnlyList<string> removed)
        {
            var found = new List<string>();
            var text = DirectionLine.Replace(directives ?? string.Empty, m => { found.Add(m.Value.Trim()); return string.Empty; });
            removed = found;
            // le righe tolte non lasciano righe vuote in mezzo
            return string.Join("\n", text.Replace("\r\n", "\n").Split('\n').Where(l => l.Trim().Length > 0));
        }

        // La palette della skill mde-plantuml: la tinta sopravvive al tema scuro, il significato sta nel colore.
        private const string Neutral = "#F1F3F4", NeutralLine = "#5F6368";
        private const string Attention = "#FEF7E0", AttentionLine = "#F29900";
        private const string Focus = "#E8F0FE", FocusLine = "#1A73E8";
        private const string Read = "#E6F4EA", ReadLine = "#188038";
        private const string Written = "#F3E8FD", WrittenLine = "#9334E6";
        private const string ErrorLine = "#D93025";

        /// <param name="cardPath">Il percorso della scheda di un agente dalla radice del progetto, o null se non si trova.</param>
        /// <param name="artifactExists">Se un documento c'è già (percorso dalla radice). Null = non si sa: tutti come scritti.</param>
        /// <param name="roleOf">
        /// Il ruolo di chi risponde di un agente (la colonna Ruolo di <c>responsabilita.md</c>), o null se non si sa: allora
        /// l'omino dice «responsabile di» e il nome dell'agente.
        /// </param>
        /// <param name="titleOf">
        /// Il titolo di un documento (percorso dalla radice), o null: è il nome che il riquadro mostra (vedi
        /// <see cref="WorkflowDocumentNames"/>). Null = il nome del file ripulito.
        /// </param>
        public static string Render(WorkflowDescriptor wf, Func<string, string> cardPath, Func<string, bool> artifactExists = null,
            Func<string, string> roleOf = null, Func<string, string> titleOf = null)
        {
            if (wf == null) throw new ArgumentNullException(nameof(wf));
            cardPath ??= _ => null;
            artifactExists ??= _ => true;
            roleOf ??= _ => null;
            var anyMissing = false;
            var sb = new StringBuilder();
            sb.AppendLine("@startuml");
            // Dall'alto in basso, sempre: il flusso si legge nell'ordine in cui le cose succedono (vedi WithoutDirection).
            sb.AppendLine("top to bottom direction");
            sb.AppendLine("!theme plain");
            sb.AppendLine($"skinparam ArrowColor {NeutralLine}");
            sb.AppendLine($"skinparam ArrowFontColor {NeutralLine}");
            sb.AppendLine("skinparam ArrowFontSize 11");
            sb.AppendLine("skinparam actorStyle awesome");
            sb.AppendLine("skinparam rectangle {");
            sb.AppendLine($"  BackgroundColor {Neutral}");
            sb.AppendLine($"  BorderColor {NeutralLine}");
            sb.AppendLine("  RoundCorner 10");
            sb.AppendLine($"  BackgroundColor<<askowner>> {Attention}");
            sb.AppendLine($"  BorderColor<<askowner>> {AttentionLine}");
            sb.AppendLine("  BackgroundColor<<person>> #FFFFFF");
            sb.AppendLine($"  BorderColor<<person>> {NeutralLine}");
            sb.AppendLine("  BorderThickness<<person>> 2");
            sb.AppendLine($"  BackgroundColor<<program>> {Attention}");
            sb.AppendLine($"  BorderColor<<program>> {AttentionLine}");
            sb.AppendLine("  BorderStyle<<program>> dashed");
            sb.AppendLine("  BackgroundColor<<start>> #FFFFFF");
            sb.AppendLine($"  BorderColor<<start>> {FocusLine}");
            sb.AppendLine("  BorderThickness<<start>> 2");
            sb.AppendLine("  BackgroundColor<<people>> #FFFFFF");
            sb.AppendLine($"  BorderColor<<people>> {NeutralLine}");
            sb.AppendLine("  FontSize<<people>> 11");
            sb.AppendLine("}");
            sb.AppendLine("skinparam file {");
            sb.AppendLine($"  BackgroundColor {Written}");
            sb.AppendLine($"  BorderColor {WrittenLine}");
            sb.AppendLine("  FontSize 11");
            sb.AppendLine($"  BackgroundColor<<input>> {Read}");
            sb.AppendLine($"  BorderColor<<input>> {ReadLine}");
            sb.AppendLine("}");
            sb.AppendLine("skinparam hexagon {");
            sb.AppendLine($"  BackgroundColor {Neutral}");
            sb.AppendLine($"  BorderColor {NeutralLine}");
            sb.AppendLine("  FontSize 11");
            sb.AppendLine("}");
            sb.AppendLine("hide stereotype");
            // Ogni passo ha un link: sottolineati tutti, i testi si leggono peggio e non dicono niente di più.
            sb.AppendLine("skinparam HyperlinkUnderline false");
            sb.AppendLine($"skinparam HyperlinkColor {NeutralLine}");
            sb.AppendLine();

            var steps = wf.Steps.Where(s => s.Id != null).ToList();
            string Role(WorkflowStep s) => s.IsAgent ? roleOf(s.Agent) ?? Say($"responsabile di {s.Agent}", $"owner of {s.Agent}") : s.Role;

            // L'avvio del workflow (15/12/2026): da dove parte il giro, chi lo avvia e le variabili iniziali che scrive nella
            // finestra di avvio. Sta in cima e fa partire gli step che partono con l'avvio.
            var launchSteps = steps.Where(s => s.Trigger?.Kind == WorkflowTriggerKind.Launch).ToList();
            if (launchSteps.Count > 0)
            {
                var who = wf.LaunchBy.Count > 0 ? string.Join(", ", wf.LaunchBy.Select(Text)) : Say("chiunque", "anyone");
                var lines = new List<string> { $"**{Say("Avvio del workflow", "Workflow start")}**", $"<size:11><&person> {who}</size>" };
                var initial = WorkflowVariableEdit.InRoundOrder(wf)
                    .Where(n => wf.Origins.TryGetValue(n, out var o) && o?.Kind == WorkflowVariableOriginKind.Launch).ToList();
                if (initial.Count > 0)
                {
                    lines.Add($"<size:10><i>{Say("variabili iniziali:", "initial variables:")}</i></size>");
                    foreach (var name in initial)
                        lines.Add($"<size:11>{{{Text(name)}}}</size> <size:10><i>{TypeWord(WorkflowVariableSources.TypeOf(wf, name))}</i></size>");
                }
                sb.AppendLine($"rectangle \"{string.Join("\\n", lines)}\" <<start>> as {StartNode}");
            }

            // Per ogni passo, nell'ordine: chi lo lancia, avvia o approva, che cosa legge, il passo, che cosa consegna. Un
            // riquadro di persone per passo, come in un disegno a mano: un ruolo che lavora all'inizio e alla fine compare due
            // volte, altrimenti le frecce risalirebbero. Le persone di un passo stanno in UN riquadro e i documenti che legge in
            // UN riquadro, uno per riga (27/11/2026): affiancati, due omini e un riquadro per documento allargavano ogni livello
            // e un workflow di quattro passi usciva largo più di 2.000 pixel — orizzontale, illeggibile.
            foreach (var s in steps)
            {
                var people = PeopleLines(s, Role(s));
                if (people != null) sb.AppendLine($"rectangle \"{people}\" <<people>> as {Actor(s.Id)}");
                if (s.Reads.Count > 0)
                {
                    string Dash(string note) => string.IsNullOrWhiteSpace(note) ? "" : $" <i>— {Text(note)}</i>";
                    // Le skill del motore sono affare dell'agente: stanno in una riga sola; un clic apre il loro elenco in un
                    // riquadro sopra il diagramma (lo fa la vista: interactive-svg.js), senza ridisegnare niente.
                    // I documenti veri (un manuale, una norma) hanno il loro nome breve; il percorso sta nel suggerimento. Un
                    // documento letto per più sezioni si scrive una volta, con le sezioni sotto (21/12/2026).
                    var skills = s.Reads.Where(r => IsSkill(r.Path)).ToList();
                    var lines = new List<string>();
                    foreach (var group in s.Reads.Where(r => !IsSkill(r.Path)).GroupBy(r => WorkflowDocumentNames.Normalize(r.Path)))
                    {
                        var whole = group.Where(r => string.IsNullOrWhiteSpace(r.Section)).Select(r => r.Note).FirstOrDefault(n => !string.IsNullOrWhiteSpace(n));
                        lines.Add(DocLink(group.Key, WorkflowDocumentNames.Of(group.Key, titleOf), true) +
                                  (whole == null ? "" : $" <size:10>{Dash(whole).TrimStart()}</size>"));
                        foreach (var r in group.Where(r => !string.IsNullOrWhiteSpace(r.Section)))
                            lines.Add($"<size:10>   ↳ {Text(r.Section)}{Dash(r.Note)}</size>");
                    }
                    if (skills.Count > 0)
                    {
                        var count = skills.Count == 1 ? Say("1 skill dell'agente", "1 skill of the agent") : Say($"{skills.Count} skill dell'agente", $"{skills.Count} skills of the agent");
                        var tip = Say("Mostra le skill: ", "Show the skills: ") + string.Join(", ", skills.Select(r => SkillName(r.Path)));
                        lines.Add($"[[{SkillsToggleLink}{SkillsPayload(skills)}{{{LinkText(tip).Replace("{", "(").Replace("}", ")")}}} ▸ {count}]]");
                    }
                    sb.AppendLine($"file \"{string.Join("\\n", lines)}\" <<input>> as {ReadNode(s.Id)}");
                }

                if (s.IsProgram)
                    sb.AppendLine($"rectangle \"**{Text(s.Label)}**{StepIdLine(s)}{ProgramLine(s)}\" <<program>> as {Node(s.Id)}");
                else if (s.IsPerson)
                    sb.AppendLine($"rectangle \"**{Text(s.Label)}**{StepIdLine(s)}\\n<size:11><&person> {Text(s.Person)}</size>\\n<size:10><i>{Say("tocca a una persona", "a person's turn")}</i></size>\" <<person>> as {Node(s.Id)}");
                else
                {
                    sb.AppendLine($"rectangle \"<b>{InlineLink(cardPath(s.Agent), s.Agent)}</b>{StepIdLine(s)}{TitleLine(s)}{(s.Optional ? $"\\n<size:10><i>{Say("facoltativo", "optional")}</i></size>" : "")}\" <<askowner>> as {Node(s.Id)}");
                }

                for (var i = 0; i < s.Outputs.Count; i++)
                {
                    var o = s.Outputs[i];
                    // Un nome con «*» è una famiglia di file: niente link, non c'è un file solo da aprire. Un documento non
                    // ancora scritto ha il bordo tratteggiato e nessun link: aprirlo porterebbe a un documento che non c'è.
                    var family = o.Path.Contains('*');
                    var exists = family || artifactExists(o.Path);
                    anyMissing |= !exists;
                    var look = exists ? "" : " #FFFFFF;line.dashed;line:9AA0A6";
                    // Il link sta sul nome, dentro il riquadro (01/12/2026): un clic sul riquadro evidenzia i suoi collegamenti,
                    // come in ogni diagramma; per aprire il documento si preme il nome.
                    // «*» in testa a una riga, per PlantUML, è un elenco puntato: «~*» lo lascia com'è.
                    var name = DocLink(o.Path, WorkflowDocumentNames.Of(o.Path, titleOf), !family && exists);
                    sb.AppendLine($"file \"{name}{Note(o.Note)}\" as {OutputNode(s.Id, i)}{look}");
                }

                // Gli esiti di una persona: un esagono ciascuno, anche quelli da cui non parte niente (chiudono il giro).
                foreach (var outcome in s.Outcomes)
                    sb.AppendLine($"hexagon \"{Say("esito", "outcome")} «{Text(outcome.Label ?? outcome.Id)}»{IdLine(outcome.Label, outcome.Id)}\" as {Outcome(s.Id, outcome.Id)}");
            }

            // I pulsanti sotto il messaggio di un agente: uno per pulsante, anche se fa partire più passi.
            var buttons = steps.Where(s => s.Trigger?.Kind == WorkflowTriggerKind.Reply && wf.Step(s.Trigger.FromStep) is { IsAgent: true })
                .Select(s => (From: s.Trigger.FromStep, Reply: s.Trigger.ReplyId)).Distinct().ToList();
            foreach (var (from, reply) in buttons)
            {
                var source = wf.Step(from);
                var label = wf.Cards != null && wf.Cards.Agents.TryGetValue(source.Agent, out var card) ? card.Reply(reply)?.Label : null;
                sb.AppendLine($"hexagon \"{Say("pulsante", "button")} «{Text(label ?? reply)}»{IdLine(label, reply)}\\n<size:10>{Say("lo preme", "pressed by")} {Text(Role(source))}</size>\" as {Button(from, reply)}");
            }

            // L'attesa di più passi è un punto del flusso, e si vede: un esagono prima del passo.
            foreach (var s in steps.Where(IsJoin))
                sb.AppendLine($"hexagon \"{(s.Trigger.Wait == WorkflowWait.All ? Say("attende tutti", "waits for all") : Say("basta il primo", "the first is enough"))}\" as {Join(s.Id)}");
            sb.AppendLine();

            // Le persone e i documenti di ogni passo: che cosa fa ciascuno lo dice il riquadro delle persone.
            foreach (var s in steps)
            {
                if (PeopleLines(s, Role(s)) != null) sb.AppendLine($"{Actor(s.Id)} --> {Node(s.Id)}");
                if (s.Reads.Count > 0) sb.AppendLine($"{ReadNode(s.Id)} ..> {Node(s.Id)} : {Say("legge", "reads")}");
                // Le uscite stanno sotto il passo, come in un disegno a mano: da lì vanno ai passi che le ricevono. A destra
                // ci sono i cicli (PlantUML li mette sempre lì), e un'uscita di lato tirerebbe le frecce attraverso il diagramma.
                for (var i = 0; i < s.Outputs.Count; i++)
                    sb.AppendLine($"{Node(s.Id)} ..> {OutputNode(s.Id, i)} : {ActionText(s.Outputs[i].Action)}");
                foreach (var outcome in s.Outcomes)
                    sb.AppendLine($"{Node(s.Id)} --> {Outcome(s.Id, outcome.Id)}");
            }
            foreach (var (from, reply) in buttons)
                sb.AppendLine($"{Node(from)} --> {Button(from, reply)}");

            // Che cosa fa partire ogni passo, e con che cosa.
            foreach (var s in steps.Where(s => s.Trigger != null))
            {
                var t = s.Trigger;
                var brief = Assignment(s);
                switch (t.Kind)
                {
                    case WorkflowTriggerKind.Launch:
                        sb.AppendLine($"{StartNode} --> {Node(s.Id)}{Label(brief)}");
                        break;
                    case WorkflowTriggerKind.Reply when wf.Step(t.FromStep) is { IsPerson: true }:
                        sb.AppendLine($"{Outcome(t.FromStep, t.ReplyId)} --> {Node(s.Id)}{Label(brief)}");
                        break;
                    case WorkflowTriggerKind.Reply:
                        sb.AppendLine($"{Button(t.FromStep, t.ReplyId)} --> {Node(s.Id)}{Label(brief)}");
                        break;
                    case WorkflowTriggerKind.After when IsJoin(s):
                        foreach (var of in t.After) Finished(wf, s, of, Join(s.Id), sb, null);
                        sb.AppendLine($"{Join(s.Id)} --> {Node(s.Id)}{Label(brief)}");
                        break;
                    case WorkflowTriggerKind.After:
                        Finished(wf, s, t.After.Single(), Node(s.Id), sb, brief);
                        break;
                }

                // Un documento che arriva da un passo che non lo fa partire: la freccia dal file, tratteggiata.
                foreach (var (source, index) in Received(wf, s).Where(r => !t.Sources.Contains(r.Source.Id)))
                    sb.AppendLine($"{OutputNode(source.Id, index)} ..> {Node(s.Id)} : {Say("riceve", "receives")}");
            }

            // I cicli: una freccia che torna sul passo. Rossa tratteggiata = si rifà dopo un rifiuto («fino a che»);
            // blu = si fanno più giri («for»). La spiegazione, con i numeri, sta nella legenda.
            foreach (var loop in wf.Loops)
                foreach (var id in loop.Steps.Where(id => steps.Any(s => s.Id == id)))
                    sb.AppendLine(loop.Kind == WorkflowLoopKind.Times
                        ? $"{Node(id)} -[{FocusLine},bold]-> {Node(id)} : ×{loop.Times}"
                        : $"{Node(id)} -[{ErrorLine},dashed]-> {Node(id)}");

            sb.AppendLine();
            sb.AppendLine("legend right");
            if (steps.Any(s => s.IsAgent)) sb.AppendLine($"  <back:{Attention}>   </back> {Say("lo avvia il responsabile dell'agente", "the agent's owner starts it")}");
            if (steps.Any(s => s.IsProgram)) sb.AppendLine("  <&terminal> " + Say("programma del repository: lo esegue MDE, lo avvia il suo responsabile", "repository program: MDE runs it, its owner starts it"));
            if (steps.Any(s => s.IsPerson)) sb.AppendLine("  <&person> " + Say("tocca a una persona: lo chiude con un esito", "a person's turn: they close it with an outcome"));
            if (steps.Any(s => s.Reads.Count > 0)) sb.AppendLine($"  <back:{Read}>   </back> {Say("documento che il lavoro legge", "document the work reads")}");
            if (steps.Any(s => s.Outputs.Count > 0)) sb.AppendLine($"  <back:{Written}>   </back> {Say("documento che lo step consegna (l'agente lo fa approvare)", "document the step delivers (the agent has it approved)")}");
            if (anyMissing) sb.AppendLine("  <color:#9AA0A6>- - -</color> " + Say("documento non ancora scritto", "document not written yet"));
            foreach (var loop in wf.Loops.Where(l => l.Id != null))
            {
                var which = Text(string.Join(", ", loop.Steps));
                if (loop.Kind == WorkflowLoopKind.Times)
                    sb.AppendLine($"  <color:{FocusLine}>⟳</color> {Text(loop.Id)} ({which}): {Say($"{loop.Times} giri, ciascuno approvato; poi si va avanti", $"{loop.Times} rounds, each approved; then it goes on")}");
                else
                    sb.AppendLine($"  <color:{ErrorLine}>- - ></color> {Text(loop.Id)} ({which}): " + Say("dopo un rifiuto si rifà ", "after a rejection it is redone ") +
                                  (loop.Restart == WorkflowStart.Auto ? Say("da solo", "on its own") : Say("quando la persona preme «Fai ripartire»", "when the person presses «Restart»")) +
                                  (loop.Max == null ? Say(", finché non è approvato", ", until it is approved")
                                                    : Say($", al massimo {loop.Max} {(loop.Max == 1 ? "volta" : "volte")}", $", at most {loop.Max} {(loop.Max == 1 ? "time" : "times")}")));
            }
            sb.AppendLine("endlegend");
            sb.AppendLine("@enduml");
            // AppendLine scrive l'a capo del sistema: su Windows «\r\n». Il diagramma ha sempre «\n», così è identico
            // ovunque (stessa cache) e chi lo modifica dopo (il corpo del blocco dopo @startuml) trova ciò che cerca.
            return sb.ToString().Replace("\r\n", "\n");
        }

        /// <summary>Il passo messo in evidenza nella mappa: il suo stereotipo.</summary>
        public const string HereStereotype = "here";

        /// <summary>
        /// La mappa del workflow («Il passo in vista», D4): solo i passi, dall'alto in basso, e sulle frecce che cosa passa
        /// dall'uno all'altro, per nome — i documenti consegnati e i valori del giro. Serve a ricordarsi dove si è:
        /// <paramref name="here"/> è il passo su cui si lavora, in evidenza con ciò che riceve e consegna. Il diagramma
        /// completo (persone, documenti letti, pulsanti, cicli) resta <see cref="Render"/>.
        /// </summary>
        /// <param name="here">L'id del passo da mettere in evidenza; null = nessuno.</param>
        /// <param name="round">Il giro, se la mappa è quella di un giro: il nome di un pulsante porta i valori con cui è stato premuto.</param>
        /// <param name="titleOf">Il titolo di un documento, per il suo nome breve sulle frecce (vedi <see cref="Render"/>).</param>
        public static string RenderMap(WorkflowDescriptor wf, string here = null, Scheduler.RoundState round = null, Func<string, string> titleOf = null)
        {
            if (wf == null) throw new ArgumentNullException(nameof(wf));
            var steps = wf.Steps.Where(s => s.Id != null).ToList();
            const string start = "start";

            // Ogni freccia: da dove a dove, che cosa porta, se fa partire il passo, e il pulsante o l'esito che la fa scattare.
            var edges = new List<(string From, string To, List<(string Name, bool Document)> Carries, bool Starts, string By)>();
            int Edge(string from, string to)
            {
                var i = edges.FindIndex(e => e.From == from && e.To == to);
                if (i >= 0) return i;
                edges.Add((from, to, new List<(string, bool)>(), false, null));
                return edges.Count - 1;
            }
            void Carry(string from, string to, string what, bool document)
            {
                var i = Edge(from, to);
                if (!edges[i].Carries.Contains((what, document))) edges[i].Carries.Add((what, document));
            }
            void Starts(string from, string to, string by = null)
            {
                var i = Edge(from, to);
                edges[i] = (edges[i].From, edges[i].To, edges[i].Carries, true, by ?? edges[i].By);
            }

            foreach (var s in steps)
            {
                var t = s.Trigger;
                switch (t?.Kind)
                {
                    case WorkflowTriggerKind.Launch:
                        Starts(start, Node(s.Id));
                        break;
                    case WorkflowTriggerKind.Reply when wf.Step(t.FromStep) is { } source:
                        Starts(Node(source.Id), Node(s.Id), By(wf, s, round));
                        break;
                    case WorkflowTriggerKind.After:
                        foreach (var of in t.After.Where(id => wf.Step(id) != null)) Starts(Node(of), Node(s.Id));
                        break;
                }

                // I documenti che riceve, dal passo che li consegna: il nome breve.
                foreach (var (source, index) in Received(wf, s))
                    Carry(Node(source.Id), Node(s.Id), Text(WorkflowDocumentNames.Of(source.Outputs[index].Path, titleOf)), document: true);

                // I valori del giro che usa (ingressi, brief, compito): da chi avvia il workflow, o dal passo che li porta
                // con un pulsante o li calcola.
                var texts = s.Inputs.Values.Select(i => i.Text).Append(s.Brief).Append(s.Task).Where(x => x != null);
                foreach (var name in texts.SelectMany(x => WorkflowParser.Placeholder.Matches(x).Select(m => m.Groups[1].Value)).Distinct())
                {
                    var from = wf.Origins.TryGetValue(name, out var origin) && origin.Step != null && wf.Step(origin.Step) != null ? Node(origin.Step) : start;
                    if (from != Node(s.Id)) Carry(from, Node(s.Id), Text(name), document: false);
                }
            }

            var sb = new StringBuilder();
            AppendMapStyle(sb);
            sb.AppendLine();

            if (edges.Any(e => e.From == start))
                sb.AppendLine(StartBox(start));
            foreach (var s in steps) sb.AppendLine(StepBox(s, Node(s.Id), focus: s.Id == here, youAreHere: s.Id == here));
            sb.AppendLine();

            var hereNode = here == null || wf.Step(here) == null ? null : Node(here);
            foreach (var e in edges)
            {
                var touches = hereNode != null && (e.From == hereNode || e.To == hereNode);
                var arrow = MapArrow(touches, e.Starts);
                var lines = new List<string>();
                // Prima i documenti, poi le variabili: ognuno con il suo simbolo.
                foreach (var kind in e.Carries.GroupBy(c => c.Document).OrderByDescending(g => g.Key))
                    lines.Add(Carried(string.Join(", ", kind.Select(c => c.Name)), kind.Key));
                if (e.By != null) lines.Add(Small(e.By));
                sb.AppendLine($"{e.From} {arrow} {e.To}{(lines.Count == 0 ? "" : " : " + string.Join("\\n", lines))}");
            }

            sb.AppendLine();
            sb.AppendLine("legend right");
            if (hereNode != null) sb.AppendLine($"  <back:{Focus}>   </back> {Say("lo step su cui lavori, con ciò che riceve e consegna", "the step you work on, with what it receives and delivers")}");
            if (steps.Any(s => s.IsPerson) || edges.Any(e => e.From == start)) sb.AppendLine($"  <back:{Attention}>   </back> {Say("lo fa una persona", "done by a person")}");
            sb.AppendLine("  ──> " + Say("fa partire lo step; sulla freccia, che cosa gli passa", "starts the step; on the arrow, what it passes"));
            if (steps.Any(s => s.IsAgent)) sb.AppendLine("  " + Say("un clic sul nome di uno step ne apre il dettaglio: che cosa riceve e che cosa consegna", "a click on a step's name opens its details: what it receives and what it delivers"));
            if (steps.Any(s => s.IsProgram)) sb.AppendLine("  <&terminal> " + Say("programma del repository, eseguito da MDE", "repository program, run by MDE"));
            if (edges.Any(e => !e.Starts)) sb.AppendLine("  - - > " + Say("gli passa qualcosa senza farlo partire", "passes something without starting it"));
            AppendCarriedLegend(sb, edges.Any(e => e.Carries.Any(c => c.Document)), edges.SelectMany(e => e.Carries).Where(c => !c.Document).Select(c => c.Name), round);
            sb.AppendLine("endlegend");
            sb.AppendLine("@enduml");
            return sb.ToString().Replace("\r\n", "\n");
        }

        /// <summary>Il link che, nella pagina della mappa, apre un passo da vicino: <c>mdeview:step/&lt;passo&gt;</c>.</summary>
        public const string StepLink = "mdeview:step/";

        // I pezzi con cui si disegnano SIA la mappa SIA il dettaglio di uno step (22/12/2026): stessi riquadri, colori e
        // frecce, perché il dettaglio è la mappa vista da vicino. Una convenzione nuova si cambia qui, per tutti e due.

        private static void AppendMapStyle(StringBuilder sb)
        {
            sb.AppendLine("@startuml");
            sb.AppendLine("top to bottom direction");
            sb.AppendLine("!theme plain");
            sb.AppendLine($"skinparam ArrowColor {NeutralLine}");
            sb.AppendLine($"skinparam ArrowFontColor {NeutralLine}");
            sb.AppendLine("skinparam ArrowFontSize 11");
            sb.AppendLine("skinparam rectangle {");
            sb.AppendLine($"  BackgroundColor {Neutral}");
            sb.AppendLine($"  BorderColor {NeutralLine}");
            sb.AppendLine("  RoundCorner 10");
            sb.AppendLine($"  BackgroundColor<<{HereStereotype}>> {Focus}");
            sb.AppendLine($"  BorderColor<<{HereStereotype}>> {FocusLine}");
            sb.AppendLine($"  BorderThickness<<{HereStereotype}>> 2");
            sb.AppendLine($"  BackgroundColor<<person>> {Attention}");
            sb.AppendLine($"  BorderColor<<person>> {AttentionLine}");
            sb.AppendLine("  BorderStyle<<program>> dashed");
            sb.AppendLine("}");
            sb.AppendLine("hide stereotype");
            sb.AppendLine("skinparam HyperlinkUnderline false");
            sb.AppendLine("skinparam HyperlinkColor #202124");
        }

        private static string StartBox(string alias)
            => $"rectangle \"{Say("Avvio del workflow", "Workflow start")}\\n<size:11><&person> {Say("una persona", "a person")}</size>\" <<person>> as {alias}";

        /// <summary>
        /// Il riquadro di uno step. In evidenza l'agente (15/12/2026): è il nome con cui MarkAgent e le schede lo chiamano; il
        /// titolo sta sotto. Il nome apre il dettaglio (lo fa la pagina: interactive-svg.js); una persona non ha scheda.
        /// </summary>
        /// <param name="focus">Lo step in evidenza (blu).</param>
        /// <param name="youAreHere">Lo step su cui si lavora: «SEI QUI».</param>
        /// <param name="link">False per lo step di cui si guarda già il dettaglio.</param>
        /// <param name="more">Righe in più, già pronte per PlantUML.</param>
        private static string StepBox(WorkflowStep s, string alias, bool focus, bool youAreHere, bool link = true, string more = "")
        {
            var name = s.IsAgent && link ? $"<b>[[{StepLink}{s.Id} {LinkText(s.Agent)}]]</b>" : $"**{Text(s.IsAgent ? s.Agent : s.Label)}**";
            var rest = s.Kind switch
            {
                WorkflowStepKind.Person => $"{StepIdLine(s)}\\n<size:11><&person> {Text(s.Person)}</size>",
                WorkflowStepKind.Program => $"{StepIdLine(s)}{ProgramLine(s)}",
                WorkflowStepKind.Agent => $"{StepIdLine(s)}{TitleLine(s)}",
                _ => throw new InvalidOperationException($"step '{s.Id}': kind {s.Kind}"),
            };
            var mark = youAreHere ? $"\\n<size:11><color:{FocusLine}><b>{Say("SEI QUI", "YOU ARE HERE")}</b></color></size>" : "";
            var kind = focus ? $" <<{HereStereotype}>>" : s.IsPerson ? " <<person>>" : s.IsProgram ? " <<program>>" : "";
            return $"rectangle \"{name}{rest}{more}{mark}\"{kind} as {alias}";
        }

        /// <summary>Piena = fa partire lo step; tratteggiata = gli porta qualcosa senza farlo partire. Blu = tocca lo step in evidenza.</summary>
        private static string MapArrow(bool touches, bool starts)
            => touches ? (starts ? $"-[{FocusLine},bold]->" : $"-[{FocusLine},dashed]->") : starts ? "-->" : "..>";

        /// <summary>
        /// Che cosa passa su una freccia, con il simbolo di ciò che è (22/12/2026): un documento, che sta nel repository, o una
        /// variabile del workflow, che vive nel giro. Il viola è quello dei riquadri dei documenti.
        /// </summary>
        private static string Carried(string names, bool document)
        {
            var rows = Wrap(names).Split("\\n");
            rows[0] = (document ? DocumentIcon : VariableIcon) + " " + rows[0];
            return string.Join("\\n", document ? rows.Select(r => $"<color:{WrittenLine}>{r}</color>") : rows);
        }

        private const string DocumentIcon = "<&document>", VariableIcon = "<&tag>";

        /// <summary>
        /// I simboli di ciò che passa e, in un giro, il valore di ogni variabile (22/12/2026): nel disegno c'è solo il nome, il
        /// valore si legge qui, una volta sola e intero. Vale per tutti gli step, non solo per quello da avviare.
        /// </summary>
        private static void AppendCarriedLegend(StringBuilder sb, bool documents, IEnumerable<string> variables, Scheduler.RoundState round)
        {
            if (documents) sb.AppendLine($"  <color:{WrittenLine}>{DocumentIcon}</color> " + Say("documento, salvato nel repository", "document, saved in the repository"));
            var names = variables.Distinct().ToList();
            if (names.Count == 0) return;
            if (round == null) { sb.AppendLine($"  {VariableIcon} " + Say("variabile del workflow", "workflow variable")); return; }
            sb.AppendLine($"  {VariableIcon} " + Say("variabile del workflow, con il valore di questo giro:", "workflow variable, with its value in this round:"));
            var values = round.Variables;
            foreach (var name in names)
            {
                var rows = !values.TryGetValue(name, out var value) ? new List<string> { $"<i>{Say("non ancora disponibile", "not available yet")}</i>" }
                    : string.IsNullOrWhiteSpace(value) ? new List<string> { $"<i>{Say("vuota", "empty")}</i>" }
                    : Lines(Text(value), TextWidth).Select(Literal).ToList();
                sb.AppendLine($"      <b>{Literal(name)}</b> = {rows[0]}");
                foreach (var row in rows.Skip(1)) sb.AppendLine($"          {row}");
            }
        }

        /// <summary>
        /// Un valore scritto da una persona o da un agente, com'è: i segni che PlantUML leggerebbe come stile, a capo o tabella
        /// (<c>//</c> di un indirizzo, <c>\n</c> di un percorso Windows, <c>**</c>, <c>|</c>…) diventano il loro codice. Dopo una barra rovesciata va uno spazio di larghezza zero: <c>\t</c> sarebbe una tabulazione anche così.
        /// </summary>
        private static string Literal(string text)
            => string.Concat(text.Select(c => "\\/*_-~\"|<>[]{}%$!=#&".Contains(c) ? $"<U+{(int)c:X4}>" + (c == '\\' ? "<U+200B>" : "") : c.ToString()));

        /// <summary>Il pulsante o l'esito che fa partire lo step; null se non parte da una risposta.</summary>
        private static string By(WorkflowDescriptor wf, WorkflowStep s, Scheduler.RoundState round)
        {
            if (s.Trigger?.Kind != WorkflowTriggerKind.Reply || wf.Step(s.Trigger.FromStep) is not { } source) return null;
            var label = source.IsPerson
                ? source.Outcomes.FirstOrDefault(o => string.Equals(o.Id, s.Trigger.ReplyId, StringComparison.OrdinalIgnoreCase))?.Label
                : StepSheets.ButtonLabel(wf, source.Id, s.Trigger.ReplyId, round);
            return (source.IsPerson ? Say("esito", "outcome") : Say("pulsante", "button")) + $" «{Text(label ?? s.Trigger.ReplyId)}»";
        }

        /// <summary>Lo step parte quando finisce <paramref name="source"/>, o da una sua risposta.</summary>
        private static bool StartsAfter(WorkflowStep s, string source) => s.Trigger?.Kind switch
        {
            WorkflowTriggerKind.Reply => s.Trigger.FromStep == source,
            WorkflowTriggerKind.After => s.Trigger.After.Contains(source),
            _ => false,
        };

        private static string Small(string text) => Rows($"({text})", "<size:10><i>", "</i></size>", 32);

        /// <summary>
        /// Il dettaglio di uno step («Il passo in vista», D4): la mappa (<see cref="RenderMap"/>) vista da vicino, con gli
        /// stessi riquadri e le stesse frecce. Sopra da dove arriva ciò che riceve; al centro lo step; sotto i documenti che
        /// consegna, chi li approva e chi li usa. In più della mappa: il parametro in cui entra ogni cosa e, in un giro, il
        /// valore. La scheda è quella della posta (<see cref="StepSheets.Of"/>).
        /// </summary>
        /// <param name="pending">Le modifiche chieste e non ancora fatte fra questo passo e un vicino: frecce tratteggiate, «in attesa di».</param>
        /// <param name="here">Lo step su cui si lavora («SEI QUI»), che può non essere quello guardato; null = nessuno.</param>
        public static string RenderStep(WorkflowDescriptor wf, StepSheet sheet, IReadOnlyList<StepSheetPending> pending = null, Func<string, string> titleOf = null,
            string here = null, Scheduler.RoundState round = null)
        {
            if (wf == null) throw new ArgumentNullException(nameof(wf));
            if (sheet == null) throw new ArgumentNullException(nameof(sheet));
            var target = wf.Step(sheet.Step) ?? throw new InvalidOperationException($"step '{sheet.Step}' not in the workflow");
            const string step = "step", launch = "o_launch", fix = "o_fixed", you = "o_you";
            static string Short(string text, int max = 46)
            {
                var t = Text(text ?? "");
                return t.Length <= max ? t : t.Substring(0, max - 1).TrimEnd() + "…";
            }
            string Box(string id, string prefix) => StepBox(wf.Step(id) ?? throw new InvalidOperationException($"step '{id}' not in the workflow"), prefix + Id(id), focus: false, youAreHere: id == here);
            // Sulla freccia, come nella mappa, che cosa passa; sotto, in piccolo, il parametro in cui entra (se ha un altro nome) e il valore.
            static string Passes(string what, string param, string value = null, bool? document = null)
                => (document is { } d ? Carried(Text(what), d) : Wrap(Text(what))) + (value == null ? "" : $" = «{Short(value, 30)}»")
                   + (param == null || param == what ? "" : $"\\n<size:10>{Say("nel parametro", "in the parameter")} <b>{Text(param)}</b></size>");

            // Sopra: un riquadro per origine, e su ogni freccia ciò che ne arriva.
            var origins = new List<(string Node, string Declaration)>();
            var arrows = new Dictionary<string, List<string>>();
            void From(string node, string declaration, string line = null)
            {
                if (!arrows.TryGetValue(node, out var lines)) { origins.Add((node, declaration)); arrows[node] = lines = new List<string>(); }
                if (line != null && !lines.Contains(line)) lines.Add(line);
            }
            void FromStep(string id, string line = null) => From("o_" + Id(id), Box(id, "o_"), line);
            var written = $"rectangle \"{Say("Scritto nel workflow", "Written in the workflow")}\\n<size:11>{Say("uguale a ogni giro", "the same at every round")}</size>\" as {fix}";
            var owner = $"rectangle \"{Say("Chi risponde dell'agente", "The agent's owner")}\\n<size:11><&person> {Say("lo scrive avviando lo step", "writes it when starting the step")}</size>\" <<person>> as {you}";

            // Chi fa partire lo step viene per primo, anche se non gli porta niente.
            foreach (var n in sheet.From) FromStep(n.Step);
            if (sheet.From.Count == 0) From(launch, StartBox(launch));

            foreach (var i in sheet.Inputs)
            {
                if (i.Kind == "entry")
                    From(you, owner, Passes(i.Id, null, i.Value) + (i.Required ? "" : " " + Small(Say("facoltativo", "optional"))));
                else if (i.Kind == "files")
                {
                    foreach (var source in i.Sources)
                    {
                        var paths = i.Files.Where(f => f.Step == source.Step && f.Output == source.Input).Select(f => f.Path).ToList();
                        if (paths.Count == 0) paths = wf.Step(source.Step).Outputs.Where(o => o.Id == source.Input).Select(o => o.Path).ToList();
                        var names = paths.Select(x => WorkflowDocumentNames.Of(x, titleOf)).ToList();
                        FromStep(source.Step, Passes(names.Count > 0 ? string.Join(", ", names) : source.Input, i.Id, document: true));
                    }
                    if (i.Sources.Count == 0) From(fix, written, Passes(i.Id, null));
                }
                else if (i.Variables.Count == 0)
                    From(fix, written, Passes(i.Id, null, i.Value));
                else
                    foreach (var v in i.Variables)
                    {
                        var line = Passes(v.Name, i.Id, document: false);
                        if (v.Origin == "launch" || v.Step == null) From(launch, StartBox(launch), line); else FromStep(v.Step, line);
                    }
            }

            var sb = new StringBuilder();
            AppendMapStyle(sb);
            // Il colore dei documenti è quello del diagramma completo (Render): nella mappa i documenti sono solo nomi sulle frecce.
            // Un valore calcolato è una consegna anche lui: stesso colore. Rettangolo e non esagono: con una descrizione di più
            // righe le punte dell'esagono raddoppiavano la larghezza.
            sb.AppendLine("skinparam file {");
            sb.AppendLine($"  BackgroundColor {Written}");
            sb.AppendLine($"  BorderColor {WrittenLine}");
            sb.AppendLine("  FontSize 11");
            sb.AppendLine("}");
            sb.AppendLine("skinparam rectangle {");
            sb.AppendLine($"  BackgroundColor<<value>> {Written}");
            sb.AppendLine($"  BorderColor<<value>> {WrittenLine}");
            sb.AppendLine("  FontSize<<value>> 11");
            sb.AppendLine("}");
            sb.AppendLine();

            foreach (var (_, declaration) in origins) sb.AppendLine(declaration);
            var job = Short(sheet.Brief ?? sheet.Job, 150);
            sb.AppendLine(StepBox(target, step, focus: true, youAreHere: target.Id == here, link: false,
                more: string.Concat(Lines(job, 64).Select(l => $"\\n<size:10>{l}</size>"))));

            var approver = sheet.Approval == null ? null
                : sheet.Approval.People.Any(p => p.Me) ? Say("tu", "you") + (sheet.Approval.Role == null ? "" : $" ({Text(sheet.Approval.Role)})")
                : sheet.Approval.Role != null ? Text(sheet.Approval.Role)
                : Say("non si sa: nessuno risponde dell'agente", "unknown: nobody answers for the agent");
            for (var k = 0; k < sheet.Deliveries.Count; k++)
            {
                var d = sheet.Deliveries[k];
                sb.AppendLine($"file \"<color:{WrittenLine}>{DocumentIcon}</color> <b>{DocLink(d.Path, WorkflowDocumentNames.Of(d.Path, titleOf), false)}</b>\\n<size:10><font:monospaced>{Say("consegna", "delivery")}: {Text(d.Id)}</font></size>{Note(d.Note)}" +
                              (approver == null ? "" : $"\\n<size:10>{Say("approva", "approved by")}: {approver}</size>") + $"\" as d_{k}");
            }
            for (var k = 0; k < sheet.Values.Count; k++)
                sb.AppendLine($"rectangle \"{(sheet.Values[k].Variable == null ? "" : VariableIcon + " ")}<b>{Text(sheet.Values[k].Variable ?? sheet.Values[k].Id)}</b>\\n<size:10><font:monospaced>{Say("valore", "value")}: {Text(sheet.Values[k].Id)}</font></size>{Note(sheet.Values[k].Description)}\" <<value>> as v_{k}");

            // Sotto: chi usa ciò che lo step consegna, e chi parte da lui senza riceverne niente (come nella mappa).
            var receivers = sheet.Deliveries.SelectMany(d => d.UsedBy).Concat(sheet.Values.SelectMany(v => v.UsedBy)).Select(u => u.Step).ToHashSet();
            var followers = wf.Steps.Where(s => s.Id != null && !receivers.Contains(s.Id) && StartsAfter(s, target.Id)).ToList();
            var users = receivers.Concat(followers.Select(s => s.Id)).ToHashSet();
            foreach (var u in users) sb.AppendLine(Box(u, "u_"));
            sb.AppendLine();

            var anyDashed = false;
            string Arrow(bool touches, bool starts) { anyDashed |= !starts; return MapArrow(touches, starts); }
            foreach (var (node, _) in origins)
            {
                var starts = node == launch ? sheet.From.Count == 0 : sheet.From.Any(n => "o_" + Id(n.Step) == node);
                var lines = arrows[node].ToList();
                if (starts && By(wf, target, round) is { } by) lines.Add(Small(by));
                sb.AppendLine($"{node} {Arrow(true, starts)} {step}{(lines.Count == 0 ? "" : " : " + string.Join("\\n", lines))}");
            }
            // Il pulsante o l'esito si scrive una volta sola, sulla prima freccia che arriva a chi ne parte.
            var said = new HashSet<string>();
            void To(string node, string user, string what, bool touches)
            {
                var s = wf.Step(user);
                var starts = StartsAfter(s, target.Id);
                var lines = new List<string>();
                if (what != null) lines.Add(what);
                if (starts && By(wf, s, round) is { } by && said.Add(user)) lines.Add(Small(by));
                sb.AppendLine($"{node} {Arrow(touches, starts)} u_{Id(user)}{(lines.Count == 0 ? "" : " : " + string.Join("\\n", lines))}");
            }
            for (var k = 0; k < sheet.Deliveries.Count; k++)
            {
                sb.AppendLine($"{step} {MapArrow(true, true)} d_{k} : {ActionText(sheet.Deliveries[k].Action)}");
                foreach (var u in sheet.Deliveries[k].UsedBy)
                    To($"d_{k}", u.Step, u.Input == null ? null : $"<size:10>{Say("nel parametro", "in the parameter")} <b>{Text(u.Input)}</b></size>", false);
            }
            for (var k = 0; k < sheet.Values.Count; k++)
            {
                sb.AppendLine($"{step} {MapArrow(true, true)} v_{k} : {Say("calcola", "computes")}");
                foreach (var u in sheet.Values[k].UsedBy) To($"v_{k}", u.Step, null, false);
            }
            foreach (var s in followers) To(step, s.Id, null, true);

            // Le modifiche chieste: una freccia tratteggiata fra il vicino e il passo, con che cosa e chi deve farla.
            var asked = pending ?? Array.Empty<StepSheetPending>();
            var drawn = origins.Select(o => o.Node).Concat(users.Select(u => "u_" + Id(u))).ToHashSet();
            foreach (var p in asked)
            {
                var prefix = p.Incoming ? "o_" : "u_";
                var neighbour = prefix + Id(p.Other);
                // Chiesta per uno step che il workflow non ha (più): resta il nome con cui è stata chiesta.
                if (drawn.Add(neighbour)) sb.AppendLine(wf.Step(p.Other) != null ? Box(p.Other, prefix) : $"rectangle \"**{Text(p.OtherLabel)}**\" as {neighbour}");
                // Un colore per riga: un tag aperto su una riga e chiuso su un'altra resterebbe scritto nel disegno.
                var rows = Lines(Say("chiesto", "asked") + ": " + Short(p.What, 90), 40).Select(l => $"<color:{AttentionLine}>{l}</color>")
                    .Append($"<color:{AttentionLine}><i>{Say("in attesa di", "waiting for")} {Text(p.WaitingFor)}</i></color>");
                var label = string.Join("\\n", rows);
                sb.AppendLine(p.Incoming ? $"{neighbour} .[{AttentionLine},dashed].> {step} : {label}" : $"{step} .[{AttentionLine},dashed].> {neighbour} : {label}");
            }

            sb.AppendLine();
            sb.AppendLine("legend right");
            sb.AppendLine($"  <back:{Focus}>   </back> {Say("lo step che stai guardando", "the step you are looking at")}");
            if (arrows.ContainsKey(launch) || arrows.ContainsKey(you) || origins.Any(o => o.Declaration.Contains("<<person>>")) || users.Any(u => wf.Step(u).IsPerson))
                sb.AppendLine($"  <back:{Attention}>   </back> {Say("lo fa una persona", "done by a person")}");
            if (sheet.Deliveries.Count + sheet.Values.Count > 0)
                sb.AppendLine($"  <back:{Written}>   </back> " + (sheet.Values.Count == 0 ? Say("documento che lo step consegna", "document the step delivers")
                    : sheet.Deliveries.Count == 0 ? Say("valore che lo step calcola", "value the step computes")
                    : Say("documento o valore che lo step consegna", "document or value the step delivers")));
            sb.AppendLine("  ──> " + Say("fa partire lo step; sulla freccia, che cosa gli passa", "starts the step; on the arrow, what it passes"));
            if (anyDashed) sb.AppendLine("  - - > " + Say("gli passa qualcosa senza farlo partire", "passes something without starting it"));
            AppendCarriedLegend(sb, sheet.Deliveries.Count > 0 || sheet.Inputs.Any(i => i.Kind == "files" && i.Sources.Count > 0),
                sheet.Inputs.Where(i => i.Kind != "entry").SelectMany(i => i.Variables).Select(v => v.Name).Concat(sheet.Values.Where(v => v.Variable != null).Select(v => v.Variable)), round);
            if (asked.Count > 0) sb.AppendLine($"  <color:{AttentionLine}>- - ></color> " + Say("una modifica chiesta, non ancora fatta", "a change asked, not made yet"));
            sb.AppendLine("endlegend");
            sb.AppendLine("@enduml");
            return sb.ToString().Replace("\r\n", "\n");
        }

        /// <summary>
        /// Un testo spezzato fra le parole in righe di al più <paramref name="width"/> caratteri. Una parola più lunga di una
        /// riga (un percorso, un indirizzo) si spezza anche lei, se può dopo un separatore.
        /// </summary>
        private static IEnumerable<string> Lines(string text, int width)
        {
            var line = "";
            foreach (var word in (text ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries).SelectMany(w => Pieces(w, width)))
            {
                if (line.Length > 0 && line.Length + 1 + word.Length > width) { yield return line; line = word; }
                else line = line.Length == 0 ? word : line + " " + word;
            }
            if (line.Length > 0) yield return line;
        }

        private static IEnumerable<string> Pieces(string word, int width)
        {
            while (word.Length > width)
            {
                var at = word.LastIndexOfAny(new[] { '/', '\\', '-', '_', '.', ',', ';', '&', '?', '=' }, width - 1) + 1;
                if (at < width / 2) at = width;   // nessun separatore, o troppo presto: a misura
                if (char.IsHighSurrogate(word[at - 1])) at--;
                yield return word.Substring(0, at);
                word = word.Substring(at);
            }
            yield return word;
        }

        /// <summary>
        /// Che cosa fa la persona che risponde dell'agente sul passo: lo lancia o lo avvia, e ne approva le consegne se non le
        /// approva un altro ruolo (<c>approval.by</c>). Null = niente: l'omino non si disegna. Il passo di una persona è già
        /// la persona.
        /// </summary>
        private static string PersonVerbs(WorkflowStep s)
        {
            if (s.IsPerson) return null;
            var verbs = new List<string>();
            verbs.Add(Say("avvia", "starts"));
            if (s.Outputs.Count > 0 && s.ApprovalBy == null && s.RequiresApproval) verbs.Add(Say("approva", "approves"));
            return verbs.Count == 0 ? null : string.Join(Say(" e ", " and "), verbs);
        }

        /// <summary>
        /// Il riquadro delle persone di un passo, una riga ciascuna: chi lo lancia o lo avvia (e approva, se nessun altro), e chi
        /// approva con <c>approval.by</c>. Null = nessuna persona su questo passo (parte da solo e non consegna, o è di una persona).
        /// </summary>
        private static string PeopleLines(WorkflowStep s, string role)
        {
            var lines = new List<string>();
            var verbs = PersonVerbs(s);
            if (verbs != null) lines.Add($"<&person> {Text(role)} · <i>{verbs}</i>");
            if (s.ApprovalBy != null) lines.Add($"<&check> {Text(s.ApprovalBy)} · <i>{Say("approva", "approves")}</i>");
            return lines.Count == 0 ? null : string.Join("\\n", lines);
        }

        /// <summary>
        /// Un'etichetta di freccia lunga va a capo fra le parti separate da virgola, entro <paramref name="width"/> caratteri
        /// per riga: su una riga sola spingeva il disegno di lato.
        /// </summary>
        public static string Wrap(string text, int width = 32)
        {
            if (string.IsNullOrEmpty(text) || text.Length <= width) return text;
            var lines = new List<string>();
            var line = "";
            foreach (var part in text.Split(", "))
            {
                var next = line.Length == 0 ? part : line + ", " + part;
                if (line.Length > 0 && next.Length > width) { lines.Add(line + ","); line = part; }
                else line = next;
            }
            lines.Add(line);
            return string.Join("\\n", lines);
        }

        /// <summary>
        /// Il passo <paramref name="of"/> è finito e <paramref name="s"/> parte. Se <paramref name="s"/> ne riceve dei
        /// documenti, la freccia parte da ciascun documento (approvato); altrimenti dal passo.
        /// </summary>
        private static void Finished(WorkflowDescriptor wf, WorkflowStep s, string of, string target, StringBuilder sb, string brief)
        {
            var files = Received(wf, s).Where(r => r.Source.Id == of).ToList();
            if (files.Count == 0)
            {
                sb.AppendLine($"{Node(of)} --> {target} : {Done(wf, of)}{(brief == null ? "" : "\\n" + brief)}");
                return;
            }
            // Approvato solo il documento che si approva: quello di uno step programma o di una persona è pronto quando lo step è fatto.
            foreach (var (source, index) in files)
                sb.AppendLine($"{OutputNode(source.Id, index)} --> {target} : {(source.RequiresApproval ? Say("approvato", "approved") : Say("fatto", "done"))}{(brief == null ? "" : "\\n" + brief)}");
        }

        /// <summary>Le uscite di altri passi che il passo riceve con <c>from</c>, senza ripetizioni.</summary>
        private static List<(WorkflowStep Source, int Index)> Received(WorkflowDescriptor wf, WorkflowStep s)
        {
            var found = new List<(WorkflowStep, int)>();
            foreach (var reference in s.Inputs.Values.SelectMany(i => i.From))
            {
                var dot = reference.IndexOf('.');
                if (dot < 0) continue;
                var source = wf.Step(reference.Substring(0, dot));
                var index = source?.Outputs.FindIndex(o => o.Id == reference.Substring(dot + 1)) ?? -1;
                if (index >= 0 && !found.Contains((source, index))) found.Add((source, index));
            }
            return found;
        }

        /// <summary>
        /// Gli ingressi di testo dell'incarico, sulla freccia che fa partire il passo: il nome di quelli che vengono da una
        /// variabile del giro, il valore di quelli fissi. I documenti si vedono già come frecce dai file.
        /// </summary>
        private static string Assignment(WorkflowStep s)
        {
            var texts = s.Inputs.Where(i => i.Value.Text != null).ToList();
            if (texts.Count == 0) return null;
            var parts = texts.Select(i => WorkflowParser.Placeholder.Match(i.Value.Text) is { Success: true } m && m.Value == i.Value.Text.Trim()
                ? (m.Groups[1].Value == i.Key ? i.Key : $"{i.Key} = {m.Groups[1].Value}")
                : $"{i.Key} «{Short(i.Value.Text)}»");
            return Wrap((s.IsPerson ? Say("riceve ", "receives ") : Say("incarico: ", "assignment: ")) + string.Join(", ", parts));
        }

        private static string Say(string it, string en) => UiText.Say(it, en);

        private static string Label(string text) => text == null ? "" : " : " + text;

        private static bool IsJoin(WorkflowStep s) => s.Trigger?.Kind == WorkflowTriggerKind.After && s.Trigger.After.Count > 1;

        /// <summary>Quando è finito un passo: approvato se consegna documenti, fatto se è di una persona, finito se no.</summary>
        private static string Done(WorkflowDescriptor wf, string stepId)
        {
            var step = wf.Step(stepId);
            if (step == null) return Say("finito", "finished");
            if (!step.IsAgent) return Say("fatto", "done");
            return step.Outputs.Count > 0 ? Say("approvato", "approved") : Say("finito", "finished");
        }

        private static string ActionText(string action) => action switch
        {
            "updates" => Say("aggiorna", "updates"),
            "downloads" => Say("scarica", "downloads"),
            _ => Say("scrive", "writes"),
        };

        /// <summary>Il nome di un documento: dalla cartella del workflow se ci sta dentro, altrimenti dalla radice.</summary>
        /// <summary>
        /// Il link «solo suggerimento»: un documento che non si apre (una famiglia di file, uno non ancora scritto) mostra lo
        /// stesso il percorso passandoci sopra. La vista lo riconosce e non lo segue.
        /// </summary>
        public const string TipOnlyLink = "mdeview:tip";

        /// <summary>
        /// Un documento nel diagramma (21/12/2026): il nome breve, e il percorso vero nel suggerimento. Se si apre, il clic
        /// porta al documento; altrimenti il link è <see cref="TipOnlyLink"/>.
        /// </summary>
        private static string DocLink(string path, string name, bool opens)
        {
            var p = WorkflowDocumentNames.Normalize(path);
            var tip = LinkText(p).Replace("{", "(").Replace("}", ")");
            return $"[[{(opens ? LinkScheme + p : TipOnlyLink)}{{{tip}}} {LinkText(name)}]]";
        }

        /// <summary>Quanto può essere larga una riga di testo libero in un riquadro: oltre, va a capo.</summary>
        public const int TextWidth = 52;

        /// <summary>
        /// Un testo libero (nota, descrizione, titolo) in un riquadro: intero, a capo fra le parole. Su una riga sola una
        /// descrizione lunga allargava tutto il disegno (22/12/2026). Lo stile si apre e chiude a ogni riga: un tag a cavallo
        /// di due righe resterebbe scritto nel disegno.
        /// </summary>
        private static string Rows(string text, string open, string close, int width = TextWidth)
            => string.Join("\\n", Lines(Text(text), width).Select(l => open + l + close));

        private static string Note(string note) => string.IsNullOrWhiteSpace(note) ? "" : "\\n" + Rows(note, "<size:10><i>", "</i></size>");

        private static string Short(string s)
        {
            var t = Text(s).Trim();
            return t.Length <= 40 ? t : t.Substring(0, 39) + "…";
        }

        private static string Id(string id) => id.Replace('-', '_');
        private static string Node(string id) => "s_" + Id(id);

        /// <summary>
        /// L'id dello step sotto il titolo (15/12/2026): è il nome con cui lo citano il JSON (<c>after</c>, <c>from</c>) e
        /// MarkAgent; il titolo da solo non bastava a ritrovarlo.
        /// </summary>
        private static string StepIdLine(WorkflowStep s) => $"\\n<size:10><font:monospaced>step: {Text(s.Id)}</font></size>";

        /// <summary>Lo step programma: il programma, chi ne risponde e se gira isolato.</summary>
        private static string ProgramLine(WorkflowStep s)
        {
            var isolation = s.Sandbox switch
            {
                WorkflowSandbox.Strict => Say("isolato, senza rete", "isolated, no network"),
                WorkflowSandbox.Network => Say("isolato, con la rete", "isolated, with network"),
                WorkflowSandbox.Off => Say("non isolato", "not isolated"),
                _ => s.Sandbox,
            };
            return $"\\n<size:11><&terminal> <font:monospaced>{Text(s.Run)}</font></size>"
                 + (string.IsNullOrWhiteSpace(s.Owner) ? "" : $"\\n<size:11><&person> {Text(s.Owner)}</size>")
                 + $"\\n<size:10><i>{isolation}</i></size>";
        }

        /// <summary>Il titolo dello step sotto l'agente, con la sua didascalia; niente se lo step non ha un titolo (sarebbe l'id).</summary>
        private static string TitleLine(WorkflowStep s)
            => string.IsNullOrWhiteSpace(s.Title) ? "" : $"\\n<size:10><i>{Say("titolo:", "title:")}</i></size> {Rows(s.Title, "<size:11>", "</size>")}";

        /// <summary>L'id di un esito o di un pulsante, quando l'etichetta è diverso: <c>decidi.procedi</c> nel JSON.</summary>
        private static string IdLine(string label, string id)
            => label == null || id == null || label == id ? "" : $"\\n<size:10><font:monospaced>{Text(id)}</font></size>";

        /// <summary>Il nodo dell'avvio del workflow: uno solo, in cima.</summary>
        private const string StartNode = "w_start";

        /// <summary>Che cosa si scrive in una variabile iniziale, in parole.</summary>
        private static string TypeWord(string type) => type switch
        {
            "file" => Say("un documento", "a document"),
            "dir" => Say("una cartella", "a folder"),
            "files" => Say("più documenti", "several documents"),
            _ => Say("un testo", "a text"),
        };
        private static string Join(string id) => "j_" + Id(id);
        private static string Actor(string id) => "p_" + Id(id);
        private static string ReadNode(string id) => $"r_{Id(id)}";
        private static string OutputNode(string id, int i) => $"f_{Id(id)}_{i}";
        private static string Button(string from, string reply) => $"b_{Id(from)}_{Id(reply)}";
        private static string Outcome(string step, string outcome) => $"o_{Id(step)}_{Id(outcome)}";
        /// <summary>Un testo che apre un file del progetto, dentro un riquadro; senza percorso resta testo.</summary>
        private static string InlineLink(string path, string text) => string.IsNullOrWhiteSpace(path)
            ? Text(text) : $"[[{LinkScheme}{path.Replace('\\', '/').TrimStart('/')} {LinkText(text)}]]";

        /// <summary>Il testo di un link dentro un'etichetta (<c>[[url testo]]</c>): niente parentesi quadre, che lo chiuderebbero.</summary>
        private static string LinkText(string s) => Text(s).Replace("[", "(").Replace("]", ")");

        /// <summary>Un testo dentro le virgolette di PlantUML: le virgolette diventano apici, gli a capo spazi.</summary>
        private static string Text(string s) => (s ?? string.Empty).Replace('"', '\'').Replace("\r", " ").Replace("\n", " ");
    }
}
