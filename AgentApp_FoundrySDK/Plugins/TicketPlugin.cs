using System.ComponentModel;
using Microsoft.SemanticKernel;

namespace AgentApp.Foundry.Plugins;

/// <summary>One simulated HR ticket.</summary>
public record HrTicket(string Id, string Category, string Summary, string Status);

/// <summary>
/// Semantic Kernel plugin that lets the agent PERFORM a business action:
/// creating an HR ticket. This simulates a real enterprise integration
/// (e.g. ServiceNow, Jira, an internal HR system) using an in-memory store.
///
/// This demonstrates the "agent can search AND act" requirement — the agent
/// can answer a policy question, then create a follow-up ticket in one flow.
/// </summary>
public class TicketPlugin
{
    // In-memory store standing in for a real ticketing system.
    private readonly List<HrTicket> _tickets = [];

    [KernelFunction("create_hr_ticket")]
    [Description("Creates an HR support ticket when an employee needs to formally " +
                 "request something, raise an issue, or escalate a matter that policy " +
                 "lookup alone cannot resolve. Use this for actions like requesting " +
                 "special leave approval, reporting a problem, or escalating a dispute. " +
                 "Returns the created ticket ID.")]
    public string CreateHrTicket(
        [Description("Category of the ticket, e.g. 'Leave Request', 'IT Issue', 'Grievance', 'Benefits'")]
        string category,
        [Description("A one-sentence summary of what the employee needs")]
        string summary)
    {
        string id = $"HR-{1000 + _tickets.Count + 1}";
        var ticket = new HrTicket(id, category, summary, "Open");
        _tickets.Add(ticket);

        Console.ForegroundColor = ConsoleColor.DarkGray;
        Console.WriteLine($"\n  [tool] create_hr_ticket(category=\"{category}\", summary=\"{summary}\")");
        Console.ResetColor();

        return $"Ticket {id} created successfully. Category: {category}. " +
               $"Status: Open. An HR representative will respond within 2 working days.";
    }

    [KernelFunction("list_hr_tickets")]
    [Description("Lists all HR tickets created in this session, with their status. " +
                 "Use when the employee asks what tickets they have raised.")]
    public string ListHrTickets()
    {
        Console.ForegroundColor = ConsoleColor.DarkGray;
        Console.WriteLine($"\n  [tool] list_hr_tickets()");
        Console.ResetColor();

        if (_tickets.Count == 0)
            return "No tickets have been created in this session.";

        return string.Join("\n", _tickets.Select(t =>
            $"{t.Id} [{t.Status}] {t.Category}: {t.Summary}"));
    }
}
