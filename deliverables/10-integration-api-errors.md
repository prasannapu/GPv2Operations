# Module 10 — Integration & API Errors

Data evidence: 15 tickets (1.1 hrs/mo) in the 5-month export — the smallest module, but platform-wide in impact: every other module's automation depends on these integrations. Sources: Enterprise Integration Bus, Deadletter strategy, Dead Letter Handling, Workato Error Handling, Workato AOF Framework, OIC Error Handling Framework, Integration Tracking Dashboard, UM Export Process, Telx SFDC → ESB publishing, plus INC0754435 / INC1059186 / INC1221474 / INC0997711 / IXUAT-10345 and Jira IXUAT-3599/3600, AUDI-9518/9519. (Ingested via Rovo; wiki SSO-only.)

## Reality check
- **Five things that change the picture:**
  1. **Retry counts are per-layer, with no platform-wide standard** — Notification Service 10 attempts; User Management export 3 per contact; Workato example 2 retries after 60 min; the target ticket-sync design 3. (No backoff documented for any layer.)
  2. **Most consumers can't handle dead letters automatically** — the 2023 Deadletter strategy says "Service bus errors are mostly not handled, so once a message dies, this requires manual intervention." The proposed fix is marked **"Not started"**.
  3. The **Integration Tracking Dashboard is an architecture document** — not confirmed live.
  4. **Not documented:** integration error volume, handle time, and how the **ESB → INXN relay** failures are handled (no runbook either).
  5. **Unverified (search summaries only):** INC1019996, INC1167811, INC1179569, WA-2841/2911/2959, DLRCTR-9843, SM-2868, SM-2151, and owners Mike Reynolds / "abhatt".

## Lifecycle & how failures surface
| Layer | Surfaces | Triaged by | Resolve |
|---|---|---|---|
| Azure Service Bus (GPv2) | DLQ count rises; App Insights/PRTG alerts (email DLQ >3 in 15 min) | L1 → L2 → L3; service owner after 15 min (UM Export Runbook) | Automatic redelivery → fix cause → replay, or delete known dead letters by hand |
| User Management export | Publishes `AccountContactsExportFailed`, `ContactExportFailed`, `CreateEdsContactFailed` | UAM team | Re-trigger via `usermanagementcontactupdated` |
| Workato | Today: email to servicedesk@digitalrealty.com → P4 ServiceNow incident; target: AOF telemetry + Teams/Slack/Outlook alerts + grouped incidents | IT Workato Ops (system errors); business users (data errors) | AOF retries from lookup tables, or the handbook fix |
| OIC | Common error-handling integration: email + ADW log table + ServiceNow ticket with attachments | OIC integration team | Pattern-dependent (see below); reprocessing isn't part of the framework |

Integration types: Azure Service Bus (`inxn-p1-bus`, `dlr-p1-entint-bus`), the ESB→INXN relay, Workato recipes (sync/async/batch), OIC, REST (GAPI, SM, Inventory, GSN), ADF/file/SFTP, Azure Durable Functions.
Most error-prone per docs: on-prem Service Bus consumers (**INC0754435**); anything depending on **Customer Authorisation** (INC1059186, IXUAT-10345); **EDS/GAPI** exports (3–5 min propagation, polling, duplicate-record errors); **Workato** recipes (null formulas, oversized target fields, schema changes, expired credentials, on-prem agent drops). No page ranks types by measured failure rate.

## Where failures land & retry behaviour
| Component | Behaviour |
|---|---|
| Service Bus subscriptions | 3 redeliveries → dead-letter sub-queue; no backoff documented |
| Notification Service | 10 delivery attempts → dead-letter (**IXUAT-10345**) |
| Ticket sync (target design) | 3 retries → dead-letter; next DW refresh fixes the record |
| Contact export | 3 attempts → `ContactExportFailed`; account exports skip failed contacts and publish one `AccountContactsExportFailed` at the end |
| EDS contact creation | Polls GAPI ~30s; gives up after ~30 min → `CreateEdsContactFailed` |
| Workato AOF | Recovery per interface: on/off, delay (e.g. 60 min), ≤2 recoveries, severity, notification frequency (hourly/4h/daily). Known issue: "retry feature is causing unexpected results" |
| Saga services | Own error handling bypasses Service Bus retries |
| GAPI / EDS | **No DLQ** — errors returned to the export orchestration |
| ESB→INXN relay | **Not documented** |

## Contracts & common failures
- Canonical events: JSON Schema in `DLR-PI/schemas-operational-account-events`; topics/permissions in `EnterpriseIntegrationInfrastructure/src/config/service-bus.json`.
- Payloads: `AccountContactsUpdated {accountNumber}`, `UserManagementContactUpdated {email, accountNumber?}`, `CreateEdsContact {emailAddress, globalPortalLegalEntityKey, gumAccountNumber, topLevelAccountNumber}`.
- `GAPI 400 DUPLICATE_RECORD` handled gracefully; **accounts not imported are silently skipped**. GSN inbound email limits: short description 160 chars, description 4,000.
- Governance gap: GSN↔GP ticket-update events were built **without a governance process on canonical events** and still need regularising.

## Rules
- **Workato design:** no retry policies inside synchronous sub-processes; errors escalate to the Process Manager (which decides outcome); asynchronous recipes must self-fix; every error lands in AOF telemetry.
- **OIC reprocessing by pattern:** synchronous = source re-triggers; asynchronous = manual resubmission (all records); file-based = corrected file back on SFTP; event-based = target updated manually.
- **Idempotency:** Notification Service replay did **not** duplicate (IXUAT-10345); export service Durable Entities give each export a fixed ID, allow one run at a time, discard duplicate waiting runs and queue per contact/legacy portal. **No guarantee documented for other consumers.**
- **Replay:** only after the dependency is healthy and the support developer confirms a known issue; the bus design plans separate DLQ-replay permissions per team via AD groups.
- **Ownership pattern (proposed):** commands on queues (producer owns its dead letters); events on topics (each subscriber owns its own). Nimbus hooks `IHandleCompetingEventDeadLetter` (IXUAT-3599) / `IHandleCommandDeadLetter` (IXUAT-3600) proposed — strategy **"Not started"**.
- **Escalation:** >15 min → service owner; suspected DB → DBA/DevOps within 5 min; frontend → Portals & Auth within 10 min; external → vendor; unclear RCA → CPA Jira + post-incident review within 7 working days. Workato default P4, P2 only if the team lead designates.
- **Runbooks:** Dead Letter Handling; UM Export Service; Export Troubleshooting Guide; Email Service; AOF implementation. **None for the ESB→INXN relay, OIC replay, or ADF failures.**

## Failure modes (documented)
- On-prem clock drift — **INC0754435**: services on NL-AWS-SVC-P01a/b treated messages as expired → fix time, remove the bad time server, resync with AD DCs, then replay.
- Dependency down (5xx/timeouts) — Customer Authorisation (INC1059186, IXUAT-10345), Mailgun outage → restore, replay, or delete dead letters if users can retry.
- Eventual consistency GAPI/EDS — 3–5 min to appear → polling; on timeout `CreateEdsContactFailed`, then re-trigger export.
- Auth/connection — expired Workato credentials, agent drop → Workato Ops refreshes/restarts.
- Payload/data mismatch — fix at source / recipe mapping. Config/deployment change (INC1221474) → rollback.

## Ownership · volume · automation · APIs
- Service Bus / Redis / infra: DevOps, **Eduard Tache**. Enterprise Integration Bus design/governance: **Mustafa Arif** (approver model still open). Deadletter strategy: **Ivan Marx** (owner, 2023; marked [X] — may be stale). Workato platform/recipes: IT Workato Ops; AOF design **Akshay Bongale**. Workato API for GP/Telx/MPP: Telx/MPP team, **Rupesh Akkulappagari**. OIC error framework: **Venu Bonugu**. Integration Tracking Dashboard: **Raghu Machiraju**. User Management export: UAM, **Leon Barrington**. GAPI/EDS: GSN/EMEA, **Igor Papkov**. ServiceNow User API: **Anjo Joostens**. Email/SMS/Login: Portals & Auth, **Alex Sommerville**.
- Volume/handle time: **not documented**. Only references: export "normal" thresholds (queue <10, error rate <1% per 15 min, response time 5s); INC0754435 ≈16.5h from start to detection on day 1, then 2 min to confirm / 18 min to fix / ~4.5h to replay the backlog.
- Automated: Service Bus redelivery/dead-lettering; export retries/dedup/failure events; EDS polling; DLQ-threshold alerts (email >50 for ticket sync in the target design); Workato & OIC error emails + ServiceNow tickets; grouped AOF notifications. Manual by design: checking whether a dead letter is new; deleting dead letters ("Receive and Delete" top X); correcting data errors; OIC async/file resubmission; approving rollbacks. **Not built:** a general replay tool; consumer dead-letter handling (Nimbus hooks); relay monitoring; dead-letter dashboards (recommended by INC0754435, still unconfirmed).
- APIs: Service Bus can read/ resubmit dead-letter sub-queues over AMQP + SDKs (today via ServiceBusExplorer or the Azure Portal — **no GPv2 tool**); Workato job history + AOF lookup tables; OIC resubmits in OIC. **No custom replay API documented.**

## Automation possibilities (ranked)
1. **Dead-letter auto-replay (guarded)** — the safest sequence: re-trigger exports with `{"AccountNumber":"","Email":""}` on `usermanagementcontactupdated` (Durable Entities dedupe → repeat-safe); replay the **Notification Service DLQ** once Customer Authorisation is healthy (idempotency proven in IXUAT-10345); Workato AOF lookup-table retries for async only. Ready.
2. **DLQ health dashboards + threshold alerting** — replace ad-hoc Azure Portal/ServiceBusExplorer polling; INC0754435 recommended this and it's still absent. Ready.
3. **Consumer dead-letter hooks (Nimbus)** — implement `IHandleCompetingEventDeadLetter` / `IHandleCommandDeadLetter` (IXUAT-3599/3600) so events/commands self-heal; today **"Not started"**. NeedsValidation.
4. **Integration Tracking Dashboard + relay monitoring** — stand up the tracking dashboard (if only on paper) and add ESB→INXN relay monitoring (no runbook today). NeedsValidation.

**Do not automate:** replay of consumers with no proven idempotency (saga services, legacy ESB topics) or any "purge all" — the runbook explicitly warns against it.

## Status
Facts ingested into `PlatformKnowledge` (`Integration retry with fallback` rewritten) + 4 new OpenQuestions on 2026-10-12. Merged into deliverable set 01–09 + final deck.