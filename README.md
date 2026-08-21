# AgentApp

A C# multi-tool AI agent that can both **search** company documents (RAG,
with citations) and **act** — performing a simulated business action (raising
an HR ticket) — in the same conversation. Authenticated entirely via
**Entra ID** (`DefaultAzureCredential`) — no API keys anywhere.

This repo contains **two hosting variants** of the same agent, built to
compare a local orchestration loop against Azure's managed agent service:

| Variant | Folder | Hosting |
|---|---|---|
| Semantic Kernel | [`AgentApp_SemanticKernel/`](AgentApp_SemanticKernel) | Local `IChatCompletionService` loop with automatic function calling |
| Azure AI Foundry Agent SDK | [`AgentApp_FoundrySDK/`](AgentApp_FoundrySDK) | Server-side `PersistentAgent` hosted in an Azure AI Foundry project |

The plugins and RAG backend are byte-for-byte identical between the two —
only `Program.cs` and the hosting packages differ. See each folder's own
README for setup and run instructions specific to that variant.

---

## What this demonstrates

- A multi-tool agent with automatic function calling (the model decides
  which tool to call, and when)
- **`SearchPlugin`** — wraps the [RagIngestionApp](https://github.com/NarsimhaCB/RagIngestionApp)
  hybrid-search RAG backend so the agent can answer policy questions with
  citations
- **`TicketPlugin`** — a simulated business action (`create_hr_ticket`,
  `list_hr_tickets`) standing in for a real system like ServiceNow or Jira
- The agent can **search AND act** in a single turn — e.g. look up a leave
  policy, then raise a ticket requesting an exception to it
- Two interchangeable hosting models for the same business logic: a local
  chat-completion loop vs. Azure's managed Agent Service

---

## Prerequisites

You need the [RagIngestionApp](https://github.com/NarsimhaCB/RagIngestionApp)
`company-docs` search index already populated — this agent's `SearchPlugin`
queries it directly. No new Azure resources are required beyond what
RagIngestionApp already set up (Azure OpenAI, Azure AI Search).

| Tool | Version | Install |
|------|---------|---------|
| .NET SDK | 8.0+ | [dotnet.microsoft.com](https://dotnet.microsoft.com/download) |
| Azure CLI | latest | [docs.microsoft.com/cli/azure/install-azure-cli](https://docs.microsoft.com/cli/azure/install-azure-cli) |

```bash
az login
```

---

## Which variant should I run?

- Start with **`AgentApp_SemanticKernel`** — it only uses stable packages and
  is the more reliable choice for a live demo.
- Try **`AgentApp_FoundrySDK`** to see the same agent hosted as a managed,
  server-side Azure resource instead of a local loop. It depends on a
  currently-preview Semantic Kernel package, so treat it as the "managed
  service" showcase rather than the primary demo path.

Each folder's README has the exact `appsettings.json` values and `dotnet run`
steps for that variant.

---

## Repository structure

```
AgentApp/
├── AgentApp_SemanticKernel/     Local chat-completion loop (primary/stable)
│   ├── Program.cs
│   ├── Plugins/                SearchPlugin, TicketPlugin
│   ├── Services/                EmbeddingService, RagService, SearchDocument
│   ├── appsettings.json
│   └── README.md
├── AgentApp_FoundrySDK/         Foundry Agent SDK variant (managed hosting)
│   ├── Program.cs
│   ├── Plugins/                SearchPlugin, TicketPlugin (identical)
│   ├── Services/                EmbeddingService, RagService, SearchDocument (identical)
│   ├── appsettings.json
│   └── README.md
└── LICENSE
```

---

## Demo script

Both variants respond identically to these prompts:

1. `How many days of annual leave do I get?` — search-only, cited answer
2. `My laptop won't turn on, raise a ticket.` — action-only
3. `How many annual leave days can I carry over, and raise a ticket to request carrying over 8 days.` — search **and** act in one turn
4. `What tickets have I raised?` — confirms the action was taken
