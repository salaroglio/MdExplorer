using System;
using System.Threading.Tasks;
using MdExplorer.Features.Services;
using MdExplorer.Hubs;
using MdExplorer.Services.Git;
using Microsoft.AspNetCore.SignalR;

namespace MdExplorer.Services.CodeGraph
{
    /// <summary>
    /// L'avviso alla finestra del progetto quando un allineamento partito da solo ha confrontato TUTTI i file del grafo
    /// (10/12/2026): succede una volta (punto di git mai ricordato, schema cambiato, punto non più nel repository), poi guida
    /// git. Dice che cosa ha fatto MDE e l'esito, non il motivo: quello sta nel log. Nei progetti dove git non può mai
    /// guidare il confronto completo è il modo normale: lì niente avviso, solo il log.
    /// </summary>
    public static class CodeGraphAlignmentNotice
    {
        public static async Task SendAsync(IHubContext<MonitorMDHub> hub, string projectPath, CodeGitAlignment alignment)
        {
            if (hub == null || alignment == null || !alignment.Complete || alignment.Block == CodeGitAlignmentBlock.GitCannotAnswer) return;
            var load = alignment.Load;
            if (load == null || load.ScriptsFolderMissing) return;
            var text = UiText.Say(
                $"MDE ha confrontato tutti i file del grafo del codice con il database del grafo: {load.Loaded} caricati, {load.Removed} rimossi, {load.Failed} falliti.",
                $"MDE compared all the code-graph files with the graph database: {load.Loaded} loaded, {load.Removed} removed, {load.Failed} failed.");
            try
            {
                await hub.Clients.All.SendAsync(MdeAutoCommit.NoticeEvent, new
                {
                    repositoryRoot = projectPath, files = Array.Empty<string>(), committed = false, pushed = false, pending = "None", notices = new[] { text },
                });
            }
            catch (Exception) { /* l'avviso è un di più: il log dell'allineamento dice già tutto */ }
        }
    }
}
