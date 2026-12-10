# Step 9 — Background Jobs, External APIs & Requirement Appendix (`II.12`, `II.13`, `III`)

---

### 12. Background Job Inventory (Detailed)

All scheduled background tasks execute inside a single ASP.NET Core hosted service (`MinuteCronWorker`) triggered every **60 seconds** via `PeriodicTimer`. Exceptions in any cycle are logged via `ILogger` without terminating the host process.

#### 12.1 Auto-Unblock Expired Customer Lockouts (`JOB-01`)

- **Trigger:** Scheduled — every 60 seconds (`MinuteCronWorker.RunCycleAsync`).
- **Purpose:** Automatically clears expired manual customer online-booking locks once `BlockedUntilAt` has passed.
- **Processing steps:**
  1. Query `Customers` where `BlockedUntilAt IS NOT NULL AND BlockedUntilAt <= now`.
  2. For each matching customer, set `BlockedUntilAt = NULL` and `UpdatedAt = now`.
  3. Commit updates in a single `SaveChangesAsync` batch and return `UnblockedCount`.
- **Failure behavior:**

| Scenario | System behavior |
|---|---|
| Transient database connection failure | Exception is caught and logged; no partial writes occur; job retries automatically on the next 60-second tick. |
| Zero expired customers found | Skips `SaveChangesAsync` immediately with zero write overhead. |

---

#### 12.2 Overdue Pending Confirmation Alert (`JOB-02`)

- **Trigger:** Scheduled — every 60 seconds (`MinuteCronWorker.RunCycleAsync`).
- **Purpose:** Alerts front-desk `Staff` in real time when a `PENDING_CONFIRMATION` booking has waited longer than `GUEST_CONFIRM_EXPIRE_MINUTES` (default 30m) without **ever** auto-canceling the booking.
- **Processing steps:**
  1. Read `GUEST_CONFIRM_EXPIRE_MINUTES` (default `30`) from cached `PolicyService`.
  2. Query `Bookings` (`AsNoTracking`) where `Status = 'PENDING_CONFIRMATION'` and `CreatedAt <= now - confirmExpireMins`.
  3. For each booking, check deduplication key `cron:alert:PENDING_CONFIRM_OVERDUE:{BookingId}` in `IMemoryCache`.
  4. If absent, set cache key with 30-minute TTL and broadcast SignalR `ReceptionAlert` (`alertType = "PENDING_CONFIRM_OVERDUE"`) to group `branch:{BranchId}`.
- **Failure behavior:**

| Scenario | System behavior |
|---|---|
| No Reception client connected to SignalR | SignalR broadcast completes cleanly as a no-op; overdue status remains visible when Reception reloads `REC-01`. |
| Repeated ticks while booking stays pending | Deduplicated by 30-minute `IMemoryCache` TTL to avoid alert flooding; booking is **never** auto-cancelled. |

---

#### 12.3 Grace Period Exceeded Alert (`JOB-03`)

- **Trigger:** Scheduled — every 60 seconds (`MinuteCronWorker.RunCycleAsync`).
- **Purpose:** Alerts front-desk `Staff` when a `CONFIRMED` client has not checked in past their role-specific grace period (`NOSHOW_ALERT_MINUTES = 10m` for Guest/Phone/Walk-in; `GRACE_PERIOD_CUSTOMER_MINUTES = 15m` for Registered Customer), without auto-canceling or auto-recording violations.
- **Processing steps:**
  1. Read `NOSHOW_ALERT_MINUTES` (10) and `GRACE_PERIOD_CUSTOMER_MINUTES` (15) from `PolicyService`.
  2. Query today's `Bookings` (`StartAt >= now.Date`) where `Status = 'CONFIRMED'` and `StartAt <= now - MIN(guestGrace, customerGrace)`.
  3. For each booking, select applicable grace (`15m` if `BookingSource == "ONLINE_CUSTOMER"`, else `10m`) and verify `StartAt <= now - grace`.
  4. Check `IMemoryCache` key `cron:alert:GRACE_PERIOD_EXCEEDED:{BookingId}` (30-minute TTL); if absent, set key and broadcast SignalR `ReceptionAlert` (`alertType = "GRACE_PERIOD_EXCEEDED"`) to `branch:{BranchId}`.
- **Failure behavior:**

| Scenario | System behavior |
|---|---|
| Staff decides to wait or reschedule instead of marking `NO_SHOW` | System takes no automated status or violation action; `Staff` retains full manual authority (`REC-05`). |
| Database timeout during cycle | Cycle aborts cleanly, logs error, and retries in 60 seconds. |

---

### 13. External API Inventory (Detailed)

#### 13.1 PayOS Create Payment Link (`EXT-01`)

| Field | Value |
|---|---|
| **URL** | `POST https://api-merchant.payos.vn/v2/payment-requests` |
| **Purpose** | Generates a hosted VietQR checkout URL and QR payload for settling a `BOOKING` (plus attached Lounge Pre-order) or counter `POS` cart. |
| **Caller** | PBS Backend (`PaymentService` via `PAY-01`). |
| **Auth** | Yes — `x-client-id`, `x-api-key` headers + HMAC-SHA256 request `signature` computed with `PayOS:ChecksumKey`. |
| **Timeout & Transaction Boundary** | Named `HttpClient` with **15-second hard timeout**, strictly executed **outside** any SQL Server DB transaction (`EXTERNAL_SERVICE_TIMEOUT` on timeout; `PAYOS_NOT_CONFIGURED` if credentials absent; `PAYOS_ZERO_AMOUNT` if payable amount ≤ 0). |
| **Idempotency & Failure Behavior** | Generates a unique numeric `PayosOrderCode`. A pending snapshot (payable amount, discount, and for `POS` the validated cart) is stored in the `PayosPendingOrders` table without touching `Bookings`, `Orders` or stock until `EXT-02` confirms payment; it survives API restarts and QR expiry. |

---

#### 13.2 PayOS Payment Webhook (`EXT-02`)

| Field | Value |
|---|---|
| **URL** | `POST /api/v1/payments/webhooks/payos` (`PAY-02`) |
| **Purpose** | Receives asynchronous VietQR payment confirmation from PayOS to finalize `BOOKING` (`COMPLETED` + 10% commission snapshot + merged Lounge Pre-order) or `POS` (`Orders` + atomic stock deduction). |
| **Caller** | PayOS Payment Gateway (`PayOS → PBS`). |
| **Auth** | Yes — HMAC-SHA256 payload `signature` verified against `PayOS:ChecksumKey`; invalid signatures rejected with `401 INVALID_WEBHOOK_SIGNATURE`. |
| **Idempotency & Failure Behavior** | Checks `Payments.PayosOrderCode` inside a DB transaction; duplicate webhooks for an already-settled `PayosOrderCode` return HTTP `200 OK` immediately with zero duplicate writes or double stock deduction. The webhook `amount` must match the pending snapshot (`409 PAYOS_AMOUNT_MISMATCH` otherwise, nothing recorded), and the booking row is locked while settling so concurrent webhooks/cash collections cannot double-settle. |

---

#### 13.3 Cloudflare Turnstile SiteVerify (`EXT-03`)

| Field | Value |
|---|---|
| **URL** | `POST https://challenges.cloudflare.com/turnstile/v0/siteverify` |
| **Purpose** | Verifies client-submitted anti-bot CAPTCHA tokens before accepting Guest bookings (`BOOK-02`), Guest lookups (`BOOK-04`), or public OTP dispatches (`AUTH-01`). |
| **Caller** | PBS Backend (`BookingService`, `AuthService`). |
| **Auth** | Yes — server-side `Turnstile:SecretKey` sent in form body alongside `response` token and `remoteip`. |
| **Timeout & Failure Behavior** | 15-second hard timeout outside DB transactions. Invalid or expired tokens fail fast with `400 CAPTCHA_INVALID`. Bypassed automatically in `Development` environment when `SecretKey` is not configured. |

---

#### 13.4 OTP Delivery Service (`EXT-04`)

| Field | Value |
|---|---|
| **URL** | Provider-configured Email/SMS Gateway endpoint (triggered via `AUTH-01`). |
| **Purpose** | Delivers 6-digit one-time verification codes for Customer Registration (`OTP_REGISTER`) and Password Reset (`OTP_RESET`). |
| **Caller** | PBS Backend (`AuthService`). |
| **Auth** | Yes — provider API key / SMTP credentials stored strictly in environment secrets (zero hardcoded secrets). |
| **Rate Limits & Failure Behavior** | Enforces 60-second cooldown (`OTP_COOLDOWN`) and maximum 5 OTPs/day per phone & IP (`OTP_DAILY_LIMIT_EXCEEDED`). In `Development`, the generated OTP is returned as `devOtp` for local testing without external SMS cost. |

---

## III. Requirement Appendix

### 1. Business Rules

| GBR-ID | Rule Statement | Applies To | Rationale | Enforced By |
|---|---|---|---|---|
| `GBR-01` | **No-Deposit & No-Refund Policy:** The system never collects online deposits and never processes refunds; all payments occur upon service completion or retail checkout at the branch. | Bookings, Payments | Simplifies cash/VietQR reconciliation and eliminates deposit-refund disputes. | System design (`PAY-01`, `PAY-02`) |
| `GBR-02` | **Strict `BarberNote` Privacy:** Technical `BarberNote` fields are strictly excluded from all Guest and Customer DTOs and UI views; editable only by the assigned Barber during `IN_PROGRESS` or within 24 hours after `CompletedAt`. | `Bookings`, `BOOK-03`, `BOOK-04`, `REC-05` | Protects candid internal technical notes while preserving stylist continuity. | Backend DTO separation & `ReceptionService` |
| `GBR-03` | **Unlimited Service Duration per Slot & Single-Slot Lock:** Each Hard-Locked booking locks only one 20-minute base slot `[StartAt, StartAt + 20m)` (never the full `[StartAt, EndAt]` block), and a single slot imposes no upper limit on total service minutes. | `SlotCalculator`, `BookingService`, `ReceptionService` | Allows barbers to serve other customers during long chemical/dye waiting windows (e.g., 120m coloring). | `SlotCalculator` & `LoadDayContextAsync` & `EnsureBarberQualifiedAndFreeAsync` |
| `GBR-04` | **Pre-Slotting Stride for Named Barbers Only:** Choosing a specific barber enforces a 40-minute stride (`MIN_SLOT_GAP_MINUTES`) from shift start (with 20m exact-gap exception); *"Let the shop assign"* opens every free in-shift 20-minute slot. | `BOOK-01`, `BOOK-02` | Minimizes dead 20m gaps on individual barbers while maximizing unassigned shop throughput. | `SlotCalculator` |
| `GBR-05` | **No Temporary Slot Hold:** Slots are not temporarily locked while filling out `/book`; concurrent submissions are serialized inside a DB transaction where the first commit wins and the second receives `409 SLOT_UNAVAILABLE`. | `BOOK-01`, `BOOK-02` | Eliminates abandoned-cart slot starvation and timer complexity. | DB Transaction in `BookingService` |
| `GBR-06` | **Unrestricted Guest Services & Flag-Only Traffic Light:** Guests and Customers may book any service, duration, or barber tier (including `MASTER`) with no open-booking cap or automatic violation lockout; 90-day violations are surfaced as Traffic Light badges for manual Staff review. | `BOOK-02`, `REC-01`, `REC-05` | Prevents false-positive customer lockouts while keeping receptionists informed. | `BookingService`, `ReceptionQueryService` |
| `GBR-07` | **Chemical Allergy Safety Gate:** If any selected service has `HasChemical = true` and the customer profile has non-empty `AllergyTags` or `AllergyNote`, booking creation requires explicit `ChemicalAlertAck = true`. | `BOOK-02`, `REC-01`, `REC-03` | Mitigates scalp/skin allergic reactions during chemical treatments. | `BookingService` (`CHEMICAL_ALERT_ACK_REQUIRED`) |
| `GBR-08` | **Lounge Pre-Order Zero Early Stock Deduction:** Pre-ordering Lounge items creates `Orders(PREORDER_PENDING)` with zero inventory deduction; stock is deducted atomically only at final booking checkout (`COMPLETED`), and canceling/no-showing the booking auto-cancels the pre-order. | `BOOK-02`, `BOOK-05`, `REC-05`, `PAY-01`, `PAY-02` | Prevents phantom stock loss from cancelled appointments. | `BookingService`, `ReceptionService`, `PaymentService` |
| `GBR-09` | **18+ Alcohol & Lounge Quotas:** Pre-ordered items with `RequiresAge18 = true` require explicit `ConfirmAge18 = true`, capped at `2` cocktails/guest (`MAX_COCKTAILS_PER_GUEST`) and `5` total Lounge items/booking (`MAX_LOUNGE_ITEMS_PER_BOOKING`). | `BOOK-02` | Legal compliance for alcoholic beverages and kitchen capacity control. | `BookingService` |
| `GBR-10` | **Guest-to-Customer Phone Merge:** Registering an account (`AUTH-02`) with a phone number previously used for Guest/Walk-in bookings links the existing `Customers` record (`UserId = NULL → NewUserId`) inside a DB transaction. | `AUTH-02` | Preserves customer history, `BarberNote`, regular-customer status, and violation trail without allowing phone-based "clean slate" abuse. | `AuthService` |
| `GBR-11` | **Customer Time-Overlap Guard:** One `CustomerId` cannot hold two overlapping open bookings (`PENDING_CONFIRMATION`, `CONFIRMED`, `CHECKED_IN`, `IN_PROGRESS`) across any branch. | `BOOK-02`, `BOOK-05` | Prevents accidental duplicate bookings by the same person. | `BookingService` (`BOOKING_TIME_OVERLAP`) |
| `GBR-12` | **Self-Reschedule Window & Cap:** Only authenticated `Customer` users may self-reschedule on the same branch, at least `120` minutes prior (`FREE_CANCEL_MINUTES`), up to `2` times per booking (`MAX_RESCHEDULES_PER_BOOKING`), preserving attached Lounge Pre-orders. | `BOOK-05` | Balances customer flexibility with schedule stability. | `BookingService` |
| `GBR-13` | **Staff Phone Booking Fast-Track:** Authenticated `STAFF` booking via `/book` creates `BookingSource = PHONE` directly in `CONFIRMED`, locked to `Staff.BranchId`, bypassing Guest CAPTCHA/rate limits and cookies. | `BOOK-02` | Streamlines telephone reservations without polluting Guest anti-spam metrics. | `BookingService` |
| `GBR-14` | **Branch Scope Isolation:** For `BARBER`, `STAFF`, and `BRANCH_MANAGER`, the server always reads `BranchId` from the authenticated JWT and rejects cross-branch requests (`403 BRANCH_ACCESS_DENIED`). | All console APIs | Prevents unauthorized cross-branch data leakage or tampering. | `CurrentUser.EnsureBranchAccess` |
| `GBR-15` | **Discounts Disabled:** Vouchers/discounts are no longer applied; any `discountAmount > 0` is rejected with `DISCOUNT_DISABLED`. (Former rule, kept for history: mandatory `DiscountReason`, `STAFF` cap `MIN(30% of Subtotal, 100,000 VND)`, higher discounts by `BRANCH_MANAGER`.) | `PAY-01` | Prevents any revenue leakage at the counter. | `PaymentService` |
| `GBR-16` | **Immutable 10% Barber Commission Snapshot:** Upon `COMPLETED`, `CommissionAmount = FinalAmount × CommissionPercentSnapshot / 100` (service amount only, excluding Lounge/POS) is frozen on `Bookings` and never altered by later policy edits. | `PAY-01`, `PAY-02`, `RPT-01`, `RPT-02` | Guarantees payroll accuracy across policy changes. | `PaymentService` |
| `GBR-17` | **Leaderboard Commission Confidentiality:** `BARBER` users viewing the leaderboard see completed counts and KPI% only; other barbers' `CommissionAmount` is strictly omitted. | `RPT-02` | Protects employee compensation privacy. | `ReportService` |
| `GBR-18` | **Payments Exclusive Arc:** Every `Payments` row references exclusively a `BookingId` (`Purpose = BOOKING`) or an `OrderId` (`Purpose = POS`); merged booking + Lounge checkout writes two linked `Payments` rows inside one DB transaction. | `Payments`, `PAY-01`, `PAY-02` | Maintains clean separation between service revenue and retail/lounge COGS. | DB `CHECK` constraint & `PaymentService` |
| `GBR-19` | **PayOS Webhook Idempotency & Signature:** Inbound webhooks must pass HMAC-SHA256 verification and are deduplicated by unique `PayosOrderCode`. | `PAY-02` | Prevents forged payment confirmations and duplicate settlement/stock deductions. | `PaymentService` & DB `UNIQUE` index |
| `GBR-20` | **Three Reporting Time Anchors:** Cashflow filters by `Payments.PaidAt`; Revenue/COGS filters by `Bookings.CompletedAt` and `Orders.CreatedAt`; Productivity filters by `Bookings.StartAt` (all capped at 365 days). | `RPT-01` | Eliminates cross-day accounting drift between cash collection, completion, and scheduling. | `ReportService` |
| `GBR-21` | **100% Client-Side AI Privacy:** Face scanning on `/styles` executes entirely via browser WebAssembly MediaPipe FaceLandmarker; zero face images are uploaded to any backend or third-party server. | `SCR-06` (`/styles`) | Protects biometric privacy and eliminates GPU server costs. | `pbs-fe` architecture |
| `GBR-22` | **Single-Admin Self-Protection:** The single chain `ADMIN` cannot change their own `Role`, `BranchId`, or deactivate their own account. | `ADM-13` | Prevents accidental total lockout of system administration. | `AdminTeamService` (`ADMIN_SELF_MODIFICATION_FORBIDDEN`) |
| `GBR-23` | **Attendance Role Boundary & Swap Lock:** Only `BRANCH_MANAGER` may record today's staff shift attendance (`HR-09`, own branch) and own manager attendance (`HR-11`); `ADMIN` is read-only. Attended shifts cannot be swapped (`SHIFT_ATTENDED`). | `HR-08`, `HR-09`, `HR-10`, `HR-11` | Ensures on-site accountability and prevents retroactive schedule tampering. | `RosterService` |
| `GBR-24` | **Shift Note Non-Self Acknowledgement:** `ACK_HANDOVER` can only be executed by a colleague other than `HandoverByUserId`. | `REC-07` | Guarantees genuine two-person shift transition confirmation. | `ReceptionService` & `HandoverPage` |
| `GBR-25` | **Capacity-Protected Leave, Deactivation & Closure:** Approving barber leave (`HR-06`), deactivating a branch/barber (`ADM-02`, `ADM-13`), or creating a `BranchClosure` (`ADM-03`) is blocked if open assigned bookings exist or branch capacity would be violated. | `HR-06`, `ADM-02`, `ADM-03`, `ADM-13` | Prevents stranding already-confirmed customers without barbers. | `LeaveService`, `AdminBranchService`, `AdminTeamService` |
| `GBR-26` | **Cron Never Auto-Cancels:** `MinuteCronWorker` (`JOB-02`, `JOB-03`) only pushes SignalR alerts for overdue pending/confirmed bookings; it never auto-cancels bookings or auto-inserts violations. | `MinuteCronWorker` | Preserves human judgment at the front desk for delayed or VIP clients. | `MinuteCronWorker` |
| `GBR-27` | **No Automatic Blocking:** PBS only records violations and shows the Traffic Light; it never blocks a customer by itself. Only an `ADMIN` block (`SET_BLOCK` or report approval) sets `BlockedUntilAt`, which stops self-service online booking (also as Guest with the same phone) but not Staff phone bookings or walk-ins. | `ADM-18`, `ADM-20`, `BOOK-02` | Keeps every block a deliberate human decision. | `BookingService` (`CUSTOMER_BLOCKED`), `AdminViolationService` |
| `GBR-28` | **Staff Reports Need Admin Review:** Staff/BM may report only customers of their own branch, one open report per reporter per customer; a report changes nothing until an `ADMIN` approves (→ `STAFF_REPORT` violation, optional 1–365 day block) or rejects it with a note; the reporter is always notified. | `REC-08`, `ADM-19`, `ADM-20` | Stops one employee from punishing a customer alone. | `ReceptionService.CreateCustomerReportAsync`, `AdminViolationService.ReviewCustomerReportAsync` |

---

### 2. System Messages

| # | Message Code | Message Type | Context | Content (English Specification / Backend Error Code) |
|---|---|---|---|---|
| 1 | `MSG01` | Inline error | Login fails (wrong phone/email or password) | Invalid phone/email or password. (`INVALID_CREDENTIALS`) |
| 2 | `MSG02` | Inline error | 5 consecutive failed logins | Account temporarily locked for 5 minutes due to multiple failed attempts. (`ACCOUNT_LOCKED`) |
| 3 | `MSG03` | Inline error | Deactivated account login attempt | This account has been deactivated. (`ACCOUNT_DISABLED`) |
| 4 | `MSG04` | Inline error | OTP requested within 60s or > 5/day | Please wait before requesting another OTP / Daily OTP limit reached. (`OTP_COOLDOWN` / `OTP_DAILY_LIMIT_EXCEEDED`) |
| 5 | `MSG05` | Inline error | Invalid or expired OTP submitted | OTP code is invalid or expired. (`INVALID_OTP`) |
| 6 | `MSG06` | Inline error | Registering an existing phone/email | Mobile phone or email is already registered. (`PHONE_ALREADY_REGISTERED` / `EMAIL_ALREADY_REGISTERED`) |
| 7 | `MSG07` | Inline error | Unauthorized or cross-branch access | You do not have permission to access or modify this branch's data. (`FORBIDDEN` / `BRANCH_ACCESS_DENIED`) |
| 8 | `MSG08` | Inline error | Slot taken before booking commit | Selected time slot is no longer available; please pick another slot. (`SLOT_UNAVAILABLE`) |
| 9 | `MSG09` | Inline error | Customer overlaps own open booking | You already have another open booking overlapping this time window. (`BOOKING_TIME_OVERLAP`) |
| 10 | `MSG10` | Inline error | Booking on scheduled closure date | Branch is closed on `{date}`: `{reason}`. (`BRANCH_CLOSED`) |
| 11 | `MSG11` | Inline error | Chemical service + allergy without ack | Please confirm the chemical allergy safety alert before booking. (`CHEMICAL_ALERT_ACK_REQUIRED`) |
| 12 | `MSG12` | Inline error | 18+ cocktail selected without checkbox | Please confirm all consumers are 18+ when pre-ordering alcoholic drinks. (`AGE_18_CONFIRMATION_REQUIRED`) |
| 13 | `MSG13` | Inline error | Lounge quota exceeded (> 5 items or > 2 cocktails/guest) | Lounge pre-order limit exceeded. (`LOUNGE_LIMIT_EXCEEDED`) |
| 14 | `MSG14` | Inline error | Guest CAPTCHA/honeypot fails or IP flood | Verification failed or too many requests; please try again later. (`CAPTCHA_INVALID` / `RATE_LIMIT_EXCEEDED`) |
| 15 | `MSG15` | Inline error | Reschedule < 120m prior or > 2 times | Self-reschedule is only allowed at least 120 minutes prior (max 2 times). (`RESCHEDULE_TOO_LATE` / `RESCHEDULE_LIMIT_EXCEEDED`) |
| 16 | `MSG16` | Inline error | Guest lookup mismatch or missing cookie | No booking matched the provided phone and code. (`BOOKING_NOT_FOUND` / `GUEST_COOKIE_REQUIRED`) |
| 17 | `MSG17` | Inline error | Walk-in attempted while branch paused | Walk-in intake is currently paused for today at this branch. (`WALKIN_PAUSED`) |
| 18 | `MSG18` | Inline error | Starting service without barber assigned | A qualified barber must be assigned before starting service. (`BARBER_REQUIRED_FOR_START` / `BARBER_SKILL_MISMATCH`) |
| 19 | `MSG19` | Inline error | Barber occupied in same 20m slot | Selected barber already has a booking in this time slot. (`BARBER_BUSY` / `CAPACITY_WARNING`) |
| 20 | `MSG20` | Inline error | Editing `BarberNote` past 24h window | Technical note can only be edited while in progress or within 24 hours of completion. (`BARBER_NOTE_LOCKED`) |
| 21 | `MSG21` | Inline error | Discount > 0 without reason | A discount reason is required whenever a discount is applied. (`DISCOUNT_REASON_REQUIRED`) |
| 22 | `MSG22` | Inline error | Stock insufficient on POS / Inventory | Insufficient branch stock for `{productName}`. (`INSUFFICIENT_STOCK`) |
| 23 | `MSG23` | Inline error | PayOS timeout / signature error | Payment gateway timed out or returned an invalid signature. (`EXTERNAL_SERVICE_TIMEOUT` / `PAYOS_ERROR` / `INVALID_WEBHOOK_SIGNATURE`) |
| 24 | `MSG24` | Inline error | Roster past deadline or already published | Shift registration deadline has passed or roster is already published. (`REGISTRATION_DEADLINE_PASSED` / `ROSTER_LOCKED`) |
| 25 | `MSG25` | Inline error | Swapping attended or mismatched-role shift | Cannot swap an attended shift or swap across different roles. (`SHIFT_ATTENDED` / `SWAP_ROLE_MISMATCH`) |
| 26 | `MSG26` | Inline error | Leave approval conflicts with bookings/capacity | Cannot approve leave: barber has assigned open bookings or branch capacity is insufficient. (`LEAVE_BARBER_HAS_ASSIGNED_BOOKINGS` / `LEAVE_CAPACITY_CONFLICT`) |
| 27 | `MSG27` | Inline error | Admin attempts self-modification | Administrator cannot change own role, branch, or deactivate own account. (`ADMIN_SELF_MODIFICATION_FORBIDDEN`) |
| 28 | `MSG28` | Inline error | Service duration not multiple of 20m | Service duration must be a positive multiple of 20 minutes. (`INVALID_SERVICE_DURATION`) |
| 29 | `MSG29` | Inline error | Rejecting blog post without reason | A rejection reason is required when rejecting a blog post. (`REJECT_REASON_REQUIRED`) |
| 30 | `MSG30` | Inline error | Image upload > 5MB or wrong format | Image must be `.jpg`, `.png`, or `.webp` and not exceed 5 MB. (`FILE_TOO_LARGE` / `INVALID_IMAGE_FORMAT`) |
| 31 | `MSG31` | Realtime alert | `JOB-02` overdue pending > 30m | Booking `{bookingCode}` has been pending confirmation for over 30 minutes. (`PENDING_CONFIRM_OVERDUE`) |
| 32 | `MSG32` | Realtime alert | `JOB-03` client late > 10m / 15m | Client for booking `{bookingCode}` is over `{grace}` minutes late. (`GRACE_PERIOD_EXCEEDED`) |
| 33 | `MSG33` | Toast / Banner | Booking created successfully | Your appointment `{bookingCode}` has been recorded. |
| 34 | `MSG34` | Toast / Banner | Payment / Checkout settled | Payment settled successfully. |
| 35 | `MSG35` | Toast / Banner | Generic save / update success | Changes saved successfully. |
| 36 | `MSG36` | Inline error | PayOS webhook amount differs from the pending order | The paid amount does not match the pending payment. Nothing was recorded; please reconcile manually. (`PAYOS_AMOUNT_MISMATCH`) |
| 37 | `MSG37` | Inline error | Self-service booking by a blocked customer | This phone number is blocked from online booking until `{time}`. Please call the branch. (`CUSTOMER_BLOCKED`) |
| 38 | `MSG38` | Inline error | Checkout with a discount | Vouchers/discounts are no longer applied. (`DISCOUNT_DISABLED`) |
| 39 | `MSG39` | Inline error | Reporting a customer twice while the first report is open | You already have a pending report on this customer. (`REPORT_ALREADY_PENDING`) |
| 40 | `MSG40` | Inline error | Rejecting a report without note / reviewing a processed report | A review note is required to reject; this report has already been processed. (`REVIEW_NOTE_REQUIRED` / `REPORT_NOT_PENDING`) |

---

### 3. System Parameters (`PolicySettings` — 21 Whitelisted Keys)

| # | PolicyKey | Default | Unit / Type | Description |
|---|---|---|---|---|
| 1 | `SLOT_BASE_UNIT_MINUTES` | `20` | Minutes | Base slot grid unit (`:00`, `:20`, `:40`); service durations must be multiples of this value; each booking locks 1 base slot. |
| 2 | `MIN_SLOT_GAP_MINUTES` | `40` | Minutes | Pre-slotting stride from shift start when choosing a specific barber (ignored for unassigned seats). |
| 3 | `MIN_BOOKING_LEAD_MINS` | `30` | Minutes | Minimum advance lead time required before `StartAt`. |
| 4 | `MAX_ADVANCE_BOOKING_DAYS` | `14` | Days | Maximum future booking horizon. |
| 5 | `MAX_GROUP_SIZE` | `3` | Seats | Maximum seats allowed in one group booking (`1–3`). |
| 6 | `GUEST_CONFIRM_EXPIRE_MINUTES` | `30` | Minutes | Threshold before `JOB-02` alerts Reception of an unconfirmed pending booking. |
| 7 | `REQUIRE_CONFIRM_FOR_CUSTOMERS` | `false` | Boolean | If `true`, all online Customer bookings enter `PENDING_CONFIRMATION`; if `false`, trusted regular Customers enter `CONFIRMED` directly. |
| 8 | `MAX_RESCHEDULES_PER_BOOKING` | `2` | Count | Maximum self-reschedules allowed per booking for `Customer`. |
| 9 | `FREE_CANCEL_MINUTES` | `120` | Minutes | Cutoff before `StartAt` for free cancellation and self-reschedule. |
| 10 | `NOSHOW_ALERT_MINUTES` | `10` | Minutes | Grace period before `JOB-03` alerts Reception for Guest/Phone/Walk-in bookings. |
| 11 | `GRACE_PERIOD_CUSTOMER_MINUTES` | `15` | Minutes | Grace period before `JOB-03` alerts Reception for verified `Customer` bookings. |
| 12 | `VIOLATION_WINDOW_DAYS` | `90` | Days | Rolling lookback window for counting unexcused violations (Traffic Light & auto-unblock). |
| 13 | `BLOCK_VIOLATION_THRESHOLD` | `2` | Count | Threshold of unexcused violations in 90 days for Red Traffic Light badge & Admin excuse auto-unblock check. |
| 14 | `BLOCK_DURATION_DAYS` | `30` | Days | Default duration when Admin applies a manual online-booking block. |
| 15 | `BARBER_COMMISSION_PERCENT` | `10` | Percent | Default barber commission percentage snapshotted onto `Bookings` at completion. |
| 16 | `MAX_DISCOUNT_PERCENT` | `30` | Percent | Maximum percentage discount `STAFF` may apply without `BM` approval. |
| 17 | `MAX_DISCOUNT_AMOUNT` | `100000` | VND | Maximum absolute discount `STAFF` may apply without `BM` approval. |
| 18 | `LOW_STOCK_THRESHOLD` | `5` | Units | Threshold at or below which `BranchInventories` triggers a low-stock alert. |
| 19 | `BARBER_MONTHLY_KPI_BOOKINGS` | `60` | Bookings | Monthly completed-booking target used to compute Leaderboard KPI attainment %. |
| 20 | `MAX_COCKTAILS_PER_GUEST` | `2` | Drinks | Maximum 18+ alcoholic Lounge pre-order items per guest seat. |
| 21 | `MAX_LOUNGE_ITEMS_PER_BOOKING` | `5` | Items | Maximum total Lounge pre-order items per booking. |

---

### 4. Other Requirements (Non-Functional Requirements)

1. **Concurrency & Data Integrity:**
   - All critical mutations (booking creation `BOOK-02`, pending approval `CONFIRM`, barber assignment, POS/Booking checkout, atomic stock deduction `WHERE StockQuantity >= qty`, roster publish, and shift swap) execute inside SQL Server DB transactions.
   - Zero external HTTP calls (`PayOS`, `Cloudflare Turnstile`) are permitted while a DB transaction is open.
2. **Security & Privacy:**
   - Passwords hashed with `bcrypt`; stateless Bearer JWT access tokens paired with DB-rotated refresh tokens (`AuthTokens`).
   - Guest booking tracking uses `HttpOnly; SameSite=Lax; Secure` signed cookie (`pbs_guest_token`).
   - Multi-layer anti-spam for Guest endpoints: Cloudflare WAF/Turnstile (`EXT-03`), honeypot field, and ASP.NET Core Rate Limiter (HTTP `429 RATE_LIMITED`).
   - Zero hardcoded secrets in source code; zero customer face photo uploads (`/styles` runs 100% client-side).
3. **Performance & Caching:**
   - Public catalog (`CAT-01..02`, `CAT-05..06`) and `PolicySettings` use `IMemoryCache` with immediate invalidation upon `ADM-*` or `CNT-03` mutations.
   - `BOOK-01` slot calculation fetches day context in one batched query per branch/date and computes slots in memory.
   - HTTP response compression (Gzip/Brotli) enabled for `/api/v1/*`; outbound `HttpClient` calls enforce a strict 15-second timeout.
   - Six composite SQL Server indexes optimize high-frequency Reception, Booking, Payment, and Report queries.
4. **Timezone & Localization:**
   - Application server (AWS EC2 Ubuntu) and database (AWS RDS for SQL Server) are locked to **Vietnam Time (`UTC+7`, `SE Asia Standard Time`)** using `SYSDATETIME()` consistently across all timestamps and date comparisons.
5. **Deployment & Availability:**
   - Single-process ASP.NET Core Kestrel service (`systemd`) behind Nginx Reverse Proxy serving static React SPA (`pbs-fe/dist`), `/uploads/*`, `/api/v1/*`, and `/hubs/*` on a single HTTPS domain (eliminating production CORS issues and supporting same-domain HttpOnly cookies).
   - Compatible with modern desktop and mobile browsers (Chrome, Edge, Safari, Firefox) with WebAssembly + WebRTC support for `/styles`.
