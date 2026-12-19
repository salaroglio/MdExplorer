/**
 * MdExplorer - PlantUML Integration
 * ==================================
 * Manages PlantUML diagram presentations and clipboard operations
 *
 * Features:
 * - Step-through SVG presentation mode
 * - Copy diagram to clipboard as PNG
 * - Async fetch and DOM manipulation
 * - Circular step navigation (loops back to 0)
 *
 * Backend API:
 * - GET /api/plantumlextensions/PresentationSVG
 * - GET /api/plantumlextensions/GetPng
 *
 * DOM:
 * - #forwardArrow{hashFile}: Navigation button with data-step attribute
 * - #{hashFile}: Container for SVG diagram
 */

/**
 * Navigate to next step in PlantUML presentation
 * Fetches SVG for current step, replaces existing SVG, increments step counter
 * Loops back to step 0 when reaching totalStep
 *
 * @param {string} relativePathFile - Relative path to markdown file
 * @param {string} hashFile - Unique hash identifier for the diagram
 */
/**
 * The url with the page's ConnectionId: the service finds the document's project by it.
 *
 * @param {string} url - An url of the service
 */
function withConnectionId(url) {
    var connectionId = document.body.getAttribute('ConnectionId') || '';
    return url + (url.indexOf('?') >= 0 ? '&' : '?') + 'ConnectionId=' + encodeURIComponent(connectionId);
}

async function presentationSVG(relativePathFile, hashFile) {
    var $forwardArrow = $('#forwardArrow' + hashFile);
    var trueStep = parseInt($forwardArrow.attr("data-step"));
    const result = await $.get(withConnectionId("/api/plantumlextensions/PresentationSVG?pathFile=" + relativePathFile +
        "&hashFile=" + hashFile +
        "&step=" + trueStep));

    var totalStep = result.totalStep;
    const response = await fetch(withConnectionId(result.generatedFileName));
    const text = await response.text();
    var nodeSvg = $.parseHTML(text);
    var $parent = $('#' + hashFile);
    var mySvg = $parent.find('svg'); // svg
    //var mySvg = childrens[0];
    mySvg.remove();

    $parent.append(nodeSvg);
    var $forwardArrow = $('#forwardArrow' + hashFile);
    trueStep = trueStep + 1;
    if (trueStep >= totalStep) {
        trueStep = 0;
    }
    $forwardArrow.attr('data-step', trueStep);
}

/**
 * Copy PlantUML diagram to clipboard as PNG
 * Delegates to backend which generates the PNG and copies it to the system clipboard
 *
 * @param {string} objectThis - (unused, kept for backward compatibility with onclick signatures)
 * @param {string} relativePathFile - Relative path to markdown file
 * @param {string} hashFile - Unique hash identifier for the diagram
 * @param {number} step - Current step in presentation
 */
/**
 * Copy a generic image to clipboard as PNG
 * Delegates to backend which reads the image file and copies it to the system clipboard
 *
 * @param {string} imagePath - Relative path of the image within the project
 */
async function copyImageToClipboard(imagePath) {
    try {
        var connectionId = document.body.getAttribute('ConnectionId') || '';
        await $.get("/api/plantumlextensions/CopyImageToClipboard?imagePath=" + encodeURIComponent(imagePath) +
            "&ConnectionId=" + connectionId);
    } catch (err) {
        console.error("CopyImageToClipboard failed:", err);
    }
}

async function copyToClipboard(objectThis, relativePathFile, hashFile, step) {
    try {
        var connectionId = document.body.getAttribute('ConnectionId') || '';
        await $.get("/api/plantumlextensions/CopyPngToClipboard?pathFile=" + relativePathFile +
            "&hashFile=" + hashFile +
            "&step=" + step +
            "&ConnectionId=" + connectionId);
    } catch (err) {
        console.error("CopyPngToClipboard failed:", err);
    }
}

/**
 * «Disegna con Java»: a diagram that plantuml-little does not draw, drawn with Java in place of the error,
 * without changing the document (sprint 2026-12-18 PlantUML-In-Rust, F1).
 *
 * @param {string} relativePathFile - Relative path to markdown file
 * @param {string} hashFile - The diagram's name in the document's engine
 */
async function drawWithJava(relativePathFile, hashFile) {
    var $box = $('#java' + hashFile);
    var $button = $box.find('button');
    $button.prop('disabled', true);
    try {
        const result = await $.get(withConnectionId("/api/plantumlextensions/DrawWithJava?pathFile=" +
            encodeURIComponent(relativePathFile) + "&hashFile=" + hashFile));
        const response = await fetch(withConnectionId(result.generatedFileName));
        const text = await response.text();
        var $drawing = $('<div class="mdePlantuml mde-plantuml-java"></div>');
        $drawing.append($.parseHTML(text));
        $drawing.append($('<div class="mde-plantuml-caption"></div>').text(result.caption));
        $box.replaceWith($drawing);
    } catch (e) {
        var error = (e && e.responseJSON && e.responseJSON.error) || (e && e.statusText) || String(e);
        $button.prop('disabled', false);
        $box.append($('<code></code>').text(' ' + error));
    }
}
