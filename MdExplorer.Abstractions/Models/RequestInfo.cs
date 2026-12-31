using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace MdExplorer.Abstractions.Models
{
    /// <summary>
    /// Informazioni che vanno a zonzo tra la sezione web
    /// e la library Features per i Commands
    /// </summary>
    public class RequestInfo
    {        
        public string AbsolutePathFile { get; set; }
        public string RelativePathFile { get; set; }
        public string CurrentQueryRequest { get; set; }
        public string CurrentRoot { get; set; }
        public int Recursionlevel { get; set; }
        public string RootQueryRequest { get; set; }
        public string ConnectionId {  get; set; }
        public string BaseUrl { get; set; }

        /// <summary>
        /// Render read-only (Fase 7h — review-view worktree): i comandi NON devono scrivere su
        /// disco (cache <c>.md/</c>) né cambiare la cwd di processo, perché la root è il worktree
        /// di un agente (una scrittura verrebbe poi committata dal deliverable, e la cwd
        /// resterebbe fuori dal progetto aperto).
        /// </summary>
        public bool ReadOnly { get; set; }

        /// <summary>
        /// With <see cref="ReadOnly"/>: a PlantUML diagram that is not in the cache yet is drawn and cached anyway
        /// (nothing else is written). The view of the changes needs it: the old version of a diagram is never in the cache.
        /// </summary>
        public bool GenerateMissingDiagrams { get; set; }

        /// <summary>
        /// Render of a slide deck: only the commands whose output works in a reveal.js page run
        /// (<c>ICommand.WorksInSlides</c>). The others write HTML that lives on the document view's
        /// scripts (toolbars, date pickers, runnable code…), which the slide page does not load.
        /// </summary>
        public bool SlideDeck { get; set; }

        /// <summary>
        /// Render for the static HTML export (always with <see cref="ReadOnly"/>): the page will be a file in a
        /// zip, opened without MdExplorer. A command that turns a link into a call to the service or to the
        /// desktop (open in the application) leaves it a plain link: the export copies the file it points to.
        /// </summary>
        public bool StaticExport { get; set; }

        /// <summary>
        /// The files this render read besides the document itself (full paths): the include commands add what they
        /// read (<c>text()</c>, <c>html()</c>, <c>plantuml(@…)</c>). Whoever renders a document on screen hands them
        /// to <c>IncludedFilesRegistry</c>, so that a change to one of them draws the document again.
        /// </summary>
        public HashSet<string> IncludedFiles { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// The verification document read from the markdown (<c>FromLeanRuleToVerification</c>), kept for the step on the
        /// HTML: by then the diagrams have already become images.
        /// </summary>
        public object Verification { get; set; }

    }
}
