using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace MdExplorer.Middleware
{
    /// <summary>
    /// Una riga nel log per ogni richiesta che dura troppo (23/12/2026): una MENTRE è ancora in corso, perché una richiesta
    /// bloccata non arriva mai alla fine, e una quando finisce o quando la finestra non c'è più ad aspettarla. Solo il
    /// percorso, senza i parametri.
    /// </summary>
    public sealed class SlowRequestLogMiddleware
    {
        public static readonly TimeSpan DefaultThreshold = TimeSpan.FromSeconds(20);

        private readonly RequestDelegate _next;
        private readonly ILogger<SlowRequestLogMiddleware> _logger;
        private readonly TimeSpan _threshold;

        public SlowRequestLogMiddleware(RequestDelegate next, ILogger<SlowRequestLogMiddleware> logger, TimeSpan? threshold = null)
        {
            _next = next; _logger = logger; _threshold = threshold ?? DefaultThreshold;
        }

        public async Task InvokeAsync(HttpContext context)
        {
            if (!context.Request.Path.StartsWithSegments("/api")) { await _next(context); return; }
            // letti ora: mentre la richiesta corre, il suo contesto non si tocca da un altro thread
            var method = context.Request.Method; var path = context.Request.Path.Value;
            var watch = Stopwatch.StartNew();
            using var timer = new Timer(_ => _logger.LogWarning("[Richieste] {Method} {Path}: ancora in corso dopo {Seconds} s", method, path, (int)watch.Elapsed.TotalSeconds),
                null, _threshold, Timeout.InfiniteTimeSpan);
            try { await _next(context); }
            finally
            {
                if (watch.Elapsed >= _threshold)
                    _logger.LogWarning("[Richieste] {Method} {Path}: finita dopo {Seconds} s{Lost}", method, path, (int)watch.Elapsed.TotalSeconds,
                        context.RequestAborted.IsCancellationRequested ? ", connessione chiusa prima della risposta" : string.Empty);
            }
        }
    }
}
