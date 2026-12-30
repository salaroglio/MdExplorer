using System.Collections.Generic;

namespace MdExplorer.Features.Diagrams.States
{
    // L'albero di un diagramma di stato: che cosa c'è SCRITTO, nodo per nodo, ognuno con la sua riga. Che cosa vuol dire lo
    // decide chi lo legge (ProcessModelBuilder). I nodi non cambiano: si visitano con «switch» sul tipo.

    /// <param name="Line">La riga nel diagramma, da 1.</param>
    public abstract record AstNode(int Line);

    public sealed record StateDiagram(IReadOnlyList<StateMember> Members) : AstNode(1);

    /// <summary>Ciò che può stare nel diagramma o dentro uno stato composto.</summary>
    public abstract record StateMember(int Line) : AstNode(Line);

    /// <param name="Members">null = nominato senza parentesi graffe: non è uno stato composto.</param>
    public sealed record StateDeclaration(int Line, string Id, string Label, IReadOnlyList<StateMember> Members) : StateMember(Line);

    public sealed record TransitionDeclaration(int Line, Endpoint From, Endpoint To, TransitionLabel Label) : StateMember(Line);

    /// <summary>Un capo della freccia: uno stato, oppure <c>[*]</c> (<see cref="State"/> null), che è inizio o fine secondo il lato.</summary>
    public sealed record Endpoint(int Line, string State) : AstNode(Line)
    {
        public bool IsPoint => State == null;
    }

    /// <summary><c>evento [condizione] / chi</c>: ogni parte può mancare (testo vuoto, condizione null).</summary>
    public sealed record TransitionLabel(int Line, string Event, GuardNode Guard, string Actor) : AstNode(Line);

    public abstract record GuardNode(int Line) : AstNode(Line);
    /// <summary><c>importo &lt;= 1000</c></summary>
    public sealed record NumberGuard(int Line, string Variable, GuardOperator Operator, decimal Value) : GuardNode(Line);
    /// <summary><c>tipo = urgente</c></summary>
    public sealed record WordGuard(int Line, string Variable, string Value) : GuardNode(Line);
    /// <summary><c>completa</c>: vero o falso.</summary>
    public sealed record FlagGuard(int Line, string Variable) : GuardNode(Line);
    public sealed record NotGuard(int Line, GuardNode Inner) : GuardNode(Line);
    public sealed record AndGuard(int Line, GuardNode Left, GuardNode Right) : GuardNode(Line);
    public sealed record OrGuard(int Line, GuardNode Left, GuardNode Right) : GuardNode(Line);
    /// <summary><c>altrimenti</c>: nessuna delle altre frecce con lo stesso evento e la stessa persona, dallo stesso stato.</summary>
    public sealed record ElseGuard(int Line) : GuardNode(Line);

    public enum GuardOperator { Less, LessOrEqual, Equal, NotEqual, GreaterOrEqual, Greater }

    /// <summary>Qualcosa che non si capisce o non si può verificare: ferma tutto, non si salta mai.</summary>
    /// <param name="InRules">La riga è nel testo delle regole, non nel diagramma.</param>
    public sealed record StateDiagramError(int Line, string Message, bool InRules = false);
}
