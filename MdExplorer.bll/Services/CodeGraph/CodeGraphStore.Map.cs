using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using static MdExplorer.Features.Services.CodeGraph.CodeGraphIris;
using static MdExplorer.Features.Services.CodeGraph.SparqlResults;

namespace MdExplorer.Features.Services.CodeGraph
{
    /// <summary>
    /// La mappa per livelli (vista guidata, passo 2 del 14/10/2026). Un livello alla volta: i programmi del progetto, oppure
    /// le sottocartelle di una cartella; le frecce sono SOMMATE fra le parti, e la somma la fa Fuseki (GROUP BY sulla
    /// prima cartella sotto quella corrente), così anche con 15.000 file arrivano poche righe. Senza <c>contains</c>
    /// (struttura) né <c>imports</c> (rumore: due parti lontane «collegate» da un import comune).
    /// </summary>
    public sealed partial class CodeGraphStore
    {
        /// <summary>Quante parti si disegnano al massimo: le altre vanno in «+N altre».</summary>
        public const int MapMaxGroups = 24;
        private const string RelationFilter = "?rel != \"contains\" && ?rel != \"imports\"";
        private const string OutsideMarker = "__OUT__";

        /// <summary>Quanti file in una domanda sulle frecce di una parte (<see cref="MapPartLinksAsync"/>).</summary>
        internal const int MapFilesPerQuery = 200;
        /// <summary>
        /// Il tempo di una domanda della mappa. Somma frecce: non è una domanda breve, e chi guarda la pagina vede «Leggo…».
        /// Con i 15 secondi delle domande brevi un blocco di file molto collegati poteva ancora non starci (02/12/2026, utente).
        /// Chi chiama da MarkAgent resta dentro il suo tempo complessivo (<see cref="CodeQueryBudget"/>).
        /// </summary>
        private static readonly TimeSpan MapReadTimeout = TimeSpan.FromSeconds(60);

        public async Task<CodeGraphMap> MapAsync(string projectPath, string folder, IReadOnlyList<string> programs, CancellationToken ct = default)
        {
            var g = GraphsOf(projectPath);
            folder = (folder ?? string.Empty).Replace('\\', '/').Trim('/');
            return folder.Length == 0 ? await ProgramsMapAsync(projectPath, g, programs, links: true, ct) : await FolderMapAsync(g, folder, ct);
        }

        public async Task<CodeGraphMap> MapPartsAsync(string projectPath, string folder, IReadOnlyList<string> programs, CancellationToken ct = default)
        {
            var g = GraphsOf(projectPath);
            folder = (folder ?? string.Empty).Replace('\\', '/').Trim('/');
            return folder.Length == 0 ? await ProgramsMapAsync(projectPath, g, programs, links: false, ct) : (await FolderLevelAsync(g, folder, ct)).Map;
        }

        public async Task<List<CodeGraphMapLink>> MapPartLinksAsync(string projectPath, string folder, string part, IReadOnlyList<string> programs, CancellationToken ct = default)
            => (await MapPartLinksCoreAsync(projectPath, folder, part, null, programs, ct)).Links;

        public Task<CodeGraphMapPartLinks> MapPartLinksBlockAsync(string projectPath, string folder, string part, int block, IReadOnlyList<string> programs, CancellationToken ct = default)
            => MapPartLinksCoreAsync(projectPath, folder, part, block, programs, ct);

        /// <summary>
        /// Le frecce di una parte: di tutti i suoi file (<paramref name="block"/> null), o di un blocco solo. I blocchi sono i
        /// file della parte in ordine, <see cref="MapFilesPerQuery"/> per volta: la somma dei blocchi è la risposta intera.
        /// </summary>
        private async Task<CodeGraphMapPartLinks> MapPartLinksCoreAsync(string projectPath, string folder, string part, int? block, IReadOnlyList<string> programs, CancellationToken ct)
        {
            var g = GraphsOf(projectPath);
            folder = (folder ?? string.Empty).Replace('\\', '/').Trim('/');
            part = (part ?? string.Empty).Trim();
            List<string> files;          // i file della parte
            Func<string, string> classify;   // in SPARQL: dal percorso di un file alla chiave della sua parte
            Func<string, string> idOf;   // dalla chiave all'id della parte nel disegno; null = di nessuna parte di questo livello
            if (folder.Length == 0)
            {
                if (!programs.Contains(part, StringComparer.Ordinal))
                    throw new ArgumentException(UiText.Say($"«{part}» non è un programma del progetto.", $"“{part}” is not a program of the project."));
                // il programma di un file: il prefisso più lungo («src/Acme.Core» prima di «src»), come nella somma su tutto
                var byLength = programs.OrderByDescending(p => p.Length).ToList();
                string OwnerOf(string path) => byLength.FirstOrDefault(p => path.StartsWith(p.TrimEnd('/') + "/", StringComparison.Ordinal));
                var all = await RowsAsync($"SELECT ?p WHERE {{ GRAPH {g.DataIri} {{ ?f a code:File ; code:path ?p }} }}", MapReadTimeout, ct);
                files = all.Select(r => Str(r, "p")).Where(p => p != null && OwnerOf(p) == part).Distinct(StringComparer.Ordinal).ToList();
                classify = v => ProgramOwner(programs, v);
                idOf = key => string.IsNullOrEmpty(key) ? null : key;
            }
            else
            {
                var level = await FolderLevelAsync(g, folder, ct);
                if (!level.FilesOf.TryGetValue(part, out files))
                    throw new ArgumentException(UiText.Say($"«{part}» non è una parte di «{level.Map.Folder}».", $"“{part}” is not a part of “{level.Map.Folder}”."));
                var prefix = Lit(level.Map.Folder + "/");
                classify = v => $"IF(STRSTARTS({v}, {prefix}), IF(CONTAINS(STRAFTER({v}, {prefix}), \"/\"), STRBEFORE(STRAFTER({v}, {prefix}), \"/\"), \"\"), \"{OutsideMarker}\")";
                idOf = level.IdOf;
            }

            // Mai una domanda su tutte le frecce: si parte dall'elenco esatto dei file della parte, a blocchi, e i blocchi si
            // sommano qui (02/12/2026, dal cliente: la mappa intera scadeva a 15 secondi, e anche una cartella di 13 file costava
            // quanto il progetto perché il filtro sul percorso leggeva comunque tutto il grafo).
            var sum = new CodeGraphMap();
            var chunks = files.OrderBy(f => f, StringComparer.Ordinal).Chunk(MapFilesPerQuery).ToList();
            if (block is int only && (only < 0 || only >= Math.Max(chunks.Count, 1)))
                throw new ArgumentException(UiText.Say($"«{part}» ha {chunks.Count} blocchi di file: il blocco {only} non c'è.", $"“{part}” has {chunks.Count} blocks of files: there is no block {only}."));
            foreach (var chunk in block is int one ? chunks.Skip(one).Take(1) : chunks)
            {
                ct.ThrowIfCancellationRequested();
                var values = string.Join(" ", chunk.Select(Lit));
                // dalla parte verso le altre: le frecce che partono dai suoi file
                var outgoing = await RowsAsync(
                    $"SELECT ?other ?rel ?conf (COUNT(?e) AS ?n) WHERE {{ GRAPH {g.DataIri} {{ VALUES ?sp {{ {values} }} " +
                    "?e code:path ?sp ; a code:Edge ; code:relation ?rel ; code:confidence ?conf0 ; code:target ?t . " + EffectiveConfidence +
                    $"FILTER({RelationFilter}) ?t code:path ?tp . BIND({classify("?tp")} AS ?other) }} }} GROUP BY ?other ?rel ?conf", MapReadTimeout, ct);
                foreach (var r in outgoing)
                {
                    var to = idOf(Str(r, "other"));
                    if (to == null || to == part) continue;
                    AddLink(sum, part, to, Str(r, "rel"), Str(r, "conf"), Count(r, "n"));
                }
                // dalle altre verso la parte: le frecce che arrivano ai simboli dei suoi file
                var incoming = await RowsAsync(
                    $"SELECT ?other ?rel ?conf (COUNT(?e) AS ?n) WHERE {{ GRAPH {g.DataIri} {{ VALUES ?tp {{ {values} }} " +
                    "?t code:path ?tp . ?e code:target ?t ; a code:Edge ; code:relation ?rel ; code:confidence ?conf0 ; code:path ?sp . " + EffectiveConfidence +
                    $"FILTER({RelationFilter}) BIND({classify("?sp")} AS ?other) }} }} GROUP BY ?other ?rel ?conf", MapReadTimeout, ct);
                foreach (var r in incoming)
                {
                    var from = idOf(Str(r, "other"));
                    if (from == null || from == part) continue;
                    AddLink(sum, from, part, Str(r, "rel"), Str(r, "conf"), Count(r, "n"));
                }
            }
            return new CodeGraphMapPartLinks { Part = part, Block = block, Blocks = chunks.Count, Links = sum.Links };
        }

        /// <summary>
        /// In SPARQL: il programma di un percorso, prima i prefissi più lunghi («src/Acme.Core» prima di «src»); stringa vuota se
        /// di nessuno. L'IF più esterno è l'ultimo aggiunto: i programmi si aggiungono dal più corto al più lungo. Fino al
        /// 02/12/2026 l'ordine era l'inverso, e i file di un programma dentro un altro contavano per quello esterno.
        /// </summary>
        private static string ProgramOwner(IReadOnlyList<string> programs, string variable) => programs.OrderBy(p => p.Length).ThenBy(p => p, StringComparer.Ordinal)
            .Aggregate("\"\"", (inner, p) => $"IF(STRSTARTS({variable}, {Lit(p.TrimEnd('/') + "/")}), {Lit(p)}, {inner})");

        private async Task<CodeGraphMap> ProgramsMapAsync(string projectPath, ProjectGraphs g, IReadOnlyList<string> programs, bool links, CancellationToken ct)
        {
            var map = new CodeGraphMap { Level = "programs", Folder = string.Empty };
            foreach (var p in programs)
            {
                var c = await ProgramCountsAsync(projectPath, p, ct);
                map.Groups.Add(new CodeGraphMapGroup { Id = p, Label = p, Kind = "program", Folder = p, Files = c.Files, Symbols = c.Symbols });
                map.Files += c.Files; map.Symbols += c.Symbols;
            }
            if (links && programs.Count > 1)
            {
                // un passaggio solo sugli archi: a quale programma appartiene ciascun capo lo dice un IF annidato, prima i
                // prefissi più lunghi («src/Acme.Core» prima di «src»); con VALUES × VALUES ogni arco si provava con ogni
                // coppia (5,7 s su 385 file, 14/10/2026)
                string Owner(string variable) => ProgramOwner(programs, variable);
                var rows = await RowsAsync(
                    $"SELECT ?a ?b ?rel ?conf (COUNT(?e) AS ?n) WHERE {{ GRAPH {g.DataIri} {{ " +
                    "?e a code:Edge ; code:relation ?rel ; code:confidence ?conf0 ; code:path ?sp ; code:target ?t . ?t code:path ?tp . " + EffectiveConfidence +
                    $"FILTER({RelationFilter}) BIND({Owner("?sp")} AS ?a) BIND({Owner("?tp")} AS ?b) " +
                    "FILTER(?a != \"\" && ?b != \"\" && ?a != ?b) } } GROUP BY ?a ?b ?rel ?conf", MapReadTimeout, ct);
                foreach (var r in rows)
                    AddLink(map, Str(r, "a"), Str(r, "b"), Str(r, "rel"), Str(r, "conf"), Count(r, "n"));
            }
            return map;
        }

        /// <summary>Un livello dentro una cartella: le parti con i loro numeri (senza frecce) e i file di ogni parte.</summary>
        private sealed class MapFolderLevel
        {
            public CodeGraphMap Map;
            /// <summary>Id della parte → percorsi dei suoi file; «+N altre» ha i file di tutte le cartelle raccolte.</summary>
            public Dictionary<string, List<string>> FilesOf = new(StringComparer.Ordinal);
            /// <summary>Dal primo segmento sotto la cartella (o <see cref="OutsideMarker"/>) all'id della parte; null se non c'è.</summary>
            public Func<string, string> IdOf;
        }

        private async Task<MapFolderLevel> FolderLevelAsync(ProjectGraphs g, string folder, CancellationToken ct)
        {
            // i file sotto la cartella: da qui la compattazione e i gruppi (percorso, simboli)
            var files = (await RowsAsync(
                $"SELECT ?p ?n WHERE {{ GRAPH {g.DataIri} {{ ?f a code:File ; code:path ?p ; code:symbolCount ?n . FILTER(STRSTARTS(?p, {Lit(folder + "/")})) }} }}", MapReadTimeout, ct))
                .Select(r => (Path: Str(r, "p"), Symbols: Count(r, "n"))).ToList();

            // una catena di cartelle con un figlio solo e nessun file (src/main/java/com/acme) si attraversa da sola
            var current = folder;
            while (files.Count > 0)
            {
                var rels = files.Select(f => f.Path.Substring(current.Length + 1)).ToList();
                if (rels.Any(r => !r.Contains('/'))) break;
                var first = rels.Select(r => r.Substring(0, r.IndexOf('/'))).Distinct().ToList();
                if (first.Count != 1) break;
                current += "/" + first[0];
            }
            var map = new CodeGraphMap { Level = "folders", Folder = current, Files = files.Count, Symbols = files.Sum(f => f.Symbols) };
            var level = new MapFolderLevel { Map = map, IdOf = _ => null };
            if (files.Count == 0) return level;

            // un gruppo per sottocartella (anche lei compattata: «main/java/com/acme»), più i file sciolti qui
            var segOf = new Dictionary<string, string>(StringComparer.Ordinal);   // primo segmento → id del gruppo
            var groups = new Dictionary<string, CodeGraphMapGroup>(StringComparer.Ordinal);
            foreach (var bySeg in files.GroupBy(f => FirstSegment(f.Path.Substring(current.Length + 1))))
            {
                CodeGraphMapGroup group;
                if (bySeg.Key.Length == 0)
                    group = new CodeGraphMapGroup { Id = "__files", Kind = "files", Folder = null, Label = string.Empty };
                else
                {
                    var deep = CommonDirectory(bySeg.Select(f => f.Path.Substring(current.Length + 1)).ToList());
                    group = new CodeGraphMapGroup { Id = current + "/" + deep, Kind = "folder", Folder = current + "/" + deep, Label = deep };
                }
                group.Files = bySeg.Count(); group.Symbols = bySeg.Sum(f => f.Symbols);
                groups[group.Id] = group;
                segOf[bySeg.Key] = group.Id;
                level.FilesOf[group.Id] = bySeg.Select(f => f.Path).ToList();
            }

            // le più grandi si disegnano, le altre vanno insieme in «+N altre»
            var kept = groups.Values.OrderByDescending(x => x.Kind == "files" ? int.MaxValue : x.Files).ThenBy(x => x.Id, StringComparer.Ordinal).Take(MapMaxGroups).ToList();
            var keptIds = kept.Select(x => x.Id).ToHashSet(StringComparer.Ordinal);
            var rest = groups.Values.Where(x => !keptIds.Contains(x.Id)).ToList();
            map.Groups.AddRange(kept);
            if (rest.Count > 0)
            {
                map.HiddenGroups = rest.Count;
                map.More = rest.OrderByDescending(x => x.Files).ThenBy(x => x.Id, StringComparer.Ordinal).ToList();
                map.Groups.Add(new CodeGraphMapGroup { Id = "__more", Kind = "more", Label = rest.Count.ToString(), Files = rest.Sum(x => x.Files), Symbols = rest.Sum(x => x.Symbols) });
            }
            string IdOf(string seg)
            {
                if (seg == OutsideMarker) return "__out";
                if (seg == null || !segOf.TryGetValue(seg, out var id)) return null;
                return keptIds.Contains(id) ? id : "__more";
            }
            if (rest.Count > 0)
            {
                level.FilesOf["__more"] = rest.SelectMany(x => level.FilesOf[x.Id]).ToList();
                foreach (var x in rest) level.FilesOf.Remove(x.Id);
            }
            level.IdOf = IdOf;
            return level;
        }

        private async Task<CodeGraphMap> FolderMapAsync(ProjectGraphs g, string folder, CancellationToken ct)
        {
            var level = await FolderLevelAsync(g, folder, ct);
            var map = level.Map;
            if (map.Files == 0) return map;
            var current = map.Folder;
            Func<string, string> IdOf = level.IdOf;

            var prefix = Lit(current + "/");
            var bind = "BIND(IF(CONTAINS(?ra, \"/\"), STRBEFORE(?ra, \"/\"), \"\") AS ?ga) ";
            // dall'interno: verso un'altra parte o fuori
            var outgoing = await RowsAsync(
                $"SELECT ?ga ?gb ?rel ?conf (COUNT(?e) AS ?n) WHERE {{ GRAPH {g.DataIri} {{ " +
                "?e a code:Edge ; code:relation ?rel ; code:confidence ?conf0 ; code:path ?sp ; code:target ?t . " + EffectiveConfidence +
                $"FILTER({RelationFilter} && STRSTARTS(?sp, {prefix})) ?t code:path ?tp . " +
                $"BIND(STRAFTER(?sp, {prefix}) AS ?ra) {bind}" +
                $"BIND(IF(STRSTARTS(?tp, {prefix}), STRAFTER(?tp, {prefix}), \"{OutsideMarker}/\") AS ?rb) " +
                "BIND(IF(CONTAINS(?rb, \"/\"), STRBEFORE(?rb, \"/\"), \"\") AS ?gb) } } GROUP BY ?ga ?gb ?rel ?conf", MapReadTimeout, ct);
            // da fuori verso l'interno
            var incoming = await RowsAsync(
                $"SELECT ?ga ?rel ?conf (COUNT(?e) AS ?n) WHERE {{ GRAPH {g.DataIri} {{ " +
                "?e a code:Edge ; code:relation ?rel ; code:confidence ?conf0 ; code:path ?sp ; code:target ?t . ?t code:path ?tp . " + EffectiveConfidence +
                $"FILTER({RelationFilter} && STRSTARTS(?tp, {prefix}) && !STRSTARTS(?sp, {prefix})) " +
                $"BIND(STRAFTER(?tp, {prefix}) AS ?ra) {bind}}} }} GROUP BY ?ga ?rel ?conf", MapReadTimeout, ct);

            foreach (var r in outgoing)
            {
                var from = IdOf(Str(r, "ga")); var to = IdOf(Str(r, "gb"));
                if (from == null || to == null || from == to) continue;   // dentro la stessa parte: non è una freccia di questo livello
                AddLink(map, from, to, Str(r, "rel"), Str(r, "conf"), Count(r, "n"));
            }
            foreach (var r in incoming)
            {
                var to = IdOf(Str(r, "ga"));
                if (to == null) continue;
                AddLink(map, "__out", to, Str(r, "rel"), Str(r, "conf"), Count(r, "n"));
            }
            if (map.Links.Any(l => l.From == "__out" || l.To == "__out"))
                map.Groups.Add(new CodeGraphMapGroup { Id = "__out", Kind = "outside", Label = string.Empty, Folder = ParentOf(current) });
            return map;
        }

        private static void AddLink(CodeGraphMap map, string from, string to, string relation, string confidence, int count)
        {
            var link = map.Links.FirstOrDefault(l => l.From == from && l.To == to);
            if (link == null) map.Links.Add(link = new CodeGraphMapLink { From = from, To = to });
            link.Count += count;
            link.ByRelation[relation] = link.ByRelation.GetValueOrDefault(relation) + count;
            link.ByConfidence[confidence] = link.ByConfidence.GetValueOrDefault(confidence) + count;
        }

        private static string FirstSegment(string rel) => rel.Contains('/') ? rel.Substring(0, rel.IndexOf('/')) : string.Empty;

        /// <summary>La cartella comune ai file (percorsi relativi, tutti dentro la stessa prima cartella): «main/java/com/acme».</summary>
        private static string CommonDirectory(List<string> rels)
        {
            var dirs = rels.Select(r => r.Split('/').SkipLast(1).ToArray()).ToList();
            var common = new List<string>();
            for (var i = 0; ; i++)
            {
                if (dirs.Any(d => d.Length <= i)) break;
                var seg = dirs[0][i];
                if (dirs.Any(d => d[i] != seg)) break;
                common.Add(seg);
            }
            return string.Join("/", common);
        }

        private static string ParentOf(string folder) => folder.Contains('/') ? folder.Substring(0, folder.LastIndexOf('/')) : string.Empty;
    }
}
