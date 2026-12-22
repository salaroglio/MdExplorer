import { BehaviorSubject, Subject } from 'rxjs';
import { MdFileService } from './md-file.service';
import { MdFile } from '../models/md-file';

/**
 * Entrare nella copia di un agente e uscirne cambia la cartella mostrata, non il progetto aperto (22/12/2026): gli
 * eventi del disco dell'altra cartella non devono far comparire le sue cartelle una seconda volta.
 */
describe('MdFileService: la cartella mostrata dall\'albero', () => {
  const project = '/p';
  const copy = '/p/.worktrees/slot-1';
  let service: MdFileService;

  function show(root: string): void {
    const end = new MdFile('root', root, 0, false);
    end.type = 'emptyroot';
    end.fullPath = root;
    end.childrens = [];
    (service as any).dataStore.mdFiles = [end];
  }

  function doc(fullPath: string, level: number): MdFile {
    const f = new MdFile(fullPath.substring(fullPath.lastIndexOf('/') + 1), fullPath, level, false);
    f.type = 'mdFile';
    f.fullPath = fullPath;
    f.childrens = [];
    return f;
  }

  beforeEach(() => {
    const messages = {
      gitBranchSwitched$: new Subject(), ignoreRulesChanged$: new Subject(),
      gitPullRefreshed$: new Subject(), fileSystemWatcherError$: new Subject(),
    };
    const projects = { projectChanging$: new Subject(), currentProjects$: new BehaviorSubject({ path: project }) };
    service = new MdFileService(null, messages as any, { get: () => projects } as any, null);
  });

  it('nel progetto non accetta percorsi di una copia', () => {
    show(project);
    expect(service.isInShownTree('/p/docs/a.md')).toBeTrue();
    expect(service.isInShownTree(copy + '/docs/a.md')).toBeFalse();
    expect(service.isInShownTree('/p2/docs/a.md')).toBeFalse();
  });

  it('nella copia accetta solo i percorsi della copia', () => {
    show(copy);
    expect(service.isInShownTree(copy + '/docs/a.md')).toBeTrue();
    expect(service.isInShownTree('/p/docs/a.md')).toBeFalse();
  });

  it('riconosce i percorsi di Windows', () => {
    show('C:\\p');
    expect(service.isInShownTree('c:\\p\\docs\\a.md')).toBeTrue();
    expect(service.isInShownTree('C:\\p\\.worktrees\\slot-1\\docs\\a.md')).toBeFalse();
  });

  it('nella copia le cartelle mancanti partono dalla radice della copia', () => {
    show(copy);
    service.addFileToParent(doc(copy + '/docs/nuova/a.md', 2), copy + '/docs/nuova');
    const first = (service as any).dataStore.mdFiles[0];
    expect(first.fullPath).toBe(copy + '/docs');
    expect(first.level).toBe(0);
  });
});
