# API_REGISTRY.md — Danh mục API Khóa Cứng (Hallo Barber V4.2)

> **QUY TẮC BẮT BUỘC CHO AI AGENT & LẬP TRÌNH VIÊN:**
> 1. Tài liệu này là **danh sách trắng (Whitelist) duy nhất** cho toàn bộ API của dự án Hallo Barber (`pbs-be` & `pbs-fe`).
> 2. **TUYỆT ĐỐI KHÔNG tự sinh thêm endpoint, đổi đường dẫn URL hoặc đổi HTTP Method** khi nhận prompt làm tính năng.
> 3. Trên Backend (`pbs-be`), mỗi Controller Action bắt buộc ghi comment `// API_ID: <Mã>` ngay trên hàm.
> 4. Trên Frontend (`pbs-fe`), mỗi hàm trong `src/api/*.api.ts` bắt buộc ghi comment `// API_ID: <Mã>` ngay trên hàm.
> 5. Nếu phát hiện thiếu API cho một trường hợp đặc biệt: **dừng lại báo người dùng**, cập nhật file này trước rồi mới viết code.

---

## Quy ước Chung

- **Base URL:** `/api/v1` (trên Production đi chung domain qua Nginx Reverse Proxy).
- **Xác thực:**
  - `Public`: Không cần JWT (`[AllowAnonymous]`).
  - `GuestCookie`: Đọc/ghi HttpOnly Signed Cookie `pbs_guest_token` (`SameSite=Lax; HttpOnly; Secure`).
  - `Auth`: Yêu cầu Bearer JWT hợp lệ (mọi vai trò đã đăng nhập).
  - Vai trò cụ thể: `CUSTOMER`, `BARBER`, `STAFF`, `BRANCH_MANAGER` (viết tắt `BM`), `ADMIN`.
- **Phạm vi dữ liệu chi nhánh:** Với `BARBER`, `STAFF`, `BM`, Backend **luôn lấy `BranchId` từ JWT token** của người đăng nhập (bỏ qua hoặc chặn nếu gửi `branchId` của cơ sở khác, trừ các API xem chung toàn chuỗi được ghi chú rõ).

---

## 1. Module Auth — Xác thực & Tài khoản (`Features/Auth`)

| API_ID | Method | Endpoint | Quyền | Mục đích & Ràng buộc nghiệp vụ chính |
|---|---|---|---|---|
| `AUTH-01` | `POST` | `/api/v1/auth/otp/send` | `Public` | Gửi OTP (đăng ký / quên mật khẩu). Kèm Turnstile CAPTCHA; cooldown 60s, tối đa 5 OTP/ngày/SĐT & IP. |
| `AUTH-02` | `POST` | `/api/v1/auth/register` | `Public` | Đăng ký tài khoản `CUSTOMER` (xác thực OTP). **Tự động gộp bản ghi `Customers (UserId = NULL -> NewUserId)`** nếu SĐT từng đặt `Guest`/`Walk-in` để kế thừa lịch sử & vi phạm. |
| `AUTH-03` | `POST` | `/api/v1/auth/login` | `Public` | Đăng nhập SĐT/Email + mật khẩu (sai 5 lần khóa 5 phút). Trả `accessToken`, `refreshToken` và thông tin user. |
| `AUTH-04` | `POST` | `/api/v1/auth/refresh` | `Public` | Cấp lại `accessToken` mới từ `refreshToken` hợp lệ trong bảng `AuthTokens`. |
| `AUTH-05` | `POST` | `/api/v1/auth/logout` | `Auth` | Thu hồi `refreshToken` hiện tại trong bảng `AuthTokens`. |
| `AUTH-06` | `POST` | `/api/v1/auth/password/reset` | `Public` | Đặt lại mật khẩu mới bằng mã OTP hợp lệ. |
| `AUTH-07` | `GET` | `/api/v1/auth/me` | `Auth` | Lấy hồ sơ người dùng hiện tại (nếu là `CUSTOMER`: kèm số vi phạm chưa miễn trong 90 ngày, `BlockedUntilAt`, cờ `isRegularCustomer`). |
| `AUTH-08` | `PUT` | `/api/v1/auth/me` | `Auth` | Cập nhật họ tên, ảnh đại diện hoặc đổi mật khẩu của chính mình. |

---

## 2. Module PublicCatalog — Dữ liệu Công khai Toàn chuỗi (`Features/PublicCatalog`)

| API_ID | Method | Endpoint | Quyền | Mục đích & Ràng buộc nghiệp vụ chính |
|---|---|---|---|---|
| `CAT-01` | `GET` | `/api/v1/public/booking-config` | `Public` | Trả các tham số cấu hình cần cho UI `/book` (đọc từ `PolicySettings`: `SLOT_BASE_UNIT_MINUTES`, `MIN_BOOKING_LEAD_MINS`, `MAX_ADVANCE_BOOKING_DAYS`, `MAX_GROUP_SIZE`, `GUEST_MAX_DURATION_MINUTES`, `FREE_CANCEL_MINUTES`). |
| `CAT-02` | `GET` | `/api/v1/public/branches` | `Public` | Danh sách chi nhánh đang hoạt động (`IsActive = 1`), giờ mở/đóng cửa và lịch nghỉ `BranchClosures` trong 14 ngày tới. |
| `CAT-03` | `GET` | `/api/v1/public/services` | `Public` | Danh mục + danh sách dịch vụ đang mở (`DurationMinutes` bội số 20p, đơn giá). Dùng cho cả `/book` và `/styles` (Quét mặt AI offline). |
| `CAT-04` | `GET` | `/api/v1/public/branches/{branchId}/barbers` | `Public` | Danh sách thợ đang làm việc (`IsWorking = 1`) tại chi nhánh + bậc thợ (`JUNIOR`/`SENIOR`/`MASTER`) + danh sách `serviceIds` thợ đảm nhận. |
| `CAT-05` | `GET` | `/api/v1/public/products` | `Public` | Trang `/shop`: danh sách sản phẩm trưng bày (lọc theo `categoryId`, `branchId`, từ khóa) kèm trạng thái còn/hết hàng và `StockQuantity` theo chi nhánh. |
| `CAT-06` | `GET` | `/api/v1/public/products/{productId}` | `Public` | Chi tiết 1 sản phẩm kèm bảng tồn kho thực tế ở từng chi nhánh đang hoạt động. |
| `CAT-07` | `GET` | `/api/v1/public/posts` | `Public` | Danh sách bài viết Blog có trạng thái `PUBLISHED` (phân trang). |
| `CAT-08` | `GET` | `/api/v1/public/posts/{slug}` | `Public` | Chi tiết 1 bài viết Blog `PUBLISHED` theo `slug`. |
| `CAT-09` | `GET` | `/api/v1/cancel-reasons` | `Public` | Danh sách lý do hủy lịch đang mở (`CancelReasons` — lọc theo đối tượng khách hoặc quầy). |

---

## 3. Module Bookings — Đặt lịch Online, Lưới Slot 20p & Tự Phục vụ (`Features/Bookings`)

| API_ID | Method | Endpoint | Quyền | Mục đích & Ràng buộc nghiệp vụ chính |
|---|---|---|---|---|
| `BOOK-01` | `POST` | `/api/v1/bookings/available-slots` | `Public` / `Auth` | Tính lưới khung giờ `:00`, `:20`, `:40` theo thuật toán **Pre-slotting chống phân mảnh (`MIN_SLOT_GAP_MINUTES = 40`)** và kiểm tra lịch thợ / Capacity chi nhánh cho nhóm `1–3` ghế (`branchId`, `date`, `seats[{ serviceIds, barberId }]`). Nếu chưa đăng nhập (`Guest`), áp trần `GUEST_MAX_DURATION_MINUTES` và chặn chọn `MASTER`. |
| `BOOK-02` | `POST` | `/api/v1/bookings/guest` | `Public` + `GuestCookie` | `Guest` đặt lịch `1–3` người (Họ tên + SĐT + Turnstile CAPTCHA + RateLimit IP/Cookie/Device Fingerprint). Chặn nếu SĐT đang bị khóa hoặc đã có lịch mở. Tách `N` dòng `Bookings` chung `GroupCode` ở trạng thái **`PENDING_CONFIRMATION` (Soft Lock)**, ghi HttpOnly Cookie `pbs_guest_token`, bắn SignalR cho quầy. |
| `BOOK-03` | `GET` | `/api/v1/bookings/guest/current` | `Public` + `GuestCookie` | Đọc HttpOnly Cookie để trả về lịch / nhóm lịch hiện tại của `Guest` khi khách F5 trang web. **Tuyệt đối không trả `BarberNote`**. |
| `BOOK-04` | `POST` | `/api/v1/bookings/guest/lookup` | `Public` | Tra cứu lịch của `Guest` tại trang `/lookup` bằng `mobilePhone` + `bookingOrGroupCode` (kèm CAPTCHA/RateLimit), đồng thời cấp lại `GuestCookie` nếu hợp lệ. |
| `BOOK-05` | `POST` | `/api/v1/bookings/guest/{bookingId}/cancel` | `Public` + `GuestCookie` | `Guest` tự hủy lịch (xác thực qua `GuestCookie` khớp `GuestAccessToken`). Tuân thủ luật hủy 120 phút & ghi vi phạm nếu đã `CONFIRMED` và hủy muộn. |
| `BOOK-06` | `POST` | `/api/v1/bookings` | `CUSTOMER` | `Customer` đặt lịch `1–3` người (toàn quyền chọn `MASTER` & gói dài `> 60p`). Kiểm tra `BlockedUntilAt`, không trùng giờ `CustomerId`, trần lịch mở. Khách mới vào `PENDING_CONFIRMATION`; khách quen vào thẳng **`CONFIRMED` (Hard Lock)** khi `REQUIRE_CONFIRM_FOR_CUSTOMERS = false`. |
| `BOOK-07` | `GET` | `/api/v1/bookings/my` | `CUSTOMER` | Danh sách lịch đang mở & lịch sử của tôi (`MyBookings`), kèm dữ liệu phục vụ nút **Đặt lại nhanh (`Re-book`)**. **Ẩn tuyệt đối `BarberNote`**. |
| `BOOK-08` | `GET` | `/api/v1/bookings/my/{bookingId}` | `CUSTOMER` | Xem chi tiết 1 lịch hẹn của tôi (`BookingDetail`). **Ẩn tuyệt đối `BarberNote`**. |
| `BOOK-09` | `PUT` | `/api/v1/bookings/my/{bookingId}/reschedule` | `CUSTOMER` | Khách tự đổi **Ngày / Giờ** trong cùng `BranchId` (trước `>= 120 phút`, tối đa `MAX_RESCHEDULES_PER_BOOKING = 2` lần, kiểm tra lại slot/Capacity). |
| `BOOK-10` | `POST` | `/api/v1/bookings/my/{bookingId}/cancel` | `CUSTOMER` | Khách tự hủy lịch: `PENDING_CONFIRMATION` miễn phí; `CONFIRMED >= 120p` tối đa 3 lần/30 ngày (quá ghi `AbuseCancel`); `CONFIRMED < 120p` ghi `LateCancel`. |

---

## 4. Module Reception — Điều phối Quầy, Walk-in & Màn Thợ (`Features/Reception`)

| API_ID | Method | Endpoint | Quyền | Mục đích & Ràng buộc nghiệp vụ chính |
|---|---|---|---|---|
| `REC-01` | `GET` | `/api/v1/reception/board` | `STAFF`, `BM`, `ADMIN` | Dữ liệu tổng hợp màn `Reception` theo ngày của chi nhánh: tab Chờ xác nhận (`PENDING_CONFIRMATION` kèm nhãn *"Khách quen"*), Hàng chờ (`CHECKED_IN`), Đang phục vụ (`IN_PROGRESS`), Lịch hẹn (`CONFIRMED`), danh sách thợ ca hôm nay, cảnh báo quá hạn duyệt (`30p`) & quá Grace Period (`10p` Guest / `15p` Customer) & lịch treo cuối ngày. |
| `REC-02` | `POST` | `/api/v1/reception/bookings/{bookingId}/confirm` | `STAFF`, `ADMIN` | Duyệt lịch `PENDING_CONFIRMATION -> CONFIRMED` (có tùy chọn duyệt cả `GroupCode` và đổi giờ/thợ thỏa thuận với khách ngay lúc duyệt). Bắt buộc kiểm tra lại lịch thợ/Capacity trong DB Transaction. |
| `REC-03` | `POST` | `/api/v1/reception/bookings/{bookingId}/reject` | `STAFF`, `ADMIN` | Từ chối lịch `PENDING_CONFIRMATION -> CANCELLED` (spam / số ảo / không nghe máy) — `HasViolation = 0`, **không** ghi vi phạm cho SĐT. |
| `REC-04` | `POST` | `/api/v1/reception/walk-in` | `STAFF` | Tạo lịch `WALK_IN` tại quầy (miễn luật đặt trước 30p & miễn trần lịch mở; vào thẳng `CHECKED_IN` hoặc `IN_PROGRESS` nếu gán thợ lên ghế ngay). |
| `REC-05` | `POST` | `/api/v1/reception/bookings/{bookingId}/check-in` | `STAFF` | Check-in khách tới tiệm (`CONFIRMED -> CHECKED_IN`) mở trước 60 phút (hoặc sớm hơn nếu đang còn ghế trống). |
| `REC-06` | `PUT` | `/api/v1/reception/bookings/{bookingId}/assign-barber` | `STAFF` | Gán thợ cho lịch chưa chọn thợ, hoặc đổi sang thợ rảnh khi khách đồng ý / điều phối `Soft Lock` giờ cao điểm (kiểm tra `BarberServices`, gửi thông báo cho thợ). |
| `REC-07` | `POST` | `/api/v1/reception/bookings/{bookingId}/start` | `STAFF` | Đưa khách từ `CHECKED_IN -> IN_PROGRESS` (bắt buộc `BarberId NOT NULL`, cập nhật `StartAt` thực tế nếu đẩy `Walk-in` lên ghế trống sớm). |
| `REC-08` | `PUT` | `/api/v1/reception/bookings/{bookingId}/services` | `STAFF` | Sửa / gọi thêm dịch vụ tại ghế (`BookingServices`) khi lịch đang ở `CHECKED_IN` hoặc `IN_PROGRESS` trước khi thu tiền (kiểm tra thợ đang gán đủ kỹ năng). |
| `REC-09` | `PUT` | `/api/v1/reception/bookings/{bookingId}/reschedule-by-shop` | `STAFF`, `ADMIN` | Dời lịch / lùi slot giúp khách trễ hoặc thiếu thợ (`byShop = true`: miễn luật 120p & miễn trần 2 lần, không sinh vi phạm, bắt buộc nhập `rescheduleReason`, cảnh báo nếu chạm Capacity khách đúng giờ phía sau). |
| `REC-10` | `POST` | `/api/v1/reception/bookings/{bookingId}/no-show` | `STAFF`, `ADMIN` | Đánh vắng mặt thủ công (`CONFIRMED -> NO_SHOW`), ghi 1 vi phạm vào `Violations` (tự khóa 30 ngày nếu chạm ngưỡng `>= 2` trong 90 ngày) và nhả ghế ngay. |
| `REC-11` | `POST` | `/api/v1/reception/bookings/{bookingId}/cancel-by-shop` | `STAFF`, `ADMIN` | Hủy lịch tại quầy (`CONFIRMED` / `CHECKED_IN` / `IN_PROGRESS -> CANCELLED`) kèm `cancelReasonId`; tự xét `CancelReasons.HasViolation` để ghi hoặc miễn vi phạm. |
| `REC-12` | `GET` | `/api/v1/reception/bookings` | `STAFF`, `BM`, `ADMIN` | Tra cứu / lọc danh sách `Bookings` của chi nhánh theo khoảng ngày, trạng thái, SĐT khách, thợ, cờ lịch treo chưa đóng. |
| `REC-13` | `GET` | `/api/v1/reception/customers` | `STAFF`, `BM`, `ADMIN` | Tra cứu khách hàng theo SĐT/Tên tại quầy (hiện nhãn Khách quen, trạng thái khóa, lịch sử cắt & `BarberNote` gần nhất). |
| `REC-14` | `GET` | `/api/v1/console/bookings/{bookingId}` | `BARBER`, `STAFF`, `BM`, `ADMIN` | Chi tiết lịch nội bộ (`ConsoleBookingDetail`), bao gồm **3–5 `BarberNote` của các lịch `COMPLETED` gần nhất trên toàn chuỗi** của khách hàng đó. (`BARBER` chỉ xem được lịch gán cho mình). |
| `REC-15` | `GET` | `/api/v1/barber/schedule` | `BARBER` | Lấy danh sách lịch cắt hôm nay (`BarberToday`) và lịch theo khoảng ngày (`BarberCalendar`) của chính `Barber` đang đăng nhập. |
| `REC-16` | `PUT` | `/api/v1/barber/bookings/{bookingId}/note` | `BARBER` | Nhập/sửa `Bookings.BarberNote` (tối đa 500 ký tự). Chỉ cho phép đúng `Barber` đứng tên lịch đó sửa khi `IN_PROGRESS` hoặc trong vòng **24 giờ sau `CompletedAt`**. |

---

## 5. Module Payments — Thu tiền Dịch vụ, Voucher Vật lý & PayOS (`Features/Payments`)

| API_ID | Method | Endpoint | Quyền | Mục đích & Ràng buộc nghiệp vụ chính |
|---|---|---|---|---|
| `PAY-01` | `POST` | `/api/v1/payments/bookings/{bookingId}/collect-cash` | `STAFF`, `BM` | Áp giảm giá voucher giấy (nếu có: `STAFF` trần `MIN(30%, 100.000₫)`, vượt trần `BM` trực tiếp xác nhận; bắt buộc `discountReason`), ghi `Payments(CASH, BOOKING)`, chuyển `IN_PROGRESS -> COMPLETED` và snapshot `CommissionAmount` (10% thực thu) trong 1 DB Transaction. |
| `PAY-02` | `POST` | `/api/v1/payments/bookings/{bookingId}/create-payos-link` | `STAFF`, `BM` | Kiểm tra & lưu thông tin giảm giá hợp lệ trên lịch `IN_PROGRESS`, tạo link thanh toán VietQR `PayOS` (trả `checkoutUrl`, `qrCode`, `orderCode`). |
| `PAY-03` | `POST` | `/api/v1/payments/webhooks/payos` | `Public` *(Signed)* | **Webhook PayOS:** bắt buộc kiểm tra chữ ký checksum + xử lý idempotent (gửi lặp 2 lần bỏ qua lần 2). Nếu là `BOOKING`: ghi `Payments` + chuyển `COMPLETED` + snapshot hoa hồng. Nếu là `POS`: lấy giỏ hàng từ `IMemoryCache`, tạo `Orders` + trừ kho + ghi `InventoryTransactions(SALE)` + ghi `Payments`. |
| `PAY-04` | `GET` | `/api/v1/payments/payos-status/{orderCode}` | `STAFF`, `BM` | Kiểm tra trạng thái đơn PayOS tại quầy (phòng khi mạng chậm hoặc khách hủy để `Staff` tạo lại link hoặc chuyển sang thu `Cash`). |
| `PAY-05` | `GET` | `/api/v1/payments` | `STAFF`, `BM`, `ADMIN` | Xem danh sách giao dịch `Payments` của chi nhánh (lọc theo ngày, `Method`, `Purpose`). |

---

## 6. Module Pos — Bán lẻ Sản phẩm Tại Quầy (`Features/Pos`)

| API_ID | Method | Endpoint | Quyền | Mục đích & Ràng buộc nghiệp vụ chính |
|---|---|---|---|---|
| `POS-01` | `POST` | `/api/v1/pos/orders/cash` | `STAFF`, `BM` | Tạo đơn POS thu `Cash` ngay tại quầy: kiểm tra & trừ `StockQuantity >= qty` trong transaction, ghi `InventoryTransactions(SALE)`, snapshot `UnitCost = Products.CostPrice`, áp giảm giá voucher giấy (tuân trần `STAFF`/`BM`), ghi `Payments(CASH, POS)`. |
| `POS-02` | `POST` | `/api/v1/pos/orders/payos-link` | `STAFF`, `BM` | Kiểm tra tồn kho hiện tại & trần giảm giá, lưu tạm giỏ hàng POS vào **`IMemoryCache` (TTL 15 phút)** theo `payosOrderCode`, trả mã QR PayOS (chưa tạo `Orders`, chưa trừ kho cho tới khi `PAY-03` xác nhận `Paid`). |
| `POS-03` | `GET` | `/api/v1/pos/orders` | `STAFF`, `BM`, `ADMIN` | Danh sách đơn bán lẻ `Orders` tại chi nhánh (phân trang, lọc theo ngày). |
| `POS-04` | `GET` | `/api/v1/pos/orders/{orderId}` | `STAFF`, `BM`, `ADMIN` | Chi tiết 1 đơn hàng POS (`OrderItems` + thông tin thanh toán & giảm giá). |

---

## 7. Module Inventory — Tồn kho & Sổ cái Chi nhánh (`Features/Inventory`)

| API_ID | Method | Endpoint | Quyền | Mục đích & Ràng buộc nghiệp vụ chính |
|---|---|---|---|---|
| `INV-01` | `GET` | `/api/v1/inventory/stocks` | `STAFF`, `BM`, `ADMIN` | Xem danh sách tồn kho `BranchInventories` của chi nhánh (kèm cờ sắp hết hàng `StockQuantity <= LOW_STOCK_THRESHOLD`). `ADMIN` lọc được mọi chi nhánh. |
| `INV-02` | `GET` | `/api/v1/inventory/transactions` | `BM`, `ADMIN` | Xem lịch sử sổ cái `InventoryTransactions` (lọc theo chi nhánh, sản phẩm, `Type`, `ReferenceCode`; hỗ trợ `ADMIN` rà các cặp `TRANSFER_OUT`/`TRANSFER_IN` lệch nhau). |
| `INV-03` | `POST` | `/api/v1/inventory/stock-in` | `BM`, `ADMIN` | Màn **Nhập hàng (`StockIn`)**: nhập 1 lô nhiều sản phẩm chung `ReferenceCode`, bắt buộc `QuantityDelta > 0` và `Note` (số phiếu/NCC); cộng `StockQuantity` trong cùng transaction (`BM` chỉ nhập cho chi nhánh mình). |
| `INV-04` | `POST` | `/api/v1/inventory/adjust` | `BM`, `ADMIN` | Ghi nhận xuất dùng nội bộ (`INTERNAL_USE`), hư hỏng (`DAMAGED`) hoặc kiểm kê (`ADJUSTMENT`), bắt buộc có `Note`, đảm bảo `StockQuantity >= 0`. |
| `INV-05` | `POST` | `/api/v1/inventory/transfer` | `BM`, `ADMIN` | Ghi bút toán chuyển hàng tay giữa chi nhánh (`TRANSFER_OUT` âm ở cơ sở xuất / `TRANSFER_IN` dương ở cơ sở nhận) theo chuẩn `ReferenceCode = TRANSFER-<Xuat>-<Nhan>-<YYYYMMDD>`, bắt buộc `Note`. |

---

## 8. Module Rosters & Leaves — Lịch Ca & Nghỉ Phép (`Features/Rosters`, `Features/Leaves`)

| API_ID | Method | Endpoint | Quyền | Mục đích & Ràng buộc nghiệp vụ chính |
|---|---|---|---|---|
| `HR-01` | `GET` | `/api/v1/rosters/shifts` | `Auth` | Lấy danh sách khung ca làm việc (`Shifts`). |
| `HR-02` | `GET` | `/api/v1/rosters/weekly` | `BARBER`, `STAFF`, `BM`, `ADMIN` | Xem đợt đăng ký ca tuần (`WeeklyRosters`), định biên (`RosterRequirements`) và danh sách đăng ký (`ShiftRegistrations`) của chi nhánh. |
| `HR-03` | `POST` | `/api/v1/rosters/weekly` | `BM`, `ADMIN` | Tạo/mở đợt đăng ký ca tuần mới (bắt đầu thứ Hai, có hạn chót & `minShiftsPerStaff`). |
| `HR-04` | `POST` | `/api/v1/rosters/weekly/{rosterId}/register` | `BARBER`, `STAFF` | Nhân sự gửi/cập nhật các ca đăng ký trong tuần trước hạn chót (`My Shift Registration`). |
| `HR-05` | `POST` | `/api/v1/rosters/weekly/{rosterId}/publish` | `BM`, `ADMIN` | Xếp và công bố lịch chính thức vào `WorkSchedules (UserId, WorkDate, ShiftId)` cho cả `Barber` & `Staff` (cảnh báo thiếu ca tối thiểu, giữ nghỉ trưa, khóa sửa sau publish). |
| `HR-06` | `GET` | `/api/v1/rosters/schedules` | `BARBER`, `STAFF`, `BM`, `ADMIN` | Xem lịch làm việc chính thức `WorkSchedules` theo tuần/ngày của cá nhân hoặc toàn chi nhánh. |
| `HR-07` | `GET` | `/api/v1/leaves` | `BARBER`, `STAFF`, `BM`, `ADMIN` | Danh sách đơn xin nghỉ phép (`BARBER`/`STAFF` xem của mình; `BM`/`ADMIN` xem toàn chi nhánh/chuỗi). |
| `HR-08` | `POST` | `/api/v1/leaves` | `BARBER`, `STAFF` | Tạo đơn xin nghỉ phép (`My Leave Request`) — chặn gửi trùng ngày đã có đơn. |
| `HR-09` | `POST` | `/api/v1/leaves/{leaveId}/withdraw` | `BARBER`, `STAFF` | Nhân sự tự **rút lại đơn xin nghỉ** khi đơn đang ở trạng thái `PENDING`. |
| `HR-10` | `POST` | `/api/v1/leaves/{leaveId}/review` | `BM`, `ADMIN` | Duyệt (`APPROVED`) hoặc từ chối (`REJECTED`) đơn nghỉ (`Leave Approval`). **Chặn duyệt** nếu thợ còn lịch đích danh mở hoặc làm Capacity ca đó nhỏ hơn số lịch đã nhận. |

---

## 9. Module Blog, Uploads & Notifications (`Features/Blog`, `Features/Notifications`)

| API_ID | Method | Endpoint | Quyền | Mục đích & Ràng buộc nghiệp vụ chính |
|---|---|---|---|---|
| `CNT-01` | `GET` | `/api/v1/blog/manage` | `BARBER`, `STAFF`, `ADMIN` | Danh sách bài viết trong trang quản trị (`BARBER`/`STAFF` thấy bài của mình; `ADMIN` thấy toàn bộ bài chờ duyệt/đã đăng). |
| `CNT-02` | `POST` | `/api/v1/blog/manage` | `BARBER`, `STAFF`, `ADMIN` | Tạo bài viết Blog (`DRAFT` hoặc gửi duyệt `PENDING`). |
| `CNT-03` | `PUT` | `/api/v1/blog/manage/{postId}` | `BARBER`, `STAFF`, `ADMIN` | Cập nhật nội dung bài viết / gửi duyệt lại sau khi bị từ chối. |
| `CNT-04` | `POST` | `/api/v1/blog/manage/{postId}/review` | `ADMIN` | `Admin` duyệt đăng (`PUBLISHED`) hoặc từ chối (`REJECTED` kèm lý do bắt buộc). |
| `CNT-05` | `POST` | `/api/v1/uploads/images` | `BARBER`, `STAFF`, `BM`, `ADMIN` | Upload ảnh tĩnh (sản phẩm, dịch vụ, ảnh bìa blog, avatar nhân sự) lưu vào `/uploads`. Giới hạn 5MB, chỉ nhận `.jpg/.png/.webp`. |
| `CNT-06` | `GET` | `/api/v1/notifications` | `Auth` | Danh sách thông báo trong hệ thống của người dùng hiện tại + số lượng chưa đọc. |
| `CNT-07` | `POST` | `/api/v1/notifications/{notificationId}/read` | `Auth` | Đánh dấu đã đọc 1 thông báo. |
| `CNT-08` | `POST` | `/api/v1/notifications/read-all` | `Auth` | Đánh dấu đã đọc toàn bộ thông báo của tôi. |
| `CNT-09` | `DELETE` | `/api/v1/blog/manage/{postId}` | `BARBER`, `STAFF`, `ADMIN` | Xóa bài viết Blog (`BARBER`/`STAFF` chỉ xóa bài của mình chưa `PUBLISHED`; `ADMIN` xóa mọi bài viết). |

---

## 10. Module Reports & Leaderboard — Báo cáo 2 Cấp (`Features/Reports`)

| API_ID | Method | Endpoint | Quyền | Mục đích & Ràng buộc nghiệp vụ chính |
|---|---|---|---|---|
| `RPT-01` | `GET` | `/api/v1/reports/dashboard` | `BM`, `ADMIN` | Số liệu tổng quan hôm nay / tuần / tháng cho `Branch Dashboard` (`BM`) và `Global Dashboard` so sánh các chi nhánh (`ADMIN`). |
| `RPT-02` | `GET` | `/api/v1/reports/cashflow` | `BM`, `ADMIN` | **Báo cáo Dòng tiền / Đối soát két & PayOS** — bắt buộc lọc theo **`Payments.PaidAt`** và `Payments.BranchId` (0 JOIN). |
| `RPT-03` | `GET` | `/api/v1/reports/revenue` | `BM`, `ADMIN` | **Báo cáo Doanh thu, Giá vốn COGS, Lợi nhuận gộp, Hoa hồng & Đối soát hóa đơn giảm giá voucher cuối ca** — bắt buộc lọc theo **`Bookings.CompletedAt`** và **`Orders.CreatedAt`**. |
| `RPT-04` | `GET` | `/api/v1/reports/barber-productivity` | `BM`, `ADMIN` | **Báo cáo Năng suất thợ** — bắt buộc lọc theo **`Bookings.StartAt`** và đọc thẳng cột snapshot `Bookings.CommissionAmount`. |
| `RPT-05` | `GET` | `/api/v1/reports/my-commissions` | `BARBER` | Thợ xem tổng hợp và chi tiết hoa hồng cá nhân từ các lịch `COMPLETED` của chính mình. |
| `RPT-06` | `GET` | `/api/v1/reports/leaderboard` | `BARBER`, `BM`, `ADMIN` | **Barber Leaderboard** (Tuần/Tháng, lọc theo chi nhánh hoặc toàn chuỗi): trả số lượt cắt `COMPLETED` & `% đạt KPI` so với `BARBER_MONTHLY_KPI_BOOKINGS`. **Ẩn tuyệt đối tiền hoa hồng** khi người gọi là `BARBER`. |

---

## 11. Module Admin — Quản trị Toàn Chuỗi (`Features/Admin`)

| API_ID | Method | Endpoint | Quyền | Mục đích & Ràng buộc nghiệp vụ chính |
|---|---|---|---|---|
| `ADM-01` | `GET` | `/api/v1/admin/branches` | `ADMIN` | Danh sách toàn bộ chi nhánh (gồm cả cơ sở đã đóng `IsActive = 0`). |
| `ADM-02` | `POST` | `/api/v1/admin/branches` | `ADMIN` | Tạo chi nhánh mới (`CloseTime > OpenTime`) và khởi tạo danh mục tồn kho `BranchInventories = 0`. |
| `ADM-03` | `PUT` | `/api/v1/admin/branches/{branchId}` | `ADMIN` | Cập nhật chi nhánh hoặc đóng chi nhánh (`IsActive = 0` — **chặn** nếu còn lịch `PENDING_CONFIRMATION`/`CONFIRMED`/`CHECKED_IN`/`IN_PROGRESS`). |
| `ADM-04` | `GET` | `/api/v1/admin/branch-closures` | `ADMIN` | Danh sách ngày đóng cửa / nghỉ lễ (`BranchId = NULL` là toàn chuỗi). |
| `ADM-05` | `POST` | `/api/v1/admin/branch-closures` | `ADMIN` | Tạo ngày đóng cửa (**chặn** nếu ngày đó còn lịch mở chưa xử lý theo §3.5). |
| `ADM-06` | `DELETE` | `/api/v1/admin/branch-closures/{closureId}` | `ADMIN` | Xóa ngày đóng cửa chưa diễn ra. |
| `ADM-07` | `GET` | `/api/v1/admin/categories` | `ADMIN` | Danh sách toàn bộ danh mục `Categories` (`SERVICE` / `PRODUCT`). |
| `ADM-08` | `POST` | `/api/v1/admin/categories` | `ADMIN` | Tạo danh mục mới. |
| `ADM-09` | `PUT` | `/api/v1/admin/categories/{categoryId}` | `ADMIN` | Sửa / ẩn danh mục. |
| `ADM-10` | `GET` | `/api/v1/admin/services` | `ADMIN` | Danh sách toàn bộ dịch vụ (kể cả dịch vụ đang tạm ẩn). |
| `ADM-11` | `POST` | `/api/v1/admin/services` | `ADMIN` | Tạo dịch vụ mới (**bắt buộc `DurationMinutes > 0` và là bội số của 20 phút**). |
| `ADM-12` | `PUT` | `/api/v1/admin/services/{serviceId}` | `ADMIN` | Cập nhật giá, thời lượng (bội số 20p), trạng thái hoạt động của dịch vụ. |
| `ADM-13` | `GET` | `/api/v1/admin/products` | `ADMIN` | Danh sách toàn bộ sản phẩm kèm giá vốn `CostPrice`. |
| `ADM-14` | `POST` | `/api/v1/admin/products` | `ADMIN` | Tạo sản phẩm mới (gồm `CostPrice`, giá bán) & khởi tạo dòng `BranchInventories` cho các chi nhánh. |
| `ADM-15` | `PUT` | `/api/v1/admin/products/{productId}` | `ADMIN` | Cập nhật thông tin sản phẩm, `CostPrice`, giá bán, trạng thái mở bán. |
| `ADM-16` | `POST` | `/api/v1/admin/shifts` | `ADMIN` | Tạo khung ca làm việc mới (`Shifts`). |
| `ADM-17` | `PUT` | `/api/v1/admin/shifts/{shiftId}` | `ADMIN` | Cập nhật khung ca làm việc. |
| `ADM-18` | `GET` | `/api/v1/admin/users` | `ADMIN` | Danh sách nhân sự toàn chuỗi (`STAFF`, `BARBER`, `BRANCH_MANAGER`, `ADMIN`) lọc theo chi nhánh / vai trò. |
| `ADM-19` | `POST` | `/api/v1/admin/users` | `ADMIN` | Tạo tài khoản nhân sự mới gắn `BranchId` (nếu là `BARBER`: lưu kèm `Barbers.TierLevel` và danh sách kỹ năng `BarberServices`). |
| `ADM-20` | `PUT` | `/api/v1/admin/users/{userId}` | `ADMIN` | Cập nhật nhân sự, điều chuyển `BranchId`, cập nhật `TierLevel` / `BarberServices`, hoặc cho nghỉ việc (`IsWorking = 0` — **chặn** nếu đang kẹt lịch đích danh hoặc làm thiếu Capacity; **chặn** `Admin` tự sửa vai trò/khóa chính mình). |
| `ADM-21` | `POST` | `/api/v1/admin/cancel-reasons` | `ADMIN` | Tạo lý do hủy lịch mới kèm cờ `HasViolation`. |
| `ADM-22` | `PUT` | `/api/v1/admin/cancel-reasons/{reasonId}` | `ADMIN` | Cập nhật lý do hủy lịch. |
| `ADM-23` | `GET` | `/api/v1/admin/policies` | `ADMIN` | Lấy toàn bộ **24 khóa `PolicySettings`** kèm mô tả. |
| `ADM-24` | `PUT` | `/api/v1/admin/policies` | `ADMIN` | Cập nhật giá trị các khóa `PolicySettings` (chỉ cho sửa giá trị của 24 khóa chuẩn, tự động xóa `IMemoryCache` ngay sau khi lưu). |
| `ADM-25` | `GET` | `/api/v1/admin/violations` | `ADMIN` | Danh sách lịch sử vi phạm `Violations` và danh sách khách hàng đang bị khóa đặt online toàn chuỗi. |
| `ADM-26` | `POST` | `/api/v1/admin/violations/{violationId}/excuse` | `ADMIN` | Ân xá 1 vi phạm (`IsExcused = 1`, bắt buộc ghi chú); tự động tính lại cửa sổ 90 ngày và mở khóa `BlockedUntilAt = NULL` nếu số vi phạm còn lại `< BLOCK_VIOLATION_THRESHOLD`. |
| `ADM-27` | `PUT` | `/api/v1/admin/customers/{customerId}/block-status` | `ADMIN` | Khóa hoặc gỡ khóa quyền đặt lịch online thủ công (`setBlocked`) kèm lý do. |

---

## 12. SignalR Hub — Thông báo & Hàng Đợi Thời Gian Thực (`Hubs/ReceptionHub`)

| HUB_ID | Endpoint | Quyền | Group & Sự kiện phát về Client |
|---|---|---|---|
| `HUB-01` | `/hubs/reception` | `STAFF`, `BM`, `BARBER`, `ADMIN` | - Tự động join group `branch:{BranchId}` (với nhân sự chi nhánh) và `user:{UserId}`.<br>- Server phát các event:<br>  1. `PendingBookingCreated` (rung chuông tab *"Chờ xác nhận"* ngay khi có lịch mới)<br>  2. `ReceptionBoardChanged` (cập nhật realtime khi duyệt, check-in, gán thợ, lên ghế, hoàn tất, hủy)<br>  3. `BarberAssigned` (báo cho `Barber` khi được gán khách mới hoặc đổi thợ)<br>  4. `ReceptionAlert` (cảnh báo đỏ lịch chờ duyệt quá 30p hoặc khách trễ quá Grace Period 10p/15p) |

---

## Tổng kết Danh mục
- **Tổng số Endpoints khóa cứng:** **`108` REST Endpoints** (`AUTH`: 8, `CAT`: 9, `BOOK`: 10, `REC`: 16, `PAY`: 5, `POS`: 4, `INV`: 5, `HR`: 10, `CNT`: 8, `RPT`: 6, `ADM`: 27) + **`1` SignalR Hub (`HUB-01`)**.
- **Các tính năng KHÔNG CÓ API Backend (chạy 100% ở Client theo đặc tả):**
  - Quét mặt AI gợi ý kiểu tóc `/styles` (MediaPipe Face Landmarker chạy offline tại trình duyệt, điều hướng sang `/book?serviceId=...`).
