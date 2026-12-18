# Phantom Barber — Tài liệu ôn tập code và luồng chạy

> Viết theo **mã nguồn** ngày 2026-12-16 (không theo đặc tả). Mục "Điểm yếu" rút ra từ **đọc code**, chưa được dựng lại bằng chạy thử.

## 0. Trả lời trong 1 phút: "Dự án này là gì?"

Hệ thống quản lý chuỗi tiệm cắt tóc: khách đặt lịch online, lễ tân điều phối quầy theo thời gian thực, thu tiền (tiền mặt / PayOS), bán lẻ, kho, phân ca - nghỉ phép, blog, báo cáo.

| Phần | Công nghệ |
|---|---|
| Backend `pbs-be/Pbs.Api` | ASP.NET Core Web API .NET 8, EF Core, SQL Server |
| Frontend `pbs-fe` | React 19, TypeScript, Vite, TanStack Query, Axios, CSS Modules |
| Realtime | SignalR, 1 hub `/hubs/reception` |
| CSDL | 32 bảng, `pbs-be/sql/01_schema_v4_3.sql` |

**5 vai trò:** `CUSTOMER`, `BARBER` (thợ), `STAFF` (lễ tân), `BRANCH_MANAGER` (quản lý chi nhánh), `ADMIN`. Ngoài ra có khách vãng lai (Guest) không đăng nhập.

## 1. Chạy dự án để demo

```powershell
# 1. Dựng database (cần sqlcmd; instance mặc định .\P1MAN)
cd pbs-be\sql; .\run_init.ps1

# 2. Backend — PHẢI chỉ định cổng 5000
dotnet run --project pbs-be\Pbs.Api --urls http://localhost:5000

# 3. Frontend
cd pbs-fe; npm install; npm run dev     # http://localhost:5173
```

**Bẫy cổng:** `launchSettings.json` để backend ở **5217**, nhưng `vite.config.ts` proxy sang **5000**. Chạy `dotnet run` không có `--urls` (hoặc bấm Run trong Visual Studio) thì frontend báo "Không thể kết nối máy chủ".

**Tài khoản mẫu** (mật khẩu `Admin@123`):

| Vai trò | SĐT |
|---|---|
| ADMIN | 0900000001 |
| BRANCH_MANAGER (chi nhánh 1) | 0900000011 |
| STAFF (chi nhánh 1) | 0900000021 |
| BARBER (chi nhánh 1) | 0900000101 |
| CUSTOMER | 0900001001 |

Ở môi trường Development: mã OTP được trả thẳng trong response và ghi ra log; Turnstile được bỏ qua nếu không có secret; PayOS trả mã QR giả nếu chưa cấu hình.

## 2. Kiến trúc

### 2.1 Backend: Modular Monolith theo Feature Slice

```
Pbs.Api/
  Program.cs      đăng ký DI và thứ tự middleware
  Common/         ApiResponse, BusinessException, CurrentUser, PolicyService, GuestCookieHelper
  Data/           AppDbContext + Entities/PbsEntities.cs
  Features/<X>/   <X>Controller + <X>Service + <X>Dtos
  Hubs/           ReceptionHub
  Jobs/           MinuteCronWorker (chạy mỗi 60 giây)
```

Quy tắc: **Controller → Service → AppDbContext**. Controller chỉ nhận request, gọi service, bọc kết quả. Không dùng Repository, MediatR, AutoMapper.

*Vì sao?* `DbContext` của EF Core đã đóng vai Repository + Unit of Work; thêm tầng nữa chỉ tăng code cho dự án cỡ này.

### 2.2 Frontend: 4 tầng

```
<Page>.tsx  →  use<Page>.ts  →  src/api/*.api.ts  →  api/client.ts
 giao diện      state + logic     hàm gọi API          axios + token
```

Component không gọi `axios`/`fetch` trực tiếp. Không phải trang nào cũng có file hook riêng; một số trang nhỏ viết logic ngay trong `.tsx`.

- `router.tsx`: toàn bộ đường dẫn. `RequireRole` chặn theo vai trò.
- `layouts/Layouts.tsx`: 3 layout; menu console khai báo trong `CONSOLE_MENU` theo vai trò.
- **Server state** dùng TanStack Query (`useQuery` đọc, `useMutation` ghi, `invalidateQueries` làm mới). State của form dùng `useState`. Không có Redux.

### 2.3 Đường đi của một request (câu hỏi rất hay gặp)

Ví dụ khách bấm "Đặt lịch":

1. `BookingPage.tsx` gọi `submitBooking()` trong `useBookingPage.ts`.
2. `createBooking()` trong `api/bookings.api.ts` gửi `POST /api/v1/bookings` kèm header `X-Device-Fingerprint`.
3. `client.ts` tự gắn `Authorization: Bearer <token>`; Vite proxy chuyển sang cổng 5000.
4. Backend chạy middleware theo thứ tự: ForwardedHeaders → **GlobalExceptionMiddleware** → nén → CORS (dev) → file tĩnh `/uploads` → rate limiter → xác thực → phân quyền → controller.
5. `BookingsController.CreateBooking` → `BookingService.CreateBookingAsync`.
6. Service kiểm tra, ghi DB trong transaction, commit, rồi bắn SignalR.
7. Trả `{ success, data, error, meta }`.

**Xử lý lỗi:** service `throw new BusinessException("MÃ_LỖI", "thông báo", status)`; middleware bắt và đổi thành JSON. Lỗi ngoài dự kiến trả 500 chung, chi tiết chỉ nằm trong log. Frontend hiển thị bằng `getErrorMessage()`.

## 3. Xác thực và phân quyền

File: `Features/Auth/AuthService.cs`, `Common/CurrentUser.cs`, `pbs-fe/src/api/client.ts`.

- **Đăng ký:** gửi OTP → đăng ký. Nếu SĐT đã có hồ sơ khách vãng lai thì **gộp** vào tài khoản mới (giữ lịch sử).
- **Đăng nhập:** `POST /auth/token` với `grantType=PASSWORD`. Mật khẩu băm **BCrypt** (cost 11). Sai 5 lần thì khóa 5 phút.
- **Access token:** JWT, 30 phút, chứa userId, role, name, `branchId`.
- **Refresh token:** chuỗi ngẫu nhiên, 7 ngày, DB chỉ lưu **SHA-256**. Mỗi lần refresh thì thu hồi cái cũ, cấp cái mới (rotation).
- **Tự refresh:** interceptor gặp 401 thì gọi refresh rồi gửi lại request. `refreshPromise` dùng chung để nhiều request lỗi cùng lúc chỉ refresh **một lần**.
- **OTP:** hiệu lực 5 phút, chờ 60 giây giữa 2 lần, tối đa 5 mã/ngày theo SĐT và theo IP.
- **Phân quyền 2 lớp:** `[Authorize(Roles=...)]` ở controller, và kiểm tra **chi nhánh / chủ sở hữu** trong service. Ẩn menu ở frontend chỉ là giao diện, không phải bảo mật.
- **Guest:** không có JWT; nhận cookie `pbs_guest_token` (HttpOnly, mã hóa bằng Data Protection, 14 ngày).

## 4. Luồng đặt lịch (phần quan trọng nhất)

File: `Features/Bookings/BookingService.cs`, `SlotCalculator.cs`.

### 4.1 Lấy khung giờ (`GetSlotsAsync`)

`LoadDayContextAsync` gom: thợ đang làm, kỹ năng, ca làm, lịch đã khóa, chính sách. `SlotCalculator.ComputeSlots` (hàm thuần, không đụng DB) duyệt từng mốc **20 phút** và gán lý do nếu không đặt được: `LEAD_TIME`, `BARBER_UNAVAILABLE`, `BARBER_INELIGIBLE`, `CAPACITY_FULL`, `NO_ELIGIBLE_BARBER`.

Bốn quy tắc phải nhớ:

1. **Mỗi lịch chỉ khóa đúng 1 mốc 20 phút**, dù dịch vụ dài 120 phút. Đây là chủ ý: thợ có thể cắt khách khác trong lúc khách nhuộm chờ thuốc.
2. **Chỉ `CONFIRMED`, `CHECKED_IN`, `IN_PROGRESS` mới chiếm chỗ.** `PENDING_CONFIRMATION` không chiếm.
3. **Chọn đích danh thợ:** mốc phải rơi vào bước 40 phút tính từ đầu ca (chống phân mảnh), trừ khi lấp vừa khít khoảng trống 20 phút.
4. **Đặt nhóm (tối đa 3 ghế) không chọn thợ:** `HasDistinctMatching` dùng **quay lui (backtracking)** để mỗi ghế có một thợ khác nhau đủ kỹ năng.

Lưu ý: nếu ngày đó chi nhánh **chưa có lịch phân ca nào** thì coi mọi thợ làm mọi ca; chỉ cần có 1 dòng phân ca thì thợ không được phân sẽ không có ca.

### 4.2 Tạo lịch (`CreateBookingAsync`)

1. Xác định loại người đặt → nguồn `ONLINE_CUSTOMER`, `ONLINE_GUEST`, hoặc `PHONE` (lễ tân đặt hộ).
2. Guest: kiểm honeypot, giới hạn 3 lần/15 phút và 5 lần/ngày (theo IP và thiết bị), Turnstile. Làm **trước** transaction để không giữ khóa DB khi gọi mạng.
3. Mở transaction; kiểm ngày (tối đa 14 ngày), ngày nghỉ chi nhánh, dịch vụ, thợ.
4. Tìm hoặc tạo `Customer`; chặn khách trùng giờ với chính mình.
5. **Kiểm tra lại slot** (vì có thể vừa bị người khác đặt).
6. Dị ứng + dịch vụ hóa chất → bắt buộc xác nhận cảnh báo.
7. Đồ Lounge đặt trước: kiểm tồn kho, giới hạn, đủ 18 tuổi. **Chưa trừ kho.**
8. Trạng thái đầu: `CONFIRMED` nếu lễ tân đặt, hoặc khách đã từng hoàn thành ≥1 lịch và không vi phạm; còn lại `PENDING_CONFIRMATION`.
9. Lưu `Bookings`, `BookingServices` (**snapshot** tên, giá, thời lượng), commit, bắn SignalR.

*Vì sao snapshot?* Đổi giá dịch vụ sau này không làm sai hóa đơn cũ.

### 4.3 Hủy / dời / tra cứu

- Hủy: chỉ khi `PENDING_CONFIRMATION` hoặc `CONFIRMED`. Hủy lịch đã xác nhận dưới 120 phút → ghi vi phạm `LateCancel`.
- Dời: chỉ khách đăng nhập, trước ≥120 phút, tối đa 2 lần.
- Tra cứu (Guest): SĐT + mã lịch → cấp lại cookie.

## 5. Luồng tại quầy

File: `Features/Reception/ReceptionService.cs` (ghi), `ReceptionQueryService.cs` (đọc).

### 5.1 Máy trạng thái của lịch hẹn (nên vẽ được)

```
PENDING_CONFIRMATION ──CONFIRM──► CONFIRMED ──CHECK_IN──► CHECKED_IN ──START──► IN_PROGRESS ──thu tiền──► COMPLETED
        │ REJECT/hủy                  │ NO_SHOW ──► NO_SHOW
        └──────────► CANCELLED ◄──────┘ (CANCEL_BY_SHOP: từ CONFIRMED, CHECKED_IN, IN_PROGRESS)
```

Khách walk-in (`CreateWalkInAsync`) vào thẳng `CHECKED_IN` hoặc `IN_PROGRESS`.

Mọi thao tác đi qua một API `PATCH /console/bookings/{id}` với trường `action` (một `switch` lớn). Mỗi nhánh kiểm: vai trò → trạng thái hiện tại → dữ liệu.

| Action | Ai | Điều kiện đáng nhớ |
|---|---|---|
| CONFIRM / REJECT | STAFF, ADMIN | đang chờ duyệt; kiểm thợ còn rảnh |
| CHECK_IN | STAFF | đúng ngày; sớm hơn 60 phút thì phải có thợ rảnh |
| START | STAFF | đã check-in, bắt buộc có thợ |
| UPDATE_SERVICES | STAFF | tính lại tổng tiền, kiểm kỹ năng thợ |
| NO_SHOW | STAFF, ADMIN | ghi vi phạm, gợi ý khách đang chờ để thế chỗ |
| UPDATE_NOTE | BARBER | thợ đứng tên; đang cắt hoặc ≤24h sau khi xong |

Ràng buộc ở DB: `IN_PROGRESS`/`COMPLETED` bắt buộc có `BarberId` (CHECK constraint).

### 5.2 Realtime (SignalR)

1. `useSignalRReception` kết nối hub, gửi JWT qua query `access_token` (WebSocket không gắn được header).
2. `ReceptionHub.OnConnectedAsync` cho vào group `user:{id}` và `branch:{id}`. Admin gọi `JoinBranch`.
3. Sau khi ghi DB, service gọi `IReceptionNotifier`.
4. Client nhận sự kiện rồi **`invalidateQueries` để tải lại qua REST**. SignalR chỉ báo "có thay đổi", không chở dữ liệu chính.

Sự kiện: `PendingBookingCreated` (kèm tiếng chuông), `ReceptionBoardChanged`, `BarberAssigned`, `ReceptionAlert`.

### 5.3 Cron mỗi phút (`MinuteCronWorker`)

Mở khóa khách hết hạn chặn; cảnh báo lịch chờ duyệt quá 30 phút; cảnh báo khách trễ (10 phút với guest, 15 với khách đăng nhập). **Không tự hủy lịch**, con người quyết định. `BackgroundService` là singleton nên phải tự `CreateScope()` để lấy `DbContext`.

## 6. Thanh toán, POS, kho

File: `Features/Payments/PaymentService.cs`, `PayosHelper.cs`.

`POST /payments` rẽ 4 nhánh: `BOOKING|POS` × `CASH|PAYOS`.

**Tiền mặt cho lịch hẹn:** mở transaction → `UPDLOCK` dòng booking → chỉ thu khi `IN_PROGRESS` → kiểm giảm giá → `COMPLETED`, tính hoa hồng `floor(FinalAmount × 10%)`, tăng `CompletedBookingCount` → ghi `Payments` → nếu có đồ Lounge thì **trừ kho**, ghi `InventoryTransactions`, thêm 1 dòng `Payments` loại POS.

**PayOS:**
1. Gọi PayOS tạo QR (ngoài transaction, timeout 15s).
2. Lưu đơn chờ vào bảng `PayosPendingOrders`. Chưa đổi gì ở booking.
3. PayOS gọi **webhook** → kiểm chữ ký **HMAC-SHA256** → chống xử lý trùng (đã có `PayosOrderCode` trong `Payments`) → đối chiếu số tiền → hoàn tất như tiền mặt.
4. Frontend hỏi trạng thái qua `GET /payments?payosOrderCode=`.

*Vì sao lưu đơn chờ trong DB mà không trong cache?* Cache mất khi API khởi động lại → khách trả tiền mà không tìm thấy đơn.

**Giảm giá:** STAFF tối đa `min(30%, 100.000đ)`; BRANCH_MANAGER không bị trần; luôn phải có lý do.

**Chống tranh chấp:** khóa tồn kho theo thứ tự `ProductId` tăng dần để tránh **deadlock**.

**Ràng buộc "exclusive arc":** mỗi dòng `Payments` gắn hoặc `BookingId` hoặc `OrderId`, không cả hai.

## 7. Các module còn lại (biết vòng đời là đủ)

| Module | Vòng đời / ý chính |
|---|---|
| Phân ca (`Rosters`) | Quản lý mở tuần `OPEN` → nhân sự đăng ký → chốt `PUBLISHED` (kiểm trùng giờ, nghỉ giữa 2 ca ≥60 phút, đủ số ca tối thiểu) → sinh `WorkSchedules` |
| Đổi ca | `PENDING_PEER` → `PENDING_MANAGER` → `APPROVED` / `REJECTED` / `CANCELLED` |
| Nghỉ phép (`Leaves`) | `PENDING` → `APPROVED` (xóa ca trong khoảng nghỉ) / `REJECTED` / `WITHDRAWN` |
| Điểm danh | Quản lý điểm danh nhân sự cho ca hôm nay; quản lý tự chấm công; Admin chỉ xem |
| Blog | `DRAFT` → `PENDING` → Admin duyệt `PUBLISHED` / `REJECTED` |
| Kho (`Inventory`) | Tồn theo chi nhánh; mọi biến động có bút toán (nhập, hỏng, dùng nội bộ, điều chuyển...) |
| Danh mục công khai | Đọc nhiều nên cache bằng `IMemoryCache` |
| Chính sách | Bảng `PolicySettings`, đọc qua `PolicyService`, cache 10 phút, sửa thì `Evict()` |
| Upload ảnh | Tối đa 5MB, kiểm đuôi file **và** nội dung file |
| `/styles` | Nhận diện khuôn mặt bằng MediaPipe **chạy trong trình duyệt**, ảnh không gửi lên server |

## 8. Điểm yếu trong code (biết trước để không bị bất ngờ)

Khi bị hỏi, nói thẳng: hiện trạng → hậu quả → cách sửa.

| # | Hiện trạng | Hậu quả | Hướng sửa |
|---|---|---|---|
| 1 | Tạo lịch dùng transaction mặc định, không khóa dòng, DB không có unique (thợ, giờ) | Hai request cùng lúc có thể cùng đặt một thợ một giờ | Isolation `Serializable`, `sp_getapplock`, hoặc unique index có lọc |
| 2 | Rate limiter `AddFixedWindowLimiter` không chia theo IP | Hạn mức là **chung cho mọi người**; một người spam làm người khác bị 429 | Dùng partitioned limiter theo IP |
| 3 | Token lưu `localStorage` | Bị XSS là mất token | Refresh token trong cookie HttpOnly |
| 4 | Admin không `JoinBranch` lại sau khi SignalR tự kết nối lại | Admin mất cập nhật realtime đến khi tải lại trang | Gọi lại trong `onreconnected` |
| 5 | ~~Admin đặt `BlockedUntilAt` nhưng luồng đặt lịch không kiểm~~ **Đã sửa 2026-12-17:** `BOOK-02` chặn khách bị Admin khóa (cả Guest cùng SĐT); tổng đài & Walk-in vẫn được | — | Hệ thống vẫn không tự khóa: chỉ Admin bấm Khóa |
| 6 | ~~Khóa chính sách không được đọc~~ — **đã sửa 2026-12-17**: gỡ 5 khóa (`GUEST_MAX_DURATION_MINUTES` + 4 khóa trần lịch mở / hủy 30 ngày), còn 21 khóa đều có code dùng | — | — |
| 7 | Backend rộng quyền hơn UI (vd quản lý "chỉ xem" quầy nhưng API thu tiền vẫn cho) | Gọi API trực tiếp vẫn làm được | Siết `[Authorize]` |
| 8 | Cache và bộ đếm nằm trong RAM | Khởi động lại là mất; không chạy được nhiều server | Redis |
| 9 | Dùng `DateTime.Now` khắp nơi | Server không đặt UTC+7 thì sai giờ | `TimeProvider` + múi giờ cố định |
| 10 | Khóa JWT nằm trong `appsettings.json` | Lộ mã nguồn là giả mạo được token | Biến môi trường / secret manager |
| 11 | Frontend chưa có test; còn cảnh báo ESLint `exhaustive-deps` | Khó phát hiện lỗi hồi quy | Thêm Vitest |
| 12 | Widget Turnstile chỉ hiện khi có `VITE_TURNSTILE_SITE_KEY` | Thiếu cấu hình thì production chặn đặt lịch guest | Cấu hình cả 2 key |

## 9. Câu hỏi hay bị hỏi

**Vì sao chọn Monolith, không Microservices?** Một nhóm nhỏ, một database, một server; microservices thêm chi phí vận hành và giao dịch phân tán mà không có lợi ích tương ứng.

**DI dùng lifetime nào?** Service và `DbContext` là `Scoped` (mỗi request một bản). `GuestCookieHelper`, notifier là `Singleton`. Cron là `HostedService`.

**Vì sao `AsNoTracking()`?** Truy vấn chỉ đọc thì không cần EF theo dõi thay đổi, nhanh và ít tốn RAM hơn.

**`async/await` và `CancellationToken` để làm gì?** Không giữ thread khi chờ I/O; client hủy request thì dừng truy vấn.

**Chống SQL injection?** EF Core tham số hóa LINQ; SQL tay dùng `ExecuteSqlInterpolatedAsync`, biến cũng thành tham số.

**`db.Database.IsRelational()` là gì?** Test dùng EF InMemory không hỗ trợ transaction/khóa, nên bỏ qua khi test.

**Comment `// API_ID` và `// @ears`?** `API_ID` nối code với `docs/API_REGISTRY.md`; `@ears` nối với yêu cầu trong `.sdd/features/`.

**Test ở đâu?** `pbs-be/Pbs.Tests`, chia theo giai đoạn. Test tranh chấp trên SQL Server thật bị bỏ qua nếu không đặt biến `PBS_TEST_SQL`. Chạy: `dotnet test pbs-be\Pbs.Tests`.

**Deploy?** `deploy/`: Nginx phục vụ frontend và proxy tới Kestrel `127.0.0.1:5000`, systemd chạy API; dự kiến EC2 + RDS + Cloudflare.

## 10. Cách tự ôn

1. Đọc theo thứ tự: `Program.cs` → `client.ts` + `router.tsx` → `BookingsController` → `BookingService.CreateBookingAsync` → `SlotCalculator` → `ReceptionService.PatchBookingAsync` → `PaymentService`.
2. Đặt breakpoint ở `CreateBookingAsync` và đặt thử một lịch.
3. Demo trọn vòng bằng 2 trình duyệt: guest đặt → lễ tân nghe chuông, duyệt → check-in → bắt đầu → thu tiền → xem báo cáo.
4. Tự vẽ lại máy trạng thái (mục 5.1) và đường đi request (mục 2.3) không nhìn tài liệu.
5. Nếu được giao phần riêng, xem `docs/team-roadmap/` và đọc kỹ thêm đúng service của phần đó (tài liệu này mới lướt các module ở mục 7).
