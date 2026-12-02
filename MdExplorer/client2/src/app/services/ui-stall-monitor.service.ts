import { Injectable, NgZone } from '@angular/core';

/**
 * La finestra si accorge da sé di non rispondere, e lo dice al servizio (POST api/Diagnostics/UiStall), che lo scrive
 * nel registro accanto a ciò che i processi stavano facendo: è così che «non riesco a scrivere» arriva in «Invia
 * diagnostica» (23/11/2026, un PC lento dove la casella di MarkAgent non prendeva i tasti).
 *
 * Due misure, fuori da Angular per non pesare a loro volta:
 *  - un battito ogni mezzo secondo: se arriva in ritardo, il ciclo della finestra era bloccato per quel tempo;
 *  - da un tasto premuto al ridisegno successivo: quanto ha aspettato il carattere prima di comparire.
 *  - chi teneva occupata la finestra: Chromium dice, per ogni ridisegno lungo, quali script giravano, da quale file e
 *    funzione e chi li aveva chiamati (un timer, un evento, una risposta di rete). È ciò che distingue «la macchina è
 *    lenta» da «questo pezzo dell'applicazione gira troppo».
 * Si spedisce al più un rapporto ogni 30 secondi, e solo se c'è stato qualcosa.
 */
@Injectable({ providedIn: 'root' })
export class UiStallMonitorService {
  private static readonly BEAT_MS = 500;
  /** Un battito in ritardo di più di così è un blocco che si sente. */
  private static readonly STALL_MS = 300;
  /** Un tasto che compare dopo più di così si sente «in ritardo». */
  private static readonly SLOW_KEY_MS = 150;
  private static readonly REPORT_EVERY_MS = 30000;

  private started = false;
  private count = 0;
  private maxMs = 0;
  private totalMs = 0;
  private slowKeys = 0;
  private maxKeyMs = 0;
  /** Chi ha tenuto occupata la finestra: «chi l'ha chiamato | file | funzione | finestra» → tempo e volte. */
  private culprits = new Map<string, { totalMs: number; maxMs: number; count: number }>();
  /** Un blocco lungo almeno così fa partire il campionamento delle funzioni. */
  private static readonly SAMPLE_AFTER_MS = 1000;
  private static readonly SAMPLE_FOR_MS = 10000;
  private static readonly SAMPLE_EVERY_MS = 10;
  /** Il campionamento in corso, e le funzioni dell'ultimo finito (vanno nel prossimo rapporto). */
  private sampling = false;
  private functions: string[] = [];

  constructor(private zone: NgZone) {}

  start(): void {
    if (this.started) return;
    this.started = true;
    this.zone.runOutsideAngular(() => {
      let last = performance.now();
      setInterval(() => {
        const now = performance.now();
        const late = now - last - UiStallMonitorService.BEAT_MS;
        last = now;
        // Una finestra nascosta o ridotta a icona ha i timer rallentati dal browser: non è un blocco.
        if (document.hidden) return;
        if (late >= UiStallMonitorService.STALL_MS) {
          this.count++;
          this.totalMs += late;
          this.maxMs = Math.max(this.maxMs, late);
        }
        if (late >= UiStallMonitorService.SAMPLE_AFTER_MS) this.sampleFunctions();
      }, UiStallMonitorService.BEAT_MS);

      document.addEventListener('keydown', () => {
        const pressed = performance.now();
        requestAnimationFrame(() => {
          const waited = performance.now() - pressed;
          if (waited >= UiStallMonitorService.SLOW_KEY_MS) {
            this.slowKeys++;
            this.maxKeyMs = Math.max(this.maxKeyMs, waited);
          }
        });
      }, { capture: true, passive: true });

      this.watchLongFrames();
      setInterval(() => this.report(), UiStallMonitorService.REPORT_EVERY_MS);
    });
  }

  /**
   * I ridisegni lunghi, con gli script che li hanno occupati (`long-animation-frame`, Chromium 123+). Dove non c'è,
   * restano le altre due misure. Del file si tiene solo il nome: niente indirizzi, niente parametri.
   */
  private watchLongFrames(): void {
    try {
      const observer = new PerformanceObserver(list => {
        for (const frame of list.getEntries() as any[]) {
          if (frame.duration < UiStallMonitorService.STALL_MS) continue;
          let inScripts = 0;
          for (const script of frame.scripts || []) {
            inScripts += script.duration;
            if (script.duration < 100) continue;
            const file = String(script.sourceURL || '').split('?')[0].split('#')[0].split('/').pop() || '(pagina)';
            this.blame(`${script.invoker || script.invokerType || '?'} | ${file} | ${script.sourceFunctionName || '(anonima)'} | ${script.windowAttribution || '?'}`, script.duration);
          }
          // Il tempo che non è di nessuno script: calcolo degli stili, impaginazione, disegno.
          const rest = frame.duration - inScripts;
          if (rest >= 100) this.blame('(nessuno script: stili, impaginazione, disegno)', rest);
        }
      });
      observer.observe({ type: 'long-animation-frame', buffered: true } as any);
    } catch { /* questo Chromium non lo ha: si va avanti con il battito e i tasti */ }
  }

  /**
   * Quali funzioni consumano il tempo (02/12/2026, dal cliente: mezz'ora di finestra bloccata, e il rapporto diceva solo
   * «un evento → Angular», mai il componente). Dopo un blocco lungo Chromium campiona lo stack ogni 10 ms per dieci secondi
   * (JS Self-Profiling; la pagina lo permette con l'intestazione `Document-Policy: js-profiling`, messa dal servizio): se la
   * finestra continua a bloccarsi, i campioni dicono dove. Un campionamento per rapporto, e solo dopo un blocco: quando
   * tutto va bene non gira niente. Dove il campionatore non c'è si resta alle altre misure.
   */
  private sampleFunctions(): void {
    const Profiler = (window as any).Profiler;
    if (this.sampling || this.functions.length > 0 || typeof Profiler !== 'function') return;
    let profiler: any;
    try {
      profiler = new Profiler({ sampleInterval: UiStallMonitorService.SAMPLE_EVERY_MS, maxBufferSize: 2 * UiStallMonitorService.SAMPLE_FOR_MS / UiStallMonitorService.SAMPLE_EVERY_MS });
    } catch { return; /* la pagina non lo permette (un servizio più vecchio, senza l'intestazione) */ }
    this.sampling = true;
    let stopped = false;
    const stop = () => {
      if (stopped) return;
      stopped = true;
      profiler.stop()
        .then((trace: any) => { this.functions = UiStallMonitorService.heaviest(trace, profiler.sampleInterval || UiStallMonitorService.SAMPLE_EVERY_MS); })
        .catch(() => { /* niente campioni: restano le altre misure */ })
        .finally(() => { this.sampling = false; });
    };
    profiler.addEventListener('samplebufferfull', stop);
    setTimeout(stop, UiStallMonitorService.SAMPLE_FOR_MS);
  }

  /**
   * Dai campioni alle righe del rapporto: le funzioni col più tempo «da sole» (in cima allo stack: dove il processore
   * stava davvero) e quelle dell'applicazione col più tempo «in tutto» (comprese le funzioni che chiamano: da quale
   * componente si arriva lì). Di ogni funzione il nome, il file senza indirizzo, riga e colonna: con le mappe dei
   * sorgenti di quella versione si risale al sorgente. Pubblica e statica: si prova senza una finestra.
   */
  static heaviest(trace: any, everyMs: number): string[] {
    const frames: any[] = trace?.frames || [];
    const stacks: any[] = trace?.stacks || [];
    const samples: any[] = trace?.samples || [];
    const file = (frame: any) => String((trace?.resources || [])[frame.resourceId] || '').split('?')[0].split('#')[0].split('/').pop() || '(motore)';
    const label = (frame: any) => `${frame.name || '(anonima)'} ${file(frame)}${frame.line ? ':' + frame.line + ':' + (frame.column || 0) : ''}`;
    // la piattaforma di Angular e le librerie: ci si passa sempre, non dicono quale pezzo dell'applicazione è lento
    const platform = (frame: any) => /^(polyfills|vendor|runtime)\./.test(file(frame)) || file(frame) === '(motore)';
    const self = new Map<number, number>();
    const total = new Map<number, number>();
    let busy = 0;
    for (const sample of samples) {
      if (sample.stackId === undefined || sample.stackId === null) continue;   // fermo, o fuori da JavaScript
      busy++;
      let stack = stacks[sample.stackId];
      if (!stack) continue;
      self.set(stack.frameId, (self.get(stack.frameId) || 0) + 1);
      const seen = new Set<number>();
      for (let depth = 0; stack && depth < 2000; depth++) {
        if (!seen.has(stack.frameId)) { seen.add(stack.frameId); total.set(stack.frameId, (total.get(stack.frameId) || 0) + 1); }
        stack = stack.parentId === undefined || stack.parentId === null ? null : stacks[stack.parentId];
      }
    }
    if (busy === 0) return [];
    // sotto l'1% del tempo in JavaScript (e sotto tre campioni) è rumore: il campionatore stesso, un timer passato di lì
    const least = Math.max(3, busy / 100);
    const top = (counts: Map<number, number>, keep: (frame: any) => boolean, how: string) => [...counts.entries()]
      .filter(([id, n]) => n >= least && frames[id] && keep(frames[id]))
      .sort((a, b) => b[1] - a[1]).slice(0, 6)
      .map(([id, n]) => `${Math.round(n * everyMs)} ms ${how}: ${label(frames[id])}`);
    return [
      `campionati ${Math.round(samples.length * everyMs)} ms, ${Math.round(busy * everyMs)} in JavaScript`,
      ...top(self, () => true, 'da sola'),
      ...top(total, frame => !platform(frame), 'in tutto'),
    ];
  }

  /** Quanti elementi ha la pagina, e quanti i suoi riquadri (il documento aperto): tanti elementi = stili e impaginazione lenti. */
  private static elements(): { page: number; frames: number } {
    let frames = 0;
    for (const frame of Array.from(document.querySelectorAll('iframe'))) {
      try { frames += (frame as HTMLIFrameElement).contentDocument?.getElementsByTagName('*').length || 0; } catch { /* un'altra origine */ }
    }
    return { page: document.getElementsByTagName('*').length, frames };
  }

  private blame(who: string, ms: number): void {
    const known = this.culprits.get(who) || { totalMs: 0, maxMs: 0, count: 0 };
    known.totalMs += ms; known.maxMs = Math.max(known.maxMs, ms); known.count++;
    this.culprits.set(who, known);
  }

  private report(): void {
    if (this.count === 0 && this.slowKeys === 0 && this.culprits.size === 0) return;
    const culprits = [...this.culprits.entries()]
      .sort((a, b) => b[1].totalMs - a[1].totalMs).slice(0, 8)
      .map(([who, v]) => `${Math.round(v.totalMs)} ms in ${v.count} volte (max ${Math.round(v.maxMs)}): ${who}`);
    this.culprits.clear();
    const functions = this.functions;
    this.functions = [];
    const elements = UiStallMonitorService.elements();
    const body = JSON.stringify({
      count: this.count,
      maxMs: Math.round(this.maxMs),
      totalMs: Math.round(this.totalMs),
      slowKeys: this.slowKeys,
      maxKeyMs: Math.round(this.maxKeyMs),
      windowSeconds: UiStallMonitorService.REPORT_EVERY_MS / 1000,
      route: location.pathname,
      culprits,
      functions,
      pageElements: elements.page,
      frameElements: elements.frames,
    });
    this.count = 0; this.maxMs = 0; this.totalMs = 0; this.slowKeys = 0; this.maxKeyMs = 0;
    // Senza HttpClient: niente intercettori, niente giro di Angular. Se il servizio non risponde, il rapporto si perde.
    fetch('/api/Diagnostics/UiStall', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body, keepalive: true })
      .catch(() => { /* la misura non deve mai disturbare l'applicazione */ });
  }
}
