using IncidentIntelligence.Application.Models;

namespace IncidentIntelligence.Application.Analysis;

public sealed record InvestigationPlaybook(
    string IssueType,
    string ModuleKey,
    IReadOnlyList<string> Symptoms,
    string EscalationTeam,
    string EscalationCondition,
    string ExpectedOutcome,
    IReadOnlyList<OperationsInvestigationStepDto> Steps,
    IReadOnlyList<OperationsTechnicalEvidenceDto> TechnicalEvidence,
    Func<string, bool> Matches)
{
    public IReadOnlyList<OperationsScreenshotDto> Screenshots { get; init; } = [];
}

public static class InvestigationPlaybookCatalog
{
    private static readonly IReadOnlyList<InvestigationPlaybook> Playbooks =
    [
        new(
            "Site disabled in Add Site & Locations",
            "facility-badge-access",
            ["The site is disabled or unavailable in the Add Site & Locations dropdown."],
            "GPv2 Site Data Operations; Access Management for permission failures",
            "Escalate when Create permission is missing, the site or its location records are absent or inconsistent, or all associated locations are excluded despite valid source data.",
            "The user has the required access and at least one valid, eligible location for the site appears in the dropdown.",
            [
                Step(1, "Validation", "Confirm account, site, and Create permission",
                    "Identify the selected account and site, then verify the user's Create permission for both.",
                    "Separate an access restriction from a location-data issue.",
                    "The user has Create permission for this account and site.",
                    "Route the permission correction to Access Management; have the user retry after the change.",
                    "Continue to Inventory location validation."),
                Step(2, "Validation", "Find the affected site's Inventory record",
                    "In the account's Inventory location results, limit to records with a non-null LocationAPICode and identify the affected site's LocationId.",
                    "Establish the exact site record used by the location API.",
                    "The affected site has a matching LocationId and API code.",
                    "Send the account and site identifiers to Site Data Operations to correct or restore the Inventory record.",
                    "Use the site LocationId to find its associated locations."),
                Step(3, "Decision", "List locations associated with the site",
                    "Find records whose ParentLocationId equals the site's LocationId; retain the account context and non-null LocationAPICode filter.",
                    "Confirm the child locations the dropdown can evaluate.",
                    "One or more associated location records are returned.",
                    "Escalate the missing association to Site Data Operations and coordinate source-data correction.",
                    "Check each returned location's source and eligibility."),
                Step(4, "Decision", "Identify InSite and TelxSFDC location types",
                    "Treat LocationId values beginning with IS as InSite locations. For AccountSource containing TelxSFDC, verify the record is actually a TelxSFDC floor; source alone does not prove floor type.",
                    "Classify each location accurately before applying exclusions.",
                    "Each associated record has a verified location type and source.",
                    "Ask Site Data Operations to resolve ambiguous or inconsistent location classification.",
                    "Apply the location API exclusion rules."),
                Step(5, "Decision", "Apply the dropdown eligibility rules",
                    "Check InsiteLeasedSpace and floor type. The API excludes locations where InsiteLeasedSpace = 0 and locations confirmed as TelxSFDC floors.",
                    "Determine whether at least one associated location remains selectable.",
                    "At least one associated location is not excluded by either rule.",
                    "If all locations are excluded, verify the location exists in InSite for the account and route incorrect source flags or associations to Site Data Operations.",
                    "Retest the Add Site & Locations dropdown after authorized source-data correction."),
                Step(6, "Resolution", "Retest site selection",
                    "After access or Inventory data is corrected, reopen the request using the affected account and site.",
                    "Confirm the investigation fixed the original selection symptom.",
                    "The site and an eligible associated location can be selected.",
                    "Escalate with permission results, site LocationId, associated records, and exclusion findings.",
                    "Close when the site is selectable; otherwise use the escalation path.")
            ],
            [
                ..DatabaseCheck(
                    "Site visibility for a user",
                    "Confirm the affected site is included in the locations accessible to the user for the reported account.",
                    "Inventory: dbo.Site and dbo.AccountContactLocation",
                    "Confirm the expected SiteCode is returned and has a non-null LocationAPICode.",
                    "The expected site is returned for the account and user.",
                    "If absent, route the account/location association to the Database or Inventory team; if present but absent in GPv2, escalate to GPv2 L2.",
                    """
                    DECLARE @AccountNumber VARCHAR(255) = '<Account number>';
                    DECLARE @UserEmail VARCHAR(255) = '<User email>';

                    SELECT s.*
                    FROM dbo.Site s
                    WHERE s.Site_code IN (
                        SELECT DISTINCT acl.SiteCode
                        FROM dbo.AccountContactLocation(@AccountNumber, @UserEmail, NULL, NULL) acl
                        WHERE acl.LocationAPICode IS NOT NULL
                    );
                    """),
                ..DatabaseCheck(
                    "Site and child-location records",
                    "Check that Inventory has a site record and eligible location records associated with its LocationId.",
                    "Inventory: dbo.LocationList",
                    "Review LocationAPICode, LocationId, ParentLocationId, AccountSource, Code, and InsiteLeasedSpace.",
                    "The site and its expected child locations have matching IDs and non-null API codes.",
                    "Route missing or inconsistent source associations, lease flags, or location classifications to the Database or Inventory team.",
                    """
                    SELECT AccountSource, Code, LocationId, ParentLocationId, LocationAPICode,
                           InsiteLeasedSpace, DCIMEnabled
                    FROM dbo.LocationList('<Account number>')
                    WHERE LocationAPICode IS NOT NULL;
                    """)
            ],
            issue => Has(issue, "site", "location")
                    && Has(issue, "disabled", "unavailable", "not selectable", "cannot select", "can't select")
                    && Has(issue, "dropdown", "add site", "facility access", "select")),

        new(
            "Historical Service Tickets missing after account migration",
            "ticket-case-visibility",
            ["Eligible historical open or closed tickets are absent after migration.", "New tickets may appear duplicated."],
            "L3 / Service Ticket Development; L2 Support for validation",
            "Escalate when the source account and cases are valid but the account is missing from the Service Management Accounts container, synchronization logs show a migration gap, or duplicate tickets remain.",
            "The migrated account is present and eligible historical tickets appear once under the correct GPv2 account.",
            [
                Step(1, "Validation", "Capture account and affected cases",
                    "Record parent and child account identifiers, site or lease-space context, case numbers, creation dates, and the expected GPv2 account.",
                    "Scope the missing or duplicate tickets and distinguish pre-migration history.",
                    "The affected account and cases are identified, and the missing cases predate migration when reported as historical.",
                    "Clarify the account hierarchy, case identifiers, dates, and whether the symptom is missing or duplicate visibility.",
                    "Verify account status in each source system."),
                Step(2, "Validation", "Confirm the source account is active",
                    "Check that the affected account exists and is active in InSite, Telx SFDC, and GSN; confirm parent/child relationship and relevant lease spaces.",
                    "Establish that the source account is valid for ticket visibility.",
                    "The account is active in its applicable source systems with the expected hierarchy.",
                    "Route an inactive or inconsistent source account to the account-owning team before investigating GPv2 ticket storage.",
                    "Compare the ticket records with synchronization logs."),
                Step(3, "Verification", "Review ticket and synchronization errors",
                    "Check application logs for the affected account and cases, including account validation or synchronization errors such as an account being invalid or not found.",
                    "Locate the first failed account or ticket handoff.",
                    "Logs show successful processing or identify a specific failed account/ticket handoff.",
                    "Attach the relevant error and time to the L2/L3 investigation; do not infer that a case is absent from its source.",
                    "Check whether the account reached the ticket service store."),
                Step(4, "Decision", "Verify the Service Management Accounts record",
                    "In the Service Management Cosmos DB Accounts container, search for the affected account and verify the account record exists.",
                    "Determine whether ticket import is blocked by a missing account record.",
                    "The account exists in the container and is associated with the expected hierarchy.",
                    "If it is missing, raise a suspected migration gap to L3/Development for account import and historical ticket synchronization.",
                    "If present, have L2/L3 trace the affected case synchronization rather than reimporting blindly."),
                Step(5, "Resolution", "Validate import and ticket visibility",
                    "After the owning team completes an authorized import or synchronization, refresh GPv2 and check the same cases under the correct account.",
                    "Verify recovery against the original ticket list.",
                    "Eligible historical tickets are visible under the correct account without new duplicates.",
                    "Escalate remaining missing or duplicate cases with account, case dates, log findings, and container validation.",
                    "Document the confirmed migration gap or the source-system eligibility result.")
            ],
            [],
            issue => Has(issue, "historical", "history", "old ticket", "old tickets")
                    && Has(issue, "missing", "not visible", "not displaying", "absent")
                    && Has(issue, "migration", "migrated", "after migration", "account")),

        new(
            "Customer Care sites stuck loading",
            "site-location",
            ["The portal freezes or stays loading after Customer Care is selected under Service Tickets.", "A Service Ticket or cross-connect correction cannot be submitted.", "The Locations API may return successfully while the expected location data is absent."],
            "CSM and Inventory / InSite / GSN source-data owners; Development if the symptom persists after correction",
            "Escalate to Development when source location and lease-space associations are valid and the API/UI still fails; route missing associations to the CSM and source-system owners first.",
            "At least one required location/lease-space association is present and Customer Care loads so the user can submit the request.",
            [
                Step(1, "Validation", "Reproduce in the affected account and site",
                    "Use the affected user's context; select Service Tickets > Customer Care and record the site, request type, and point where loading stalls.",
                    "Confirm the failure is tied to Customer Care location loading.",
                    "The stuck-loading symptom is reproducible for the affected account/site.",
                    "Collect the user context, account, site, and request type before proceeding.",
                    "Inspect the Locations API response and application logs."),
                Step(2, "Verification", "Compare API locations with the expected site",
                    "Check whether the Locations API returns the affected site's expected locations and review application logs for related errors.",
                    "Separate a failed API call from a successful response with missing source data.",
                    "The response includes the expected site/location records, or a specific API/log failure is identified.",
                    "If the API or logs show an application failure, send that evidence to Development; if data is absent, verify source associations.",
                    "Check location and lease-space associations in source systems."),
                Step(3, "Validation", "Verify source location and lease-space associations",
                    "Check the account and site in InSite and GSN, and TelxSFDC where applicable, for associated locations and active lease spaces.",
                    "Confirm the source systems contain the associations needed to populate Customer Care.",
                    "At least one valid location/lease-space association exists for the site.",
                    "Ask the CSM to coordinate correction with the Inventory and relevant source-system teams.",
                    "Retest after source data is corrected."),
                Step(4, "Resolution", "Retest location loading and submission",
                    "After the source association is corrected, reopen Customer Care and verify locations load; submit or validate the original Service Ticket/cross-connect flow.",
                    "Confirm both location display and request completion.",
                    "Locations load and the user can proceed with the expected request.",
                    "If associations are present but loading still fails, escalate API/log evidence to Development.",
                    "Record the source-data correction or the remaining application failure.")
            ],
            [
                ..DatabaseCheck(
                    "Customer Care account locations",
                    "Check whether the user's account has accessible site and location associations when Customer Care is stuck loading.",
                    "Inventory: dbo.AccountContactLocation and dbo.LocationList",
                    "Review SiteCode, location hierarchy, LocationAPICode, and account association for the reported site.",
                    "The expected site and at least one valid location association are returned.",
                    "If source rows are missing, route to the Database or Inventory team; if data is present and the API/UI still fails, escalate to GPv2 Development with sanitized API/log evidence.",
                    """
                    DECLARE @AccountNumber VARCHAR(255) = '<Account number>';
                    DECLARE @UserEmail VARCHAR(255) = '<User email>';

                    SELECT *
                    FROM dbo.AccountContactLocation(@AccountNumber, @UserEmail, NULL, NULL);
                    """),
                ..DatabaseCheck(
                    "Location records for the account",
                    "Review the account's location records and required identifiers independently of the portal display.",
                    "Inventory: dbo.LocationList",
                    "Review LocationLevel, LocationId, ParentLocationId, LocationAPICode, CustomerKnownName, InsiteLeasedSpace, Demarcation, and DCIMEnabled.",
                    "The reported location is associated with the account and contains the expected hierarchy and API code.",
                    "Coordinate missing or incorrect source location data with the Database or Inventory team.",
                    """
                    SELECT Account, OwnerAccountCode, AccountSource, Code, Flag, LocationLevel,
                           LocationId, ParentLocationId, LocationAPICode, CustomerKnownName,
                           InsiteLeasedSpace, Demarcation, DCIMEnabled, AccountName, Comment
                    FROM dbo.LocationList('<Account number>')
                    WHERE LocationAPICode IS NOT NULL;
                    """)
            ],
            issue => Has(issue, "customer care", "launchpad")
                    && Has(issue, "loading", "stuck", "freeze", "freezes", "locations")),

        new(
            "GUM-to-legacy permission export mismatch",
            "roles-permissions",
            ["Permissions assigned in GUM are missing or incorrect in Telx, EDS, InSite, or GSN."],
            "L3 Support / User Management Export",
            "Escalate to L3 when the target permissions still differ from GUM after an authorized export retry and post-export validation.",
            "The affected legacy system reflects the user's intended GUM permissions.",
            [
                Step(1, "Validation", "Scope the permission mismatch",
                    "Capture the affected user's email, account number, target legacy system, and exact missing or incorrect permission.",
                    "Compare the user's current permissions in GUM and the target system for the same account.",
                    "The user, account, target system, and permission difference are confirmed.",
                    "Obtain the missing scope details before triggering or escalating an export.",
                    "Determine whether the source or export handoff is wrong."),
                Step(2, "Decision", "Compare GUM source permissions with target permissions",
                    "Review the user's GUM permissions for the account and compare each relevant permission with what the target legacy system displays.",
                    "Confirm this is an export/synchronization mismatch, not an incorrect GUM assignment.",
                    "GUM has the expected permissions and the target system is missing or differs.",
                    "If GUM itself is incorrect, route to the role/permission owner to correct the source assignment.",
                    "For a confirmed export mismatch, retry the documented user export if authorized."),
                Step(3, "Resolution", "Re-trigger the user export when authorized",
                    "Using the approved User Management Contact Updated Service Bus topic and access process, send the affected account number and user email to initiate export.",
                    "Request processing of the current source authorization state.",
                    "The export message is accepted and processing starts.",
                    "If the message cannot be safely or successfully submitted, escalate to the export owner with the mismatch evidence.",
                    "Wait for processing, then compare the target permissions again."),
                Step(4, "Verification", "Verify exported permissions",
                    "After processing, reopen the affected legacy system and compare the user's account-level permissions with GUM.",
                    "Confirm the target has received the source authorization state.",
                    "The target permissions now match GUM.",
                    "Send the user/account, target system, mismatch, export attempt, and post-export result to L3 Support.",
                    "Close only after the permission change is verified in the target system.")
            ],
            [
                ..DatabaseCheck(
                    "GUM account authorization",
                    "Confirm the user's GUM account association and source permissions before diagnosing an export mismatch.",
                    "GUM: dbo.vAccountAuthorisations",
                    "Review the user's account association, role, permission, and active access status.",
                    "GUM contains the expected active account authorization and permission.",
                    "If GUM is wrong, route to the User Management/access owner; if GUM is correct but the target is wrong, continue with export validation.",
                    """
                    SELECT *
                    FROM dbo.vAccountAuthorisations
                    WHERE EmailAddress = '<User email>';
                    """),
                Evidence("Export Message Fields", "{\n  \"AccountNumber\": \"<affected account number>\",\n  \"Email\": \"<affected user email>\"\n}", "json"),
                Evidence("Export Topic Reference", "User Management Contact Updated topic; required fields: AccountNumber and Email. Use only the approved environment, permissions, and support procedure.", "text")
            ],
            issue => Has(issue, "gum", "user management")
                    && !Has(issue, "migration", "migrated", "import")
                    && Has(issue, "export", "legacy", "not reflected", "not synchronized", "synchronization", "syncing", "sync", "missing permission", "incorrect permission")
                    && Has(issue, "permission", "authorization")),

        new(
            "User migration or import eligibility mismatch",
            "account-migration",
            ["A user is missing from GUM, imported unexpectedly, has a missing account/permission association, or has an incorrect imported name or phone."],
            "User Management Migration / Import team; source-system owner for source-data corrections",
            "Escalate when the user meets all applicable source-specific eligibility rules but is absent/incorrect, an excluded user was imported, an eligible association/permission is missing, or a profile value violates the documented conflict rules.",
            "The user's import state, account associations, permissions, and profile fields match the applicable source-specific migration rules.",
            [
                Step(1, "Validation", "Identify migration scope and source",
                    "Capture user email, account ID, migration status/date, source portal (GSN, InSite 1.0, TelxSFDC, or EDS), and the exact missing, unexpected, association, permission, name, or phone symptom. Compare source extract, migration result, and GUM record.",
                    "Select the correct eligibility and profile rules before judging the result.",
                    "The source system and expected versus actual GUM state are established.",
                    "Confirm whether the account migrated and locate the matching pre-migration source record.",
                    "Check email/account exclusions first."),
                Step(2, "Decision", "Check email and account exclusion rules",
                    "Check the email against the documented excluded domains: @noreply.interxion.com, @ixnoreply.com, @interxion.com, @noreply.com, @noreply.interxion.co, @noreply.interxion.c, @no-reply.interxion.com, @interxion.de, @noreplay.inter, @noreply.interxi, @aqovia.com, and @telx.com. Also check the additional @digitalrealty.com customer-account exclusion.",
                    "Determine whether migration is intentionally blocked before checking permissions.",
                    "The email/account is not excluded, or the absence is confirmed as expected by the exclusion rule.",
                    "If excluded, document expected behavior; if not, continue with the identified source system's eligibility checks.",
                    "Apply the appropriate source-system branch."),
                Step(3, "Validation", "Validate source-specific user and account eligibility",
                    "GSN: user active, account source, and at least one authorization/contact flag mapped to a GUM role; only emergency/maintenance contacts qualify when accountSource is not EMEASFDC; permanent_access alone does not map; inactivity over 120 days excludes. InSite: active contact, mapped Customer Contact List role, active Scale/HyperScale leased space, and last Scale login within 13 months. TelxSFDC: portal role is neither blank nor Deactivate, a right maps to GUM, customer type is not inactive, location active, and MPP Excluded is false for account and sales account; removed rights mean ACTIVE when false, SUSPENDED within 90 days, and no import after 90 days. EDS: user active; active association qualifies, suspended association qualifies only within 90 days; active users with only user flags receive the default User role.",
                    "Apply the source-specific rules rather than assuming a legacy Active flag alone guarantees migration.",
                    "At least one valid account association and mapped authorization qualifies, and no applicable source exclusion blocks import.",
                    "If an eligibility rule excludes the user, document expected behavior. If eligible source data is missing from GUM or an ineligible user was imported, capture the failing criterion and escalate to Migration.",
                    "For eligible users, compare imported profile fields."),
                Step(4, "Decision", "Resolve imported name conflicts",
                    "For first/last name, compare nonblank values from Global SSO and contributing portals whose authorizations were imported. Use the most recently updated value; dated sources outrank undated values. Timestamped sources: EDS, InSite, Global SSO, GPv2; undated sources: TelxSFDC and GSN.",
                    "Confirm the imported name follows the documented source precedence.",
                    "The imported name matches the most recently updated nonblank source value.",
                    "Escalate a mismatch with source values, timestamps, and expected versus imported name.",
                    "Validate phone formatting and source conflicts."),
                Step(5, "Decision", "Resolve phone-number conflicts",
                    "Collect phone numbers from contributing portals and validate E.164 including country code. Blank or country-code-free values are invalid. No valid values, or multiple values normalizing to the same E.164 value, resolve to +0000000000; exactly one valid value is used.",
                    "Determine the expected phone value using the KB's normalization cases.",
                    "The GUM phone matches the single valid value or the documented +0000000000 fallback.",
                    "If multiple valid numbers normalize to different values, confirm conflict handling with Migration; escalate if the imported value differs from the confirmed rule.",
                    "Close expected exclusions or escalate a verified migration/profile defect."),
                Step(6, "Escalation", "Send migration evidence to the owning team",
                    "Include user email, account ID, source portal, migration status, relevant source extract, eligibility and permission checks, activity dates, and expected versus actual GUM state; attach relevant logs/screenshots through approved channels.",
                    "Give the migration owner enough evidence to reproduce the rule mismatch.",
                    "The issue is confirmed as expected behavior or the Migration team accepts a rule/record discrepancy for correction.",
                    "Escalate eligible-but-missing users, imported exclusions, missing eligible associations/permissions, or profile values that violate the documented rules.",
                    "Record the verified eligibility outcome or the confirmed correction.")
            ],
            [],
            issue => Has(issue, "user", "users")
                    && Has(issue, "migration", "import", "migrated")
                    && Has(issue, "missing", "unexpected", "association", "profile", "phone", "name", "eligibility", "not imported", "incorrect")),

        new(
            "Account migration status or Inventory record missing",
            "account-migration",
            ["An account is missing from GPv2 or Inventory after migration, or its GUM import status is failed or incomplete."],
            "Migration team for GUM import status; Database / Inventory team for the Inventory account record",
            "Escalate when the account is expected to be migrated but is absent from GUM or Inventory, or the import status is not successful.",
            "GUM shows a successful account migration and Inventory contains the expected account and hierarchy.",
            [
                Step(1, "Validation", "Capture account migration details",
                    "Record the affected account number, expected migration window, current GPv2 behavior, and whether the account is missing from GUM, Inventory, or both.",
                    "Separate an incomplete source import from an Inventory account-data issue.",
                    "The account identifier and the system where it is missing are confirmed.",
                    "Confirm the account number and migration timing before database validation.",
                    "Check the GUM migration status."),
                Step(2, "Decision", "Verify GUM import status",
                    "Ask an authorized Database team member to check the account's GUM ImportStatus and migration timestamps.",
                    "Confirm whether the account import completed successfully.",
                    "A matching GUM account is present with ImportStatus = Success.",
                    "If absent or not successful, coordinate with the Migration team and check the migration status dashboard.",
                    "If GUM is successful, verify the Inventory account record."),
                Step(3, "Verification", "Verify the Inventory account",
                    "Ask the Database / Inventory team to confirm the account exists in Inventory and review its account number, name, ID, and parent account if applicable.",
                    "Determine whether the account data reached Inventory with the expected hierarchy.",
                    "The expected Inventory account and parent relationship are present.",
                    "If missing or inconsistent, route the findings to the Database / Inventory team.",
                    "Compare account hierarchy and portal visibility."),
                Step(4, "Resolution", "Confirm account visibility in GPv2",
                    "After the owning team confirms or corrects the source records, refresh GPv2 and verify the account is available in the expected workflow.",
                    "Validate the user-facing result after source-data confirmation.",
                    "The account is visible under the expected hierarchy.",
                    "If GUM and Inventory are correct but GPv2 remains incorrect, escalate to GPv2 L2 with sanitized validation results.",
                    "Record the migration and Inventory outcomes.")
            ],
            [
                ..DatabaseCheck(
                    "GUM account migration status",
                    "Check whether the account import completed and when migration started or finished.",
                    "GUM: dbo.Account",
                    "Review EXT_AccountID, ImportStatus, StatusUpdatedDT, MigrationStartDT, and MigrationEndDT.",
                    "The account is found and ImportStatus = Success.",
                    "An absent or unsuccessful migration belongs with the Migration team; reference the status dashboard.",
                    """
                    SELECT EXT_AccountID, ImportStatus, StatusUpdatedDT,
                           MigrationStartDT, MigrationEndDT
                    FROM dbo.Account
                    WHERE EXT_AccountID = '<Account number>';
                    """),
                ..DatabaseCheck(
                    "Inventory account record",
                    "Confirm the account is present in Inventory and identify its hierarchy.",
                    "Inventory: InventoryService.dbo.Account",
                    "Review AccountNr_code, account name, account ID, and parent account if applicable.",
                    "The expected account record exists with the correct parent relationship.",
                    "Route a missing or inconsistent Inventory record to the Database / Inventory team.",
                    """
                    SELECT *
                    FROM InventoryService.dbo.Account
                    WHERE AccountNr_code = '<Account number>';
                    """)
            ],
            issue => Has(issue, "account")
                    && Has(issue, "migration", "migrated", "import")
                    && Has(issue, "missing", "failed", "incomplete", "status", "not found", "not visible")),

        new(
            "Portal Access hierarchy checkboxes disabled",
            "roles-permissions",
            ["All Portal Access location checkboxes are disabled, or one or more individual locations cannot be selected/cleared."],
            "Global Administrator for own-profile restriction; User Management / Role owner for account or role configuration",
            "Escalate when the checkbox state contradicts the own-profile, account privilege, selected-role, and location isAssignable rules.",
            "The disabled state is explained by an intended rule, or the authorized user can edit locations after the responsible access/role configuration is corrected.",
            [
                Step(1, "Decision", "Determine whether all or only some locations are disabled",
                    "In User Management > Portal Access, check whether the entire hierarchy is read-only or only specific location nodes are disabled.",
                    "Choose the whole-tree or individual-location decision path.",
                    "The affected scope is clear.",
                    "Record the affected profile, account, role, and disabled nodes.",
                    "For all nodes, check self-edit and account privileges; for some nodes, inspect that location's assignability."),
                Step(2, "Decision", "Check whether the user is editing their own profile",
                    "Compare the logged-in user with the profile being edited.",
                    "Determine whether the hierarchy is read-only by design.",
                    "The user is editing another profile, or the own-profile restriction is identified.",
                    "For own-profile editing, explain the restriction and direct the caller to a Global Administrator.",
                    "For another profile, verify account-level privileges."),
                Step(3, "Validation", "Verify account-level User Management privileges",
                    "For the account, confirm the editor has Create, Update, and Approve privileges for the User Management - User permission.",
                    "Check the specific privileges required to edit Portal Access.",
                    "All required account privileges are assigned.",
                    "If any are missing, direct the caller to request the required permissions from the access owner.",
                    "Inspect the selected role's permissions."),
                Step(4, "Decision", "Check role permissions and location scope",
                    "Inspect the selected role's permissions. If it has no permissions, Portal Access checkboxes are disabled. If all role permissions have isNonLocation = true, Global access is selected and the entire location hierarchy is intentionally disabled.",
                    "Determine whether the selected role supports per-location access.",
                    "The role has location-scoped permissions, or the disabled tree is confirmed expected for a non-location role.",
                    "For a role with no permissions, ask the role owner to assign the appropriate permissions. For a non-location role, explain that individual locations cannot be assigned.",
                    "If only some locations are disabled, inspect each affected node."),
                Step(5, "Verification", "Check individual location assignability",
                    "For each affected location, inspect the Portal Access hierarchy response from the usermanagement-ag GetRoleInventory request and read isAssignable.",
                    "Confirm whether that location can be assigned independently of the whole-tree rules.",
                    "isAssignable = true; the location-level rule does not explain the disabled state.",
                    "If isAssignable = false, explain that the location is not assignable and route data/configuration questions to the role or Inventory owner.",
                    "If assignable but still disabled, return to the whole-tree checks and escalate with the role and node evidence.")
            ],
            [
                Evidence("Role Permission Validation", "In browser Developer Tools, inspect GET /roles and the selected role's permissions. Check is_non_location for every permission; the tree is a non-location role when all values are true.", "text"),
                Evidence("Location Assignability Validation", "Inspect the usermanagement-ag request with operationName GetRoleInventory and check isAssignable on the affected location node.", "text")
            ],
            issue => Has(issue, "portal access", "hierarchy")
                    && Has(issue, "checkbox", "check box", "location tree")
                    && Has(issue, "disabled", "cannot edit", "can't edit", "cannot select", "can't select")),

        new(
            "New Permanent Badge request flow",
            "facility-badge-access",
            ["A New Permanent Badge request cannot be submitted, or its Work Order, location approval, or ticket status does not reach the expected state."],
            "GPv2 Facility Access Ops; InSite 1.0 / ServiceNow fulfillment owner for Work Order issues",
            "Escalate when an authorized submission does not create exactly one Work Order, auto-approve it, approve all selected locations, or move the Facility Access ticket to In Progress.",
            "One authorized request produces one automatically approved Work Order, all selected locations show Approved, and the ticket shows In Progress.",
            [
                Step(1, "Validation", "Confirm request type and category",
                    "In the Launchpad Facility Access service, select Request Type Permanent Badge and Category New Badge.",
                    "Ensure the request follows the documented New Permanent Badge workflow.",
                    "Both request fields match the permanent-badge path.",
                    "Correct the request type/category before submission.",
                    "Validate badge-holder details and dates."),
                Step(2, "Validation", "Validate badge holder and access scope",
                    "Enter the holder's name, email, company, start/end dates, site, and the corresponding locations under that site.",
                    "Confirm the request targets the intended person and location scope.",
                    "All required details and the selected site/location are correct.",
                    "Correct missing or mismatched details and recheck site/location availability.",
                    "Confirm the submitter's approval permission."),
                Step(3, "Decision", "Verify submitter Approval permission",
                    "Check that the submitting user has Approval permission for the Facility Access request.",
                    "Confirm the request is submitted by an authorized user.",
                    "The submitter has Approval permission.",
                    "Route the access change to the permission owner before submitting.",
                    "Submit through the documented flow."),
                Step(4, "Verification", "Confirm Work Order and automatic approval",
                    "After submission, verify exactly one Work Order was created in InSite 1.0 / ServiceNow and that it is automatically approved.",
                    "Check the fulfillment handoff and approval state.",
                    "One Work Order exists and is approved.",
                    "If absent, duplicated, or not approved, capture the request reference and route to Facility Access / fulfillment owners.",
                    "Check selected-location and ticket statuses."),
                Step(5, "Resolution", "Verify location and ticket statuses",
                    "Check every selected location is Approved and the Facility Access ticket is In Progress.",
                    "Confirm the full expected post-submission state.",
                    "All selected locations are Approved and the ticket is In Progress.",
                    "Escalate the first status that differs with the request and Work Order evidence.",
                    "Close when the Work Order and all expected statuses are confirmed.")
            ],
            [],
            issue => Has(issue, "permanent badge", "new badge")
                    && Has(issue, "facility access", "badge", "work order", "ticket", "request")),

        new(
            "Account Switcher visibility or authorization",
            "roles-permissions",
            ["An account is missing from the Account Switcher, an invalid/unauthorized account is visible, or switching accounts does not refresh the session context."],
            "Inventory Team for account/hierarchy/lease data; SSO / Authorization Services for token/access; GPv2 team for UI/session behavior",
            "Escalate when visibility conflicts with deletion, allowed account type, active leased-space hierarchy, or the SSO authorization decision; route null lease flags to Inventory for correction.",
            "Only authorized, valid account types with eligible active leased-space hierarchy are shown, and selecting an account refreshes the session context.",
            [
                Step(1, "Validation", "Check user authorization and token",
                    "Verify SSO token validation for the affected user and account; when switching, confirm the selected account is sent to SSO and a new authorized token is issued.",
                    "Separate authorization/token failure from account eligibility.",
                    "The token is valid and the user is authorized for the requested account.",
                    "Route token, access, or account authorization failures to SSO / Authorization Services.",
                    "Check the account's Inventory hierarchy and eligibility."),
                Step(2, "Validation", "Verify account record and type",
                    "Confirm the account exists in Inventory, DELETED_IND = 0, and type is Customer, Sub-customer, or Operational Parent.",
                    "Apply the explicit account record filters.",
                    "The account exists, is not deleted, and has an allowed type.",
                    "Send deleted, missing, or invalid-type records to the Inventory owner; do not treat them as eligible.",
                    "Evaluate active leased-space eligibility across the hierarchy."),
                Step(3, "Decision", "Evaluate active leased space and child accounts",
                    "Check the account's active leased space and its child hierarchy. A parent/middle account with no direct leased space is included when a child has active leased space; a leaf with none is excluded.",
                    "Determine whether the account qualifies through itself or an eligible descendant.",
                    "The account has active leased space or a child/descendant with active leased space.",
                    "If no active leased space exists anywhere in the hierarchy, the account is correctly hidden. If lease flags are null/unknown, ask Inventory to identify and correct the records.",
                    "For eligible accounts, validate switch and refresh behavior."),
                Step(4, "Verification", "Confirm selected-account session refresh",
                    "Select an eligible alternate account and verify SSO authorizes it, issues a new token, and the portal reloads data using the selected account context.",
                    "Ensure the UI did not retain the previous account's data.",
                    "The displayed hierarchy and portal data match the newly selected account.",
                    "If authorization succeeds but portal data remains stale, escalate to the GPv2 team with token/account-switch timing and the observed context.",
                    "Record whether the result is expected filtering, source data, authorization, or UI state.")
            ],
            [
                ..DatabaseCheck(
                    "Account hierarchy",
                    "Trace parent and child account relationships when an account is missing from the switcher or the hierarchy looks incomplete.",
                    "Inventory: dbo.AccountListMaster",
                    "Review each account name, identifier, and hierarchylevel.",
                    "The expected parent and child accounts appear at the correct hierarchy levels.",
                    "Route missing or incorrect account relationships to the Database / Inventory team.",
                    """
                    SELECT *
                    FROM dbo.AccountListMaster('<Account number>', 1, 1)
                    ORDER BY hierarchylevel;
                    """),
                ..DatabaseCheck(
                    "Authorized account",
                    "Confirm the user is authorized for the requested account.",
                    "GUM / Inventory authorization function: dbo.AuthorizedAccount",
                    "Check that the requested account and user return an active authorization.",
                    "The expected authorized account is returned.",
                    "Route an authorization discrepancy to the access owner; if the authorization is valid but switching fails, send sanitized token and UI evidence to the GPv2 / SSO team.",
                    """
                    SELECT *
                    FROM dbo.AuthorizedAccount('<Account number>', '<User email>');
                    """),
                ..DatabaseCheck(
                    "Account-to-location leaf records",
                    "Use this additional check when account eligibility or the account-to-location association remains unclear.",
                    "Inventory: dbo.AccountLocationLeaf",
                    "Review the account's leaf-level location associations.",
                    "The expected account-to-location leaf records are present.",
                    "Route missing or incorrect leaf associations to the Database / Inventory team.",
                    """
                    SELECT *
                    FROM dbo.AccountLocationLeaf
                    WHERE AccountNr_Code = '<Account number>';
                    """)
            ],
            issue => Has(issue, "account switcher", "switch account", "account visibility", "account not visible")
                    && Has(issue, "account", "switcher", "visible", "missing", "unauthorized", "lease", "leased space", "token")),

        new(
            "User cannot access an account, site, or location",
            "roles-permissions",
            ["A user has an account but cannot access the expected account, site, or location in GPv2."],
            "Database / Inventory team for source associations; User Management / Access owner for permissions; GPv2 L2 for portal-only discrepancies",
            "Escalate when the source account association, authorization, location hierarchy, or hasPermission value is missing or differs from the expected access.",
            "The user is authorized for the account and the expected site/location appears in the user's accessible hierarchy.",
            [
                Step(1, "Validation", "Capture user, account, and expected access",
                    "Record the affected user email, account number, expected site/location, required service permission, and what GPv2 currently displays.",
                    "Make sure the database checks use the same user and account context as the reported issue.",
                    "The expected account and location scope is clear.",
                    "Confirm the user email, account number, and exact missing site/location before escalation.",
                    "Check the user's GUM authorization."),
                Step(2, "Decision", "Verify the user's GUM authorization",
                    "Ask the authorized Database team to confirm the user exists, the expected account is associated, the role/permission is present, and access is active.",
                    "Separate a missing source permission from an Inventory location issue.",
                    "GUM shows the expected active account association and required permission.",
                    "If incorrect, route to User Management / Access owner for correction; do not infer Inventory is at fault.",
                    "If GUM is correct, check Inventory authorization."),
                Step(3, "Validation", "Check authorized account and accessible locations",
                    "Have the Database team verify account authorization and query the locations returned for this user and account.",
                    "Determine whether the expected site and location are in the user's source-accessible scope.",
                    "The authorized account and expected location are returned.",
                    "Route missing account or location associations to Database / Inventory; route permission differences to the access owner.",
                    "Check the portal hierarchy permission."),
                Step(4, "Verification", "Verify portal hierarchy permission",
                    "Check the user's portal hierarchy for the expected location and confirm hasPermission is 1.",
                    "Confirm the source permission agrees with the expected portal visibility.",
                    "The expected location is present with hasPermission = 1.",
                    "If source results and permissions are correct but GPv2 still hides the location, escalate to GPv2 L2 with sanitized findings.",
                    "Record each validated source and the remaining discrepancy.")
            ],
            [
                ..DatabaseCheck(
                    "GUM user authorization",
                    "Check the user's account association, assigned role, required permission, and active access.",
                    "GUM: dbo.vAccountAuthorisations",
                    "Filter by EmailAddress; review user, account, role, permission, and active status.",
                    "The expected account and permission are associated with the user and active.",
                    "If incorrect, route to the User Management / Access owner for correction.",
                    """
                    SELECT *
                    FROM dbo.vAccountAuthorisations
                    WHERE EmailAddress = '<User email>';
                    """),
                ..DatabaseCheck(
                    "Authorized account",
                    "Confirm the user is authorized for the reported account.",
                    "Authorization function: dbo.AuthorizedAccount",
                    "Check whether the requested account is returned for the user.",
                    "The expected account is returned with an active authorization.",
                    "Route missing authorization to the access owner.",
                    """
                    SELECT *
                    FROM dbo.AuthorizedAccount('<Account number>', '<User email>');
                    """),
                ..DatabaseCheck(
                    "Locations accessible to the user",
                    "List the site and location associations available to this user under the reported account.",
                    "Inventory: dbo.AccountContactLocation",
                    "Review SiteCode, FloorCode, RoomCode, CageCode, RowCode, CabinetCode, PanelCode, LocationID, ParentLocationID, LocationAPICode, CustomerKnownName, and DCIMEnabled.",
                    "The expected site/location is returned for the user and account.",
                    "If absent, investigate the user-location association or permission with Database / Inventory and the access owner.",
                    """
                    DECLARE @AccountNumber VARCHAR(255) = '<Account number>';
                    DECLARE @UserEmail VARCHAR(255) = '<User email>';

                    SELECT *
                    FROM dbo.AccountContactLocation(@AccountNumber, @UserEmail, NULL, NULL);
                    """),
                ..DatabaseCheck(
                    "Portal access hierarchy",
                    "Compare the portal hierarchy with the user's expected location access.",
                    "Inventory authorization function: dbo.UserManagementHierarchy",
                    "Review Location_Name, parentSecId, level, leased, hasPermission, and AccountSource.",
                    "The expected location appears with hasPermission = 1.",
                    "If hasPermission is 0, investigate the permission/association; if correct in source but missing in GPv2, escalate to GPv2 L2.",
                    """
                    SELECT secId, code, Location_Name, flag, parentSecId,
                           customerKnownSpaceName, [level], [description], leased,
                           hasPermission, AccountSource
                    FROM dbo.UserManagementHierarchy(
                        '<Account number>',
                        '<User email>',
                        NULL
                    )
                    ORDER BY [level];
                    """)
            ],
            issue => Has(issue, "user", "user's", "user has")
                    && Has(issue, "site", "location", "account")
                    && !Has(issue, "dcim")
                    && Has(issue, "cannot access", "can't access", "cannot see", "can't see", "not visible", "missing access", "visibility")),

        new(
            "DCIM location information missing",
            "site-location",
            ["A user can access a location, but its DCIM information is missing or unavailable in GPv2."],
            "Database / Inventory team to verify location flags; DCIM source-system owner for configuration; GPv2 L2 for portal-only issues",
            "Escalate when the expected location is absent from the user's account-location results or is not configured with DCIMEnabled = 1.",
            "The expected user-accessible location is returned with DCIMEnabled = 1 and its DCIM information is visible in GPv2.",
            [
                Step(1, "Validation", "Capture account, user, and location",
                    "Record the account number, user email, exact site/location, and which DCIM information is missing.",
                    "Keep the database check scoped to the affected user's access.",
                    "The account, user, and expected location are identified.",
                    "Confirm the precise location identifier and user/account context.",
                    "Check the user's account-location results."),
                Step(2, "Decision", "Verify the location is accessible to the user",
                    "Ask the authorized Database team to check whether the expected location is returned for this account and user.",
                    "Separate a missing access association from a DCIM configuration flag.",
                    "The expected location is returned for the user.",
                    "If not returned, investigate the account/location association or permission with Database / Inventory and the access owner.",
                    "Check the location's DCIM flag."),
                Step(3, "Verification", "Check DCIM configuration",
                    "Review DCIMEnabled for the expected location in the user's account-location results.",
                    "Confirm the location is configured to provide DCIM information.",
                    "The location is returned with DCIMEnabled = 1.",
                    "If the flag is 0, ask the source-system owner to validate DCIM configuration; if enabled but absent from GPv2, escalate to GPv2 L2.",
                    "Retest the same location in GPv2 after any authorized correction.")
            ],
            [
                ..DatabaseCheck(
                    "DCIM-enabled locations accessible to the user",
                    "Check whether the expected location is in the user's accessible account locations and is configured for DCIM.",
                    "Inventory: dbo.AccountContactLocation",
                    "Review LocationAPICode, LocationID, ParentLocationID, CustomerKnownName, and DCIMEnabled.",
                    "The expected location is returned with DCIMEnabled = 1.",
                    "A missing row points to account/location access; DCIMEnabled = 0 points to source configuration; source-correct results with a GPv2 display issue go to GPv2 L2.",
                    """
                    DECLARE @AccountNumber VARCHAR(255) = '<Account number>';
                    DECLARE @UserEmail VARCHAR(255) = '<User email>';

                    SELECT *
                    FROM dbo.AccountContactLocation(@AccountNumber, @UserEmail, NULL, NULL)
                    WHERE DCIMEnabled = 1;
                    """)
            ],
            issue => Has(issue, "dcim")
                    && Has(issue, "location", "site", "information", "data")
                    && Has(issue, "missing", "not visible", "unavailable", "not enabled", "not configured")),

        new(
            "TelxSFDC case record type blocks ticket details",
            "ticket-case-visibility",
            ["Ticket details are missing in GPv2 even though the case exists in Telx SFDC.", "Workato returns 404 Invalid Case Number while retrieving the case."],
            "Telx SFDC case owner for authorized record-type correction; Workato team for job/API failures",
            "Escalate to Workato when the source case exists with the required TST Case record type but retrieval still fails; route record-type changes only through an authorized source-system owner.",
            "The case has the required TST Case record type, Workato retrieves it, and its ticket details display in GPv2.",
            [
                Step(1, "Validation", "Confirm the case exists in Telx SFDC",
                    "Search Telx SFDC using the affected case number and confirm the exact source case exists.",
                    "Avoid treating a GPv2 or API 404 as proof that the source case is absent.",
                    "The case exists and matches the reported account/site.",
                    "If no matching case exists, correct the case identifier or route to the source case owner.",
                    "Compare the retrieval response and logs."),
                Step(2, "Verification", "Confirm the Workato retrieval error",
                    "Review the relevant Workato/API response and application logs for 404 Invalid Case Number and a failed case retrieval job.",
                    "Confirm the failure is in the integration lookup path.",
                    "The reported failed retrieval and error are confirmed, or another specific error is identified.",
                    "For a different integration failure, send the error and job context to Workato.",
                    "If Invalid Case Number occurs despite an existing case, check record type."),
                Step(3, "Decision", "Check the TelxSFDC Case Record Type",
                    "Inspect the affected source case's Case Record Type and compare it with the required value TST Case.",
                    "Verify the precise condition used by the Workato job.",
                    "The source case record type is TST Case.",
                    "If it differs, request correction from an authorized source-system owner under the applicable business process; do not make an unauthorized record change.",
                    "Retry case retrieval after an authorized correction."),
                Step(4, "Resolution", "Recheck case retrieval and GPv2 display",
                    "After record-type correction, retry or validate retrieval, confirm Workato returns the case, and ask the caller to confirm ticket details display in GPv2.",
                    "Verify the full source-to-portal outcome.",
                    "Workato retrieves the case and GPv2 displays the ticket details.",
                    "If the record type is correct but retrieval still fails, escalate to Workato with the response, logs, case identifier, and validation result.",
                    "Close only after the portal display is confirmed.")
            ],
            [
                Evidence("API Response Pattern", "404 response: Invalid Case Number. A 404 does not prove the case is absent from Telx SFDC; verify the source case and its record type.", "text")
            ],
            issue => Has(issue, "case record type", "tst case", "invalid case number", "case exists")
                    && Has(issue, "ticket", "case", "display", "missing", "not visible", "404")),
    ];

    public static InvestigationPlaybook? Find(string issue)
    {
        var normalized = issue.Trim().ToLowerInvariant();
        return Playbooks.FirstOrDefault(playbook => playbook.Matches(normalized));
    }

    public static IReadOnlyList<string> ForModule(string moduleKey)
        => Playbooks
            .Where(playbook => string.Equals(playbook.ModuleKey, moduleKey, StringComparison.OrdinalIgnoreCase))
            .Select(playbook => playbook.IssueType)
            .ToArray();

    private static OperationsInvestigationStepDto Step(
        int number,
        string phase,
        string title,
        string detail,
        string purpose,
        string expected,
        string fail,
        string pass)
        => new(number, phase, title, detail, purpose, expected, fail, pass);

    private static OperationsTechnicalEvidenceDto Evidence(string title, string content, string format)
        => new(title, content, format);

    private static OperationsTechnicalEvidenceDto[] DatabaseCheck(
        string title,
        string purpose,
        string source,
        string fields,
        string expected,
        string escalation,
        string query)
    =>
    [
        Evidence(
            $"Database team check — {title}",
            $"Question: {purpose}\nSource: {source}\nReview: {fields}\nExpected: {expected}\nIf not as expected: {escalation}\n\nFor authorized Database team use only. Replace placeholders with approved values and use the team's approved read-only access.",
            "text"),
        Evidence($"SQL reference — {title}", query, "sql")
    ];

    private static bool Has(string value, params string[] terms)
        => terms.Any(term => value.Contains(term, StringComparison.OrdinalIgnoreCase));
}
