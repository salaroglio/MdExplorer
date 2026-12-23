using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MdExplorer.Middleware;
using MdExplorer.Services.LongJobs;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MdExplorer.IntegrationTests
{
    /// <summary>Un lavoro lungo non dipende dalla richiesta che lo ha chiesto, e il suo esito si può richiedere (23/12/2026).</summary>
    [TestClass]
    public class LongJobRegistry_Should
    {
        private sealed class Lifetime : IHostApplicationLifetime
        {
            public CancellationTokenSource Stop = new();
            public CancellationToken ApplicationStarted => default;
            public CancellationToken ApplicationStopping => Stop.Token;
            public CancellationToken ApplicationStopped => default;
            public void StopApplication() => Stop.Cancel();
        }

        private readonly Lifetime _lifetime = new();
        private LongJobRegistry Registry() => new(NullLogger<LongJobRegistry>.Instance, _lifetime);

        private static async Task WaitFor(Func<bool> done)
        {
            for (var i = 0; i < 200 && !done(); i++) await Task.Delay(25);
            Assert.IsTrue(done());
        }

        [TestMethod]
        public async Task Answer_At_Once_And_Keep_The_Outcome()
        {
            var jobs = Registry(); var gate = new TaskCompletionSource();
            var job = jobs.Start("k", "analyze", async _ => { await gate.Task; return new OkObjectResult("fatto"); });
            Assert.IsNull(jobs.Find(job.Id).FinishedAt);
            gate.SetResult();
            await WaitFor(() => jobs.Find(job.Id).FinishedAt != null);
            Assert.AreEqual(200, job.Status);
            Assert.AreEqual("fatto", job.Result);
        }

        [TestMethod]
        public async Task Join_The_Same_Work_While_It_Runs_And_Repeat_It_Once_Finished()
        {
            var jobs = Registry(); var gate = new TaskCompletionSource(); var runs = 0;
            async Task<IActionResult> Work(CancellationToken _) { Interlocked.Increment(ref runs); await gate.Task; return new OkResult(); }
            var first = jobs.Start("k", "analyze", Work);
            Assert.AreSame(first, jobs.Start("k", "analyze", Work));
            Assert.AreNotSame(first, jobs.Start("altra cartella", "analyze", Work));
            gate.SetResult();
            await WaitFor(() => first.FinishedAt != null);
            Assert.AreNotSame(first, jobs.Start("k", "analyze", Work));
            await WaitFor(() => runs == 3);
        }

        [TestMethod]
        public async Task Report_An_Error_As_The_Request_Would_Have()
        {
            var jobs = Registry();
            var refused = jobs.Start("a", "analyze", _ => Task.FromResult<IActionResult>(new BadRequestObjectResult("no")));
            var broken = jobs.Start("b", "analyze", _ => throw new InvalidOperationException("rotto"));
            await WaitFor(() => refused.FinishedAt != null && broken.FinishedAt != null);
            Assert.AreEqual(400, refused.Status);
            Assert.AreEqual(500, broken.Status);
            StringAssert.Contains(broken.Result.ToString(), "rotto");
        }

        [TestMethod]
        public async Task Stop_The_Work_Only_When_The_Service_Stops()
        {
            var jobs = Registry(); var cancelled = false;
            jobs.Start("k", "analyze", async ct => { try { await Task.Delay(Timeout.Infinite, ct); } catch (OperationCanceledException) { cancelled = true; } return new OkResult(); });
            await Task.Delay(100);
            Assert.IsFalse(cancelled);
            _lifetime.StopApplication();
            await WaitFor(() => cancelled);
        }

        [TestMethod]
        public async Task Tell_How_A_Commit_Ended_When_Its_Answer_Was_Lost()
        {
            var jobs = Registry(); var gate = new TaskCompletionSource();
            Assert.IsNull(jobs.Find("mai arrivato"));
            var request = jobs.TrackAsync("c1", "commit", async () => { await gate.Task; return new BadRequestObjectResult("conflitto"); });
            Assert.IsNull(jobs.Find("c1").FinishedAt);
            gate.SetResult();
            Assert.AreEqual(400, ((ObjectResult)await request).StatusCode);
            Assert.AreEqual("conflitto", jobs.Find("c1").Result);
        }

        [TestMethod]
        public async Task Do_The_Work_Once_When_The_Browser_Sends_It_Twice()
        {
            var jobs = Registry(); var gate = new TaskCompletionSource(); var runs = 0;
            async Task<IActionResult> Commit() { runs++; await gate.Task; return new OkObjectResult("abc123"); }
            var first = jobs.TrackAsync("c1", "commit", Commit);
            var again = jobs.TrackAsync("c1", "commit", Commit);
            Assert.IsFalse(again.IsCompleted);
            gate.SetResult();
            Assert.AreEqual("abc123", ((ObjectResult)await first).Value);
            Assert.AreEqual("abc123", ((ObjectResult)await again).Value);
            Assert.AreEqual("abc123", ((ObjectResult)await jobs.TrackAsync("c1", "commit", Commit)).Value);
            Assert.AreEqual(1, runs);
        }

        private sealed class Lines : ILogger<SlowRequestLogMiddleware>
        {
            public readonly List<string> All = new();
            public IDisposable BeginScope<T>(T s) => null;
            public bool IsEnabled(LogLevel l) => true;
            public void Log<T>(LogLevel l, EventId e, T s, Exception x, Func<T, Exception, string> f) { lock (All) All.Add(f(s, x)); }
        }

        [TestMethod]
        public async Task Name_A_Slow_Request_While_It_Is_Still_Running()
        {
            var log = new Lines(); var gate = new TaskCompletionSource();
            var context = new DefaultHttpContext(); context.Request.Method = "POST"; context.Request.Path = "/api/prova"; context.Request.QueryString = new QueryString("?segreto=1");
            var running = new SlowRequestLogMiddleware(_ => gate.Task, log, TimeSpan.FromMilliseconds(50)).InvokeAsync(context);
            await WaitFor(() => { lock (log.All) return log.All.Any(l => l.Contains("/api/prova") && l.Contains("ancora in corso")); });
            gate.SetResult(); await running;
            Assert.IsTrue(log.All.Any(l => l.Contains("finita dopo")));
            Assert.IsFalse(log.All.Any(l => l.Contains("segreto")));

            var quick = new Lines();
            await new SlowRequestLogMiddleware(_ => Task.CompletedTask, quick, TimeSpan.FromSeconds(5)).InvokeAsync(context);
            Assert.AreEqual(0, quick.All.Count);
        }
    }
}
