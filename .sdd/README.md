# .sdd — Spec-Driven & Agent-Driven Development Workspace (Phantom Barber Shop — PBS)

Thư mục `.sdd/` lưu trữ toàn bộ nguồn sự thật về quy trình SDD + ADD, Architecture Profile, ràng buộc hệ thống, danh mục feature và biên bản phê duyệt của Human Director — đồng bộ trực tiếp với **SRS** (`docs/srs/SRS_PBS.docx`), **SDS** (`docs/sds/PBS_SDS_Final.docx`), **Business Spec V4.3** (`docs/BUSINESS_SPEC_V4.3.md`) và **API Registry `v2.4.0`** (`docs/API_REGISTRY.md`).

## Cấu trúc thư mục

- `.sdd/architecture-profile.md` — Nguồn sự thật duy nhất về technology binding & verification command (`v2.0.0`).
- `.sdd/shared_context.md` — Hợp đồng dùng chung, 32 thực thể (6 ERD Zones), thuật ngữ lõi và liên kết tới tài liệu gốc trong `docs/`.
- `.sdd/mcp-config.yaml` — Cấu hình MCP server phục vụ phiên làm việc.
- `.sdd/constraints/` — Ràng buộc toàn cục (`global.md`), nghiệp vụ (`business.md`) và an toàn (`safety.md`).
- `.sdd/features/<feature-slug>/` — Artifact theo từng feature (`CONTEXT.md`, `SPEC.md`, `PLAN.md`, `TASKS.md`).
- `.sdd/reviews/` — Báo cáo AI Recommendation & Human Final Review cho các hoạt động ngoài feature (`init.md`, `sync.md`, audit, exec...).
- `.sdd/rfcs/` — Đề xuất thay đổi `CONSTITUTION.md` hoặc kiến trúc nền tảng.

## Quy trình chuẩn cho mỗi Feature

1. `/sdd-context --feature=feat-001-<feature-name>` — Khám phá ngữ cảnh (`CONTEXT.md`).
2. `/sdd-spec --feature=feat-001-<feature-name>` — Viết đặc tả EARS + BDD + DoD (`SPEC.md`).
3. `/sdd-review` — Human Director duyệt `SPEC.md` (`APPROVED & LOCKED`).
4. `/sdd-plan --feature=feat-001-<feature-name>` — Thiết kế kỹ thuật theo `architecture-profile.md` (`PLAN.md`).
5. `/sdd-tasks --feature=feat-001-<feature-name>` — Phân rã task có ownership & verification command (`TASKS.md`).
6. `/add-execute --feature=feat-001-<feature-name>` — Thực thi và kiểm định theo verification gate.

## Master Feature Registry (V4.3 — SRS 49 SCR / 50 UC / 11 BF — SDS 32 Tables — API `v2.4.0` 73 REST + 1 Hub — Synced 2026-12-18)

| Feature Slug | Phase & SRS/SDS Traceability | API Scope (`v2.4.0`) | Status | Spec Version | Review |
| :--- | :--- | :--- | :--- | :--- | :--- |
| `feat-001-db-schema-seed` | Phase 0 — DB Schema & Seed · SDS §I.3 (6 ERD Zones A–F, **32 bảng**) | *(SQL V4.3: **32 bảng**, **21 `PolicySettings`**, 13 custom indexes; migrations `06`–`14`)* | `DONE` | `2.0.0` | `PENDING HUMAN REVIEW` |
| `feat-002-be-fe-skeleton-auth` | Phase 1 — BE/FE Skeleton & Auth · `BF-01`, `UC-01..06`, `SCR-09..11, 14` | `AUTH-01..07` (+ Allergy Profile), `ADM-15..16` (21 Policy), `AppDbContext` 32 bảng | `DONE` | `2.2.0` | `PENDING HUMAN REVIEW` |
| `feat-003-catalog-admin-styles` | Phase 2 — Catalog, Admin & Offline AI · `BF-02`, `UC-07..15`, `SCR-01..08, 35..44` | `CAT-01..06` (21 Policy, `hasChemical`, `preorderable`), `ADM-01..14`, `HR-01`, `CNT-05` | `DONE` | `2.2.0` | `PENDING HUMAN REVIEW` |
| `feat-004-online-booking` | Phase 3 — Online & Phone Booking, Lounge · `BF-03..04`, `UC-16..22`, `SCR-12..13, 15..16` | `BOOK-01..05` *(đã bỏ `BOOK-06` slot hold; thêm `STAFF` phone booking `PHONE`)* | `DONE` | `3.0.0` | `PENDING HUMAN REVIEW` |
| `feat-005-reception-barber-realtime` | Phase 4 — Reception, SignalR, Barber & Violations · `BF-05..06`, `UC-23..32`, `SCR-17..23, 45` | `REC-01..08` (+ `REC-08` báo cáo khách), `HUB-01`, `JOB-01..03`, `ADM-17..20` | `DONE` | `2.2.0` | `PENDING HUMAN REVIEW` |
| `feat-006-payments-pos-inventory` | Phase 5 — Payments, POS & Inventory · `BF-07..08`, `UC-33..39`, `SCR-24..28` | `PAY-01..04` (`PayosPendingOrders`, `EXT-01..02`), `INV-01..03` | `DONE` | `2.2.0` | `PENDING HUMAN REVIEW` |
| `feat-007-rosters-leaves-blog` | Phase 6 — Rosters, Swap, Attendance, Leaves & Blog · `BF-09..10`, `UC-40..46`, `SCR-29..34, 46..48` | `HR-01..11` (+ `HR-09..11` điểm danh & `ManagerAttendances`), `CNT-01..04`, `CNT-06..07` | `DONE` | `2.2.0` | `PENDING HUMAN REVIEW` |
| `feat-008-reports-leaderboard` | Phase 7 — Reports, Payroll Excel & Leaderboard · `BF-11`, `UC-47..50`, `SCR-49` | `RPT-01..02` (+ `revenue-detail` 3-sheet Excel, `payroll` 4-sheet Excel, `retentionRate`) | `DONE` | `2.2.0` | `PENDING HUMAN REVIEW` |
| `feat-009-deploy-aws-uat` | Phase 8 — AWS EC2/RDS/Cloudflare Deploy & UAT · CI/CD + 36-step UAT | *(Nginx `limit_req` + `gzip`, UAT **32 bảng, 21 Policy, 73 REST + 1 Hub, 49 SCR**)* | `EXECUTED` | `2.2.0` | `PENDING HUMAN REVIEW` |
