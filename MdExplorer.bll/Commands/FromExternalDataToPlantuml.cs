using MdExplorer.Features.Diagrams.States.Verification;
using MdExplorer.Abstractions.Models;
using MdExplorer.Features.Configuration.Models;
using MdExplorer.Features.Interfaces;
using MdExplorer.Features.Utilities;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Web;
using MdExplorer.Features.Agents.Workflow;

namespace MdExplorer.Features.Commands
{
    /// <summary>
    /// Expands <c>```plantuml(@json, ./path/file.json)</c> blocks into a plain <c>```plantuml</c>
    /// block holding <c>@startjson</c> + the content of the external file, so that the whole
    /// existing PlantUML pipeline (SVG generation, hash cache, interactive highlight, export)
    /// takes it from there untouched. <c>@yaml</c> works the same way with @startyaml.
    ///
    /// Priority is BELOW FromPlantumlToSvg/FromPlantumlToPng (20) on purpose: their regex
    /// (```plantuml followed by anything up to the closing fence) would otherwise swallow the
    /// block and hand "(@json, ./path.json)" to PlantUML as if it were diagram source.
    ///
    /// The body of the block, when present, is injected as extra PlantUML directives
    /// (#highlight, &lt;style&gt;, ...) right before the data: the document keeps what
    /// *comments* the diagram, the file keeps the data.
    /// </summary>
    public class FromExternalDataToPlantuml : CommandBase, ICommand
    {
        protected readonly ILogger<FromExternalDataToPlantuml> _logger;

        private const int MaxExternalFileSizeBytes = 512_000; // 500 KB — same as the other include commands

        /// <summary>plantuml(@workflow, file.workflow.json): il workflow degli agenti come diagramma generato.</summary>
        private const string WorkflowDirective = "workflow";

        // Directive inside the parens → the PlantUML block that renders that kind of data.
        private static readonly Dictionary<string, (string Open, string Close)> DirectiveToBlock =
            new(StringComparer.OrdinalIgnoreCase)
            {
                ["json"] = ("@startjson", "@endjson"),
                ["yaml"] = ("@startyaml", "@endyaml"),
            };

        public bool Enabled { get; set; } = true;
        public int Priority { get; set; } = 14; // before FromHtmlCodeBlockToPreview (15) and, above all, before PlantUML (20)
        public string Name { get; set; } = "FromExternalDataToPlantuml";

        public override List<CompatibilityMode> SupportedModes => new List<CompatibilityMode>
        {
            CompatibilityMode.MdExplorer,
            CompatibilityMode.CommonMark,
            CompatibilityMode.GitHub
        };

        private readonly MdExplorer.Features.Agents.IOwnershipSource _ownership;

        /// <param name="ownership">Il documento delle responsabilità del progetto: i ruoli degli omini nel diagramma del workflow.</param>
        public FromExternalDataToPlantuml(ILogger<FromExternalDataToPlantuml> logger, MdExplorer.Features.Agents.IOwnershipSource ownership = null)
        {
            _logger = logger;
            _ownership = ownership;
        }

        public MatchCollection GetMatches(string markdown)
        {
            // ```plantuml(@json, ./file.json)  [optional body]  ```
            // The directive is captured loosely (@ + word) so that a wrong one gets a readable
            // message instead of falling through to PlantUML as diagram source.
            Regex rx = new Regex(@"```plantuml\(\s*@([A-Za-z]+)\s*,\s*([^)\r\n]+?)\s*\)[ \t]*\r?\n" + PlantumlFence.BodyEnd,
                                 RegexOptions.Compiled | RegexOptions.IgnoreCase);
            return rx.Matches(markdown);
        }

        public string TransformInNewMDFromMD(string markdown, RequestInfo requestInfo)
        {
            var matches = GetMatches(markdown);
            if (matches.Count == 0) return markdown;

            var regions = MarkdownCodeRegions.Of(markdown);
            var currentIncrement = 0;
            foreach (Match match in matches)
            {
                // The syntax shown as an example inside a ```` block (as the skill that documents
                // it does) is text: expanding it drew an error box, or a diagram, inside the example.
                if (regions.IsCode(match.Index))
                {
                    continue;
                }

                string replacement;
                try
                {
                    replacement = BuildPlantumlBlock(match, requestInfo);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "[FromExternalDataToPlantuml] Error expanding block: {Block}", match.Groups[0].Value);
                    replacement = ErrorBlock(match, $"errore inatteso: {ex.Message}");
                }

                (markdown, currentIncrement) = ManageReplaceOnMD(markdown, currentIncrement, match, replacement);
            }

            return markdown;
        }

        public string TransformAfterConversion(string html, RequestInfo requestInfo)
        {
            // Nothing to do: by this point the block is an ordinary PlantUML diagram,
            // already handled by the PlantUML commands.
            return html;
        }

        public string PrepareMetadataBasedOnMD(string markdown, RequestInfo requestInfo)
        {
            return markdown;
        }

        /// <summary>
        /// Turns one matched block into the ```plantuml block to put in its place, or into a
        /// visible error block. Never returns the original text unchanged: leaving it there
        /// would let the PlantUML command render "(@json, ...)" as if it were a diagram.
        /// </summary>
        private string BuildPlantumlBlock(Match match, RequestInfo requestInfo)
        {
            var directive = match.Groups[1].Value;
            var fileName = match.Groups[2].Value;
            var extraDirectives = match.Groups[3].Value;

            var isWorkflow = string.Equals(directive, WorkflowDirective, StringComparison.OrdinalIgnoreCase);
            var isSpecification = string.Equals(directive, SpecificationDiagram.Directive, StringComparison.OrdinalIgnoreCase);
            if (!isWorkflow && !isSpecification && !DirectiveToBlock.TryGetValue(directive, out _))
            {
                var supported = string.Join(", ", DirectiveToBlock.Keys.Append(WorkflowDirective).Append(SpecificationDiagram.Directive).Select(_ => "@" + _));
                return ErrorBlock(match, MdExplorer.Features.Services.UiText.Say($"direttiva @{directive} sconosciuta — quelle disponibili sono {supported}", $"unknown directive @{directive} — the available ones are {supported}"));
            }

            var fileContent = ReadExternalFile(fileName, requestInfo, out var absolutePath, out var readError);
            if (fileContent == null)
            {
                return ErrorBlock(match, readError);
            }

            if (isSpecification)
            {
                var found = SpecificationDiagram.In(fileContent, extraDirectives);
                return found.Error != null ? ErrorBlock(match, found.Error) : "\n\n```plantuml\n" + found.Code + "\n```\n\n";
            }

            // Tre backtick di fila chiuderebbero il blocco in anticipo (PlantumlFence): il diagramma uscirebbe troncato
            // senza spiegazioni. Un backtick singolo invece va bene (C4: prima bastava un backtick).
            if (ClosesTheFence(fileContent) || ClosesTheFence(extraDirectives))
            {
                return ErrorBlock(match, MdExplorer.Features.Services.UiText.Say(
                    "il contenuto ha tre backtick di fila (```), che chiuderebbero il blocco in anticipo — toglili dal file oppure incolla il diagramma a mano",
                    "the content has three backticks in a row (```), which would close the block early — remove them from the file or paste the diagram by hand"));
            }

            if (isWorkflow)
            {
                return BuildWorkflowBlock(match, fileContent, extraDirectives, requestInfo, absolutePath);
            }
            var block = DirectiveToBlock[directive];

            if (string.Equals(directive, "json", StringComparison.OrdinalIgnoreCase))
            {
                var jsonError = ValidateJson(fileContent);
                if (jsonError != null)
                {
                    return ErrorBlock(match, MdExplorer.Features.Services.UiText.Say($"il file non è JSON valido: {jsonError}", $"the file is not valid JSON: {jsonError}"));
                }
            }

            var sb = new StringBuilder();
            sb.Append("\n\n```plantuml\n");
            sb.Append(block.Open).Append('\n');

            // The body of the original block, when there is one, comments the diagram:
            // #highlight, <style>, title, ... They must come before the data.
            var trimmedDirectives = extraDirectives.Trim('\r', '\n', ' ', '\t');
            if (trimmedDirectives.Length > 0)
            {
                sb.Append(trimmedDirectives).Append('\n');
            }

            sb.Append(fileContent.TrimEnd('\r', '\n')).Append('\n');
            sb.Append(block.Close).Append('\n');
            sb.Append("```\n\n");

            _logger.LogInformation("[FromExternalDataToPlantuml] @{Directive} expanded from {Path}", directive, absolutePath);
            return sb.ToString();
        }

        /// <summary>
        /// <c>plantuml(@workflow, file.workflow.json)</c>: il workflow degli agenti diventa un diagramma generato. Un
        /// workflow con errori non si disegna: si mostrano gli errori, perché un diagramma di una regola sbagliata
        /// sembrerebbe giusto. Il corpo del blocco, se c'è, va dopo @startuml (un titolo, uno stile).
        /// </summary>
        private string BuildWorkflowBlock(Match match, string fileContent, string extraDirectives, RequestInfo requestInfo, string absolutePath)
        {
            var root = requestInfo?.CurrentRoot;
            if (string.IsNullOrWhiteSpace(root))
                return ErrorBlock(match, MdExplorer.Features.Services.UiText.Say("il workflow si disegna dentro un progetto: servono le schede degli agenti", "the workflow is drawn inside a project: it needs the agents' cards"));
            var parsed = WorkflowFile.ReadBound(root, fileContent);
            // The diagram is drawn from the workflow, from the agents' cards and from the responsibilities
            // document: a change to any of them must draw this document again (IncludedFilesRegistry). Noted
            // before the validity check, so that correcting a card redraws a diagram that showed the error.
            NoteWhatTheWorkflowIsDrawnFrom(parsed, root, requestInfo);
            if (!parsed.IsValid)
            {
                var errors = parsed.Issues.Where(i => i.Severity == WorkflowSeverity.Error).Select(i => "• " + i).ToList();
                return ErrorBlock(match, MdExplorer.Features.Services.UiText.Say($"il workflow ha {errors.Count} {(errors.Count == 1 ? "errore" : "errori")}, non lo disegno:\n", $"the workflow has {errors.Count} {(errors.Count == 1 ? "error" : "errors")}, I am not drawing it:\n") + string.Join("\n", errors));
            }

            var wf = parsed.Descriptor;
            // Senza documento delle responsabilità gli omini dicono «responsabile di» e l'agente: non si inventa un ruolo.
            var ownership = _ownership?.GetRoleRows(root);
            var diagram = WorkflowPlantuml.Render(wf,
                agent => wf.Cards.Agents.TryGetValue(agent, out var card) ? card.Path : null,
                produced => File.Exists(Path.Combine(root, produced.Replace('/', Path.DirectorySeparatorChar))),
                agent => MdExplorer.Features.Agents.AgentOwnerRule.RoleOf(ownership, agent),
                WorkflowDocumentNames.TitlesFrom(root));
            // Il workflow si disegna dall'alto in basso: una direzione scritta nel blocco si toglie, e il log lo dice.
            var trimmedDirectives = WorkflowPlantuml.WithoutDirection(extraDirectives, out var removed).Trim('\r', '\n', ' ', '\t');
            if (removed.Count > 0)
                _logger.LogInformation("[FromExternalDataToPlantuml] @workflow {Path}: tolto dal blocco «{Lines}», il workflow si disegna dall'alto in basso",
                    absolutePath, string.Join("», «", removed));
            if (trimmedDirectives.Length > 0)
                diagram = diagram.Replace("@startuml\n", "@startuml\n" + trimmedDirectives + "\n");
            if (ClosesTheFence(diagram))
                return ErrorBlock(match, MdExplorer.Features.Services.UiText.Say("il workflow ha tre backtick di fila (```), che chiuderebbero il blocco in anticipo: toglili dai titoli", "the workflow has three backticks in a row (```), which would close the block early: remove them from the titles"));

            _logger.LogInformation("[FromExternalDataToPlantuml] @workflow expanded from {Path}", absolutePath);
            return "\n\n```plantuml\n" + diagram + "```\n\n";
        }

        private void NoteWhatTheWorkflowIsDrawnFrom(WorkflowCheckResult parsed, string root, RequestInfo requestInfo)
        {
            var cards = parsed?.Descriptor?.Cards?.Agents;
            if (cards != null)
            {
                foreach (var card in cards.Values)
                {
                    if (string.IsNullOrWhiteSpace(card?.Path)) continue;
                    requestInfo.IncludedFiles.Add(Path.GetFullPath(Path.Combine(root, card.Path.Replace('/', Path.DirectorySeparatorChar))));
                }
            }
            // I documenti che gli step leggono: il loro titolo è il nome nel diagramma, e cambiandolo il diagramma si ridisegna.
            foreach (var read in parsed?.Descriptor?.Steps?.SelectMany(s => s.Reads) ?? Enumerable.Empty<WorkflowRead>())
            {
                if (string.IsNullOrWhiteSpace(read?.Path) || WorkflowPlantuml.IsSkill(read.Path)) continue;
                requestInfo.IncludedFiles.Add(Path.GetFullPath(Path.Combine(root, WorkflowDocumentNames.Normalize(read.Path).Replace('/', Path.DirectorySeparatorChar))));
            }
            var ownershipDoc = _ownership?.GetOwnershipDocFullPath(root);
            if (ownershipDoc != null) requestInfo.IncludedFiles.Add(ownershipDoc);
        }

        /// <summary>Tre backtick di fila: per <see cref="PlantumlFence"/> sono la chiusura.</summary>
        private static bool ClosesTheFence(string text) => text != null && text.Contains("```");

        /// <summary>
        /// A visible, self-explaining block: the author has to see WHY the diagram is not there.
        /// Blank lines around it so Markdig treats it as a raw HTML block.
        /// </summary>
        private static string ErrorBlock(Match match, string reason)
        {
            var declaration = $"plantuml(@{match.Groups[1].Value}, {match.Groups[2].Value})";
            // Inline style instead of a stylesheet of its own: only the border is coloured, so
            // the block stays readable in the light theme as well as in the dark one.
            return "\n\n<pre class=\"mde-plantuml-include-error\" " +
                   "style=\"border-left:4px solid #f44336;padding:8px 12px;white-space:pre-wrap;\">⚠️ " +
                   HttpUtility.HtmlEncode(declaration) + "\n" +
                   HttpUtility.HtmlEncode(reason) + "</pre>\n\n";
        }

        private static string ValidateJson(string content)
        {
            try
            {
                using var _ = JsonDocument.Parse(content, new JsonDocumentOptions
                {
                    CommentHandling = JsonCommentHandling.Skip,
                    AllowTrailingCommas = true
                });
                return null;
            }
            catch (JsonException ex)
            {
                return ex.Message;
            }
        }

        /// <summary>
        /// Path resolution and sandboxing live in <see cref="ExternalFileResolver"/>, shared with
        /// ```text(path) and ```html(path). Returns null and fills <paramref name="error"/> with
        /// the reason to show to the author.
        /// </summary>
        private string ReadExternalFile(string fileName, RequestInfo requestInfo, out string absoluteFilePath, out string error)
        {
            try
            {
                var content = ExternalFileResolver.ReadInsideProject(
                    fileName, requestInfo, MaxExternalFileSizeBytes, out absoluteFilePath, out error);

                if (content == null)
                {
                    _logger.LogWarning("[FromExternalDataToPlantuml] {Reason} ({FileName})", error, fileName);
                }

                return content;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[FromExternalDataToPlantuml] Error reading external file: {FileName}", fileName);
                absoluteFilePath = null;
                error = MdExplorer.Features.Services.UiText.Say($"errore leggendo il file: {ex.Message}", $"error reading the file: {ex.Message}");
                return null;
            }
        }
    }
}
