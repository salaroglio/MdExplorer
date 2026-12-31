using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using MdExplorer.Features.Services;
using MdExplorer.Features.Services.Lean;
using MdExplorer.Services.Verification;
using Microsoft.AspNetCore.Mvc;

namespace MdExplorer.Service.Controllers.Verification
{
    /// <summary>I pulsanti di un documento di verifica (<c>process-verification.js</c>).</summary>
    [ApiController]
    [Route("api/process-verification")]
    public class ProcessVerificationController : ControllerBase
    {
        private readonly ProcessVerificationService _verification;
        public ProcessVerificationController(ProcessVerificationService verification) => _verification = verification;

        public sealed record VerifyRequest(string ProjectPath, string Path);
        public sealed record ConfirmRequest(string ProjectPath, string Path, string Confirmation, bool Confirmed);

        [HttpPost("verify")]
        public Task<IActionResult> Verify([FromBody] VerifyRequest request, CancellationToken ct) => Answer(request.ProjectPath, request.Path, async path =>
        {
            if (_verification.MissingLean() is { } missing)
                return Conflict(new
                {
                    error = missing, missingLean = true,
                    download = UiText.Say($"Scarica Lean ({LeanToolchain.ApproxDownloadMb} MB)", $"Download Lean ({LeanToolchain.ApproxDownloadMb} MB)"),
                    downloading = UiText.Say("Scaricamento di Lean in corso: può durare qualche minuto…", "Downloading Lean: it can take a few minutes…"),
                });
            return Ok(await _verification.VerifyAsync(Path.GetFullPath(request.ProjectPath), path, ct));
        });

        public sealed record DoubtRequest(string ProjectPath, string Path, int Diagram, int Line, string Kind);

        /// <summary>Come «Verifica», ma con tutto quello che serve a MarkAgent per raccontarlo e ricontrollarlo.</summary>
        [HttpPost("report")]
        public Task<IActionResult> Report([FromBody] VerifyRequest request, CancellationToken ct) => Answer(request.ProjectPath, request.Path, async path =>
            _verification.MissingLean() is { } missing
                ? Conflict(new { error = missing + " " + UiText.Say("Si scarica dal documento di verifica, con «Verifica».", "It is downloaded from the verification document, with «Verify».") })
                : Ok(await _verification.ReportAsync(Path.GetFullPath(request.ProjectPath), path, ct)));

        [HttpPost("doubt")]
        public Task<IActionResult> Doubt([FromBody] DoubtRequest request, CancellationToken ct) => Answer(request.ProjectPath, request.Path, async path =>
            await _verification.DoubtAsync(Path.GetFullPath(request.ProjectPath), path, request.Diagram, request.Line, request.Kind, ct) is { } wrong ? BadRequest(new { error = wrong }) : Ok(new { noted = true }));

        [HttpPost("confirm")]
        public Task<IActionResult> Confirm([FromBody] ConfirmRequest request, CancellationToken ct) => Answer(request.ProjectPath, request.Path, async path =>
            await _verification.ConfirmAsync(Path.GetFullPath(request.ProjectPath), path, request.Confirmation, request.Confirmed, ct) is { } page
                ? Ok(page)
                : Conflict(new { error = UiText.Say("La regola è cambiata nel frattempo: ricaricare il documento e rileggerla.", "The rule has changed in the meantime: reload the document and read it again.") }));

        private async Task<IActionResult> Answer(string project, string path, Func<string, Task<IActionResult>> answer)
        {
            if (string.IsNullOrWhiteSpace(project) || string.IsNullOrWhiteSpace(path)) return BadRequest(new { error = "projectPath, path" });
            var root = Path.GetFullPath(project).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            var file = Path.GetFullPath(Path.Combine(root, path));
            if (!file.StartsWith(root, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal) || !file.EndsWith(".md", StringComparison.OrdinalIgnoreCase))
                return BadRequest(new { error = UiText.Say("Il documento non è nel progetto.", "The document is not in the project.") });
            if (!System.IO.File.Exists(file)) return NotFound(new { error = path });
            try { return await answer(file); }
            catch (Exception ex) when (ex is InvalidDataException or InvalidOperationException or IOException or UnauthorizedAccessException) { return Conflict(new { error = ex.Message }); }
        }
    }
}
