using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;
using Microsoft.SemanticKernel.Connectors.AzureOpenAI;
using Azure.Identity;

using AgentApp.Plugins;
using AgentApp.Services;

// ─────────────────────────────────────────────────────────────────────────────
// Configuration
// ─────────────────────────────────────────────────────────────────────────────

IConfiguration configuration = new ConfigurationBuilder()
    .AddJsonFile("appsettings.json", optional: false, reloadOnChange: false)
    .AddEnvironmentVariables()
    .Build();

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
// Build the Semantic Kernel
// ─────────────────────────────────────────────────────────────────────────────
//
// The kernel is the orchestrator. We register:
//   1. The Azure OpenAI chat completion service (authenticated via Entra ID)
//   2. Two plugins (SearchPlugin, TicketPlugin) the model can call
//
// Note: AddAzureOpenAIChatCompletion has an overload that takes a
// TokenCredential — this is how we authenticate with Entra ID instead of keys.

var builder = Kernel.CreateBuilder();

builder.AddAzureOpenAIChatCompletion(
    deploymentName: chatDeployment,
    endpoint:       aoaiEndpoint,
    credentials:    new DefaultAzureCredential());

// Shared services for the RAG backend
var embeddingService = new EmbeddingService(aoaiEndpoint, embeddingDeployment);
var ragService       = new RagService(
    embeddingService, searchEndpoint, indexName, aoaiEndpoint, chatDeployment);

// Register plugins so the model can discover and call them
builder.Plugins.AddFromObject(new SearchPlugin(ragService),  "Search");
builder.Plugins.AddFromObject(new TicketPlugin(),            "Tickets");

Kernel kernel = builder.Build();

var chatService = kernel.GetRequiredService<IChatCompletionService>();

// Enable automatic function calling — the model decides which tools to call
// and the kernel executes them automatically, feeding results back to the model.
var executionSettings = new AzureOpenAIPromptExecutionSettings
{
    FunctionChoiceBehavior = FunctionChoiceBehavior.Auto()
};

// ─────────────────────────────────────────────────────────────────────────────
// Agent system prompt
// ─────────────────────────────────────────────────────────────────────────────

var history = new ChatHistory();
history.AddSystemMessage("""
    You are the Narsimha Tech HR assistant agent.
    You have two capabilities:
      1. Search company policy documents to answer questions (with citations).
      2. Create HR tickets when an employee needs to formally request or escalate something.

    Guidance:
    - For policy questions, always search the documents first and cite sources.
    - If an employee wants to take an action (request special leave, report an issue,
      escalate a dispute), create an HR ticket using the ticket tool.
    - You may both answer a question AND create a ticket in the same turn when it helps.
    - Be concise and professional.
    """);

// ─────────────────────────────────────────────────────────────────────────────
// Banner
// ─────────────────────────────────────────────────────────────────────────────

Console.WriteLine("╔══════════════════════════════════════════════╗");
Console.WriteLine("║   Narsimha Tech HR Agent  ·  AgentApp Demo    ║");
Console.WriteLine("╚══════════════════════════════════════════════╝");
Console.WriteLine($"  Orchestration : Semantic Kernel (auto function calling)");
Console.WriteLine($"  Chat model    : {chatDeployment}");
Console.WriteLine($"  RAG index     : {indexName}");
Console.WriteLine($"  Auth          : Entra ID — DefaultAzureCredential");
Console.WriteLine();
Console.WriteLine("  Tools available to the agent:");
Console.WriteLine("    • search_company_documents  (RAG — answers policy questions)");
Console.WriteLine("    • create_hr_ticket          (action — raises a support ticket)");
Console.WriteLine("    • list_hr_tickets           (action — lists session tickets)");
Console.WriteLine();
Console.WriteLine("  Try: \"How many annual leave days do I get, and raise a ticket to");
Console.WriteLine("        request carrying over 8 days.\"");
Console.WriteLine();
Console.WriteLine("  Type 'exit' to quit.");
Console.WriteLine(new string('─', 48));
Console.WriteLine();

// ─────────────────────────────────────────────────────────────────────────────
// Agent loop
// ─────────────────────────────────────────────────────────────────────────────

while (true)
{
    Console.ForegroundColor = ConsoleColor.Cyan;
    Console.Write("You: ");
    Console.ResetColor();

    string? input = Console.ReadLine()?.Trim();
    if (string.IsNullOrWhiteSpace(input)) continue;
    if (input.Equals("exit", StringComparison.OrdinalIgnoreCase)) break;

    history.AddUserMessage(input);

    try
    {
        // The kernel handles the full tool-calling loop:
        //   model → decides to call tool(s) → kernel executes → model → final answer
        var result = await chatService.GetChatMessageContentAsync(
            history,
            executionSettings,
            kernel);

        Console.WriteLine();
        Console.ForegroundColor = ConsoleColor.Green;
        Console.Write("Agent: ");
        Console.ResetColor();
        Console.WriteLine(result.Content);
        Console.WriteLine();

        history.AddAssistantMessage(result.Content ?? "");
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

Console.ForegroundColor = ConsoleColor.Yellow;
Console.WriteLine("\nAgent session ended. Goodbye!");
Console.ResetColor();
