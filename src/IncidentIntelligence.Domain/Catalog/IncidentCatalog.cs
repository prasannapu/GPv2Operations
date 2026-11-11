namespace IncidentIntelligence.Domain.Catalog;

/// <summary>
/// Central catalogue of the operational taxonomy used across seeding and analytics.
/// Keeping it in the domain keeps seed data and the AI heuristics consistent.
/// </summary>
public static class IncidentCatalog
{
    public static readonly string[] BusinessCategories =
    {
        "User Management",
        "Account Synchronization",
        "Access & Roles",
        "Authentication",
        "Data Migration",
        "Integration & APIs",
        "Reporting & Analytics",
        "Performance"
    };

    public static readonly string[] AssignmentGroups =
    {
        "GPv2-Identity-Support",
        "GPv2-Account-Ops",
        "GPv2-Access-Management",
        "GPv2-Integration-Ops",
        "GPv2-Data-Migration",
        "GPv2-Platform-Performance"
    };

    public static readonly string[] ResolutionCategories =
    {
        "Configuration Change",
        "Data Correction",
        "Re-synchronization",
        "Access Provisioning",
        "Code Fix / Hotfix",
        "Root Cause Fix",
        "Workaround Applied",
        "No Fault Found"
    };

    public static readonly (int Id, string Name)[] Clusters =
    {
        (1, "User Sync Failures"),
        (2, "Account Migration Issues"),
        (3, "Role Mapping Problems"),
        (4, "Login Failures"),
        (5, "Data Integration Errors"),
        (6, "Access Provisioning Delays")
    };

    public static readonly string[] RcaPatterns =
    {
        "Stale source identity not re-synced",
        "Mapping table drift after schema change",
        "Token / credential expiry",
        "Orphaned directory account",
        "Batch job partial failure",
        "Role hierarchy misconfiguration",
        "Duplicate identity record",
        "Downstream cache not invalidated",
        "Manual approval not completed"
    };

    /// <summary>
    /// Known repetitive resolution playbooks. The automation discovery engine matches
    /// incident text against these signatures to produce opportunity cards.
    /// </summary>
    public static readonly AutomationPlaybook[] AutomationPlaybooks =
    {
        new(
            Key: "user-sync-validation",
            Title: "User Synchronization Validation",
            ClusterId: 1,
            CommonManualSteps: new[]
            {
                "Check source record in upstream directory",
                "Trigger manual identity synchronization",
                "Validate GPv2 user object was created/updated",
                "Confirm application access resolved"
            },
            Keywords: new[] { "sync", "synchroniz", "source record", "gpv2 user", "identity refresh", "re-sync" },
            BaseScore: 92,
            HourlyManualCost: 0.5), // hours of manual effort recovered per occurrence
        new(
            Key: "account-migration-validation",
            Title: "Account Migration Validation",
            ClusterId: 2,
            CommonManualSteps: new[]
            {
                "Compare legacy and target account attributes",
                "Re-run migration mapping",
                "Verify account linkage to correct tenant",
                "Sign-off migrated account access"
            },
            Keywords: new[] { "migration", "legacy account", "tenant", "mapping", "cutover" },
            BaseScore: 88,
            HourlyManualCost: 0.7),
        new(
            Key: "role-mapping-reconciliation",
            Title: "Role Mapping Reconciliation",
            ClusterId: 3,
            CommonManualSteps: new[]
            {
                "Inspect role-to-entitlement mapping table",
                "Correct drifted role mapping",
                "Re-apply role to affected user",
                "Validate effective permissions"
            },
            Keywords: new[] { "role", "mapping", "entitlement", "permission drift", "hierarchy" },
            BaseScore: 83,
            HourlyManualCost: 0.45),
        new(
            Key: "login-failure-triage",
            Title: "Login Failure Triage",
            ClusterId: 4,
            CommonManualSteps: new[]
            {
                "Reset user credential / unlock account",
                "Verify MFA device enrollment",
                "Clear authentication cache",
                "Confirm successful login"
            },
            Keywords: new[] { "login", "credential", "mfa", "unlock", "authentication" },
            BaseScore: 76,
            HourlyManualCost: 0.25),
        new(
            Key: "integration-retry",
            Title: "Integration Error Retry",
            ClusterId: 5,
            CommonManualSteps: new[]
            {
                "Review failed API / batch payload",
                "Correct malformed record",
                "Replay failed messages",
                "Validate downstream reconciliation"
            },
            Keywords: new[] { "integration", "api", "batch", "payload", "retry", "queue" },
            BaseScore: 79,
            HourlyManualCost: 0.6),
        new(
            Key: "access-provisioning",
            Title: "Access Provisioning Fulfilment",
            ClusterId: 6,
            CommonManualSteps: new[]
            {
                "Validate approval chain completed",
                "Provision requested entitlement",
                "Notify requester and close ticket",
                "Record audit evidence"
            },
            Keywords: new[] { "provision", "approval", "entitlement request", "access request" },
            BaseScore: 71,
            HourlyManualCost: 0.35)
    };
}

public record AutomationPlaybook(
    string Key,
    string Title,
    int ClusterId,
    string[] CommonManualSteps,
    string[] Keywords,
    int BaseScore,
    double HourlyManualCost);
