export interface SpecialFolder {
  name: string;
  path: string;
  icon: string;
}

/** Una cartella segnata con la stella: vale per tutti i progetti, su questo computer. */
export interface FavoriteFolder {
  path: string;
  name: string;
  /** La cartella che la contiene: distingue due preferite con lo stesso nome. */
  parent: string;
  /** Falso se adesso non risponde (disco di rete, VPN spenta). */
  reachable: boolean;
}

export interface Drive {
  name: string;
  path: string;
  icon: string;
  label: string;
  totalSize: number;
  freeSpace: number;
  driveType: string;
}

export interface FileExplorerState {
  currentPath: string;
  navigationHistory: string[];
  selectedFolder: {
    name: string;
    path: string;
  };
}