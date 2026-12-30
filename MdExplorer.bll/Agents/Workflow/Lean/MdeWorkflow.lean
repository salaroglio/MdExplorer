/-!
# Le regole dello schedulatore di MdExplorer, in Lean

Un workflow (`*.workflow.json`) è una lista di `Step`; `WorkflowToLean.cs` la scrive da sola. Questo file dice che cosa può
succedere in un giro, con le stesse regole di `WorkflowScheduler.cs`, e che cosa può andare storto.

Regole prese dallo schedulatore:
* uno step a cui manca un ingresso NON parte: resta fermo, e riparte da solo se l'ingresso arriva;
* uno step facoltativo scartato conta come passato, ma non dà né file né valori;
* con `wait: any` i file dei passi aspettati e non ancora finiti si saltano, purché ne arrivi almeno uno;
* una persona chiude il suo step con UN pulsante; sotto lo step di un agente se ne può premere più d'uno.

Che cosa resta fuori: rifiuti, errori, ritorni indietro e cicli (li fa ripartire una persona), il contenuto dei documenti.

Un evento, una volta successo, non rende mai impossibile un altro step: perciò, per sapere dove si finisce, contano i
pulsanti premuti e gli step scartati, non l'ordine in cui gli step finiscono. `WorkflowToLean_Should` lo confronta con lo
schedulatore vero provando tutti gli ordini.
-/
namespace MdeWorkflow

inductive Kind | agent | person | program
  deriving Repr, BEq, DecidableEq

inductive Trigger
  | launch
  | afterAll (steps : List String)
  | afterAny (steps : List String)
  | button (step button : String)
  deriving Repr

/-- Che cosa serve a uno step per partire. -/
inductive Need
  /-- i file di uno o più step -/
  | files (sources : List String)
  /-- una variabile portata da un pulsante -/
  | pressed (step button : String)
  /-- una variabile calcolata da uno step -/
  | computed (step : String)
  /-- una variabile che nessuno dà -/
  | nobody
  deriving Repr

structure Step where
  id : String
  kind : Kind
  trigger : Trigger
  needs : List (String × Need) := []
  buttons : List String := []
  optional : Bool := false
  deriving Repr

abbrev Workflow := List Step

/-- A che punto è un giro. -/
structure Round where
  done : List String := []
  skipped : List String := []
  pressed : List (String × String) := []
  deriving Repr

/-- Ciò che si vieta di far succedere, per sapere che cosa ne dipende. -/
structure Without where
  step : Option String := none
  button : Option (String × String) := none

def Round.passed (r : Round) (s : String) : Bool := r.done.contains s || r.skipped.contains s

def Step.triggered (s : Step) (r : Round) : Bool :=
  match s.trigger with
  | .launch => true
  | .afterAll l => l.all r.passed
  | .afterAny l => l.any r.passed
  | .button a b => r.pressed.contains (a, b)

def Step.waitsFirstOf (s : Step) (source : String) : Bool :=
  match s.trigger with
  | .afterAny l => l.contains source
  | _ => false

/-- L'ingresso c'è? Come `FilesOf` e `Variables` dello schedulatore. -/
def Step.has (s : Step) (r : Round) : Need → Bool
  | .files l => l.any r.done.contains && l.all fun x => r.passed x || s.waitsFirstOf x
  | .pressed a b => r.pressed.contains (a, b)
  | .computed a => r.done.contains a
  | .nobody => false

def Step.missing (s : Step) (r : Round) : List (String × Need) := s.needs.filter (!s.has r ·.2)

/-- Toccherebbe a lui, ma gli manca qualcosa: è il «non può partire» della posta. -/
def Step.blocked (s : Step) (r : Round) : Bool := !r.passed s.id && s.triggered r && !(s.missing r).isEmpty

def Step.ready (s : Step) (r : Round) : Bool := !r.passed s.id && s.triggered r && (s.missing r).isEmpty

/-- I modi in cui uno step pronto può andare. -/
def Step.runs (s : Step) (no : Without) (r : Round) : List Round :=
  if no.step == some s.id then [] else
  let ran := { r with done := s.id :: r.done }
  if s.kind == .person then
    (s.buttons.filter fun b => no.button != some (s.id, b)).map fun b => { ran with pressed := (s.id, b) :: r.pressed }
  else if s.optional then [ran, { r with skipped := s.id :: r.skipped }]
  else [ran]

/-- I pulsanti ancora da premere sotto lo step finito di un agente. -/
def Step.presses (s : Step) (no : Without) (r : Round) : List Round :=
  if s.kind == .person || !r.done.contains s.id then [] else
  (s.buttons.filter fun b => no.button != some (s.id, b) && !r.pressed.contains (s.id, b)).map
    fun b => { r with pressed := (s.id, b) :: r.pressed }

/-- Sotto questo agente nessuno ha ancora scelto. -/
def Step.undecided (s : Step) (no : Without) (r : Round) : Bool :=
  !(s.presses no r).isEmpty && !r.pressed.any (·.1 == s.id)

/-- I punti in cui un giro si può fermare: nessuno step può partire, e sotto ogni agente si è scelto almeno un pulsante. -/
def ends (w : Workflow) (no : Without) : Nat → Round → List Round
  | 0, r => [r]
  | n + 1, r =>
    match w.find? fun s => s.ready r && !(s.runs no r).isEmpty with
    | some s => (s.runs no r).flatMap (ends w no n)
    | none =>
      match w.find? fun s => s.undecided no r with
      | some s => (s.presses no r).flatMap (ends w no n)
      | none => r :: (w.flatMap (·.presses no r)).flatMap (ends w no n)

/-- Ogni mossa fa finire uno step o preme un pulsante: non ce ne possono essere di più. -/
def moves (w : Workflow) : Nat := w.foldl (fun n s => n + 1 + s.buttons.length) 0

def allEnds (w : Workflow) (no : Without := {}) : List Round := ends w no (moves w) {}

inductive Problem
  /-- in almeno un giro lo step resta fermo per sempre: `input` non arriverà -/
  | stuck (step input : String) (pressed : List (String × String)) (skipped : List String)
  /-- lo step non parte in nessun giro -/
  | never (step : String)
  /-- lo step viene chiamato prima che `input` ci sia: aspetta `source`, e poi parte -/
  | early (step input source : String)
  deriving Repr

def Need.absences (n : Need) : List (String × Without) :=
  match n with
  | .files l => l.map fun s => (s, { step := some s })
  | .pressed a b => [(a, { button := some (a, b) })]
  | .computed a => [(a, { step := some a })]
  | .nobody => []

def problems (w : Workflow) : List Problem :=
  let all := allEnds w
  w.flatMap fun s =>
    match all.find? s.blocked with
    | some r => (s.missing r).map fun m => .stuck s.id m.1 r.pressed.reverse r.skipped.reverse
    | none =>
      if !all.any (·.passed s.id) then [.never s.id]
      else s.needs.flatMap fun need => need.2.absences.filterMap fun a =>
        if (allEnds w a.2).any fun r => s.blocked r && !s.has r need.2 then some (.early s.id need.1 a.1) else none

/-! ## Le regole che un processo può chiedere -/

/-- `step` non finisce mai se prima, sotto `decision`, non si è premuto `button`. -/
def onlyAfterButton (w : Workflow) (step decision button : String) : Bool :=
  (allEnds w { button := some (decision, button) }).all (!·.done.contains step)

/-- `step` non finisce mai se prima non è finito `before`. -/
def onlyAfter (w : Workflow) (step before : String) : Bool :=
  (allEnds w { step := some before }).all (!·.done.contains step)

/-- In ogni giro si arriva almeno a uno di questi step. -/
def alwaysReaches (w : Workflow) (steps : List String) : Bool :=
  (allEnds w).all fun r => steps.any r.done.contains

/-- Il workflow non ha step fermi o irraggiungibili. Chi aspetta e poi parte non è un errore. -/
def sound (w : Workflow) : Bool :=
  (problems w).all fun | .early .. => true | _ => false

/-! ## Il risultato, una riga per problema: campi separati da tabulazioni -/

def Problem.line : Problem → String
  | .stuck s i p k => "stuck\t" ++ s ++ "\t" ++ i ++ "\t" ++ ",".intercalate (p.map fun x => x.1 ++ "." ++ x.2) ++ "\t" ++ ",".intercalate k
  | .never s => "never\t" ++ s
  | .early s i a => "early\t" ++ s ++ "\t" ++ i ++ "\t" ++ a

def report (w : Workflow) : IO Unit := do
  for p in problems w do IO.println p.line
  IO.println "end"

end MdeWorkflow
