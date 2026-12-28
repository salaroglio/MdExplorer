using Ad.Tools.Dal.Abstractions.Interfaces;
using DocumentFormat.OpenXml.Presentation;
using Markdig;
using MdExplorer.Abstractions.DB;
using MdExplorer.Abstractions.Models;
using MdExplorer.Features.Utilities;
using Microsoft.Extensions.Logging;
using NHibernate;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Xml;


namespace MdExplorer.Features.Commands
{
    /// <summary>
    /// It manage SVG generation, and add to links in plantuml the SignalR connectionId
    /// </summary>
    public class FromPlantumlToSvg : ICommand, IDisposable
    {
        protected readonly string _serverAddress;
        protected readonly ILogger<FromPlantumlToSvg> _logger;
        protected readonly IUserSettingsDB _session;
        protected readonly PlantumlServer _plantumlServer;
        protected readonly IHelper _helper;

        public bool Enabled { get; set; } = true;
        public int Priority { get; set; } = 20;
        public string Name { get; set; } = "FromPlantumlToSvg";

        /// <summary>
        /// PlantUML diagrams are not supported on GitHub
        /// </summary>
        public virtual List<Configuration.Models.CompatibilityMode> SupportedModes => new List<Configuration.Models.CompatibilityMode>
        {
            Configuration.Models.CompatibilityMode.MdExplorer,
            Configuration.Models.CompatibilityMode.CommonMark
        };

        public FromPlantumlToSvg(string ServerAddress,
                ILogger<FromPlantumlToSvg> logger,
                IUserSettingsDB session,
                PlantumlServer plantumlServer,
                IHelper helper)
        {
            _serverAddress = ServerAddress;
            _logger = logger;
            _session = session;
            _plantumlServer = plantumlServer;
            _helper = helper;
        }

        public void Dispose()
        {
            _session.Dispose();
        }
        public MatchCollection GetMatches(string markdown)
        { //```plantuml([^```]*)`{3}(?(?={)|)
            Regex rx = new Regex(PlantumlFence.Body + @"(?:(?={){([^{]*)}|)",
                                RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.Singleline);
            var matches = rx.Matches(markdown);
            return matches;
        }

        public MatchCollection GetMatchesAfterConversion(string html)
        {
            Regex rx = new Regex(@"<img src=\""[^md]*\.md/([^\.svg]*).svg[^/>]*/>",
                                RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.Singleline);
            var matches = rx.Matches(html);
            return matches;
        }

        public Match GetMdPlantuml(string currentTagImg)
        {
            Regex rx = new Regex(@"md-plantuml=\""([^\""]*)",
                                RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.Singleline);
            var matches = rx.Matches(currentTagImg).FirstOrDefault();
            return matches;
        }

        public GroupCollection GetWidthGroup(string value)
        {
            Regex rx = new Regex(@"width:([^;]*);",
                                RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.Singleline);
            var matches = rx.Matches(value);
            return matches[0].Groups;
        }
        public GroupCollection GetHeightGroup(string value)
        {
            Regex rx = new Regex(@"height:([^;]*);",
                                RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.Singleline);
            var matches = rx.Matches(value);
            return matches[0].Groups;
        }
        private bool IsDynamicPlantuml(string plantuml)
        {
            Regex rx = new Regex(@"'MdExplorerAnimatedSVG",
                                RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.Singleline);
            var matches = rx.Matches(plantuml);
            return matches.Count>0;
        }

        protected MatchCollection GetMatchesCSS(string markdown)
        {
            Regex rx = new Regex(@"```CSSInline([^```]*)```",
                               RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.Singleline);
            var matches = rx.Matches(markdown);
            return matches;
        }

        protected MatchCollection GetLinks(string html)
        {


            Regex rx = new Regex(@"<a.+?<\/a>", //lnk?
                                RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.Multiline);

            var matches = rx.Matches(html);
            return matches;
        }

        public virtual string TransformAfterConversion(string html, RequestInfo requestInfo)
        {
            var matches = GetMatchesAfterConversion(html);
            string backPath = _helper.GetBackPath(requestInfo);
            foreach (Match itemMatch in matches)
            {
                XmlDocument doc = new XmlDocument();
                var stringMatchedHash = itemMatch.Groups[1].Value;
                var checkIfThereIsCSS = GetMdPlantuml(itemMatch.Groups[0].Value);
                var plantumlHasClass = checkIfThereIsCSS?.Value.Contains("linkHasClass:true;")??false;
                var linkClassHasCSS = checkIfThereIsCSS?.Value.Contains("linkClassHasCSS:true;") ?? false;
                // From the project's root, not the process's current folder: a read-only render (worktree
                // review, static export) never sets it, and read the .md/ of whatever project was last set.
                var currentSvg = Path.Combine(requestInfo.CurrentRoot, ".md", $"{stringMatchedHash}.svg");

                doc.Load(currentSvg);
                var nodeToParse = doc.LastChild;
                XmlNamespaceManager m = new XmlNamespaceManager(doc.NameTable);
                m.AddNamespace("myns", "http://www.w3.org/2000/svg");

                var nodeList = nodeToParse.SelectNodes("//myns:a", m);
                foreach (XmlNode itemNode in nodeList)
                {
                    for (int i = itemNode.Attributes.Count - 1; i > 0; i--)
                    {
                        XmlAttribute itemAttribute = itemNode.Attributes[i];
                        if (itemAttribute.Name != "href")
                        {
                            itemNode.Attributes.Remove(itemAttribute);                        
                        }
                    }
                }

                var nodeListLinks = doc.SelectNodes("//myns:a", m);
                foreach (XmlNode nodeLink in nodeListLinks)
                {
                    XmlAttribute itemAttribute = nodeLink.Attributes["href"];
                    if (itemAttribute.Name == "href")
                    {
                        // here we found all Href, and we have to add the SignalR connection id
                        itemAttribute.InnerText = WithConnectionId(itemAttribute.InnerText, requestInfo.ConnectionId);

                    }
                }

                var svgStyleToChange = doc.DocumentElement.Attributes["style"].Value;
                var width = GetWidthGroup(svgStyleToChange)[1].Value;
                var height = GetHeightGroup(svgStyleToChange)[1].Value;
                if (plantumlHasClass && linkClassHasCSS)
                {
                    svgStyleToChange = svgStyleToChange.Replace(width, "100%");
                    svgStyleToChange = svgStyleToChange.Replace(height, "100%");
                    doc.DocumentElement.Attributes["style"].Value = svgStyleToChange;
                }
               
                var prepareCurrentQueryRequest = requestInfo.CurrentQueryRequest.Replace(@"\",@"\\");
                var toReplace = nodeToParse.OuterXml;
                html = html.Replace(itemMatch.Groups[0].Value, toReplace);

                // insert ConnectionId of SignalR


            }
            return html;
        }

        /// <summary>
        /// L'indirizzo di un link a un documento, con la finestra che lo apre: il servizio la avvisa del documento aperto,
        /// e così entra nella cronologia. Il paragrafo («#titolo») resta in fondo: senza il «#» finiva attaccato
        /// all'identificativo della finestra, e l'avviso non arrivava a nessuno. Un altro sito non la riceve.
        /// </summary>
        public static string WithConnectionId(string href, string connectionId)
        {
            if (!href.Contains(".md")
                || href.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
                || href.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                return href;
            }
            var sharp = href.IndexOf('#');
            var path = sharp < 0 ? href : href.Substring(0, sharp);
            var section = sharp < 0 ? string.Empty : href.Substring(sharp);
            // Dalla radice del progetto.
            if (path.StartsWith('/')) path = "/api/mdexplorer" + path;
            return path + (path.Contains('?') ? "&" : "?") + "connectionId=" + connectionId + section;
        }

        /// <summary>
        /// La funzione chiama il server plantuml
        /// che gli restituisce una immagine SVG, 
        /// fa l'hash, lo salva come png dentro una directory .Md, 
        /// e mette riferimento in markdown al SVG.
        /// In più "comprende" se l'svg dovrà essere manipolato successivamente
        /// Questo dipende dal fatto che l'svg in questione può trovarsi dentro
        /// lo scatolotto che gestisce i menù di resize.
        /// Se non deve essere manipolato, linkHasClass è a false
        /// Altrimenti lo sarà nella funzione 
        /// </summary>
        /// <param name="markdown"></param>
        /// <returns></returns>
        /// <summary>
        /// L'errore di un diagramma di un documento <c>rust</c>, con «Disegna con Java»: lo disegna Java al suo posto,
        /// senza cambiare il documento (sprint docs-internal/Sprints/2026-12-18-PlantUML-In-Rust.md, F1).
        /// </summary>
        private static string DrawWithJavaBox(string error, string textHash, RequestInfo requestInfo)
        {
            var query = (requestInfo.CurrentQueryRequest ?? string.Empty).Replace(@"\", @"\\").Replace("'", @"\'");
            var label = Services.UiText.Say("Disegna con Java", "Draw with Java");
            return $"<span id=\"java{textHash}\" class=\"mde-plantuml-error\">{error} " +
                   $"<button class=\"btn btn-sm btn-outline-secondary\" onclick=\"drawWithJava('{query}','{textHash}')\">{label}</button></span>";
        }

        public virtual string TransformInNewMDFromMD(string markdown, RequestInfo requestInfo)
        {
            // Fase 7h — render read-only (worktree): NIENTE scrittura su disco né cambio di cwd.
            // Referenzia la cache SVG solo se già esiste; altrimenti lascia un placeholder.
            if (requestInfo.ReadOnly)
                return TransformReadOnly(markdown, requestInfo);

            var directoryInfo = Directory.CreateDirectory(requestInfo.CurrentRoot + $"{Path.DirectorySeparatorChar}.md");
            string backPath = _helper.GetBackPath(requestInfo);
            Directory.SetCurrentDirectory(Path.GetDirectoryName(requestInfo.AbsolutePathFile));
            var (engine, engineError) = PlantumlEngineChoice.Read(markdown);

            var matches = GetMatches(markdown);
            var regions = MarkdownCodeRegions.Of(markdown);
            var increment = 0;
            foreach (Match item in matches)
            {
                // A ```plantuml block written as an example inside a ```` block is text, not a
                // diagram to draw.
                if (regions.IsCode(item.Index))
                {
                    continue;
                }

                var referenceUrl = "<code>error</code>";
                string textHash = null;
                try
                {
                    if (engineError != null) throw new InvalidOperationException(engineError);
                    var text = item.Groups[1].Value;
                    textHash = _helper.GetHashString(PlantumlEngineChoice.CacheKey(text, engine), Encoding.UTF8);
                    var filePathSvg = $"{directoryInfo.FullName}{Path.DirectorySeparatorChar}{textHash}.svg"; //text.GetHashCode()
                    if (!File.Exists(filePathSvg))
                    {
                        var taskSvg = _plantumlServer.GetSvg(text, engine);
                        taskSvg.Wait();
                        var res = taskSvg.Result;
                        File.WriteAllBytes(filePathSvg, res);
                        _logger.LogInformation($"write file: {filePathSvg}");
                    }

                    var classes = item.Groups[2].Value;
                    var markdownFilePath = $"{backPath}{Path.DirectorySeparatorChar}{textHash}.svg";
                    referenceUrl = $@"![]({markdownFilePath.Replace(Path.DirectorySeparatorChar, '/')})";
                    _logger.LogInformation(referenceUrl);
                    // i should check if there's a CSS to do
                    var linkHasClass = item.Groups[2]?.Value != null && item.Groups[2].Value != string.Empty ? "true" : "false";
                    // devo cercare dentro il CSS e se c'è qualcosa finalmente dire che linkHasClass:true
                    var linkClassHasCSS = LinkClassHasCSS(markdown, item.Groups[2]?.Value) ? "true" : "false";

                    var isDynamicPlantuml = IsDynamicPlantuml(text) ? "true" : "false";

                    referenceUrl = string.Concat(referenceUrl, "{", classes, " ", $"md-plantuml=\"dynamic:{isDynamicPlantuml};copy:true;linkHasClass:{linkHasClass};linkClassHasCSS:{linkClassHasCSS};\"", "}");
                }
                catch (Exception ex)
                {
                    referenceUrl = $"<code>{((ex as AggregateException)?.InnerException ?? ex).Message}</code>";
                    if (engine == PlantumlEngine.Rust && textHash != null && !requestInfo.StaticExport)
                        referenceUrl = DrawWithJavaBox(referenceUrl, textHash, requestInfo);
                }


                (markdown, increment) = ReplaceAt(markdown, increment, item, referenceUrl);
            }
            Directory.SetCurrentDirectory(Path.GetDirectoryName(requestInfo.CurrentRoot));
            return markdown;
        }

        /// <summary>
        /// Variante read-only (Fase 7h): referenzia il SVG solo se GIÀ in cache — nessuna
        /// <c>Directory.CreateDirectory</c>, nessun <c>SetCurrentDirectory</c>, nessun
        /// <c>File.WriteAllBytes</c> (la root è il worktree di un agente). Diagramma non ancora
        /// cachato → placeholder invece di renderizzarlo/scriverlo.
        /// </summary>
        private string TransformReadOnly(string markdown, RequestInfo requestInfo)
        {
            var cacheDir = requestInfo.CurrentRoot + $"{Path.DirectorySeparatorChar}.md";
            string backPath = _helper.GetBackPath(requestInfo);
            var (engine, engineError) = PlantumlEngineChoice.Read(markdown);
            var matches = GetMatches(markdown);
            var regions = MarkdownCodeRegions.Of(markdown);
            var increment = 0;
            foreach (Match item in matches)
            {
                if (regions.IsCode(item.Index))
                {
                    continue;
                }

                string referenceUrl;
                try
                {
                    if (engineError != null) throw new InvalidOperationException(engineError);
                    var text = item.Groups[1].Value;
                    var textHash = _helper.GetHashString(PlantumlEngineChoice.CacheKey(text, engine), Encoding.UTF8);
                    var filePathSvg = $"{cacheDir}{Path.DirectorySeparatorChar}{textHash}.svg";
                    if (!File.Exists(filePathSvg) && requestInfo.GenerateMissingDiagrams)
                    {
                        // La vista delle differenze: il diagramma si disegna e va in cache, senza cambiare cartella di lavoro.
                        Directory.CreateDirectory(cacheDir);
                        var drawing = _plantumlServer.GetSvg(text, engine);
                        drawing.Wait();
                        File.WriteAllBytes(filePathSvg, drawing.Result);
                    }
                    if (File.Exists(filePathSvg))
                    {
                        var classes = item.Groups[2].Value;
                        var markdownFilePath = $"{backPath}{Path.DirectorySeparatorChar}{textHash}.svg";
                        referenceUrl = $@"![]({markdownFilePath.Replace(Path.DirectorySeparatorChar, '/')})";
                        var linkHasClass = item.Groups[2]?.Value != null && item.Groups[2].Value != string.Empty ? "true" : "false";
                        var linkClassHasCSS = LinkClassHasCSS(markdown, item.Groups[2]?.Value) ? "true" : "false";
                        var isDynamicPlantuml = IsDynamicPlantuml(text) ? "true" : "false";
                        referenceUrl = string.Concat(referenceUrl, "{", classes, " ", $"md-plantuml=\"dynamic:{isDynamicPlantuml};copy:true;linkHasClass:{linkHasClass};linkClassHasCSS:{linkClassHasCSS};\"", "}");
                    }
                    else
                    {
                        // data-mde-missing-diagram: the static export lists it in its report.
                        referenceUrl = "<pre class=\"mde-readonly-note\" data-mde-missing-diagram=\"true\">" + MdExplorer.Features.Services.UiText.Say("(diagramma PlantUML non ancora generato: apri il documento in MdExplorer per generarlo)", "(PlantUML diagram not generated yet: open the document in MdExplorer to generate it)") + "</pre>";
                    }
                }
                catch (Exception ex)
                {
                    referenceUrl = $"<code>{((ex as AggregateException)?.InnerException ?? ex).Message}</code>";
                }
                (markdown, increment) = ReplaceAt(markdown, increment, item, referenceUrl);
            }
            return markdown;
        }

        /// <summary>
        /// Replaces the match where it is. A Replace of its text would also rewrite the same
        /// diagram written as an example in a code block.
        /// </summary>
        private static (string, int) ReplaceAt(string markdown, int increment, Match item, string replacement)
        {
            var at = item.Index + increment;
            markdown = markdown.Remove(at, item.Length).Insert(at, replacement);
            return (markdown, increment + replacement.Length - item.Length);
        }

        protected MatchCollection GetMetaDataMatches(string markDown)
        {
            var reg = @"{?([^\s{}]+)}?";
            Regex rx = new Regex(reg,
                               RegexOptions.Compiled | RegexOptions.IgnoreCase);
            var matches = rx.Matches(markDown);
            return matches;
        }


        private bool LinkClassHasCSS(string markdown, string cssClass)
        {
            var toReturn = false;
            var matchesCSS = GetMatchesCSS(markdown);
            if (cssClass == null ) // no class
                return false;
            var metadata = GetMetaDataMatches(cssClass);
            if (metadata.Where(_=>_.Groups[0].Value.Contains(".")).Count()>0 )
            {
                toReturn = true;
            }

            return toReturn;

        }


        public string PrepareMetadataBasedOnMD(string markdown, RequestInfo requestInfo)
        {
            // Do nothing
            return markdown;
        }

    }
}
