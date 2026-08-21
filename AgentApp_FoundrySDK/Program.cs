using Microsoft.Extensions.Configuration;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.Agents;
using Microsoft.SemanticKernel.Agents.AzureAI;
using Azure.AI.Agents.Persistent;
using Azure.Identity;

using AgentApp.Foundry.Plugins;
using AgentApp.Foundry.Services;

// ─────────────────────────────────────────────────────────────────────────────
// Configuration
// ─────────────────────────────────────────────────────────────────────────────

IConfiguration configuration = new ConfigurationBuilder()
    .AddJsonFile("appsettings.json", optional: false, reloadOnChange: false)
    .AddEnvironmentVariables()
    .Build();

// The Foundry Agent SDK connects to a PROJECT endpoint, not the bare Azure OpenAI
// endpoint. Format: https://<resource>.services.ai.azure.com/api/projects/<project>
string foundryProjectEndpoint =
    configuration["AzureAIFoundry:ProjectEndpoint"]
    ?? throw new InvalidOperationException(
        "AzureAIFoundry:ProjectEndpoint is missing. Format: " +
        "https://<resource>.services.ai.azure.com/api/projects/<project>");

string modelDeployment =
    configuration["AzureAIFoundry:ModelDeployment"]
    ?? throw new InvalidOperationException("AzureAIFoundry:ModelDeployment is missing");

// These are reused for the RAG backend (same as the SK version)
string aoaiEndpoint =
    configuration["AzureOpenAI:Endpoint"]
    ?? throw new InvalidOperationException("AzureOpenAI:Endpoint is missing");

string chatDeployment =
    configuration["AzureOpenAI:ChatDeployment"]
    ?? throw new InvalidOperationException("AzureOpenAI:ChatDeployment is missing");

string embeddingDeployment =
    configuration["AzureOpenAI:EmbeddingDeployment"]
    ?? throw new InvalidOperationException("AzureOpenAI:EmbeddingDeployment is missing");

string searchEndpoint =
    configuration["AzureSearch:Endpoint"]
    ?? throw new InvalidOperationException("AzureSearch:Endpoint is missing");

string indexName =
    configuration["AzureSearch:IndexName"]
    ?? throw new InvalidOperationException("AzureSearch:IndexName is missing");

// ─────────────────────────────────────────────────────────────────────────────
// Banner
// ─────────────────────────────────────────────────────────────────────────────

Console.WriteLine("╔══════════════════════════════════════════════╗");
Console.WriteLine("║  Narsimha Tech HR Agent · Foundry SDK variant ║");
Console.WriteLine("╚══════════════════════════════════════════════╝");
Console.WriteLine($"  SDK           : Azure AI Foundry Agent SDK (Azure.AI.Agents.Persistent)");
Console.WriteLine($"  Orchestration : Semantic Kernel AzureAIAgent");
Console.WriteLine($"  Model         : {modelDeployment}");
Console.WriteLine($"  RAG index     : {indexName}");
Console.WriteLine($"  Auth          : Entra ID — DefaultAzureCredential");
Console.WriteLine();

// ─────────────────────────────────────────────────────────────────────────────
// Build the kernel with the same two plugins as the SK version
// ─────────────────────────────────────────────────────────────────────────────
//
// The plugins (SearchPlugin, TicketPlugin) are reused UNCHANGED. The difference
// in this variant is HOW the agent is hosted: instead of a manual chat loop, we
// create a server-side PersistentAgent in the Foundry project, then wrap it as a
// Semantic Kernel AzureAIAgent. State (the thread) lives in Azure, not in memory.

var embeddingService = new EmbeddingService(aoaiEndpoint, embeddingDeployment);
var ragService       = new RagService(
    embeddingService, searchEndpoint, indexName, aoaiEndpoint, chatDeployment);

var kernel = Kernel.CreateBuilder().Build();
kernel.Plugins.AddFromObject(new SearchPlugin(ragService), "Search");
kernel.Plugins.AddFromObject(new TicketPlugin(),           "Tickets");

// ─────────────────────────────────────────────────────────────────────────────
// Create the Foundry Agent Service client and a server-side agent
// ─────────────────────────────────────────────────────────────────────────────

const string AgentInstructions = """
    You are the Narsimha Tech HR assistant agent.
    Capabilities:
      1. Search company policy documents to answer questions (with citations).
      2. Create HR tickets when an employee needs to formally request or escalate something.
    Guidance:
    - For policy questions, search the documents first and cite sources.
    - For actions (special leave, reporting issues, escalating disputes), create an HR ticket.
    - You may both answer a question AND create a ticket in the same turn.
    - Be concise and professional.
    """;

Console.WriteLine("  Connecting to Foundry Agent Service ...");

// CreateAgentsClient is the Foundry Agent SDK entry point (keyless via Entra ID).
PersistentAgentsClient agentsClient =
    AzureAIAgent.CreateAgentsClient(foundryProjectEndpoint, new DefaultAzureCredential());

// Create a server-side persistent agent resource in the Foundry project.
PersistentAgent agentDefinition = await agentsClient.Administration.CreateAgentAsync(
    model:        modelDeployment,
    name:         "narsimha-hr-agent",
    instructions: AgentInstructions);

// Wrap the server-side agent as a Semantic Kernel AzureAIAgent, attaching the
// kernel so the agent can call our SearchPlugin and TicketPlugin functions.
AzureAIAgent agent = new(agentDefinition, agentsClient)
{
    Kernel = kernel
};

// A thread holds the conversation state — managed by Azure, not in local memory.
AzureAIAgentThread thread = new(agentsClient);

Console.WriteLine($"  Agent created: {agentDefinition.Id}");
Console.WriteLine($"  Thread started (state managed in Azure).");
Console.WriteLine();
Console.WriteLine("  Tools available to the agent:");
Console.WriteLine("    • search_company_documents  (RAG)");
Console.WriteLine("    • create_hr_ticket          (action)");
Console.WriteLine("    • list_hr_tickets           (action)");
Console.WriteLine();
Console.WriteLine("  Type 'exit' to quit.");
Console.WriteLine(new string('─', 48));
Console.WriteLine();

// ─────────────────────────────────────────────────────────────────────────────
// Agent loop — cleanup of the server-side agent on exit
// ─────────────────────────────────────────────────────────────────────────────

try
{
    while (true)
    {
        Console.ForegroundColor = ConsoleColor.Cyan;
        Console.Write("You: ");
        Console.ResetColor();

        string? input = Console.ReadLine()?.Trim();
        if (string.IsNullOrWhiteSpace(input)) continue;
        if (input.Equals("exit", StringComparison.OrdinalIgnoreCase)) break;

        try
        {
            Console.WriteLine();
            Console.ForegroundColor = ConsoleColor.Green;
            Console.Write("Agent: ");
            Console.ResetColor();

            // InvokeAsync runs the agent on the server-side thread.
            // The kernel auto-invokes our plugin functions when the model calls them.
            await foreach (AgentResponseItem<ChatMessageContent> response in
                agent.InvokeAsync(input, thread))
            {
                Console.WriteLine(response.Message.Content);
            }

            Console.WriteLine();
        }
        catch (Azure.RequestFailedException ex)
        {
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine($"\n  [Azure API Error {ex.Status}] {ex.ErrorCode}: {ex.Message}");
            Console.ResetColor();
            Console.WriteLine();
        }
        catch (Exception ex)
        {
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine($"\n  [Error] {ex.GetType().Name}: {ex.Message}");
            Console.ResetColor();
            Console.WriteLine();
        }
    }
}
finally
{
    // Clean up the server-side resources so the Foundry project doesn't
    // accumulate orphaned agents and threads across runs.
    Console.WriteLine("\n  Cleaning up server-side agent and thread ...");
    await thread.DeleteAsync();
    await agentsClient.Administration.DeleteAgentAsync(agentDefinition.Id);
    Console.WriteLine("  Done.");
}

Console.ForegroundColor = ConsoleColor.Yellow;
Console.WriteLine("\nAgent session ended. Goodbye!");
Console.ResetColor();
