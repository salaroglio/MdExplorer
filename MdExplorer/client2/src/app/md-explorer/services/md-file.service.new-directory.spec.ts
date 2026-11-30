import { Subject, BehaviorSubject } from 'rxjs';
import { MdFileService } from './md-file.service';
import { MdFile } from '../models/md-file';

/**
 * «Nuova cartella» dentro una cartella che sta sotto una riga compattata (30/11/2026, `docs / progetti` → `acme`):
 * la cartella si creava sul disco ma non compariva nell'albero, quindi non si potevano spostarci dentro i documenti.
 * La compattazione riscrive il dataStore (il nodo `docs` prende i figli di `progetti`, che sparisce come nodo), e
 * addNewDirectory camminava il percorso per fullPath: non trovava `progetti` e si fermava lì.
 */
describe('MdFileService.addNewDirectory', () => {
  const root = '/p';
  let service: MdFileService;

  function folder(name: string, fullPath: string, level: number, childrens: MdFile[] = []): MdFile {
    const f = new MdFile(name, fullPath, level, true);
    f.type = 'folder';
    f.fullPath = fullPath;
    f.relativePath = fullPath.substring(root.length + 1);
    f.childrens = childrens;
    return f;
  }

  function doc(name: string, fullPath: string, level: number): MdFile {
    const f = new MdFile(name, fullPath, level, false);
    f.type = 'mdFile';
    f.fullPath = fullPath;
    f.childrens = [];
    return f;
  }

  /** Quello che il server risponde a CreateNewDirectory: le cartelle dalla radice fino a quella nuova, in fondo. */
  function created(...paths: string[]): MdFile[] {
    return paths.map((p, i) => folder(p.substring(p.lastIndexOf('/') + 1), p, i));
  }

  function store(): MdFile[] {
    return (service as any).dataStore.mdFiles;
  }

  function find(nodes: MdFile[], fullPath: string): MdFile | null {
    for (const n of nodes ?? []) {
      if (n.fullPath === fullPath) return n;
      const inside = find(n.childrens as MdFile[], fullPath);
      if (inside) return inside;
    }
    return null;
  }

  beforeEach(() => {
    const messages = {
      gitBranchSwitched$: new Subject(), ignoreRulesChanged$: new Subject(),
      gitPullRefreshed$: new Subject(), fileSystemWatcherError$: new Subject(),
    };
    const projects = { projectChanging$: new Subject(), currentProjects$: new BehaviorSubject({ path: root }) };
    const injector = { get: () => projects };
    service = new MdFileService(null, messages as any, injector as any, null);

    // docs/progetti/acme/(2 documenti): `docs` e `progetti` hanno un solo figlio cartella → riga «docs / progetti»
    const acme = folder('acme', '/p/docs/progetti/acme', 2, [
      doc('a.md', '/p/docs/progetti/acme/a.md', 3),
      doc('b.md', '/p/docs/progetti/acme/b.md', 3),
    ]);
    const altro = folder('altro', '/p/docs/progetti/altro', 2, [doc('c.md', '/p/docs/progetti/altro/c.md', 3)]);
    const docs = folder('docs', '/p/docs', 0, [folder('progetti', '/p/docs/progetti', 1, [acme, altro])]);
    const emptyroot = new MdFile('root', 'root', 0, false);
    emptyroot.type = 'emptyroot';
    emptyroot.fullPath = 'root';
    (service as any).dataStore.mdFiles = [docs, emptyroot];
    (service as any).compactFolders(store());
    expect(store()[0].isCompacted).withContext('la riga di partenza deve essere compattata').toBeTrue();
  });

  it('shows a folder created inside a folder under a compacted row', () => {
    service.addNewDirectory(created('/p/docs', '/p/docs/progetti', '/p/docs/progetti/acme', '/p/docs/progetti/acme/nuova'));

    const acme = find(store(), '/p/docs/progetti/acme');
    expect(acme.childrens.map(c => c.fullPath)).toContain('/p/docs/progetti/acme/nuova');
    expect(store()[0].childrens.filter(c => c.fullPath === '/p/docs/progetti').length)
      .withContext('nessun nodo «progetti» doppione sotto la riga compattata').toBe(0);
  });

  it('shows a folder created in the last segment of a compacted row', () => {
    service.addNewDirectory(created('/p/docs', '/p/docs/progetti', '/p/docs/progetti/nuova'));

    expect(store()[0].childrens.map(c => c.fullPath)).toContain('/p/docs/progetti/nuova');
  });

  it('shows a folder created in an intermediate segment, breaking the row there', () => {
    service.addNewDirectory(created('/p/docs', '/p/docs/nuova'));

    const docs = find(store(), '/p/docs');
    expect(docs).withContext('dopo lo spezzamento `docs` è un nodo suo').not.toBeNull();
    expect(docs.childrens.map(c => c.fullPath)).toContain('/p/docs/nuova');
    expect(find(store(), '/p/docs/progetti/acme')).withContext('il resto della catena resta').not.toBeNull();
  });

  it('shows a folder created at the project root, before the empty root row', () => {
    service.addNewDirectory(created('/p/nuova'));

    expect(store().map(n => n.fullPath)).toEqual(['/p/docs', '/p/nuova', 'root']);
  });

  it('does not add the same folder twice', () => {
    const path = created('/p/docs', '/p/docs/progetti', '/p/docs/progetti/acme', '/p/docs/progetti/acme/nuova');
    service.addNewDirectory(path);
    service.addNewDirectory(created('/p/docs', '/p/docs/progetti', '/p/docs/progetti/acme', '/p/docs/progetti/acme/nuova'));

    const acme = find(store(), '/p/docs/progetti/acme');
    expect(acme.childrens.filter(c => c.fullPath === '/p/docs/progetti/acme/nuova').length).toBe(1);
  });
});
