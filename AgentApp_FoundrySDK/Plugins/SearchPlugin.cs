using System.ComponentModel;
using Microsoft.SemanticKernel;

using AgentApp.Foundry.Services;

namespace AgentApp.Foundry.Plugins;

/// <summary>
/// Semantic Kernel plugin that lets the agent SEARCH company documents.
/// Wraps the RagIngestionApp RAG backend (hybrid search + grounded generation).
///
/// The [KernelFunction] attribute exposes the method to the kernel so GPT
/// can decide to call it. The [Description] attributes are critical — the
/// model reads them to understand WHEN to use this tool.
/// </summary>
public class SearchPlugin
{
    private readonly RagService _rag;

    public SearchPlugin(RagService ragService)
    {
        _rag = ragService;
    }

    [KernelFunction("search_company_documents")]
    [Description("Searches official company policy documents (employee handbook, " +
                 "leave policy, travel policy, terms of employment) to answer questions " +
                 "about company rules, benefits, procedures, and policies. " +
                 "Returns a grounded answer with source citations.")]
    public async Task<string> SearchCompanyDocumentsAsync(
        [Description("The user's question about a company policy or procedure")]
        string question)
    {
        Console.ForegroundColor = ConsoleColor.DarkGray;
        Console.WriteLine($"\n  [tool] search_company_documents(\"{question}\")");
        Console.ResetColor();

        return await _rag.SearchAndAnswerAsync(question);
    }
}
