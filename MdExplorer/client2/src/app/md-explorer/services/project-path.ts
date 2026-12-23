/**
 * Un percorso scelto nel selettore, relativo al progetto e con le barre «/». Un agente lavora in una copia del progetto: un
 * percorso assoluto lo porterebbe fuori, sull'originale. Ciò che sta fuori dal progetto resta assoluto.
 */
export function relativeToProject(path: string, projectPath: string): string {
  const root = (projectPath || '').replace(/\\/g, '/').replace(/\/+$/, '');
  const full = (path || '').replace(/\\/g, '/');
  const ignoreCase = /^[a-z]:/i.test(root);
  const same = (a: string, b: string) => ignoreCase ? a.toLowerCase() === b.toLowerCase() : a === b;
  if (!root) return path;
  if (same(full.replace(/\/+$/, ''), root)) return '.';
  return same(full.substring(0, root.length + 1), root + '/') ? full.substring(root.length + 1) : path;
}
