using System;

namespace MdExplorer.Abstractions.Entities.UserDB
{
    /// <summary>
    /// Un lancio senza messaggio (a mano o pianificato) in una copia di lavoro: con che cosa è partito l'agente. Serve a
    /// rieseguirlo nella sua copia con gli stessi valori (28/12/2026). La bozza della finestra di lancio non basta: è una per
    /// agente, e cambia appena la finestra si riusa.
    /// </summary>
    public class AgentLaunch
    {
        public virtual Guid Id { get; set; }
        /// <summary>Il turno, come sulla richiesta di approvazione (<see cref="AgentMergeRequest.RunId"/>).</summary>
        public virtual string RunId { get; set; }
        public virtual string ProjectPath { get; set; }
        public virtual string AgentName { get; set; }
        public virtual string AgentFilePath { get; set; }
        /// <summary>Il prompt lanciato, con i segnaposto; quello già composto per una pianificazione.</summary>
        public virtual string Prompt { get; set; }
        /// <summary>Oggetto JSON: nome del parametro → valore, con i percorsi relativi al progetto.</summary>
        public virtual string ParameterValuesJson { get; set; }
        /// <summary>
        /// Il prompt che la scheda aveva NELLA COPIA quando l'agente è partito (null = nessuno): dice se poi è stato ritoccato lì.
        /// </summary>
        public virtual string CopyPrompt { get; set; }
        /// <summary>Il motore e il modello scelti nella finestra; null = quelli della scheda, poi del progetto.</summary>
        public virtual string Engine { get; set; }
        public virtual string Model { get; set; }
        public virtual DateTime StartedAt { get; set; }
    }
}
