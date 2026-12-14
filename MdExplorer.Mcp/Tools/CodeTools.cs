using System.ComponentModel;
using System.Text.Json;
using ModelContextProtocol.Server;

namespace MdExplorer.Mcp;

/// <summary>
/// Gruppo <c>code</c>: il grafo del codice (sprint 2026-10-09). I tool leggono SOLO il database di MdExplorer
/// (D15), mai i sorgenti né gli script: rispondono in millisecondi e portano <c>path:line</c> per aprire il punto
/// giusto quando serve davvero il codice. Scritture: <c>code_set_description</c> (D34), che passa dal backend,
/// il quale aggiorna lo script <c>.doc.ttl</c> e il grafo; <c>code_rule_propose</c> (D42), che PROPONE una regola di
/// arricchimento all'utente (la applica il «Sì» del wizard, mai Mark). Acceso di default nei progetti con una cartella «ambiente di sviluppo»
/// che ha dei linguaggi scelti.
/// </summary>
[McpServerToolType]
public sealed class CodeTools : McpToolsBase
{
    public CodeTools(IHttpClientFactory httpClientFactory) : base(httpClientFactory) { }

    private async Task<(HttpClient Client, string Path, string Error)> ProjectAsync(string project)
    {
        var client = _httpClientFactory.CreateClient("MdExplorer");
        var path = await ResolveProjectPathAsync(client, project);
        return path == null ? (client, null, $"Project '{project}' not found. Use GetProjects to list the available names.") : (client, path, null);
    }

    private static string Q(string projectPath, string rest) => $"/api/codegraph/{rest}{(rest.Contains('?') ? "&" : "?")}projectPath={Uri.EscapeDataString(projectPath)}";

    /// <summary>
    /// Il ponte ha smesso di aspettare (30 secondi): prima arrivava a MarkAgent «An error occurred invoking …» senza un motivo
    /// (20/11/2026, dal cliente). Il servizio di norma risponde prima, con il suo messaggio: questo è il caso in cui non ci è riuscito.
    /// </summary>
    private static string NoAnswerInTime(string toolName) =>
        $"Error: MdExplorer did not answer {toolName} within 30 seconds. The code graph is probably very large for this request as made, " +
        "or Fuseki is busy (a load or an analysis in progress). Narrow the request (a folder or a file, a precise symbol; in code_sparql " +
        "exact values with VALUES, not FILTER/STRSTARTS on the path) or ask again in a minute. Do not repeat the same call at once.";

    private async Task<string> GetAsync(HttpClient client, string url, string toolName, string project, string request)
    {
        try
        {
            var resp = await client.GetAsync(url);
            var body = await resp.Content.ReadAsStringAsync();
            if (!resp.IsSuccessStatusCode) return $"Error: MdExplorer answered {(int)resp.StatusCode}: {body}";
            await LogToolCall(toolName, project, request, body);
            return body;
        }
        catch (HttpRequestException ex)
        {
            return $"Error connecting to MdExplorer: {ex.Message}";
        }
        catch (TaskCanceledException)
        {
            return NoAnswerInTime(toolName);
        }
    }

    [McpServerTool, Description(
        "Find a code symbol (class, interface, method, function, property, Angular component/service…) in the project's code graph. " +
        "Pass an exact qualified name (e.g. 'Demo.Foo.Bar(string, int)' or 'src/app/x.component:XComponent'), a simple name ('Bar'), " +
        "or a free-text fragment: names AND the functional descriptions are searched, so 'writes to Neo4j' works too. " +
        "Returns up to `limit` candidates with id, kind, file path, line, signature, parameters and the description if one was written. " +
        "Every result has `path` (logical: project-relative, or '@alias/…' for code outside the project) and `absolutePath` (where the file " +
        "is ON THIS MACHINE: open that one, at `lineStart`); `pathUnavailable` says why a file cannot be opened here. " +
        "Use the returned `id` with the other code_* tools. If the result is empty, the knowledge may not be generated yet: " +
        "the user generates it from the folder's «Development environment» window.")]
    public async Task<string> code_find_symbol(
        [Description("Project name (see GetProjects).")] string project,
        [Description("Qualified name, simple name, or free-text fragment (min 3 chars for free text).")] string query,
        [Description("Max candidates (default 10).")] int? limit = null,
        [Description("Optional: only symbols declared under this folder (a program folder or any sub-folder, as in the paths the tools return). Use it when the same name exists in several programs.")] string folder = null,
        [Description("Optional: only symbols of this kind: class, interface, method, constructor, property, field, function, module (a file or a page), control, query…")] string kind = null)
    {
        var (client, path, error) = await ProjectAsync(project);
        if (error != null) return error;
        var n = limit ?? 10;
        var only = (string.IsNullOrWhiteSpace(folder) ? "" : $"&folder={Uri.EscapeDataString(folder.Trim())}") + (string.IsNullOrWhiteSpace(kind) ? "" : $"&kind={Uri.EscapeDataString(kind.Trim())}");
        // Prima l'esatto (id, nome qualificato, nome); se niente, il testo libero su nomi e descrizioni.
        var exact = await GetAsync(client, Q(path, $"symbols/resolve?q={Uri.EscapeDataString(query ?? string.Empty)}&limit={n}{only}"), "code_find_symbol", project, query);
        if (exact.TrimStart().StartsWith("[") && exact.Trim() != "[]") return exact;
        if ((query ?? string.Empty).Trim().Length < 3) return exact;
        return await GetAsync(client, Q(path, $"symbols/search?q={Uri.EscapeDataString(query)}&limit={n}{only}"), "code_find_symbol", project, query);
    }

    [McpServerTool, Description(
        "Describe a code symbol in full: signature, return type, every parameter with type/direction/default, and the functional " +
        "descriptions written by the project's AI (summary, what it returns, what each parameter means, remarks). " +
        "`descriptionStale` = true means the description was written for an older signature or body: trust the code, double-check the prose. " +
        "`comment` = the comments the SOURCE carries for the symbol, as written by its author (where the language reads them: what a data file is for, what a field holds); it is not a description written afterwards. " +
        "Answers 'what does X do, what do I pass it, what does it return' without opening the file.")]
    public async Task<string> code_describe(
        [Description("Project name.")] string project,
        [Description("Symbol id from code_find_symbol (or an exact qualified name).")] string symbol)
    {
        var (client, path, error) = await ProjectAsync(project);
        if (error != null) return error;
        var id = await ResolveSingleIdAsync(client, path, symbol);
        if (id.Error != null) return id.Error;
        return await GetAsync(client, Q(path, $"symbols/{Uri.EscapeDataString(id.Id)}"), "code_describe", project, symbol);
    }

    [McpServerTool, Description(
        "Outline of one source file: `summary` = what the file is for (1-2 sentences written when the code was described; null if not described yet), " +
        "then `symbols` = every symbol declared in it (classes, members, functions) in line order, with kind, signature, " +
        "parentId (to rebuild the tree) and description. Cheaper than reading the file when you only need its purpose and shape.")]
    public async Task<string> code_outline(
        [Description("Project name.")] string project,
        [Description("The file's logical path, with '/': relative to the project root (e.g. 'MdExplorer.bll/Services/X.cs') or, for code checked out outside the project, '@alias/…' (e.g. '@backend/Api/Foo.cs'). The `path` field of any code_* result works as is.")] string path)
    {
        var (client, projectPath, error) = await ProjectAsync(project);
        if (error != null) return error;
        return await GetAsync(client, Q(projectPath, $"outline?path={Uri.EscapeDataString(path ?? string.Empty)}"), "code_outline", project, path);
    }

    [McpServerTool, Description(
        "Neighbors of a symbol in the code graph. direction='out' = what the symbol uses (calls, instantiates, references, inherits, implements, imports, contains, jumps); " +
        "direction='in' = who uses it (its callers, implementers, subclasses). Optional `relation` filters one relation. " +
        "`depth` follows the edges up to N hops (1-5). Each edge carries `confidence`: extracted (certain), inferred (resolved by name, " +
        "e.g. an interface call to its implementations), llm-resolved (several candidates, the LLM that described the code chose this one: a deduction, not the parser), " +
        "ambiguous (several candidates), rule (added by an approved enrichment rule: dispatches, resolvesTo). An edge of a rule with a `describe` " +
        "question may carry `description`: the answer for that point (e.g. qualifier and scope of a binding). " +
        "Answers 'who calls X', 'which classes implement I', 'which implementation is registered for I', 'what does X depend on'. " +
        "At most `limit` rows: when there are more the answer says so (`truncated`) — then the rows are NOT all the callers. " +
        "For «which FILES use X» (in a folder or everywhere) call code_query used-by instead: complete, one row per file.")]
    public async Task<string> code_neighbors(
        [Description("Project name.")] string project,
        [Description("Symbol id (or exact qualified name).")] string symbol,
        [Description("'out' (default) or 'in'.")] string direction = "out",
        [Description("One of: contains, imports, inherits, implements, references, calls, instantiates, jumps (between the fragments of a long block), dispatches (enrichment rules), resolvesTo (interface → implementation registered in META-INF/services). Empty = all.")] string relation = null,
        [Description("Hops, 1-5 (default 1).")] int? depth = null,
        [Description("Max edges (default 50).")] int? limit = null)
    {
        var (client, path, error) = await ProjectAsync(project);
        if (error != null) return error;
        var id = await ResolveSingleIdAsync(client, path, symbol);
        if (id.Error != null) return id.Error;
        var wanted = Math.Clamp(limit ?? 50, 1, 499);   // una riga in più del richiesto dice se la risposta è tagliata (lo store ne dà al più 500)
        var url = Q(path, $"neighbors?id={Uri.EscapeDataString(id.Id)}&direction={Uri.EscapeDataString(direction ?? "out")}&depth={depth ?? 1}&limit={wanted + 1}" +
                           (string.IsNullOrWhiteSpace(relation) ? string.Empty : $"&relation={Uri.EscapeDataString(relation)}"));
        return CutNote(await GetAsync(client, url, "code_neighbors", project, $"{symbol} {direction} {relation} d={depth}"), wanted);
    }

    /// <summary>
    /// 14/12/2026: chiesti 50 vicini, ne arrivavano 50 senza dire che ce n'erano altri — e 50 chiamanti di una funzione usata in
    /// tutta una cartella stavano tutti nello stesso file. Si chiede una riga in più: se arriva, la risposta dice che è tagliata.
    /// </summary>
    internal static string CutNote(string body, int wanted)
    {
        if (!body.TrimStart().StartsWith("[")) return body;
        try
        {
            using var doc = JsonDocument.Parse(body);
            var rows = doc.RootElement.EnumerateArray().ToList();
            if (rows.Count <= wanted) return body;
            return JsonSerializer.Serialize(new
            {
                truncated = true,
                shown = wanted,
                note = $"There are MORE than {wanted} rows: these are only the first {wanted} (ordered by depth, relation and name, so they may all be in one file). " +
                       "Do not answer «who uses it» from them alone. For the files that use the symbol call code_query used-by (complete); to see more rows raise `limit` (max 500).",
                edges = rows.Take(wanted),
            });
        }
        catch (JsonException) { return body; }
    }

    [McpServerTool, Description(
        "Impact analysis: everything that depends on a symbol, directly or indirectly (callers of callers, implementers, subclasses, " +
        "files importing its module), up to `depth` hops. Use it before changing a signature or deleting something: " +
        "'what breaks if I change X'. Each row says the relation, the confidence and the file:line of the dependency.")]
    public async Task<string> code_impact(
        [Description("Project name.")] string project,
        [Description("Symbol id (or exact qualified name).")] string symbol,
        [Description("Hops, 1-5 (default 3).")] int? depth = null,
        [Description("Max rows (default 200).")] int? limit = null)
    {
        var (client, path, error) = await ProjectAsync(project);
        if (error != null) return error;
        var id = await ResolveSingleIdAsync(client, path, symbol);
        if (id.Error != null) return id.Error;
        return await GetAsync(client, Q(path, $"impact?id={Uri.EscapeDataString(id.Id)}&depth={depth ?? 3}&limit={limit ?? 200}"), "code_impact", project, symbol);
    }

    [McpServerTool, Description(
        "Shortest path between two symbols through the code graph, following edges in either direction: 'how does A reach B', " +
        "'is the controller connected to that repository'. Empty result = no path within 8 hops.")]
    public async Task<string> code_path(
        [Description("Project name.")] string project,
        [Description("Start symbol id (or exact qualified name).")] string from,
        [Description("End symbol id (or exact qualified name).")] string to)
    {
        var (client, path, error) = await ProjectAsync(project);
        if (error != null) return error;
        var a = await ResolveSingleIdAsync(client, path, from); if (a.Error != null) return a.Error;
        var b = await ResolveSingleIdAsync(client, path, to); if (b.Error != null) return b.Error;
        return await GetAsync(client, Q(path, $"path?from={Uri.EscapeDataString(a.Id)}&to={Uri.EscapeDataString(b.Id)}"), "code_path", project, $"{from} -> {to}");
    }

    [McpServerTool, Description(
        "What is in the project's code graph, per program folder: languages, whether the folder is linked on this machine, how many files " +
        "and symbols were analysed and how many already have a description, when it was last analysed, whether the graph is of TODAY'S extractors " +
        "(`outdatedScripts.files`: how many files were extracted by a previous extractor version and not redone yet — 0 = up to date; `changes` says per language " +
        "from which version to which; if it is not 0 the graph of those files is the OLD one: say so and ask the user to press «Aggiorna» / re-extract before measuring), a SUMMARY of the warnings of the last extraction that reread files " +
        "(`lastExtraction.warningsByKind`: per kind — referenced-project-missing, referenced-project-ambiguous, library-missing, files-not-compiled, " +
        "unresolved-references, names-declared-in-several-files, language-rules, compile-options-assumed (C / C++ sources analysed without compile_commands.json), bridges… — how many and one example; `warningCount` counts them all; " +
        "null = none recorded yet, not «no warnings»; `reparsed` of `files` says how much was reread). To read the warnings of ONE kind in full call again with " +
        "`warnings` = that kind (`all` = every warning: it can be very long). The programs it USES according to its build " +
        "files (`uses`: pom.xml / Gradle / .csproj, with the line that says so; `linked` = calls into it reach that program's real symbols), the last description run (`interrupted` = " +
        "MdExplorer was closed while describing, or it failed: the user is asked at project open whether to continue); plus the description jobs " +
        "running now (file reached out of the total). Use it for 'what programs are in the graph?', 'how far did the description get?', 'is it done?'. " +
        "The code graph is MdExplorer's own: answer ONLY from code_* tools, never with an HTTP call to a Fuseki server.")]
    public async Task<string> code_inventory(
        [Description("Project name.")] string project,
        [Description("Optional: a warning kind from `warningsByKind` (e.g. referenced-project-missing), or `all`: each folder's `lastExtraction.warnings` then lists those warnings in full. Empty = the summary only.")] string warnings = null)
    {
        var (client, path, error) = await ProjectAsync(project);
        if (error != null) return error;
        var rest = string.IsNullOrWhiteSpace(warnings) ? "inventory" : $"inventory?warnings={Uri.EscapeDataString(warnings.Trim())}";
        return await GetAsync(client, Q(path, rest), "code_inventory", project, warnings ?? "");
    }

    [McpServerTool, Description(
        "HOW THE CODE GRAPH IS MADE. Comes at once, without counting anything: `tbox` (Turtle/OWL): every class of node (File, Symbol, Parameter, " +
        "Edge, CallSite, Annotation, Description…), every property with its domain, range and meaning, the allowed values of kind and confidence — " +
        "the same for every parser; `languagePackages`: for each language added with a package (.mde-languages/<id>/) its own TBox, which kinds and " +
        "relations its rules produce and from which rule of language.yml; `symbolKinds`, `relations`, `confidences`: what each one means, in words; " +
        "`queries`: the catalog of ready-made queries for code_query, with their parameters. Then `parsers`, COUNTED NOW (exact, never cached or " +
        "estimated): per language of this project, which parser wrote the graph (name, version, files) and which symbol kinds and relations it really " +
        "produced, with counts — a kind or relation absent there does not exist for that language: say so and read the source. On a large project the " +
        "count over the whole project may not fit in the time: then `parsers` is null and `parsersNote` lists the program folders — call again with " +
        "`folder` = one of them (the rest of the answer is the same, skip it). " +
        "CALL IT ONCE, FIRST, before any other code_* tool in a conversation: it tells exactly what a node and an edge carry, so you neither look for " +
        "what the graph does not record nor miss what it does, and it is the schema to write a code_sparql query when no other code_* tool answers.")]
    public async Task<string> code_ontology(
        [Description("Project name.")] string project,
        [Description("Optional: count `parsers` only in the files under this folder — a program folder ('program', '@core/app') or a sub-folder. Empty = the whole project.")] string folder = null)
    {
        var (client, path, error) = await ProjectAsync(project);
        if (error != null) return error;
        return await GetAsync(client, Q(path, FolderQuery("ontology", folder)), "code_ontology", project, folder ?? "");
    }

    /// <summary>L'indirizzo con folder, se c'è (pacchetto 4, 20/11/2026).</summary>
    private static string FolderQuery(string endpoint, string folder)
        => string.IsNullOrWhiteSpace(folder) ? endpoint : $"{endpoint}?folder={Uri.EscapeDataString(folder.Trim())}";

    [McpServerTool, Description(
        "What the project's code graph CONTAINS, in words and numbers COUNTED NOW (exact, never cached or estimated): each symbol kind, relation and " +
        "confidence with what it means and its count; how many symbols and files are described; the facts enrichment rules can read (calls with X.class " +
        "arguments, calls with string arguments, annotations — most frequent first —, chains, resolved return types); the active rules with how many " +
        "edges they make; the catalog of ready-made queries for code_query (also in code_ontology). `folder` restricts every number to the files " +
        "under that folder. On a large project a part may not fit in the time over the whole project: it comes back null with its note (`countsNote`, " +
        "`ruleFactsNote`) listing the program folders — call again with `folder`; the parts that are there are exact. " +
        "Call it before writing a rule, before answering «what would you have needed in the graph?», and when you are unsure what a relation means.")]
    public async Task<string> code_schema(
        [Description("Project name.")] string project,
        [Description("Optional: count only in the files under this folder — a program folder ('program', '@core/app') or a sub-folder. Empty = the whole project.")] string folder = null)
    {
        var (client, path, error) = await ProjectAsync(project);
        if (error != null) return error;
        return await GetAsync(client, Q(path, FolderQuery("schema", folder)), "code_schema", project, folder ?? "");
    }

    [McpServerTool, Description(
        "A READY-MADE QUERY on the code graph, by name: MdExplorer checks the parameters and runs it. Prefer it to code_sparql. The catalog with " +
        "the parameters is in code_ontology (and code_schema). unknown-externals: what the code uses that the graph knows only by name, by type and package. " +
        "where-is-it: WHERE in the repository that information is although it was not analyzed (source outside the program folders, a jar, a .class, " +
        "a configuration file) with the remedy. not-analyzed: files on disk not in the graph and symbols without a description, per program folder. " +
        "program-outline (folder): files with what each is for and the main types — the skeleton of a functional analysis. entry-points: where the code starts. " +
        "flow-from (symbol, depth): what happens when it runs, step by step with summaries. " +
        "NAVIGATION of the methods (page → business layer → data layer → query/procedure → tables): data-reach (symbol): the tables a page, control or " +
        "method reaches, with one shortest chain each (file:line of every step) and every point where the walk stops before data, counted by cause; " +
        "who-reaches (symbol): the entry points (page controls, framework-called methods) that reach a table, query or method, with their chains; " +
        "reachability (to, from): how many methods of a layer the pages reach, and why the others are not reached. Prefer them to code_sparql for these questions. " +
        "CHECK A DOCUMENT — check-claims (claims, folder): up to 100 claims in ONE call, one per line: `exists: Symbol`, `calls: A -> B`, `reads|writes|touches: A -> TABLE`, " +
        "`file: path`; each comes back `true` (with the chain and file:line), `false` or `undetermined` (ambiguous name, symbol not in the graph, only through an ambiguous edge). " +
        "Use it instead of one call per claim: it checks LINKS, not meaning. " +
        "QUALITY CHECKS, aggregated — start here, never from a full list: pages-to-data (from, unit): how many pages (or controls) reach a table, by outcome " +
        "(data, only through deduced starts = created objects the library calls back and handlers registered in code, only through ambiguous edges, the page's code-behind class is not in the graph, stops at an unresolved name = a gap of the graph, stops at a library, no data in the graph), with the unresolved names and the library members that stop the most, and `topTables` — the tables by how many pages reach them: " +
        "the ones nearly every page reaches (configuration, translation) say nothing about what a page does; pass them back as `support` and the pages reaching only them are counted apart; " +
        "unreached-code (to, from): the code of a layer the pages do not reach, by cause (no callers, started by other pages, by an external event, by uncalled code, " +
        "only in a cycle), by kind and by folder. Both give COUNTS ONLY, always complete; add `sample` (cases per group) with `outcome`/`cause` to open a few cases, " +
        "the same ones for the same `seed`, then data-reach / who-reaches on one case. " +
        "ARCHITECTURE, aggregated — unit-map (unit=project|folder, from, depth): which part of the program calls which other, and how many times: one row per pair of " +
        "units with the edges (the ambiguous ones apart), the edges inside each unit, the tables and the unresolved names each unit touches, the cycles between units; " +
        "it only adds up the graph, it names no layers. `pair` (`A -> B`) + `sample` opens the edges of one row. " +
        "hotspots, cross-program, cycles, unused (candidates), uncertain. " +
        "WHO USES A SYMBOL — used-by (symbol, folder, relation): the FILES that use it, complete (never cut at N callers), the name matched ignoring case " +
        "when the exact one is not in the graph, library functions known only by name included. Use it for «which files use X», not code_neighbors and not code_sparql. " +
        "Use them to state the LIMITS of an analysis honestly, and to answer «what would you have needed in the graph?».")]
    public async Task<string> code_query(
        [Description("Project name.")] string project,
        [Description("The query's name, from the catalog in code_ontology or code_schema (e.g. unknown-externals).")] string name,
        [Description("Optional parameters as a JSON object of strings, e.g. {\"folder\": \"program\", \"limit\": \"20\"}.")] Dictionary<string, string> parameters = null)
    {
        var (client, path, error) = await ProjectAsync(project);
        if (error != null) return error;
        return await PostAsync(client, "/api/codegraph/query", new { projectPath = path, name, parameters = parameters ?? new Dictionary<string, string>() },
            "code_query", project, name);
    }

    [McpServerTool, Description(
        "LAST RESORT: a read-only SPARQL SELECT (or ASK) that YOU write on the project's code graph, when no other code_* tool and no " +
        "code_query query answers (a count across relations, a combination the tools do not offer). First read the schema with code_ontology: " +
        "classes, properties and values are there (an edge is a node `?e a code:Edge ; code:source ?s ; code:target ?t ; code:relation \"calls\"`). " +
        "Write only the patterns: the prefixes code:, text:, rdf:, rdfs:, owl:, xsd: are already declared, and MdExplorer puts the " +
        "block in the project's graph — GRAPH, FROM, SERVICE and every update are refused. At most 25 seconds when you ask (60 otherwise) and `limit` rows " +
        "(default 100, max 1000; `truncated` says there were more): use GROUP BY/COUNT for numbers. To stay inside a folder START FROM THE EXACT PATHS of " +
        "its files and put the path pattern first: `VALUES ?path { \"folder/A.java\" \"folder/B.java\" } ?e code:path ?path ; a code:Edge ; …` — Fuseki " +
        "then uses its index. A FILTER or STRSTARTS on code:path does NOT narrow the reading: it still reads the whole graph and times out on a large " +
        "project (the file paths come from code_query program-outline or code_outline). A refused or timed-out query answers with the reason; fix it, " +
        "do not fall back to guessing. Say in the answer that the number comes from a query you wrote. " +
        "NAMES are compared EXACTLY, as the source writes them: in a language that does not distinguish case `code:name \"scaninit\"` finds nothing when the " +
        "source says SCANINIT. Take the spelling from code_find_symbol first; a query with no rows may carry `hint` with the spelling that exists.")]
    public async Task<string> code_sparql(
        [Description("Project name.")] string project,
        [Description("The SELECT or ASK query, without PREFIX for code:/text:/rdf:/rdfs:/owl:/xsd: and without GRAPH.")] string query,
        [Description("Optional: how many rows to return (1-1000, default 100).")] int limit = 0)
    {
        var (client, path, error) = await ProjectAsync(project);
        if (error != null) return error;
        return await PostAsync(client, "/api/codegraph/sparql", new { projectPath = path, query, limit }, "code_sparql", project, query);
    }

    [McpServerTool, Description(
        "Overview of the project's code graph, COUNTED NOW (exact): files, symbols by language and kind, edges by relation, how many symbols and files " +
        "have a description, the most connected symbols (the 'god nodes') and the largest files with what each is for (`summary`). `folder` gives the " +
        "same for the files under that folder (externals = the ones those files use). On a large project a part may not fit in the time over the whole " +
        "project: it is null with its note (`countsNote`, `mostConnectedNote`, `largestFilesNote`) listing the program folders — call again with " +
        "`folder` (for the most connected symbols of a folder `code_query hotspots` with `folder` answers too). Start here to get the shape of an " +
        "unknown codebase.")]
    public async Task<string> code_overview(
        [Description("Project name.")] string project,
        [Description("Optional: only the files under this folder — a program folder ('program', '@core/app') or a sub-folder. Empty = the whole project.")] string folder = null)
    {
        var (client, path, error) = await ProjectAsync(project);
        if (error != null) return error;
        return await GetAsync(client, Q(path, FolderQuery("overview", folder)), "code_overview", project, folder ?? "");
    }

    [McpServerTool, Description(
        "The project's code roots: where the analyzed source code lives ON THIS MACHINE. Folders inside the project have paths " +
        "relative to it; external roots (code checked out elsewhere) have logical paths '@alias/…' — the same on every machine — " +
        "and here you get, for each alias, the absolute folder on this machine, its git repository and whether it is linked. " +
        "Every code_* tool already returns `absolutePath` next to `path`; use this to know which folders you may read and edit, " +
        "and why one is not available (not linked here, folder moved, different repository, server unreachable). A root with `remote` " +
        "set (ssh://host/path) lives on an SSH server: it has no absolute path here, use the remote_* tools for its files. " +
        "`encodings` lists the file encoding of each extension (e.g. ibm850 = CP-850 for .cbl): files with those extensions " +
        "are NOT UTF-8 — keep their encoding when you change them; an extension not listed is UTF-8. A huge root may be analysed " +
        "in parts: then it is not a program as a whole (no 'program' in `tags`) and `programs` lists its analysed subfolders " +
        "('@alias/<path>'), each with its `languages`; the graph has only the code inside them.")]
    public async Task<string> code_roots(
        [Description("Project name.")] string project)
    {
        var (client, path, error) = await ProjectAsync(project);
        if (error != null) return error;
        return await GetAsync(client, $"/api/coderoots?projectPath={Uri.EscapeDataString(path)}", "code_roots", project, "");
    }

    [McpServerTool, Description(
        "Fix or complete a description in the code graph (WRITE) — the only code_* tool that writes. Use it when the user says a " +
        "description is wrong or missing, or asks you to describe something: read the source first, then write what it really does. " +
        "Target EITHER `file` (what the whole file is for, 1-2 sentences in `summary`: its purpose, NOT a list of its functions) OR `symbol` (a class/method/function: `summary` = " +
        "what it does, `returnsDescription`, `remarks`, and `parameters` = {parameterName: description} for its call parameters). " +
        "A script's own node (kind `module`, e.g. a PowerShell script with a param() block) IS the file: target it as `symbol` to write the " +
        "`parameters` the script is launched with; its `summary` becomes the file's description, and it has no returnsDescription/remarks. " +
        "Omitted fields stay as they are; an empty string removes `returnsDescription`, `remarks` or one parameter's description. " +
        "`summary` is required the first time and when the existing description was written for an older signature. " +
        "MdExplorer updates the versioned description script (.mde-code/…/*.doc.ttl) and the graph: never edit those files by hand. " +
        "Write in the language of the file's comments, Italian if there are none.")]
    public async Task<string> code_set_description(
        [Description("Project name.")] string project,
        [Description("Symbol id from code_find_symbol (or an exact qualified name). Leave empty when describing a file.")] string symbol = null,
        [Description("The file's logical path, as `path` in any code_* result. Leave empty when describing a symbol.")] string file = null,
        [Description("File: what it is for. Symbol: what it does, when to use it, its effects.")] string summary = null,
        [Description("Symbol only: what it returns and what that means, edge cases included.")] string returnsDescription = null,
        [Description("Symbol only: a warning for callers (threads, performance, preconditions).")] string remarks = null,
        [Description("Symbol only: {parameterName: description} for the parameters to write; names exactly as in code_describe.")] Dictionary<string, string> parameters = null)
    {
        var (client, path, error) = await ProjectAsync(project);
        if (error != null) return error;
        if (string.IsNullOrWhiteSpace(symbol) == string.IsNullOrWhiteSpace(file)) return "Give either `symbol` or `file`, exactly one.";
        string symbolId = null;
        if (!string.IsNullOrWhiteSpace(symbol))
        {
            var id = await ResolveSingleIdAsync(client, path, symbol);
            if (id.Error != null) return id.Error;
            symbolId = id.Id;
        }
        try
        {
            var payload = new { projectPath = path, path = file, symbolId, summary, returnsDescription, remarks, parameters, writtenBy = "code_set_description" };
            var content = new StringContent(JsonSerializer.Serialize(payload), System.Text.Encoding.UTF8, "application/json");
            var resp = await client.PostAsync("/api/codegraph/set-description", content);
            var body = await resp.Content.ReadAsStringAsync();
            await LogToolCall("code_set_description", project, symbol ?? file, body);
            return resp.IsSuccessStatusCode ? body : $"Error: MdExplorer answered {(int)resp.StatusCode}: {body}";
        }
        catch (HttpRequestException ex)
        {
            return $"Error connecting to MdExplorer: {ex.Message}";
        }
        catch (TaskCanceledException)
        {
            return NoAnswerInTime("code_set_description");
        }
    }

    private async Task<string> PostAsync(HttpClient client, string url, object payload, string toolName, string project, string request)
    {
        try
        {
            var content = new StringContent(JsonSerializer.Serialize(payload), System.Text.Encoding.UTF8, "application/json");
            var resp = await client.PostAsync(url, content);
            var body = await resp.Content.ReadAsStringAsync();
            await LogToolCall(toolName, project, request, body);
            return resp.IsSuccessStatusCode ? body : $"Error: MdExplorer answered {(int)resp.StatusCode}: {body}";
        }
        catch (HttpRequestException ex)
        {
            return $"Error connecting to MdExplorer: {ex.Message}";
        }
        catch (TaskCanceledException)
        {
            return NoAnswerInTime(toolName);
        }
    }

    private const string RuleShape =
        "Rule JSON: {\"id\": \"lowercase-dashes\", \"description\": \"what it does, plain words for the user\", " +
        "\"call\": {\"callee\": \"methodName\", \"argument\": 0}, " +
        "\"split\": {\"separator\": \".\", \"at\": \"last\"|\"first\"} (optional: the string is owner+separator+method), " +
        "\"owner\": {\"from\": \"symbol\" ({\"languages\": [\"plsql\"], \"ignoreCase\": true}: the WHOLE string names a symbol of another language — a database procedure, " +
        "a query of a file — found by name or by the qualified name after the file, e.g. PKG.PROC; no split, no aliasMap) | \"string\" (the part before the separator) | \"pairedCall\" (the string of another call in the same method, " +
        "written before it or in its receiver: {\"pairedCall\": {\"callee\": \"x\", \"argument\": 0}}) | \"class\" ({\"class\": \"qualified.Name\"}) | " +
        "\"page\" (the string names a PAGE of the project's page dialect, not a method: e.g. the page shown after the call; matched by file name or path end), " +
        "\"aliasMap\": \"project-relative/path.properties\" (optional: alias=qualified.ClassName)}, " +
        "\"excludePrefixes\": [\"redirect:\"] (optional)}. " +
        "REGISTRATION rule (an abstraction resolved elsewhere: DI binding, @ImplementedBy, @Provides, a registry with X.class): " +
        "{\"id\": \"…\", \"kind\": \"registration\", \"description\": \"…\", \"anchor\": {\"call\": \"to\"} | {\"annotation\": \"ImplementedBy\"}, " +
        "\"abstraction\": {\"from\": …}, \"implementation\": {\"from\": …}} with from = \"argument\" ({\"argument\": 0}: an X.class / typeof(X) / GetType(X) of the anchor call; " +
        "or {\"generic\": 0}: a generic argument written in the call, C# AddScoped<IFoo, Foo>() / VB AddScoped(Of IFoo, Foo)(); in chain too) | " +
        "\"chain\" ({\"callee\": \"bind\", \"argument\": 0}: an X.class of a call further down the anchor's chain) | \"annotated\" (the annotated symbol) | " +
        "\"returnType\" (of the annotated method) | \"annotationArgument\" ({\"element\": \"value\"}); edges `resolvesTo`. " +
        "ANY rule may add \"describe\": \"one specific question\" that MdExplorer asks the LLM for each linked point during «Describe with Mark»; " +
        "the answer becomes the edge's description. Unknown fields are an error.";

    [McpServerTool, Description(
        "Dry-run an ENRICHMENT RULE for the code graph. Use it when, answering the user (or when the user asks what the graph lacked), a call chain " +
        "stops at an abstraction whose implementation is registered elsewhere (registration rule), or at a STRING that names a method " +
        "(e.g. setX(\"methodName\"), submit('alias.method'), a dispatcher that picks the method by name): the parser cannot see that link. " +
        "A rule declares the convention; MdExplorer applies it to every recorded fact (calls with string or X.class arguments, chains, annotations) " +
        "and adds `dispatches` or `resolvesTo` edges. " +
        "Nothing is written. Returns: callSites, notLiteral, excluded, resolved, unresolved, outsideGraph (registration: an end is a library class, not counted against the rule), missCounts (why points were not linked), " +
        "missExamples, contexts (folders by number of calls), edgeCount, accepted + rejectReasons (MdExplorer rejects rules that link under 60%), " +
        "and `sample`: up to 5 linked calls spread over the list. Fix the rule and retry until accepted; then OPEN EACH SAMPLE CALL in the source " +
        "(path:line) and check the target is really the method executed, before code_rule_propose. " + RuleShape)]
    public async Task<string> code_rule_try(
        [Description("Project name.")] string project,
        [Description("The rule, as a JSON object.")] JsonElement rule)
    {
        var (client, path, error) = await ProjectAsync(project);
        if (error != null) return error;
        return await PostAsync(client, "/api/codegraph/rules/try", new { projectPath = path, rule }, "code_rule_try", project, rule.GetRawText());
    }

    [McpServerTool, Description(
        "Withdraw an enrichment rule that the check against the source proved wrong and that cannot be corrected: the rule and ALL the edges it made " +
        "leave the graph (the edges of the parser stay). Only after the user agreed in this conversation, and only for a rule listed by code_rules. " +
        "To CORRECT a rule do not remove it: propose it again with the same id (code_rule_try, code_rule_propose). The rule file travels with Git, " +
        "so it can be recovered from the history. Tell the user which rule was withdrawn and why.")]
    public async Task<string> code_rule_remove(
        [Description("Project name.")] string project,
        [Description("The id of the rule, as in code_rules.")] string ruleId,
        [Description("Why it is wrong: what the source does at the points you opened, in plain words.")] string reason)
    {
        var (client, path, error) = await ProjectAsync(project);
        if (error != null) return error;
        if (string.IsNullOrWhiteSpace(reason)) return "reason is required: say what the source does at the points you opened.";
        return await PostAsync(client, "/api/codegraph/rules/remove", new { projectPath = path, ruleId, reason, removedBy = "MarkAgent" }, "code_rule_remove", project, ruleId);
    }

    [McpServerTool, Description(
        "Propose to the USER the programs (source files) to analyse so the graph can answer: a button «Analyse these programs» appears " +
        "in the MarkAgent tab, and each opens the preview of the file's dependency closure (the files it uses, and those they use), where " +
        "the user prunes, chooses implementations and confirms. Use it after «what would you have needed in the graph?» when the gap is " +
        "code that is NOT analysed yet (a caller, a library, a service in another folder): propose the 1-5 files that carry the answer, " +
        "lowest level first, with logical paths ('@alias/dir/file' or project-relative). You never analyse yourself. Refused if a file " +
        "does not exist or has no language of the project. Tell the user the proposal is waiting in the tab.")]
    public async Task<string> code_analysis_propose(
        [Description("Project name.")] string project,
        [Description("The files to start from (logical paths), 1-5.")] List<string> seeds,
        [Description("Why they are needed, in plain words for the user (the question they answer).")] string reason)
    {
        var (client, path, error) = await ProjectAsync(project);
        if (error != null) return error;
        return await PostAsync(client, "/api/codegraph/seeds/propose", new { projectPath = path, seeds = seeds ?? new List<string>(), reason, proposedBy = "MarkAgent" },
            "code_analysis_propose", project, string.Join(", ", seeds ?? new List<string>()));
    }

    [McpServerTool, Description(
        "Propose an enrichment rule (already accepted by code_rule_try) to the USER: they see «Improve the graph» in the MarkAgent tab, a wizard " +
        "with the problem, where to apply it, the checks and a yes/no. You never apply it yourself and never write files under .mde-code. " +
        "Refused unless every call in code_rule_try's `sample` is in `sampleChecks` with ok=true (you opened it in the source). " +
        "`problem`: the gap in the graph and what the user could not get because of it, in plain words (the user may not be technical). " +
        "`furtherAnalyses`: other analyses this problem suggests (e.g. page → servlet → controller, profile conditions), kept in a shared list " +
        "for later; they do not start by themselves. Tell the user the proposal is waiting in the tab. " + RuleShape)]
    public async Task<string> code_rule_propose(
        [Description("Project name.")] string project,
        [Description("The rule, as a JSON object (the same accepted by code_rule_try).")] JsonElement rule,
        [Description("The problem the rule solves, in plain words for the user.")] string problem,
        [Description("One per sample call: {\"path\": \"…\", \"line\": 12, \"ok\": true, \"note\": \"what you saw\"}.")] List<Dictionary<string, JsonElement>> sampleChecks,
        [Description("Optional: [{\"title\": \"…\", \"description\": \"…\"}] further analyses suggested by this problem.")] List<Dictionary<string, string>> furtherAnalyses = null)
    {
        var (client, path, error) = await ProjectAsync(project);
        if (error != null) return error;
        var checks = (sampleChecks ?? new()).Select(c => new
        {
            path = c.TryGetValue("path", out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() : null,
            line = c.TryGetValue("line", out var l) && l.ValueKind == JsonValueKind.Number ? l.GetInt32() : 0,
            ok = c.TryGetValue("ok", out var o) && o.ValueKind == JsonValueKind.True,
            note = c.TryGetValue("note", out var n) && n.ValueKind == JsonValueKind.String ? n.GetString() : null,
        }).ToList();
        var analyses = (furtherAnalyses ?? new()).Select(a => new { title = a.GetValueOrDefault("title"), description = a.GetValueOrDefault("description") }).ToList();
        return await PostAsync(client, "/api/codegraph/rules/propose",
            new { projectPath = path, rule, problem, sampleChecks = checks, furtherAnalyses = analyses, proposedBy = "MarkAgent (code_rule_propose)" },
            "code_rule_propose", project, rule.GetRawText());
    }

    [McpServerTool, Description(
        "The project's active enrichment rules (approved by the user, shared with Git) and the list of further analyses proposed so far. " +
        "Edges made by rules have relation `dispatches` (dispatch rules) or `resolvesTo` (registration rules) and confidence `rule`.")]
    public async Task<string> code_rules([Description("Project name.")] string project)
    {
        var (client, path, error) = await ProjectAsync(project);
        if (error != null) return error;
        return await GetAsync(client, Q(path, "rules"), "code_rules", project, "");
    }

    private const string DialectShape =
        "A PAGE DIALECT is a language.yml (YAML) for server-side HTML pages with directives: " +
        "schema: 1 / id: lowercase-dashes / name: … / version: 1 / extensions: [.template] / template: { " +
        "directive: a regex for ONE directive with the named group (?<word>…) and optionally (?<arg>…), e.g. '\\$(?<word>[A-Za-z_]+)(?:\\[(?<arg>[^\\]]*)\\])?\\$'; " +
        "include: [words whose argument is another page]; " +
        "blocks: [{open: if, close: endif, else: [else], guard: true}, {open: switch, close: endswitch, cases: [case], guard: true}, {open: loop, close: endloop}] }. " +
        "guard: true = the argument is a CONDITION on what the block contains (controls and includes get code:guard). " +
        "MdExplorer reads the HTML itself: elements with on…= or href=\"javascript:\" become `control` symbols, inline <script> functions become " +
        "`function`, their JS calls become call sites (rules can link them), <script src> becomes `imports`. Unknown fields are an error. " +
        "RECOGNIZER FORM, for pages where server code and HTML mix (Razor .cshtml, JSP, Thymeleaf…), alone or with the directive form: " +
        "template: { dynamic: regex that makes a string server-written (e.g. '@[A-Za-z(]'), events: [attribute-name regexes, default '^on.+$'; " +
        "Angular '^\\(.+\\)$'], recognizers: [ {role: include, match: '…(?<arg>page)…'}, {role: open, match: '@if\\s*\\((?<arg>.+?)\\)\\s*\\{', " +
        "close: brace, guard: true}, {role: else, match: '\\belse\\s*\\{', close: brace}, {id: endif, role: close, match: …} with " +
        "{role: open, …, close: endif}, {role: case, match: '…(?<arg>…)…'}, {role: call, match: 'asp-controller=\"(?<a0>[^\"]+)\"\\s+asp-action=\"(?<a1>[^\"]+)\"', " +
        "callee: asp-action} ] }. close: brace = the block ends at the brace matching the first { of the match; close: element = the block is " +
        "the element whose tag contains the match, up to its end tag (Angular {role: open, match: '\\*ngIf=\"(?<arg>[^\";]+)(?:;\\s*then\\s+(?<then>\\w+))?(?:;?\\s*else\\s+(?<else>\\w+))?\\s*\"', close: element, guard: true}). " +
        "role: named = a block with a name (group name, close: brace or element) that holds for whoever names it: an open with guard and the " +
        "group else gives it the negated condition, the group then the condition itself (Angular {role: named, match: '<ng-template\\b[^>]*?#(?<name>\\w+)', close: element}). " +
        "A call recognized inside a tag makes that element a control; its strings (groups a0…a9) become a call site that an enrichment rule can link. " +
        "ANGULAR: MdExplorer links by itself the component to its templateUrl page (renders), a template call like (click)=\"save()\" to the " +
        "component's method, and a call recognizer with callee: selector (e.g. match: '<(?<a0>app-[\\w-]+)') to the component with that " +
        "selector (instantiates). " +
        "CODE-BEHIND (ASP.NET Web Forms and the like): three call recognizers MdExplorer links by itself to the C#/VB class of the page — " +
        "callee: codebehind with the class in a0 (e.g. match: 'Inherits=\"(?<a0>[\\w.]+)\"'): the class renders the page; callee: handler with the method in a0 " +
        "(e.g. match: '\\bOn[A-Z]\\w*=\"(?<a0>\\w+)\"'): the control calls that method of the page's class; callee: autowire (e.g. match: " +
        "'AutoEventWireup=\"(?<a0>true)\"'): the page calls the Page_… methods of its class. " +
        "Inline templates (Angular template: `…` in the .ts): template.inline = {extensions: [.ts], match: 'template\\s*:\\s*`(?<body>[^`]*)`'}: " +
        "the group body is a page of the dialect, path '<file>.ts#template', with the lines of the .ts; the .ts stays TypeScript. " +
        "A line-based language (blocks/labels/references instead of template) uses the same tools.";

    [McpServerTool, Description(
        "Dry-run a LANGUAGE for the code graph, usually a PAGE DIALECT. Use it when, answering the user, you need the pages (server-side HTML " +
        "templates with directives like $include[x]$ or $if[X]$) and the graph has no node for them (MdExplorer skips extensions it does not know). " +
        "Read a few pages first and write the dialect from what you see. Nothing is written. Returns: files and folders found, symbolsByKind, " +
        "edgesByRelation, pages (controls, guardedControls, functions, callSites, includes/includesResolved/dynamicIncludes, unresolvedIncludes, " +
        "words, unknownWords with an example place), warnings, notes, accepted + rejectReasons (MdExplorer rejects a language that finds nothing, " +
        "resolves under 60% of includes, or warns on over 10% of files), and `sample`: up to 5 files with the facts found. Fix and retry until " +
        "accepted and the notes are explained; then OPEN EACH SAMPLE FILE and check the facts, before code_language_propose. " + DialectShape)]
    public async Task<string> code_language_try(
        [Description("Project name.")] string project,
        [Description("The full text of language.yml.")] string definition)
    {
        var (client, path, error) = await ProjectAsync(project);
        if (error != null) return error;
        return await PostAsync(client, "/api/codegraph/languages/try", new { projectPath = path, definition }, "code_language_try", project, definition);
    }

    [McpServerTool, Description(
        "Propose a language (already accepted by code_language_try) to the USER: they see «Improve the graph» in the MarkAgent tab, a wizard with " +
        "the problem, the numbers, your checks and a yes/no; on yes MdExplorer writes .mde-languages/<id>/ (shared with Git) and re-analyzes the " +
        "folders. You never write that folder yourself. Refused unless every file in code_language_try's `sample` is in `sampleChecks` with ok=true. " +
        "`problem`: what the graph could not tell the user about these pages, in plain words (the user may not be technical). " +
        "`furtherAnalyses`: what this makes possible next (e.g. a rule from a page action to the controller method), kept in a shared list. " +
        "Tell the user the proposal is waiting in the tab. " + DialectShape)]
    public async Task<string> code_language_propose(
        [Description("Project name.")] string project,
        [Description("The full text of language.yml (the same accepted by code_language_try).")] string definition,
        [Description("The problem the language solves, in plain words for the user.")] string problem,
        [Description("One per sample file: {\"path\": \"…\", \"ok\": true, \"note\": \"what you saw\"}.")] List<Dictionary<string, JsonElement>> sampleChecks,
        [Description("Optional: [{\"title\": \"…\", \"description\": \"…\"}] further analyses suggested by this problem.")] List<Dictionary<string, string>> furtherAnalyses = null)
    {
        var (client, path, error) = await ProjectAsync(project);
        if (error != null) return error;
        var checks = (sampleChecks ?? new()).Select(c => new
        {
            path = c.TryGetValue("path", out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() : null,
            ok = c.TryGetValue("ok", out var o) && o.ValueKind == JsonValueKind.True,
            note = c.TryGetValue("note", out var n) && n.ValueKind == JsonValueKind.String ? n.GetString() : null,
        }).ToList();
        var analyses = (furtherAnalyses ?? new()).Select(a => new { title = a.GetValueOrDefault("title"), description = a.GetValueOrDefault("description") }).ToList();
        return await PostAsync(client, "/api/codegraph/languages/propose",
            new { projectPath = path, definition, problem, sampleChecks = checks, furtherAnalyses = analyses, proposedBy = "MarkAgent (code_language_propose)" },
            "code_language_propose", project, definition);
    }

    /// <summary>Un id già dato passa com'è; un nome si risolve, e se i candidati sono più d'uno si chiede di scegliere.</summary>
    private async Task<(string Id, string Error)> ResolveSingleIdAsync(HttpClient client, string projectPath, string symbol)
    {
        if (string.IsNullOrWhiteSpace(symbol)) return (null, "symbol is required.");
        var body = await GetAsync(client, Q(projectPath, $"symbols/resolve?q={Uri.EscapeDataString(symbol.Trim())}&limit=10"), "code_resolve", "", symbol);
        if (!body.TrimStart().StartsWith("[")) return (null, body);
        try
        {
            using var doc = JsonDocument.Parse(body);
            var items = doc.RootElement.EnumerateArray().ToList();
            if (items.Count == 0) return (null, $"No symbol matches '{symbol}'. Try code_find_symbol with a fragment.");
            if (items.Count == 1) return (items[0].GetProperty("id").GetString(), null);
            var exact = items.Where(i => string.Equals(i.GetProperty("qualifiedName").GetString(), symbol.Trim(), StringComparison.Ordinal)).ToList();
            if (exact.Count == 1) return (exact[0].GetProperty("id").GetString(), null);
            var names = string.Join("\n", items.Select(i => $"  - {i.GetProperty("id").GetString()}  {i.GetProperty("kind").GetString()}  {i.GetProperty("qualifiedName").GetString()}  ({i.GetProperty("path").GetString()}:{i.GetProperty("lineStart")})"));
            return (null, $"'{symbol}' is ambiguous ({items.Count} candidates). Call again with one of these ids:\n{names}");
        }
        catch (JsonException) { return (null, "Unexpected answer from MdExplorer: " + body); }
    }
}
