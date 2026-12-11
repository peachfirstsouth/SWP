# SDD Registry Sync Review — V4.3 & API v2.1.0 (Ponytail Lite-Code)

> **Synced At:** 2026-12-13
> **Architecture Profile:** `.sdd/architecture-profile.md` (`v1.0.0` — `APPROVED`)

## Summary of Synchronized Changes

- **Business Spec (`docs/BUSINESS_SPEC_V4.3.md`):** Nâng cấp V4.2 → **V4.3** (`29` bảng MSSQL = 28 cũ + `ShiftSwapRequests`, mở rộng cột trên `Branches`, `Customers`, `Services`, `Products`, `Bookings`, `Orders`/`OrderItems`, `AllergyTags`/`AllergyNote` đặt trên `Customers`, giữ `Payments` Exclusive Arc với 2 dòng thanh toán trong 1 Transaction, **`27` khóa `PolicySettings`**).
- **Master API Contract (`docs/API_REGISTRY.md`):** Nâng cấp `v2.0.0 → v2.1.0`, **`68` REST Endpoints + `1` SignalR Hub (`HUB-01`)** (`AUTH: 7`, `CAT: 6`, `BOOK: 6`, `REC: 7`, `PAY: 4`, `INV: 3`, `HR: 8`, `CNT: 7`, `RPT: 2`, `ADM: 18`), chỉ thêm 4 endpoint (`BOOK-06`, `REC-07`, `HR-07`, `HR-08`) và giữ đủ 4 chuẩn hiệu năng & resilience.
- **Frontend Standards (`docs/FRONTEND_STANDARDS.md`):** Cập nhật bản đồ `src/api/*.api.ts` (10 file, 68 endpoints), chuẩn `ponytail` (~400 dòng/file, 0 wrapper thừa), và quy chuẩn **Panel Danh mục có nút Trái/Phải (`←`/`→`)** trên `/book`.
- **Feature Specs, Plans & Tasks Updated (`DRAFT — PENDING HUMAN REVIEW`):**
  - `feat-001-db-schema-seed` (`v1.2.0`): `SPEC.md`, `PLAN.md`, `TASKS.md` (29 bảng, 27 PolicySettings, `01_schema_v4_3.sql`, `02_seed_v4_3.sql`).
  - `feat-002..feat-009` (`v2.1.0`): toàn bộ 24 file `SPEC.md`, `PLAN.md`, `TASKS.md` (tổng 27 file của 9 features) đã đồng bộ V4.3 + API `v2.1.0` + chuẩn `ponytail` lite-code & maintainability.
- **Preserved Untouched:** `CONSTITUTION.md`, `pbs-be/`, `pbs-fe/` (chưa sửa/xóa mã nguồn cho tới khi Human Director duyệt).

## AI Agent Recommendation
- Status: PENDING HUMAN REVIEW
- Scope: `docs/BUSINESS_SPEC_V4.3.md`, `docs/API_REGISTRY.md`, `docs/FRONTEND_STANDARDS.md`, `AGENTS.md`, `.sdd/README.md`, `.sdd/shared_context.md`, `.sdd/features/feat-001..009/{SPEC.md,PLAN.md,TASKS.md}`
- Recommendation: Human Director duyệt `.sdd/reviews/sync.md` và các artifact `feat-001` (`v1.2.0`) + `feat-002..009` (`v2.1.0`) bằng `/sdd-review` trước khi chạy `/add-execute` theo từng feature.
- Evidence: Toàn bộ 27 file `SPEC.md`/`PLAN.md`/`TASKS.md` của 9 features khớp 1:1 với 29 bảng, 27 `PolicySettings`, 68 `API_ID` + `HUB-01`, `/book` category panel `←`/`→`, và nguyên tắc `ponytail`; 0 chỉnh sửa trong `pbs-be/` hoặc `pbs-fe/`.
- Risks and assumptions:
  1. `CONSTITUTION.md` vẫn giữ số bảng cũ (`28`) — nếu muốn cập nhật thành `29` bảng trong Hiến pháp thì cần chạy `/sdd-rfc`.
  2. Workspace ở chế độ `Local-only` (không dùng Git) — cần Human xác nhận trước khi cập nhật/xóa mã nguồn `pbs-be`/`pbs-fe` cũ để triển khai V4.3.
- Required human decision: Human Director duyệt `.sdd/reviews/sync.md` và phê duyệt `feat-001`..`feat-009` để mở khóa thực thi `/add-execute`.

## Human Final Review
- Status: APPROVED
- Decision: Phê duyệt báo cáo đồng bộ Master Feature Registry và shared_context.md (API v2.4.0, 32 bảng, 21 chính sách, 73 REST + 1 Hub).
- Reviewer: Nam, Human Director
- Reviewed at: 2026-12-17T14:20:15+07:00
- Follow-up: Hoàn tất đồng bộ SDD.
