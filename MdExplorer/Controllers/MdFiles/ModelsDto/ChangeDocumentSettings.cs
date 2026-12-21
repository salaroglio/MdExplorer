using MdExplorer.Abstractions.Models;
using MdExplorer.Features.Yaml.Models;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using System;
using System.Collections.Generic;
using System.Text;

namespace MdExplorer.Service.Controllers.MdFiles.Models
{
    /// <summary>
    /// Il corpo del salvataggio delle Impostazioni documento. Autore, data, email, template e i campi del nodo dell'albero
    /// possono essere vuoti: con <c>Nullable annotations</c> <c>[ApiController]</c> li tratterebbe come obbligatori e
    /// rifiuterebbe la richiesta con un 400, quindi qui la validazione automatica non si fa.
    /// </summary>
    public class ChangeDocumentSettings
    {
        [ValidateNever]
        public MdExplorerDocumentDescriptor DocumentDescriptor { get; set; }
        [ValidateNever]
        public FileInfoNode MdFile { get; set; }
    }
}
