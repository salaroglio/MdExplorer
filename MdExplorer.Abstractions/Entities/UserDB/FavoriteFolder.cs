using System;

namespace MdExplorer.Abstractions.Entities.UserDB
{
    /// <summary>
    /// Una cartella segnata con la stella nella finestra di scelta di file e cartelle. È della persona e di questo computer:
    /// vale per tutti i progetti e non va nel repository, perché è un percorso del disco.
    /// </summary>
    public class FavoriteFolder
    {
        public virtual Guid Id { get; set; }
        /// <summary>Il percorso completo, senza separatore finale.</summary>
        public virtual string Path { get; set; }
        public virtual string Name { get; set; }
        /// <summary>L'ordine in cui sono state aggiunte.</summary>
        public virtual int SortOrder { get; set; }
        public virtual DateTime AddedAt { get; set; }
    }
}
