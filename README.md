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
| **GPv2 Resolution Navigator** | A full-page investigation workspace at `/investigation/:playbookId`, launched from the application header, Dashboard, or a module. Guided and Expert modes share step decisions, KB-derived checks, escalation context, progress, and a copyable summary. |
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
**Backend** — .NET 10 Web API · Clean Architecture · Entity Framework Core · SQLite

```
GPv2_IncidentIntelligence_Copilot
├─ src/                                  # .NET 10 solution (Clean Architecture)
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

### Configure authentication

The React login uses Supabase Auth email/password authentication. Public sign-up
should remain disabled; provision users through Supabase invitations. After
Supabase sign-in, the API validates the access token with Supabase Auth and
issues its existing HttpOnly application cookie. Configure
`Authentication:Mode` as `Supabase` to use this flow; this mode requires
`Supabase:Url` and `Supabase:PublishableKey` and disables the local-login
endpoint. The mode defaults to `Local` for development compatibility. Local
mode requires `Authentication:Username` and `Authentication:Password` (at
least 12 characters) and enables the local-login endpoint.

For Supabase authentication, set these values in .NET user-secrets (kept outside
this repository):

```powershell
dotnet user-secrets set "Authentication:Mode" "Supabase" --project src/IncidentIntelligence.Api
dotnet user-secrets set "Supabase:Url" "https://<project-ref>.supabase.co" --project src/IncidentIntelligence.Api
dotnet user-secrets set "Supabase:PublishableKey" "<publishable-key>" --project src/IncidentIntelligence.Api
```

For local account authentication instead, set `Authentication:Mode` to
`Local` (or omit it) and configure `Authentication:Username` plus
`Authentication:Password`.

The Supabase URL must be the project base URL, without `/rest/v1`. The
publishable key is public; do not use a service-role key, database password, or
PostgreSQL connection string in the browser or for this authentication flow.
Keep the local-account password and other private configuration out of
`appsettings*.json`. State-changing API requests require an antiforgery token.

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
set `VITE_API_BASE` to override the API URL). Sign in with an invited Supabase
email and password. Vite reads the Supabase project URL and publishable key
from `web/.env.local`; the API needs the corresponding `Supabase:Url` and
`Supabase:PublishableKey` values in its own configuration.

### Local Copilot chat

The authenticated Copilot chat grounds answers with matching published KB
playbooks and uses aggregated incident analytics for questions about trends,
counts, and similar analysis. Ollama is the default local provider. Its default
model is `qwen2.5:3b`; download it once if needed:

```powershell
ollama pull qwen2.5:3b
```

Ollama must be running on the API host. Configure another local Ollama endpoint
or model with `Copilot__Ollama__BaseUrl` and `Copilot__Ollama__Model`. Keep
Ollama's API private; do not expose port 11434 to the public internet.

KB references in completed Copilot answers are linked only after the authenticated
API resolves the article number and version from the configured
`Data:PlaybookSource`. JSON mode resolves against the configured JSON source;
PostgreSQL mode resolves against `KnowledgeArticles`. An unversioned reference
selects the highest numeric version (for example, `1.10` over `1.9`); the selected
version is shown in the answer and article viewer. References that do not resolve
remain unverified, with actions disabled. The Sources Checked cards
represent KB playbooks retrieved for grounding; references mentioned only in the
generated answer are shown separately. Copilot cards prioritize starting the
matching guided playbook; **View Original KB** is a secondary, read-only source
verification option. The handoff preserves the selected KB number and version,
uses the existing playbook decision flow, and does not change the database schema.

For hosted inference, the API can use Groq's OpenAI-compatible chat-completions
endpoint. Set the provider and store the API key only in the API's user-secrets
store or deployment secret manager:

```powershell
dotnet user-secrets set "Copilot:Provider" "Groq" --project src/IncidentIntelligence.Api
dotnet user-secrets set "Copilot:Groq:ApiKey" "<your Groq API key>" --project src/IncidentIntelligence.Api
```

Alternatively, configure deployment secrets as `Copilot__Provider=Groq` and
`Copilot__Groq__ApiKey=<secret>`. The endpoint and model default to
`https://api.groq.com/openai/v1/` and `llama-3.3-70b-versatile`; override them
with `Copilot__Groq__BaseUrl` and `Copilot__Groq__Model` if needed. The Groq
base URL must use HTTPS. The key is used only by the API and is never exposed
to the frontend. Ollama remains the default when `Copilot:Provider` is unset.

When Groq is selected, the user's current question, recent conversation turns,
matched KB excerpts, and (for analytics questions) aggregated incident analysis
are sent to Groq to generate the response. Confirm your organization's data
handling approval and Groq's current terms and account limits before using
production data. A free-tier/API key does not imply a production SLA.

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

### Playbook article source

For non-PostgreSQL local runs, the API defaults to `Data:PlaybookSource=Json`.
JSON and PostgreSQL playbook sources must contain approved sanitized service-ticket
demo articles, identified by the demo metadata markers. Unsanitized source records
are rejected at startup. Local JSON and CSV source exports are intentionally not
checked in because they may contain private incident, contact, or internal
knowledge-base data. For local JSON use, provide an approved file and set
`Data__PlaybookSourceFilePath` and, when needed, `Data__SeedFilePath` to its location.

To load articles from PostgreSQL, set `Database__Provider=Postgres`,
`Data__PlaybookSource=Postgres`, and provide `ConnectionStrings__Postgres`
through the host's secret/configuration manager. PostgreSQL mode always selects
that source and rejects JSON fallback. The API loads matching sanitized PostgreSQL
articles asynchronously in `SourceOrder` before accepting requests. If the
configured source is unavailable or invalid, startup fails instead of silently
substituting data from another source. Original KB JSON is excluded from publish
and API build output.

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
| POST | `/api/copilot/ask` | Authenticated local AI Copilot grounded in incident analytics and KB playbooks |
| POST | `/api/operations/triage` | Issue summary, five-phase investigation playbook, historical outcomes, resolution categories, and escalation owner |
| GET | `/api/knowledge/articles/{number}?version={version}` | Authenticated KB article details; omitted version selects the highest numeric version |
| POST | `/api/knowledge/articles/{number}/investigation?version={version}` | Start the exact article's existing guided investigation |

Triage returns concise playbook actions rather than KB article content. The Resolution Navigator opens as a dedicated full-page workspace from the global header, Dashboard Quick Actions, module detail, or a KB article recommendation. Investigation decisions remain in browser memory only; they are not persisted to the server and are lost on refresh, tab close, or sign-out.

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
