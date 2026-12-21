using System.Linq;
using MdExplorer.Abstractions.Models;
using MdExplorer.Features.Yaml.Models;
using MdExplorer.Service.Controllers.MdFiles.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MdExplorer.IntegrationTests
{
    /// <summary>
    /// Il salvataggio delle Impostazioni documento: il servizio ha <c>Nullable annotations</c>, quindi ogni <c>string</c>
    /// conta come obbligatoria per <c>[ApiController]</c>. Un documento con l'autore, la data o il template vuoti è normale:
    /// la richiesta deve passare la validazione e arrivare al controller.
    /// </summary>
    [TestClass]
    public class DocumentSettingsRequest_Should
    {
        [TestMethod]
        public void Pass_validation_when_the_document_has_empty_fields()
        {
            using var provider = new ServiceCollection().AddLogging().AddControllers().Services.BuildServiceProvider();
            var validator = provider.GetRequiredService<IObjectModelValidator>();
            var context = new ActionContext(new DefaultHttpContext { RequestServices = provider }, new RouteData(), new ActionDescriptor());

            var request = new ChangeDocumentSettings
            {
                DocumentDescriptor = new MdExplorerDocumentDescriptor
                {
                    Title = "prova",
                    PlantumlEngine = "rust",
                    WordSection = new WordSection { TemplateSection = new TemplateSection { InheritFromTemplate = "project", TemplateType = "inherits" } },
                },
                MdFile = new FileInfoNode { FullPath = "/tmp/prova.md", Name = "prova.md" },
            };

            validator.Validate(context, validationState: null, prefix: string.Empty, model: request);

            Assert.IsTrue(context.ModelState.IsValid,
                string.Join("; ", context.ModelState.Where(e => e.Value.Errors.Count > 0).Select(e => e.Key)));
        }
    }
}
