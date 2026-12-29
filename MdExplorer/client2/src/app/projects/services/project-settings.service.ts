import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable, Subject } from 'rxjs';
import { tap } from 'rxjs/operators';
import { versionInfo } from '../../../environments/version';

/** Da dove viene un valore risolto del relay (catena: progetto → .development.yml → globale). */
export type RelaySettingSource = 'None' | 'Project' | 'DevelopmentYml' | 'Global';

export interface RelaySettings {
  relayUrl: string;
  relayUrlSource: RelaySettingSource;
  /** La chiave non viaggia mai verso il client: si sa solo se c'è. */
  hasApiKey: boolean;
  apiKeySource: RelaySettingSource;
  lastTestedAt: string | null;
  lastTestSuccess: boolean | null;
}

/**
 * Harness agentico del progetto: dove MdExplorer installa skill, agent e prompt.
 * Vive in .development.yml, quindi è una scelta del repository condivisa dal team.
 */
export type HarnessTarget = 'copilot' | 'opencode' | 'claude' | 'codex' | 'none';

export interface HarnessSetting {
  target: HarnessTarget;
  /** Il modello predefinito del progetto (harness.model in git); null = il default del motore. */
  model?: string | null;
  /**
   * false = il progetto non dichiara ancora l'harness (creato prima che la scelta esistesse):
   * `target` è quello dedotto dalle cartelle presenti sul disco.
   */
  declared: boolean;
}

/**
 * Il CLI con cui MarkAgent parla in questo progetto. Stessi nomi dell'harness, e non è un caso:
 * sono la stessa decisione vista da due lati — l'harness dice dove stanno skill, agenti e prompt,
 * il motore chi li legge.
 */
export type MarkAgentEngineId = 'copilot' | 'opencode' | 'claude' | 'codex' | 'none';

/**
 * Un gruppo di funzionalità del server MCP. L'elenco arriva dal server stesso
 * (`MdExplorer.Mcp --list-groups`), pesi compresi: qui non se ne tiene una copia.
 */
export interface McpToolGroup {
  id: string;
  mandatory: boolean;
  /** Non si sceglie: lo accendono la città degli agenti o gli agenti registrati nel progetto. */
  bound?: boolean;
  summary: string;
  toolCount: number;
  approxTokens: number;
  enabled: boolean;
}

export interface McpToolGroupsSetting {
  /** true = l'utente ha scelto; false = proposta in base alle integrazioni configurate. */
  chosen: boolean;
  groups: McpToolGroup[];
}

export interface MarkAgentEngineSetting {
  engine: MarkAgentEngineId;
  /**
   * true = il motore SEGUE l'ambiente agentico del repository (il caso normale). false = questa
   * macchina ha scelto un CLI diverso da quello dell'harness, dalla modalità avanzata.
   */
  linked: boolean;
  /** L'harness del repository, che arriva nella stessa risposta per non doverlo richiedere. */
  harness: HarnessTarget;
  declared: boolean;
}

export interface RelayTestResult {
  success: boolean;
  statusCode: number | null;
  message: string;
}

/** Un template da cui viene il progetto (riga «templates:» di .development.yml). */
export interface ProjectTemplateRow {
  id: string;
  url: string;
  kind?: string | null;
  language: string;
  example?: boolean | null;
  /** La teoria del template è nel progetto. */
  theory?: boolean | null;
  /** Il manifesto nel progetto ha la teoria nella lingua della riga: «Scarica la teoria» si può. */
  theoryAvailable?: boolean;
  version: string;
  detached?: string | null;
}

@Injectable({
  providedIn: 'root'
})
export class ProjectSettingsService {

  constructor(private http: HttpClient) { }

  getProjectSettings(): Observable<any[]> {
    const url = '../api/ProjectSettings/GetProjectSettings';
    return this.http.get<any[]>(url);
  }

  saveProjectSetting(setting: any): Observable<any> {
    const url = '../api/ProjectSettings/SaveProjectSetting';
    return this.http.post<any>(url, setting);
  }

  getRule1Setting(): Observable<any> {
    const url = '../api/ProjectSettings/GetRule1Setting';
    return this.http.get<any>(url);
  }

  setRule1Setting(enabled: boolean): Observable<any> {
    const url = '../api/ProjectSettings/SetRule1Setting';
    return this.http.post<any>(url, { enabled });
  }

  /** Chi mostra la fascia delle etichette sopra il documento la ricarica quando l'impostazione cambia. */
  readonly documentLabelsChanged$ = new Subject<boolean>();

  getDocumentLabelsSetting(): Observable<{enabled: boolean}> {
    return this.http.get<{enabled: boolean}>('../api/ProjectSettings/GetDocumentLabelsSetting');
  }

  setDocumentLabelsSetting(enabled: boolean): Observable<any> {
    return this.http.post('../api/ProjectSettings/SetDocumentLabelsSetting', { enabled })
      .pipe(tap(() => this.documentLabelsChanged$.next(enabled)));
  }

  /** Le etichette del documento aperto, già nella lingua dell'interfaccia (sola lettura dei metadati). */
  getDocumentLabels(projectPath: string, path: string): Observable<{ labels: DocumentLabel[] }> {
    return this.http.get<{ labels: DocumentLabel[] }>('../api/okf/labels', { params: { projectPath, path } });
  }

  getStickyScrollSetting(): Observable<{enabled: boolean}> {
    return this.http.get<{enabled: boolean}>('../api/ProjectSettings/GetStickyScrollSetting');
  }

  setStickyScrollSetting(enabled: boolean): Observable<any> {
    return this.http.post('../api/ProjectSettings/SetStickyScrollSetting', { enabled });
  }

  getLinkIndexingSetting(projectPath: string): Observable<any> {
    const url = '../api/ProjectSettings/GetLinkIndexingSetting';
    return this.http.get<any>(url, { params: { projectPath } });
  }

  setLinkIndexingSetting(enabled: boolean, projectPath: string): Observable<any> {
    const url = '../api/ProjectSettings/SetLinkIndexingSetting';
    return this.http.post<any>(url, { enabled, projectPath });
  }

  getPlantUmlKeepOriginalColorsSetting(projectPath: string): Observable<{enabled: boolean}> {
    const url = '../api/ProjectSettings/GetPlantUmlKeepOriginalColorsSetting';
    return this.http.get<{enabled: boolean}>(url, { params: { projectPath } });
  }

  setPlantUmlKeepOriginalColorsSetting(enabled: boolean, projectPath: string): Observable<any> {
    const url = '../api/ProjectSettings/SetPlantUmlKeepOriginalColorsSetting';
    return this.http.post<any>(url, { enabled, projectPath });
  }

  /** Gruppi di funzionalità MCP del progetto: quali esistono, quanto pesano, quali sono accesi. */
  getMcpToolGroups(projectPath: string): Observable<McpToolGroupsSetting> {
    const url = '../api/ProjectSettings/GetMcpToolGroups';
    return this.http.get<McpToolGroupsSetting>(url, { params: { projectPath } });
  }

  /** Salva i gruppi accesi. Quelli obbligatori li aggiunge il backend. */
  setMcpToolGroups(groups: string[], projectPath: string): Observable<{ groups: string[]; chosen: boolean }> {
    const url = '../api/ProjectSettings/SetMcpToolGroups';
    return this.http.post<{ groups: string[]; chosen: boolean }>(url, { groups, projectPath });
  }

  /** Il motore di MarkAgent per questo progetto, e se segue l'ambiente o no. */
  getMarkAgentEngine(projectPath: string): Observable<MarkAgentEngineSetting> {
    const url = '../api/ProjectSettings/GetMarkAgentEngine';
    return this.http.get<MarkAgentEngineSetting>(url, { params: { projectPath } });
  }

  /**
   * Scollega il motore dall'ambiente, o lo ricollega passando null. Non tocca il
   * .development.yml: cambiare l'ambiente è `setHarness`, perché quel file è committato.
   */
  setMarkAgentEngine(engine: MarkAgentEngineId | null, projectPath: string): Observable<{ engine: MarkAgentEngineId; linked: boolean }> {
    const url = '../api/ProjectSettings/SetMarkAgentEngine';
    return this.http.post<{ engine: MarkAgentEngineId; linked: boolean }>(url, { engine, projectPath });
  }

  /**
   * Modello Copilot della chat per questo progetto. null = lo sceglie il CLI.
   */
  setCopilotChatModelSetting(modelId: string | null, projectPath: string): Observable<{ modelId: string | null }> {
    const url = '../api/ProjectSettings/SetCopilotChatModelSetting';
    return this.http.post<{ modelId: string | null }>(url, { modelId, projectPath });
  }

  /**
   * La chat di MarkAgent può leggere pagine web in questo progetto: scelta di questo utente (userdb), spenta di default.
   */
  getChatWebAccessSetting(projectPath: string): Observable<{ enabled: boolean }> {
    const url = '../api/ProjectSettings/GetChatWebAccessSetting';
    return this.http.get<{ enabled: boolean }>(url, { params: { projectPath } });
  }

  setChatWebAccessSetting(enabled: boolean, projectPath: string): Observable<{ enabled: boolean }> {
    const url = '../api/ProjectSettings/SetChatWebAccessSetting';
    return this.http.post<{ enabled: boolean }>(url, { enabled, projectPath });
  }

  /**
   * Modello di Claude Code per MarkAgent in questo progetto: un id dell'elenco del CLI.
   * null = mai scelto (la chat usa sonnet).
   */
  setClaudeCodeChatModelSetting(modelId: string | null, projectPath: string): Observable<{ modelId: string | null }> {
    const url = '../api/ProjectSettings/SetClaudeCodeChatModelSetting';
    return this.http.post<{ modelId: string | null }>(url, { modelId, projectPath });
  }

  /**
   * Isolamento worktree: preferenza di QUESTA macchina (UserDB), non del repo — costa spazio
   * disco locale, quindi non si impone al team via git come le altre opzioni della città.
   */
  getAgentWorktreesSetting(projectPath: string): Observable<{
    enabled: boolean; isExplicit: boolean; defaultValue: boolean;
    /** Posti di lavoro del pool: quanti agenti possono lavorare insieme su questa macchina. */
    slots: number; defaultSlots: number; maxSlots: number;
  }> {
    return this.http.get<any>('../api/ProjectSettings/GetAgentWorktreesSetting', { params: { projectPath } });
  }

  /** `slots` assente = lascia il numero com'è; `null` = torna al default. */
  setAgentWorktreesSetting(enabled: boolean | null, projectPath: string, slots?: number | null): Observable<any> {
    return this.http.post<any>('../api/ProjectSettings/SetAgentWorktreesSetting',
      { enabled, projectPath, slots });
  }


  /**
   * Che cosa il grafo del codice fa da solo, per questo progetto su questa macchina (due scelte separate, spente di
   * partenza): `enabled` = la scansione del codice (all'apertura e dopo ogni turno di MarkAgent); `loadEnabled` = il
   * caricamento in Fuseki degli script già salvati (all'apertura e quando cambiano), che avvia Java.
   */
  getCodeGraphAutoScanSetting(projectPath: string): Observable<{ enabled: boolean; loadEnabled: boolean }> {
    return this.http.get<{ enabled: boolean; loadEnabled: boolean }>('../api/ProjectSettings/GetCodeGraphAutoScanSetting', { params: { projectPath } });
  }

  /** Si manda solo la scelta che cambia. */
  setCodeGraphAutoScanSetting(change: { enabled?: boolean; loadEnabled?: boolean }, projectPath: string): Observable<{ enabled: boolean; loadEnabled: boolean }> {
    return this.http.post<{ enabled: boolean; loadEnabled: boolean }>('../api/ProjectSettings/SetCodeGraphAutoScanSetting', { ...change, projectPath });
  }

  getTextIndexingSetting(projectPath: string): Observable<{enabled: boolean, extensions: string, defaultExtensions: string}> {
    const url = '../api/ProjectSettings/GetTextIndexingSetting';
    return this.http.get<{enabled: boolean, extensions: string, defaultExtensions: string}>(url, { params: { projectPath } });
  }

  /**
   * Modello di opencode per MarkAgent in questo progetto, scritto `provider/modello`.
   * null = mai scelto, decide il server.
   */
  setOpenCodeChatModelSetting(modelId: string | null, projectPath: string): Observable<{ modelId: string | null }> {
    const url = '../api/ProjectSettings/SetOpenCodeChatModelSetting';
    return this.http.post<{ modelId: string | null }>(url, { modelId, projectPath });
  }

  /** Il modello di Codex per MarkAgent in questo progetto; null = il predefinito dell'account. */
  setCodexChatModelSetting(modelId: string | null, projectPath: string): Observable<{ modelId: string | null }> {
    const url = '../api/ProjectSettings/SetCodexChatModelSetting';
    return this.http.post<{ modelId: string | null }>(url, { modelId, projectPath });
  }

  setTextIndexingSetting(enabled: boolean, extensions: string, projectPath: string): Observable<any> {
    const url = '../api/ProjectSettings/SetTextIndexingSetting';
    return this.http.post<any>(url, { enabled, extensions, projectPath });
  }

  getHarness(projectPath: string): Observable<HarnessSetting> {
    return this.http.get<HarnessSetting>('../api/ProjectSettings/GetHarness', { params: { projectPath } });
  }

  /**
   * Cambia l'harness e installa subito i file dove il nuovo harness li vuole.
   * Non rimuove quelli del precedente: sono file in un repository, possibilmente
   * personalizzati — la pulizia resta una scelta esplicita dell'utente.
   */
  setHarness(target: HarnessTarget, projectPath: string): Observable<{ target: HarnessTarget; model?: string | null }> {
    return this.http.post<{ target: HarnessTarget; model?: string | null }>('../api/ProjectSettings/SetHarness',
      { target, projectPath });
  }

  /** Il modello predefinito del progetto, scritto in .development.yml accanto al motore (vuoto = default del motore). */
  setHarnessModel(target: HarnessTarget, model: string, projectPath: string): Observable<{ target: HarnessTarget; model?: string | null }> {
    return this.http.post<{ target: HarnessTarget; model?: string | null }>('../api/ProjectSettings/SetHarness',
      { target, projectPath, model, changeModel: true });
  }

  /** Forces a full rebuild of the separate text index only (POST api/mdfiles/ReindexTextFiles). */
  reindexTextFiles(connectionId: string): Observable<any> {
    const url = '../api/mdfiles/ReindexTextFiles?connectionId=' + encodeURIComponent(connectionId || '');
    return this.http.post<any>(url, {});
  }

  // RAG Settings
  getRagStatus(): Observable<any> {
    const url = '../api/Rag/status';
    return this.http.get<any>(url);
  }

  enableRag(): Observable<any> {
    const url = '../api/Rag/enable';
    return this.http.post<any>(url, {});
  }

  disableRag(): Observable<any> {
    const url = '../api/Rag/disable';
    return this.http.post<any>(url, {});
  }

  reindexRag(projectPath: string): Observable<any> {
    const url = '../api/Rag/reindex';
    return this.http.post<any>(url, { projectPath });
  }

  /** Full project reindex: ignores the incremental fingerprints (links, FTS, embeddings). */
  reindexProject(connectionId: string): Observable<any> {
    const url = `../api/mdfiles/ReindexProject?ConnectionId=${connectionId}`;
    return this.http.post<any>(url, {});
  }

  clearRagIndex(projectPath: string): Observable<any> {
    const url = '../api/Rag/clear';
    return this.http.post<any>(url, { projectPath });
  }

  indexRagFile(filePath: string, projectPath: string, forceReindex = false): Observable<any> {
    const url = '../api/Rag/index-file';
    return this.http.post<any>(url, { filePath, projectPath, forceReindex });
  }

  indexRagDirectory(directoryPath: string, projectPath: string, forceReindex = false): Observable<any> {
    const url = '../api/Rag/index-directory';
    return this.http.post<any>(url, { directoryPath, projectPath, forceReindex });
  }

  // ============================================================
  //   Agent City / Federation activation (.development.yml, §12.4)
  // ============================================================
  getAgentCity(projectPath: string): Observable<{ enabled: boolean; ownershipDoc: string | null; workflowDocs: string[]; relayUrl: string | null; hasRoomSecret: boolean; useAgentWorktrees: boolean }> {
    return this.http.get<any>('../api/MdProjects/AgentCity', { params: { path: projectPath } });
  }

  /** I template da cui viene il progetto: le righe «templates:» di .development.yml. */
  getTemplates(projectPath: string): Observable<{ templates: ProjectTemplateRow[] }> {
    return this.http.get<{ templates: ProjectTemplateRow[] }>('../api/MdProjects/Templates', { params: { path: projectPath } });
  }

  /** «Aggiungi un metodo»: unisce il template al progetto con un commit; 400 { error } se non si può. */
  addTemplate(projectPath: string, templateUrl: string, language: string, example: boolean):
    Observable<{ id: string; title: string; version: string; notes: string[] }> {
    return this.http.post<{ id: string; title: string; version: string; notes: string[] }>('../api/MdProjects/AddTemplate',
      { path: projectPath, templateUrl, language, example, mdeVersion: versionInfo.version });
  }

  /** «Scarica la teoria» di un template del progetto, con un commit; 400 { error } se non si può. */
  addTheory(projectPath: string, id: string): Observable<{ id: string; title: string; version: string; notes: string[] }> {
    return this.http.post<{ id: string; title: string; version: string; notes: string[] }>('../api/MdProjects/AddTheory', { path: projectPath, id });
  }

  /** Stacca il progetto da un template, per sempre. */
  detachTemplate(projectPath: string, id: string): Observable<{ message: string }> {
    return this.http.post<{ message: string }>('../api/MdProjects/DetachTemplate', { path: projectPath, id });
  }

  /** «Accendi la città» (C6), o solo la sua documentazione se è già accesa: un commit; 400 { error } se non si può. */
  enableAgentCity(projectPath: string, guide: boolean, language: string): Observable<{ notes: string[]; agentCity: any }> {
    return this.http.post<{ notes: string[]; agentCity: any }>('../api/MdProjects/EnableAgentCity', { path: projectPath, guide, language });
  }

  /** Le regole delle schede degli agenti, uguali per il team (.development.yml, agentCards). */
  /** Il gruppo okf: di .development.yml: attivo per il team, e se il progetto è nato OKF. */
  getOkfSettings(projectPath: string): Observable<OkfSettings> {
    return this.http.get<OkfSettings>('../api/okf/settings', { params: { projectPath } });
  }

  /** Chi mostra qualcosa solo con OKF acceso (il pulsante degli attributi nella barra) lo ricarica quando la scelta cambia. */
  readonly okfChanged$ = new Subject<void>();

  setOkfEnabled(projectPath: string, enabled: boolean): Observable<OkfSettings> {
    return this.http.post<OkfSettings>('../api/okf/settings', { enabled }, { params: { projectPath } })
      .pipe(tap(() => this.okfChanged$.next()));
  }

  /** Gli attributi OKF di un documento e i tipi già usati nel progetto. */
  getOkfDocument(projectPath: string, path: string): Observable<OkfDocumentAttributes> {
    return this.http.get<OkfDocumentAttributes>('../api/okf/document', { params: { projectPath, path } });
  }

  saveOkfDocument(projectPath: string, request: { path: string; type: string; status: string; description: string; tags: string[] }): Observable<{ changed: boolean }> {
    return this.http.post<{ changed: boolean }>('../api/okf/document', request, { params: { projectPath } });
  }

  /** La verifica di conformità a OKF, di sola lettura; max = quante righe elencare. */
  checkOkf(projectPath: string, max: number): Observable<OkfCheckReport> {
    return this.http.get<OkfCheckReport>('../api/okf/check', { params: { projectPath, max: String(max) } });
  }

  /** La prova a secco della migrazione a OKF: che cosa cambierebbe, senza scrivere nulla. */
  previewOkfMigration(projectPath: string, max: number): Observable<OkfMigrationPreview> {
    return this.http.get<OkfMigrationPreview>('../api/okf/migration/preview', { params: { projectPath, max: String(max) } });
  }

  /** La migrazione a OKF: scrive i documenti su un ramo nuovo, in una sola registrazione. */
  applyOkfMigration(projectPath: string): Observable<OkfMigrationResult> {
    return this.http.post<OkfMigrationResult>('../api/okf/migration/apply', null, { params: { projectPath } })
      .pipe(tap(() => this.okfChanged$.next()));
  }

  /** Il ramo in cui si è, quelli da cui può partire una migrazione e le migrazioni ancora da concludere. */
  getOkfMigrationState(projectPath: string): Observable<OkfMigrationState> {
    return this.http.get<OkfMigrationState>('../api/okf/migration/state', { params: { projectPath } });
  }

  /** Porta il progetto sul ramo da cui partire, solo senza modifiche non registrate. */
  startOkfMigrationFrom(projectPath: string, branch: string): Observable<{ current: string }> {
    return this.http.post<{ current: string }>('../api/okf/migration/start-from', { branch }, { params: { projectPath } })
      .pipe(tap(() => this.okfChanged$.next()));
  }

  /** «Unisci» (al ramo di partenza) o «Abbandona»: in tutti e due i casi il progetto torna al ramo di partenza. */
  endOkfMigration(projectPath: string, how: 'merge' | 'abandon',
    body: { branch: string; base: string | null; tip: string }): Observable<OkfMigrationEnded> {
    return this.http.post<OkfMigrationEnded>(`../api/okf/migration/${how}`, body, { params: { projectPath } })
      .pipe(tap(() => this.okfChanged$.next()));
  }

  getAgentCards(projectPath: string): Observable<{ requireToolsAndRuntime: boolean }> {
    return this.http.get<{ requireToolsAndRuntime: boolean }>('../api/MdProjects/AgentCards', { params: { path: projectPath } });
  }

  setAgentCards(projectPath: string, requireToolsAndRuntime: boolean): Observable<{ requireToolsAndRuntime: boolean }> {
    return this.http.post<{ requireToolsAndRuntime: boolean }>('../api/MdProjects/SetAgentCards', { requireToolsAndRuntime }, { params: { path: projectPath } });
  }

  setAgentCity(projectPath: string, body: { enabled: boolean; ownershipDoc?: string; workflowDocs?: string[]; relayUrl?: string; useAgentWorktrees?: boolean }): Observable<any> {
    return this.http.post<any>('../api/MdProjects/SetAgentCity', body, { params: { path: projectPath } });
  }

  // ------------------------------------------------------------
  //   Relay della federazione: indirizzo + API key, PER PROGETTO.
  //   La chiave non attraversa mai il filo in uscita dal server:
  //   il GET dice solo se c'è e da dove arriva.
  // ------------------------------------------------------------
  getRelaySettings(projectPath: string): Observable<RelaySettings> {
    return this.http.get<RelaySettings>('../api/MdProjects/RelaySettings', { params: { path: projectPath } });
  }

  setRelaySettings(projectPath: string, body: { relayUrl?: string; apiKey?: string; clearApiKey?: boolean }): Observable<RelaySettings> {
    return this.http.post<RelaySettings>('../api/MdProjects/SetRelaySettings', body, { params: { path: projectPath } });
  }

  testRelaySettings(projectPath: string): Observable<RelayTestResult> {
    return this.http.post<RelayTestResult>('../api/MdProjects/TestRelaySettings', {}, { params: { path: projectPath } });
  }

  // ============================================================
  //   Knowledge Graph (Neo4j) settings + sync
  // ============================================================
  getKgSettings(projectId: string): Observable<any> {
    return this.http.get<any>(`../api/kg/settings/${encodeURIComponent(projectId)}`);
  }

  saveKgSettings(projectId: string, body: {
    enabled: boolean;
    uri: string;
    database: string;
    username: string;
    password: string;
    syncOnTocGeneration: boolean;
    syncOnKgFileSave: boolean;
  }): Observable<any> {
    return this.http.put<any>(`../api/kg/settings/${encodeURIComponent(projectId)}`, body);
  }

  testKgConnection(body: {
    projectId?: string;
    uri: string;
    database: string;
    username: string;
    password: string;
  }): Observable<{ success: boolean; error?: string; latencyMs: number }> {
    return this.http.post<any>('../api/kg/test-connection', body);
  }

  syncKgProject(projectId: string): Observable<any> {
    return this.http.post<any>('../api/kg/ingest/project', { projectId });
  }

  syncKgFolder(projectId: string, relativeFolderPath: string): Observable<any> {
    return this.http.post<any>('../api/kg/ingest/folder', { projectId, relativeFolderPath });
  }

  syncKgFile(projectId: string, relativeKgPath: string): Observable<any> {
    return this.http.post<any>('../api/kg/ingest/file', { projectId, relativeKgPath });
  }

  resetKg(projectId: string): Observable<any> {
    return this.http.post<any>('../api/kg/reset', { projectId, confirm: true });
  }

  getKgState(projectId: string): Observable<any> {
    return this.http.get<any>(`../api/kg/state/${encodeURIComponent(projectId)}`);
  }

  // ============================================================
  //   Apache Jena Fuseki settings (parallelo a KG/Neo4j)
  // ============================================================
  getFusekiSettings(projectId: string): Observable<any> {
    return this.http.get<any>(`../api/fs/settings/${encodeURIComponent(projectId)}`);
  }

  saveFusekiSettings(projectId: string, body: {
    enabled: boolean;
    uri: string;
    dataset: string;
    username: string;
    password: string;
    syncOnTocGeneration: boolean;
    syncOnKgFileSave: boolean;
  }): Observable<any> {
    return this.http.put<any>(`../api/fs/settings/${encodeURIComponent(projectId)}`, body);
  }

  testFusekiConnection(body: {
    projectId?: string;
    uri: string;
    dataset: string;
    username: string;
    password: string;
    autoCreateDataset?: boolean;
  }): Observable<{
    success: boolean;
    serverReachable: boolean;
    datasetExists: boolean;
    datasetCreated: boolean;
    dataset: string;
    error?: string;
    latencyMs: number;
  }> {
    return this.http.post<any>('../api/fs/test-connection', body);
  }

  ensureFusekiDataset(projectId: string): Observable<{ ok: boolean; dataset: string }> {
    return this.http.post<any>('../api/fs/ensure-dataset', { projectId });
  }

  // ============================================================
  //   Atlassian (Jira/Confluence) settings
  //   Shared config (base url, project keys, planning folder) -> .development.yml
  //   Personal token -> UserDB (encrypted). Both saved in one PUT.
  // ============================================================
  getAtlassianSettings(projectId: string): Observable<any> {
    return this.http.get<any>(`../api/atlassian/settings/${encodeURIComponent(projectId)}`);
  }

  saveAtlassianSettings(projectId: string, body: {
    enabled: boolean;
    jiraBaseUrl: string;
    jiraProjectKeys: string[];
    confluenceBaseUrl?: string;
    confluenceSpaceKeys?: string[];
    email: string;
    apiToken: string;
  }): Observable<any> {
    return this.http.put<any>(`../api/atlassian/settings/${encodeURIComponent(projectId)}`, body);
  }

  testAtlassianConnection(body: {
    projectId?: string;
    jiraBaseUrl: string;
    email: string;
    apiToken: string;
  }): Observable<{ success: boolean; error?: string; displayName?: string; latencyMs: number }> {
    return this.http.post<any>('../api/atlassian/test-connection', body);
  }

  // ============================================================
  //   Redmine (sprint 2026-10-27-Redmine)
  //   Indirizzo, progetti e formato del testo -> .development.yml; chiave API -> UserDB cifrata.
  // ============================================================
  getRedmineSettings(projectId: string): Observable<any> {
    return this.http.get<any>(`../api/redmine/settings/${encodeURIComponent(projectId)}`);
  }

  saveRedmineSettings(projectId: string, body: {
    enabled: boolean;
    baseUrl: string;
    projects: string[];
    textFormatting: string;
    apiKey: string;
  }): Observable<any> {
    return this.http.put<any>(`../api/redmine/settings/${encodeURIComponent(projectId)}`, body);
  }

  testRedmineConnection(body: {
    projectId?: string;
    baseUrl: string;
    apiKey: string;
  }): Observable<{ success: boolean; error?: string; user?: { name: string; login: string }; latencyMs: number }> {
    return this.http.post<any>('../api/redmine/test-connection', body);
  }
}

export interface OkfSettings {
  enabled: boolean;
  native: boolean;
  migrated?: boolean;
}

export interface OkfDocumentAttributes {
  type: string | null;
  status: string | null;
  description: string | null;
  tags: string[];
  types: string[];
}

export interface DocumentLabel {
  kind: 'type' | 'author' | 'date' | 'status' | 'trust' | 'stale' | 'warning';
  text: string;
  tone: 'neutral' | 'ok' | 'warn';
}

export interface OkfMigrationPreview {
  documents: number;
  toMigrate: number;
  unchanged: number;
  repaired: number;
  movedKeys: { key: string; documents: number }[];
  addedTypes: { type: string; documents: number }[];
  refused: { path: string; reason: string }[];
  refusedTotal: number;
}

export interface OkfMigrationResult {
  migrated: boolean;
  nothingToDo: boolean;
  error: string | null;
  details: string[];
  branch: string | null;
  previousBranch: string | null;
  commit: string | null;
  documents: number;
  repaired: number;
  addedTypes: { type: string; documents: number }[];
  outsideRepository: number;
  /** Il ramo di partenza non è stato aggiornato prima di migrare, e perché. */
  note?: string | null;
}

export interface OkfOpenMigration {
  branch: string;
  tip: string;
  documents: number;
  /** Il ramo di partenza; null per le migrazioni che non l'hanno scritto: si sceglie fra candidates. */
  base: string | null;
  baseMissing: boolean;
  candidates: string[];
  otherCommits: string[];
  published: boolean;
  current: boolean;
}

export interface OkfMigrationState {
  current: string | null;
  branches: string[];
  open: OkfOpenMigration[];
}

export interface OkfMigrationEnded {
  error: string | null;
  details: string[];
  base: string | null;
  branch: string;
  commit: string | null;
  remigrated: string[];
  added: string[];
  left: string[];
  notes: string[];
}

export interface OkfCheckReport {
  okfVersion: string;
  conformant: boolean;
  documents: number;
  counts: { conformant: number; missingType: number; unreadableFrontMatter: number; noFrontMatter: number };
  types: { type: string; documents: number }[];
  notConformant: { path: string; state: string; detail: string | null }[];
  notConformantTotal: number;
  findings: { path: string; kind: string; warning: boolean; message: string }[];
  findingsTotal: number;
}
