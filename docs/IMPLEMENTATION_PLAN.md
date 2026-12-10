# IMPLEMENTATION_PLAN.md — Kế hoạch Xây dựng Phantom Barber V4.3 (PBS)

> **Phiên bản:** `V4.3 — API v2.4.0` *(Cập nhật đồng bộ mã nguồn & SDD 2026-12-17: **32 bảng SQL**, **21 `PolicySettings`**, **73 REST Endpoints + 1 SignalR Hub (`HUB-01`)**, đã hợp nhất `plans/261217-staff-report-customer-violation/` và `plans/261217-bang-luong-excel/`)*.
> **Tech Stack:** React 19 + TypeScript + Vite (`pbs-fe`, CSS Modules thuần "The Dark Room") | ASP.NET Core Web API `.NET 8` (`pbs-be/Pbs.Api`) | Microsoft SQL Server (`AWS RDS`, `UTC+7`) | Triển khai `AWS EC2` + `Nginx` + `Cloudflare`.
> **Nguyên tắc chủ đạo:** Đơn giản — Dễ đọc — Dễ sửa lỗi (Modular Monolith 1 project Backend, không MediatR/AutoMapper/Generic Repository, không tự sinh API ngoài `docs/API_REGISTRY.md`, Ponytail ~400 dòng/file).

---

## Tổng quan Lộ trình 8 Giai đoạn (Phases)

Mỗi Phase gắn 1-1 với một feature SDD đã `APPROVED & LOCKED` trong `.sdd/features/`:

| Phase | Feature SDD (`Spec`) | Tên giai đoạn | Đầu ra chính | Mã API (`v2.4.0`) | Trạng thái |
|---|---|---|---|---|---|
| **Phase 0** | `feat-001-db-schema-seed` (`v2.0.0`) | Database Schema & Seed (MSSQL) | **32 bảng**, 13 custom indexes, **21 `PolicySettings`**, migrations `06`–`14`, seed tham chiếu + mẫu DEV 100k giao dịch | *(SQL Scripts)* | `DONE` |
| **Phase 1** | `feat-002-be-fe-skeleton-auth` (`v2.2.0`) | Khung xương BE & FE + Xác thực | `Pbs.Api` (32 Entities, 4 resilience middleware), JWT/Refresh rotation, OTP, gộp `CustomerId`, Allergy Profile, 3 Layouts | `AUTH-01..07`, `ADM-15..16` *(9)* | `DONE` |
| **Phase 2** | `feat-003-catalog-admin-styles` (`v2.2.0`) | Danh mục Chuỗi, Quản trị & Quét Mặt AI | Cache Public Catalog (`hasChemical`, `preorderable`), Admin upserts (`BranchClosures` khoảng ngày, single-ADMIN), upload ảnh, `/styles` offline | `CAT-01..06`, `ADM-01..14`, `HR-01`, `CNT-05` *(22)* | `DONE` |
| **Phase 3** | `feat-004-online-booking` (`v3.0.0`) | Đặt lịch Online/Tổng đài & Lounge Pre-order | Lưới `20p` Pre-slotting (đích danh thợ), đặt nhóm `1–3` ghế, `STAFF` đặt hộ (`PHONE`), Lounge 18+, Chemical Safety, Fast-Track, `LATE_CANCEL` | `BOOK-01..05` *(5; bỏ `BOOK-06`)* | `DONE` |
| **Phase 4** | `feat-005-reception-barber-realtime` (`v2.2.0`) | Điều phối Quầy, SignalR, Màn Thợ & Vi phạm | Board 4 tab + `pendingConflicts`, Lounge Queue, Early Pull-Up, `Pause Walk-in`, *"Ghi chú ca"*, SignalR, Cron 60s, `BarberNote`, **Báo cáo khách vi phạm** | `REC-01..08`, `ADM-17..20`, `HUB-01` *(12 + 1 Hub)* | `DONE` |
| **Phase 5** | `feat-006-payments-pos-inventory` (`v2.2.0`) | Thanh toán, Voucher, POS & Kho Chi nhánh | Chốt gộp Booking + Lounge (`CHECK Exclusive Arc`), thu tiền mặt `0₫`, `PayosPendingOrders` trên DB, POS & sổ cái kho (`lossSummary`, `pendingTransfers`) | `PAY-01..04`, `INV-01..03` *(7)* | `DONE` |
| **Phase 6** | `feat-007-rosters-leaves-blog` (`v2.2.0`) | Lịch Ca, Đổi Ca, Điểm Danh, Nghỉ Phép & Blog | Ca tuần, đổi ca chéo 3 bước, **điểm danh ca & BM (`ManagerAttendances`)**, duyệt nghỉ check Capacity, Blog 2 bước (evict cache), Thông báo | `HR-01..11`, `CNT-01..04`, `CNT-06..07` *(17)* | `DONE` |
| **Phase 7** | `feat-008-reports-leaderboard` (`v2.2.0`) | Báo cáo 2 Cấp, Excel Lương/Doanh Thu & Leaderboard | 3 trục thời gian cố định, guard `<= 365` ngày, `retentionRate`, Leaderboard ẩn hoa hồng, **xuất Excel Doanh thu (3 sheet) & Bảng lương tháng (4 sheet)** | `RPT-01..02` *(2)* | `DONE` |
| **Phase 8** | `feat-009-deploy-aws-uat` (`v2.2.0`) | Đóng gói & Deploy AWS EC2 + AWS RDS + UAT | RDS (`UTC+7`, 32 bảng, 21 Policy), EC2 `systemd` + Nginx (`limit_req`, `gzip`), Cloudflare WAF/Turnstile & UAT 73 REST + 1 Hub | *(DevOps & UAT)* | `EXECUTED` |

*(Tổng bề mặt API khóa cứng: **73 REST Endpoints + 1 SignalR Hub (`HUB-01`)** — khớp 100% `docs/API_REGISTRY.md` `v2.4.0`.)*

---

## Chi tiết Từng Giai Đoạn

### Phase 0: Thiết kế & Khởi tạo Cơ sở dữ liệu (`pbs-be/sql/`)
**Mục tiêu:** Chốt cứng lược đồ SQL Server 32 bảng cùng toàn bộ ràng buộc toàn vẹn ngay ở tầng DB.
1. `pbs-be/sql/01_schema_v4_3.sql` (**32 bảng**, đã gộp migrations `06`–`12`, `14`):
   - **Tổ chức & Con người (6):** `Branches` (thêm `WalkInPausedDate`, `HandoverNote`, `HandoverDate`, `HandoverByUserId`, `HandoverAckByUserId`), `BranchClosures` (khoảng ngày `ClosureDate..ClosureEndDate`), `Users`, `AuthTokens`, `Customers` (thêm `AllergyTags`, `AllergyNote`), `Barbers`.
   - **Danh mục & Năng lực (4):** `Categories`, `Services` (`DurationMinutes > 0 AND % 20 = 0`, `HasChemical`), `BarberServices`, `Products` (`RequiresAge18`, `IsPreorderable`).
   - **Đặt lịch & Vi phạm (5):** `CancelReasons`, `Bookings` (`BookingSource IN ('ONLINE_GUEST','ONLINE_CUSTOMER','WALK_IN','PHONE')`, `BarberId NOT NULL` khi `IN_PROGRESS`/`COMPLETED`, `ChemicalAlertAck`), `BookingServices`, `Violations` (`ViolationType IN ('NO_SHOW','LATE_CANCEL','ABUSE_CANCEL','STAFF_REPORT')`), `CustomerReports` *(mới — migration 14, filtered unique index `UX_CustomerReports_PendingPerReporter`)*.
   - **POS, Kho & Thanh toán (6):** `BranchInventories` (`StockQuantity >= 0`), `InventoryTransactions`, `Orders` (`BookingId`, `Status`, `Age18Confirmed`, nullable `StaffUserId`), `OrderItems` (`PrepNote`), `Payments` (`Amount >= 0` cho phép thu `0₫`, **CHECK Exclusive Arc** `BookingId` XOR `OrderId`), `PayosPendingOrders` *(mới — migration 12)*.
   - **Lịch ca, Điểm danh, Đổi ca & Nghỉ phép (8):** `Shifts`, `WeeklyRosters`, `RosterRequirements`, `ShiftRegistrations`, `WorkSchedules` (`AttendedAt`, `AttendedByUserId`), `ManagerAttendances` *(mới — migration 08)*, `ShiftSwapRequests` *(mới V4.3, `FromScheduleId`/`ToScheduleId` nullable — migration 11)*, `LeaveRequests`.
   - **Nội dung & Cấu hình (3):** `BlogPosts`, `Notifications`, `PolicySettings`.
   - Đủ **13 custom indexes** (6 Composite + 3 Filtered + 2 `BranchClosures` Filtered Unique + 2 `CustomerReports`).
2. `pbs-be/sql/02_seed_reference_v4_3.sql` (idempotent, dùng cho Production): **21 khóa `PolicySettings`** (đã bỏ `SLOT_HOLD_MINUTES` và 5 khóa không dùng ở migrations `10` & `13`), 8 `CancelReasons`, 2 `Shifts`, 6 `Categories`.
3. `pbs-be/sql/03_seed_sample_data.sql` (sinh tự động bởi `tools/gen_sample_data.py`, chỉ DEV) + `00_drop_all.sql` + `06`–`14_*.sql` + `run_init.ps1` (dùng `sqlcmd -f 65001` UTF-8 và `COLLATE Vietnamese_CI_AS`).
- **Kiểm tra hoàn thành:** Chạy `run_init.ps1 -Reset` trên SQL Server 0 lỗi, đủ 32 bảng, 21 `PolicySettings`, tiếng Việt Unicode chuẩn.

---

### Phase 1: Khung xương Backend (`pbs-be`) & Frontend (`pbs-fe`) + Auth
**Mục tiêu:** Dựng nền tảng 1-project Feature Slice gọn nhẹ, 4 chuẩn hiệu năng & resilience và xác thực hợp nhất.
1. **Backend (`pbs-be/Pbs.Api` & `Pbs.Tests`):**
   - Ánh xạ 1:1 **32 bảng** trong `Data/AppDbContext.cs` & `Data/Entities/PbsEntities.cs`.
   - `Program.cs` đăng ký đủ 4 chuẩn resilience: `AddRateLimiter` (`429 RATE_LIMITED`), `AddResponseCompression` (Brotli/Gzip), `IMemoryCache`, named `HttpClient` (`"Turnstile"`, `"PayOS"`, timeout `15s` ngoài DB Transaction).
   - `Common/`: `ApiResponse`, `BusinessException`, `CurrentUser` (`EnsureBranchAccess`), `PolicyService` (cache **21 khóa**), `GuestCookieHelper` (`pbs_guest_token`), `CacheKeys`.
   - `Features/Auth` (`AUTH-01..07`): OTP + Turnstile, đăng ký gộp `Customers` theo SĐT trong DB Tx, `POST /auth/token` (`PASSWORD | REFRESH` rotation), `DELETE /auth/token`, `password-reset`, `GET/PATCH /auth/me` kèm `allergyTags`/`allergyNote`.
   - `Features/Admin` (`ADM-15..16`): xem & sửa 21 `PolicySettings`, evict cache `PolicyService` & `CAT-01`.
2. **Frontend (`pbs-fe`):**
   - Vite + React 19 + TS + CSS Modules thuần ("The Dark Room", 0 Tailwind, 0 animation), TanStack Query, Axios (`withCredentials: true`, single-flight 401 refresh).
   - 3 Layouts (`PublicLayout`, `AccountLayout`, `ConsoleLayout` lọc menu theo 6 vai trò) + Auth, Profile (dị ứng), Admin Policies.

---

### Phase 2: Danh mục Chuỗi, Quản trị Admin & Quét Mặt AI (`/styles`)
**Mục tiêu:** Đầy đủ dữ liệu chi nhánh, dịch vụ, thợ, sản phẩm, upload ảnh và AI gợi ý kiểu tóc offline.
1. **Backend:**
   - `Features/PublicCatalog` (`CAT-01..06`): `CAT-01` bootstrap (21 policy, chi nhánh + closures 14 ngày, dịch vụ kèm `hasChemical`, `CancelReasons`), `CAT-02` thợ chi nhánh, `CAT-03..04` sản phẩm `/shop` & Lounge (`?preorderable=true`, `requiresAge18`, `isPreorderable`, live `StockQuantity`, ẩn `CostPrice`), `CAT-05..06` blog `PUBLISHED`. Cache `IMemoryCache` + `Cache-Control`.
   - `Features/Admin` (`ADM-01..14`, `HR-01?view=shifts`): upsert chi nhánh (tự init `BranchInventories = 0`), `BranchClosures` khoảng ngày (`ClosureDate..ClosureEndDate`), danh mục, dịch vụ (`% 20 == 0`, `hasChemical`), sản phẩm (`CostPrice`, `requiresAge18`, `isPreorderable`), ca làm, nhân sự/thợ (chặn tạo/sửa `ADMIN` đơn lẻ, chặn đóng khi còn lịch mở/thiếu Capacity), lý do hủy. Tự động evict cache khi cập nhật.
   - `Features/Uploads` (`CNT-05`): upload ảnh `<= 5MB`, kiểm tra extension + magic bytes.
2. **Frontend:**
   - Trang công khai (`/`, `/branches`, `/services`, `/shop`, `/shop/:id`, `/blog`, `/blog/:slug`), màn Admin Console CRUD, và **`/styles` MediaPipe Face Landmarker 100% offline** (`public/mediapipe/`, hộp thoại Consent, 0 gửi ảnh lên server, Plan B 3 câu hỏi, chuyển sang `/book?serviceId=...`).

---

### Phase 3: Lõi Đặt lịch Online/Tổng đài, Lounge Pre-order & An toàn Hóa chất
**Mục tiêu:** Hoàn thiện đặt lịch nhóm 1–3 ghế, không phân mảnh lịch thợ và hỗ trợ đặt hộ tổng đài.
1. **Backend (`Features/Bookings` — `BOOK-01..05`; đã bỏ `BOOK-06` slot hold ở `v2.3.0`):**
   - `BOOK-01` (`SlotCalculator` thuần RAM, 1 query/ngày): lưới `20p` (`:00/:20/:40`), áp dụng **Pre-slotting (`MIN_SLOT_GAP_MINUTES = 40`) cho ghế chọn đích danh thợ** (`barberId != null`); ghế **`barberId = null` ("Để tiệm sắp xếp") mở mọi khung giờ còn cắt được**. Cả `Guest` và `Customer` được chọn mọi dịch vụ và thợ (gồm `MASTER`).
   - `BOOK-02`: đặt `1–3` ghế trong DB Tx, tùy chọn Lounge Pre-order (`Orders(PREORDER_PENDING)` 18+, `<= 2` cocktail/khách, `<= 5` món/lịch, **không trừ kho sớm**) và `allergyTags`/`allergyNote`/`chemicalAlertAck`:
     - `Guest`: Turnstile + RateLimit → `PENDING_CONFIRMATION` + cookie `pbs_guest_token`.
     - `CUSTOMER`: khách quen vào thẳng `CONFIRMED` (`REQUIRE_CONFIRM_FOR_CUSTOMERS = false`); chặn tự đặt nếu Admin đang khóa `BlockedUntilAt > NOW` (`403 CUSTOMER_BLOCKED`); không giới hạn trần lịch mở.
     - `STAFF` (đặt hộ tổng đài): `BookingSource = 'PHONE'`, vào thẳng `CONFIRMED`, ép `BranchId` chi nhánh Staff, bỏ Turnstile/rate-limit/cookie/chặn khóa.
   - `BOOK-03..05`: xem lịch (`GuestCookie`/`CUSTOMER`, kèm `preOrder`, ẩn tuyệt đối `BarberNote`), `/lookup`, `RESCHEDULE` (`>= 120p`, `<= 2` lần, giữ `preOrder`), `CANCEL` (`>= 120p` miễn phí; `< 120p` ghi `Violations(LATE_CANCEL)` không tự khóa; tự hủy `preOrder`).
2. **Frontend:** `/book` (panel danh mục `←`/`→`, Fast-Track `AUTH-06`, Lounge 18+, Chemical Safety), Guest banner F5, `/lookup`, `/account/bookings*`.

---

### Phase 4: Điều phối Quầy (`Reception`), SignalR, Màn Thợ & Báo cáo Vi phạm
**Mục tiêu:** Vận hành realtime tại tiệm, xử lý trễ giờ/Lounge/bàn giao ca và quy trình hậu kiểm vi phạm.
1. **Backend:**
   - `Hubs/ReceptionHub.cs` (`HUB-01`) + `Jobs/MinuteCronWorker.cs` (quét mỗi 60s cảnh báo chờ duyệt `> 30p`, trễ Grace Period `10p`/`15p`, tự gỡ khóa hết hạn `BlockedUntilAt <= NOW`).
   - `Features/Reception` (`REC-01..08`):
     - `REC-01`: Board 4 tab + **đèn giao thông khách hàng**, **`pendingConflicts[]`** (gợi ý xử lý trùng giờ chờ duyệt), Lounge Prep Queue, badge đỏ `chemicalSafetyAlert`, gợi ý đẩy ghế sớm `earlyPullUpSuggestions`, `walkInPaused`, *"Ghi chú ca"* (`handoverNote`); hoặc lịch của `BARBER`.
     - `REC-02..06`: tra cứu lịch/khách, chi tiết lịch (kèm 3–5 `BarberNote` toàn chuỗi), tạo `WALK_IN` (chặn khi `WalkInPausedDate == Today`), 12 action trên `REC-05` (`CONFIRM`, `REJECT`, `CHECK_IN`, `ASSIGN_BARBER`, `START`, `UPDATE_SERVICES`, `MARK_LOUNGE_SERVED`, `UPDATE_PREORDER`, `RESCHEDULE_BY_SHOP`, `NO_SHOW` ghi `NO_SHOW`, `CANCEL_BY_SHOP` ghi `LATE_CANCEL` nếu `HasViolation`, `UPDATE_NOTE` khóa sau 24h; **không tự khóa**).
     - `REC-07`: `PAUSE_WALKIN` (`BM`/`ADMIN`), `SAVE_HANDOVER` / `ACK_HANDOVER` (`STAFF`/`BM`; UI chỉ hiện nút xác nhận cho người không phải tác giả).
     - **`REC-08` *(ghép `plans/261217-staff-report-customer-violation`)*:** `STAFF`/`BM` gửi báo cáo khách vi phạm (`CustomerReports(PENDING)`, `ABUSIVE|FAKE_INFO|SPAM_BOOKING|OTHER`, chặn trùng `409 REPORT_ALREADY_PENDING`, thông báo `ADMIN`).
   - `Features/Admin` (`ADM-17..20`): xem/ân xá vi phạm, khóa/mở khóa thủ công, và **`ADM-19..20`** Admin duyệt báo cáo nhân viên (`APPROVE` → ghi `Violations(STAFF_REPORT)` + tùy chọn khóa `blockDays` 1–365 ngày; `REJECT` bắt buộc `reviewNote`; gửi thông báo kết quả).
2. **Frontend:** `/console/reception` (chuông SignalR, *"Ghi chú ca"*, Lounge Queue, Early Pull-Up), `/console/customers` & `/console/bookings/:id` (nút **"Báo cáo vi phạm"**), `/console/barber/*`, `/console/admin/violations` (tab **"Báo cáo từ nhân viên (n)"** + nhãn `UPPER_SNAKE_CASE`).

---

### Phase 5: Thanh toán (`Cash` & `PayOS`), Voucher, POS & Kho Chi nhánh
**Mục tiêu:** Khép kín thu tiền dịch vụ + Lounge Pre-order, PayOS bền vững trên DB và sổ cái tồn kho chuẩn.
1. **Backend:**
   - `Features/Payments` (`PAY-01..04` — hợp nhất cả POS):
     - Thu tiền `BOOKING`/`POS` bằng `CASH` (cho phép `0₫` khi giảm 100%) hoặc `PAYOS` (gọi HTTP PayOS timeout `15s` ngoài DB Tx, lưu đơn chờ xuống bảng DB **`PayosPendingOrders`** để không mất khi API restart).
     - Kiểm tra trần voucher: `STAFF <= MIN(30%, 100.000₫)`, `BM` được duyệt vượt trần, bắt buộc `DiscountReason`.
     - Chốt gộp Booking + Lounge Pre-order trong 1 DB Tx: `Booking COMPLETED` + snapshot hoa hồng `10%` chỉ trên thực thu dịch vụ + `Orders COMPLETED` + trừ kho + `InventoryTransactions(SALE)` + ghi 2 dòng `Payments` (`BOOKING` & `POS`) giữ nguyên `CHECK Exclusive Arc`.
     - Webhook `PAY-02`: xác thực HMAC-SHA256 + idempotent theo `PayosOrderCode`.
   - `Features/Inventory` (`INV-01..03`): xem tồn kho, sổ cái kho (`fromDate`/`toDate`, `lossSummary` cho `ADMIN`, `pendingTransfers`), ghi bút toán `STOCK_IN` (chặn trùng `ReferenceCode` `409 DUPLICATE_REFERENCE`), điều chỉnh (`INTERNAL_USE`/`DAMAGED`/`ADJUSTMENT`), chuyển kho tay (`TRANSFER_OUT`/`TRANSFER_IN` kiểm tra khớp phiếu & số lượng).
2. **Frontend:** Modal thu tiền & hoàn tất (tách rõ Dịch vụ + Lounge Pre-order + QR PayOS), `/console/pos`, `/console/orders`, `/console/payments`, `/console/inventory`, `/console/inventory/stock-in`.

---

### Phase 6: Lịch Ca, Đổi Ca Chéo, Điểm Danh, Nghỉ Phép, Blog & Thông báo
**Mục tiêu:** Gắn vận hành nhân sự ca kíp, điểm danh và nghỉ phép với sức chứa đặt lịch và bảng lương.
1. **Backend:**
   - `Features/Rosters` (`HR-01..03`, `HR-07..11`):
     - Mở kỳ đăng ký ca tuần, đăng ký ca, công bố `WorkSchedules`.
     - Đổi ca chéo 3 bước (`ShiftSwapRequests`: `PENDING_PEER` → `PENDING_MANAGER` → `APPROVED`, kiểm tra không trùng ca, giữ nghỉ trưa, không đụng lịch đích danh, chặn nếu `SHIFT_ATTENDED`).
     - **Điểm danh (`HR-09..11`):** `BM` điểm danh ca hôm nay (`WorkSchedules.AttendedAt`/`AttendedByUserId`) và tự chấm công theo ngày (`ManagerAttendances`); `ADMIN` chỉ xem.
   - `Features/Leaves` (`HR-04..06`): xin nghỉ, rút đơn, duyệt nghỉ (**chặn duyệt** nếu còn lịch đích danh, thiếu Capacity hoặc đang có đơn đổi ca `PENDING`; tự set `NULL` FK trên lịch sử đổi ca đã kết thúc trước khi xóa `WorkSchedules`).
   - `Features/Blog` (`CNT-01..04`) & `Notifications` (`CNT-06..07`): Blog 2 bước (tự evict cache `CAT-05..06` khi duyệt/sửa/xóa bài `PUBLISHED`), trung tâm thông báo.
2. **Frontend:** 3 cặp màn hình tách biệt (`/console/my-shifts` vs `/console/rosters`, `/console/my-leaves` vs `/console/leaves`, `/console/blog/write` vs `/console/blog/approval`), `/console/attendance` (`AttendancePage.tsx`), `/console/notifications`.

---

### Phase 7: Báo cáo 2 Cấp, Xuất Excel Doanh Thu & Bảng Lương, Leaderboard
**Mục tiêu:** Đối soát tài chính 100% theo 3 trục thời gian cố định và hỗ trợ xuất Excel doanh thu + tính lương tháng.
1. **Backend (`Features/Reports` — `RPT-01..02`, guard `<= 365` ngày):**
   - `RPT-01` (`BM` ép chi nhánh mình, `ADMIN` toàn chuỗi):
     - `dashboard`: tổng quan ngày/tuần/tháng.
     - `cashflow`: lọc cứng `Payments.PaidAt` & `BranchId` (0 JOIN).
     - `revenue` & `revenue-detail`: doanh thu, COGS, lợi nhuận gộp, hoa hồng, đối soát voucher theo `Bookings.CompletedAt` & `Orders.CreatedAt`.
     - **`payroll` *(ghép `plans/261217-bang-luong-excel`)*:** dữ liệu lương thợ & lễ tân (ca phân, có mặt, vắng, nghỉ phép đã duyệt, hoa hồng theo `Bookings.CompletedAt`; loại quản lý; không lưu lương vào DB).
     - `productivity`: năng suất thợ theo `Bookings.StartAt`, đọc snapshot `CommissionAmount`, kèm **`retentionRate`**.
     - `leaderboard`: bảng xếp hạng tuần/tháng (kèm hoa hồng cho quản lý).
   - `RPT-02` (`BARBER`): `commissions` cá nhân & `leaderboard` (**ẩn tuyệt đối hoa hồng của thợ khác**).
2. **Frontend:** `/console/dashboard`, `/console/reports/{cashflow,revenue,productivity}` (gắn cố định chú thích gốc thời gian, nút xuất Excel Doanh thu 3 sheet `useRevenueExport.ts` & nút **"Xuất bảng lương"** 4 sheet `usePayrollExport.ts` có nhãn *"TẠM TÍNH"* nếu tháng chưa kết thúc), `/console/leaderboard`, `/console/barber/commissions`.

---

### Phase 8: Đóng gói & Triển khai Lên AWS EC2 + AWS RDS + Cloudflare
**Mục tiêu:** Đưa hệ thống lên môi trường thật gọn nhẹ, an toàn (0 secret trong repo), dễ cập nhật dưới 60 giây.
1. **AWS RDS (SQL Server):** Bật Option Group **`Time Zone = SE Asia Standard Time`** (`UTC+7`); Security Group chỉ mở port `1433` từ EC2; chạy `01_schema_v4_3.sql` + `02_seed_reference_v4_3.sql` với `-f 65001` (32 bảng, 21 `PolicySettings`; DB cũ chạy migrations `06`–`14_*.sql`).
2. **AWS EC2 (Ubuntu 24.04 LTS):** `TZ=Asia/Ho_Chi_Minh`, `deploy/pbs-api.service` (`systemd`, `EnvironmentFile=/etc/pbs/pbs.env`, lưu bền vững `DataProtection:KeyDirectory`), `deploy/nginx-pbs.conf` (`gzip on`, `limit_req` cho `/api/v1/public/*`, `BOOK-01/02/04`, `AUTH-01/03`, bỏ `BOOK-06`, proxy `/api/v1/` & WebSocket `/hubs/`, phục vụ tĩnh SPA `/`, `/uploads/`, `/mediapipe/`).
3. **Cloudflare:** Proxy + SSL `Full (Strict)` + WAF + Turnstile cho Guest `/book`, `/lookup` và `AUTH-01`.
4. **Release & UAT (`deploy/deploy.sh`, `deploy/DEPLOYMENT_AND_UAT.md`):** Chạy `dotnet test`, `dotnet publish -c Release`, `npm run lint`, `npx tsc --noEmit`, `npm run build` và nghiệm thu đủ 32 bảng, 21 chính sách, 73 REST + 1 Hub + 4 chuẩn hiệu năng & resilience.
