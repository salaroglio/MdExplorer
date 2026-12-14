/**
 * MdExplorer - A diagram in a window of its own
 * ==============================================
 * A PlantUML diagram lives inside the document, inside the app: a large one (a workflow) is read through a
 * keyhole. The button «detach» of the diagram's bar opens the diagram ALONE in its own window, to keep on
 * another monitor while the document (or the file it is drawn from) is being changed.
 *
 * Three parts, all here:
 *
 * 1. The button's action (page inside the app): the page cannot open a window, the app can. It asks the app with
 *    a message, saying WHICH diagram by its position among the document's diagrams (the 1st, the 2nd…). Not by
 *    its id: the id is the hash of the diagram's source, and changes exactly when the diagram does — the window
 *    would lose its diagram at the first change, which is when it is needed.
 *
 * 2. The page of the detached window (?detached=true&diagram=N): the same page of the document, where
 *    everything but that diagram is hidden and the diagram is sized to fit the window. The svg stays where it
 *    is, with its listeners: zoom (Ctrl + wheel), drag, search, legend, links between boxes keep working.
 *
 * 3. The link with what happens to the files (any detached window, whole document included): the app, which
 *    hears from the service that a document changed, says so on a BroadcastChannel; the window of that document
 *    loads itself again. A channel between windows of the same origin, so it needs nothing from Electron and
 *    works the same in a browser tab.
 *
 * Needs toolbar-shared.js (texts). No jQuery.
 */
(function () {
    'use strict';

    var CHANNEL = 'mde-document-changed';
    var BAR_HEIGHT = 38;      // the app-bar of a detached window (mde-exec-blocks.js)
    var MARGIN = 16;

    var query = (function () {
        try { return new URLSearchParams(window.location.search); }
        catch (e) { return new URLSearchParams(''); }
    })();
    var IS_DETACHED = query.get('detached') === 'true';
    var ONLY_DIAGRAM = IS_DETACHED && query.get('diagram') !== null ? parseInt(query.get('diagram'), 10) : null;

    /** The diagrams of the document, in the order they are written. */
    function diagramsOfThePage() {
        return Array.prototype.slice.call(document.querySelectorAll('.mdePlantuml'));
    }

    // ---------------------------------------------------------------- 1. the button

    /** True where the button makes sense: a page inside the app (it is the app that opens the window). */
    window.mdeCanDetachDiagram = function () {
        return !IS_DETACHED && window.parent !== window;
    };

    /** onclick of the button in the diagram's bar. */
    window.detachDiagram = function (button) {
        var bar = button.closest('.mde-img-toolbar');
        var box = bar ? bar.nextElementSibling : null;
        var index = box ? diagramsOfThePage().indexOf(box) : -1;
        if (index < 0) {
            console.error('[diagram-detach] the bar of this button is not followed by a diagram of the page', bar);
            return;
        }
        window.parent.postMessage({ type: 'mde-detach-diagram', index: index }, window.location.origin);
    };

    // ---------------------------------------------------------------- 2. the page with the diagram alone

    function style() {
        var s = document.createElement('style');
        s.id = 'mde-only-diagram-style';
        s.textContent = [
            '.mde-od-hidden{display:none !important}',
            'body.mde-only-diagram{margin:0 !important;padding-left:0 !important;padding-right:0 !important;padding-bottom:0 !important}',
            // every box between the page and the diagram: no width limits, no margins of the document's layout
            'body.mde-only-diagram .mde-od-path{display:block !important;margin:0 !important;padding:0 !important;' +
                'max-width:none !important;width:auto !important;border:0 !important;position:static !important;float:none !important}',
            'body.mde-only-diagram .mde-od-box{padding:' + MARGIN + 'px !important;text-align:center}',
            'body.mde-only-diagram .mde-od-box .svg-zoom-viewport{max-width:none !important}',
            '.mde-od-missing{font-family:system-ui,Segoe UI,sans-serif;font-size:15px;padding:32px;line-height:1.5}'
        ].join('\n');
        document.head.appendChild(s);
    }

    function isKept(node) {
        if (node.nodeType !== 1) return true;
        if (node.id === 'mde-detached-appbar') return true;
        var tag = node.tagName;
        return tag === 'SCRIPT' || tag === 'STYLE' || tag === 'LINK';
    }

    /** Hides everything that is not on the way from the page to the diagram (or is its bar). */
    function isolate(box) {
        var wrapper = box.parentElement;                 // <div> [bar] [box] </div>, written by ToolbarImages
        var bar = box.previousElementSibling;
        var node = wrapper;
        while (node && node !== document.body) {
            node.classList.add('mde-od-path');
            Array.prototype.forEach.call(node.parentElement.children, function (sibling) {
                if (sibling !== node && !isKept(sibling)) sibling.classList.add('mde-od-hidden');
            });
            node = node.parentElement;
        }
        Array.prototype.forEach.call(wrapper.children, function (child) {
            if (child !== box && child !== bar && !isKept(child)) child.classList.add('mde-od-hidden');
        });
        box.classList.add('mde-od-box');
        document.body.classList.add('mde-only-diagram');
    }

    function naturalSize(svg) {
        var vb = svg.viewBox && svg.viewBox.baseVal;
        if (vb && vb.width > 0 && vb.height > 0) return { w: vb.width, h: vb.height };
        var r = svg.getBoundingClientRect();
        return { w: r.width, h: r.height };
    }

    // The size given by fit(): while the svg still has it, nobody zoomed, and a resized window fits again.
    var fitted = null;

    function fit(svg) {
        var size = naturalSize(svg);
        if (!size.w || !size.h) return;
        var availableW = window.innerWidth - 2 * MARGIN;
        var availableH = window.innerHeight - BAR_HEIGHT - 2 * MARGIN;
        var scale = Math.min(availableW / size.w, availableH / size.h);
        if (!(scale > 0)) return;
        var w = Math.round(size.w * scale), h = Math.round(size.h * scale);
        svg.style.maxWidth = 'none';
        svg.style.width = w + 'px';
        svg.style.height = h + 'px';
        fitted = { w: svg.style.width, h: svg.style.height };
    }

    function untouched(svg) {
        return fitted && svg.style.width === fitted.w && svg.style.height === fitted.h;
    }

    function missing(text) {
        Array.prototype.forEach.call(document.body.children, function (child) {
            if (!isKept(child)) child.classList.add('mde-od-hidden');
        });
        var note = document.createElement('div');
        note.className = 'mde-od-missing';
        note.textContent = text;
        document.body.appendChild(note);
    }

    function showOnlyTheDiagram() {
        style();
        var diagrams = diagramsOfThePage();
        var box = diagrams[ONLY_DIAGRAM];
        if (!box) {
            // The document changed and has fewer diagrams than when the window was opened: say so, the window
            // must not show another diagram in its place, nor the whole document as if nothing happened.
            missing(_toolbarText('detach.missing', { number: ONLY_DIAGRAM + 1, count: diagrams.length }));
            return;
        }
        isolate(box);

        var svg = box.querySelector('svg');
        if (!svg) {
            // A diagram PlantUML could not draw is an image or a text with the error: shown as it is.
            return;
        }
        fit(svg);
        window.addEventListener('resize', function () { if (untouched(svg)) fit(svg); });
        window.scrollTo(0, 0);
    }

    // ---------------------------------------------------------------- 3. drawn again when the document changes

    function samePath(a, b) {
        var clean = function (p) {
            return String(p || '').replace(/\\/g, '/').replace(/^\/+/, '').toLowerCase();
        };
        return clean(a) === clean(b);
    }

    function documentOfThisWindow() {
        var marker = '/api/mdexplorer/';
        var path = window.location.pathname;
        var at = path.toLowerCase().indexOf(marker);
        if (at < 0) return null;
        try { return decodeURIComponent(path.substring(at + marker.length)); }
        catch (e) { return path.substring(at + marker.length); }
    }

    function followTheDocument() {
        if (typeof BroadcastChannel !== 'function') {
            console.error('[diagram-detach] BroadcastChannel is not available: this window will not follow the changes of its document (Refresh does).');
            return;
        }
        var mine = documentOfThisWindow();
        if (!mine) return;
        var channel = new BroadcastChannel(CHANNEL);
        channel.onmessage = function (event) {
            var data = event.data || {};
            if (samePath(data.relativePath, mine)) window.location.reload();
        };
    }

    // ---------------------------------------------------------------- start

    function start() {
        if (!IS_DETACHED) return;
        followTheDocument();
        if (ONLY_DIAGRAM !== null && !isNaN(ONLY_DIAGRAM)) showOnlyTheDiagram();
    }

    // After the other scripts of the page (the zoom takes the svg and wraps it at DOMContentLoaded/load): the
    // diagram is sized once they are done.
    if (document.readyState === 'complete') start();
    else window.addEventListener('load', start);
})();
