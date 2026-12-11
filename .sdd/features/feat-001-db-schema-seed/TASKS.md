# TASKS.md — `feat-001-db-schema-seed` (Phase 0: Database Schema & Seed — V4.3)

> **Feature Slug:** `feat-001-db-schema-seed`
> **Version:** `2.0.0`
> **Spec Reference:** `.sdd/features/feat-001-db-schema-seed/SPEC.md` (`v2.0.0` — `DRAFT — PENDING HUMAN REVIEW`)
> **Plan Reference:** `.sdd/features/feat-001-db-schema-seed/PLAN.md` (`v2.0.0` — `DRAFT — PENDING HUMAN REVIEW`)
> **Architecture Profile:** `.sdd/architecture-profile.md` (`v1.0.0` — `APPROVED`)
> **Status:** `DRAFT (PENDING HUMAN REVIEW)`
> **Updated At:** 2026-12-17

---

## 1. Execution Summary & Dependency Graph

```text
TASK-001 (01_schema_v4_3.sql — 29 tables + 13 custom indexes)
    ├──▶ TASK-002 (02_seed_v4_3.sql — 27 policies + V4.3 dev seed)
    └──▶ TASK-003 (scripts/verify-phase0-db.sql — 29 tables, 27 policies, 7 CHECK tests)
              │
              ▼ (sau TASK-001, TASK-002, TASK-003)
         TASK-004 (End-to-End SQL Verification trên .\P1MAN / PhantomBarberDb)
```

---

## 2. Danh sách Task Chi tiết (Ponytail-Compliant)

### `TASK-001` — Lược đồ 32 bảng & 13 indexes (`pbs-be/sql/01_schema_v4_3.sql`)
- **Status:** `DONE` *(đã gộp migrations 06–12, 14 vào `01_schema_v4_3.sql`)*
- **Owner:** Backend / Database Agent (`pbs-be`)
- **Architecture Layer:** Database Schema (`pbs-be/sql/`)
- **Profile Binding:** SQL Server (`UTC+7`, `SYSDATETIME()`, `DECIMAL(18,0)`, `UPPER_SNAKE_CASE` CHECK enums, `ON DELETE NO ACTION`)
- **File Boundary:** Tạo mới `pbs-be/sql/01_schema_v4_3.sql` (không trigger/stored proc thừa)
- **blockedBy:** *(Không)*
- **Traceability:** `@ears .sdd/features/feat-001-db-schema-seed/SPEC.md#REQ-001`..`REQ-028`, `REQ-031`, `NFR-001`, `NFR-003`, `NFR-004`
- **Mô tả thực hiện:**
  - Đặt `SET ANSI_NULLS ON; SET QUOTED_IDENTIFIER ON;` ở đầu file.
  - Tạo chính xác **32 bảng** theo 8 Tier DAG trong `PLAN.md`, gồm bảng mới `ShiftSwapRequests` (`CHECK` trạng thái 5 giá trị, `RequesterUserId <> TargetUserId`, `FromScheduleId <> ToScheduleId`) và các cột V4.3 trên `Branches`, `Customers`, `Services`, `Products`, `Bookings`, `Orders`, `OrderItems`.
  - Tách 2 FK `Branches.HandoverByUserId`/`HandoverAckByUserId -> Users` bằng `ALTER TABLE` sau Tier 2; giữ `Payments` Exclusive Arc và đủ 11 custom indexes.
- **Verification Command:**
  ```powershell
  sqlcmd -S ".\P1MAN" -E -Q "IF DB_ID('PhantomBarberDb') IS NOT NULL BEGIN ALTER DATABASE PhantomBarberDb SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE PhantomBarberDb; END; CREATE DATABASE PhantomBarberDb;"
  sqlcmd -S ".\P1MAN" -E -d PhantomBarberDb -b -i "C:\Nam\PBS\pbs-be\sql\01_schema_v4_3.sql"
  sqlcmd -S ".\P1MAN" -E -d PhantomBarberDb -b -Q "SELECT COUNT(*) AS TableCount FROM sys.tables WHERE is_ms_shipped = 0;"
  ```
- **Pass Criteria:** Exit code `0`, `TableCount = 29`.

---

### `TASK-002` — Script nạp 21 `PolicySettings` tham chiếu (`02_seed_reference_v4_3.sql`) & mẫu DEV (`03_seed_sample_data.sql`)
- **Status:** `DONE` *(tách seed tham chiếu production khỏi dữ liệu mẫu DEV sinh bởi `tools/gen_sample_data.py`)*
- **Owner:** Backend / Database Agent (`pbs-be`)
- **Architecture Layer:** Database Seed (`pbs-be/sql/`)
- **Profile Binding:** SQL Server (`SET XACT_ABORT ON` + Transaction, `MERGE`/`IF NOT EXISTS`, BCrypt hash cho `Admin@123`)
- **File Boundary:** Tạo mới `pbs-be/sql/02_seed_v4_3.sql`
- **blockedBy:** `TASK-001`
- **Traceability:** `@ears .sdd/features/feat-001-db-schema-seed/SPEC.md#REQ-029`, `REQ-030`, `REQ-032`, `NFR-002`, `NFR-005`, `NFR-006`
- **Mô tả thực hiện:**
  - Bọc toàn bộ DML trong `SET XACT_ABORT ON` + `BEGIN TRY BEGIN TRAN ... COMMIT TRAN END TRY BEGIN CATCH ... ROLLBACK; THROW; END CATCH`.
  - **Section A (Core):** `MERGE` chính xác **21 khóa `PolicySettings`** (thêm `MAX_COCKTAILS_PER_GUEST=2`, `MAX_LOUNGE_ITEMS_PER_BOOKING=5`, `SLOT_HOLD_MINUTES=5`) và `CancelReasons` (đủ `HasViolation = 0/1`).
  - **Section B (Dev Sample):** Nạp idempotent theo khóa tự nhiên 2 chi nhánh, 2 ca làm, dịch vụ `20/40/60/80p` (có dịch vụ `HasChemical = 1`), sản phẩm (có đồ uống `IsPreorderable = 1` & cocktail `RequiresAge18 = 1, IsPreorderable = 1`) + `BranchInventories`, và 5 tài khoản mẫu BCrypt (`Admin@123`).
- **Verification Command:**
  ```powershell
  sqlcmd -S ".\P1MAN" -E -d PhantomBarberDb -b -i "C:\Nam\PBS\pbs-be\sql\02_seed_v4_3.sql"
  sqlcmd -S ".\P1MAN" -E -d PhantomBarberDb -b -i "C:\Nam\PBS\pbs-be\sql\02_seed_v4_3.sql"
  sqlcmd -S ".\P1MAN" -E -d PhantomBarberDb -b -Q "SELECT COUNT(*) AS PolicyCount FROM PolicySettings;"
  ```
- **Pass Criteria:** Cả 2 lần chạy exit code `0`, `PolicyCount = 27`, 0 bản ghi trùng lặp.

---

### `TASK-003` — Script kiểm định tự động Phase 0 (`scripts/verify-phase0-db.sql`) & Migrations `06`–`14_*.sql`
- **Status:** `DONE` *(đã có migrations `06`–`14_*.sql` + `run_init.ps1`; cần giữ `verify-phase0-db.sql` đồng bộ 32 bảng / 21 chính sách)*
- **Owner:** Verification / QA Agent (`scripts`)
- **Architecture Layer:** Verification Script (`scripts/`)
- **Profile Binding:** SQL Server (`sqlcmd -b`, `THROW` khi bất kỳ assertion nào fail)
- **File Boundary:** Cập nhật duy nhất `scripts/verify-phase0-db.sql`
- **blockedBy:** `TASK-001`
- **Traceability:** `@ears .sdd/features/feat-001-db-schema-seed/SPEC.md#REQ-001`..`REQ-032`, BDD Scenarios 1–4, `NFR-001`..`NFR-005`
- **Mô tả thực hiện:**
  - Assert `COUNT(*) = 29` bảng, tồn tại đủ `11` custom indexes, đủ `27` khóa `PolicySettings` đúng tên/giá trị, tồn tại cột V4.3 trên 7 bảng và bảng `ShiftSwapRequests`.
  - Chạy 7 negative `INSERT` trong `BEGIN TRAN ... TRY/CATCH ... ROLLBACK` (1 test nhỏ cho mỗi constraint trọng yếu: `DurationMinutes = 45`, `IN_PROGRESS` thiếu `BarberId`, `StockQuantity = -1`, `Payments` vi phạm Exclusive Arc, `STAFF` thiếu `BranchId`, `Orders` `COMPLETED` thiếu `StaffUserId`, `ShiftSwapRequests` sai `Status` hoặc tự đổi với chính mình).
- **Verification Command:**
  ```powershell
  sqlcmd -S ".\P1MAN" -E -d PhantomBarberDb -b -i "C:\Nam\PBS\scripts\verify-phase0-db.sql"
  ```
- **Pass Criteria:** Exit code `0`, in ra `PHASE 0 DB VERIFICATION: PASS`.

---

### `TASK-004` — Chạy kiểm định End-to-End trên `.\P1MAN` (`PhantomBarberDb`)
- **Status:** `DONE` *(đã chạy `run_init.ps1 -Reset` và `14_customer_reports.sql` trên DB dev 2026-12-17)*
- **Owner:** Backend / Database Agent (`pbs-be`)
- **Architecture Layer:** End-to-End Database Verification
- **Profile Binding:** `SQLCMD.EXE` -> `.\P1MAN` (`-E`, DB `PhantomBarberDb`)
- **File Boundary:** Không sửa mã nguồn (chỉ chạy lệnh xác minh và kiểm chứng fail-fast `REQ-031`)
- **blockedBy:** `TASK-001`, `TASK-002`, `TASK-003`
- **Traceability:** Toàn bộ `SPEC.md` `v1.2.0` (`REQ-001`..`REQ-032`, `NFR-001`..`NFR-006`, BDD Scenarios 1–4)
- **Verification Command:**
  ```powershell
  sqlcmd -S ".\P1MAN" -E -Q "IF DB_ID('PhantomBarberDb') IS NOT NULL BEGIN ALTER DATABASE PhantomBarberDb SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE PhantomBarberDb; END; CREATE DATABASE PhantomBarberDb;"; if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
  sqlcmd -S ".\P1MAN" -E -d PhantomBarberDb -b -i "C:\Nam\PBS\pbs-be\sql\01_schema_v4_3.sql"; if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
  sqlcmd -S ".\P1MAN" -E -d PhantomBarberDb -b -i "C:\Nam\PBS\pbs-be\sql\02_seed_v4_3.sql"; if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
  sqlcmd -S ".\P1MAN" -E -d PhantomBarberDb -b -i "C:\Nam\PBS\pbs-be\sql\02_seed_v4_3.sql"; if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
  sqlcmd -S ".\P1MAN" -E -d PhantomBarberDb -b -i "C:\Nam\PBS\scripts\verify-phase0-db.sql"; if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
  ```
- **Pass Criteria:** Toàn bộ 5 lệnh exit code `0`, trả `PHASE 0 DB VERIFICATION: PASS`, và chạy lại `01_schema_v4_3.sql` fail-fast với Error 2714.

---

## 3. Definition of Done (Tasks DoD)

- [x] 4 task Atomic, `blockedBy` rõ ràng, mỗi task có Verification Command thực thi được ngay.
- [x] Tuân thủ Ponytail lite-code maintainability (ngắn gọn, phẳng, không tạo object SQL thừa).
- [x] Không vượt Out of Scope Phase 0 (không sửa `pbs-be/Pbs.Api` hay `pbs-fe`).
- [ ] `Human Final Review` đạt `APPROVED` trước khi chạy `/add-execute --feature=feat-001-db-schema-seed`.

---

## AI Agent Recommendation
- Status: PENDING HUMAN REVIEW
- Scope: `.sdd/features/feat-001-db-schema-seed/TASKS.md` (`v2.0.0` — Đồng bộ trạng thái DONE theo mã nguồn SQL 2026-12-17: 32 bảng, 21 chính sách, migrations 06–14)
- Recommendation: Human Director duyệt `TASKS.md` `v2.0.0` để ghi nhận trạng thái hoàn thành khớp mã nguồn.
- Evidence: `pbs-be/sql/01_schema_v4_3.sql`, `02_seed_reference_v4_3.sql`, `03_seed_sample_data.sql`, `06`–`14_*.sql`, `run_init.ps1`, `plans/261217-staff-report-customer-violation/plan.md`.
- Required human decision: Phê duyệt `TASKS.md` `v2.0.0` qua `/sdd-review`.

## Human Final Review
- Status: APPROVED
- Decision: Phê duyệt đồng bộ v2.0.0 (32 bảng, 21 PolicySettings, 13 indexes, migrations 06-14, tách seed tham chiếu/mẫu DEV).
- Reviewer: Nam, Human Director
- Reviewed at: 2026-12-17T14:20:15+07:00
- Follow-up: Hoàn tất duyệt SDD; chạy /sdd-trace --diff khi cần kiểm tra truy vết.
