# Shared Context — Phantom Barber Shop (PBS)

## 1. Nguồn Sự Thật Duy Nhất (Thứ tự Ưu tiên)

1. `docs/BUSINESS_SPEC_V4.3.md` — Đặc tả nghiệp vụ đầy đủ V4.3 (đồng bộ theo mã nguồn).
2. `docs/API_REGISTRY.md` — Danh mục khóa cứng **`v2.4.0`: `73` REST Endpoints + `1` SignalR Hub (`/hubs/reception`, `HUB-01`)**.
3. `docs/srs/SRS_PBS.docx` & `docs/srs/00-baseline-traceability.md` — SRS chuẩn SWP391: **11 Business Flows (`BF-01`–`BF-11`)**, **50 Use Cases (`UC-01`–`UC-50`)**, **49 Screens (`SCR-01`–`SCR-49`)**, **32 Entities (6 ERD Zones A–F)**, **3 Jobs (`JOB-01`–`JOB-03`)**, **4 External APIs (`EXT-01`–`EXT-04`)**, **46 DBR**, **28 GBR**, **40 MSG**.
4. `docs/sds/PBS_SDS_Final.docx` — SDS chuẩn SWP391: Kiến trúc Feature Slice Modular Monolith, Package Diagram, Database Design 6 Zones A–F (32 bảng, 13 custom indexes) và Detailed Design.
5. `docs/FRONTEND_STANDARDS.md` & `pbs-fe/DESIGN.md` — Quy chuẩn CSS Modules thuần ("The Dark Room", `ponytail` ~400 dòng/file), bản đồ route ↔ `API_ID` ↔ `SCR-XX`.
6. `docs/IMPLEMENTATION_PLAN.md` & `docs/team-roadmap/PBS_Team_Work_Split_5_Members_NEW.xlsx` — Lộ trình 8 Phase và kịch bản tuyến tính 5 Hồi (36 bước).

## 2. Hợp đồng Nghiệp vụ & Hiệu năng Cốt lõi (`v2.4.0` — Đồng bộ SRS/SDS 2026-12-18)

- **Database (`feat-001` `v2.0.0`, SDS §I.3, SRS §3):** **32 bảng SQL Server** chia thành 6 ERD Zones:
  - Zone A (6): `Branches`, `BranchClosures`, `Users`, `AuthTokens`, `Customers`, `Barbers`
  - Zone B (5): `Categories`, `Services`, `BarberServices`, `Products`, `CancelReasons`
  - Zone C (4): `Bookings`, `BookingServices`, `Violations`, `CustomerReports`
  - Zone D (6): `Orders`, `OrderItems`, `Payments`, `PayosPendingOrders`, `BranchInventories`, `InventoryTransactions`
  - Zone E (8): `Shifts`, `WeeklyRosters`, `RosterRequirements`, `ShiftRegistrations`, `WorkSchedules`, `ManagerAttendances`, `ShiftSwapRequests`, `LeaveRequests`
  - Zone F (3): `BlogPosts`, `Notifications`, `PolicySettings`
  - Kèm 13 custom indexes, múi giờ `UTC+7` (`SE Asia Standard Time`). Seed tách `02_seed_reference_v4_3.sql` (production) và `03_seed_sample_data.sql` (DEV).
- **Cấu hình động:** **21 khóa `PolicySettings`** (bỏ `SLOT_HOLD_MINUTES` ở migration `10` và 5 khóa không dùng ở migration `13`; cache bằng `IMemoryCache`).
- **6 vai trò (SRS §2.1):** `GUEST`, `CUSTOMER`, `BARBER`, `STAFF`, `BRANCH_MANAGER`, `ADMIN`.
- **7 trạng thái `Bookings.Status` & 4 nguồn `BookingSource`:** `ONLINE_GUEST`, `ONLINE_CUSTOMER`, `WALK_IN`, `PHONE`.
- **4 loại vi phạm `Violations.ViolationType` (`UPPER_SNAKE_CASE`):** `NO_SHOW`, `LATE_CANCEL`, `ABUSE_CANCEL`, `STAFF_REPORT` (từ `CustomerReports` được `ADMIN` duyệt; hệ thống **không tự khóa**).
- **Chuẩn JSON Response:**
  - Thành công: `{ "success": true, "data": ..., "meta"?: { "page", "pageSize", "total" } }`
  - Thất bại: `{ "success": false, "error": { "code": "UPPER_SNAKE_CASE", "message": "Thông báo tiếng Việt" } }`
- **Thuật ngữ bắt buộc dùng nhất quán:** `GroupCode`, `GuestAccessToken`, `BarberNote`, `CommissionAmount`, `StockQuantity`, `BlockedUntilAt`.
- **4 Chuẩn Hiệu năng & Resilience bắt buộc (`API_REGISTRY.md` `v2.4.0`):**
  1. **Rate Limiting (`AddRateLimiter` + Nginx `limit_req`):** Chặn spam trên `BOOK-01`, `BOOK-02` (Guest), `BOOK-04`, `AUTH-01`, `AUTH-03` và public APIs (`429 RATE_LIMITED`). *(Đã bỏ `BOOK-06` ở `v2.3.0`.)*
  2. **Response Compression (Brotli/Gzip):** Bật nén JSON cho `/api/v1/*` trên ASP.NET Core và Nginx.
  3. **Public Catalog Caching:** `CAT-01..02` & `CAT-05..06` dùng `IMemoryCache` + HTTP `Cache-Control`, evict ngay khi cập nhật qua `ADM-*` hoặc `CNT-03`/`CNT-04`.
  4. **HttpClient Hard Timeout (`15s`):** Named `HttpClient` (`"Turnstile"`, `"PayOS"`) timeout `15s`, cấm gọi HTTP ngoài bên trong DB Transaction; đơn PayOS chờ lưu bền vững xuống bảng `PayosPendingOrders`.

## 3. Liên kết Governance

- `CONSTITUTION.md` — Hiến pháp kỹ thuật 3 tầng (sửa qua `/sdd-rfc`).
- `AGENTS.md` — Quy chuẩn Phantom Barber + Quản trị SDD/ADD 8 mục.
- `CLAUDE.md` — Tóm tắt ngữ cảnh, kiến trúc và bài học kinh nghiệm.
- `.sdd/architecture-profile.md` — Binding công nghệ (`v2.0.0`, đồng bộ SRS/SDS/API v2.4.0) và verification commands.
