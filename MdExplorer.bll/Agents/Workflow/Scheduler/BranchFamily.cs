using System;
using System.Collections.Generic;
using System.Linq;

namespace MdExplorer.Features.Agents.Workflow.Scheduler
{
    /// <summary>Quanto si sa dell'origine di un ramo (sprint 2026-12-04-Ramo-Del-Workflow, D3).</summary>
    public static class BranchCertainty
    {
        /// <summary>Il ramo predefinito del repository: la cima della gerarchia.</summary>
        public const string Root = "radice";
        /// <summary>MDE l'ha registrata quando ha creato il ramo.</summary>
        public const string Certain = "certa";
        /// <summary>Ricostruita dal repository, con una risposta sola.</summary>
        public const string Deduced = "dedotta";
        /// <summary>Non si decide: più candidati, o una relazione che va bene in tutti e due i sensi.</summary>
        public const string Ambiguous = "ambigua";
    }

    /// <summary>Un ramo da mettere nella famiglia: il nome, la linea principale (primo genitore) dalla punta in giù.</summary>
    public sealed class BranchInput
    {
        public string Name { get; init; }
        public IReadOnlyList<string> Chain { get; init; } = Array.Empty<string>();
    }

    /// <summary>Un ramo nella famiglia: da chi nasce e quanto lo si sa.</summary>
    public sealed class BranchNode
    {
        public string Name { get; init; }
        /// <summary>Il ramo da cui nasce; null per la radice e per un ramo ambiguo.</summary>
        public string Parent { get; set; }
        public string Certainty { get; set; }
        /// <summary>Per un ramo ambiguo: i rami da cui potrebbe nascere, i più vicini.</summary>
        public IReadOnlyList<string> Candidates { get; set; } = Array.Empty<string>();
        /// <summary>Come lo si sa, per una parentela dedotta: «linea principale» o «cronologia di git su questo computer».</summary>
        public string Evidence { get; set; }
    }

    /// <summary>
    /// La parentela dei rami (F2 del ramo del workflow): certa dal registro di MDE, dedotta dal repository quando la risposta
    /// è una sola e ha un verso, ambigua altrimenti. Mai indovinata.
    /// <para>
    /// La deduzione dalla linea principale (il primo genitore di ogni commit) è simmetrica: due rami che si separano nello
    /// stesso commit potrebbero essere nati l'uno dall'altro. Il verso lo dà solo un ramo <b>ancorato</b>, la cui origine è
    /// già nota (il ramo predefinito, il registro, la cronologia di git, o una deduzione precedente): un ramo che se ne separa
    /// dentro i suoi commit propri, cioè sopra il punto in cui è nato lui, non può essere suo padre. Così si scende dalla
    /// radice, un livello alla volta; ciò che resta, resta ambiguo con i candidati più vicini.
    /// </para>
    /// </summary>
    public static class BranchFamily
    {
        public const string EvidenceMainLine = "linea-principale";
        public const string EvidenceReflog = "cronologia-git";

        /// <param name="branches">I rami, ognuno con la sua linea principale.</param>
        /// <param name="root">Il ramo predefinito, se lo si sa.</param>
        /// <param name="certain">Le origini registrate da MDE.</param>
        /// <param name="createdFrom">«Created from X» della cronologia locale di git, per i rami che ce l'hanno.</param>
        public static IReadOnlyList<BranchNode> Build(IReadOnlyList<BranchInput> branches, string root,
            IReadOnlyDictionary<string, BranchOrigin> certain, IReadOnlyDictionary<string, string> createdFrom)
        {
            certain ??= new Dictionary<string, BranchOrigin>();
            createdFrom ??= new Dictionary<string, string>();
            string KnownParent(string name) => certain.TryGetValue(name, out var o) ? o.From : createdFrom.TryGetValue(name, out var f) ? f : null;
            bool Known(string name) => certain.ContainsKey(name) || createdFrom.ContainsKey(name);

            // I gemelli, rami con la stessa punta, sono un punto solo della storia: nella deduzione contano come un ramo, il
            // loro capo. Il capo è il gemello che non nasce da un altro gemello (la radice, se c'è); se sono più d'uno, il
            // gruppo resta senza capo e i gemelli restano ambigui tra loro.
            var groups = branches.GroupBy(b => b.Chain.Count > 0 ? b.Chain[0] : "\0" + b.Name, StringComparer.Ordinal).ToList();
            var repOf = new Dictionary<string, string>(StringComparer.Ordinal);
            var heads = new Dictionary<string, List<string>>(StringComparer.Ordinal);   // rappresentante → capi possibili
            var reps = new List<BranchInput>();
            foreach (var g in groups)
            {
                var members = g.Select(b => b.Name).ToList();
                var set = members.ToHashSet(StringComparer.Ordinal);
                var h = root != null && set.Contains(root) ? new List<string> { root }
                    : members.Where(m => !(Known(m) && KnownParent(m) != null && set.Contains(KnownParent(m)))).ToList();
                var rep = members.Count == 1 ? members[0] : h.Count == 1 ? h[0] : "\0gemelli:" + g.Key;
                foreach (var m in members) repOf[m] = rep;
                heads[rep] = h;
                reps.Add(new BranchInput { Name = rep, Chain = g.First().Chain });
            }

            // Le origini note entrano nella deduzione solo per i rappresentanti, con il padre portato al suo rappresentante.
            string Rep(string name) => name != null && repOf.TryGetValue(name, out var r) ? r : name;
            var coreCertain = new Dictionary<string, BranchOrigin>(StringComparer.Ordinal);
            var coreReflog = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var r in reps.Select(x => x.Name).Where(x => !x.StartsWith("\0", StringComparison.Ordinal)))
            {
                if (certain.TryGetValue(r, out var o) && Rep(o.From) != r)
                    coreCertain[r] = new BranchOrigin { Branch = r, From = Rep(o.From), Commit = o.Commit, Kind = o.Kind };
                else if (createdFrom.TryGetValue(r, out var f) && Rep(f) != r)
                    coreReflog[r] = Rep(f);
            }

            var core = BuildCore(reps, Rep(root), coreCertain, coreReflog).ToDictionary(n => n.Name, StringComparer.Ordinal);

            // Da un rappresentante al ramo vero: un gruppo senza capo non è un padre, è una scelta tra gemelli.
            void Point(BranchNode node, BranchNode from)
            {
                if (from.Parent != null && from.Parent.StartsWith("\0", StringComparison.Ordinal))
                {
                    node.Parent = null; node.Certainty = BranchCertainty.Ambiguous; node.Evidence = null;
                    node.Candidates = heads[from.Parent].OrderBy(x => x, StringComparer.Ordinal).ToList();
                    return;
                }
                node.Parent = from.Parent; node.Certainty = from.Certainty; node.Evidence = from.Evidence;
                node.Candidates = from.Candidates.SelectMany(c => c.StartsWith("\0", StringComparison.Ordinal) ? heads[c] : new List<string> { c })
                    .Distinct().OrderBy(x => x, StringComparer.Ordinal).ToList();
            }

            var result = new List<BranchNode>();
            foreach (var b in branches)
            {
                var rep = repOf[b.Name];
                var node = new BranchNode { Name = b.Name };
                if (rep == b.Name) Point(node, core[rep]);
                else if (certain.TryGetValue(b.Name, out var o))
                { node.Parent = o.From; node.Certainty = BranchCertainty.Certain; }
                else if (createdFrom.TryGetValue(b.Name, out var f) && f != b.Name)
                { node.Parent = f; node.Certainty = BranchCertainty.Deduced; node.Evidence = EvidenceReflog; }
                else
                {
                    // Un gemello senza origine nota: potrebbe essere nato dagli altri gemelli, o loro da lui, o tutti dal padre del gruppo.
                    Point(node, core[rep]);
                    var others = heads[rep].Where(x => x != b.Name).ToList();
                    node.Candidates = node.Parent == null ? node.Candidates.Concat(others).Distinct().OrderBy(x => x, StringComparer.Ordinal).ToList()
                        : others.Append(node.Parent).Distinct().OrderBy(x => x, StringComparer.Ordinal).ToList();
                    node.Parent = null; node.Certainty = BranchCertainty.Ambiguous; node.Evidence = null;
                }
                result.Add(node);
            }
            return result;
        }

        private static IReadOnlyList<BranchNode> BuildCore(IReadOnlyList<BranchInput> branches, string root,
            IReadOnlyDictionary<string, BranchOrigin> certain, IReadOnlyDictionary<string, string> createdFrom)
        {
            var byName = branches.ToDictionary(b => b.Name, StringComparer.Ordinal);
            var pos = branches.ToDictionary(b => b.Name, b =>
            {
                var d = new Dictionary<string, int>(StringComparer.Ordinal);
                for (var i = 0; i < b.Chain.Count; i++) d.TryAdd(b.Chain[i], i);
                return d;
            }, StringComparer.Ordinal);
            var nodes = branches.ToDictionary(b => b.Name, b => new BranchNode { Name = b.Name }, StringComparer.Ordinal);
            // Quanti commit propri ha un ramo ancorato: la sua linea principale sopra il punto in cui è nato (int.MaxValue per la radice).
            var own = new Dictionary<string, int>(StringComparer.Ordinal);

            int ForkIndex(string child, string parent)
            {
                if (!byName.TryGetValue(child, out var c) || !pos.TryGetValue(parent, out var p)) return -1;
                for (var i = 0; i < c.Chain.Count; i++) if (p.ContainsKey(c.Chain[i])) return i;
                return -1;
            }

            if (root != null && nodes.TryGetValue(root, out var rootNode))
            {
                rootNode.Certainty = BranchCertainty.Root;
                own[root] = int.MaxValue;
            }

            // Il registro di MDE: certa.
            foreach (var b in branches)
            {
                if (own.ContainsKey(b.Name) || certain == null || !certain.TryGetValue(b.Name, out var o)) continue;
                var n = nodes[b.Name];
                n.Parent = o.From; n.Certainty = BranchCertainty.Certain;
                var at = o.Commit != null && pos[b.Name].TryGetValue(o.Commit, out var k) ? k : -1;
                own[b.Name] = at >= 0 ? at : Math.Max(0, o.From == null ? 0 : ForkIndex(b.Name, o.From));
            }

            // La cronologia di git su questo computer: «Created from X», con X un ramo dell'elenco.
            foreach (var b in branches)
            {
                if (own.ContainsKey(b.Name) || createdFrom == null || !createdFrom.TryGetValue(b.Name, out var from)) continue;
                if (from == b.Name || !byName.ContainsKey(from)) continue;
                var n = nodes[b.Name];
                n.Parent = from; n.Certainty = BranchCertainty.Deduced; n.Evidence = EvidenceReflog;
                own[b.Name] = Math.Max(0, ForkIndex(b.Name, from));
            }

            // La linea principale, dalla radice in giù.
            var closest = new Dictionary<string, (int N, List<string> Who)>(StringComparer.Ordinal);
            foreach (var b in branches)
            {
                var best = int.MaxValue; var who = new List<string>();
                foreach (var a in branches)
                {
                    if (a.Name == b.Name) continue;
                    var i = ForkIndex(b.Name, a.Name);
                    if (i < 0) continue;
                    if (i < best) { best = i; who.Clear(); who.Add(a.Name); }
                    else if (i == best) who.Add(a.Name);
                }
                closest[b.Name] = (best, who);
            }

            // I candidati più vicini che possono ancora essere il padre: un ramo ancorato lo è solo se la separazione cade tra i
            // suoi commit propri; sotto, è storia che ha ereditato da suo padre, e lì conta il padre.
            List<string> Plausible(string name)
            {
                var (n, who) = closest[name];
                if (who.Count == 0) return who;
                var fork = byName[name].Chain[n];
                return who.Where(a => !own.TryGetValue(a, out var o) || (pos[a].TryGetValue(fork, out var k) && k < o)).ToList();
            }

            for (var changed = true; changed;)
            {
                changed = false;
                foreach (var b in branches)
                {
                    if (own.ContainsKey(b.Name)) continue;
                    var who = Plausible(b.Name);
                    if (who.Count != 1 || !own.ContainsKey(who[0])) continue;
                    var parent = who[0];
                    var n = closest[b.Name].N;
                    var node = nodes[b.Name];
                    node.Parent = parent; node.Certainty = BranchCertainty.Deduced; node.Evidence = EvidenceMainLine;
                    own[b.Name] = n;
                    changed = true;
                }
            }

            foreach (var node in nodes.Values.Where(x => x.Certainty == null))
            {
                node.Certainty = BranchCertainty.Ambiguous;
                node.Candidates = Plausible(node.Name).OrderBy(x => x, StringComparer.Ordinal).ToList();
            }

            // Un giro di parentele (due registrazioni che si contraddicono): il ramo che lo chiude resta ambiguo.
            foreach (var node in nodes.Values)
            {
                var seen = new HashSet<string>(StringComparer.Ordinal) { node.Name };
                for (var p = node.Parent; p != null && nodes.TryGetValue(p, out var up); p = up.Parent)
                {
                    if (!seen.Add(p))
                    {
                        node.Candidates = new[] { node.Parent };
                        node.Parent = null; node.Certainty = BranchCertainty.Ambiguous; node.Evidence = null;
                        break;
                    }
                }
            }

            return branches.Select(b => nodes[b.Name]).ToList();
        }
    }
}
