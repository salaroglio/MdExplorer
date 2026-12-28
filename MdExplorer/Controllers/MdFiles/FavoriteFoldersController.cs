#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Ad.Tools.Dal.Extensions;
using MdExplorer.Abstractions.DB;
using MdExplorer.Abstractions.Entities.UserDB;
using MdExplorer.Features.Agents;
using MdExplorer.Features.Services;
using Microsoft.AspNetCore.Mvc;

namespace MdExplorer.Service.Controllers.MdFiles
{
    /// <summary>
    /// Le cartelle preferite della finestra di scelta di file e cartelle. Ogni risposta è l'elenco intero, nell'ordine in cui
    /// sono state aggiunte. Una cartella che non risponde (disco di rete, VPN spenta) resta in elenco: può tornare.
    /// </summary>
    [ApiController]
    [Route("api/favorite-folders")]
    public class FavoriteFoldersController : ControllerBase
    {
        /// <summary>Quanto si aspetta un disco di rete prima di dire che la cartella non è raggiungibile.</summary>
        private static readonly TimeSpan ReachTimeout = TimeSpan.FromSeconds(1.5);

        private readonly IUserSettingsDB _session;

        public FavoriteFoldersController(IUserSettingsDB session) => _session = session;

        public record FolderRequest(string? Path);

        public record FavoriteFolderDto(string Path, string Name, string Parent, bool Reachable);

        [HttpGet]
        public async Task<IActionResult> List() => Ok(await ToDtos(InTransaction(Ordered)));

        [HttpPost("add")]
        public async Task<IActionResult> Add([FromBody] FolderRequest request)
        {
            var path = Normalize(request.Path);
            if (path == null || !Directory.Exists(path))
                return BadRequest(new { error = UiText.Say($"La cartella «{request.Path}» non c'è.", $"The folder \"{request.Path}\" does not exist.") });

            return Ok(await ToDtos(InTransaction(() =>
            {
                var all = Ordered();
                if (all.Any(f => AgentPathComparer.Equals(f.Path, path))) return all;
                var name = Path.GetFileName(path);
                var added = new FavoriteFolder
                {
                    Path = path,
                    Name = name.Length == 0 ? path : name,
                    SortOrder = all.Count == 0 ? 1 : all.Max(f => f.SortOrder) + 1,
                    AddedAt = DateTime.UtcNow,
                };
                _session.GetDal<FavoriteFolder>().Save(added);
                all.Add(added);
                return all;
            })));
        }

        [HttpPost("remove")]
        public async Task<IActionResult> Remove([FromBody] FolderRequest request)
        {
            // Senza guardare il disco: si toglie anche una cartella che non c'è più.
            var path = Normalize(request.Path) ?? request.Path;
            return Ok(await ToDtos(InTransaction(() =>
            {
                var all = Ordered();
                var dal = _session.GetDal<FavoriteFolder>();
                foreach (var f in all.Where(f => AgentPathComparer.Equals(f.Path, path)).ToList())
                {
                    dal.Delete(f);
                    all.Remove(f);
                }
                return all;
            })));
        }

        /// <summary>Il percorso completo senza separatore finale; null se non è un percorso completo.</summary>
        private static string? Normalize(string? path)
            => string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path)
                ? null
                : Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));

        private List<FavoriteFolder> Ordered()
            => _session.GetDal<FavoriteFolder>().GetList().ToList().OrderBy(f => f.SortOrder).ToList();

        private List<FavoriteFolder> InTransaction(Func<List<FavoriteFolder>> work)
        {
            _session.BeginTransaction();
            try
            {
                var result = work();
                _session.Commit();
                return result;
            }
            catch
            {
                _session.Rollback();
                throw;
            }
        }

        private static async Task<FavoriteFolderDto[]> ToDtos(List<FavoriteFolder> folders)
            => await Task.WhenAll(folders.Select(f => (f.Path, f.Name)).Select(async f =>
            {
                var exists = Task.Run(() => Directory.Exists(f.Path));
                var reachable = await Task.WhenAny(exists, Task.Delay(ReachTimeout)) == exists && await exists;
                return new FavoriteFolderDto(f.Path, f.Name, Path.GetFileName(Path.GetDirectoryName(f.Path) ?? "") ?? "", reachable);
            }));
    }
}
