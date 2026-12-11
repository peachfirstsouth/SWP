# Step 2 — I. Overall Requirements: Context Diagram & Main Business Flows (`I.1`, `I.2`)

---

## I. Overall Requirements

### 1. Context Diagram

**Product Overview**

**Phantom Barber Shop (PBS)** is a unified, multi-branch web platform designed to digitize end-to-end barbershop operations across a chain of branches without requiring upfront customer deposits. The system serves both public clients (**Guest** and **Customer**) and internal branch/chain personnel (**Barber**, **Staff**, **Branch Manager**, and **Admin**) through a single ASP.NET Core Web API (`pbs-be`) paired with a React + TypeScript Single Page Application (`pbs-fe`) and a centralized SQL Server database (`UTC+7 / SE Asia Standard Time`).

Core capabilities of PBS include:
- **Public Discovery & Offline AI Hair Style Consultation:** Multi-branch directory, 20-minute-unit service catalog, retail product catalog with live branch stock visibility, published editorial blog, and a 100% browser-based MediaPipe FaceLandmarker consultation tool (`/styles`) that never uploads face photos to the server.
- **No-Deposit, Capacity-Aware Online Booking:** Single and group bookings (1–3 seats sharing a `GroupCode`) for both Guests and Customers, supporting specific barber selection (40-minute pre-slotting stride) or *"Let the shop assign"* (opening every available 20-minute slot). Each booking locks exactly one 20-minute base slot (`[StartAt, StartAt + 20m)`) with no upper cap on total service minutes, enabling barbers to serve another client during long chemical/dye waiting windows. Optional Lounge Pre-orders (including 18+ cocktails) and Chemical Allergy Safety acknowledgments are captured atomically.
- **Realtime Reception Dispatch & Barber Workspace:** Live SignalR-synchronized front-desk board (`/hubs/reception`) with Traffic Light violation badges, conflict-aware pending approval, Walk-in and Phone booking intake, Early Pull-Up suggestions, Shift Note notes, and private technical `BarberNote` history hidden from clients.
- **Merged Booking & Retail POS Checkout:** Cash and VietQR (`PayOS`) payment settlement with HMAC-verified idempotent webhooks, no vouchers/discounts (any discount is rejected with `DISCOUNT_DISABLED`), immutable 10% Barber commission snapshots, and atomic branch inventory deduction.
- **Branch Inventory, HR Rosters, Attendance & Analytics:** Full stock ledger with manual two-row inter-branch transfers, weekly roster registration and publishing, daily Staff attendance and Branch Manager self-attendance, peer shift swaps, capacity-checked leave approvals, blog moderation, and two-tier management reporting anchored to three distinct timestamps (`PaidAt`, `CompletedAt`/`CreatedAt`, `StartAt`).

**System Boundary & External Interactions**

- **Human Actors:** `Guest`, `Customer`, `Barber`, `Staff (Receptionist)`, `Branch Manager (BM)`, `Admin`.
- **External Systems:**
  - **PayOS Payment Gateway:** Receives outbound payment-link creation requests (`EXT-01`) and sends signed VietQR payment confirmation webhooks (`EXT-02`).
  - **Cloudflare Turnstile:** Verifies anti-bot CAPTCHA tokens (`EXT-03`) for Guest bookings, Guest lookups, and OTP requests.
  - **OTP Delivery Gateway (Email/SMS):** Delivers 6-digit registration and password-reset OTP codes (`EXT-04`).
- **Internal Timer:** `MinuteCronWorker` executes every 60 seconds (`JOB-01` – `JOB-03`).

![Figure — Context Diagram](diagrams/out/CTX-1.png)

---

### 2. Main Business Flow

PBS operations are structured around **11 Main Business Flows (`BF-01` – `BF-11`)**. Each flow specifies its trigger, terminal end condition, ordered processing steps with cross-references to business rules (`GBR`) and background jobs (`JOB`), and a diagram placeholder for its swimlane diagram.

---

#### 2.1 Online & Phone Booking with Lounge Pre-Order (BF-01)

- **Trigger:** A `Guest`, `Customer`, or `Staff` (on behalf of a phone caller) opens `/book` (`SCR-12`) to schedule 1–3 seats at an active branch.
- **End Condition:** 1–3 independent `Bookings` records (sharing `GroupCode` if ≥ 2 seats) and an optional `Orders(PREORDER_PENDING)` record are committed, and real-time SignalR notifications (`HUB-01`) are broadcast to the branch.
- **Swimlane Actors:** `Guest / Customer / Staff` · `PBS System` · `Cloudflare Turnstile` · `Reception Board (SignalR)`.

**Flow Steps:**
1. Actor selects an active branch and group size (1–3 seats, `MAX_GROUP_SIZE`). *(If `Staff`, branch is locked to `Staff.BranchId`.)*
2. Actor selects a specific barber or *"Let the shop assign"* (`BarberId = NULL`), chooses a date (within `MAX_ADVANCE_BOOKING_DAYS = 14`, excluding `BranchClosures`), and queries available 20-minute slots (`BOOK-01`).
3. Actor picks an available slot `StartAt` and selects one or more services per seat (unlimited total service minutes per slot; barber skill filter enforced if a specific barber was chosen).
4. *(Optional)* Actor adds pre-orderable Lounge items (`MAX_LOUNGE_ITEMS_PER_BOOKING = 5`, `MAX_COCKTAILS_PER_GUEST = 2`) and confirms 18+ age verification if any item requires `RequiresAge18 = true`.
5. Actor reviews summary, enters contact details *(Guests & Phone bookings only; returning Customers are fast-track pre-filled)*, updates optional allergy tags/notes, and checks `ChemicalAlertAck` if a chemical service overlaps with an allergy profile (`GBR-07`).
6. For `Guest` submissions, PBS validates the honeypot, enforces IP/fingerprint rate limits (3/15m, 5/day), and verifies the Turnstile token via `EXT-03` **outside** any database transaction.
7. Inside a database transaction (`BOOK-02`), PBS resolves or creates the `Customer` record by mobile phone, checks customer time-overlap (`BOOKING_TIME_OVERLAP`), and re-validates slot availability for `[StartAt, StartAt + 20m)` (`SLOT_UNAVAILABLE` if taken).
8. PBS determines initial status:
   - `Staff` phone booking (`PHONE`) → `CONFIRMED` (Hard Lock).
   - `Customer` with `CompletedBookingCount >= 1`, `0` unexcused violations in 90 days, and `REQUIRE_CONFIRM_FOR_CUSTOMERS = false` → `CONFIRMED` (Hard Lock).
   - All `Guest` bookings, new `Customer` accounts, or `Customer` accounts with active violations → `PENDING_CONFIRMATION` (Soft Lock).
9. PBS inserts `Bookings`, `BookingServices` (snapshotting service name, duration, price), and optional `Orders(PREORDER_PENDING)` + `OrderItems` (**zero inventory deduction**).
10. After commit, PBS issues HttpOnly cookie `pbs_guest_token` (for `Guest`) and emits SignalR `PendingBookingCreated` (if `PENDING_CONFIRMATION`) and `ReceptionBoardChanged` to `branch:{BranchId}`.

![Figure — BF-01: Online & Phone Booking with Lounge Pre-Order](diagrams/out/BF-01.png)

---

#### 2.2 Guest Lookup, Self-Reschedule & Self-Cancellation (BF-02)

- **Trigger:** A `Guest` visits `/lookup` (`SCR-13`) or refreshes `/book` with an active `pbs_guest_token` cookie, or a `Customer` opens `/account/bookings/:id` (`SCR-16`).
- **End Condition:** The booking is either rescheduled to a new valid slot (preserving any attached Lounge Pre-order) or transitioned to `CANCELLED` (auto-canceling any attached Lounge Pre-order without modifying inventory).
- **Swimlane Actors:** `Guest / Customer` · `PBS System` · `Cloudflare Turnstile` · `Reception Board (SignalR)`.

**Flow Steps:**
1. For `Guest` lookup (`BOOK-04`), Guest enters `MobilePhone` + `BookingCode`/`GroupCode` and passes Turnstile (`EXT-03`); PBS verifies match and sets/refreshes HttpOnly cookie `pbs_guest_token`. All responses strictly omit `BarberNote` (`GBR-02`).
2. **Self-Cancellation Path (`BOOK-05`, `action = CANCEL`):**
   - Allowed only when status is `PENDING_CONFIRMATION` or `CONFIRMED`.
   - PBS sets `Status = CANCELLED`, `CancelledAt = now`, and auto-cancels any attached `Orders` (`PREORDER_PENDING` / `LOUNGE_SERVED` → `CANCELLED`, zero stock change).
   - If status was `CONFIRMED` and `(StartAt - now) < FREE_CANCEL_MINUTES (120m)`, PBS inserts one `LATE_CANCEL` row into `Violations` (flag-only for Reception Traffic Light; never auto-blocks).
3. **Self-Reschedule Path (`BOOK-05`, `action = RESCHEDULE`, `Customer` only):**
   - Blocked if `(StartAt - now) < 120m` (`RESCHEDULE_TOO_LATE`) or `RescheduleCount >= MAX_RESCHEDULES_PER_BOOKING (2)`.
   - Customer queries available slots (`BOOK-01`) on the same branch and submits new `StartAt` (and optional `BarberId`).
   - Inside a DB transaction, PBS re-validates branch closure, customer overlap, and 1-slot availability, updates `StartAt`/`EndAt`, increments `RescheduleCount`, and preserves any attached Lounge Pre-order.
4. PBS commits and broadcasts `ReceptionBoardChanged` via `HUB-01`.

![Figure — BF-02: Guest Lookup, Self-Reschedule & Self-Cancellation](diagrams/out/BF-02a.png)

![Figure — BF-02: Guest Lookup, Self-Reschedule & Self-Cancellation](diagrams/out/BF-02b.png)

---

#### 2.3 Reception Dispatch, Walk-In & Service Execution (BF-03)

- **Trigger:** A booking arrives at `Reception` (`SCR-17`), a Walk-in client arrives at the counter, or `MinuteCronWorker` fires an overdue alert (`JOB-02` / `JOB-03`).
- **End Condition:** The booking reaches `IN_PROGRESS` (ready for checkout in `BF-04`), or terminates as `CANCELLED` / `NO_SHOW`.
- **Swimlane Actors:** `Staff` · `Barber` · `Branch Manager` · `PBS System / MinuteCronWorker`.

**Flow Steps:**
1. **Pending Approval (`PENDING_CONFIRMATION`):** Staff views Traffic Light badge (90-day violations) and `pendingConflicts[]` on `SCR-17`. If pending > 30m, `JOB-02` pushes a red `PENDING_CONFIRM_OVERDUE` alert (never auto-cancels). Staff calls the client and triggers either `CONFIRM` (verifying 1-slot barber availability `[StartAt - 20m, StartAt + 20m)` and optional barber/time reassignment) or `REJECT` (moves to `CANCELLED`, zero violation, auto-cancels Lounge Pre-order).
2. **Walk-In Creation (`REC-04`):** If `Branches.WalkInPausedDate != Today` (controlled by `BM`/`Admin` via `REC-07`), Staff creates a `WALK_IN` booking directly in `CHECKED_IN` or `IN_PROGRESS` (if barber assigned immediately).
3. **Arrival, Grace Period & Check-In (`REC-05`):**
   - If a `CONFIRMED` client is late beyond `NOSHOW_ALERT_MINUTES` (10m Guest) or `GRACE_PERIOD_CUSTOMER_MINUTES` (15m Customer), `JOB-03` pushes `GRACE_PERIOD_EXCEEDED` alert. Staff manually decides to `RESCHEDULE_BY_SHOP` (reason required), `CANCEL_BY_SHOP` (`CancelReasonId` required), or mark `NO_SHOW` (logs `NO_SHOW` violation, surfaces waiting `CHECKED_IN` walk-in candidates, auto-cancels Lounge Pre-order).
   - Upon arrival (within 60m prior to `StartAt` or whenever a barber is free), Staff clicks `CHECK_IN` (`CONFIRMED → CHECKED_IN`).
4. **Chair Assignment & Start (`REC-05`):** Staff assigns/switches a qualified barber (`ASSIGN_BARBER`, notifying Barber via `HUB-01` + `Notifications`), or accepts an `earlyPullUpSuggestions` prompt, and clicks `START` (`CHECKED_IN → IN_PROGRESS`, requiring `BarberId NOT NULL`).
5. **In-Chair Updates & Lounge Serving (`REC-05`):** While `CHECKED_IN` or `IN_PROGRESS`, Staff may add/edit services (`UPDATE_SERVICES`), adjust out-of-stock pre-order items (`UPDATE_PREORDER`), or mark Lounge drinks delivered (`MARK_LOUNGE_SERVED`).
6. **Technical Documentation (`REC-05`):** Assigned `Barber` views historical `BarberNote` records (last 3–5 completed chain-wide bookings) and chemical allergy warnings on `SCR-20`/`SCR-22`, and saves the current `BarberNote` (`<= 500` chars) during `IN_PROGRESS` or within 24 hours after `CompletedAt`.
7. **Shift Note (`REC-07`):** Outgoing Staff/BM saves the shift note (`HandoverNote`) on `SCR-18` ("Ghi chú ca"); incoming Staff/BM (different user) acknowledges receipt (`ACK_HANDOVER`).

![Figure — BF-03: Reception Dispatch, Walk-In & Service Execution](diagrams/out/BF-03a.png)

![Figure — BF-03: Reception Dispatch, Walk-In & Service Execution](diagrams/out/BF-03b.png)

---

#### 2.4 Booking & Retail POS Payment Settlement (BF-04)

- **Trigger:** Staff or BM initiates checkout (`PAY-01`) for an `IN_PROGRESS` booking (with optional Lounge Pre-order) or a counter retail POS cart (`SCR-26`).
- **End Condition:** Payment is settled (`Cash` or `PayOS`), booking transitions to `COMPLETED` with immutable 10% commission snapshot, retail/lounge stock is atomically deducted, and `Payments` records satisfy the Exclusive Arc constraint.
- **Swimlane Actors:** `Staff / Branch Manager` · `PBS System` · `PayOS Gateway`.

**Flow Steps:**
1. Staff selects payment method (`CASH` or `PAYOS`). Vouchers/discounts are disabled: if a request carries `discountAmount > 0`, PBS rejects it with `DISCOUNT_DISABLED` and nothing is written (`GBR-15`).
2. **Branch A — `BOOKING` + `CASH`:** Inside one DB transaction, PBS inserts `Payments(Purpose = BOOKING, BookingId)`, sets `Bookings.Status = COMPLETED`, `CompletedAt = now`, and snapshots `CommissionAmount = FinalAmount × CommissionPercentSnapshot / 100`. If an attached Lounge Pre-order exists, PBS simultaneously closes `Orders(Status = COMPLETED)`, deducts `BranchInventories` (`WHERE StockQuantity >= qty`), logs `InventoryTransactions(SALE)`, and inserts a second row `Payments(Purpose = POS, OrderId)`.
   - **Concurrency:** the `Bookings` row and the affected `BranchInventories` rows are locked (`UPDLOCK`) before being read, so two counters collecting at the same time can neither collect one booking twice nor under-deduct stock; the later request fails with `INVALID_BOOKING_STATUS` / `INSUFFICIENT_STOCK` and writes nothing.
   - **Zero-amount settlement:** if `FinalAmount = 0` (e.g. historical data), Cash settlement still completes and records `Payments.Amount = 0`. PayOS cannot settle 0 VND (`PAYOS_ZERO_AMOUNT`), so such bookings are collected by Cash.
3. **Branch B — `POS` + `CASH`:** Inside one DB transaction, PBS validates and deducts `BranchInventories`, inserts `Orders(COMPLETED)` + `OrderItems` (snapshotting `UnitCost`), logs `InventoryTransactions(SALE)`, and inserts `Payments(Purpose = POS, OrderId)`.
4. **Branch C — `BOOKING` or `POS` + `PAYOS`:**
   - PBS persists a pending-order snapshot in `PayosPendingOrders` keyed by `PayosOrderCode` (payable amount, and for `POS` the validated cart). It is stored in the database, not in memory, so it survives an API restart and remains available after the QR link expires. For `BOOKING`, nothing is written to `Bookings` while the QR is only generated: the booking keeps its original amount until payment is confirmed, so re-opening the collection window never shows a stale amount.
   - **Outside** any DB transaction, PBS calls PayOS (`EXT-01`, 15s hard timeout) to create a VietQR payment link and returns the QR URL to the counter.
   - Customer scans and pays; PayOS calls `POST /api/v1/payments/webhooks/payos` (`EXT-02` / `PAY-02`).
   - PBS verifies HMAC checksum and checks idempotency (`PayosOrderCode` not yet recorded), then loads the pending snapshot from `PayosPendingOrders`. The webhook `amount` must equal the snapshot's payable amount; otherwise PBS rejects it with `409 PAYOS_AMOUNT_MISMATCH` and records nothing. If valid, PBS applies the snapshot's amount to the booking (so an earlier or later QR cannot change what the customer actually paid), executes the same atomic DB transaction as Cash settlement (Step 2 or Step 3), deletes the pending snapshot, and broadcasts `ReceptionBoardChanged` via `HUB-01`.

![Figure — BF-04: Booking & Retail POS Payment Settlement (Cash & PayOS)](diagrams/out/BF-04a.png)

![Figure — BF-04: Booking & Retail POS Payment Settlement (Cash & PayOS)](diagrams/out/BF-04b.png)

---

#### 2.5 Branch Inventory Ledger & Manual Inter-Branch Transfer (BF-05)

- **Trigger:** Branch Manager or Admin opens `/console/inventory` (`SCR-29`) to replenish stock, record damage/internal consumption, or transfer stock between two branches.
- **End Condition:** `BranchInventories.StockQuantity` is atomically updated (`>= 0`) and immutable ledger rows are written to `InventoryTransactions`.
- **Swimlane Actors:** `Branch Manager / Admin` · `PBS System`.

**Flow Steps:**
1. Actor reviews current branch stock (`INV-01`), highlighting items where `StockQuantity <= LOW_STOCK_THRESHOLD (5)`.
2. Actor submits an inventory transaction (`INV-03`) with mandatory `Note` and `ReferenceCode`:
   - `STOCK_IN`: Batch receipt of one or more products (`QuantityDelta > 0`) sharing one batch `ReferenceCode`.
   - `INTERNAL_USE` / `DAMAGED` / `ADJUSTMENT`: Positive or negative adjustment verified so resulting `StockQuantity >= 0`.
   - `TRANSFER`: Manual two-row inter-branch workflow using standardized code `TRANSFER-<SourceBranch>-<TargetBranch>-<YYYYMMDD>` (e.g. `TRANSFER-CN1-CN3-20261216`) — source branch records `TRANSFER_OUT` (`QuantityDelta < 0`) and receiving branch records `TRANSFER_IN` (`QuantityDelta > 0`). Both sides must use the **same** code for the ledger to balance: the form asks the user to pick the counterpart branch (any branch of the chain other than the current one), generates the code symmetrically for both sides, and lets the user edit it (validated against the format) before saving.
3. Inside a DB transaction, PBS updates `BranchInventories` and appends immutable rows to `InventoryTransactions`.
4. Management audits transaction history (`INV-02`) by `ReferenceCode` to detect any unmatched `TRANSFER_OUT`/`TRANSFER_IN` discrepancies.

![Figure — BF-05: Branch Inventory Ledger & Manual Inter-Branch Transfer](diagrams/out/BF-05.png)

---

#### 2.6 Weekly Roster Planning, Registration & Publishing (BF-06)

- **Trigger:** Branch Manager or Admin opens a new weekly roster (`SCR-31`) for an upcoming Monday–Sunday week.
- **End Condition:** Official `WorkSchedules` rows are published and locked for the week, immediately governing slot availability in `BF-01`.
- **Swimlane Actors:** `Branch Manager / Admin` · `Barber / Staff` · `PBS System`.

**Flow Steps:**
1. BM/Admin creates a `WeeklyRosters` period (`HR-02`) specifying Monday start date, registration deadline, `MinShiftsPerStaff`, and per-day/per-shift headcount targets (`RosterRequirements`).
2. Before `RegistrationDeadline`, `Barber` and `Staff` members submit/update their preferred shifts (`HR-03`, `action = REGISTER`) on `SCR-30`, saved in `ShiftRegistrations`. *(Submissions past deadline are rejected with `REGISTRATION_DEADLINE_PASSED`.)*
3. BM/Admin reviews registrations against `RosterRequirements` on `SCR-31`, adjusts assignments, verifies minimum shift counts and lunch-break separation, and triggers `PUBLISH` (`HR-03`, `action = PUBLISH`).
4. Inside a DB transaction, PBS locks `WeeklyRosters.Status = PUBLISHED`, writes finalized `WorkSchedules` rows, and sends schedule notifications to branch staff.

![Figure — BF-06: Weekly Roster Planning, Registration & Publishing](diagrams/out/BF-06.png)

---

#### 2.7 Daily Staff Shift Attendance & Branch Manager Self-Attendance (BF-07)

- **Trigger:** On the current operating day, the Branch Manager opens `/console/attendance` (`SCR-32`) to record shift attendance.
- **End Condition:** Today's `WorkSchedules` attendance timestamps and `ManagerAttendances` check-in records are persisted; attended shifts are locked against shift swaps.
- **Swimlane Actors:** `Branch Manager` · `Admin (View-Only)` · `PBS System`.

**Flow Steps:**
1. BM loads today's branch `WorkSchedules` (`HR-01?view=schedules`) and manager attendance records (`HR-10`).
2. For each staff/barber shift scheduled **today** at BM's branch, BM toggles attendance (`HR-09`, `present: true|false`):
   - `present = true` writes `AttendedAt = now` and `AttendedByUserId = BM.UserId`.
   - `present = false` clears both fields.
   - Once `AttendedAt != NULL`, any attempt to swap that shift is blocked (`SHIFT_ATTENDED`).
3. BM records their own daily presence via `HR-11` (`present: true|false`, upserting/removing today's row in `ManagerAttendances`).
4. `Admin` views branch and chain attendance read-only via `HR-01` and `HR-10`; write attempts by `Admin` to `HR-09` or `HR-11` are rejected (`403 FORBIDDEN`).

![Figure — BF-07: Daily Staff Shift Attendance & BM Self-Attendance](diagrams/out/BF-07.png)

---

#### 2.8 Peer Shift Swap & Leave Request Approval (BF-08)

- **Trigger:** A `Barber` or `Staff` member submits a peer shift swap (`SCR-30`) or leave request (`SCR-33`).
- **End Condition:** The swap or leave request reaches a terminal state (`APPROVED`, `REJECTED`, or `CANCELLED`/`WITHDRAWN`), and approved changes atomically update `WorkSchedules`.
- **Swimlane Actors:** `Requester (Barber/Staff)` · `Peer (Barber/Staff)` · `Branch Manager / Admin` · `PBS System`.

**Flow Steps:**
1. **Peer Shift Swap (`HR-07`, `HR-08`):**
   - Requester proposes swapping two published, unattended `WorkSchedules` of the **same branch and same role** (`Barber ↔ Barber`, `Staff ↔ Staff`). Status starts at `PENDING_PEER`.
   - Target Peer responds with `PEER_ACCEPT` (`→ PENDING_MANAGER`) or `PEER_REJECT` (`→ REJECTED`). Requester may `CANCEL` anytime before `APPROVED`.
   - BM/Admin clicks `MANAGER_APPROVE` or `MANAGER_REJECT`. On approval, PBS verifies within a DB transaction: no shift overlap, lunch break preserved, neither shift already attended (`SHIFT_ATTENDED`), and neither barber has assigned open bookings on the swapped shift (`SWAP_BARBER_HAS_ASSIGNED_BOOKINGS`). PBS swaps the two `WorkSchedules.UserId` owners and notifies both users.
2. **Leave Request (`HR-05`, `HR-06`):**
   - Barber/Staff submits a leave request (`PENDING`); overlapping leave dates are blocked (`LEAVE_DATE_OVERLAP`). Requester may `WITHDRAW` while `PENDING`.
   - BM/Admin reviews on `SCR-34` (`action = REVIEW`). On `APPROVED`, PBS verifies that a `Barber` has zero open assigned bookings on the leave dates (`LEAVE_BARBER_HAS_ASSIGNED_BOOKINGS`) and that remaining working barbers still meet booked unassigned capacity (`LEAVE_CAPACITY_CONFLICT`), then removes affected `WorkSchedules` rows and notifies the employee.

![Figure — BF-08: Peer Shift Swap & Leave Request Approval](diagrams/out/BF-08a.png)

![Figure — BF-08: Peer Shift Swap & Leave Request Approval](diagrams/out/BF-08b.png)

---

#### 2.9 Blog Publishing & Moderation (BF-09)

- **Trigger:** A `Barber`, `Staff`, or `Admin` drafts a blog article on `/console/blog/write` (`SCR-35`).
- **End Condition:** The post is published (`PUBLISHED`) and publicly visible on `/blog` (`SCR-07`/`SCR-08`), rejected with feedback (`REJECTED`), or deleted.
- **Swimlane Actors:** `Author (Barber/Staff/Admin)` · `Admin (Moderator)` · `PBS System`.

**Flow Steps:**
1. Author uploads optional cover image (`CNT-05`, max 5 MB, `.jpg/.png/.webp`) and saves the article as `DRAFT` or submits directly as `PENDING` (`CNT-02`).
2. Author may edit or resubmit (`CNT-03`, `action = UPDATE`) or delete their own unpublished post (`CNT-04`).
3. `Admin` reviews pending submissions on `/console/blog/approval` (`SCR-36`) via `CNT-03` (`action = REVIEW`):
   - `APPROVED` → sets `Status = PUBLISHED`, `PublishedAt = now`, and evicts `IMemoryCache` for `CAT-05`/`CAT-06`.
   - `REJECTED` → requires `RejectReason` (`REJECT_REASON_REQUIRED`), returns post to author for revision, and sends an in-app notification.

![Figure — BF-09: Blog Publishing & Moderation](diagrams/out/BF-09.png)

---

#### 2.10 Violation Governance, Excuse & Branch Closure Management (BF-10)

- **Trigger:** A customer accumulates `LATE_CANCEL` / `NO_SHOW` / `STAFF_REPORT` violations, or `Admin` schedules a branch/chain holiday closure (`SCR-44`, `SCR-51`).
- **End Condition:** Customer violation records and optional manual block states are reconciled (`JOB-01` auto-unblocks expired locks), or a validated `BranchClosures` entry prevents future bookings on closed dates.
- **Swimlane Actors:** `Admin` · `PBS System / MinuteCronWorker`.

**Flow Steps:**
1. **Violation Excuse & Manual Block (`ADM-17`, `ADM-18`):**
   - `Admin` reviews 90-day violation records on `SCR-51`.
   - `EXCUSE`: marks `Violations.IsExcused = true` with mandatory note; recalculates active unexcused violations in the 90-day window and automatically clears `Customers.BlockedUntilAt = NULL` if count drops below `BLOCK_VIOLATION_THRESHOLD (2)`.
   - `SET_BLOCK`: manually applies or clears `Customers.BlockedUntilAt` with mandatory reason. PBS never blocks automatically; while blocked, the customer (and a Guest using the same phone) cannot self-book online (`CUSTOMER_BLOCKED`), but Staff phone bookings and walk-ins remain allowed.
   - Every 60 seconds, `JOB-01` (`MinuteCronWorker`) automatically clears any expired `BlockedUntilAt <= now`.
2. **Branch Closure Scheduling (`ADM-03`, `ADM-04`):**
   - `Admin` creates a branch-specific (`BranchId`) or chain-wide (`BranchId = NULL`) closure date range on `SCR-44`.
   - PBS blocks creation if any open booking exists on those dates (`CLOSURE_HAS_OPEN_BOOKINGS`) or if the date range overlaps an existing closure (`CLOSURE_ALREADY_EXISTS`).
   - On commit, PBS evicts `CAT-01` cache so `/book` immediately disables closed dates. Future closures not yet started may be deleted (`ADM-04`).

![Figure — BF-10: Violation Governance, Excuse & Branch Closure Management](diagrams/out/BF-10.png)

---

#### 2.11 Staff Customer Violation Report & Admin Review (BF-11)

- **Trigger:** `Staff` or `Branch Manager` witnesses abusive behaviour, fake information or spam bookings by a customer of their branch (`SCR-20`, `SCR-21`).
- **End Condition:** The report is `APPROVED` (a `STAFF_REPORT` violation is recorded, with an optional online-booking block) or `REJECTED` with a review note, and the reporter is notified.
- **Swimlane Actors:** `Staff / Branch Manager` · `PBS System` · `Admin`.

**Flow Steps:**
1. **Submit (`REC-08`):** the reporter clicks "Báo cáo" on `SCR-21` or "Báo cáo vi phạm" on `SCR-20`, picks a reason (`ABUSIVE`, `FAKE_INFO`, `SPAM_BOOKING`, `OTHER`) and writes a 1–500 char description.
2. **Validate:** PBS checks role, branch scope (the customer must have booked at the reporter's branch; a linked booking must belong to the same customer and branch) and that the reporter has no other `PENDING` report on that customer (`REPORT_ALREADY_PENDING`, enforced by a filtered unique index).
3. **Save & notify:** PBS stores `CustomerReports` (`PENDING`) and sends a `CUSTOMER_REPORT` notification to every active `Admin`; the report alone never blocks the customer.
4. **Review (`ADM-19`, `ADM-20`):** `Admin` opens the "Staff reports" tab on `SCR-51` (pending count badge) and decides:
   - `APPROVE`: PBS inserts a `Violations` row of type `STAFF_REPORT` linked to the report and, when `BlockDays` (1–365) is given, sets `BlockedUntilAt = MAX(current, now + BlockDays)`.
   - `REJECT`: a review note is mandatory (`REVIEW_NOTE_REQUIRED`).
   - A report already processed cannot be reviewed again (`REPORT_NOT_PENDING`).
5. **Close:** PBS notifies the reporter (`CUSTOMER_REPORT_REVIEWED`); the reporter may file a new report on the same customer afterwards.

![Figure — BF-11: Staff Customer Violation Report & Admin Review](diagrams/out/BF-11.png)
