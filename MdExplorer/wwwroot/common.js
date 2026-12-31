// Prevent multiple loads of common.js
if (window.commonJsLoaded) {
    console.log('=== COMMON.JS ALREADY LOADED - SKIPPING ===');
} else {
    window.commonJsLoaded = true;

    console.log('=== COMMON.JS START ===');
    console.log('User Agent:', navigator.userAgent);
    console.log('Is Electron:', navigator.userAgent.includes('Electron'));

    // The version this page's scripts and styles were asked with (/common.js?v=…, see StaticAssetVersion in the
    // service). Everything common.js writes into the page carries the same version, so the service can answer
    // «keep it forever»: until the files change the browser never asks again. Before, every opened document made
    // the browser ask the service about some hundred files. The loading lines below stay as they are — the
    // static export reads them — and the version is added while they are written.
    const assetVersion = (function () {
        try { return new URL(document.currentScript.src).searchParams.get('v') || ''; } catch (e) { return ''; }
    })();
    const plainDocumentWrite = document.write;
    if (assetVersion) {
        document.write = function (html) {
            return plainDocumentWrite.call(document, String(html).replace(/\b(src|href)='(\/[^'?#]+)'/g,
                function (whole, attribute, url) { return attribute + "='" + url + '?v=' + assetVersion + "'"; }));
        };
    }

    // Function to check if a script is already loaded
    function isScriptLoaded(src) {
        const scripts = document.querySelectorAll('script');
        for (let script of scripts) {
            if (script.src && script.src.includes(src)) {
                console.log(`Script already loaded: ${src}`);
                return true;
            }
        }
        return false;
    }

    // Function to load script only if not already loaded
    function loadScriptOnce(src) {
        if (!isScriptLoaded(src)) {
            document.write(`<script src='${src}'></script>`);
        }
    }

    // Load scripts only if not already loaded
    loadScriptOnce('/bootstrap/jquery-3.6.0.js');
    loadScriptOnce('/bootstrap/js/bootstrap.bundle.js');
    loadScriptOnce('/jquery_ui/jquery-ui.js');
    loadScriptOnce('/bootstrap_datepicker/js/bootstrap-datepicker.js');
    loadScriptOnce('/highlightjs/highlight.min.js');

    // CSS can be loaded multiple times without issues
    document.write("<link href='/prismjs/prism-tomorrow.min.css' rel='stylesheet' />");

    loadScriptOnce('/prismjs/prism.min.js');
    loadScriptOnce('/prismjs/prism-java.min.js');
    loadScriptOnce('/prismjs/prism-csharp.min.js');
    loadScriptOnce('/prismjs/prism-javascript.min.js');
    loadScriptOnce('/prismjs/prism-python.min.js');
    loadScriptOnce('/prismjs/prism-sql.min.js');
    loadScriptOnce('/prismjs/prism-markup.min.js');
    loadScriptOnce('/prismjs/prism-turtle.min.js');
    loadScriptOnce('/prismjs/prism-json.min.js');
    loadScriptOnce('/prismjs/prism-yaml.min.js');
    // Linguaggi che TextFileView.LanguageFor già nominava ma che non c'erano: quei file si vedevano senza colori (visto il
    // 21/10/2026 con un COBOL). Prism 1.29.0, dopo le loro dipendenze (clike, javascript, markup, turtle sopra).
    loadScriptOnce('/prismjs/prism-css.min.js');
    loadScriptOnce('/prismjs/prism-scss.min.js');
    loadScriptOnce('/prismjs/prism-typescript.min.js');
    loadScriptOnce('/prismjs/prism-kotlin.min.js');
    loadScriptOnce('/prismjs/prism-bash.min.js');
    loadScriptOnce('/prismjs/prism-powershell.min.js');
    loadScriptOnce('/prismjs/prism-markdown.min.js');
    loadScriptOnce('/prismjs/prism-cypher.min.js');
    loadScriptOnce('/prismjs/prism-sparql.min.js');
    loadScriptOnce('/prismjs/prism-cobol.min.js');

    // Always load mermaid but configure it differently based on environment
    const isElectron = navigator.userAgent.includes('Electron');

    if (isElectron) {
        console.log('Running in Electron - configuring mermaid carefully');
        // Pre-configure mermaid BEFORE loading to prevent auto-init
        window.mermaid = {
            startOnLoad: false,
            mermaid: {
                startOnLoad: false
            }
        };
        window.mermaidConfig = {
            startOnLoad: false
        };
        // Also set on global
        if (typeof global !== 'undefined') {
            global.mermaid = window.mermaid;
        }
    } else {
        console.log('Running in web browser - mermaid will auto-initialize');
    }

    console.log('Loading mermaid.min.js...');
    loadScriptOnce('/mermaid/mermaid.min.js');

    // In Electron, immediately after loading, ensure mermaid doesn't auto-start
    if (isElectron) {
        document.write(`<script>
            if (typeof mermaid !== 'undefined' && mermaid.initialize) {
                console.log('Forcing mermaid startOnLoad to false after load');
                mermaid.initialize({ startOnLoad: false });
            }
        </script>`);
    }

    // ============================================================================
    // jqueryForFirstPage.js Loading Strategy
    // ============================================================================
    // Feature flag: Set to true to use new modular structure, false for monolithic file
    const USE_MODULAR_STRUCTURE = true; // Modular structure activated

    if (USE_MODULAR_STRUCTURE) {
        console.log('=== LOADING MODULAR jqueryForFirstPage FILES ===');

        // Load in dependency order (globals first, init last)
        // CORE: Foundation - global variables and utilities
        loadScriptOnce('/javascripts/jqueryForFirstPage/core/globals.js');
        loadScriptOnce('/javascripts/jqueryForFirstPage/core/utilities.js');

        // CHANGES REVIEW: boxes «Before / After» around the changed parts (differences tab). First after the core
        // modules: it moves parts of the page, and must do it before the others look at the page.
        document.write("<link href='/javascripts/jqueryForFirstPage/changes-review/changes-review.css' rel='stylesheet' />");
        loadScriptOnce('/javascripts/jqueryForFirstPage/changes-review/changes-review.js');

        // TIPPY: Must load BEFORE emoji modules (emoji-tooltips.js depends on tippy())
        console.log('🔍 [COMMON.JS] Loading Tippy.js libraries...');
        loadScriptOnce('/tippy/popper.js');
        loadScriptOnce('/tippy/tippy.js');
        console.log('🔍 [COMMON.JS] Tippy.js loading queued');

        // EMOJIS: Tippy tooltips, sortable, and interactions
        console.log('🔍 [COMMON.JS] Loading emoji modules...');
        loadScriptOnce('/javascripts/jqueryForFirstPage/emojis/emoji-tooltips.js');
        loadScriptOnce('/javascripts/jqueryForFirstPage/emojis/emoji-sortable.js');
        loadScriptOnce('/javascripts/jqueryForFirstPage/emojis/emoji-interactions.js');
        console.log('🔍 [COMMON.JS] Emoji modules loading queued');

        // IMAGES: Readability, magnifier, transform (move/resize)
        // La barra dei pulsanti sopra un'immagine: una barra sola, spostabile col mouse.
        document.write("<link href='/javascripts/jqueryForFirstPage/images/image-toolbar.css' rel='stylesheet' />");
        loadScriptOnce('/javascripts/jqueryForFirstPage/images/image-readability.js');
        loadScriptOnce('/javascripts/jqueryForFirstPage/images/image-magnifier.js');
        // Testi IT/EN della barra e memoria della legenda, usati da image-transform.js (e dalle slide).
        loadScriptOnce('/javascripts/jqueryForFirstPage/images/toolbar-shared.js');
        loadScriptOnce('/javascripts/jqueryForFirstPage/images/image-transform.js');
        // Un diagramma in una finestra a parte, e la finestra staccata che segue le modifiche del documento.
        loadScriptOnce('/javascripts/jqueryForFirstPage/images/diagram-detach.js');

        // NAVIGATION: History and scroll position management
        loadScriptOnce('/javascripts/jqueryForFirstPage/navigation/navigation-history.js');
        loadScriptOnce('/javascripts/jqueryForFirstPage/navigation/scroll-position.js');
        loadScriptOnce('/javascripts/jqueryForFirstPage/navigation/details-toggle-fix.js');
        loadScriptOnce('/javascripts/jqueryForFirstPage/navigation/sharepoint-tooltips.js');

        // SEARCH: Full-text search with highlighting
        loadScriptOnce('/javascripts/jqueryForFirstPage/search/search-functionality.js');

        // AI SELECTION: floating "Usa AI" button on text selection
        document.write("<link href='/javascripts/jqueryForFirstPage/ai-selection/ai-selection.css' rel='stylesheet' />");
        loadScriptOnce('/javascripts/jqueryForFirstPage/ai-selection/ai-selection.js');

        // CLIPBOARD: Ctrl+V interception for Screenshot Annotation Wizard
        document.write("<link href='/javascripts/jqueryForFirstPage/clipboard/clipboard-paste.css' rel='stylesheet' />");
        loadScriptOnce('/javascripts/jqueryForFirstPage/clipboard/clipboard-paste.js');

        // INLINE EDIT: "Modifica testo" in the right-click menu — correct the text of a block on the page
        document.write("<link href='/javascripts/jqueryForFirstPage/inline-edit/inline-edit.css' rel='stylesheet' />");
        loadScriptOnce('/javascripts/jqueryForFirstPage/inline-edit/inline-edit.js');

        // PANELS: TOC, knowledge graph, and resize functionality
        document.write("<link href='/javascripts/jqueryForFirstPage/panels/kg-manager.css' rel='stylesheet' />");
        loadScriptOnce('/javascripts/lib/force-graph.min.js');
        loadScriptOnce('/javascripts/jqueryForFirstPage/panels/toc-manager.js');
        loadScriptOnce('/javascripts/jqueryForFirstPage/panels/references-manager.js');
        loadScriptOnce('/javascripts/jqueryForFirstPage/panels/kg-manager.js');
        loadScriptOnce('/javascripts/jqueryForFirstPage/panels/panel-resize.js');
        loadScriptOnce('/javascripts/jqueryForFirstPage/panels/panels-initialization.js');

        // CALENDAR: Datepicker conflict resolution
        loadScriptOnce('/javascripts/jqueryForFirstPage/calendar/calendar-picker.js');

        // DRAWING: Canvas drawing tool with color palette
        loadScriptOnce('/javascripts/jqueryForFirstPage/drawing/canvas-drawing.js');

        // DIAGRAMS: PlantUML, Mermaid, and syntax highlighting
        loadScriptOnce('/javascripts/jqueryForFirstPage/diagrams/plantuml-integration.js');
        loadScriptOnce('/javascripts/jqueryForFirstPage/highlighting/syntax-highlighting.js');
        loadScriptOnce('/javascripts/jqueryForFirstPage/diagrams/mermaid-rendering.js');

        // HTML-PREVIEW: Live HTML preview with tabs for ```html code blocks
        document.write("<link href='/javascripts/jqueryForFirstPage/html-preview/html-preview.css' rel='stylesheet' />");
        loadScriptOnce('/javascripts/jqueryForFirstPage/html-preview/html-preview.js');

        // TEXT-INCLUDE: Single-pane source view for ```text(path) blocks
        document.write("<link href='/javascripts/jqueryForFirstPage/text-include/text-include.css' rel='stylesheet' />");
        loadScriptOnce('/javascripts/jqueryForFirstPage/text-include/text-include.js');

        // EXECUTION: Runnable fenced code blocks (bash/sh/powershell/pwsh/cmd)
        document.write("<link href='/javascripts/jqueryForFirstPage/execution/mde-exec-blocks.css' rel='stylesheet' />");
        loadScriptOnce('/ansi_up/ansi_up.js');
        loadScriptOnce('/javascripts/jqueryForFirstPage/execution/mde-exec-blocks.js');

        // VERIFICATION: ```lean-regola blocks, the rule on the left and its meaning on the right
        document.write("<link href='/javascripts/jqueryForFirstPage/verification/process-verification.css' rel='stylesheet' />");
        loadScriptOnce('/javascripts/jqueryForFirstPage/verification/process-verification.js');

        // INTERACTIVE-SVG: Click-to-highlight for PlantUML diagrams
        document.write("<link href='/javascripts/jqueryForFirstPage/interactive-svg/interactive-svg.css' rel='stylesheet' />");
        loadScriptOnce('/javascripts/jqueryForFirstPage/interactive-svg/interactive-svg.js');
        document.write("<link href='/javascripts/jqueryForFirstPage/interactive-svg/mark-diagram-context.css' rel='stylesheet' />");
        loadScriptOnce('/javascripts/jqueryForFirstPage/interactive-svg/mark-diagram-context.js');
        document.write("<link href='/javascripts/jqueryForFirstPage/interactive-svg/interactive-svg-sequence.css' rel='stylesheet' />");
        loadScriptOnce('/javascripts/jqueryForFirstPage/interactive-svg/interactive-svg-sequence.js');

        // INTERACTIVE-SVG-YAML-LINKS: Clickable links in PlantUML YAML diagrams
        document.write("<link href='/javascripts/jqueryForFirstPage/interactive-svg/interactive-svg-yaml-links.css' rel='stylesheet' />");
        loadScriptOnce('/javascripts/jqueryForFirstPage/interactive-svg/interactive-svg-yaml-links.js');

        // INTERACTIVE-SVG-YAML: Click-to-highlight for PlantUML YAML tree diagrams
        document.write("<link href='/javascripts/jqueryForFirstPage/interactive-svg/interactive-svg-yaml.css' rel='stylesheet' />");
        loadScriptOnce('/javascripts/jqueryForFirstPage/interactive-svg/interactive-svg-yaml.js');

        // TABLES: narrow columns (numbers + short sigle) — wrap their long header, keep column small
        loadScriptOnce('/javascripts/jqueryForFirstPage/tables/table-narrow-cols.js');
        // TABLES: floating "find in table" button on hover (like the SVG diagram search)
        document.write("<link href='/javascripts/jqueryForFirstPage/tables/table-find.css' rel='stylesheet' />");
        loadScriptOnce('/javascripts/jqueryForFirstPage/tables/table-find.js');
        // TABLES: a wheel that reaches the end of a table's scroll box carries on
        // scrolling the document (Chrome latches it to the table otherwise)
        loadScriptOnce('/javascripts/jqueryForFirstPage/tables/table-scroll-chaining.js');

        // CORE: Initialization coordinator (MUST BE LAST)
        loadScriptOnce('/javascripts/jqueryForFirstPage/core/init.js');

        console.log('=== MODULAR FILES LOADED (27 files) ===');
    } else {
        console.log('=== LOADING MONOLITHIC jqueryForFirstPage.js ===');
        loadScriptOnce('/javascripts/jqueryForFirstPage.js');
    }

    loadScriptOnce('/TocBot/tocbot.min.js');
    loadScriptOnce('/jspreadsheet_ce/jsuites.js');
    loadScriptOnce('/jspreadsheet_ce/jexcel.js');
    // Tippy.js moved earlier in modular structure loading (lines 98-99)
    // Still load here for backward compatibility if modular structure is disabled
    if (!USE_MODULAR_STRUCTURE) {
        loadScriptOnce('/tippy/popper.js');
        loadScriptOnce('/tippy/tippy.js');
    }
    loadScriptOnce('/highlight_within_textarea/highlight-within-textarea.js');

    // Everything is written: document.write goes back to being the browser's own.
    document.write = plainDocumentWrite;

    console.log('=== COMMON.JS END ===');
}