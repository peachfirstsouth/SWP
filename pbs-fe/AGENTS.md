# AGENTS.md — Quy chuẩn Frontend Phantom Barber (`pbs-fe`)

Tài liệu áp dụng riêng cho thư mục `pbs-fe/`. Kế thừa luật gốc tại `../AGENTS.md`, bám sát hệ thống thiết kế tại `./DESIGN.md` và đối chiếu 1:1 với:
- `../docs/BUSINESS_SPEC_V4.3.md` (V4.3).
- `../docs/API_REGISTRY.md` (**`v2.4.0` — 73 REST Endpoints + 1 SignalR Hub `HUB-01`**).
- `../docs/FRONTEND_STANDARDS.md`.

---

## 1. Tech Stack & Cấu trúc Phẳng Khóa cứng

- **Stack:** React 19 + TypeScript + Vite + `react-router-dom` + `@tanstack/react-query` + `axios` + `@microsoft/signalr` + CSS Modules thuần (`*.module.css`) + `@mediapipe/tasks-vision` (chạy 100% offline tại trình duyệt cho `/styles`).
- **Cấm dùng:** Tailwind CSS, shadcn/ui, MUI, styled-components, Redux/Zustand, `framer-motion`/`gsap`, inline `style={{...}}`, `useEffect` fetch dữ liệu thủ công.

```text
pbs-fe/
├── DESIGN.md                       # Hệ thống thiết kế "The Dark Room"
├── index.html                      # lang="vi", Prata 400 + Spectral 400/500
├── public/mediapipe/               # Model .task + .wasm offline cho /styles
└── src/
    ├── main.tsx                    # QueryClientProvider + RouterProvider
    ├── router.tsx                  # Toàn bộ Route + Role Guard
    ├── styles/
    │   ├── reset.css               # color-scheme: dark, focus & skip-link
    │   └── tokens.css              # Design tokens theo DESIGN.md (--radius: 0)
    ├── api/                        # TẦNG DUY NHẤT GỌI HTTP (10 file, 68 API_ID)
    │   ├── client.ts               # baseURL='/api/v1', withCredentials=true, single-flight 401 refresh
    │   ├── auth.api.ts             # AUTH-01..07
    │   ├── catalog.api.ts          # CAT-01..06
    │   ├── bookings.api.ts         # BOOK-01..06
    │   ├── reception.api.ts        # REC-01..07
    │   ├── payments.api.ts         # PAY-01..04
    │   ├── inventory.api.ts        # INV-01..03
    │   ├── hr.api.ts               # HR-01..08
    │   ├── content.api.ts          # CNT-01..07
    │   ├── reports.api.ts          # RPT-01..02
    │   └── admin.api.ts            # ADM-01..18
    ├── types/                      # TypeScript interfaces khớp DTO Backend
    ├── hooks/                      # useAuth, useSignalRReception, useBranchContext
    ├── components/ui/              # Button, Input, Table, Modal, Badge (~400 dòng/file)
    ├── layouts/                    # PublicLayout, AccountLayout, ConsoleLayout
    └── features/                   # Mỗi feature 1–2 file TS/TSX (~400 dòng) + 1 *.module.css
```

---

## 2. Luật Ponytail (Lite-Code & Maintainability)

1. **Mục tiêu ~400 dòng/file:** Không xé vụn thừa thãi; gộp JSX + TanStack Query hook trong `<Page>.tsx` nếu gọn `≤ ~400` dòng. Chỉ tách `use<Page>.ts` hoặc sub-component khi vượt ngưỡng hoặc dùng lại ở `≥ 3` chỗ.
2. **Không tạo wrapper thừa (YAGNI):** Cấm tạo `services/`, `repositories/`, `stores/`, `mappers/` ở Frontend. Luồng 1 chiều: `<Page>.tsx → src/api/<module>.api.ts (// API_ID) → src/api/client.ts`.
3. **Bắt buộc `// API_ID:`:** Mọi hàm trong `src/api/*.api.ts` phải có comment `// API_ID: <Mã>` khớp `../docs/API_REGISTRY.md` (`v2.1.0`).
4. **Realtime & Đồng bộ:** SignalR (`HUB-01`) chỉ gọi `queryClient.invalidateQueries(...)` + chuông báo cho `PendingBookingCreated`.

---

## 3. Quy tắc UI & Nghiệp vụ Bắt buộc (V4.3)

1. **Thiết kế "The Dark Room":** Tuân thủ tuyệt đối `./DESIGN.md` (`--bg: #14100d`, `--cta: #a31d24`, `--radius: 0`, Prata 400 + Spectral `lining-nums tabular-nums`, form 1 cột dọc, tôn trọng `prefers-reduced-motion: reduce`).
2. **Màn `/book` — Panel Danh mục Trái/Phải (`←` / `→`):**
   - Mỗi danh mục dịch vụ và mỗi nhóm Lounge (`Cocktail 18+`, `Mocktail & Coffee`, `Bánh nhẹ`) hiển thị thành **1 panel riêng**, có 2 nút **Trái (`←`) / Phải (`→`)** để lướt qua lại (kèm chỉ báo `index / tổng`, giữ nguyên các món đã chọn khi chuyển panel).
   - Tích hợp khóa tạm slot 5 phút (`BOOK-06`, đồng hồ `05:00`), tick xác nhận 18+ cho Cocktail, cảnh báo hóa chất (`HasChemical`), và Fast-Track khách cũ từ `AUTH-06`.
3. **Bảo mật UI:** Không render `BarberNote` cho `Guest`/`Customer`; không render `CommissionAmount` trên `/console/leaderboard` với `BARBER`; không gửi ảnh `/styles` ra mạng; luôn bật `withCredentials: true` cho `GuestCookie`.
4. **3 Báo cáo (`RPT-01`):** Luôn hiển thị chú thích cứng gốc thời gian (`Payments.PaidAt`, `Bookings.CompletedAt`/`Orders.CreatedAt`, `Bookings.StartAt`).

---

## 4. Cổng Kiểm định Bắt buộc Trước Khi Xong Task

```powershell
cd C:\Nam\PBS\pbs-fe
npm run lint
npx tsc --noEmit
npm run build
```
Chỉ báo hoàn thành khi cả 3 lệnh đạt `0` lỗi.
