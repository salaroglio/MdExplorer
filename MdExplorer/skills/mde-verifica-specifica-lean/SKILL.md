---
name: mde-verifica-specifica-lean
description: "Verifica con Lean che il processo descritto in una specifica di business regga: non si blocca, non lascia casi scoperti, rispetta le regole scritte nel testo. Prepara il documento di verifica (*.verifica.md) con le regole e le loro frasi, e racconta gli esiti. Solo quando l'utente chiede di VERIFICARE una specifica. Use when: verifica la specifica, questa specifica regge, ci sono casi non gestiti, il processo si può bloccare, dimostra la regola, regole di business, lean, lean-regola, documento di verifica, .verifica.md. NOT for: disegnare un diagramma (mde-plantuml), scrivere un'analisi (mde-doc), un workflow di agenti *.workflow.json (mde-workflow)."
mde:
  origin: mdexplorer
  version: 1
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

# Verificare una specifica con Lean

Tu capisci il testo e proponi; MdExplorer traduce il diagramma in Lean e Lean controlla tutti i casi; **la persona conferma** che le regole dicano quello che intendeva. Non decidi tu se una regola è vera, e non confermi al posto suo.

## Prima di cominciare: serve davvero?

| La specifica | Che cosa fai |
| --- | --- |
| ha già un diagramma di stato | usi quello, senza farne un altro |
| descrive un processo a parole: passaggi, decisioni, chi approva | proponi il diagramma e **aspetti la conferma** |
| non descrive un processo: un elenco di campi, un glossario, requisiti slegati | lo dici e ti fermi: niente diagramma e niente Lean |
| è un workflow di agenti (`*.workflow.json`) | non è questa la skill: `mde-workflow` |

Se l'utente ha chiesto solo un disegno o un'analisi, non verificare: al massimo proponilo in una riga.

## I passaggi

1. **Leggi la specifica** e cerca il processo: gli stati di una pratica, che cosa la fa avanzare, a quali condizioni, chi lo fa.
2. **Il diagramma.** Se manca, proponilo in chat, e accanto elenca **che cosa il testo non dice** («chi può rifiutare sopra i 1.000 €?»). Non riempire i buchi di tua iniziativa: sono la parte più utile. Dopo la conferma va **nella specifica**, non nel documento di verifica. Se il diagramma c'è ma la sintassi non va, proponi la correzione.
3. **Le regole.** Una per ogni frase del testo che impone qualcosa, con la frase copiata alla lettera.
4. **Scrivi il documento di verifica**, accanto alla specifica: `spese.md` → `spese.verifica.md`.
5. **Chiama `VerifySpecification`**. Se ci sono errori di scrittura, correggili e richiama.
6. **Confronta il Lean con il diagramma** (più sotto).
7. **Racconta gli esiti** e chiedi di confermare le regole nel documento, con «Conferma».

## Il diagramma, scritto perché Lean lo capisca

Per colori e aspetto vale `mde-plantuml`. Qui contano le frecce:

```
stato --> stato : evento [condizione] / chi
```

- `[*]` è l'inizio e la fine. La freccia che parte da `[*]` va senza etichetta. Ogni stato finale deve arrivare a `[*]`.
- Condizioni: `importo > 1000`, `esito = positivo`, `urgente`, `non urgente`; si uniscono con `e`, `o`. `[altrimenti]` = tutti gli altri casi: serve un'altra freccia dallo stesso stato, con lo stesso evento, la stessa persona e una condizione.
- I numeri senza punto delle migliaia: `1000`, `10,5`.
- Nomi degli stati in una parola sola: `DalCapo`; per un nome lungo `state "In attesa del capo" as DalCapo`.
- Si possono usare stati dentro altri stati e `<<choice>>`. Le parti in parallelo (`--`) non si sanno verificare.

## Il documento di verifica

`````markdown
# Verifica del rimborso spese

Il processo è descritto in [spese.md](spese.md).

```plantuml(@md, ./spese.md)
```

```lean-regola
maiStesso invia approva
---
Chi chiede non può approvare.
> Nessuno può approvare la propria richiesta.
```
`````

- `plantuml(@md, …)` mostra il diagramma di stato **che sta nella specifica**: non copiarlo. Se la specifica ne ha più d'uno, nel corpo del blocco scrivi il titolo del paragrafo di quello giusto.
- Un blocco `lean-regola` per regola: la regola su **una riga**, `---`, il significato in italiano, poi `>` con la frase del testo, uguale all'originale.
- Le regole valgono per il diagramma che le precede. Ne serve almeno una.
- `spese.verifica.json` lo scrive MdExplorer, con esiti e conferme: **non toccarlo mai**.

### Le regole

| Si scrive | Vuol dire |
| --- | --- |
| `arrivaSempre Approvata Rifiutata` | ogni pratica arriva a uno di questi stati |
| `puoArrivare Rifiutata` | almeno una pratica ci può arrivare |
| `maiSenzaPrima approva invia` | non si approva se prima non si è inviato |
| `maiStesso invia approva` | chi invia non può approvare la stessa pratica |
| `soloSe DalDirettore [importo > 1000]` | ci si arriva solo con questa condizione |
| `… quando [importo > 1000]` | in coda a una regola: vale solo in quei casi |
| `ipotesi ruoliDistinti richiedente capo` | si dà per certo che nessuno abbia tutti e due i ruoli |
| `ipotesi giriFiniti` | si dà per certo che da un giro prima o poi si esca |

I nomi sono quelli del diagramma: stati, eventi e persone.

- **Una frase che queste regole non coprono** non si forza dentro una regola simile: elencala a parte, «non verificata».
- **Un'ipotesi non è una scappatoia.** Non aggiungerla per far diventare vera una regola: si scrive solo se il testo o la persona lo dice.
- Non cambiare il diagramma per far tornare una regola: se la specifica ha un buco, si dice.

## Leggere la risposta

| `outcome` | Come lo racconti |
| --- | --- |
| `true` | vale in tutti i casi del diagramma |
| `violated` | con il caso concreto di `message` e `path`: «se chiede il capo, si approva da solo» |
| `empty` | parla di qualcosa che nel diagramma non succede mai: di solito è la regola o il diagramma da rivedere |
| `assumption` | data per certa, non dimostrata: dillo |
| `not verified` | non si sa |

- `verified: false`, o una risposta di errore: **non è stato dimostrato niente**. Riporta il motivo, non dire mai che il processo va bene.
- In `problems`, `isQuestion: true` è una domanda da girare alla persona («è voluto?»), non un errore.
- Lean controlla il diagramma e le regole, **non la traduzione dal testo**: per questo `reads` va confrontato con `meaning`, e la conferma resta alla persona.
- **I dati di una pratica si considerano fissi** lungo tutto il percorso. Se tornando indietro un dato può cambiare (la richiesta si corregge e l'importo sale), quel caso **non è verificato**: dillo.
- Parla di pratiche e persone, non di Lean, a meno che te lo chiedano.

## Il controllo sul traduttore

`lean` è il diagramma tradotto. Prendi le frecce **una per una** e di' con parole tue che cosa fa ciascuna secondo il Lean: da dove, verso dove, con quale evento, condizione e persona. Poi guarda la stessa freccia nel diagramma.

- Alcune differenze sono volute: `/start` e `/end` sono `[*]`; `altrimenti` diventa la negazione delle altre condizioni; una freccia che esce da uno stato composto c'è una volta per ogni stato interno; con numeri decimali tutti i valori sono moltiplicati (`10,5` → `105`).
- Se qualcosa davvero non torna, chiama `ReportTranslationDoubt` con la riga e il tipo, e dillo all'utente: quell'esito è da prendere con cautela. MdExplorer lo annota **senza nomi**, e parte solo se l'utente usa «Invia diagnostica».
- **Non correggere il Lean e non aggirare il problema** cambiando il diagramma: il rimedio va nel traduttore.
- Una regola violata non è un difetto del traduttore.

## Controllo finale

- [ ] Il diagramma sta in un posto solo, nella specifica, e la persona l'ha confermato.
- [ ] Ogni regola ha la sua frase, copiata alla lettera; le frasi senza regola sono elencate.
- [ ] `VerifySpecification` è stato chiamato sull'ultima versione del documento.
- [ ] Le frecce del Lean sono state confrontate con il diagramma.
- [ ] Violazioni, domande e ipotesi sono state dette tutte, con un esempio.
- [ ] Nessuna regola è stata confermata al posto della persona.
