# API_REGISTRY.md — Danh mục API Khóa Cứng Tối Thiểu (Phantom Barber V4.3 — API v2.1)

> **Phiên bản:** `v2.4.0` (2026-12-17: thêm **`REC-08`, `ADM-19`, `ADM-20`** — Staff/BM báo cáo khách vi phạm, Admin duyệt/từ chối — nên có **`73` REST Endpoints**; bảng mới `CustomerReports`, loại vi phạm `STAFF_REPORT`; khóa chính sách còn 21. Trước đó `v2.3.0` (2026-12-15: **bỏ `BOOK-06`** — khóa tạm slot — nên còn **`70` REST Endpoints**; bỏ tham số `excludeHoldToken` ở `BOOK-01` và `holdToken` ở `BOOK-02`; khóa chính sách còn 26. Trước đó `v2.2.0`: đồng bộ theo mã nguồn 2026-12-15: thêm `HR-09`, `HR-10`, `HR-11` — điểm danh; `BOOK-02` cho `STAFF` đặt hộ qua tổng đài; trước đó `v2.1.0` nâng cấp từ `v2.0.0` cho đặc tả **V4.3**: **`71` REST Endpoints + `1` SignalR Hub**, giữ nguyên 10 module + 4 chuẩn hiệu năng & bảo vệ tải; chỉ thêm 4 endpoint `BOOK-06`, `REC-07`, `HR-07`, `HR-08` và mở rộng payload/action trên các endpoint sẵn có).
> **QUY TẮC BẮT BUỘC CHO AI AGENT & LẬP TRÌNH VIÊN:**
> 1. Tài liệu này là **danh sách trắng (Whitelist) duy nhất** cho toàn bộ API của dự án Phantom Barber (`pbs-be` & `pbs-fe`).
> 2. **TUYỆT ĐỐI KHÔNG tự sinh thêm endpoint, đổi đường dẫn URL hoặc đổi HTTP Method** khi nhận prompt làm tính năng.
> 3. Trên Backend (`pbs-be`), mỗi Controller Action bắt buộc ghi comment `// API_ID: <Mã>` ngay trên hàm.
> 4. Trên Frontend (`pbs-fe`), mỗi hàm trong `src/api/*.api.ts` bắt buộc ghi comment `// API_ID: <Mã>` ngay trên hàm.
> 5. Nếu phát hiện thiếu API cho một trường hợp đặc biệt: **dừng lại báo người dùng**, cập nhật file này trước rồi mới viết code.

---

## Quy ước Chung & Chuẩn Hiệu năng Bắt buộc (API v2.1)

- **Base URL:** `/api/v1` (trên Production đi chung domain qua Nginx Reverse Proxy).
- **Xác thực:**
  - `Public`: Không cần JWT (`[AllowAnonymous]`).
  - `GuestCookie`: Đọc/ghi HttpOnly Signed Cookie `pbs_guest_token` (`SameSite=Lax; HttpOnly; Secure`).
  - `Auth`: Yêu cầu Bearer JWT hợp lệ (mọi vai trò đã đăng nhập).
  - Vai trò cụ thể: `CUSTOMER`, `BARBER`, `STAFF`, `BRANCH_MANAGER` (viết tắt `BM`), `ADMIN`.
- **Phạm vi dữ liệu chi nhánh:** Với `BARBER`, `STAFF`, `BM`, Backend **luôn lấy `BranchId` từ JWT token** của người đăng nhập (bỏ qua hoặc chặn nếu gửi `branchId` của cơ sở khác, trừ các API xem chung toàn chuỗi được ghi chú rõ).
- **4 Ràng buộc Hiệu năng & Resilience bắt buộc toàn hệ thống:**
  1. **Rate Limiting (`AddRateLimiter` + Nginx `limit_req`):** Bắt buộc áp dụng cho `BOOK-01` (`/bookings/slots`), `BOOK-02` (Guest), `BOOK-04` (`/bookings/lookup`), `AUTH-01`, `AUTH-03` và các endpoint `Public` (trả HTTP `429 RATE_LIMITED`).
  2. **Response Compression (Gzip/Brotli):** Bật nén JSON ở ASP.NET Core / Nginx cho mọi phản hồi `/api/v1/*`.
  3. **Public Catalog Caching:** `CAT-01..02` và `CAT-05..06` dùng `IMemoryCache` + HTTP `Cache-Control`, tự động evict cache khi Admin cập nhật qua `ADM-*` hoặc duyệt bài qua `CNT-03`.
  4. **HttpClient Hard Timeout (`15s`):** Mọi lời gọi HTTP ra ngoài (PayOS, Cloudflare Turnstile) dùng named `HttpClient` có timeout tối đa `15s` và **tuyệt đối không mở DB Transaction** trong khi chờ HTTP ngoài.

---

## 1. Module Auth — Xác thực & Tài khoản (`Features/Auth`) — 7 Endpoints

| API_ID | Method | Endpoint | Quyền | Mục đích & Ràng buộc nghiệp vụ chính |
|---|---|---|---|---|
| `AUTH-01` | `POST` | `/api/v1/auth/otp` | `Public` | Gửi OTP (`purpose: "REGISTER" \| "RESET_PASSWORD"`). Kèm Turnstile CAPTCHA; cooldown 60s, tối đa 5 OTP/ngày/SĐT & IP. |
| `AUTH-02` | `POST` | `/api/v1/auth/register` | `Public` | Đăng ký tài khoản `CUSTOMER` (xác thực OTP). **Tự động gộp bản ghi `Customers (UserId = NULL -> NewUserId)`** nếu SĐT từng đặt `Guest`/`Walk-in` trong DB Transaction. |
| `AUTH-03` | `POST` | `/api/v1/auth/token` | `Public` | Cấp `accessToken` + `refreshToken` theo `grantType`: `"PASSWORD"` (đăng nhập SĐT/Email + mật khẩu, sai 5 lần khóa 5p) hoặc `"REFRESH"` (rotation `refreshToken` cũ trong `AuthTokens` bằng DB Transaction). |
| `AUTH-04` | `DELETE` | `/api/v1/auth/token` | `Auth` | Đăng xuất: thu hồi `refreshToken` hiện tại của người dùng trong `AuthTokens`. |
| `AUTH-05` | `POST` | `/api/v1/auth/password-reset` | `Public` | Đặt lại mật khẩu mới bằng mã OTP hợp lệ (`OTP_RESET`) và thu hồi toàn bộ `REFRESH` token đang hoạt động của user. |
| `AUTH-06` | `GET` | `/api/v1/auth/me` | `Auth` | Lấy hồ sơ người dùng hiện tại (nếu là `CUSTOMER`: kèm số vi phạm chưa miễn trong 90 ngày, `BlockedUntilAt`, cờ `isRegularCustomer`, **`allergyTags`, `allergyNote`** phục vụ Fast-Track `/book` §3.9 & §3.14). |
| `AUTH-07` | `PATCH` | `/api/v1/auth/me` | `Auth` | Cập nhật họ tên, ảnh đại diện, **khai báo dị ứng (`allergyTags`, `allergyNote` lưu trên `Customers`)** hoặc đổi mật khẩu (`currentPassword` + `newPassword`) của chính mình. |

---

## 2. Module PublicCatalog — Dữ liệu Công khai Toàn chuỗi (`Features/PublicCatalog`) — 6 Endpoints

| API_ID | Method | Endpoint | Quyền | Mục đích & Ràng buộc nghiệp vụ chính |
|---|---|---|---|---|
| `CAT-01` | `GET` | `/api/v1/public/bootstrap` | `Public` | Trả gộp dữ liệu khởi tạo cho `/`, `/book`, `/styles`, `/lookup`: tham số đặt lịch (`PolicySettings` — 21 khóa), danh sách chi nhánh đang hoạt động (`IsActive = 1`) + lịch nghỉ `BranchClosures` 14 ngày tới, danh mục + dịch vụ đang mở (bội số 20p, kèm **`hasChemical`**) và danh sách `CancelReasons`. Cache `IMemoryCache` + `Cache-Control`. |
| `CAT-02` | `GET` | `/api/v1/public/branches/{branchId}/barbers` | `Public` | Danh sách thợ đang làm việc (`IsWorking = 1`) tại chi nhánh + bậc thợ (`JUNIOR`/`SENIOR`/`MASTER`) + danh sách `serviceIds` thợ đảm nhận. Cache `IMemoryCache`. |
| `CAT-03` | `GET` | `/api/v1/public/products` | `Public` | Trang `/shop` & menu Lounge trên `/book`: danh sách sản phẩm trưng bày (phân trang, lọc `categoryId`, `branchId`, `q`, **`preorderable=true`** cho Cocktail 18+/Đồ uống/Bánh còn tồn `StockQuantity > 0`) kèm `requiresAge18`, `isPreorderable` và `StockQuantity` theo chi nhánh. |
| `CAT-04` | `GET` | `/api/v1/public/products/{productId}` | `Public` | Chi tiết 1 sản phẩm kèm bảng tồn kho thực tế ở từng chi nhánh đang hoạt động. |
| `CAT-05` | `GET` | `/api/v1/public/posts` | `Public` | Danh sách bài viết Blog `PUBLISHED` (phân trang). Cache `IMemoryCache`. |
| `CAT-06` | `GET` | `/api/v1/public/posts/{slug}` | `Public` | Chi tiết 1 bài viết Blog `PUBLISHED` theo `slug`. Cache `IMemoryCache`. |

---

## 3. Module Bookings — Đặt lịch Online, Lưới Slot 20p & Tự Phục vụ (`Features/Bookings`) — 6 Endpoints

| API_ID | Method | Endpoint | Quyền | Mục đích & Ràng buộc nghiệp vụ chính |
|---|---|---|---|---|
| `BOOK-01` | `POST` | `/api/v1/bookings/slots` | `Public` / `Auth` | Tính lưới khung giờ `:00`, `:20`, `:40` theo thuật toán **Pre-slotting chống phân mảnh (`MIN_SLOT_GAP_MINUTES = 40`) cho ghế chọn đích danh thợ**; với ghế **`barberId = null` ("Để tiệm sắp xếp") mở mọi khung giờ còn cắt được** (không áp Pre-slotting) cho nhóm `1–3` ghế (`branchId`, `date`, `seats[{ serviceIds, barberId }]`); chỉ trừ các lịch đã tạo, **không còn khóa tạm slot**. Bắt buộc query DB 1 lần theo ngày rồi tính trên RAM; áp Rate Limit chặt. Cả `Guest` và `Customer` đều được chọn mọi dịch vụ và thợ (gồm `MASTER`). |
| `BOOK-02` | `POST` | `/api/v1/bookings` | `Public` + `GuestCookie`, `CUSTOMER`, hoặc `STAFF` *(đặt hộ khách gọi tổng đài: nguồn `PHONE`, vào thẳng `CONFIRMED`, ép `BranchId` về chi nhánh của Staff, bỏ Turnstile/rate-limit, không ghi cookie Guest — xem Spec §3.15)*. Khách đang bị `Admin` khóa (`BlockedUntilAt > now`, tìm theo tài khoản hoặc SĐT) tự đặt → `403 CUSTOMER_BLOCKED`; Staff đặt hộ không bị chặn | Đặt lịch `1–3` người trong DB Transaction (hỗ trợ tiêu thụ `holdToken` từ `BOOK-06`, tùy chọn **`refreshments[{ productId, quantity, prepNote }]` + `confirmAge18`** tạo `Orders(Status='PREORDER_PENDING')` không trừ kho, và **`allergyTags`, `allergyNote`, `chemicalAlertAck`**):<br>- **Không khóa đặt lịch tự động & không giới hạn số lịch mở**; chỉ kiểm tra không đặt trùng khung giờ cho cùng `CustomerId`.<br>- **Luồng `Guest` (không JWT):** Bắt buộc Họ tên + SĐT + Turnstile CAPTCHA + RateLimit IP/Fingerprint; tạo `N` dòng `Bookings` chung `GroupCode` ở `PENDING_CONFIRMATION` (Soft Lock), ghi HttpOnly Cookie `pbs_guest_token`, bắn SignalR.<br>- **Luồng `CUSTOMER` (có JWT):** Khách uy tín (`>= 1` lịch `COMPLETED` & `0` vi phạm/90 ngày) vào thẳng `CONFIRMED` (Hard Lock) khi `REQUIRE_CONFIRM_FOR_CUSTOMERS = false`; khách mới hoặc có `>= 1` vi phạm vào `PENDING_CONFIRMATION` để quầy duyệt. |
| `BOOK-03` | `GET` | `/api/v1/bookings/me` | `Public` + `GuestCookie` hoặc `CUSTOMER` | Lấy lịch của khách (kèm chi tiết **`preOrder`** Lounge nếu có):<br>- **Luồng `GuestCookie`:** Đọc cookie trả nhóm lịch hiện tại khi khách F5.<br>- **Luồng `CUSTOMER`:** Trả danh sách lịch mở & lịch sử (phân trang, kèm dữ liệu `Re-book`); hỗ trợ `?bookingId={id}` để lấy chi tiết 1 lịch.<br>**Tuyệt đối không trả `BarberNote`**. |
| `BOOK-04` | `POST` | `/api/v1/bookings/lookup` | `Public` | Tra cứu lịch của `Guest` tại `/lookup` bằng `mobilePhone` + `bookingOrGroupCode` (Turnstile CAPTCHA + RateLimit), đồng thời cấp lại `GuestCookie` nếu hợp lệ (kèm `preOrder`). **Ẩn tuyệt đối `BarberNote`**. |
| `BOOK-05` | `PATCH` | `/api/v1/bookings/me/{bookingId}` | `Public` + `GuestCookie` hoặc `CUSTOMER` | Khách tự thao tác lịch theo `action`:<br>- `CANCEL` (`GuestCookie` hoặc `CUSTOMER`): `PENDING_CONFIRMATION` và `CONFIRMED >= 120p` miễn phí (không giới hạn số lần); `CONFIRMED < 120p` ghi 1 vi phạm `LateCancel` (không tự khóa). **Tự động hủy `Orders` pre-order kèm theo (không trừ kho).**<br>- `RESCHEDULE` (chỉ `CUSTOMER`): đổi Ngày/Giờ cùng `BranchId` trước `>= 120p`, tối đa `MAX_RESCHEDULES_PER_BOOKING = 2` lần, kiểm tra lại slot/Capacity trong DB Transaction (**giữ nguyên `preOrder` kèm theo**). |

---

## 4. Module Reception — Điều phối Quầy, Walk-in & Màn Thợ (`Features/Reception`) — 7 Endpoints

| API_ID | Method | Endpoint | Quyền | Mục đích & Ràng buộc nghiệp vụ chính |
|---|---|---|---|---|
| `REC-01` | `GET` | `/api/v1/console/board` | `BARBER`, `STAFF`, `BM`, `ADMIN` | Bảng điều phối theo vai trò (dùng `AsNoTracking()` + projection + Composite Index `(BranchId, StartAt, Status)`):<br>- `STAFF`/`BM`/`ADMIN`: dữ liệu màn `Reception` theo ngày của chi nhánh (4 tab `PENDING_CONFIRMATION`, `CHECKED_IN`, `IN_PROGRESS`, `CONFIRMED`, kèm **nhãn Đèn giao thông: `isRegularCustomer`, `activeViolations90d`, `lastViolationType`**, danh sách thợ ca hôm nay, cảnh báo quá hạn duyệt `30p`, quá Grace Period `10p`/`15p`, lịch treo cuối ngày, **hàng đợi pha chế Lounge `preOrder`**, **badge cảnh báo đỏ `chemicalSafetyAlert`**, **gợi ý đẩy khách lên ghế sớm `earlyPullUpSuggestions`**, trạng thái **`walkInPaused`** và **`handoverNote`** mới nhất).<br>- `BARBER`: danh sách lịch cắt hôm nay (`BarberToday`) và theo khoảng ngày (`?fromDate&toDate` cho `BarberCalendar`) kèm **`chemicalSafetyAlert`**. Payload `reception` có thêm **`pendingConflicts[]`** (mỗi lịch chờ duyệt: `locked[]` trùng lịch đã khóa cùng thợ, `pendingOthers[]` trùng lịch chờ khác, `freeBarbers[]` thợ rảnh đủ kỹ năng để gợi ý đổi/gán) — chỉ đọc. |
| `REC-02` | `GET` | `/api/v1/console/bookings` | `STAFF`, `BM`, `ADMIN` | Tra cứu / lọc danh sách `Bookings` chi nhánh (phân trang, khoảng ngày, trạng thái, SĐT khách, thợ, cờ lịch treo chưa đóng). |
| `REC-03` | `GET` | `/api/v1/console/bookings/{bookingId}` | `BARBER`, `STAFF`, `BM`, `ADMIN` | Chi tiết lịch nội bộ (`ConsoleBookingDetail`), bao gồm **3–5 `BarberNote` của các lịch `COMPLETED` gần nhất trên toàn chuỗi** của khách đó, **chi tiết `preOrder` Lounge** và **cảnh báo dị ứng `allergyTags`/`allergyNote`** (`BARBER` chỉ xem được lịch gán cho mình). |
| `REC-04` | `POST` | `/api/v1/console/bookings` | `STAFF` | Tạo lịch `WALK_IN` tại quầy (miễn luật đặt trước 30p & miễn trần lịch mở; vào thẳng `CHECKED_IN` hoặc `IN_PROGRESS` nếu gán thợ ngay). **Chặn nếu `Branches.WalkInPausedDate == Today` (§3.11).** |
| `REC-05` | `PATCH` | `/api/v1/console/bookings/{bookingId}` | `BARBER`, `STAFF`, `ADMIN` | Thực thi chuyển trạng thái / cập nhật nội bộ trong DB Transaction theo trường `action` (kiểm tra đúng quyền từng action ở Service):<br>- `CONFIRM` (`STAFF`, `ADMIN`): duyệt `PENDING_CONFIRMATION -> CONFIRMED` (tùy chọn duyệt nhóm & đổi giờ/thợ, check lại Capacity).<br>- `REJECT` (`STAFF`, `ADMIN`): từ chối lịch spam (`HasViolation = 0`), tự hủy `preOrder` kèm theo.<br>- `CHECK_IN` (`STAFF`): `CONFIRMED -> CHECKED_IN` (mở trước 60p hoặc khi trống ghế).<br>- `ASSIGN_BARBER` (`STAFF`): gán/đổi thợ (check `BarberServices`, bắn SignalR).<br>- `START` (`STAFF`): `CHECKED_IN -> IN_PROGRESS` (bắt buộc `BarberId NOT NULL`; dùng cả cho xác nhận **Early Pull-Up** §3.10).<br>- `UPDATE_SERVICES` (`STAFF`): sửa/thêm `BookingServices` khi `CHECKED_IN`/`IN_PROGRESS`.<br>- `MARK_LOUNGE_SERVED` (`STAFF`): chuyển `Orders.Status` của pre-order kèm lịch từ `PREORDER_PENDING -> LOUNGE_SERVED` (§3.8).<br>- `UPDATE_PREORDER` (`STAFF`): bỏ/giảm món trong `preOrder` khi hết tồn tại quầy trước lúc thu tiền (§3.8).<br>- `RESCHEDULE_BY_SHOP` (`STAFF`, `ADMIN`): dời lịch giúp khách (`byShop = true`, bắt buộc `rescheduleReason`).<br>- `NO_SHOW` (`STAFF`, `ADMIN`): `CONFIRMED -> NO_SHOW`, ghi 1 vi phạm `NoShow` (không tự khóa), tự hủy `preOrder`.<br>- `CANCEL_BY_SHOP` (`STAFF`, `ADMIN`): hủy tại quầy kèm `cancelReasonId` (xét `HasViolation`, chỉ ghi vi phạm, không tự khóa), tự hủy `preOrder`.<br>- `UPDATE_NOTE` (`BARBER` đứng tên lịch): sửa `BarberNote` (`<= 500` ký tự, chỉ trong `IN_PROGRESS` hoặc 24h sau `CompletedAt`). |
| `REC-06` | `GET` | `/api/v1/console/customers` | `STAFF`, `BM`, `ADMIN` | Tra cứu khách hàng theo SĐT/Tên tại quầy (nhãn Khách quen, trạng thái khóa, **dị ứng `allergyTags`/`allergyNote`**, lịch sử cắt & `BarberNote` gần nhất). |
| `REC-07` | `PATCH` | `/api/v1/console/branch-ops` | `STAFF`, `BM`, `ADMIN` | Vận hành quầy theo chi nhánh (`Branches`, 0 bảng mới) theo `action`:<br>- `PAUSE_WALKIN` (`BM`, `ADMIN`): bật/tắt `WalkInPausedDate` cho ngày hôm nay (§3.11).<br>- `SAVE_HANDOVER` (`STAFF`, `BM`): lưu ghi chú ca lễ tân (màn **Ghi chú ca**, trước gọi là Bàn giao ca) (`HandoverNote`, `HandoverDate = Today`, `HandoverByUserId`, §3.12).<br>- `ACK_HANDOVER` (`STAFF`, `BM`): đánh dấu đã nhận bàn giao (`HandoverAckByUserId`, §3.12). *UI chỉ hiện nút xác nhận cho người **không phải** người ghi ghi chú.* |
| `REC-08` | `POST` | `/api/v1/console/customer-reports` | `STAFF`, `BM` | Báo cáo khách vi phạm (`CustomerReports`, `Status = PENDING`). Body `{ customerId, reasonCode: ABUSIVE\|FAKE_INFO\|SPAM_BOOKING\|OTHER, note (1–500), bookingId? }`; `BranchId` lấy theo chi nhánh người báo cáo, `bookingId` phải thuộc đúng khách & chi nhánh. Gửi `Notifications` (`CUSTOMER_REPORT`) cho mọi `ADMIN` đang hoạt động. **Không** ghi vi phạm, **không** khóa. Lỗi: `REPORT_ALREADY_PENDING` (409, mỗi người 1 báo cáo chờ duyệt / khách), `CUSTOMER_NOT_FOUND`, `VALIDATION_ERROR`. |

---

## 5. Module Payments & Pos — Thu tiền Dịch vụ, POS & PayOS (`Features/Payments`, `Features/Pos`) — 4 Endpoints

| API_ID | Method | Endpoint | Quyền | Mục đích & Ràng buộc nghiệp vụ chính |
|---|---|---|---|---|
| `PAY-01` | `POST` | `/api/v1/payments` | `STAFF`, `BM` | Thu tiền hoặc tạo link VietQR `PayOS` theo `{ purpose: "BOOKING" \| "POS", method: "CASH" \| "PAYOS", ... }`:<br>- `BOOKING` + `CASH`: kiểm tra voucher (trần `STAFF` `MIN(30%, 100.000₫)`, vượt trần `BM` duyệt, bắt buộc `discountReason`), ghi `Payments(BOOKING)`, chuyển `COMPLETED`, snapshot `CommissionAmount` (10% thực thu dịch vụ); **nếu lịch có `preOrder` Lounge kèm theo thì chốt đồng thời `Orders(COMPLETED)`, trừ `BranchInventories`, ghi `InventoryTransactions(SALE)` và ghi thêm dòng `Payments(POS)` trong cùng 1 DB Transaction** (giữ nguyên `CHECK Exclusive Arc`).<br>- `BOOKING` + `PAYOS`: lưu giảm giá hợp lệ, tạo link PayOS cho tổng tiền (dịch vụ + `preOrder` nếu có) **ngoài DB Transaction** (timeout `15s`).<br>- `POS` + `CASH`: trừ `StockQuantity >= qty`, tạo `Orders`/`OrderItems` (snapshot `UnitCost`), ghi `InventoryTransactions(SALE)` và `Payments` trong 1 DB Transaction.<br>- `POS` + `PAYOS`: kiểm tra tồn & voucher, lưu giỏ vào `IMemoryCache` (TTL 15p), gọi PayOS tạo link **ngoài DB Transaction** (timeout `15s`). |
| `PAY-02` | `POST` | `/api/v1/payments/webhooks/payos` | `Public` *(Signed)* | **Webhook PayOS:** kiểm tra chữ ký checksum + xử lý idempotent (bỏ qua nếu đã ghi `PayosOrderCode`). Chốt `BOOKING` (`COMPLETED` + snapshot hoa hồng + chốt luôn `preOrder` Lounge & trừ kho nếu có, ghi 2 dòng `Payments` trong cùng Transaction) hoặc `POS` (lấy giỏ từ `IMemoryCache`, tạo `Orders` + trừ kho + ghi `InventoryTransactions(SALE)` + `Payments`) trong DB Transaction. |
| `PAY-03` | `GET` | `/api/v1/payments` | `STAFF`, `BM`, `ADMIN` | Xem danh sách giao dịch `Payments` chi nhánh (phân trang, lọc ngày, `Method`, `Purpose`). Nếu truyền `?payosOrderCode={code}` (`STAFF`, `BM`): kiểm tra trạng thái đơn PayOS trực tiếp tại quầy. |
| `PAY-04` | `GET` | `/api/v1/pos/orders` | `STAFF`, `BM`, `ADMIN` | Danh sách đơn bán lẻ `Orders` chi nhánh (phân trang, lọc ngày). Truyền `?orderId={id}` để lấy chi tiết 1 đơn (`OrderItems` + thanh toán & giảm giá). |

---

## 6. Module Inventory — Tồn kho & Sổ cái Chi nhánh (`Features/Inventory`) — 3 Endpoints

| API_ID | Method | Endpoint | Quyền | Mục đích & Ràng buộc nghiệp vụ chính |
|---|---|---|---|---|
| `INV-01` | `GET` | `/api/v1/inventory/stocks` | `STAFF`, `BM`, `ADMIN` | Xem danh sách tồn kho `BranchInventories` của chi nhánh (kèm cờ sắp hết hàng `StockQuantity <= LOW_STOCK_THRESHOLD`). `ADMIN` lọc mọi chi nhánh. |
| `INV-02` | `GET` | `/api/v1/inventory/transactions` | `BM`, `ADMIN` | Xem lịch sử sổ cái `InventoryTransactions` (phân trang, lọc chi nhánh, sản phẩm, `Type`, `ReferenceCode`, `fromDate`/`toDate` dạng `yyyy-MM-dd`; với `ADMIN` trả thêm `lossSummary` (giảm kho ngoài bán hàng theo chi nhánh và người ghi, lọc theo chi nhánh/ngày); trả `pendingTransfers` là phiếu đã gửi chưa nhận, `BM` thấy cả phiếu gửi đến mình; hỗ trợ rà cặp `TRANSFER_OUT`/`TRANSFER_IN` lệch nhau). |
| `INV-03` | `POST` | `/api/v1/inventory/transactions` | `BM`, `ADMIN` | Ghi bút toán kho trong DB Transaction theo `type` (bắt buộc `Note`):<br>- `STOCK_IN`: nhập 1 lô nhiều sản phẩm chung `ReferenceCode` (tối đa 60 ký tự; trùng số phiếu trong cùng chi nhánh trả `DUPLICATE_REFERENCE` 409), `QuantityDelta > 0`.<br>- `INTERNAL_USE` / `DAMAGED` / `ADJUSTMENT`: điều chỉnh tồn, đảm bảo `StockQuantity >= 0`.<br>- `TRANSFER`: ghi chuyển hàng tay `TRANSFER_OUT` / `TRANSFER_IN` theo chuẩn `ReferenceCode = TRANSFER-CN<gửi>-CN<nhận>-<YYYYMMDD>[-<hậu tố>]`. `TRANSFER_IN` chỉ được ghi khi đã có phiếu xuất, đúng số lượng và một lần (`TRANSFER_NOT_FOUND` / `TRANSFER_MISMATCH` / `DUPLICATE_REFERENCE`). |

---

## 7. Module Rosters & Leaves — Lịch Ca, Đổi Ca Chéo & Nghỉ Phép (`Features/Rosters`, `Features/Leaves`) — 11 Endpoints

| API_ID | Method | Endpoint | Quyền | Mục đích & Ràng buộc nghiệp vụ chính |
|---|---|---|---|---|
| `HR-01` | `GET` | `/api/v1/hr/rosters` | `Auth` *(shifts)* / `BARBER`, `STAFF`, `BM`, `ADMIN` | Trả dữ liệu ca làm theo `?view=`:<br>- `shifts`: danh sách khung ca (`Shifts`, mọi `Auth`).<br>- `weekly`: đợt đăng ký ca tuần (`WeeklyRosters`), định biên (`RosterRequirements`) & đăng ký (`ShiftRegistrations`) của chi nhánh.<br>- `schedules`: lịch làm việc chính thức (`WorkSchedules`) theo tuần/ngày của cá nhân hoặc toàn chi nhánh.<br>- `swaps`: danh sách yêu cầu đổi ca chéo (`ShiftSwapRequests`, §7) — `BARBER`/`STAFF` thấy đơn liên quan mình; `BM`/`ADMIN` thấy toàn chi nhánh/chuỗi. |
| `HR-02` | `POST` | `/api/v1/hr/rosters` | `BM`, `ADMIN` | Tạo/mở đợt đăng ký ca tuần mới (bắt đầu thứ Hai, có hạn chót & `minShiftsPerStaff`). |
| `HR-03` | `PATCH` | `/api/v1/hr/rosters/{rosterId}` | `BARBER`, `STAFF`, `BM`, `ADMIN` | Thao tác đợt ca theo `action`:<br>- `REGISTER` (`BARBER`, `STAFF`): gửi/cập nhật ca đăng ký trước hạn chót.<br>- `PUBLISH` (`BM`, `ADMIN`): xếp & công bố lịch chính thức vào `WorkSchedules` (cảnh báo thiếu ca tối thiểu, giữ nghỉ trưa, khóa sửa sau publish). |
| `HR-04` | `GET` | `/api/v1/hr/leaves` | `BARBER`, `STAFF`, `BM`, `ADMIN` | Danh sách đơn xin nghỉ phép (`BARBER`/`STAFF` xem của mình; `BM`/`ADMIN` xem toàn chi nhánh/chuỗi). |
| `HR-05` | `POST` | `/api/v1/hr/leaves` | `BARBER`, `STAFF` | Tạo đơn xin nghỉ phép (`My Leave Request`) — chặn gửi trùng ngày đã có đơn. |
| `HR-06` | `PATCH` | `/api/v1/hr/leaves/{leaveId}` | `BARBER`, `STAFF`, `BM`, `ADMIN` | Thao tác đơn nghỉ theo `action`:<br>- `WITHDRAW` (`BARBER`, `STAFF`): tự rút đơn khi `PENDING`.<br>- `REVIEW` (`BM`, `ADMIN`): duyệt (`APPROVED`) hoặc từ chối (`REJECTED`); **chặn duyệt** nếu thợ còn lịch đích danh mở hoặc làm Capacity ca nhỏ hơn số lịch đã nhận. |
| `HR-07` | `POST` | `/api/v1/hr/shift-swaps` | `BARBER`, `STAFF` | Tạo đề nghị đổi ca chéo (`ShiftSwapRequests`, trạng thái `PENDING_PEER`) cho 2 ca đã `Published` cùng chi nhánh & cùng vai trò (`Barber ↔ Barber`, `Staff ↔ Staff`, §7). |
| `HR-08` | `PATCH` | `/api/v1/hr/shift-swaps/{swapId}` | `BARBER`, `STAFF`, `BM`, `ADMIN` | Xử lý đơn đổi ca chéo theo `action`:<br>- `PEER_ACCEPT` / `PEER_REJECT` (`TargetUserId`): đồng nghiệp đồng ý (`-> PENDING_MANAGER`) hoặc từ chối (`-> REJECTED`).<br>- `CANCEL` (`RequesterUserId`): rút đơn khi chưa `APPROVED`.<br>- `MANAGER_APPROVE` / `MANAGER_REJECT` (`BM`, `ADMIN`): duyệt 1 chạm (check không trùng ca, giữ nghỉ trưa, không đụng lịch đích danh `BarberId` của cả 2 người → hoán đổi 2 dòng `WorkSchedules` trong 1 DB Transaction & gửi thông báo). |
| `HR-09` | `PATCH` | `/api/v1/hr/attendance/{scheduleId}` | `BM` | Điểm danh 1 dòng ca (`WorkSchedules`): body `{ present: true|false }`. Chỉ ca **của hôm nay** và thuộc chi nhánh của BM; ghi `AttendedAt`, `AttendedByUserId`; gỡ khi `present=false`. `ADMIN` **không** được ghi (chỉ xem). Ca đã điểm danh bị chặn đổi ca chéo (`SHIFT_ATTENDED`). *(Danh sách + trạng thái đọc qua `HR-01?view=schedules`: DTO có thêm `attendedAt`, `attendedByName`.)* |
| `HR-10` | `GET` | `/api/v1/hr/attendance/managers` | `BM`, `ADMIN` | Trạng thái chấm công theo ngày của các `BRANCH_MANAGER` (`?date=`, `?branchId=` — BM bị ép về chi nhánh mình). Đọc bảng `ManagerAttendances`. |
| `HR-11` | `PATCH` | `/api/v1/hr/attendance/managers` | `BM` | BM **tự chấm công** cho chính mình trong ngày: body `{ present: true|false }` (`present=false` xóa dòng). Không nhận `userId`; `ADMIN` chỉ xem qua `HR-10`. |

---

## 8. Module Blog, Uploads & Notifications (`Features/Blog`, `Features/Uploads`, `Features/Notifications`) — 7 Endpoints

| API_ID | Method | Endpoint | Quyền | Mục đích & Ràng buộc nghiệp vụ chính |
|---|---|---|---|---|
| `CNT-01` | `GET` | `/api/v1/blog/manage` | `BARBER`, `STAFF`, `ADMIN` | Danh sách bài viết trong trang quản trị (`BARBER`/`STAFF` thấy bài của mình; `ADMIN` thấy toàn bộ). |
| `CNT-02` | `POST` | `/api/v1/blog/manage` | `BARBER`, `STAFF`, `ADMIN` | Tạo bài viết Blog (`DRAFT` hoặc gửi duyệt `PENDING`). |
| `CNT-03` | `PATCH` | `/api/v1/blog/manage/{postId}` | `BARBER`, `STAFF`, `ADMIN` | Thao tác bài viết theo `action`:<br>- `UPDATE` (`BARBER`, `STAFF`, `ADMIN`): cập nhật nội dung / gửi duyệt lại.<br>- `REVIEW` (`ADMIN`): duyệt đăng (`PUBLISHED`, tự evict cache `CAT-05..06`) hoặc từ chối (`REJECTED` kèm lý do bắt buộc). |
| `CNT-04` | `DELETE` | `/api/v1/blog/manage/{postId}` | `BARBER`, `STAFF`, `ADMIN` | Xóa bài viết (`BARBER`/`STAFF` chỉ xóa bài của mình chưa `PUBLISHED`; `ADMIN` xóa mọi bài, evict cache `CAT-05..06`). |
| `CNT-05` | `POST` | `/api/v1/uploads/images` | `BARBER`, `STAFF`, `BM`, `ADMIN` | Upload ảnh tĩnh (sản phẩm, dịch vụ, ảnh bìa blog, avatar) vào `/uploads`. Giới hạn 5MB, chỉ `.jpg/.png/.webp`. |
| `CNT-06` | `GET` | `/api/v1/notifications` | `Auth` | Danh sách thông báo của người dùng hiện tại + số lượng chưa đọc. |
| `CNT-07` | `PATCH` | `/api/v1/notifications/read` | `Auth` | Đánh dấu đã đọc 1 thông báo (`{ notificationId }`) hoặc toàn bộ (`{ all: true }`). |

---

## 9. Module Reports & Leaderboard — Báo cáo 2 Cấp (`Features/Reports`) — 2 Endpoints

| API_ID | Method | Endpoint | Quyền | Mục đích & Ràng buộc nghiệp vụ chính |
|---|---|---|---|---|
| `RPT-01` | `GET` | `/api/v1/reports/management` | `BM`, `ADMIN` | Báo cáo quản trị theo `?type=` (bắt buộc giới hạn khoảng ngày `<= 365` ngày):<br>- `dashboard`: tổng quan hôm nay/tuần/tháng (`BM` chi nhánh, `ADMIN` toàn chuỗi).<br>- `cashflow`: đối soát két & PayOS — lọc cứng theo **`Payments.PaidAt`** & `BranchId` (0 JOIN).<br>- `revenue`: doanh thu, COGS, lợi nhuận gộp, hoa hồng & đối soát voucher — lọc theo **`Bookings.CompletedAt`** & **`Orders.CreatedAt`**.<br>- `revenue-detail`: từng lịch/đơn (ngày, chi nhánh, mã, doanh thu, giá vốn), cùng điều kiện lọc với `revenue`; frontend dùng để xuất Excel 3 sheet (Theo ngày, Theo tháng, Chi tiết).<br>- `payroll`: dữ liệu lương thợ và lễ tân (ca được phân, có mặt, vắng, ngày nghỉ phép, hoa hồng theo `Bookings.CompletedAt`); tiền lương không lưu DB, nhập trong file Excel.<br>- `productivity`: năng suất thợ — lọc theo **`Bookings.StartAt`**, đọc snapshot `CommissionAmount`, kèm **`retentionRate`** (% khách quay lại chọn đích danh cùng 1 thợ từ lần 2 trở lên, §8).<br>- `leaderboard`: bảng xếp hạng thợ tuần/tháng (kèm hoa hồng cho quản lý). |
| `RPT-02` | `GET` | `/api/v1/reports/barber` | `BARBER` | Báo cáo cá nhân thợ theo `?type=`:<br>- `commissions`: tổng hợp & chi tiết hoa hồng cá nhân từ các lịch `COMPLETED` của chính mình.<br>- `leaderboard`: bảng xếp hạng tuần/tháng (`COMPLETED` & `% đạt KPI` so với `BARBER_MONTHLY_KPI_BOOKINGS`). **Ẩn tuyệt đối tiền hoa hồng của mọi thợ khác**. |

---

## 10. Module Admin — Quản trị Toàn Chuỗi (`Features/Admin`) — 18 Endpoints

| API_ID | Method | Endpoint | Quyền | Mục đích & Ràng buộc nghiệp vụ chính |
|---|---|---|---|---|
| `ADM-01` | `GET` | `/api/v1/admin/branches` | `ADMIN` | Danh sách toàn bộ chi nhánh (gồm cả `IsActive = 0`), hỗ trợ `?includeClosures=true` để trả kèm danh sách `BranchClosures` (gồm cả nghỉ lễ toàn chuỗi `BranchId = NULL`). |
| `ADM-02` | `PUT` | `/api/v1/admin/branches` | `ADMIN` | Upsert chi nhánh (`id == null`: tạo mới `CloseTime > OpenTime` + khởi tạo `BranchInventories = 0`; `id != null`: cập nhật hoặc đóng `IsActive = 0`, **chặn** nếu còn lịch mở). Evict cache `CAT-01`. |
| `ADM-03` | `POST` | `/api/v1/admin/branch-closures` | `ADMIN` | Tạo ngày đóng cửa / nghỉ lễ (**chặn** nếu ngày đó còn lịch mở theo §3.5). Evict cache `CAT-01`. |
| `ADM-04` | `DELETE` | `/api/v1/admin/branch-closures/{closureId}` | `ADMIN` | Xóa ngày đóng cửa chưa diễn ra. Evict cache `CAT-01`. |
| `ADM-05` | `GET` | `/api/v1/admin/categories` | `ADMIN` | Danh sách toàn bộ danh mục `Categories` (`SERVICE` / `PRODUCT`). |
| `ADM-06` | `PUT` | `/api/v1/admin/categories` | `ADMIN` | Upsert danh mục (tạo mới / sửa / ẩn). Evict cache `CAT-01`. |
| `ADM-07` | `GET` | `/api/v1/admin/services` | `ADMIN` | Danh sách toàn bộ dịch vụ (kể cả tạm ẩn). |
| `ADM-08` | `PUT` | `/api/v1/admin/services` | `ADMIN` | Upsert dịch vụ (**bắt buộc `DurationMinutes > 0` và là bội số của 20 phút**, kèm cờ **`hasChemical`**). Evict cache `CAT-01`. |
| `ADM-09` | `GET` | `/api/v1/admin/products` | `ADMIN` | Danh sách toàn bộ sản phẩm kèm giá vốn `CostPrice`, `requiresAge18`, `isPreorderable`. |
| `ADM-10` | `PUT` | `/api/v1/admin/products` | `ADMIN` | Upsert sản phẩm (`CostPrice`, giá bán, trạng thái mở bán, **`requiresAge18`**, **`isPreorderable`**; tự khởi tạo `BranchInventories` cho các chi nhánh khi tạo mới). |
| `ADM-11` | `PUT` | `/api/v1/admin/shifts` | `ADMIN` | Upsert khung ca làm việc (`Shifts`). *(Danh sách đọc chung từ `HR-01?view=shifts`.)* |
| `ADM-12` | `GET` | `/api/v1/admin/users` | `ADMIN` | Danh sách nhân sự toàn chuỗi (`STAFF`, `BARBER`, `BRANCH_MANAGER`, `ADMIN`) lọc theo chi nhánh / vai trò. |
| `ADM-13` | `PUT` | `/api/v1/admin/users` | `ADMIN` | Upsert nhân sự gắn `BranchId` (`BARBER`: kèm `TierLevel` & `BarberServices`); hỗ trợ điều chuyển chi nhánh hoặc nghỉ việc (`IsWorking = 0` — **chặn** nếu kẹt lịch đích danh hoặc làm thiếu Capacity; **chặn** `Admin` tự sửa vai trò/khóa chính mình). Evict cache `CAT-02`. |
| `ADM-14` | `PUT` | `/api/v1/admin/cancel-reasons` | `ADMIN` | Upsert lý do hủy lịch kèm cờ `HasViolation`. Evict cache `CAT-01`. *(Danh sách đọc chung từ `CAT-01`.)* |
| `ADM-15` | `GET` | `/api/v1/admin/policies` | `ADMIN` | Lấy toàn bộ **21 khóa `PolicySettings`** kèm mô tả. |
| `ADM-16` | `PUT` | `/api/v1/admin/policies` | `ADMIN` | Cập nhật giá trị các khóa `PolicySettings` (chỉ sửa 21 khóa chuẩn, tự động evict `IMemoryCache` của `PolicyService` & `CAT-01`). |
| `ADM-17` | `GET` | `/api/v1/admin/violations` | `ADMIN` | Danh sách lịch sử vi phạm `Violations` và danh sách khách hàng đang bị khóa đặt online toàn chuỗi. |
| `ADM-18` | `PATCH` | `/api/v1/admin/violations` | `ADMIN` | Xử lý vi phạm / khóa khách theo `action`:<br>- `EXCUSE`: ân xá `violationId` (`IsExcused = 1`, bắt buộc ghi chú), tự tính lại cửa sổ 90 ngày và mở khóa `BlockedUntilAt = NULL` nếu số vi phạm `< BLOCK_VIOLATION_THRESHOLD`.<br>- `SET_BLOCK`: khóa hoặc gỡ khóa quyền đặt lịch online thủ công cho `customerId` kèm lý do. |
| `ADM-19` | `GET` | `/api/v1/admin/customer-reports?status=PENDING\|APPROVED\|REJECTED\|ALL&branchId=` | `ADMIN` | Danh sách báo cáo vi phạm do `Staff`/`BM` gửi (mặc định `PENDING`, mới nhất trước, tối đa 300) kèm tên/SĐT khách, số vi phạm hiệu lực 90 ngày, đang khóa đến, chi nhánh, người báo cáo, mã lịch; trả `pendingCount`. |
| `ADM-20` | `PATCH` | `/api/v1/admin/customer-reports/{reportId}` | `ADMIN` | Xử lý báo cáo `PENDING`: `decision = APPROVE` → ghi 1 `Violations` loại `STAFF_REPORT` (tính vào ngưỡng 90 ngày như vi phạm khác), nếu có `blockDays` (1–365) thì `BlockedUntilAt = max(hiện tại, now + blockDays)`; `REJECT` → bắt buộc `reviewNote`. Báo kết quả cho người gửi (`CUSTOMER_REPORT_REVIEWED`). Lỗi: `REPORT_NOT_PENDING` (409), `REVIEW_NOTE_REQUIRED`, `REPORT_NOT_FOUND`. |

---

## 11. SignalR Hub — Thông báo & Hàng Đợi Thời Gian Thực (`Hubs/ReceptionHub`)

| HUB_ID | Endpoint | Quyền | Group & Sự kiện phát về Client |
|---|---|---|---|
| `HUB-01` | `/hubs/reception` | `STAFF`, `BM`, `BARBER`, `ADMIN` | - Tự động join group `branch:{BranchId}` (với nhân sự chi nhánh) và `user:{UserId}`.<br>- Server phát các event:<br>  1. `PendingBookingCreated` (rung chuông tab *"Chờ xác nhận"* ngay khi có lịch mới)<br>  2. `ReceptionBoardChanged` (cập nhật realtime khi duyệt, check-in, gán thợ, lên ghế, hoàn tất, hủy)<br>  3. `BarberAssigned` (báo cho `Barber` khi được gán khách mới hoặc đổi thợ)<br>  4. `ReceptionAlert` (cảnh báo đỏ lịch chờ duyệt quá 30p hoặc khách trễ quá Grace Period 10p/15p) |

---

## Tổng kết Danh mục (API v2.1)
- **Tổng số Endpoints khóa cứng:** **`73` REST Endpoints** (`AUTH`: 7, `CAT`: 6, `BOOK`: 5, `REC`: 8, `PAY`: 4, `INV`: 3, `HR`: 11, `CNT`: 7, `RPT`: 2, `ADM`: 20) + **`1` SignalR Hub (`HUB-01`)**.
- **Các tính năng KHÔNG CÓ API Backend (chạy 100% ở Client theo đặc tả):**
  - Quét mặt AI gợi ý kiểu tóc `/styles` (MediaPipe Face Landmarker chạy offline tại trình duyệt, điều hướng sang `/book?serviceId=...`).
