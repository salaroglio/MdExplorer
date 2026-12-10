using System;
using System.Collections.Generic;
using System.Linq;
using Markdig;
using Markdig.Extensions.Footnotes;
using Markdig.Extensions.Yaml;
using Markdig.Syntax;

namespace MdExplorer.Features.Services.SourceMapping
{
    /// <summary>
    /// Una parte cambiata di un documento markdown: i blocchi interi (o le voci di un elenco) che contengono una
    /// modifica, su tutti e due i lati. Le righe sono indici da 0 nei testi normalizzati di <see cref="MarkdownChanges"/>,
    /// estremi compresi; -1 quando da quel lato la parte non c'è.
    /// </summary>
    public sealed class MarkdownChangeRegion
    {
        /// <summary>La parte è fatta di voci dello stesso elenco: si trova dalle righe delle voci, non da marcatori.</summary>
        public bool ListItems { get; set; }
        public int OldStart { get; set; } = -1;
        public int OldEnd { get; set; } = -1;
        public int NewStart { get; set; } = -1;
        public int NewEnd { get; set; } = -1;
        /// <summary>Solo per le voci d'elenco: la riga d'inizio di ogni voce, nel vecchio e nel nuovo.</summary>
        public List<int> OldItemLines { get; set; } = new List<int>();
        public List<int> NewItemLines { get; set; } = new List<int>();
        /// <summary>
        /// Dove va, nel nuovo, una parte che lì non ha niente (tolta): prima del blocco o della voce che inizia a questa
        /// riga. Uguale al numero di righe del nuovo = in fondo al documento. -1 = non serve, o vale <see cref="NewAfterItem"/>.
        /// </summary>
        public int NewBefore { get; set; } = -1;
        /// <summary>Voci tolte in coda a un elenco: vanno dopo la voce che inizia a questa riga.</summary>
        public int NewAfterItem { get; set; } = -1;

        public bool HasOld => OldStart >= 0;
        public bool HasNew => NewStart >= 0;
        /// <summary>changed | added | removed.</summary>
        public string Kind => !HasOld ? "added" : !HasNew ? "removed" : "changed";
    }

    /// <summary>
    /// Righe cambiate che nella pagina non hanno un blocco loro (intestazione YAML, definizioni di link, note a piè di pagina),
    /// come testo: tutta la zona fra due blocchi, prima e dopo. Null dove da quel lato la zona non c'è.
    /// </summary>
    public sealed class MarkdownHiddenPart
    {
        public string OldText { get; set; }
        public string NewText { get; set; }
        /// <summary>changed | added | removed.</summary>
        public string Kind => OldText == null ? "added" : NewText == null ? "removed" : "changed";
    }

    public sealed class MarkdownChanges
    {
        public List<MarkdownChangeRegion> Regions { get; set; } = new List<MarkdownChangeRegion>();
        /// <summary>
        /// Sono cambiate anche righe che nella pagina non hanno un blocco loro: intestazione YAML, definizioni di link,
        /// note a piè di pagina. Non stanno in nessun riquadro: la vista lo dice e rimanda alla vista testuale.
        /// </summary>
        public bool HiddenChanges { get; set; }
        /// <summary>Quelle stesse righe, zona per zona, da mostrare come testo (10/12/2026).</summary>
        public List<MarkdownHiddenPart> HiddenParts { get; set; } = new List<MarkdownHiddenPart>();
        /// <summary>I due testi come sono stati confrontati: una riga per elemento, senza fine riga.</summary>
        public string[] OldLines { get; set; }
        public string[] NewLines { get; set; }
    }

    /// <summary>
    /// Trova le parti cambiate fra due versioni di un documento markdown. È un algoritmo esatto: confronto per righe
    /// (Myers) e confini dei blocchi di Markdig. Una modifica si allarga al blocco di primo livello che la contiene; i blocchi
    /// cambiati che si toccano fanno una parte sola finché fra loro non c'è una riga rimasta uguale (anche vuota);
    /// in un elenco di primo livello alla voce, quando le voci cambiate hanno accanto una voce rimasta uguale.
    /// </summary>
    public static class MarkdownChangeRegions
    {
        private sealed class Unit
        {
            public int Start;
            public int End;
            /// <summary>L'elenco di cui è una voce; null per un blocco intero.</summary>
            public Block List;
            public bool Touched;
            public int Peer = -1;
        }

        /// <exception cref="InvalidOperationException">Il documento è troppo grande o troppo diverso per il confronto: lo dice, non approssima.</exception>
        public static MarkdownChanges Compute(string oldText, string newText, MarkdownPipeline pipeline)
        {
            if (pipeline == null) throw new ArgumentNullException(nameof(pipeline));
            var oldNorm = Normalize(oldText);
            var newNorm = Normalize(newText);
            var oldLines = oldNorm.Split('\n');
            var newLines = newNorm.Split('\n');
            if (oldLines.Length > MarkdownSourceMapService.MaxLines || newLines.Length > MarkdownSourceMapService.MaxLines)
                throw new InvalidOperationException(UiText.Say(
                    $"Il documento supera le {MarkdownSourceMapService.MaxLines} righe: le parti cambiate non si calcolano. Usa la vista testuale.",
                    $"The document is over {MarkdownSourceMapService.MaxLines} lines: the changed parts cannot be computed. Use the text view."));

            var (oldToNew, newToOld) = MatchLines(oldLines, newLines);
            var oldDoc = Markdown.Parse(oldNorm, pipeline);
            var newDoc = Markdown.Parse(newNorm, pipeline);
            var oldStarts = LineStarts(oldNorm);
            var newStarts = LineStarts(newNorm);

            var whole = new HashSet<Block>();   // elenchi trattati come blocco intero
            while (true)
            {
                var oldUnits = Units(oldDoc, oldStarts, whole);
                var newUnits = Units(newDoc, newStarts, whole);
                Pair(oldUnits, newUnits, oldToNew, newToOld);
                var regions = Walk(oldUnits, newUnits, oldToNew, oldLines.Length, newLines.Length, out var toCollapse);
                if (toCollapse.Count > 0)
                {
                    foreach (var list in toCollapse) whole.Add(list);
                    continue;
                }
                var hidden = HiddenParts(oldUnits, newUnits, oldToNew, newToOld, oldLines, newLines);
                return new MarkdownChanges
                {
                    Regions = regions,
                    HiddenChanges = hidden.Count > 0,
                    HiddenParts = hidden,
                    OldLines = oldLines,
                    NewLines = newLines,
                };
            }
        }

        private static string Normalize(string text) => (text ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n');

        private static int[] LineStarts(string text)
        {
            var starts = new List<int> { 0 };
            for (var i = 0; i < text.Length; i++) if (text[i] == '\n') starts.Add(i + 1);
            return starts.ToArray();
        }

        private static int LineOf(int[] starts, int offset)
        {
            var index = Array.BinarySearch(starts, offset);
            return index >= 0 ? index : ~index - 1;
        }

        /// <summary>Per ogni riga, la riga uguale dell'altro testo, o -1.</summary>
        private static (int[] oldToNew, int[] newToOld) MatchLines(string[] a, string[] b)
        {
            var oldToNew = Enumerable.Repeat(-1, a.Length).ToArray();
            var newToOld = Enumerable.Repeat(-1, b.Length).ToArray();
            var prefix = 0;
            while (prefix < a.Length && prefix < b.Length && a[prefix] == b[prefix]) { oldToNew[prefix] = prefix; newToOld[prefix] = prefix; prefix++; }
            var suffix = 0;
            while (suffix < a.Length - prefix && suffix < b.Length - prefix && a[a.Length - 1 - suffix] == b[b.Length - 1 - suffix])
            {
                oldToNew[a.Length - 1 - suffix] = b.Length - 1 - suffix;
                newToOld[b.Length - 1 - suffix] = a.Length - 1 - suffix;
                suffix++;
            }
            var an = a.Length - prefix - suffix;
            var bm = b.Length - prefix - suffix;
            if (an == 0 || bm == 0) return (oldToNew, newToOld);

            var matched = MarkdownSourceMapService.MyersMatch(a, prefix, an, b, prefix, bm);
            if (matched == null)
                throw new InvalidOperationException(UiText.Say(
                    $"Le due versioni differiscono per più di {MarkdownSourceMapService.MaxDiffDistance} righe: le parti cambiate non si calcolano. Usa la vista testuale.",
                    $"The two versions differ by more than {MarkdownSourceMapService.MaxDiffDistance} lines: the changed parts cannot be computed. Use the text view."));
            foreach (var pair in matched) { oldToNew[pair.Key] = pair.Value; newToOld[pair.Value] = pair.Key; }
            return (oldToNew, newToOld);
        }

        /// <summary>I blocchi di primo livello che nella pagina si vedono; di un elenco, le sue voci (se non è trattato intero).</summary>
        private static List<Unit> Units(MarkdownDocument document, int[] starts, HashSet<Block> whole)
        {
            var units = new List<Unit>();
            foreach (var block in document)
            {
                if (block is YamlFrontMatterBlock || block is LinkReferenceDefinitionGroup || block is FootnoteGroup || block is BlankLineBlock) continue;
                if (block is ListBlock list && !whole.Contains(list) && list.Count > 0)
                {
                    foreach (var item in list) units.Add(UnitOf(item, starts, list));
                    continue;
                }
                units.Add(UnitOf(block, starts, null));
            }
            return units;
        }

        private static Unit UnitOf(Block block, int[] starts, Block list)
        {
            var start = block.Line;
            var end = block.Span.End >= 0 ? LineOf(starts, block.Span.End) : start;
            return new Unit { Start = start, End = Math.Max(start, end), List = list };
        }

        /// <summary>
        /// Un blocco è rimasto uguale quando ogni sua riga ha la riga uguale nell'altro testo, e quelle righe sono
        /// esattamente un blocco dello stesso tipo. Due paragrafi fusi togliendo una riga vuota non lo sono.
        /// </summary>
        private static void Pair(List<Unit> oldUnits, List<Unit> newUnits, int[] oldToNew, int[] newToOld)
        {
            foreach (var u in oldUnits) { u.Touched = true; u.Peer = -1; }
            foreach (var u in newUnits) { u.Touched = true; u.Peer = -1; }
            var newByStart = new Dictionary<int, int>();
            for (var j = 0; j < newUnits.Count; j++) newByStart[newUnits[j].Start] = j;

            for (var i = 0; i < oldUnits.Count; i++)
            {
                var o = oldUnits[i];
                var first = oldToNew[o.Start];
                if (first < 0 || !newByStart.TryGetValue(first, out var j)) continue;
                var n = newUnits[j];
                if (n.End - n.Start != o.End - o.Start || (o.List == null) != (n.List == null)) continue;
                var same = true;
                for (var k = 0; k <= o.End - o.Start && same; k++) same = oldToNew[o.Start + k] == n.Start + k;
                if (!same) continue;
                o.Touched = false; o.Peer = j;
                n.Touched = false; n.Peer = i;
            }
        }

        private static List<MarkdownChangeRegion> Walk(List<Unit> oldUnits, List<Unit> newUnits, int[] oldToNew, int oldLineCount, int newLineCount, out HashSet<Block> toCollapse)
        {
            toCollapse = new HashSet<Block>();
            var regions = new List<MarkdownChangeRegion>();
            int i = 0, j = 0;
            while (i < oldUnits.Count || j < newUnits.Count)
            {
                var oldSame = i < oldUnits.Count && !oldUnits[i].Touched;
                var newSame = j < newUnits.Count && !newUnits[j].Touched;
                if (oldSame && newSame)
                {
                    if (oldUnits[i].Peer != j)
                        throw new InvalidOperationException("MarkdownChangeRegions: blocchi uguali fuori passo fra le due versioni (errore interno).");
                    i++; j++; continue;
                }

                var oldRun = new List<Unit>();
                var newRun = new List<Unit>();
                while (i < oldUnits.Count && oldUnits[i].Touched) oldRun.Add(oldUnits[i++]);
                while (j < newUnits.Count && newUnits[j].Touched) newRun.Add(newUnits[j++]);
                if (oldRun.Count == 0 && newRun.Count == 0)
                    throw new InvalidOperationException("MarkdownChangeRegions: blocchi uguali fuori passo fra le due versioni (errore interno).");

                var before = i - oldRun.Count - 1 >= 0 && j - newRun.Count - 1 >= 0
                    ? (oldUnits[i - oldRun.Count - 1], newUnits[j - newRun.Count - 1]) : ((Unit, Unit)?)null;
                var after = i < oldUnits.Count && j < newUnits.Count ? (oldUnits[i], newUnits[j]) : ((Unit, Unit)?)null;
                var nextNewStart = j < newUnits.Count ? newUnits[j].Start : newLineCount;

                // 10/12/2026: i blocchi cambiati che si toccano si dividono dove li divide la vista testuale, cioè a una riga
                // rimasta uguale fra un blocco e l'altro (anche solo la riga vuota). Un blocco non si spezza, e nemmeno un elenco.
                var oldLo = i - oldRun.Count - 1 >= 0 ? oldUnits[i - oldRun.Count - 1].End + 1 : 0;
                var oldHi = i < oldUnits.Count ? oldUnits[i].Start - 1 : oldLineCount - 1;
                var cuts = Cuts(oldRun, newRun, oldToNew, oldLo, oldHi);
                for (var c = 0; c + 1 < cuts.Count; c++)
                {
                    var (p0, q0) = cuts[c];
                    var (p1, q1) = cuts[c + 1];
                    var oldPiece = oldRun.GetRange(p0 + 1, p1 - p0);
                    var newPiece = newRun.GetRange(q0 + 1, q1 - q0);
                    if (oldPiece.Count == 0 && newPiece.Count == 0) continue;
                    var first = c == 0;
                    var last = c + 2 == cuts.Count;
                    var pieceNext = q1 + 1 < newRun.Count ? newRun[q1 + 1].Start : nextNewStart;
                    Piece(oldPiece, newPiece, first ? before : null, last ? after : null, pieceNext, regions, toCollapse);
                }
            }
            return regions;
        }

        /// <summary>
        /// I punti dove una fila di blocchi cambiati si divide: (p, q) = dopo il blocco p del vecchio e dopo il blocco q del nuovo
        /// (-1 = prima del primo). Un punto c'è quando una riga fuori dai blocchi ha la sua uguale, anch'essa fuori dai blocchi,
        /// nell'altro testo. Il primo è sempre (-1, -1), l'ultimo (ultimo, ultimo). Mai fra due voci dello stesso elenco.
        /// </summary>
        private static List<(int, int)> Cuts(List<Unit> oldRun, List<Unit> newRun, int[] oldToNew, int oldLo, int oldHi)
        {
            var cuts = new List<(int, int)> { (-1, -1) };
            var end = (oldRun.Count - 1, newRun.Count - 1);
            for (var line = oldLo; line <= oldHi && line < oldToNew.Length; line++)
            {
                var other = oldToNew[line];
                if (other < 0) continue;
                var p = GapAfter(oldRun, line);
                if (p == int.MinValue) continue;
                var q = GapAfter(newRun, other);
                if (q == int.MinValue) continue;
                if (SameList(oldRun, p) || SameList(newRun, q)) continue;
                var (lastP, lastQ) = cuts[cuts.Count - 1];
                if (p < lastP || q < lastQ || (p == lastP && q == lastQ)) continue;
                if ((p, q) == end) continue;
                cuts.Add((p, q));
            }
            cuts.Add(end);
            return cuts;
        }

        /// <summary>La riga sta fuori dai blocchi della fila: dopo quale blocco (-1 = prima del primo). Dentro un blocco: int.MinValue.</summary>
        private static int GapAfter(List<Unit> run, int line)
        {
            var after = -1;
            for (var k = 0; k < run.Count; k++)
            {
                if (line >= run[k].Start && line <= run[k].End) return int.MinValue;
                if (line > run[k].End) after = k;
            }
            return after;
        }

        private static bool SameList(List<Unit> run, int p)
            => p >= 0 && p + 1 < run.Count && run[p].List != null && run[p].List == run[p + 1].List;

        /// <summary>Un pezzo di blocchi cambiati che si toccano, senza righe uguali in mezzo: una parte sola.</summary>
        private static void Piece(List<Unit> oldRun, List<Unit> newRun, (Unit, Unit)? before, (Unit, Unit)? after, int nextNewStart,
            List<MarkdownChangeRegion> regions, HashSet<Block> toCollapse)
        {
            var items = oldRun.Concat(newRun).Where(u => u.List != null).ToList();
            if (items.Count == 0)
            {
                regions.Add(BlockRegion(oldRun, newRun, nextNewStart));
                return;
            }

            var oldLists = oldRun.Select(u => u.List).Distinct().ToList();
            var newLists = newRun.Select(u => u.List).Distinct().ToList();
            var onlyItems = items.Count == oldRun.Count + newRun.Count && oldLists.Count <= 1 && newLists.Count <= 1;
            (Unit, Unit)? neighbour = null;
            if (onlyItems)
            {
                foreach (var candidate in new[] { before, after })
                {
                    if (candidate == null) continue;
                    var (o, n) = candidate.Value;
                    if (o.List == null || n.List == null) continue;
                    if (oldLists.Count == 1 && oldLists[0] != o.List) continue;
                    if (newLists.Count == 1 && newLists[0] != n.List) continue;
                    neighbour = candidate; break;
                }
            }
            if (neighbour == null)
            {
                // Voci mescolate ad altri blocchi, o un elenco senza una voce rimasta uguale accanto: l'elenco si tratta intero.
                foreach (var item in items) toCollapse.Add(item.List);
                return;
            }

            var region = new MarkdownChangeRegion
            {
                ListItems = true,
                OldItemLines = oldRun.Select(u => u.Start).ToList(),
                NewItemLines = newRun.Select(u => u.Start).ToList(),
            };
            Span(region, oldRun, newRun);
            if (newRun.Count == 0)
            {
                var newList = neighbour.Value.Item2.List;
                if (after != null && after.Value.Item2.List == newList) region.NewBefore = after.Value.Item2.Start;
                else region.NewAfterItem = before.Value.Item2.Start;
            }
            regions.Add(region);
        }

        private static MarkdownChangeRegion BlockRegion(List<Unit> oldRun, List<Unit> newRun, int nextNewStart)
        {
            var region = new MarkdownChangeRegion();
            Span(region, oldRun, newRun);
            if (newRun.Count == 0) region.NewBefore = nextNewStart;
            return region;
        }

        private static void Span(MarkdownChangeRegion region, List<Unit> oldRun, List<Unit> newRun)
        {
            if (oldRun.Count > 0) { region.OldStart = oldRun[0].Start; region.OldEnd = oldRun[oldRun.Count - 1].End; }
            if (newRun.Count > 0) { region.NewStart = newRun[0].Start; region.NewEnd = newRun[newRun.Count - 1].End; }
        }

        /// <summary>
        /// Le zone fuori da ogni blocco che si vede (fra due blocchi, in testa, in coda) con almeno una riga non vuota cambiata.
        /// La zona del vecchio e quella del nuovo vanno insieme quando una riga dell'una ha la sua uguale nell'altra (anche vuota).
        /// </summary>
        private static List<MarkdownHiddenPart> HiddenParts(List<Unit> oldUnits, List<Unit> newUnits, int[] oldToNew, int[] newToOld,
            string[] oldLines, string[] newLines)
        {
            var oldZones = Zones(oldUnits, oldLines.Length);
            var newZones = Zones(newUnits, newLines.Length);
            var newZoneOf = ZoneIndex(newZones, newLines.Length);
            var oldZoneOf = ZoneIndex(oldZones, oldLines.Length);
            var parts = new List<MarkdownHiddenPart>();
            var newDone = new HashSet<int>();

            for (var z = 0; z < oldZones.Count; z++)
            {
                var partner = Partner(oldZones[z], oldToNew, newZoneOf);
                var changed = Changed(oldZones[z], oldToNew, oldLines) || (partner >= 0 && Changed(newZones[partner], newToOld, newLines));
                if (!changed) continue;
                if (partner >= 0) newDone.Add(partner);
                parts.Add(new MarkdownHiddenPart { OldText = Text(oldZones[z], oldLines), NewText = partner >= 0 ? Text(newZones[partner], newLines) : null });
            }
            for (var z = 0; z < newZones.Count; z++)
            {
                if (newDone.Contains(z) || !Changed(newZones[z], newToOld, newLines)) continue;
                var partner = Partner(newZones[z], newToOld, oldZoneOf);
                parts.Add(new MarkdownHiddenPart { OldText = partner >= 0 ? Text(oldZones[partner], oldLines) : null, NewText = Text(newZones[z], newLines) });
            }
            // Una zona fatta di sole righe vuote non ha testo da mostrare: da quel lato «non c'era».
            foreach (var part in parts)
            {
                if (part.OldText != null && part.OldText.Length == 0) part.OldText = null;
                if (part.NewText != null && part.NewText.Length == 0) part.NewText = null;
            }
            return parts.Where(p => p.OldText != null || p.NewText != null).ToList();
        }

        private static List<(int Start, int End)> Zones(List<Unit> units, int lineCount)
        {
            var covered = new bool[lineCount];
            foreach (var u in units) for (var k = u.Start; k <= u.End && k < lineCount; k++) covered[k] = true;
            var zones = new List<(int, int)>();
            for (var k = 0; k < lineCount; k++)
            {
                if (covered[k]) continue;
                var start = k;
                while (k + 1 < lineCount && !covered[k + 1]) k++;
                zones.Add((start, k));
            }
            return zones;
        }

        private static int[] ZoneIndex(List<(int Start, int End)> zones, int lineCount)
        {
            var index = Enumerable.Repeat(-1, lineCount).ToArray();
            for (var z = 0; z < zones.Count; z++) for (var k = zones[z].Start; k <= zones[z].End; k++) index[k] = z;
            return index;
        }

        private static int Partner((int Start, int End) zone, int[] toOther, int[] otherZoneOf)
        {
            for (var k = zone.Start; k <= zone.End; k++)
                if (toOther[k] >= 0 && otherZoneOf[toOther[k]] >= 0) return otherZoneOf[toOther[k]];
            return -1;
        }

        private static bool Changed((int Start, int End) zone, int[] toOther, string[] lines)
        {
            for (var k = zone.Start; k <= zone.End; k++)
                if (toOther[k] < 0 && lines[k].Trim().Length > 0) return true;
            return false;
        }

        private static string Text((int Start, int End) zone, string[] lines)
        {
            int a = zone.Start, b = zone.End;
            while (a <= b && lines[a].Trim().Length == 0) a++;
            while (b >= a && lines[b].Trim().Length == 0) b--;
            return a > b ? string.Empty : string.Join("\n", lines, a, b - a + 1);
        }
    }
}
