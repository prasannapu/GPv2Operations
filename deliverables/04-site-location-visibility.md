# Module 4 — Site & Location Visibility

Data evidence: 75 tickets (5.6 hrs/mo) in the 5-month export. Source: Global Portal (GPv2) incident export, Confluence via Rovo chatbot (portal-introduction, Import/Export Troubleshooting Guides, Data Clean-up Rules for Global Portal, FNT/iTRACS/Footprint and location mastering data issues, Portal Access Tree Level, INC1181518 postmortem, Duplication Analysis; wiki telxapp.atlassian.net — SSO-only, ingested via chatbot Q&A).

## What fails in this module (from the data)
1. Site/space missing or not visible for the right account — missing hierarchy links (e.g. Cablevision ATL14), retired parent with active sub-spaces (F01), dormant account in GSN (C01/AF01), CKSN on a hidden level like Floor (F05).
2. Wrong account shown / can see but can't act — InSite active but not in GSN (F06); GSN status wins; workaround is to correct status in GSN (not a portal action).
3. Duplicate or renamed sites — CKSN created new instead of matched (F02), two CKSNs for one footprint (F04), FNT vs GSN owner disagreement (F03).
4. Stale legacy data surfacing to the wrong account — INC1181518: P2, 145h 41m; an iTRACS record that "should have been deactivated" kept a footprint mapped to the wrong account; root cause = no automated GSN-vs-iTRACS conflict detection.

## Platform facts (from Confluence)
- **Model**: footprint = leased inventory location; site op-code (InSite DAL1) vs master code (DFW10); **CKSN is the customer-facing ID** (GSN name if it exists, else `<SiteCode>-<Name>` from FNT/InSite); GSN sys_id = `secid`, InSite sys_id = `secid_legacy`; CMDB CI = `demarcationName_sn` (classic INXN format); `FullDemarcation` adds region; `u_short_description` = GSN summary.
- **System of record**: GSN is master for footprint/CKSN/status. Inventory middleware aggregates GSN + iTRACS + OpsView + FNT + InSite 1.0. Target-state: GSN (2024) → **Carma** (page updated Sept 2026). Footprint clean-up owner: Bryan Tye.
- **Portal Access Tree**: assignable at Region, Country, Site, Room, Cage, Cabinet; NOT at City/Campus/Floor/Row/Panel/Port — permissions at non-assignable levels fall down to the nearest assignable one. Leased-status detection exists only for Classic DLR data; **GSN has no leased-status field**.
- **Rules F01–F06** (all errors, no sign-off, clean-up owner blank): F01 retired parent w/ active sub-spaces; F02 InSite CKSN with no GSN match; F03 FNT vs GSN owner disagree; F04 duplicate CKSNs; F05 CKSN on hidden level; F06 InSite active, GSN inactive. Implemented in the Customer Accounts Migration Dashboard (Power BI).
- **Automation that exists**: Inventory ETL (account-location-leaf + demarcations; dropping a source record removes the portal link on next refresh — the INC1181518 behaviour, which is actually the ETL working per design); UAM virtual import + SM shadow imports for cache healing.
- **Automation that is missing (RCA-requested)**: GSN ↔ iTRACS/legacy conflict detection; backup escalation contacts; unhide "can see but can't act" by pushing status corrections (currently manual, requires access even F2 operators lack).

## Automation possibilities (ranked)
1. **Footprint data-alignment monitoring (data-driven)** — formalise F01–F06 + GSN↔iTRACS conflict detection as an alerting job. INC1181518's RCA already demands it. ~$1.9k/mo at $25/h. Readiness: Ready — rules and systems exist today.
2. **CKSN / FNT / iTRACS dedup** — single-match of InSite→GSN (1-to-1 on CKSN or GSN sys_id replicated into InSite, dedupe on sys_id), remove 5% manual delta.
3. **SM cache re-parenting fix** — replace SM-2577 partial re-import with automated cache refresh on account link change (re-parenting/novations); Edge case: current ETL link removal is by design, so this must be a targeted re-import not a generic refresh.
4. **"Arbitration rules" implementation** — F02/F06 workaround is "correct status in GSN"; make it a self-service corrective workflow instead of an internal edit that L1/L2 can't perform.
5. **Classic-DLR leased-status modernisation** — GSN lacks a leased field; supply it via portal or ETL so location-intelligence is accurate post-migration.

## Risks / decisions needed from business
- Who owns footprint clean-up (F01–F06 owner cell blank)?
- Where is the alert surface for data-quality batches: dashboard vs API vs email?
- Confirm Carma timeline before building grounding on GSN-only status semantics.
- Handle times per support tier still undocumented (affects $ savings numbers).

## Status
Facts ingested into PlatformKnowledge (Data alignment monitoring + OpenQuestions updated 2026-10-12). This brief merged into deliverable set 01–03 + final deck.