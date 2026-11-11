# Module 9 — Login & Authentication

Data evidence: 39 tickets (3.0 hrs/mo) in the 5-month export; top manual steps are "Login Page", "Open Login Page", "Open Login". Sources: Global SSO Application spec, SSO Login Service URLs / Flow, Login Service Integration Overview, InfoSec review of SSO solution, 2023-06-29 2FA Enhancement, Global SSO MFA Requirements, Session Timeout Due to Inactivity, Email change/updates, User Profile & Preference design, MPP federation guide, Login Test Runbook, Operations: Monitoring: SLO: Login Service, plus INC1221474 / INC1059186 / INC0997711 and Jira CDP-1881 / CPA-181 / IXUAT-*. (Ingested via Rovo; wiki SSO-only.)

## Reality check
- **Design, not confirmed live:** stricter password rules, lockout after 3 attempts, the authenticator app (TOTP), single logout, and synchronised sessions — the pages record the decision but don't confirm the change is in production.
- **Correction:** **CDP-1881** is the Customer Authorisation *upgrade* story (it also fixes the memory problem) — completed **5 Oct 2026** for release 1.16.0 (.NET 10, EF Core/Dapper, Serilog, StackExchange.Redis, App Insights, Scalar; TeamCity → ADO). Not a stand-alone memory-leak defect.
- **Correction to the monitoring brief:** login metrics **are** retained — **90 days** (Operations: Monitoring: SLO: Login Service).
- **Not documented anywhere:** what an "MFA loop" is or how to fix it, a lockout-unlock procedure, an actual login failure rate, and handle time.

## Lifecycle
| Stage | What happens | Where |
|---|---|---|
| Identity created | App calls the Global SSO User API → invite email; non-federated users confirm their email | Login Service (Duende IdentityServer), SQL Server |
| First login | Choose password, accept T&Cs, set up MFA (2024 spec: SMS or Magic Link) | Login Service UI |
| Login | `/Account/Login`; federated domain → `/Account/FederatedLogin` → customer IdP → `/Account/ExternalLoginCallback`; else password + OTP or magic link | Login Service; Email/SMS Service for OTPs |
| Choose account | `/Account/AccountSelection` (multi-account, no default → choice becomes default); no portals `/Account/NoPortalAccess`; no accounts `/Account/NoAccess` | Login Service calls **Customer Authorisation** |
| Session | Tokens issued, session in **Redis**; GPv2 shows an inactivity modal | Redis / browser / GPv2 |
| Logout | `/Account/Logout` ends the SSO session | Login Service |

## Authentication methods
- **Live:** password + email OTP (**default** for everyone); password + SMS OTP (**SMS optional** — some accounts can't use a phone); magic link (`/Account/MagicLink/{token}`, `/MagicLinkExpired`); federated **OIDC** (Azure AD DLR/Hedgeserv/Marex, PWC, Telenet); federated **SAML 2.0** (HTTP-POST/Redirect).
- **Planned:** authenticator app (TOTP) — **CPA-181, still IN DRAFT**; push after that.
- **To be removed:** email OTP and magic link (don't meet DLR InfoSec policy) — **no date**.
- **Not supported:** social login. **Admin reset:** Login Admin (`loginadmin.digitalrealty.com`) — unverified. **Lost phone / MFA:** a 2FA-recovery flow exists only in the draft diagram.

## Systems & identity sync
- **Login Service (Duende IdentityServer)** = system of record for identities; OAuth2/OIDC + SAML provider; **email is the global unique ID**. Identity Server DB (SQL Server) holds credentials; **Redis** holds sessions/tokens.
- **Customer Authorisation Service** resolves account hierarchy/permissions at login (on-prem, behind F5). **GUM** masters roles/permissions and keeps a copy of name/phone, but identity attributes/preferences are mastered in **SSO**.
- GUM ↔ SSO: GUM calls SSO internal APIs to create/update users; SSO publishes a `UserUpdated` Service Bus event only when something changed (loop avoidance); GUM updates and exports to legacy.
- **Telx SFDC → SSO: sources disagree on frequency** — the User Profile design says a 5-minute batch `POST /Users`; an earlier source said hourly. Confirm with Portals & Auth.
- Email change (target): hub-and-spoke with the IdP as hub — GUM → **User Sync Service** → Duende Admin API `PUT /identity/users/{userId}`; payload `aspIdentityId, clientId, oldEmail, newEmail, externalID, emailChangedDate`. The MPP "new identity on email change" is the problem this is meant to fix; **the target is not confirmed live.**
- MPP federated onboarding (Telx SFDC): `MPP_exclude` unchecked, portal role Admin, email unmasked; owned by SFDC Support (sfdcsupport@digitalrealty.com).

## Claims, rules
- Claims: `email`, `is_federated`, `customer_id` (**parent account; a token is limited to one parent at a time**), `customer_sf_id`, `locale/given_name/family_name`, `role`. Sample GPv2 token: `sub, sid, idp: local, amr:["pwd"], account_number, client_id: planbglobalportalui`, scopes `openid, user_management_profile, resource.usermanagementapi, offline_access`. **No MFA claim documented** (only "SMS number verified", IXUAT-8018). Identity in SQL Server, sessions in Redis, tokens in the browser.
- InfoSec password/session rules (2022–23): lockout **7→3 attempts** (signed off, **not confirmed configured**); password strength stricter (letter/number/special, no name/dictionary) — **not signed off** (IXUAT-7817/7852/7926); expiry 90 days w/ 10-day warning (signed off); reuse last 10→24 ("already reconfigured"); PBKDF2-HMAC-SHA256 (signed off); SSO session max 1h→8h (**to implement**, IXUAT-7815); web app session 20-min rolling refresh; token lifetimes ID 5 min / auth code 5 min / access 60 min / **refresh 30 days single-use** — but the 2024 Session Timeout page says **2 weeks** (pages disagree).
- Inactivity: after 15 min idle a modal counts down 5 min ("Keep Me Signed In" / "Log Out Now"), else logout + explanation (IXUAT-9506/9606/9607). Planned: shared idle time across GPv2/MPP/INXN (CPA-1884/1885) and single logout (CPA-77/CPA-1883) — status unconfirmed.
- Federation is decided by **email domain**; internal/privileged DLR users always go through Azure AD. MFA for federated users is left to the customer IdP (inferred). InfoSec has no preferred MFA app and doesn't want a 2FA helpdesk. No EMEA-only login rule; Login Service runs in a single region (Azure West Europe).

## Failure modes
- Nobody gets an OTP — INC0997711 (function lost its `wwwroot`), INC1221474 (bad config) → restart/roll back; **SMS or SSO fallback**.
- Can't log in at all — **INC1059186** Customer Authorisation Service outage (P1, 1h26m / 31 min active).
- Permission timeouts at login — IXUAT-10737 (`Won't Fix`; superseded).
- Lockout / "MFA loop" — **no documented procedure**; lost-phone recovery is draft-only.
- Login synthetic test alerts after >3 failures (the automated detector).

## Ownership · volume · automation · APIs
- Login Service / Email / SMS / Identity Server DB: Portals & Auth, **Alex Sommerville**. Customer Authorisation: User Access Management, **Leon Barrington** (upgrade under Core Data). Profile Service: Marc Harry. Redis/Service Bus/F5: Eduard Tache. ServiceNow User API: Anjo Joostens. MPP federation: SFDC Support (Rupam Srivastava). Session-timeout design: Vijay Vadher, Leon Barrington, Mustafa Arif. 2FA/profile designs: Ada Fu.
- Volume: **64,579 logins / 11,926 users in 30 days** (Sep 2023, the only measured figure). No actual failure rate — targets only: ≥99.9% success, p95 latency ≤400ms, non-credential errors ≤0.5%, token issuance p95 ≤200ms, SLA 99.8% (~43 min/month). No handle time; INC1059186 = 1h26m, INC1221474 ≈39 min.
- Automated: domain-based SSO redirect, OTP/magic-link send, self-service reset, expiry warnings, inactivity logout, account selection, `UserUpdated` events + legacy exports, Telx SFDC→SSO batch sync, login synthetic test. Manual: per-customer federation setup + MPP federation via SFDC Support, Login Admin actions, restarting Customer Authorisation, test users. **Design only: paging on-call SRE on P1 availability.**
- APIs: **Global SSO User API** `POST /Users` (internal, API-key; GUM wraps behind OAuth2); public profile endpoint + `/connect/userinfo`; email change via Duende Admin `PUT /identity/users/{userId}` + event (target); **password reset = UI only** (`/Account/ForgotPassword`, no API); **no MFA-unlock/2FA API** (Login Admin UI only, unverified); **no session-inspection API** (AdminUI unticked); permissions via Customer Authorisation API (`GetUserPermissionsForAccount`).

## Automation possibilities (ranked)
1. **MFA recovery / lockout self-service** — automate lost-phone MFA reset and lockout unlock (no API/procedure today; only a draft flow). NeedsValidation.
2. **Login reliability coverage** — the login synthetic test exists; extend to OTP delivery and an auth-synthetic for the auth service itself (INC1059186 was found by users). Ready.
3. **Identity/email-change sync (User Sync Service)** — replace the MPP "new identity on email change" with the hub-and-spoke Duende update. Ready (target design).
4. **InfoSec policy enforcement** — actually apply the 3-attempt lockout, password-strength rules and 8-hour session; today they're signed off/raised but unconfirmed live. NeedsValidation.
5. **Single logout / shared idle session** (CPA-77/1883/1884/1885) — eliminate cross-app session drift. NeedsValidation.

## Status
Facts ingested into `PlatformKnowledge` (Password and MFA self-service reset rewritten) + 5 new OpenQuestions on 2026-10-12. Merged into deliverable set 01–08 + final deck.