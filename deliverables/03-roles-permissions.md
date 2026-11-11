# Module 3 — Roles & Permissions — Automation Brief

**Source data:** 87 ServiceNow incidents (5-month export) · **Recoverable effort:** ~6.8 hrs / month · **Readiness:** Partially ready
**Evidence basis:** incident notes (data-driven) + GPv2 Confluence (Global Access Roles, Business Rules, Managing users "On Behalf Of", Portal Access Tree, Reseller Permissions (MPP & GUM), Permission edge cases handling, Import/Export Troubleshooting Guides, Data Clean-up Rules).

---

## 1. What the module is

Everything around **who can see/do what** in Global Portal: role catalogues (default / internal / custom / user flag / Global Access), permission inheritance down the account hierarchy, reseller permissions, and the edge cases that generate support tickets (revoked mid-session, deep links, orphaned permissions after merges).

## 2. Documented failure modes (from ticket text + docs)

| Symptom | Root cause (documented) |
|---|---|
| User/permission missing after migration | Excluded email domain (`@noreply.interxion.com`, `@telx.com`, `@digitalrealty.com`…); portal import rules not met (GSN: non-EMEA-SFDC accounts only import Maintenance/Emergency contact; Scale: needs login <13 months + active leased space; MPP: access rights removed >90 days ago not imported) |
| Can't see a site | New child account missing from migrated hierarchy (Cablevision/ATL14); legacy moved asset (Accretive INC0952939); rules A01/A04/F06 |
| Can't approve / reseller can't approve | "Services-only" Telx accounts with no footprint - reseller permissions skipped (A05); bad reseller contact-party data (A06/A07) |
| Role not inherited | Assignment/assumption moves + account merges orphan permissions in UAM (no product requirement yet); re-parenting leaves the SM ticket cache stale (workaround: partial re-import SM-2577) |
| "Global access" needed | Internal DLR staff without GAR must be added per customer account manually |
| Permission/site revoked mid-session | "You no longer have permission…" screen + Launchpad button; deep-links → error page; no GP access → login page |

## 3. Key platform facts driving the automations

- **Role catalogue:** Default(1)/Internal(2)/Custom(3)/User Flag(4)/**GAR(5)**. GAR = AccountID NULL, applies to all accounts; GAR users sit under the DLR account and are **never exported to legacy portals** (CPA-2350).
- **Import precedence:** GSN > EDS > Telx SFDC > InSite 1.0 (permissions **unioned**; GSN wins conflicts). (Business Rules)
- **Assignment API:** `PUT /users/{userId}/assignments` (Managing users "On Behalf Of"). On-Behalf: only internal users with rights can create/manage users; NO_USER_PERM / NEW_CUSTOMER flows documented (GP-3063).
- **Export rules:** by account source — GSN when accountSource=EmeaSfdc; Telx when not MPP-excluded; GPv1/EDS for Scale/HyperScale; retries then `AccountContactsExportFailed`. AH08: missing Yardi `core_company` breaks the GPv1/EDS export.
- **No auto-grant flow is documented**; exports re-trigger manually via `{"AccountNumber":"","Email":""}` → Service Bus `usermanagementcontactupdated`.

## 4. Candidate automations (ranked by evidence)

| # | Automation | Evidence | Systems / integration | Readiness | Est. effort |
|---|---|---|---|---|---|
| 1 | **Permission-visibility auto-heal** — apply the documented decision tree (email domain → portal-specific rules → association/permission) automatically; close-as-expected or escalate with diagnosis | ~high ("not visible/missing/not reflecting" cluster) | GUM, GSN, InSite, Telx, EDS, Service Bus | **Ready** (rules fully documented) | 3–5 wks |
| 2 | **Tree & inheritance monitor** — continuously verify parent→child permission inheritance; flag orphaned roles after moves/merges/re-parenting; trigger the SM partial re-import (SM-2577) path | — | GPv2, GUM/UAM, SM cache | **Ready** (detection) / Needs validation (auto-fix) | 3–4 wks |
| 3 | **Export-completion watchdog** — auto-detect failed/missing exports (AH08, MPP-excluded flips, `AccountContactsExportFailed`), re-run with the documented payload, alert L3 only on retry failure | — | GUM, Service Bus, GSN/Telx/EDS | **Ready** | 2–3 wks |
| 4 | **On-Behalf guardrails** — enforce GP-3063 ("GSM/RBAC filtering missing today" gap): pre-check requirement permission per sites, attach-proof enforcement, block NO_USER_PERM without attachment | — | GPv2, GUM, Inventory API | **Ready** | 2 wks |
| 5 | **Reseller approval automation** — apply A05/A06/A07 rules at request time (skip-to-approval for mapped resellers, block unmappable), only Reseller Global Admin gets "Manage Customer Permissions" | — | GUM, MPP/Telx, Inventory | Needs validation | 2–3 wks |
| 6 | **Edge-case UX automation** — implement the documented "Permission edge cases handling" matrix (revoked mid-session message, evaluation of cart items/case 8) in the portal | — | GPv2 front-end | **Ready** (behaviour specified) | 2 wks |

## 5. Value estimate

- 87 tickets/mo; bulk from post-migration permission gaps + visibility failures.
- Est. **6.8 hrs/mo (~82 hrs/quarter) recoverable**, ~$510/mo at $75/hr; real upside is fewer *reopened* permission tickets and faster L1 closure (53% of permission edge-cases close via documented checks without escalation).
- Order: **auto-heal (1) → export watchdog (3) → inheritance monitor (2) → On-Behalf guardrails (4)**.

## 6. Open questions / owners

| Question | Owner to ask |
|---|---|
| Formal **approver matrix** (only lives in "User Permissions - Import & Export" workbook) | Arafat Bashir / Governance |
| Are **VISITOR_ACCESS_APPROVER / PERMANENT_BADGE_APPROVER** approver groups real? | unverified search summaries only |
| Real **handle times** by tier | Support leads (derive from ticket dates) |
| Policy on **auto-correction** vs manual for permission healing | Product (Ada Fu / portal team) |

## 7. Sources

Global Access Roles (Leon Barrington) · Business Rules (Ada Fu) · Managing users "On Behalf Of" (Igor Papkov) · GUM - Applying Permissions Using the Portal Access Tree (Jess Wickersham) · SM - Reseller Permissions (MPP & GUM) (Arafat Bashir) · Permission edge cases handling (Yuliya Borys) · Import & Export Troubleshooting Guides · Data Clean-up Rules · Platform support for (re-)parenting and novations.