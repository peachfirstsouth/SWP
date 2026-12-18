# Kế hoạch vẽ 27 sơ đồ cho SRS (PBS)

> **Cập nhật 2026-12-16 (đã chốt với chủ dự án):** (1) công cụ vẽ là **draw.io** — xuất file `.drawio` (mxGraph XML) + SVG/PNG, không dùng Lucid; (2) **swimlane vẽ theo chiều dọc**: mỗi lane là một cột, luồng chạy từ trên xuống; (3) bố cục do script tự tính và kiểm tra, không dựa vào auto-layout của draw.io. Các đoạn nhắc "Lucid", "Standard Import JSON" và "lane ngang" bên dưới đã được điều chỉnh theo hướng này.

> Phạm vi: thay toàn bộ `[DIAGRAM PLACEHOLDER — …]` trong `docs/srs/*.md` và file `PBS_SRS_Final_With_Screenshots.docx` bằng sơ đồ thật.
> Nguyên tắc chất lượng: **sạch** — đường nối rõ nét, không cắt nhau, chữ không bị cắt/đè, không shape chồng nhau.

## 1. Hiện trạng

| Nhóm | Số lượng | Vị trí | Ký hiệu cần dùng |
|---|---|---|---|
| Context Diagram | 1 | `02` §I.1 | Hub-and-spoke (hệ thống ở giữa, tác nhân ngoài hai bên) |
| Swimlane nghiệp vụ BF-01…BF-10 | 10 | `02` §I.2 | **Swimlane dọc**, 5 loại shape và bảng màu của skill `process-flow-diagram` |
| ERD | 7 (1 tổng quan + 6 zone A–F) | `03` §I.3.1 | Crow's Foot |
| Use Case | 6 (Guest, Customer, Barber, Staff, BM, Admin) | `04` §I.4.3 | UML use case |
| Screen Flow | 3 | `05` §I.5.1.a | Flowchart theo route `SCR-xx` |
| **Tổng** | **27** | | |

Lưu ý về skill: `process-flow-diagram` chuẩn hóa cho **swimlane** (5 loại shape: Terminator, Manual Input, Data, Decision, Process) và xuất JSON cho Lucid. Ở dự án này chỉ dùng **phần quy ước trình bày** của skill (5 loại shape, bảng màu vàng = thao tác người / teal = hệ thống / navy = bắt đầu-kết thúc, banner, chú giải, nhãn Yes/No, Note xanh nhạt), còn định dạng xuất là draw.io và lane **dọc** (đổi so với mặc định của skill là lane ngang). Với 17 sơ đồ còn lại (context, ERD, use case, screen flow) áp dụng cùng quy tắc trình bày nhưng dùng ký hiệu đúng loại sơ đồ.

## 2. Quyết định đã chốt / còn mở

| # | Nội dung | Trạng thái |
|---|---|---|
| 1 | Công cụ: **draw.io**, xuất `.drawio` + SVG + PNG; JSON Lucid bỏ | ✅ chốt |
| 2 | Swimlane **dọc** (lane = cột, luồng từ trên xuống) | ✅ chốt |
| 3 | Nhãn tiếng Anh (khớp SRS) | mặc định, đổi được |
| 4 | Bảng màu mặc định của skill | mặc định, đổi được |
| 5 | Khổ trang docx: sơ đồ ≤ ~1050px rộng chèn **dọc**; rộng hơn (≤ ~1450px) chèn trong section **ngang** | đề xuất |
| 6 | Tách trang: BF-03 → 2, BF-04 → 2 | đề xuất |

## 3. Chuẩn "sạch" (tiêu chí nghiệm thu bắt buộc)

Mỗi sơ đồ phải qua **kiểm tra tự động = 0 lỗi** *và* tôi xem trực tiếp ảnh render trước khi chèn.

| # | Quy tắc | Cách đảm bảo |
|---|---|---|
| 1 | **Không đường nối nào cắt đường khác** | Bố cục theo **lưới cột/hàng**; mọi đường nối là elbow với `position` chỉ định **cả hai đầu** (không để draw.io tự định tuyến vì kết quả khó đoán); trình kiểm tra tính giao cắt từng cặp đoạn thẳng. Nếu có cắt: đổi thứ tự lane/cột, thêm cổng ra khác, hoặc tách trang. |
| 2 | **Không đường nào xuyên qua shape** | Kiểm tra đoạn thẳng với bounding box (trừ shape đầu/cuối). |
| 3 | **Chữ không bị cắt** | Ước lượng độ rộng chữ theo font (Arial 12px ≈ 6.6px/ký tự), tự xuống dòng, tối đa 3 dòng × 24 ký tự; nếu không vừa thì tăng `w`/`h` shape. Nhãn dài chuyển thành **Note** (ô xanh nhạt) thay vì nhét vào shape. |
| 4 | **Nhãn đường nối không đè shape/đường khác** | Nhãn "Yes/No/…" đặt trên đoạn thẳng đủ dài (≥60px), nền trắng; kiểm tra va chạm với bounding box. |
| 5 | **Không shape chồng nhau** | Kiểm tra giao bounding box, khoảng cách tối thiểu 30px ngang / 40px dọc. |
| 6 | **Mật độ vừa phải** | ≤ 25 shape/trang (swimlane); ≤ 12 entity/trang (ERD); ≤ 24 oval/hệ thống (use case). Vượt thì tách. |
| 7 | **Nhất quán** | Cùng loại shape cùng màu; chữ trắng trên nền màu; mọi nhánh decision có nhãn; có banner tiêu đề + legend. |
| 8 | **Đọc được khi in** | Chữ 12px; sơ đồ rộng ≤ 1050px (dọc) hoặc ≤ 1450px (ngang) để khi vừa khổ trang không bị thu nhỏ quá ~58% (≥ 7pt). Render PNG 2×. |
| 9 | **Swimlane dọc** | Lane = cột (tên lane ở đầu cột), mỗi hàng một bước, luồng chính từ trên xuống. Nhánh Yes đi thẳng xuống, nhánh No/ngoại lệ đi sang cột kế bên rồi nhập lại; mỗi khoảng giữa hai hàng có "kênh" ngang riêng cho từng đường nối. |
| 10 | **Đường nối chỉ vuông góc** | Chỉ đoạn ngang/dọc; không đường chéo (trừ khi ghi chú rõ). |

## 4. Quy trình kỹ thuật (công cụ sẵn có: Python, Node, Chrome/Edge; **không có** Graphviz/matplotlib/Lucid; draw.io MCP chưa cài nhưng không bắt buộc vì `.drawio` là XML thuần)

```
docs/srs/diagrams/
  PLAN.md                  (file này)
  src/<id>.py              dữ liệu từng sơ đồ: lane, node, edge, ghi chú
  lib/dg.py                mô hình node/edge, định tuyến vuông góc, kiểm tra §3,
                           xuất SVG và .drawio, render PNG bằng Chrome headless
  src/<id>.py              dữ liệu + bố cục từng sơ đồ
  build.py                 chạy một/nhiều sơ đồ: build -> validate -> xuất
  out/<id>.drawio          file mở/sửa được trong draw.io (đường nối là polyline có điểm gấp cố định)
  out/<id>.svg | .png      ảnh dùng để nhúng docx (PNG 2x)
```

Vòng lặp mỗi sơ đồ: **viết dữ liệu → build → validate (phải 0 lỗi) → render PNG → tôi xem ảnh → sửa → lặp**. Chỉ khi cả hai cùng đạt mới chuyển sang sơ đồ kế tiếp.

Tích hợp vào tài liệu: (1) thay khối `> **[DIAGRAM PLACEHOLDER …]**` trong `.md` bằng `![Figure — <tên>](diagrams/out/<id>.png)` (giữ phần mô tả cũ làm chú thích); (2) trong `.docx`, thay đoạn placeholder bằng ảnh (python-docx, giữ nguyên ảnh màn hình và bảng khác), thêm caption; (3) cập nhật mục lục (Update field).

## 5. Kế hoạch chi tiết từng sơ đồ

Số shape/entity là **ước lượng** từ mô tả trong SRS, sẽ chốt khi vẽ.

### 5.1 Context Diagram (1)

| ID | Nội dung | Bố cục | Rủi ro / xử lý |
|---|---|---|---|
| **CTX-01** | Hệ thống `Phantom Barber Shop (PBS)` ở giữa. Trái: Guest, Customer, Barber, Staff, Branch Manager, Admin. Phải: PayOS Payment Gateway, Cloudflare Turnstile, OTP Delivery Gateway. Luồng hai chiều có nhãn (bookings, dispatch, payments, rosters/attendance, reports, policies; payment link/webhook, CAPTCHA verify, OTP dispatch). | Một cột actor bên trái, một cột hệ thống ngoài bên phải, mỗi actor nối **ngang thẳng** vào khối trung tâm cao đủ để có 9 cổng riêng. | Nhãn luồng dài → dùng 2 đường song song (đi/về) hoặc 1 đường 2 mũi tên + nhãn có nền trắng. |

### 5.2 Swimlane nghiệp vụ (10) — dùng đúng skill `process-flow-diagram`

Lane theo placeholder trong SRS. Decision lấy từ các bước đánh số ở `02`.

| ID | Tên | Lanes (trên → dưới) | Shape ước lượng | Điểm cần chú ý |
|---|---|---|---|---|
| **BF-01** | Online & Phone Booking + Lounge Pre-Order | Guest/Customer/Staff · PBS System · Cloudflare Turnstile · Reception SignalR | 22–26 | Decision: còn chỗ? có pre-order? Customer đủ điều kiện → `CONFIRMED` hay `PENDING_CONFIRMATION`. Lane Turnstile/SignalR chỉ có 1–2 shape nên xếp lane System sát hai lane này để đường nối ngắn, không vượt qua lane khác. Nếu >25 shape thì tách "Booking" / "Pre-order". |
| **BF-02** | Guest Lookup, Self-Reschedule & Self-Cancel | Guest/Customer · PBS System · Turnstile · SignalR | 14–18 | Nhánh: tra cứu / đổi lịch (chặn <120 phút, ≤2 lần) / hủy (có LateCancel). Dùng làm **sơ đồ thử nghiệm** vì nhỏ. |
| **BF-03** | Reception Dispatch, Walk-In & Service Execution | Staff · Barber · Branch Manager · PBS System/MinuteCronWorker | 30–36 → **2 trang** | 03a: duyệt đặt lịch (Traffic Light) → check-in → gán thợ. 03b: bắt đầu dịch vụ → no-show/grace cảnh báo (cron 60s) → hoàn tất. Lane Barber xen giữa nên chú ý đường nối dọc không cắt lane Branch Manager. |
| **BF-04** | Booking & Retail POS Payment Settlement | Staff/BM · PBS System · PayOS Gateway | 28–32 → **2 trang** | 04a: Cash (booking + POS, **thu 0₫**, khóa dòng). 04b: PayOS (tạo link ngoài transaction → lưu `PayosPendingOrders` → webhook: kiểm HMAC → idempotent → **khớp số tiền** → áp giảm giá của mã đã trả → hoàn tất). Cập nhật đúng logic đã sửa hôm nay. |
| **BF-05** | Inventory Ledger & Inter-Branch Transfer | Source BM · Target BM/Admin · PBS System | 14–18 | Nhánh: STOCK_IN / INTERNAL_USE-DAMAGED-ADJUSTMENT / TRANSFER (hai hàng, **cùng mã `TRANSFER-CNx-CNy-…`**, chọn chi nhánh đối ứng, đối soát lệch). |
| **BF-06** | Weekly Roster Planning, Registration & Publishing | BM/Admin · Barber/Staff · PBS System | 14–18 | Trạng thái OPEN → hạn đăng ký → kiểm tối thiểu ca → PUBLISHED (tạo WorkSchedules). |
| **BF-07** | Daily Shift Attendance & BM Self-Attendance | Branch Manager · Admin (Read-Only) · PBS System | 10–14 | Admin chỉ xem: dùng đường đứt nét. Chặn đổi ca khi `AttendedAt` đã có. |
| **BF-08** | Peer Shift Swap & Leave Approval | Requester · Target Peer · BM/Admin · PBS System | 20–24 | Hai luồng song song (đổi ca / nghỉ phép) → dễ cắt nhau. Tách thành **hai nhóm cột** trong cùng trang, không chia sẻ lane dọc giữa chúng. |
| **BF-09** | Blog Publishing & Moderation | Author · Admin · PBS System | 10–14 | DRAFT/PENDING → PUBLISHED/REJECTED; xóa cache CAT-05/06. |
| **BF-10** | Violation Governance, Excuse & Branch Closure | Admin · PBS System/MinuteCronWorker | 14–18 | Hai nhánh: Excuse/SET_BLOCK và Closure (chặn khi còn lịch mở/trùng); job auto-unblock mỗi 60s. |

Mỗi trang BF có: banner `PHANTOM BARBER / <tên quy trình>`, legend (PBS, PayOS, Turnstile, SignalR…), Note xanh nhạt cho quy tắc nghiệp vụ (mã lỗi, chính sách như `FREE_CANCEL_MINUTES`).

### 5.3 ERD — Crow's Foot (7)

Mỗi entity là hộp 2 vùng: tên + (PK, FK, các thuộc tính nghiệp vụ chính lấy từ `01_schema_v4_3.sql`). Quan hệ: đường vuông góc, ký hiệu `1`, `0..1`, `0..N`, `1..N` đặt cách hộp ≥12px, **nhãn động từ** ("hosting", "placing"…) nằm ở giữa đoạn dài nhất. Entity thuộc zone khác hiển thị dạng **hộp mờ (chỉ tên)** để làm điểm nối, không liệt kê cột.

| ID | Nội dung | Entity | Rủi ro / xử lý |
|---|---|---|---|
| **ERD-00** | Overview (10 entity lõi) | Branch, User, Customer, Barber, Service, Product, Booking, Order, Payment, WorkSchedule | Branch là trung tâm nhiều quan hệ → đặt Branch ở giữa, các entity vòng quanh 2 tầng; không vẽ thuộc tính (chỉ tên) để giảm rối. |
| **ERD-A** | Zone A: Identity, Auth & Branch | Branch, BranchClosure, User, AuthToken, Customer, Barber | Quan hệ `User → Branch` hai kiểu (assign / handover) → hai đường riêng, nhãn riêng. |
| **ERD-B** | Zone B: Catalog & Skills | Category, Service, BarberService, Product, CancelReason | Bảng nối `BarberService` đặt giữa Barber(mờ) và Service. |
| **ERD-C** | Zone C: Bookings & Violations | Booking, BookingServiceItem, Violation (+ Branch, Customer, Barber, Service, CancelReason, User mờ) | Booking nhiều khóa ngoại → đặt Booking ở giữa, FK ra bốn phía. |
| **ERD-D** | Zone D: Orders, Payments, Inventory | Order, OrderItem, Payment, **PayosPendingOrder**, BranchInventory, InventoryTransaction (+ Booking, Product, Branch… mờ) | Có **Exclusive Arc** của Payment (Booking XOR Order): vẽ cung/ghi chú rõ. `PayosPendingOrder` không có FK tới entity khác ngoài Branch. |
| **ERD-E** | Zone E: HR, Rosters, Attendance, Leaves | Shift, WeeklyRoster, RosterRequirement, ShiftRegistration, WorkSchedule, ManagerAttendance, ShiftSwapRequest, LeaveRequest (+ Branch, User mờ) | **Khó nhất** (8 entity, Shift nối 3 bảng, WorkSchedule có 2 FK tới SwapRequest). Xếp theo tầng: Branch/User → WeeklyRoster/Shift → bảng con; trang ngang. |
| **ERD-F** | Zone F: Content & Config | BlogPost, Notification, PolicySetting (+ User mờ) | Đơn giản. |

### 5.4 Use Case — UML (6)

Khung hệ thống `Phantom Barber Shop (PBS)`; actor chính bên trái, actor phụ (PayOS, Turnstile, OTP) bên phải. Oval ghi `UC-xx` + tên ngắn lấy từ bảng UC ở `04`. `<<include>>` là mũi tên đứt nét. Để không cắt nhau, **nhóm oval theo cụm chức năng** (Booking, Payments & POS, Inventory, HR, Content, Admin) thành các cột; actor nối vào từng cột bằng đường ngang riêng.

| ID | Actor | Số UC | Ghi chú |
|---|---|---|---|
| **UC-Guest** | Guest (+ Turnstile, OTP) | 9 | `UC-03` include OTP & Turnstile; `UC-08` include `UC-07`. |
| **UC-Customer** | Customer | 11 | `UC-08`, `UC-13` include `UC-07`. |
| **UC-Barber** | Barber | 11 | Đơn giản. |
| **UC-Staff** | Staff (+ PayOS) | 22 | 2 cột oval; PayOS nối với `UC-26`, `UC-27`. |
| **UC-BM** | Branch Manager (+ PayOS) | 19 | 2 cột oval; trang ngang. |
| **UC-Admin** | Admin | 27 | **Phức tạp nhất**: 3 cột oval theo cụm (Giám sát vận hành / Báo cáo / Cấu hình chuỗi); `UC-33` ghi *(view-only)*. Trang ngang. |

### 5.5 Screen Flow (3)

Flowchart: mỗi node = hộp `SCR-xx` + route; đường nối = điều hướng. Xếp **theo tầng trái → phải** (điểm vào → màn con); node dùng chung (vd. `Console Booking Detail`) chỉ xuất hiện **một lần**, các luồng tới nó đi vào từ cùng một phía. Nhóm theo vai trò bằng khung nền.

| ID | Nội dung | Node | Ghi chú |
|---|---|---|---|
| **SF-1** | Public & Customer Account | SCR-01…16 (16) | Login ↔ Register/Reset; Customer: My Bookings → Detail → Cancel/Reschedule/Re-Book (`/book?rebook=:id`). |
| **SF-2** | Reception, POS & Barber | SCR-17…29, 37, 38 (15) | Hai điểm vào (Staff, Barber) dùng chung `Console Booking Detail`: đặt nó ở giữa hai nhóm. |
| **SF-3** | HR, Blog, Analytics & Chain Admin | SCR-30…36, 39…51 (20) | Nhiều node dạng "danh sách": dùng lưới 3 cột, mỗi cột một vai trò (Barber/Staff, BM, Admin). |

## 6. Thứ tự thực hiện

| Giai đoạn | Việc | Kết quả / cổng duyệt |
|---|---|---|
| **0** | Bạn trả lời §2 | Chốt hướng A/B, màu, ngôn ngữ, khổ trang |
| **1** | Dựng `lib/` (spec, layout, validate, render) + **thử nghiệm 4 loại**: BF-02, ERD-A, UC-Customer, SF-1 | 4 ảnh mẫu → **bạn duyệt phong cách** trước khi làm hàng loạt |
| **2** | 10 swimlane BF (làm BF-04 và BF-03 sớm vì khó nhất) | Mỗi BF validate 0 lỗi + ảnh đã xem |
| **3** | 7 ERD (ERD-E sớm vì khó nhất) | như trên |
| **4** | 6 Use Case (UC-Admin sớm) | như trên |
| **5** | Context + 2 Screen Flow còn lại | như trên |
| **6** | Chèn vào `.md` và `.docx`, thêm caption, cập nhật mục lục | `.docx` mở được, ảnh đúng vị trí, 0 placeholder còn sót |
| **7** | Rà soát cuối: xem lại toàn bộ 27 ảnh + đối chiếu với mô tả `.md` và code | Báo cáo tổng kết |

## 7. Rủi ro

- **Không xem trực tiếp trong draw.io** được từ môi trường này → bù bằng render cục bộ (cùng dữ liệu với file `.drawio`) + trình kiểm tra hình học; bạn mở `.drawio` để xác nhận lần cuối.
- **Hình học không thể tránh cắt nhau** ở một số ERD/UC dày đặc (đặc biệt ERD-E, UC-Admin): xử lý bằng tách trang con, nhân đôi entity "mờ" làm điểm nối, hoặc nhóm cụm — không chấp nhận đường cắt nhau.
- **Khác biệt font** giữa Chrome render và draw.io → chừa lề chữ ≥ 20% để không bị cắt khi mở trong draw.io.
- **Dung lượng docx** đã 16.8MB: dùng PNG tối ưu (palette, ≤ 300KB/ảnh), tổng thêm ≈ 8MB.
- **Nội dung SRS có thể đổi** sau khi vẽ: dữ liệu mỗi sơ đồ nằm trong `src/<id>.py` nên cập nhật nhanh và build lại.
