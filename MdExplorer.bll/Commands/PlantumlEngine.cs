using MdExplorer.Features.Yaml;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using YamlDotNet.RepresentationModel;

namespace MdExplorer.Features.Commands
{
    /// <summary>Il motore che disegna i diagrammi PlantUML di un documento.</summary>
    public enum PlantumlEngine
    {
        /// <summary><c>plantuml.jar</c>: il motore di partenza.</summary>
        Java,
        /// <summary>
        /// <c>plantuml-little</c>, il fork in Rust: Java controlla la sintassi, Rust disegna (sprint
        /// docs-internal/Sprints/2026-12-18-PlantUML-In-Rust.md, D6).
        /// </summary>
        Rust,
    }

    /// <summary>
    /// La scelta del motore, nel front matter del documento, sotto il ramo di MDE (D5):
    /// <code>
    /// mde:
    ///   render:
    ///     plantuml: rust      # java (di partenza) | rust
    /// </code>
    /// Si legge solo sotto <c>mde:</c>: è una chiave nuova, senza la forma al primo livello. Senza la chiave, Java.
    /// </summary>
    public static class PlantumlEngineChoice
    {
        public const string RenderKey = "render";
        public const string PlantumlKey = "plantuml";

        /// <summary>
        /// Il motore che chiede il documento, senza eccezioni: con un valore sbagliato Java, e l'errore da mostrare al
        /// posto di ogni diagramma del documento.
        /// </summary>
        public static (PlantumlEngine Engine, string Error) Read(string markdown)
        {
            try { return (Of(markdown), null); }
            catch (InvalidOperationException ex) { return (PlantumlEngine.Java, ex.Message); }
        }

        /// <summary>Il motore che chiede il documento.</summary>
        /// <exception cref="InvalidOperationException">Il valore non è <c>java</c> né <c>rust</c>.</exception>
        public static PlantumlEngine Of(string markdown)
        {
            var front = MdeFrontMatter.Read(markdown ?? string.Empty);
            if (!front.Present || front.Error != null) return PlantumlEngine.Java;
            if (front.NamespacedNode(RenderKey) is not YamlMappingNode render) return PlantumlEngine.Java;
            if (!render.Children.TryGetValue(new YamlScalarNode(PlantumlKey), out var node)) return PlantumlEngine.Java;
            var value = (node as YamlScalarNode)?.Value?.Trim();
            if (string.Equals(value, "java", StringComparison.OrdinalIgnoreCase)) return PlantumlEngine.Java;
            if (string.Equals(value, "rust", StringComparison.OrdinalIgnoreCase)) return PlantumlEngine.Rust;
            throw new InvalidOperationException(Services.UiText.Say(
                $"mde: render: plantuml: '{value}' non è un motore: i valori ammessi sono 'java' e 'rust'.",
                $"mde: render: plantuml: '{value}' is not an engine: the allowed values are 'java' and 'rust'."));
        }

        /// <summary>
        /// Il testo da cui si calcola il nome del disegno in <c>.md/</c>: lo stesso diagramma disegnato dai due motori
        /// sono due file diversi, così cambiare motore non mostra il disegno dell'altro.
        /// </summary>
        public static string CacheKey(string plantumlCode, PlantumlEngine engine)
            => engine == PlantumlEngine.Rust ? "plantuml-little\n" + plantumlCode : plantumlCode;

        /// <summary>Il valore della chiave per un motore: quello che si scrive nel documento e che la maschera mostra.</summary>
        public static string Name(PlantumlEngine engine) => engine == PlantumlEngine.Rust ? "rust" : "java";

        /// <summary>
        /// Il documento con la scelta del motore scritta: con Rust la chiave <c>mde: render: plantuml: rust</c>, con Java
        /// nessuna chiave (Java è il motore senza chiave), togliendo anche <c>render:</c> e <c>mde:</c> rimasti vuoti. Il
        /// resto del documento resta com'era, riga per riga. La chiede la persona dalla maschera «Impostazioni documento».
        /// </summary>
        /// <exception cref="InvalidOperationException">Metadati non leggibili, o <c>mde:</c>/<c>render:</c> non scritti una chiave per riga.</exception>
        public static string Write(string markdown, PlantumlEngine engine)
        {
            markdown ??= string.Empty;
            var bom = markdown.StartsWith('\uFEFF') ? "\uFEFF" : string.Empty;
            var nl = markdown.Contains("\r\n") ? "\r\n" : "\n";
            var front = MdeFrontMatter.Read(markdown);
            if (front.Error != null) throw new InvalidOperationException(front.Error);
            var lines = markdown.TrimStart('\uFEFF').Replace("\r\n", "\n").Split('\n').ToList();
            string Joined() => bom + string.Join(nl, lines);
            var value = Name(engine);

            if (!front.Present || front.Root == null)
            {
                if (engine == PlantumlEngine.Java) return markdown;
                if (!front.Present)
                {
                    lines.InsertRange(0, new[] { "---", "mde:", "  render:", "    plantuml: " + value, "---" });
                    return Joined();
                }
            }

            // Righe nel file da 0: il blocco inizia alla riga 1, e Mark.Line conta da 1 nel blocco.
            var close = front.BodyLine - 2;
            static int At(YamlNode key) => (int)key.Start.Line;
            int End(int start, int limit)
            {
                while (limit - 1 > start && string.IsNullOrWhiteSpace(lines[limit - 1])) limit--;
                return limit;
            }
            static (YamlScalarNode Key, YamlNode Value) Entry(YamlMappingNode map, string name)
                => map?.Children.Where(c => (c.Key as YamlScalarNode)?.Value == name)
                       .Select(c => ((YamlScalarNode)c.Key, c.Value)).FirstOrDefault() ?? default;
            static int NextSibling(YamlMappingNode map, YamlScalarNode key, int otherwise)
            {
                var after = map.Children.Keys.Select(k => (int)k.Start.Line).Where(l => l > (int)key.Start.Line).ToList();
                return after.Count > 0 ? after.Min() : otherwise;
            }
            static YamlMappingNode Block(YamlNode node, string name)
            {
                if (node is YamlMappingNode m && m.Style != YamlDotNet.Core.Events.MappingStyle.Flow) return m;
                throw new InvalidOperationException(Services.UiText.Say(
                    $"La chiave '{name}:' dei metadati non è scritta con una chiave per riga: riscrivila così e riprova.",
                    $"The '{name}:' key of the front matter is not written with one key per line: rewrite it that way and try again."));
            }
            string Indent(YamlMappingNode map, int parentColumn)
                => new string(' ', map != null && map.Children.Count > 0 ? (int)map.Children.Keys.Min(k => k.Start.Column) - 1 : parentColumn + 2);

            var root = front.Root;
            var (mdeKey, mdeValue) = Entry(root, MdeFrontMatter.Namespace);
            if (mdeKey == null)
            {
                if (engine == PlantumlEngine.Java) return markdown;
                lines.InsertRange(End(0, close), new[] { "mde:", "  render:", "    plantuml: " + value });
                return Joined();
            }
            // «mde:» vuoto è uno scalare nullo: si tratta come un ramo senza chiavi.
            var mde = mdeValue is YamlScalarNode { Value: null or "" } ? null : Block(mdeValue, MdeFrontMatter.Namespace);
            var mdeColumn = (int)mdeKey.Start.Column - 1;
            var mdeEnd = End(At(mdeKey), NextSibling(root, mdeKey, close));

            var (renderKey, renderValue) = Entry(mde, RenderKey);
            if (renderKey == null)
            {
                if (engine == PlantumlEngine.Java) return markdown;
                var indent = Indent(mde, mdeColumn);
                // Il passo del rientro è quello del documento: render: sta sotto mde: come le altre chiavi.
                var step = new string(' ', Math.Max(2, indent.Length - mdeColumn));
                lines.InsertRange(mdeEnd, new[] { indent + RenderKey + ":", indent + step + PlantumlKey + ": " + value });
                return Joined();
            }
            var render = renderValue is YamlScalarNode { Value: null or "" } ? null : Block(renderValue, RenderKey);
            var renderColumn = (int)renderKey.Start.Column - 1;
            var renderEnd = End(At(renderKey), NextSibling(mde, renderKey, mdeEnd));

            var (plantumlKey, _) = Entry(render, PlantumlKey);
            if (engine == PlantumlEngine.Rust)
            {
                var indent = Indent(render, renderColumn);
                if (plantumlKey == null) lines.Insert(renderEnd, indent + PlantumlKey + ": " + value);
                else
                {
                    var start = At(plantumlKey);
                    lines.RemoveRange(start, End(start, NextSibling(render, plantumlKey, renderEnd)) - start);
                    lines.Insert(start, new string(' ', (int)plantumlKey.Start.Column - 1) + PlantumlKey + ": " + value);
                }
                return Joined();
            }

            if (plantumlKey == null) return markdown;
            // Si toglie il ramo più alto che resterebbe vuoto: la chiave, render: o mde:.
            var (from, to) = render.Children.Count > 1
                ? (At(plantumlKey), End(At(plantumlKey), NextSibling(render, plantumlKey, renderEnd)))
                : mde.Children.Count > 1 ? (At(renderKey), renderEnd) : (At(mdeKey), mdeEnd);
            lines.RemoveRange(from, to - from);
            return Joined();
        }

        /// <summary>Dove sta il binario Rust: <c>Binaries/plantuml-rs/&lt;sistema&gt;/plantuml-little[.exe]</c>.</summary>
        public static string RustBinaryPath(string baseDirectory)
        {
            var arch = RuntimeInformation.OSArchitecture == Architecture.Arm64 ? "arm64" : "x64";
            var (os, exe) = OperatingSystem.IsWindows() ? ("win", "plantuml-little.exe")
                : OperatingSystem.IsMacOS() ? ("osx", "plantuml-little")
                : ("linux", "plantuml-little");
            return Path.Combine(baseDirectory, "Binaries", "plantuml-rs", $"{os}-{arch}", exe);
        }
    }
}
