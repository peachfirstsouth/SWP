# TASKS.md — `feat-009-deploy-aws-uat` (Phase 8: AWS EC2/RDS Deployment, Nginx Hardening & V4.3 / API v2.1.0 UAT)

> **Feature Slug:** `feat-009-deploy-aws-uat`
> **Version:** `2.2.0` (Synced with API `v2.4.0` — 32 tables, 21 policies, 73 REST + 1 Hub)
> **Spec & Plan Reference:** `SPEC.md` (`v2.2.0 DRAFT`), `PLAN.md` (`v2.2.0 DRAFT`)
> **Status:** `DRAFT (PENDING HUMAN REVIEW)`
> **Updated At:** 2026-12-17
> **Maintainability Standard:** Ponytail lite-code (concise, secret-free `deploy/*` configs/scripts, smallest complete change, zero unnecessary wrappers, explicit verification)

---

## Task Breakdown

| Task ID | Title | Owner / Scope | Dependencies | Verification Command | Status |
| :--- | :--- | :--- | :--- | :--- | :--- |
| `TASK-001` | Verify & harden `pbs-be/Pbs.Api/Program.cs` and `appsettings.json` (`UseForwardedHeaders`, persistent `DataProtection:KeyDirectory`, `AddRateLimiter` covering `BOOK-01/02/04/06` & `AUTH-01/03`, `AddResponseCompression`, named `15s` `HttpClient`s) | `pbs-be/Pbs.Api/Program.cs`, `appsettings.json` | `[]` | `dotnet build pbs-be/Pbs.sln` | `DONE` |
| `TASK-002` | Update `deploy/nginx-pbs.conf` (`limit_req` zones covering `BOOK-06` `/api/v1/bookings/slot-holds` alongside `BOOK-01/02/04`, `AUTH-01/03`, `/api/v1/public/*`, `gzip on`, `/mediapipe/`, `/uploads/`, `/hubs/` WebSocket) and verify secret-free `deploy/pbs-api.service`, `deploy/pbs.env.example`, `deploy/deploy.sh` | `deploy/{nginx-pbs.conf,pbs-api.service,pbs.env.example,deploy.sh}` | `[TASK-001]` | Manual config/secret check (`0` hardcoded secrets) | `DONE` |
| `TASK-003` | Update `deploy/DEPLOYMENT_AND_UAT.md` with AWS RDS/EC2/Cloudflare runbook (off-peak restart note for `IMemoryCache`) + full V4.3 / API v2.1.0 UAT checklist (29 tables, 27 `PolicySettings`, 68 REST + 1 Hub, Lounge Pre-order 18+, Chemical Safety Alert, Slot Hold 5p, Pause Walk-in, Handover Note, Shift Swap 3-step, Barber Retention Rate, `/book` `←`/`→` panels, 4 Performance/Resilience NFRs) | `deploy/DEPLOYMENT_AND_UAT.md` | `[TASK-002]` | Review checklist completeness against `SPEC.md` `REQ-006` | `DONE` |
| `TASK-004` | Run full release & verification gate (`dotnet test`, `dotnet publish -c Release`, `npm run lint`, `npx tsc --noEmit`, `npm run build`) and record execution evidence in `.sdd/reviews/exec-feat-009-deploy-aws-uat.md` | `pbs-be`, `pbs-fe`, `.sdd/reviews/` | `[TASK-001, TASK-002, TASK-003]` | `dotnet test pbs-be/Pbs.sln`; `dotnet publish pbs-be/Pbs.Api/Pbs.Api.csproj -c Release`; `npm run lint`; `npx tsc --noEmit`; `npm run build` | `DONE` |
| `TASK-005` | Sync `deploy/nginx-pbs.conf` (remove `BOOK-06` route) & `deploy/DEPLOYMENT_AND_UAT.md` checklist to 32 tables, 21 `PolicySettings`, 73 REST + 1 Hub, attendance (`HR-09..11`), phone booking, customer reports (`REC-08`, `ADM-19..20`), and payroll/revenue Excel exports (`RPT-01`) | `deploy/{nginx-pbs.conf,DEPLOYMENT_AND_UAT.md}` | `[TASK-004]` | Review checklist against `API_REGISTRY.md` `v2.4.0` & `dotnet test pbs-be/Pbs.sln` | `TODO` |

---

## AI Agent Recommendation
- Status: PENDING HUMAN REVIEW
- Scope: `.sdd/features/feat-009-deploy-aws-uat/TASKS.md` (`v2.2.0` — `TASK-001..TASK-005`)
- Recommendation: Human Director approve `TASKS.md` `v2.2.0` (including `TASK-005` to refresh `deploy/` UAT doc to `v2.4.0` when ready).
- Evidence: `docs/API_REGISTRY.md` (`v2.4.0`), `deploy/*`.
- Required human decision: Approve `TASKS.md` `v2.2.0` via `/sdd-review`.

## Human Final Review
- Status: APPROVED
- Decision: Phê duyệt đồng bộ v2.2.0 (Deploy AWS & UAT 32 bảng, 21 chính sách, 73 REST + 1 Hub, bỏ BOOK-06).
- Reviewer: Nam, Human Director
- Reviewed at: 2026-12-17T14:20:15+07:00
- Follow-up: Hoàn tất duyệt SDD; chạy /sdd-trace --diff khi cần kiểm tra truy vết.
