using System;

namespace MdExplorer.Features.Services.CodeGraph
{
    /// <summary>
    /// I tempi massimi delle domande al grafo del codice, in un punto solo (02/12/2026, utente: erano sei costanti in quattro file).
    /// Ogni domanda dichiara la sua categoria. Sono fissi nel codice e non impostabili: un tempo che scade è quasi sempre una
    /// domanda fatta male, e la cura è la domanda (valori esatti, blocchi), non un limite alzato a mano.
    /// Chi chiama da MarkAgent resta comunque dentro il suo tempo complessivo (<see cref="CodeQueryBudget"/>).
    /// </summary>
    public static class CodeGraphTimeouts
    {
        /// <summary>Una domanda puntuale: oltre, il grafo è troppo grande per la domanda così com'è.</summary>
        public static readonly TimeSpan Short = TimeSpan.FromSeconds(15);

        /// <summary>
        /// Una domanda larga che qualcuno aspetta guardando una pagina o una risposta: la mappa (somma frecce, mostra «Leggo…»)
        /// e code_sparql. Con i 15 secondi un blocco di file molto collegati poteva non starci (02/12/2026).
        /// </summary>
        public static readonly TimeSpan Broad = TimeSpan.FromSeconds(60);

        /// <summary>
        /// Una lettura su tutto il grafo che non si può restringere, o di manutenzione dentro un caricamento: tutti gli archi
        /// della navigazione, i conteggi della panoramica e del rapporto (17/11/2026, dal cliente: «report non scritto» su oltre
        /// 2.000 script), il ricollegamento dell'SQL e i nodi esterni senza frecce (02/12/2026), le triple di tutto il database.
        /// </summary>
        public static readonly TimeSpan WholeGraph = TimeSpan.FromMinutes(3);

        /// <summary>
        /// Una scrittura. È una transazione di TDB2 e può portare un lotto intero di script: con i 15 secondi un progetto di
        /// oltre 2.000 script grossi non si caricava mai (17/11/2026, dal cliente): MdExplorer smetteva di aspettare, Fuseki
        /// continuava a scrivere e il tentativo dopo lo trovava occupato.
        /// </summary>
        public static readonly TimeSpan Write = TimeSpan.FromMinutes(10);

        /// <summary>
        /// Via i grafi di un progetto intero: una transazione sola su decine di milioni di triple. Misurato l'11/12/2026 su
        /// un grafo di 3 milioni: 54 secondi (a lotti da 200.000 erano 178 secondi e cinque volte lo spazio su disco); dal
        /// cliente il grafo da togliere ne aveva 39 milioni, e i 10 minuti di <see cref="Write"/> non sarebbero bastati.
        /// </summary>
        public static readonly TimeSpan RemoveProject = TimeSpan.FromHours(3);
    }
}
