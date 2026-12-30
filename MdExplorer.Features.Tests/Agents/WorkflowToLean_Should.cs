using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using MdExplorer.Features.Agents.Workflow;
using MdExplorer.Features.Agents.Workflow.Lean;
using MdExplorer.Features.Agents.Workflow.Scheduler;
using MdExplorer.Features.Yaml.Models;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MdExplorer.Features.Tests.Agents
{
    /// <summary>
    /// La libreria Lean dei workflow. I test che la eseguono vogliono Lean: il percorso di <c>lean</c> nella variabile
    /// d'ambiente <c>MDE_TEST_LEAN</c>; senza, risultano «non eseguiti», non passati.
    /// </summary>
    [TestClass]
    public class WorkflowToLean_Should
    {
        [TestMethod]
        public void Write_every_step_with_what_starts_it_and_what_it_needs()
        {
            var text = WorkflowToLean.Definition(GaraDiProva.Bound(), "gara");
            StringAssert.Contains(text, @"{ id := ""ricerca"", kind := .agent, trigger := .launch, needs := [], buttons := [""avvia-giro""], optional := false }");
            StringAssert.Contains(text, @"trigger := .button ""ricerca"" ""avvia-giro""");
            StringAssert.Contains(text, @"(""codice"", .pressed ""ricerca"" ""avvia-giro"")");
            StringAssert.Contains(text, @"trigger := .afterAll [""tecnica"", ""contratto"", ""delivery""]");
            StringAssert.Contains(text, @"(""schede"", .files [""tecnica"", ""contratto"", ""delivery""])");
            StringAssert.Contains(text, @"buttons := [""partecipa"", ""rinuncia""]");
        }

        [TestMethod]
        public void Keep_a_name_inside_its_quotes()
        {
            Assert.AreEqual("\"a\\\" \\\\ \\u000a#eval\"", WorkflowToLean.Text("a\" \\ \n#eval"));
            Assert.ThrowsExactly<ArgumentException>(() => WorkflowToLean.Definition(GaraDiProva.Bound(), "x := []\n#eval"));
        }

        [TestMethod]
        public void Find_nothing_wrong_in_the_tender()
            => CollectionAssert.AreEqual(Array.Empty<string>(), RunLean(new[] { GaraDiProva.Bound() })[0]);

        [TestMethod]
        public void Prove_the_rules_of_a_process()
        {
            var lean = WorkflowToLean.Library() + "\nopen MdeWorkflow\n" + WorkflowToLean.Definition(GaraDiProva.Bound(), "gara") + @"
theorem a_posto : sound gara = true := by native_decide
theorem decide_dopo_le_schede : (onlyAfter gara ""decisione"" ""tecnica"" && onlyAfter gara ""decisione"" ""contratto"") = true := by native_decide
theorem niente_senza_il_pulsante : onlyAfterButton gara ""sintesi"" ""ricerca"" ""avvia-giro"" = true := by native_decide
theorem non_vale_al_contrario : onlyAfter gara ""tecnica"" ""contratto"" = false := by native_decide
theorem si_arriva_alla_decisione : alwaysReaches gara [""decisione""] = true := by native_decide
";
            Execute(lean);
        }

        /// <summary>
        /// Il confronto che conta: su workflow a caso, la libreria dice le stesse cose dello schedulatore vero, che qui si fa
        /// girare in TUTTI gli ordini possibili.
        /// </summary>
        [TestMethod]
        public void Agree_with_the_real_scheduler_on_random_workflows()
        {
            var random = new Random(20261229);
            var workflows = Enumerable.Range(0, 400).Select(_ => RandomWorkflow(random)).ToList();
            var lean = RunLean(workflows);
            var kinds = new Dictionary<string, int>();
            for (var i = 0; i < workflows.Count; i++)
            {
                var expected = WithScheduler(workflows[i]);
                var actual = lean[i].Select(l => string.Join(" ", l.Split('\t').Take(2))).Distinct().OrderBy(x => x, StringComparer.Ordinal).ToList();
                Assert.AreEqual(string.Join("; ", expected), string.Join("; ", actual), $"workflow {i}:\n{WorkflowToLean.Definition(workflows[i], "w")}");
                foreach (var kind in expected.Select(e => e.Split(' ')[0]).DefaultIfEmpty("ok").Distinct()) kinds[kind] = kinds.GetValueOrDefault(kind) + 1;
            }
            Console.WriteLine(string.Join(", ", kinds.OrderBy(k => k.Key).Select(k => $"{k.Key}: {k.Value}")));
            foreach (var kind in new[] { "ok", "stuck", "never", "early" })
                Assert.IsTrue(kinds.GetValueOrDefault(kind) >= 10, $"i casi a caso devono comprendere anche «{kind}»: {kinds.GetValueOrDefault(kind)}");
        }

        /// <summary>Da due a sei step: agenti (anche facoltativi, con pulsanti, con un valore calcolato), persone, programmi.</summary>
        private static WorkflowDescriptor RandomWorkflow(Random random)
        {
            var wf = new WorkflowDescriptor { Version = 4, Title = "a caso", Cards = new WorkflowCardSet() };
            var count = random.Next(2, 7);
            for (var i = 0; i < count; i++)
            {
                var step = new WorkflowStep { Id = "s" + i };
                var kind = i == 0 ? 0 : random.Next(10);
                if (kind < 6) { step.Agent = "a" + i; step.Skill = step.Agent; step.Optional = i > 0 && random.Next(4) == 0; }
                else if (kind < 9) { step.Person = "Ruolo"; step.Task = "decidi"; foreach (var o in new[] { "si", "no" }) step.Outcomes.Add(new WorkflowOutcome { Id = o, Label = o }); }
                else { step.Run = "tools/x.sh"; step.Owner = "Ruolo"; }
                step.Outputs.Add(new WorkflowOutput { Id = "out", Path = $"out/{step.Id}.md" });
                step.Produces.Add($"out/{step.Id}.md");

                var before = wf.Steps.ToList();
                step.Trigger = new WorkflowTrigger { Kind = WorkflowTriggerKind.Launch };
                var with = before.Where(s => !s.IsProgram).ToList();
                if (i > 0 && random.Next(3) == 0 && with.Count > 0)
                    step.Trigger = new WorkflowTrigger { Kind = WorkflowTriggerKind.Reply, FromStep = with[random.Next(with.Count)].Id, ReplyId = random.Next(2) == 0 ? "si" : "no" };
                else if (i > 0)
                {
                    step.Trigger = new WorkflowTrigger { Kind = WorkflowTriggerKind.After, Wait = random.Next(2) == 0 ? WorkflowWait.All : WorkflowWait.Any };
                    step.Trigger.After.AddRange(before.OrderBy(_ => random.Next()).Take(random.Next(1, 3)).Select(s => s.Id));
                }
                if (i > 0 && !step.IsProgram && random.Next(2) == 0)
                {
                    var input = new WorkflowInput();
                    input.From.AddRange(before.OrderBy(_ => random.Next()).Take(random.Next(1, 3)).Select(s => s.Id + ".out"));
                    step.Inputs["file"] = input;
                }
                // Una variabile di un pulsante, o calcolata, di uno step qualunque prima di lui.
                if (i > 0 && random.Next(3) == 0)
                {
                    var from = before[random.Next(before.Count)];
                    var origin = from.IsProgram ? null
                        : from.IsAgent && random.Next(2) == 0 ? new WorkflowVariableOrigin { Kind = WorkflowVariableOriginKind.Step, Step = from.Id }
                        : new WorkflowVariableOrigin { Kind = WorkflowVariableOriginKind.Button, Step = from.Id, Button = random.Next(2) == 0 ? "si" : "no" };
                    if (origin != null)
                    {
                        var name = "v" + i;
                        wf.Variables[name] = name;
                        wf.Origins[name] = origin;
                        from.Outcomes.FirstOrDefault(o => o.Id == origin.Button)?.Values.Add(name);
                        if (step.IsProgram) step.Args.Add("{" + name + "}");
                        else if (step.IsPerson) step.Task = "decidi {" + name + "}";
                        else step.Brief = "fai {" + name + "}";
                    }
                }
                wf.Steps.Add(step);
                if (step.IsAgent)
                    wf.Cards.Agents[step.Agent] = new WorkflowCard
                    {
                        Path = step.Agent, Prompt = "p",
                        Skills = { new AgentCardSkill { Id = step.Skill, Description = "d", Inputs = step.Inputs.Keys.Select(k => new AgentCardInput { Id = k, Description = k }).ToList() } },
                    };
            }
            return wf;
        }

        /// <summary>Lo schedulatore vero, in tutti gli ordini: chi resta fermo, chi non parte mai, chi è chiamato troppo presto.</summary>
        private static List<string> WithScheduler(WorkflowDescriptor wf)
        {
            var buttons = wf.Steps.Where(s => s.IsAgent).ToDictionary(s => s.Id, s => wf.Steps
                .Where(x => x.Trigger.Kind == WorkflowTriggerKind.Reply && x.Trigger.FromStep == s.Id).Select(x => x.Trigger.ReplyId).Distinct().ToList());
            Dictionary<string, string> Carried(string step, string button) => wf.Origins
                .Where(o => o.Value.Kind == WorkflowVariableOriginKind.Button && o.Value.Step == step && o.Value.Button == button).ToDictionary(o => o.Key, _ => "x");

            var seen = new HashSet<string>();
            var stack = new Stack<List<string>>();
            stack.Push(new List<string>());
            HashSet<string> stuck = new(), early = new(), passed = new();
            while (stack.Count > 0)
            {
                var facts = stack.Pop();
                if (!seen.Add(string.Join("|", facts.OrderBy(f => f, StringComparer.Ordinal)))) continue;
                void Next(string fact) => stack.Push(facts.Append(fact).ToList());

                var round = new RoundState { Header = new RoundHeader { Id = "g", Values = new Dictionary<string, string>() } };
                var time = 0;
                foreach (var fact in facts)
                {
                    var p = fact.Split(' ');
                    var step = wf.Step(p[0]);
                    if (!round.Steps.TryGetValue(step.Id, out var record)) round.Steps[step.Id] = record = new StepRecord { Step = step.Id, Agent = step.Agent };
                    void Add(string type, Dictionary<string, string> values = null, string reply = null) => record.Events.Add(new RoundEvent
                        { Type = type, At = DateTime.UnixEpoch.AddMinutes(++time), Round = 1, Attempt = 1, Values = values, Reply = reply, Files = type is RoundEventType.Delivered or RoundEventType.Done ? step.Produces.ToList() : null });
                    if (p[1] == "salta") Add(RoundEventType.Declined);
                    else if (p[1] == "premi") Add(RoundEventType.Replied, Carried(step.Id, p[2]), p[2]);
                    else if (step.IsAgent)
                    {
                        Add(RoundEventType.Delivered, wf.Origins.Where(o => o.Value.Kind == WorkflowVariableOriginKind.Step && o.Value.Step == step.Id).ToDictionary(o => o.Key, _ => "x"));
                        Add(RoundEventType.Approved);
                    }
                    else
                    {
                        if (step.IsPerson) Add(RoundEventType.Replied, Carried(step.Id, p[2]), p[2]);
                        Add(RoundEventType.Done);
                    }
                }
                foreach (var f in facts.Where(f => !f.Contains(" premi "))) passed.Add(f.Split(' ')[0]);

                var actions = WorkflowScheduler.Decide(wf, round, (WorkflowStep _) => true);
                foreach (var a in actions.Where(a => a.Kind != SchedulerActionKind.Blocked))
                {
                    if (a.Step.IsPerson) foreach (var o in a.Step.Outcomes) Next($"{a.Step.Id} fatto {o.Id}");
                    else Next($"{a.Step.Id} fatto");
                    if (a.Step.Optional) Next($"{a.Step.Id} salta");
                }
                var undecided = false;
                foreach (var (step, replies) in buttons.Where(b => b.Value.Count > 0 && facts.Contains(b.Key + " fatto")))
                {
                    if (!facts.Any(f => f.StartsWith(step + " premi "))) undecided = true;
                    foreach (var reply in replies.Where(r => !facts.Contains($"{step} premi {r}"))) Next($"{step} premi {reply}");
                }
                var blocked = actions.Where(a => a.Kind == SchedulerActionKind.Blocked).Select(a => a.Step.Id).ToList();
                foreach (var id in blocked) early.Add(id);
                if (!undecided && blocked.Count == actions.Count) foreach (var id in blocked) stuck.Add(id);
            }
            return stuck.Select(s => "stuck " + s)
                .Concat(wf.Steps.Where(s => !passed.Contains(s.Id) && !stuck.Contains(s.Id)).Select(s => "never " + s.Id))
                .Concat(early.Where(s => !stuck.Contains(s) && passed.Contains(s)).Select(s => "early " + s))
                .OrderBy(x => x, StringComparer.Ordinal).ToList();
        }

        /// <summary>Le righe del risultato di ogni workflow, con un solo avvio di Lean.</summary>
        private static List<List<string>> RunLean(IReadOnlyList<WorkflowDescriptor> workflows)
        {
            var text = new StringBuilder(WorkflowToLean.Library()).Append("\nopen MdeWorkflow\n");
            for (var i = 0; i < workflows.Count; i++) text.Append(WorkflowToLean.Definition(workflows[i], "w" + i)).Append($"#eval report w{i}\n");
            var results = new List<List<string>> { new() };
            foreach (var line in Execute(text.ToString()).Split('\n').Select(l => l.TrimEnd('\r')).Where(l => l.Length > 0))
                if (line == "end") results.Add(new List<string>());
                else results[^1].Add(line);
            Assert.AreEqual(workflows.Count + 1, results.Count, "un risultato per workflow");
            return results;
        }

        private static string Execute(string text)
        {
            var lean = Environment.GetEnvironmentVariable("MDE_TEST_LEAN");
            if (string.IsNullOrWhiteSpace(lean)) Assert.Inconclusive("MDE_TEST_LEAN non indica dove sta lean: test non eseguito.");
            var file = Path.Combine(Path.GetTempPath(), "mde-lean-" + Guid.NewGuid().ToString("N") + ".lean");
            File.WriteAllText(file, text, new UTF8Encoding(false));
            try
            {
                using var p = Process.Start(new ProcessStartInfo(lean, new[] { file }) { RedirectStandardOutput = true, StandardOutputEncoding = Encoding.UTF8, UseShellExecute = false });
                var output = p.StandardOutput.ReadToEnd();
                p.WaitForExit();
                Assert.AreEqual(0, p.ExitCode, output);
                return output;
            }
            finally { File.Delete(file); }
        }
    }
}
