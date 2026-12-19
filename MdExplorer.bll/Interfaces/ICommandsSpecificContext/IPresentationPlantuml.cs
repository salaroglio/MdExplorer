using MdExplorer.Abstractions.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace MdExplorer.Features.Interfaces.ICommandsSpecificContext
{
    public interface IPresentationPlantuml
    {
        string GetPng(string markdown, string hashFile, int step, RequestInfo requestInfo);
        (string,int) GetPresentationSvg(string markdown, string hashFile, int step, RequestInfo requestInfo);
        /// <summary>
        /// Il diagramma di un documento <c>rust</c> disegnato con Java, per «Disegna con Java»: il nome del file in
        /// <c>.md/</c>, oppure null se il documento non ha quel diagramma.
        /// </summary>
        string GetJavaSvg(string markdown, string hashFile, RequestInfo requestInfo);
    }
}
