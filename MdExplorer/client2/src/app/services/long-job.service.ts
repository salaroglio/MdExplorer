import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Injectable } from '@angular/core';
import { Observable, firstValueFrom } from 'rxjs';

/** Per quanto si insiste se il servizio non risponde, prima di dirlo. */
const UNREACHABLE_AFTER_MS = 120_000;

/** La connessione è caduta: nessuna risposta, nemmeno di errore. */
export function connectionLost(err: any): boolean { return err instanceof HttpErrorResponse && err.status === 0; }

/** Ripete una domanda finché la connessione non torna, al più per {@link UNREACHABLE_AFTER_MS}. Gli altri errori passano. */
export async function askUntilAnswered<T>(ask: () => Observable<T>, stopped: () => boolean = () => false): Promise<T> {
  const giveUpAt = Date.now() + UNREACHABLE_AFTER_MS;
  for (;;) {
    try { return await firstValueFrom(ask()); }
    catch (err) {
      if (!connectionLost(err) || stopped() || Date.now() > giveUpAt) { throw err; }
      await wait(2000);
    }
  }
}

export function wait(ms: number): Promise<void> { return new Promise(r => setTimeout(r, ms)); }

/**
 * Un lavoro lungo del servizio (23/12/2026). La richiesta che lo avvia risponde subito con `jobId`; poi si chiede a che
 * punto è con richieste brevi. Prima la richiesta restava aperta fino alla fine: la finestra ha 6 connessioni in tutto, i
 * ricalcoli del grafo le occupavano, e un cambio di rete li interrompeva. Ora una domanda persa si ripete e basta.
 * Per chi chiama non cambia niente: un valore alla fine, o l'errore che avrebbe dato la richiesta.
 */
@Injectable({ providedIn: 'root' })
export class LongJobService {
  constructor(private http: HttpClient) { }

  run<T>(url: string, body: any): Observable<T> {
    return new Observable<T>(observer => {
      this.follow<T>(url, body, () => observer.closed).then(
        value => { observer.next(value); observer.complete(); },
        err => observer.error(err));
    });
  }

  private async follow<T>(url: string, body: any, stopped: () => boolean): Promise<T> {
    // se la risposta va persa si può richiedere: lo stesso lavoro già in corso non parte due volte
    const { jobId } = await askUntilAnswered(() => this.http.post<{ jobId: string }>(url, body, { params: { background: 'true' } }), stopped);
    for (let delay = 300; !stopped(); delay = Math.min(delay * 1.5, 2000)) {
      await wait(delay);
      const job = await askUntilAnswered(() => this.http.get<{ done: boolean; status: number; result: any }>('../api/codegraph/jobs/' + jobId), stopped);
      if (!job.done) { continue; }
      if (job.status < 400) { return job.result; }
      throw new HttpErrorResponse({ status: job.status, url, error: job.result });
    }
    return undefined as any;   // chi aspettava se n'è andato: il lavoro prosegue nel servizio
  }
}
