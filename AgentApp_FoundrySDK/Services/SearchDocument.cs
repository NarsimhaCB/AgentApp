namespace AgentApp.Foundry.Services;

/// <summary>
/// Mirrors the RagIngestionApp company-docs index schema so search results
/// deserialize correctly. Only the fields the agent reads are included.
/// </summary>
public class SearchDocument
{
    public string Id { get; set; } = "";
    public string Content { get; set; } = "";
    public string SourceFile { get; set; } = "";
    public int    StartPage { get; set; }
    public int    EndPage { get; set; }
    public int    ChunkNumber { get; set; }
}
