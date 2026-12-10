# ĐẶC TẢ NGHIỆP VỤ ĐẦY ĐỦ — CHUỖI PHANTOM BARBER (V4.2 — BẢN HỢP NHẤT)

> **Phiên bản:** 4.2 — nâng cấp từ V4.1: mở luồng **`Guest` đặt lịch 1–3 người không cần đăng nhập** (lưu Cookie xem trạng thái khi F5, chống DDoS 4 lớp kèm Device Fingerprint); **hỗ trợ chọn đích danh thợ (`Barber`) hoặc *"Để tiệm sắp xếp"*** kèm phân tầng quyền lợi `Guest` vs. `Customer` (giới hạn thời lượng dịch vụ, chọn thợ `MASTER`, cơ chế giữ chỗ mềm/cứng & Grace Period); **thuật toán chia khung giờ lưới 20 phút chống phân mảnh (Pre-slotting)**; phân tầng duyệt lịch **`PENDING_CONFIRMATION`** linh hoạt qua khóa `REQUIRE_CONFIRM_FOR_CUSTOMERS`; tự động gộp `CustomerId` theo SĐT khi `Guest`/`Walk-in` đăng ký tài khoản.
> **Trạng thái tài liệu (IIBA Lifecycle):** `Verified & Approved` (sẵn sàng phát triển & nghiệm thu UAT).
> **Cơ sở dữ liệu:** **28 bảng SQL Server** (27 bảng nghiệp vụ + 1 bảng danh mục `CancelReasons`; bỏ 7 bảng Lookup tĩnh thay bằng `CHECK` constraint và gom `StaffMembers`/`BranchManagers` về `Users.BranchId`) — file chạy trực tiếp: `PhantomBarber_SQLServer_V4_2_Chain.sql`
> **Mô hình:** Website đặt lịch cắt tóc + xem sản phẩm theo chi nhánh + quầy POS bán trực tiếp, cho **một chủ sở hữu — nhiều chi nhánh (Multi-Branch)**, quản trị tập trung theo chuỗi.
> **Thay thế:** V1, V2, V3, V4.0, V4.1 và bản chốt BA. Từ đây chỉ dùng tài liệu này.

---

## 1. Phạm vi Hệ thống

### 1.1. Trong phạm vi
- **Quản trị chuỗi & chi nhánh:** nhiều chi nhánh (`Branches`), tồn kho tách riêng từng cơ sở (`BranchInventories`), giá dịch vụ – sản phẩm – chính sách dùng chung toàn chuỗi, báo cáo theo chi nhánh và tổng chuỗi.
- **Đặt lịch & điều phối hàng đợi theo chi nhánh:** chọn chi nhánh -> chọn số người (**1–3 người**) -> chọn dịch vụ (thời lượng chuẩn bội số **20 phút**) -> **chọn thợ (`Barber`) đích danh hoặc *"Để tiệm sắp xếp"*** -> chọn ngày & khung giờ theo **thuật toán lưới 20 phút chống phân mảnh (Pre-slotting)** (kiểm tra lịch trống của thợ đã chọn hoặc **sức chứa (Capacity)** chi nhánh nếu để tiệm sắp xếp; tại quầy `Staff` vẫn có thể điều phối/đổi thợ nếu khách đồng ý). Phân tầng quyền lợi giữa **`Guest` không đăng nhập** (giới hạn dịch vụ cơ bản `≤ 60 phút`, không chọn đích danh `MASTER`, giữ chỗ mềm `Soft Lock`, giữ ghế `10 phút`, lưu Cookie F5, chống DDoS 4 lớp) và **`Customer` đã xác thực** (toàn quyền chọn mọi thợ/dịch vụ dài, giữ chỗ cứng `Hard Lock`, giữ ghế `15 phút`, tự động điền & đặt lại nhanh từ lịch sử; khách quen vào thẳng `CONFIRMED`, `Guest` & `Customer` mới vào `PENDING_CONFIRMATION` chờ `Staff` gọi duyệt — điều khiển linh hoạt qua khóa `REQUIRE_CONFIRM_FOR_CUSTOMERS`; tự động gộp hồ sơ `CustomerId` theo SĐT khi `Guest`/`Walk-in` đăng ký tài khoản). **Không thu tiền cọc trước**, chống bom lịch bằng **đếm vi phạm & khóa đặt lịch online có thời hạn áp dụng toàn chuỗi**, hàng đợi `Walk-in` & đẩy khách `Walk-in` lên ghế trống khi khách hẹn hủy/đến muộn, **ghi chú kiểu tóc nội bộ của thợ (`BarberNote`) chia sẻ toàn chuỗi**.
- **Thanh toán, voucher vật lý & hoa hồng:** thu đủ 1 lần tại quầy sau khi phục vụ (`Cash` hoặc `PayOS`); giảm giá trực tiếp theo **voucher giấy do `Staff` xác nhận**; **không phát sinh luồng hoàn tiền (`Refund`)**; hoa hồng thợ **10%** tính trên doanh thu thực thu.
- **Sản phẩm, POS & kho chi nhánh:** web `/shop` chỉ trưng bày và hiển thị tồn **tại từng chi nhánh**; mua trực tiếp tại quầy (bán rồi không trả lại); sổ cái kho bất biến theo `BranchId`; quy trình **nhập hàng (`StockIn`)** theo chi nhánh.
- **Nhân sự & vận hành:** 3 bậc thợ (`JUNIOR`: Học việc / `SENIOR`: Thợ chính / `MASTER`: Master – Chủ tiệm), đăng ký ca tuần, lịch làm theo `(UserId, WorkDate, ShiftId)` cho cả `Barber` và `Staff`, đơn xin nghỉ có nút rút đơn `Pending`.
- **Nội dung & quản trị:** blog toàn chuỗi (`Staff` + `Barber` viết -> `Admin` duyệt), `PolicySettings` toàn chuỗi, báo cáo 2 cấp.
- **Gợi ý kiểu tóc bằng Quét mặt AI (`/styles`):** xử lý 100% tại máy khách (offline MediaPipe Face Landmarker), không gửi/lưu ảnh sinh trắc, kèm Phương án B (3 câu hỏi), nối trực tiếp sang `/book` điền sẵn dịch vụ.

### 1.2. Ngoài phạm vi (đã cắt có chủ đích)
- Bán ship online (`Cart`, `Checkout`, `COD`, phí vận chuyển); trả hàng sản phẩm (`refundItem`); **thu tiền cọc đặt lịch trước & hoàn tiền (`Deposit` / `Refund`)**.
- Tích điểm (`Loyalty`), đánh giá (`Review`), hotline (`PhoneBooking`), chuyển khoản thủ công (`Transfer` + biên lai).
- Tiền tip, voucher điện tử, hồ sơ kiểu tóc có ảnh chụp/thư viện ảnh, khoảng đệm dọn ghế tách rời (`TurnoverBuffer`), trần tổng lịch/ngày (bao gồm cả lịch đã hoàn thành — chỉ giữ trần lịch đang mở/ngày `MAX_OPEN_BOOKINGS_PER_DAY`), khách tự sửa dịch vụ sau khi đặt, split payment, chốt két cuối ca.
- **Điều chuyển kho có quy trình duyệt 2 bước** giữa các chi nhánh. Chuyển tay thực tế chỉ ghi nhận bằng cặp bút toán `TRANSFER_OUT` / `TRANSFER_IN` (§6.2).

---

## 2. Phân quyền Hệ thống (RBAC — 6 vai trò)

> Trong bảng `Users`, cột `Role` lưu **5 vai trò thật** (ràng buộc `CHECK (Role IN ('ADMIN', 'BRANCH_MANAGER', 'STAFF', 'BARBER', 'CUSTOMER'))`). `Guest` là trạng thái chưa đăng nhập, **không có dòng nào trong DB** — trang công khai dùng `AllowAnonymous`, không dùng role. Nhân sự chi nhánh (`BARBER`, `STAFF`, `BRANCH_MANAGER`) gắn `Users.BranchId NOT NULL`; `ADMIN` và `CUSTOMER` có `Users.BranchId IS NULL`.

| Vai trò | Phạm vi dữ liệu | Quyền & màn hình chính |
|---|---|---|
| **Guest** | Công khai toàn chuỗi *(+ lịch đang đặt của mình qua Signed Cookie)* | Xem chi nhánh, dịch vụ, danh sách thợ, sản phẩm & tồn theo chi nhánh, blog, liên hệ, **Quét mặt AI gợi ý kiểu tóc (`/styles` + Phương án B)**. **Đặt lịch online không cần đăng nhập (`/book`, 1–3 người)** với Họ tên + SĐT: giới hạn dịch vụ cơ bản (`≤ 60 phút`), chỉ chọn thợ `JUNIOR`/`SENIOR` hoặc *"Để tiệm sắp xếp"* (không chọn đích danh `MASTER`), giữ chỗ mềm (`Soft Lock`) -> vào `PENDING_CONFIRMATION` chờ `Staff` gọi duyệt, thời gian giữ ghế `10 phút`; F5/refresh vẫn thấy trạng thái lịch qua Cookie; tra cứu/hủy lịch qua Cookie hoặc `/lookup`. Khi đăng ký tài khoản cùng SĐT sẽ tự động gộp lịch sử cũ. |
| **Customer** | Toàn chuỗi (dữ liệu cá nhân) | **Quét mặt AI (`/styles`)**, đặt lịch online (`/book`, 1–3 người, không thu cọc): **toàn quyền chọn mọi bậc thợ (kể cả `MASTER`) và đặt mọi gói dịch vụ dài (`> 60 phút`)**, giữ chỗ cứng (`Hard Lock` khi `CONFIRMED`), thời gian giữ ghế linh hoạt `15 phút`, **tự động điền thông tin & đặt lại nhanh (`Re-book`)** từ lịch sử cắt. **Khách quen (`≥ 1` lịch `COMPLETED`, `0` vi phạm) vào thẳng `CONFIRMED`** (khi `REQUIRE_CONFIRM_FOR_CUSTOMERS = false`); **khách mới vào `PENDING_CONFIRMATION`** chờ `Staff` gọi duyệt. `/account/*` (`Profile`, `MyBookings`, `BookingDetail`, `Reschedule`, `Notifications`). Lịch sử vi phạm & khóa đặt online 30 ngày tính **toàn chuỗi**. |
| **Barber** | 1 chi nhánh *(+ Leaderboard ẩn hoa hồng & lịch sử `BarberNote` của khách được phân công trên toàn chuỗi)* | `BarberToday`, `BarberCalendar`, `ConsoleBookingDetail` của các lịch đã được khách chọn đích danh hoặc `Staff` phân công cho mình (kèm ghi chú kiểu tóc `BarberNote` & xem 3–5 ghi chú gần nhất của khách), xem hoa hồng cá nhân, **Barber Leaderboard** (chỉ số lượt cắt & % KPI, ẩn hoa hồng người khác), `My Shift Registration`, `My Leave Request` (gửi + rút `Pending`), `Write Blog`, `Profile`, `Notifications`. |
| **Staff** | 1 chi nhánh | `Reception` (tab **"Chờ xác nhận"** gọi duyệt/từ chối lịch `PENDING_CONFIRMATION`; quản lý hàng chờ `CHECKED_IN`; **gán thợ `assignBarber` cho lịch chưa chọn thợ / xếp hàng đợi thợ quen / đổi sang thợ rảnh nếu khách đồng ý**; đẩy `Walk-in` & hoán đổi slot khi khách trễ), `Walk-in`, `Bookings` (duyệt / check-in / sửa dịch vụ tại ghế / đánh vắng / dời lịch `byShop`), `CollectPayment` (`Cash`/`PayOS` + voucher vật lý), `POS`, `Orders` (xem), `Customers` (xem), `Inventory` (xem tồn chi nhánh), `Payments` (xem), `My Shift`, `My Leave`, `Write Blog`, `Profile`, `Notifications`. |
| **BranchManager** | 1 chi nhánh | `Branch Dashboard`, `Branch Reports`, **Barber Leaderboard** (chi nhánh mình), `Roster Management`, `Leave Approval`, **nhập hàng `StockIn`** & `adjustStock` chi nhánh mình. **Chỉ xem (read-only)** khu quầy của `Staff` *(ngoại lệ duy nhất: nhập/xác nhận giảm giá vượt trần tại quầy)*. |
| **Admin** | Toàn chuỗi | `Branch Management`, `Services`, `Products`, `Categories`, `Shifts`, **`StockIn` cho mọi chi nhánh**, `Team` (tạo & phân bổ nhân sự), `Policies`, `Blog Approval`, `Global Dashboard` & `Global Reports`, **Barber Leaderboard** (toàn chuỗi & theo chi nhánh), **duyệt `excuseViolation` & `setBlocked`**. |

### 2.1. Phân tách quyền nhạy cảm
- **Cấp quầy (`Staff`):** cầm quyền "cửa trước" khi khách liên hệ quầy (quyết định cho khách trễ giữ lịch chờ, dời lịch miễn vi phạm `byShop = true`, hoặc đánh `No-Show` sinh vi phạm), nhưng **không** có quyền xóa vi phạm đã ghi.
- **Cấp chi nhánh (`BranchManager`):** xác nhận giảm giá vượt trần tại quầy; nhập hàng & điều chỉnh kho chi nhánh mình (mọi giao dịch lưu `PerformedByUserId` + `Note` để `Admin` hậu kiểm).
- **Cấp toàn chuỗi (`Admin`):** `StockIn` cho bất kỳ chi nhánh nào, quản lý `Products.CostPrice`, hậu kiểm và ân xá vi phạm (`excuseViolation` & `setBlocked`) — cố ý không cho chi nhánh tự mở khóa khách vừa bỏ lịch ở cơ sở khác.

### 2.2. Ba cặp màn hình dễ nhầm
| Nhóm | Nhân sự | Quản lý |
|---|---|---|
| Lịch ca | `My Shift Registration` | `Roster Management` |
| Nghỉ phép | `My Leave Request` | `Leave Approval` |
| Blog | `Write Blog` | `Blog Approval` |

---

## 3. Quy tắc Đặt lịch, Chống phá & Vận hành Quầy

### 3.1. Đặt lịch Online (Hỗ trợ chọn Thợ hoặc *"Để tiệm sắp xếp"* — Nhóm 1–3 người)
- **Luồng đặt lịch `/book`:** Khách chọn `Chi nhánh (BranchId)` -> `Số người (1–3 người)` -> `Dịch vụ cho từng người (hoặc chọn chung)` -> **chọn `BarberId` đích danh hoặc *"Để tiệm sắp xếp"* (`BarberId = NULL`)** -> `Ngày & Khung giờ` -> chốt đặt. Cả **`Guest`** lẫn **`Customer`** đều được chọn `Barber` online; đến quầy `Staff` vẫn có quyền điều phối đổi sang thợ rảnh nếu thợ cũ bị trễ và khách đồng ý (§3.4).
- **Đặt nhóm 1–3 người (`GroupCode`):** Một lượt đặt cho `N` người (`1 ≤ N ≤ MAX_GROUP_SIZE`, mặc định `3`) được hệ thống tự động tách thành **`N` dòng `Bookings` độc lập** gắn chung mã `GroupCode` (VD `GRP-20261205-001`) để `Staff` nhận diện nhóm trên `Reception`, đồng thời cho phép phân bổ thợ, check-in, đánh vắng, thu tiền và tính hoa hồng 10% độc lập cho từng ghế:
  - **Đặt 1 người:** chọn 1 `BarberId` cụ thể (đủ `BarberServices`) hoặc chọn *"Để tiệm sắp xếp"* (`BarberId = NULL`).
  - **Đặt nhóm 2–3 người cùng khung giờ:** chọn riêng `BarberId` (khác nhau) cho từng người trong nhóm, hoặc chọn *"Để tiệm sắp xếp"* (`BarberId = NULL`) để hệ thống kiểm tra chi nhánh còn đủ sức chứa `≥ N` thợ rảnh ở khung giờ đó.
- **Đặt lịch `Guest` vs. `Customer` — Phân tầng quyền lợi & Xác nhận (`REQUIRE_CONFIRM_FOR_CUSTOMERS`):**

| Tiêu chí | `Guest` (Không đăng nhập) | `Customer` mới (`0` lịch `COMPLETED`) | `Customer` quen (`≥ 1` `COMPLETED`, `0` vi phạm) |
|---|---|---|---|
| **Định danh** | Họ tên + SĐT nhập tay, gắn kèm IP, Cookie & Device Fingerprint | Tài khoản đã xác thực OTP (SĐT), gắn `CustomerId` | Tài khoản đã xác thực OTP (SĐT) + uy tín lịch sử |
| **Cơ chế giữ chỗ** | **Soft Lock (Giữ chỗ mềm):** `PENDING_CONFIRMATION` chưa khóa cứng slot; sau khi duyệt `CONFIRMED`, quầy vẫn có thể ưu tiên điều phối sang thợ rảnh cùng chi nhánh vào giờ cao điểm | **Soft Lock** lúc chờ duyệt -> **Hard Lock (Giữ chỗ cứng)** sau khi `Staff` duyệt `CONFIRMED` | **Hard Lock (Giữ chỗ cứng):** khóa độc quyền đúng khung giờ và thợ đã chọn ngay khi đặt |
| **Quyền chọn Thợ** | Chọn `JUNIOR` / `SENIOR` hoặc *"Để tiệm sắp xếp"* (yêu cầu đăng nhập nếu muốn đặt đích danh **`MASTER`**) | Toàn quyền chọn mọi bậc thợ (kể cả `MASTER`) hoặc *"Để tiệm sắp xếp"* | Toàn quyền chọn mọi bậc thợ (kể cả `MASTER`) hoặc *"Để tiệm sắp xếp"* |
| **Giới hạn Dịch vụ** | Các dịch vụ/combo cơ bản có tổng thời lượng **`≤ GUEST_MAX_DURATION_MINUTES` (60 phút)**; gói uốn/nhuộm dài `> 60 phút` yêu cầu đăng nhập | Toàn quyền đặt mọi gói dịch vụ (kể cả gói dài `60–120+ phút`) | Toàn quyền đặt mọi gói dịch vụ (kể cả gói dài `60–120+ phút`) |
| **Hạn mức lịch mở** | Tối đa **1** lịch/nhóm mở (`1–3` người) trên toàn chuỗi theo SĐT; nhóm `≥ 2` người bắt buộc `Staff` gọi xác nhận kỹ | Tối đa **1** lịch/nhóm mở (`NEW_CUSTOMER_MAX_OPEN`) | Tối đa **2** lịch/nhóm/ngày (`MAX_OPEN_BOOKINGS_PER_DAY`) & **3** lịch/nhóm toàn chuỗi (`MAX_TOTAL_OPEN_BOOKINGS`) |
| **Xác nhận lịch** | Luôn vào **`PENDING_CONFIRMATION`** chờ `Staff` gọi duyệt (0đ phí SMS); lưu HttpOnly Signed Cookie để F5 vẫn xem/hủy được | Vào **`PENDING_CONFIRMATION`** chờ `Staff` gọi duyệt lần đầu (chống bom lịch tài khoản mới) | **Vào thẳng `CONFIRMED`** khi `REQUIRE_CONFIRM_FOR_CUSTOMERS = false` (mặc định); vào `PENDING_CONFIRMATION` nếu `Admin` bật `true` |
| **Giữ ghế khi trễ (`Grace Period`)** | Nghiêm ngặt **`10 phút`** (`NOSHOW_ALERT_MINUTES`); quá hạn cảnh báo đỏ `Staff` gọi ngay, ưu tiên đẩy `Walk-in` lên ghế nếu không liên lạc được | Linh hoạt **`15 phút`** (`GRACE_PERIOD_CUSTOMER_MINUTES`); hỗ trợ `Staff` lùi slot nhanh nếu khách báo trễ | Linh hoạt **`15 phút`** (`GRACE_PERIOD_CUSTOMER_MINUTES`); ưu tiên giữ thợ/slot trước khi điều phối |
| **Cá nhân hóa** | Không xem lịch sử cũ; chỉ xem lịch đang mở qua Cookie hoặc `/lookup` | Tự động điền Họ tên/SĐT, nhận thông báo nhắc lịch | Tự động điền thông tin, xem lịch sử dịch vụ & **đặt lại nhanh 1 chạm (`Re-book`)** chi nhánh/dịch vụ/thợ quen *(vẫn ẩn tuyệt đối `BarberNote` nội bộ)* |

  - **Tự động gộp `CustomerId` theo SĐT khi `Guest`/`Walk-in` đăng ký tài khoản:** Khi khách từng đặt kiểu `Guest` hoặc `Walk-in` với một SĐT quyết định đăng ký tài khoản bằng chính SĐT đó (đã xác thực OTP), hệ thống tự **liên kết bản ghi `Customers` cũ (`UserId = NULL -> @NewUserId`)** thay vì tạo dòng `Customers` mới. Khách kế thừa ngay toàn bộ lịch sử cắt tóc, `BarberNote`, hạn mức khách quen (nếu đã có `≥ 1` lịch `COMPLETED`), đồng thời chặn kẽ hở đăng ký tài khoản mới cùng SĐT để "tẩy trắng" lịch sử vi phạm.
- **Thuật toán chia khung giờ (Lưới 20 phút & Pre-slotting chống phân mảnh) và Sức chứa (Capacity):**
  - **Đơn vị lưới cơ sở (`SLOT_BASE_UNIT_MINUTES = 20` phút):** Giao diện chọn giờ (UI Grid) chia theo 3 hàng cố định đại diện các mốc phút trong giờ (`:00`, `:20`, `:40` — VD `09:00`, `09:20`, `09:40`...). Thời lượng mọi dịch vụ (`Services.DurationMinutes`) chuẩn hóa là **bội số của 20 phút** (`k × 20`: lẻ `20p`, cắt gội cơ bản `40p`, uốn/nhuộm/phục hồi `60–120p`). Thời lượng lịch `EndAt = StartAt + SUM(BookingServices.DurationMinutes)` là mức ước tính trung bình, không có khoảng đệm dọn ghế tách riêng.
  - **Cơ chế Pre-slotting & Tái tính toán động (Anti-Fragmentation):** Ngay cả khi lịch thợ trong ngày đang trống 100%, hệ thống **không** mở tự do toàn bộ các ô `20 phút` để tránh phát sinh khe trống lẻ `20 phút` chết không thể khai thác.
    - Với gói phổ biến `D = 40 phút`, hệ thống dựng sẵn nhịp nhảy nối đuôi `40 phút` (`09:00 -> 09:40 -> 10:20 -> 11:00 -> 11:40...`) và đánh dấu **Khóa (Disabled)** các mốc xen giữa (`09:20`, `10:00`, `10:40`...).
    - **Tái tính toán động (Dynamic Recalculation):** Lưới slot tự động tính lại ngay khi khách thay đổi tổng thời lượng $D$ (VD thêm dịch vụ lẻ `20 phút` nâng tổng lên `60 phút` -> mở khóa mốc `10:00`), hoặc khi trong ngày đã có lịch độ dài khác làm dịch chuyển mốc kết thúc của thợ.
  - **Quy tắc thời gian & không trùng lịch:**
    - Đặt trước tối thiểu **30 phút** (`MIN_BOOKING_LEAD_MINS`), tối đa **14 ngày** (`MAX_ADVANCE_BOOKING_DAYS`).
    - **Không đặt trùng giờ theo `CustomerId`** (1 SĐT/tài khoản không thể đặt 2 nhóm/lịch chồng giờ nhau, kể cả khác chi nhánh).
    - Khung giờ `[StartAt, EndAt]` phải nằm trọn trong giờ mở cửa chi nhánh và trong ca làm việc (`Shifts` — giờ nghỉ trưa biểu diễn bằng tách ca).
  - **3 điều kiện để một khung giờ $T_{start}$ (tổng thời lượng $D$) ở trạng thái Mở (Available):**
    1. **Nếu khách chọn đích danh `BarberId`:**
       - Toàn bộ các block `20 phút` trong $[T_{start}, T_{start} + D)$ thuộc ca làm việc của thợ đó (`IsWorking = 1`, cùng `BranchId`, đủ `BarberServices`) và **không trùng** với lịch `CONFIRMED` / `CHECKED_IN` / `IN_PROGRESS` nào của thợ đó.
       - **Chống phân mảnh phía trước:** Khoảng trống liền trước $T_{start}$ (tính từ mốc kết thúc lịch trước hoặc đầu ca) phải bằng `0` hoặc **`≥ MIN_SLOT_GAP_MINUTES` (`40 phút`)**.
       - **Chống phân mảnh phía sau:** Khoảng trống liền sau $T_{start} + D$ (tính đến mốc bắt đầu lịch kế tiếp hoặc cuối ca) phải bằng `0` hoặc **`≥ MIN_SLOT_GAP_MINUTES` (`40 phút`)**.
       - *(Ngoại lệ cho dịch vụ lẻ `D = 20 phút`: cho phép khớp vào khe trống đúng `20 phút` đã tồn tại thực tế để tận dụng thời gian trống; luồng `Walk-in` tại quầy không bị chặn bởi Pre-slotting).*
    2. **Nếu khách chọn *"Để tiệm sắp xếp"* (`BarberId = NULL`):** tại mọi block `20 phút` trong $[T_{start}, T_{start} + D)$, tổng số thợ `IsWorking = 1` của chi nhánh có ca làm phủ kín khung giờ đó và đáp ứng đủ `BarberServices` phải **`≥` tổng số ghế đang được giữ (`CONFIRMED` / `CHECKED_IN` / `IN_PROGRESS`, gồm cả lịch đã chọn thợ lẫn lịch chưa gán thợ) + số người khách đang đặt**; đồng thời ưu tiên hiển thị các mốc $T_{start}$ có ít nhất $N$ thợ thỏa điều kiện chống phân mảnh trên.
    3. Với lịch ở `PENDING_CONFIRMATION` (giữ chỗ mềm `Soft Lock`), hệ thống **luôn kiểm tra lại điều kiện còn chỗ** (lịch trống của `BarberId` đã chọn hoặc Capacity chi nhánh) tại thời điểm `Staff` bấm **Duyệt -> `CONFIRMED`**.
  - **Một ghế — một thợ thực hiện trọn gói:** 1 dòng `Booking` (1 khách) có thể gồm nhiều dịch vụ (`BookingServices`), nhưng khi lên ghế do **1 `BarberId` duy nhất** thực hiện liên tiếp; chỉ phân bổ cho thợ có đủ tất cả dịch vụ đó trong **`BarberServices`**.

### 3.2. Chống DDoS / Spam cho `Guest` & Khóa đặt online khi vi phạm (không thu cọc — toàn chuỗi)
Hệ thống **không thu tiền cọc** khi đặt lịch. Để bảo vệ cả API lẫn quầy duyệt của `Staff` khỏi DDoS/lịch ảo và chống bom lịch, áp dụng 2 cơ chế song song:

1. **Bốn tầng chống DDoS & Spam cho luồng `Guest` (không cần đăng nhập, 0đ phí SMS):**
   - **Tầng 1 (Edge/Mạng):** Cloudflare WAF & Rate Limit chặn flood L3/L4/L7 trước khi vào server.
   - **Tầng 2 (Chống Bot tại Form):** Bắt buộc **Cloudflare Turnstile** (hoặc CAPTCHA tương đương) + Honeypot field trên form `/book` của `Guest`.
   - **Tầng 3 (Rate Limit Backend theo IP + Cookie + Device Fingerprint):** Tối đa **3 lượt gửi / 15 phút / (IP hoặc Device Fingerprint)** và **5 lượt / ngày / (IP hoặc Device Fingerprint)** (chống lách bằng cách đổi mạng 4G/WiFi hoặc mở tab ẩn danh); chặn gửi mới nếu trình duyệt đang giữ Cookie có lịch `PENDING_CONFIRMATION` / `CONFIRMED`.
   - **Tầng 4 (Ràng buộc theo SĐT & Quyền chặn của `Staff`):** 1 `GuestMobilePhone` chỉ được giữ tối đa **1 lịch/nhóm đang mở** toàn chuỗi; nếu SĐT đang bị khóa (`BlockedUntilAt > NOW`) -> chặn ngay. Trên tab **"Chờ xác nhận"**, `Staff` có nút **1 chạm `Duyệt` / `Từ chối (Spam / Không nghe máy)`**; nếu SĐT `Guest` đã có `≥ 1` lịch `COMPLETED` và `0` vi phạm thì hệ thống gắn nhãn xanh *"Khách quen"* để `Staff` duyệt nhanh.
2. **Khóa đặt lịch online có thời hạn theo `CustomerId` (áp dụng toàn chuỗi cho cả `Customer` & `Guest` theo SĐT):**
   Cửa sổ vi phạm: `VIOLATION_WINDOW_DAYS = 90` ngày.

| Số vi phạm chưa được miễn (trong 90 ngày) | Xử lý trên hệ thống | Trạng thái đặt lịch online |
|---|---|---|
| 0 | Đặt lịch bình thường | Cho phép (`Customer` quen -> `CONFIRMED` khi `REQUIRE_CONFIRM_FOR_CUSTOMERS = false`; `Guest` & `Customer` mới -> `PENDING_CONFIRMATION`) |
| 1 | Hiện cảnh báo nhắc nhở rõ trên màn đặt lịch kế tiếp (khoan dung 1 lần sự cố) | Cho phép |
| **≥ 2** (`BLOCK_VIOLATION_THRESHOLD`) | **Tự động khóa quyền đặt lịch online cố định `30` ngày** (`BLOCK_DURATION_DAYS = 30`, lưu mốc mở tại `Customers.BlockedUntilAt`) | **Chặn đặt online** (`isBlocked`) |

- **Quyền lợi khi đang bị khóa đặt online:** Khách vẫn xem lịch sử bình thường và **vẫn được đến trực tiếp tiệm cắt theo luồng `Walk-in`** (tiệm không mất khách thật). Mở khóa sớm liên hệ **`Admin`** (`excuseViolation` / `setBlocked`); hoặc tự gỡ khi qua `Customers.BlockedUntilAt`.
- **Ai quyết định ghi vi phạm:**
  1. **Tại quầy / qua điện thoại (`Staff` quyết định):** Từ chối lịch `Guest` ở `PENDING_CONFIRMATION` (do không nghe máy / số ảo) **không** ghi vi phạm cho SĐT bị mạo danh. Với lịch đã `CONFIRMED`, hệ thống không tự phạt khi khách trễ giờ; `Staff` liên hệ khách để giữ lịch, dời lịch miễn vi phạm (`byShop = true`), hủy không vi phạm, hoặc bấm `markNoShowManual` / hủy có vi phạm khi khách bùng lịch thực sự (§3.4).
  2. **Khách tự bấm hủy trên App/Web (tự động theo mốc giờ):** Chỉ áp dụng cho lịch đã `CONFIRMED`: hủy sát giờ `< 120 phút` (`LateCancel`) hoặc lạm dụng hủy miễn phí quá 3 lần/30 ngày (`AbuseCancel`) -> tự ghi 1 vi phạm (§3.3). Hủy khi còn ở `PENDING_CONFIRMATION` luôn miễn phí, không vi phạm.
- OTP (đăng ký/đăng nhập `Customer`): cooldown 60s, tối đa 5 OTP/ngày/SĐT & IP, kèm CAPTCHA; sai mật khẩu/OTP 5 lần khóa 5 phút.

### 3.3. Đổi lịch, Hủy lịch & Đổi ý dịch vụ tại ghế
- **Phạm vi Đổi lịch (`Reschedule`):** Chỉ cho phép đổi **Ngày / Giờ** trong cùng `BranchId` (giữ nguyên `BarberId` đã chọn hoặc chuyển sang *"Để tiệm sắp xếp"* nếu thợ đó bận ở khung giờ mới, và kiểm tra lại lịch trống/Capacity); **không đổi `BranchId` và không đổi danh sách dịch vụ** trên màn đổi lịch (khách muốn đổi chi nhánh hoặc đổi dịch vụ trước khi đến tiệm thì hủy lịch cũ và đặt lịch mới).
- **Giới hạn chống lách luật hủy muộn:** Tối đa **`MAX_RESCHEDULES_PER_BOOKING = 2` lần khách tự đổi trên mỗi Booking** (ngăn hành vi cứ trước 121 phút lại đẩy lịch sang tuần sau liên tục). `Staff` dời lịch giúp khách (`byShop = true`) không bị chặn bởi trần này.
- **Mốc thời gian Đổi lịch:** Khách tự đổi trên web/app cần trước **≥ 120 phút** (`FREE_CANCEL_MINUTES`), giữ nguyên `UnitPrice` lúc đặt; **chặn khách tự đổi khi `< 120 phút`** (muốn đổi sát giờ phải gọi chi nhánh để `Staff` xử lý qua `byShop = true` — bắt buộc nhập lý do, không sinh vi phạm, lưu vết trực tiếp trên `Bookings` qua 3 cột `RescheduledByUserId`, `RescheduledAt`, `RescheduleReason` để `BranchManager` hậu kiểm, không tạo bảng `AuditLogs`).
- **Sửa / gọi thêm dịch vụ tại ghế (chỉ `Staff`):** Khách không tự sửa dịch vụ trên web/app, nhưng khi lịch đang ở **`CHECKED_IN` hoặc `IN_PROGRESS`**, `Staff` được phép thêm/bớt dịch vụ trong `BookingServices` theo yêu cầu thực tế tại ghế (nếu đã gán thợ thì kiểm tra thợ đó có kỹ năng trong `BarberServices`) trước khi bấm *"Thu tiền & Hoàn tất"*.
- **Hủy — khách tự hủy trên web/app (qua tài khoản hoặc Cookie / `/lookup`):**
  - Đang ở `PENDING_CONFIRMATION`: hủy tự do, không vi phạm.
  - Đang ở `CONFIRMED`, còn **≥ 120 phút:** miễn phí, không vi phạm. Tối đa **3 lần hủy miễn phí / 30 ngày** (`MAX_FREE_CANCELS_30D`); từ lần thứ 4 ghi 1 vi phạm `AbuseCancel`.
  - Đang ở `CONFIRMED`, còn **< 120 phút:** hiện hộp thoại cảnh báo rõ hậu quả vi phạm và gợi ý gọi chi nhánh nếu muốn xin dời giờ; nếu khách vẫn xác nhận hủy -> ghi 1 vi phạm `LateCancel`.
- **Hủy tại quầy (`Staff`/`Admin`), theo `CancelReasons.HasViolation`:**
  - **Không vi phạm (`HasViolation = 0`):** lỗi tiệm, quá tải đột xuất, từ chối `PENDING_CONFIRMATION` (không nghe máy/spam), khách gọi báo sự cố chính đáng, bất khả kháng — bắt buộc ghi lý do.
  - **Có vi phạm (`HasViolation = 1`):** khách báo hủy sát giờ không lý do chính đáng, vắng mặt (`NO_SHOW`).

### 3.4. Duyệt lịch chờ xác nhận, Check-in, Điều phối Thợ tại quầy & Xử lý khách đến muộn
- **Duyệt lịch chờ xác nhận (`PENDING_CONFIRMATION -> CONFIRMED`):** Màn `Reception` có tab **"Chờ xác nhận"** báo chuông realtime cho `Staff` gọi điện xác nhận các lịch `PENDING_CONFIRMATION` (`Guest`, `Customer` mới, hoặc toàn bộ `Customer` khi bật `REQUIRE_CONFIRM_FOR_CUSTOMERS = true`). Khi bấm **Duyệt**, hệ thống kiểm tra lại lịch trống của `BarberId` (nếu khách chọn đích danh) hoặc Capacity chi nhánh tại khung giờ đó (nếu vừa hết chỗ/kẹt thợ, `Staff` thỏa thuận đổi giờ hoặc chuyển sang *"Để tiệm sắp xếp"* ngay cho khách trước khi duyệt). Sau `GUEST_CONFIRM_EXPIRE_MINUTES = 30` phút trong giờ mở cửa chưa xử lý -> hiện cảnh báo đỏ nhắc `Staff`.
- **Check-in & Điều phối Thợ tại quầy (`Reception Queue`):**
  - Check-in mở trong vòng **60 phút trước giờ hẹn** (cho phép sớm hơn nếu chi nhánh đang còn ghế trống). Mọi lịch ở trạng thái **`CHECKED_IN`** (gồm khách `Booking` đã tới tiệm và khách `Walk-in`) tạo thành **hàng chờ phục vụ tại quầy**.
  - **Phân bổ & điều phối thợ tại quầy:**
    1. **Khách đã chọn đích danh `BarberId` khi đặt online:** hệ thống giữ sẵn `BarberId` đó từ `CONFIRMED` sang `CHECKED_IN` và `IN_PROGRESS` (`Hard Lock` cho `Customer` đã xác thực). Nếu đến giờ cắt thợ đó đang bị trễ khách trước và khách không muốn đợi thêm -> `Staff` bấm **1 chạm đổi `BarberId` sang thợ rảnh** (`assignBarber`) và đưa lên ghế ngay (`IN_PROGRESS`), gửi thông báo cho thợ cũ/thợ mới. Với lịch **`Guest`** (giữ chỗ mềm `Soft Lock`), vào giờ cao điểm `Staff` có thể chủ động đề xuất chuyển sang thợ rảnh cùng chi nhánh để bảo vệ slot `Hard Lock` của `Customer` quen.
    2. **Khách chọn *"Để tiệm sắp xếp"* (`BarberId = NULL`) hoặc `Walk-in`:** `Staff` chọn 1 thợ đang rảnh tay (đáp ứng đủ `BarberServices`) -> gán `BarberId` và bấm **`IN_PROGRESS`** lên ghế ngay; hoặc nếu đến quầy khách mới xin đợi thợ quen thì `Staff` gán trước `BarberId` ngay trên trạng thái **`CHECKED_IN`** để đưa vào hàng đợi riêng của thợ đó.
- **Hệ thống KHÔNG BAO GIỜ tự hủy lịch `CONFIRMED`** và không tự sinh vi phạm khi quá giờ hẹn.
- **Khi lịch hôm nay bị `CANCELLED` hoặc `NO_SHOW`:** Suất ghế (Capacity) nhả trống ngay lập tức; màn `Reception` gợi ý để `Staff` **1 chạm đẩy khách đang chờ (`CHECKED_IN` — ưu tiên khách `Walk-in` chờ lâu nhất phù hợp `BarberServices`) lên ghế phục vụ ngay (`IN_PROGRESS`)**, đồng thời tự động cập nhật lại `StartAt` / `BarberId` thực tế.
- **Quá giờ hẹn chưa check-in (Grace Period phân tầng: `Guest` = `NOSHOW_ALERT_MINUTES = 10` phút; `Customer` đã xác thực = `GRACE_PERIOD_CUSTOMER_MINUTES = 15` phút):** Hệ thống cảnh báo trên màn `Reception` (cảnh báo sớm hơn cho `Guest` để bảo vệ ghế), `Staff` gọi điện cho khách và quyết định **1 trong 3 hướng**:
  1. **Khách xin đến muộn (vẫn giữ lịch, không phạt vi phạm — nguyên tắc *"khách trễ mất ưu tiên giờ gốc nhưng được giữ lịch trong ngày"*):**
     - `Staff` đẩy khách `Walk-in` đang ngồi chờ (`CHECKED_IN`) lên ghế cắt trước ngay (`IN_PROGRESS`), đồng thời lùi `StartAt` của khách hẹn xuống khung giờ trống kế tiếp (`byShop = true`, miễn vi phạm).
     - **Bảo vệ khách đúng hẹn phía sau:** Nếu khung giờ lùi xuống đã kín sức chứa (Capacity) bởi các khách `Booking` đúng hẹn phía sau, hệ thống cảnh báo để `Staff` hẹn khách trễ sang khung giờ kế tiếp còn sức chứa hoặc đưa vào hàng chờ `CHECKED_IN` khi tới tiệm để ghép ngay vào ghế trống đầu tiên.
  2. **Khách xin dời sang buổi/ngày khác hoặc hủy chính đáng:** `Staff` dời lịch (`byShop = true`) hoặc hủy với lý do `HasViolation = 0` -> **không vi phạm**, nhả ngay sức chứa cho khách khác.
  3. **Khách không nghe máy / bùng lịch:** `Staff` bấm `markNoShowManual` -> chuyển sang `NO_SHOW`, **ghi 1 vi phạm**, và đẩy khách `Walk-in` đang chờ lên ghế trống.
- **Lịch tồn chưa chốt cuối ngày:** có bộ lọc cảnh báo để `Staff` đóng dứt điểm các lịch treo trước khi hết ngày.
- **Ghi chú kiểu tóc nội bộ của thợ (`Bookings.BarberNote` — 0 bảng mới):**
  - Thêm 1 cột `BarberNote NVARCHAR(500) NULL` trên bảng `Bookings` (chỉ text thuần, **không** upload ảnh).
  - **Quyền ghi/sửa:** Chỉ `Barber` đứng tên `Booking.BarberId` của lịch đó được nhập/sửa `BarberNote` trên `ConsoleBookingDetail` khi lịch ở `IN_PROGRESS` hoặc trong vòng **24 giờ sau `CompletedAt`** (khóa sửa sau 24 giờ để bảo toàn lịch sử).
  - **Quyền xem & chia sẻ toàn chuỗi:** Khi khách quay lại (kể cả khác chi nhánh hoặc do `Staff` gán thợ khác), hệ thống tự hiển thị **3–5 lịch `COMPLETED` gần nhất có `BarberNote IS NOT NULL`** của `CustomerId` đó (kèm ngày cắt, dịch vụ, tên thợ) cho `Barber` phụ trách lịch mới, `Staff`, `BranchManager` và `Admin`.
  - **Ẩn tuyệt đối với khách hàng (`Customer` / `Guest`):** `BarberNote` là ghi chú kỹ thuật nội bộ, không trả về trên bất kỳ API/màn hình nào của khách. Với khách `Guest` / `Walk-in`, lịch sử ghi chú tự động nối tiếp theo `GuestMobilePhone` (`CustomerId`).

### 3.5. Thiếu thợ đột xuất / quá tải ca làm (3 phương án, theo thứ tự)
Với lịch chọn **"Để tiệm sắp xếp" (`BarberId = NULL`)**, nếu 1 thợ nghỉ đột xuất mà chi nhánh vẫn còn đủ sức chứa (Capacity) thì `Staff` tự phân bổ sang các thợ còn lại mà **không cần làm phiền khách**. Với lịch khách đã **chọn đích danh thợ bị nghỉ đột xuất**, hoặc khi rút thợ làm **sức chứa còn lại `<` số lịch đã nhận**, `Staff`/`BranchManager` xử lý theo 3 phương án:
1. **Điều phối nội bộ / đổi thợ cùng chi nhánh:** gọi khách xin phép chuyển sang thợ khác cùng `BranchId` đủ điều kiện `BarberServices` (hoặc bổ sung thợ tăng ca tạm vào ca làm).
2. **Dời giờ / chờ thêm:** gọi khách thỏa thuận dời giờ, chỉ `Staff`/`Admin` thao tác với cờ `byShop = true` (**miễn luật 120 phút**, bắt buộc ghi lý do, không vi phạm).
3. **Hủy lịch:** chọn lý do lỗi tiệm / thiếu thợ (`HasViolation = 0`, không vi phạm) và thông báo xin lỗi khách.

> Tránh dùng chữ "3 nhánh" trong tài liệu để không lẫn với "chi nhánh".

### 3.6. Luồng Walk-in tại quầy
- `Staff` tạo lịch trực tiếp (`BookingSource = 'WALK_IN'`), vào thẳng trạng thái **`CHECKED_IN`** (nằm trong hàng chờ tại quầy — có thể gắn `BarberId` nếu khách xin đợi thợ quen, hoặc để `NULL` chờ thợ đầu tiên rảnh) hoặc **`IN_PROGRESS`** (nếu lên ghế ngay, bắt buộc có `BarberId`), **miễn luật đặt trước 30 phút** (`MIN_BOOKING_LEAD_MINS`).
- `Bookings.CustomerId` luôn `NOT NULL`: dùng `CustomerId` của tài khoản thành viên (kể cả tài khoản đang bị khóa đặt online), hoặc hệ thống tạo/tái sử dụng bản ghi khách vãng lai trong bảng `Customers` (`UserId = NULL`, bắt buộc `GuestFullName` + `GuestMobilePhone`).
- **Không** tính vào trần `MAX_TOTAL_OPEN_BOOKINGS` / `MAX_OPEN_BOOKINGS_PER_DAY` của khách.
- Vẫn áp dụng đủ: kiểm tra ca thợ & `BarberServices`, không chồng khung giờ đang phục vụ của thợ được gán, tính **hoa hồng 10%** khi `Completed`.

### 3.7. Ma trận trạng thái `Bookings.Status` (7 trạng thái)
| Trạng thái | `BarberId` | Ý nghĩa | Đường vào / chuyển tiếp hợp lệ |
|---|---|---|---|
| `PENDING_CONFIRMATION` | `NULL` hoặc `BarberId` (nếu khách chọn đích danh) | **Soft Lock (Giữ chỗ mềm):** Lịch `Guest` / `Customer` mới (hoặc toàn bộ `Customer` khi `REQUIRE_CONFIRM_FOR_CUSTOMERS = true`) chờ `Staff` gọi điện xác nhận | `-> CONFIRMED` (`Staff` bấm duyệt sau khi check lịch thợ/Capacity); `-> CANCELLED` (`Staff` từ chối spam/không nghe máy hoặc khách tự hủy) |
| `CONFIRMED` | `NULL` hoặc `BarberId` (nếu khách chọn đích danh) | Lịch đã xác nhận (**Hard Lock** với `Customer` đã xác thực; `Guest` vẫn cho phép quầy điều phối thợ linh hoạt giờ cao điểm) | `-> CHECKED_IN` (`Staff`); `-> CANCELLED` (khách/`Staff`/`Admin`); `-> NO_SHOW` (`Staff` bấm `markNoShowManual`) |
| `CHECKED_IN` | `NULL` hoặc `BarberId` (đã chọn online hoặc đợi thợ quen) | Khách đã đến tiệm đang ngồi chờ (Booking đã check-in hoặc Walk-in vừa tạo) | `-> IN_PROGRESS` (`Staff` gán/giữ `BarberId` bắt buộc & đưa lên ghế — cho phép đổi sang thợ rảnh nếu khách đồng ý); `-> CANCELLED` (`Staff`/`Admin`) |
| `IN_PROGRESS` | **`NOT NULL`** | Đang thực hiện dịch vụ tại ghế | `-> COMPLETED` (`Staff` bấm **Thu tiền & Hoàn tất** khi đã thu đủ tiền; nếu PayOS lỗi thì giữ `IN_PROGRESS` để tạo lại link hoặc thu `Cash` ngay tại quầy); `-> CANCELLED` (hủy giữa chừng bất khả kháng — chỉ `Staff`/`Admin`, bắt buộc lý do, hoa hồng `= 0`, không thu tiền) |
| `COMPLETED` | **`NOT NULL`** | Đã hoàn thành **và** đã thu đủ tiền (trạng thái cuối) | Ghi `CompletedAt`, snapshot hoa hồng `CommissionAmount` cho `BarberId` |
| `CANCELLED` | `NULL` / `BarberId` | Đã hủy (trạng thái cuối) | Ghi `CancelledAt`, `CancelReasonId`; ghi 1 vi phạm nếu hủy từ `CONFIRMED` với `HasViolation = 1` (hoặc vượt trần hủy miễn phí 30 ngày) |
| `NO_SHOW` | `NULL` / `BarberId` | Khách vắng mặt không báo (trạng thái cuối) | Ghi `CancelledAt`, ghi 1 vi phạm |

---

## 4. Quy tắc Đặc thù của Chuỗi

1. **Đặt lịch theo chi nhánh.** Bắt buộc chọn `BranchId` trước khi chọn dịch vụ/giờ. Phân bổ thợ (`assignBarber`) và xếp `Walk-in` chỉ trong cùng một `BranchId`.
2. **Vi phạm & khóa đặt lịch online áp dụng toàn chuỗi** theo `CustomerId` (§3.2), không tách riêng theo chi nhánh.
3. **Tồn kho tách biệt từng chi nhánh.** `Products` là danh mục chuẩn toàn chuỗi; mỗi chi nhánh giữ tồn riêng ở `BranchInventories (BranchId, ProductId, StockQuantity)`.
4. **`StockQuantity` là bản chiếu, không phải nguồn sự thật.** Sổ cái `InventoryTransactions` là nguồn duy nhất; `StockQuantity` cập nhật trong cùng transaction; lệch thì dựng lại từ sổ cái.
5. **Lịch ca & nghỉ phép theo chi nhánh.** `WeeklyRosters`, `WorkSchedules`, `LeaveRequests` đều gắn `BranchId`.
6. **`BranchId` trên toàn bộ bảng vận hành là phi chuẩn hoá có chủ đích** (`Bookings`, `Orders`, `Payments`, `WorkSchedules`, `LeaveRequests`, `InventoryTransactions`) để phân luồng quyền chi nhánh và chạy báo cáo trực tiếp không phải `JOIN` vòng. Trên `Payments` bắt buộc thêm **CHECK Exclusive Arc** (`(BookingId IS NOT NULL AND OrderId IS NULL) OR (BookingId IS NULL AND OrderId IS NOT NULL)`).
7. **Báo cáo 2 cấp.** `BranchManager` xem chi nhánh mình; `Admin` xem từng chi nhánh và tổng hợp so sánh.
8. **Đóng chi nhánh hoặc cho thợ nghỉ việc chỉ tắt hoạt động, không xoá dữ liệu.** `Branches.IsActive = 0` = đóng **vĩnh viễn**; khi đóng chi nhánh, hệ thống **chặn thao tác nếu còn lịch `PENDING_CONFIRMATION` / `CONFIRMED` / `CHECKED_IN` / `IN_PROGRESS`**. Khi tắt `Barbers.IsWorking = 0`, chặn nếu thợ đang có lịch `PENDING_CONFIRMATION` / `CONFIRMED` / `CHECKED_IN` / `IN_PROGRESS` gắn đích danh `BarberId` đó, hoặc việc rút thợ làm sức chứa (Capacity) của ca còn lại nhỏ hơn số lịch đã nhận.

### 4.1. Giờ mở cửa & ngày đóng cửa
- Mỗi chi nhánh có `OpenTime` / `CloseTime` trên `Branches`, áp dụng **chung mọi ngày trong tuần**. Ràng buộc `CloseTime > OpenTime` — **không hỗ trợ lịch qua đêm**; cần phục vụ xuyên đêm thì tách 2 ca.
- **Khung giờ đặt được = giao của 3 điều kiện:** trong `[OpenTime, CloseTime]`, nằm trong ca làm việc của chi nhánh (không vắt qua nghỉ trưa) và còn sức chứa (Capacity) thợ đủ `BarberServices`.
- Lịch phải **kết thúc không trễ hơn `CloseTime`** (`EndAt ≤ CloseTime`). VD đóng 20:00, lịch ước tính 40 phút phải bắt đầu muộn nhất lúc 19:20.
- **Ngày đóng cửa / nghỉ lễ:** bảng `BranchClosures (BranchId, ClosureDate, Reason)`; `BranchId = NULL` = nghỉ **toàn chuỗi**. Ngày đó không nhận đặt lịch, không nhận `Walk-in`, không xếp ca, không mở `POS`.
- **Tạo ngày đóng cửa khi đã có lịch:** **chặn tạo** nếu còn lịch `PENDING_CONFIRMATION` / `CONFIRMED` / `CHECKED_IN` / `IN_PROGRESS`; phải xử lý lịch trước theo 3 phương án §3.5.
- Check-in, thu tiền, `POS` chỉ trong giờ mở cửa; khách đến sau giờ đóng do `Staff` xử lý thủ công, **không tự sinh vi phạm**.
- Giờ mở cửa hiển thị công khai ở trang chi nhánh và bước chọn khung giờ.

---

## 5. Thanh toán, Giảm giá & Hoa hồng

### 5.1. Thanh toán (Thu đủ 1 lần tại quầy — Không cọc, Không hoàn tiền)
- **Chỉ 2 phương thức:** `Cash`, `PayOS` (VietQR). Không COD, không chuyển khoản thủ công.
- **Mục đích thanh toán sử dụng thực tế:** `BOOKING` (hoặc giữ mã lookup `BALANCE` cho thanh toán toàn bộ hóa đơn dịch vụ khi hoàn tất) và `POS` (bán lẻ sản phẩm tại quầy). Không thu `DEPOSIT`, không phát sinh `REFUND` (vì dịch vụ chỉ thu tiền sau khi làm xong tại ghế và sản phẩm POS bán rồi không trả lại).
- **Thời điểm thu tiền dịch vụ:** chỉ thu khi `Staff` thực hiện bước **"Thu tiền & Hoàn tất"** chuyển lịch `IN_PROGRESS -> COMPLETED`.

### 5.2. Voucher vật lý (nhập tay có kiểm soát)
- `Staff` nhận voucher giấy, **kiểm tra bằng mắt**, thu và lưu tờ voucher, nhập **số tiền giảm + lý do** vào hóa đơn (`Bookings` / `Orders`).
- Hệ thống **không lưu seri voucher**, **không** có bảng `Promotions`, **không** có bảng đối soát redemption.
- **Ràng buộc bắt buộc:**
  1. `DiscountAmount > 0` -> **bắt buộc** có `DiscountReason` và `DiscountByUserId` (CHECK constraint ở DB).
  2. `0 ≤ DiscountAmount ≤ Subtotal` (không giảm âm).
  3. Trần cho `Staff`: `DiscountAmount ≤ MIN(30% × Subtotal, 100.000₫)` (`MAX_DISCOUNT_PERCENT = 30`, `MAX_DISCOUNT_AMOUNT = 100.000₫`). **Vượt trần -> `BranchManager` trực tiếp nhập/xác nhận giảm giá tại quầy** (`DiscountByUserId = BranchManager`, là ngoại lệ hợp lệ của quyền read-only khu quầy).
  4. Chỉ `Staff` (trong trần) và `BranchManager` (vượt trần) có quyền nhập giảm giá tại quầy. `Barber` không có quyền ở endpoint thanh toán.
  5. Khóa sửa giảm giá **sau khi đã thu tiền**.
- **Đối soát:** `BranchManager` mở báo cáo "hóa đơn có giảm giá trong ca" (giờ, mã hóa đơn, số tiền, lý do, người nhập) đối chiếu với số tờ voucher giấy nộp lại cuối ca.
- **Rủi ro chấp nhận:** không tự phát hiện voucher dùng lại; bù bằng đối soát thủ công.

### 5.3. Hoa hồng thợ — 10% trên thực thu
```
Hoa hồng 1 lịch = FLOOR( (Subtotal − DiscountAmount) × BARBER_COMMISSION_PERCENT / 100 )
```
- `Subtotal = SUM(BookingServices.UnitPrice)`; làm tròn **xuống** về đồng.
- Chỉ cho phép chuyển `InProgress -> Completed` **khi đã thu đủ tiền** (gộp thao tác "Thu tiền & Hoàn tất" trong 1 bước). Lúc chuyển `Completed`, ghi đồng thời `CompletedAt`, `CommissionPercentSnapshot` và `CommissionAmount`; **bất biến** sau đó. Báo cáo đọc từ cột, **không nhân lại %** hiện hành. `Cancelled` / `NoShow` = 0.
- **Sản phẩm bán qua POS không tính hoa hồng.**
- **Siết discount đi kèm:** hoa hồng tính trên Net chỉ an toàn khi giảm giá bị chặn trần và có lý do — §5.2 phải áp dụng cùng.

---

## 6. Sản phẩm, POS & Kho

- **Web `/shop`:** chỉ trưng bày, hiển thị còn/hết theo **từng chi nhánh**. Không giỏ hàng, không ship.
- **POS:** `Staff` tạo đơn `Completed` tại quầy (`Cash`/`PayOS`), có thể áp voucher vật lý. Với `PayOS`, giỏ hàng chờ thanh toán (gồm `BranchId`, `StaffMemberId`, `CustomerId`, `Items[]`, `Discount*`) lưu tạm trong **`IMemoryCache` (TTL 15 phút)** theo key `payosOrderCode`; hệ thống **chỉ tạo bản ghi `Orders` và trừ kho SAU KHI webhook PayOS xác nhận `Paid`** (lỗi/hết hạn thì cache tự hủy, không sinh đơn rác).
- **Bán rồi không trả lại** — không có luồng `refundItem`.
- **Sổ cái bất biến:** mọi biến động qua `InventoryTransactions` với loại `STOCK_IN`, `SALE`, `INTERNAL_USE`, `DAMAGED`, `ADJUSTMENT`, `TRANSFER_OUT`, `TRANSFER_IN`. Không sửa tay `StockQuantity`.

### 6.1. Quy trình nhập hàng (`StockIn`)
| Vai trò | Quyền kho |
|---|---|
| **Admin** | `StockIn` cho **bất kỳ** chi nhánh + quản lý `Products.CostPrice` + xem toàn bộ log kho |
| **BranchManager** | `StockIn` cho **đúng chi nhánh mình** + `ADJUSTMENT` / `DAMAGED` / `INTERNAL_USE`; **không** sửa `CostPrice` |
| **Staff** | Chỉ **xem** tồn kho chi nhánh mình |

- Màn "Nhập hàng" là **màn riêng**, không ẩn trong nút phụ. Nhập nhiều sản phẩm trong 1 lô, gom bằng **`ReferenceCode`**, bắt buộc `QuantityDelta > 0`, ghi số phiếu/NCC vào `Note`; hệ thống ghi sổ cái và cộng `StockQuantity` **trong cùng một transaction**.
- **Không lưu `UnitCost` trên `InventoryTransactions`.** Giá vốn lấy duy nhất từ `Products.CostPrice` (snapshot vào `OrderItems.UnitCost` lúc bán) — tránh FIFO/bình quân gia quyền ngoài phạm vi.
- **Cảnh báo sắp hết:** `LOW_STOCK_THRESHOLD = 5`, dùng chung toàn chuỗi (không có `ReorderLevel` riêng từng chi nhánh).

### 6.2. Chuyển hàng tay giữa chi nhánh (ngoài phạm vi có kiểm soát)
- **Không** dùng `ADJUSTMENT` cho việc mượn/chuyển hàng — sẽ làm bẩn báo cáo thất thoát kiểm kê.
- Ghi đúng **cặp 2 dòng**: `BranchManager` chi nhánh xuất tạo `TRANSFER_OUT` (âm), `BranchManager` chi nhánh nhận (hoặc `Admin`) tạo `TRANSFER_IN` (dương), **chung** `ReferenceCode` dạng `TRANSFER-<ChiNhanhXuat>-<ChiNhanhNhan>-<YYYYMMDD>`, bắt buộc `Note`. `Admin` hậu kiểm các mã bị lệch (`SUM(OUT) + SUM(IN) <> 0`).
- Mọi giao dịch kho bắt buộc `Note` + `PerformedByUserId` để `Admin` hậu kiểm.

---

## 7. Lịch ca & Nghỉ phép

- **Đăng ký ca (`WeeklyRosters`):** mở theo tuần (bắt đầu thứ Hai), có hạn chót và `minShiftsPerStaff`; `Barber` & `Staff` đăng ký trước hạn.
- **Công bố lịch (`publishRoster`):** lưu theo **`(UserId, WorkDate, ShiftId)`** cho **cả `Barber` và `Staff`**; chống gộp ca cách quãng; **giữ giờ nghỉ trưa**; cảnh báo nhân sự thiếu ca tối thiểu trước khi publish; khóa sửa sau khi publish.
- **Nghỉ phép (`LeaveRequests`):** gửi đơn không trùng ngày; có nút **rút đơn** khi `Pending`. `BranchManager` **bị chặn duyệt** nếu thợ đang có lịch `CONFIRMED` / `CHECKED_IN` / `IN_PROGRESS` gắn đích danh `BarberId` đó chưa xử lý/bàn giao, hoặc việc cho thợ nghỉ làm **sức chứa (Capacity) còn lại của ca đó nhỏ hơn số lịch đã nhận** ở bất kỳ khung giờ nào trong ngày nghỉ.

---

## 8. Blog, Chính sách & Báo cáo

- **Blog:** `Staff` & `Barber` viết/sửa/xóa bài chưa xuất bản (`Draft` / `Pending` / `Rejected`); `Admin` duyệt `Published`, từ chối `Rejected` kèm lý do, hoặc sửa/xóa mọi bài viết.
- **Chính sách:** toàn bộ tham số trong `PolicySettings` (§10).

### 8.1. Ba gốc thời gian báo cáo
| Loại báo cáo | Cột thời gian | Lý do |
|---|---|---|
| **Dòng tiền / đối soát két & PayOS** (`Booking`, `POS`) | `Payments.PaidAt` | Tiền thật vào két / tài khoản trong ngày; khớp 100% kiểm két & sao kê. |
| **Doanh thu ghi nhận, COGS & hoa hồng** | Dịch vụ: `Bookings.CompletedAt`<br>POS: `Orders.CreatedAt` | Chỉ khi `Completed` (đồng thời thu đủ tiền tại quầy) mới ghi nhận doanh thu dịch vụ và sinh hoa hồng. |
| **Năng suất thợ** (`barberStats`) | `Bookings.StartAt` | Luôn dùng `StartAt` (không dùng `ActualStartAt` kể cả khi check-in sớm) để khớp đúng `WorkSchedules.WorkDate` và không bị `NULL`. |

- **Bắt buộc trên UI:** mỗi báo cáo hiện một dòng chú thích ghi rõ gốc ngày đang dùng.
- **Hoa hồng:** đọc `Bookings.CommissionAmount` (snapshot), không nhân lại %.
- **Đồng nhất Dòng tiền và Doanh thu:** Vì không thu tiền cọc trước và không hoàn tiền (`Refund`), tiền dịch vụ được thu ngay tại thời điểm chuyển `COMPLETED` và tiền POS thu ngay lúc tạo `Orders`, nên tổng thực thu theo `PaidAt` khớp trực tiếp với tổng doanh thu thực thu (`Subtotal − DiscountAmount`) trong ngày (trừ trường hợp lệch vài giây qua mốc `00:00` nếu chốt đơn lúc nửa đêm).
- **Lọc theo chi nhánh:** `Payments` đã có sẵn cột **`BranchId NOT NULL`** (phi chuẩn hoá có kiểm soát) -> báo cáo Dòng tiền / Đối soát két lọc thẳng `WHERE BranchId = @BranchId AND PaidAt >= @From AND PaidAt < @To`, không cần `LEFT JOIN Bookings/Orders`.
- **POS:** `Orders` không có trạng thái hủy (bán rồi không trả lại) -> mọi đơn đều tính doanh thu.
- **Công thức:** `revenue = Tổng thực thu dịch vụ (Completed) + Tổng thực thu POS`, kèm COGS (`SUM(OrderItems.Quantity × OrderItems.UnitCost)`) và lợi nhuận gộp.

### 8.2. Bảng xếp hạng Thợ (Barber Leaderboard)
- **0 bảng mới, 0 cột mới** — tính trực tiếp từ bảng `Bookings` (lọc theo `Bookings.StartAt`, chỉ đếm lịch `Completed` và đã thu đủ tiền).
- **2 chỉ số hiển thị** (lọc theo **Tuần / Tháng**):
  1. **Cắt nhiều đầu nhất:** tổng số lịch `Completed`.
  2. **Đạt KPI:** so số lịch `Completed` với `BARBER_MONTHLY_KPI_BOOKINGS` (mặc định `60` lịch/tháng trong `PolicySettings`) -> hiển thị `% đạt KPI` và huy hiệu **Đạt KPI** khi `≥ 100%`.
- **Bảo mật thu nhập:** Trên Leaderboard của `Barber`, **chỉ hiện số lượt cắt và `% đạt KPI`**, tuyệt đối **không hiện tiền hoa hồng** của thợ khác.
- **Phạm vi:** `Barber` xem chi nhánh mình + tab Top toàn chuỗi; `BranchManager` xem chi nhánh mình; `Admin` xem toàn chuỗi & lọc từng chi nhánh. Chỉ dùng để vinh danh / tham khảo thưởng nội bộ, không tự cộng tiền thưởng vào DB.

### 8.3. Gợi ý kiểu tóc bằng Quét mặt AI (`/styles` — Client-side Offline)
- **Kiến trúc (0 bảng SQL mới, 0 API backend mới):** Chạy 100% tại trình duyệt bằng **MediaPipe Face Landmarker** (model `.task` + `.wasm` đặt trong `public/`, chạy được khi **tắt wifi**). Ảnh khuôn mặt **không rời khỏi máy khách** (Network tab 0 payload ảnh) — tuân thủ Nghị định 13/2023 về dữ liệu sinh trắc.
- **Luồng nghiệp vụ:**
  1. Bấm **"Quét mặt gợi ý kiểu tóc"** -> bắt buộc hiện **hộp thoại đồng ý (Consent)** trước khi mở camera. Từ chối -> quay lại `/styles`.
  2. Chụp camera hoặc tải ảnh tại máy. Nếu **không phát hiện khuôn mặt** -> báo lỗi và cho chụp lại, **không tự đoán bừa**.
  3. Từ landmark khuôn mặt tính 4 tỉ lệ hình học `R1..R4` -> trả về đúng 1 trong 5 nhãn `FACE_SHAPES` (`round`, `long`, `square`, `oval`, `heart`).
  4. Luôn có nút **"Đổi nếu sai"** để khách tự sửa nhãn dáng mặt; nhãn sau khi sửa đi tiếp vào `recommend()`.
  5. Khách chọn chất tóc -> `recommend(face, hair)` trả về **tối đa 3 kiểu tóc**.
  6. Bấm **"Đặt kiểu này"** -> điều hướng sang `/book?serviceId=...` (**chỉ điền sẵn `serviceId`** dùng chung toàn chuỗi; khách chọn `BranchId`, số người, thợ hoặc *"Để tiệm sắp xếp"* và khung giờ tại `/book`).
- **Phương án B (dự phòng không cần camera):** 3 câu hỏi nhanh (trán / hàm / dài–ngắn) trả ra cùng 5 nhãn và đi chung vào `recommend()`.
- **Ngoài phạm vi:** không lưu ảnh khách, không lưu lịch sử quét, không giới hạn lượt quét theo tài khoản, không nhận diện danh tính.

---

## 9. Tổng quan Cơ sở dữ liệu — 28 bảng (Chuẩn BCNF, tối ưu phân luồng)

> **Quy tắc thiết kế (theo `database-design`):**
> - **Bỏ 7 bảng Lookup Enum tĩnh** (`Roles`, `BookingStatuses`, `PaymentPurposes`, `PaymentStatuses`, `InventoryTransactionTypes`, `LeaveStatuses`, `BlogStatuses`) -> chuyển thành cột `VARCHAR(30) NOT NULL` kèm `CHECK` constraint ngay trên bảng chính để giảm `JOIN` và đồng bộ trực tiếp với Enum ở Backend.
> - **Chỉ giữ 1 bảng danh mục động:** `CancelReasons` (vì có thuộc tính nghiệp vụ `HasViolation BIT NOT NULL`).
> - **Mô hình kế thừa nhân sự (Option 8A + 8C):** Giữ bảng con `Customers` (hỗ trợ `Walk-in` với `UserId = NULL`) và `Barbers` (`TierLevel`, `IsWorking`, nối `BarberServices`); **bỏ `StaffMembers` & `BranchManagers`**, dùng `Users.Role` + `Users.BranchId` (với `CHECK` ràng buộc `BranchId IS NOT NULL` khi `Role IN ('BARBER','STAFF','BRANCH_MANAGER')`).

| Phân hệ | SL | Bảng & điểm nhấn thiết kế |
|---|---|---|
| **1. Tổ chức & Con người** | 6 | `Branches` (`CHECK CloseTime > OpenTime`), `BranchClosures` (2 Filtered Unique Index cho chi nhánh / toàn chuỗi), `Users` (`Role`, `BranchId`), `AuthTokens`, `Customers` (`UserId NULL` cho Walk-in, `BlockedUntilAt`, bỏ `OnlineLockedUntilAt`), `Barbers` (`BarberId` = PK & FK tới `Users`) |
| **2. Danh mục & Năng lực** | 4 | `Categories` (`Type IN ('SERVICE','PRODUCT')`), `Services` (`CHECK DurationMinutes > 0 AND DurationMinutes % 20 = 0`), `BarberServices` (`PK (BarberId, ServiceId)`), `Products` |
| **3. Đặt lịch, Hàng chờ & Vi phạm** | 4 | `CancelReasons` (`HasViolation`), `Bookings` (**`BarberId INT NULL`** kèm `CHECK (Status NOT IN ('IN_PROGRESS','COMPLETED') OR BarberId IS NOT NULL)`, `Status` 7 giá trị `CHECK`, `GroupCode`, `GuestAccessToken`, `RescheduleCount`, `BarberNote NVARCHAR(500) NULL`, `Discount* CHECK`), `BookingServices`, `Violations` |
| **4. POS, Kho & Thanh toán** | 5 | `BranchInventories` (`PK (BranchId, ProductId)`, `CHECK StockQuantity >= 0`), `InventoryTransactions` (`Type` 7 giá trị `CHECK`), `Orders` (`StaffUserId`, `Discount* CHECK`), `OrderItems`, `Payments` (**thêm `BranchId NOT NULL`**, `Purpose IN ('BOOKING','POS')`, **CHECK Exclusive Arc** `BookingId` XOR `OrderId`) |
| **5. Lịch ca & Nghỉ phép** | 6 | `Shifts`, `WeeklyRosters`, `RosterRequirements`, `ShiftRegistrations`, `WorkSchedules` (`UNIQUE (UserId, WorkDate, ShiftId)`), `LeaveRequests` |
| **6. Nội dung & Cấu hình** | 3 | `BlogPosts`, `Notifications`, `PolicySettings` (24 khoá) |
| **Tổng cộng** | **28** | **27 bảng nghiệp vụ + 1 bảng danh mục `CancelReasons`** |

### 9.1. Bộ 6 Composite Index cốt lõi (Luật 80–20 theo tải truy vấn)
1. **Tính sức chứa (Capacity) theo chi nhánh & khung giờ / Màn `Reception`:** `Bookings (BranchId, Status, StartAt, EndAt) INCLUDE (BarberId, GroupCode)`.
2. **Màn `BarberCalendar` & chống trùng lịch/ghế của thợ:** `Bookings (BranchId, BarberId, StartAt, EndAt) WHERE BarberId IS NOT NULL AND Status IN ('CONFIRMED','CHECKED_IN','IN_PROGRESS')`.
3. **Chống trùng giờ khách + Lịch sử `BarberNote` 3–5 lần gần nhất:** `Bookings (CustomerId, Status, CompletedAt DESC) INCLUDE (BarberId, BarberNote)`.
4. **Đếm vi phạm chưa miễn trong 90 ngày:** `Violations (CustomerId, IsExcused, CreatedAt DESC)`.
5. **Báo cáo Doanh thu, Hoa hồng & `Barber Leaderboard`:** `Bookings (BranchId, Status, CompletedAt) INCLUDE (BarberId, CommissionAmount)`.
6. **Báo cáo Dòng tiền / Đối soát két & PayOS (0 JOIN):** `Payments (BranchId, PaidAt) INCLUDE (Method, Purpose, Amount)`.
*(Bổ sung thêm Filtered Unique Index `Customers(UserId) WHERE UserId IS NOT NULL`, Filtered Index `Customers(GuestMobilePhone) WHERE UserId IS NULL`, và Index `Bookings(GuestAccessToken) WHERE GuestAccessToken IS NOT NULL` để tra nhanh lịch `Guest` qua Cookie).*

---

## 10. Bảng PolicySettings (24 khoá — đúng theo seed SQL)

| Khoá | Giá trị | Ý nghĩa |
|---|---|---|
| `SLOT_BASE_UNIT_MINUTES` | 20 | Đơn vị lưới khung giờ cơ sở (phút); thời lượng dịch vụ phải là bội số của giá trị này |
| `MIN_SLOT_GAP_MINUTES` | 40 | Khoảng trống tối thiểu liền trước/sau slot để chống phân mảnh khe 20 phút chết (phút) |
| `MIN_BOOKING_LEAD_MINS` | 30 | Đặt trước tối thiểu (phút) |
| `MAX_ADVANCE_BOOKING_DAYS` | 14 | Đặt trước tối đa (ngày) |
| `MAX_GROUP_SIZE` | 3 | Số người tối đa trong 1 lượt đặt nhóm (`1–3`) |
| `GUEST_MAX_DURATION_MINUTES` | 60 | Tổng thời lượng dịch vụ tối đa cho phép `Guest` đặt online (phút) |
| `GUEST_CONFIRM_EXPIRE_MINUTES` | 30 | Thời gian nhắc cảnh báo đỏ `Staff` gọi duyệt lịch chờ xác nhận (phút) |
| `REQUIRE_CONFIRM_FOR_CUSTOMERS` | false | Bắt buộc `Staff` gọi duyệt mọi lịch `Customer` (`false`: chỉ `Guest` & `Customer` mới chờ duyệt; `true`: 100% lịch online chờ duyệt) |
| `MAX_OPEN_BOOKINGS_PER_DAY` | 2 | Lịch/nhóm mở tối đa mỗi ngày (`Customer`) |
| `MAX_TOTAL_OPEN_BOOKINGS` | 3 | Lịch/nhóm mở tối đa toàn chuỗi (`Customer`) |
| `NEW_CUSTOMER_MAX_OPEN` | 1 | Lịch/nhóm mở tối đa cho tài khoản mới |
| `MAX_RESCHEDULES_PER_BOOKING` | 2 | Số lần khách tự đổi lịch tối đa trên mỗi Booking |
| `FREE_CANCEL_MINUTES` | 120 | Mốc hủy/đổi miễn phí (phút trước giờ hẹn) |
| `MAX_FREE_CANCELS_30D` | 3 | Số lần hủy miễn phí tối đa / 30 ngày |
| `NOSHOW_ALERT_MINUTES` | 10 | Số phút giữ ghế / trễ giờ hẹn của `Guest` trước khi cảnh báo `Staff` gọi khách |
| `GRACE_PERIOD_CUSTOMER_MINUTES` | 15 | Số phút giữ ghế / trễ giờ hẹn linh hoạt của `Customer` đã xác thực trước khi cảnh báo `Staff` gọi khách |
| `VIOLATION_WINDOW_DAYS` | 90 | Cửa sổ ngày tính cộng dồn vi phạm |
| `BLOCK_VIOLATION_THRESHOLD` | 2 | Số vi phạm chưa miễn trong cửa sổ dẫn tới khóa đặt online |
| `BLOCK_DURATION_DAYS` | 30 | Số ngày khóa quyền đặt lịch online khi chạm ngưỡng |
| `BARBER_COMMISSION_PERCENT` | 10 | % hoa hồng thợ trên thực thu dịch vụ |
| `MAX_DISCOUNT_PERCENT` | 30 | Trần % giảm giá của `Staff` tại quầy |
| `MAX_DISCOUNT_AMOUNT` | 100000 | Trần số tiền giảm giá của `Staff` tại quầy (VNĐ) |
| `LOW_STOCK_THRESHOLD` | 5 | Ngưỡng cảnh báo sắp hết hàng |
| `BARBER_MONTHLY_KPI_BOOKINGS` | 60 | Chỉ tiêu số lịch `Completed`/tháng của thợ (KPI Leaderboard) |

> Tên khoá phải khớp **chính xác** seed SQL. Code đọc theo `PolicyKey`; sai tên không báo lỗi mà âm thầm rơi về giá trị mặc định.

---

## 11. Yêu cầu Phi chức năng

1. **Khóa đồng thời:** DB transaction + row lock cho kiểm tra sức chứa (Capacity) chi nhánh khi chốt/duyệt đặt lịch, gán ghế thợ và trừ tồn kho POS (`WHERE StockQuantity >= qty`).
2. **Webhook bảo mật & idempotent:** Bắt buộc **xác thực chữ ký/checksum PayOS** trước khi xử lý; PayOS gửi lặp `Paid` hai lần -> bỏ qua lần hai.
3. **Bảo mật, chống DDoS & múi giờ:** `bcrypt` + `JWT`; Cloudflare WAF + Turnstile CAPTCHA + IP/Device Fingerprint rate-limit cho endpoint đặt lịch `Guest`; HttpOnly Signed Cookie cho `GuestAccessToken`; mỗi endpoint nội bộ có middleware **kiểm vai trò và kiểm phạm vi chi nhánh**; atomic rate-limit OTP; **cố định App + SQL Server chạy giờ Việt Nam (`UTC+7`, `SE Asia Standard Time`) và giữ `SYSDATETIME()`** (không đổi sang `SYSUTCDATETIME()`).
4. **Cron mỗi phút:** gửi nhắc lịch sắp tới, cảnh báo đỏ `Staff` khi lịch `PENDING_CONFIRMATION` quá `GUEST_CONFIRM_EXPIRE_MINUTES` trong giờ mở cửa, tự mở khóa tài khoản hết hạn treo đặt online (`BlockedUntilAt <= SYSDATETIME()`), cảnh báo `Staff` khi khách quá giờ hẹn (`NOSHOW_ALERT_MINUTES` với `Guest`, `GRACE_PERIOD_CUSTOMER_MINUTES` với `Customer`) chưa check-in.
5. **Kiểm soát Admin đơn thân:** chặn `Admin` tự đổi vai trò / xóa mềm / đổi `BranchId` của chính mình (hệ thống chỉ có một chủ).

---

## 12. Những điểm đã thay đổi qua các phiên bản (tới V4.2 chốt)

| # | Chủ đề | Bản cũ (V2 / V3 / V4.0 / V4.1) | V4.2 (chốt) |
|---|---|---|---|
| 1 | Mô hình & CSDL | V3/V4.0: 37 bảng (8 Lookup) | **Chuỗi nhiều chi nhánh, 28 bảng tối ưu (§9)**: bỏ 7 Lookup tĩnh dùng `CHECK`, gom `StaffMembers`/`BranchManagers` vào `Users.BranchId`, `Bookings.BarberId NULL`, thêm `GroupCode`, `GuestAccessToken`, `Payments.BranchId` + 6 Composite Index |
| 2 | Chọn thợ khi đặt lịch | V4.0–V4.1: Chọn `BarberId` hoặc "Thợ bất kỳ" (1 người) | **Vẫn cho chọn `BarberId` đích danh hoặc *"Để tiệm sắp xếp"* (`BarberId = NULL`)** cho **cả `Guest` và `Customer`**, hỗ trợ đặt nhóm 1–3 người (chọn thợ riêng từng người hoặc kiểm tra Capacity chi nhánh); đến quầy `Staff` vẫn điều phối đổi thợ nếu khách đồng ý (§3.1, §3.4) |
| 3 | Đặt lịch `Guest`, Nhóm & Duyệt lịch | V4.0–V4.1: Ép đăng nhập, đặt 1 người/lịch | **Cho phép `Guest` đặt 1–3 người không cần đăng nhập** (tách `GroupCode`, lưu Cookie F5 vẫn thấy lịch, chống DDoS 4 lớp). Phân tầng duyệt qua **`REQUIRE_CONFIRM_FOR_CUSTOMERS`** (`false` mặc định: `Guest` & `Customer` mới vào `PENDING_CONFIRMATION` chờ `Staff` gọi duyệt, `Customer` quen vào thẳng `CONFIRMED`); tự động **gộp `CustomerId` theo SĐT** khi `Guest`/`Walk-in` đăng ký tài khoản (§3.1, §3.2) |
| 4 | Chống bom lịch & Cọc | V4.0: Cọc lũy tiến 50%/100% + giữ chỗ 10p + duyệt hoàn cọc | **Bỏ hoàn toàn thu cọc & hoàn cọc**; vi phạm lần 1 nhắc nhở, **đủ 2 vi phạm / 90 ngày -> khóa đặt online 30 ngày** (vẫn nhận `Walk-in`) |
| 5 | Đổi lịch (`Reschedule`) | V4.0: Không giới hạn số lần | **Chỉ đổi Ngày/Giờ cùng chi nhánh** (check Capacity, không đổi dịch vụ); khách tự đổi tối đa **2 lần/Booking** (≥ 120p); `< 120p` gọi `Staff` đổi miễn vi phạm (`byShop`) |
| 6 | Khoảng đệm dọn ghế | V4.0: 5 phút `TURNOVER_BUFFER_MINUTES` | **Bỏ hoàn toàn**; xếp lịch nối đuôi theo thời lượng ước tính `DurationMinutes` |
| 7 | Khách trễ & Hàng chờ `Walk-in` | V4.0: Chỉ nêu cảnh báo sau 10p | **Quy trình đầy đủ (§3.4):** `Staff` quyết định vi phạm; hỗ trợ **đẩy `Walk-in` lên ghế ngay & lùi slot cho khách hẹn đến muộn** mà không vượt Capacity của khách đúng giờ phía sau |
| 8 | Sửa dịch vụ tại ghế | V4.0: Cắt hoàn toàn upsell giữa chừng | Cho phép **`Staff` sửa `BookingServices`** khi lịch ở `CHECKED_IN` / `IN_PROGRESS` trước khi thu tiền |
| 9 | Máy trạng thái Booking | V4.1: 6 trạng thái | **7 trạng thái (§3.7):** thêm `PENDING_CONFIRMATION` + giữ `BarberId INT NULL` (bắt buộc `NOT NULL` từ `IN_PROGRESS` trở đi) |
| 10 | Quyền giảm giá & Hoa hồng | Bản cũ: Admin giảm giá / tính lại % hoa hồng | **`Staff`** nhập giảm giá (trần 30% / 100.000₫), vượt trần **`BranchManager`** xác nhận; hoa hồng **snapshot** bất biến tại `Completed` |
| 11 | Báo cáo, Leaderboard, AI, Slot 20p & `BarberNote` | V4.0: Vướng dòng cọc mất & chưa có ghi chú thợ | **Ba gốc thời gian (§8.1)**, **Barber Leaderboard (§8.2)**, **Quét mặt AI offline (§8.3)**, **Lưới khung giờ 20p chống phân mảnh & phân tầng `Guest`/`Customer` (§3.1)**, **1 cột `Bookings.BarberNote` (§3.4)** — tổng **24 khoá policy** |

---

## 13. Giới hạn đã biết & Rủi ro chấp nhận

1. **Giờ mở cửa giống nhau mọi ngày trong tuần.** Chủ nhật muốn đóng sớm hơn phải nâng cấp sang bảng giờ theo từng thứ — ngoài phạm vi bản này.
2. **Voucher không có seri** -> không tự phát hiện dùng lại; bù bằng đối soát giấy tờ cuối ca.
3. **Không điều chuyển kho tự động** giữa chi nhánh; chỉ ghi tay cặp `TRANSFER_OUT`/`TRANSFER_IN` và hậu kiểm chênh lệch.
4. **`Products.CostPrice`, `LOW_STOCK_THRESHOLD` và `BARBER_MONTHLY_KPI_BOOKINGS` dùng chung toàn chuỗi:** khi `Admin` cập nhật `CostPrice` theo lô nhập mới, hàng tồn cũ ở mọi chi nhánh khi bán ra đều snapshot theo `CostPrice` hiện hành (chấp nhận sai số giá vốn nhỏ để không phải quản lý lô FIFO/bình quân gia quyền theo từng chi nhánh).
5. **Giỏ POS chờ `PayOS` lưu trên `IMemoryCache` (TTL 15 phút):** chỉ phù hợp khi chạy **1 tiến trình backend duy nhất** và hạn chế restart/deploy trong giờ mở cửa; nếu sau này mở rộng nhiều instance phải chuyển cache này sang Redis/SQL.
6. **KPI Leaderboard dùng chỉ tiêu hiện hành (không snapshot lịch sử)** vì chỉ dùng vinh danh nội bộ, không ảnh hưởng tiền lương/hoa hồng.
7. **`BranchManager` không có trần giảm giá cấp 2**, kiểm soát bằng đối soát voucher giấy và hậu kiểm của `Admin`.
8. **Không có lịch qua đêm**; chi nhánh phục vụ xuyên đêm phải tách 2 ca.
9. **Chỉ một tài khoản `Admin`** — không có cơ chế phân quyền admin phụ.
