# SPEC.md — `feat-009-deploy-aws-uat` (Phase 8: AWS EC2/RDS Deployment, Nginx Hardening & V4.3 / API v2.4.0 UAT)

> **Feature Slug:** `feat-009-deploy-aws-uat`
> **Version:** `2.2.0` (SemVer — Minor Sync: 32 tables, 21 `PolicySettings`, 73 REST + 1 Hub, removed `BOOK-06`, added UAT for attendance, phone booking, customer reports, revenue/payroll Excel exports, `PayosPendingOrders`)
> **Status:** `DRAFT`
> **Spec Depth:** `Formal` (Production Reverse Proxy rate limiting & JSON Gzip compression, persistent DataProtection keys, secret-free `deploy/` package, and full UAT verification of all **32 tables, 21 `PolicySettings`, 73 REST endpoints + 1 SignalR Hub + 4 performance/resilience NFRs**)
> **Architecture Profile:** `.sdd/architecture-profile.md` (`v1.0.0` — `APPROVED`)
> **Single Source of Truth:** `docs/BUSINESS_SPEC_V4.3.md`, `docs/API_REGISTRY.md` (`v2.4.0` — `73` REST Endpoints + `1` SignalR Hub), `pbs-be/sql/README.md`, `plans/261217-*`

---

## 1. Context & Goal

Package and verify the production deployment of Phantom Barber (`pbs-be` + `pbs-fe`) on a single AWS EC2 (Ubuntu 24.04 LTS, `Asia/Ho_Chi_Minh`) + AWS RDS SQL Server (`SE Asia Standard Time`) behind Cloudflare DNS/WAF/Turnstile and Nginx, enforcing all **API v2.1.0 performance & resilience rules**, **Ponytail lite-code maintainability** (smallest complete deployment scripts/configs, zero unnecessary wrappers, explicit validation), and validating all **29 SQL tables, 27 `PolicySettings`, 68 REST endpoints + 1 SignalR Hub (`HUB-01`) + V4.3 end-to-end flows**.

---

## 2. Actors & Roles

| Actor | Responsibility |
| :--- | :--- |
| DevOps / Human Director | Provisions AWS RDS/EC2, configures `/etc/pbs/pbs.env` (real secrets outside repo), runs `deploy/deploy.sh`, and executes UAT sign-off. |
| `Nginx` Reverse Proxy | Terminates origin traffic, serves SPA + `/uploads/` + `/mediapipe/`, enforces `limit_req` rate limits (including `BOOK-06`) & `gzip on` for `/api/v1/*`, proxies `/api/v1/*` and `/hubs/*` WebSockets to Kestrel (`127.0.0.1:5000`). |
| `Pbs.Api` (`systemd`) | Single ASP.NET Core process running REST API (`68` endpoints), SignalR `HUB-01`, `IMemoryCache` (27 `PolicySettings`, POS PayOS 15m cart, `BOOK-06` 5m slot holds, public catalog cache), `AddRateLimiter`, `AddResponseCompression`, named `15s` `HttpClient`s, and `MinuteCronWorker`. |

---

## 3. Functional Requirements (EARS Notation)

- **REQ-001 (Reverse Proxy & Forwarded Headers):** WHEN `Pbs.Api` runs behind Nginx on loopback (`127.0.0.1`), the system SHALL process `X-Forwarded-For` and `X-Forwarded-Proto` via `UseForwardedHeaders` at the start of the middleware pipeline so `RemoteIpAddress` and `Request.Scheme` reflect the real client IP and HTTPS protocol (for Rate Limiting and `Secure` `pbs_guest_token` cookies).
- **REQ-002 (Persistent DataProtection Keys):** WHEN `DataProtection:KeyDirectory` is configured in production, the system SHALL persist ASP.NET Core Data Protection keys to that directory so `pbs_guest_token` cookies survive `systemd` restarts.
- **REQ-003 (Nginx Rate Limiting — `limit_req_zone` / `limit_req`):** `deploy/nginx-pbs.conf` SHALL define `limit_req_zone` directives (keyed by client IP / `CF-Connecting-IP` fallback `$binary_remote_addr`) and apply `limit_req` with HTTP `429` status on:
  - Public APIs (`/api/v1/public/*` — `CAT-01..06`).
  - Slot calculation and Guest booking/lookup (`BOOK-01`: `/api/v1/bookings/slots`, `BOOK-02`: `/api/v1/bookings`, `BOOK-04`: `/api/v1/bookings/lookup`; `BOOK-06` removed in `v2.3.0`).
  - Auth sensitive endpoints (`AUTH-01`: `/api/v1/auth/otp`, `AUTH-03`: `/api/v1/auth/token`).
- **REQ-004 (Nginx JSON Compression & Static/WebSocket Routing):** `deploy/nginx-pbs.conf` SHALL enable `gzip on;` with `gzip_types application/json application/javascript text/css text/plain image/svg+xml;` covering all `/api/v1/*` JSON responses, route `/` (SPA fallback), `/uploads/`, `/mediapipe/` (`.wasm`/`.task` caching for offline `/styles`), and `/hubs/` (WebSocket `Upgrade`/`Connection` headers for `HUB-01`), and forward `CF-Connecting-IP` / `X-Forwarded-For`.
- **REQ-005 (Secret-Free Deployment Artifacts):** The repository SHALL provide ready-to-use, secret-free deployment artifacts under `deploy/`: `pbs-api.service`, `pbs.env.example`, `nginx-pbs.conf`, `deploy.sh`, and `DEPLOYMENT_AND_UAT.md`.
- **REQ-006 (V4.3 & API v2.4.0 UAT Checklist — 32 Tables, 21 Policies, 73 Endpoints + 1 Hub + 4 NFRs):** `deploy/DEPLOYMENT_AND_UAT.md` SHALL contain an end-to-end UAT checklist verifying:
  1. **Database & Seed:** Exact **32 SQL tables** (`01_schema_v4_3.sql` incl. `ManagerAttendances`, `PayosPendingOrders`, `CustomerReports`) and **21 `PolicySettings`** (`02_seed_reference_v4_3.sql`) on AWS RDS (`Time Zone = SE Asia Standard Time`).
  2. **Complete API Surface:** All **73 REST endpoints** (`AUTH`: 7, `CAT`: 6, `BOOK`: 5, `REC`: 8, `PAY`: 4, `INV`: 3, `HR`: 11, `CNT`: 7, `RPT`: 2, `ADM`: 20) + **1 SignalR Hub (`HUB-01`)** + offline `/styles` AI face scan (0 image upload requests).
  3. **End-to-End Feature UAT Scenarios:**
     - Lounge Pre-order 18+, Chemical Safety Alert, Staff Phone Booking (`BOOK-02` `Source='PHONE'`), Pause Walk-in & *"Ghi chú ca"* (`REC-07`), Staff/BM Customer Violation Reports (`REC-08` → `ADM-19..20` `STAFF_REPORT`), `PayosPendingOrders` restart resilience & `0₫` cash payments, Shift Swap 3-step & Attendance (`HR-09..11`), Barber Retention Rate + Revenue 3-sheet & Monthly Payroll 4-sheet Excel exports (`RPT-01`), `/book` category panel `←`/`→`.
  4. **All 4 Performance & Resilience NFRs:** Rate Limiting (`429`), Response Compression (`gzip`/`br`), Public Catalog Caching + Eviction, and `15s` HttpClient Hard Timeout outside DB Transactions.
- **REQ-007 (Release Build & Publish Gate):** Both `pbs-be` (`dotnet test`, `dotnet publish -c Release`) and `pbs-fe` (`npm run lint`, `npx tsc --noEmit`, `npm run build`) SHALL pass with 0 errors.

---

## 4. Non-Functional Requirements (Measurable — API v2.1 Performance & Resilience)

- **NFR-001 (Rate Limiting Defense-in-Depth — API v2.1 Rule #1):** Both Nginx (`limit_req` -> `429`) and ASP.NET Core (`AddRateLimiter` -> `429 RATE_LIMITED`) protect `BOOK-01`, `BOOK-02`, `BOOK-04`, **`BOOK-06`**, `AUTH-01`, `AUTH-03`, and `/api/v1/public/*`.
- **NFR-002 (Response Compression — API v2.1 Rule #2):** Nginx `gzip on` + ASP.NET Core Gzip/Brotli compress `/api/v1/*` JSON payloads.
- **NFR-003 (Public Catalog Caching & Eviction — API v2.1 Rule #3):** `CAT-01..02` and `CAT-05..06` return `Cache-Control` headers and reflect updates immediately after `ADM-*` or `CNT-03..04` eviction.
- **NFR-004 (HttpClient `15s` Hard Timeout — API v2.1 Rule #4):** Outbound PayOS and Turnstile HTTP clients enforce `15s` timeout and never execute inside a DB Transaction.
- **NFR-005 (Zero Secrets & Ponytail Clarity):** `deploy/pbs.env.example` and all `deploy/*` files contain placeholder values only (zero real credentials/keys) and remain concise, readable, and directly executable.

---

## 5. Data & API Contract Summary (API v2.1.0)

- **New APIs:** None (`0` unregistered routes added).
- **Verified Surface:** Full `docs/API_REGISTRY.md` `v2.1.0` (`68` REST endpoints + `HUB-01`).
- **Database:** Existing **29-table** `PhantomBarberDb` (**27 `PolicySettings`**) deployed on AWS RDS SQL Server (`Time Zone = SE Asia Standard Time`).

---

## 6. Acceptance Criteria (BDD) & Definition of Done (DoD)

- **AC-01 (Backend Hardening):** `Program.cs` registers `ForwardedHeadersOptions`, optional `DataProtection:KeyDirectory`, `AddRateLimiter` (including `BOOK-06`), `AddResponseCompression`, and named `15s` `HttpClient`s without adding any unregistered route.
- **AC-02 (Nginx Rate Limiting & Gzip):** `deploy/nginx-pbs.conf` configures `limit_req_zone` + `limit_req` (status `429`) for `/api/v1/public/*`, `BOOK-01` (`/api/v1/bookings/slots`), **`BOOK-06` (`/api/v1/bookings/slot-holds`)**, `BOOK-02`/`BOOK-04` (`/api/v1/bookings*`), `AUTH-01` (`/api/v1/auth/otp`), and `AUTH-03` (`/api/v1/auth/token`), enables `gzip on` for `application/json` on `/api/v1/*`, routes `/`, `/uploads/`, `/mediapipe/`, `/api/v1/`, and `/hubs/` (WebSocket Upgrade).
- **AC-03 (Secret-Free Env & Complete V4.3 UAT Checklist):** `deploy/pbs.env.example` documents every config key with placeholders only; `deploy/DEPLOYMENT_AND_UAT.md` covers all 29 tables, 27 `PolicySettings`, 68 REST endpoints, `HUB-01`, all V4.3 scenarios (Lounge Pre-order 18+, Chemical Safety Alert, Slot Hold 5p, Pause Walk-in, Handover Note, Shift Swap 3-step, Barber Retention Rate, `/book` `←`/`→` panels), and all 4 performance/resilience NFRs.
- **AC-04 (Release Gate):** `dotnet test pbs-be/Pbs.sln`, `dotnet publish pbs-be/Pbs.Api/Pbs.Api.csproj -c Release`, `npm run lint`, `npx tsc --noEmit`, and `npm run build` all pass with 0 errors.
- **DoD:** All `deploy/*` artifacts verified secret-free, `AC-01..AC-04` satisfied, and execution review recorded.

---

## 7. Out of Scope

- Multi-node Kubernetes/Redis/Load Balancer scaling (architecture is fixed to single EC2 + single RDS MSSQL).

---

## Migration, Rollback & Risk (v2.1.0 Minor Expansion)

- **Migration Strategy:** Update `deploy/nginx-pbs.conf` to include `BOOK-06` (`/api/v1/bookings/slot-holds`) in `zone=pbs_slots`, and expand `deploy/DEPLOYMENT_AND_UAT.md` to verify all V4.3 + API v2.1.0 deliverables (29 tables, 27 policies, 68 REST + 1 Hub).
- **Rollback Plan:** Keep AWS RDS `PhantomBarberDb` intact and revert `deploy/nginx-pbs.conf` and `deploy/DEPLOYMENT_AND_UAT.md` to `v2.0.0` if rejected.
- **Key Risks:**
  1. Overly strict `limit_req` burst settings on `BOOK-06` blocking legitimate users changing time slots on `/book` — mitigated by placing `/api/v1/bookings/slot-holds` in `zone=pbs_slots` with a tuned burst + `nodelay`.
  2. Double compression or BREACH concerns — mitigated by compressing JSON API responses at Nginx/Kestrel cleanly with `gzip_proxied any`.
  3. Restarting `pbs-api.service` during peak hours clears in-memory `BOOK-06` 5m slot holds and `PAY-01` 15m POS PayOS carts — mitigated by documenting off-peak deploy window in `deploy/DEPLOYMENT_AND_UAT.md`.

---

## Changelog

### v2.2.0 (2026-12-17)
- **Codebase & Plans Sync (`API_REGISTRY.md` `v2.4.0`):** Updated UAT & deploy target to **32 SQL tables, 21 `PolicySettings`, 73 REST Endpoints + 1 SignalR Hub (`HUB-01`)**; removed `BOOK-06` slot-hold route; noted `PayosPendingOrders` DB persistence across restarts; added UAT coverage for attendance (`HR-09..11`), phone booking (`BOOK-02`), staff customer violation reports (`REC-08`, `ADM-19..20`), and revenue/payroll Excel exports (`RPT-01`).

### v2.1.0 (2026-12-13)
- **V4.3 & API v2.1.0 Deployment & UAT Update:**
  - Extended Nginx `limit_req` (`REQ-003`, `NFR-001`, `AC-02`) to explicitly cover `BOOK-06` (`/api/v1/bookings/slot-holds`) alongside `BOOK-01/02/04`, `AUTH-01/03`, and `/api/v1/public/*`.
  - Updated UAT checklist (`REQ-006`, `AC-03`) to verify **29 tables, 27 `PolicySettings`, 68 REST Endpoints + 1 Hub**, Lounge Pre-order 18+, Chemical Safety Alert, Slot Hold 5p, Pause Walk-in, Handover Note, Shift Swap 3-step, Barber Retention Rate, and `/book` category panel `←`/`→`.

### v2.0.0 (2026-12-10)
- **Major Breaking Change (API v2.0 Hardening & UAT):** Added Nginx `limit_req` (`429`), `gzip on`, and 64-endpoint UAT checklist + 4 performance/resilience NFRs.

### v1.0.0 (2026-12-09)
- Initial Phase 8 DevOps packaging & UAT specification.

---

## AI Agent Recommendation
- Status: PENDING HUMAN REVIEW
- Scope: `.sdd/features/feat-009-deploy-aws-uat/SPEC.md` (`v2.2.0` — Synced 32 tables, 21 policies, 73 REST + 1 Hub)
- Recommendation: Human Director approve and lock `SPEC.md` `v2.2.0` along with `PLAN.md` & `TASKS.md` `v2.2.0`.
- Evidence: `docs/API_REGISTRY.md` (`v2.4.0`), `deploy/*`, `plans/261217-*`.
- Required human decision: Approve `SPEC.md` `v2.2.0` via `/sdd-review`.

## Human Final Review
- Status: APPROVED
- Decision: Phê duyệt đồng bộ v2.2.0 (Deploy AWS & UAT 32 bảng, 21 chính sách, 73 REST + 1 Hub, bỏ BOOK-06).
- Reviewer: Nam, Human Director
- Reviewed at: 2026-12-17T14:20:15+07:00
- Follow-up: SPEC đã khóa APPROVED & LOCKED; dùng làm nguồn sự thật duy nhất cho PLAN/TASKS và kiểm định.
