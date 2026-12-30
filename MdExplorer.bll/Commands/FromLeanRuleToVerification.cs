using MdExplorer.Abstractions.Models;
using MdExplorer.Features.Commands;
using MdExplorer.Features.Diagrams.States.Verification;
using MdExplorer.Features.Interfaces;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;

namespace MdExplorer.Features.Commands
{
    /// <summary>
    /// I blocchi <c>```lean-regola</c> di un documento di verifica diventano righe a due colonne con l'esito
    /// (<see cref="VerificationView"/>). Il diagramma si legge dal markdown, prima che un altro comando lo trasformi.
    /// </summary>
    public class FromLeanRuleToVerification : CommandBase, ICommand
    {
        private static readonly Regex Block = new(@"<pre(?:\s[^>]*)?><code\s+class=""language-" + VerificationDocument.Fence + @"""[^>]*>(?<text>[\s\S]*?)</code></pre>", RegexOptions.Compiled);

        public bool Enabled { get; set; } = true;
        public int Priority { get; set; } = 2;
        public string Name { get; set; } = nameof(FromLeanRuleToVerification);

        public MatchCollection GetMatches(string markdown) => Block.Matches(markdown);
        public string PrepareMetadataBasedOnMD(string markdown, RequestInfo requestInfo) => markdown;

        public virtual string TransformInNewMDFromMD(string markdown, RequestInfo requestInfo)
        {
            var document = VerificationDocument.Parse(markdown, VerificationDocument.Reader(requestInfo));
            requestInfo.Verification = document;
            // Gli esiti stanno in un file accanto: se arriva da un collega con git, la pagina si ridisegna.
            if (document.Sections.Count > 0) requestInfo.IncludedFiles.Add(VerificationRecord.PathFor(requestInfo.AbsolutePathFile));
            return markdown;
        }

        public virtual string TransformAfterConversion(string html, RequestInfo requestInfo)
        {
            if (requestInfo.Verification is not VerificationDocument document || document.Sections.Count == 0) return html;
            var view = new VerificationView(requestInfo.AbsolutePathFile, buttons: !requestInfo.ReadOnly && !requestInfo.StaticExport);
            var all = document.Sections.SelectMany(s => s.Blocks.Select(b => (Section: s, Block: b))).ToList();
            var next = 0;
            return Block.Replace(html, m =>
            {
                // Un documento incluso porta blocchi suoi: si riconosce dal testo, e resta un blocco di codice.
                var text = WebUtility.HtmlDecode(m.Groups["text"].Value).TrimEnd('\n');
                var at = all.FindIndex(next, x => x.Block.Written.TrimEnd('\n') == text);
                if (at < 0) return m.Value;
                next = at + 1;
                var (section, block) = all[at];
                return (section.Blocks[0] == block ? view.Bar(section) : "") + view.Row(section, block);
            });
        }
    }
}

namespace MdExplorer.Features.Commands.html
{
    public class FromLeanRuleToVerificationHtml : FromLeanRuleToVerification, ICommandHtml { }
}

namespace MdExplorer.Features.Commands.pdf
{
    /// <summary>In Word e PDF: una tabella per regola, con gli esiti di adesso.</summary>
    public class FromLeanRuleToVerificationPdf : FromLeanRuleToVerification, ICommandPdf
    {
        public override string TransformInNewMDFromMD(string markdown, RequestInfo requestInfo)
        {
            var document = VerificationDocument.Parse(markdown, VerificationDocument.Reader(requestInfo));
            if (document.Sections.Count == 0) return markdown;
            var view = new VerificationView(requestInfo.AbsolutePathFile, buttons: false);
            var lines = markdown.Replace("\r\n", "\n").Split('\n').ToList();
            foreach (var (section, block) in document.Sections.SelectMany(s => s.Blocks.Select(b => (s, b))).Reverse())
            {
                var count = block.Written.Split('\n').Length + 2;   // con le due righe del recinto
                lines.RemoveRange(block.Line - 1, System.Math.Min(count, lines.Count - block.Line + 1));
                lines.Insert(block.Line - 1, (section.Blocks[0] == block ? view.BarText(section) : "") + view.RowText(section, block));
            }
            return string.Join("\n", lines);
        }

        public override string TransformAfterConversion(string html, RequestInfo requestInfo) => html;
    }
}
