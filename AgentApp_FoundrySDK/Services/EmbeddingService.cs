using Azure.AI.OpenAI;
using Azure.Identity;
using OpenAI.Embeddings;

#pragma warning disable OPENAI001

namespace AgentApp.Foundry.Services;

/// <summary>
/// Generates 1536-dimension embeddings using Azure OpenAI text-embedding-3-small.
/// Same implementation as RagIngestionApp. Authentication: Entra ID (no keys).
/// </summary>
public class EmbeddingService
{
    private readonly EmbeddingClient _embeddingClient;

    public EmbeddingService(string endpoint, string deployment)
    {
        var azureClient = new AzureOpenAIClient(
            new Uri(endpoint),
            new DefaultAzureCredential());

        _embeddingClient = azureClient.GetEmbeddingClient(deployment);
    }

    public async Task<float[]> CreateEmbeddingAsync(string text)
    {
        OpenAIEmbedding embedding =
            await _embeddingClient.GenerateEmbeddingAsync(text);

        return embedding.ToFloats().ToArray();
    }
}

#pragma warning restore OPENAI001
