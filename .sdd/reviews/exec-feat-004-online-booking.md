# Execution Completion Review — `feat-004-online-booking` (Phase 3 — API v2.1 / V4.3)

> **Feature Slug:** `feat-004-online-booking`
> **Spec Version:** `2.1.0` (`APPROVED & LOCKED`)
> **Executed At:** 2026-12-13T18:16:00+07:00
> **Database:** `.\P1MAN / PhantomBarberDb`
> **Verification Status:** `PASS`

---

## 1. Deliverables

- **Backend (`pbs-be/`):**
  - `Features/Bookings/BookingDtos.cs`: DTOs cho `BOOK-01..06` (tuyệt đối không có `BarberNote` trên `CustomerBookingDto`).
  - `Features/Bookings/SlotCalculator.cs`: Thuật toán Pre-slotting 20 phút trên RAM (`MIN_SLOT_GAP_MINUTES = 40`, ngoại lệ lấp khe `20p`, ghép 1–3 ghế) + `SlotHoldStore` (`IMemoryCache` TTL `SLOT_HOLD_MINUTES = 5`).
  - `Features/Bookings/BookingService.cs` & `BookingsController.cs` (`// API_ID: BOOK-01..06`):
    - `BOOK-01` & `BOOK-06` (`"booking-strict"`): query DB 1 lần/ngày `AsNoTracking()`, trừ các hold đang mở, `HOLD`/`RELEASE` tức thời.
    - `BOOK-02`: Turnstile `15s` ngoài DB Tx + honeypot + sliding-window `3/15p`, `5/ngày` (IP & `X-Device-Fingerprint`); Guest/Customer cap & overlap; Lounge Pre-order `Orders(PREORDER_PENDING)` có kiểm soát 18+, `2` ly/khách, `5` món/lịch và **0 trừ kho**; Chemical Safety Alert + lưu `Customers.AllergyTags`/`AllergyNote`; Soft Lock vs Hard Lock `CONFIRMED`.
    - `BOOK-03`, `BOOK-04`: trả lịch + `preOrder`, cấp/đọc `pbs_guest_token` HttpOnly Cookie, ẩn tuyệt đối `BarberNote`.
    - `BOOK-05`: `CANCEL` tự hủy `preOrder` (0 trừ kho) + tính `LateCancel`/`AbuseCancel` + khóa 30 ngày khi chạm ngưỡng 90 ngày; `RESCHEDULE` (>= 120p, <= 2 lần, giữ nguyên `preOrder` & `UnitPrice`).
  - `Program.cs`: đăng ký `SlotHoldStore` (Singleton) & `BookingService` (Scoped).
  - `Pbs.Tests/Phase3BookingTests.cs`: `6` xUnit tests mới (tổng `14/14` PASS).
- **Frontend (`pbs-fe/`):**
  - `src/types/bookings.ts` & `src/api/bookings.api.ts` (`// API_ID: BOOK-01..06` + `X-Device-Fingerprint`).
  - `src/features/booking/{useBookingPage.ts,BookingPanels.tsx,BookingPage.tsx,BookingPage.module.css}`: `/book` với panel danh mục Dịch vụ & Lounge có nút `←`/`→` (`index / total`, giữ nguyên lựa chọn), đếm ngược giữ chỗ `05:00`, Lounge 18+, Chemical Safety & Allergy, Fast-Track khách thành viên, hỗ trợ `?serviceId`, `?branchId`, `?rebook`.
  - `src/features/booking-lookup/LookupPage.tsx` (`/lookup`): `BOOK-04` + `BOOK-03` F5 + `BOOK-05 CANCEL`.
  - `src/features/my-bookings/{MyBookingsPages.tsx,MyBookingsPages.module.css}` (`/account/bookings`, `/account/bookings/:id`): `BOOK-03`, `BOOK-05 CANCEL|RESCHEDULE`, 1-tap `Re-book`, ẩn `BarberNote`.
  - `src/router.tsx` & `src/layouts/Layouts.tsx`: gắn route và liên kết điều hướng.

## 2. Verification Evidence

| Kiểm định | Kết quả | Chi tiết |
| :--- | :--- | :--- |
| `dotnet build pbs-be/Pbs.sln` | `PASS` | `0` warnings, `0` errors. |
| `dotnet test pbs-be/Pbs.sln` | `PASS` | `14/14` xUnit tests PASS (`4` Phase 1 + `4` Phase 2 + `6` Phase 3). |
| `npm run lint` (`pbs-fe`) | `PASS` | `0` errors, `0` warnings. |
| `npx tsc --noEmit` & `npm run build` (`pbs-fe`) | `PASS` | `0` errors, Vite build thành công (`dist/`). |
| Live HTTP Smoke Test (`:5055` ↔ `PhantomBarberDb`) | `PASS` | `BOOK-01` (36 slots, `09:00` avail), `BOOK-06` (`HOLD` + `RELEASE`), `BOOK-02` (`BK-20261213-7320B6` / `PENDING_CONFIRMATION`), `BOOK-03` (1), `BOOK-04` (1), `BOOK-05` (`CANCELLED`), `hasBarberNote=False`. |

---

## AI Agent Recommendation
- Status: PENDING HUMAN REVIEW
- Scope: Nghiệm thu thực thi `feat-004-online-booking` (`v2.1.0` — `TASK-001..TASK-005`)
- Recommendation: Human Director ghi nhận `APPROVED` để đóng Phase 3 V4.3 (`feat-004-online-booking`) và sẵn sàng duyệt sang Phase 4 (`feat-005-reception-barber-realtime`).
- Evidence: `dotnet build`, `dotnet test` (`14/14`), `npm run lint`, `tsc --noEmit`, `npm run build` và live HTTP smoke test `BOOK-01..06` trên `PhantomBarberDb` đều đạt `PASS` 100%.
- Risks and assumptions: Phát sự kiện SignalR `PendingBookingCreated` sau commit `BOOK-02` sẽ được nối ở Phase 4 khi xây `HUB-01` (`/hubs/reception`) theo `SPEC.md` Confirmed Assumption #3.
- Alternatives considered: Không có.
- Required human decision: Human Director nghiệm thu `APPROVED` cho `feat-004-online-booking` (`v2.1.0`).

## Human Final Review
- Status: APPROVED
- Decision: Nghiệm thu và đóng Phase 3 V4.3 (`feat-004-online-booking` v2.1.0 — BOOK-01..06, Pre-slotting 20p RAM, Slot Hold 5p, Lounge Pre-order 18+, Chemical Safety, FE /book wizard 5 bước scroll ngang theo loại, /lookup, /account/bookings*).
- Reviewer: Nam, Human Director
- Reviewed at: 2026-12-13T19:11:49+07:00
- Follow-up: Đóng Phase 3; chờ duyệt SPEC/PLAN/TASKS Phase 4 (`feat-005-reception-barber-realtime`).
