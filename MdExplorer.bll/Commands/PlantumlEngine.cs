using MdExplorer.Features.Yaml;
using System;
using System.IO;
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
