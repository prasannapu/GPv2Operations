# Module 2 — Account Migration & Onboarding — Automation Brief

**Source data:** 200 ServiceNow incidents (5-month export) · **Recoverable effort:** ~12.1 hrs / month · **Readiness:** Ready
**Evidence basis:** incident notes (data-driven) + GPv2 Confluence space (CP), KPI framework & Jira (platform grounding).

---

## 1. What the module is

Migrating customers to Global Portal v2 in scheduled **Waves** and keeping them healthy afterwards. The largest ticket volume on the portal — the migration programme is an integration-broker transition across legacy backends (Digital One).

## 2. How it works today (as-is)

**Lifecycle** (tracked in Jira `CDP` + Smartsheets):
1. **Intake & scope** — GTM identifies TLAs/accounts and schedules them into waves (Wave 1 Alpha → Wave 8+).
2. **Pre-migration validation** — GTM + Data teams review accounts against the **Customer Migration Dashboard**; hierarchies, footprints and inventory verified against source systems.
3. **Execution & runbook** — Service Ticket & Maintenance records imported into GSM; **GUM import** of contacts, active associations and location-scoped permissions from legacy stores (InSite 1.0, Scale, Marketplace, GPv1, Global ServiceNow); Dev health checks / Site Confidence Tests + Product verification.
4. **Cutover & live** — `mastered_in_gp=true` set in InSite/legacy; ongoing sync handed to the **GUM Export** pipeline.

**Known friction (why tickets say "ad-hoc"):**
- Legacy **BAN** structures not in modern hierarchies.
- **Exception waivers** — business proceeds despite dashboard red/amber flags (missing leased spaces, unmapped secondary footprints).
- **Custom user scenarios** — Global API service accounts needing custom JSON scripting overrides in GUM import.

**Post-migration failure modes (documented):**
- **Contact lookup misses** — contact in `/accessrights/search` but missing in `/user/contacts` (needs direct `contactNum` lookup).
- **Active/Inactive mismatch** — legacy ServiceNow vs Global ServiceNow disagree (inactive imported as active).
- **Role-inheritance gaps** — granular GPv2 roles not inheriting parent→child; breaks On-Behalf management & footprint view rights.

## 3. Existing automation (so we don't duplicate)

Automated today: **GUM auto-import** (batched), **GUM auto-export** (event-driven copy-back), **Service Bus `AccountContactsUpdated`**, **Workato recipes** (ticket creation, routing, BAN translation).
Manual today: clearing red-flagged dashboard rows, custom data patches (e.g. retroactive `mastered_in_gp=true`), account-specific permission script overrides.

## 4. Candidate automations (ranked by evidence)

| # | Automation | Evidence | Systems / integration | Readiness | Est. effort |
|---|---|---|---|---|---|
| 1 | **Migration wave orchestration** — single workflow across intake → validation → GUM import → cutover with gate enforcement (red rules block cutover) + auto-notify phase owners | 185 | GPv2, GUM, GSM, GSN, Service Bus, Workato | **Ready** | 4–6 wks |
| 2 | **Post-migration access healing** — auto-detect contact lookup misses, active/inactive mismatch and inheritance gaps; re-run export; escalate exceptions | 157 | GPv2, GUM, InSite, Global SNow, Inventory API, Service Bus | **Ready** (auto-correction → change control) | 3–5 wks |
| 3 | **Dashboard rule automation** — consume Migration Dashboard validation rules (AH / F / A pillars) via API/export; auto-raise GTM/CSM/Operations tickets with rule ID + account instead of manual review | — | Dashboard (Power BI), source systems, ServiceNow | Ready (needs dashboard data access) | 3–4 wks |
| 4 | **Routing correctness check (GSM)** — auto-validate ticket→backend routing vs the documented map (WO→InSite, numeric→Workato/Telx, CS/DEL/REM→GSN); flag out-of-pattern IDs | — | GSM, Service Bus, Workato | **Ready** | 1–2 wks |
| 5 | **BAN / hierarchy reconciliation** — continuously reconcile legacy BANs + child-account demarcations; generalise the GSN-11071 payload fix to all termination/access calls | — | InSite, GSN, Inventory, GSM payload mapping, Service Bus | **Ready** (pattern identified) | 3–4 wks |
| 6 | **Exception-waiver tracker** — digital create/track/expire workflow for amber/red waivers, with review deadlines | — | Dashboard, ServiceNow | Needs validation | 2 wks |
| 7 | **Controlled data-patch service** — scripted, change-controlled execution of common patches (mastered_in_gp, GUM overrides) with review/revert | — | GUM, legacy stores, ServiceNow | Needs validation (engineering ownership) | 4–6 wks |

## 5. Value estimate

- 200 tickets/mo (~23% of all demand); recurring patterns: post-migration access breakage, validation reviews, ad-hoc routing/wave handling.
- Est. **12.1 hrs/mo (~145 hrs/quarter) recoverable**, ~$905/mo at $75/hr.
- Execution order: **dashboard automation (3) → post-migration healing (2) → wave orchestration (1) → routing check (4)** — each reduces a different manual sink and feeds the next.

## 6. Open questions / owners

| Question | Owner to ask |
|---|---|
| Can the **Migration Dashboard rules** be exposed via API/export? | Marc Harry |
| Who owns **GUM import scripting** + data patches (mastered_in_gp, JSON overrides)? | Migration / Engineering |
| Real **handle times** (docs give 1–3d L1, 2–5d L2, 1–2wk L3 wave estimates) | Support leads |
| Policy on auto-correction vs manual for access healing | Migration / Product |

## 7. Sources

GPv2.0 to Live · Data Clean-up Rules for Global Portal · Customer Migration Dashboard - User Guide (Marc Harry) · Import Troubleshooting Guide for Support · URLs Cases in Global Portal V01.xlsx (GSM/Architecture) · "Inactive users incorrectly imported as Active" (2026-07-29).