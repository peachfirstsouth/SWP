# PLAN.md — `feat-001-db-schema-seed` (Phase 0: Database Schema & Seed — V4.3)

> **Feature Slug:** `feat-001-db-schema-seed`
> **Version:** `2.0.0`
> **Spec Reference:** `.sdd/features/feat-001-db-schema-seed/SPEC.md` (`v2.0.0` — `DRAFT — PENDING HUMAN REVIEW`)
> **Architecture Profile:** `.sdd/architecture-profile.md` (`v1.0.0` — `APPROVED` ngày `2026-12-09T00:33:13+07:00`)
> **Status:** `DRAFT (PENDING HUMAN REVIEW)`
> **Updated At:** 2026-12-17

---

## 1. Architecture Profile & Verified Environment Evidence

| Hạng mục | Binding / Evidence |
| :--- | :--- |
| **Database Engine** | Microsoft SQL Server (`UTC+7` / `SE Asia Standard Time`, dùng `SYSDATETIME()`) |
| **Layout Dự án (`CONSTITUTION.md` ARC-01)** | `pbs-be/sql/` (Database-first SQL scripts) — không tạo `src/{domain,usecase,...}` ở root |
| **Local Tooling Đã Kiểm chứng** | `SQLCMD.EXE` và SQL Server local instance `.\P1MAN` (`-E`, DB `PhantomBarberDb`) |
| **Version Control** | `Local-only` (không dùng Git) |
| **Phạm vi Verification Phase 0** | Chạy `01_schema_v4_3.sql`, `02_seed_v4_3.sql` (2 lần kiểm tra idempotent) và `scripts/verify-phase0-db.sql` trên DB trắng `PhantomBarberDb` |

---

## 2. Architectural Approach (V4.3 + Ponytail Lite-Code Maintainability)

- **Mẫu thiết kế:** Database-First Versioned SQL Scripts (2 file độc lập: DDL fail-fast `01_schema_v4_3.sql` + DML idempotent `02_seed_v4_3.sql`) kèm 1 script xác minh tự động (`scripts/verify-phase0-db.sql`).
- **Nguyên tắc Ponytail áp dụng cho Phase 0:**
  1. **Tối giản & phẳng:** Không tạo Stored Procedure, Trigger, View hay bảng Lookup tĩnh thừa; toàn bộ ràng buộc nằm thẳng trên `CREATE TABLE` (`CHECK`, `UNIQUE`, `FK`).
  2. **Thay đổi nhỏ nhất đủ trọn vẹn:** Mở rộng trực tiếp lên bản V4.3 (32 bảng + 7 bảng thêm cột + 27 `PolicySettings`), giữ nguyên `Payments` Exclusive Arc và 11 custom indexes.
  3. **Kiểm tra tường minh:** Mỗi ràng buộc nghiệp vụ mới (`ShiftSwapRequests`, `Orders.Status`, `StaffUserId`) có đúng 1 tên `CK_*` rõ ràng và 1 negative test nhỏ trong `scripts/verify-phase0-db.sql`.

---

## 3. Components & File Ownership

| Component | Layer / Ownership | Đường dẫn | Trách nhiệm chính | Truy vết REQ |
| :--- | :--- | :--- | :--- | :--- |
| **Schema DDL Script** | Database / Schema (`pbs-be`) | `pbs-be/sql/01_schema_v4_3.sql` | Tạo đúng **32 bảng** (đã gộp migrations `06`–`12`, `14`, gồm `ManagerAttendances`, `PayosPendingOrders`, `CustomerReports`), đủ `CK_*`/`UQ_*`/`FK_*` (`NO ACTION`), `Payments.Amount >= 0`, `ShiftSwapRequests` nullable schedules, và 13 custom indexes. | `REQ-001`..`REQ-028`, `REQ-031`, `NFR-001`, `NFR-003`, `NFR-004` |
| **Reference Seed Script** | Database / Seed (`pbs-be`) | `pbs-be/sql/02_seed_reference_v4_3.sql` | Nạp idempotent dữ liệu tham chiếu production: **21 `PolicySettings`**, 8 `CancelReasons`, 2 `Shifts`, 6 `Categories`. | `REQ-029`, `REQ-030`, `REQ-032`, `NFR-002`, `NFR-005` |
| **DEV Sample Seed & Generator** | Database / Seed (`pbs-be`) | `pbs-be/sql/03_seed_sample_data.sql`, `pbs-be/sql/tools/gen_sample_data.py` | Sinh dữ liệu mẫu DEV (3 chi nhánh, 45 user, 10 dịch vụ, 23 sản phẩm, 35 khách, ~65 booking, ~27 đơn, ~57 thanh toán, ca làm/điểm danh/đổi ca/vi phạm). | `REQ-029`, `NFR-006` |
| **Incremental Migrations & Runner** | Database / Ops (`pbs-be`) | `pbs-be/sql/06`–`14_*.sql`, `00_drop_all.sql`, `run_init.ps1` | Nâng cấp idempotent DB cũ (`06` closure range, `07`–`08` attendance, `09` phone source, `10` & `13` policy cleanup, `11` zero payment & nullable swap, `12` PayOS pending DB, `14` `CustomerReports`) và runner dựng lại DB 1 lệnh. | `REQ-020A`, `REQ-024A`, `REQ-024B` |
| **Phase 0 Verification Script** | Verification (`scripts`) | `scripts/verify-phase0-db.sql` | Kiểm định tự động 32 bảng, 13 indexes, 21 `PolicySettings`, và negative `CHECK` tests. | BDD Scenarios 1–4, `NFR-001`..`NFR-005` |

---

## 4. Data Flow & Execution Sequence

```text
[SQL Server Local .\P1MAN / AWS RDS (UTC+7)]
        │
        ▼ (1) Tạo DB trắng PhantomBarberDb
[pbs-be/sql/01_schema_v4_3.sql]
   ├── Tier 1: Branches (+ WalkInPausedDate, Handover*), Categories, CancelReasons, Shifts, PolicySettings
   ├── Tier 2: Users -> ALTER Branches ADD FK (HandoverByUserId, HandoverAckByUserId), BranchClosures, AuthTokens, Customers (+ AllergyTags/Note), Barbers
   ├── Tier 3: Services (+ HasChemical), Products (+ RequiresAge18, IsPreorderable), BarberServices
   ├── Tier 4: Bookings (+ ChemicalAlertAck) -> BookingServices, Violations
   ├── Tier 5: BranchInventories, InventoryTransactions, Orders (+ BookingId, Status, Age18Confirmed, nullable StaffUserId) -> OrderItems (+ PrepNote) -> Payments (Exclusive Arc)
   ├── Tier 6: WeeklyRosters -> RosterRequirements, ShiftRegistrations, WorkSchedules -> ShiftSwapRequests, LeaveRequests
   ├── Tier 7: BlogPosts, Notifications
   └── Tier 8: 6 Composite Indexes + 3 Filtered Indexes + 2 BranchClosures Filtered Unique Indexes
        │
        ▼ (2) Nạp dữ liệu chuẩn & dev (SET XACT_ABORT ON + Transaction)
[pbs-be/sql/02_seed_v4_3.sql]
   ├── Section A (Core): 27 PolicySettings + CancelReasons (MERGE / IF NOT EXISTS)
   └── Section B (Dev Sample): 2 Branches, 2 Shifts, 5 Users, Services (HasChemical), Products (Lounge/18+), BranchInventories
        │
        ▼ (3) Chạy lại 02_seed_v4_3.sql (Idempotency Check -> 0 lỗi, 0 trùng lặp)
        │
        ▼ (4) Chạy scripts/verify-phase0-db.sql
   └── Trả PASS cho 29 tables, 13 custom indexes, 27 policy keys, 7 negative CHECK tests
```

---

## 5. Dependencies (Thứ tự Triển khai)

1. `TASK-001`: Tạo `pbs-be/sql/01_schema_v4_3.sql` (32 bảng, 8 Tier DAG, xử lý circular FK `Branches <-> Users` bằng `ALTER TABLE` sau Tier 2).
2. `TASK-002`: Tạo `pbs-be/sql/02_seed_v4_3.sql` (27 `PolicySettings`, `CancelReasons`, dữ liệu mẫu dev V4.3 idempotent).
3. `TASK-003`: Cập nhật `scripts/verify-phase0-db.sql` kiểm chứng 32 bảng, 13 custom indexes, 27 policy keys và 7 negative CHECK tests.
4. `TASK-004`: Chạy kiểm định end-to-end bằng `sqlcmd` trên `.\P1MAN / PhantomBarberDb`.

---

## 6. Risks & Mitigations

| # | Rủi ro kỹ thuật | Mức độ | Biện pháp giảm thiểu (Mitigation) |
| :--- | :--- | :--- | :--- |
| **R1** | **Vòng lặp FK giữa `Branches` (`HandoverByUserId`, `HandoverAckByUserId`) và `Users` (`BranchId`).** | Cao | Tạo `Branches` ở Tier 1 chưa gắn FK handover; sau khi tạo `Users` ở Tier 2 mới chạy `ALTER TABLE Branches ADD CONSTRAINT FK_Branches_HandoverByUser / FK_Branches_HandoverAckByUser ... ON DELETE NO ACTION`. |
| **R2** | **SQL Server từ chối nhiều cascade paths vào `ShiftSwapRequests` (`Users`, `WorkSchedules`, `Branches`).** | Trung bình | Giữ `ON DELETE NO ACTION` cho toàn bộ FK của `ShiftSwapRequests` (đúng nguyên tắc không cascade). |
| **R3** | **Lệch `Filtered Index` / `SET QUOTED_IDENTIFIER ON`** khi chạy qua `sqlcmd`. | Cao | Bắt buộc đặt `SET ANSI_NULLS ON; SET QUOTED_IDENTIFIER ON;` ở đầu cả 2 file SQL. |
| **R4** | **Hardcode `IDENTITY` ID trong `02_seed_v4_3.sql` gây vỡ idempotency.** | Cao | Tra theo khóa tự nhiên (`Code`, `MobilePhone`, `Sku`, `PolicyKey`) với `MERGE` / `IF NOT EXISTS` trong `SET XACT_ABORT ON` + `TRY...CATCH`. |

---

## 7. Definition of Done (Plan DoD)

- [x] Khớp 100% `SPEC.md` `v1.2.0` và `docs/BUSINESS_SPEC_V4.3.md` (32 bảng, 13 custom indexes, 27 `PolicySettings`).
- [x] Xử lý rõ vòng lặp FK `Branches <-> Users` bằng `ALTER TABLE`.
- [x] Tuân thủ Ponytail lite-code maintainability (phẳng, không trigger/proc thừa, 1 negative test cho mỗi constraint mới).
- [ ] `Human Final Review` đạt `APPROVED`.

---

## AI Agent Recommendation
- Status: PENDING HUMAN REVIEW
- Scope: `.sdd/features/feat-001-db-schema-seed/PLAN.md` (`v2.0.0` — 32 bảng, 21 `PolicySettings`, tách seed tham chiếu/mẫu DEV, migrations 06–14)
- Recommendation: Human Director duyệt `PLAN.md` `v2.0.0` đã đồng bộ với mã nguồn SQL thực tế.
- Evidence: `pbs-be/sql/01_schema_v4_3.sql`, `02_seed_reference_v4_3.sql`, `03_seed_sample_data.sql`, `06`–`14_*.sql`, `run_init.ps1`.
- Required human decision: Phê duyệt `PLAN.md` `v2.0.0` qua `/sdd-review`.

## Human Final Review
- Status: APPROVED
- Decision: Phê duyệt đồng bộ v2.0.0 (32 bảng, 21 PolicySettings, 13 indexes, migrations 06-14, tách seed tham chiếu/mẫu DEV).
- Reviewer: Nam, Human Director
- Reviewed at: 2026-12-17T14:20:15+07:00
- Follow-up: Dùng PLAN.md đã duyệt để đối chiếu TASKS.md và mã nguồn.
