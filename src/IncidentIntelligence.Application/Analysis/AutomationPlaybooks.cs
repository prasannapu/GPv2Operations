namespace IncidentIntelligence.Application.Analysis;

using IncidentIntelligence.Domain.Entities;

/// <summary>A concrete automation idea and the number of tickets that evidence it.</summary>
internal sealed record AutomationIdea(string Title, string Detail, int EvidenceCount);

/// <summary>
/// Turns the raw ticket text (work notes, resolution and closure notes) into concrete,
/// human-readable automation ideas. The <em>selection</em> is fully data-driven: an idea is
/// only surfaced when the keyword pattern it describes actually appears in the category's
/// tickets, and it is ranked by how many tickets show it. The wording is authored guidance.
///
/// This answers "what can we automate?" - it deliberately does not claim feasibility, which
/// still depends on the platform exposing the relevant APIs and policy allowing the change.
/// </summary>
internal static class AutomationPlaybooks
{
    private sealed record Playbook(string Title, string Detail, string[] Keywords);

    /// <summary>
    /// Sentences from the canned ServiceNow support template. They appear on almost every
    /// ticket and would otherwise inflate the evidence counts to ~100%.
    /// </summary>
    private static readonly string[] BoilerplateMarkers =
    {
        "thank you for reaching out",
        "currently investigating your issue",
        "reach out to you",
        "provide an update once",
        "patience and understanding",
        "this is noted",
        "please find below",
        "we will update you",
        "thanks for your patience",
        "assisting you with your ticket",
        "cc'ed the",
        "i'll be assisting you"
    };

    private static readonly Playbook[] Playbooks =
    {
        new("Auto-reconcile work-order status",
            "Compare each work order's state between the systems of record and auto-sync it. If a request is already approved but still showing as pending, move it forward automatically instead of investigating by hand.",
            new[] { "work order", "pending approval", "insite", "not reflecting", "still in progress", "no synced", "not synced", "sync" }),

        new("Entitlement-based auto-approval",
            "When the requester already holds the required approval permission, auto-approve the request instead of routing it into the manual approval queue.",
            new[] { "approve", "approval", "auto approved", "permission", "privilege", "entitlement", "authoriz" }),

        new("Self-service validation bot",
            "On ticket creation, automatically fetch the account, site and record details and either resolve the request or attach the findings, removing the L1 to L2 hand-off.",
            new[] { "not visible", "not showing", "unable to view", "cannot find", "not reflecting", "missing" }),

        new("Automated follow-up and escalation",
            "Replace manual 'first follow-up' chases with scheduled reminders that escalate automatically when the customer does not respond.",
            new[] { "follow-up", "follow up", "no response", "reminder", "awaiting customer", "requested an update" }),

        new("Access provisioning automation",
            "Validate the request against policy, route any required approval, then auto-provision the role, permission or access and notify the requester.",
            new[] { "grant", "provision", "added to the group", "role", "permission", "access was", "entitlement", "mfa" }),

        new("Password and MFA self-service reset",
            "Offer a self-service reset for password, passcode and MFA lockouts so common login failures resolve without raising a ticket.",
            new[] { "password", "passcode", "mfa", "locked", "reset", "credential", "sso", "login" }),

        new("False-alert auto-triage",
            "Correlate each alert with known runbooks and recent changes; auto-close confirmed false or synthetic alerts and escalate only genuine incidents.",
            new[] { "false alert", "synthetic", "no customer impact", "appears to be a false", "alert" }),

        new("Data and configuration sync",
            "Automatically detect and reconcile records that are missing, out of sync or misconfigured between the portal and the downstream system.",
            new[] { "not synced", "not migrated", "not updated", "propagat", "refresh", "misconfigur", "not configured", "not linked" }),

        new("Migration checklist orchestration",
            "Trigger the migration or onboarding steps (provisioning, hierarchy sync, cutover) from a single workflow and auto-notify stakeholders on progress.",
            new[] { "migrat", "deployment", "cutover", "wave", "onboarding", "hierarchy" }),

        new("Report and notification auto-delivery",
            "Guarantee notification and report delivery: monitor email/notification health (dead-letter rate, failure %, one-time-passcode delivery), auto-restart or roll back the sender, and drive recipients from correct GUM flags so 'not receiving' tickets disappear.",
            new[] { "not receiving", "email address", "maintenance notification", "notification", "one time passcode", "otp", "digest", "subscription", "report not", "no email", "delivery failure", "receiving notifications" }),

        new("Integration retry with fallback",
            "Auto-retry failed API or batch calls with backoff, and raise a structured alert carrying the payload when retries are exhausted.",
            new[] { "timeout", "api", "endpoint", "batch", "payload", "retry", "integration" }),

        new("Auto-closure of no-fault tickets",
            "Classify and auto-close tickets confirmed as no-fault or working-as-expected, returning a templated customer response.",
            new[] { "no issue", "working as expected", "cannot reproduce", "no fault", "test incident" }),

        new("Bulk data correction",
            "Detect records that need a bulk correction and apply the change across all affected rows in one operation instead of editing them one by one.",
            new[] { "data correction", "manually updated", "corrected", "bulk update", "mass update" }),

        new("Badge visibility auto-remediation",
            "When a badge holder is missing, duplicated or mis-scoped in Global Portal, run the documented diagnostic checks automatically, re-trigger the user export to the Service Bus, and only escalate to L3 when the record is still stale.",
            new[] { "badge", "badge holder", "not reflecting", "not visible", "duplicate", "holder", "does not appear", "not showing" }),

        new("Ticket visibility scoping (Strict RBAC)",
            "Scope ticket/case visibility to the account and its descendants only, so a shared cage or a missing internal flag no longer exposes another customer's tickets; approvals follow the same upward-only rule.",
            new[] { "wrong ticket", "wrong case", "shared cage", "visibility tag", "strict rbac", "internal ticket", "ticket not visible", "case not visible", "see someone else", "another customer" }),

        new("Data alignment monitoring",
            "Continuously compare records across InSite, GSN and the legacy sources against the documented alignment rules, and raise the owning team when a mismatch is found.",
            new[] { "not migrated", "not synced", "mismatch", "not aligned", "not linked", "wrong account", "not updated", "cmdb", "company id", "not reflecting", "footprint", "cksn", "cannot see" }),

        new("Inventory & cross-connect data reconciliation",
            "Reconcile space, port, panel and circuit records across Carma, GSN, iTRACS, FNT and InSite against the Inventory Ready rules, flag duplicates and one-ended circuits, and keep the Carma matching key consistent.",
            new[] { "cross connect", "cross-connect", "precable", "circuit", "panel", "port", "demarcation", "cabinet", "proxy space", "inventory" }),

        new("Post-migration access healing",
            "Detect and fix the documented post-migration access failures - contact lookup misses, active/inactive status mismatch and role-inheritance gaps - by re-running validation and only escalating genuine exceptions.",
            new[] { "migrated", "after migration", "not migrated", "inactive", "active status", "contact", "user access", "not reflecting" }),

        new("Standard change/template automation",
            "Recognise the request as a standard, low-risk change and fulfil it through a pre-approved template workflow with no manual build.",
            new[] { "standard change", "template", "pre-approved", "routine", "recurring task" }),
    };

    /// <summary>
    /// Selects the automation ideas whose evidence appears in the supplied ticket texts,
    /// ranked by the number of matching tickets.
    /// </summary>
    public static IReadOnlyList<AutomationIdea> Select(IReadOnlyList<string> normalizedTexts, int max = 5)
    {
        if (normalizedTexts.Count == 0) return Array.Empty<AutomationIdea>();

        var threshold = Math.Max(2, (int)Math.Ceiling(normalizedTexts.Count * 0.03));
        var ideas = new List<AutomationIdea>();

        foreach (var playbook in Playbooks)
        {
            var count = normalizedTexts.Count(text => Matches(text, playbook.Keywords));
            if (count >= threshold)
                ideas.Add(new AutomationIdea(playbook.Title, playbook.Detail, count));
        }

        return ideas
            .OrderByDescending(i => i.EvidenceCount)
            .Take(max)
            .ToList();
    }

    private static bool Matches(string normalizedText, string[] keywords)
    {
        foreach (var keyword in keywords)
        {
            if (TextTools.ContainsKeyword(normalizedText, keyword)) return true;
        }
        return false;
    }

    /// <summary>
    /// Builds the normalised evidence text for one incident, dropping the canned support
    /// template sentences so only genuine findings and requests are matched.
    /// </summary>
    public static string EvidenceText(Incident incident)
    {
        var signal = new List<string>
        {
            incident.ShortDescription,
            incident.ResolutionNotes,
            incident.ClosureNotes
        };

        foreach (var note in incident.WorkNotes)
        {
            foreach (var sentence in TextTools.Sentences(note.Entry))
            {
                var lower = sentence.ToLowerInvariant();
                if (BoilerplateMarkers.Any(m => lower.Contains(m))) continue;
                signal.Add(sentence);
            }
        }

        return TextTools.NormalizeSentence(string.Join('\n', signal));
    }
}
