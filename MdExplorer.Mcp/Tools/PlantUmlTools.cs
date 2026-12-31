using System.ComponentModel;
using System.Text.Json;
using ModelContextProtocol.Server;

namespace MdExplorer.Mcp;

/// <summary>
/// Gruppo <c>plantuml</c>: la verifica di un diagramma prima di scriverlo in un documento (~268 token), e quella del processo
/// che un diagramma di stato descrive (skill mde-verifica-specifica-lean).
/// </summary>
[McpServerToolType]
public sealed class PlantUmlTools : McpToolsBase
{
    public PlantUmlTools(IHttpClientFactory httpClientFactory) : base(httpClientFactory) { }

    [McpServerTool, Description(
        "Check a PlantUML diagram BEFORE writing it into a document, and get back what to fix. " +
        "Call this every time you produce or edit a PlantUML diagram: it is cheap, it does not render anything, " +
        "and it catches mistakes you cannot see otherwise. " +
        "It reports three kinds of finding. 'error' means the diagram will NOT be displayed at all — fix it and check again. " +
        "'warning' means it will be displayed but wrong inside MdExplorer, typically a colour that vanishes in dark theme. " +
        "'hint' is style only, and is reported just when there are no errors. " +
        "Each finding carries the line, the line itself, what it means and ONE concrete fix: apply the fix, then call this again. " +
        "If the answer contains 'toolUnavailable', the diagram was NOT judged — something is missing on the machine, " +
        "so do NOT change your diagram: report what is missing to the user.")]
    public async Task<string> CheckPlantuml(
        [Description("The diagram source, from @startuml to @enduml, without the markdown fence.")] string source)
    {
        var client = _httpClientFactory.CreateClient("MdExplorer");

        try
        {
            var payload = new StringContent(
                JsonSerializer.Serialize(new { source }),
                System.Text.Encoding.UTF8,
                "application/json");

            var response = await client.PostAsync("/api/Plantuml/Check", payload);

            if (!response.IsSuccessStatusCode)
            {
                return $"Error: MdExplorer API returned {response.StatusCode}. The diagram was NOT checked — do not change it because of this.";
            }

            return await response.Content.ReadAsStringAsync();
        }
        catch (HttpRequestException ex)
        {
            return $"Error connecting to MdExplorer: {ex.Message}. The diagram was NOT checked — do not change it because of this.";
        }
    }

    [McpServerTool, Description(
        "Prove with Lean a verification document (<name>.verifica.md: a state diagram plus ```lean-regola blocks, see the " +
        "mde-verifica-specifica-lean skill). Returns, for each diagram, whether the process can get stuck, the outcome of each rule " +
        "('true', 'violated' with a concrete case, 'empty', 'assumption', 'not verified') and the Lean that was run. " +
        "'verified': false means NOTHING was proven: say why, never say the process is fine. Any error answer means the same.")]
    public Task<string> VerifySpecification(
        [Description("The project's folder (absolute path).")] string projectPath,
        [Description("The verification document, from the project's root.")] string path)
        => Post("report", new { projectPath, path }, "NOTHING was verified.");

    [McpServerTool, Description(
        "Note that the Lean returned by VerifySpecification does not say what the diagram draws. MdExplorer stores it without names, " +
        "to correct its translator. Use it only for a difference you can point at, never for a violated rule.")]
    public Task<string> ReportTranslationDoubt(
        [Description("The project's folder (absolute path).")] string projectPath,
        [Description("The verification document, from the project's root.")] string path,
        [Description("The number of the diagram, as in the answer of VerifySpecification.")] int diagram,
        [Description("The line of the arrow or state, in the file that holds the diagram.")] int line,
        [Description("What differs: arrow, condition, otherwise, person, event, composite, start-end.")] string kind)
        => Post("doubt", new { projectPath, path, diagram, line, kind }, "The doubt was NOT noted.");

    private async Task<string> Post(string action, object body, string otherwise)
    {
        try
        {
            var client = _httpClientFactory.CreateClient("MdExplorer");
            client.Timeout = TimeSpan.FromMinutes(3);   // PlantUML e fino a 30 secondi di Lean, per ogni diagramma del documento
            var response = await client.PostAsync("/api/process-verification/" + action,
                new StringContent(JsonSerializer.Serialize(body), System.Text.Encoding.UTF8, "application/json"));
            var text = await response.Content.ReadAsStringAsync();
            return response.IsSuccessStatusCode ? text : $"Error ({(int)response.StatusCode}): {text} {otherwise}";
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException) { return $"Error connecting to MdExplorer: {ex.Message}. {otherwise}"; }
    }
}
