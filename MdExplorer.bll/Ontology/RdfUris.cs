using VDS.RDF;

namespace MdExplorer.Features.Ontology
{
    /// <summary>
    /// dotNetRDF conserva per tutta la vita del processo ogni indirizzo che legge. I grafi del codice hanno un indirizzo per
    /// simbolo e per arco: rileggerli a ogni ricalcolo faceva crescere la memoria senza mai restituirla (oltre 10 GB da un
    /// utente, 23/12/2026). Chi legge RDF chiama <see cref="DoNotKeep"/> prima: gli indirizzi vivono quanto il loro grafo.
    /// </summary>
    public static class RdfUris
    {
        public static void DoNotKeep()
        {
            if (UriFactory.Root.InternUris) UriFactory.Root.InternUris = false;
        }
    }
}
