import { AgentLaunchDialogComponent } from './agent-launch-dialog.component';

/**
 * Un parametro del prompt con lo stesso nome di una variabile del workflow (30/11/2026): si scrive una volta sola, nei
 * parametri, ed entra sia nell'agente sia, come valore costante, nel workflow. «Valori del workflow» chiede solo il resto.
 */
describe('AgentLaunchDialogComponent — valori condivisi tra agente e workflow', () => {
  function dialog(): AgentLaunchDialogComponent {
    // Solo la logica dei valori: niente servizi, niente modello.
    const d = Object.create(AgentLaunchDialogComponent.prototype) as AgentLaunchDialogComponent;
    d.parameters = [{ name: 'documenti', description: '', picker: 'dir' } as any, { name: 'tono', description: '' } as any];
    d.roundPlan = { workflow: 'Collaudo', step: 'Delimitare', variables: [{ name: 'documenti', description: '' }, { name: 'iniziativa', description: '' }] } as any;
    d.paramValues = {};
    d.roundValues = {};
    return d;
  }

  it('marks the parameter that also goes into the workflow and asks the workflow only for the rest', () => {
    const d = dialog();

    expect(d.isShared('documenti')).toBeTrue();
    expect(d.isShared('tono')).toBeFalse();
    expect(d.workflowOnly().map(v => v.name)).toEqual(['iniziativa']);
    expect(d.sharedNames()).toBe('documenti');
  });

  it('sends the parameter value to the workflow, written once', () => {
    const d = dialog();
    d.paramValues['documenti'] = 'docs/requisiti';
    d.paramValues['tono'] = 'formale';
    d.roundValues['iniziativa'] = 'Acme';

    expect((d as any).workflowValues()).toEqual({ documenti: 'docs/requisiti', iniziativa: 'Acme' });
  });

  it('does not launch while a workflow value is empty, wherever it is written', () => {
    const d = dialog();
    d.paramValues['tono'] = 'formale';
    d.roundValues['iniziativa'] = 'Acme';
    (d as any).isLaunching = false;

    expect(Object.values((d as any).workflowValues()).every((v: any) => v.trim().length > 0)).toBeFalse();
    d.paramValues['documenti'] = 'docs/a';
    expect(Object.values((d as any).workflowValues()).every((v: any) => v.trim().length > 0)).toBeTrue();
  });
});
