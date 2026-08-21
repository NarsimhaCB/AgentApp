# AgentApp — Foundry Agent SDK variant

This is a **second version** of the agent. It does exactly the same thing
as the Semantic Kernel version, but hosts the agent using the official
**Azure AI Foundry Agent SDK** (`Azure.AI.Agents.Persistent`) instead of a
local chat-completion loop.

Keep both. Use this one to demonstrate the managed Agent Service; keep the SK
version as your reliable fallback for the live demo.

---

## What's different from the SK version

| Aspect | SK version (AgentApp) | Foundry version (this) |
|--------|----------------------|------------------------|
| Agent hosting | Local `IChatCompletionService` loop | Server-side `PersistentAgent` in the Foundry project |
| Conversation state | In-memory `ChatHistory` | `AzureAIAgentThread` — state managed in Azure |
| Agent lifecycle | Recreated each run | Created as an Azure resource, deleted on exit |
| Plugins | SearchPlugin, TicketPlugin | **Identical — reused unchanged** |
| RAG backend | RagService (RagIngestionApp) | **Identical — reused unchanged** |
| Auth | Entra ID | Entra ID |

The plugins and RAG backend are byte-for-byte the same. Only `Program.cs` and
the packages differ. This is the point to make in your demo: the business logic
is portable across hosting models.

---

## One new thing you need: a Foundry project endpoint

The SK version connected to the bare Azure OpenAI endpoint. The Foundry Agent
SDK connects to a **project** endpoint instead.

### How to find it
1. Go to https://ai.azure.com
2. Open your project (or create one — it's free, it just groups your resources)
3. On the project Overview page, copy the project endpoint. It looks like:
   ```
   https://<your-resource>.services.ai.azure.com/api/projects/<your-project-name>
   ```

### Then set it in appsettings.json
Replace `REPLACE_WITH_YOUR_PROJECT_NAME` in the `AzureAIFoundry:ProjectEndpoint`
value with your actual project name.

> Note: this is NOT the old `endpoint=...;subscription_id=...;` connection-string
> format. Current Foundry projects use a plain URL. If a tool suggests the
> connection-string format, it is out of date.

### One extra RBAC role
Your Entra ID account needs the **Azure AI User** role on the Foundry project
(in addition to the roles you already have). Assign it in the Azure Portal:
project resource → Access Control (IAM) → Add role assignment → Azure AI User.

---

## Running

```bash
az login
dotnet restore
dotnet build
dotnet run
```

The same four demo prompts work identically:
1. "How many days of annual leave do I get?"
2. "My laptop won't turn on, raise a ticket."
3. "How many annual leave days can I carry over, and raise a ticket to request carrying over 8 days."
4. "What tickets have I raised?"

On exit, the app deletes the server-side agent and thread it created, so your
Foundry project stays clean.

---

## Note on package stability

`Microsoft.SemanticKernel.Agents.AzureAI` is currently a **preview** package
(1.60.0-preview). That's expected — the Foundry agent integration for SK is
still stabilising. This is the main reason the SK version (which uses only
stable packages) remains the safer choice for a live demo. Mention this tradeoff
when you present: stable-but-local vs preview-but-managed.
