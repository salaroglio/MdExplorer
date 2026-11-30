import { AgentTurnDiaryEntry } from '../../services/agent-turn-diary.service';

/** Lo stato di uno strumento come lo mostra il pannello; `null` = una voce di prima del 30/11/2026, senza stato. */
export type DiaryToolState = 'running' | 'done' | 'failed' | 'left' | null;

/** Una riga del diario: una voce sola, o più strumenti della stessa famiglia uno dopo l'altro. */
export type DiaryRow =
  | { type: 'entry'; key: number; entry: AgentTurnDiaryEntry; state: DiaryToolState }
  | { type: 'group'; key: number; group: string; items: { entry: AgentTurnDiaryEntry; state: DiaryToolState }[]; state: DiaryToolState };

/** Le famiglie che si raggruppano: quelle in cui l'agente fa la stessa cosa molte volte di fila (legge, cerca…). */
export const GROUPABLE = ['read', 'list', 'search', 'create', 'edit', 'shell', 'web'];

/**
 * Dalle voci del diario alle righe da mostrare (30/11/2026: prima ogni strumento era una riga col nome interno e ogni
 * fine un «↳ ok» a sé, che non diceva di che cosa):
 * - uno strumento mostra il suo esito sulla sua riga (in corso, fatto, non riuscito); a turno finito, uno rimasto
 *   «in corso» è «non concluso»;
 * - strumenti della stessa famiglia uno dopo l'altro diventano un gruppo («Legge 12 file ▸»);
 * - i diari salvati prima, con le righe «↳ ok» / «↳ errore» a sé: l'«ok» sparisce, l'errore va sullo strumento di sopra.
 */
export function diaryRows(entries: AgentTurnDiaryEntry[], turnRunning: boolean): DiaryRow[] {
  const rows: DiaryRow[] = [];
  const stateOf = (e: AgentTurnDiaryEntry, legacyFailed: Set<number>): DiaryToolState => {
    if (legacyFailed.has(e.seq)) return 'failed';
    if (!e.status) return null;
    if (e.status === 'running') return turnRunning ? 'running' : 'left';
    return e.status === 'failed' ? 'failed' : 'done';
  };

  // Le righe di esito dei diari di prima: si attaccano allo strumento che le precede.
  const legacyFailed = new Set<number>();
  const visible: AgentTurnDiaryEntry[] = [];
  for (const e of entries) {
    if (e.kind === 'tool' && !e.status && (e.text || '').startsWith('↳')) {
      const failed = !/ok\s*$/i.test(e.text);
      const previous = visible.length ? visible[visible.length - 1] : null;
      if (previous && previous.kind === 'tool') {
        if (failed) legacyFailed.add(previous.seq);
        continue;
      }
      if (!failed) continue;
    }
    visible.push(e);
  }

  for (const e of visible) {
    const state = stateOf(e, legacyFailed);
    const last = rows.length ? rows[rows.length - 1] : null;
    const groupable = e.kind === 'tool' && !!e.group && GROUPABLE.includes(e.group);
    if (groupable && last) {
      if (last.type === 'group' && last.group === e.group) {
        last.items.push({ entry: e, state });
        last.state = groupState(last.items.map(i => i.state));
        continue;
      }
      if (last.type === 'entry' && last.entry.kind === 'tool' && last.entry.group === e.group) {
        const items = [{ entry: last.entry, state: last.state }, { entry: e, state }];
        rows[rows.length - 1] = { type: 'group', key: last.key, group: e.group!, items, state: groupState(items.map(i => i.state)) };
        continue;
      }
    }
    rows.push({ type: 'entry', key: e.seq, entry: e, state });
  }
  return rows;
}

/** Un gruppo è non riuscito se uno lo è, in corso se uno lo è, fatto se tutti lo sono. */
function groupState(states: DiaryToolState[]): DiaryToolState {
  if (states.includes('failed')) return 'failed';
  if (states.includes('running')) return 'running';
  if (states.includes('left')) return 'left';
  if (states.length && states.every(s => s === 'done')) return 'done';
  return null;
}
