using System;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Text.RegularExpressions;
using MdExplorer.Features.Agents.Workflow.Lean;

namespace MdExplorer.Features.Diagrams.States
{
    /// <summary>
    /// Scrive il processo come lo vuole la libreria <c>MdeProcess.lean</c>. Qui si traduce soltanto: che cosa vuol dire «si
    /// blocca» lo sa la libreria.
    /// </summary>
    public static class ProcessToLean
    {
        public static string Library()
        {
            const string name = "MdExplorer.Features.Diagrams.States.MdeProcess.lean";
            using var stream = typeof(ProcessToLean).Assembly.GetManifestResourceStream(name) ?? throw new InvalidOperationException($"embedded resource '{name}' is missing.");
            using var reader = new StreamReader(stream, Encoding.UTF8);
            return reader.ReadToEnd();
        }

        public static string Program(ProcessModel model) => Library() + "\nopen MdeProcess\n\n" + Definition(model, "process") + "\n#eval report process\n";

        public static string Definition(ProcessModel model, string name)
        {
            if (!Regex.IsMatch(name ?? "", @"\A[A-Za-z][A-Za-z0-9_]*\z")) throw new ArgumentException($"'{name}' is not a Lean name.", nameof(name));
            var arrows = model.Transitions.Select((t, i) =>
                $"  {{ id := {i}, decl := {t.Declaration}, source := {Text(t.From)}, target := {Text(t.To)}, event := {Text(t.Event)}, guard := {Guard(model, t.Guard)}, actor := {Text(t.Actor)}, depth := {t.Depth} }}");
            return $"def {name} : Process := {{\n  start := {Text(model.Start)}, final := {Text(model.End)},\n  states := [{string.Join(", ", model.States.Select(s => Text(s.Id)))}],\n" +
                   $"  points := [{string.Join(", ", model.States.Where(s => s.IsPoint).Select(s => Text(s.Id)))}],\n" +
                   $"  arrows := [\n{string.Join(",\n", arrows)}] }}\n";
        }

        private static string Guard(ProcessModel model, GuardNode guard) => guard switch
        {
            null => ".always",
            NumberGuard n => $"(.number {Text(n.Variable)} .{Operator(n.Operator)} ({Whole(n.Value, model.Decimals[n.Variable])}))",
            WordGuard w => $"(.word {Text(w.Variable)} {Text(w.Value)})",
            FlagGuard f => $"(.flag {Text(f.Variable)})",
            NotGuard n => $"(.no {Guard(model, n.Inner)})",
            AndGuard a => $"(.both {Guard(model, a.Left)} {Guard(model, a.Right)})",
            OrGuard o => $"(.either {Guard(model, o.Left)} {Guard(model, o.Right)})",
            _ => throw new InvalidOperationException(guard.GetType().Name),
        };

        private static string Operator(GuardOperator op) => op switch
        {
            GuardOperator.Less => "lt", GuardOperator.LessOrEqual => "le", GuardOperator.Equal => "eq",
            GuardOperator.NotEqual => "ne", GuardOperator.GreaterOrEqual => "ge", GuardOperator.Greater => "gt",
            _ => throw new InvalidOperationException(op.ToString()),
        };

        /// <summary>10,5 con una cifra decimale = 105: in Lean i confronti sono fra interi.</summary>
        private static BigInteger Whole(decimal value, int decimals)
        {
            var bits = decimal.GetBits(value);
            var digits = new BigInteger(new decimal(bits[0], bits[1], bits[2], false, 0)) * BigInteger.Pow(10, decimals);
            return (value < 0 ? -1 : 1) * digits / BigInteger.Pow(10, (bits[3] >> 16) & 0xFF);
        }

        private static string Text(string value) => WorkflowToLean.Text(value);
    }
}
