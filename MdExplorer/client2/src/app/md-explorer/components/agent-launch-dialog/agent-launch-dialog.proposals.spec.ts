import { AgentLaunchDialogComponent } from './agent-launch-dialog.component';

/**
 * Parametri del prompt e variabili del giro con lo stesso nome (metodo del 30/11/2026): stesso nome non vuol dire stessa
 * cosa, quindi la finestra PROPONE il valore dell'altro, e non lo copia da sola.
 */
describe('AgentLaunchDialogComponent — proposte per nome', () => {
  function dialog(): AgentLaunchDialogComponent {
    // Solo la logica delle proposte: niente servizi, niente modello.
    const d = Object.create(AgentLaunchDialogComponent.prototype) as AgentLaunchDialogComponent;
    d.parameters = [{ name: 'documenti', description: '', defaultValue: '', picker: 'dir' } as any, { name: 'tono', description: '' } as any];
    d.roundPlan = { workflow: 'Collaudo', step: 'Delimitare', variables: [{ name: 'documenti', description: '' }, { name: 'iniziativa', description: '' }] } as any;
    d.paramValues = {};
    d.roundValues = {};
    return d;
  }

  it('proposes the parameter value to the round variable with the same name, without copying it', () => {
    const d = dialog();
    d.paramValues['documenti'] = ' docs/requisiti ';

    expect(d.proposalFromParam('documenti')).toBe('docs/requisiti');
    expect(d.roundValues['documenti']).toBeUndefined();

    d.useParamValue('documenti');
    expect(d.roundValues['documenti']).toBe('docs/requisiti');
    expect(d.proposalFromParam('documenti')).toBeNull();
  });

  it('proposes the round value to the parameter, the other way round', () => {
    const d = dialog();
    d.roundValues['documenti'] = 'docs/a';

    expect(d.proposalFromRound('documenti')).toBe('docs/a');
    d.useRoundValue('documenti');
    expect(d.paramValues['documenti']).toBe('docs/a');
  });

  it('proposes nothing without a namesake or a value', () => {
    const d = dialog();
    d.paramValues['tono'] = 'formale';
    d.roundValues['iniziativa'] = 'Acme';

    expect(d.proposalFromParam('iniziativa')).toBeNull();
    expect(d.proposalFromRound('tono')).toBeNull();
    expect(d.proposalFromParam('documenti')).toBeNull();
  });
});
