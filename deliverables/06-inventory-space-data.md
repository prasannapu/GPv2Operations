# Module 6 — Inventory & Space Data

Data evidence: 47 tickets (3.7 hrs/mo) in the 5-month export; top manual steps are cross-connect related. Sources: Core Data Architecture Overview, Inventory Middleware Layer - What is the Inventory, [WIP] Inventory Middleware, Duplication Analysis, Carma Data in Inventory: High Level Design, Carma into Inventory / Dashboard: Technical Summary, Proxy Spaces, GOM XC Install Flow, GOM Inventory runbooks (ingested via Rovo; wiki SSO-only). Data counts as of Aug 2026: 400,825 legacy rows; Carma 64,488 ports / 2,366 panels / 2,190 cabinets / 231 cages; 470,100 total.

## How a space record reaches the portal
- **Created** in operational systems: FNT, iTRACS, GSN, InSite 1.0, Carma.
- **Staged**: each source copied via its own intermediate store, snapshotted into `sa_inventory` on NL-AMS-ITPDB. Routes — FNT via BI DW; GSN via SNOW Mirror (hourly); EMEA SFDC via Salesforce Partial; InSite via EDS + ADF "Load EDS Assets"; iTRACS snapshotted directly.
- **Merged** in `sa_inventory` (~40 min), gated by the **"Inventory Ready"** check.
- **Published**: IWM Azure Function detects table change → ADF `SP Deployment` pipeline → Inventory DB → `InventoryDeploymentCompleted` → `InventoryAccountParentUpdated` (consumed by User Management).
- **Shown** to customers via the Inventory API, filtered by GUM-imported permissions.
- Maintenance: source data by operational teams; pipeline by Core Data; **Carma data problems are fixed in Carma, not the pipeline** (by design).

## Space objects & connection objects
- Hierarchy: Campus > Site > Floor > Room (CSR / MMR) > Cage > Cabinet > Row/Panel/Port; **Demarcation** holds the name + FNT/GSN IDs (`SEC_FNT_ID`, `SEC_SN_ID`).
- Connections: **Cross-connect** (CSR port → MMR port; merged from FNT + iTRACS), **Precable** (pre-installed, becomes a circuit if >1 "store"), **Backbone** (MMR↔MMR, validated but not exposed), **Direct/Internal** (failed validation, or DLR's own network).
- **Conflict:** Row sits *above* Cabinet in the Portal Access Tree but *inside* Cabinet in the inventory model — must be agreed before building logic.

## Cross-connect order flow (GOM XC Install Flow)
GP: pick precabled pair + Z-end port → reserve both ports **4 hours** → synchronous REST creates the GSN Connectivity Case. The **GP order number = GSN case number = Carma work order number** (same CS number). Provisioner GSN (New→Review) → Carma design + Pending Install → GP receives port status/circuit type/circuit ID from **Carma sync jobs, not GSN** → case auto-closes when Remote Hands completes tasks. Failure → order lands as `GSN_SUBMISSION_ERROR`.

## Identifiers & divergence
- **CKSN**: customer-facing/public-API location ID (GSN name, else `<OpSite>-<Name>`).
- **secid**: GSN bare GUID, Carma `CA-{GUID}`, InSite `IS-`; API dedupes on read. **secid_legacy** = InSite 1.0 CMDB ID (InSite-only).
- **demarcation_name / FullDemarcation**: ETL-generated INXN format. **Site code**: GP `DFW10`, GSN `US.DFW10`, Carma `DFW010`.
- Divergence: FNT/InSite stale FNT ID; InSite↔GSN 1:1 same space under two names; 1:many (Ops split one InSite space into several GSN spaces reusing one CKSN); **Carma never fills `CustomerSpace`**, so `COALESCE(CustomerSpace, LocationApiCode)` misses the GSN row — recommendation: match on `LocationApiCode`.

## Systems & sync cadence
- **System of record**: back-end sources; Inventory DB is the portal's read copy (current-state only — no history rule; the Portal Sync rebuilds front-end tables every run, so manual edits are overwritten).
- Legacy circuits in `ConnectionVirtual`/`PrecableVirtual`/`BackboneVirtual`, validated against iTRACS DER/SOP rules (simplified for FNT). Each run auto-drops self-connected/orphaned/loop-back/partial circuits; failures → DirectConnect.
- **Cadence conflict:** 2026 page = ~60 min full run (treat as current); 2023 page = every 10 min (stale). GOM Carma sync: partial ~30s, full daily 05:00 UTC.
- Carma: **Phase 1 = Fabric + Power BI dashboard only (not portal)**; Phase 2 = scheduled load (hourly–12h TBC) + events, target <5 min; an older load must never overwrite a newer one and an empty staging load must fail — the existing `MSP_Merge_INVENTORY` has an unrestricted `DELETE` that must be guarded to `Source='INV'`.

## Rules
- Assignable levels: Region, Country, Site, Room, Cage, Cabinet; permissions below move down. AH01/AH02/AH08; footprint F01–F06 (all Error, owner "?", unsigned).
- Carma record is published only if its account exists in `inv.Account`; rejects stay in a "Rejected" view with a reason.

## Failure modes & workarounds
- Duplicates InSite↔GSN / FNT↔InSite → Option 1 write GSN CMDB ID into InSite, or Option 2 CKSN 1:1; ~5% modelled as virtual objects.
- No leased space (reseller sub-customer, conduit, panel-only) → **manual proxy space via RITM**, one at a time; STAT/site reviewer approval is the delay; Scenario 5 (no panel in FNT, mostly Scale) has **no solution**.
- Circuit missing → it failed validation and sits in DirectConnect; fix in iTRACS/FNT.
- Stale source record (INC1181518) → deactivate at source. Source link down → previous data stays.

## Owner, volume, automation, APIs
- **Owner gap**: no formal inventory owner since Carma took over; Bryan Tye still active; Carma business contacts Dave Carroll/Bryan Tye, technical Jeff Cox/Joe Pfeifer; architecture by Marc Harry.
- **No ticket volume/handle time documented** (only data counts).
- Automated: batch ETL + validation, account events, permission import, SP Deployment trigger, GP→GSN case creation, GSN↔Carma ESB messaging, auto case close, Carma port-status sync. Manual by design: provisioner/design, Remote Hands, fixing Carma in Carma. Manual for now: proxy spaces (no bulk path, 150+ records), fixing duplicates.
- APIs: **read-only** inventory — public `/inventory/locations`, `/inventory/sites`, `/inventory/sites-locations` (hierarchical, user-filtered, ID = CKSN); internal `/account/{acct}/AccountView`, `/legacy-bans`, `/locations`. **No write API.** Cross-connect written via the order flow (GP→GSN sync REST; GP order API returns `orderStatusCode`, `aEndPort`, `zEndPort`; status on Service Bus topic `sbt-connectivity-case`).

## Open Carma defects
905 panels with no code; 161 circuits show only one end; matching-key change needed; ~1,600 account-to-cabinet links exist only in Carma. (Unverified search-only refs: CDP-1854, CDP-792, CDP-680, CDP-1143, IXUAT-9810.) Jira: ENHC0014026 (dedup, draft), DLROTC-8737 / ENHC0014202 (XC Inventory Uplift #10), INC1181518, SM-2577, SM-2260.

## Automation possibilities (ranked)
1. **Inventory & cross-connect data reconciliation** — continuous cross-source checks (Inventory Ready, duplicate CKSN, one-ended circuits, matching key) and routed alerts. Ready (rules exist).
2. **Sync-health monitoring** — watch partial/full sync freshness and source-availability; fail a run when a source is down instead of silently keeping stale data. Ready.
3. **Duplicate space remediation (InSite↔GSN)** — implement Option 1 (write GSN CMDB ID into InSite) at scale; today it's manual modelling. NeedsValidation.
4. **Proxy-space bulk creation** — batch RITM flow for the 150+ records created one at a time. NeedsValidation (approval model is the blocker).
5. **Carma Phase 2 DELETE guard + newer-wins merge** — prevent the `MSP_Merge_INVENTORY` runaway delete; enforce newer-record-wins. Blocked until Phase 2.

## Status
Facts ingested into `PlatformKnowledge` (Data and configuration sync; new **Inventory & cross-connect data reconciliation** playbook; 5 new OpenQuestions) on 2026-10-12. Merged into deliverable set 01–05 + final deck.