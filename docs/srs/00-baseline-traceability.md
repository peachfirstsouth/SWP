# Step 0 — SRS Baseline & Master Traceability Matrix (Phantom Barber Shop — PBS)

> **Purpose:** Single reference baseline locking all identifiers (IDs), scope boundaries, entities, screens, APIs, jobs, and external integrations before authoring Steps 1–10 of the Phantom Barber Shop (PBS) Software Requirement Specification (SRS).
> **SRS Language:** English (SWP391 format matching `SRS.docx` and `SRS - G5.docx`).
> **UI Mockups Strategy (Part II):** Real screenshots captured from `pbs-fe`.
> **Cover / Team Info:** Placeholders retained until finalized by the project team.
> **Single Sources of Truth:** `docs/BUSINESS_SPEC_V4.3.md`, `docs/API_REGISTRY.md` (`v2.3.0`), `pbs-be/Pbs.Api/`, `pbs-fe/src/router.tsx`.

---

## 1. Unified Identifier (ID) Conventions

| Artifact Type | Pattern | Range | Notes |
|---|---|---|---|
| Main Business Flow | `BF-XX` | `BF-01` – `BF-11` | Section I.2 (each with Trigger, End Condition, Swimlane) |
| Use Case | `UC-XX` | `UC-01` – `UC-50` | Section I.4.2 & Part II mapping |
| Screen | `SCR-XX` | `SCR-01` – `SCR-49` | Section I.5.1 & Part II (1:1 with `pbs-fe/src/router.tsx`) |
| Background Job | `JOB-XX` | `JOB-01` – `JOB-03` | Section I.5.3 & II.12 (`MinuteCronWorker` every 60s) |
| External API | `EXT-XX` | `EXT-01` – `EXT-04` | Section I.5.2 & II.13 (PayOS, Turnstile, OTP) |
| Realtime Hub | `HUB-01` | `HUB-01` | `/hubs/reception` (SignalR) |
| Data Business Rule | `DBR-XX` | `DBR-01` – `DBR-46` | Section I.3.3 (grouped by category) |
| General Business Rule | `GBR-XX` | `GBR-01` – `GBR-28` | Section III.1 (5-column table matching `SRS.docx`) |
| System Message | `MSGXX` | `MSG01` – `MSG40` | Section III.2 (mapped to `BusinessException` & UI feedback) |

---

## 2. Canonical Actor Inventory

### 2.1 Human Actors (6)
1. **Guest** — Unauthenticated visitor browsing catalog, AI style consultation, booking online (1–3 seats, Soft Lock `PENDING_CONFIRMATION`), and managing bookings via HttpOnly `GuestAccessToken` cookie or `/lookup`.
2. **Customer** — Authenticated registered client (`Role = CUSTOMER`) with booking history, allergy profile, fast-track booking (Hard Lock `CONFIRMED` for regular customers with 0 active violations), self-reschedule/cancel, and re-booking.
3. **Barber** — Branch-scoped stylist (`Role = BARBER`, `BranchId`) with assigned skill matrix (`BarberServices`), daily queue, calendar, technical `BarberNote` (24h edit window), commission report, leaderboard (own commission only), shift registration/swap, leave requests, and blog drafting.
4. **Staff (Receptionist)** — Branch-scoped front-desk operator (`Role = STAFF`, `BranchId`) managing Reception Live Board, approving/rejecting pending bookings, phone bookings (`PHONE`), walk-ins (`WALK_IN`), check-in, barber assignment, service/pre-order adjustments, shift notes, booking & POS checkout (cash/PayOS), inventory viewing, shift registration/swap, leave requests, and blog drafting.
5. **Branch Manager (BM)** — Branch-scoped manager (`Role = BRANCH_MANAGER`, `BranchId`) overseeing weekly rosters, staff daily attendance & BM self-attendance, leave & shift-swap approvals, walk-in pause toggle, inventory ledger & transfers, shift notes, and branch-level dashboard/reports.
6. **Admin** — Single chain-wide owner/administrator (`Role = ADMIN`, `BranchId = NULL`) managing branches, branch closures, categories, services, products, shifts, cancel reasons, team accounts & barber skills, 21 system policies, customer violations/excuses, blog approvals, and chain-wide dashboard/reports. *(Cannot self-modify role/deactivate/change branch; cannot mark daily staff/BM attendance).*

### 2.2 External / System Actors (4)
1. **PayOS Payment Gateway** — External VietQR payment provider for generating payment links (`EXT-01`) and delivering signed payment webhooks (`EXT-02`).
2. **Cloudflare Turnstile** — Anti-bot CAPTCHA verification service (`EXT-03`) protecting Guest booking, Guest lookup, and OTP endpoints.
3. **OTP Delivery Gateway (Email/SMS)** — External messaging channel (`EXT-04`) delivering registration and password-reset OTP codes.
4. **System Scheduler (`MinuteCronWorker`)** — Internal background timer running every 60 seconds (`JOB-01` – `JOB-03`).

*(Note: AI Hair Style Consultation at `/styles` runs 100% client-side in the browser using MediaPipe FaceLandmarker `.wasm`/`.task` assets; zero face images are transmitted to any server or external API.)*

---

## 3. Canonical 32-Entity Registry (6 ERD Zones)

| Zone | Zone Name | Entities (Count = 32) |
|---|---|---|
| **Zone A** | Identity, Auth & Branch (6) | `Branches`, `BranchClosures`, `Users`, `AuthTokens`, `Customers`, `Barbers` |
| **Zone B** | Catalog & Skills (5) | `Categories`, `Services`, `BarberServices`, `Products`, `CancelReasons` |
| **Zone C** | Booking & Violations (4) | `Bookings`, `BookingServices`, `Violations`, `CustomerReports` |
| **Zone D** | Orders, Payments & Inventory (6) | `Orders`, `OrderItems`, `Payments`, `PayosPendingOrders`, `BranchInventories`, `InventoryTransactions` |
| **Zone E** | HR, Rosters, Attendance & Leaves (8) | `Shifts`, `WeeklyRosters`, `RosterRequirements`, `ShiftRegistrations`, `WorkSchedules`, `ManagerAttendances`, `ShiftSwapRequests`, `LeaveRequests` |
| **Zone F** | Content, Notifications & Config (3) | `BlogPosts`, `Notifications`, `PolicySettings` |

---

## 4. Canonical 49-Screen Registry (`pbs-fe/src/router.tsx`)

| SCR-ID | Screen Name | Route Path | Layout / Roles | Feature Module |
|---|---|---|---|---|
| `SCR-01` | Home Page | `/` | Public (All) | Public Discovery |
| `SCR-02` | Branches Directory | `/branches` | Public (All) | Public Discovery |
| `SCR-03` | Services Catalog | `/services` | Public (All) | Public Discovery |
| `SCR-04` | Retail Shop List | `/shop` | Public (All) | Public Discovery |
| `SCR-05` | Product Detail & Branch Stock | `/shop/:id` | Public (All) | Public Discovery |
| `SCR-06` | AI Hair Style Consultation | `/styles` | Public (All) | AI Consultation |
| `SCR-07` | Public Blog List | `/blog` | Public (All) | Public Blog |
| `SCR-08` | Public Blog Detail | `/blog/:slug` | Public (All) | Public Blog |
| `SCR-09` | Login | `/login` | Public (All) | Authentication |
| `SCR-10` | Customer Register | `/register` | Public (Guest) | Authentication |
| `SCR-11` | Reset Password | `/reset-password` | Public (All) | Authentication |
| `SCR-12` | Online Booking Wizard | `/book` | Public (Guest, Customer, Staff) | Online Booking |
| `SCR-13` | Guest Booking Lookup | `/lookup` | Public (Guest) | Online Booking |
| `SCR-14` | Customer Profile & Allergy | `/account/profile` | Account (`CUSTOMER`) | Personal Account |
| `SCR-15` | My Bookings List | `/account/bookings` | Account (`CUSTOMER`) | Customer Self-Service |
| `SCR-16` | My Booking Detail (Cancel/Reschedule) | `/account/bookings/:id` | Account (`CUSTOMER`) | Customer Self-Service |
| `SCR-17` | Reception Live Board | `/console/reception` | Console (`STAFF`, `BM`, `ADMIN`) | Reception Dispatch |
| `SCR-18` | Shift Notes | `/console/handover` | Console (`STAFF`, `BM`) | Reception Dispatch |
| `SCR-19` | Console Bookings List | `/console/bookings` | Console (`STAFF`, `BM`) | Reception Dispatch |
| `SCR-20` | Console Booking Detail | `/console/bookings/:id` | Console (`BARBER`, `STAFF`, `BM`, `ADMIN`) | Reception & Barber |
| `SCR-21` | Customers Directory & History | `/console/customers` | Console (`STAFF`, `BM`) | Reception Dispatch |
| `SCR-22` | Barber Today Queue | `/console/barber/today` | Console (`BARBER`) | Barber Workspace |
| `SCR-23` | Barber Schedule Calendar | `/console/barber/calendar` | Console (`BARBER`) | Barber Workspace |
| `SCR-24` | Barber Commissions | `/console/barber/commissions` | Console (`BARBER`) | Barber Workspace |
| `SCR-25` | Barber Leaderboard | `/console/leaderboard` | Console (`BARBER`, `BM`, `ADMIN`) | Barber & Reports |
| `SCR-26` | Retail POS Checkout | `/console/pos` | Console (`STAFF`, `BM`) | POS & Payments |
| `SCR-27` | Retail Orders History | `/console/orders` | Console (`STAFF`, `BM`, `ADMIN`) | POS & Payments |
| `SCR-28` | Payments & VietQR Reconciliation | `/console/payments` | Console (`STAFF`, `BM`, `ADMIN`) | POS & Payments |
| `SCR-29` | Branch Inventory & Ledger | `/console/inventory` | Console (`STAFF`, `BM`, `ADMIN`) | Inventory |
| `SCR-30` | My Shifts & Shift Swap | `/console/my-shifts` | Console (`BARBER`, `STAFF`) | HR & Rosters |
| `SCR-31` | Weekly Roster Management | `/console/rosters` | Console (`BM`, `ADMIN`) | HR & Rosters |
| `SCR-32` | Daily Shift & Manager Attendance | `/console/attendance` | Console (`BM`, `ADMIN`) | HR & Attendance |
| `SCR-33` | My Leave Requests | `/console/my-leaves` | Console (`BARBER`, `STAFF`) | HR & Leaves |
| `SCR-34` | Leave Request Approval | `/console/leaves` | Console (`BM`, `ADMIN`) | HR & Leaves |
| `SCR-35` | Blog Editor & My Posts | `/console/blog/write` | Console (`BARBER`, `STAFF`, `ADMIN`) | Blog Console |
| `SCR-36` | Blog Approval Queue | `/console/blog/approval` | Console (`ADMIN`) | Blog Console |
| `SCR-37` | Notifications Center | `/console/notifications` | Console (All internal) | Notifications |
| `SCR-38` | Console Profile | `/console/profile` | Console (All internal) | Personal Account |
| `SCR-39` | Management Dashboard | `/console/dashboard` | Console (`BM`, `ADMIN`) | Reports & Analytics |
| `SCR-40` | Cashflow Report (`PaidAt`) | `/console/reports/cashflow` | Console (`BM`, `ADMIN`) | Reports & Analytics |
| `SCR-41` | Revenue & COGS Report (`CompletedAt`) | `/console/reports/revenue` | Console (`BM`, `ADMIN`) | Reports & Analytics |
| `SCR-42` | Barber Productivity Report (`StartAt`) | `/console/reports/productivity` | Console (`BM`, `ADMIN`) | Reports & Analytics |
| `SCR-43` | Admin System Policies (21 Keys) | `/console/admin/policies` | Console (`ADMIN`) | Chain Administration |
| `SCR-44` | Admin Branches & Closures | `/console/admin/branches` | Console (`ADMIN`) | Chain Administration |
| `SCR-45` | Admin Categories | `/console/admin/categories` | Console (`ADMIN`) | Chain Administration |
| `SCR-46` | Admin Services Catalog | `/console/admin/catalog` | Console (`ADMIN`) | Chain Administration |
| `SCR-47` | Admin Products Catalog | `/console/admin/products` | Console (`ADMIN`) | Chain Administration |
| `SCR-48` | Admin Team & Barber Skills | `/console/admin/team` | Console (`ADMIN`) | Chain Administration |
| `SCR-49` | Admin Shifts, Cancel Reasons & Violations* | `/console/admin/shifts`, `/console/admin/cancel-reasons`, `/console/admin/violations` | Console (`ADMIN`) | Chain Administration |

*(Note: During Step 5 & Step 8, `/console/admin/shifts`, `/console/admin/cancel-reasons`, and `/console/admin/violations` will be expanded as `SCR-49`, `SCR-50`, `SCR-51` for a clean 1:1 route-to-screen count of **51 screens**.)*

---

## 5. Master Traceability Matrix (`UC-01` – `UC-50`)

| UC-ID | Use Case Name | Primary Actors | Screens | API_ID / Hub | Main Business Flow |
|---|---|---|---|---|---|
| `UC-01` | Browse Public Catalog (Branches, Services, Shop, Blog) | Guest, Customer | `SCR-01..05`, `SCR-07..08` | `CAT-01..06` | — |
| `UC-02` | Scan Face for Offline AI Hair Style Suggestion | Guest, Customer | `SCR-06` | Client-only (MediaPipe) | — |
| `UC-03` | Register Customer Account (with OTP & Phone Merge) | Guest | `SCR-10` | `AUTH-01`, `AUTH-02` | — |
| `UC-04` | Sign In, Refresh Token & Sign Out | Customer, Barber, Staff, BM, Admin | `SCR-09` | `AUTH-03`, `AUTH-04` | — |
| `UC-05` | Reset Password via OTP | Guest, Customer, Internal | `SCR-11` | `AUTH-01`, `AUTH-05` | — |
| `UC-06` | View & Update Personal Profile, Password & Allergy Profile | Customer, Internal | `SCR-14`, `SCR-38` | `AUTH-06`, `AUTH-07` | — |
| `UC-07` | Query Available Booking Time Slots (20m Grid) | Guest, Customer, Staff | `SCR-12`, `SCR-16` | `BOOK-01` | `BF-01`, `BF-02` |
| `UC-08` | Book Online Appointment (1–3 Seats, Lounge Pre-Order, Chemical Ack) | Guest, Customer | `SCR-12` | `BOOK-02`, `HUB-01` | `BF-01` |
| `UC-09` | Create Phone Booking on Behalf of Caller | Staff | `SCR-12` | `BOOK-02`, `HUB-01` | `BF-01`, `BF-03` |
| `UC-10` | Look Up Guest Booking by Phone & Code | Guest | `SCR-13` | `BOOK-04` | `BF-02` |
| `UC-11` | View Personal / Active Guest Bookings & Re-Book | Guest, Customer | `SCR-12`, `SCR-15`, `SCR-16` | `BOOK-03` | `BF-02` |
| `UC-12` | Self-Cancel Booking (and Auto-Cancel Lounge Pre-Order) | Guest, Customer | `SCR-13`, `SCR-16` | `BOOK-05`, `HUB-01` | `BF-02` |
| `UC-13` | Self-Reschedule Booking (>= 120m, Max 2 Times) | Customer | `SCR-16` | `BOOK-01`, `BOOK-05`, `HUB-01` | `BF-02` |
| `UC-14` | Monitor Realtime Reception Board & Pending Conflicts | Staff, BM, Admin | `SCR-17` | `REC-01`, `HUB-01` | `BF-03` |
| `UC-15` | Search Bookings & Customer History at Counter | Staff, BM, Admin | `SCR-19`, `SCR-20`, `SCR-21` | `REC-02`, `REC-03`, `REC-06` | `BF-03` |
| `UC-16` | Approve or Reject Pending Booking | Staff, Admin | `SCR-17`, `SCR-20` | `REC-05`, `HUB-01` | `BF-03` |
| `UC-17` | Create Walk-In Booking at Counter | Staff | `SCR-17` | `REC-04`, `HUB-01` | `BF-03` |
| `UC-18` | Check-In, Assign Barber, Start Service & Early Pull-Up | Staff | `SCR-17`, `SCR-20` | `REC-05`, `HUB-01` | `BF-03` |
| `UC-19` | Update In-Chair Services & Lounge Pre-Order Items/Served Status | Staff | `SCR-17`, `SCR-20` | `REC-05`, `HUB-01` | `BF-03` |
| `UC-20` | Reschedule, Mark No-Show or Cancel Booking by Shop | Staff, Admin | `SCR-17`, `SCR-20` | `REC-05`, `HUB-01` | `BF-03`, `BF-10` |
| `UC-21` | Pause/Resume Branch Walk-In Intake | BM, Admin | `SCR-17` | `REC-07`, `HUB-01` | `BF-03` |
| `UC-22` | Record & Acknowledge Shift Note | Staff, BM | `SCR-18` | `REC-07`, `HUB-01` | `BF-03` |
| `UC-23` | View Barber Today Queue, Calendar & Technical History | Barber | `SCR-22`, `SCR-23`, `SCR-20` | `REC-01`, `REC-03` | `BF-03` |
| `UC-24` | Write/Edit Private Technical `BarberNote` (<= 24h Post-Completion) | Barber | `SCR-20`, `SCR-22` | `REC-05` | `BF-03` |
| `UC-25` | Collect Booking Payment (Cash / PayOS + Merged Lounge Pre-Order) | Staff, BM | `SCR-17`, `SCR-20`, `SCR-28` | `PAY-01`, `PAY-02`, `PAY-03` | `BF-04` |
| `UC-26` | Process Retail POS Checkout (Cash / PayOS 15m Cart Cache) | Staff, BM | `SCR-26`, `SCR-27`, `SCR-28` | `PAY-01`, `PAY-02`, `PAY-04` | `BF-04` |
| `UC-27` | View Payment Transactions & Retail Orders | Staff, BM, Admin | `SCR-27`, `SCR-28` | `PAY-03`, `PAY-04` | `BF-04` |
| `UC-28` | View Branch Inventory Stock & Low-Stock Alerts | Staff, BM, Admin | `SCR-29` | `INV-01` | `BF-05` |
| `UC-29` | Record Stock-In, Adjustment & Manual Inter-Branch Transfer | BM, Admin | `SCR-29` | `INV-02`, `INV-03` | `BF-05` |
| `UC-30` | Create Weekly Roster & Define Shift Requirements | BM, Admin | `SCR-31` | `HR-01`, `HR-02` | `BF-06` |
| `UC-31` | Register Weekly Shift Availability | Barber, Staff | `SCR-30` | `HR-01`, `HR-03` | `BF-06` |
| `UC-32` | Publish Official Weekly Work Schedules | BM, Admin | `SCR-31` | `HR-03` | `BF-06` |
| `UC-33` | Record Staff Shift Attendance & BM Self-Attendance | BM (Admin view-only) | `SCR-32` | `HR-01`, `HR-09`, `HR-10`, `HR-11` | `BF-07` |
| `UC-34` | Request, Respond to & Approve Peer Shift Swaps | Barber, Staff, BM, Admin | `SCR-30`, `SCR-31` | `HR-01`, `HR-07`, `HR-08` | `BF-08` |
| `UC-35` | Submit & Withdraw Leave Requests | Barber, Staff | `SCR-33` | `HR-04`, `HR-05`, `HR-06` | `BF-08` |
| `UC-36` | Review Leave Requests (with Capacity & Assigned Booking Check) | BM, Admin | `SCR-34` | `HR-04`, `HR-06` | `BF-08` |
| `UC-37` | Draft, Edit, Submit & Delete Own Blog Posts | Barber, Staff, Admin | `SCR-35` | `CNT-01..05` | `BF-09` |
| `UC-38` | Approve or Reject Submitted Blog Posts | Admin | `SCR-36` | `CNT-01`, `CNT-03`, `CNT-04` | `BF-09` |
| `UC-39` | View & Mark In-App Notifications as Read | Customer, Barber, Staff, BM, Admin | `SCR-37` | `CNT-06`, `CNT-07` | — |
| `UC-40` | View Barber Personal Commissions & Leaderboard | Barber | `SCR-24`, `SCR-25` | `RPT-02` | — |
| `UC-41` | View Branch / Chain Dashboard & 3 Time-Anchor Reports | BM, Admin | `SCR-25`, `SCR-39..42` | `RPT-01` | — |
| `UC-42` | Manage Branches & Branch Closures | Admin | `SCR-44` | `ADM-01..04` | `BF-10` |
| `UC-43` | Manage Categories, Services (20m Multiples) & Products Catalog | Admin | `SCR-45`, `SCR-46`, `SCR-47` | `ADM-05..10`, `CNT-05` | — |
| `UC-44` | Manage Shift Templates | Admin | `SCR-49` | `HR-01`, `ADM-11` | `BF-06` |
| `UC-45` | Manage Team Accounts, Branch Transfers & Barber Skills | Admin | `SCR-48` | `ADM-12`, `ADM-13` | — |
| `UC-46` | Manage Cancel Reasons | Admin | `SCR-50` | `CAT-01`, `ADM-14` | `BF-10` |
| `UC-47` | Configure 21 System Policy Settings | Admin | `SCR-43` | `ADM-15`, `ADM-16` | — |
| `UC-48` | Review Violations, Excuse Offenses & Manual Block/Unblock | Admin | `SCR-51` | `ADM-17`, `ADM-18` | `BF-10` |
| `UC-49` | Report Customer Violation for Admin Review | Staff, BM | `SCR-20`, `SCR-21` | `REC-08` | `BF-11` |
| `UC-50` | Review Staff Violation Reports | Admin | `SCR-51`, `SCR-37` | `ADM-19`, `ADM-20`, `CNT-06` | `BF-11` |

---

## 6. Background Jobs, External APIs & System Parameters Baseline

### 6.1 Background Jobs (`MinuteCronWorker` — 60s PeriodicTimer)
- `JOB-01`: **Auto-Unblock Expired Customer Lockouts** — clears `Customers.BlockedUntilAt` when `BlockedUntilAt <= now`.
- `JOB-02`: **Overdue Pending Confirmation Alert** — emits SignalR `PENDING_CONFIRM_OVERDUE` (30m dedup cache) when `PENDING_CONFIRMATION` exceeds `GUEST_CONFIRM_EXPIRE_MINUTES` (30m); **never auto-cancels**.
- `JOB-03`: **Grace Period Exceeded Alert** — emits SignalR `GRACE_PERIOD_EXCEEDED` (30m dedup cache) when today's `CONFIRMED` booking exceeds `NOSHOW_ALERT_MINUTES` (10m Guest) or `GRACE_PERIOD_CUSTOMER_MINUTES` (15m Customer); **never auto-cancels or auto-inserts violations**.

### 6.2 External APIs (`EXT-01` – `EXT-04`)
- `EXT-01`: **PayOS Create Payment Link** (`PBS → PayOS`, `POST /v2/payment-requests`, HMAC-SHA256 signature, 15s hard timeout outside DB Transaction).
- `EXT-02`: **PayOS Payment Webhook** (`PayOS → PBS`, `POST /api/v1/payments/webhooks/payos`, HMAC checksum verification, idempotent by `PayosOrderCode`).
- `EXT-03`: **Cloudflare Turnstile SiteVerify** (`PBS → Cloudflare`, `POST https://challenges.cloudflare.com/turnstile/v0/siteverify`, 15s timeout outside DB Transaction).
- `EXT-04`: **OTP Delivery Provider** (`PBS → Email/SMS Gateway`, triggered by `AUTH-01` with 60s cooldown & 5/day limit).

### 6.3 Policy Settings (21 Keys — exact match with `PolicyService.StandardKeys`)
`SLOT_BASE_UNIT_MINUTES` (20), `MIN_SLOT_GAP_MINUTES` (40), `MIN_BOOKING_LEAD_MINS` (30), `MAX_ADVANCE_BOOKING_DAYS` (14), `MAX_GROUP_SIZE` (3), `GUEST_CONFIRM_EXPIRE_MINUTES` (30), `REQUIRE_CONFIRM_FOR_CUSTOMERS` (false), `MAX_RESCHEDULES_PER_BOOKING` (2), `FREE_CANCEL_MINUTES` (120), `NOSHOW_ALERT_MINUTES` (10), `GRACE_PERIOD_CUSTOMER_MINUTES` (15), `VIOLATION_WINDOW_DAYS` (90), `BLOCK_VIOLATION_THRESHOLD` (2), `BLOCK_DURATION_DAYS` (30), `BARBER_COMMISSION_PERCENT` (10), `MAX_DISCOUNT_PERCENT` (30), `MAX_DISCOUNT_AMOUNT` (100000), `LOW_STOCK_THRESHOLD` (5), `BARBER_MONTHLY_KPI_BOOKINGS` (60), `MAX_COCKTAILS_PER_GUEST` (2), `MAX_LOUNGE_ITEMS_PER_BOOKING` (5).

### 6.4 Backend Error Codes Baseline (103 `BusinessException` Codes)
Captured verbatim from `pbs-be/Pbs.Api/Features/` for mapping into Section III.2 (`System Messages`) in Step 9:
- **Auth & Access (15):** `UNAUTHORIZED`, `FORBIDDEN`, `FORBIDDEN_BRANCH`, `BRANCH_ACCESS_DENIED`, `INVALID_CREDENTIALS`, `ACCOUNT_DISABLED`, `ACCOUNT_LOCKED`, `INVALID_REFRESH_TOKEN`, `INVALID_CURRENT_PASSWORD`, `INVALID_OTP`, `OTP_COOLDOWN`, `OTP_DAILY_LIMIT_EXCEEDED`, `EMAIL_ALREADY_REGISTERED`, `PHONE_ALREADY_REGISTERED`, `GUEST_COOKIE_REQUIRED`.
- **Booking & Slot (12):** `SLOT_UNAVAILABLE`, `BOOKING_TIME_OVERLAP`, `BOOKING_NOT_FOUND`, `BOOKING_CANNOT_BE_CANCELLED`, `RESCHEDULE_TOO_LATE`, `RESCHEDULE_LIMIT_EXCEEDED`, `CHEMICAL_ALERT_ACK_REQUIRED`, `LOUNGE_LIMIT_EXCEEDED`, `AGE_18_CONFIRMATION_REQUIRED`, `PRODUCT_NOT_PREORDERABLE`, `CAPTCHA_INVALID`, `RATE_LIMIT_EXCEEDED`.
- **Reception & Barber (16)::** `WALKIN_PAUSED`, `CHECKIN_TOO_EARLY`, `BARBER_REQUIRED_FOR_START`, `BARBER_NOT_FOUND`, `BARBER_SKILL_MISMATCH`, `BARBER_BUSY`, `BARBER_NOTE_LOCKED`, `INVALID_BOOKING_STATUS`, `CAPACITY_WARNING`, `RESCHEDULE_REASON_REQUIRED`, `CANCEL_REASON_REQUIRED`, `PREORDER_NOT_FOUND`, `NO_HANDOVER_TODAY`, `CHECKIN_WRONG_DATE`, `START_WRONG_DATE`, `NOSHOW_FUTURE_DATE`.
- **Payments, POS & Inventory (10)::** `PAYOS_AMOUNT_MISMATCH`, `DISCOUNT_REASON_REQUIRED` (legacy), `DISCOUNT_DISABLED`, `INSUFFICIENT_STOCK`, `ORDER_NOT_FOUND`, `PAYOS_NOT_CONFIGURED`, `PAYOS_ZERO_AMOUNT`, `PAYOS_ERROR`, `INVALID_WEBHOOK_SIGNATURE`, `EXTERNAL_SERVICE_TIMEOUT`, `DISCOUNT_LIMIT_EXCEEDED`.
- **HR, Rosters, Attendance & Leaves (13):** `ROSTER_EXISTS`, `ROSTER_LOCKED`, `REGISTRATION_DEADLINE_PASSED`, `ROSTER_UNDER_MIN_SHIFTS`, `SHIFT_NOT_FOUND`, `SHIFT_ATTENDED`, `LEAVE_DATE_OVERLAP`, `LEAVE_BARBER_HAS_ASSIGNED_BOOKINGS`, `LEAVE_CAPACITY_CONFLICT`, `SWAP_ROLE_MISMATCH`, `SWAP_SHIFT_OVERLAP`, `SWAP_LUNCH_BREAK_VIOLATION`, `SWAP_BARBER_HAS_ASSIGNED_BOOKINGS`, `SWAP_ALREADY_PENDING`.
- **Admin, Catalog, Content & Validation (36)::** `ADMIN_SELF_MODIFICATION_FORBIDDEN`, `BRANCH_NOT_FOUND`, `BRANCH_CLOSED`, `BRANCH_CODE_EXISTS`, `BRANCH_HAS_OPEN_BOOKINGS`, `INVALID_OPERATING_HOURS`, `CLOSURE_ALREADY_EXISTS`, `CLOSURE_ALREADY_STARTED`, `CLOSURE_HAS_OPEN_BOOKINGS`, `CLOSURE_NOT_FOUND`, `INVALID_CLOSURE_DATE`, `CATEGORY_NOT_FOUND`, `INVALID_CATEGORY_TYPE`, `SERVICE_NOT_FOUND`, `INVALID_SERVICE_DURATION`, `PRODUCT_NOT_FOUND`, `INVALID_SHIFT_TIME`, `CANCEL_REASON_CODE_EXISTS`, `CANCEL_REASON_NOT_FOUND`, `INVALID_POLICY_KEY`, `USER_NOT_FOUND`, `CUSTOMER_NOT_FOUND`, `BARBER_HAS_OPEN_BOOKINGS`, `BARBER_REMOVAL_EXCEEDS_CAPACITY`, `VIOLATION_NOT_FOUND`, `ALREADY_EXCUSED`, `POST_NOT_FOUND`, `REJECT_REASON_REQUIRED`, `FILE_TOO_LARGE`, `INVALID_IMAGE_FORMAT`, `INVALID_STATUS`, `NOT_FOUND`, `VALIDATION_ERROR`, `ADMIN_CREATION_FORBIDDEN`, `ADMIN_PROMOTION_FORBIDDEN`.
