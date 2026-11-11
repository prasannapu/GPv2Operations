using IncidentIntelligence.Domain.Entities;

namespace IncidentIntelligence.Application.Analysis;

public static class SupportKnowledgeCatalog
{
    private static readonly (string Key, string Title)[] SectionDefinitions =
    [
        ("business-functions", "Business Functions"),
        ("source-of-record", "Source of Record"),
        ("systems-involved", "Systems Involved"),
        ("dependencies", "Dependencies"),
        ("user-lifecycle-flow", "User Lifecycle Flow"),
        ("role-permission-flow", "Role & Permission Flow"),
        ("documented-incident-patterns", "Documented Incident Patterns"),
        ("documented-rca-patterns", "Documented RCA Patterns"),
        ("common-incidents", "Common Incidents"),
        ("common-rca", "Common RCA"),
        ("support-checks", "Support Checks"),
        ("automation-opportunities", "Automation Opportunities"),
        ("existing-monitoring", "Existing Monitoring"),
        ("existing-dashboards", "Existing Dashboards"),
        ("existing-reports", "Existing Reports"),
        ("existing-runbooks", "Existing Runbooks"),
        ("existing-alerts", "Existing Alerts"),
        ("existing-validation-processes", "Existing Validation Processes"),
        ("resolution-patterns", "Resolution Patterns"),
        ("similar-incident-themes", "Similar Incident Themes"),
        ("incident-trends", "Incident Trends"),
        ("repeated-investigations", "Repeated Investigations"),
        ("manual-activities", "Manual Activities"),
        ("known-gaps", "Known Gaps"),
        ("support-recommendations", "Support Recommendations")
    ];

    public static IReadOnlyList<SupportModuleKnowledge> CreateDefaults()
    {
        var modules = new[]
        {
            EmptyModule("user-management", "User Management", "Centralized platform for managing users, roles, permissions, contact flags, and account associations across GPv2 and legacy systems."),
            EmptyModule("service-tickets", "Service Tickets", "Support service-ticket submission, visibility, and fulfillment issues."),
            EmptyModule("sites-locations", "Sites & Locations", "Support site, footprint, and location visibility issues."),
            EmptyModule("inventory", "Inventory", "Support inventory, space, and cross-connect data issues."),
            EmptyModule("gom", "GOM", "Module scope and incident mapping require confirmation with the GPv2 client team."),
            EmptyModule("notifications", "Notifications", "Support notification delivery, subscription, and reporting-notification issues."),
            EmptyModule("login-authentication", "Login & Authentication", "Support GPv2 login, SSO, credential, and authentication issues.")
        };

        SeedUserManagement(modules[0]);
    SeedServiceTickets(modules[1]);
        return modules;
    }

    private static SupportModuleKnowledge EmptyModule(string key, string name, string purpose)
        => new()
        {
            Key = key,
            Name = name,
            Purpose = purpose,
            ArchitectureSummary = "Architecture details are not fully documented in the seeded knowledge. Confirm system ownership and interfaces with the client team.",
            ExecutiveSummary = "Module knowledge is being assembled from support documentation. Documentation status does not represent live service health.",
            Sections = SectionDefinitions.Select((definition, index) => new SupportKnowledgeSection
            {
                Key = definition.Key,
                Title = definition.Title,
                Status = "Not documented",
                DisplayOrder = index
            }).ToList()
        };

    private static void SeedUserManagement(SupportModuleKnowledge module)
    {
        module.ArchitectureSummary = "User Management Database is the source of record for users, roles, and permissions. Inventory Service is the source of record for account hierarchy and locations. This dashboard stores reference documentation only; it does not connect to or change those systems.";
        module.ExecutiveSummary = "GUM supports user, role, permission, contact-flag, and account-association operations across GPv2 and legacy systems. A reported migration issue describes Approve Additional Charge missing in InSite, causing Remote Hands requests to ask for unnecessary approval. Verify the source permission, migration role mapping, authorization export/event, and effective InSite permission; do not approve as a workaround. Support performs documented checks and evidence gathering; source-system changes and application fixes remain with their owning teams. Current documentation covers export monitoring more clearly than import monitoring and queue alerting.";

        Set(module, "business-functions", "Documented", [
            Item("User Creation"), Item("User Management"), Item("Role Assignment"), Item("Permission Management"),
            Item("Contact Management"), Item("Migration Support"), Item("User Synchronization")
        ]);
        Set(module, "source-of-record", "Documented", [
            Item("User Management Database", "Source of record for users, roles, and permissions."),
            Item("Inventory Service", "Source of record for account hierarchy and locations.")
        ]);
        Set(module, "systems-involved", "Documented", new[] {
            "GPv2", "GUM", "GSN", "EDS", "Workato", "InSite", "Global SSO", "Inventory API", "Azure Service Bus"
        }.Select(name => Item(name)));
        Set(module, "dependencies", "Documented", new[] {
            "Inventory API", "Global SSO", "Azure Service Bus", "Export Service", "GSN", "Workato", "InSite"
        }.Select(name => Item(name)));
        Set(module, "user-lifecycle-flow", "Documented", new[] {
            "Migration Trigger / User Creation", "Inventory API", "Import Service", "User Management Database", "Global SSO", "Export Service", "GSN / GAPI / Workato / InSite"
        }.Select(name => Item(name)));
        Set(module, "role-permission-flow", "Documented", new[] {
            "Legacy Permissions", "Role Mapping", "User Management Database", "AccountContactsUpdated Event", "Export Service", "GSN / GAPI / Workato / InSite"
        }.Select(name => Item(name)));
        Set(module, "documented-incident-patterns", "Documented", new[] {
            "Users missing after migration", "Role mismatch after migration", "Permission synchronization issues", "Approve Additional Charge permission missing in InSite after migration, causing unnecessary Remote Hands approval requests", "User visibility issues", "User profile data issues"
        }.Select(name => Item(name)));
        Set(module, "documented-rca-patterns", "Documented", new[] {
            "Migration synchronization failures", "Export service failures", "Permission synchronization delays", "User authorization export issues", "Account hierarchy mapping issues"
        }.Select(name => Item(name)));
        Set(module, "support-checks", "Documented", [
            Item("L1: Verify user exists", "Check the user record in the User Management source of record.", "The user record exists and is active."),
            Item("L1: Verify account migration", "Confirm the affected account and user are included in the migration wave.", "The account and user are present in the expected migration context."),
            Item("L1: Verify role assignment", "Compare the assigned role with the role required for the requested workflow.", "The role assignment matches the required workflow access."),
            Item("L1: Verify account association", "Confirm the user is associated with the expected account.", "The user-to-account association matches the request context."),
            Item("L2: Verify export status", "Check the user or authorization export status for the affected record.", "The export completed or its documented failure is identified."),
            Item("L2: Verify synchronization status", "Compare source and target state and synchronization status.", "The expected user and permission state is present in the target system."),
            Item("L2: Verify authorization export", "Check whether the user's role and authorization changes were included in the export.", "The authorization update was included and processed."),
            Item("L2: Verify Approve Additional Charge permission sync to InSite", "For migrated users whose Remote Hands requests incorrectly ask for approval, compare the Approve Additional Charge permission in the User Management source with the authorization export/event outcome and the user's effective permission in InSite.", "The migrated user's permission is present in InSite and the Remote Hands request does not trigger an approval solely because that permission is missing. If it is absent, capture the role, migration time, export/event status, and InSite result; route to the User Management, Integration, and InSite owners. Do not approve the request as a workaround."),
            Item("L2: Verify Inventory account mapping", "Compare the account hierarchy and location mapping with the Inventory source of record.", "The account hierarchy and location mapping match the intended account."),
            Item("L2: Verify Service Bus processing", "Check event processing and failures for the relevant user-management update.", "The update event was processed without a relevant failed handoff.")
        ]);
        Set(module, "automation-opportunities", "Proposed", [
            Item("Post-Migration User/Role/Permission Reconciliation", "Compare users, roles, and permissions between GSN, GUM, and GPv2 after migration.", "Detect migration issues before customer impact."),
            Item("Remote Hands Permission Reconciliation", "After migration, compare the Approve Additional Charge permission in the source role mapping and authorization export with the user's effective InSite permission.", "Detect missing permission propagation before Remote Hands requests enter an unnecessary approval path."),
            Item("Export Service Health Monitoring", "Monitor failed exports, retries, and Azure Service Bus backlog.", "Identify synchronization failures early."),
            Item("Permission Drift Detection", "Compare permissions across GUM, GSN, and GPv2.", "Reduce permission-related incidents."),
            Item("User Profile Validation", "Validate mandatory fields before synchronization.", "Prevent incomplete user records."),
            Item("Inventory vs User Management Reconciliation", "Validate account hierarchy, locations, and mappings.", "Reduce account and location visibility issues.")
        ]);
        Set(module, "existing-monitoring", "Documented", [
            Item("Export Service Monitoring", "Azure Application Insights"),
            Item("Availability Monitoring"), Item("Failure Monitoring"), Item("Freshness Monitoring"),
            Item("Throughput Monitoring"), Item("Volume Monitoring"), Item("Response Time Monitoring"),
            Item("Current triage validation", "Service Bus Queue Length; Error Rate; Response Time; Export Processing Health")
        ]);
        Set(module, "existing-dashboards", "Documented", [
            Item("Azure GUM Export Service Dashboard"), Item("Application Insights Dashboard"),
            Item("Azure Monitor Metrics Dashboard"),
            Item("Customer Migration Dashboard", "Account Validation; Hierarchy Validation; Footprint Validation; UAM Validation; Pre-check Results"),
            Item("Power BI / Fabric Migration Dashboard")
        ]);
        Set(module, "existing-reports", "Documented", new[] {
            "Shadow Import Reports", "Virtual Import Reports", "Migration User Reports", "Account Validation Reports", "Permission Mapping Workbook", "User Migration Extract Reports"
        }.Select(name => Item(name)));
        Set(module, "existing-runbooks", "Documented", new[] {
            "User Management Export Runbook", "User Management Import Runbook", "Export Service Runbook", "Customer Migration Guide", "Shadow Import Runbook"
        }.Select(name => Item(name)));
        Set(module, "existing-alerts", "Limited", [
            Item("Export Function Health Check Alert", "Notification channel: GPv2 p1 Alerts Team Channel.", "Limited alert coverage is currently documented.")
        ]);
        Set(module, "existing-validation-processes", "Documented", [
            Item("Pre Migration Validation", "Account Validation; Hierarchy Validation; Footprint Validation; UAM Validation"),
            Item("Import Validation", "Email Validation; User Eligibility Validation; Permission Mapping Validation"),
            Item("Post Migration Validation", "Import Status Verification; Error Rate Validation; Synchronization Verification")
        ]);
        Set(module, "known-gaps", "Needs attention", [
            Item("Import Monitoring", "Import process primarily depends on manual validation and migration dashboard review."),
            Item("Queue Monitoring", "Service Bus queue depth and dead-letter queues are manually reviewed during triage."),
            Item("Alert Coverage", "Limited documented alerts compared to export and synchronization dependencies.")
        ]);
        Set(module, "support-recommendations", "Recommended", [
            Item("Import status visibility", "Improve visibility of Import Status failures."),
            Item("Queue and dead-letter visibility", "Improve visibility of queue backlog and dead-letter queue growth."),
            Item("Migration validation in support tools", "Surface migration validation results directly within support tooling."),
            Item("Centralized module knowledge", "Centralize incident patterns, runbooks, reports, and module knowledge.")
        ]);
    }

    private static void SeedServiceTickets(SupportModuleKnowledge module)
    {
        module.Purpose = "Support GPv2 customer-facing service tickets from creation through visibility, fulfillment, and closure. A service ticket is the customer request; its case is created and held by the target back-end system.";
        module.ArchitectureSummary = "GPv2 calls the Service Management API to create cases in GSN, InSite 1.0, or Telx SFDC. GPv2 reads a Cosmos DB ticket cache updated from Service Bus; the back-end case systems remain the source of truth. Completed cases are copied to the Synapse Data Warehouse.";
        module.ExecutiveSummary = "Documented Service Ticket issues include failed creation, missing or stale tickets, incorrect visibility, and status mismatches. Reconciliation and recovery are partly manual. Current evidence documents Service Bus retries and dead-lettering, account-by-account imports, and known workarounds; freshness and dead-letter alerts are target design, not confirmed live alerts.";

        Set(module, "business-functions", "Documented", [
            Item("Customer request creation", "GPv2 calls the Service Management API to create a back-end case for the selected ticket type."),
            Item("Ticket and case visibility", "GPv2 presents a cached read copy; GSN, InSite 1.0, and Telx SFDC retain the case of record."),
            Item("Ticket status tracking", "Customer Care, Trouble Ticket, Deliveries, Removals, Remote Hands, Visitor Access, Permanent Access, OSP Access, and PoP Access have documented event paths."),
            Item("Connectivity fulfillment", "GSN status events flow to Carma, which runs work-order tasks; connectivity cases auto-close after Remote Hands tasks complete."),
            Item("Customer Care routing", "Customer Care tickets target Telx SFDC only; they are not routed to InSite 1.0.")
        ]);
        Set(module, "source-of-record", "Documented", [
            Item("GSN", "Source of truth for GSN cases, work orders, and applicable maintenance or incident records."),
            Item("InSite 1.0", "Source of truth for InSite work orders and cases."),
            Item("Telx SFDC", "Source of truth for Customer Care cases and applicable Telx service-ticket records."),
            Item("GPv2 Cosmos DB ticket cache", "Read copy used by GPv2; it is not the case source of truth and is documented with six-month cache history."),
            Item("Synapse Data Warehouse", "Completed case history is retained for two years and may be up to 24 hours behind.")
        ]);
        Set(module, "systems-involved", "Documented", new[] {
            "GPv2", "Service Management API", "Cosmos DB ticket cache", "Azure Service Bus", "ESB", "INXN Service Bus",
            "GSN", "InSite 1.0", "Telx SFDC", "Workato", "Carma", "Synapse Data Warehouse", "ServiceNow"
        }.Select(name => Item(name)));
        Set(module, "dependencies", "Documented", [
            Item("Ticket-type routing", "Ticket type determines the target case system; Customer Care routes to Telx SFDC only."),
            Item("Service Bus event topics", "Nine topics carry updates for Deliveries, Removals, Remote Hands, Visitor Access, Permanent Access, OSP Access, PoP Access, Customer Care, and Trouble Tickets."),
            Item("Telx SFDC event relay", "Telx SFDC publishes through Workato to dlr-p1-entint-bus."),
            Item("Account hierarchy and site mapping", "Visibility, imports, and non-1:1 field mapping depend on account and site data."),
            Item("Carma", "Consumes GSN status events for connectivity work-order tasks."),
            Item("Synapse Data Warehouse", "Receives completed case history; documented freshness is up to 24 hours behind.")
        ]);
        Set(module, "user-lifecycle-flow", "Documented", [
            Item("Create", "GPv2 calls the Service Management API, such as POST customer-care or trouble-ticket, and the API creates the case in its target system."),
            Item("Show", "GPv2 reads the Cosmos DB ticket cache, updated from Service Bus; the back-end system remains authoritative."),
            Item("Work", "For connectivity, GSN status events go to Carma, which runs work-order tasks."),
            Item("Close", "Connectivity cases auto-close when Remote Hands completes the work-order tasks; completed cases land in the Data Warehouse.")
        ]);
        Set(module, "role-permission-flow", "Documented", [
            Item("Visibility permission", "Reports, Maintenance & Incident Notifications permission is site-level; Read allows viewing and Update allows commenting."),
            Item("Strict RBAC gap", "Strict RBAC Option 1 is the proposed upward-only visibility model; it is not delivered in the cited evidence."),
            Item("Can see but cannot act", "GSN footprint status can override InSite status (F02/F06); the documented workaround is to correct status in GSN.")
        ]);
        Set(module, "documented-incident-patterns", "Documented", [
            Item("Ticket missing or stale", "Possible documented causes include a dead-lettered message, account-based import, or an account hierarchy that was not migrated."),
            Item("Incorrect ticket visibility", "Account-level tags and missing account selection at creation were associated with a shared-cage visibility leak (CS4554934)."),
            Item("Ticket creation failure", "An empty Create drawer was linked to SM-2702 in version 1.12.0, which honored only site-level permissions; permanent fix was 1.12.2."),
            Item("Incorrect status", "Manual GSN status changes and Carma mapping ambiguity can cause GPv2 to display Review for an Awaiting Info case."),
            Item("Visible but not actionable", "GSN footprint status can override InSite status (F02/F06).")
        ]);
        Set(module, "documented-rca-patterns", "Documented", [
            Item("Event delivery failure", "A Service Bus message may be retried three times and then dead-lettered."),
            Item("Stale or incomplete account import", "The current batch import runs per system and account and has no consistency guarantee."),
            Item("Unmigrated account hierarchy", "Missing hierarchy migration can prevent the ticket from appearing in the expected account context."),
            Item("Status mapping ambiguity", "InSite Awaiting Approval and Approved have no mapping; manual GSN Awaiting Info changes can continue to appear as Review."),
            Item("Permission-scope defect", "The cited creation regression checked site-level rather than account-level permissions."),
            Item("Field contract mismatch", "Equivalent fields are not one-to-one across GPv2, GSN, InSite 1.0, and Telx SFDC.")
        ]);
        Set(module, "common-incidents", "Historical data", [
            Item("Ticket visibility and status issues", "The incident export contains 58 tickets associated with Ticket & Case Visibility across five months.")
        ]);
        Set(module, "common-rca", "Historical data", [
            Item("Validate RCA against the individual case", "Dataset RCA labels are historical classifications and do not replace checking source-system evidence.")
        ]);
        Set(module, "support-checks", "Documented", [
            Item("L1: Classify the failure and capture context", "Record ticket type, account, site, time, and expected versus displayed state; classify as creation, visibility, stale data, status, or action permission.", "The failure type and affected request context are clear."),
            Item("L1: Confirm ticket-type routing", "Identify the target case system for this ticket type. Customer Care routes to Telx SFDC only.", "The expected target system for the request is known."),
            Item("L1: Verify account, site, and visibility permission", "Check the selected account/site and the permission applicable to that scope.", "The request uses the intended account and site, and the user has the applicable permission."),
            Item("L2: Verify creation permission and deployed version", "For a failed Create drawer, compare account-level permission scope and the deployed Service Management version; the documented SM-2702 regression was fixed in 1.12.2.", "The user has the required create permission and the deployed version includes the documented fix."),
            Item("L1: Classify the observed request state", "Record whether the issue is creation, visibility, stale data, status, or action permission.", "The next check is selected for the observed failure type."),
            Item("L2: Compare portal cache with the source case", "Compare the GPv2 cache record with the back-end system of record.", "The source case exists and the portal displays its latest state."),
            Item("L2: Verify event delivery", "Check Service Bus delivery, retries, and dead-letter evidence for the relevant ticket-update topic.", "The update was processed, with no relevant failed or dead-lettered handoff."),
            Item("L2: Verify account import and hierarchy", "Check account-based import and hierarchy migration state; SM-2577 documents account re-import as a recovery.", "The account import and hierarchy are present; if stale or incomplete, use the documented account re-import recovery."),
            Item("L2: Compare source and displayed status", "For status mismatch, compare GSN status/reason events with GPv2 and Carma mapping; verify the source status in GSN.", "The source status, event context, Carma state, and portal status agree."),
            Item("L2: Validate ticket-type field mapping", "Compare mapped fields using the ticket-type-specific source field names; do not assume fields are one-to-one.", "Fields match the contract for the ticket type and target system.")
        ]);
        Set(module, "existing-monitoring", "Limited", [
            Item("Service Bus delivery handling", "Messages are retried three times and then dead-lettered; the evidence does not establish a dedicated ticket-cache freshness dashboard."),
            Item("Account import", "Current batch import runs per system, account by account, at approximately two seconds per ticket; no consistency guarantee is documented.")
        ]);
        Set(module, "existing-dashboards", "Limited", [
            Item("No dedicated Service Ticket monitoring dashboard is identified in the supplied ticket-visibility evidence.")
        ]);
        Set(module, "existing-reports", "Limited", [
            Item("Completed case history", "Completed cases are copied to Synapse Data Warehouse; the documented history is two years and can be up to 24 hours behind."),
            Item("Support KPIs", "The GPv2 Support KPI Framework measures support incidents, not customer cases.")
        ]);
        Set(module, "existing-alerts", "Proposed", [
            Item("Ticket-cache freshness alert", "Target design: raise a P4 when the cache is more than 24 hours behind; not confirmed as live."),
            Item("Dead-letter volume alert", "Target design: raise a P4 when more than 50 messages are dead-lettered; not confirmed as live.")
        ]);
        Set(module, "existing-runbooks", "Needs attention", [
            Item("Ticket-not-visible runbook", "No dedicated runbook is documented. A proposed L3 runbook is blocked on an owner and unsourced escalation times.")
        ]);
        Set(module, "existing-validation-processes", "Documented", [
            Item("Current account import", "Imports are performed per system and account; approximately two seconds per ticket, without a consistency guarantee."),
            Item("Batch and real-time conflict", "The documented conflict rule selects the latest updated_date."),
            Item("Field mapping", "GPv2 fields map differently to GSN, InSite 1.0, and Telx SFDC fields; validate by system and ticket type."),
            Item("Proposed refresh", "Data Factory to Cosmos is target state, with rollout planned Telx SFDC, then GSN, then InSite; SM-2748 is the self-healing refresh item.")
        ]);
        Set(module, "resolution-patterns", "Documented", [
            Item("Create permission regression", "Rollback to 1.11 was the documented workaround for SM-2702; permanent fix shipped in 1.12.2."),
            Item("Missing or stale ticket", "Re-import the affected account (SM-2577); Data Warehouse refresh is documented as self-healing once SM-2748 is live."),
            Item("Incorrect status", "Correct the source status in GSN; interim event handling keeps GP sync from changing status."),
            Item("Visibility leak", "Strict RBAC Option 1 is the proposed fix and is not delivered in the cited evidence.")
        ]);
        Set(module, "similar-incident-themes", "Documented", [
            Item("Missing or stale ticket", "Compare cache freshness, Service Bus dead-letter evidence, account import, and hierarchy migration."),
            Item("Wrong ticket visibility", "Compare account/site selection and permission scope; the shared-cage case is documented as CS4554934."),
            Item("Failed ticket creation", "Compare ticket type, permission scope, and deployed Service Management version; INC1148152 documents a P1 regression."),
            Item("Wrong status", "Compare GSN status/reason events, GPv2 status mapping, and Carma processing.")
        ]);
        Set(module, "incident-trends", "Documented", [
            Item("Ticket & Case Visibility volume", "58 support tickets and approximately 4.9 support hours per month in the five-month export."),
            Item("Support KPI context", "August/September support-incident MTTR was 14.36/15.03 days versus a target below 10; FCR was 38%/52% versus 60%; escalations were 35%/41% versus at most 20%. These are support-incident KPIs, not customer-case SLAs."),
            Item("Customer-case SLA", "Only a five-day no-response auto-cancel is documented; no per-case SLA is documented.")
        ]);
        Set(module, "repeated-investigations", "Documented", [
            Item("Find a ticket missing from GPv2", "Compare source case, cache state, Service Bus delivery/dead-letter, account import, and hierarchy."),
            Item("Explain incorrect status", "Compare source status, event payload, status mapping, and Carma state."),
            Item("Investigate incorrect visibility", "Check account/site context, permission scope, and account-level tags."),
            Item("Investigate failed creation", "Check ticket type routing, permissions, and the deployed SM version.")
        ]);
        Set(module, "manual-activities", "Documented", [
            Item("Re-import affected accounts for missing or stale tickets (SM-2577)."),
            Item("Review dead-lettered messages and coordinate replay/recovery."),
            Item("Run account-by-account imports across systems."),
            Item("Manually compare back-end status, GPv2 display, and Carma mapping."),
            Item("Resolve inconsistent account/site and field mappings across systems.")
        ]);
        Set(module, "known-gaps", "Needs attention", [
            Item("No dedicated Ticket-not-visible runbook", "A proposed L3 runbook is blocked on an identified owner and sourced escalation timings."),
            Item("No customer-case SLA", "Only the five-day no-response auto-cancel is documented; no per-case SLA is defined."),
            Item("Strict RBAC is not delivered", "The proposed upward-only visibility scope still needs approval and scale review."),
            Item("Ticket-cache freshness and dead-letter alerts are target design", "The >24-hour cache and >50 dead-letter thresholds are proposed, not confirmed as live alerts."),
            Item("Status mappings are incomplete", "InSite Awaiting Approval and Approved have no mapping; GSN Awaiting Info event context needs the previousStatus/previousReason change."),
            Item("Field mappings are not one-to-one", "Equivalent ticket data uses different fields across GPv2, GSN, InSite 1.0, and Telx SFDC."),
            Item("Batch imports have no consistency guarantee", "Current imports run account by account and can conflict with real-time updates; message loss is identified as a risk.")
        ]);
        Set(module, "automation-opportunities", "Proposed", [
            Item("Ticket visibility scoping (Strict RBAC Option 1)", "Apply upward-only visibility with approvals in GPv2.", "Needs validation and approval; addresses the documented shared-cage visibility leak."),
            Item("Ticket cache self-healing", "Detect stale/dead-lettered messages and re-import the account through servicemanagementaccountimportbulk.", "Ready with SM-2748."),
            Item("Status-mapping normalization", "Use GSN previousStatus/previousReason events as authoritative status context.", "Pending the GSN change."),
            Item("Synthetic ticket-creation monitoring", "Probe Create-to-cache for each ticket type.", "Ready; INC1148152 documents a P1 first reported by a customer."),
            Item("Field-mapping contract tests", "Check field mappings across GSN, InSite, and Telx SFDC.", "Ready; validate ownership and the field contract.")
        ]);
        Set(module, "support-recommendations", "Recommended", [
            Item("Name a case-domain owner", "The supplied evidence identifies an owner gap; agree an accountable source-system owner."),
            Item("Publish a Ticket-not-visible L3 runbook", "Document verified diagnostics, owner, and escalation timings before publication."),
            Item("Approve visibility scope", "Resolve the Strict RBAC Option 1 approval and scale risk before release."),
            Item("Keep case SLAs distinct from support-incident KPIs", "No per-case SLA is documented; do not use support-incident targets as customer-case commitments.")
        ]);
    }

    private static void Set(SupportModuleKnowledge module, string key, string status, IEnumerable<SupportKnowledgeItem> items)
    {
        var section = module.Sections.Single(item => item.Key == key);
        section.Status = status;
        section.Items = items.Select((item, index) =>
        {
            item.DisplayOrder = index;
            return item;
        }).ToList();
    }

    private static SupportKnowledgeItem Item(string title, string description = "", string businessValue = "")
        => new() { Title = title, Description = description, BusinessValue = businessValue };
}