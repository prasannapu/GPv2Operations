# Module 5 — Ticket & Case Visibility

Data evidence: 58 tickets (4.9 hrs/mo) in the 5-month export. Source: Global Portal (GPv2) incident export + Confluence (SM High-Level Overview, GSN Customer Care/Trouble Tickets Integration, Push Service Ticket Updates to Messaging Broker, Status mapping for Customer Care/Trouble Tickets, GOM-ADR0002 Status Management, SM - TDD Ticket Repository Population/Refresh, ADR - Global Portal Service Tickets Data Feed, Deliveries Downstream Field Mapping, Strict RBAC, Priority Levels, GPv2 Support KPI Framework, P1 INC1148152).

## Domain model (critical distinction)
- **Service ticket** = the customer-facing request (Customer Care, Trouble Ticket, Deliveries, Removals, Remote Hands, Visitor/Permanent/OSP/PoP access).
- **Case** = the back-end record it creates: GSN case, InSite 1.0 work order, or Telx SFDC case. Back-end systems are the **source of truth**.
- **Support incident** = the GPv2 Support Team's own ServiceNow tickets (`INCxxxxxxx`); the KPI framework covers these, **not** customer cases.
- Nothing shows Jira holding case state (Jira only holds defects/epics).

## Lifecycle (documented)
- Create: GPv2 calls the SM API (`POST ../customer-care/`, `POST ../trouble-ticket`, etc.) which creates the case in GSN / InSite 1.0 / Telx SFDC.
- Show: GPv2 reads a Cosmos DB "ticket cache" updated in real time from Service Bus; back-end systems stay source of truth.
- Work: for connectivity, GSN sends status events to Carma which runs the work-order tasks.
- Close: connectivity cases auto-close when Remote Hands completes the work-order tasks; completed cases land in the Data Warehouse.

## Case vs ticket & status mapping
- Ticket type picks the target system: **Customer Care → Telx SFDC only** (never InSite 1.0).
- Status mapping (SM-825) across GP / InSite 1.0 WO / Telx SFDC / GSN: New / In Progress / Completed / Closed / Cancelled. InSite "Awaiting Approval" and "Approved" have **no mapping**.
- Connectivity path: New → Review → Review (Pending Circuit Design) → In Progress → Completed; Awaiting Info returns to Review on customer response; **5 days no response → Pending Cancellation (Cancelled)**.
- Known bug: a manual GSN "Awaiting Info → Provisioning Team" change still shows as Review; planned fix is a GSN event carrying `previousStatus` / `previousReason`.

## Systems & sync
- Source of truth: GSN / InSite / Telx SFDC. GPv2 cache = read copy (Cosmos, 6 months). Completed history in Synapse Data Warehouse (2 years, ≤24h behind).
- Real-time: nine Service Bus topics — DeliveriesTicketUpdated, RemovalsTicketUpdated, RemoteHandsTicketUpdated, VisitorAccessTicketUpdated, PermanentAccessTicketUpdated, OSPAccessTicketUpdated, PoPAccessTicketUpdated, CustomerCareTicketUpdated, TroubleTicketUpdated — relayed ESB → INXN Service Bus, picked up by the SM API. Telx SFDC publishes via **Workato** to `dlr-p1-entint-bus`.
- Any change to a "Get By Id" field triggers a message; changes to created_on/updated_on/closed_on alone do not.
- Batch (today): per-system API import, account by account, ~2s/ticket, no consistency guarantee. (Target): Data Factory → Cosmos, rollout Telx SFDC → GSN → InSite. `SM-2748` = self-healing refresh.
- Breaks: Service Bus retries 3x then **dead-letters**; batch vs real-time conflicts resolved by latest `updated_date`; message loss called out as a risk.
- Fields are **not 1:1** (e.g. GP "Receiving Site" → GSN Footprint / InSite 1.0 Site / Telx SFDC Receiving Facility; Telx SFDC uses `case_number`/`operational_site_code`/`insite_work_order_number`; GSN uses `ticket_number`/`site.customer_site_code`).

## SLA / freshness
- Support incidents: P1 5–15 min, P2 60 min, P3 4h, P4/P5 24h response (impact × urgency matrix). Customer cases: only the 5-day no-response auto-cancel is documented — **no per-case SLA**.
- Freshness alerts: cache >24h behind, or >50 dead-lettered → P4 in target design.

## Common failures & workarounds
1. Cannot create a ticket (empty Create drawer) — SM-2702 (1.12.0) only honoured site-level permissions; roll back to 1.11, permanent fix 1.12.2 (INC1148152, P1 7h 52m).
2. Wrong tickets visible / shared cage leak (CS4554934) — account-level tags, no account selected at creation; fix = Strict RBAC Option 1 (upward-only), not delivered.
- Wrong status — manual GSN change / Carma mapping ambiguity; interim: GSN events to GP+Carma, GP sync no longer changes status.
- Ticket missing/stale — dead-lettered message / account-based import / hierarchy not migrated; re-import account (SM-2577); DW refresh self-heals once SM-2748 live.
- "Can see but can't act" — GSN footprint status overrides InSite (F02/F06); fix status in GSN.
- No dedicated "ticket not visible" runbook exists.

## Automation possibilities (ranked)
1. **Ticket visibility scoping (Strict RBAC Option 1)** — upward-only visibility + approvals; GPv2-only change; closes the shared-cage/wrong-ticket leak and CS4554934. NeedsValidation.
2. **Ticket cache self-healing (dead-letter replay)** — auto-detect dead-lettered/stale messages and re-import the account via the `servicemanagementaccountimportbulk` topic; replace manual replay. Ready with SM-2748.
3. **Status-mapping normalisation** — make the GSN `previousStatus`/`previousReason` event authoritative so "Awaiting Info" never mis-shows as Review. Ready (pending GSN change).
4. **Synthetic ticket-creation monitoring** — probe Create → cache for each ticket type; INC1148152 shows a P1 was found only by a customer. Ready.
5. **Field-mapping contract tests** — automated checks that the non-1:1 field map stays consistent across GSN/InSite/Telx SFDC. Ready.

## Risks / decisions needed
- Owner gap: no formal case-domain owner (docs: Dwayne Bartels). Proposal to publish a "Ticket not visible" L3 runbook is blocked on unsourced escalation times and an unnamed owner.
- Strict RBAC Option 1 approval; scale risk (a user on 1,500 sites = huge tag set).
- No case-level SLA to measure automation ROI against.
- Support KPI framework (support incidents): MTTR 14.36/15.03 days vs <10 target; FCR 38%/52% vs 60%; escalated 35%/41% vs ≤20%; >14 days 34%/47% vs ≤20% (Aug/Sep).

## Status
Facts ingested into `PlatformKnowledge` (Auto-reconcile work-order status, Data and configuration sync, Integration retry with fallback, Automated follow-up and escalation; new **Ticket visibility scoping (Strict RBAC)** playbook; 4 new OpenQuestions) on 2026-10-12. Merged into deliverable set 01–04 + final deck.