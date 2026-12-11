# AGENTS.md — Quy chuẩn Backend Phantom Barber (`pbs-be`)

Tài liệu áp dụng riêng cho thư mục `pbs-be/`. Kế thừa toàn bộ luật gốc tại `../AGENTS.md` và đối chiếu 1:1 với:
- `../docs/BUSINESS_SPEC_V4.3.md` (**32 bảng MSSQL**, 6 vai trò, 7 trạng thái Booking, **21 khóa `PolicySettings`**).
- `../docs/API_REGISTRY.md` (**`v2.4.0` — 73 REST Endpoints + 1 SignalR Hub `HUB-01`**).

---

## 1. Cấu trúc Dự án Khóa cứng (1 Project API + 1 Project Test)

```text
pbs-be/
├── Pbs.sln
├── sql/
│   ├── 01_schema_v4_3.sql       # 32 bảng (gồm migrations 06–14) + CHECK + 13 custom indexes
│   ├── 02_seed_reference_v4_3.sql  # 21 PolicySettings, CancelReasons, Shifts, Categories (idempotent)
│   ├── 03_seed_sample_data.sql     # dữ liệu mẫu dev ~10.000 trường (sinh bởi tools/gen_sample_data.py)
│   └── run_init.ps1                # dựng lại DB: 00_drop_all → 01 → 02 → 03
├── Pbs.Api/                     # .NET 8 LTS — 1 project duy nhất, chia Feature Slice
│   ├── Program.cs               # DI, Auth JWT, RateLimiter, Compression, HttpClient 15s, SignalR, Cron
│   ├── Common/                  # ApiResponse, BusinessException, CurrentUser, PolicyService, GuestCookieHelper
│   ├── Data/
│   │   ├── AppDbContext.cs      # EF Core map 1:1 với 32 bảng SQL (UTC+7, SYSDATETIME())
│   │   └── Entities/            # 32 class Entity phẳng
│   ├── Hubs/ReceptionHub.cs     # HUB-01 (/hubs/reception)
│   ├── Jobs/MinuteCronWorker.cs # Cron 60s (cảnh báo chờ duyệt, trễ giờ, tự mở khóa 30 ngày)
│   └── Features/                # Mỗi module tối đa 3–4 file phẳng: Controller, Service, Dtos (+ helper thuần)
│       ├── Auth/                # AUTH-01..07
│       ├── PublicCatalog/       # CAT-01..06
│       ├── Bookings/            # BOOK-01..05 + SlotCalculator.cs (thuần RAM; đã bỏ BOOK-06)
│       ├── Reception/           # REC-01..08 (gồm REC-08 báo cáo khách vi phạm)
│       ├── Payments/            # PAY-01..04 (gộp Booking + Lounge Pre-order & POS; PayosPendingOrders)
│       ├── Inventory/           # INV-01..03
│       ├── Rosters/             # HR-01..03, HR-07..11 (ShiftSwapService + điểm danh)
│       ├── Leaves/              # HR-04..06
│       ├── Blog/                # CNT-01..04
│       ├── Uploads/             # CNT-05
│       ├── Notifications/       # CNT-06..07
│       ├── Reports/             # RPT-01..02 (+ revenue-detail & payroll Excel)
│       └── Admin/               # ADM-01..20 (gồm ADM-19..20 duyệt CustomerReports)
└── Pbs.Tests/                   # xUnit — mỗi logic nghiệp vụ phức tạp tối thiểu 1 test gọn
```

---

## 2. Luật Ponytail (Lite-Code & Maintainability)

1. **0 lớp bọc thừa:** Cấm `MediatR`, `AutoMapper`, `IGenericRepository<T>`, `IUnitOfWork`, hay chia project `Domain`/`Application`/`Infrastructure`. Dùng thẳng `AppDbContext`.
2. **Map DTO bằng C# thuần:** Trực tiếp bằng constructor/object initializer/static helper để bấm F12 thấy ngay.
3. **Controller mỏng + Whitelist API:**
   - Chỉ tạo đúng **73 REST Endpoints + `HUB-01`** trong `../docs/API_REGISTRY.md` (`v2.4.0`).
   - Mọi Controller Action bắt buộc gắn `// API_ID: <Mã>` ngay phía trên hàm.
   - Không viết `AppDbContext` trực tiếp trong Controller.
4. **Service 1 mạch từ trên xuống:** Validate input → Kiểm tra Role & `currentUser.EnsureBranchAccess(branchId)` → Mở `BeginTransactionAsync()` cho thao tác ghi nhạy cảm → Ném `BusinessException(code, message, statusCode)`.
5. **Chỉ comment *tại sao*** (1 dòng); giới hạn tạm ghi đúng chuẩn `// shortcut: <giới hạn>, <khi nào nâng cấp>`.

---

## 3. Bảo mật, Dữ liệu & 4 Chuẩn Hiệu năng Bắt buộc

1. **Ẩn dữ liệu nhạy cảm:**
   - Tuyệt đối không trả `BarberNote` trong bất kỳ DTO nào của `Guest`/`Customer` (`BOOK-02..05`).
   - Tuyệt đối không trả `CommissionAmount` của thợ khác trên `RPT-02?type=leaderboard`.
   - Mọi nhân sự `BARBER`/`STAFF`/`BRANCH_MANAGER` luôn ép lọc theo `BranchId` từ JWT.
2. **Transaction & Integrity:**
   - Thu tiền `BOOKING` có `preOrder` Lounge (`PAY-01`/`PAY-02`): chốt đồng thời `Booking` (`COMPLETED` + 10% hoa hồng chỉ trên dịch vụ), `Orders` (`COMPLETED` + trừ `BranchInventories` + `InventoryTransactions(SALE)`), ghi **2 dòng `Payments` (`BOOKING` + `POS`)** trong cùng 1 Transaction (giữ `CHECK Exclusive Arc`).
   - Đổi ca chéo (`HR-08` `MANAGER_APPROVE`): kiểm tra trùng ca, nghỉ trưa, không đụng lịch đích danh `BarberId` rồi hoán đổi 2 dòng `WorkSchedules` trong 1 Transaction.
3. **4 Chuẩn Hiệu năng & Resilience:**
   - **Rate Limiting (`AddRateLimiter`):** Chặn spam trên `BOOK-01`, `BOOK-02` (Guest), `BOOK-04`, `AUTH-01`, `AUTH-03`, `CAT-*` (`429 RATE_LIMITED`).
   - **Response Compression:** Bật Brotli/Gzip cho `/api/v1/*`.
   - **IMemoryCache:** Dùng cho `PolicyService` (21 khóa) và `CAT-01..02`, `CAT-05..06` (evict khi `ADM-*`/`CNT-03..04` sửa). Đơn PayOS chờ lưu bền vững xuống bảng `PayosPendingOrders`.
   - **HttpClient Hard Timeout (`15s`):** Named `HttpClient("Turnstile")` và `HttpClient("PayOS")`, **cấm gọi HTTP ngoài bên trong DB Transaction**.
4. **Zero Secret:** Không hardcode connection string, JWT secret, PayOS key, Turnstile secret trong code.

---

## 4. Cổng Kiểm định Bắt buộc Trước Khi Xong Task

```powershell
dotnet build C:\Nam\PBS\pbs-be\Pbs.sln
dotnet test C:\Nam\PBS\pbs-be\Pbs.sln
```
Chỉ báo hoàn thành khi `0` lỗi build và `100%` test PASS.
