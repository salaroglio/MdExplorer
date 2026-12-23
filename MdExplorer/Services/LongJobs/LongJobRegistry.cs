using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace MdExplorer.Services.LongJobs
{
    /// <summary>Un lavoro lungo: in corso, o finito con la risposta che avrebbe dato la richiesta.</summary>
    public sealed class LongJob
    {
        public string Id { get; init; }
        public string Name { get; init; }
        public DateTime StartedAt { get; init; }
        public DateTime? FinishedAt { get; internal set; }
        /// <summary>Lo stato HTTP e il corpo della risposta; significativi solo a lavoro finito.</summary>
        public int Status { get; internal set; }
        public object Result { get; internal set; }
        internal string Key { get; init; }
        internal TaskCompletionSource Ended { get; set; }
    }

    /// <summary>
    /// I lavori lunghi non dipendono dalla richiesta che li ha chiesti (23/12/2026, dal cliente). Prima ogni ricalcolo del
    /// grafo teneva aperta la sua richiesta fino alla fine: la finestra ha 6 connessioni in tutto, i ricalcoli in fila le
    /// occupavano e un commit restava fuori ad aspettare; un cambio di rete del PC le chiudeva e fermava anche le analisi.
    /// Ora la richiesta risponde subito con il numero del lavoro, e la finestra chiede «a che punto sei?» con richieste
    /// brevi: se una cade, si richiede. L'esito resta qui per <see cref="Kept"/>.
    /// </summary>
    public sealed class LongJobRegistry
    {
        public static readonly TimeSpan Kept = TimeSpan.FromHours(1);

        private readonly object _lock = new();
        private readonly Dictionary<string, LongJob> _jobs = new(StringComparer.Ordinal);
        private readonly ILogger<LongJobRegistry> _logger;
        private readonly CancellationToken _stopping;

        public LongJobRegistry(ILogger<LongJobRegistry> logger, IHostApplicationLifetime lifetime)
        {
            _logger = logger;
            _stopping = lifetime.ApplicationStopping;
        }

        /// <summary>Da quando è acceso questo servizio: un lavoro chiesto prima non può essere qui.</summary>
        public DateTime ServiceStartedAt { get; } = Process.GetCurrentProcess().StartTime.ToUniversalTime();

        public LongJob Find(string id)
        {
            lock (_lock) return id != null && _jobs.TryGetValue(id, out var job) ? job : null;
        }

        /// <summary>
        /// Avvia il lavoro e torna subito. Lo stesso lavoro già in corso (<paramref name="key"/>) non parte due volte: chi lo
        /// richiede, per un doppio clic o perché la prima risposta è andata persa, riceve quello.
        /// </summary>
        public LongJob Start(string key, string name, Func<CancellationToken, Task<IActionResult>> work)
        {
            LongJob job;
            lock (_lock)
            {
                Forget();
                var running = _jobs.Values.FirstOrDefault(j => j.FinishedAt == null && j.Key == key);
                if (running != null) return running;
                job = new LongJob { Id = Guid.NewGuid().ToString("N"), Name = name, Key = key, StartedAt = DateTime.UtcNow };
                _jobs[job.Id] = job;
            }
            // niente contesto della richiesta dietro al lavoro: fra poco quella non c'è più
            using (ExecutionContext.SuppressFlow())
                _ = Task.Run(() => RunAsync(job, () => work(_stopping)));
            return job;
        }

        /// <summary>
        /// Esegue il lavoro dentro la sua richiesta, ma ne tiene l'esito sotto un numero scelto da chi chiede: se la risposta
        /// va persa, la finestra sa se il lavoro è arrivato e com'è finito (il commit). Una seconda richiesta con lo stesso
        /// numero non lo rifà: aspetta il primo e ne dà l'esito. La manda Chromium da solo quando la connessione cade.
        /// </summary>
        public async Task<IActionResult> TrackAsync(string id, string name, Func<Task<IActionResult>> work)
        {
            LongJob job; var first = false;
            lock (_lock)
            {
                Forget();
                if (!_jobs.TryGetValue(id, out job))
                {
                    job = _jobs[id] = new LongJob { Id = id, Name = name, Key = id, StartedAt = DateTime.UtcNow };
                    job.Ended = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                    first = true;
                }
            }
            if (first) await RunAsync(job, work);
            else
            {
                _logger.LogInformation("[Lavori] {Name}: richiesta arrivata due volte, vale la prima", name);
                await job.Ended.Task;
            }
            return new ObjectResult(job.Result) { StatusCode = job.Status };
        }

        private async Task RunAsync(LongJob job, Func<Task<IActionResult>> work)
        {
            int status; object result;
            try
            {
                var answer = await work();
                (status, result) = answer switch
                {
                    ObjectResult o => (o.StatusCode ?? 200, o.Value),
                    StatusCodeResult s => (s.StatusCode, (object)null),
                    _ => throw new InvalidOperationException($"{job.Name}: unexpected answer {answer?.GetType().Name ?? "null"}"),
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[Lavori] {Name}: interrotto da un errore", job.Name);
                (status, result) = (500, new { error = ex.Message });
            }
            lock (_lock) { job.Status = status; job.Result = result; job.FinishedAt = DateTime.UtcNow; }
            job.Ended?.TrySetResult();
        }

        private void Forget()
        {
            var limit = DateTime.UtcNow - Kept;
            foreach (var id in _jobs.Values.Where(j => j.FinishedAt < limit).Select(j => j.Id).ToList()) _jobs.Remove(id);
        }
    }
}
