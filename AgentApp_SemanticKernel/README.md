# AgentApp — Multi-Tool Agent (Narsimha Tech HR Agent)

A C# agent built with **Semantic Kernel** that can both **search** company
documents (reusing the RagIngestionApp RAG backend) and **act** (create HR tickets).
Authentication is entirely via **Entra ID** — no API keys.

---

## What this demonstrates

- Multi-tool agent with automatic function calling via Semantic Kernel
- Two plugins: `SearchPlugin` (RAG) and `TicketPlugin` (business action)
- The RagIngestionApp RAG backend integrated as a callable tool
- The agent can **search AND act** in a single conversation

---

## Prerequisites

You already have everything from RagIngestionApp. No new Azure resources are required —
this project reuses:

| Resource | From | Used for |
|----------|------|----------|
| Azure OpenAI (gpt-4.1-mini) | GenAIChatBot / RagIngestionApp | Agent reasoning + answer generation |
| Azure OpenAI (text-embedding-3-small) | RagIngestionApp | Embedding questions for search |
| Azure AI Search (company-docs index) | RagIngestionApp | The RAG knowledge base |

Your existing RBAC roles (Cognitive Services OpenAI User, Search Index Data
Contributor) are sufficient. The agent only *reads* from the search index.

> **Important:** The RagIngestionApp `company-docs` index must already be populated.
> If you deleted it, re-run the RagIngestionApp ingestion first:
> `dotnet run -- --ingest` in the RagIngestionApp project.

---

## Setup

1. Confirm you are logged in:
   ```bash
   az login
   ```

2. Open `appsettings.json` and verify the three values match your RagIngestionApp setup:
   - `AzureOpenAI:Endpoint`
   - `AzureSearch:Endpoint`
   - `AzureSearch:IndexName` (should be `company-docs`)

3. Build and run:
   ```bash
   dotnet restore
   dotnet build
   dotnet run
   ```

---

## Demo script

These three prompts showcase search-only, action-only, and combined:

**1. Search only (RAG)**
```
How many days of annual leave do I get?
```
The agent calls `search_company_documents`, returns a cited answer from
LeavePolicy.pdf.

**2. Action only**
```
I have a problem with my laptop, please raise a ticket.
```
The agent calls `create_hr_ticket` with category "IT Issue".

**3. Search AND act (the wow moment)**
```
How many annual leave days can I carry over, and raise a ticket to request
carrying over 8 days this year.
```
The agent first calls `search_company_documents` (finds the 5-day carryover
limit), explains that 8 exceeds the limit, then calls `create_hr_ticket` to
formally request the exception — all in one turn.

**4. Confirm the action**
```
What tickets have I raised?
```
The agent calls `list_hr_tickets` and lists everything created this session.

---

## Project structure

```
AgentApp/
├── Program.cs                  Kernel setup, plugin registration, agent loop
├── Services/
│   ├── EmbeddingService.cs     Embeds questions (RagIngestionApp carryover)
│   ├── RagService.cs           Hybrid search + grounded generation (RagIngestionApp carryover)
│   └── SearchDocument.cs       Index schema for deserialization
├── Plugins/
│   ├── SearchPlugin.cs         [KernelFunction] search_company_documents
│   └── TicketPlugin.cs         [KernelFunction] create_hr_ticket, list_hr_tickets
├── appsettings.json
└── AgentApp.csproj
```

---

## How it works

1. You type a message. It goes into the `ChatHistory`.
2. Semantic Kernel sends the history + the list of available tools to GPT.
3. GPT decides whether to answer directly or call one or more tools.
4. If it calls a tool, the kernel executes the matching `[KernelFunction]`
   method automatically and feeds the result back to GPT.
5. GPT produces a final natural-language answer, which is shown to you.

The `[Description]` attributes on each plugin method are what GPT reads to
decide which tool fits the request — they are effectively the tool's
documentation for the model.
