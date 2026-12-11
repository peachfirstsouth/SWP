# ĐẶC TẢ NGHIỆP VỤ ĐẦY ĐỦ — CHUỖI PHANTOM BARBER (V4.3 — BẢN HỢP NHẤT)

> **Phiên bản:** 4.3 — nâng cấp từ V4.2: bổ sung nghiệp vụ **Order kèm Cocktail (18+), Đồ uống & Bánh nhẹ (`Pre-order Lounge Refreshments`)**, **Cảnh báo dị ứng & An toàn hóa chất**, **Early Pull-Up**, **Pause Walk-in**, **Shift Handover Note**, **Khóa tạm slot 5 phút (`IMemoryCache`)**, **Fast-Track Returning Customer**, **Đổi ca chéo (`Shift Swap`)** và **Barber Retention Rate**.
> **Đồng bộ theo mã nguồn (2026-12-15):** tài liệu đã được cập nhật theo mã hiện tại — thêm **Điểm danh** (§7.1), **Đặt lịch hộ khách qua tổng đài** (§3.15), màn **Khách hàng** cho `Staff`/`BranchManager`, **menu console theo vai trò** (§2.3); CSDL thành **30 bảng** (+`ManagerAttendances`, +2 cột `WorkSchedules`, `BookingSource` thêm `PHONE`); API thành **70 REST endpoint** (thêm `HR-09..11`, **bỏ `BOOK-06`**); **bỏ khóa tạm slot 5 phút** (§3.13) và khóa chính sách `SLOT_HOLD_MINUTES` (còn 26 khóa; ngày 2026-12-17 bỏ thêm 5 khóa không dùng → 21 khóa, xem §12.1 dòng 13); ghế *"Để tiệm sắp xếp"* mở mọi khung giờ cắt được (§3.1). **Khi tài liệu và mã khác nhau, mã nguồn là chuẩn.**
> **Trạng thái tài liệu (IIBA Lifecycle):** `Verified & Approved` (sẵn sàng phát triển & nghiệm thu UAT).
> **Cơ sở dữ liệu:** **30 bảng SQL Server** (29 bảng nghiệp vụ + 1 bảng danh mục `CancelReasons`: giữ nguyên 28 bảng V4.2, thêm **`ShiftSwapRequests`** (V4.3) và **`ManagerAttendances`** (đồng bộ mã) và mở rộng cột trên 5 bảng sẵn có; bỏ 7 bảng Lookup tĩnh thay bằng `CHECK` constraint và gom `StaffMembers`/`BranchManagers` về `Users.BranchId`).
> **Mô hình:** Website đặt lịch cắt tóc + order đồ uống/cocktail/bánh kèm lịch + xem sản phẩm theo chi nhánh + quầy POS bán trực tiếp, cho **một chủ sở hữu — nhiều chi nhánh (Multi-Branch)**, quản trị tập trung theo chuỗi.
> **Thay thế:** V1, V2, V3, V4.0, V4.1, V4.2 và bản chốt BA. Từ đây chỉ dùng tài liệu này.

---

## 1. Phạm vi Hệ thống

### 1.1. Trong phạm vi
- **Quản trị chuỗi & chi nhánh:** nhiều chi nhánh (`Branches`), tồn kho tách riêng từng cơ sở (`BranchInventories`), giá dịch vụ – sản phẩm – chính sách dùng chung toàn chuỗi, báo cáo theo chi nhánh và tổng chuỗi.
- **Đặt lịch & điều phối hàng đợi theo chi nhánh:** chọn chi nhánh -> chọn số người (**1–3 người**) -> chọn dịch vụ -> **chọn thợ (`Barber`) đích danh hoặc *"Để tiệm sắp xếp"*** -> chọn ngày & khung giờ (kiểm tra lịch trống của thợ đã chọn hoặc **sức chứa (Capacity)** chi nhánh nếu để tiệm sắp xếp; tại quầy `Staff` vẫn có thể điều phối/đổi thợ nếu khách đồng ý). Hỗ trợ cả **`Guest` đặt không cần đăng nhập** (lưu Cookie F5 vẫn thấy lịch, chống DDoS 4 lớp) và **`Customer` đã đăng nhập** (khách quen vào thẳng `CONFIRMED`, `Guest` & `Customer` mới vào `PENDING_CONFIRMATION` chờ `Staff` gọi duyệt — điều khiển linh hoạt qua khóa `REQUIRE_CONFIRM_FOR_CUSTOMERS`; tự động gộp hồ sơ `CustomerId` theo SĐT khi `Guest`/`Walk-in` đăng ký tài khoản). **Không thu tiền cọc trước**, chống bom lịch bằng **đếm vi phạm & khóa đặt lịch online có thời hạn áp dụng toàn chuỗi**, hàng đợi `Walk-in` & đẩy khách `Walk-in` lên ghế trống khi khách hẹn hủy/đến muộn, **ghi chú kiểu tóc nội bộ của thợ (`BarberNote`) chia sẻ toàn chuỗi**.
- **Thanh toán, voucher vật lý & hoa hồng:** thu đủ 1 lần tại quầy sau khi phục vụ (`Cash` hoặc `PayOS`); giảm giá trực tiếp theo **voucher giấy do `Staff` xác nhận**; **không phát sinh luồng hoàn tiền (`Refund`)**; hoa hồng thợ **10%** tính trên doanh thu thực thu.
- **Sản phẩm, POS & kho chi nhánh:** web `/shop` chỉ trưng bày và hiển thị tồn **tại từng chi nhánh**; mua trực tiếp tại quầy (bán rồi không trả lại); sổ cái kho bất biến theo `BranchId`; quy trình **nhập hàng (`StockIn`)** theo chi nhánh.
- **Nhân sự & vận hành:** 3 bậc thợ (`JUNIOR`: Học việc / `SENIOR`: Thợ chính / `MASTER`: Master – Chủ tiệm), đăng ký ca tuần, lịch làm theo `(UserId, WorkDate, ShiftId)` cho cả `Barber` và `Staff`, **đổi ca chéo giữa đồng nghiệp cùng chi nhánh (`Shift Swap` — mới ở V4.3)**, đơn xin nghỉ có nút rút đơn `Pending`.
- **Nội dung & quản trị:** blog toàn chuỗi (`Staff` + `Barber` viết -> `Admin` duyệt), `PolicySettings` toàn chuỗi, báo cáo 2 cấp.
- **Gợi ý kiểu tóc bằng Quét mặt AI (`/styles`):** xử lý 100% tại máy khách (offline MediaPipe Face Landmarker), không gửi/lưu ảnh sinh trắc, kèm Phương án B (3 câu hỏi), nối trực tiếp sang `/book` điền sẵn dịch vụ.
- **Đặt kèm Cocktail (18+), Đồ uống & Bánh nhẹ (`/book` — mới ở V4.3):** khách (`Guest`/`Customer`) có thể order trước Cocktail (bắt buộc xác nhận đủ 18 tuổi, giới hạn số lượng/người), Mocktail/Coffee và Bánh nhẹ còn tồn tại chi nhánh đã chọn; không trừ kho khi mới đặt online, chỉ phục vụ khi `CHECKED_IN` và trừ kho khi thanh toán tại quầy (§3.8).
- **Cảnh báo dị ứng & An toàn hóa chất (`/account/profile`, `/book`, màn hình Thợ — mới ở V4.3):** khách khai báo dị ứng/nhạy cảm da đầu (*thuốc uốn, thuốc nhuộm, tinh dầu bạc hà, da đầu nhạy cảm*); khi đặt dịch vụ có hóa chất sẽ hiện cảnh báo xác nhận và tự động bật **cảnh báo đỏ** trên màn hình Lễ tân & Thợ toàn chuỗi (§3.9).
- **Điểm danh theo ca (mới — đồng bộ mã):** `BranchManager` chọn ngày → ca → điểm danh từng `Barber`/`Staff` đã được xếp ca và tự chấm công cho mình; `Admin` chỉ xem (§7.1).
- **Đặt lịch hộ khách qua tổng đài (mới — đồng bộ mã):** `Staff` nhận điện thoại và tự đặt lịch hộ trên `/book` ở chế độ nhân viên, nguồn `PHONE`, vào thẳng `CONFIRMED` (§3.15).

### 1.2. Ngoài phạm vi (đã cắt có chủ đích)
- Bán ship online (`Cart`, `Checkout`, `COD`, phí vận chuyển); trả hàng sản phẩm (`refundItem`); **thu tiền cọc đặt lịch trước & hoàn tiền (`Deposit` / `Refund`)**.
- Tích điểm (`Loyalty`), đánh giá (`Review`), tổng đài tự động / IVR / ghi âm cuộc gọi (chỉ có luồng `Staff` đặt hộ khách qua điện thoại — §3.15), chuyển khoản thủ công (`Transfer` + biên lai).
- Tiền tip, voucher điện tử, hồ sơ kiểu tóc có ảnh chụp/thư viện ảnh, khoảng đệm dọn ghế tách rời (`TurnoverBuffer`), trần tổng lịch/ngày (bao gồm cả lịch đã hoàn thành — chỉ giữ trần lịch đang mở/ngày `MAX_OPEN_BOOKINGS_PER_DAY`), khách tự sửa dịch vụ sau khi đặt, split payment, chốt két cuối ca.
- **Điều chuyển kho có quy trình duyệt 2 bước** giữa các chi nhánh. Chuyển tay thực tế chỉ ghi nhận bằng cặp bút toán `TRANSFER_OUT` / `TRANSFER_IN` (§6.2).

---

## 2. Phân quyền Hệ thống (RBAC — 6 vai trò)

> Trong bảng `Users`, cột `Role` lưu **5 vai trò thật** (ràng buộc `CHECK (Role IN ('ADMIN', 'BRANCH_MANAGER', 'STAFF', 'BARBER', 'CUSTOMER'))`). `Guest` là trạng thái chưa đăng nhập, **không có dòng nào trong DB** — trang công khai dùng `AllowAnonymous`, không dùng role. Nhân sự chi nhánh (`BARBER`, `STAFF`, `BRANCH_MANAGER`) gắn `Users.BranchId NOT NULL`; `ADMIN` và `CUSTOMER` có `Users.BranchId IS NULL`.

| Vai trò | Phạm vi dữ liệu | Quyền & màn hình chính |
|---|---|---|
| **Guest** | Công khai toàn chuỗi *(+ lịch đang đặt của mình qua Signed Cookie)* | Xem chi nhánh, dịch vụ, danh sách thợ, sản phẩm & tồn theo chi nhánh, blog, liên hệ, **Quét mặt AI gợi ý kiểu tóc (`/styles` + Phương án B)**. **Đặt lịch online không cần đăng nhập (`/book`, 1–3 người — được chọn `Barber` hoặc *"Để tiệm sắp xếp"*)** với Họ tên + SĐT -> vào `PENDING_CONFIRMATION` chờ `Staff` gọi duyệt; F5/refresh vẫn thấy trạng thái lịch qua Cookie; tra cứu/hủy lịch qua Cookie hoặc `/lookup`. Khi đăng ký tài khoản cùng SĐT sẽ tự động gộp lịch sử cũ. |
| **Customer** | Toàn chuỗi (dữ liệu cá nhân) | **Quét mặt AI (`/styles`)**, đặt lịch online (`/book`, 1–3 người — được chọn `Barber` hoặc *"Để tiệm sắp xếp"*, không thu cọc): **khách quen (`≥ 1` lịch `COMPLETED`, `0` vi phạm) vào thẳng `CONFIRMED`** (khi `REQUIRE_CONFIRM_FOR_CUSTOMERS = false`); **khách mới vào `PENDING_CONFIRMATION`** chờ `Staff` gọi duyệt. `/account/*` (`Profile`, `MyBookings`, `BookingDetail`, `Reschedule`, `Notifications`). Lịch sử vi phạm & khóa đặt online 30 ngày tính **toàn chuỗi**. |
| **Barber** | 1 chi nhánh *(+ Leaderboard ẩn hoa hồng & lịch sử `BarberNote` của khách được phân công trên toàn chuỗi)* | `BarberToday`, `BarberCalendar`, `ConsoleBookingDetail` của các lịch đã được khách chọn đích danh hoặc `Staff` phân công cho mình (kèm ghi chú kiểu tóc `BarberNote` & xem 3–5 ghi chú gần nhất của khách), xem hoa hồng cá nhân, **Barber Leaderboard** (chỉ số lượt cắt & % KPI, ẩn hoa hồng người khác), `My Shift Registration`, `My Leave Request` (gửi + rút `Pending`), `Write Blog`, `Profile`, `Notifications`. |
| **Staff** | 1 chi nhánh | `Reception` (tab **"Chờ xác nhận"** gọi duyệt/từ chối lịch `PENDING_CONFIRMATION`; quản lý hàng chờ `CHECKED_IN`; **gán thợ `assignBarber` cho lịch chưa chọn thợ / xếp hàng đợi thợ quen / đổi sang thợ rảnh nếu khách đồng ý**; đẩy `Walk-in` & hoán đổi slot khi khách trễ), `Walk-in`, **`Đặt lịch qua điện thoại`** (`/book` chế độ nhân viên — §3.15), `Bookings` (duyệt / check-in / sửa dịch vụ tại ghế / đánh vắng / dời lịch `byShop`), `CollectPayment` (`Cash`/`PayOS` + voucher vật lý), `POS`, `Orders` (xem), **`Customers` (xem: dị ứng, `BarberNote`, lịch gần đây, trạng thái khóa)**, `Handover` (ghi ghi chú bàn giao; **người ghi không thấy nút xác nhận — chỉ ca sau xác nhận**), `Inventory` (xem tồn chi nhánh), `Payments` (xem), `My Shift` (đăng ký ca, đổi ca; thấy huy hiệu *Đã có mặt*), `My Leave`, `Write Blog`, `Profile`, `Notifications`. |
| **BranchManager** | 1 chi nhánh | `Branch Dashboard`, `Branch Reports`, **Barber Leaderboard** (chi nhánh mình), `Roster Management` (mở đợt, publish, duyệt đổi ca chéo), `Leave Approval`, **`Attendance` (chọn ngày → ca → điểm danh từng nhân sự; tự chấm công cho mình — §7.1)**, **nhập hàng `StockIn`** & `adjustStock` chi nhánh mình. **Chỉ xem (read-only)** khu quầy của `Staff` (Điều phối, Lịch hẹn, **Khách hàng**, Bán lẻ, Đơn hàng, Giao dịch, Ghi chú ca) *(ngoại lệ: nhập/xác nhận giảm giá vượt trần tại quầy; API vẫn cho BM lưu/xác nhận bàn giao ca)*. |
| **Admin** | Toàn chuỗi | `Branch Management`, `Services`, `Products`, `Categories`, `Shifts`, **`StockIn` cho mọi chi nhánh**, `Team` (tạo & phân bổ nhân sự), `Policies`, `Cancel Reasons`, `Blog Approval`, `Global Dashboard` & `Global Reports`, **Barber Leaderboard** (toàn chuỗi & theo chi nhánh), **duyệt `excuseViolation` & `setBlocked`** (màn *Khách & Vi phạm*), **Xem điểm danh** (chỉ xem: ngày → ca → trạng thái từng người; **không có nút điểm danh**). *Menu Admin không có Danh sách lịch hẹn, Giao dịch, Thông báo (API đọc vẫn cho phép).* |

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

### 2.3. Menu console theo vai trò (đúng theo `Layouts.tsx`)
| Vai trò | Nhóm → Mục |
|---|---|
| **Admin** | **Thông báo** (mục riêng đầu menu, ô vàng đếm số chưa đọc — mọi vai trò console) · **Báo cáo:** Tổng quan, Dòng tiền, Doanh thu, Năng suất, Xếp hạng thợ · **Vận hành:** Kho hàng, Xem điểm danh, Viết blog, Duyệt blog, Khách & Vi phạm · **Cấu hình:** Chi nhánh, Nhân sự, Dịch vụ & Sản phẩm, Danh mục, Ca làm, Lý do hủy, Chính sách · **Cá nhân:** Hồ sơ |
| **Quản lý CN** | **Báo cáo:** như Admin · **Quầy (chỉ xem):** Điều phối, Lịch hẹn, Khách hàng, Bán lẻ, Đơn hàng, Giao dịch, Ghi chú ca · **Kho:** Kho hàng · **Nhân sự:** Phân ca, Điểm danh, Duyệt nghỉ phép · **Cá nhân:** Hồ sơ |
| **Nhân viên** | **Quầy:** Điều phối, Lịch hẹn, Khách hàng, Bán lẻ, Đơn hàng, Giao dịch, Tồn kho, Ghi chú ca · **Cá nhân:** Ca làm, Nghỉ phép, Viết blog, Hồ sơ |
| **Thợ cắt** | **Công việc:** Lịch hôm nay, Lịch tuần, Hoa hồng, Xếp hạng · **Cá nhân:** Ca làm, Nghỉ phép, Viết blog, Hồ sơ |

- **Trang đích sau đăng nhập:** `ADMIN`/`BRANCH_MANAGER` → `/console/dashboard`; `BARBER` → `/console/barber/today`; `STAFF` → `/console/reception`; `CUSTOMER` → `/account/profile`.
- **Trang chi tiết** (ví dụ `/console/bookings/:id`): nút **← Quay lại** đặt ở góc trái đầu trang, không có nút "Danh sách" riêng.

---

## 3. Quy tắc Đặt lịch, Chống phá & Vận hành Quầy

### 3.1. Đặt lịch Online (Hỗ trợ chọn Thợ hoặc *"Để tiệm sắp xếp"* — Nhóm 1–3 người)
- **Luồng đặt lịch `/book`:** Khách chọn `Chi nhánh (BranchId)` -> `Số người (1–3 người)` -> `Dịch vụ cho từng người (hoặc chọn chung)` -> **chọn `BarberId` đích danh hoặc *"Để tiệm sắp xếp"* (`BarberId = NULL`)** -> `Ngày & Khung giờ` -> chốt đặt. Cả **`Guest`** lẫn **`Customer`** đều được chọn `Barber` online; đến quầy `Staff` vẫn có quyền điều phối đổi sang thợ rảnh nếu thợ cũ bị trễ và khách đồng ý (§3.4).
- **Đặt nhóm 1–3 người (`GroupCode`):** Một lượt đặt cho `N` người (`1 ≤ N ≤ MAX_GROUP_SIZE`, mặc định `3`) được hệ thống tự động tách thành **`N` dòng `Bookings` độc lập** gắn chung mã `GroupCode` (VD `GRP-20261205-001`) để `Staff` nhận diện nhóm trên `Reception`, đồng thời cho phép phân bổ thợ, check-in, đánh vắng, thu tiền và tính hoa hồng 10% độc lập cho từng ghế:
  - **Đặt 1 người:** chọn 1 `BarberId` cụ thể (đủ `BarberServices`) hoặc chọn *"Để tiệm sắp xếp"* (`BarberId = NULL`).
  - **Đặt nhóm 2–3 người cùng khung giờ:** chọn riêng `BarberId` (khác nhau) cho từng người trong nhóm, hoặc chọn *"Để tiệm sắp xếp"* (`BarberId = NULL`) để hệ thống kiểm tra chi nhánh còn đủ sức chứa `≥ N` thợ rảnh ở khung giờ đó.
- **Đặt lịch `Guest` vs. `Customer` & Phân tầng xác nhận (`REQUIRE_CONFIRM_FOR_CUSTOMERS`):**
  - **Không áp dụng hạn mức số lịch mở, không khóa tài khoản/SĐT tự động, và không giới hạn thời lượng/thợ `MASTER` đối với `Guest`:** Cả `Guest` và `Customer` đều có thể đặt tự do mọi dịch vụ/thợ (chỉ giữ 2 chốt kỹ thuật: không đặt 2 lịch trùng khung giờ cho cùng `CustomerId` và cổng chống bot Turnstile/Rate limit IP cho `Guest`).
  - **`Guest` (không đăng nhập):** Nhập Họ tên + SĐT -> hệ thống tạo/tái sử dụng bản ghi `Customers (UserId = NULL)` theo `GuestMobilePhone`, tạo `1–3` lịch ở trạng thái **`PENDING_CONFIRMATION`** (chờ `Staff` gọi điện xác nhận), và cấp **HttpOnly Signed Cookie** (`GuestAccessToken` / `GroupCode`) để khách F5/refresh vẫn thấy trạng thái lịch đang chờ duyệt hoặc tự hủy.
  - **`Customer` (đã đăng nhập):**
    - **Khách uy tín (`≥ 1` lịch `COMPLETED` và `0` vi phạm chưa miễn trong 90 ngày):** **vào thẳng `CONFIRMED`** (không cần gọi làm phiền) khi `REQUIRE_CONFIRM_FOR_CUSTOMERS = false` (mặc định). Nếu `Admin` bật `REQUIRE_CONFIRM_FOR_CUSTOMERS = true`, toàn bộ lịch online của `Customer` cũng vào `PENDING_CONFIRMATION`.
    - **Tài khoản mới (`0` lịch `COMPLETED`) hoặc đang có `≥ 1` vi phạm chưa miễn trong 90 ngày:** vào **`PENDING_CONFIRMATION`** để `Staff` xem nhãn cảnh báo vi phạm và chủ động gọi xác nhận hoặc từ chối.
  - **Tự động gộp `CustomerId` theo SĐT khi `Guest`/`Walk-in` đăng ký tài khoản:** Khi khách từng đặt kiểu `Guest` hoặc `Walk-in` với một SĐT quyết định đăng ký tài khoản bằng chính SĐT đó (đã xác thực OTP), hệ thống tự **liên kết bản ghi `Customers` cũ (`UserId = NULL -> @NewUserId`)** thay vì tạo dòng `Customers` mới. Khách kế thừa ngay toàn bộ lịch sử cắt tóc, `BarberNote`, hạn mức khách quen (nếu đã có `≥ 1` lịch `COMPLETED`), đồng thời chặn kẽ hở đăng ký tài khoản mới cùng SĐT để "tẩy trắng" lịch sử vi phạm.
- **Quy tắc khung giờ, Lịch rảnh của Thợ & Sức chứa (Capacity-based Slot):**
  - Đặt trước tối thiểu **30 phút** (`MIN_BOOKING_LEAD_MINS`), tối đa **14 ngày** (`MAX_ADVANCE_BOOKING_DAYS`).
  - **Không đặt trùng giờ theo `CustomerId`** (1 SĐT/tài khoản không thể đặt 2 nhóm/lịch chồng giờ nhau, kể cả khác chi nhánh).
  - Mốc bắt đầu `StartAt` phải nằm trong giờ mở cửa chi nhánh và trong ca làm việc (`Shifts` — giờ nghỉ trưa biểu diễn bằng tách ca). **Một mốc không giới hạn tổng thời lượng dịch vụ** (`EndAt = StartAt + SUM(BookingServices.DurationMinutes)` chỉ dùng để hiển thị ước tính và chống trùng giờ cùng `CustomerId`, không bị chặn khi vượt cuối ca, vượt giờ đóng cửa hay tràn sang mốc sau — phù hợp thực tế các dịch vụ như nhuộm 120 phút có thể bôi thuốc chờ rồi sang cắt cho khách khác).
  - **Điều kiện còn chỗ (khóa theo từng mốc `SLOT_BASE_UNIT_MINUTES = 20` phút):**
    1. **Nếu khách chọn đích danh `BarberId`:** thợ đó phải có `IsWorking = 1`, thuộc `BranchId` đã chọn, có ca làm chứa mốc `StartAt`, đáp ứng đủ `BarberServices` cho toàn bộ dịch vụ của ghế đó, khớp nhịp mốc 40 phút (`MIN_SLOT_GAP_MINUTES`) tính từ đầu ca (hoặc khe 20 phút khít) và **không trùng mốc `[StartAt, StartAt + 20p)`** với bất kỳ lịch `CONFIRMED` / `CHECKED_IN` / `IN_PROGRESS` nào của chính thợ đó (mỗi lịch cũ chỉ khóa đúng 1 mốc 20 phút tại `StartAt`, không khóa nguyên khối tới `EndAt`).
    2. **Nếu khách chọn *"Để tiệm sắp xếp"* (`BarberId = NULL`):** tại mốc `[StartAt, StartAt + 20p)`, tổng số thợ `IsWorking = 1` của chi nhánh đang trong ca và chưa bị chiếm ở mốc đó phải **`≥` số ghế `CONFIRMED` / `CHECKED_IN` / `IN_PROGRESS` chưa gán thợ đang chiếm mốc đó + số ghế khách đang đặt**, đồng thời tồn tại cách ghép thợ phân biệt đáp ứng đủ `BarberServices`. **Với ghế này hệ thống mở MỌI mốc 20 phút còn thợ rảnh trong ca** — không áp luật Pre-slotting chống phân mảnh (`MIN_SLOT_GAP_MINUTES`) và không giới hạn tổng số phút dịch vụ; `Staff` tự sắp xếp thợ khi khách đến.
    3. **Không có khóa tạm slot khi đang điền form** (đã bỏ — §3.13): khung giờ chỉ bị chiếm khi lịch đã được tạo; hai khách chọn cùng giờ thì người **chốt đặt trước** giữ chỗ, người sau nhận lỗi `SLOT_UNAVAILABLE` (409) và chọn lại giờ.
    4. Với lịch ở `PENDING_CONFIRMATION`, hệ thống **luôn kiểm tra lại điều kiện còn chỗ** (kiểm tra trùng thợ trong cùng 1 mốc `[StartAt - 20p, StartAt + 20p)` tại quầy `Reception`) khi `Staff` bấm **Duyệt -> `CONFIRMED`**, **Gán thợ (`ASSIGN_BARBER`)** hoặc **Dời lịch (`RESCHEDULE_BY_SHOP`)**.
  - **Một ghế — một thợ thực hiện trọn gói:** 1 dòng `Booking` (1 khách) có thể gồm nhiều dịch vụ (`BookingServices`), nhưng khi lên ghế do **1 `BarberId` duy nhất** thực hiện liên tiếp; chỉ phân bổ cho thợ có đủ tất cả dịch vụ đó trong **`BarberServices`**.

### 3.2. Chống DDoS / Spam cho `Guest` & Khóa đặt online khi vi phạm (không thu cọc — toàn chuỗi)
Hệ thống **không thu tiền cọc** khi đặt lịch. Để bảo vệ cả API lẫn quầy duyệt của `Staff` khỏi DDoS/lịch ảo và chống bom lịch, áp dụng 2 cơ chế song song:

1. **Bốn tầng chống DDoS & Spam cho luồng `Guest` (không cần đăng nhập, 0đ phí SMS):**
   - **Tầng 1 (Edge/Mạng):** Cloudflare WAF & Rate Limit chặn flood L3/L4/L7 trước khi vào server.
   - **Tầng 2 (Chống Bot tại Form):** Bắt buộc **Cloudflare Turnstile** (hoặc CAPTCHA tương đương) + Honeypot field trên form `/book` của `Guest`.
   - **Tầng 3 (Rate Limit Backend theo IP + Fingerprint):** Tối đa **3 lượt gửi / 15 phút / IP** và **5 lượt / ngày / IP** (chống bot xả rác).
   - **Tầng 4 (Gắn nhãn uy tín / vi phạm & Quyền duyệt của `Staff`):** Không chặn cứng khách đặt theo số lịch mở hay khóa SĐT. Trên tab **"Chờ xác nhận"**, `Staff` nhìn trực tiếp **nhãn 3 mức (Đèn giao thông)** theo lịch sử 90 ngày và có nút **1 chạm `Duyệt` / `Từ chối`**.
2. **Đánh dấu & hiển thị vi phạm theo `CustomerId` — Mô hình Đèn giao thông (không tự động khóa):**
   Cửa sổ vi phạm: `VIOLATION_WINDOW_DAYS = 90` ngày. Hệ thống **không tự động khóa**: vi phạm chỉ được ghi nhận và hiển thị cho lễ tân / `Admin`. Chỉ khi `Admin` chủ động bấm **Khóa** (`ADM-18 SET_BLOCK`, đặt `BlockedUntilAt`) thì khách mới bị **chặn tự đặt online** (`BOOK-02` trả `403 CUSTOMER_BLOCKED`) — áp dụng cả khi đăng xuất rồi đặt kiểu `Guest` bằng cùng SĐT (lịch Guest được gắn vào đúng hồ sơ theo SĐT). `Staff` đặt hộ qua tổng đài và `Walk-in` vẫn được phép; hết hạn khóa cron tự mở. Khách chưa bị khóa nhưng còn vi phạm thì:

| Mức nhãn trên `Reception` | Điều kiện (trong 90 ngày) | Luồng xác nhận & Xử lý tại quầy |
|---|---|---|
| **Xanh — Khách uy tín** | `≥ 1` lịch `COMPLETED` và `0` vi phạm chưa miễn | `Customer` vào thẳng `CONFIRMED` (khi `REQUIRE_CONFIRM_FOR_CUSTOMERS = false`); `Guest` duyệt nhanh 1 chạm |
| **Vàng — Cần chú ý** | Khách mới (`0` lịch `COMPLETED`) hoặc `1` vi phạm chưa miễn | Vào `PENDING_CONFIRMATION`, hiện badge vàng `1 vi phạm` + loại vi phạm gần nhất để `Staff` gọi nhắc giờ |
| **Đỏ — Nguy cơ cao** | **`≥ 2` vi phạm chưa miễn** (`BLOCK_VIOLATION_THRESHOLD`) | **Ép vào `PENDING_CONFIRMATION`** (kể cả đã đăng nhập), hiện badge đỏ nổi bật `⚠ N vi phạm` để `Staff` chủ động gọi xác nhận kỹ hoặc **Từ chối** ngay |

- **Ai quyết định ghi vi phạm:**
  1. **Tại quầy / qua điện thoại (`Staff` quyết định):** Từ chối lịch ở `PENDING_CONFIRMATION` (do không nghe máy / số ảo) **không** ghi vi phạm cho SĐT bị mạo danh. Với lịch đã `CONFIRMED`, hệ thống không tự phạt khi khách trễ giờ; `Staff` liên hệ khách để giữ lịch, dời lịch miễn vi phạm (`byShop = true`), hủy không vi phạm, hoặc bấm `NO_SHOW` / hủy có vi phạm khi khách bùng lịch thực sự (§3.4).
  2. **Khách tự bấm hủy trên App/Web:** Chỉ áp dụng cho lịch đã `CONFIRMED` khi hủy sát giờ `< 120 phút` (`LateCancel`) -> tự ghi 1 vi phạm (§3.3). Hủy khi còn ở `PENDING_CONFIRMATION` hoặc hủy `CONFIRMED` trước `≥ 120 phút` luôn miễn phí, không vi phạm.
- **Nhân viên báo cáo khách vi phạm (2026-12-17):** Với hành vi không gắn được vào hủy/no-show (thái độ xấu, quấy rối, thông tin giả, đặt lịch rác), `Staff`/`BM` bấm **Báo cáo vi phạm** ở màn Khách hàng hoặc Chi tiết lịch (`REC-08`), chọn lý do + mô tả. Báo cáo ở trạng thái **chờ duyệt** và **chưa** tính là vi phạm. `Admin` xem ở tab **"Báo cáo từ nhân viên"** (màn Khách & Vi phạm, có số chờ duyệt) và quyết định (`ADM-20`): **Duyệt** → ghi 1 vi phạm `STAFF_REPORT` (có thể ân xá như mọi vi phạm), tùy chọn khóa đặt online N ngày; **Từ chối** → bắt buộc ghi lý do. Người báo cáo nhận thông báo kết quả. Mỗi nhân viên chỉ có 1 báo cáo chờ duyệt cho cùng một khách. Hệ thống vẫn **không tự khóa**.
- **Ân xá vi phạm (`Admin`):** `Admin` có thể ân xá (`EXCUSE`) các vi phạm sai/có lý do chính đáng để cập nhật lại nhãn uy tín của khách.
- OTP (đăng ký/đăng nhập `Customer`): cooldown 60s, tối đa 5 OTP/ngày/SĐT & IP, kèm CAPTCHA; sai mật khẩu/OTP 5 lần khóa 5 phút.

### 3.3. Đổi lịch, Hủy lịch & Đổi ý dịch vụ tại ghế
- **Phạm vi Đổi lịch (`Reschedule`):** Chỉ cho phép đổi **Ngày / Giờ** trong cùng `BranchId` (giữ nguyên `BarberId` đã chọn hoặc chuyển sang *"Để tiệm sắp xếp"* nếu thợ đó bận ở khung giờ mới, và kiểm tra lại lịch trống/Capacity); **không đổi `BranchId` và không đổi danh sách dịch vụ** trên màn đổi lịch (khách muốn đổi chi nhánh hoặc đổi dịch vụ trước khi đến tiệm thì hủy lịch cũ và đặt lịch mới).
- **Giới hạn chống lách luật hủy muộn:** Tối đa **`MAX_RESCHEDULES_PER_BOOKING = 2` lần khách tự đổi trên mỗi Booking** (ngăn hành vi cứ trước 121 phút lại đẩy lịch sang tuần sau liên tục). `Staff` dời lịch giúp khách (`byShop = true`) không bị chặn bởi trần này.
- **Mốc thời gian Đổi lịch:** Khách tự đổi trên web/app cần trước **≥ 120 phút** (`FREE_CANCEL_MINUTES`), giữ nguyên `UnitPrice` lúc đặt; **chặn khách tự đổi khi `< 120 phút`** (muốn đổi sát giờ phải gọi chi nhánh để `Staff` xử lý qua `byShop = true` — bắt buộc nhập lý do, không sinh vi phạm, lưu vết trực tiếp trên `Bookings` qua 3 cột `RescheduledByUserId`, `RescheduledAt`, `RescheduleReason` để `BranchManager` hậu kiểm, không tạo bảng `AuditLogs`).
- **Sửa / gọi thêm dịch vụ tại ghế (chỉ `Staff`):** Khách không tự sửa dịch vụ trên web/app, nhưng khi lịch đang ở **`CHECKED_IN` hoặc `IN_PROGRESS`**, `Staff` được phép thêm/bớt dịch vụ trong `BookingServices` theo yêu cầu thực tế tại ghế (nếu đã gán thợ thì kiểm tra thợ đó có kỹ năng trong `BarberServices`) trước khi bấm *"Thu tiền & Hoàn tất"*.
- **Hủy — khách tự hủy trên web/app (qua tài khoản hoặc Cookie / `/lookup`):**
  - Đang ở `PENDING_CONFIRMATION`: hủy tự do, không vi phạm.
  - Đang ở `CONFIRMED`, còn **≥ 120 phút:** miễn phí, không vi phạm.
  - Đang ở `CONFIRMED`, còn **< 120 phút:** hiện hộp thoại cảnh báo rõ sẽ ghi nhận 1 vi phạm (`LateCancel`) và gợi ý gọi chi nhánh nếu muốn xin dời giờ; nếu khách vẫn xác nhận hủy -> ghi 1 vi phạm `LateCancel` (không tự khóa tài khoản).
- **Hủy tại quầy (`Staff`/`Admin`), theo `CancelReasons.HasViolation`:**
  - **Không vi phạm (`HasViolation = 0`):** lỗi tiệm, quá tải đột xuất, từ chối `PENDING_CONFIRMATION` (không nghe máy/spam), khách gọi báo sự cố chính đáng, bất khả kháng — bắt buộc ghi lý do.
  - **Có vi phạm (`HasViolation = 1`):** khách báo hủy sát giờ không lý do chính đáng, vắng mặt (`NO_SHOW`).

### 3.4. Duyệt lịch chờ xác nhận, Check-in, Điều phối Thợ tại quầy & Xử lý khách đến muộn
- **Duyệt lịch chờ xác nhận (`PENDING_CONFIRMATION -> CONFIRMED`):** Màn `Reception` có tab **"Chờ xác nhận"** báo chuông realtime cho `Staff` gọi điện xác nhận các lịch `PENDING_CONFIRMATION` (`Guest`, `Customer` mới, hoặc toàn bộ `Customer` khi bật `REQUIRE_CONFIRM_FOR_CUSTOMERS = true`). Khi bấm **Duyệt**, hệ thống kiểm tra lại lịch trống của `BarberId` (nếu khách chọn đích danh) hoặc Capacity chi nhánh tại khung giờ đó (nếu vừa hết chỗ/kẹt thợ, `Staff` thỏa thuận đổi giờ hoặc chuyển sang *"Để tiệm sắp xếp"* ngay cho khách trước khi duyệt). Sau `GUEST_CONFIRM_EXPIRE_MINUTES = 30` phút trong giờ mở cửa chưa xử lý -> hiện cảnh báo đỏ nhắc `Staff`.
  - **Kiểm tra trước khi duyệt (báo trùng giờ):** thẻ lịch chờ duyệt tự hiện (chỉ đọc) — *trùng lịch đã xác nhận* của cùng thợ (kèm giờ, tên khách, mã lịch, link xem), *cũng đang chờ cùng thợ và giờ* (chỉ duyệt được một), hoặc *chưa gán thợ: còn N thợ rảnh / hết thợ rảnh*. Khi đang trùng, nút **Duyệt lịch** bị khóa; phần **Gợi ý xử lý** đưa các nút *"Đổi sang <thợ> & duyệt"* (thợ rảnh, đủ `BarberServices`) và liên kết *đổi giờ* ở chi tiết lịch. Điều kiện trùng giống hệt bước kiểm tra khi bấm Duyệt (lịch `CONFIRMED` / `CHECKED_IN` / `IN_PROGRESS` của cùng `BarberId`).
- **Check-in & Điều phối Thợ tại quầy (`Reception Queue`):**
  - Check-in mở trong vòng **60 phút trước giờ hẹn** (cho phép sớm hơn nếu chi nhánh đang còn ghế trống). Mọi lịch ở trạng thái **`CHECKED_IN`** (gồm khách `Booking` đã tới tiệm và khách `Walk-in`) tạo thành **hàng chờ phục vụ tại quầy**.
  - **Phân bổ & điều phối thợ tại quầy:**
    1. **Khách đã chọn đích danh `BarberId` khi đặt online:** hệ thống giữ sẵn `BarberId` đó từ `CONFIRMED` sang `CHECKED_IN` và `IN_PROGRESS`. Nếu đến giờ cắt thợ đó đang bị trễ khách trước và khách không muốn đợi thêm -> `Staff` bấm **1 chạm đổi `BarberId` sang thợ rảnh** (`assignBarber`) và đưa lên ghế ngay (`IN_PROGRESS`), gửi thông báo cho thợ cũ/thợ mới.
    2. **Khách chọn *"Để tiệm sắp xếp"* (`BarberId = NULL`) hoặc `Walk-in`:** `Staff` chọn 1 thợ đang rảnh tay (đáp ứng đủ `BarberServices`) -> gán `BarberId` và bấm **`IN_PROGRESS`** lên ghế ngay; hoặc nếu đến quầy khách mới xin đợi thợ quen thì `Staff` gán trước `BarberId` ngay trên trạng thái **`CHECKED_IN`** để đưa vào hàng đợi riêng của thợ đó.
- **Hệ thống KHÔNG BAO GIỜ tự hủy lịch `CONFIRMED`** và không tự sinh vi phạm khi quá giờ hẹn.
- **Khi lịch hôm nay bị `CANCELLED` hoặc `NO_SHOW`:** Suất ghế (Capacity) nhả trống ngay lập tức; màn `Reception` gợi ý để `Staff` **1 chạm đẩy khách đang chờ (`CHECKED_IN` — ưu tiên khách `Walk-in` chờ lâu nhất phù hợp `BarberServices`) lên ghế phục vụ ngay (`IN_PROGRESS`)**, đồng thời tự động cập nhật lại `StartAt` / `BarberId` thực tế.
- **Quá giờ hẹn chưa check-in (`NOSHOW_ALERT_MINUTES = 10`):** Hệ thống cảnh báo trên màn `Reception`, `Staff` gọi điện cho khách và quyết định **1 trong 3 hướng**:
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
- Hệ thống **không** áp trần số lịch mở cho khách (đã bỏ khóa trần lịch mở ngày 2026-12-17), nên Walk-in cũng không bị giới hạn.
- Vẫn áp dụng đủ: kiểm tra ca thợ & `BarberServices`, không chồng khung giờ đang phục vụ của thợ được gán, tính **hoa hồng 10%** khi `Completed`.

### 3.7. Ma trận trạng thái `Bookings.Status` (7 trạng thái)
| Trạng thái | `BarberId` | Ý nghĩa | Đường vào / chuyển tiếp hợp lệ |
|---|---|---|---|
| `PENDING_CONFIRMATION` | `NULL` hoặc `BarberId` (nếu khách chọn đích danh) | Lịch `Guest` / `Customer` mới (hoặc toàn bộ `Customer` khi `REQUIRE_CONFIRM_FOR_CUSTOMERS = true`) chờ `Staff` gọi điện xác nhận | `-> CONFIRMED` (`Staff` bấm duyệt sau khi check lịch thợ/Capacity); `-> CANCELLED` (`Staff` từ chối spam/không nghe máy hoặc khách tự hủy) |
| `CONFIRMED` | `NULL` hoặc `BarberId` (nếu khách chọn đích danh) | Lịch đã xác nhận (`Customer` quen vào thẳng khi `REQUIRE_CONFIRM_FOR_CUSTOMERS = false`; lịch `PENDING_CONFIRMATION` sau khi `Staff` duyệt) | `-> CHECKED_IN` (`Staff`); `-> CANCELLED` (khách/`Staff`/`Admin`); `-> NO_SHOW` (`Staff` bấm `markNoShowManual`) |
| `CHECKED_IN` | `NULL` hoặc `BarberId` (đã chọn online hoặc đợi thợ quen) | Khách đã đến tiệm đang ngồi chờ (Booking đã check-in hoặc Walk-in vừa tạo) | `-> IN_PROGRESS` (`Staff` gán/giữ `BarberId` bắt buộc & đưa lên ghế — cho phép đổi sang thợ rảnh nếu khách đồng ý); `-> CANCELLED` (`Staff`/`Admin`) |
| `IN_PROGRESS` | **`NOT NULL`** | Đang thực hiện dịch vụ tại ghế | `-> COMPLETED` (`Staff` bấm **Thu tiền & Hoàn tất** khi đã thu đủ tiền; nếu PayOS lỗi thì giữ `IN_PROGRESS` để tạo lại link hoặc thu `Cash` ngay tại quầy); `-> CANCELLED` (hủy giữa chừng bất khả kháng — chỉ `Staff`/`Admin`, bắt buộc lý do, hoa hồng `= 0`, không thu tiền) |
| `COMPLETED` | **`NOT NULL`** | Đã hoàn thành **và** đã thu đủ tiền (trạng thái cuối) | Ghi `CompletedAt`, snapshot hoa hồng `CommissionAmount` cho `BarberId` |
| `CANCELLED` | `NULL` / `BarberId` | Đã hủy (trạng thái cuối) | Ghi `CancelledAt`, `CancelReasonId`; ghi 1 vi phạm nếu hủy từ `CONFIRMED` với `HasViolation = 1` (hoặc vượt trần hủy miễn phí 30 ngày) |
| `NO_SHOW` | `NULL` / `BarberId` | Khách vắng mặt không báo (trạng thái cuối) | Ghi `CancelledAt`, ghi 1 vi phạm |

### 3.8. Đặt kèm Cocktail (18+), Đồ uống & Bánh nhẹ (`Pre-order Lounge Refreshments` — mới ở V4.3)
- **Mục tiêu & thiết kế dữ liệu (0 bảng mới):**
  - Tận dụng `Categories` (`Type = 'PRODUCT'`), `Products` (thêm `RequiresAge18 BIT DEFAULT 0`, `IsPreorderable BIT DEFAULT 0`) và `BranchInventories` (tồn kho theo chi nhánh).
  - Danh sách món khách order kèm lịch lưu tại `Orders` (thêm `BookingId INT NULL FK -> Bookings`, `Status VARCHAR(20) DEFAULT 'COMPLETED'` nhận `PREORDER_PENDING` / `LOUNGE_SERVED` / `COMPLETED` / `CANCELLED`, `Age18Confirmed BIT DEFAULT 0`; cho phép `StaffUserId IS NULL` khi ở `PREORDER_PENDING`) và `OrderItems` (thêm `PrepNote NVARCHAR(200) NULL`).
- **Quy tắc khi đặt lịch (`/book`):**
  1. Chỉ hiển thị các món đang mở bán (`IsActive = 1`, `IsPreorderable = 1`) và còn tồn (`StockQuantity > 0`) tại **chi nhánh (`BranchId`)** khách đang chọn.
  2. Khách có thể chọn món, số lượng và ghi chú pha chế (*ít đá, ít đường, độ cồn nhẹ*).
  3. **Quy tắc tuân thủ cho `Cocktail (18+)` (`RequiresAge18 = 1`):** bắt buộc hiển thị cảnh báo đồ uống có cồn và yêu cầu khách **tick xác nhận đủ 18 tuổi** trước khi chốt lịch; giới hạn tối đa **`MAX_COCKTAILS_PER_GUEST = 2` ly Cocktail / người** (đảm bảo an toàn khi cắt tóc/cạo mặt) và tổng **`<= MAX_LOUNGE_ITEMS_PER_BOOKING = 5` món / lịch** để chống đặt ảo.
  4. Màn xác nhận tách rõ: `Tạm tính dịch vụ` + `Tạm tính Cocktail/Đồ uống/Bánh` = `Tổng dự kiến` (thu 1 lần tại quầy).
- **Quy tắc khi Đổi lịch, Hủy lịch & Phục vụ tại quầy:**
  - **Không trừ tồn kho** khi mới đặt lịch online (tránh bom lịch làm kẹt tồn kho ảo).
  - **Hủy lịch** (`/account/bookings`, `/lookup` hoặc tại quầy) → tự động chuyển `Orders.Status = 'CANCELLED'`, không trừ kho.
  - **Đổi giờ** → giữ nguyên order kèm theo.
  - **Check-in & Hàng đợi pha chế Lounge (`Lounge Prep Queue`):** khi khách `CHECKED_IN`, màn hình Lễ tân (`/console/reception`) tự động hiện danh sách Cocktail/Đồ uống/Bánh khách đã pre-order với 2 trạng thái gọn: **`PREORDER_PENDING` (Chờ chuẩn bị) -> `LOUNGE_SERVED` (Đã phục vụ)** (kèm nhắc đối chiếu đủ 18 tuổi nếu có `Cocktail 18+`). Khi khách thanh toán xong tại quầy -> chốt đồng thời `Booking` (`COMPLETED`) + `Order` (`COMPLETED`), trừ tồn kho chi nhánh và ghi **2 dòng `Payments` (`BOOKING` + `POS`) trong cùng 1 DB Transaction** (giữ nguyên `CHECK Exclusive Arc` để không phá công thức hoa hồng 10% dịch vụ & COGS sản phẩm). Nếu món lỡ hết tại quầy, lễ tân bỏ món đó trước khi thu tiền, không ảnh hưởng dịch vụ cắt tóc.

### 3.9. Cảnh báo dị ứng & An toàn hóa chất (`Chemical Safety Alert` — mới ở V4.3)
- **Mục tiêu & thiết kế dữ liệu (0 bảng mới):**
  - Lưu danh sách dị ứng/nhạy cảm trên bảng **`Customers`** (`AllergyTags NVARCHAR(200) NULL` gồm *Thuốc nhuộm, Thuốc uốn, Tinh dầu bạc hà, Da đầu nhạy cảm, Khác* + `AllergyNote NVARCHAR(300) NULL`) để dùng chung toàn chuỗi cho **cả `Customer` lẫn `Guest`** và tự động gộp khi `Guest` đăng ký tài khoản.
  - Đánh dấu cờ dịch vụ có sử dụng hóa chất (`HasChemical BIT NOT NULL DEFAULT 0`) trên bảng `Services` (vd: Uốn, Nhuộm, Tẩy tóc) và cờ xác nhận (`ChemicalAlertAck BIT NOT NULL DEFAULT 0`) trên `Bookings`.
- **Luồng nghiệp vụ 3 điểm chạm:**
  1. **Khai báo (`/account/profile` hoặc `/book`):** `Customer` cập nhật thông tin dị ứng 1 lần, tự động áp dụng cho mọi lần đặt lịch sau trên toàn chuỗi; `Guest` tick khai báo trực tiếp nếu có.
  2. **Cảnh báo lúc đặt lịch (`/book`):** Khi khách chọn ít nhất 1 dịch vụ có hóa chất (`HasChemical = 1`) và có khai báo dị ứng, hệ thống hiển thị **cảnh báo an toàn** và yêu cầu khách xác nhận sẽ trao đổi kỹ với thợ trước khi thực hiện.
  3. **Cảnh báo đỏ tại Quầy & Màn hình Thợ (`/console/reception`, `/console/barber/today`, `/console/bookings/:id`):** Tự động gắn **badge/banner cảnh báo đỏ (`Chemical Safety Alert`)** kèm chi tiết chất gây dị ứng ngay trên thẻ lịch hẹn để `Staff` và `Barber` kiểm tra, test phản ứng da đầu trước khi dùng hóa chất/sản phẩm tạo kiểu.

### 3.10. Gợi ý đẩy khách lên ghế sớm (`Early Pull-Up` — mới ở V4.3)
- **Điều kiện kích hoạt:** Khi một thợ hoàn tất lượt cắt sớm hơn dự kiến hoặc một lịch sát giờ vừa bị hủy/`NO_SHOW` làm trống ghế ngay lập tức.
- **Cơ chế gợi ý:** Hệ thống tự động **highlight** khách đang ở trạng thái `CHECKED_IN` phù hợp nhất (khớp tay nghề thợ trống, ưu tiên đúng thợ khách chọn hoặc khách chờ lâu nhất).
- **Nguyên tắc kiểm soát (Human-in-the-loop):** Hệ thống **tuyệt đối không tự ý chuyển trạng thái** hay tự đẩy khách lên ghế; `Staff` lễ tân phải kiểm tra thực tế tại quầy và **tự bấm xác nhận** gán thợ / bắt đầu phục vụ (`CHECKED_IN -> IN_PROGRESS`).

### 3.11. Công tắc "Tạm ngưng nhận Walk-in" khi quá tải (`Pause Walk-in` — mới ở V4.3)
- **Quyền hạn:** `BranchManager` (hoặc `Admin`) bật/tắt theo từng chi nhánh (`BranchId`), lưu cột `Branches.WalkInPausedDate DATE NULL` (0 bảng mới; `= Today` là đang tạm ngưng, sang ngày mới tự mở lại không cần Cron).
- **Tác dụng:** Vào giờ cao điểm cuối tuần khi hàng chờ `CHECKED_IN` quá đông, bật công tắc sẽ khóa nút tạo mới `Walk-in` tại quầy của chi nhánh đó (không ảnh hưởng lịch đặt online đã `CONFIRMED`) để bảo vệ đúng giờ cho khách đặt trước; tự động mở lại khi Quản lý tắt công tắc hoặc sang ngày làm việc mới.

### 3.12. Ghi chú bàn giao giữa 2 ca Lễ tân (`Shift Handover Note` — mới ở V4.3)
- **Mục đích:** Đảm bảo thông suốt thông tin vận hành tại quầy khi chuyển giao từ Ca Sáng sang Ca Chiều – Tối (0 bảng mới — lưu trên `Branches`: `HandoverNote NVARCHAR(500) NULL`, `HandoverDate DATE NULL`, `HandoverByUserId INT NULL`, `HandoverAckByUserId INT NULL`).
- **Luồng hoạt động:** Cuối ca, `Staff` nhập nhanh 1 ghi chú bàn giao theo chi nhánh & ngày làm việc (vd: *khách VIP sắp tới, đơn Cocktail đặc biệt cần chuẩn bị, lịch chờ gọi xác nhận lại*). Ghi chú mới nhất hiển thị cố định ngay đầu màn hình `/console/reception` cho nhân sự ca sau đọc và **xác nhận đã nhận**. Người vừa ghi ghi chú **không thấy nút xác nhận** (chỉ nhân sự khác/ca sau mới xác nhận); trạng thái hiển thị *"Chờ ca sau xác nhận"* → *"Đã xác nhận bởi X"*.

### 3.13. ~~Khóa tạm slot 5 phút khi đang điền form~~ (`Temporary Slot Hold` — **ĐÃ BỎ** ngày 2026-12-15)
- **Đã bỏ hoàn toàn:** không còn khóa tạm trong `IMemoryCache`, không còn đồng hồ đếm ngược `05:00` trên `/book`, không còn endpoint `BOOK-06` và khóa chính sách `SLOT_HOLD_MINUTES`.
- **Cách hoạt động hiện tại:** lưới giờ `BOOK-01` chỉ trừ các lịch đã tạo (`CONFIRMED` / `CHECKED_IN` / `IN_PROGRESS`). Khi khách bấm **Đặt lịch**, `BOOK-02` kiểm tra lại khung giờ ngay trong DB Transaction; nếu vừa có người khác chốt trước thì trả `SLOT_UNAVAILABLE` (409) để khách chọn giờ khác.
- **Đánh đổi chấp nhận:** hai khách có thể cùng thấy một giờ trống trong lúc điền form và người chốt sau sẽ bị báo hết chỗ; đổi lại bỏ được trạng thái giữ chỗ tạm và đơn giản hóa `/book`.

### 3.14. Rút gọn luồng đặt lịch cho Khách cũ (`Fast-Track Returning Customer` — mới ở V4.3)
- **Mục đích:** Rút ngắn thời gian đặt lịch cho khách quen (`Customer` đã đăng nhập và đã có hồ sơ đầy đủ).
- **Luồng hoạt động:** Khách mới / `Guest` đi đủ bước (nhập Họ tên, SĐT, khai báo dị ứng). Với `Customer` cũ, hệ thống tự nạp sẵn thông tin cá nhân & khai báo dị ứng từ `/account/profile` (cho phép bấm *"Chỉnh sửa"* nếu muốn đổi), rút gọn luồng đặt lịch chỉ còn **2 bước chính: Chọn dịch vụ (và Cocktail nếu muốn) → Chọn giờ & Chốt**.


### 3.15. Đặt lịch hộ khách qua tổng đài (`Phone Booking` — đồng bộ mã)
- **Bối cảnh:** khách gọi điện hẹn giờ ở tương lai. `REC-04` chỉ tạo `Walk-in` (giờ hiện tại), nên `Staff` dùng lại luồng `/book` (`BOOK-02`) ở **chế độ nhân viên**.
- **Cách vào:** nút **"+ Đặt lịch qua điện thoại"** trên màn Điều phối (chỉ `Staff`) → `/book` hiện banner *"Đặt lịch hộ khách qua tổng đài"* kèm nút **← Về Điều phối**.
- **Quy tắc:**
  - Nhập Họ tên + SĐT khách như `Guest` (tạo/tái dùng `Customers` theo SĐT, gộp theo `Users` cùng SĐT); chi nhánh **bị khóa** theo chi nhánh của `Staff` (khác chi nhánh → 403).
  - Nguồn lịch `Bookings.BookingSource = 'PHONE'` (CHECK có 4 giá trị: `ONLINE_GUEST`, `ONLINE_CUSTOMER`, `WALK_IN`, `PHONE`; script `09_booking_source_phone.sql`); trạng thái vào thẳng **`CONFIRMED`** vì `Staff` đã xác nhận bằng lời; `CreatedByUserId` = `Staff`.
  - Dùng lại toàn bộ kiểm tra của `BOOK-02`: lưới 20 phút, ngày nghỉ, sức chứa/thợ rảnh, trùng giờ của khách, dị ứng/hóa chất, pre-order Lounge.
  - **Bỏ** Turnstile, honeypot, rate-limit theo IP/fingerprint; **không** ghi cookie `pbs_guest_token` lên máy lễ tân.
  - Vẫn chịu **luật `Guest`**: dịch vụ cơ bản `≤ 60 phút`, không chọn đích danh thợ `MASTER`.
  - Ngưỡng cảnh báo no-show dùng mốc của `Guest` (`NOSHOW_ALERT_MINUTES`).
- **Hiển thị:** nhãn **"Tổng đài"** trên danh sách lịch (bộ lọc nguồn: Online / Tổng đài / Walk-in), "Đặt qua tổng đài" ở trang chi tiết.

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
- Lịch phải **kết thúc không trễ hơn `CloseTime`** (`EndAt ≤ CloseTime`). VD đóng 20:00, lịch ước tính 45 phút phải bắt đầu muộn nhất lúc 19:15.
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

### 5.2. Voucher & giảm giá — ĐÃ BỎ
- Không còn nhập voucher/giảm giá ở quầy và POS. API trả `DISCOUNT_DISABLED` nếu `discountAmount > 0`. Mọi đoạn khác trong tài liệu nhắc tới giảm giá không còn hiệu lực.
- Cột `Discount*` trong DB được giữ để hóa đơn cũ vẫn khớp số tiền; khóa chính sách `MAX_DISCOUNT_*` không còn tác dụng.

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

- **Excel (`.xlsx`, xử lý tại trình duyệt, không thêm endpoint):** `BranchManager`/`Admin` xuất tồn kho và sổ cái; nhập lô `STOCK_IN` từ file mẫu (form `STOCK_IN` nhập nhiều dòng, file Excel chỉ để điền nhanh các dòng; dòng để trống số lượng được bỏ qua, có dòng lỗi thì không ghi gì, tối đa 500 dòng / 2 MB). Số phiếu nhập không được trùng trong cùng chi nhánh. Chưa hỗ trợ kiểm kê bằng Excel.

- **Báo cáo thất thoát (chỉ `Admin`):** tab "Thất thoát" tổng hợp `INTERNAL_USE`, `DAMAGED`, `ADJUSTMENT` theo chi nhánh và người ghi, giá trị theo giá vốn hiện tại, xuất được Excel.

### 6.2. Chuyển hàng tay giữa chi nhánh (ngoài phạm vi có kiểm soát)
- **Không** dùng `ADJUSTMENT` cho việc mượn/chuyển hàng — sẽ làm bẩn báo cáo thất thoát kiểm kê.
- **Gửi:** `BranchManager` chi nhánh xuất (hoặc `Admin`) lập phiếu nhiều sản phẩm, ghi `TRANSFER_OUT`; kho gửi bị trừ ngay.
- **Nhận:** phiếu hiện ở "Hàng đang chuyển" của chi nhánh nhận; `BranchManager` bên nhận (hoặc `Admin`) bấm **Nhận**, ghi `TRANSFER_IN` chung `ReferenceCode` dạng `TRANSFER-CN<gửi>-CN<nhận>-<YYYYMMDD>-<hậu tố>`, đúng số lượng đã gửi, chỉ một lần. Thiếu/hỏng: nhận đủ rồi ghi `DAMAGED`/`ADJUSTMENT`. Chưa có chức năng hủy phiếu đã gửi.
- `Admin` hậu kiểm các mã bị lệch (`SUM(OUT) + SUM(IN) <> 0`, không tính phiếu đang đi đường).
- Mọi giao dịch kho bắt buộc `Note` + `PerformedByUserId` để `Admin` hậu kiểm.

---

## 7. Lịch ca & Nghỉ phép

- **Đăng ký ca (`WeeklyRosters`):** mở theo tuần (bắt đầu thứ Hai), có hạn chót và `minShiftsPerStaff`; `Barber` & `Staff` đăng ký trước hạn.
- **Công bố lịch (`publishRoster`):** lưu theo **`(UserId, WorkDate, ShiftId)`** cho **cả `Barber` và `Staff`**; chống gộp ca cách quãng; **giữ giờ nghỉ trưa**; cảnh báo nhân sự thiếu ca tối thiểu trước khi publish; khóa sửa sau khi publish.
- **Nghỉ phép (`LeaveRequests`):** gửi đơn không trùng ngày; có nút **rút đơn** khi `Pending`. `BranchManager` **bị chặn duyệt** nếu thợ đang có lịch `CONFIRMED` / `CHECKED_IN` / `IN_PROGRESS` gắn đích danh `BarberId` đó chưa xử lý/bàn giao, hoặc việc cho thợ nghỉ làm **sức chứa (Capacity) còn lại của ca đó nhỏ hơn số lịch đã nhận** ở bất kỳ khung giờ nào trong ngày nghỉ.
- **Đổi ca chéo với đồng nghiệp (`Shift Swap` — mới ở V4.3):**
  - Áp dụng cho các ca đã `Published` thuộc **cùng chi nhánh (`BranchId`)** và **cùng vai trò** (`Barber ↔ Barber` hoặc `Staff ↔ Staff`).
  - **Luồng 3 bước:** (1) Nhân sự A chọn ca muốn đổi & chọn đồng nghiệp B kèm lý do → (2) Đồng nghiệp B nhận thông báo, bấm **Đồng ý** hoặc **Từ chối** → (3) `BranchManager` duyệt 1 chạm (hoặc từ chối).
  - **Ràng buộc an toàn:** Chỉ cho duyệt khi không làm 1 người bị trùng 2 ca cùng khung giờ, không vi phạm giờ nghỉ trưa, và **không đụng lịch khách đã đặt đích danh** `BarberId` của A hoặc B trong 2 ca cần đổi (nếu có lịch đích danh thì chặn duyệt cho tới khi bàn giao xong). Khi duyệt thành công, hệ thống tự hoán đổi 2 bản ghi lịch làm trong cùng một DB Transaction và gửi thông báo cho cả A và B.


### 7.1. Điểm danh theo ca (`Attendance` — đồng bộ mã)
- **Mục đích:** xác nhận thợ/nhân viên thực sự có mặt ở ca đã được xếp (`WorkSchedules` sau `publishRoster`). Chỉ **một trạng thái: *Đã có mặt*** (chưa đánh dấu = chưa có mặt/vắng); không tính trễ, không có giờ ra.
- **Dữ liệu (0 bảng cho nhân sự ca):** `WorkSchedules.AttendedAt DATETIME2 NULL`, `AttendedByUserId INT NULL` (FK `Users`). Script `pbs-be/sql/07_attendance_simple.sql`.
- **`BranchManager` (`/console/attendance`):** chọn **ngày → ca (sáng/chiều… lấy từ `Shifts`) → điểm danh từng người** trong ca đó (nút *Có mặt* / *Gỡ*). Chỉ ghi được **cho ngày hôm nay** và đúng chi nhánh mình; xem được ngày đã qua nhưng chỉ đọc. API: `HR-09`.
- **Chấm công cho chính BM:** BM không có ca trong `WorkSchedules`, nên có bảng `ManagerAttendances (UserId, BranchId, WorkDate, AttendedAt, AttendedByUserId)` với `UNIQUE (UserId, WorkDate)`; BM **tự bấm** *"Tôi có mặt"* trong ngày. API: `HR-10` (xem), `HR-11` (tự chấm). Script `08_manager_attendance.sql`.
- **`Admin`:** chỉ **xem** *ngày → ca → trạng thái từng người* (lọc chi nhánh), kèm trạng thái chấm công BM; **không** có quyền ghi (`HR-09`, `HR-11` trả 403).
- **`Barber`/`Staff`:** chỉ thấy huy hiệu *Đã có mặt* ở tab Lịch của `My Shift`.
- **Liên động:** ca **đã điểm danh** bị chặn đổi ca chéo (`SHIFT_ATTENDED`) vì việc duyệt đổi ca xóa/tạo lại dòng `WorkSchedules`.

---

## 8. Blog, Chính sách & Báo cáo

- **Blog:** `Staff` & `Barber` viết/sửa (`Draft` -> `Pending`); `Admin` duyệt `Published` hoặc từ chối `Rejected` kèm lý do.
- **Chính sách:** toàn bộ tham số trong `PolicySettings` (§10).
- **Báo cáo Tỷ lệ khách quay lại theo từng thợ (`Barber Retention Rate` — mới ở V4.3):** tính `%` khách hàng quay lại chọn đích danh cùng một `Barber` từ lần thứ 2 trở lên trong kỳ báo cáo (từ dữ liệu `Bookings` `COMPLETED`), làm cơ sở đánh giá tay nghề và xét nâng hạng `JUNIOR -> SENIOR -> MASTER`.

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

## 9. Tổng quan Cơ sở dữ liệu — 30 bảng (Chuẩn BCNF, tối ưu phân luồng)

> **Quy tắc thiết kế (theo `database-design`):**
> - **Bỏ 7 bảng Lookup Enum tĩnh** (`Roles`, `BookingStatuses`, `PaymentPurposes`, `PaymentStatuses`, `InventoryTransactionTypes`, `LeaveStatuses`, `BlogStatuses`) -> chuyển thành cột `VARCHAR(30) NOT NULL` kèm `CHECK` constraint ngay trên bảng chính để giảm `JOIN` và đồng bộ trực tiếp với Enum ở Backend.
> - **Chỉ giữ 1 bảng danh mục động:** `CancelReasons` (vì có thuộc tính nghiệp vụ `HasViolation BIT NOT NULL`).
> - **Mô hình kế thừa nhân sự (Option 8A + 8C):** Giữ bảng con `Customers` (hỗ trợ `Walk-in` với `UserId = NULL`, thêm `AllergyTags`, `AllergyNote`) và `Barbers` (`TierLevel`, `IsWorking`, nối `BarberServices`); **bỏ `StaffMembers` & `BranchManagers`**, dùng `Users.Role` + `Users.BranchId` (với `CHECK` ràng buộc `BranchId IS NOT NULL` khi `Role IN ('BARBER','STAFF','BRANCH_MANAGER')`).
> - **Nâng cấp V4.3 gọn nhất:** Giữ nguyên 28 bảng V4.2, chỉ thêm **đúng 1 bảng mới `ShiftSwapRequests`** cho luồng đổi ca chéo 3 bước và mở rộng cột trên 5 bảng sẵn có (`Branches`, `Customers`, `Services`, `Products`, `Bookings`, `Orders`/`OrderItems`).

| Phân hệ | SL | Bảng & điểm nhấn thiết kế |
|---|---|---|
| **1. Tổ chức & Con người** | 6 | `Branches` (`CHECK CloseTime > OpenTime`, `WalkInPausedDate`, `HandoverNote`, `HandoverDate`, `HandoverByUserId`, `HandoverAckByUserId`), `BranchClosures` (2 Filtered Unique Index cho chi nhánh / toàn chuỗi), `Users` (`Role`, `BranchId`), `AuthTokens`, `Customers` (`UserId NULL` cho Guest/Walk-in, `BlockedUntilAt`, `AllergyTags`, `AllergyNote`), `Barbers` (`BarberId` = PK & FK tới `Users`) |
| **2. Danh mục & Năng lực** | 4 | `Categories` (`Type IN ('SERVICE','PRODUCT')`), `Services` (`HasChemical BIT DEFAULT 0`), `BarberServices` (`PK (BarberId, ServiceId)`), `Products` (`RequiresAge18 BIT DEFAULT 0`, `IsPreorderable BIT DEFAULT 0`) |
| **3. Đặt lịch, Hàng chờ & Vi phạm** | 4 | `CancelReasons` (`HasViolation`), `Bookings` (**`BarberId INT NULL`** kèm `CHECK (Status NOT IN ('IN_PROGRESS','COMPLETED') OR BarberId IS NOT NULL)`, `Status` 7 giá trị `CHECK`, `GroupCode`, `GuestAccessToken`, `RescheduleCount`, `BarberNote NVARCHAR(500) NULL`, `ChemicalAlertAck BIT DEFAULT 0`, `Discount* CHECK`), `BookingServices`, `Violations` |
| **4. POS, Kho & Thanh toán** | 5 | `BranchInventories` (`PK (BranchId, ProductId)`, `CHECK StockQuantity >= 0`), `InventoryTransactions` (`Type` 7 giá trị `CHECK`), `Orders` (`BookingId NULL`, `Status` 4 giá trị `PREORDER_PENDING`/`LOUNGE_SERVED`/`COMPLETED`/`CANCELLED`, `Age18Confirmed`, `StaffUserId NULL` khi pre-order, `Discount* CHECK`), `OrderItems` (`PrepNote`), `Payments` (**`BranchId NOT NULL`**, `Purpose IN ('BOOKING','POS')`, **CHECK Exclusive Arc** `BookingId` XOR `OrderId`) |
| **5. Lịch ca & Nghỉ phép** | 8 | `Shifts`, `WeeklyRosters`, `RosterRequirements`, `ShiftRegistrations`, `WorkSchedules` (`UNIQUE (UserId, WorkDate, ShiftId)`, **`AttendedAt`, `AttendedByUserId`** — điểm danh), **`ManagerAttendances`** *(đồng bộ mã: chấm công BM theo ngày, `UNIQUE (UserId, WorkDate)`)*, `LeaveRequests`, **`ShiftSwapRequests`** *(mới V4.3: đổi ca chéo 3 bước `PENDING_PEER -> PENDING_MANAGER -> APPROVED/REJECTED/CANCELLED`)* |
| **6. Nội dung & Cấu hình** | 3 | `BlogPosts`, `Notifications`, `PolicySettings` (21 khoá) |
| **Tổng cộng** | **30** | **29 bảng nghiệp vụ + 1 bảng danh mục `CancelReasons`** |

### 9.1. Bộ 6 Composite Index cốt lõi (Luật 80–20 theo tải truy vấn)
1. **Tính sức chứa (Capacity) theo chi nhánh & khung giờ / Màn `Reception`:** `Bookings (BranchId, Status, StartAt, EndAt) INCLUDE (BarberId, GroupCode)`.
2. **Màn `BarberCalendar` & chống trùng lịch/ghế của thợ:** `Bookings (BranchId, BarberId, StartAt, EndAt) WHERE BarberId IS NOT NULL AND Status IN ('CONFIRMED','CHECKED_IN','IN_PROGRESS')`.
3. **Chống trùng giờ khách + Lịch sử `BarberNote` 3–5 lần gần nhất:** `Bookings (CustomerId, Status, CompletedAt DESC) INCLUDE (BarberId, BarberNote)`.
4. **Đếm vi phạm chưa miễn trong 90 ngày:** `Violations (CustomerId, IsExcused, CreatedAt DESC)`.
5. **Báo cáo Doanh thu, Hoa hồng & `Barber Leaderboard`:** `Bookings (BranchId, Status, CompletedAt) INCLUDE (BarberId, CommissionAmount)`.
6. **Báo cáo Dòng tiền / Đối soát két & PayOS (0 JOIN):** `Payments (BranchId, PaidAt) INCLUDE (Method, Purpose, Amount)`.
*(Bổ sung thêm Filtered Unique Index `Customers(UserId) WHERE UserId IS NOT NULL`, Filtered Index `Customers(GuestMobilePhone) WHERE UserId IS NULL`, và Index `Bookings(GuestAccessToken) WHERE GuestAccessToken IS NOT NULL` để tra nhanh lịch `Guest` qua Cookie).*

---

## 10. Bảng PolicySettings (21 khoá — đúng theo seed SQL)

| Khoá | Giá trị | Ý nghĩa |
|---|---|---|
| `SLOT_BASE_UNIT_MINUTES` | 20 | Đơn vị lưới khung giờ cơ sở (phút); thời lượng dịch vụ phải là bội số của giá trị này |
| `MIN_SLOT_GAP_MINUTES` | 40 | Bước nhảy nhịp mốc (phút) tính từ đầu ca khi chọn đích danh thợ (chống phân mảnh khe 20 phút chết). **Chỉ áp dụng khi khách chọn đích danh thợ**; ghế *"Để tiệm sắp xếp"* không dùng luật này (§3.1) |
| `MIN_BOOKING_LEAD_MINS` | 30 | Đặt trước tối thiểu (phút) |
| `MAX_ADVANCE_BOOKING_DAYS` | 14 | Đặt trước tối đa (ngày) |
| `MAX_GROUP_SIZE` | 3 | Số người tối đa trong 1 lượt đặt nhóm (`1–3`) |
| `GUEST_CONFIRM_EXPIRE_MINUTES` | 30 | Thời gian nhắc cảnh báo đỏ `Staff` gọi duyệt lịch chờ xác nhận (phút) |
| `REQUIRE_CONFIRM_FOR_CUSTOMERS` | false | Bắt buộc `Staff` gọi duyệt mọi lịch `Customer` (`false`: chỉ `Guest` & `Customer` mới chờ duyệt; `true`: 100% lịch online chờ duyệt) |
| `MAX_RESCHEDULES_PER_BOOKING` | 2 | Số lần khách tự đổi lịch tối đa trên mỗi Booking |
| `FREE_CANCEL_MINUTES` | 120 | Mốc hủy/đổi miễn phí (phút trước giờ hẹn) |
| `NOSHOW_ALERT_MINUTES` | 10 | Số phút giữ ghế / trễ giờ hẹn của `Guest` trước khi cảnh báo `Staff` gọi khách |
| `GRACE_PERIOD_CUSTOMER_MINUTES` | 15 | Số phút giữ ghế / trễ giờ hẹn linh hoạt của `Customer` đã xác thực trước khi cảnh báo `Staff` gọi khách |
| `VIOLATION_WINDOW_DAYS` | 90 | Cửa sổ ngày tính cộng dồn vi phạm |
| `BLOCK_VIOLATION_THRESHOLD` | 2 | Ngưỡng vi phạm chưa miễn để cảnh báo đỏ cho `Admin` xem xét khóa (hệ thống không tự khóa); ân xá xuống dưới ngưỡng thì tự gỡ khóa đang có |
| `BLOCK_DURATION_DAYS` | 30 | Số ngày khóa quyền đặt lịch online khi chạm ngưỡng |
| `BARBER_COMMISSION_PERCENT` | 10 | % hoa hồng thợ trên thực thu dịch vụ |
| `MAX_DISCOUNT_PERCENT` | 30 | Trần % giảm giá của `Staff` tại quầy |
| `MAX_DISCOUNT_AMOUNT` | 100000 | Trần số tiền giảm giá của `Staff` tại quầy (VNĐ) |
| `LOW_STOCK_THRESHOLD` | 5 | Ngưỡng cảnh báo sắp hết hàng |
| `BARBER_MONTHLY_KPI_BOOKINGS` | 60 | Chỉ tiêu số lịch `Completed`/tháng của thợ (KPI Leaderboard) |
| `MAX_COCKTAILS_PER_GUEST` | 2 | Số ly Cocktail (18+) tối đa cho mỗi người trong 1 lượt đặt (§3.8) |
| `MAX_LOUNGE_ITEMS_PER_BOOKING` | 5 | Tổng số món Cocktail/Đồ uống/Bánh tối đa trong 1 lịch đặt (§3.8) |

> Tên khoá phải khớp **chính xác** seed SQL. Code đọc theo `PolicyKey`; sai tên không báo lỗi mà âm thầm rơi về giá trị mặc định.

---

## 11. Yêu cầu Phi chức năng

1. **Khóa đồng thời:** DB transaction + row lock cho kiểm tra sức chứa (Capacity) chi nhánh khi chốt/duyệt đặt lịch, gán ghế thợ và trừ tồn kho POS (`WHERE StockQuantity >= qty`).
2. **Webhook bảo mật & idempotent:** Bắt buộc **xác thực chữ ký/checksum PayOS** trước khi xử lý; PayOS gửi lặp `Paid` hai lần -> bỏ qua lần hai.
3. **Bảo mật, chống DDoS & múi giờ:** `bcrypt` + `JWT`; Cloudflare WAF + Turnstile CAPTCHA + IP rate-limit cho endpoint đặt lịch `Guest`; HttpOnly Signed Cookie cho `GuestAccessToken`; mỗi endpoint nội bộ có middleware **kiểm vai trò và kiểm phạm vi chi nhánh**; atomic rate-limit OTP; **cố định App + SQL Server chạy giờ Việt Nam (`UTC+7`, `SE Asia Standard Time`) và giữ `SYSDATETIME()`** (không đổi sang `SYSUTCDATETIME()`).
4. **Cron mỗi phút:** gửi nhắc lịch sắp tới, cảnh báo đỏ `Staff` khi lịch `PENDING_CONFIRMATION` quá `GUEST_CONFIRM_EXPIRE_MINUTES` trong giờ mở cửa, tự mở khóa tài khoản hết hạn treo đặt online (`BlockedUntilAt <= SYSDATETIME()`), cảnh báo `Staff` khi khách quá giờ hẹn `NOSHOW_ALERT_MINUTES` chưa check-in.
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
| 11 | Báo cáo, Leaderboard, AI & `BarberNote` | V4.0: Vướng dòng cọc mất & chưa có ghi chú thợ | **Ba gốc thời gian (§8.1)**, **Barber Leaderboard (§8.2)**, **Quét mặt AI offline (§8.3)**, **1 cột `Bookings.BarberNote` (§3.4)** — tổng **20 khoá policy** |


### 12.1. Đồng bộ theo mã nguồn (2026-12-15)
| # | Chủ đề | Trước (tài liệu cũ) | Hiện tại (theo mã) |
|---|---|---|---|
| 1 | Điểm danh | Không có | `BM` điểm danh từng người theo ngày → ca (`HR-09`), BM tự chấm công (`HR-10/11`); `Admin` chỉ xem (§7.1) |
| 2 | Đặt lịch qua điện thoại | Ngoài phạm vi (`PhoneBooking`) | `Staff` đặt hộ trên `/book`, nguồn `PHONE`, vào thẳng `CONFIRMED` (§3.15) |
| 3 | Menu & quyền màn hình | Nêu chung theo vai trò | Menu console theo vai trò đúng `Layouts.tsx` (§2.3); `Admin` bỏ Danh sách lịch/Giao dịch/Thông báo; thêm màn **Khách hàng** cho `Staff`/`BM` |
| 4 | Bàn giao ca | `Staff` ghi & ca sau "đánh dấu đã tiếp nhận" | Người ghi không thấy nút xác nhận; nhãn *Chờ ca sau xác nhận* / *Đã xác nhận bởi* (§3.12) |
| 5 | Điều phối | Nhãn vi phạm hiện loại (vd *Không đến*) | Chỉ hiện số lần vi phạm (loại xem ở chi tiết) |
| 6 | Trang đích sau đăng nhập | Không nêu | `ADMIN`/`BM` → Dashboard (§2.3) |
| 7 | CSDL & API | 29 bảng, 68 endpoint | **30 bảng**, **70 endpoint** |
| 8 | Khóa tạm slot khi điền form | Khóa tạm 5 phút trong `IMemoryCache` + đếm ngược (`BOOK-06`, `SLOT_HOLD_MINUTES`) | **Bỏ hoàn toàn**; kiểm tra lại giờ khi chốt đặt (§3.13) |
| 9 | Ghế *"Để tiệm sắp xếp"* | Áp luật Pre-slotting chống phân mảnh như thợ đích danh | **Mở mọi khung giờ cắt được** (thợ đủ kỹ năng, trong ca, không trùng); Pre-slotting chỉ còn khi chọn đích danh (§3.1) |
| 10 | Duyệt lịch chờ | Chỉ biết trùng giờ khi bấm Duyệt (báo lỗi `BARBER_BUSY`) | Báo trùng và gợi ý đổi thợ ngay trên thẻ chờ duyệt (§3.4); panel *Gợi ý đưa khách lên ghế sớm* thiết kế lại |
| 11 | Thời lượng dịch vụ & khóa mốc (2026-12-16) | Yêu cầu `[StartAt, EndAt]` nằm trọn trong ca/giờ đóng cửa và khóa nguyên khối `[StartAt, EndAt]` | **Một mốc không giới hạn tổng số phút dịch vụ**; mỗi lịch chỉ khóa đúng **1 mốc** `[StartAt, StartAt + 20p)` (cả đặt online lẫn duyệt/gán thợ/dời lịch tại `Reception`) để thợ nhận khách khác trong lúc chờ thuốc nhuộm (§3.1) |
| 12 | Ràng buộc vận hành & phân quyền (2026-12-16) | `ADM-13` cho tạo/khóa `ADMIN` khác; `CHECK_IN`/`START` chưa kiểm tra đúng ngày; `HR-02` chưa chặn hạn đăng ký sau Thứ Hai; `HR-05` chưa chặn ngày nghỉ quá khứ | **1 `ADMIN` duy nhất** (chặn tạo mới/nâng quyền/khóa `ADMIN` với `403`); `CHECK_IN`/`START` chỉ hợp lệ trong ngày hôm nay (`NO_SHOW` chặn ngày tương lai); `HR-02` yêu cầu `RegistrationDeadline < WeekStartDate 00:00`; `HR-05` yêu cầu `StartDate >= TODAY` |
| 13 | Chính sách & lý do hủy (2026-12-17) | 26 khóa, trong đó 4 khóa trần lịch mở / hủy miễn phí 30 ngày không có code nào đọc; nút Hủy ở quầy tự lấy lý do đầu tiên; khách hủy không chọn lý do | **21 khóa** (bỏ `MAX_OPEN_BOOKINGS_PER_DAY`, `MAX_TOTAL_OPEN_BOOKINGS`, `NEW_CUSTOMER_MAX_OPEN`, `MAX_FREE_CANCELS_30D`, `GUEST_MAX_DURATION_MINUTES`, migration `13_remove_unused_policies.sql`). `Staff` **bắt buộc chọn** lý do `SHOP`/`BOTH` đang bật; lý do có `HasViolation` + lịch `CONFIRMED` → ghi vi phạm. Khách chọn lý do `CUSTOMER`/`BOTH` để thống kê; vi phạm phía khách vẫn tính theo `FREE_CANCEL_MINUTES` |
| 14 | Viết blog của Admin | Menu Admin không có mục Viết blog | Menu Admin có **Viết blog** (API & route vốn đã cho `ADMIN`) |
| 15 | Khóa đặt online (2026-12-17) | `BlockedUntilAt` chỉ là cờ, khách bị `Admin` khóa vẫn đặt được (khách không có vi phạm còn vào thẳng `CONFIRMED`) | `Admin` khóa → `BOOK-02` chặn khách tự đặt (`CUSTOMER_BLOCKED`), kể cả Guest cùng SĐT; tổng đài & Walk-in vẫn được; hệ thống vẫn **không tự khóa** |
| 16 | Báo cáo vi phạm từ nhân viên (2026-12-17) | Chỉ có vi phạm tự sinh từ hủy muộn / No-Show; hành vi xấu khác không có chỗ ghi | `Staff`/`BM` báo cáo (`REC-08`) → `Admin` duyệt/từ chối (`ADM-19/20`); bảng mới `CustomerReports` (**32 bảng**, **73 endpoint**), loại vi phạm `STAFF_REPORT`. Đồng thời sửa mã loại vi phạm trong code về `NO_SHOW`/`LATE_CANCEL` cho khớp CHECK của DB (trước đó No-Show / hủy muộn lỗi 500 trên SQL Server) |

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
