# Execution Completion Review — `feat-006-payments-pos-inventory` (Phase 5 — API v2.1 / V4.3)

> **Feature Slug:** `feat-006-payments-pos-inventory`
> **Spec Version:** `2.1.0` (`APPROVED & LOCKED`)
> **Executed At:** 2026-12-13T21:03:00+07:00
> **Database:** `.\P1MAN / PhantomBarberDb`
> **Verification Status:** `PASS`

---

## 1. Deliverables

- **Backend (`pbs-be/`):**
  - `Features/Payments/{PaymentDtos,PayosHelper,PaymentService,PaymentsController}.cs` (`// API_ID: PAY-01..04`):
    - `PAY-01` (`POST /api/v1/payments`): `BOOKING|POS` × `CASH|PAYOS`. Kiểm tra voucher theo vai trò (`STAFF <= MIN(30%, 100.000₫)`, `BRANCH_MANAGER` vượt trần tới `Subtotal` kèm lý do bắt buộc). Thu tiền `BOOKING` chốt đồng thời `Bookings(COMPLETED)` + `CommissionAmount = FLOOR(FinalAmount * 10%)` (chỉ tính trên dịch vụ) + chốt gộp `Orders` Lounge Pre-order (`PREORDER_PENDING|LOUNGE_SERVED -> COMPLETED`), trừ `BranchInventories`, ghi `InventoryTransactions(SALE)` và ghi 2 dòng `Payments` (`BOOKING` + `POS`, giữ nguyên `CHECK Exclusive Arc`) trong 1 DB Transaction. Gọi PayOS qua named `HttpClient("PayOS")` (`15s` timeout) ngoài DB Transaction; giỏ POS PayOS lưu `IMemoryCache` TTL 15 phút (0 dòng DB rác).
    - `PAY-02` (`POST /api/v1/payments/webhooks/payos`): xác thực HMAC-SHA256 (`401` nếu sai chữ ký), xử lý idempotent theo `PayosOrderCode`, chốt Booking+PreOrder hoặc POS trong 1 DB Transaction.
    - `PAY-03` (`GET /api/v1/payments`) & `PAY-04` (`GET /api/v1/pos/orders`): danh sách giao dịch, kiểm tra trạng thái `?payosOrderCode=`, và danh sách/chi tiết đơn POS & Lounge.
  - `Features/Inventory/{InventoryDtos,InventoryService,InventoryController}.cs` (`// API_ID: INV-01..03`): xem tồn kho chi nhánh kèm cờ `isLowStock` (chỉ `ADMIN` thấy `CostPrice`), sổ cái giao dịch kèm `imbalancedTransfers[]`, và ghi bút toán kho (`STOCK_IN`, `INTERNAL_USE`, `DAMAGED`, `ADJUSTMENT`, `TRANSFER_OUT`/`TRANSFER_IN` theo chuẩn `TRANSFER-<Xuat>-<Nhan>-<YYYYMMDD>`) chống tồn âm trong DB Transaction.
  - `Pbs.Tests/Phase5PaymentTests.cs`: `4` xUnit tests mới (tổng `23/23` PASS).
- **Frontend (`pbs-fe/`):**
  - `src/types/payments.ts`, `src/api/payments.api.ts` (`// API_ID: PAY-01, PAY-03, PAY-04`), `src/api/inventory.api.ts` (`// API_ID: INV-01..03`).
  - `src/features/payments/{CollectBookingModal.tsx,PaymentsPage.tsx}`: nối trực tiếp nút **Thu tiền & Hoàn tất** trên `/console/reception` (tách riêng Dịch vụ − Voucher + Lounge Pre-order = Tổng thu, Cash / PayOS QR + kiểm tra trạng thái) và trang `/console/payments`.
  - `src/features/pos/{PosPage.tsx,OrdersPage.tsx}`: `/console/pos` (bán lẻ Cash/PayOS) & `/console/orders`.
  - `src/features/inventory/InventoryPage.tsx`: `/console/inventory` (tồn kho + sổ cái + Modal ghi bút toán `INV-03`).
  - `src/router.tsx` & `src/layouts/Layouts.tsx`: gắn route và menu sidebar cho `STAFF`, `BRANCH_MANAGER`, `ADMIN`.

## 2. Verification Evidence

| Kiểm định | Kết quả | Chi tiết |
| :--- | :--- | :--- |
| `dotnet build pbs-be/Pbs.sln` | `PASS` | `0` warnings, `0` errors. |
| `dotnet test pbs-be/Pbs.sln` | `PASS` | `23/23` xUnit tests PASS (`4` P1 + `4` P2 + `6` P3 + `5` P4 + `4` P5). |
| `npm run lint` (`pbs-fe`) | `PASS` | `0` errors, `0` warnings. |
| `npx tsc --noEmit` & `npm run build` (`pbs-fe`) | `PASS` | `0` errors, Vite build thành công (`dist/`). |
| Live HTTP Smoke Test (`:5000` ↔ `PhantomBarberDb`) | `PASS` | `INV-01` (`3` sản phẩm), `INV-02` (`200 OK`), `PAY-03` (`200 OK`), `PAY-04` (`1` đơn). |

---

## AI Agent Recommendation
- Status: PENDING HUMAN REVIEW
- Scope: Nghiệm thu thực thi `feat-006-payments-pos-inventory` (`v2.1.0` — `TASK-001..TASK-005`)
- Recommendation: Human Director ghi nhận `APPROVED` để đóng Phase 5 V4.3 (`feat-006-payments-pos-inventory`) và sẵn sàng duyệt sang Phase 6 (`feat-007-rosters-leaves-blog`).
- Evidence: `dotnet build`, `dotnet test` (`23/23`), `npm run lint`, `tsc --noEmit`, `npm run build` và live HTTP smoke test trên `PhantomBarberDb` đều đạt `PASS` 100%.
- Risks and assumptions: Môi trường `Development` dùng mock QR PayOS + `dev-checksum-key` khi chưa cấp `PayOS:ClientId/ApiKey/ChecksumKey`; cần cấp key thật trước Production.
- Alternatives considered: Không có.
- Required human decision: Human Director nghiệm thu `APPROVED` cho `feat-006-payments-pos-inventory` (`v2.1.0`).

## Human Final Review
- Status: APPROVED
- Decision: Nghiệm thu hoàn tất Phase 5 V4.3 (`feat-006-payments-pos-inventory` v2.1.0) và mở khóa Phase 6 (`feat-007-rosters-leaves-blog`).
- Reviewer: Nam, Human Director
- Reviewed at: 2026-12-13T21:41:14+07:00
- Follow-up: Triển khai `feat-007-rosters-leaves-blog` (`TASK-001..TASK-005`).
