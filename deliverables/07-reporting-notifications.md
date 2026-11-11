# Module 7 — Reporting & Notifications

Data evidence: 55 tickets (3.6 hrs/mo) in the 5-month export; top manual steps are "Email Address", "Maintenance Notifications", "Receiving Notifications". Sources: Notifications API, Email Service Runbook, GUM-User Flags, Reports FRD v1.2, Notifications requirements Global Portal V2, SM - GSN Integration for Planned Maintenance, GUM backend deep-dive, plus INC0997711 / INC1221474 / INC1064165 (ingested via Rovo; wiki SSO-only).

## Four delivery paths (the key model)
| Path | Trigger | Delivered by | Recipients |
|---|---|---|---|
| In-portal notification | GSN / InSite 1.0 calls `POST /notifications` | Notification Service (`dlr-p1-notifications-func`, Cosmos), bell icon | Users on the account whose permissions/flags match ticket type + location |
| Portal email (OTP, magic link, password reset) | user login/reset | `EMailMessage` topic → `dlr-p1-email-service-func` → **Mailgun** (Azure West Europe) | the user |
| Back-end email | maintenance, incident, cross-connect order, access-approval events | GSN / InSite, sent from ServiceNow | flag-holders, cross-connect contacts, approvers |
| Reports (Security, DCIM, Planned Site Maintenance) | user opens in portal (nothing pushed) | Reports API reads ServiceNow, returns files in **S3** | users with Reports permission for the location |

**No scheduled digests and no scheduled/on-demand report generation** — reports are pull-only; on-demand generation is explicitly out of scope.

## Types & triggers
Planned/Corrective/Project Work maintenance (maintenance record created/changed in GSN/InSite) · Incidents (GSN) & Emergency Repairs (InSite) · DCIM alerts (threshold breach) · service-ticket updates (DLR comment / status change / pending approval; **connectivity excluded**) · cross-connect order emails (install/change/disconnect/cancel + awaiting-info prompt & reminder) · authentication emails.

## What the user sees / manages
Bell icon (unread badge, last **30 days** per selected account): filter by type, mark one/all read, dismiss (deletes the notification — **Emergency Repairs can't be hidden/dismissed**), detail modal with a "View Record" link. Flags live in **GUM**: Accounting, Operations, Emergency, Interconnection (Fire Warden / Evacuation were dropped, GPV2UAT-530). Notification preferences are a **DRAFT** (Low/Medium per user+account+site; High always on; EMEA only).

## Systems & recipient data
- **GSN / InSite** = system of record for maintenance, incidents, work orders and reports; they also send their own email. **Target state: GSN sends all flag-based notifications.**
- **GUM** master contacts/roles/flags after migration (exports back to legacy). Notification Service stores notifications in Cosmos. Power BI/Synapse internal only. Praval = L2 support.
- Inputs: notifications/maintenance are real-time events + `GET ../site-maintenance/list` (`updated_after`, `account_number`); reports read ServiceNow live; the **InventoryContact user↔location map is a nightly ETL** (recipients up to a day out of date).
- **Flags**: set at the CKSN (e.g. `EWR12-S180 DOITT Cage B`), exported via **GAPI `PUT /users/{user-id}/assignments`**, then EDS syncs to InSite 1.0 (Operations → `u_operations_contact`; Emergency → `u_emergency_contact` + `u_everbridge`).
- Gaps: InSite doesn't support **Interconnection**; **Accounting & Emergency can't be set from GPv2 into InSite for Telx SFDC accounts** (GPV2UAT-530); GUM→InSite exports can be delayed (INC1064165); migration defaults may set `u_operations_contact` / `u_everbridge` true for all users; **MPP** syncs email changes Telx SFDC→IdP hourly but creates a **new identity record** on change.
- Driving fields: Notifications API `resource_type/resource_id/account_number/subject`; maintenance `ticket_number/account_number/contact_email/site/footprints[]/start_date/end_date/maintenance_type/risk_level`; reports `u_site/u_suite/u_report_type/u_url`.

## Rules
- Maintenance notification trigger = any field change in GSN's Get-By-Id response except `updated_on`.
- In-portal: "Reports, Maintenance & Incident Notifications" permission is **site-level only** (Read=view, Update=comment). Incidents exist only in GSN → **EMEA only for now**. Emergency Repairs are visible to every user on the account.
- Email audience = **Operations** flag (maintenance/project); **Emergency** flag for incidents.

## Failure modes & fixes
- Nobody gets OTP/portal email — INC0997711 (Function lost wwwroot), INC1221474 (bad config) → restart function / roll back config; SMS/SSO fallback; long-term DO-2158.
- Email to the wrong people — INC1064165 (empty approver list matched all 9,355 InSite contacts) → hotfix SM-2678.
- Maintenance/incident email missing — flag not set/exported, or Telx SFDC can't carry Emergency/Accounting into InSite.
- Interconnection email missing — flag unsupported in InSite/GSN; **no workaround**.
- Invalid/dummy email — Scale never validated format (~51 records), CSM dummy IDs → bad-format users made inactive (RITM0152440); Mailgun validation in GUM UI/API (CPA-644, CPA-807, CPA-902).
- MPP email change — new identity record, handled through CSMs; no workaround.
- Notification Service errors — IXUAT-10737 (permission calls time out, 499), IXUAT-10736 (logging of invalid requests).
- **No runbook for a single user not receiving email.**

## Retention & opt-out
Bell = 30 days; dismiss deletes; no documented back-end retention. Only opt-out is the draft Low/Medium preference or turning a flag off; High severity and Emergency Repairs can't be turned off. **No unsubscribe link / email opt-out policy documented.**

## Owners · volume · automation · APIs
- Email/Notification Services: Portals & Auth, **Alex Sommerville**. Notifications API: **Marc Harry** (arch) + Mina Arpaci. GUM flags: Vijay Vadher, Ada Fu (product approvers Bryan Tye, Vanya McNamara, Vedran Ruzic). Recipients (Customer Authorisation): **Leon Barrington**. Reports BRD: Vanya McNamara. L2: Praval.
- No documented volume/handle time; incident durations only — INC0997711 ~10h; INC1221474 ~39 min fix in a ~3h outage; INC1064165 2d21h.
- Automated: notification creation from events, recipient resolution, email via Service Bus/Function/Mailgun, nightly InventoryContact ETL, GUM flag export to GAPI/EDS. Email Service alerts: >3 dead-letters/15 min, >10% failures/15 min, no requests in 24h. Manual: logging incidents in GSN, adding extra recipients on order forms, restarting the Function App, dead-letter triage, dummy-email merges. **Not built: digests, scheduled/on-demand reports, OTP-delivery monitoring.**
- APIs: Notifications API (POST internal, GET list/by-ID + unread counts, PATCH mark read single/bulk, DELETE dismiss); Reports API (POST get-all, get-by-ID → S3 link, JWT); SM site maintenance (GET list / by ticket_number). **No subscription API** — flags via GUM or GAPI `PUT /users/{id}/assignments`.

## Automation possibilities (ranked)
1. **Notification delivery monitoring & self-heal** — add OTP/portal-email delivery probes and auto-restart/rollback the email function; today two P1s killed delivery silently and only aggregate dead-letter alerts exist. Ready.
2. **Flag-correctness pre-send validation** — verify the recipient's GUM flag and export state before sending (and reconcile the migration default that sets everyone to Operations). Ready.
3. **Recipient freshness (nightly → near-real-time)** — the InventoryContact ETL makes recipients up to a day stale; tie to the permission-import events. NeedsValidation.
4. **Unsubscribe / opt-out + retention policy** — none exists; a compliance gap. Blocked on business/legal.
5. **Scheduled digests / report delivery** — explicitly out of scope today; net-new build. Blocked.

## Status
Facts ingested into `PlatformKnowledge` (Report and notification auto-delivery rewritten) + 5 new OpenQuestions on 2026-10-12. Merged into deliverable set 01–06 + final deck.