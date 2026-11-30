import { AgentTurnDiaryEntry } from '../../services/agent-turn-diary.service';
import { DiaryRow, diaryRows } from './agent-turn-diary-rows';

/** 30/11/2026: il diario di un agente della città, da liste di percorsi e di «↳ ok» a righe che si capiscono. */
describe('diaryRows', () => {
  let seq = 0;
  beforeEach(() => seq = 0);

  function tool(text: string, group: string | null, status: 'running' | 'done' | 'failed' | null, detail: string | null = null): AgentTurnDiaryEntry {
    return { seq: ++seq, kind: 'tool', text, atUtc: '', revision: seq, callId: 'c' + seq, status, group, detail };
  }

  function other(kind: 'message' | 'thinking' | 'error', text: string): AgentTurnDiaryEntry {
    return { seq: ++seq, kind, text, atUtc: '', revision: seq };
  }

  /** Una riga come testo: «voce:stato:testo» o «gruppo:famiglia:stato:quanti». */
  function shown(rows: DiaryRow[]): string[] {
    return rows.map(r => r.type === 'group'
      ? `group:${r.group}:${r.state}:${r.items.length}`
      : `${r.entry.kind}:${r.state}:${r.entry.text}`);
  }

  it('groups the same kind of work done one after the other', () => {
    const rows = diaryRows([
      tool('Cerca i file docs/**/*.md', 'search', 'done'),
      tool('Legge docs/note.md', 'read', 'done'),
      tool('Legge docs/offerta.md', 'read', 'failed', 'Path does not exist'),
      tool('Legge docs/altro.md', 'read', 'done'),
      other('message', 'Ho letto.'),
      tool('Legge docs/fine.md', 'read', 'done'),
    ], false);

    expect(shown(rows)).toEqual([
      'tool:done:Cerca i file docs/**/*.md',
      'group:read:failed:3',
      'message:null:Ho letto.',
      'tool:done:Legge docs/fine.md',
    ]);
  });

  it('never groups planning, sub-agents or unknown tools', () => {
    const rows = diaryRows([
      tool('Ora: Exploring', 'plan', 'done'),
      tool('Ora: Writing', 'plan', 'done'),
    ], false);

    expect(rows.length).toBe(2);
  });

  it('shows a tool still running while the turn runs, and as not finished after', () => {
    const entries = [tool('Esegue: npm test', 'shell', 'running')];

    expect(shown(diaryRows(entries, true))).toEqual(['tool:running:Esegue: npm test']);
    expect(shown(diaryRows(entries, false))).toEqual(['tool:left:Esegue: npm test']);
  });

  it('reads the diaries saved before: drops «↳ ok» and puts «↳ errore» on the tool above', () => {
    const rows = diaryRows([
      tool('view · /p/docs/a.md', null, null),
      tool('↳ ok', null, null),
      tool('bash · npm test', null, null),
      tool('↳ errore', null, null),
      tool('↳ ok', null, null),
    ], false);

    expect(shown(rows)).toEqual(['tool:null:view · /p/docs/a.md', 'tool:failed:bash · npm test']);
  });
});
