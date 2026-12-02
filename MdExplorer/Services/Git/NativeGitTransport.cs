using MdExplorer.Features.Services;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;

namespace MdExplorer.Services.Git
{
    /// <summary>
    /// Come è andata un'operazione di rete del git nativo, già letta per chi deve raccontarla
    /// all'utente: non solo «exit 128», ma «manca la credenziale per questo host».
    /// </summary>
    public enum NativeGitFailureKind
    {
        None = 0,
        /// <summary>git non ha trovato una credenziale nel suo credential helper e, senza terminale, non può chiederla.</summary>
        CredentialsMissing,
        /// <summary>Il server ha rifiutato la credenziale (401/403, chiave SSH non accettata).</summary>
        AuthenticationFailed,
        /// <summary>Host non risolto, connessione rifiutata, timeout di rete, TLS.</summary>
        Network,
        /// <summary>Il repository non esiste (404) o l'URL non è un repository git.</summary>
        NotFound,
        /// <summary>git non è nel PATH.</summary>
        GitMissing,
        /// <summary>Il processo non è finito entro il tempo massimo.</summary>
        Timeout,
        Other,
    }

    public sealed class NativeGitOutcome
    {
        public bool Ok { get; init; }
        public int ExitCode { get; init; }
        public string Stdout { get; init; } = string.Empty;
        public string Stderr { get; init; } = string.Empty;
        public NativeGitFailureKind Kind { get; init; }

        /// <summary>Lo stderr di git così com'è, ripulito: è il messaggio che l'utente deve leggere.</summary>
        public string Error => Kind switch
        {
            NativeGitFailureKind.None => string.Empty,
            NativeGitFailureKind.GitMissing => UiText.Say("git non trovato nel PATH: installa Git e riavvia MdExplorer", "git not found in PATH: install Git and restart MdExplorer"),
            NativeGitFailureKind.Timeout => UiText.Say("git non ha risposto entro il tempo massimo", "git did not answer within the time limit"),
            _ => string.IsNullOrWhiteSpace(Stderr) ? $"git exit {ExitCode}" : Stderr.Trim(),
        };
    }

    /// <summary>
    /// <b>L'unico meccanismo</b> con cui MdExplorer parla con un remoto git: il git di sistema.
    /// Push, pull, fetch, clone e ls-remote passano di qui, e l'autenticazione la fa il
    /// credential helper di git (Git Credential Manager su Windows, store/keychain/libsecret
    /// altrove), lo stesso che l'utente usa dal terminale. MdExplorer non risolve, non conserva
    /// e non inietta credenziali: al massimo, quando l'utente le digita nella maschera del clone,
    /// le consegna a git con <c>git credential approve</c> e gliele fa dimenticare con
    /// <c>reject</c> se il server le rifiuta.
    /// <para>
    /// Con <c>GIT_TERMINAL_PROMPT=0</c> (impostato da <see cref="NativeGitRunner"/>) git non resta
    /// mai appeso ad aspettare una password che nessuno digiterà: fallisce subito e
    /// <see cref="Classify"/> traduce lo stderr in un <see cref="NativeGitFailureKind"/>.
    /// </para>
    /// </summary>
    public interface INativeGitTransport
    {
        Task<NativeGitOutcome> PushAsync(string repositoryPath, string remoteName, string branchName, CancellationToken ct = default);
        Task<NativeGitOutcome> PullAsync(string repositoryPath, CancellationToken ct = default);
        Task<NativeGitOutcome> FetchAsync(string repositoryPath, string remoteName, CancellationToken ct = default);
        /// <summary><c>git ls-remote --heads</c>: la prova più leggera che il remoto risponde e la credenziale è buona.</summary>
        Task<NativeGitOutcome> LsRemoteAsync(string workingDirectory, string remoteNameOrUrl, CancellationToken ct = default);
        Task<NativeGitOutcome> CloneAsync(string url, string localPath, string branchName, CancellationToken ct = default);
        /// <summary>
        /// <c>git remote set-head</c>: fa puntare <c>origin/HEAD</c> a un ramo. Operazione solo locale, niente rete.
        /// </summary>
        Task<NativeGitOutcome> SetRemoteHeadAsync(string repositoryPath, string remoteName, string branchName, CancellationToken ct = default);
        /// <summary>Consegna al credential helper di git una credenziale digitata dall'utente. Non verifica: quello lo fa l'operazione dopo.</summary>
        Task<NativeGitOutcome> ApproveCredentialAsync(string url, string username, string password, CancellationToken ct = default);
        /// <summary>Fa dimenticare a git una credenziale che il server ha rifiutato, così non la ripropone.</summary>
        Task<NativeGitOutcome> RejectCredentialAsync(string url, string username, CancellationToken ct = default);
        /// <summary>
        /// Che cosa ritrova git nel suo credential helper per <paramref name="url"/>, per l'utente dato
        /// (o, con <c>null</c>, per quello che il helper sceglie da solo). <b>Non apre mai un login</b>:
        /// né nel browser (<c>GCM_INTERACTIVE=never</c>), né con askpass, né a terminale. Serve a
        /// sapere se la prossima operazione di rete passerà senza chiedere niente.
        /// <para>
        /// Gira in <paramref name="workingDirectory"/> (un repository: così vale la SUA config, helper
        /// compreso; null = cartella temporanea, solo config globale). Attenzione: senza utente, git
        /// inietta da solo quello di <c>credential.&lt;host&gt;.username</c> se il repository ce l'ha;
        /// chi vuole davvero chiedere «senza utente» deve prima toglierla (un <c>-c chiave=</c>
        /// non basta: manda <c>username=</c> vuoto, e il helper <c>store</c> lo confronta alla lettera).
        /// </para>
        /// </summary>
        Task<CredentialLookup> LookupCredentialAsync(string url, string username, string workingDirectory = null, CancellationToken ct = default);
        /// <summary>
        /// Gli account che Git Credential Manager conosce per l'host di <paramref name="url"/>
        /// (<c>git credential-manager github list</c>). Solo per github.com: per gli altri host
        /// <see cref="KnownAccounts.Supported"/> è falso e lo dice.
        /// </summary>
        Task<KnownAccounts> KnownAccountsAsync(string url, CancellationToken ct = default);
    }

    /// <summary>Esito di <see cref="INativeGitTransport.LookupCredentialAsync"/>.</summary>
    public sealed class CredentialLookup
    {
        public bool Found { get; init; }
        /// <summary>L'utente sotto cui il helper l'ha trovata: può essere diverso da quello chiesto.</summary>
        public string Username { get; init; }
        /// <summary>
        /// Il segreto ritrovato (password o token), per chi deve presentarsi al server dell'account
        /// (<see cref="GitAccountIdentityService"/>). Mai nei log, mai fuori dal servizio.
        /// </summary>
        public string Password { get; init; }
        /// <summary>Perché non l'ha trovata (stderr di git), per chi deve raccontarlo.</summary>
        public string Error { get; init; }
    }

    /// <summary>Esito di <see cref="INativeGitTransport.KnownAccountsAsync"/>.</summary>
    public sealed class KnownAccounts
    {
        /// <summary>Falso quando per quell'host non esiste un modo di chiederlo (solo GitHub lo offre).</summary>
        public bool Supported { get; init; }
        public IReadOnlyList<string> Accounts { get; init; } = Array.Empty<string>();
        /// <summary>Perché l'elenco è vuoto o non disponibile (host non GitHub, GCM assente…).</summary>
        public string Reason { get; init; }
    }

    public sealed class NativeGitTransport : INativeGitTransport
    {
        private const int LsRemoteTimeoutMs = 60_000;
        private readonly INativeGitRunner _git;
        private readonly ILogger<NativeGitTransport> _logger;
        private readonly IGitPublishEvents _events;

        public NativeGitTransport(INativeGitRunner git, ILogger<NativeGitTransport> logger, IGitPublishEvents events = null)
        {
            _git = git ?? throw new ArgumentNullException(nameof(git));
            _logger = logger;
            _events = events;
        }

        public async Task<NativeGitOutcome> PushAsync(string repositoryPath, string remoteName, string branchName, CancellationToken ct = default)
        {
            var before = await Observe(() => _events.BeforePushAsync(repositoryPath, remoteName ?? "origin", branchName, ct));
            // -u: il primo push di un branch nuovo lo mette a tracciare il remoto; sui successivi è innocuo.
            var outcome = await Gated(await RemoteUrlAsync(repositoryPath, remoteName ?? "origin", ct),
                () => Run(repositoryPath, new[] { "push", "-u", remoteName ?? "origin", string.IsNullOrEmpty(branchName) ? "HEAD" : branchName }, ct), ct);
            if (before != null) await Observe(() => { _events.AfterPush(before, outcome.Ok); return Task.FromResult<object>(null); });
            return outcome;
        }

        public async Task<NativeGitOutcome> PullAsync(string repositoryPath, CancellationToken ct = default)
        {
            // --no-rebase: lo stesso merge che faceva Commands.Pull, senza dipendere da pull.rebase dell'utente.
            var outcome = await Gated(await RemoteUrlAsync(repositoryPath, "origin", ct),
                () => Run(repositoryPath, new[] { "pull", "--no-rebase" }, ct), ct);
            if (!outcome.Ok) await Observe(async () => { await _events.PullFailedAsync(repositoryPath, ct); return null; });
            return outcome;
        }

        /// <summary>Gli osservatori (avvisi del bot di progetto) non cambiano mai l'esito di git: un loro errore finisce nel log.</summary>
        private async Task<object> Observe(Func<Task<object>> call)
        {
            if (_events == null) return null;
            try { return await call(); }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger?.LogWarning(ex, "[git] osservatore dei push/pull fallito");
                return null;
            }
        }

        public async Task<NativeGitOutcome> FetchAsync(string repositoryPath, string remoteName, CancellationToken ct = default)
            => await Gated(await RemoteUrlAsync(repositoryPath, remoteName ?? "origin", ct),
                () => Run(repositoryPath, new[] { "fetch", remoteName ?? "origin" }, ct), ct);

        public async Task<NativeGitOutcome> LsRemoteAsync(string workingDirectory, string remoteNameOrUrl, CancellationToken ct = default)
        {
            var url = LooksLikeUrl(remoteNameOrUrl) ? remoteNameOrUrl : await RemoteUrlAsync(workingDirectory, remoteNameOrUrl, ct);
            return await Gated(url, () => Run(workingDirectory, new[] { "ls-remote", "--heads", remoteNameOrUrl }, ct, LsRemoteTimeoutMs), ct);
        }

        public Task<NativeGitOutcome> CloneAsync(string url, string localPath, string branchName, CancellationToken ct = default)
        {
            var args = new List<string> { "clone" };
            if (!string.IsNullOrEmpty(branchName)) { args.Add("--branch"); args.Add(branchName); }
            args.Add(url);
            args.Add(localPath);
            // La cartella di lavoro è il padre: la destinazione ancora non esiste.
            var parent = System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(localPath)) ?? System.IO.Path.GetTempPath();
            return Gated(url, () => Run(parent, args.ToArray(), ct), ct);
        }

        public Task<NativeGitOutcome> SetRemoteHeadAsync(string repositoryPath, string remoteName, string branchName, CancellationToken ct = default)
            => Run(repositoryPath, new[] { "remote", "set-head", string.IsNullOrEmpty(remoteName) ? "origin" : remoteName, branchName }, ct);

        // ------------------------------------------------------------------ un login alla volta

        /// <summary>
        /// Un cancello per host. Su Windows ogni processo git che non trova la credenziale apre il
        /// SUO login di Git Credential Manager nel browser: all'apertura di un progetto toolbar e
        /// polling chiedono insieme remote-status e get-data-to-pull, e l'utente si è trovato
        /// davanti tante finestre di login tutte insieme (23/09/2026). Qui le operazioni di rete
        /// verso lo stesso host passano una alla volta: la prima fa il login, le altre trovano la
        /// credenziale già salvata.
        /// </summary>
        private static readonly ConcurrentDictionary<string, SemaphoreSlim> HostGates = new();
        /// <summary>L'ultimo fallimento di autenticazione per host, con l'ora in cui è finito.</summary>
        private static readonly ConcurrentDictionary<string, (DateTime At, NativeGitOutcome Outcome)> LastAuthFailure = new();

        private async Task<NativeGitOutcome> Gated(string url, Func<Task<NativeGitOutcome>> op, CancellationToken ct)
        {
            var key = HostKey(url);
            if (key == null) return await op();

            var queuedAt = DateTime.UtcNow;
            var gate = HostGates.GetOrAdd(key, _ => new SemaphoreSlim(1, 1));
            await gate.WaitAsync(ct);
            try
            {
                // Mentre aspettavo, chi era davanti ha provato e l'autenticazione è fallita (login
                // chiuso, credenziale mancante): riprovare subito aprirebbe un'altra finestra
                // identica. Prendo il suo esito. Una chiamata NUOVA, partita dopo, riprova davvero.
                if (LastAuthFailure.TryGetValue(key, out var last) && last.At > queuedAt)
                {
                    _logger?.LogInformation("[git] {Host}: login appena fallito per un'altra operazione, non ne apro un altro", key);
                    return last.Outcome;
                }

                var outcome = await op();
                if (outcome.Kind is NativeGitFailureKind.CredentialsMissing or NativeGitFailureKind.AuthenticationFailed)
                    LastAuthFailure[key] = (DateTime.UtcNow, outcome);
                else
                    LastAuthFailure.TryRemove(key, out _);
                return outcome;
            }
            finally
            {
                gate.Release();
            }
        }

        /// <summary><c>scheme://host[:porta]</c> dell'URL; per <c>git@host:path</c> <c>ssh://host</c>. Null se non si capisce.</summary>
        private static string HostKey(string url)
        {
            if (string.IsNullOrWhiteSpace(url)) return null;
            if (Uri.TryCreate(url, UriKind.Absolute, out var uri) && !string.IsNullOrEmpty(uri.Host))
                return uri.IsDefaultPort ? $"{uri.Scheme}://{uri.Host}" : $"{uri.Scheme}://{uri.Host}:{uri.Port}";
            var at = url.IndexOf('@'); var colon = url.IndexOf(':', Math.Max(at, 0));
            if (at >= 0 && colon > at) return "ssh://" + url.Substring(at + 1, colon - at - 1);
            return null;
        }

        private static bool LooksLikeUrl(string s) => !string.IsNullOrEmpty(s) && (s.Contains("://") || s.Contains('@'));

        private async Task<string> RemoteUrlAsync(string repositoryPath, string remoteName, CancellationToken ct)
        {
            var r = await _git.RunAsync(repositoryPath, new[] { "remote", "get-url", remoteName }, ct);
            return r.Ok ? r.Stdout?.Trim() : null;
        }

        public Task<NativeGitOutcome> ApproveCredentialAsync(string url, string username, string password, CancellationToken ct = default)
            => Credential("approve", url, username, password, ct);

        public Task<NativeGitOutcome> RejectCredentialAsync(string url, string username, CancellationToken ct = default)
            => Credential("reject", url, username, null, ct);

        private async Task<NativeGitOutcome> Credential(string verb, string url, string username, string password, CancellationToken ct)
        {
            // `url=` lascia a git il compito di scomporre schema, host CON la porta e path:
            // farlo a mano è esattamente il punto dove il codice precedente perdeva la porta.
            var sb = new StringBuilder();
            sb.Append("url=").Append(StripUserInfo(url)).Append('\n');
            if (!string.IsNullOrEmpty(username)) sb.Append("username=").Append(username).Append('\n');
            if (password != null) sb.Append("password=").Append(password).Append('\n');
            sb.Append('\n');
            var r = await _git.RunAsync(System.IO.Path.GetTempPath(), new[] { "credential", verb }, ct, stdin: sb.ToString());
            if (!r.Ok)
                _logger.LogWarning("[git] credential {Verb} per {Url}: {Why}", verb, StripUserInfo(url), r.Describe());
            return ToOutcome(r);
        }

        // ------------------------------------------------------------------ senza mai aprire un login

        /// <summary>
        /// Variabili che tolgono a git e al suo helper ogni modo di chiedere qualcosa: Git Credential
        /// Manager non apre il browser, git non lancia askpass (una stringa vuota lo spegne), e il
        /// terminale è già disabilitato dal runner. Così una verifica resta una verifica.
        /// </summary>
        private static readonly IReadOnlyDictionary<string, string> NeverPrompt = new Dictionary<string, string>
        {
            ["GCM_INTERACTIVE"] = "never",
            ["GIT_ASKPASS"] = string.Empty,
        };

        public async Task<CredentialLookup> LookupCredentialAsync(string url, string username, string workingDirectory = null, CancellationToken ct = default)
        {
            var sb = new StringBuilder();
            sb.Append("url=").Append(StripUserInfo(url)).Append('\n');
            if (!string.IsNullOrEmpty(username)) sb.Append("username=").Append(username).Append('\n');
            sb.Append('\n');
            var r = await _git.RunAsync(workingDirectory ?? System.IO.Path.GetTempPath(), new[] { "credential", "fill" }, ct,
                extraEnv: NeverPrompt, stdin: sb.ToString());
            var lines = (r.Stdout ?? string.Empty).Split('\n');
            var found = r.Ok && lines.Any(l => l.StartsWith("password=", StringComparison.Ordinal));
            var user = lines.FirstOrDefault(l => l.StartsWith("username=", StringComparison.Ordinal))?.Substring("username=".Length).Trim();
            _logger?.LogInformation("[git] credential fill {Url} user={User}: {Esito}", StripUserInfo(url), username ?? "(nessuno)",
                found ? $"trovata come '{user}'" : "non trovata");
            var password = lines.FirstOrDefault(l => l.StartsWith("password=", StringComparison.Ordinal))?.Substring("password=".Length).TrimEnd('\r');
            return new CredentialLookup { Found = found, Username = found ? user : null, Password = found ? password : null, Error = found ? null : r.Describe() };
        }

        public async Task<KnownAccounts> KnownAccountsAsync(string url, CancellationToken ct = default)
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || !string.Equals(uri.Host, "github.com", StringComparison.OrdinalIgnoreCase))
                return new KnownAccounts { Supported = false, Reason = UiText.Say("solo Git Credential Manager per GitHub sa elencare i suoi account", "only Git Credential Manager for GitHub can list its accounts") };
            var r = await _git.RunAsync(System.IO.Path.GetTempPath(), new[] { "credential-manager", "github", "list" }, ct, extraEnv: NeverPrompt, timeoutMs: 30_000);
            if (!r.Ok)
                return new KnownAccounts { Supported = true, Reason = $"git credential-manager github list: {r.Describe()}" };
            var accounts = (r.Stdout ?? string.Empty).Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).Distinct().ToList();
            return new KnownAccounts { Supported = true, Accounts = accounts, Reason = accounts.Count == 0 ? UiText.Say("Git Credential Manager non ha ancora nessun account GitHub", "Git Credential Manager has no GitHub account yet") : null };
        }

        private async Task<NativeGitOutcome> Run(string cwd, string[] args, CancellationToken ct, int timeoutMs = NativeGitRunner.DefaultTimeoutMs)
        {
            var r = await _git.RunAsync(cwd, args, ct, timeoutMs: timeoutMs);
            var outcome = ToOutcome(r);
            if (!outcome.Ok)
                _logger.LogWarning("[git] {Args} in {Dir}: {Kind} — {Err}", string.Join(' ', args), cwd, outcome.Kind, outcome.Error);
            return outcome;
        }

        private static NativeGitOutcome ToOutcome(GitResult r) => new()
        {
            Ok = r.Ok,
            ExitCode = r.ExitCode,
            Stdout = r.Stdout ?? string.Empty,
            Stderr = r.Stderr ?? string.Empty,
            Kind = r.Ok ? NativeGitFailureKind.None : Classify(r),
        };

        /// <summary>
        /// Legge lo stderr di git e dice che cosa è successo. L'ordine conta: «unable to access …
        /// returned error: 403» contiene anche parole da rete, ma è un rifiuto della credenziale.
        /// </summary>
        public static NativeGitFailureKind Classify(GitResult r)
        {
            if (r.ExitCode == NativeGitRunner.GitNotFoundExit) return NativeGitFailureKind.GitMissing;
            if (r.ExitCode == NativeGitRunner.GitTimeoutExit) return NativeGitFailureKind.Timeout;
            var e = (r.Stderr ?? string.Empty).ToLowerInvariant();
            if (Any(e, "could not read username", "could not read password", "terminal prompts disabled"))
                return NativeGitFailureKind.CredentialsMissing;
            if (Any(e, "authentication failed", "returned error: 401", "returned error: 403", "http 401", "http 403",
                       "invalid credentials", "logon failed", "permission denied (publickey)", "access denied", "invalid username or password"))
                return NativeGitFailureKind.AuthenticationFailed;
            if (Any(e, "repository not found", "returned error: 404", "does not appear to be a git repository", "not found"))
                return NativeGitFailureKind.NotFound;
            if (Any(e, "could not resolve host", "connection refused", "failed to connect", "timed out", "network is unreachable",
                       "no route to host", "connection reset", "ssl", "certificate", "unable to access"))
                return NativeGitFailureKind.Network;
            return NativeGitFailureKind.Other;
        }

        private static bool Any(string haystack, params string[] needles) => needles.Any(haystack.Contains);

        private static string StripUserInfo(string url)
        {
            if (Uri.TryCreate(url, UriKind.Absolute, out var uri) && !string.IsNullOrEmpty(uri.UserInfo))
                return new UriBuilder(uri) { UserName = string.Empty, Password = string.Empty }.Uri.ToString();
            return url;
        }
    }
}
