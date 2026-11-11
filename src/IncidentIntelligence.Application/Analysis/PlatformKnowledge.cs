namespace IncidentIntelligence.Application.Analysis;

/// <summary>How a specific automation idea maps onto the real GPv2 platform.</summary>
internal sealed record PlatformGrounding(
    string[] Systems,
    string Integration,
    string Readiness,
    string[] Tools,
    string Note);

/// <summary>
/// Authored platform knowledge distilled from the GPv2 Confluence space, KPI framework and
/// related Jira tickets. It grounds each automation idea in real systems, documented APIs and
/// sanctioned tooling, and - just as importantly - states what still needs business input.
/// This is guidance, not analysis: the data-driven part remains the incident mining.
/// </summary>
internal static class PlatformKnowledge
{
    /// <summary>Readiness buckets used across the UI.</summary>
    public const string Ready = "Ready";
    public const string NeedsValidation = "Needs validation";
    public const string Blocked = "Blocked - business input";

    private static readonly PlatformGrounding Fallback = new(
        System.Array.Empty<string>(),
        "Integration path to be confirmed with the platform team.",
        NeedsValidation,
        new[] { "Workato", "Azure Functions", "Azure Service Bus" },
        "No documented integration path yet - confirm with the owning team.");

    private static readonly Dictionary<string, PlatformGrounding> ByPlaybook = new(StringComparer.Ordinal)
    {
        ["Auto-reconcile work-order status"] = new(
            new[] { "Global Portal (GPv2)", "InSite 1.0", "GSN", "Telx SFDC", "Azure Service Bus" },
            "Back-end systems (GSN, InSite 1.0, Telx SFDC) own case state and publish field-change events to nine Service Bus topics (Deliveries/Removals/RemoteHands/VisitorAccess/PermanentAccess/OSPAccess/PoPAccess/CustomerCare/TroubleTicketUpdated); Global Portal refreshes its Cosmos ticket cache from those events in real time",
            Ready,
            new[] { "Workato", "Azure Functions", "Azure Service Bus" },
            "Status mapping is documented (SM-825) across GP/InSite 1.0/Telx SFDC/GSN, but InSite 'Awaiting Approval'/'Approved' have no mapping and a manual GSN 'Awaiting Info' change still shows as Review (fix planned: a GSN event carrying previousStatus/previousReason). Connectivity cases auto-close when Remote Hands work-order tasks complete; no customer response for 5 days auto-cancels the case. The portal cache is Cosmos DB (6 months, read copy); completed history is in the Data Warehouse (2 years, up to 24h behind). Batch imports run ~2s/ticket with no consistency guarantee; Service Bus retries 3x then dead-letters, and the target Data Factory feed self-heals stale records once SM-2748 is live."),

        ["Entitlement-based auto-approval"] = new(
            new[] { "Global Portal (GPv2)", "GUM", "Inventory API", "InSite 1.0", "GSN", "EDS" },
            "POST /facility-access/permanent-access and /facility-access/visitor-access; per-location approvals live in EDS; GUM contact/permission data plus Inventory API",
            NeedsValidation,
            new[] { "Workato", "Azure Functions", "Azure Logic Apps" },
            "Approvers are customer-side users with approval permission per organization, site and ticket type. Auto-approval already applies when the requester is also the approver, or the account requires no approval (currently always enabled and hidden). Expanding it needs business sign-off."),

        ["Self-service validation bot"] = new(
            new[] { "Global Portal (GPv2)", "Inventory API", "InSite 1.0", "GSN", "GUM", "Telx SFDC (MPP)" },
            "Registration-time validation per the Import Troubleshooting Guide: excluded email domains, portal-specific rules (GSN maintenance/emergency-only for non-EMEA-SFDC, Scale 13-month login + active leased space, MPP access rights removed >90 days not imported), profile/phone conflict rules, active association + permission",
            Ready,
            new[] { "Azure Functions", "Workato" },
            "Fully documented decision tree (Import Troubleshooting Guide). Validating at the source prevents the biggest permission-ticket bucket."),

        ["Automated follow-up and escalation"] = new(
            new[] { "Global Portal (GPv2)", "Email service", "Azure Service Bus" },
            "Notification/email service (dlr-p1-email-service-func) plus Service Bus events",
            Ready,
            new[] { "Azure Functions", "Azure Service Bus", "Workato" },
            "Permanent badge and visitor requests stall in Pending Approval until every location decides; automated approver nudges and escalation cut that wait. Reseller approvals have extra rules - only a Reseller Global Admin sees 'Manage Customer Permissions'. Support incidents follow P1 5-15 min, P2 60 min, P3 4h, P4/P5 24h response; customer cases only document a 5-day no-response auto-cancel. Data-freshness alerts fire if the cache is >24h behind or >50 messages are dead-lettered (P4)."),

        ["Access provisioning automation"] = new(
            new[] { "GUM", "Inventory API", "GSN", "InSite 1.0", "GAPI / GPv1 EDS", "Telx SFDC (MPP)" },
            "Import precedence GSN > EDS > Telx SFDC > InSite 1.0 (permissions unioned); assignment via PUT /users/{userId}/assignments; export routed by account source system",
            NeedsValidation,
            new[] { "Workato", "Azure Service Bus", "Azure Functions" },
            "No auto-grant flow is documented. Exports are event-driven with retry (AccountContactsExportFailed on failure); GAR/internal users are never exported to legacy. AH08: a missing Yardi core_company breaks the GPv1/EDS export."),

        ["Password and MFA self-service reset"] = new(
            new[] { "Login Service (Duende IdentityServer)", "Identity Server DB", "Redis", "Customer Authorisation Service", "Email / SMS Services" },
            "Self-service 'Forgot password' at /Account/ForgotPassword (UI only, no reset API), plus email OTP, SMS OTP and magic-link sign-in; login permissions are resolved by the Customer Authorisation API; login metrics are retained 90 days",
            NeedsValidation,
            new[] { "Azure Functions", "Azure Service Bus" },
            "Password reset, OTP and magic link are already live and automated; the gap is MFA recovery (lost phone) and lockout unlock - no API, only a draft 2FA-recovery diagram, and no runbook for an 'MFA loop'. CDP-1881 was the Customer Authorisation upgrade (not merely a leak), completed 5 Oct 2026 for release 1.16.0. InfoSec rules are partly unconfigured: the 3-attempt lockout and stricter password strength were signed off/raised but are not confirmed live; email OTP and magic link are to be removed on InfoSec grounds (no date) and a TOTP authenticator app is still draft (CPA-181). Login volume was 64,579 logins / 11,926 users in 30 days (Sep 2023); targets are 99.8% SLA and p95 auth <=400ms."),

        ["False-alert auto-triage"] = new(
            new[] { "Azure Monitor", "Application Insights (inxn-p1-app-insights)", "Log Analytics", "Logz.io", "Azure DevOps SiteConfidenceV2", "Teams / Slack", "ServiceNow" },
            "Azure Monitor / App Insights rules (metric, KQL, activity-log, smart-detector) and synthetic SiteConfidenceV2 tests route via action groups (inxn-p1-teams-alert-action-group, inxn-a1-slack-alert-action-group, inxn-devops-prod-alert-group) to Teams/Slack; an action-group webhook into a Logic App is the clearest place to tag/close synthetic alerts or open ServiceNow tickets automatically",
            NeedsValidation,
            new[] { "Azure Monitor", "Azure Logic Apps", "Azure Functions" },
            "Only Azure Monitor/App Insights alerts to Teams/Slack plus manual verify-then-escalate are live; PagerDuty paging, auto-fixes (restart/slot swap), auto-opened ServiceNow tickets and Sev0-Sev3 are design-only. False/'test' alerts are expected because the production test user has limited permissions (tests only need to pass in A1), GlobalUserManagementSiteConfidence is officially unreliable (CPA-2333), thresholds disagree (>1 vs >3 synthetic failures) and there is no suppression during deployments/maintenance. No documented way to tag, suppress or auto-close synthetic alerts. OTP outages (INC1221474, INC0997711) were reported by customers - no alert caught them."),

        ["Auto-closure of no-fault tickets"] = new(
            new[] { "Global Portal (GPv2)", "Application Insights", "Azure DevOps SiteConfidenceV2", "ServiceNow" },
            "Classify confirmed no-fault / test / working-as-expected tickets and auto-close with a templated customer response; ServiceNow is the incident system of record",
            NeedsValidation,
            new[] { "Azure Logic Apps", "Azure Functions" },
            "'No Fault Found' is already a resolution category, so the signal exists. The monitoring side is immature: no-fault/'test' outcomes are free text, there is no alert-to-ticket linkage (the ITSM connector is design-only), and production synthetic tests are expected to fail, so a naive auto-close needs the A1-vs-prod distinction first."),

        ["Data and configuration sync"] = new(
            new[] { "Global Portal (GPv2)", "Inventory middleware (sa_inventory)", "Inventory DB", "GUM", "Azure Data Factory", "Azure Service Bus", "Cosmos DB" },
            "Sources FNT/iTRACS/GSN/InSite/Carma are staged into sa_inventory (about 40 min, gated by the 'Inventory Ready' check), published by an Azure Function to ADF's SP Deployment pipeline (InventoryDeploymentCompleted -> InventoryAccountParentUpdated), then read-only via the Inventory API; operational-account events land in inventory-servicenow-db (ADF hourly) and the permission import is near real-time (UserManagementContactUpdated / AccountContactsUpdated)",
            Ready,
            new[] { "Workato", "Azure Service Bus", "Azure Functions", "Azure Data Factory", "Power BI" },
            "Full ETL run is about 60 min per the 2026 architecture page (the 2023 page's 'every 10 minutes' is stale). Carma is dashboard-only in Phase 1; Phase 2 (hourly-to-12h load + events) targets under-5-minute refresh. There is no inventory write API - corrections must be made in the source system. Carma Phase 2 needs the unrestricted DELETE in MSP_Merge_INVENTORY guarded to Source='INV' or it wipes all Carma rows. Re-parenting leaves the SM ticket cache stale (SM-2577)."),

        ["Inventory & cross-connect data reconciliation"] = new(
            new[] { "Carma", "GSN", "iTRACS", "FNT", "InSite 1.0", "Inventory DB", "Elasticsearch / GOM API", "Azure Service Bus" },
            "Legacy circuits in ConnectionVirtual/PrecableVirtual/BackboneVirtual validated against iTRACS DER/SOP rules (a simplified set for FNT); Carma port status/circuit type/circuit ID reach GP via Carma sync jobs (GOM partial sync ~30s, full daily 05:00 UTC), not via GSN; cross-connect status arrives on Service Bus topic sbt-connectivity-case",
            NeedsValidation,
            new[] { "Azure Functions", "Azure Service Bus", "Azure Data Factory", "Power BI" },
            "Each run auto-drops self-connected/orphaned/loop-back/partial circuits and moves failures to DirectConnect (not customer-visible). Open Carma defects: 905 panels with no code, 161 one-ended circuits, and a matching-key gap (Carma never fills CustomerSpace, so COALESCE(CustomerSpace, LocationApiCode) misses the GSN row - recommendation is to match on LocationApiCode); ~1,600 account-to-cabinet links exist only in Carma. Dedup options: write the GSN CMDB ID into InSite, or keep CKSN one-to-one; ~5% modelled as virtual objects. No leased space -> manual one-at-a-time proxy-space RITM (Scenario 5 unsolved)."),

        ["Ticket visibility scoping (Strict RBAC)"] = new(
            new[] { "Global Portal (GPv2)", "Cosmos DB", "GUM", "Inventory API" },
            "Account-level visibility tag match in the ticket cache; Strict RBAC Option 1 (visibility flows upward only - a ticket is visible if it is on your account or a descendant) is a GPv2-only change",
            NeedsValidation,
            new[] { "Azure Functions", "Azure Service Bus" },
            "Today visibility is a raw account-level tag match with no account selected at creation, so a shared cage exposes another customer's tickets and internal tickets can leak (CS4554934). 'Can see but can't act' is the GSN-vs-InSite status precedence (F02/F06). Option 1 is the recommended fix and needs only GPv2 changes; account-location scoping is not yet approved."),

        ["Badge visibility auto-remediation"] = new(
            new[] { "Global Portal (GPv2)", "GUM", "InSite 1.0", "GSN", "Azure Service Bus" },
            "Service Bus usermanagementcontactupdated topic for the export re-run; documented diagnostic tree from the Import and Export Troubleshooting Guides",
            Ready,
            new[] { "Azure Functions", "Workato", "Azure Service Bus" },
            "Root causes are documented: unique/truncated/excluded email, no active link or permission, AH03 company mismatch, F02 CKSN mismatch, F06 status precedence. No cache fix is verified - treat cache clearing as unproven."),

        ["Data alignment monitoring"] = new(
            new[] { "InSite 1.0", "GSN", "iTRACS", "FNT", "GAPI / GPv1 EDS", "Power BI" },
            "Continuous cross-system comparison against the footprint rules F01-F06 (retired parent with active sub-spaces, InSite CKSN to GSN match, FNT vs GSN owner, duplicate CKSN, CKSN on a hidden level, InSite active vs GSN status) plus account-hierarchy AH rules and email identity",
            Ready,
            new[] { "Workato", "Azure Functions", "Azure Service Bus", "Power BI" },
            "F01-F06 are all dashboard errors with no sign-off yet (clean-up owner unassigned; GSN is master for CKSN/status). INC1181518 (P2, 145h) root cause was a stale iTRACS record surfacing a footprint to the wrong account - the RCA's #1 action, automated GSN vs iTRACS conflict detection, is still an open gap. The Inventory ETL already drops a source record automatically on refresh."),

        ["Migration checklist orchestration"] = new(
            new[] { "Global Portal (GPv2)", "GUM", "GSM", "GSN", "Azure Service Bus", "Workato" },
            "Wave-based lifecycle: intake & scope (GTM, Jira CDP / Smartsheets), pre-migration validation against the Customer Migration Dashboard, GUM import of contacts/associations/location permissions, validation passes, then cutover (mastered_in_gp=true) and handover to the GUM Export pipeline",
            Ready,
            new[] { "Workato", "Azure Service Bus", "Azure Functions" },
            "Phases and gating rules are documented (GPv2.0 to Live). Red dashboard rules should block cutover; orchestration can enforce that gate and auto-notify each phase owner."),

        ["Post-migration access healing"] = new(
            new[] { "Global Portal (GPv2)", "GUM", "InSite 1.0", "Global ServiceNow", "Inventory API", "Azure Service Bus" },
            "Contact lookup check (/accessrights/search vs /user/contacts), active/inactive status reconciliation across legacy and Global ServiceNow, and role-inheritance verification down the hierarchy",
            Ready,
            new[] { "Azure Functions", "Workato", "Azure Service Bus" },
            "Failure modes are documented (contact lookup misses, inactive users imported as active, roles not inheriting to child accounts, On-Behalf and footprint rights). Detection is buildable now; auto-correction needs change control."),

        ["Report and notification auto-delivery"] = new(
            new[] { "Global Portal (GPv2)", "Notification Service (Cosmos)", "Email service", "Service Bus", "GSN", "InSite 1.0", "GUM", "Mailgun" },
            "Four paths: in-portal notifications via POST /notifications into the Notification Service (dlr-p1-notifications-func, Cosmos); portal email (OTP/magic-link/reset) via the EMailMessage topic -> dlr-p1-email-service-func -> Mailgun; back-end email (maintenance/incident/cross-connect/approval) sent from ServiceNow to flag-holders; on-demand reports via the Reports API (reads ServiceNow, files in S3)",
            Ready,
            new[] { "Workato", "Azure Functions", "Azure Service Bus", "Power BI" },
            "Recipients are driven by four GUM flags (Operations=maintenance/project, Emergency=incident, plus Accounting and Interconnection); flags export via GAPI PUT /users/{id}/assignments and EDS back to InSite. Known gaps: no Interconnection flag in InSite; Telx SFDC accounts can't take Accounting/Emergency into InSite; migration defaults set u_operations_contact and u_everbridge true for all users (migrated InSite users may get maintenance email regardless of their GPv2 flag); the InventoryContact user-location map is a nightly ETL, so recipients can be up to a day stale. There are NO scheduled digests or scheduled reports - report generation is on-demand only (out of scope). The email function already alerts on >3 dead-letters/15 min, >10% failures/15 min and no requests in 24h; OTP delivery is not monitored. INC0997711 (function lost its wwwroot) and INC1221474 (config change) show delivery dies silently; there is no runbook for a single user not receiving email."),

        ["Integration retry with fallback"] = new(
            new[] { "Azure Service Bus (inxn-p1-bus / dlr-p1-entint-bus)", "Workato", "Oracle Integration Cloud", "Azure Functions / Durable", "GAPI / EDS" },
            "Layer-specific retry, no platform-wide standard: Notification Service 10 attempts; User Management export 3 per contact; Workato AOF up to 2 recoveries after a ~60-min delay; target ticket sync 3. Failures land in Service Bus dead-letter sub-queues (or Workato job history / OIC ADW log + ServiceNow ticket) with App Insights and DLQ-threshold alerts; exports publish AccountContactsExportFailed / ContactExportFailed / CreateEdsContactFailed",
            NeedsValidation,
            new[] { "Workato", "Azure Functions", "Azure Service Bus", "Oracle Integration Cloud", "Azure Logic Apps" },
            "Most consumers cannot handle dead letters automatically (the 2023 Deadletter strategy says manual intervention; the proposed Nimbus hooks IHandleCompetingEventDeadLetter / IHandleCommandDeadLetter are 'Not started'), and no backoff is documented. Safe to automate: re-trigger exports (Durable Entities dedupe), replay the Notification DLQ once Customer Authorisation is healthy (idempotency proven in IXUAT-10345), and Workato AOF lookup-table retries for async interfaces only. Avoid auto-replay of saga services / legacy ESB topics (no proven idempotency) and any automated 'purge all'. INC0754435 was on-prem clock drift treating messages as expired; the ESB-to-INXN relay has no documented failure handling or runbook."),

        ["Bulk data correction"] = new(
            new[] { "Inventory API", "GUM", "GSN" },
            "Inventory API / GUM bulk export",
            NeedsValidation,
            new[] { "Workato", "Azure Functions" },
            "Data Clean-up rules exist; a safe mass-edit API still needs confirmation."),

        ["Standard change/template automation"] = new(
            new[] { "GSM", "GSN", "InSite 1.0" },
            "GSM routing into ServiceNow standard change",
            Blocked,
            new[] { "Workato", "ServiceNow" },
            "No standard/low-risk change catalogue exists - needs the Change Advisory Board / business."),
    };

    /// <summary>The tooling actually documented in the GPv2 space (replaces earlier guesses).</summary>
    public static readonly string[] DocumentedTooling =
    {
        "Workato", "Azure Functions", "Azure Service Bus",
        "Oracle Integration Cloud", "Azure Monitor", "Azure Logic Apps", "Power BI"
    };

    /// <summary>Open questions that only the business / platform owners can close.</summary>
    public static readonly string[] OpenQuestions =
    {
        "How does A-Mag / Lenel integrate and who owns it (only Jira 'REQ-231 Security Access - Lenel Integration' was found)?",
        "What is the InSite-to-GSN status mapping, and what is a confirmed root cause for 'badge holder not reflecting' (ask Dwayne Bartels)?",
        "Where is the formal permission-by-permission approver matrix (mappings only live in the 'User Permissions - Import & Export' workbook, Arafat Bashir)?",
        "Are VISITOR_ACCESS_APPROVER / PERMANENT_BADGE_APPROVER approver groups real (only seen in unverified search summaries)?",
        "Can the Customer Migration Dashboard's rule output be consumed via API/export, or must red/amber flags stay a manual review (Marc Harry)?",
        "Who owns GUM import scripting (custom JSON overrides) and data patches such as retroactive mastered_in_gp=true?",
        "What are the real handle times per support tier (nothing documented - derivable from ticket dates)?",
        "Are Power Automate and UiPath sanctioned, and what are the licensing constraints?",
        "Who is the clean-up owner for footprint rules F01-F06 (owner cell is blank on the Data Clean-up Rules page)?",
        "Can GSN vs iTRACS/legacy conflict detection be implemented (INC1181518 RCA action #1, still open)?",
        "Does the Inventory ETL cache regain new accounts after re-parenting without SM shadow imports (SM-2577 partial re-import workaround; SM-2260 deployment status)?",
        "Who formally owns the service-ticket / case domain (no named owner found; architecture docs are owned by Dwayne Bartels)?",
        "Is Strict RBAC Option 1 (upward-only ticket visibility) approved, and is it confirmed to need only GPv2 changes?",
        "Where is the case-level SLA defined (only the 5-day no-response auto-cancel is documented; no per-case SLA)?",
        "Is there synthetic monitoring for service-ticket creation (INC1148152 / SM-2702 showed the empty Create drawer was only caught by a customer)?",
        "Who formally owns inventory / space data now that Carma has taken over (Bryan Tye is still active but no page names an owner)?",
        "Do sources agree on the Inventory ETL cadence (2026 page ~60 min vs 2023 page every 10 min), and what is Carma Phase 2's exact load interval?",
        "Which refresh does the agent see - the ~60-min legacy ETL or the ~30s GOM partial sync - and is the ~30s figure only DEV/TST/ACC?",
        "Where does Row sit - above Cabinet (Portal Access Tree) or inside Cabinet (inventory model) - and which port status is right for Change/Disconnect (AVAILABLE vs OCCUPIED/ACTIVE)?",
        "Is there a bulk path for proxy-space creation (150+ records, currently one RITM at a time) and a fix for Scenario 5 (no panel in FNT)?",
        "Do migrated InSite users default to u_operations_contact / u_everbridge = true, and does that send maintenance email regardless of their GPv2 flag?",
        "When will GSN master all four notification flags (today only Maintenance and Emergency are supported; Accounting and Interconnection are missing, and Telx SFDC accounts can't take Accounting/Emergency into InSite)?",
        "Is there any documented retention or unsubscribe/opt-out rule for notifications (bell keeps 30 days, dismissing deletes; no back-end retention or unsubscribe found)?",
        "Is OTP / notification-delivery monitoring planned (only aggregate email dead-letter/failure alerts exist; no runbook for a single user not receiving email)?",
        "Who is the unnamed Platform / Observability Team that owns global monitoring policy, and is there a single alert console (today it is Azure Monitor + Grafana + ServiceNow)?",
        "What is the log/telemetry retention (no figure documented - 'in line with internal policies', set per service)?",
        "Should production synthetic failures alert at all, given the prod test user has limited permissions and tests only need to pass in A1 (this is why so many alerts are false/test)?",
        "Is alert-to-ticket automation and synthetic-alert tagging/suppression planned (action-group webhook -> Logic App), and where do 'Appears False Alert Triggered' / 'Test Therefore Resolved' come from (likely free-text ServiceNow notes)?",
        "Which InfoSec login rules are actually configured (3-attempt lockout, stricter password strength are signed off/raised but unconfirmed; token lifetimes disagree - refresh 30 days vs 2 weeks)?",
        "Is the TOTP authenticator app (CPA-181) still planned, are email OTP and magic link really being removed, and are single logout / synchronised sessions (CPA-77/1883/1884/1885) scheduled?",
        "What is an 'MFA loop' and what is the documented lockout-unlock / lost-phone recovery procedure (neither is documented; only a draft 2FA-recovery diagram)?",
        "What is the real Telx SFDC -> SSO identity sync frequency (User Profile design says a 5-minute batch, another source says hourly), and is the User Sync Service / email-change target design live (MPP still creates a new identity on email change)?",
        "Is there a platform-wide retry/backoff standard, and who owns the dead-letter strategy now (Ivan Marx's entry is marked [X] and may be stale)?",
        "Is the Integration Tracking Dashboard live or still only an architecture document, and are INC0754435's dead-letter dashboards and a safe replay tool built yet?",
        "How are failures in the ESB->INXN relay handled, and is there a runbook for OIC replay / ADF failures (none found)?",
        "Who owns General Support (no named owner), and is there a single non-response rule (SNOW 2025 vs Incident Update Guidance 2026 disagree)?",
        "Is SM-3072 (Contact Us POST /contact-us) or Option 2 (Customer Care API returning a ticket ID) approved, and does the form return a real ticket reference yet?",
        "What are the general-support volume, handle time and response-time rules (general inquiries are P4/TBD; P4=24h is only on the Priority Levels page)?",
        "Is any chatbot or deflection in scope (no chatbot documented; a '30% knowledge-based resolution' target is unverified)?"
    };

    public static PlatformGrounding For(string playbookTitle)
        => ByPlaybook.TryGetValue(playbookTitle, out var grounding) ? grounding : Fallback;

    /// <summary>Overall readiness for an opportunity from the readiness of its ideas.</summary>
    public static string SummariseReadiness(IEnumerable<string> readiness)
    {
        var values = readiness.ToList();
        if (values.Count == 0) return NeedsValidation;
        if (values.All(r => r == Ready)) return Ready;
        if (values.Any(r => r == Blocked)) return "Partially ready";
        return "Partially ready";
    }
}
