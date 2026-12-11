# FRONTEND_STANDARDS.md — Quy chuẩn Thiết kế & Kiến trúc Frontend Phantom Barber Shop (`pbs-fe`)

> **Theme:** **"The Dark Room"** — Victorian English Barbershop (chuẩn hóa từ `barbershop_DESIGN.MD`).
> **Coding Mode bắt buộc:** **`ponytail`** (tối giản, không over-engineer, **mỗi file mục tiêu ~400 dòng code**, chỉ tách khi vượt ngưỡng hoặc tái sử dụng thật sự).
> Tài liệu này khóa cứng hệ thống thiết kế, cấu trúc thư mục, quy chuẩn code và bản đồ màn hình ↔ `API_ID` cho `pbs-fe`. Mọi lời gọi API tuân thủ tuyệt đối `docs/BUSINESS_SPEC_V4.3.md` và `docs/API_REGISTRY.md` (`v2.1.0`).

---

## 1. Tech Stack Khóa Cứng (Tối giản — Ponytail)

| Thành phần | Công cụ sử dụng | Cấm sử dụng |
|---|---|---|
| Core | React 19 + TypeScript + Vite | Next.js, Remix |
| Routing | `react-router-dom` | — |
| Server State | `@tanstack/react-query` | Redux, Zustand, MobX, `useEffect` fetch thủ công |
| HTTP Client | `axios` (1 instance duy nhất `src/api/client.ts`) | `fetch` rải rác trong component |
| Realtime | `@microsoft/signalr` (`HUB-01`) | Polling lặp thay SignalR |
| Styling | CSS thuần + CSS Modules (`*.module.css`) + `src/styles/tokens.css` (The Dark Room) | Tailwind CSS, shadcn/ui, styled-components, Emotion, inline `style={{...}}` |
| Motion | CSS thuần tối giản theo §4.6 (`--ease-out`, luôn tôn trọng `prefers-reduced-motion: reduce`) | `framer-motion`, `gsap`, `react-spring`, `lottie` |
| Fonts | Google Fonts: **Prata** (400 only) + **Spectral** (400/500 + italic 400), hỗ trợ dấu tiếng Việt (`lang="vi"`) | Bold Prata, font không hỗ trợ tiếng Việt |
| AI Quét mặt | `@mediapipe/tasks-vision` (chạy 100% offline từ `public/mediapipe/`) | Gửi ảnh khuôn mặt lên server |
| Icons | `lucide-react` hoặc SVG tĩnh tối giản (barber-pole SVG cho brand) | Thư viện icon cồng kềnh |

---

## 2. Quy chuẩn Code Bắt Buộc — Ponytail Mode (~400 dòng/file)

Mọi code Frontend trong `pbs-fe` **BẮT BUỘC** áp dụng skill **`ponytail`** (Lazy Senior Dev Mode):

1. **Ngưỡng kích thước file (~400 dòng code):**
   - Mỗi file `.tsx` / `.ts` / `.module.css` giữ ở mức **tối đa ~400 dòng code** (mục tiêu gọn 150–400 dòng).
   - **Không xé vụn thừa thãi:** Nếu 1 màn hình/module gọn trong ~400 dòng, gộp luôn JSX + TanStack Query hook trong cùng file `<Page>.tsx` (chỉ giữ tách `src/api/*.api.ts` và `<Page>.module.css`). Chỉ tách `use<Page>.ts` hoặc sub-component khi file tiến gần hoặc vượt ~400 dòng, hoặc component được dùng lại ở ≥ 3 chỗ.
   - **Không viết code "để dành" (YAGNI):** Không tạo wrapper, `services/`, `repositories/`, `adapters/`, `mappers/`, `stores/`, hay props/options chưa ai yêu cầu.
2. **Luồng dữ liệu 1 chiều (bấm F12 thấy ngay):**
   ```text
   <Page>.tsx (hoặc use<Page>.ts nếu > 400 dòng) ──► src/api/<module>.api.ts (// API_ID) ──► src/api/client.ts
   ```
   - Mọi hàm trong `src/api/*.api.ts` bắt buộc có comment `// API_ID: <Mã>` ngay phía trên.
   - Tên biến/trường giữ đúng thuật ngữ đặc tả (`GroupCode`, `GuestAccessToken`, `BarberNote`, `CommissionAmount`, `StockQuantity`, `BlockedUntilAt`, `HasViolation`).
3. **Shortcut & Comment:**
   - Chỉ comment phần *tại sao* code không tự nói được (1 dòng).
   - Nếu có giới hạn tạm thời đã biết, ghi đúng chuẩn ponytail: `// shortcut: <giới hạn>, <khi nào cần nâng cấp>`.
4. **Không cắt giảm an toàn:** Không bao giờ cắt bỏ validation tại form boundary, error handling, phân quyền theo Role, `withCredentials: true`, hay `prefers-reduced-motion: reduce`.

---

## 3. Cấu trúc Thư mục Phẳng (`pbs-fe/src`)

```text
pbs-fe/
├── index.html                      # lang="vi", Google Fonts Prata 400 & Spectral 400/500
├── public/
│   └── mediapipe/                  # Model .task + .wasm cho /styles (offline 100%)
└── src/
    ├── main.tsx                    # Mount React + QueryClientProvider + RouterProvider
    ├── router.tsx                  # Toàn bộ route + Role Guard
    ├── styles/
    │   ├── reset.css               # Reset tối giản, color-scheme: dark, focus & skip-link
    │   └── tokens.css              # Design tokens "The Dark Room" (màu, font, spacing, --radius: 0)
    ├── api/                        # TẦNG DUY NHẤT GỌI HTTP (khớp 1:1 API_REGISTRY.md v2.1 — 68 endpoints)
    │   ├── client.ts               # Axios baseURL='/api/v1', withCredentials=true, single-flight 401 refresh
    │   ├── auth.api.ts             # AUTH-01..07
    │   ├── catalog.api.ts          # CAT-01..06
    │   ├── bookings.api.ts         # BOOK-01..06
    │   ├── reception.api.ts        # REC-01..07
    │   ├── payments.api.ts         # PAY-01..04 (gộp Payments & POS)
    │   ├── inventory.api.ts        # INV-01..03
    │   ├── hr.api.ts               # HR-01..08
    │   ├── content.api.ts          # CNT-01..07
    │   ├── reports.api.ts          # RPT-01..02
    │   └── admin.api.ts            # ADM-01..18
    ├── types/                      # TypeScript interfaces khớp DTO Backend
    ├── hooks/                      # useAuth, useSignalRReception, useBranchContext
    ├── components/ui/              # UI tối giản (~400 dòng/file): Button, Input, Table, Modal, Badge
    ├── layouts/                    # PublicLayout, AccountLayout, ConsoleLayout + *.module.css
    └── features/                   # Mỗi feature 1–2 file TS/TSX (~400 dòng) + 1 *.module.css
```

---

## 4. Hệ thống Thiết kế — "The Dark Room" (Victorian English Barbershop)

### 4.1. Nguyên tắc Cốt lõi
1. **One dark room:** Toàn bộ trang công khai, Auth, Account và Console dùng chung một hệ bề mặt tối (`color-scheme: dark`). Không có light mode.
2. **Tone, not lines:** Phân tách vùng bằng bậc màu nền (`--bg` → `--surface` → `--surface-alt`). **Không dùng border, không dùng shadow, không bo góc** trên card/panel (chỉ form input, bảng và thanh tab có hairline; chỉ floating modal và popover mới có shadow).
3. **One accent, used sparingly:** Đỏ rượu vang `--cta` (`#a31d24`) chỉ dùng cho nút chính, trạng thái chọn, gạch chân active, vạch hôm nay và `::selection`. Tuyệt đối không dùng làm nền trang trí hoặc xuất hiện trên nhiều phần tử cùng một màn hình.
4. **Square everything:** `--radius: 0` cho toàn bộ nút, chip, badge, card, modal, ảnh, avatar.
5. **Editorial, print-like layout:** Bảng giá như menu in, thợ cắt dạng chân dung 4:5 xen kẽ trái/phải, tiêu đề lớn bằng serif, khoảng thở rộng (80–180px giữa các section).
6. **Aged photography:** Mọi ảnh thật áp filter làm tối + sepia nhẹ để hòa vào phòng tối; tranh khắc (`.engrave`) đảo màu thành nét giấy cổ trên nền tối.
7. **Underline & left-bar hover language:** Link và tiêu đề hiện gạch chân đỏ khi hover; mục đang chọn trong list/sidebar dùng thanh đỏ 2px bên trái. Card không nổi lên hay phát sáng.

### 4.2. Color Tokens (`src/styles/tokens.css`)

| Nhóm | Token | Giá trị | Công dụng |
|---|---|---|---|
| **Core** | `--bg` | `#14100d` | Nền trang (near-black walnut) |
| | `--surface` | `#1d1814` | Card, panel, modal, khung placeholder ảnh |
| | `--surface-alt` | `#241e19` | Hover surface, notice trung tính, badge |
| | `--a50` | `#1b1612` | Input, sidebar console (252px), header bảng, gutter lịch |
| | `--a100` | `#2a221c` | Chip/slot mặc định, hover nav |
| | `--a200` | `#3a3027` | Chip hover, `.pick` đang chọn, nền avatar |
| | `--ink` | `#ece2cd` | Chữ chính (aged parchment) |
| | `--ink2` | `#c9bba0` | Chữ phụ, label, caption |
| | `--ink3` | `#a39479` | Chữ cấp 3, mục không active (không dùng cho nội dung quan trọng) |
| | `--line` | `#2f2721` | Hairline bảng, tab, lưới lịch |
| | `--line2` | `#4a3e33` | Viền input, viền nút secondary |
| **Accent** | `--cta` | `#a31d24` | Nút chính, chip/slot/ngày chọn, gạch chân active, `::selection` |
| | `--cta-hover` | `#bb2830` | Hover nút chính |
| | `--cta-ink` | `#f6ecd8` | Chữ trên nền đỏ |
| | `--cta-bg` | `#2a1716` | Ánh đỏ mờ |
| | `--parchment` / `--parchment-ink` | `#ece2cd` / `#14100d` | Section "Call us" đảo màu (giấy sáng, chữ tối) |
| **Status** | `--ok` / `--ok-bg` | `#9bcf9f` / `#1c2a1e` | Thành công / Rảnh (`#7fbf86` dot) |
| | `--warn` / `--warn-bg` | `#e3b866` / `#2f2515` | Cảnh báo |
| | `--bad` / `--bad-bg` | `#ec8a80` / `#351c19` | Lỗi / Hủy / Nguy hiểm |
| | `--info` / `--info-bg` | `#c4c2ee` / `#26263a` | Thông tin |

**Trạng thái lịch Booking (fill + vạch trái 4px inset):**
- `PENDING_CONFIRMATION`: fill `#33291a`, stripe `#e3b866`
- `CONFIRMED`: fill `#26263a`, stripe `#8f8fd6`
- `CHECKED_IN`: fill `#3a2e16`, stripe `#e8a93a`
- `IN_PROGRESS`: fill `#1e3322`, stripe `#7fcf8b`
- `COMPLETED`: fill `#26221e`, stripe `#6e655a` (chữ dịu)
- `NO_SHOW` / `CANCELLED`: fill `#321b1a`, stripe `#d0605a` (gạch ngang cho `NO_SHOW`)
- Đường giờ hiện tại (Now line): `#e0473f`, `2px`.

### 4.3. Typography
- **Display (`--font-display`):** `'Prata', Georgia, 'Times New Roman', serif` — **chỉ dùng weight `400`** (cấm bold) cho `h1`–`h3`, tên thương hiệu, tên dịch vụ/mục menu, số lớn.
- **Body (`--font-body`):** `'Spectral', Georgia, serif` — weight `400` / `500` + italic `400`.
- **Quy tắc số (`lining-nums tabular-nums`):** Vì Prata dùng số kiểu cổ (`1` giống `l`), mọi giá tiền VNĐ (`80.000₫`), thống kê, giờ, `.kv` và bộ đếm bắt buộc dùng **Spectral** với `font-variant-numeric: lining-nums tabular-nums` (ngoại lệ duy nhất: số điện thoại khổng lồ ở mục Call dùng Prata `lining-nums`).
- **Thang chữ:**
  - `--step-small: 0.9375rem` (15px; chữ nhỏ nhất UI không dưới `max(13px, 0.875rem)`)
  - `--step-body: 1.0625rem` (17px, `line-height: 1.6`, `letter-spacing: 0.005em`)
  - `--step-lead: 1.375rem` (22px)
  - `--step-head: clamp(2rem, 1.3rem + 3.2vw, 4rem)` (`line-height: 1`, `letter-spacing: -0.02em`)
  - `--step-display: clamp(74px, 13vw, 200px)` (`line-height: 0.85`, `letter-spacing: -0.03em`)
  - Page hero `h1`: `clamp(3.25rem, 1.6rem + 5.2vw, 7.5rem)` (`line-height: 0.92`); Auth `h1`: `clamp(3rem, 1.6rem + 4vw, 5.5rem)`.

### 4.4. Spacing, Layout & Components
- **Container:** `max-width: 1320px`, padding ngang `32px` (`16px` ở `≤ 760px`), `--m: max(32px, calc((100vw - 1320px)/2 + 32px))`.
- **Grid:** 12 cột, `column-gap: 24px`; card grid `gap: 48px 28px`; khoảng cách section `120px` (`80px` ở `≤ 960px`), footer cách `160px`.
- **Header:** cao `72px` (`64px` ở `≤ 760px`), sticky, nền `--bg`, không border/blur. Link active có gạch chân đỏ `2px` (`offset: 8px`).
- **Console Sidebar:** rộng `252px`, nền `--a50`, nhãn nhóm `11px` uppercase; link active nền `--a100` + vạch đỏ `2px` bên trái. Dưới `960px` chuyển thành drawer.
- **Buttons (`--radius: 0`, min-height `46px` / `.sm` `38px` / `.lg` `54px`, Spectral 500):**
  - Primary (`.btn.cta`): nền `--cta`, chữ `--cta-ink`, hover `--cta-hover`.
  - Secondary (`.btn`): trong suốt, viền `1px` `--line2`, hover viền `--ink2` + phủ 4% parchment.
  - Text (`.text-link` / `.btn.ghost`): không khung, gạch chân `--cta` (`1.5px`, offset `5px`), hover đổi `--ink`.
  - Danger (`.btn.danger`): trong suốt, chữ và viền `--bad`, hover `--bad-bg`.
- **Forms (1 cột dọc chuẩn `/console/profile`):** Mọi form nhập liệu (tạo/sửa/xác nhận/modal) **bắt buộc xếp 1 trường input trên 1 dòng riêng** (`display: flex; flex-direction: column; gap: 18px;`), `label` đặt phía trên trường nhập, không xếp nhiều ô input nằm ngang cùng 1 dòng (chỉ giữ nằm ngang cho thanh lọc ngắn gọn hoặc ô nhập số lượng trong cột bảng). Input/Select/Textarea rộng `100%`, nền `--a50`, viền `1px solid --line2`, vuông, `min-height: 48px`, `font-size: 1rem`; focus viền `--ink2` + `2px` outline `--a200`. Checkbox `accent-color: var(--cta)`.
- **Tables:** Header `--a50`, `--ink2`, sentence case (không uppercase), weight `500`; đường kẻ hàng `--line`, hover `--surface-alt`; số căn phải `tabular-nums`; dưới `640px` chuyển thành stacked cards.
- **Cards & Pick list:** Card dịch vụ/sản phẩm/blog/thợ không đóng hộp (ảnh trên `--surface`, nội dung trên `--bg` padding `18px 0 0`); `.card` nội dung dùng `--surface` padding `32px` (`22px` mobile), không viền. `.pick` đang chọn dùng `--a200` + vạch đỏ `2px` bên trái.
- **Modals & Popovers:** Modal nền `--surface`, vuông, `box-shadow: 0 30px 60px rgba(0,0,0,.6)`, overlay `rgba(8,6,4,.72)`.
- **Breakpoints:** `1240px`, `1080px`, `960px`, `760px`, `640px`.

### 4.5. Imagery & Trang trí Ảnh
- **Giữ đầy đủ trang trí ảnh biên tập** ở Landing Page (`/` — Hero, không gian tiệm, chân dung thợ, kệ sản phẩm, tranh khắc `.engrave`), Dịch vụ (`/services`, `/book` — ảnh `16:10`) và Sản phẩm / Lounge (`/shop`, `/book` — ảnh `4:3`); dùng placeholder nền `--surface` đồng bộ nếu chưa có ảnh upload.
- Ảnh chuẩn (cards, menu, crew): `filter: brightness(.82) contrast(1.06) sepia(.16)`; hover nhẹ `brightness(.95) sepia(.08)` + `scale(1.03)`.
- Hero background: `brightness(.34) contrast(1.06) sepia(.28)` + lớp phủ `rgba(12,9,7,.52)`.
- Tranh khắc (`.engrave`): `filter: invert(.9) sepia(.55) hue-rotate(-8deg) brightness(.92) contrast(1.05)`.
- Ảnh chân dung dùng `object-position: 50% 20%`. Tỉ lệ ảnh: service/blog `16:10`, product/barber tile `4:3`, portrait/style `4:5`, home shelf `2:3`.

### 4.6. Motion & Accessibility
- **Không animation phức tạp:** Chỉ dùng CSS `transition` tối giản (`0.15–0.25s`, `--ease-out: cubic-bezier(.16, 1, .3, 1)`) cho hover màu/nền/gạch chân/ảnh; không parallax nặng, không scroll-jacking, không `@keyframes` rườm rà.
- **Bắt buộc:** Mọi file CSS có transition/animation đều phải tôn trọng `@media (prefers-reduced-motion: reduce)` để tắt toàn bộ chuyển động.
- Focus ring: `2px solid var(--ink)`, `outline-offset: 3px`. Touch target tối thiểu `40–46px` (`touch-action: manipulation`).

---

## 5. Xác thực, Cookie Guest, Lỗi & SignalR

1. **Axios Client (`src/api/client.ts`):**
   - `baseURL: '/api/v1'`, `withCredentials: true` (bắt buộc để trình duyệt gửi HttpOnly Signed Cookie `pbs_guest_token`).
   - Request interceptor tự gắn `Authorization: Bearer <accessToken>`.
   - Response interceptor gặp `401` dùng 1 `refreshPromise` duy nhất (single-flight) gọi `AUTH-03` (`POST /auth/token` với `grantType: "REFRESH"`) đúng 1 lần; thất bại thì xóa phiên và đẩy về `/login`.
   - Luôn đọc `error.response.data.error.code` và `error.response.data.error.message` để hiện cho người dùng.
2. **SignalR (`src/hooks/useSignalRReception.ts` — `HUB-01`):**
   - Kết nối `/hubs/reception` kèm JWT cho `BARBER`, `STAFF`, `BRANCH_MANAGER`, `ADMIN`.
   - Khi nhận event realtime, chỉ gọi `queryClient.invalidateQueries(...)` (kèm âm thanh chuông cho `PendingBookingCreated`).

---

## 6. Bản đồ Layout, Route & Ánh xạ Feature ↔ `API_ID`

### 6.1. `PublicLayout` (Khách vãng lai & Khách hàng)
| Route | Thư mục `features/` | Chức năng chính | API sử dụng |
|---|---|---|---|
| `/` | `home/` | Trang chủ "The Dark Room" (Hero, Today's bill, Tariff, Shelf, Visit, Call) | `CAT-01` |
| `/branches`, `/services` | `catalog/` | Danh sách chi nhánh, giờ mở cửa, lịch nghỉ lễ, bảng giá menu in | `CAT-01`, `CAT-02` |
| `/shop`, `/shop/:id` | `shop/` | Trưng bày sản phẩm & tồn kho từng chi nhánh (không giỏ hàng) | `CAT-03`, `CAT-04` |
| `/blog`, `/blog/:slug` | `blog-public/` | Đọc bài viết đã xuất bản | `CAT-05`, `CAT-06` |
| `/styles` | `styles-ai/` | Quét mặt AI MediaPipe offline + Phương án B (3 câu hỏi) → `/book?serviceId=...` | `CAT-01` *(0 API ảnh)* |
| `/book` | `booking/` | Đặt lịch `1–3` người, **mỗi danh mục (Dịch vụ / Lounge) là 1 panel có nút Trái/Phải (`←`/`→`) lướt qua lại**, lưới giờ `:00/:20/:40` (ghế "Để tiệm sắp xếp" mở mọi giờ cắt được; không còn khóa tạm/đếm ngược), Pre-order Cocktail 18+/Lounge, cảnh báo hóa chất, Fast-Track khách cũ, Guest (Turnstile + Cookie) & Customer | `CAT-01..03`, `BOOK-01..03` |
| `/lookup` | `booking-lookup/` | Tra cứu & hủy lịch Guest bằng SĐT + mã lịch/nhóm | `CAT-01`, `BOOK-04`, `BOOK-05` |
| `/login`, `/register`, `/reset-password` | `auth/` | Đăng nhập, đăng ký có OTP (gộp SĐT cũ), quên mật khẩu | `AUTH-01..05` |

### 6.2. `AccountLayout` (Vai trò `CUSTOMER`)
| Route | Thư mục `features/` | Chức năng chính | API sử dụng |
|---|---|---|---|
| `/account/bookings` | `my-bookings/` | Danh sách lịch mở & lịch sử, nút **Đặt lại nhanh (`Re-book`)** | `BOOK-03` |
| `/account/bookings/:id` | `my-bookings/` | Chi tiết lịch, đổi ngày/giờ (`>= 120p`, tối đa 2 lần), hủy lịch có cảnh báo vi phạm | `BOOK-03`, `BOOK-05`, `BOOK-01`, `CAT-01` |
| `/account/profile` | `profile/` | Xem/sửa hồ sơ, khai báo dị ứng (`allergyTags`/`allergyNote`), xem số vi phạm 90 ngày & trạng thái `BlockedUntilAt` | `AUTH-06`, `AUTH-07`, `CNT-06`, `CNT-07` |

### 6.3. `ConsoleLayout` (Menu động theo Role: `BARBER`, `STAFF`, `BRANCH_MANAGER`, `ADMIN`)
| Nhóm | Route | Role | Thư mục `features/` | API sử dụng |
|---|---|---|---|---|
| Điều phối quầy | `/console/reception` | `STAFF`, `BM`, `ADMIN` | `reception/` | `REC-01..07`, `CAT-01`, `HUB-01` |
| Chi tiết lịch nội bộ | `/console/bookings/:id` | `BARBER`, `STAFF`, `BM`, `ADMIN` | `console-booking/` | `REC-03`, `REC-05` |
| Màn Thợ | `/console/barber/today`, `/console/barber/calendar`, `/console/barber/commissions` | `BARBER` | `barber/` | `REC-01`, `RPT-02`, `HUB-01` |
| Thanh toán & POS | `/console/pos`, `/console/orders`, `/console/payments` | `STAFF`, `BM`, `ADMIN` | `pos/`, `payments/` | `PAY-01..04` |
| Kho chi nhánh | `/console/inventory`, `/console/inventory/stock-in` | `STAFF` *(xem)*, `BM`, `ADMIN` | `inventory/` | `INV-01..03` |
| Ca làm & Nghỉ phép | `/console/my-shifts`, `/console/rosters`, `/console/my-leaves`, `/console/leaves` | `BARBER`, `STAFF`, `BM`, `ADMIN` | `rosters/`, `leaves/` | `HR-01..08` |
| Blog & Thông báo | `/console/blog/write`, `/console/blog/approval`, `/console/notifications` | `BARBER`, `STAFF`, `ADMIN` | `blog-console/`, `notifications/` | `CNT-01..07` |
| Báo cáo & KPI | `/console/dashboard`, `/console/reports/cashflow`, `/console/reports/revenue`, `/console/reports/productivity`, `/console/leaderboard` | `BARBER` *(Leaderboard)*, `BM`, `ADMIN` | `reports/` | `RPT-01`, `RPT-02` |
| Quản trị chuỗi | `/console/admin/branches`, `closures`, `categories`, `services`, `products`, `shifts`, `users`, `cancel-reasons`, `policies`, `violations` | `ADMIN` | `admin/` | `ADM-01..18`, `CNT-05` |

---

## 7. Quy tắc Nghiệp vụ & Bảo mật UI Bắt Buộc

1. **Ẩn dữ liệu nhạy cảm tuyệt đối:** Không render `BarberNote` ở `PublicLayout` / `AccountLayout`; không render `CommissionAmount` trên `/console/leaderboard` khi `user.role === 'BARBER'`.
2. **Ràng buộc đặt lịch & Voucher:** Khóa `MASTER` và dịch vụ `> 60p` cho `Guest`; cảnh báo vượt trần `MIN(30%, 100.000₫)` cho `STAFF` và bắt buộc `DiscountReason` khi giảm giá `> 0`.
3. **Chú thích gốc thời gian cố định trên 3 báo cáo (`RPT-01`):** `Payments.PaidAt` (`type=cashflow`), `Bookings.CompletedAt` / `Orders.CreatedAt` (`type=revenue`), `Bookings.StartAt` (`type=productivity`).
4. **Offline AI `/styles`:** Hộp thoại Consent trước khi mở camera/tải ảnh; 0 request gửi ảnh ra ngoài; nút *"Đổi nếu sai"* + Phương án B (3 câu hỏi).
5. **Bố cục Panel Danh mục trên `/book`:** Mỗi danh mục dịch vụ (và mỗi nhóm Lounge: `Cocktail 18+`, `Mocktail & Coffee`, `Bánh nhẹ`) hiển thị thành **1 panel riêng**, điều hướng bằng **2 nút Trái / Phải (`←` / `→`)** để lướt qua lại giữa các danh mục (kèm chỉ báo `index / tổng` & giữ nguyên danh sách món đã chọn khi chuyển panel). Không đổi API (`CAT-01` & `CAT-03` đã trả đủ nhóm).

---

## 8. Checklist Kiểm tra Trước Khi Xong Mỗi Task Frontend

1. Áp dụng đúng design system **"The Dark Room"** (`--bg: #14100d`, `--ink: #ece2cd`, `--cta: #a31d24`, `--radius: 0`, Prata 400 + Spectral, `lining-nums tabular-nums`, tôn trọng `prefers-reduced-motion: reduce`).
2. Tuân thủ `ponytail`: mỗi file ~400 dòng, không code thừa, không Tailwind, không `fetch`/`axios` ngoài `src/api/*.api.ts`, mọi hàm API có `// API_ID:`.
3. Chạy `npm run lint`, `npx tsc --noEmit` và `npm run build` trong `pbs-fe` đạt `0` lỗi.
