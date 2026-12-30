/-!
# I processi disegnati come diagrammi di stato, in Lean

`ProcessToLean.cs` scrive il diagramma come un `Process`; questo file dice come una pratica si muove e che cosa può andare
storto. A differenza dei workflow (`MdeWorkflow.lean`) qui si può tornare indietro.

* I dati delle condizioni (importo, tipo…) sono della pratica e NON cambiano lungo il percorso.
* I casi da provare sono finiti: per ogni numero citato bastano «appena sotto», «uguale» e «appena sopra».
* A parità di evento, la freccia di uno stato interno vince su quella dello stato che lo contiene.
* Una freccia dice che cosa PUÒ succedere: se chi deve agire non agisce mai, il processo resta fermo, e qui non si vede.
-/
namespace MdeProcess

inductive Op | lt | le | eq | ne | ge | gt
  deriving Repr

inductive Guard
  | always
  | number (name : String) (op : Op) (n : Int)
  | word (name value : String)
  | flag (name : String)
  | no (g : Guard)
  | both (a b : Guard)
  | either (a b : Guard)
  deriving Repr

/-- Il valore di un dato. I numeri sono raddoppiati: fra due vicini resta posto per «in mezzo». -/
inductive Value
  | number (twice : Int)
  /-- `none` = un valore che nessuna condizione nomina -/
  | word (value : Option String)
  | flag (value : Bool)
  deriving Repr, BEq

/-- Un valore per ogni dato: una pratica possibile. -/
abbrev Case := List (String × Value)

structure Arrow where
  id : Nat
  /-- la freccia disegnata: da uno stato composto ne nascono più d'una -/
  decl : Nat
  source : String
  target : String
  event : String := ""
  guard : Guard := .always
  actor : String := ""
  depth : Nat := 0
  deriving Repr

structure Process where
  start : String
  final : String
  states : List String
  arrows : List Arrow
  deriving Repr

def Op.holds : Op → Int → Int → Bool
  | .lt, a, b => a < b
  | .le, a, b => a ≤ b
  | .eq, a, b => a == b
  | .ne, a, b => a != b
  | .ge, a, b => a ≥ b
  | .gt, a, b => a > b

def Guard.holds (c : Case) : Guard → Bool
  | .always => true
  | .number v op n => match c.lookup v with | some (.number x) => op.holds x (2 * n) | _ => false
  | .word v w => c.lookup v == some (.word (some w))
  | .flag v => c.lookup v == some (.flag true)
  | .no g => !g.holds c
  | .both a b => a.holds c && b.holds c
  | .either a b => a.holds c || b.holds c

/-- I valori che cambiano l'esito di una condizione. -/
def Guard.points : Guard → List (String × Value)
  | .always => []
  | .number v _ n => [(v, .number (2 * n - 1)), (v, .number (2 * n)), (v, .number (2 * n + 1))]
  | .word v w => [(v, .word (some w)), (v, .word none)]
  | .flag v => [(v, .flag true), (v, .flag false)]
  | .no g => g.points
  | .both a b | .either a b => a.points ++ b.points

def combine : List (String × List Value) → List Case
  | [] => [[]]
  | (v, xs) :: rest => let others := combine rest; xs.flatMap fun x => others.map ((v, x) :: ·)

def Process.cases (p : Process) : List Case :=
  let all := (p.arrows.flatMap (·.guard.points)).eraseDups
  combine ((all.map (·.1)).eraseDups.map fun v => (v, (all.filter (·.1 == v)).map (·.2)))

/-- Le frecce che una pratica può prendere da uno stato. -/
def Process.leaving (p : Process) (c : Case) (s : String) : List Arrow :=
  let on := p.arrows.filter fun a => a.source == s && a.guard.holds c
  on.filter fun a => a.event == "" || !on.any fun b => b.event == a.event && b.depth > a.depth

def spread (next : String → List String) : Nat → List String → List String
  | 0, seen => seen
  | n + 1, seen =>
    let new := (seen.flatMap next).eraseDups.filter (!seen.contains ·)
    if new.isEmpty then seen else spread next n (seen ++ new)

/-- Dove si può arrivare da uno stato, lui compreso. -/
def Process.reach (p : Process) (c : Case) (s : String) : List String :=
  spread (fun x => (p.leaving c x).map (·.target)) p.states.length [s]

/-- Le frecce del percorso più corto dall'inizio a uno stato. -/
def Process.path (p : Process) (c : Case) (goal : String) : List Nat :=
  let rec go : Nat → List (String × List Nat) → List String → List Nat
    | 0, _, _ => []
    | n + 1, front, seen =>
      match front.find? (·.1 == goal) with
      | some (_, path) => path.reverse
      | none =>
        let next := (front.flatMap fun (s, path) => (p.leaving c s).map fun a => (a.target, a.id :: path)).foldl
          (fun kept (s, path) => if seen.contains s || kept.any (·.1 == s) then kept else kept ++ [(s, path)]) []
        go n next (seen ++ next.map (·.1))
  go (p.states.length + 1) [(p.start, [])] [p.start]

inductive Finding
  /-- ci si arriva e non se ne esce -/
  | deadEnd (state : String)
  /-- si gira fra questi stati, e la fine non si raggiunge più -/
  | loop (states : List String)
  /-- l'evento è previsto, ma non in questo caso -/
  | gap (state event : String)
  /-- due frecce per lo stesso evento, nello stesso caso, verso stati diversi -/
  | overlap (state : String) (a b : Nat)
  /-- si può ripassare di qui quante volte si vuole, anche se la fine resta raggiungibile -/
  | again (states : List String)
  deriving Repr, BEq

/-- Dove guardare per il percorso. -/
def Finding.state : Finding → String
  | .deadEnd s | .gap s _ | .overlap s _ _ => s
  | .loop l | .again l => l.headD ""

/-- Che cosa può andare storto a una pratica. -/
def Process.findings (p : Process) (c : Case) : List Finding :=
  let reach := (p.reach c p.start).map fun s => (s, p.leaving c s, p.reach c s)
  let from_ s := ((reach.find? (·.1 == s)).map (·.2.2)).getD []
  reach.flatMap fun (s, on, next) =>
    if s == p.final then [] else
    let ends := next.contains p.final
    if on.isEmpty then [.deadEnd s] else
    let ring := p.states.filter fun x => next.contains x && (from_ x).contains s
    let turns := on.any fun a => ring.contains a.target
    let circle := if !turns || ring.head? != some s then []
      else if ends then [.again ring]
      else if next.all ring.contains then [.loop ring] else []
    let events := (p.arrows.filter (·.source == s)).map (·.event) |>.eraseDups
    let gaps := (events.filter fun e => !on.any (·.event == e)).map (.gap s)
    let overlaps := on.flatMap fun a => (on.filter fun b => a.id < b.id && a.event == b.event && a.target != b.target
      && (a.actor == b.actor || a.actor == "" || b.actor == "")).map fun b => .overlap s a.id b.id
    circle ++ gaps ++ overlaps

/-- Il caso ridotto ai dati che contano: un dato si toglie se il problema resta con qualunque suo valore. -/
def needed (all : List (Case × List Finding)) (f : Finding) (c : Case) : Case :=
  c.foldl (fun kept (v, _) =>
    let fewer := kept.filter (·.1 != v)
    if all.all fun (d, found) => !(fewer.all fun (w, x) => d.lookup w == some x) || found.contains f then fewer else kept) c

/-- Gli eventi previsti da un altro stato che ha già tutti quelli di questo: è una domanda, non un errore. -/
def Process.unexpected (p : Process) (reached : List String) : List (String × String × String) :=
  let events s := ((p.arrows.filter (·.source == s)).map (·.event)).eraseDups.filter (· != "")
  reached.flatMap fun s =>
    let mine := events s
    if mine.isEmpty then [] else
    match reached.find? fun o => mine.all (events o).contains && (events o).length > mine.length && (events o).length ≤ 2 * mine.length with
    | some o => ((events o).filter (!mine.contains ·)).map fun e => (s, e, o)
    | none => []

def Value.text : Value → String
  | .number n => s!"n:{n}"
  | .word none => "o:"
  | .word (some w) => s!"w:{w}"
  | .flag b => s!"b:{b}"

/-- Una riga per problema: tipo, dove, caso, percorso. `end` chiude: senza, il risultato non è completo. -/
def report (p : Process) : IO Unit := do
  let all := p.cases.map fun c => (c, p.findings c)
  let line (kind : String) (args : List String) (c : Case) (path : List Nat) :=
    IO.println ("\t".intercalate (kind :: args ++ ["\x1f".intercalate (c.map fun (v, x) => v ++ "=" ++ x.text), ",".intercalate (path.map toString)]))
  for f in (all.flatMap (·.2)).eraseDups do
    match all.find? (·.2.contains f) with
    | none => pure ()
    | some (c, _) =>
      let (short, path) := (needed all f c, p.path c f.state)
      match f with
      | .deadEnd s => line "deadEnd" [s] short path
      | .loop l => line "loop" [",".intercalate l] short path
      | .gap s e => line "gap" [s, e] short path
      | .overlap s a b => line "overlap" [s, toString a, toString b] short path
      | .again l => line "again" [",".intercalate l] short path
  let reached := p.cases.map fun c => (c, p.reach c p.start)
  let anywhere := p.states.filter fun s => reached.any (·.2.contains s)
  for s in p.states.filter (!anywhere.contains ·) do line "unreached" [s] [] []
  for d in (p.arrows.map (·.decl)).eraseDups do
    let copies := p.arrows.filter fun a => a.decl == d && anywhere.contains a.source
    if !copies.isEmpty && !copies.any (fun a => reached.any fun (c, r) => r.contains a.source && (p.leaving c a.source).any (·.id == a.id)) then
      line "neverTaken" [toString d] [] []
  for (s, e, o) in p.unexpected anywhere do line "missing" [s, e, o] [] []
  IO.println "end"

end MdeProcess
