# DESIGN.md — Phantom Barber Design System ("The Dark Room")

> **Định hướng thẩm mỹ:** Classic Luxury Barbershop & Gentlemen's Lounge — nền tối ấm sâu (`#120F0D`), hành động chính vàng champagne dịu (`#D6B472`), tách biệt hoàn toàn với đỏ cảnh báo/hủy (`#DC2626` / `#F87171`).
> **Kỹ thuật:** 100% **CSS thuần / cơ bản** (CSS Custom Properties 3 tầng, Flexbox, Grid, `border-radius`, `box-shadow`, `backdrop-filter`, `transition`). Không dùng thư viện CSS framework hay animation nặng. Chỉ dùng **1 chế độ tối duy nhất** (không có Dark/Light toggle).

---

## 1. Kiến trúc Typography (100% Hỗ trợ Tiếng Việt Chuẩn)

> **Lưu ý quan trọng:** Tuyệt đối **không dùng `Prata`** vì thiếu bảng mã tiếng Việt (gây lỗi nhảy font trên các ký tự `ă, â, đ, ê, ơ, ư, ệ, ứ`). Thay bằng bộ **Classic Elegant** (`Playfair Display` + `Inter` + `JetBrains Mono`) hỗ trợ đầy đủ dấu tiếng Việt trên Google Fonts.

### Google Fonts Import (`index.html`)
```html
<link
  href="https://fonts.googleapis.com/css2?family=Inter:wght@400;500;600;700&family=JetBrains+Mono:wght@400;500;600&family=Playfair+Display:ital,wght@0,500;0,600;0,700;1,400&display=swap"
  rel="stylesheet"
/>
```

### Phân vai 3 nhóm font
| Role | Token | Font Family | Weight | Phạm vi áp dụng |
|---|---|---|---|---|
| **Display / Heading** | `--font-display` | `'Playfair Display', Georgia, serif` | `400` (regular & italic) | Hero `h1`, tiêu đề trang/section `h2`, tên thương hiệu `PHANTOM BARBER`, tiêu đề phiếu đặt lịch |
| **Body & UI** | `--font-body` | `'Inter', system-ui, -apple-system, sans-serif` | `400` / `500` / `600` / `700` | Toàn bộ nút bấm, menu điều hướng, form, nhãn, mô tả, thẻ dịch vụ, bảng dữ liệu |
| **Mono / Technical** | `--font-mono` | `'JetBrains Mono', ui-monospace, monospace` | `400` / `500` / `600` | Mã booking (`PBS-...`), khung giờ (`09:20`), đồng hồ giữ chỗ (`05:00`), mã SKU |

### Thang chữ (Type Scale)
| Level | Size | Line Height | Letter Spacing | Font |
|---|---|---|---|---|
| Hero `h1` | `clamp(2.5rem, 1.4rem + 3.8vw, 4.75rem)` | `1.04` | `-0.01em` | `--font-display` (400) |
| Page Title `h1` | `clamp(1.75rem, 1.3rem + 1.5vw, 2.5rem)` | `1.15` | `-0.01em` | `--font-display` (400) |
| Section `h2` | `clamp(1.35rem, 1.1rem + 0.9vw, 1.85rem)` | `1.22` | `-0.01em` | `--font-display` (400) |
| Card Title `h3` | `1.0625rem` (`17px`) | `1.35` | `-0.005em` | `--font-body` (600) |
| Body | `0.9375rem` – `1rem` (`15–16px`) | `1.6` | `0` | `--font-body` (400) |
| Label / Meta | `0.8125rem` – `0.875rem` (`13–14px`) | `1.45` | `0` | `--font-body` (500) |
| Eyebrow / Kicker | `0.75rem` (`12px`) uppercase | `1.2` | `0.14em` | `--font-body` (600) |
| Price & Numbers | `tabular-nums` (`font-variant-numeric: lining-nums tabular-nums`) | `1.2` | `0` | `--font-body` (600) / `--font-mono` |

---

## 2. Kiến trúc Token 3 Tầng (`src/styles/tokens.css`)

Áp dụng mô hình **Primitive → Semantic → Component** bằng CSS Variables thuần:

```css
:root {
  color-scheme: dark;

  /* ── LAYER 1: PRIMITIVE TOKENS ─────────────────────────── */
  --espresso-950: #120f0d;
  --espresso-900: #1a1512;
  --espresso-850: #221c17;
  --espresso-800: #2a231d;
  --espresso-700: #3a3028;

  --parchment-100: #f5ede0;
  --parchment-300: #d1c3ac;
  --parchment-500: #9f9079;

  --gold-500: #d6b472;
  --gold-400: #e3c58a;
  --gold-300: #eed5a3;
  --gold-alpha-14: rgba(214, 180, 114, 0.14);

  --danger-600: #dc2626;
  --danger-400: #f87171;
  --danger-950: #2e1414;

  /* ── LAYER 2: SEMANTIC TOKENS ──────────────────────────── */
  --bg: var(--espresso-950);
  --surface: var(--espresso-900);
  --surface-alt: var(--espresso-850);
  --a50: #171310;
  --a100: var(--espresso-800);
  --a200: var(--espresso-700);

  --ink: var(--parchment-100);
  --ink2: var(--parchment-300);
  --ink3: var(--parchment-500);
  --line: #2e2620;
  --line2: #4a3e33;

  --cta: var(--gold-500);
  --cta-hover: var(--gold-400);
  --cta-ink: #120f0d;
  --cta-bg: var(--gold-alpha-14);

  --gold: var(--gold-400);
  --gold-hover: var(--gold-300);
  --gold-soft: var(--gold-alpha-14);

  --parchment: #ece2cd;
  --parchment-ink: #120f0d;

  /* Semantic Status (WCAG AA >= 4.5:1) */
  --ok: #9bcf9f;    --ok-bg: #1c2a1e;
  --warn: #e3b866;  --warn-bg: #2f2515;
  --bad: var(--danger-400); --bad-solid: var(--danger-600); --bad-bg: var(--danger-950);
  --info: #c4c2ee;  --info-bg: #26263a;

  /* ── LAYER 3: GEOMETRY, MOTION & ELEVATION ─────────────── */
  --font-display: 'Playfair Display', Georgia, 'Times New Roman', serif;
  --font-body: 'Inter', system-ui, -apple-system, 'Segoe UI', sans-serif;
  --font-mono: 'JetBrains Mono', ui-monospace, SFMono-Regular, monospace;

  --radius: 6px;
  --radius-sm: 6px;
  --radius-md: 10px;
  --radius-lg: 14px;
  --radius-pill: 999px;

  --shadow-sm: 0 4px 16px rgba(0, 0, 0, 0.28);
  --shadow-md: 0 18px 44px rgba(0, 0, 0, 0.52);
  --transition: 0.18s ease;
  --container: 1280px;
}
```

### Bảng màu 7 Trạng thái Booking (nền dịu + vạch trái `4px`)
| Status | Fill | Left Stripe | Ghi chú |
|---|---|---|---|
| `PENDING_CONFIRMATION` | `#33291a` | `#e3b866` | Nhắc đỏ nếu chờ quá 30 phút |
| `CONFIRMED` | `#26263a` | `#8f8fd6` | Lịch đã xác nhận |
| `CHECKED_IN` | `#3a2e16` | `#e8a93a` | Khách đã tới quầy |
| `IN_PROGRESS` | `#1e3322` | `#7fcf8b` | Đang phục vụ |
| `COMPLETED` | `#26221e` | `#6e655a` | Hoàn tất, chữ dịu |
| `CANCELLED` | `#321b1a` | `#d0605a` | Đã hủy |
| `NO_SHOW` | `#321b1a` | `#d0605a` | Gạch ngang tiêu đề |

---

## 3. Quy chuẩn Thành phần & Trạng thái (CSS Cơ bản)

| Component | Default | Hover | Active / Selected | Disabled |
|---|---|---|---|---|
| **Primary CTA (`.btnCta`)** | Nền vàng champagne `--cta` (`#D6B472`), chữ tối `--cta-ink` (`#120F0D`), `font-weight: 600` | Nền `--cta-hover` (`#E3C58A`), `translateY(-1px)` | Nền `--cta` | `opacity: 0.45`, `cursor: not-allowed` |
| **Danger / Destructive (`.btnDanger`)** | Nền đỏ mờ `rgba(220,38,38,0.08)`, viền & chữ đỏ `--bad` (`#F87171`) | Nền đỏ đặc `--bad-solid` (`#DC2626`), chữ trắng `#FFFFFF` | Nền `--bad-solid` | `opacity: 0.45` |
| **Secondary (`.btn`)** | Trong suốt, viền `1px solid --line2` | Nền `--a100`, viền `--ink3` | Viền `--gold` | `opacity: 0.45` |
| **Card (`.card`)** | Nền `--surface`, viền `1px solid --line`, bo `--radius-md`, `--shadow-sm` | Viền `--line2` / `--gold`, `translateY(-2px)` | Viền `1.5px solid --gold`, nền `--surface-alt` | `opacity: 0.5` |
| **Input / Select** | Nền `--a50`, viền `1px solid --line2`, cao `44px`, bo `--radius-sm` | Viền `--ink3` | Focus: viền `--gold`, `box-shadow: 0 0 0 3px --gold-soft` | `opacity: 0.5` |
| **Badge / Tag** | Nền `--a100`, chữ `--ink2`, bo vuông `--radius-badge` (`3px`) | Viền `--gold` | Nền `--gold` / `--cta` | — |

### Layout chuẩn toàn trang
- **Nền toàn trang:** Phối 2 vùng ánh sáng dịu (`radial-gradient` đỏ rượu vang `rgba(163,29,36,0.11)` và vàng đồng `rgba(212,175,106,0.08)`) trên nền `--bg` tạo chiều sâu ấm áp.
- **Header (`PublicLayout`):** Cao `70px`, sticky `top: 0`, nền kính tối `rgba(18, 15, 13, 0.86)` + `backdrop-filter: blur(12px)` + viền đáy `1px solid var(--line)`. Bố cục 3 cột `grid-template-columns: 1fr auto 1fr` (Logo vàng đồng trái · Menu điều hướng chính giữa · Nút tài khoản phải).
- **Console Sidebar:** Rộng `252px`, nền `--a50`, viền phải `1px solid var(--line)`, mục active nền `--a100` + vạch trái `3px solid var(--cta)`.

---

## 4. Quy chuẩn Màn Đặt lịch (`/book`) — Luồng 5 Bước

- **Stepper có đường nối tiến trình** nằm trên cùng (bước hoàn thành chấm vàng đồng + đường nối vàng đồng, bước hiện tại chấm đỏ rượu vang + vòng sáng nhẹ).
- **Bố cục 2 cột desktop (`minmax(0, 1fr) 320px`)**: Cột trái chứa nội dung từng bước, cột phải là **Phiếu đặt lịch sticky** (viền trên `2px solid var(--gold)`) cập nhật trực tiếp mọi lựa chọn + tổng dự kiến + nút hành động. Trên mobile (`≤ 960px`) chuyển thành thanh sticky dưới đáy.
- **Thứ tự 5 bước:**
  1. **Chi nhánh:** Chọn số khách (`1–3 người`) + lưới chi nhánh 2 cột.
  2. **Thợ, Ngày & Giờ:** Chọn thợ (avatar tròn + huy hiệu `MASTER` vàng đồng), lưới lịch ngày 5 cột (tự khóa ngày nghỉ `upcomingClosures`) và lưới khung giờ trống 20 phút (`--font-mono`) nằm chung trong cùng 1 màn hình.
  3. **Dịch vụ:** Cuộn ngang theo nhóm danh mục, mỗi thẻ có ảnh `16:10` (fallback icon kéo), nhãn hóa chất, thời lượng và giá `--gold`. Tự động khóa dịch vụ mà thợ đã chọn ở Bước 2 không thực hiện, và tự giữ chỗ 5 phút / cảnh báo nếu tổng thời lượng vượt khung giờ đã chọn.
  4. **Đồ uống Lounge (khác biệt hẳn màn Dịch vụ):** Thanh tab lọc danh mục + lưới thực đơn 2 cột có thumbnail `56×56` (icon `Wine`/`Coffee`), mô tả món, badge `18+`, nút `+ Thêm` → `− qty +`, và **Khay đồ uống đã chọn** bên dưới có ô ghi chú pha chế. Không bắt buộc (`Bỏ qua →` khi chưa chọn).
  5. **Xác nhận:** Tóm tắt đầy đủ (kèm tên Barber), form thông tin khách / Fast-Track, ghi chú và xác nhận an toàn hóa chất (`ChemicalAlertAck`).

---

## 5. Imagery, Accessibility & Pre-Delivery Checklist

- **Hình ảnh sắc nét (không xỉn màu):** Ảnh dịch vụ (`16:10`), sản phẩm (`4:3`), chân dung Barber (`4:5`) dùng `filter: brightness(0.92) contrast(1.04)` (bỏ `sepia` quá đậm làm ảnh bị ố vàng); hover ảnh phóng nhẹ `scale(1.03)` (`0.25s ease`).
- **Icons:** 100% SVG sắc nét từ `lucide-react`, không dùng emoji thay thế icon UI.
- **Accessibility:**
  - Độ tương phản chữ chính `>= 7:1`, chữ phụ `>= 4.5:1`.
  - Focus ring rõ ràng `:focus-visible { outline: 2px solid var(--gold); outline-offset: 2px; }`.
  - Touch target tối thiểu `40–44px` (`cursor: pointer` cho mọi phần tử bấm được).
  - Tôn trọng `@media (prefers-reduced-motion: reduce)` tắt toàn bộ `transition`/`animation`.
