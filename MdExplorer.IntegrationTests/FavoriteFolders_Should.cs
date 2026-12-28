using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http.Json;
using System.Threading.Tasks;
using MdExplorer.IntegrationTests.Infrastructure;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MdExplorer.IntegrationTests
{
    /// <summary>Le cartelle preferite della finestra di scelta: una volta sola, in ordine, e restano anche se il disco non risponde.</summary>
    [TestClass]
    public class FavoriteFolders_Should
    {
        private record Row(string Path, string Name, string Parent, bool Reachable);

        [TestMethod]
        public async Task Be_added_once_kept_when_missing_and_removed()
        {
            using var ctx = new AgentCityContext();
            var (_, root) = ctx.SeedProject("favorites");
            using var client = ctx.Factory.CreateClient();
            var a = Directory.CreateDirectory(Path.Combine(root, "gare", "allegati")).FullName;
            var b = Directory.CreateDirectory(Path.Combine(root, "verbali", "allegati")).FullName;

            async Task<Row[]> Post(string verb, string path)
            {
                var r = await client.PostAsJsonAsync("/api/favorite-folders/" + verb, new { path });
                r.EnsureSuccessStatusCode();
                return await r.Content.ReadFromJsonAsync<Row[]>();
            }

            await Post("add", b);
            await Post("add", a + Path.DirectorySeparatorChar);
            var twice = await Post("add", a);
            CollectionAssert.AreEqual(new[] { b, a }, twice.Select(f => f.Path).ToArray());
            CollectionAssert.AreEqual(new[] { "verbali", "gare" }, twice.Select(f => f.Parent).ToArray());

            Directory.Delete(b);
            var kept = await client.GetFromJsonAsync<Row[]>("/api/favorite-folders");
            CollectionAssert.AreEqual(new[] { false, true }, kept.Select(f => f.Reachable).ToArray());

            CollectionAssert.AreEqual(new[] { a }, (await Post("remove", b)).Select(f => f.Path).ToArray());

            foreach (var wrong in new[] { "relativa", Path.Combine(root, "non-esiste"), "" })
                Assert.AreEqual(HttpStatusCode.BadRequest,
                    (await client.PostAsJsonAsync("/api/favorite-folders/add", new { path = wrong })).StatusCode, wrong);
        }
    }
}
