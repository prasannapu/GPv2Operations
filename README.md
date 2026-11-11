# GPv2 Incident Resolution Accelerator

> A support operations intelligence platform focused on investigation readiness,
> escalation ownership, resolution patterns, and automation potential.

The application helps support engineers move from a reported issue to the next
best check and escalation path without treating historical ticket volume as the
primary operational signal.

---

## Highlights

| Module | What it does |
| --- | --- |
| **Support Operations Dashboard** | Action-oriented control center with quick links, module issue/outcome/readiness summaries, top operational insights, and available investigation playbooks. |
| **GPv2 Resolution Navigator** | A global investigation control room launched from the application header or Dashboard. It turns a symptom into issue classification, confidence, a next best action, an Issue → Validation → Verification → Resolution → Escalation flow, resolution patterns, and automation opportunities. |
| **Investigation Playbooks** | Presents concise checks and pass/fail actions for support engineers, with resolution patterns and escalation ownership instead of chat-style responses. |
| **Operations Intelligence** | Focuses on support activities, qualitative investigation/escalation frequency, common resolutions, and potential improvements without displaying incident totals. |
| **Automation Discovery** | Presents a process-improvement portfolio with business impact, expected benefit, estimated support effort, and automation potential. Theme-derived entries remain in Idea status until a portfolio owner records review or approval; savings are not represented as validated. |
| **Incident Explorer** | Supports aggregated theme exploration and filtering without emphasizing request-volume counts. |

Design system: consistent executive-style page headers, responsive module and
theme cards, concise status signals, and scannable operational workflows across
the primary navigation pages.

---

## Tech stack

**Frontend** — React 19 · TypeScript · Material UI · Recharts · d3-force · React Router · Vite
**Backend** — .NET 8 Web API · Clean Architecture · Entity Framework Core · SQLite

```
GPv2_IncidentIntelligence_Copilot
├─ src/                                  # .NET 8 solution (Clean Architecture)
│  ├─ IncidentIntelligence.Domain        # Entities, enums, operational catalogue
│  ├─ IncidentIntelligence.Application    # DTOs, service interfaces, analytics / AI engines
│  ├─ IncidentIntelligence.Infrastructure # EF Core SQLite, repository, data seeder
│  └─ IncidentIntelligence.Api            # REST controllers, DI, CORS, Swagger
└─ web/                                   # React 19 + TypeScript front end
```

The AI analysis is implemented as a deterministic, explainable analytics engine in the
Application layer (text/pattern analysis, clustering heuristics, savings estimation and an
intent-driven Copilot). This keeps the MVP fully self-contained — no external LLM keys
required — while producing realistic, consistent results.

---

## Running locally

### Prerequisites
- .NET SDK 8.0+
- Node.js 20+

### Configure the internal login

The app uses a built-in local account and does not require Microsoft Entra ID,
Azure App Registration, or another identity provider. It intentionally does not
include public sign-up: the configured account is shared by internal users.
The API refuses to start if credentials are missing or the password is shorter
than 12 characters.

Set development credentials in .NET user-secrets (kept outside this repository):

```powershell
dotnet user-secrets set "Authentication:Username" "admin" --project src/IncidentIntelligence.Api
dotnet user-secrets set "Authentication:Password" "replace-with-a-long-random-password" --project src/IncidentIntelligence.Api
```

Choose your own password and do not commit credentials to `appsettings*.json`.
The API hashes the configured password with ASP.NET Core's password hasher and
issues an HttpOnly, eight-hour authentication cookie. State-changing requests
also require an antiforgery token.

### 1. Start the API

```powershell
dotnet run --project src/IncidentIntelligence.Api
```

- API: <http://localhost:5080>
- Swagger: <http://localhost:5080/swagger>
- On first run the SQLite database (`gpv2-incidents.db`) is created and seeded with
  **3,421 incidents across 6 months**.

### 2. Start the web app

```powershell
cd web
npm install
npm run dev
```

Open <http://localhost:5199> (the dev server proxies `/api` to the backend on port 5080;
set `VITE_API_BASE` to override the API URL).
Sign in with the username and password configured above.

### Deploy without Azure

For a small internal deployment, run the API on a Linux VM, Windows Server/IIS,
or a single Docker host; serve the built `web` app with the same host and reverse
proxy `/api` to the .NET API. Use HTTPS. Set these API environment variables in
the host's secret/configuration manager rather than in source control:

```text
Authentication__Username=<internal account name>
Authentication__Password=<long random password, at least 12 characters>
Cors__AllowedOrigins__0=https://your-internal-app.example.com
ConnectionStrings__Default=Data Source=/var/lib/incident-intelligence/gpv2-incidents.db
```

The SQLite database path must be on a persistent, writable disk; back it up.
On Windows, use a service-owned path such as
`Data Source=C:\ProgramData\IncidentIntelligence\gpv2-incidents.db`.
Build the frontend with `npm run build` in `web` and serve `web/dist`. Configure
the reverse proxy so `/api` and the frontend share the same HTTPS origin. If you
host the frontend on a separate origin, set `VITE_API_BASE` to the API URL and
add that exact frontend origin to `Cors__AllowedOrigins`; browsers may block
cross-site cookies, so same-origin reverse proxying is preferred.

This local account is suitable for a trusted internal MVP. It is one shared
account (not separate user provisioning, roles, password reset, or audit trail).
For multiple individually managed users, use ASP.NET Core Identity with a
persistent user database or a self-hosted identity provider such as Keycloak.
Neither option requires Azure.

---

## Key API endpoints

| Method | Endpoint | Purpose |
| --- | --- | --- |
| GET | `/api/dashboard/summary` | KPIs, charts, heatmap, CEO summary |
| GET | `/api/dashboard/meta` | Dataset metadata (counts, months, status) |
| GET | `/api/incidents` | Paged + filtered incident search |
| GET | `/api/incidents/filters` | Distinct filter option values |
| GET | `/api/incidents/{id}` | Incident detail with notes + AI summary/RCA |
| GET | `/api/automation/opportunities` | AI automation discovery portfolio |
| GET | `/api/clusters` | Cluster graph (nodes + links) |
| GET | `/api/insights` | Executive insights & automation roadmap |
| POST | `/api/copilot/ask` | Natural-language Copilot |
| POST | `/api/operations/triage` | Issue summary, five-phase investigation playbook, historical outcomes, resolution categories, and escalation owner |

Triage returns concise playbook actions rather than KB article content. The Resolution Navigator is available from the global header on every page and the Dashboard Quick Actions; it is not a standalone sidebar destination.

Nine available KB PDFs have been transformed into symptom-led decision playbooks. The Navigator does not render their article text; it presents issue symptoms, exact validation decisions, pass/fail next actions, expected outcomes, and escalation conditions. SQL and supporting API/role-validation evidence remain collapsed under **View Technical Checks**. Database guidance adapted from KB0102527 is attached to relevant account, access, site/location, migration, and DCIM scenarios. These are references for authorized Database team members only: the application does not execute SQL, and examples use placeholders. Follow approved read-only procedures and share only sanitized findings. Optional screenshots are shown in a separate collapsed **View Example(s)** panel when a playbook includes screenshot references. The current nine PDFs contain no embedded screenshots, so no screenshot panel appears for them. For future KBs, add approved screenshot files under `web/public/kb-screenshots` and set the matching playbook's `Screenshots` references to their `/kb-screenshots/...` paths.

The available playbooks cover:

- Disabled sites in the Add Site & Locations dropdown (KB0102662)
- Historical Service Tickets missing after account migration (KB0102649)
- Customer Care stuck while loading sites (KB0102648)
- User migration/import eligibility and profile conflicts (KB0102638)
- GUM-to-legacy permission export mismatches (KB0102635)
- Disabled Portal Access hierarchy checkboxes (KB0102599)
- New Permanent Badge request processing (KB0102597)
- Account Switcher visibility and authorization (KB0102131)
- Ticket details blocked by a TelxSFDC case record type (KB0102666)
- Account migration/Inventory record missing; user account, site, or location access; DCIM location information (database guidance from KB0102527)

The remaining KBs can be added later using the same investigation-playbook structure.

The reported post-migration InSite **Approve Additional Charge** permission issue is included as a priority check: compare source role/mapping, authorization export/event, and effective InSite permission; do not approve Remote Hands requests as a workaround. When the remaining KB articles are available, they can be seeded into the existing knowledge repository to expand this guidance.

Example Copilot request:

```json
{ "message": "What are the top automation opportunities?", "history": [] }
```

---

## Sample Copilot questions

- "What are the top automation opportunities?"
- "Summarize User Management incidents."
- "Which category consumes most support effort?"
- "Generate executive summary."
- "Show incidents related to migration."
- "Show me the top RCA patterns."
