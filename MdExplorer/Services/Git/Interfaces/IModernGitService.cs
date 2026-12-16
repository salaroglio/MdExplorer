using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace MdExplorer.Services.Git.Interfaces
{
    /// <summary>
    /// Result of a Git operation
    /// </summary>
    public class GitOperationResult
    {
        public bool Success { get; set; }
        public string Message { get; set; }
        public string ErrorMessage { get; set; }
        /// <summary>
        /// Cose andate diversamente da come ci si aspetterebbe, a operazione riuscita: per esempio un
        /// submodule lasciato dov'era perché diverge dalla versione registrata. Vanno dette all'utente.
        /// </summary>
        public IReadOnlyList<string> Warnings { get; set; } = Array.Empty<string>();
        public string CommitHash { get; set; }
        /// <summary>
        /// True when the operation moved HEAD (new content arrived), regardless
        /// of whether the per-file diff could be computed. Drives the tree-refresh
        /// notification: the working-directory status MUST NOT be used for this.
        /// </summary>
        public bool HasChanges { get; set; }
        public IEnumerable<string> Changes { get; set; }
        public AuthenticationMethod AuthenticationMethodUsed { get; set; }
        public TimeSpan Duration { get; set; }
        public string BranchName { get; set; }  // Current branch name after operation
    }

    /// <summary>
    /// Information about a Git branch
    /// </summary>
    public class GitBranchInfo
    {
        public string Name { get; set; }
        public bool IsRemote { get; set; }
        public bool IsCurrent { get; set; }
        public string CommitHash { get; set; }
        public DateTime LastCommitDate { get; set; }
        public string LastCommitMessage { get; set; }
        public int CommitsAhead { get; set; }
        public int CommitsBehind { get; set; }
        public string RemoteTrackingBranch { get; set; }
        /// <summary>La cartella in cui il ramo è già aperto (la copia di un giro o di un agente): da qui non ci si passa.</summary>
        public string OpenIn { get; set; }
        /// <summary>Il giro di cui <see cref="OpenIn"/> è la copia: ci si entra come con «Entra nel giro».</summary>
        public string RoundId { get; set; }
    }

    /// <summary>
    /// Git author information
    /// </summary>
    public class GitAuthor
    {
        public string Name { get; set; }
        public string Email { get; set; }
    }

    /// <summary>
    /// Modern Git service interface using native credential management
    /// </summary>
    public interface IModernGitService
    {
        /// <summary>
        /// Pulls changes from the remote repository
        /// </summary>
        /// <param name="repositoryPath">Path to the local repository</param>
        /// <returns>Result of the pull operation</returns>
        Task<GitOperationResult> PullAsync(string repositoryPath);

        /// <summary>
        /// Pushes local changes to the remote repository
        /// </summary>
        /// <param name="repositoryPath">Path to the local repository</param>
        /// <param name="remoteName">Name of the remote (default: origin)</param>
        /// <param name="branchName">Name of the branch to push (default: current branch)</param>
        /// <returns>Result of the push operation</returns>
        Task<GitOperationResult> PushAsync(string repositoryPath, string remoteName = "origin", string branchName = null);

        /// <summary>
        /// Commits changes to the local repository
        /// </summary>
        /// <param name="repositoryPath">Path to the local repository</param>
        /// <param name="message">Commit message</param>
        /// <param name="author">Author information</param>
        /// <returns>Result of the commit operation</returns>
        Task<GitOperationResult> CommitAsync(string repositoryPath, string message, GitAuthor author);

        /// <summary>
        /// Commits changes and immediately pushes to remote repository
        /// </summary>
        /// <param name="repositoryPath">Path to the local repository</param>
        /// <param name="message">Commit message</param>
        /// <param name="author">Author information</param>
        /// <param name="remoteName">Name of the remote (default: origin)</param>
        /// <returns>Result of the commit and push operation</returns>
        Task<GitOperationResult> CommitAndPushAsync(string repositoryPath, string message, GitAuthor author, string remoteName = "origin");

        /// <summary>
        /// Clones a remote repository to a local directory
        /// </summary>
        /// <param name="url">URL of the remote repository</param>
        /// <param name="localPath">Local directory path for the clone</param>
        /// <param name="branchName">Specific branch to clone (optional)</param>
        /// <param name="useSavedToken">Whether to use saved GitHub token (default: true)</param>
        /// <param name="username">Optional username for manual authentication</param>
        /// <param name="password">Optional password/token for manual authentication</param>
        /// <returns>Result of the clone operation</returns>
        Task<GitOperationResult> CloneAsync(string url, string localPath, string branchName = null,
            bool useSavedToken = true, string username = null, string password = null);

        /// <summary>
        /// Gets information about the current branch
        /// </summary>
        /// <param name="repositoryPath">Path to the local repository</param>
        /// <returns>Information about the current branch</returns>
        Task<GitBranchInfo> GetCurrentBranchAsync(string repositoryPath);

        /// <summary>
        /// Gets a list of all branches in the repository
        /// </summary>
        /// <param name="repositoryPath">Path to the local repository</param>
        /// <param name="includeRemote">Whether to include remote branches</param>
        /// <returns>List of branch information</returns>
        Task<IEnumerable<GitBranchInfo>> GetBranchesAsync(string repositoryPath, bool includeRemote = true);

        /// <summary>
        /// Checks out a specific branch
        /// </summary>
        /// <param name="repositoryPath">Path to the local repository</param>
        /// <param name="branchName">Name of the branch to checkout</param>
        /// <returns>Result of the checkout operation</returns>
        Task<GitOperationResult> CheckoutBranchAsync(string repositoryPath, string branchName);

        /// <summary>
        /// Gets the repository status (changed files, etc.)
        /// </summary>
        /// <param name="repositoryPath">Path to the local repository</param>
        /// <returns>Repository status information</returns>
        Task<GitRepositoryStatus> GetStatusAsync(string repositoryPath);

        /// <summary>
        /// Fetches changes from the remote repository without merging
        /// </summary>
        /// <param name="repositoryPath">Path to the local repository</param>
        /// <param name="remoteName">Name of the remote (default: origin)</param>
        /// <returns>Result of the fetch operation</returns>
        Task<GitOperationResult> FetchAsync(string repositoryPath, string remoteName = "origin");

        /// <summary>
        /// Gets information about data to pull from remote and commits to push
        /// </summary>
        /// <param name="repositoryPath">Path to the local repository</param>
        /// <returns>Information about pull/push data including file changes and commit counts</returns>
        Task<GitPullPushData> GetPullPushDataAsync(string repositoryPath);

        /// <summary>
        /// Gets the commit history for a repository
        /// </summary>
        /// <param name="repositoryPath">Path to the local repository</param>
        /// <param name="maxCommits">Maximum number of commits to retrieve</param>
        /// <returns>List of commits with author, message, and other details</returns>
        Task<IList<GitCommitInfo>> GetCommitHistoryAsync(string repositoryPath, int maxCommits = 50);

        /// <summary>
        /// Checks if a remote repository is configured
        /// </summary>
        /// <param name="repositoryPath">Path to the local repository</param>
        /// <returns>Remote status information</returns>
        Task<RemoteStatus> CheckRemoteStatusAsync(string repositoryPath);

        /// <summary>
        /// Initializes a new Git repository
        /// </summary>
        /// <param name="request">Initialization request with repository path, branch name, and gitignore template</param>
        /// <returns>Initialization response with success status and repository information</returns>
        Task<InitRepositoryResponse> InitRepositoryAsync(InitRepositoryRequest request);

        /// <summary>
        /// Adds a GitHub remote repository to the local repository
        /// </summary>
        /// <param name="repositoryPath">Path to the local repository</param>
        /// <param name="organization">GitHub organization or username</param>
        /// <param name="repositoryName">Name of the repository</param>
        /// <param name="pushAfterAdd">Whether to push existing commits after adding the remote</param>
        /// <returns>Result of the add remote operation</returns>
        Task<GitOperationResult> AddRemoteAsync(string repositoryPath, string organization, string repositoryName, bool pushAfterAdd = true);

        /// <summary>
        /// Removes a remote from the repository
        /// </summary>
        /// <param name="repositoryPath">Path to the local repository</param>
        /// <param name="remoteName">Name of the remote to remove (default: origin)</param>
        /// <returns>Result of the remove remote operation</returns>
        Task<GitOperationResult> RemoveRemoteAsync(string repositoryPath, string remoteName = "origin");


        /// <summary>
        /// Discards changes to a specific file (equivalent to git restore/checkout -- file)
        /// </summary>
        /// <param name="repositoryPath">Path to the local repository</param>
        /// <param name="filePath">Relative path to the file to discard</param>
        /// <returns>Result of the discard operation</returns>
        Task<GitOperationResult> DiscardFileChangesAsync(string repositoryPath, string filePath);

        /// <summary>
        /// Removes a file from staging area (equivalent to git reset HEAD file)
        /// The file remains on disk as untracked
        /// </summary>
        /// <param name="repositoryPath">Path to the local repository</param>
        /// <param name="filePath">Relative path to the file to unstage</param>
        /// <returns>Result of the unstage operation</returns>
        Task<GitOperationResult> UnstageFileAsync(string repositoryPath, string filePath);

        /// <summary>
        /// Deletes an untracked file from disk
        /// </summary>
        /// <param name="repositoryPath">Path to the local repository</param>
        /// <param name="filePath">Relative path to the file to delete</param>
        /// <returns>Result of the delete operation</returns>
        Task<GitOperationResult> DeleteUntrackedFileAsync(string repositoryPath, string filePath);

        /// <summary>
        /// Gets detailed information about all changed files in the repository
        /// </summary>
        /// <param name="repositoryPath">Path to the local repository</param>
        /// <returns>Detailed status with file information</returns>
        Task<GitDetailedStatus> GetDetailedStatusAsync(string repositoryPath);

        /// <summary>
        /// Validates if a remote Git URL is reachable by performing a lightweight ls-remote check
        /// </summary>
        /// <param name="url">Git repository URL to validate</param>
        /// <returns>Validation result with reachability status</returns>
        Task<RemoteUrlValidationResult> ValidateRemoteUrlAsync(string url);

        /// <summary>
        /// Adds a git submodule via native git CLI and commits .gitmodules plus the gitlink.
        /// Authentication relies entirely on git's own credential chain (Git Credential Manager);
        /// MdExplorer never handles credentials for this operation.
        /// </summary>
        /// <param name="repositoryPath">Path to the local repository (project root)</param>
        /// <param name="url">URL of the repository to add as submodule</param>
        /// <param name="destinationRelativePath">Destination path relative to the repository root</param>
        /// <param name="branchName">Optional branch to track (-b)</param>
        /// <returns>Result of the submodule add operation</returns>
        Task<GitOperationResult> AddSubmoduleAsync(string repositoryPath, string url,
            string destinationRelativePath, string branchName = null);

        /// <summary>
        /// Runs 'git submodule update --init --recursive' via native git CLI.
        /// Returns Success=true without spawning a process when .gitmodules does not exist.
        /// </summary>
        /// <param name="repositoryPath">Path to the local repository</param>
        /// <returns>Result of the submodule update operation</returns>
        Task<GitOperationResult> UpdateSubmodulesAsync(string repositoryPath);
    }

    /// <summary>
    /// Result of remote URL validation
    /// </summary>
    public class RemoteUrlValidationResult
    {
        /// <summary>
        /// Whether the URL is reachable
        /// </summary>
        public bool IsReachable { get; set; }

        /// <summary>
        /// Number of references found (branches, tags)
        /// </summary>
        public int ReferenceCount { get; set; }

        /// <summary>
        /// Error message if validation failed
        /// </summary>
        public string Error { get; set; }

        /// <summary>
        /// Whether the error is related to authentication
        /// </summary>
        public bool IsAuthenticationError { get; set; }
    }

    /// <summary>
    /// Repository status information
    /// </summary>
    public class GitRepositoryStatus
    {
        public IEnumerable<string> Added { get; set; }
        public IEnumerable<string> Modified { get; set; }
        public IEnumerable<string> Removed { get; set; }
        public IEnumerable<string> Untracked { get; set; }
        public bool HasChanges => (Added?.Any() ?? false) || (Modified?.Any() ?? false) || (Removed?.Any() ?? false);
        public bool IsDirty => HasChanges || (Untracked?.Any() ?? false);
        public int CommitsAhead { get; set; }
        public int CommitsBehind { get; set; }
    }

    /// <summary>
    /// Detailed repository status with full file information
    /// </summary>
    public class GitDetailedStatus
    {
        /// <summary>
        /// List of all changed files with detailed information
        /// </summary>
        public IEnumerable<GitChangedFileInfo> Files { get; set; }

        /// <summary>
        /// Total count of changed files
        /// </summary>
        public int TotalCount => Files?.Count() ?? 0;
    }

    /// <summary>
    /// Detailed information about a changed file
    /// </summary>
    public class GitChangedFileInfo
    {
        /// <summary>
        /// File name only
        /// </summary>
        public string FileName { get; set; }

        /// <summary>
        /// Relative path from repository root
        /// </summary>
        public string RelativePath { get; set; }

        /// <summary>
        /// Full absolute path
        /// </summary>
        public string FullPath { get; set; }

        /// <summary>
        /// Status of the file: Modified, Added, Deleted, Untracked
        /// </summary>
        public string Status { get; set; }

        /// <summary>
        /// True if the file is new (Untracked or Added)
        /// </summary>
        public bool IsNew { get; set; }
    }

    /// <summary>
    /// Information about pull/push data for a repository
    /// </summary>
    public class GitPullPushData
    {
        /// <summary>
        /// Whether there are commits to pull from remote
        /// </summary>
        public bool HasDataToPull { get; set; }

        /// <summary>
        /// Number of commits behind remote (to pull)
        /// </summary>
        public int CommitsBehind { get; set; }

        /// <summary>
        /// Number of commits ahead of remote (to push)
        /// </summary>
        public int CommitsAhead { get; set; }

        /// <summary>
        /// List of files that will be changed when pulling
        /// </summary>
        public IEnumerable<GitFileChange> FilesToPull { get; set; }

        /// <summary>
        /// Whether the remote connection is active
        /// </summary>
        public bool IsRemoteAvailable { get; set; }

        /// <summary>
        /// Error message if remote connection failed
        /// </summary>
        public string RemoteConnectionError { get; set; }

        /// <summary>
        /// Whether the remote repository is empty (has no commits)
        /// </summary>
        public bool IsRemoteEmpty { get; set; }
    }

    /// <summary>
    /// Information about a file change in Git
    /// </summary>
    public class GitFileChange
    {
        /// <summary>
        /// File path relative to repository root
        /// </summary>
        public string FilePath { get; set; }

        /// <summary>
        /// Author of the change
        /// </summary>
        public string Author { get; set; }

        /// <summary>
        /// Type of change (Added, Modified, Deleted)
        /// </summary>
        public string ChangeType { get; set; }

        /// <summary>
        /// Commit message associated with this change
        /// </summary>
        public string CommitMessage { get; set; }

        /// <summary>
        /// Date of the change
        /// </summary>
        public DateTime ChangeDate { get; set; }
    }

    /// <summary>
    /// Remote repository status information
    /// </summary>
    public class RemoteStatus
    {
        /// <summary>
        /// Whether a remote is configured
        /// </summary>
        public bool HasRemote { get; set; }

        /// <summary>
        /// The remote name (e.g., "origin")
        /// </summary>
        public string RemoteName { get; set; }

        /// <summary>
        /// The remote URL
        /// </summary>
        public string RemoteUrl { get; set; }

        /// <summary>
        /// Whether the repository is initialized
        /// </summary>
        public bool IsGitRepository { get; set; }

        /// <summary>
        /// Error message if any
        /// </summary>
        public string ErrorMessage { get; set; }

        /// <summary>
        /// Whether authentication to the remote works (credentials are valid)
        /// </summary>
        public bool CanAuthenticate { get; set; }

        /// <summary>
        /// Authentication method that was used successfully (SSH, Token, System, etc.)
        /// </summary>
        public string AuthenticationMethod { get; set; }

        /// <summary>
        /// True when no credentials are configured for this repository.
        /// This is different from auth failure - it means there's no account set up at all.
        /// </summary>
        public bool AuthenticationMissing { get; set; }

        /// <summary>
        /// True when credentials exist but authentication failed (e.g., VPN not connected, token expired, network issue).
        /// </summary>
        public bool AuthenticationFailed { get; set; }

        /// <summary>
        /// Detailed reason for authentication failure (for debugging/display)
        /// </summary>
        public string AuthenticationFailureReason { get; set; }
    }

    /// <summary>
    /// Request for adding a remote repository
    /// </summary>
    public class AddRemoteRequest
    {
        /// <summary>
        /// GitHub organization or username
        /// </summary>
        public string Organization { get; set; }

        /// <summary>
        /// Repository name
        /// </summary>
        public string RepositoryName { get; set; }

        /// <summary>
        /// Whether to save the organization for future use
        /// </summary>
        public bool SaveOrganization { get; set; }

        /// <summary>
        /// Whether to push existing commits after adding remote
        /// </summary>
        public bool PushAfterAdd { get; set; } = true;
    }

    /// <summary>
    /// Information about a Git commit
    /// </summary>
    public class GitCommitInfo
    {
        /// <summary>
        /// SHA hash of the commit
        /// </summary>
        public string Hash { get; set; }

        /// <summary>
        /// Short version of the commit hash (first 7 characters)
        /// </summary>
        public string ShortHash => Hash?.Length >= 7 ? Hash.Substring(0, 7) : Hash;

        /// <summary>
        /// Author name
        /// </summary>
        public string Author { get; set; }

        /// <summary>
        /// Author email
        /// </summary>
        public string Email { get; set; }

        /// <summary>
        /// Commit message
        /// </summary>
        public string Message { get; set; }

        /// <summary>
        /// Commit date
        /// </summary>
        public DateTime Date { get; set; }

        /// <summary>
        /// Branch name where this commit exists
        /// </summary>
        public string Branch { get; set; }

        /// <summary>
        /// Parent commit hashes
        /// </summary>
        public IList<string> Parents { get; set; }

        /// <summary>
        /// Indicates if this is a merge commit
        /// </summary>
        public bool IsMerge => Parents?.Count > 1;
    }

    /// <summary>
    /// Request for initializing a Git repository
    /// </summary>
    public class InitRepositoryRequest
    {
        /// <summary>
        /// Path to the directory where Git repository should be initialized
        /// </summary>
        public string RepositoryPath { get; set; }

        /// <summary>
        /// Name of the initial branch (default: "main")
        /// </summary>
        public string InitialBranch { get; set; } = "main";

        /// <summary>
        /// Template for .gitignore file (mdexplorer, node, python, csharp, none)
        /// </summary>
        public string GitignoreTemplate { get; set; } = "mdexplorer";
    }

    /// <summary>
    /// Response from initializing a Git repository
    /// </summary>
    public class InitRepositoryResponse
    {
        /// <summary>
        /// Whether the initialization was successful
        /// </summary>
        public bool Success { get; set; }

        /// <summary>
        /// Success or error message
        /// </summary>
        public string Message { get; set; }

        /// <summary>
        /// Whether the directory is now a Git repository
        /// </summary>
        public bool IsGitRepository { get; set; }

        /// <summary>
        /// Path to the initialized repository
        /// </summary>
        public string RepositoryPath { get; set; }

        /// <summary>
        /// Name of the initial branch created
        /// </summary>
        public string InitialBranch { get; set; }
    }
}