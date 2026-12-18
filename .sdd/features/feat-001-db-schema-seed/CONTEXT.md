# CONTEXT.md — `feat-001-db-schema-seed` (Phase 0: Database Schema & Seed)

> **SRS / SDS / API Registry Alignment (2026-12-18):** SRS `00-baseline-traceability.md` §3 (**32 Entities, 6 ERD Zones A–F**) · SDS `PBS_SDS_Final.docx` §I.3 (**32 bảng, 13 custom indexes, 21 PolicySettings**) · `API_REGISTRY.md` `v2.4.0`.

> **Feature Slug:** `feat-001-db-schema-seed`
> **Phase Reference:** Phase 0 — `docs/IMPLEMENTATION_PLAN.md`
> **Architecture Profile:** `.sdd/architecture-profile.md` (`v1.0.0` — `APPROVED`)
> **Status:** `DRAFT (PENDING HUMAN REVIEW)`
> **Updated At:** 2026-12-17

---

## 1. Architecture Profile Preflight

- **Governance & Constraints đã đọc:** `CONSTITUTION.md`, `CLAUDE.md`, `AGENTS.md`, `.sdd/architecture-profile.md`, `.sdd/constraints/{global,business,safety}.md`.
- **Evidence liên quan feature:**
  - `docs/BUSINESS_SPEC_V4.3.md` + `docs/API_REGISTRY.md` (`v2.4.0`) + `pbs-be/sql/README.md` và mã nguồn SQL thực tế định nghĩa **32 bảng** (32 bảng V4.2 + `ShiftSwapRequests` + `ManagerAttendances` + `PayosPendingOrders` + `CustomerReports`), **21 khóa `PolicySettings`** (bỏ `SLOT_HOLD_MINUTES` và 5 khóa không dùng), 7 trạng thái `Bookings.Status`, 4 nguồn `BookingSource` (`ONLINE_GUEST`, `ONLINE_CUSTOMER`, `WALK_IN`, `PHONE`), 6 vai trò và múi giờ `UTC+7` (`SE Asia Standard Time`).
  - `pbs-be/sql/` gồm bộ script khởi tạo đầy đủ: `00_drop_all.sql`, `01_schema_v4_3.sql` (đã gộp migrations `06`–`12`, `14`), `02_seed_reference_v4_3.sql` (dữ liệu tham chiếu production), `03_seed_sample_data.sql` (dữ liệu mẫu DEV sinh bởi `tools/gen_sample_data.py`), `run_init.ps1`, và các script migration nâng cấp idempotent `06`–`14_*.sql`.
  - Hợp nhất thay đổi DB từ `plans/261217-staff-report-customer-violation/` (bảng `CustomerReports`, loại vi phạm `STAFF_REPORT`, 2 index lọc cho báo cáo chờ duyệt).
- **Unknowns / Gaps liên quan trực tiếp feature này:**
  - *(Đã giải quyết)* Instance local `.\P1MAN`, DB `PhantomBarberDb` (và `PhantomBarberDb_Test`), tài khoản mẫu DEV băm BCrypt (`Admin@123`).

---

## 2. Problem Statement & Desired Behavior

### 2.1. Bài toán nghiệp vụ (Problem)
- Hệ thống Phantom Barber (PBS) hiện mới có bộ tài liệu đặc tả nghiệp vụ (`docs/BUSINESS_SPEC_V4.3.md`) và danh mục API (`docs/API_REGISTRY.md`), chưa có lược đồ cơ sở dữ liệu nền tảng và dữ liệu khởi tạo.
- Toàn bộ 7 giai đoạn phát triển tiếp theo (Phase 1–7: Auth, Danh mục, Đặt lịch 20 phút, Điều phối quầy, Thanh toán/POS/Kho, Lịch ca/Nghỉ phép/Blog, Báo cáo/Leaderboard) đều phụ thuộc trực tiếp vào mô hình dữ liệu chuẩn 32 bảng và 21 khóa cấu hình `PolicySettings`.
- Nếu các ràng buộc toàn vẹn (bội số thời lượng 20 phút, `BarberId NOT NULL` khi đang phục vụ/hoàn tất, tồn kho không âm, thanh toán Exclusive Arc `BookingId` XOR `OrderId`, phạm vi `BranchId` của nhân sự) chỉ kiểm tra ở tầng ứng dụng mà không khóa ngay ở tầng cơ sở dữ liệu, dữ liệu chuỗi chi nhánh dễ bị sai lệch, trùng lịch, âm kho hoặc lệch đối soát dòng tiền.

### 2.2. Nỗi đau nếu làm sai (User / Business Pain)
- **Sai tên khóa `PolicySettings`:** Code đọc theo `PolicyKey`; sai 1 ký tự sẽ âm thầm rơi về giá trị mặc định thay vì báo lỗi.
- **Lệch múi giờ:** Nếu DB không đồng nhất `UTC+7` (`SE Asia Standard Time`), toàn bộ lịch hẹn, cảnh báo trễ giờ (10p/15p), mốc hủy 120p và báo cáo theo ngày sẽ lệch 7 tiếng.
- **Thiếu index nóng:** Truy vấn tính Capacity theo chi nhánh/khung giờ, kiểm tra lịch thợ, tra cứu `Guest` qua Cookie hoặc đối soát két/PayOS sẽ quét toàn bảng khi dữ liệu tăng.
- **Không có dữ liệu mẫu chuẩn:** Không thể kiểm thử ngay 5 vai trò (`ADMIN`, `BRANCH_MANAGER`, `STAFF`, `BARBER`, `CUSTOMER`), 2 chi nhánh, 2 ca làm tách nghỉ trưa, và dịch vụ bội số 20 phút ở Phase 1–3.

### 2.3. Hành vi mong muốn (Desired Behavior)
- Khi chạy khởi tạo trên một cơ sở dữ liệu trắng (`run_init.ps1 -Reset`), hệ thống có đủ chính xác **32 bảng** với đầy đủ khóa chính, khóa ngoại, `CHECK` constraints, `UNIQUE` constraints và bộ index nóng (6 Composite + 3 Filtered + 2 `BranchClosures` Filtered Unique + 2 `CustomerReports` indexes) mà không phát sinh lỗi.
- Dữ liệu tham chiếu (`02_seed_reference_v4_3.sql`) nạp idempotent chính xác **21 khóa `PolicySettings`**, 8 `CancelReasons` (`HasViolation = 0/1`), 2 ca làm, 6 danh mục; dữ liệu mẫu DEV (`03_seed_sample_data.sql`) tách riêng để dùng an toàn trên Production.
- Các migration `06`–`14_*.sql` chạy idempotent trên DB cũ để nâng cấp lên chuẩn 32 bảng / 21 chính sách mà không mất dữ liệu.

---

## 3. Domain Glossary & Entities / States

### 3.1. Domain Glossary (Thuật ngữ Nghiệp vụ Cốt lõi)
- **Soft Lock (`PENDING_CONFIRMATION`):** Giữ chỗ mềm chờ `Staff` gọi xác nhận (áp dụng cho `Guest`, `Customer` mới, hoặc toàn bộ `Customer` khi `REQUIRE_CONFIRM_FOR_CUSTOMERS = true`).
- **Hard Lock (`CONFIRMED`):** Lịch đã xác nhận chắc chắn; khách quen vào thẳng khi `REQUIRE_CONFIRM_FOR_CUSTOMERS = false`.
- **GroupCode:** Mã gom nhóm cho lượt đặt lịch nhóm 1–3 người (mỗi người là 1 dòng `Bookings` dùng chung `GroupCode`).
- **GuestAccessToken:** Mã định danh phiên lịch của `Guest` lưu trong `Bookings`, đối chiếu với HttpOnly Signed Cookie `pbs_guest_token`.
- **BarberNote:** Ghi chú chuyên môn nội bộ của thợ về kiểu tóc/thói quen khách (`NVARCHAR(500) NULL`), tuyệt đối ẩn khỏi `Guest` và `Customer`.
- **CommissionAmount:** Hoa hồng 10% trên thực thu dịch vụ, được snapshot cố định tại thời điểm `COMPLETED`.
- **Exclusive Arc (`Payments`):** Ràng buộc mỗi giao dịch thanh toán chỉ thuộc đúng một nguồn: hoặc `BookingId` (dịch vụ) hoặc `OrderId` (POS bán lẻ), không đồng thời cả hai và không đồng thời rỗng.
- **BlockedUntilAt:** Thời điểm hết hạn khóa quyền đặt lịch online toàn chuỗi của một `Customer` khi vi phạm vượt ngưỡng (`2` vi phạm chưa miễn trong `90` ngày -> khóa `30` ngày).
- **CancelReasons (`HasViolation`):** Danh mục lý do hủy động duy nhất trong hệ thống; cờ `HasViolation` quyết định hủy lịch có ghi nhận vi phạm cho khách hay không.

### 3.2. Danh mục 32 Bảng theo 6 Phân hệ
1. **Tổ chức & Con người (6):** `Branches`, `BranchClosures` *(có `ClosureEndDate`)*, `Users`, `AuthTokens`, `Customers`, `Barbers`.
2. **Danh mục & Năng lực (4):** `Categories`, `Services`, `BarberServices`, `Products`.
3. **Đặt lịch, Hàng chờ & Vi phạm (5):** `CancelReasons`, `Bookings` *(có nguồn `PHONE`)*, `BookingServices`, `Violations` *(thêm loại `STAFF_REPORT`)*, `CustomerReports` *(mới — migration 14)*.
4. **POS, Kho & Thanh toán (6):** `BranchInventories`, `InventoryTransactions`, `Orders`, `OrderItems`, `Payments` *(cho phép `Amount >= 0`)*, `PayosPendingOrders` *(mới — migration 12)*.
5. **Lịch ca, Điểm danh, Đổi ca & Nghỉ phép (8):** `Shifts`, `WeeklyRosters`, `RosterRequirements`, `ShiftRegistrations`, `WorkSchedules` *(thêm `AttendedAt`, `AttendedByUserId`)*, `ManagerAttendances` *(mới — migration 08)*, `ShiftSwapRequests` *(mới V4.3, `FromScheduleId`/`ToScheduleId` nullable — migration 11)*, `LeaveRequests`.
6. **Nội dung & Cấu hình (3):** `BlogPosts`, `Notifications`, `PolicySettings` *(21 khóa)*.

### 3.3. Bảy Trạng thái `Bookings.Status`
`PENDING_CONFIRMATION` -> `CONFIRMED` -> `CHECKED_IN` -> `IN_PROGRESS` (`BarberId NOT NULL`) -> `COMPLETED` (`BarberId NOT NULL`), cùng 2 trạng thái kết thúc `CANCELLED` và `NO_SHOW`.

---

## 4. Stakeholders, Decision Maker & Constraints

### 4.1. Stakeholders & Decision Maker
- **Decision Maker:** Human Director (chủ dự án Phantom Barber PBS — phê duyệt Context, Spec, Plan, Tasks).
- **Stakeholders trực tiếp:**
  - `ADMIN` (Chủ chuỗi): Cần dữ liệu cấu hình 21 khóa `PolicySettings`, danh mục chi nhánh/nhân sự/dịch vụ chuẩn và số liệu đối soát không lệch.
  - `BRANCH_MANAGER` & `STAFF` (Quầy lễ tân): Cần hiệu năng truy vấn màn `Reception`, hàng chờ, tồn kho chi nhánh và đối soát két/PayOS nhanh, không race condition.
  - `BARBER` (Thợ cắt): Cần lịch cá nhân không trùng ghế, lịch sử `BarberNote` 3–5 lần gần nhất và hoa hồng chính xác.
  - `CUSTOMER` & `GUEST`: Cần đặt lịch nhóm 1–3 người mượt, tra cứu qua Cookie ổn định, không lộ `BarberNote`.

### 4.2. Ràng buộc (Business, Technical, Time/Scope)
- **Business Constraints:**
  - Đúng 32 bảng (BCNF, bỏ 7 bảng Lookup Enum tĩnh, chuyển thành `VARCHAR(30) NOT NULL` + `CHECK`).
  - `Services.DurationMinutes > 0 AND DurationMinutes % 20 = 0`.
  - `Branches.CloseTime > OpenTime`.
  - `Users.BranchId IS NOT NULL` khi `Role IN ('BARBER', 'STAFF', 'BRANCH_MANAGER')`.
  - `Bookings`: `BarberId IS NOT NULL` khi `Status IN ('IN_PROGRESS', 'COMPLETED')`; ràng buộc `Discount*` hợp lệ.
  - `BranchInventories.StockQuantity >= 0`.
  - `Payments`: `BranchId NOT NULL`, `Purpose IN ('BOOKING', 'POS')`, Exclusive Arc `BookingId` XOR `OrderId`.
  - Đúng 21 khóa `PolicySettings` khớp chính xác từng ký tự theo `docs/BUSINESS_SPEC_V4.3.md` (§10).
- **Technical Constraints:**
  - Múi giờ thống nhất `UTC+7` (`SE Asia Standard Time`, dùng `SYSDATETIME()`, không đổi sang `SYSUTCDATETIME()`).
  - Đủ 6 Composite Indexes cốt lõi + 3 Filtered Indexes (`Customers(UserId)`, `Customers(GuestMobilePhone)`, `Bookings(GuestAccessToken)`) + 2 Filtered Unique Indexes trên `BranchClosures`.
  - Không tạo bất kỳ API, Entity C#, hay màn hình Frontend nào trong phạm vi Phase 0 (chỉ SQL Schema & Seed).
- **Time / Scope Constraints:**
  - Chỉ làm đúng phạm vi Phase 0 của `docs/IMPLEMENTATION_PLAN.md`; không lấn sang Phase 1 (`Pbs.Api`, `AppDbContext`, Auth).

---

## 5. Open Questions & Transparent Assumptions

1. **Môi trường SQL Server local để chạy kiểm thử:**
   - *Câu hỏi mở:* Máy local đang dùng SQL Server Express / Developer / LocalDB hay Docker container với tên instance và database cụ thể nào?
   - *Giả định tạm thời:* Script được viết chuẩn T-SQL tương thích SQL Server 2019+/2022+ & AWS RDS SQL Server, đặt tên database mặc định `PhantomBarberDb` và có thể chạy idempotent hoặc trên DB trắng.
2. **Dữ liệu seed tài khoản mẫu (`Users`):**
   - *Câu hỏi mở:* Có cần quy định mật khẩu mẫu cụ thể cho 5 tài khoản dev/test hay dùng 1 mật khẩu chuẩn dev (ví dụ `Admin@123` được băm sẵn bằng BCrypt và ghi chú rõ chỉ dành cho môi trường dev)?
   - *Giả định tạm thời:* Dùng mật khẩu dev chuẩn băm sẵn BCrypt (không dùng cho Production) và ghi cảnh báo rõ trong đầu file `02_seed_reference_v4_3.sql`.
3. **Chi tiết cột của từng bảng trong 32 bảng:**
   - *Giả định minh bạch:* `docs/BUSINESS_SPEC_V4.3.md` (§9) nêu rõ 32 bảng và các cột/ràng buộc trọng yếu; toàn bộ danh sách cột chi tiết, kiểu dữ liệu chính xác và giá trị Enum của từng `CHECK` constraint sẽ được đặc tả tường minh trong `SPEC.md` (Pha 1) đối chiếu chéo với mọi nghiệp vụ ở §1–§11 và `docs/API_REGISTRY.md`.

---

## 6. Definition of Done (Context DoD)

- [x] Hiểu đúng bài toán nghiệp vụ Phase 0, không nhầm sang thiết kế code ứng dụng Phase 1.
- [x] Domain glossary rõ nghĩa, đúng thuật ngữ `BUSINESS_SPEC_V4.3.md`.
- [x] Ràng buộc nghiệp vụ, kỹ thuật và phạm vi đã được ghi đầy đủ.
- [x] Có Decision Maker (`Human Director`) và danh sách Stakeholders rõ ràng.
- [x] Các câu hỏi mở đã có giả định minh bạch để chuyển sang `SPEC.md`.

---

## AI Agent Recommendation
- Status: PENDING HUMAN REVIEW
- Scope: `.sdd/features/feat-001-db-schema-seed/CONTEXT.md` (Cập nhật đồng bộ mã nguồn 2026-12-17: 32 bảng, 21 `PolicySettings`, migrations 06–14, tách seed tham chiếu/mẫu DEV, hợp nhất `plans/261217-staff-report-customer-violation`)
- Recommendation: Human Director xem xét và duyệt `CONTEXT.md` đã đồng bộ với schema thực tế (`01_schema_v4_3.sql`, `02_seed_reference_v4_3.sql`, `03_seed_sample_data.sql`, migrations `06`–`14`).
- Evidence: `pbs-be/sql/01_schema_v4_3.sql`, `pbs-be/sql/README.md`, `pbs-be/sql/06`–`14_*.sql`, `docs/API_REGISTRY.md` (`v2.4.0`), `plans/261217-staff-report-customer-violation/plan.md`.
- Risks and assumptions: Spec requirements cần review lại (`REQ-001`, `REQ-006`, `REQ-010`, `REQ-020`, `REQ-024`, `REQ-028`, `REQ-029`) đã được phản ánh đồng bộ sang `SPEC.md` `v2.0.0`.
- Required human decision: Human Director xác nhận `CONTEXT.md` mới qua `/sdd-review`.

## Human Final Review
- Status: APPROVED
- Decision: Phê duyệt đồng bộ v2.0.0 (32 bảng, 21 PolicySettings, 13 indexes, migrations 06-14, tách seed tham chiếu/mẫu DEV).
- Reviewer: Nam, Human Director
- Reviewed at: 2026-12-17T14:20:15+07:00
- Follow-up: Duyệt đồng bộ SPEC.md, PLAN.md và TASKS.md của feature.
