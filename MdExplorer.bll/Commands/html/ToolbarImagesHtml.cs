using ExCSS;
using MdExplorer.Abstractions.Models;
using MdExplorer.Features.Interfaces;
using MdExplorer.Features.Utilities;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace MdExplorer.Features.Commands.html
{
    public class ToolbarImagesHtml : ToolbarImages, ICommandHtml
    {
        public ToolbarImagesHtml(ILogger<ToolbarImagesHtml> logger,IHelper helper):base(logger,helper)
        {

        }



        private MatchCollection GetHashFromLink(string html)
        {
            Regex rx = new Regex(@"/([^.svg]*).svg",
                                RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.Singleline);
            var matches = rx.Matches(html);
            return matches;
        }

        /// <summary>
        /// Get images without curly brackets: ![alt](path) not followed by {
        /// </summary>
        private MatchCollection GetSimpleImageMatches(string markdown)
        {
            // Match ![alt](path) NOT followed by {
            // Group 1: alt text, Group 2: path
            Regex rx = new Regex(@"!\[([^\]]*)\]\(([^)]+)\)(?!\s*\{)",
                                RegexOptions.Compiled | RegexOptions.IgnoreCase);
            var matches = rx.Matches(markdown);
            return matches;
        }

        /// <summary>
        /// Images that keep their markdown as written, without the toolbar wrapper.
        /// <list type="bullet">
        /// <item>In code: an image written as an example must show as text.</item>
        /// <item>In a table: the wrapper is a block of several lines, and a table row is one line —
        /// the row broke, the image fell out of the table followed by the rest of the cell. Markdig
        /// renders the image in its cell, responsive like the others (Bootstrap's img-fluid).</item>
        /// </list>
        /// </summary>
        private static bool KeepAsWritten(MarkdownCodeRegions regions, Match image)
            => regions.IsCode(image.Index) || regions.IsInTable(image.Index);

        public override string TransformInNewMDFromMD(string markdown, RequestInfo requestInfo)
        {
            var imgMatches = GetLinkWithCurlyBracketsMatches(markdown);
            var engine = PlantumlEngineChoice.Read(markdown).Engine;
            var regions = MarkdownCodeRegions.Of(markdown);
            var increment = 0;

            var matches = GetMatches(markdown);
            // i should remove the CSS extra
            foreach (Match itemImg in imgMatches)
            {
                if (KeepAsWritten(regions, itemImg))
                {
                    continue;
                }

                var curlyBrackets = itemImg.Groups[3].Value;
                var metadataMatch = GetMetaDataMatches(curlyBrackets);

                var plantumlInfo = metadataMatch.Where(_ => _.Value.StartsWith("md-plantuml")).FirstOrDefault()?.Value;
                var isPlantumlDynamic = plantumlInfo?.Contains("dynamic:true")??false;
                var isPlantumlCopy = plantumlInfo?.Contains("copy:true")??false;

                var classes = metadataMatch.Where(_ => _.Groups[1].Value.StartsWith(".")).FirstOrDefault();
                var linkHash = classes !=null ? _helper.GetHashString(classes.Value, Encoding.UTF8):null;
                var metadataString = curlyBrackets;
                var dataMdHash = string.Empty;
                var cssHash = "empty";
                var divWidth = "auto";
                var divHeight = "auto";
                var divLeft = string.Empty;
                var divTop = string.Empty;
                var divPosition = string.Empty;
                var classForDivContainer = string.Empty;
                var styleTopDivContainer = string.Empty;
                if (classes != null) // nolink
                {
                    foreach (Match itemCSS in matches)
                    {
                        var cssToAnalyze = itemCSS.Groups[1].Value;
                        cssHash = _helper.GetHashString(itemCSS.Groups[0].Value, Encoding.UTF8);
                        var parser = new StylesheetParser();
                        var stylesheet = parser.Parse(cssToAnalyze);
                        foreach (var rule in stylesheet.StyleRules)
                        {
                            var selector = rule.SelectorText; // Yields .someClass
                                                              //linkHash = _helper.GetHashString(selector, Encoding.UTF8);
                            if (selector == classes.Value)
                            {
                                divWidth = rule.Style.Width;
                                divHeight = rule.Style.Height;
                                divLeft = rule.Style.Left;
                                divTop = rule.Style.Top;
                                divPosition = rule.Style.Position;
                                dataMdHash = $" .overrideImgFluid data-md-hash=\"{cssHash}\"";
                                break; // exit from foreach serching for CSS classes
                            }
                        }
                        //markdown = markdown.Replace(itemCSS.Groups[0].Value, string.Empty);
                    }
                }
                
                if (dataMdHash == string.Empty) // nothing is done
                {
                    dataMdHash = $" .overrideImgFluid data-md-hash=\"empty\"";
                }

                if (divPosition == "absolute")
                {
                    classForDivContainer = "class=\"movedAndFixed\"";
                    styleTopDivContainer = $"style=\"top:{divTop}; left:{divLeft};\"";
                }

                
                var prepareCurrentQueryRequest = requestInfo.CurrentQueryRequest.Replace(@"\",@"\\");
                
                // The PlantUML SVG is inlined inside this div: without this class it stays on the left,
                // while a pasted image (simpleImgContainer) is centered.
                var plantumlClass = plantumlInfo != null ? "mdePlantuml" : string.Empty;

                var mathTostring = GetHashFromLink(itemImg.Groups[2].Value);
                var stringMatchedHash = mathTostring.Count >0 ? mathTostring[0].Groups[1].Value:string.Empty;
                var guidToDisplayToolbar = Guid.NewGuid().ToString("D");
                var currentSvg = $".md{Path.DirectorySeparatorChar}{Path.DirectorySeparatorChar}{stringMatchedHash}.svg";
                var currentPng = $".md{Path.DirectorySeparatorChar}{Path.DirectorySeparatorChar}{stringMatchedHash}.png";

                var metadataToReplaceString = metadataString.Substring(0, metadataString.Length) + dataMdHash;
                var divContainsImage = itemImg.Groups[0].Value.Replace(metadataString, metadataToReplaceString);
                divContainsImage = $"<div id=\"{stringMatchedHash}\" onmouseenter=\"showImageToolbar('{guidToDisplayToolbar}')\" onmouseleave=\"hideImageToolbar('{guidToDisplayToolbar}')\"  md-path-file=\"{requestInfo.AbsolutePathFile.Replace(Path.DirectorySeparatorChar, '/')}\" md-css-hash=\"{cssHash}\" md-CurrentQueryRequest=\"{prepareCurrentQueryRequest}\" md-link-hash=\"{linkHash}\" style=\"width:{divWidth}; height:{divHeight};\" class=\"defaultImg {plantumlClass}\" onmouseup=\"resizeImage(this)\">" +
                    $"{System.Environment.NewLine}{System.Environment.NewLine}" +
                    $"{divContainsImage}" +
                    $"{System.Environment.NewLine}{System.Environment.NewLine}" +
                    $"</div>";
                var newDivContainer = $"\r\n<div {classForDivContainer} {styleTopDivContainer} >";
                var newDivToolbar = $"\r\n<div id=\"{guidToDisplayToolbar}\" class=\"mde-img-toolbar\" onmouseenter=\"showImageToolbar('{guidToDisplayToolbar}')\" onmouseleave=\"hideImageToolbar('{guidToDisplayToolbar}')\" style=\" display:none;\">"; 
                // Static export: no service to save a size or a position, to present a diagram or to copy it.
                // What only shows stays (see it whole, search its text).
                var viewOnly = requestInfo.StaticExport;
                var newButtonForResize = linkHash != null && !viewOnly ?  $"\r\n<button onclick =\"activateResize('{linkHash}')\" class=\"btn btn-md btn-primary-outline\"><img src=\"/assets/resize.png\"/></button>"
                    :string.Empty;
                var newButtonForMove = linkHash !=null && !viewOnly ? $"\r\n<button onclick=\"activateMove(this,'{linkHash}','{guidToDisplayToolbar}')\"  class=\"btn btn-md btn-primary-outline\"><img src=\"/assets/move.png\"/></button>"
                    :string.Empty;
                var newButtonForDynamicPlantuml = isPlantumlDynamic && !viewOnly ? 
                    $@"<button id=""forwardArrow{stringMatchedHash}"" data-step=""1"" onclick=""presentationSVG('{prepareCurrentQueryRequest}','{stringMatchedHash}')"" class=""btn btn-md btn-primary-outline""><img src=""/assets/green_right_arrow.png""/></button>" :string.Empty;
                var imageLinkPath = itemImg.Groups[2].Value;
                var isSvgImage = imageLinkPath.IndexOf(".svg", StringComparison.OrdinalIgnoreCase) >= 0;
                // Il PNG lo disegna sempre Java: in un documento rust il pulsante lo dice.
                var copyTitle = engine == PlantumlEngine.Rust
                    ? $@" title=""{Services.UiText.Say("Copia come PNG (disegnato con Java)", "Copy as PNG (drawn with Java)")}"""
                    : string.Empty;
                var newButtonForPlantumlCopy = isPlantumlCopy && !viewOnly ?
                    $@"<button alt=""copy into clipboard""{copyTitle} onclick = ""copyToClipboard('/api/mdexplorer/{currentPng}', '{prepareCurrentQueryRequest}', '{stringMatchedHash}', 0)"" ><img src = ""/assets/clipboard.png""/></button>" : string.Empty;
                var newButtonForImageCopy = (!isPlantumlCopy && !string.IsNullOrEmpty(imageLinkPath) && !viewOnly) ?
                    $@"<button alt=""copy into clipboard"" onclick=""copyImageToClipboard('{imageLinkPath}')""><img src=""/assets/clipboard.png""/></button>" : string.Empty;
                var newButtonEyes = $@"<button alt=""see original size"" onclick=""toggleSeeMe('{stringMatchedHash}')""><img src = ""/assets/eyes.png""/></button>";
                var newButtonMagnifier = isSvgImage ? $@"<button alt=""search text"" onclick=""toggleMagnifier('{stringMatchedHash}')""><img src = ""/assets/magnifier.svg""/></button>" : string.Empty;
                var endDivForToolbar = "</div>";
                var endDivContainer = $"</div>";
                divContainsImage = string.Concat(newDivContainer,
                                                    newDivToolbar,
                                                         newButtonForResize,
                                                         newButtonForMove,
                                                         newButtonForDynamicPlantuml,
                                                         newButtonForPlantumlCopy,
                                                         newButtonForImageCopy,
                                                         newButtonEyes,
                                                         newButtonMagnifier,
                                                    endDivForToolbar,
                                                    divContainsImage,
                                                endDivContainer);
                // By position: a Replace would also rewrite the same image written in a code block.
                (markdown, increment) = ManageReplaceOnMD(markdown, increment, itemImg, divContainsImage);

            }

            // Process simple images without curly brackets: ![alt](path)
            var simpleImgMatches = GetSimpleImageMatches(markdown);
            regions = MarkdownCodeRegions.Of(markdown);
            increment = 0;
            foreach (Match simpleImg in simpleImgMatches)
            {
                if (KeepAsWritten(regions, simpleImg))
                {
                    continue;
                }

                var altText = simpleImg.Groups[1].Value;
                var imagePath = simpleImg.Groups[2].Value;

                // Skip if this is inside an already processed div (check if it's part of the markdown content)
                // Generate hash from image path for unique ID
                var imageHash = _helper.GetHashString(imagePath, Encoding.UTF8);
                var guidToDisplayToolbar = Guid.NewGuid().ToString("D");
                var prepareCurrentQueryRequest = requestInfo.CurrentQueryRequest.Replace(@"\", @"\\");

                // Build the wrapped image HTML
                var imageWithClass = $"![{altText}]({imagePath}){{.simpleImgFluid data-md-hash=\"empty\"}}";

                var divContainsImage = $"<div id=\"{imageHash}\" " +
                    $"onmouseenter=\"showImageToolbar('{guidToDisplayToolbar}')\" " +
                    $"onmouseleave=\"hideImageToolbar('{guidToDisplayToolbar}')\" " +
                    $"md-path-file=\"{requestInfo.AbsolutePathFile.Replace(Path.DirectorySeparatorChar, '/')}\" " +
                    $"md-css-hash=\"empty\" " +
                    $"md-CurrentQueryRequest=\"{prepareCurrentQueryRequest}\" " +
                    $"class=\"simpleImgContainer\" " +
                    $"onmouseup=\"resizeImage(this)\">" +
                    $"{System.Environment.NewLine}{System.Environment.NewLine}" +
                    $"{imageWithClass}" +
                    $"{System.Environment.NewLine}{System.Environment.NewLine}" +
                    $"</div>";

                // Build toolbar (eyes and copy for simple images — no magnifier, text search makes no sense on raster images)
                var newDivContainer = $"\r\n<div>";
                var newDivToolbar = $"\r\n<div id=\"{guidToDisplayToolbar}\" " +
                    $"class=\"mde-img-toolbar\" " +
                    $"onmouseenter=\"showImageToolbar('{guidToDisplayToolbar}')\" " +
                    $"onmouseleave=\"hideImageToolbar('{guidToDisplayToolbar}')\" " +
                    $"style=\"display:none;\">";
                var newButtonEyes = $@"<button alt=""see original size"" onclick=""toggleSeeMe('{imageHash}')""><img src=""/assets/eyes.png""/></button>";
                // Static export: copying asks the service.
                var newButtonCopy = requestInfo.StaticExport ? string.Empty : $@"<button alt=""copy into clipboard"" onclick=""copyImageToClipboard('{imagePath}')""><img src=""/assets/clipboard.png""/></button>";
                var endDivForToolbar = "</div>";
                var endDivContainer = "</div>";

                divContainsImage = string.Concat(newDivContainer,
                                                    newDivToolbar,
                                                         newButtonCopy,
                                                         newButtonEyes,
                                                    endDivForToolbar,
                                                    divContainsImage,
                                                endDivContainer);

                (markdown, increment) = ManageReplaceOnMD(markdown, increment, simpleImg, divContainsImage);
            }

            return markdown;
        }
       
    }
}
