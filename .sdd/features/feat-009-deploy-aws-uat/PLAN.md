# PLAN.md — `feat-009-deploy-aws-uat` (Phase 8: AWS EC2/RDS Deployment, Nginx Hardening & V4.3 / API v2.1.0 UAT)

> **Feature Slug:** `feat-009-deploy-aws-uat`
> **Spec Reference:** `.sdd/features/feat-009-deploy-aws-uat/SPEC.md` (`v2.2.0` — `DRAFT — PENDING HUMAN REVIEW`)
> **Architecture Profile:** `.sdd/architecture-profile.md` (`v1.0.0` — `APPROVED`)
> **Status:** `DRAFT (PENDING HUMAN REVIEW)`
> **Updated At:** 2026-12-17
> **Downstream Impact:** `TASKS.md` has been regenerated as `v2.1.0 DRAFT (PENDING HUMAN REVIEW)` aligned with `BUSINESS_SPEC_V4.3.md`, `API_REGISTRY.md` `v2.1.0`, and Ponytail lite-code maintainability.

---

## 1. Architecture Profile, Ponytail Standards & Verified Commands

- **Target Infrastructure:** 1× AWS EC2 (Ubuntu 24.04 LTS, `TZ=Asia/Ho_Chi_Minh`) + 1× AWS RDS SQL Server (`Time Zone = SE Asia Standard Time`, **32 tables**, **21 `PolicySettings`**) behind Cloudflare DNS/WAF/Turnstile + Nginx Reverse Proxy.
- **Maintainability Standard:** Ponytail lite-code (concise, secret-free `deploy/*` configs/scripts, smallest complete change, zero unnecessary wrappers, explicit checks).
- **Verified Commands (`ENG-03`):** `dotnet build pbs-be/Pbs.sln`, `dotnet test pbs-be/Pbs.sln`, `dotnet publish pbs-be/Pbs.Api/Pbs.Api.csproj -c Release`, `npm run lint`, `npx tsc --noEmit`, `npm run build` (`pbs-fe`).

---

## 2. Components & Exact File Paths (API v2.1.0)

| Component | Layer / Role | Responsibility | File Path |
| :--- | :--- | :--- | :--- |
| Backend Production Hardening | BE Host | `UseForwardedHeaders`, `DataProtection:KeyDirectory` persistence, `AddRateLimiter` (covering `BOOK-01/02/04/06`, `AUTH-01/03`, `Public`), `AddResponseCompression` (Gzip/Brotli), named `15s` `HttpClient`s (`PayOS`, `Turnstile`) | `pbs-be/Pbs.Api/Program.cs`<br>`pbs-be/Pbs.Api/appsettings.json` |
| Nginx Reverse Proxy Config | DevOps / Proxy | `limit_req_zone` + `limit_req` (`429`) for `/api/v1/public/*`, `BOOK-01` (`/slots`), `BOOK-02`/`BOOK-04` (`/bookings*`), `AUTH-01`, `AUTH-03` (`BOOK-06` removed); `gzip on` for JSON `/api/v1/*`; SPA `/`, `/uploads/`, `/mediapipe/` WASM, `/hubs/` WebSocket | `deploy/nginx-pbs.conf` |
| Systemd & Env Template | DevOps / Runtime | `systemd` unit (`TZ=Asia/Ho_Chi_Minh`, `EnvironmentFile=/etc/pbs/pbs.env`) + secret-free env var template | `deploy/pbs-api.service`<br>`deploy/pbs.env.example` |
| Deploy Script & UAT Runbook | DevOps / QA | Single-command build + publish + `rsync` + restart; full AWS setup + **32 tables, 21 `PolicySettings`, 73 REST endpoints + 1 Hub + Attendance/Phone Booking/Customer Reports/Payroll & Revenue Excel + 4 Performance NFRs** UAT checklist | `deploy/deploy.sh`<br>`deploy/DEPLOYMENT_AND_UAT.md` |

---

## 3. Request & Deployment Data Flow (API v2.1.0)

```text
Browser -> Cloudflare (TLS + WAF + Turnstile)
  -> Nginx (EC2 :443)
      ├── gzip on (application/json for /api/v1/*)
      ├── limit_req zones:
      │     ├── zone=pbs_auth   -> /api/v1/auth/otp (AUTH-01), /api/v1/auth/token (AUTH-03) [429]
      │     ├── zone=pbs_slots  -> /api/v1/bookings/slots (BOOK-01), /api/v1/bookings/slot-holds (BOOK-06), /api/v1/bookings* (BOOK-02/04) [429]
      │     └── zone=pbs_public -> /api/v1/public/* (CAT-01..06) [429]
      ├── /*           -> pbs-fe/dist (SPA)
      ├── /mediapipe/* -> static .wasm/.task (immutable cache, offline /styles)
      ├── /uploads/*   -> /var/lib/pbs/uploads
      ├── /api/v1/*    -> http://127.0.0.1:5000 (Kestrel + ForwardedHeaders + RateLimiter + IMemoryCache)
      └── /hubs/*      -> http://127.0.0.1:5000 (WebSocket Upgrade -> HUB-01)
```

---

## 4. Risks & Mitigations

| # | Risk Category | Risk Description | Mitigation |
| :--- | :--- | :--- | :--- |
| 1 | **NAT False-Positive Rate Limits** | Multiple customers on salon Wi-Fi trigger `limit_req` on `BOOK-01`, `BOOK-06`, or `CAT-01`. | Separate `limit_req_zone` thresholds for `public` (higher burst), `slots` (moderate burst covering `BOOK-01/02/04/06`), and `auth` (strict); return clean `429` JSON. |
| 2 | **Guest Cookie Lost on Restart** | `systemctl restart pbs-api` invalidates `pbs_guest_token` cookies. | Persist DataProtection keys to `DataProtection:KeyDirectory` (`/var/lib/pbs/dataprotection-keys`, `chmod 700`). |
| 3 | **In-Memory Cache Reset on Restart** | Restarting `pbs-api` during open hours drops active `BOOK-06` 5m slot holds and `PAY-01` 15m POS PayOS carts. | Document off-peak deploy/restart SOP in `deploy/DEPLOYMENT_AND_UAT.md`. |
| 4 | **Timezone Mismatch** | `SYSDATETIME()` in RDS differs from EC2 `Asia/Ho_Chi_Minh`. | Document mandatory RDS Option Group `Time Zone = SE Asia Standard Time` and verify in `DEPLOYMENT_AND_UAT.md`. |

---

## AI Agent Recommendation
- Status: PENDING HUMAN REVIEW
- Scope: `.sdd/features/feat-009-deploy-aws-uat/PLAN.md` (`v2.2.0` — Synced 32 tables, 21 policies, 73 REST + 1 Hub)
- Recommendation: Human Director approve `PLAN.md` `v2.2.0`.
- Evidence: `docs/API_REGISTRY.md` (`v2.4.0`), `deploy/*`.
- Required human decision: Approve `PLAN.md` `v2.2.0` via `/sdd-review`.

## Human Final Review
- Status: APPROVED
- Decision: Phê duyệt đồng bộ v2.2.0 (Deploy AWS & UAT 32 bảng, 21 chính sách, 73 REST + 1 Hub, bỏ BOOK-06).
- Reviewer: Nam, Human Director
- Reviewed at: 2026-12-17T14:20:15+07:00
- Follow-up: Dùng PLAN.md đã duyệt để đối chiếu TASKS.md và mã nguồn.
