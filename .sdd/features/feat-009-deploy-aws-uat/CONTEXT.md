# Context — `feat-009-deploy-aws-uat` (Phase 8)

> **SRS / SDS / API Registry Alignment (2026-12-18):** SRS full baseline (**11 BF, 50 UC, 49 SCR, 32 Entities, 3 JOB, 4 EXT**) · SDS High Level Deployment (AWS EC2/RDS + GitHub Actions CI/CD) · `API_REGISTRY.md` `v2.4.0`: **73 REST Endpoints + 1 SignalR Hub**.

> **Feature Slug:** `feat-009-deploy-aws-uat`
> **Phase:** Phase 8 — Đóng gói & Triển khai AWS EC2 + AWS RDS + Cloudflare + UAT
> **API Scope:** *(DevOps & UAT — 0 API mới; nghiệm thu toàn bộ **73 REST Endpoints + 1 SignalR Hub (`HUB-01`)**, **32 bảng SQL**, **21 `PolicySettings`** theo `docs/API_REGISTRY.md` `v2.4.0`)*
> **Status:** `DRAFT (PENDING HUMAN REVIEW)`
> **Updated At:** 2026-12-17

## Problem & Goal
Đóng gói bản phát hành `pbs-be` (.NET 8) và `pbs-fe` (React/Vite) kèm đầy đủ cấu hình triển khai cho hạ tầng 1 AWS EC2 (Ubuntu 24.04 LTS + Nginx + `systemd`) + 1 AWS RDS SQL Server (`SE Asia Standard Time`, `UTC+7`) + Cloudflare (WAF + Turnstile + SSL Full Strict) và kịch bản nghiệm thu UAT toàn hệ thống (bao gồm điểm danh `HR-09..11`, đặt hộ tổng đài `PHONE`, báo cáo khách vi phạm `REC-08`/`ADM-19..20`, xuất Excel doanh thu & bảng lương `RPT-01`, và `PayosPendingOrders` bền vững trên DB).

## Constraints
- **Zero Secret Policy (`SEC-01`):** Không ghi mật khẩu, connection string thật, JWT secret, PayOS key hay Turnstile secret vào file config/script; chỉ cung cấp template `deploy/pbs.env.example`.
- **Single Source of Truth (`GOV-02`):** Không thêm API route hay bảng SQL mới.
- **Reverse Proxy & Cookie Integrity:** Backend chạy sau Nginx (`127.0.0.1:5000`) phải đọc đúng IP khách (`X-Forwarded-For` / `CF-Connecting-IP`) và scheme HTTPS (`X-Forwarded-Proto`) để `pbs_guest_token` (HttpOnly, Secure, SameSite=Lax) và Rate Limit hoạt động chính xác; khóa DataProtection phải lưu bền vững trên đĩa khi restart `systemd`.

## AI Agent Recommendation
- Status: PENDING HUMAN REVIEW
- Scope: `.sdd/features/feat-009-deploy-aws-uat/CONTEXT.md` (Synced 2026-12-17: 32 tables, 21 policies, 73 REST + 1 Hub)
- Recommendation: Human Director approve synced `CONTEXT.md`.
- Evidence: `docs/API_REGISTRY.md` (`v2.4.0`), `deploy/*`, `plans/261217-*`.
- Required human decision: Approve `CONTEXT.md` via `/sdd-review`.

## Human Final Review
- Status: APPROVED
- Decision: Phê duyệt đồng bộ v2.2.0 (Deploy AWS & UAT 32 bảng, 21 chính sách, 73 REST + 1 Hub, bỏ BOOK-06).
- Reviewer: Nam, Human Director
- Reviewed at: 2026-12-17T14:20:15+07:00
- Follow-up: Duyệt đồng bộ SPEC.md, PLAN.md và TASKS.md của feature.
