using Azure.AI.OpenAI;
using Azure.Identity;
using Azure.Search.Documents;
using Azure.Search.Documents.Models;
using OpenAI.Chat;
using System.Text;

#pragma warning disable OPENAI001

namespace AgentApp.Foundry.Services;

/// <summary>
/// Reuses the RagIngestionApp RAG backend: hybrid search over the company-docs index,
/// followed by grounded answer generation with citations.
///
/// This is the same retrieval pipeline built in RagIngestionApp, packaged as a service
/// the agent's SearchPlugin can call. Authentication: Entra ID (no keys).
/// </summary>
public class RagService
{
    private readonly SearchClient _searchClient;
    private readonly EmbeddingService _embeddings;
    private readonly ChatClient _chatClient;
    private const int TopK = 5;

    private const string SystemPrompt = """
        You are a company policy assistant. Answer using ONLY the context passages.
        Cite every claim with [Source: <filename>, Page <n>].
        If the context is insufficient, say you could not find a reliable answer.
        Do not use outside knowledge.
        """;

    public RagService(
        EmbeddingService embeddingService,
        string searchEndpoint,
        string indexName,
        string aoaiEndpoint,
        string chatDeployment)
    {
        _embeddings = embeddingService;

        _searchClient = new SearchClient(
            new Uri(searchEndpoint),
            indexName,
            new DefaultAzureCredential());

        var azureOpenAI = new AzureOpenAIClient(
            new Uri(aoaiEndpoint),
            new DefaultAzureCredential());

        _chatClient = azureOpenAI.GetChatClient(chatDeployment);
    }

    /// <summary>
    /// Runs hybrid search + grounded generation for a question.
    /// Returns a cited answer string, or a "not found" message.
    /// </summary>
    public async Task<string> SearchAndAnswerAsync(string question)
    {
        float[] questionVector = await _embeddings.CreateEmbeddingAsync(question);

        var vectorQuery = new VectorizedQuery(questionVector.AsMemory())
        {
            KNearestNeighborsCount = TopK
        };
        vectorQuery.Fields.Add("Vector");

        var options = new SearchOptions
        {
            Size = TopK,
            VectorSearch = new VectorSearchOptions { Queries = { vectorQuery } },
            QueryType = SearchQueryType.Semantic,
            SemanticSearch = new SemanticSearchOptions
            {
                SemanticConfigurationName = "semantic-config"
            }
        };
        options.Select.Add("Content");
        options.Select.Add("SourceFile");
        options.Select.Add("StartPage");
        options.Select.Add("EndPage");

        var searchResults =
            await _searchClient.SearchAsync<SearchDocument>(question, options);

        var contextBlock = new StringBuilder();
        int idx = 1;
        bool any = false;

        await foreach (var result in searchResults.Value.GetResultsAsync())
        {
            SearchDocument doc = result.Document;
            string pages = doc.StartPage == doc.EndPage
                ? $"Page {doc.StartPage}"
                : $"Pages {doc.StartPage}-{doc.EndPage}";

            contextBlock.AppendLine($"[{idx}] Source: {doc.SourceFile}, {pages}");
            contextBlock.AppendLine(doc.Content);
            contextBlock.AppendLine();
            idx++;
            any = true;
        }

        if (!any)
            return "I could not find a reliable answer in the available company documents.";

        var messages = new List<ChatMessage>
        {
            new SystemChatMessage(SystemPrompt),
            new UserChatMessage($"Context:\n{contextBlock}\n\nQuestion: {question}")
        };

        var response = new StringBuilder();
        await foreach (StreamingChatCompletionUpdate update in
            _chatClient.CompleteChatStreamingAsync(messages))
        {
            foreach (ChatMessageContentPart part in update.ContentUpdate)
                if (!string.IsNullOrEmpty(part.Text))
                    response.Append(part.Text);
        }

        return response.ToString().Trim();
    }
}

#pragma warning restore OPENAI001
