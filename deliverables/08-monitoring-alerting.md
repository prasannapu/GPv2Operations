# Module 8 — Monitoring & Alerting

Data evidence: 104 tickets (3.1 hrs/mo) in the 5-month export; top manual steps are "Alert Triggered", "Monitoring Alert", "Appears False Alert Triggered", "Test Therefore Resolved". Sources: Monitoring Standards, Operations: Monitoring: Option 1 Azure AppInsights, Framework & Policy, Priority Levels, Alert rules 2026-01-05, Current State Q3 2026, Site Confidence Tests Audit, GOM Monitoring, plus INC1221474 / INC0997711 / INC1148152 / INC1181518. (Ingested via Rovo; wiki SSO-only.)

## Reality check: design vs running
- **Design only (NOT live):** PagerDuty paging, automatic fixes (restarts, slot swaps), alerts that auto-open ServiceNow tickets, and Sev0–Sev3 levels. These only appear on the `Option 1: Azure AppInsights` page; search summaries repeat them as if live.
- **Actually running:** Azure Monitor + App Insights alerts to Teams/Slack, synthetic tests in Azure DevOps (`SiteConfidenceV2`), and people triaging by hand.
- Owners' own words: observability "remains fragmented and inconsistent" (Current State Q3 2026).
- **Undocumented anywhere:** log/telemetry retention, alert volume, MTTA, any working PagerDuty setup, and the source of "Appears False Alert Triggered" / "Test Therefore Resolved" (likely free-text ServiceNow notes).

## Alert lifecycle
1. **Raised** — Azure Monitor / App Insights rule (metric, log-search/KQL, activity-log, smart-detector) or a synthetic test failing in `SiteConfidenceV2`.
2. **Received** — Teams/Slack via action groups (`inxn-p1-teams-alert-action-group`, `inxn-a1-slack-alert-action-group`, `inxn-devops-prod-alert-group`, `aqovia-slack-inxn-devops`); prod synthetic alerts → "GPv2 - p1 alerts" Teams channel.
3. **Triaged:** L1 confirms/reproduces → L2 fixes or finds the owning team → L3 is the owning squad. Not fixed in 15 min → **service owner**; Incident Commander assigned if needed.
- **Ticketed:** "Tickets must be raised in ServiceNow first" (assignment groups CustomerPortal / Global Portal L3 Support) — **by hand**. No automatic alert→ticket link; the ITSM connector is design-only.
- **Closed:** after checks (users can log in, error rate/latency normal, no new alerts) → PIR, and a problem record if the root cause is unclear.

## Alert types & the tool that raises each
- Infra/platform (App Service CPU/mem, SQL max DTU, Front Door blocked, Event Hub throttling, Cosmos backup policy, Resource Health) → **Azure Monitor** metric/activity-log.
- App/API (availability, request rate, 5xx, send-email exceptions, PTLDB timeouts) → **App Insights KQL**.
- Frontend RUM (LCP, INP, CLS) → App Insights log search.
- Synthetic (Login, Launchpad, Notifications, Sites, Reports, Service Management grid, GUM, Role Management, SAML) → **SiteConfidenceV2 (Playwright)** + App Insights availability tests.
- Data/business (ADF runs, SNOW Mirror import failed, ParentNodeNotFound, Stream Analytics counts) → App Insights KQL.
- GOM orders (SLO burn rate, failed jobs, pod crashes/OOM) → **Grafana/Prometheus/Tempo/Loki on AKS**.
- DCIM/OpsView thresholds → **not found as ops alerts** (they were customer notifications). An older audit's "Current PRTG Status" column suggests PRTG was used historically.

## Point of truth & correlation
- In use: Azure Monitor + App Insights (`inxn-p1-app-insights`) = alert state; Log Analytics = queries; **Logz.io** (e.g. Customer Authorisation logs, outside Azure); Azure dashboards + Managed Grafana (Inventory/Core Data); Grafana (GOM); Teams/Slack delivery; ServiceNow = incident state. **No single console.**
- Not in use: **PagerDuty, Datadog, New Relic.**
- Alert→service: squad+env in the rule name; "Role Name" in the App Insights trace; the triage runbook's portal-section→backend-service→contact tables. Alert→site: **no correlation documented.** Alert→ticket: **manual.**
- In progress: every rule into Terraform + a single "A1/P1 logic app" (migration table still has many blank action groups).

## Thresholds, severity, escalation
Actually configured: synthetic >3 failures; API availability <99.5% (target 99.9%); email dead-letters >3/15 min; email failure rate >10%; email no requests in 24h.
Written but unconfirmed: error rate >2%/5 min = SEV2; P99 >1s/10 min = SEV3; LCP >2.5s for 10% = SEV3; any synthetic failure = SEV2 (**conflicts** with the "more than 3" in practice); dead letters >0 = SEV2.
Severity: **P1** 5–15 min + Incident Commander; **P2** 60 min + on-call; **P3** 4h; **P4/P5** 24h (P5 = "Monitoring alert without user impact"). Escalation: >15 min → service owner; DB problem → DBA within 5 min; frontend → frontend team within 10 min.
On-call: weekly squad rota in hours; out-of-hours **P1 only** via Aqovia OOH Helpdesk **+441184323744** after raising a ServiceNow ticket (plus SysEng/NetEng numbers and a weekly OOH manager).

## Runbooks & auto-fix
Runbooks: General Synthetic Triage, Login, Launchpad, Notification Service, Cookie Service, Email Service, SMS Service, DCIM Charts, GOM. The "safe fix" (restart Function App / App Service from the Azure page) is **manual**. **No automatic fixes are in place** — everything notifies; nothing pages; out-of-hours calls are made by a person.

## Why so many false/"test" alerts
The phrases are likely **free-text ServiceNow resolution notes** (not in Confluence/Jira). Documented causes:
- The production test user has limited permissions, so tests are only required to pass in **A1** — alerting on prod failures yields expected failures.
- `GlobalUserManagementSiteConfidence` is officially unreliable / false-negative-prone (**CPA-2333**).
- Thresholds disagree (>1 vs >3 synthetic failures); fixed counts used instead of percentages.
- **No suppression** during deployments/maintenance (design-only).
- Untidy rules: duplicate A1 and P1 rules, one flagged "check if still needed".
- Workaround = the manual "verify it's real" step only; no fix tracked except CPA-2333.

## Ownership · volume · automation · APIs
- Standards authored by **John Turner**; service teams own their own telemetry/alerts/SLOs (weekly review); a **Platform/Observability Team** owns global policy but **isn't named**.
- Service→contact (triage runbook): Service Management → `dlr-p1-*-func` (Dan Handrea); User Management → Leon Barrington; Reports/DCIM via GAPI → Igor Papkov.
- Not documented: log/telemetry retention, alert volume, MTTA. (MTTR exists only for support incidents.)
- Automated: rule evaluation, Teams/Slack routing, the SiteConfidenceV2 pipeline, App Insights availability tests. Manual: verify-it's-real, raise the ServiceNow ticket, restarts/rollbacks, out-of-hours calls, assign Incident Commander, PIRs. Design-only: PagerDuty, auto-fixes, auto-ITSM tickets, maintenance suppression.
- APIs: Azure Monitor/ARM APIs and Terraform can manage rules; Azure supports query/ack/suppress but **no GPv2 process uses it**. **Action groups support webhooks** — the clearest automation point (a Logic App could open ServiceNow tickets or tag synthetic alerts).

## Automation possibilities (ranked)
1. **False-alert auto-triage** — auto-verify synthetic alerts (login + App Insights health check), tag/close the expected "prod test user" failures, and page only genuine ones. This is the module's biggest bucket by evidence (n=102). NeedsValidation (needs the A1-vs-prod rule and a suppression/tagging mechanism).
2. **Alert-to-ticket + suppression via action-group webhook** — a Logic App opens the ServiceNow ticket, adds `X-Correlation-Id`, and suppresses during deployments/maintenance (replaces the manual "raise ticket first" step). Ready.
3. **Maintenance/deploy suppression** — calendar/time-window suppression so release windows don't page. Ready.
4. **Fragmented-rule cleanup** — dedupe the A1/P1 duplicates, retire "check if still needed", and finish the Terraform migration with populated action groups. Ready.
5. **OTP/notification delivery monitoring** — the OTP outages (INC1221474, INC0997711) were customer-reported; add synthetic coverage. Ready (ties to Module 7).

## Status
Facts ingested into `PlatformKnowledge` (False-alert auto-triage rewritten; Auto-closure of no-fault tickets updated; 5 new OpenQuestions) on 2026-10-12. Merged into deliverable set 01–07 + final deck.