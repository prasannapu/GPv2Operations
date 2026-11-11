# Module 11 — General Support

Data evidence: 25 tickets (1.0 hrs/mo). **Important data caveat:** in the analysis, "General Support" is the *fallback* bucket — every ticket the keyword taxonomy could not place anywhere else. So this module is a mixed bag: test/placeholder tickets, non-portal requests (facilities, IT help, SQL access, missing drives) and genuinely-uncategorised portal issues. Sources: Global Portal Support process (+ `Global Support Process_GP_GAPI_July 6 2023` PDF), ServiceNow ticket processes, Incident Update Guidance, Roles & Responsibilities, KB & documentation links, Support, Support Rota, KPI Framework, and Jira SM-3072. (Ingested via Rovo; wiki SSO-only.)

## Reality check — "General Support" isn't a real GPv2 category
- GPv2 has **no "General Support" category**. Requests arrive through the **Contact Us** footer form, which offers four categories: **Non-Technical & Functional, Technical, Data, How to & Training**.
- Today that form calls the **old GPv1 API** which **emails GSN (ServiceNow)** — and **returns no ticket reference to the customer** (Design for Contact Us in GPv2). Everything after the submission is **manual** ServiceNow work.
- **Not documented anywhere:** a named owner for general requests, response times specific to them, volume or handle time, or any chatbot.
- Example real ticket (from the design page): *"Need assistance for adding new Global admins and adding users to be able to view current badges and manage them"*, filed Non-Technical & Functional — actually a permissions request.

## Process
- Intended path (**Global Portal Support process**): customer emails / calls / raises a ServiceNow ticket → GCC creates it (calls) → GCC triages and resolves or assigns the right group → **L1 → L2 → L3** as needed. Internal requests/ideas go to the Portal Product Team via a separate **Global Support Requests Portal** (SharePoint guides).
- Routing rules (ServiceNow Support ticket Processes): unassigned → must get an owner within the **CustomerPortal Assignment Group**; not a portal issue → **L1 Service Desk / L1 Global Service Desk** (or L1 ServiceNow), noting why; **inventory data issue → Global Portal-EDS Team**; dormant/contract problem → **L1 Global Service Desk** (Salesforce-owned, technical teams can't resolve); customer ticket with no incident → ask the internal raiser to open one; direct support email (e.g. `interxion.support@aqovia.com`) → convert to a ServiceNow ticket; **INXN EMEA users** → EMEA staff only, L1 tries SOPs/KB then routes to GlobalICT/LocalICT by city (AMS, LON, FRA, PAR…), **supervisor approval first**.
- If unclear: L1 collects the **four essentials**; if it can't, it should do **"a call or screen share with the user… NOT an escalation to L2/L3"** (Incident Update Guidance).
- Agent workflow: claim the ticket; collect the four essentials — **(1) who the users are (email addresses), (2) steps to reproduce with IDs, (3) expected vs actual, (4) exact error text**; resolve or route; then use the templates (reassign checklist, detailed-info request, end-of-day update, resolution confirmation).

## Systems · data · categories
- Involved: **GPv2 Contact Us** form; **ServiceNow (GSN)** incidents; GPv2 **Customer Care API**; the **Knowledge Base** (Global Portal, MFA, INXN, Scale, MPP articles); GCC; Salesforce (dormant/contract issues).
- GPv2 categories: only the four Contact Us ones. **Planned (Option 2 in the redesign): create them as Customer Care tickets with category "General" / subcategory "Other".** Other portals use their own lists (Scale, MPP, EMEA) — they don't share GPv2's.

## Rules
- **Response times:** none defined for general requests. The support-process page classes "general inquiries" as **P4 with response time "TBD"**; the later Priority Levels page sets **P4 = 24h**. Treat **P4 / 24h as the working target, but it isn't written as a rule** for general support.
- **Escalation minimums** before escalating: identity verified; steps to reproduce with IDs, expected vs actual, exact error; scope/impact; environment and recent changes; workarounds tried. Don't escalate before trying to reproduce; don't forward vague notes.
- **When the customer doesn't respond, three rules conflict** (worth resolving): SNOW 2025 "waiting for information" → follow up by Teams/call/email after 3 more days, then reassign to L1 Global/Service Desk; SNOW 2025 "resolved awaiting confirmation" → assign to Global Service Desk; SNOW 2025 "fix pending deployment" → close; **Incident Update Guidance 2026 → resolve** ("guidance from Justin").
- **Self-service:** only the knowledge base, FAQs and SOPs. No documented deflection expectations (a "30% knowledge-based resolution" target appeared only in search summaries — unverified).
- **Common topics:** none is ranked; from the example + KB index they cluster on adding/managing users and admins, login/MFA, INXN access, and inventory data. No how-to answer library exists beyond KB articles.

## Ownership · volume · automation · APIs
- **No named owner.** Closest: the **GPv2 Support Team** and the **CustomerPortal Assignment Group**; Vanya McNamara (KB contact); Arafat (ServiceNow metrics action); Support Rota. Open actions on the support-process page: define ServiceNow metrics (Arafat) and fix the classic INXN portal so tickets land in GSN rather than individual mailboxes.
- Volume/handle time: **not documented**. Only the overall KPI framework (from earlier modules): P4 = 24h SLA, FRT P2 = 2h / P3 = 4h.
- Automated today: only the Contact Us form → email into GSN. Manual: triage, assignment, collecting the four essentials, follow-ups. **No** auto-routing, deflection or chatbot is documented.
- APIs: today the **GPv1 Contact Us API** → email to GSN (returns no ticket ID). **SM-3072 (Pending Approval):** new `POST /contact-us` with JWT auth (fields `accountNumber, email, firstName, lastName, notes, primaryContactEmail, product, supportCategory`; returns 202 + submission id, or 400/401/500) — but **still emails GSN**. **Option 2:** reuse the **GPv2 Customer Care API** with category "General" / subcategory "Other" (already supports get-by-ID, attachments, comments, cancel) — needs a GSN enhancement or a new create API that **returns a ticket ID**.

## Automation possibilities (ranked)
1. **Structured Contact Us intake (Option 2)** — create the request as a Customer Care ticket via the existing API so it gets a **real ticket ID and structured fields**, eliminating the email-into-GSN parsing step and giving the customer a reference. NeedsValidation.
2. **Validate the four essentials at the form** — the form already captures account number, email and category; enforce the required reproduction fields before the ticket reaches L1. Ready.
3. **Knowledge-base suggestion for "How to & Training"** — auto-surface relevant KB articles at submission to deflect low-value tickets. Ready.
4. **Auto-reminder / auto-close after three missed reminders** — implement the conflicting non-response rule consistently. NeedsValidation.

## Status
Facts captured here and reflected in the in-app OpenQuestions (5 Module-11 items on 2026-10-12). No new app playbook was added: the data shows General Support is the taxonomy's fallback bucket, so a keyword playbook would mis-fire (e.g. hijack Integration & API Errors). The honest finding is structural — fix the intake, not the tickets.