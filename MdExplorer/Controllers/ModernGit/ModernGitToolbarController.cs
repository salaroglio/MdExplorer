using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MdExplorer.Services.Git.Interfaces;
using System;
using System.IO;
using System.Threading.Tasks;
using MdExplorer.Controllers.ModernGit;
using MdExplorer.Abstractions.Models;
using System.Linq;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.SignalR;
using MdExplorer.Hubs;
using MdExplorer.Abstractions.DB;
using MdExplorer.Abstractions.Entities.EngineDB;
using MdExplorer.Abstractions.Services;
using Ad.Tools.Dal.Extensions;
using MdExplorer.Service.Controllers;
using MdExplorer.Service.Models;
using MdExplorer.Services.DatabaseManager;
using MdExplorer.Services.FileSystemWatcherManager;
using Microsoft.Extensions.Options;

namespace MdExplorer.Controllers.ModernGit
{
    /// <summary>
    /// Modern Git controller for toolbar operations using native authentication
    /// </summary>
    [ApiController]
    [Route("api/ModernGitToolbar")]
    [MdExplorer.Services.Git.UserGitOperation]   // N6: il commit automatico di MDE aspetta il suo turno
    public class ModernGitToolbarController : MdControllerBase<ModernGitToolbarController>
    {
        private readonly IModernGitService _modernGitService;
        private readonly IMdIgnoreService _mdIgnoreService;
        private readonly MdExplorer.Services.Git.INativeGitRunner _nativeGit;

        public ModernGitToolbarController(
            IModernGitService modernGitService,
            ILogger<ModernGitToolbarController> logger,
            IOptions<MdExplorerAppSettings> options,
            IHubContext<MonitorMDHub> hubContext,
            IUserSettingsDB userSettingsDB,
            IEngineDB engineDB,
            IMdIgnoreService mdIgnoreService,
            MdExplorer.Services.Git.INativeGitRunner nativeGit,
            IDatabaseManager databaseManager = null,
            IFileSystemWatcherManager fileSystemWatcherManager = null)
            : base(logger, options, hubContext, userSettingsDB, engineDB,
                  databaseManager: databaseManager,
                  fileSystemWatcherManager: fileSystemWatcherManager)
        {
            _modernGitService = modernGitService;
            _mdIgnoreService = mdIgnoreService;
            _nativeGit = nativeGit;

            _logger.LogInformation("ModernGitToolbarController instantiated successfully");
        }

        /// <summary>
        /// Pulls changes from remote repository
        /// </summary>
        /// <param name="request">Pull request with repository path</param>
        /// <returns>Result of pull operation with changed files</returns>
        [HttpPost("pull")]
        public async Task<IActionResult> Pull([FromBody] ToolbarGitRequest request)
        {
            try
            {

                _logger.LogInformation("Pull request received for path: {Path}", request.ProjectPath);

                // Disable file watcher during Git operations to prevent conflicts
                SetFileSystemWatcherEnabled(false);

                try
                {
                    var result = await _modernGitService.PullAsync(request.ProjectPath);

                    var response = new PullResponse
                    {
                        Success = result.Success,
                        Message = result.Message,
                        ErrorMessage = result.ErrorMessage,
                        AuthenticationMethod = result.AuthenticationMethodUsed.ToString(),
                        DurationMs = result.Duration.TotalMilliseconds,
                        ThereAreConflicts = !result.Success && result.ErrorMessage?.Contains("conflict") == true,
                        ChangedFiles = ConvertToChangedFileInfo(result.Changes?.ToList(), request.ProjectPath),
                        CommitsPulled = result.Changes?.Count() ?? 0,
                        FilesChanged = result.Changes?.Count() ?? 0
                    };

                    if (result.Success)
                    {
                        // Notify frontend via SignalR to trigger tree refresh (GetShallowStructure does the actual rebuild).
                        // The trigger is HEAD having moved (HasChanges), NOT the changed-file list:
                        // the list is best-effort payload for consumers (e.g. reload of the open document),
                        // while the refresh decision must never depend on it.
                        if (result.HasChanges)
                        {
                            var connectionId = Request.Query["ConnectionId"].ToString();
                            var changedRelativePaths = (result.Changes ?? Enumerable.Empty<string>())
                                .Select(p => p.Replace('\\', '/'))
                                .ToList();

                            if (!string.IsNullOrEmpty(connectionId))
                            {
                                _logger.LogInformation("Pull moved HEAD ({FileCount} files in diff), notifying client {ConnectionId}",
                                    changedRelativePaths.Count, connectionId);
                                await _hubContext.Clients.Client(connectionId).SendAsync("gitPullRefreshed", new
                                {
                                    fileCount = changedRelativePaths.Count,
                                    changedFiles = changedRelativePaths,
                                    message = "Pull completed with changes"
                                });
                            }
                            else
                            {
                                _logger.LogError("Pull moved HEAD but the request carries no ConnectionId — tree refresh event NOT sent, the client tree will be stale");
                            }
                        }
                        return Ok(response);
                    }

                    return BadRequest(response);
                }
                finally
                {
                    // Re-enable file watcher
                    SetFileSystemWatcherEnabled(true);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error during pull operation");
                return StatusCode(500, new PullResponse
                {
                    Success = false,
                    ErrorMessage = "Internal server error during pull operation"
                });
            }
        }

        /// <summary>
        /// Commits all changes and pushes to remote repository
        /// </summary>
        /// <param name="request">Commit and push request</param>
        /// <returns>Result of commit and push operation</returns>
        [HttpPost("commit-and-push")]
        public async Task<IActionResult> CommitAndPush([FromBody] ToolbarGitRequest request)
        {
            _logger.LogInformation("CommitAndPush method entered with request: {@Request}", request);

            try
            {
                if (string.IsNullOrEmpty(request?.ProjectPath))
                {
                    _logger.LogError("ProjectPath is null or empty");
                    return BadRequest("ProjectPath is required");
                }

                if (!Directory.Exists(request.ProjectPath))
                {
                    _logger.LogError("Directory does not exist: {ProjectPath}", request.ProjectPath);
                    return BadRequest($"Directory does not exist: {request.ProjectPath}");
                }

                _logger.LogInformation("Commit and push request received for path: {Path}", request.ProjectPath);

                // Disable file watcher during Git operations
                SetFileSystemWatcherEnabled(false);

                try
                {
                    // Use current git user for author info
                    var author = await GetGitAuthorAsync(request.ProjectPath);

                    // Use commit message directly (author info is already in Git metadata)
                    var commitMessage = string.IsNullOrEmpty(request.CommitMessage)
                        ? $"Commit {DateTime.Now:yyyy-MM-dd HH:mm:ss}"
                        : request.CommitMessage;

                    var result = await _modernGitService.CommitAndPushAsync(request.ProjectPath, commitMessage, author);

                    var response = new CommitResponse
                    {
                        Success = result.Success,
                        Message = result.Message,
                        ErrorMessage = result.ErrorMessage,
                        AuthenticationMethod = result.AuthenticationMethodUsed.ToString(),
                        DurationMs = result.Duration.TotalMilliseconds,
                        ThereAreConflicts = !result.Success && result.ErrorMessage?.Contains("conflict") == true,
                        CommitHash = result.CommitHash,
                        FilesChanged = result.Changes?.Count() ?? 0
                    };

                    if (result.Success)
                    {
                        return Ok(response);
                    }

                    return BadRequest(response);
                }
                finally
                {
                    // Re-enable file watcher
                    SetFileSystemWatcherEnabled(true);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error during commit and push operation");
                return StatusCode(500, new CommitResponse
                {
                    Success = false,
                    ErrorMessage = "Internal server error during commit and push operation"
                });
            }
        }

        /// <summary>
        /// Commits all changes locally (without pushing)
        /// </summary>
        /// <param name="request">Commit request</param>
        /// <returns>Result of commit operation</returns>
        [HttpPost("commit")]
        public Task<IActionResult> Commit([FromBody] ToolbarGitRequest request)
            => string.IsNullOrEmpty(request.RequestId) ? CommitCore(request)
                : HttpContext.RequestServices.GetRequiredService<MdExplorer.Services.LongJobs.LongJobRegistry>().TrackAsync(request.RequestId, "commit", () => CommitCore(request));

        /// <summary>
        /// GET commit/outcome?requestId — la risposta del commit è andata persa (connessione caduta): <c>done</c> con l'esito,
        /// <c>running</c>, o <c>unknown</c> = la richiesta non è mai arrivata. Con <c>unknown</c>, <c>serviceStartedAt</c> dice se
        /// il servizio si è riavviato dopo il clic: in quel caso l'esito non si può sapere.
        /// </summary>
        [HttpGet("commit/outcome")]
        public IActionResult CommitOutcome([FromQuery] string requestId)
        {
            var jobs = HttpContext.RequestServices.GetRequiredService<MdExplorer.Services.LongJobs.LongJobRegistry>();
            var job = jobs.Find(requestId);
            return Ok(new
            {
                state = job == null ? "unknown" : job.FinishedAt == null ? "running" : "done",
                status = job?.Status ?? 0,
                result = job?.Result,
                serviceStartedAt = jobs.ServiceStartedAt,
            });
        }

        private async Task<IActionResult> CommitCore(ToolbarGitRequest request)
        {
            try
            {

                _logger.LogInformation("Commit request received for path: {Path}", request.ProjectPath);

                // Disable file watcher during Git operations
                SetFileSystemWatcherEnabled(false);

                try
                {
                    var author = await GetGitAuthorAsync(request.ProjectPath);

                    // Use commit message directly (author info is already in Git metadata)
                    var commitMessage = string.IsNullOrEmpty(request.CommitMessage)
                        ? $"Commit {DateTime.Now:yyyy-MM-dd HH:mm:ss}"
                        : request.CommitMessage;

                    var result = await _modernGitService.CommitAsync(request.ProjectPath, commitMessage, author);

                    var response = new CommitResponse
                    {
                        Success = result.Success,
                        Message = result.Message,
                        ErrorMessage = result.ErrorMessage,
                        DurationMs = result.Duration.TotalMilliseconds,
                        CommitHash = result.CommitHash,
                        FilesChanged = result.Changes?.Count() ?? 0
                    };

                    if (result.Success)
                    {
                        return Ok(response);
                    }

                    return BadRequest(response);
                }
                finally
                {
                    // Re-enable file watcher
                    SetFileSystemWatcherEnabled(true);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error during commit operation");
                return StatusCode(500, new CommitResponse
                {
                    Success = false,
                    ErrorMessage = "Internal server error during commit operation"
                });
            }
        }

        /// <summary>
        /// Pushes committed changes to remote repository
        /// </summary>
        /// <param name="request">Push request</param>
        /// <returns>Result of push operation</returns>
        [HttpPost("push")]
        [HttpPost("push-v2")] // Add alternative route for testing
        public async Task<IActionResult> Push([FromBody] PushOnlyRequest request)
        {
            _logger.LogInformation("TOOLBAR CONTROLLER Push method entered - request is null: {IsNull}", request == null);

            try
            {
                if (request == null)
                {
                    _logger.LogError("Push request is null");
                    return BadRequest("Request body is required");
                }

                if (string.IsNullOrEmpty(request.ProjectPath))
                {
                    _logger.LogError("ProjectPath is null or empty in push request");
                    return BadRequest("ProjectPath is required");
                }

                _logger.LogInformation("Push request received for path: {Path}", request.ProjectPath);

                // Disable file watcher during Git operations
                SetFileSystemWatcherEnabled(false);

                try
                {
                    var result = await _modernGitService.PushAsync(request.ProjectPath);

                    var response = new GitOperationResponse
                    {
                        Success = result.Success,
                        Message = result.Message,
                        ErrorMessage = result.ErrorMessage,
                        AuthenticationMethod = result.AuthenticationMethodUsed.ToString(),
                        DurationMs = result.Duration.TotalMilliseconds,
                        ThereAreConflicts = !result.Success && result.ErrorMessage?.Contains("conflict") == true
                    };

                    if (result.Success)
                    {
                        return Ok(response);
                    }

                    return BadRequest(response);
                }
                finally
                {
                    // Re-enable file watcher
                    SetFileSystemWatcherEnabled(true);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error during push operation");
                return StatusCode(500, new GitOperationResponse
                {
                    Success = false,
                    ErrorMessage = "Internal server error during push operation"
                });
            }
        }

        /// <summary>
        /// Test endpoint to verify the controller is working
        /// </summary>
        [HttpGet("test")]
        public IActionResult Test()
        {
            _logger.LogInformation("ModernGitToolbar test endpoint called");
            return Ok(new { message = "ModernGitToolbar controller is working", timestamp = DateTime.Now });
        }

        /// <summary>
        /// Test commit endpoint with simple parameters
        /// </summary>
        [HttpPost("test-commit")]
        public IActionResult TestCommit([FromQuery] string projectPath, [FromQuery] string commitMessage = null)
        {
            _logger.LogInformation("TestCommit called with projectPath: {ProjectPath}, commitMessage: {CommitMessage}", projectPath, commitMessage);

            if (string.IsNullOrEmpty(projectPath))
            {
                return BadRequest("ProjectPath is required");
            }

            return Ok(new {
                message = "Test commit endpoint reached successfully",
                projectPath = projectPath,
                commitMessage = commitMessage,
                timestamp = DateTime.Now
            });
        }

        /// <summary>
        /// Simple POST test without parameters
        /// </summary>
        [HttpPost("test-simple")]
        public IActionResult TestSimple()
        {
            _logger.LogInformation("TestSimple method called successfully!");
            return Ok(new { message = "Simple POST test successful", timestamp = DateTime.Now });
        }

        /// <summary>
        /// Test push request deserialization
        /// </summary>
        [HttpPost("test-push-request")]
        public IActionResult TestPushRequest([FromBody] ToolbarGitRequest request)
        {
            _logger.LogInformation("TestPushRequest method entered - request is null: {IsNull}", request == null);

            if (request == null)
            {
                _logger.LogError("TestPushRequest - request is null");
                return BadRequest("Request is null");
            }

            _logger.LogInformation("TestPushRequest - ProjectPath: {ProjectPath}, CommitMessage: {CommitMessage}",
                request.ProjectPath, request.CommitMessage);

            return Ok(new {
                message = "Request deserialized successfully",
                projectPath = request.ProjectPath,
                commitMessage = request.CommitMessage,
                timestamp = DateTime.Now
            });
        }

        /// <summary>
        /// Test push route - exact same signature as push
        /// </summary>
        [HttpPost("test-push")]
        public IActionResult TestPush([FromBody] ToolbarGitRequest request)
        {
            _logger.LogInformation("TestPush method entered - request is null: {IsNull}", request == null);
            return Ok(new { message = "TestPush method reached", timestamp = DateTime.Now });
        }

        /// <summary>
        /// All'apertura di un progetto: chi firma i commit è l'account con cui si accede al repository.
        /// Confronta <c>user.name</c>/<c>user.email</c> del repository e dei suoi submodule con l'account
        /// (<see cref="MdExplorer.Services.Git.IGitAccountIdentityService"/>) e restituisce gli avvisi da mostrare.
        /// </summary>
        [HttpPost("account-identity")]
        public async Task<IActionResult> AccountIdentity([FromQuery] string projectPath,
            [FromServices] MdExplorer.Services.Git.IGitAccountIdentityService identity)
        {
            if (string.IsNullOrWhiteSpace(projectPath))
                return BadRequest(new { error = "projectPath is required" });
            var notices = await identity.EnsureProjectAsync(projectPath, HttpContext.RequestAborted);
            return Ok(new { projectPath, notices });
        }

        /// <summary>
        /// Nome ed email con cui git firma in questo progetto (11/12/2026), letti da git con le sue regole (repository, poi
        /// globale). <c>missing</c> = il progetto è un repository e ne manca almeno uno: la finestra li chiede.
        /// </summary>
        [HttpGet("git-user")]
        public async Task<IActionResult> GetGitUser([FromQuery] string projectPath)
        {
            if (string.IsNullOrWhiteSpace(projectPath))
                return BadRequest(new { error = MdExplorer.Features.Services.UiText.Say("projectPath è obbligatorio.", "projectPath is required.") });
            var inside = await _nativeGit.RunAsync(projectPath, new[] { "rev-parse", "--is-inside-work-tree" }, HttpContext.RequestAborted);
            if (!inside.Ok || inside.Stdout?.Trim() != "true")
                return Ok(new { repository = false, name = "", email = "", missing = false });
            var name = (await _nativeGit.RunAsync(projectPath, new[] { "config", "user.name" }, HttpContext.RequestAborted)).Stdout?.Trim() ?? "";
            var email = (await _nativeGit.RunAsync(projectPath, new[] { "config", "user.email" }, HttpContext.RequestAborted)).Stdout?.Trim() ?? "";
            return Ok(new { repository = true, name, email, missing = name.Length == 0 || email.Length == 0 });
        }

        public class GitUserRequest
        {
            public string ProjectPath { get; set; }
            public string Name { get; set; }
            public string Email { get; set; }
            /// <summary>True = solo nel repository del progetto; false = per tutti i repository di questo computer (globale).</summary>
            public bool OnlyThisProject { get; set; }
        }

        /// <summary>Scrive nome ed email in git (<c>git config</c>): globale, o solo nel repository del progetto.</summary>
        [HttpPost("git-user")]
        public async Task<IActionResult> SetGitUser([FromBody] GitUserRequest body)
        {
            var name = body?.Name?.Trim() ?? "";
            var email = body?.Email?.Trim() ?? "";
            if (string.IsNullOrWhiteSpace(body?.ProjectPath))
                return BadRequest(new { error = MdExplorer.Features.Services.UiText.Say("projectPath è obbligatorio.", "projectPath is required.") });
            if (name.Length == 0)
                return BadRequest(new { error = MdExplorer.Features.Services.UiText.Say("Il nome è obbligatorio.", "The name is required.") });
            var at = email.IndexOf('@');
            if (at <= 0 || at == email.Length - 1 || email.Any(char.IsWhiteSpace))
                return BadRequest(new { error = MdExplorer.Features.Services.UiText.Say("L'email non è valida.", "The email is not valid.") });
            foreach (var (key, value) in new[] { ("user.name", name), ("user.email", email) })
            {
                var args = body.OnlyThisProject ? new[] { "config", key, value } : new[] { "config", "--global", key, value };
                var r = await _nativeGit.RunAsync(body.ProjectPath, args, HttpContext.RequestAborted);
                if (!r.Ok)
                    return StatusCode(500, new { error = MdExplorer.Features.Services.UiText.Say($"git non ha salvato {key}: {r.Stderr?.Trim()}", $"git did not save {key}: {r.Stderr?.Trim()}") });
            }
            _logger.LogInformation("[git-user] nome ed email di git impostati ({Scope}) da {Path}", body.OnlyThisProject ? "progetto" : "globale", body.ProjectPath);
            return await GetGitUser(body.ProjectPath);
        }

        /// <summary>
        /// Gets current branch status
        /// </summary>
        /// <param name="projectPath">Path to repository</param>
        /// <returns>Branch status information</returns>
        [HttpGet("branch-status")]
        public async Task<IActionResult> GetBranchStatus([FromQuery] string projectPath)
        {
            try
            {
                if (string.IsNullOrEmpty(projectPath))
                {
                    return BadRequest("Project path is required");
                }

                var branchInfo = await _modernGitService.GetCurrentBranchAsync(projectPath);
                var status = await _modernGitService.GetStatusAsync(projectPath);

                if (branchInfo == null)
                {
                    return NotFound("Branch information not available");
                }

                var response = new BranchStatusResponse
                {
                    Name = branchInfo.Name,
                    FullPath = projectPath,
                    SomethingIsChangedInTheBranch = status?.IsDirty ?? false,
                    HowManyFilesAreChanged = (status?.Modified?.Count() ?? 0) + (status?.Added?.Count() ?? 0) + (status?.Removed?.Count() ?? 0) + (status?.Untracked?.Count() ?? 0),
                    HowManyCommitAreToPush = status?.CommitsAhead ?? 0
                };

                return Ok(response);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting branch status for path: {Path}", projectPath);
                return StatusCode(500, new { error = "Internal server error getting branch status" });
            }
        }

        /// <summary>
        /// Gets data about commits to pull and push
        /// </summary>
        /// <param name="projectPath">Path to repository</param>
        /// <returns>Pull/push data information</returns>
        [HttpGet("get-data-to-pull")]
        public async Task<IActionResult> GetDataToPull([FromQuery] string projectPath)
        {
            try
            {
                if (string.IsNullOrEmpty(projectPath))
                {
                    return BadRequest("Project path is required");
                }

                _logger.LogInformation("GetDataToPull request for path: {Path}", projectPath);

                // Get pull/push data from the modern Git service
                var pullPushData = await _modernGitService.GetPullPushDataAsync(projectPath);

                if (pullPushData == null)
                {
                    return Ok(new DataToPullResponse
                    {
                        SomethingIsToPull = false,
                        HowManyFilesAreToPull = 0,
                        HowManyCommitAreToPush = 0,
                        ConnectionIsActive = false,
                        WhatFilesWillBeChanged = new List<FileNameAndAuthor>()
                    });
                }

                var response = new DataToPullResponse
                {
                    SomethingIsToPull = pullPushData.CommitsBehind > 0,
                    HowManyFilesAreToPull = pullPushData.FilesToPull?.Count() ?? 0,
                    HowManyCommitAreToPush = pullPushData.CommitsAhead,
                    ConnectionIsActive = pullPushData.IsRemoteAvailable,
                    WhatFilesWillBeChanged = pullPushData.FilesToPull?.Select(change => new FileNameAndAuthor
                    {
                        FileName = change.FilePath,
                        Author = change.Author
                    }).ToList() ?? new List<FileNameAndAuthor>()
                };

                _logger.LogInformation("GetDataToPull response: CommitsBehind={Behind}, CommitsAhead={Ahead}, Files={Files}",
                    pullPushData.CommitsBehind, pullPushData.CommitsAhead, response.WhatFilesWillBeChanged.Count);

                return Ok(response);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting pull/push data for path: {Path}", projectPath);

                // Return a response indicating connection failure
                return Ok(new DataToPullResponse
                {
                    SomethingIsToPull = false,
                    HowManyFilesAreToPull = 0,
                    HowManyCommitAreToPush = 0,
                    ConnectionIsActive = false,
                    WhatFilesWillBeChanged = new List<FileNameAndAuthor>()
                });
            }
        }

        /// <summary>
        /// Gets Git author information from repository configuration
        /// </summary>
        private async Task<GitAuthor> GetGitAuthorAsync(string repositoryPath)
        {
            try
            {
                // L'identità la legge git stesso: segue le sue regole (repository, globale) anche in una copia di lavoro
                // (git worktree), dove la configurazione del repository sta nella cartella comune e la libreria non la vede.
                var name = (await _nativeGit.RunAsync(repositoryPath, new[] { "config", "user.name" })).Stdout?.Trim();
                var email = (await _nativeGit.RunAsync(repositoryPath, new[] { "config", "user.email" })).Stdout?.Trim();
                using var repo = new LibGit2Sharp.Repository(repositoryPath);
                var config = repo.Config;

                // If we have valid Git config, use it
                if (!string.IsNullOrEmpty(name) && !string.IsNullOrEmpty(email))
                {
                    return new GitAuthor
                    {
                        Name = name,
                        Email = email
                    };
                }

                // Try to get from global Git config
                var globalConfig = config.Get<string>("user.name", LibGit2Sharp.ConfigurationLevel.Global)?.Value;
                var globalEmail = config.Get<string>("user.email", LibGit2Sharp.ConfigurationLevel.Global)?.Value;

                if (!string.IsNullOrEmpty(globalConfig) && !string.IsNullOrEmpty(globalEmail))
                {
                    return new GitAuthor
                    {
                        Name = globalConfig,
                        Email = globalEmail
                    };
                }

                // Fallback if no Git config found
                _logger.LogWarning("Git user.name and user.email not configured for repository: {RepositoryPath}", repositoryPath);
                return new GitAuthor
                {
                    Name = "Unknown User",
                    Email = "user@example.com"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error reading Git author from repository: {RepositoryPath}", repositoryPath);
                return new GitAuthor
                {
                    Name = "Unknown User",
                    Email = "user@example.com"
                };
            }
        }

        /// <summary>
        /// Converts Git operation changes to frontend-compatible format
        /// </summary>
        private List<ChangedFileInfo> ConvertToChangedFileInfo(List<string> changes, string projectPath)
        {
            if (changes == null) return new List<ChangedFileInfo>();

            return changes.Select(change =>
            {
                var fullPath = Path.Combine(projectPath, change);
                var relativePath = change.Replace('\\', '/');

                return new ChangedFileInfo
                {
                    FullPath = fullPath,
                    RelativePath = relativePath,
                    FileName = Path.GetFileName(change),
                    Status = "Modified", // TODO: Determine actual status
                    Author = "Unknown", // TODO: Get actual author
                    MdFiles = CreateFileStructure(change, projectPath)
                };
            }).ToList();
        }

        /// <summary>
        /// Creates hierarchical file structure for frontend tree
        /// </summary>
        private List<FileStructureNode> CreateFileStructure(string relativePath, string projectPath)
        {
            var nodes = new List<FileStructureNode>();
            var parts = relativePath.Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries);
            var currentPath = "";

            for (int i = 0; i < parts.Length; i++)
            {
                currentPath = Path.Combine(currentPath, parts[i]);
                var fullPath = Path.Combine(projectPath, currentPath);

                nodes.Add(new FileStructureNode
                {
                    Name = parts[i],
                    FullPath = fullPath,
                    RelativePath = currentPath.Replace('\\', '/'),
                    Level = i,
                    Type = i == parts.Length - 1 ? "mdFile" : "folder",
                    Expandable = i < parts.Length - 1
                });
            }

            return nodes;
        }

        /// <summary>
        /// Gets the list of all changed files in the repository
        /// </summary>
        /// <param name="projectPath">Path to repository</param>
        /// <returns>List of changed files with details</returns>
        [HttpGet("changed-files")]
        public async Task<IActionResult> GetChangedFiles([FromQuery] string projectPath)
        {
            try
            {
                if (string.IsNullOrEmpty(projectPath))
                {
                    return BadRequest("Project path is required");
                }

                _logger.LogInformation("GetChangedFiles request for path: {Path}", projectPath);

                var detailedStatus = await _modernGitService.GetDetailedStatusAsync(projectPath);

                var response = new ChangedFilesResponse
                {
                    Files = detailedStatus.Files?.Select(f => new GitChangedFile
                    {
                        FileName = f.FileName,
                        RelativePath = f.RelativePath,
                        FullPath = f.FullPath,
                        Status = f.Status,
                        IsNew = f.IsNew
                    }).ToList() ?? new List<GitChangedFile>(),
                    TotalCount = detailedStatus.TotalCount
                };

                _logger.LogInformation("GetChangedFiles response: {Count} files found", response.TotalCount);

                return Ok(response);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting changed files for path: {Path}", projectPath);
                return StatusCode(500, new { error = "Internal server error getting changed files" });
            }
        }

        /// <summary>
        /// Discards changes to a specific file or removes it from staging
        /// </summary>
        /// <param name="request">Request with file path and type</param>
        /// <returns>Result of the discard operation</returns>
        [HttpPost("discard-file")]
        public async Task<IActionResult> DiscardFile([FromBody] DiscardFileRequest request)
        {
            try
            {
                if (string.IsNullOrEmpty(request?.ProjectPath))
                {
                    return BadRequest("Project path is required");
                }

                if (string.IsNullOrEmpty(request.FilePath))
                {
                    return BadRequest("File path is required");
                }

                _logger.LogInformation("DiscardFile request for file: {FilePath} in project: {ProjectPath}, IsNew: {IsNew}",
                    request.FilePath, request.ProjectPath, request.IsNew);

                // Disable file watcher during Git operations
                SetFileSystemWatcherEnabled(false);

                try
                {
                    Services.Git.Interfaces.GitOperationResult result;

                    if (request.IsNew)
                    {
                        // For new files, just unstage them (remove from staging, keep file on disk)
                        result = await _modernGitService.UnstageFileAsync(request.ProjectPath, request.FilePath);
                    }
                    else
                    {
                        // For modified files, discard changes (restore from HEAD)
                        result = await _modernGitService.DiscardFileChangesAsync(request.ProjectPath, request.FilePath);
                    }

                    var response = new DiscardFileResponse
                    {
                        Success = result.Success,
                        Message = result.Message,
                        ErrorMessage = result.ErrorMessage,
                        FilePath = request.FilePath
                    };

                    if (result.Success)
                    {
                        _logger.LogInformation("Successfully discarded/unstaged file: {FilePath}", request.FilePath);
                        return Ok(response);
                    }

                    _logger.LogWarning("Failed to discard/unstage file: {FilePath}, Error: {Error}",
                        request.FilePath, result.ErrorMessage);
                    return BadRequest(response);
                }
                finally
                {
                    // Re-enable file watcher
                    SetFileSystemWatcherEnabled(true);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error discarding file: {FilePath} in project: {ProjectPath}",
                    request?.FilePath, request?.ProjectPath);

                return StatusCode(500, new DiscardFileResponse
                {
                    Success = false,
                    ErrorMessage = "Internal server error during discard operation",
                    FilePath = request?.FilePath
                });
            }
        }

        /// <summary>
        /// Deletes an untracked/new file from disk
        /// </summary>
        /// <param name="request">Request with file path</param>
        /// <returns>Result of the delete operation</returns>
        [HttpPost("delete-file")]
        public async Task<IActionResult> DeleteFile([FromBody] DiscardFileRequest request)
        {
            try
            {
                if (string.IsNullOrEmpty(request?.ProjectPath))
                {
                    return BadRequest("Project path is required");
                }

                if (string.IsNullOrEmpty(request.FilePath))
                {
                    return BadRequest("File path is required");
                }

                _logger.LogInformation("DeleteFile request for file: {FilePath} in project: {ProjectPath}",
                    request.FilePath, request.ProjectPath);

                // Disable file watcher during Git operations
                SetFileSystemWatcherEnabled(false);

                try
                {
                    var result = await _modernGitService.DeleteUntrackedFileAsync(request.ProjectPath, request.FilePath);

                    var response = new DiscardFileResponse
                    {
                        Success = result.Success,
                        Message = result.Message,
                        ErrorMessage = result.ErrorMessage,
                        FilePath = request.FilePath
                    };

                    if (result.Success)
                    {
                        _logger.LogInformation("Successfully deleted file: {FilePath}", request.FilePath);
                        return Ok(response);
                    }

                    _logger.LogWarning("Failed to delete file: {FilePath}, Error: {Error}",
                        request.FilePath, result.ErrorMessage);
                    return BadRequest(response);
                }
                finally
                {
                    // Re-enable file watcher
                    SetFileSystemWatcherEnabled(true);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error deleting file: {FilePath} in project: {ProjectPath}",
                    request?.FilePath, request?.ProjectPath);

                return StatusCode(500, new DiscardFileResponse
                {
                    Success = false,
                    ErrorMessage = "Internal server error during delete operation",
                    FilePath = request?.FilePath
                });
            }
        }

    }

    /// <summary>
    /// Request model for toolbar Git operations
    /// </summary>
    public class ToolbarGitRequest
    {
        /// <summary>
        /// Path to the Git repository/project
        /// </summary>
        // [Required] - Temporarily disabled to debug 400 error
        public string ProjectPath { get; set; }

        /// <summary>
        /// Commit message (optional, will auto-generate if empty)
        /// </summary>
        public string? CommitMessage { get; set; }

        /// <summary>Un numero scelto dalla finestra, per chiedere com'è finito il commit se la risposta va persa.</summary>
        public string? RequestId { get; set; }
    }

    /// <summary>
    /// Request model for push-only operations (no commit message required)
    /// </summary>
    public class PushOnlyRequest
    {
        /// <summary>
        /// Path to the Git repository/project
        /// </summary>
        public string ProjectPath { get; set; }
    }
}
