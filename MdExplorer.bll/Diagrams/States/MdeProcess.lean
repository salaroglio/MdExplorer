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

/-- Qualcosa che succede: un evento, o entrare in uno di questi stati. -/
inductive Step
  | event (name : String)
  | states (names : List String)
  deriving Repr

/-- Le regole del vocabolario (`ProcessRules.cs`). -/
inductive Rule
  | alwaysReaches (states : List String)
  | canReach (states : List String)
  | neverWithout (step before : Step)
  | neverSame (first second : String)
  | onlyIf (step : Step) (condition : Guard)
  deriving Repr

structure Stated where
  id : Nat
  rule : Rule
  /-- i casi di cui parla -/
  applies : Guard := .always
  deriving Repr

structure Process where
  start : String
  final : String
  states : List String
  /-- gli `[*]`: ci si passa, ma nessuno può aggiungervi un evento -/
  points : List String := []
  arrows : List Arrow
  rules : List Stated := []
  /-- ipotesi: da un giro prima o poi si esce, se un'uscita c'è -/
  finiteLoops : Bool := false
  /-- ipotesi: nessuno ha tutti e due i ruoli -/
  distinct : List (String × String) := []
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

def Stated.guards (s : Stated) : List Guard :=
  s.applies :: match s.rule with | .onlyIf _ g => [g] | _ => []

def Process.points' (p : Process) : List (String × Value) :=
  ((p.arrows.map (·.guard) ++ p.rules.flatMap (·.guards)).flatMap (·.points)).eraseDups

def Process.cases (p : Process) : List Case :=
  let all := p.points'
  combine ((all.map (·.1)).eraseDups.map fun v => (v, (all.filter (·.1 == v)).map (·.2)))

/-- Quanti casi sono, senza costruirli. -/
def Process.size (p : Process) : Nat :=
  let all := p.points'
  (all.map (·.1)).eraseDups.foldl (fun n v => n * (all.filter (·.1 == v)).length) 1

/-- Il processo visto da una pratica: gli stati sono numerati come in `Process.states`. -/
structure View where
  /-- le frecce che può prendere da ogni stato, con il numero dello stato d'arrivo -/
  leaving : Array (List (Arrow × Nat))

/-- Le frecce di ogni stato: non dipendono dal caso, si cercano una volta. -/
def Process.index (p : Process) : Array (List (Arrow × Nat)) :=
  let ends := p.arrows.map fun a => (a, p.states.idxOf a.source, p.states.idxOf a.target)
  (p.states.zipIdx.map fun (_, i) => (ends.filter (·.2.1 == i)).map fun (a, _, t) => (a, t)).toArray

def view (index : Array (List (Arrow × Nat))) (c : Case) : View :=
  { leaving := index.map fun arrows =>
      let on := arrows.filter (·.1.guard.holds c)
      on.filter fun a => a.1.event == "" || !on.any fun b => b.1.event == a.1.event && b.1.depth > a.1.depth
        && (b.1.actor == "" || b.1.actor == a.1.actor) }

def View.next (v : View) (s : Nat) : List Nat := (v.leaving.getD s []).map (·.2)

/-- Dove si può arrivare da uno stato, lui compreso. -/
def View.reach (v : View) (s : Nat) : Array Bool :=
  let rec go : Nat → List Nat → Array Bool → Array Bool
    | 0, _, seen => seen
    | _, [], seen => seen
    | n + 1, x :: rest, seen =>
      let (rest, seen) := (v.next x).foldl (fun (rest, seen) y => if seen.getD y true then (rest, seen) else (y :: rest, seen.setIfInBounds y true)) (rest, seen)
      go n rest seen
  go (v.leaving.size + 1) [s] ((Array.replicate v.leaving.size false).setIfInBounds s true)

/-- Le frecce del percorso più corto dall'inizio a uno stato. -/
def View.path (v : View) (start goal : Nat) : List Nat :=
  let rec go : Nat → List (Nat × List Nat) → Array Bool → List Nat
    | 0, _, _ => []
    | n + 1, front, seen =>
      match front.find? (·.1 == goal) with
      | some (_, path) => path.reverse
      | none =>
        let (next, seen) := front.foldl (fun acc (s, path) => (v.leaving.getD s []).foldl
          (fun (next, seen) (a, t) => if seen.getD t true then (next, seen) else ((t, a.id :: path) :: next, seen.setIfInBounds t true)) acc) ([], seen)
        go n next.reverse seen
  go (v.leaving.size + 1) [(start, [])] ((Array.replicate v.leaving.size false).setIfInBounds start true)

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

/-- Che cosa può andare storto a una pratica, e dove può arrivare. -/
def Process.findings (p : Process) (index : Array (List (Arrow × Nat))) (v : View) : List Finding × Array Bool :=
  let names := p.states.toArray
  let name i := names.getD i ""
  let final := p.states.idxOf p.final
  let all := List.range names.size
  let reached := v.reach (p.states.idxOf p.start)
  let from_ := (all.map fun s => if reached.getD s false then v.reach s else #[]).toArray
  let goes s t := (from_.getD s #[]).getD t false
  let found := (all.filter (reached.getD · false)).flatMap fun s =>
    if s == final then [] else
    let on := (v.leaving.getD s []).map (·.1)
    if on.isEmpty then [.deadEnd (name s)] else
    let ring := all.filter fun x => goes s x && goes x s
    let turns := (v.next s).any ring.contains
    let circle := if !turns || ring.head? != some s then []
      else if goes s final then [.again (ring.map name)]
      else if (all.filter (goes s ·)).all ring.contains then [.loop (ring.map name)] else []
    -- Un passaggio senza evento che ora non vale non è un caso scoperto: si aspetta un'altra freccia.
    let events := ((index.getD s []).map (·.1.event)).eraseDups.filter (· != "")
    let gaps := (events.filter fun e => !on.any (·.event == e)).map (.gap (name s))
    let overlaps := on.flatMap fun a => (on.filter fun b => a.id < b.id && a.event == b.event && a.target != b.target
      && a.depth == b.depth && (a.actor == b.actor || a.actor == "" || b.actor == "")).map fun b => .overlap (name s) a.id b.id
    circle ++ gaps ++ overlaps
  (found, reached)

/-- Il caso ridotto ai dati che contano: un dato si toglie se il problema resta con qualunque suo valore. -/
def needed (all : List (Case × Bool)) (c : Case) : Case :=
  c.foldl (fun kept (v, _) =>
    let fewer := kept.filter (·.1 != v)
    if all.all fun (d, found) => !(fewer.all fun (w, x) => d.lookup w == some x) || found then fewer else kept) c

/-- Gli eventi previsti da un altro stato che ha già tutti quelli di questo: è una domanda, non un errore. -/
def Process.unexpected (p : Process) (reached : List String) : List (String × String × String) :=
  let known := (reached.filter (!p.points.contains ·)).map fun s =>
    (s, ((p.arrows.filter (·.source == s)).map (·.event)).eraseDups.filter (· != ""))
  -- Stati diversi con gli stessi eventi danno la stessa risposta: si confronta un rappresentante solo.
  let kinds := known.foldl (fun kept k => if kept.any (·.2 == k.2) then kept else kept ++ [k]) []
  known.flatMap fun (s, mine) =>
    if mine.isEmpty then [] else
    match kinds.find? fun (_, theirs) => theirs.length > mine.length && theirs.length ≤ 2 * mine.length && mine.all theirs.contains with
    | some (o, theirs) => (theirs.filter (!mine.contains ·)).map fun e => (s, e, o)
    | none => []

/-- Com'è andata una regola in un caso. -/
inductive Outcome
  /-- la regola non parla di questo caso, o ciò di cui parla qui non succede -/
  | idle
  | good (path : List Nat)
  | bad (detail : List String) (path : List Nat)

def Outcome.isBad : Outcome → Bool | .bad .. => true | _ => false
def Outcome.isGood : Outcome → Bool | .good .. => true | _ => false

/-- Lo stesso processo con meno frecce. -/
def View.keep (v : View) (f : Nat → Arrow → Nat → Bool) : View :=
  { leaving := v.leaving.mapIdx fun s on => on.filter fun (a, t) => f s a t }

def Rule.check (p : Process) (c : Case) (v : View) (rule : Rule) : Outcome :=
  let names := p.states.toArray
  let name i := names.getD i ""
  let all := List.range names.size
  let start := p.states.idxOf p.start
  let final := p.states.idxOf p.final
  let does (x : Step) (a : Arrow) (t : Nat) : Bool := match x with
    | .event e => a.event == e
    | .states l => l.contains (name t)
  /- le frecce che si possono prendere, ognuna con lo stato da cui parte e quello a cui arriva -/
  let moves (w : View) (seen : Array Bool) : List (Nat × Arrow × Nat) :=
    (all.filter (seen.getD · false)).flatMap fun s => (w.leaving.getD s []).map fun (a, t) => (s, a, t)
  let happening := moves v (v.reach start)
  match rule with
  | .canReach l =>
    match (all.filter fun s => l.contains (name s)).find? ((v.reach start).getD · false) with
    | some s => .good (v.path start s)
    | none => .idle
  | .onlyIf x g =>
    match happening.find? fun (_, a, t) => does x a t with
    | none => .idle
    | some (s, a, _) => let path := v.path start s ++ [a.id]; if g.holds c then .good path else .bad [] path
  | .neverWithout x y =>
    if !happening.any fun (_, a, t) => does x a t then .idle else
    let w := v.keep fun _ a t => !does y a t
    -- Sulla stessa freccia l'evento viene prima dello stato in cui porta: non vale il contrario.
    let together := match x, y with | .event _, _ => false | _, _ => true
    match (moves v (w.reach start)).find? fun (_, a, t) => does x a t && !(together && does y a t) with
    | some (s, a, _) => .bad [] (w.path start s ++ [a.id])
    | none => .good []
  | .neverSame x y =>
    let of e := happening.filter fun (_, a, _) => a.event == e
    if (of x).isEmpty || (of y).isEmpty then .idle else
    let canBe (r q : String) := r == "" || q == "" || !p.distinct.any fun (m, n) => (m == r && n == q) || (m == q && n == r)
    let pairs (first second : String) := (of first).flatMap fun (s, a, t) =>
      let after := v.reach t
      ((of second).filter fun (s', b, _) => after.getD s' false && canBe a.actor b.actor).map fun (s', b, _) => (s, a, t, s', b)
    let path s (a : Arrow) t s' (b : Arrow) := v.path start s ++ [a.id] ++ v.path t s' ++ [b.id]
    match pairs x y with
    | (s, a, t, s', b) :: _ => .bad [a.actor, b.actor] (path s a t s' b)
    | [] => match pairs y x with
      | (s, b, t, s', a) :: _ => .bad [a.actor, b.actor] (path s b t s' a)
      | [] => .good []
  | .alwaysReaches l =>
    let goal s := l.contains (name s)
    -- Arrivati, ci si ferma: contano solo i percorsi che non ci sono ancora passati.
    let w := v.keep fun s _ _ => !goal s
    let before := (all.filter ((w.reach start).getD · false)).filter (!goal ·)
    let path s := w.path start s
    if before.contains final then .bad ["final"] (path final) else
    match before.find? fun s => !all.any fun t => goal t && (w.reach s).getD t false with
    | some s => .bad ["lost", name s] (path s)
    | none =>
      if p.finiteLoops then .good [] else
      match before.find? fun s => (w.next s).any fun t => (w.reach t).getD s false with
      | some s => .bad ["loop", name s] (path s)
      | none => .good []

def Value.text : Value → String
  | .number n => s!"n:{n}"
  | .word none => "o:"
  | .word (some w) => s!"w:{w}"
  | .flag b => s!"b:{b}"

/-- Oltre questo peso (casi × stati × (stati + frecce) × (1 + regole)) la prova durerebbe troppo: non si comincia. -/
def limit : Nat := 60000000

/-- Una riga per problema: tipo, dove, caso, percorso. `end` chiude: senza, il risultato non è completo.
Se i casi sono troppi c'è solo `tooMany`: non è stato provato niente. -/
def report (p : Process) : IO Unit := do
  if p.size * p.states.length * (p.states.length + p.arrows.length) * (1 + p.rules.length) > limit then
    IO.println s!"tooMany\t{p.size}\t\t"
    IO.println "end"
    return
  let index := p.index
  let all := p.cases.map fun c => let v := view index c; (c, v, p.findings index v)
  let found := all.map fun (c, _, f, _) => (c, f)
  let line (kind : String) (args : List String) (c : Case) (path : List Nat) :=
    IO.println ("\t".intercalate (kind :: args ++ ["\x1f".intercalate (c.map fun (v, x) => v ++ "=" ++ x.text), ",".intercalate (path.map toString)]))
  for f in (found.flatMap (·.2)).eraseDups do
    match all.find? (·.2.2.1.contains f) with
    | none => pure ()
    | some (c, v, _) =>
      let (short, path) := (needed (found.map fun (d, l) => (d, l.contains f)) c, v.path (p.states.idxOf p.start) (p.states.idxOf f.state))
      match f with
      | .deadEnd s => line "deadEnd" [s] short path
      | .loop l => line "loop" [",".intercalate l] short path
      | .gap s e => line "gap" [s, e] short path
      | .overlap s a b => line "overlap" [s, toString a, toString b] short path
      | .again l => line "again" [",".intercalate l] short path
  let anywhere := (p.states.zipIdx.filter fun (_, i) => all.any (·.2.2.2.getD i false)).map (·.1)
  for s in p.states.filter (!anywhere.contains ·) do line "unreached" [s] [] []
  let taken := (all.flatMap fun (_, v, _, r) => (v.leaving.toList.zipIdx.filter fun (_, i) => r.getD i false).flatMap fun (on, _) => on.map (·.1.decl)).eraseDups
  for d in ((p.arrows.filter fun a => anywhere.contains a.source).map (·.decl)).eraseDups do
    if !taken.contains d then line "neverTaken" [toString d] [] []
  for (s, e, o) in p.unexpected anywhere do line "missing" [s, e, o] [] []
  for s in p.rules do
    let went : List (Case × Outcome) := all.map fun (c, v, _) => (c, if s.applies.holds c then s.rule.check p c v else .idle)
    let say (verdict : String) (detail : List String) := line "rule" [toString s.id, verdict, "\x1f".intercalate detail]
    match went.find? (·.2.isBad) with
    | some (c, .bad detail path) => say "violated" detail (needed (went.map fun (d, o) => (d, o.isBad)) c) path
    | _ => match went.find? (·.2.isGood), s.rule with
      | some (_, .good path), .canReach _ => say "holds" [] [] path
      | some _, _ => say "holds" [] [] []
      | none, .canReach _ => say (if all.any (s.applies.holds ·.1) then "violated" else "empty") [] [] []
      | none, _ => say "empty" [] [] []
  IO.println "end"

end MdeProcess
