export interface IBranch {
  id: string
  name: string
  somethingIsChangedInTheBranch: boolean
  howManyFilesAreChanged: number
  howManyCommitAreToPush: number
  fullPath:string
}

/** Un ramo come lo manda il servizio (ModernGit/branches): gli stessi nomi dei campi di GitBranchInfo. */
export interface BranchInfo {
  name: string;
  isRemote: boolean;
  isCurrent: boolean;
  commitHash?: string;
  lastCommitDate?: string;
  lastCommitMessage?: string;
  commitsAhead?: number;
  commitsBehind?: number;
  remoteTrackingBranch?: string;
}

export interface CheckoutResult {
  success: boolean;
  message?: string;
  error?: string;
  hasUncommittedChanges?: boolean;
  durationMs?: number;
  branchName?: string;  // Current branch name after checkout
  /** Cose da dire a cambio riuscito: un submodule non portato alla versione del ramo nuovo, e perché. */
  warnings?: string[];
}
