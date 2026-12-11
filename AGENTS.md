# AGENTS.md — Quy chuẩn Phát triển Phần mềm Phantom Barber (PBS)

Tài liệu này là **luật bắt buộc** cho mọi AI Agent và lập trình viên khi làm việc trong thư mục `C:\Nam\PBS`. Đọc kỹ file này trước khi viết hoặc sửa bất kỳ dòng code nào.

---

## 1. Nguồn Sự Thật Duy Nhất (Single Source of Truth)

Mọi tính năng, bảng dữ liệu, endpoint và giao diện phải tuân thủ tuyệt đối 4 tài liệu sau theo thứ tự ưu tiên:
1. **`docs/BUSINESS_SPEC_V4.3.md`** — Đặc tả nghiệp vụ đầy đủ (**32 bảng SQL**, 6 vai trò, 7 trạng thái Booking, **21 khóa `PolicySettings`**).
2. **`docs/API_REGISTRY.md`** — Danh mục toàn bộ **`73` REST Endpoints + `1` SignalR Hub (`/hubs/reception`)** (`v2.4.0`) được phép tồn tại trong hệ thống.
3. **`docs/FRONTEND_STANDARDS.md`** — Quy chuẩn & kiến trúc Frontend `pbs-fe` (CSS Modules thuần, tách CSS/JSX/TS, không animation/tween, bản đồ route ↔ `API_ID`).
4. **`docs/IMPLEMENTATION_PLAN.md`** — Lộ trình triển khai theo từng Phase, chỉ làm đúng phạm vi Phase đang được yêu cầu.

---

## 2. Luật Cứng Chống Tự Sinh API & Phình Code (Anti-Hallucination Rules)

1. **CẤM TỰ Ý TẠO API NGOÀI DANH MỤC (`NO UNREGISTERED API`):**
   - Backend (`pbs-be`) **chỉ được phép** tạo các route có mã `API_ID` nằm trong `docs/API_REGISTRY.md`.
   - Frontend (`pbs-fe`) **chỉ được phép** gọi các endpoint đã đăng ký trong `docs/API_REGISTRY.md` thông qua tầng `src/api/*.api.ts`.
   - Nếu trong lúc code phát hiện thiếu API hoặc cần đổi URL/Method: **DỪNG LẠI**, báo cho người dùng lý do, cập nhật `docs/API_REGISTRY.md` trước khi được duyệt rồi mới viết code.
   - Mỗi action trong Controller trên Backend phải gắn comment `// API_ID: <Mã_API>` ngay phía trên để dễ tra cứu và kiểm tra tự động.
2. **CẤM TỰ Ý THÊM BẢNG / CỘT / TRẠNG THÁI NGOÀI ĐẶC TẢ:**
   - Giữ đúng **32 bảng** (6 ERD Zones A–F theo SRS/SDS & `01_schema_v4_3.sql` + migrations `06`–`14`). Không tự tạo bảng `AuditLogs`, `Promotions`, `Deposits`, `Refunds`, `Reviews`, `LoyaltyPoints` hay các bảng Lookup tĩnh.
   - Không thêm trạng thái mới ngoài 7 trạng thái `Bookings.Status` đã chốt.
3. **KHÔNG OVER-ENGINEER (Nguyên tắc Đọc dễ — Sửa nhanh — Đơn giản):**
   - **KHÔNG** chia Backend thành 4–5 project (`Domain`, `Application`, `Infrastructure`, `Presentation`). Chỉ dùng **1 project `.csproj` duy nhất** cho API (`Pbs.Api`) và (tùy chọn) 1 project test (`Pbs.Tests`).
   - **KHÔNG** dùng `MediatR`, **KHÔNG** dùng `AutoMapper`, **KHÔNG** viết `IGenericRepository<T>` / `IUnitOfWork` bọc ngoài `DbContext` (EF Core `AppDbContext` bản thân đã là Unit of Work + Repository).
   - Map từ Entity sang DTO bằng **hàm C# thuần / extension method tường minh** (bấm F12 thấy ngay, lỗi kiểu bắt ngay lúc compile).

---

## 3. Kiến trúc Khuyến nghị (Tối ưu cho 1 AWS EC2 + 1 AWS RDS MSSQL)

### 3.1. Sơ đồ Hạ tầng Triển khai
```
[User Browser]
      │ HTTPS (443)
      ▼
[Cloudflare DNS + WAF + Turnstile CAPTCHA]  <-- Chặn DDoS L3/L4/L7 & Bot cho luồng Guest
      │
      ▼
[AWS EC2 (Ubuntu LTS, Múi giờ UTC+7 Asia/Ho_Chi_Minh)]
  ├── Nginx (Reverse Proxy + Static Server)
  │     ├── /*           --> Trả tĩnh bản build React (pbs-fe/dist)
  │     ├── /uploads/*   --> Trả tĩnh ảnh dịch vụ/sản phẩm/blog (/var/lib/pbs/uploads)
  │     ├── /api/v1/*    --> Proxy sang Kestrel (http://127.0.0.1:5000)
  │     └── /hubs/*      --> Proxy WebSocket SignalR sang Kestrel
  │
  └── systemd: pbs-api.service (ASP.NET Core — 1 process duy nhất)
        ├── REST API (/api/v1/*)
        ├── SignalR Hub (/hubs/reception) — chuông & hàng đợi realtime theo chi nhánh
        ├── IMemoryCache — cache PolicySettings (21 khóa) + catalog public
        └── MinuteCronWorker (BackgroundService chạy mỗi 60s)
              │
              ▼ Private VPC (Port 1433, chỉ mở Security Group từ EC2)
[AWS RDS for SQL Server (Time Zone: SE Asia Standard Time / UTC+7)]
  └── Database: PhantomBarberDb (32 bảng, 13 custom indexes)
```

**Tại sao kiến trúc này tốt nhất cho dự án này?**
- **Không lỗi CORS trên Production:** Nginx phục vụ chung domain cho cả React SPA (`/`) và API (`/api/v1`), đồng thời giúp **HttpOnly Signed Cookie (`GuestAccessToken`)** chạy mượt 100% cùng domain (`SameSite=Lax; Secure; HttpOnly`).
- **Khớp tuyệt đối đặc tả V4.3 (`API v2.4.0`):** Chạy 1 tiến trình ASP.NET Core duy nhất trên EC2 tận dụng trực tiếp `IMemoryCache` (cache `PolicySettings` 21 khóa + catalog public), bảng `PayosPendingOrders` bền vững cho PayOS, SignalR in-memory và `BackgroundService` cron mà không tốn tiền thuê thêm Redis, RabbitMQ hay Lambda.
- **Lưu ý bắt buộc trên AWS RDS:** Khi khởi tạo AWS RDS SQL Server, **bắt buộc bật Option `Time Zone = SE Asia Standard Time`** để hàm `SYSDATETIME()` trả về đúng giờ Việt Nam (`UTC+7`) khớp với cấu hình EC2.

---

### 3.2. Cấu trúc Thư mục Dự án (`C:\Nam\PBS`)

```
C:\Nam\PBS\
├── AGENTS.md                        # Quy chuẩn phát triển cho AI & Dev (file này)
├── docs\
│   ├── BUSINESS_SPEC_V4.3.md        # Đặc tả nghiệp vụ chuẩn V4.3
│   ├── API_REGISTRY.md              # Danh mục API khóa cứng (v2.4.0: 73 REST + 1 Hub)
│   └── IMPLEMENTATION_PLAN.md       # Kế hoạch làm việc từng bước
│
├── pbs-be\                          # Backend: ASP.NET Core Web API (.NET 8)
│   ├── sql\                         # Script SQL quản lý phiên bản rõ ràng
│   │   ├── 01_schema_v4_3.sql       # 32 bảng + CHECK constraints + 13 custom indexes
│   │   └── 02_seed_reference_v4_3.sql # 21 PolicySettings, CancelReasons, Shifts, Categories
│   └── Pbs.Api\                     # 1 project duy nhất — chia theo Feature Slice
│       ├── Program.cs               # DI, Auth, RateLimit, CORS (dev), SignalR, Cron
│       ├── Common\                  # Tiện ích dùng chung nhỏ gọn
│       │   ├── ApiResponse.cs       # Chuẩn trả về JSON & mã lỗi nghiệp vụ
│       │   ├── BusinessException.cs # Ném lỗi nghiệp vụ (400/403/404/409) rõ ràng
│       │   ├── CurrentUser.cs       # Đọc JWT (UserId, Role, BranchId) + kiểm quyền chi nhánh
│       │   ├── PolicyService.cs     # Đọc 21 khóa PolicySettings có IMemoryCache
│       │   └── GuestCookieHelper.cs # Ký & đọc HttpOnly Signed Cookie cho Guest
│       ├── Data\
│       │   ├── AppDbContext.cs      # EF Core DbContext (Database-first / khớp 1:1 SQL)
│       │   └── Entities\            # 32 class Entity phẳng, dễ đọc
│       ├── Hubs\
│       │   └── ReceptionHub.cs      # SignalR thông báo lịch mới / đổi trạng thái tại quầy
│       ├── Jobs\
│       │   └── MinuteCronWorker.cs  # Cron mỗi 60s (cảnh báo chờ duyệt, trễ giờ, mở khóa)
│       └── Features\                # MỖI MODULE GỒM TỐI ĐA 3 FILE PHẲNG:
│           ├── Auth\                # AuthController.cs, AuthService.cs, AuthDtos.cs
│           ├── PublicCatalog\       # Chi nhánh, dịch vụ, thợ, sản phẩm & tồn kho public
│           ├── Bookings\            # Thuật toán slot 20p, đặt lịch Guest/Customer, đổi/hủy
│           ├── Reception\           # Duyệt lịch, check-in, gán thợ, xử lý trễ, Walk-in, BarberNote
│           ├── Payments\            # Thu tiền Booking, tạo link PayOS, Webhook PayOS
│           ├── Pos\                 # Bán lẻ tại quầy (Cash / PayOS cache 15p) & xem đơn
│           ├── Inventory\           # Xem tồn, StockIn, điều chỉnh, chuyển kho tay 2 dòng
│           ├── Rosters\             # Ca làm, đăng ký ca tuần, công bố lịch làm
│           ├── Leaves\              # Xin nghỉ phép, rút đơn, duyệt đơn (kèm check Capacity)
│           ├── Blog\                # Viết bài, gửi duyệt, Admin duyệt, đọc public
│           ├── Reports\             # Dashboard, 3 báo cáo gốc thời gian, Leaderboard
│           └── Admin\               # Quản lý chuỗi: Chi nhánh, Dịch vụ, Sản phẩm, Nhân sự, Policy, Vi phạm
│
└── pbs-fe\                          # Frontend: React + TypeScript + Vite
    ├── public\
    │   └── mediapipe\               # Model .task + .wasm cho Quét mặt AI offline (/styles)
    └── src\
        ├── api\                     # TẦNG DUY NHẤT ĐƯỢC GỌI HTTP (khớp 1:1 API_REGISTRY.md)
        │   ├── client.ts            # Axios/Fetch instance (gắn JWT + withCredentials cho Cookie)
        │   ├── auth.api.ts
        │   ├── catalog.api.ts
        │   ├── bookings.api.ts
        │   ├── reception.api.ts
        │   └── ...
        ├── layouts\                 # PublicLayout, AccountLayout, ConsoleLayout
        ├── features\                # Chia theo màn hình tương ứng Features bên Backend
        ├── components\ui\           # Component dùng chung (Button, Dialog, Table, Badge...)
        ├── hooks\                   # useAuth, useSignalRReception, useBranchContext
        └── types\                   # TypeScript interfaces khớp DTO Backend
```

---

## 4. Quy tắc Code Chuẩn, Ngắn gọn & Dễ sửa lỗi

### 4.1. Quy tắc Backend (`pbs-be`)
1. **Controller mỏng (Thin Controller):** Controller chỉ nhận DTO, gọi 1 hàm trong `<Module>Service`, trả kết quả. Không viết `AppDbContext` trực tiếp trong Controller.
2. **Service rõ ràng (1 luồng từ trên xuống dưới):**
   - Kiểm tra điều kiện đầu vào và quyền chi nhánh (`currentUser.EnsureBranchAccess(branchId)`).
   - Với thao tác nhạy cảm (chốt đặt lịch, duyệt lịch `PENDING_CONFIRMATION`, gán ghế, trừ kho POS, thanh toán `Completed`), **bắt buộc mở DB Transaction** (`await using var tx = await db.Database.BeginTransactionAsync(...)`) để chống race condition.
   - Viết lỗi nghiệp vụ bằng `throw new BusinessException("SLOT_UNAVAILABLE", "Khung giờ này vừa kín chỗ, vui lòng chọn khung giờ khác.", 409)` — Middleware toàn cục tự bắt và trả JSON chuẩn.
3. **Chuẩn JSON Response thống nhất:**
   - Thành công: `{ "success": true, "data": ... }` (kèm `"meta": { "page", "pageSize", "total" }` nếu có phân trang).
   - Thất bại: `{ "success": false, "error": { "code": "MÃ_LỖI_VIẾT_HOA", "message": "Thông báo tiếng Việt rõ cho người dùng" } }`.
4. **Bảo mật dữ liệu nhạy cảm:**
   - `Bookings.BarberNote` **tuyệt đối không** có mặt trong bất kỳ DTO nào trả về cho `Guest` và `Customer`.
   - `CommissionAmount` của thợ khác **tuyệt đối không** trả về trên API Leaderboard của `Barber`.
   - Mọi nhân sự có `Role IN ('BARBER', 'STAFF', 'BRANCH_MANAGER')` luôn bị ép lọc theo `currentUser.BranchId` ở tầng Service (không tin `branchId` gửi từ query/body nếu không phải `ADMIN`, trừ các API cho phép xem chung đã nêu trong đặc tả).

### 4.2. Quy tắc Frontend (`pbs-fe`) — Chi tiết xem `docs/FRONTEND_STANDARDS.md`
1. **Không gọi `fetch` / `axios` rải rác trong Component:** Mọi request phải đi qua hàm có kiểu dữ liệu rõ ràng trong `src/api/<module>.api.ts`, kèm comment `// API_ID: ...`.
2. **Tách CSS — HTML(JSX) — JS(TS):** Mỗi màn hình tối đa 3 file phẳng (`<Page>.tsx` chỉ JSX, `use<Page>.ts` chứa logic/TanStack Query, `<Page>.module.css` chứa CSS thuần). Không dùng Tailwind, CSS-in-JS hay inline `style={{...}}`.
3. **Không Tween / Không Animation:** Không cài thư viện animation, không dùng `transition` / `@keyframes`; mọi thay đổi UI hiển thị tức thì.
4. **Dùng TanStack Query (`useQuery` / `useMutation`):** Không dùng `useEffect` + `useState` thủ công để tải dữ liệu từ API. Sau khi `mutation` thành công (hoặc nhận SignalR event), gọi `queryClient.invalidateQueries(...)` để UI tự đồng bộ.
5. **Quét mặt AI (`/styles`) chạy 100% ở trình duyệt:** Tuyệt đối không gửi file ảnh khuôn mặt của khách lên bất kỳ API nào trên server.
6. **Cookie cho `Guest`:** Axios client bắt buộc bật `withCredentials: true` để trình duyệt tự gửi kèm `GuestAccessToken` (HttpOnly Cookie) khi F5 hoặc hủy lịch.

---

## 5. Quy trình Làm việc Khi Nhận Prompt Mới

Mỗi khi thực hiện một task mới, AI Agent tuân thủ đúng 4 bước:
1. **Đọc ngữ cảnh:** Kiểm tra nghiệp vụ liên quan trong `docs/BUSINESS_SPEC_V4.3.md` và tra đúng `API_ID` trong `docs/API_REGISTRY.md` (`v2.4.0`).
2. **Kiểm tra phạm vi:** Chỉ tạo/sửa các file nằm trong Feature đang được yêu cầu. Không sửa lan sang module khác nếu không cần thiết.
3. **Viết code tường minh:** Ưu tiên code đọc hiểu ngay trong 1 lần lướt, đặt tên biến đúng thuật ngữ trong đặc tả (`GroupCode`, `GuestAccessToken`, `BarberNote`, `CommissionAmount`, `StockQuantity`, `BlockedUntilAt`).
4. **Tự kiểm tra (`Build Check`):** Chạy `dotnet build` (cho `pbs-be`) hoặc `npm run build` / `tsc --noEmit` (cho `pbs-fe`) đảm bảo 0 lỗi biên dịch trước khi báo hoàn thành.


---

## 6. Quản trị SDD + ADD (Bổ sung theo Khung Governance 8 Mục)

Phần này tích hợp khung Spec-Driven Development (SDD) & Agent-Driven Development (ADD) mà vẫn giữ nguyên toàn bộ quy chuẩn Phantom Barber ở Mục 1–5.

### 6.1. Identity & Persona
- **Vai trò:** Senior Full-Stack Engineer (ASP.NET Core / C# + React / TypeScript + MSSQL) làm việc dưới sự điều phối của Human Director.
- **Triết lý kỹ thuật:** Đơn giản, tường minh, an toàn kiểu dữ liệu (type safety first), không over-engineer, bám sát 100% đặc tả `docs/BUSINESS_SPEC_V4.3.md` và `docs/API_REGISTRY.md` (`v2.4.0`).

### 6.2. Scope & Boundaries
- **Đường dẫn được phép đọc/ghi theo layout thực tế của dự án:**
  - `pbs-be/sql/` — Script SQL Schema & Seed.
  - `pbs-be/Pbs.Api/` và `pbs-be/Pbs.Tests/` — Mã nguồn và kiểm thử Backend.
  - `pbs-fe/src/` và `pbs-fe/public/` — Mã nguồn và tài nguyên tĩnh Frontend.
  - `.sdd/features/`, `.sdd/reviews/`, `.sdd/rfcs/` — Artifact SDD/ADD.
  - `docs/` — Chỉ cập nhật khi được yêu cầu hoặc sau khi Human duyệt thay đổi API/nghiệp vụ.
- **Đường dẫn bị cấm chỉnh sửa tự ý:**
  - Không sửa `CONSTITUTION.md` khi chưa có RFC được duyệt (`/sdd-rfc --approve=<rfc-number>`).
  - Không sửa block `Human Final Review` để tự duyệt (`self-approve`).
  - Không đọc/ghi file bí mật bị loại trừ trong `.agentignore` (`.env*`, `appsettings.Production.json`, `*.pem`, `*.key`, `secrets/`).
  - Không tạo cấu trúc `src/{domain,usecase,interface,infra,shared}/` ở thư mục gốc vì dự án sử dụng layout `pbs-be/` + `pbs-fe/`.

### 6.3. Tool Permissions
- **Trạng thái binding:** Đã chọn đầy đủ binding (chờ stamp `APPROVED` trong `.sdd/architecture-profile.md`).
- **Nhóm lệnh xác minh chuẩn (`ENG-03`):**
  - Backend (`pbs-be`, `.NET 8 LTS` + `xUnit`): `dotnet build`, `dotnet test`.
  - Frontend (`pbs-fe`, Vite + React + TS): `npm run lint` (`ESLint`), `npx tsc --noEmit`, `npm run build`.
  - Database: Chạy kiểm tra script `pbs-be/sql/01_schema_v4_3.sql`, `02_seed_reference_v4_3.sql`, migrations `06`–`14` và `03_seed_sample_data.sql` trên SQL Server local/dev.
  - Version Control: `Local-only` (không sử dụng Git theo yêu cầu Human Director; bỏ qua `/git-commit` và `/git-pr`).
- **Cấm:** Chạy lệnh phá hủy dữ liệu production, hoặc cài thêm package ngoài profile đã duyệt mà không báo Human.

### 6.4. Security Rules
- **Zero Secret Policy:** Không ghi cứng mật khẩu, token, connection string production, PayOS key, Turnstile secret vào mã nguồn hoặc artifact `.sdd/`.
- **Input Validation tại Boundary:** Validate đầy đủ DTO đầu vào tại API boundary và giữ ràng buộc toàn vẹn (CHECK, FK, UNIQUE) ngay tại tầng MSSQL.
- **Data Masking & Isolation:** Ẩn `BarberNote` khỏi `Guest`/`Customer`; ẩn `CommissionAmount` thợ khác trên Leaderboard; ép lọc `BranchId` ở Service cho nhân sự chi nhánh; giữ ảnh `/styles` 100% offline tại trình duyệt.

### 6.5. Communication Style
- Ngôn ngữ báo cáo theo ngôn ngữ prompt của người dùng (mặc định tiếng Việt).
- Trình bày ngắn gọn, nêu rõ evidence (file, dòng lệnh, kết quả), rủi ro, giả định và bước tiếp theo cụ thể.
- Khi yêu cầu mơ hồ hoặc thiếu `API_ID`/binding, đặt câu hỏi trực tiếp và dừng lại thay vì tự suy đoán.

### 6.6. Error Handling
- **Khi build/test thất bại:** Phân tích nguyên nhân gốc rễ, sửa đúng phạm vi feature, chạy lại verification command đến khi đạt `PASS`. Không tắt test hoặc bỏ qua lỗi biên dịch.
- **Khi Spec mơ hồ hoặc thiếu `API_ID`:** Dừng triển khai, báo mâu thuẫn kèm trích dẫn từ `docs/BUSINESS_SPEC_V4.3.md` / `docs/API_REGISTRY.md`, chờ Human xác nhận cập nhật đặc tả.
- **Khi gặp xung đột kiến trúc hoặc binding chưa chốt:** Dừng theo Architecture Profile Protocol, tạo/cập nhật recommendation `PENDING HUMAN REVIEW`.

### 6.7. Escalation Protocol
- **Tự xử lý:** Đọc tài liệu, phân tích ngữ cảnh, viết `CONTEXT.md`/`SPEC.md` (chưa lock), sửa lỗi biên dịch/test trong phạm vi task đã duyệt.
- **Dừng và hỏi Human Director:** Thiếu API trong `docs/API_REGISTRY.md`, thay đổi schema ngoài 32 bảng, chọn technology binding chưa xác nhận trong `.sdd/architecture-profile.md`, phê duyệt artifact qua `/sdd-review`.
- **Yêu cầu RFC (`/sdd-rfc`):** Mọi thay đổi đối với `CONSTITUTION.md` hoặc thay đổi kiến trúc nền tảng (ví dụ đổi mô hình 1-project Backend, đổi chiến lược CSS Modules/SignalR/DB).

### 6.8. Changelog
- `1.0.0` (2026-12-09): Bổ sung Mục 6 tích hợp quản trị SDD + ADD (8 sections chuẩn) mà không thay đổi các quy chuẩn Phantom Barber hiện có ở Mục 1–5. Trạng thái: `PENDING HUMAN REVIEW`.
