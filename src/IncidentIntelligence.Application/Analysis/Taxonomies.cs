namespace IncidentIntelligence.Application.Analysis;

/// <summary>
/// Explainable keyword taxonomy used to classify imported incidents.
/// Weights reflect how distinctive a phrase is; short description matches count the most
/// because that is where the requester states the actual issue.
/// </summary>
internal static class BusinessTaxonomy
{
    private sealed record Rule(string Category, string Keyword, double Weight);

    private static readonly Rule[] Rules =
    {
        // Facility & badge access
        new("Facility & Badge Access", "badge", 3),
        new("Facility & Badge Access", "facility access", 4),
        new("Facility & Badge Access", "visitor access", 4),
        new("Facility & Badge Access", "remote hands", 4),
        new("Facility & Badge Access", "smart hands", 4),
        new("Facility & Badge Access", "pop room", 4),
        new("Facility & Badge Access", "poe access", 4),
        new("Facility & Badge Access", "work order", 3),
        new("Facility & Badge Access", "access request", 3),
        new("Facility & Badge Access", "emergency rh", 4),
        new("Facility & Badge Access", "room", 1),

        // Site & location data
        new("Site & Location Visibility", "location", 3),
        new("Site & Location Visibility", "site details", 4),
        new("Site & Location Visibility", "site management", 4),
        new("Site & Location Visibility", "footprint", 3),
        new("Site & Location Visibility", "data center", 3),
        new("Site & Location Visibility", "legal entity", 3),
        new("Site & Location Visibility", "account switcher", 4),
        new("Site & Location Visibility", "site id", 4),
        new("Site & Location Visibility", "address", 2),
        new("Site & Location Visibility", "chart", 2),

        // Migration & onboarding
        new("Account Migration & Onboarding", "migrat", 4),
        new("Account Migration & Onboarding", "new logo", 5),
        new("Account Migration & Onboarding", "onboarding", 4),
        new("Account Migration & Onboarding", "wave", 3),
        new("Account Migration & Onboarding", "child account", 4),
        new("Account Migration & Onboarding", "parent account", 4),
        new("Account Migration & Onboarding", "account hierarchy", 4),
        new("Account Migration & Onboarding", "cutover", 4),
        new("Account Migration & Onboarding", "new deployment", 4),
        new("Account Migration & Onboarding", "acquisition", 3),

        // Login & authentication
        new("Login & Authentication", "unable to login", 5),
        new("Login & Authentication", "unable to log in", 5),
        new("Login & Authentication", "login", 3),
        new("Login & Authentication", "log in", 3),
        new("Login & Authentication", "password", 3),
        new("Login & Authentication", "passcode", 4),
        new("Login & Authentication", "mfa", 4),
        new("Login & Authentication", "authenticat", 4),
        new("Login & Authentication", "credential", 3),
        new("Login & Authentication", "sso", 3),
        new("Login & Authentication", "locked", 3),
        new("Login & Authentication", "one time", 3),

        // Roles & permissions
        new("Roles & Permissions", "role", 3),
        new("Roles & Permissions", "permission", 4),
        new("Roles & Permissions", "privilege", 4),
        new("Roles & Permissions", "entitlement", 4),
        new("Roles & Permissions", "approver", 4),
        new("Roles & Permissions", "read only", 3),
        new("Roles & Permissions", "global admin", 4),
        new("Roles & Permissions", "authoriz", 3),
        new("Roles & Permissions", "add user", 3),

        // Ticket & case visibility
        new("Ticket & Case Visibility", "case details", 4),
        new("Ticket & Case Visibility", "service ticket", 4),
        new("Ticket & Case Visibility", "launchpad", 4),
        new("Ticket & Case Visibility", "discrepanc", 4),
        new("Ticket & Case Visibility", "not showing", 3),
        new("Ticket & Case Visibility", "not visible", 3),
        new("Ticket & Case Visibility", "unable to view", 3),
        new("Ticket & Case Visibility", "cannot find", 3),
        new("Ticket & Case Visibility", "old ticket", 4),
        new("Ticket & Case Visibility", "cstask", 4),
        new("Ticket & Case Visibility", "ritm", 4),
        new("Ticket & Case Visibility", "ticket number", 3),

        // Inventory & space
        new("Inventory & Space Data", "inventory", 4),
        new("Inventory & Space Data", "storage space", 4),
        new("Inventory & Space Data", "cabinet", 4),
        new("Inventory & Space Data", "rack", 3),
        new("Inventory & Space Data", "cross connect", 4),
        new("Inventory & Space Data", "cross-connect", 4),
        new("Inventory & Space Data", "circuit", 3),
        new("Inventory & Space Data", "disconnect", 3),
        new("Inventory & Space Data", "itracs", 4),
        new("Inventory & Space Data", "osp access", 4),
        new("Inventory & Space Data", "lease space", 4),

        // Integration & API
        new("Integration & API Errors", "api", 3),
        new("Integration & API Errors", "timeout", 4),
        new("Integration & API Errors", "integration", 3),
        new("Integration & API Errors", "endpoint", 3),
        new("Integration & API Errors", "batch", 3),
        new("Integration & API Errors", "payload", 4),
        new("Integration & API Errors", "script", 2),

        // Monitoring & alerting
        new("Monitoring & Alerting", "p1 alert", 5),
        new("Monitoring & Alerting", "synthetic", 5),
        new("Monitoring & Alerting", "monitoring", 4),
        new("Monitoring & Alerting", "application insights", 5),
        new("Monitoring & Alerting", "alarm", 4),
        new("Monitoring & Alerting", "failed test", 4),
        new("Monitoring & Alerting", "threshold", 3),
        new("Monitoring & Alerting", "avaya", 3),

        // Reporting & notifications
        new("Reporting & Notifications", "notification", 4),
        new("Reporting & Notifications", "not receiving", 3),
        new("Reporting & Notifications", "report", 2),
        new("Reporting & Notifications", "maintenance", 2),
        new("Reporting & Notifications", "digest", 4),
        new("Reporting & Notifications", "subscription", 4),
        new("Reporting & Notifications", "email", 2),

        // Performance & availability
        new("Performance & Availability", "latency", 5),
        new("Performance & Availability", "slow", 4),
        new("Performance & Availability", "outage", 5),
        new("Performance & Availability", "downtime", 5),
        new("Performance & Availability", "not loading", 4),
        new("Performance & Availability", "intermittent", 4),
        new("Performance & Availability", "connectivity", 4),
        new("Performance & Availability", "unavailable", 3),
    };

    public const string FallbackCategory = "General Support";

    public static IReadOnlyList<string> Categories =>
        Rules.Select(r => r.Category).Distinct().OrderBy(c => c).ToList();

    public static CategoryMatch Classify(string shortDescription, string closureNotes, string workNotes)
    {
        var shortText = TextTools.Clean(shortDescription).ToLowerInvariant();
        var closeText = TextTools.Clean(closureNotes).ToLowerInvariant();
        var notesText = TextTools.Clean(workNotes).ToLowerInvariant();

        var scores = new Dictionary<string, double>(StringComparer.Ordinal);
        foreach (var rule in Rules)
        {
            double hit;
            if (TextTools.ContainsKeyword(shortText, rule.Keyword)) hit = 4.0 * rule.Weight;
            else if (TextTools.ContainsKeyword(closeText, rule.Keyword)) hit = 1.5 * rule.Weight;
            else if (TextTools.ContainsKeyword(notesText, rule.Keyword)) hit = 0.5 * rule.Weight;
            else continue;

            scores[rule.Category] = scores.GetValueOrDefault(rule.Category) + hit;
        }

        if (scores.Count == 0)
            return new CategoryMatch(FallbackCategory, 0.4);

        var ordered = scores.OrderByDescending(kv => kv.Value).ToList();
        var top = ordered[0];
        var second = ordered.Count > 1 ? ordered[1].Value : 0;
        var confidence = second <= 0 ? 1.0 : top.Value / (top.Value + second);
        return new CategoryMatch(top.Key, Math.Round(Math.Clamp(confidence, 0.35, 0.99), 2));
    }
}

internal readonly record struct CategoryMatch(string Category, double Confidence);

/// <summary>
/// Classifies how an incident was actually resolved, reading the closure note first and
/// falling back to status signals when the note is thin.
/// </summary>
internal static class ResolutionTaxonomy
{
    private sealed record Rule(string Resolution, string Keyword, double Weight);

    private static readonly Rule[] Rules =
    {
        new("Code Fix / Release", "deployed", 5),
        new("Code Fix / Release", "fix has been", 5),
        new("Code Fix / Release", "jira", 4),
        new("Code Fix / Release", "release", 4),
        new("Code Fix / Release", "defect", 5),
        new("Code Fix / Release", "hotfix", 5),
        new("Code Fix / Release", "code fix", 5),
        new("Code Fix / Release", "bug", 4),

        new("Configuration Change", "configured", 4),
        new("Configuration Change", "configuration change", 5),
        new("Configuration Change", "configuration", 3),
        new("Configuration Change", "enabled", 3),
        new("Configuration Change", "disabled", 3),
        new("Configuration Change", "updated the", 3),

        new("Data Correction", "corrected", 5),
        new("Data Correction", "data correction", 5),
        new("Data Correction", "updated the record", 5),
        new("Data Correction", "manually updated", 4),
        new("Data Correction", "removed the", 3),
        new("Data Correction", "added the", 3),

        new("Access Provisioning", "granted access", 5),
        new("Access Provisioning", "provided access", 5),
        new("Access Provisioning", "provision", 5),
        new("Access Provisioning", "added to the group", 5),
        new("Access Provisioning", "role has been", 4),
        new("Access Provisioning", "access was", 3),

        new("Migration Completed", "migrated successfully", 5),
        new("Migration Completed", "migration completed", 5),
        new("Migration Completed", "has now been migrated", 5),
        new("Migration Completed", "successfully migrated", 5),

        new("Workaround Applied", "workaround", 5),
        new("Workaround Applied", "manually", 3),
        new("Workaround Applied", "temporary", 3),

        new("Third Party / Vendor", "vendor", 5),
        new("Third Party / Vendor", "third party", 5),
        new("Third Party / Vendor", "external team", 4),
        new("Third Party / Vendor", "awaiting response", 4),

        new("Information Provided", "shared the link", 5),
        new("Third Party / Vendor", "informed the customer", 4),
        new("Information Provided", "provided the link", 5),
        new("Information Provided", "guided", 3),
        new("Information Provided", "explained", 3),

        new("No Fault Found", "no issue", 5),
        new("No Fault Found", "working as expected", 5),
        new("No Fault Found", "cannot reproduce", 5),
        new("No Fault Found", "test incident", 5),
        new("No Fault Found", "false alert", 5),
        new("No Fault Found", "no fault", 5),
    };

    public static string Classify(string closureNotes, string workNotes, string status)
    {
        var closeText = TextTools.Clean(closureNotes).ToLowerInvariant();
        var notesText = TextTools.Clean(workNotes).ToLowerInvariant();

        var scores = new Dictionary<string, double>(StringComparer.Ordinal);
        foreach (var rule in Rules)
        {
            double hit = 0;
            if (TextTools.ContainsKeyword(closeText, rule.Keyword)) hit += 3 * rule.Weight;
            if (TextTools.ContainsKeyword(notesText, rule.Keyword)) hit += rule.Weight;
            if (hit > 0) scores[rule.Resolution] = scores.GetValueOrDefault(rule.Resolution) + hit;
        }

        if (scores.Count > 0)
            return scores.OrderByDescending(kv => kv.Value).First().Key;

        return status.Contains("cancel", StringComparison.OrdinalIgnoreCase) ? "Canceled / No Action"
            : status.Contains("hold", StringComparison.OrdinalIgnoreCase) ? "Awaiting Input"
            : status.Contains("progress", StringComparison.OrdinalIgnoreCase) ? "In Progress - Unresolved"
            : "Closed - Resolution Unspecified";
    }
}

/// <summary>
/// Root-cause themes mined from closure, work and description text. Used for the RCA
/// module and the "why does this keep happening" executive narrative.
/// </summary>
internal static class CauseTaxonomy
{
    private sealed record Rule(string Cause, string Keyword, double Weight);

    private static readonly Rule[] Rules =
    {
        new("False synthetic alert", "false alert", 5),
        new("False synthetic alert", "appears to be a false", 5),
        new("False synthetic alert", "triggered by a synthetic", 5),
        new("False synthetic alert", "no customer impact", 4),
        new("False synthetic alert", "synthetic", 3),

        new("No fault found / works as expected", "working as expected", 5),
        new("No fault found / works as expected", "no issue", 4),
        new("No fault found / works as expected", "no fault", 5),
        new("No fault found / works as expected", "cannot reproduce", 5),
        new("No fault found / works as expected", "test incident", 4),
        new("No fault found / works as expected", "as expected", 3),

        new("Customer input or usage issue", "incorrect link", 5),
        new("Customer input or usage issue", "user error", 5),
        new("Customer input or usage issue", "customer was using", 4),
        new("Customer input or usage issue", "customer confirmed", 4),
        new("Customer input or usage issue", "customer side", 4),
        new("Customer input or usage issue", "shared the link", 4),

        new("Data not synchronized or propagated", "not migrated", 5),
        new("Data not synchronized or propagated", "not synced", 5),
        new("Data not synchronized or propagated", "propagat", 4),
        new("Data not synchronized or propagated", "not refreshed", 4),
        new("Data not synchronized or propagated", "not updated", 4),
        new("Data not synchronized or propagated", "sync job", 4),

        new("Configuration or setup gap", "not configured", 5),
        new("Configuration or setup gap", "missing configuration", 5),
        new("Configuration or setup gap", "not linked", 4),
        new("Configuration or setup gap", "misconfigur", 5),
        new("Configuration or setup gap", "not set up", 4),
        new("Configuration or setup gap", "not maintained", 4),

        new("Access or permission gap", "permission", 4),
        new("Access or permission gap", "not granted", 5),
        new("Access or permission gap", "no access", 4),
        new("Access or permission gap", "not provided", 4),
        new("Access or permission gap", "authoriz", 4),

        new("Platform defect fixed by release", "deployed", 5),
        new("Platform defect fixed by release", "jira", 4),
        new("Platform defect fixed by release", "defect", 5),
        new("Platform defect fixed by release", "bug", 5),
        new("Platform defect fixed by release", "engineering", 3),

        new("Awaiting third-party or vendor", "vendor", 5),
        new("Awaiting third-party or vendor", "third party", 5),
        new("Awaiting third-party or vendor", "external team", 4),
        new("Awaiting third-party or vendor", "awaiting confirmation", 4),

        new("Integration or service failure", "api failure", 5),
        new("Integration or service failure", "timeout", 4),
        new("Integration or service failure", "outage", 5),
        new("Integration or service failure", "service down", 5),
        new("Integration or service failure", "internal server error", 5),
        new("Integration or service failure", "connectivity", 4),

        new("Process or approval delay", "awaiting approval", 5),
        new("Process or approval delay", "approval pending", 5),
        new("Process or approval delay", "no response", 4),
        new("Process or approval delay", "multiple follow", 4),
        new("Process or approval delay", "pending", 3),
    };

    public const string Undetermined = "Undetermined - requires RCA review";

    public static CategoryMatch Classify(string closureNotes, string workNotes, string shortDescription)
    {
        var closeText = TextTools.Clean(closureNotes).ToLowerInvariant();
        var notesText = TextTools.Clean(workNotes).ToLowerInvariant();
        var shortText = TextTools.Clean(shortDescription).ToLowerInvariant();

        var scores = new Dictionary<string, double>(StringComparer.Ordinal);
        foreach (var rule in Rules)
        {
            double hit = 0;
            if (TextTools.ContainsKeyword(closeText, rule.Keyword)) hit += 3 * rule.Weight;
            if (rule.Weight >= 4 && TextTools.ContainsKeyword(notesText, rule.Keyword)) hit += rule.Weight;
            if (TextTools.ContainsKeyword(shortText, rule.Keyword)) hit += 2 * rule.Weight;
            if (hit > 0) scores[rule.Cause] = scores.GetValueOrDefault(rule.Cause) + hit;
        }

        if (scores.Count == 0)
            return new CategoryMatch(Undetermined, 0.3);

        var ordered = scores.OrderByDescending(kv => kv.Value).ToList();
        var top = ordered[0];
        var second = ordered.Count > 1 ? ordered[1].Value : 0;
        var confidence = second <= 0 ? 1.0 : top.Value / (top.Value + second);
        return new CategoryMatch(top.Key, Math.Round(Math.Clamp(confidence, 0.3, 0.99), 2));
    }
}
