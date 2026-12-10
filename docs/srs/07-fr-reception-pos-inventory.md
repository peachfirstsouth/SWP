# Step 7 — II. Functional Requirements: Reception, Barber, POS, Payments & Inventory (`II.4` – `II.7`)

---

### 4. Reception Dispatch & Shift Notes

#### 4.1 Live Reception Board & Booking Operations (`UC-14` – `UC-22`)

##### 4.1.1 Reception Live Board (`SCR-17` — `/console/reception`)

**Owner:** NamDN (Member 2) — Reception & barber operations
> **[SCREENSHOT PLACEHOLDER — `SCR-17` Reception Live Board (`pbs-fe`)]**

This real-time operational screen allows `Staff`, `Branch Manager`, and `Admin` to (`UC-14`, `UC-16`, `UC-17`, `UC-18`, `UC-19`, `UC-20`, `UC-21`, `REC-01`, `REC-04`, `REC-05`, `REC-07`, `HUB-01`):
- Monitor branch bookings live via SignalR (`/hubs/reception`), automatically refreshing on `PendingBookingCreated`, `ReceptionBoardChanged`, and `ReceptionAlert`.
- Review pending bookings with Traffic Light badges (90-day violation count) and inline `pendingConflicts[]` (showing locked conflicts, overlapping pending bookings, and free qualified barbers for instant reassignment).
- Execute front-desk lifecycle actions: `CONFIRM`, `REJECT`, `CHECK_IN`, `ASSIGN_BARBER`, `START` (including `earlyPullUpSuggestions`), `MARK_LOUNGE_SERVED`, `NO_SHOW`, `CANCEL_BY_SHOP`, `RESCHEDULE_BY_SHOP`, and initiate `BOOKING` checkout (`PAY-01`).
- Create `WALK_IN` bookings (`REC-04`), open Staff Phone Booking (`/book`), or toggle `PAUSE_WALKIN` (`BM`/`Admin` via `REC-07`).

**Field Description**

| Field Name | Description |
|---|---|
| Branch & Date Selector | `Staff`/`BM` locked to JWT `BranchId`; `Admin` may switch branches. Date defaults to today. |
| Realtime Alert Strip | Displays live `JOB-02` (`PENDING_CONFIRM_OVERDUE > 30m`) and `JOB-03` (`GRACE_PERIOD_EXCEEDED > 10m/15m`) alerts plus unclosed end-of-day booking warnings. |
| Top Action Bar | Buttons: "New Walk-In" (`STAFF`, disabled if `walkInPaused = true`), "Phone Booking" (`STAFF` → `/book`), "Pause/Resume Walk-In" (`BM`/`ADMIN` → `REC-07`), and Handover status pill linking to `SCR-18`. |
| 4 Status Queue Tabs | Tabs: `PENDING_CONFIRMATION`, `CONFIRMED`, `CHECKED_IN`, `IN_PROGRESS` with live badge counts. |
| Booking Queue Cards | Displays `BookingCode`, `GroupCode`, `BookingSource`, `StartAt`, services, barber, Traffic Light violation badge (count only on card; details in `SCR-20`), `chemicalSafetyAlert` red badge, and Lounge Pre-order prep status. |
| Pending Conflict Panel | Rendered on `PENDING_CONFIRMATION` cards when `pendingConflicts[]` detects a 1-slot overlap (`[StartAt - 20m, StartAt + 20m)`); lists `freeBarbers[]` for one-click reassignment during `CONFIRM`. |
| Early Pull-Up Suggestions Panel | Lists already `CHECKED_IN` clients who can start early with an idle qualified barber; clicking "Start Early" triggers `REC-05` (`START`). |
| Walk-In Creation Modal (`REC-04`) | Fields: `FullName` (required), `MobilePhone` (9–15 digits), `ServiceIds` (≥ 1 active service), optional `BarberId`, `StartImmediately` checkbox (requires `BarberId`), `CustomerNote`. Blocked if `WalkInPausedDate == Today` (`WALKIN_PAUSED`). |
| Row Action Controls | Context-sensitive buttons by status & role (`CONFIRM`, `REJECT`, `CHECK_IN`, `ASSIGN_BARBER`, `START`, `MARK_LOUNGE_SERVED`, `NO_SHOW`, `CANCEL_BY_SHOP`, `PAY`, and link to `SCR-20`). |

---

##### 4.1.2 Shift Notes (`SCR-18` — `/console/handover`)

**Owner:** NamDN (Member 2) — Reception & barber operations
> **[SCREENSHOT PLACEHOLDER — `SCR-18` Shift Notes (`pbs-fe`)]**

This screen allows `Staff` and `Branch Manager` to (`UC-22`, `REC-07`):
- Record today's branch shift note ("Ghi chú ca"; stored in `Branches.HandoverNote`, 1–500 chars).
- Confirm having read it ("Xác nhận đã đọc", `ACK_HANDOVER`) by an incoming colleague (the acknowledgement button is hidden for the author who saved the note).

**Field Description**

| Field Name | Description |
|---|---|
| Current Shift Note Card | Displays today's `HandoverNote`, author name (`HandoverByUserId`), and status badge (*"Pending next-shift acknowledgement"* or *"Acknowledged by {name}"*). |
| Shift Note Textarea (`handoverNote`) | Text input, required (1–500 chars) when saving/updating today's note (`SAVE_HANDOVER`). |
| "Xác nhận đã đọc" (Acknowledge) Button | Visible only when `HandoverDate == Today`, `HandoverAckByUserId == NULL`, and `currentUser.UserId != HandoverByUserId`; submits `ACK_HANDOVER`. |

---

##### 4.1.3 Console Bookings List (`SCR-19` — `/console/bookings`)

**Owner:** NamDN (Member 2) — Reception & barber operations
> **[SCREENSHOT PLACEHOLDER — `SCR-19` Console Bookings List (`pbs-fe`)]**

This screen allows `Staff` and `Branch Manager` to (`UC-15`, `REC-02`):
- Search, filter, and paginate branch bookings across any date range, status, customer phone, barber, or unclosed-booking flag.

**Field Description**

| Field Name | Description |
|---|---|
| Filter Bar | Inputs: `fromDate`, `toDate`, `status` dropdown (all 7 statuses), `phone` search, `barberId` dropdown, and `unclosedOnly` checkbox. |
| Bookings Table & Pagination | Displays `BookingCode`, `StartAt`, customer name & phone, barber, services, `Status`, `FinalAmount`, and link to `SCR-20`. |

---

##### 4.1.4 Console Booking Detail (`SCR-20` — `/console/bookings/:id`)

**Owner:** NamDN (Member 2) — Reception & barber operations
> **[SCREENSHOT PLACEHOLDER — `SCR-20` Console Booking Detail (`pbs-fe`)]**

This shared internal detail screen allows `Barber` (own assigned bookings only), `Staff`, `Branch Manager`, and `Admin` to (`UC-15`, `UC-16`, `UC-18`, `UC-19`, `UC-20`, `UC-23`, `UC-24`, `UC-25`, `REC-03`, `REC-05`, `PAY-01`):
- Inspect complete booking metadata, chemical allergy profile (`AllergyTags`, `AllergyNote`, `ChemicalAlertAck`), violation history, Lounge Pre-order details, and the customer's **last 3–5 chain-wide `COMPLETED` `BarberNote` entries**.
- Execute Staff/Admin actions (`UPDATE_SERVICES`, `UPDATE_PREORDER`, `MARK_LOUNGE_SERVED`, `ASSIGN_BARBER`, `RESCHEDULE_BY_SHOP`, `CANCEL_BY_SHOP`, `NO_SHOW`, Checkout).
- Allow the assigned `Barber` to write/edit the private technical `BarberNote` (`UPDATE_NOTE`).

**Field Description**

| Field Name | Description |
|---|---|
| Header & Status Summary | Read-only `BookingCode`, `GroupCode`, `BookingSource`, `Status`, `StartAt – EndAt`, `TotalDurationMinutes`, `Subtotal`, `DiscountAmount`, `FinalAmount`, `CommissionAmount`. |
| Chemical Allergy Safety Box | Highlighted red alert panel when customer has `AllergyTags`/`AllergyNote` and booking contains a `HasChemical` service. |
| Services Editor (`STAFF`) | Enabled in `CHECKED_IN` / `IN_PROGRESS`; allows adding/removing `BookingServices` (`UPDATE_SERVICES`), recalculating `TotalDurationMinutes`, `Subtotal`, and `FinalAmount`. |
| Lounge Pre-Order Panel (`STAFF`) | Lists `OrderItems` with `PrepNote`; allows reducing/removing out-of-stock items (`UPDATE_PREORDER`) or marking served (`MARK_LOUNGE_SERVED`). |
| Shop Reschedule / Cancel Controls | `RESCHEDULE_BY_SHOP` requires `StartAt` + `RescheduleReason` (with optional `forceCapacityOverride` on 1-slot conflict); `CANCEL_BY_SHOP` requires `CancelReasonId` picked from the active shop cancel reasons. |
| "Báo cáo vi phạm" Button (`STAFF`, `BM`) | Opens the report dialog pre-linked to this booking (`UC-49`, `REC-08`): reason select (`ABUSIVE`, `FAKE_INFO`, `SPAM_BOOKING`, `OTHER`) and description (1–500 chars); shows `REPORT_ALREADY_PENDING` if the user already has an open report on this customer. |
| Historical `BarberNote` Feed | Read-only list of the customer's 3–5 most recent completed technical notes across all branches. |
| Current `BarberNote` Editor (`BARBER`) | Textarea (max 500 chars) editable only by the assigned Barber during `IN_PROGRESS` or within 24 hours after `CompletedAt` (`BARBER_NOTE_LOCKED` otherwise). |

---

##### 4.1.5 Customers Directory (`SCR-21` — `/console/customers`)

**Owner:** NamDN (Member 2) — Reception & barber operations
> **[SCREENSHOT PLACEHOLDER — `SCR-21` Customers Directory (`pbs-fe`)]**

This screen allows `Staff` and `Branch Manager` to (`UC-15`, `UC-49`, `REC-06`, `REC-08`):
- Search customers by name or mobile phone at the counter and view trust level, violation count, allergy profile, and recent visit/note history.
- Report a misbehaving customer to Admin for review (the report itself does not block the customer).

**Field Description**

| Field Name | Description |
|---|---|
| Search Input (`q`) | Searches by `FullName`/`GuestFullName` or `MobilePhone`/`GuestMobilePhone`. |
| Customer Result Table / Drawer | Displays customer name, phone, account type (Registered vs. Guest), `CompletedBookingCount`, active 90-day violations, `BlockedUntilAt`, `AllergyTags`/`AllergyNote`, and recent bookings. |
| "Báo cáo" Button & Report Dialog | Per-row button for `STAFF`/`BM`; dialog with reason select, description (1–500 chars) and a note that Admin decides any block; success toast "Đã gửi báo cáo, Admin sẽ xem xét." |

---

### 5. Barber Workspace

#### 5.1 Daily Queue, Calendar, Commissions & Leaderboard (`UC-23`, `UC-24`, `UC-40`)

##### 5.1.1 Barber Today Queue (`SCR-22` — `/console/barber/today`)

**Owner:** NamDN (Member 2) — Reception & barber operations
> **[SCREENSHOT PLACEHOLDER — `SCR-22` Barber Today Queue (`pbs-fe`)]**

This screen allows `Barber` to (`UC-23`, `UC-24`, `REC-01`, `REC-05`, `HUB-01`):
- View today's assigned appointments updated live via SignalR (`BarberAssigned` / `ReceptionBoardChanged`).
- See prominent `chemicalSafetyAlert` badges before starting chemical services and edit `BarberNote` inline or via `SCR-20`.

**Field Description**

| Field Name | Description |
|---|---|
| Today's Queue List | Ordered by `StartAt`; shows `BookingCode`, customer name, services, `Status`, `chemicalSafetyAlert` badge, and link to `SCR-20`. |
| Inline `BarberNote` Editor | Textarea (≤ 500 chars) + "Save Note" button (`REC-05`, `UPDATE_NOTE`), active only when `IN_PROGRESS` or ≤ 24h after `CompletedAt`. |

---

##### 5.1.2 Barber Schedule Calendar (`SCR-23` — `/console/barber/calendar`)

**Owner:** NamDN (Member 2) — Reception & barber operations
> **[SCREENSHOT PLACEHOLDER — `SCR-23` Barber Schedule Calendar (`pbs-fe`)]**

This screen allows `Barber` to (`UC-23`, `REC-01`):
- Browse upcoming and past assigned bookings over a selectable date range (`fromDate` – `toDate`).

**Field Description**

| Field Name | Description |
|---|---|
| Date Range Picker | `fromDate` and `toDate` inputs querying `GET /api/v1/console/board?fromDate&toDate`. |
| Schedule List / Calendar Grid | Displays date, `StartAt`, customer name, services, `Status`, and link to `SCR-20`. |

---

##### 5.1.3 Barber Commissions (`SCR-24` — `/console/barber/commissions`)

**Owner:** NamDN (Member 2) — Reception & barber operations
> **[SCREENSHOT PLACEHOLDER — `SCR-24` Barber Commissions (`pbs-fe`)]**

This screen allows `Barber` to (`UC-40`, `RPT-02?type=commissions`):
- Inspect total personal commission earned over a period and itemized `COMPLETED` bookings with their frozen `CommissionPercentSnapshot` and `CommissionAmount`.

**Field Description**

| Field Name | Description |
|---|---|
| Period Filter | Date range or month selector (max 365 days). |
| Summary KPI Cards | Displays total `COMPLETED` bookings, total service revenue, and total `CommissionAmount` (VND). |
| Itemized Commission Table | Lists `BookingCode`, `CompletedAt`, `FinalAmount`, `CommissionPercentSnapshot` (%), and `CommissionAmount` (VND). |

---

##### 5.1.4 Barber Leaderboard (`SCR-25` — `/console/leaderboard`)

**Owner:** NamDN (Member 2) — Reception & barber operations
> **[SCREENSHOT PLACEHOLDER — `SCR-25` Barber Leaderboard (`pbs-fe`)]**

This screen allows `Barber`, `Branch Manager`, and `Admin` to (`UC-40`, `UC-41`, `RPT-02?type=leaderboard`, `RPT-01?type=leaderboard`):
- Compare weekly/monthly stylist performance by completed bookings and KPI attainment % against `BARBER_MONTHLY_KPI_BOOKINGS (60)`.
- Enforce strict commission privacy: when viewed by `BARBER`, `CommissionAmount` of all other barbers is strictly excluded from both API response and UI.

**Field Description**

| Field Name | Description |
|---|---|
| Period & Scope Selector | Weekly / Monthly toggle (`BM` scoped to branch; `ADMIN` may filter branch or view chain). |
| Ranking Table | Columns: Rank, Barber Name, Tier, Branch, `Completed` Count, KPI Attainment (%). `CommissionAmount` column rendered **only** for `BM`/`ADMIN` (never for peer barbers). |

---

### 6. Retail POS & Payments

#### 6.1 POS Checkout, Orders & Payment Reconciliation (`UC-25`, `UC-26`, `UC-27`)

##### 6.1.1 Retail POS Checkout (`SCR-26` — `/console/pos`)

**Owner:** ThanhDT (Member 3) — Catalog, inventory, POS & PayOS payments
> **[SCREENSHOT PLACEHOLDER — `SCR-26` Retail POS Checkout (`pbs-fe`)]**

This screen allows `Staff` and `Branch Manager` to (`UC-26`, `PAY-01`, `INV-01`):
- Build a counter retail/lounge cart validated against live branch `StockQuantity`.
- ~~Apply optional discount~~ — **disabled**: any `discountAmount > 0` returns `DISCOUNT_DISABLED`. (Historical rule: mandatory `DiscountReason`; Staff capped at `MIN(30%, 100,000 VND)`; `BM` may override).
- Settle immediately via `CASH` (atomic stock deduction + `Orders` + `InventoryTransactions(SALE)` + `Payments(POS)`) or generate a `PAYOS` VietQR link (cart snapshot persisted in `PayosPendingOrders` until the `PAY-02` webhook confirms the exact amount; survives an API restart).

**Field Description**

| Field Name | Description |
|---|---|
| Product Search & Grid | Displays active branch products with `UnitPrice`, `StockQuantity`, and `18+` badge; out-of-stock items disabled. |
| Cart Items List | Displays selected products, quantity steppers (bounded by `StockQuantity`), line subtotals, and remove buttons. |
| Optional Customer Lookup | Optional phone/customer link to attach `CustomerId` to the order. |
| Discount Amount & Reason | **Hidden / disabled** — the API only accepts `0` (`DISCOUNT_DISABLED`). Historical: numeric `discountAmount` (`0 ≤ d ≤ Subtotal`) and required `discountReason` when `d > 0`. Enforces Staff cap (`MIN(30%, 100,000 VND)`). |
| Payment Method Selector | Radio/toggle: `CASH` or `PAYOS` (VietQR). |
| "Checkout" Button & QR Modal | Submits `PAY-01` (`purpose = "POS"`); for `PAYOS`, displays VietQR checkout link/QR and live status poller (`PAY-03?payosOrderCode=...`). |

---

##### 6.1.2 Retail Orders History (`SCR-27` — `/console/orders`)

**Owner:** ThanhDT (Member 3) — Catalog, inventory, POS & PayOS payments
> **[SCREENSHOT PLACEHOLDER — `SCR-27` Retail Orders History (`pbs-fe`)]**

This screen allows `Staff`, `Branch Manager`, and `Admin` to (`UC-27`, `PAY-04`):
- Browse paginated branch retail and Lounge Pre-order `Orders` and inspect line items (`OrderItems`), discounts, and payment references.

**Field Description**

| Field Name | Description |
|---|---|
| Filter Bar | `fromDate`, `toDate`, and branch filter (`ADMIN` only). |
| Orders Table & Detail Drawer | Displays `OrderCode`, `CreatedAt`, linked `BookingCode` (if Lounge Pre-order), `Status`, `Subtotal`, `DiscountAmount`, `FinalAmount`, and itemized `OrderItems` (`ProductNameSnapshot`, `Quantity`, `UnitPrice`, `PrepNote`). |

---

##### 6.1.3 Payments & VietQR Reconciliation (`SCR-28` — `/console/payments`)

**Owner:** ThanhDT (Member 3) — Catalog, inventory, POS & PayOS payments
> **[SCREENSHOT PLACEHOLDER — `SCR-28` Payments & VietQR Reconciliation (`pbs-fe`)]**

This screen allows `Staff`, `Branch Manager`, and `Admin` to (`UC-25`, `UC-27`, `PAY-03`):
- Audit paginated payment transactions filtered by date, method (`CASH`/`PAYOS`), and purpose (`BOOKING`/`POS`).
- Check live PayOS payment status by `payosOrderCode` at the counter (`STAFF`/`BM`).

**Field Description**

| Field Name | Description |
|---|---|
| Filter Bar | `fromDate`, `toDate`, `method` (`ALL`/`CASH`/`PAYOS`), `purpose` (`ALL`/`BOOKING`/`POS`), and `payosOrderCode` quick-status lookup (`STAFF`/`BM`). |
| Payments Ledger Table | Columns: `PaymentId`, `PaidAt`, `Purpose`, linked `BookingCode`/`OrderCode`, `Method`, `Status`, `Amount` (VND), `PayosOrderCode`, cashier name. |

---

### 7. Branch Inventory

#### 7.1 Stock Monitoring, Ledger & Inter-Branch Transfers (`UC-28`, `UC-29`)

##### 7.1.1 Branch Inventory & Ledger (`SCR-29` — `/console/inventory`)

**Owner:** ThanhDT (Member 3) — Catalog, inventory, POS & PayOS payments
> **[SCREENSHOT PLACEHOLDER — `SCR-29` Branch Inventory & Ledger (`pbs-fe`)]**

This screen allows `Staff` (read-only stock view) and `Branch Manager` / `Admin` (full ledger & mutations) to (`UC-28`, `UC-29`, `INV-01`, `INV-02`, `INV-03`):
- Monitor branch product stock levels with automatic low-stock highlights (`StockQuantity <= LOW_STOCK_THRESHOLD`).
- Audit append-only `InventoryTransactions` (including filtering by `ReferenceCode` to reconcile manual `TRANSFER_OUT` / `TRANSFER_IN` pairs).
- Record atomic `STOCK_IN`, `INTERNAL_USE`, `DAMAGED`, `ADJUSTMENT`, and manual `TRANSFER` entries.

**Field Description**

| Field Name | Description |
|---|---|
| Stock Levels Tab (`INV-01`) | Table showing `Sku`, `ProductName`, `Category`, `StockQuantity`, `UpdatedAt`, and amber/red low-stock badge when `StockQuantity <= 5`. |
| Transaction Ledger Tab (`BM`/`ADMIN`, `INV-02`) | Paginated ledger filterable by `productId`, `type`, and `referenceCode`; shows `CreatedAt`, `Type`, `QuantityDelta`, `ReferenceCode`, `Note`, and actor name. |
| Record Stock Transaction Form (`BM`/`ADMIN`, `INV-03`) | Fields: `Type` (`STOCK_IN`, `INTERNAL_USE`, `DAMAGED`, `ADJUSTMENT`, `TRANSFER_OUT`, `TRANSFER_IN`), product line(s) + `QuantityDelta`, `ReferenceCode` (standardized `TRANSFER-<Src>-<Dst>-<YYYYMMDD>` for transfers; for `TRANSFER_OUT`/`TRANSFER_IN` the form adds a counterpart-branch selector and generates the same code for both sides, editable and format-validated), and mandatory `Note`. Rejects any mutation causing `StockQuantity < 0` (`INSUFFICIENT_STOCK`). |
