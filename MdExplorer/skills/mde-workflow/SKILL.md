---
name: mde-workflow
description: Plan and change an agents' workflow for MdExplorer's agent city - the `*.workflow.json` that MdExplorer executes as a scheduler (which steps there are, which agent job or which person does each one, what starts it, what it receives, which values the round carries and where each comes from, who approves it, which steps repeat), together with the interfaces of the agent cards it connects (inputs, reads, outputs, computed values, buttons) and the markdown document that draws it. It follows MdExplorer's method - the workflow first, then the agents - and guides the user through it. Use when the user asks to design, describe, review, change or fix how the people and the agents of a project work together, to create the agents of a process, to add, remove or rewire an input, an output or a value of an agent, or when CheckWorkflow reports problems.
mde:
  origin: mdexplorer
  version: 25
  updatePolicy: replace
---

<!--
MdExplorer-managed skill.
The `mde:` block above marks this file as distributed by MdExplorer. When you
open a project, MdExplorer compares the embedded version with what is on disk
and will overwrite this file to keep it in sync with the current MdExplorer
features. To customize the skill while keeping your edits, remove the `mde:`
block (or change `origin` to something else) — MdExplorer will then leave the
file alone.
-->

# Planning an agents' workflow (`*.workflow.json`, version 4)

The workflow is the **common vocabulary** between you and MdExplorer. **You plan** the work in it; **MdExplorer executes
it** with fixed rules, like a scheduler: when a step is finished it starts the next ones, it writes each agent's
assignment, it asks each person for their decision, it waits where you say to wait, it repeats what you say to repeat.
**Agents do only their own job** — what their card says — and write to the person; they never decide who comes next.

This skill owns **a pair**: the workflow and the **interfaces** of the agent cards it connects. Change them together,
with the procedure below.

| File | What it says | Who reads it |
|---|---|---|
| `.agent.md` (the **interface** and the **prompt**) | an agent does **one job**: its prompt with its `<parameters>` (what it **receives**), and in `a2a:` what it **reads** (`reads`), **delivers** (`outputs`), **computes** for the round (`values`) and which **buttons** it offers (`replies`) | MdExplorer, the person who trusts the agent |
| `<name>.workflow.json` | **the process and the links**: the round's variables and where each comes from, which job or which person does each step, what starts it, where each input comes from, who approves | MdExplorer, you |
| `<name>.workflow.md` | the workflow's **document**: `mde_type: workflow`, a short text and the diagram MdExplorer draws from the two. Named like its JSON (`offers.workflow.md` + `offers.workflow.json`), as an agent is `<name>.agent.md`: the tree shows the start icon next to it | people |
| `responsabilita.md` | `mde_type: ownership`: the **roles** (column `Ruolo`), their people and agents | MdExplorer, people |

### Where things go: the city's folder

`agentCity.folder` in `.development.yml` names the city's folder (`citta` in Italian projects, `agent-city` in English
ones). Everything of the city lives there:

| Where | What |
|---|---|
| `<city>/agenti/` (`agents/` in English) | the agent cards, `*.agent.md` |
| `<city>/workflows/` | each workflow's document (`<name>.workflow.md`) and file (`<name>.workflow.json`), and **next to them** the folders where its agents deliver (`<city>/workflows/<name>/…`) |
| `<city>/responsabilita.md` (`responsibilities.md`) | the responsibilities document; `agentCity.ownershipDoc` says where it is |

A project whose city was turned on before has no `agentCity.folder`: keep its files where they are, and follow the paths
`.development.yml` gives (`ownershipDoc`, `workflowDocs`).

The rule of the split:

- **A card never names another agent or person.** Its interface says "I receive the tender document", not "the account
  manager sends me the tender". Its body (how to do the job) is the `mde-agent` skill's.
- **The workflow joins the dots.** It says which output goes into which input, which button starts what, who approves,
  and which variable each computed value fills. **The same name joins by itself**: an input or a computed value named
  like a variable is linked to it without writing it; you write a link only where the names differ.
- **MdExplorer fills the agent's prompt**: the assignment is the agent's own prompt with its parameters filled by the
  workflow's links (variables of the round, approved files of earlier steps, values the owner gives when starting the
  step), then what to deliver. The agent receives it as `[ASSIGNMENT]` / `[INCARICO]`.
- **The workflow is what you start.** A person starts the workflow from «Start a workflow» in the agents' mail and gives
  its **initial variables**; the first steps then go to their owners. Launching an agent by hand is a plain launch: it
  starts no round. When the user asks YOU to start a workflow: `ListStartableWorkflows`, then `ProposeWorkflowStart` with the values the conversation gives (never an invented one) — the start window opens filled in, the person presses Start; say which variables are missing.

## What MdExplorer does with it

When the project lists the workflow's document (`agentCity.workflowDocs` in `.development.yml`, the "Workflow
documents" of the project settings):

```yaml
agentCity:
  workflowDocs:
    - gara/workflow.md
    - ddd/workflow.md
```

- **An agent's step** is ready when its trigger happens. MdExplorer sends the agent the assignment: `[ASSIGNMENT]`, then
  **the agent's prompt with the parameters filled**, **The files you receive** (with «output X of «step», approved in
  commit …»), **You deliver** (each output with its verb: you write / you update / you download), **Values to compute**
  (each value of the job, to deliver with `SetRoundValue`), **Workflow notes** (the `brief`, if any), round, step and
  attempt. On an Italian interface the same text is in Italian and starts with `[INCARICO]`.
- An input that has no file yet (the source step is not approved, or a `*` output was not delivered in this round) **holds
  the step** with the reason. With `"wait": "any"` a source that did not finish is skipped: that is wanted.
- **A computed value** the agent did not deliver: the step fails and says which; if the agent delivered its files,
  MdExplorer rejects the delivery with that reason, and «Restart» sends the agent back to work with it.
- **Who starts a step is the owner's choice, not the workflow's.** A ready step waits in the mail of its agent's owner
  as "To start": the owner starts it from the launch screen — where they write the step's **entry points** — or declines
  it with a reason. The owner can tick «from now on start the steps of this agent automatically»: then the steps of that
  agent start by themselves, except one with a required entry point still to give.
- **A skipped step** (declined, or discarded from the agent's queue) stops the steps that wait for it, unless it is
  `"optional": true`: then it counts as passed and they start. An optional step that **fails** still stops them: an error
  is looked at, not skipped. A skipped step gives no file: an input that takes its outputs gets those of the other steps,
  and if none is left the step that needs it does not start and says why.
- **A person's step** arrives in the mail of whoever has its role as "Your turn" (from `workflow`): the task, what they
  receive, the documents to write, and the **outcomes as buttons**. There is no free text: the step closes with an outcome.
  An outcome's values are typed in before pressing. If the step `produces` documents, MdExplorer checks them before
  recording the outcome: each one changed after the step was asked, nothing uncommitted, the commit pushed.
- **Who starts it**: `"launch": { "by": "<role>" }` (or a list): only who has the role in `responsabilita.md`; else anyone. After changing who starts, approves or does a step, update the section of `responsabilita.md` with the tool `workflow_roles_section` (skill `mde-ownership`).
- **Round branch name**: a round with its own branch gets `workflow/<workflow>/<last part>`. The last part is the start date; with `"branch": { "from": ["iniziativa", "@date"] }` it is the pieces joined by `-`: values of initial **text** variables (lowercase, hyphens) and `@date`, the start date — e.g. `workflow/collaudo/migrazione-sepa-2026-12-16`. The pieces are set in the workflow settings mask («Ramo del giro»); whoever starts can still rewrite the name in the start window.
- **Approval**: an agent's delivery is approved by the agent's owner, or — with `"approval": { "by": "<role>" }` — by whoever
  has that role, **from their own computer**. A rejection is restarted by the agent's owner, because the agent works on
  their computer.
- **A team** (the same role on several rows of `responsabilita.md`): who presses the button that starts the step — or, for
  a step that starts at launch, who launches the workflow — chooses a person or **«the first available»** (the default);
  otherwise the first who already acted on the steps it comes from; otherwise the first available. «The first available»
  puts the step «to start» in the mail of every owner: the first who presses «Start» takes it, the others see it withdrawn
  with who took it. Nothing to write in the workflow for this. A step of a **person** with several people in the role still
  needs a choice.
- A message between agents that the workflow does not describe is **refused**: hand-overs are the workflow's.
- **Loops are yours.** With no loop, "Restart" after a rejection is always possible; with a loop, MdExplorer does exactly
  what it says.
- **A round keeps what it was born with**: it saves the workflow and the cards' interfaces when it starts. A change made
  now applies to the **next** round.
- A workflow with errors stops the hand-overs and says so.
- **Several workflows** in one project work side by side: each round knows its workflow. The same document or the same
  `*.workflow.json` listed twice is an error. Hand-overs between agents follow all the listed workflows.

## The method: the workflow first, then the agents

MdExplorer's method builds a process in **five phases, always in this order**. Propose them in this order, one at a time,
and do not skip one without saying so. If the user asks for something out of order ("write the risk agent" with no
workflow), say that the agent's interface comes from the process, and propose to start from phase 1; if they insist,
write the agent and note in the workflow's document that its links are still to be done.

| # | Phase | You write | Ask (if the user has not said) |
|---|---|---|---|
| 1 | **The process** | the document (`workflow.md`) and the steps of `*.workflow.json`: who launches, the steps in order, who does each one (a job of an agent, or a role), what each delivers, who approves, what repeats | What must come out at the end? Who launches it? Which steps, in which order, which side by side? Who decides, who approves? What is redone after a rejection, at most how many times? Can a step be skipped (`optional`)? |
| 2 | **The round's variables** | `variables`, each with its `description` and where it comes **from** | What does the round carry from step to step? Who knows it at the start (`launch`)? Who decides it with a button or an outcome? Which agent computes it? |
| 3 | **The interfaces of the cards** | for each agent (one job each): its **prompt with its parameters**, and `values`, `outputs`, `reads`, `replies` in `a2a:`. For a **new** agent, name the parameters like **the variables**: the links are made by name, nothing to write | For each step: what does it receive, what does it compute, what does it deliver, which fixed documents does it read? |
| 4 | **The body of the agents** | how each agent does its job (the `mde-agent` skill) | How is this job done? With which rules, which sources? |
| 5 | **Check and try** | `CheckWorkflow` until `valid: true`; then trust the agents and run a round | — |

- **Reusing an agent that already exists** is phase 3: its interface keeps its own names; write in the workflow only the
  links whose names differ (`inputs`, `values`).
- **The people and their roles** come from `responsabilita.md`: read it in phase 1. A person's step and an approval name
  a **role**, never a person.
- If you cannot ask, decide, write the decision in the document's text, and tell the user.

## The interface in the card (one agent, one job)

````markdown
---
a2a:
  name: technical-lead
  role: Technical lead's assistant
  summary: "Writes the technical feasibility sheet of a tender. Writes only in tender/sheets/."
  values:
    - { id: feasibility, description: "feasible, feasible with conditions, or not feasible" }
  reads:
    - { path: tender/company-profile.md, section: Technical, note: our solutions }
  outputs:
    - { id: sheet, path: tender/sheets/technical.md, note: technical feasibility }
  replies: []
---
(the body: how the agent works)

<!-- mde:prompt-template:start -->
## Prompt template

# Technical sheet of a tender

## Parameters

```params
# @param CODE — the tender's code, type: text
# @param TENDER — the tender document, type: file
# @param CRITERION — the evaluation criterion that is yours, type: text
```

## Task

Write the technical feasibility sheet of tender <code> from <tender>, for the criterion <criterion>.
<!-- mde:prompt-template:end -->
````

| Key | Value |
|---|---|
| the prompt's parameters | what the agent **receives**: each `# @param NAME — …, type: …` of its prompt is an input (the type is required), known in the workflow as the name in lower case with `_` (`SOURCE_DOC` → `source_doc`). The workflow gives each one a value. A card with no prompt cannot be a step: `CheckWorkflow` says so. Details in `mde-agent`. |
| `reads[]` | `{ path, section?, note? }`: fixed documents of the project the job reads; `section` = the title of the one chapter it reads. Checked and drawn, not written in the assignment. |
| `outputs[]` | `{ id, path, note?, action? }`; `action` = `writes` (default), `updates`, `downloads`; `*` allowed in the file name (`search-*.md`). |
| `values[]` | `{ id, description }`: what the job **computes** for the round (a verdict, a code, a level). The agent delivers each one to MdExplorer during its turn (the assignment tells it how, with the `SetRoundValue` tool); the step does not finish without them. The description is required, and an id is never also a parameter's. |

There is no `skills:` list: an agent does one job, and a step names the agent. A card with `skills:` is refused (see
«The older form» below).
| `a2a.replies` | the buttons the agent may offer when it delivers. |
| `a2a.replies[].values` | the values a button carries: they become the round's variables. |

A value is computed **without a person** (`values`); a value **a person chooses** is a button (`a2a.replies[].values`) or
an outcome of a person's step.

- Paths from the project's root, `/` as separator.
- **Every key not listed is an error** (with its path: `a2a.outputs[0].colour`).
- **Quote any value with a comma or a colon**: `note: "the five criteria, with their source"`. Inside `{ … }` a comma ends
  the value, and the card is refused.
- Everything is inside `a2a:`: changing an interface **resets the trust** of the agent. That is wanted: the person sees
  what changed before the agent works again.

## The workflow, version 4

```json
{
  "mde_workflow": 4,
  "title": "Tender: from the call to the decision",
  "description": "optional, one sentence",
  "launch": { "by": "Account manager" },
  "variables": {
    "code":        { "description": "the code of the tender chosen with «Start the round»", "from": "search.start-round", "type": "text" },
    "market":      { "description": "the market the search covers", "from": "launch", "type": "text" },
    "feasibility": { "description": "the technical verdict", "from": "technical", "type": "text" }
  },
  "steps": [ ... ],
  "loops": [ ... ]
}
```

### Variables: what the round carries, and where each comes from

| `from` | Means | Who gives the value |
|---|---|---|
| `"launch"` | an **initial variable** | whoever starts the workflow, in its start window. Add `"default"`: the value the start window proposes, already filled in (several documents: one path per line) |
| `"<step>.<button>"` | carried by a **button**: a reply of that step's agent card, or an **outcome** of that person's step | whoever presses it |
| `"<step>"` | **computed** by that step's agent | the agent, with `SetRoundValue`; it counts once the step is finished (approved, if it delivers files) |

- **One variable, one origin.** Two origins are two variables, with two names. **Every variable declares its `"type"`, whatever its origin** (required since MdExplorer 2026.12.16): `text`, `file` (one document), `dir` (a folder) or `files` (several documents, one per line); it is **the same `type:` as every agent parameter that receives it whole** (`"{x}"` or the same name; an `out-file` parameter takes `file`), or `CheckWorkflow` gives an error and the round does not start. Choose it from those parameters; when none receives it, ask the user (a text or a path?). An old workflow without types: the user presses «Write the derived types» in «Variables and settings» (MdExplorer writes the type of the agents' parameters), then you check each against its description. The format is also in `.md/schemas/workflow-4.schema.json`; `CheckWorkflow` remains the authority.
- A value reaches only the steps **after** its origin (following the triggers); a button's value, the steps that start
  from it and those after them. A step that uses a value before it arrives is an error.
- **A variable that is new, renamed or with a new origin: stop and tell the user before going on** — a variable written in the workflow alone does nothing. Ask, one question at a time and without guessing: (1) *where does its value come from?* whoever starts the round → `"launch"` (with `"type"`, `"default"`); an agent works it out → `"<step>"` **and that agent's card gains** `a2a.values: - { id, description }` and says how to compute it; a person or an agent chooses it with a button → `"<step>.<button>"`, listed in that outcome's or reply's `values`; (2) *which steps after its origin must receive it?* an agent through **a parameter of its prompt with the same name** (`# @param NAME — …, type: <the variable's type>`, `<name>` in the task), a person as `{name}` in the `task`; (3) *does every one of them come after the origin?* Then check, read the findings on that variable to the user and list **the cards you changed: their agents must be trusted again**. A variable no step uses is a warning: remove it only if the answer to (2) is "nobody".

Keys are English, values are free. **Every key that is not listed here is an error.**

### An agent's step

| Key | Required | Value |
|---|---|---|
| `id` | yes | kebab-case, unique in the file |
| `agent` | yes | the agent's name (`a2a.name`) |
| `title` | no | the label in the diagram ("Technical sheet"); without it, the `id` |
| `trigger` | yes | what starts it: **exactly one** of the forms below |
| `inputs` | when the agent has parameters | one link for each parameter of the agent's prompt **whose name is not a variable's** (below) |
| `values` | when names differ | `{ "<value of the job>": "<variable>" }`: which variable each computed value fills. A value named like a variable whose `from` is this step is linked by itself: do not write it |
| `brief` | no | only what the job's description and inputs do not already say, with `{variables}` |
| `approval` | no | `{ "by": "<role>" }`: that role approves instead of the agent's owner. The job must have outputs. |
| `optional` | no | `true`: if a person skips it, the steps after it go on, without its files. Default `false`. |

### A person's step

| Key | Required | Value |
|---|---|---|
| `id`, `title`, `trigger` | as above | a person's step is never a launch: it starts from a button, an outcome or after other steps |
| `person` | yes | a **role** of `responsabilita.md` |
| `task` | yes | what is asked of the person, with `{variables}` |
| `outcomes` | yes | `[ { "id", "label", "values"? } ]`: the buttons that close the step; a later step can start from one |
| `inputs` | no | what the person receives: texts or outputs of earlier steps, like an agent's inputs |
| `produces` | no | `[ { "id", "path", "note"? } ]`: documents the person writes; checked before the outcome is recorded |

A person's step has no `agent`, `brief`, `approval` or `optional`. No step has `start`: who starts a step is its owner's
choice (above). `"start"` and `"skill"` are refused.

### A program step

A program of the repository that MdExplorer runs itself, with the round's values as arguments: for work that must be
**exact and repeatable** (copy a document, convert a file, run a check), where an agent would only *try* to run a
command. Use it instead of an agent with `tools: [shell]` whenever the command and its arguments are known in advance.

| Key | Required | Value |
|---|---|---|
| `id`, `title`, `trigger` | as above | it can start with the workflow, after other steps, or from a button or an outcome |
| `run` | yes | the program, a path in the repository: `.py`, `.ps1`, `.sh`, `.js`, `.mjs`, `.exe` or an executable without extension. **Never `.cmd`/`.bat`** (cmd re-reads the arguments: a value with `&` would start another command) — write a `.ps1` |
| `args` | no | the arguments, **one per entry**, with `{variables}`: `["--code", "{code}"]`. Each arrives whole, spaces and `&` included: no shell reads it. A `files` variable cannot be an argument |
| `owner` | yes | the **role** that answers for it (in `responsabilita.md`): the step reaches that person's mail, they press «Start» |
| `sandbox` | no | `"strict"` (default): it writes only in its own copy, without network; `"network"`: also the network; `"off"`: no isolation, and the project must have «run code» on |
| `produces` | no | `[ { "id", "path" } ]`: the files it writes. **Only these** enter the round branch; anything else it writes is thrown away |

- **Exit code 0 = done**, anything else = failed (with the last error lines; «Restart» runs it again). Ten minutes at most.
- It runs in **a copy of the round branch of its own**, as its working folder: paths relative to the project root work;
  an argument that names a file of `produces` or a file/folder of the copy arrives as a full path.
- It is **not approved**: its files enter as soon as it ends. Want a check? Put a person's step after it.
- It has no `agent`, `person`, `task`, `outcomes`, `inputs`, `brief`, `approval`, `optional`. It **gives no variables**
  to the round, has **no buttons** (a step after it uses `"after"`) and is **never in a loop**. A later step receives
  its files with `{ "from": "<step>.<produces id>" }`.
- The program must exist in the repository when the round starts: write it (or ask for it) before the workflow uses it.
  Inside it, read the arguments in order and write the `produces` files; print what it does (the full log stays on the
  computer that ran it).
- An older MdExplorer refuses a workflow with a program step: tell the user that everyone needs the new version first.

```json
{ "id": "download", "title": "Download the tender document", "run": "tools/download-tender.mjs", "args": ["{code}"],
  "owner": "Account manager", "trigger": { "after": ["search"] },
  "produces": [ { "id": "call", "path": "tenders/*-call.md" } ] }
```

### Inputs

```json
"inputs": {
  "tender": "{tender_doc}",
  "criterion": "2 — competence",
  "sheets": { "from": ["technical.sheet", "legal.sheet"] },
  "summary": { "from": "summary.summary" },
  "focus": { "ask": "required", "label": "What this round must focus on" },
  "note": { "ask": "optional" }
}
```

Each parameter of the agent's prompt gets its value from **one** of four places:

- **An input named like a variable receives it by itself**: do not write `"code": "{code}"`. `CheckWorkflow` shows each
  such link as `info`, so it is never a silent coincidence. If the same name means two different things, rename one.
- **A string** is a text, with `{variables}`. A fixed text can contain a dot, so it is never read as a reference.
- **An object `{ "ask": "required" | "optional", "label"? }`** is an **entry point**: the owner of the agent writes the
  value when starting the step. `required`: the step does not start without it (not even with automatic start);
  `optional`: it may stay empty. `label` is what to ask; without it, the parameter's description.
- **An object `{ "from": … }`** is the approved output(s) of earlier steps, as `"<step>.<output>"`. The step must depend on
  them (through its trigger, directly or further up). For an output with `*`, the input gets the file **delivered in this
  round**, not the pattern.

### Triggers

| Form | Means |
|---|---|
| `{ "launch": true }` | the step is ready **when the workflow is started** (a person starts the workflow and gives its initial variables) |
| `{ "reply": "<id>", "to": "<step id>" }` | a person presses a button under that step: a reply of the agent's card, or an **outcome** of a person's step |
| `{ "after": ["<step id>", …], "wait": "all" \| "any" }` | those steps are finished |

- **Finished** means: approved, for an agent's step with outputs; done, for an agent without outputs; an outcome pressed,
  for a person's step.
- `after` with more than one step is **a wait**: `all` (default) starts at the last one, `any` at the first.
- `reply` to an agent: the button is declared in that agent's card and proposed by the job of the `to` step
  (`a2a.replies`). Every value it carries (its `values`, and `{name}` in its texts) is declared in `variables`, with
  `"from": "<that step>.<that button>"`.

### Loops (`loops[]`)

**"Until"** — after a rejection the step is redone, until it is approved:

```json
{ "id": "rework", "steps": ["technical", "legal"], "until": "approved", "restart": "manual", "max": 3 }
```

`restart`: `manual` (the person presses "Restart", the usual choice) or `auto`. `max`: leave it out for no limit.

**"For"** — the step is done a fixed number of rounds on purpose, each one approved: `{ "id": "rounds", "steps": ["draft"],
"times": 3 }`. Both kinds on one step: each round of the "for" is redone after a rejection as the "until" says. A loop
repeats **agents' steps with outputs** (otherwise there is nothing to approve); never a person's step.

## Creating a process — follow the method

Phases 1 to 5 above. In phase 3, for every **new** agent write its interface yourself from the workflow, with the
variables' names, and leave the body for phase 4. Check (`CheckWorkflow`) at the end of phase 3 and again at the end.

## Changing the pair — the procedure

Every change follows these steps, in this order. Do not skip the check.

1. **Say where the change belongs.** What a job *receives, reads, computes or delivers* → the card's interface. *Where a
   value comes from, what starts a step, who approves, who decides* → the workflow. A card never names a colleague; a
   workflow never says how to do a job.
2. **If it touches a variable, start from phase 2**: its `from`, then who uses it — and warn the user, as said there.
3. **Change the interface**, if it changes: add, rename or remove the `inputs` / `values` / `reads` / `outputs` /
   `replies` of the job. Keep the card's body (sections 2, 3 and 4 of `mde-agent`) consistent with it.
4. **Then every step that uses that job**: each input gets its value (by name, or written); each computed value fills a
   variable (by name, or in `values`); an output renamed or removed is renamed or removed in every `from`; a removed
   button is removed from every `trigger.reply` and every `from` of a variable.
5. **Check** with `CheckWorkflow` until `valid: true`.
6. **Tell the user**: which agents **must be trusted again** (their `a2a:` changed); that **open rounds keep the old
   version** and the change applies to the next round; which folders you created.

Typical changes:

| The user wants | You change |
|---|---|
| "the legal lead must also read the research" | card: add an input `research`; workflow: `"research": { "from": "search.research" }` in the `legal` step |
| "the technical lead must say if it is feasible, and the decision needs it" | card: `values: - { id: feasibility, … }` in its job; workflow: `"feasibility": { …, "from": "technical" }`, and the decision step after `technical` |
| "the summary must also update the register" | card: add an output `{ id: register, path: …, action: updates }` to the job |
| "only the account manager starts it" / "Management approves the contract sheet" | workflow: `"launch": { "by": "Account manager" }` / `"approval": { "by": "Management" }` on the step; `responsabilita.md` has the role |
| "the account manager decides after the summary" | workflow: a person's step `after: ["summary"]`, input `{ "from": "summary.summary" }`, outcomes |
| "two people approve, one after the other" | workflow: the agent's step (first approver) + a person's step (second) with outcomes "Approve" / "Reject" |
| "start the offer only if we bid" | workflow: the offer step with `"trigger": { "reply": "bid", "to": "decision" }` |

## The older form

MdExplorer reads only `mde_workflow: 4` and cards with the prompt. A `mde_workflow: 3` file, a step with `"skill"` or
`"start"`, or a card with `skills:` is refused, and the error says what to change:

1. Card with `skills:`: one card per job; `reads`, `outputs`, `values` at the `a2a:` level; inputs as prompt parameters.
2. Workflow: `"mde_workflow": 4`; variables `{ "description", "from" }`; no `"skill"`, `"start"`, `"x": "{x}"` in steps.
3. Check again. Rounds opened with the older form cannot go on: cancel them and start the workflow again.

## Rules that make a plan right

1. **One step per turn of work, not per agent.** The same agent can appear in many steps, with different jobs.
2. **Everything starts from a launch.** Every step must be reachable from a `"launch": true` through the triggers.
3. **No step points backwards.** Repetitions are loops, not triggers that go back.
4. **The owner starts its steps.** The workflow does not say who starts a step: each owner authorizes, or chooses automatic start.
5. **Folders and documents exist.** Every folder of an output exists (with a `README.md`); every `reads` exists, with its
   chapter; every role exists in `responsabilita.md`.
6. **Cards do not route.** A card that tells its agent to write to a colleague will see that message refused: make it a
   step.
7. **One step = one agent, one file, one approver.** More approvals are more steps.
7b. **Exact work is a program step, not an agent.** A command with known arguments runs as `run`, isolated; an agent
   decides, a program executes.
8. **One variable, one origin; a value arrives before it is used.**

## The document

````markdown
---
mde_type: workflow
title: How the work changes hands
workflow: sales.workflow.json
---

# How the work changes hands

## TL;DR
Three lines and three points (see the `mde-doc` skill).

## The round

```plantuml(@workflow, ./sales.workflow.json)
```

One or two sentences on how to read it.
````

- **Never draw the workflow by hand.** The block `plantuml(@workflow, …)` draws it from the workflow, the cards and
  `responsabilita.md` every time. A workflow with errors is not drawn: the errors are shown instead.
- **Leave the block empty**, or put only a `title` or a style in it. Never a direction (`left to right direction`): the
  workflow is always drawn from top to bottom, in the order things happen — sideways a large workflow becomes thousands
  of pixels wide and cannot be read. MdExplorer drops a direction written in the block.
- What the diagram shows: above each step, **one box with its people** (the roles, with what they do: «launches»,
  «starts», «approves») and **one green box with the documents it reads**, one per line; each
  step with its agent (blue = launched by a person, amber = started by its owner, grey = starts by itself; white with a
  person icon = a person's step); in **lilac** the documents a step delivers, with
  their note and verb; **hexagons** for buttons, outcomes and waits; an arrow from a file when a step receives that output;
  the red dashed arrow is "until approved", the thick blue one "for N rounds"; a dashed file is not written yet.
- Put the document and its `*.workflow.json` in `<city>/workflows/`, the output folders of its agents next to them, and
  link the document to the responsibilities document.

## Check before handing it over

Call **`CheckWorkflow`** (MdExplorer's MCP server, group `agents`) with the project's folder and the file's path, every
time you change the workflow **or a card it uses**.

- `valid: false`: there are `error` issues, each with its `path` (`steps[2].inputs.tender`), the reason and almost always
  the `fix` — what to write, ready to apply. A problem in a card names the step that uses it (`steps[0].agent`,
  `steps[0].skill`). Fix **all** of them and check again.
- **Check again after every fix.** While the file has reading errors (keys, origins that name nothing), MdExplorer does
  not join it to the cards, so the errors that need the cards (values, links, what arrives too late) appear only at the
  next check.
- **Fix in the method's order**: first the variables (`variables.*`: origins, values that arrive too late — phase 2), then
  the links (`inputs`, `values`, cards — phase 3), then the rest. A fix of phase 2 often removes errors of phase 3.
- **Tell the user what you corrected and why, in plain words**, not with the paths: «the step "Decide" used the
  technical verdict before anyone computed it: I made it start after "Technical sheet"».
- `warning` issues: tell the user (a value nobody receives, a variable nobody uses, the conversion from version 3).
- **`rounds` says whether MdExplorer also tried every possible round** (each button, each skipped optional step): it finds
  what reading the file cannot show. Its findings are `warning` issues too:
  - *the round can stop at a step*: on some path an input never arrives (a step that starts from «Stop» and uses a value
    only «Go on» carries). **Treat it as an error: fix it**, usually by changing the button or the step it starts from.
  - *called before its input is there*: it waits and then starts. Usually `"wait": "any"` where `all` was meant: ask the user
    which one they want.
  - *never starts in any possible round*: fix it, or remove the step.
  - `"checked": false`: the rounds were **not** tried, and `reason` says why. Never say they are fine. If Lean is not on this
    computer, tell the user they can add it in the workflow's «Variables and settings» window; the workflow works without it.
- `info` issues are not problems: they show what MdExplorer links by name. Read them: if two different things have the
  same name, rename one.
- An HTTP or connection error means the file was **not** checked: do not change it because of that; say so.

Without the MCP tool: `GET /api/A2A/workflow/check?projectPath=<folder>&path=<file>` on the running MdExplorer.

## A complete example

A tender round. The account manager's agent searches and offers a button per compatible tender; the technical and legal
leads' agents write their sheets, each started by its owner, with the tender and the research; Management approves the
contract sheet; the summary waits for both; the account manager decides.

```json
{
  "mde_workflow": 4,
  "title": "Tender: from the call to the decision",
  "variables": {
    "code":        { "description": "the tender's code, chosen with «Start the round»", "from": "search.start-round", "type": "text" },
    "tender":      { "description": "the tender document downloaded for that code", "from": "search.start-round", "type": "file" },
    "research":    { "description": "the account manager's research", "from": "search.start-round", "type": "file" },
    "feasibility": { "description": "the technical verdict: feasible, with conditions, or not", "from": "technical", "type": "text" }
  },
  "steps": [
    { "id": "search", "agent": "call-searcher", "title": "Search the calls",
      "trigger": { "launch": true } },
    { "id": "technical", "agent": "technical-lead", "title": "Technical sheet",
      "trigger": { "reply": "start-round", "to": "search" },
      "inputs": { "criterion": "2 — competence" } },
    { "id": "legal", "agent": "legal-lead", "title": "Contract sheet",
      "trigger": { "reply": "start-round", "to": "search" },
      "approval": { "by": "Management" },
      "inputs": { "criterion": "4 — contract risk" } },
    { "id": "summary", "agent": "tender-summarizer", "title": "Summary to decide",
      "trigger": { "after": ["technical", "legal"], "wait": "all" },
      "inputs": { "sheets": { "from": ["technical.sheet", "legal.sheet"] } } },
    { "id": "decision", "person": "Account manager", "title": "Decide whether to bid",
      "trigger": { "after": ["summary"] },
      "task": "Read the summary on tender {code} (technical verdict: {feasibility}) and decide whether we bid.",
      "inputs": { "summary": { "from": "summary.summary" } },
      "outcomes": [ { "id": "bid", "label": "We bid" }, { "id": "no-bid", "label": "We do not bid" } ] }
  ],
  "loops": [ { "id": "rework", "steps": ["technical", "legal"], "until": "approved", "restart": "manual" } ]
}
```

Each agent does one job, so the account manager's two jobs are **two agents**: `call-searcher` and `tender-summarizer`
(same owner). The `start-round` button is declared in the searcher's card with `values: [code, tender, research]`. The
prompts' parameters `CODE`, `TENDER` and `RESEARCH` are linked **by name**; only `criterion` and `sheets` are written.
The technical lead's card declares `values: - { id: feasibility, … }`: its agent delivers it, and the decision receives
it. A person starts this workflow from «Start a workflow»: it has no initial variable, so nothing is asked. The project's demo has the round in Italian: `citta-degli-agenti/gara/`.

## Checklist before handing it over

- [ ] You followed the method: process, variables, interfaces, bodies, check — and told the user which phase you are in.
- [ ] `mde_workflow: 4`, a `title`, at least one step with `"launch": true` (it starts with the workflow).
- [ ] Every agent does one job and has its prompt; no step has `skill` or `start`.
- [ ] Every agent step has `agent`, and its card exists; every person step has `person` (a role), `task`, `outcomes`;
      every program step has `run` (a file of the repository, not `.cmd`/`.bat`) and `owner` (a role), its `args` one per
      entry, its `sandbox` the least it needs.
- [ ] Every input of every job gets exactly one value (by name or written); every `from` names an output of a step this
      one depends on.
- [ ] Every variable has its `description`, one `from` and its `type`, equal to the `type:` of the parameters that receive
      it; every computed value fills a variable; every value arrives before the step that uses it.
- [ ] Every trigger has exactly one form, and `start` fits it.
- [ ] Every `{variable}`, and every value of a button or an outcome, is declared in `variables`, with that origin.
- [ ] Every role (`launch.by`, `person`, `approval.by`) is in `responsabilita.md`; every `reads` exists with its chapter; every output
      folder exists.
- [ ] Card values with a comma or a colon are quoted.
- [ ] No step points backwards; repetitions are loops, with the limits the user wants (or none).
- [ ] `CheckWorkflow` answers `valid: true`; you told the user about every warning, every agent to trust again, and that
      open rounds keep the old version.
- [ ] The document has `mde_type: workflow`, the TL;DR, and the `plantuml(@workflow, …)` block; it links `responsabilita.md`.

## What not to do

- Do not draw the workflow by hand, and do not describe it only in prose.
- Do not name a colleague in a card's interface or body: the workflow does the routing.
- Do not put in `brief` what an input already carries; do not list input files in it.
- Do not write a link the name already makes (`"code": "{code}"`, `"values": { "x": "x" }`).
- Do not start with the agents when the process is not written: their interfaces come from it.
- Do not add keys that are not in the vocabulary ("notes", "color"): they are errors.
- Do not name a person in `launch.by`, `person` or `approval.by`: name the role.
- Do not add a limit nobody asked for: a loop's `max` is the user's decision.
- Do not write `start` or `skill` in a step: the owner chooses how its steps start, and an agent has one job.
- Do not put two jobs in one agent: make two agents.
- Do not ask an agent to run a fixed command with `shell` when a program step can run it; do not turn off the isolation
  (`"sandbox": "off"`) unless the program really needs the rest of the computer, and say so to the user.
- Do not hide a repetition in the triggers (A after B, B after A): it is refused; write a loop.
