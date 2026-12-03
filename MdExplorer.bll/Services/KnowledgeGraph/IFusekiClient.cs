using MdExplorer.Features.Services;
using System;
using System.Threading.Tasks;

namespace MdExplorer.Features.Services.KnowledgeGraph
{
    public class FusekiTestResult
    {
        public bool Success { get; set; }
        public bool ServerReachable { get; set; }
        public bool DatasetExists { get; set; }
        public long LatencyMs { get; set; }
        public string Error { get; set; }
    }

    public interface IFusekiClient
    {
        /// <summary>Verifica che il server risponda e che il dataset esista.</summary>
        Task<FusekiTestResult> TestAsync(string baseUri, string dataset, string username, string passwordPlain);

        /// <summary>Sanitizza un nome di progetto MDE per renderlo URL-safe come dataset Fuseki.
        /// Replace spazi/caratteri speciali con `_`, mantiene solo [A-Za-z0-9_-].</summary>
        string SanitizeDatasetName(string projectName);

        /// <summary>Crea il dataset sul server Fuseki (admin API: POST /$/datasets?dbName=...&dbType=tdb2).
        /// Idempotent: se il dataset esiste già, ritorna true senza errori.</summary>
        Task<bool> EnsureDatasetAsync(string baseUri, string dataset, string username, string passwordPlain);

        // ---- Path SPARQL (Fase 5a, §11): il Service legge e scrive triple. Fail-loud:
        // una risposta non-2xx solleva FusekiRequestException, mai un esito "quasi giusto". ----

        /// <summary>SELECT/ASK su <c>POST /{ds}/query</c>; ritorna i result JSON standard
        /// (application/sparql-results+json) grezzi — il parsing è del chiamante.</summary>
        Task<string> QueryAsync(string baseUri, string dataset, string sparql, string username, string passwordPlain);

        /// <summary>
        /// Come <see cref="QueryAsync(string, string, string, string, string)"/>, senza credenziali (il Fuseki di MdExplorer), con un
        /// tetto di tempo: Fuseki interrompe la query (parametro <c>timeout</c>) e la richiesta non aspetta oltre.
        /// </summary>
        /// <param name="accept">Il formato del risultato; null = JSON. «text/tab-separated-values» per le letture grandi (<see cref="MdExplorer.Features.Services.CodeGraph.SparqlTsv"/>).</param>
        Task<string> QueryAsync(string baseUri, string dataset, string sparql, System.TimeSpan timeout, System.Threading.CancellationToken ct, string accept = null);

        /// <summary>SPARQL Update (INSERT/DELETE) su <c>POST /{ds}/update</c>.</summary>
        Task UpdateAsync(string baseUri, string dataset, string sparqlUpdate, string username, string passwordPlain);

        /// <summary>
        /// Come <see cref="UpdateAsync(string, string, string, string, string)"/>, senza credenziali (il Fuseki di MdExplorer), con
        /// il tempo deciso da chi scrive: un lotto di script è una transazione sola e su un grafo grande non sta nei 15 secondi
        /// delle richieste brevi. L'annullamento ferma l'attesa, non la transazione già partita in Fuseki.
        /// </summary>
        Task UpdateAsync(string baseUri, string dataset, string sparqlUpdate, System.TimeSpan timeout, System.Threading.CancellationToken ct);

        /// <summary>Carica Turtle in un named graph via Graph Store Protocol
        /// (<c>POST /{ds}/data?graph=...</c>): append idempotente di triple.</summary>
        Task LoadGraphAsync(string baseUri, string dataset, string graphUri, string turtle, string username, string passwordPlain);
    }

    /// <summary>Richiesta SPARQL/GSP rifiutata dal server: status e corpo per diagnosi.</summary>
    public sealed class FusekiRequestException : Exception
    {
        public int StatusCode { get; }
        public string ResponseBody { get; }

        /// <summary>
        /// Fuseki ha finito la memoria Java su questa richiesta (<c>HTTP 500 — Java heap space</c>): il risultato, o ciò che
        /// serve per calcolarlo (valori distinti, gruppi, ordinamenti su tutto il grafo), non sta nella memoria che ha.
        /// Fuseki resta acceso e le richieste più piccole rispondono.
        /// </summary>
        public bool OutOfMemory { get; }

        public FusekiRequestException(string operation, int statusCode, string responseBody)
            : base(IsOutOfMemory(statusCode, responseBody)
                ? UiText.Say(
                    $"Fuseki ha esaurito la memoria Java su questa richiesta ({operation}, HTTP {statusCode} — {Truncate(responseBody)}): ciò che deve tenere in memoria per rispondere è troppo per quella che ha. Restringere la richiesta: a una cartella, a un file o a un simbolo.",
                    $"Fuseki ran out of Java memory on this request ({operation}, HTTP {statusCode} — {Truncate(responseBody)}): what it must keep in memory to answer is too much for what it has. Narrow the request: to a folder, a file or a symbol.")
                : $"Fuseki {operation} fallita: HTTP {statusCode} — {Truncate(responseBody)}")
        {
            StatusCode = statusCode;
            ResponseBody = responseBody;
            OutOfMemory = IsOutOfMemory(statusCode, responseBody);
        }

        /// <summary>Le due forme con cui la JVM lo dice: il messaggio (<c>Java heap space</c>, <c>GC overhead limit exceeded</c>) o il nome dell'errore.</summary>
        public static bool IsOutOfMemory(int statusCode, string text)
            => statusCode == 500 && IsOutOfMemory(text);

        public static bool IsOutOfMemory(string text)
            => text != null && (text.Contains("Java heap space", StringComparison.OrdinalIgnoreCase) || text.Contains("OutOfMemoryError", StringComparison.Ordinal)
                                || text.Contains("GC overhead limit exceeded", StringComparison.OrdinalIgnoreCase));

        private static string Truncate(string s)
            => string.IsNullOrEmpty(s) ? UiText.Say("(nessun corpo)", "(no body)") : (s.Length <= 300 ? s : s.Substring(0, 300) + "…");
    }
}
