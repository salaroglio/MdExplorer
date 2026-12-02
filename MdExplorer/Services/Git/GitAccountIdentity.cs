using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using MdExplorer.Features.Services;
using Microsoft.Extensions.Logging;

namespace MdExplorer.Services.Git
{
    /// <summary>Nome ed email di un account, come li dichiara il server su cui si accede.</summary>
    public sealed class AccountProfile
    {
        public string Name { get; init; }
        public string Email { get; init; }
        /// <summary>Perché il server non li ha dati (per il log): con questo valorizzato gli altri due sono null.</summary>
        public string Error { get; init; }
    }

    /// <summary>Chiede al server dell'account chi è il titolare della credenziale. Separato per poterlo sostituire nei test.</summary>
    public interface IGitAccountProfileSource
    {
        /// <summary>Vero se per quell'host si sa come chiederlo (oggi solo github.com).</summary>
        bool Supports(string host);
        Task<AccountProfile> FetchAsync(string host, string token, CancellationToken ct = default);
    }

    /// <summary>
    /// GitHub: <c>GET /user</c> (nome, login) e <c>GET /user/emails</c> (email principale verificata).
    /// Chi tiene privata la sua email riceve l'indirizzo <c>noreply</c> di GitHub: con l'email vera il
    /// server gli rifiuterebbe il push (protezione «blocca i push che espongono la mia email»).
    /// Se la credenziale non ha il permesso di leggere le email, vale quella pubblica del profilo;
    /// se non c'è nemmeno quella, lo dice: non inventa un indirizzo.
    /// </summary>
    public sealed class GitHubAccountProfileSource : IGitAccountProfileSource
    {
        private const string NoReplyDomain = "@users.noreply.github.com";
        private readonly IHttpClientFactory _http;

        public GitHubAccountProfileSource(IHttpClientFactory http) => _http = http ?? throw new ArgumentNullException(nameof(http));

        public bool Supports(string host) => string.Equals(host, "github.com", StringComparison.OrdinalIgnoreCase);

        public async Task<AccountProfile> FetchAsync(string host, string token, CancellationToken ct = default)
        {
            if (!Supports(host)) return new AccountProfile { Error = $"host {host} non supportato" };
            using var client = _http.CreateClient();
            client.Timeout = TimeSpan.FromSeconds(15);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("MdExplorer");
            client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            try
            {
                using var userResponse = await client.GetAsync("https://api.github.com/user", ct);
                if (!userResponse.IsSuccessStatusCode)
                    return new AccountProfile { Error = $"GET /user: HTTP {(int)userResponse.StatusCode}" };
                using var user = JsonDocument.Parse(await userResponse.Content.ReadAsStringAsync(ct));
                var login = Str(user.RootElement, "login");
                var name = Str(user.RootElement, "name");
                if (string.IsNullOrWhiteSpace(name)) name = login;
                var id = user.RootElement.TryGetProperty("id", out var idElement) && idElement.ValueKind == JsonValueKind.Number ? idElement.GetRawText() : null;

                string email;
                using var emailsResponse = await client.GetAsync("https://api.github.com/user/emails", ct);
                if (emailsResponse.IsSuccessStatusCode)
                {
                    using var emails = JsonDocument.Parse(await emailsResponse.Content.ReadAsStringAsync(ct));
                    email = ChooseEmail(emails.RootElement, id, login);
                }
                else
                {
                    email = Str(user.RootElement, "email");
                    if (string.IsNullOrWhiteSpace(email))
                        return new AccountProfile { Error = $"GET /user/emails: HTTP {(int)emailsResponse.StatusCode}, e il profilo non ha un'email pubblica" };
                }
                if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(email))
                    return new AccountProfile { Error = "GitHub non ha dato nome o email dell'account" };
                return new AccountProfile { Name = name.Trim(), Email = email.Trim() };
            }
            catch (Exception ex) when (ex is HttpRequestException || ex is TaskCanceledException || ex is JsonException)
            {
                return new AccountProfile { Error = $"GitHub: {ex.Message}" };
            }
        }

        /// <summary>
        /// L'email principale verificata; se l'account la tiene privata, l'indirizzo noreply (quello
        /// in elenco, o quello che GitHub documenta: <c>id+login@users.noreply.github.com</c>).
        /// </summary>
        public static string ChooseEmail(JsonElement emails, string id, string login)
        {
            if (emails.ValueKind != JsonValueKind.Array) return null;
            var all = emails.EnumerateArray().ToList();
            var primary = all.FirstOrDefault(e => Bool(e, "primary") && Bool(e, "verified"));
            if (primary.ValueKind != JsonValueKind.Object) return null;
            if (!string.Equals(Str(primary, "visibility"), "private", StringComparison.OrdinalIgnoreCase))
                return Str(primary, "email");
            var noReply = all.Select(e => Str(e, "email")).FirstOrDefault(e => e != null && e.EndsWith(NoReplyDomain, StringComparison.OrdinalIgnoreCase));
            if (noReply != null) return noReply;
            return string.IsNullOrEmpty(id) || string.IsNullOrEmpty(login) ? null : $"{id}+{login}{NoReplyDomain}";
        }

        private static string Str(JsonElement e, string property)
            => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(property, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

        private static bool Bool(JsonElement e, string property)
            => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(property, out var v) && v.ValueKind == JsonValueKind.True;
    }

    public enum AccountIdentityOutcome
    {
        /// <summary>Niente da confrontare: non è un repository, non ha <c>origin</c>, o il server non è fra quelli a cui si sa chiedere.</summary>
        NotApplicable,
        /// <summary>Il confronto per questo account è già riuscito una volta: non si chiede più niente.</summary>
        AlreadyChecked,
        /// <summary>git non ritrova la credenziale senza chiedere: si riprova alla prossima apertura.</summary>
        NoCredential,
        /// <summary>Il server non ha risposto o non ha dato l'email: si riprova alla prossima apertura.</summary>
        Unavailable,
        /// <summary>Nome ed email del repository sono quelli dell'account: segnato, da qui in poi non si confronta più.</summary>
        Matched,
        /// <summary>Erano diversi (o mancavano): scritti nella configurazione locale del repository.</summary>
        Updated,
        /// <summary>git non è riuscito a scrivere la configurazione.</summary>
        Failed,
    }

    public sealed class AccountIdentityResult
    {
        public AccountIdentityOutcome Outcome { get; init; }
        public string RepositoryPath { get; init; }
        public string Name { get; init; }
        public string Email { get; init; }
        /// <summary>Per il log e, con <see cref="AccountIdentityOutcome.Failed"/>, per l'utente.</summary>
        public string Detail { get; init; }
    }

    /// <summary>
    /// Chi firma i commit di un repository è l'account con cui ci si accede: MDE chiede al server
    /// (GitHub) nome ed email dell'account, e se <c>user.name</c>/<c>user.email</c> del repository
    /// non coincidono li scrive nella sua configurazione locale (<c>.git/config</c>, mai quella
    /// globale) e lo dice. La volta in cui coincidono lo segna lì accanto
    /// (<see cref="GitAccountIdentityService.MarkerKey"/>, legato all'account) e smette di confrontare.
    /// </summary>
    public interface IGitAccountIdentityService
    {
        /// <summary>Il confronto per <b>un</b> repository.</summary>
        Task<AccountIdentityResult> EnsureAsync(string repositoryPath, CancellationToken ct = default);

        /// <summary>
        /// Il confronto per il repository del progetto e per ogni suo submodule popolato. Restituisce
        /// gli avvisi da mostrare (nella lingua dell'interfaccia): che cosa MDE ha aggiornato, o che
        /// cosa non è riuscito a scrivere. Vuoto se non c'è niente da dire.
        /// </summary>
        Task<IReadOnlyList<string>> EnsureProjectAsync(string projectPath, CancellationToken ct = default);
    }

    public sealed class GitAccountIdentityService : IGitAccountIdentityService
    {
        /// <summary>In <c>.git/config</c>: <c>host/account</c> per cui il confronto è riuscito.</summary>
        public const string MarkerKey = "mde.identityCheckedAccount";

        private readonly INativeGitRunner _git;
        private readonly INativeGitTransport _transport;
        private readonly IGitAccountProfileSource _profiles;
        private readonly ILogger<GitAccountIdentityService> _logger;

        public GitAccountIdentityService(INativeGitRunner git, INativeGitTransport transport, IGitAccountProfileSource profiles,
            ILogger<GitAccountIdentityService> logger)
        {
            _git = git ?? throw new ArgumentNullException(nameof(git));
            _transport = transport ?? throw new ArgumentNullException(nameof(transport));
            _profiles = profiles ?? throw new ArgumentNullException(nameof(profiles));
            _logger = logger;
        }

        public async Task<AccountIdentityResult> EnsureAsync(string repositoryPath, CancellationToken ct = default)
        {
            AccountIdentityResult Done(AccountIdentityOutcome outcome, string detail = null, AccountProfile profile = null)
            {
                _logger?.LogInformation("[identità] {Repo}: {Outcome}{Detail}", repositoryPath, outcome, detail == null ? string.Empty : " — " + detail);
                return new AccountIdentityResult { Outcome = outcome, RepositoryPath = repositoryPath, Name = profile?.Name, Email = profile?.Email, Detail = detail };
            }

            if (string.IsNullOrWhiteSpace(repositoryPath) || !Directory.Exists(repositoryPath))
                return Done(AccountIdentityOutcome.NotApplicable, "la cartella non c'è");
            var origin = await _git.RunAsync(repositoryPath, new[] { "remote", "get-url", "origin" }, ct);
            if (!origin.Ok) return Done(AccountIdentityOutcome.NotApplicable, "nessun remoto origin");
            var url = origin.Stdout.Trim();
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || (uri.Scheme != "http" && uri.Scheme != "https") || !_profiles.Supports(uri.Host))
                return Done(AccountIdentityOutcome.NotApplicable, "il remoto non è di un server a cui si sa chiedere l'account");

            // L'account di accesso come lo conosce git per questo indirizzo (lo scrive GitAccountAligner); può non esserci.
            var configured = await _git.RunAsync(repositoryPath, new[] { "config", "--get-urlmatch", "credential.username", url }, ct);
            var account = configured.Ok ? configured.Stdout.Trim() : string.Empty;
            var expectedMarker = $"{uri.Host.ToLowerInvariant()}/{account}";
            var marker = await _git.RunAsync(repositoryPath, new[] { "config", "--local", "--get", MarkerKey }, ct);
            if (marker.Ok && string.Equals(marker.Stdout.Trim(), expectedMarker, StringComparison.Ordinal))
                return Done(AccountIdentityOutcome.AlreadyChecked);

            var credential = await _transport.LookupCredentialAsync(url, account.Length == 0 ? null : account, repositoryPath, ct);
            if (!credential.Found || string.IsNullOrEmpty(credential.Password))
                return Done(AccountIdentityOutcome.NoCredential, credential.Error);

            var profile = await _profiles.FetchAsync(uri.Host, credential.Password, ct);
            if (profile == null || profile.Error != null || string.IsNullOrWhiteSpace(profile.Name) || string.IsNullOrWhiteSpace(profile.Email))
                return Done(AccountIdentityOutcome.Unavailable, profile?.Error ?? "nessuna risposta");

            var name = await _git.RunAsync(repositoryPath, new[] { "config", "--get", "user.name" }, ct);
            var email = await _git.RunAsync(repositoryPath, new[] { "config", "--get", "user.email" }, ct);
            var same = name.Ok && email.Ok
                && string.Equals(name.Stdout.Trim(), profile.Name, StringComparison.Ordinal)
                && string.Equals(email.Stdout.Trim(), profile.Email, StringComparison.OrdinalIgnoreCase);
            if (same)
            {
                var mark = await _git.RunAsync(repositoryPath, new[] { "config", "--local", MarkerKey, expectedMarker }, ct);
                return mark.Ok
                    ? Done(AccountIdentityOutcome.Matched, null, profile)
                    : Done(AccountIdentityOutcome.Failed, $"git config {MarkerKey}: {mark.Describe()}", profile);
            }

            foreach (var (key, value) in new[] { ("user.name", profile.Name), ("user.email", profile.Email) })
            {
                var write = await _git.RunAsync(repositoryPath, new[] { "config", "--local", key, value }, ct);
                if (!write.Ok) return Done(AccountIdentityOutcome.Failed, $"git config {key}: {write.Describe()}", profile);
            }
            return Done(AccountIdentityOutcome.Updated, null, profile);
        }

        public async Task<IReadOnlyList<string>> EnsureProjectAsync(string projectPath, CancellationToken ct = default)
        {
            var notices = new List<string>();
            if (string.IsNullOrWhiteSpace(projectPath) || !Directory.Exists(projectPath)) return notices;
            var top = await _git.RunAsync(projectPath, new[] { "rev-parse", "--show-toplevel" }, ct);
            if (!top.Ok) return notices;
            var root = top.Stdout.Trim();

            var repositories = new List<(string Path, string Label)> { (root, null) };
            var submodules = await _git.RunAsync(root, new[] { "submodule", "status", "--recursive" }, ct);
            if (submodules.Ok)
                repositories.AddRange(ParseSubmoduleStatus(submodules.Stdout).Select(rel => (Path.Combine(root, rel), rel)));
            else
                _logger?.LogWarning("[identità] {Root}: elenco dei submodule non riuscito: {Why}", root, submodules.Describe());

            foreach (var (path, label) in repositories)
            {
                var r = await EnsureAsync(path, ct);
                var who = $"{r.Name} <{r.Email}>";
                if (r.Outcome == AccountIdentityOutcome.Updated)
                    notices.Add(label == null
                        ? UiText.Say($"MDE ha aggiornato nome ed email di git di questo repository: {who}.", $"MDE updated this repository's git name and email: {who}.")
                        : UiText.Say($"MDE ha aggiornato nome ed email di git del repository «{label}»: {who}.", $"MDE updated the git name and email of the repository «{label}»: {who}."));
                else if (r.Outcome == AccountIdentityOutcome.Failed)
                    notices.Add(label == null
                        ? UiText.Say($"MDE non è riuscito ad aggiornare nome ed email di git di questo repository: {r.Detail}", $"MDE could not update this repository's git name and email: {r.Detail}")
                        : UiText.Say($"MDE non è riuscito ad aggiornare nome ed email di git del repository «{label}»: {r.Detail}", $"MDE could not update the git name and email of the repository «{label}»: {r.Detail}"));
            }
            return notices;
        }

        /// <summary>
        /// I percorsi (relativi alla radice) dei submodule popolati da <c>git submodule status --recursive</c>:
        /// ogni riga è <c>&lt;stato&gt;&lt;sha&gt; &lt;percorso&gt; (&lt;descrizione&gt;)</c>; quelli non
        /// popolati (stato <c>-</c>, senza descrizione) non hanno un repository da guardare.
        /// </summary>
        public static IReadOnlyList<string> ParseSubmoduleStatus(string output)
        {
            var paths = new List<string>();
            foreach (var raw in (output ?? string.Empty).Split('\n'))
            {
                var line = raw.TrimEnd('\r');
                if (line.Length < 3 || line[0] == '-') continue;
                var afterSha = line.IndexOf(' ', 1);
                if (afterSha < 0) continue;
                var rest = line.Substring(afterSha + 1);
                var describe = rest.EndsWith(")", StringComparison.Ordinal) ? rest.LastIndexOf(" (", StringComparison.Ordinal) : -1;
                var path = (describe > 0 ? rest.Substring(0, describe) : rest).Trim();
                if (path.Length > 0) paths.Add(path);
            }
            return paths;
        }
    }
}
