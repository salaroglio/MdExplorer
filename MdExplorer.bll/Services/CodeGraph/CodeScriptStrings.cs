using System;
using System.Collections.Generic;

namespace MdExplorer.Features.Services.CodeGraph
{
    /// <summary>
    /// I testi uguali degli script tenuti in memoria insieme (il ricollegamento li legge tutti) diventano uno solo: l'id di un
    /// simbolo compare in ogni arco che lo usa, la visibilità e il tipo in ogni simbolo. Vive quanto il ricollegamento.
    /// </summary>
    public sealed class CodeScriptStrings
    {
        private readonly HashSet<string> _seen = new(StringComparer.Ordinal);

        private string One(string s)
        {
            if (s == null) return null;
            if (_seen.TryGetValue(s, out var known)) return known;
            _seen.Add(s);
            return s;
        }

        public void Share(CodeScript script)
        {
            foreach (var s in script.Symbols)
            {
                s.Id = One(s.Id); s.Kind = One(s.Kind); s.Name = One(s.Name); s.QualifiedName = One(s.QualifiedName); s.ParentId = One(s.ParentId);
                s.ReturnType = One(s.ReturnType); s.ReturnTypeName = One(s.ReturnTypeName); s.Visibility = One(s.Visibility);
                s.Language = One(s.Language); s.Trivial = One(s.Trivial); s.TrivialOf = One(s.TrivialOf); s.Guard = One(s.Guard);
            }
            foreach (var p in script.Parameters)
            {
                p.SymbolId = One(p.SymbolId); p.Name = One(p.Name); p.ParameterType = One(p.ParameterType);
                p.Direction = One(p.Direction); p.DefaultValue = One(p.DefaultValue);
            }
            foreach (var e in script.Edges)
            {
                e.SourceId = One(e.SourceId); e.TargetId = One(e.TargetId); e.Relation = One(e.Relation); e.Confidence = One(e.Confidence);
                e.Path = One(e.Path); e.Guard = One(e.Guard); e.Written = One(e.Written);
            }
            foreach (var c in script.CallSites)
            {
                c.SourceId = One(c.SourceId); c.Callee = One(c.Callee); c.Receiver = One(c.Receiver); c.CalleeType = One(c.CalleeType);
            }
        }
    }
}
