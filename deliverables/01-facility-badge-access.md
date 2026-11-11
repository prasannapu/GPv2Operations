# Module 1 — Facility & Badge Access — Automation Brief

**Source data:** 151 ServiceNow incidents (5-month export) · **Recoverable effort:** ~12.6 hrs / month · **Readiness:** Partially ready
**Evidence basis:** incident work notes / resolution / closure notes (data-driven) + GPv2 Confluence space (CP), KPI framework & related Jira (platform grounding).
All "Ready" items have a documented API or integration path. "Needs validation" items depend on a business or owner answer.

---

## 1. What the module is

End-to-end handling of **permanent badge** and **visitor access** requests, and the support tickets that arise when those flows break (badge not visible, wrong status, duplicate/missing records, approval stalls).

## 2. How it works today (as-is)

**Permanent badge**
Requester submits in Global Portal / `POST /facility-access/permanent-access` → ticket sits in **Pending Approval** (exists only in GPv2 under a temporary EDS ID) → each **site/location approves separately** → on approval, downstream creation happens (InSite 1.0: one Work Order + one task per location; GSN: one Case per site) → Approved → In Progress → **Completed** (or Denied/Cancelled). Security then configures the badge in **A-Mag**.

**Visitor access**
`POST /facility-access/visitor-access` (visitors, dates, sites, type, host + escort). Host must already hold an active permanent badge for that account/site. Same approval & status path.

**Key facts**
- Approvers are **customer-side users** with approval permission for that org/site/location + ticket type. No DLR manager / Security approval in the flow.
- **Auto-approval already exists in only 2 cases:** requester is also the approver, or the account "requires no approval" (setting currently **always on and hidden**, so effectively never applies).
- Status & delivery updates arrive **asynchronously**; GSN pushes to Service Bus topic **`SMDeliveriesRemovalsUpdated`**.
- Identity is by **unique email**. InSite matches on name+email+company and tolerates placeholders (`no@email.com`); GSN **requires a unique email**. 40-char emails synced to GSN can be **truncated → duplicates**.
- The physical steps after "Completed" (ID check, print/hand-over, activate) are **not documented**.

## 3. Where the effort goes (from ticket text + docs)

1. **Badge holder "not reflecting" in Global Portal** — identity/data-alignment root causes: unique/truncated/excluded email, no active account link or permission, AH03 account mismatch, F02 site/space identifier (CKSN) mismatch, F06 status precedence. **No cache fix is proven.**
2. **Approval stalls** — tickets sit in Pending Approval until every location decides; fixed on manual chasing.
3. **Work-order / case status drift** — InSite uses one WO with tasks; GSN uses one Case/site; "Modify" creates a new WO in InSite but updates the Case in GSN. No status mapping documented.

## 4. Candidate automations (ranked by evidence)

| # | Automation | Evidence | Systems / integration | Readiness | Est. effort |
|---|---|---|---|---|---|
| 1 | **Approval orchestration & nudge** — aggregate per-location approvals, auto-approve when the documented rules are met (requester==approver), automated reminders + escalation for stalled Pending Approval | 121 | GPv2 (`/facility-access/*`), EDS | Needs validation (sign-off to widen auto-approval) | 2–3 wks |
| 2 | **Badge-visibility auto-remediation** — run the documented diagnostic tree, re-fire the user export to Service Bus `usermanagementcontactupdated`, validate, escalate to L3 only when still stale | 101 | GPv2, GUM, InSite, GSN, Service Bus | **Ready** | 3–5 wks |
| 3 | **Work-order / case status reconciliation** — subscribe to `SMDeliveriesRemovalsUpdated`, map statuses to a single view, auto-sync GPv2 ticket state, flag drift | 102 | GPv2, GSN, InSite, Service Bus | **Ready** (needs status mapping) | 3–5 wks |
| 4 | **Self-service validation pre-check** — at submission, validate email uniqueness/format, excluded domains, 40-char truncation, active link, valid site, host badge (visitor) | — | GPv2, InSite, GSN, GUM | **Ready** | 2–3 wks |
| 5 | **Proactive data-alignment monitoring** — continuous cross-system check of AH03 / F02 / F06 + email identity, auto-raise owning team via Power BI dashboard | — | InSite, GSN, Power BI, Service Bus | **Ready** | 3–4 wks |
| 6 | **Visit / badge lifecycle orchestration** — single workflow covering approval → downstream creation → expiry/termination (Terminate All = one approval), auto-notify | — | GPv2, GSN, InSite | Needs validation | 4–6 wks |
| 7 | **Handle-time & SLA analytics** — compute tier-level handle times from ticket dates (no docs exist) to size the resource case | — | GPv2 data | **Ready** (compute from data) | 1 wk |

## 5. Value estimate

- ~151 tickets/month in module; recurring patterns (approval churn, badge visibility, status drift) make up the bulk.
- Est. **12.6 hrs/mo (~151 hrs/quarter) recoverable**, ~$945/mo at $75/hr blended — before compounding with fewer L1/L2 repeat tickets and fewer security-exposure tickets (wrong-account visibility is a real risk, INC1181518).
- Order of execution: **validation pre-check (4) → badge auto-remediation (2) → status reconciliation (3) → approval orchestration (1)** — each builds on the last.

## 6. Open questions / owners

| Question | Owner to ask |
|---|---|
| How does **A-Mag / Lenel** integrate; does it expose an API for badge activation? Who owns it? | Physical Security / ECC |
| **InSite→GSN status mapping** + confirmed root cause for "badge not reflecting" | Dwayne Bartels |
| **Handle times per tier** (derive from ticket dates; nothing documented) | Support leads |
| Physical activation steps after "Completed" | Physical Security / ECC |
| Policy on **widening auto-approval** beyond requester==approver | Business / Security |

## 7. Sources

Facility Access specs (Permanent Badge Requirement, Customer Side Approvals, GSN Integration v1.0.0, InSite Integration v1.0.0, Permanent Badge Holders) · Import & Export Troubleshooting Guides for Support · Data Clean-up Rules for Global Portal · KPI Framework · Customer Accounts Migration Dashboard (Power BI).