# Step 5 — I.5 System Functionalities

---

## 5. System Functionalities

Phantom Barber Shop (PBS) is delivered as a single React + TypeScript Single Page Application (`pbs-fe`) organized under three navigation layouts (`PublicLayout`, `AccountLayout`, `ConsoleLayout`) backed by a unified ASP.NET Core Web API (`pbs-be`, 70 REST endpoints + 1 SignalR Hub).

---

### 5.1 Screen Inventory

#### a. Screen Flow

Because PBS serves both public clients and four internal staff roles across 51 routes, the screen navigation map is partitioned into three focused diagrams:

![Figure — Public & Customer Account Screen Flow](diagrams/out/SF-1.png)

![Figure — Reception, POS & Barber Operations Screen Flow](diagrams/out/SF-2.png)

![Figure — HR, Blog, Analytics & Chain Administration Screen Flow](diagrams/out/SF-3.png)

---

#### b. Screen List

| # | Screen Name | Route | Feature | Description | Owner |
|---|---|---|---|---|---|
| `SCR-01` | Home Page | `/` | Public Discovery | Landing storefront showcasing hero CTA to `/book`, featured branches, top services, retail highlights, and AI style banner. | MinhNT |
| `SCR-02` | Branches Directory | `/branches` | Public Discovery | Displays all active branches with address, phone, operating hours, upcoming 14-day closures, and direct branch booking link. | MinhNT |
| `SCR-03` | Services Catalog | `/services` | Public Discovery | Lists active grooming services grouped by category with duration (20m multiples), price, chemical badge, and quick-book button. | MinhNT |
| `SCR-04` | Retail Shop List | `/shop` | Public Discovery | Paginated retail & lounge product storefront supporting search, category filter, branch filter, and sorting (bestseller/price). | ThanhDT |
| `SCR-05` | Product Detail & Branch Stock | `/shop/:id` | Public Discovery | Displays full product details, price, 18+ / pre-order badges, and real-time stock quantities across all active branches. | ThanhDT |
| `SCR-06` | AI Hair Style Consultation | `/styles` | AI Consultation | Client-side MediaPipe FaceLandmarker webcam/photo scan classifying face shape and recommending haircut services linking to `/book`. | MinhNT |
| `SCR-07` | Public Blog List | `/blog` | Public Blog | Paginated list of `PUBLISHED` grooming articles with thumbnails, summaries, and publish dates. | ManhNT |
| `SCR-08` | Public Blog Detail | `/blog/:slug` | Public Blog | Renders full content of a `PUBLISHED` blog article addressed by unique URL slug. | ManhNT |
| `SCR-09` | Login | `/login` | Authentication | Authenticates registered users by mobile phone or email and password, redirecting by role (Customer → `/`, Staff → `/console/reception`, Barber → `/console/barber/today`, BM/Admin → `/console/dashboard`). | ManhNT |
| `SCR-10` | Customer Register | `/register` | Authentication | Registers a new `CUSTOMER` account with Turnstile-protected OTP verification and automatic Guest phone-history merge. | ManhNT |
| `SCR-11` | Reset Password | `/reset-password` | Authentication | Allows users to reset forgotten passwords via OTP and automatically revokes all active refresh tokens. | ManhNT |
| `SCR-12` | Online Booking Wizard | `/book` | Online Booking | 5-step booking wizard (Branch & Seats → Barber, Date & 20m Slot → Services [unlimited duration] → Optional Lounge Pre-Order → Contact, Allergy Ack & Confirm); also serves Staff phone bookings (`PHONE`). | MinhNT |
| `SCR-13` | Guest Booking Lookup | `/lookup` | Online Booking | Allows Guests to retrieve active/past bookings via phone + booking/group code + Turnstile, refresh HttpOnly cookie, and self-cancel. | MinhNT |
| `SCR-14` | Customer Profile & Allergy | `/account/profile` | Personal Account | Displays Customer trust/violation summary and lets Customers update full name, avatar, password, `AllergyTags`, and `AllergyNote`. | MinhNT |
| `SCR-15` | My Bookings List | `/account/bookings` | Customer Self-Service | Paginated list of Customer's open and historical bookings with status badges and one-click Re-book links. | MinhNT |
| `SCR-16` | My Booking Detail | `/account/bookings/:id` | Customer Self-Service | Shows booking services, Lounge Pre-order, and provides self-cancellation and self-rescheduling (≥ 120m, max 2 times) while hiding `BarberNote`. | MinhNT |
| `SCR-17` | Reception Live Board | `/console/reception` | Reception Dispatch | SignalR-synced front-desk board with 4 status tabs, Traffic Light badges, pending conflict resolver, Walk-in modal, Early Pull-Up suggestions, Lounge prep queue, and Walk-in pause toggle. | NamDN |
| `SCR-18` | Shift Notes | `/console/handover` | Reception Dispatch | Allows Staff/BM to record today's shift note ("Ghi chú ca") and lets incoming colleagues (non-author) acknowledge receipt. | NamDN |
| `SCR-19` | Console Bookings List | `/console/bookings` | Reception Dispatch | Filterable, paginated branch bookings directory (by date range, status, phone, barber, and unclosed-booking flag) for Staff/BM. | NamDN |
| `SCR-20` | Console Booking Detail | `/console/bookings/:id` | Reception & Barber | Internal booking workspace showing full actions, chemical allergy alert, Lounge Pre-order management, chain-wide historical `BarberNote` (3–5 entries), and Barber's 24h note editor. | NamDN Staff/BM can also "Báo cáo vi phạm" (`REC-08`). |
| `SCR-21` | Customers Directory | `/console/customers` | Reception Dispatch | Counter customer lookup by name/phone showing regular-customer badge, violation count, allergy profile, and visit history. | NamDN Staff/BM "Báo cáo" button reports a customer to Admin (`REC-08`). |
| `SCR-22` | Barber Today Queue | `/console/barber/today` | Barber Workspace | Barber's live daily appointment queue with chemical allergy alerts, quick link to booking detail, and inline `BarberNote` editing. | NamDN |
| `SCR-23` | Barber Schedule Calendar | `/console/barber/calendar` | Barber Workspace | Date-range view of Barber's upcoming and past assigned bookings. | NamDN |
| `SCR-24` | Barber Commissions | `/console/barber/commissions` | Barber Workspace | Displays Barber's personal commission summary and itemized list of `COMPLETED` bookings with snapshotted 10% commission amounts. | NamDN |
| `SCR-25` | Barber Leaderboard | `/console/leaderboard` | Barber & Reports | Weekly/monthly stylist ranking by completed bookings and KPI attainment %; hides other barbers' commission totals from `BARBER` role. | NamDN |
| `SCR-26` | Retail POS Checkout | `/console/pos` | POS & Payments | Counter retail & lounge product cart supporting branch stock validation, tiered discounts, Cash checkout, and PayOS VietQR (15m cached cart). | ThanhDT |
| `SCR-27` | Retail Orders History | `/console/orders` | POS & Payments | Paginated list and itemized detail view of counter POS and Lounge Pre-order `Orders` with discount and payment metadata. | ThanhDT |
| `SCR-28` | Payments & VietQR | `/console/payments` | POS & Payments | Paginated branch payment ledger (filter by date, method, purpose) with live PayOS order-code status lookup. | ThanhDT |
| `SCR-29` | Branch Inventory & Ledger | `/console/inventory` | Inventory | Displays branch product stock with low-stock badges (`Staff` read-only; `BM`/`Admin` manage `STOCK_IN`, adjustments, manual inter-branch transfers, and ledger audit). | ThanhDT |
| `SCR-30` | My Shifts & Shift Swap | `/console/my-shifts` | HR & Rosters | Lets Barber/Staff register shift availability on `OPEN` rosters, view published personal `WorkSchedules`, and propose/respond to peer shift swaps. | BinhDG |
| `SCR-31` | Weekly Roster Management | `/console/rosters` | HR & Rosters | Lets BM/Admin open weekly rosters, set `RosterRequirements`, assign/publish `WorkSchedules`, and approve/reject `PENDING_MANAGER` shift swaps. | BinhDG |
| `SCR-32` | Daily Shift & Manager Attendance | `/console/attendance` | HR & Attendance | Lets BM toggle today's attendance on branch staff shifts and self-check in via `ManagerAttendances`; `Admin` views chain-wide attendance read-only. | BinhDG |
| `SCR-33` | My Leave Requests | `/console/my-leaves` | HR & Leaves | Lets Barber/Staff submit non-overlapping leave applications, view review outcomes, and withdraw `PENDING` requests. | BinhDG |
| `SCR-34` | Leave Request Approval | `/console/leaves` | HR & Leaves | Lets BM/Admin review branch/chain leave requests with automated assigned-booking and shift-capacity conflict checks. | BinhDG |
| `SCR-35` | Blog Editor & My Posts | `/console/blog/write` | Blog Console | Rich article editor with image upload (≤ 5 MB) for Barber/Staff/Admin to draft, submit for approval, revise rejected posts, or delete unpublished posts. | ManhNT |
| `SCR-36` | Blog Approval Queue | `/console/blog/approval` | Blog Console | Admin moderation queue to publish (`PUBLISHED`) or reject (`REJECTED` with mandatory reason) submitted articles. | ManhNT |
| `SCR-37` | Notifications Center | `/console/notifications` | Notifications | Displays authenticated user's in-app notifications with unread badge count and single/mark-all-read controls. | MinhNT Opened from the top **Notifications** menu item, whose yellow unread badge is hidden when the count is 0. |
| `SCR-38` | Console Profile | `/console/profile` | Personal Account | Lets internal staff view role/branch info and update full name, avatar, or password. | MinhNT |
| `SCR-39` | Management Dashboard | `/console/dashboard` | Reports & Analytics | Executive KPI overview (today/week/month bookings, revenue, cashflow, alerts) scoped to branch (`BM`) or chain (`ADMIN`). | ManhNT |
| `SCR-40` | Cashflow Report | `/console/reports/cashflow` | Reports & Analytics | Cash vs. PayOS reconciliation report strictly anchored to `Payments.PaidAt` and `BranchId` (max 365-day window). | ManhNT |
| `SCR-41` | Revenue & COGS Report | `/console/reports/revenue` | Reports & Analytics | Service revenue, retail revenue, COGS, gross profit, commission, and voucher audit anchored to `Bookings.CompletedAt` and `Orders.CreatedAt`. | ManhNT |
| `SCR-42` | Barber Productivity Report | `/console/reports/productivity` | Reports & Analytics | Per-barber booking volume, completion rate, snapshotted commission, and repeat-client `retentionRate` anchored to `Bookings.StartAt`. | ManhNT |
| `SCR-43` | Admin System Policies | `/console/admin/policies` | Chain Administration | Displays and edits the 21 whitelisted `PolicySettings` keys with instant cache eviction. | ManhNT |
| `SCR-44` | Admin Branches & Closures | `/console/admin/branches` | Chain Administration | Manages branch master records (operating hours, activation with open-booking guard) and branch/chain `BranchClosures`. | ManhNT |
| `SCR-45` | Admin Categories | `/console/admin/categories` | Chain Administration | Creates, edits, reorders, and hides `SERVICE` and `PRODUCT` categories. | ThanhDT |
| `SCR-46` | Admin Services Catalog | `/console/admin/catalog` | Chain Administration | Creates, edits, and deactivates services enforcing 20-minute duration multiples and `HasChemical` safety flag. | ThanhDT |
| `SCR-47` | Admin Products Catalog | `/console/admin/products` | Chain Administration | Manages retail/lounge products (`Sku`, `UnitPrice`, `CostPrice`, `RequiresAge18`, `IsPreorderable`), auto-seeding zero-stock branch inventory rows. | ThanhDT |
| `SCR-48` | Admin Team & Barber Skills | `/console/admin/team` | Chain Administration | Manages internal accounts (`BARBER`, `STAFF`, `BM`, `ADMIN`), branch transfers, `TierLevel`, `BarberServices` matrix, and Single-Admin self-protection. | BinhDG |
| `SCR-49` | Admin Shifts | `/console/admin/shifts` | Chain Administration | Manages reusable chain-wide shift templates (`StartTime < EndTime`, `IsActive`). | BinhDG |
| `SCR-50` | Admin Cancel Reasons | `/console/admin/cancel-reasons` | Chain Administration | Manages standardized cancellation reason codes, `ApplicableTo` scope, and `HasViolation` flags. | ManhNT |
| `SCR-51` | Admin Violations & Blocks | `/console/admin/violations` | Chain Administration | Audits chain-wide 90-day customer violations, excuses offenses with auto-unblock recalculation, and applies/clears manual `BlockedUntilAt` locks. | ManhNT A second tab "Staff reports" lists customer reports with a pending count and Approve/Reject (`ADM-19`, `ADM-20`). |
---

### 5.2 External API Inventory

| # | API Name | Calling Path | Description |
|---|---|---|---|
| `EXT-01` | PayOS Create Payment Link | `PBS → PayOS` | Outbound REST call (`POST /v2/payment-requests`, HMAC-SHA256 signed, 15s hard timeout outside DB transaction) generating a VietQR checkout link for `BOOKING` (merged with Lounge Pre-order if present) or `POS` payments. |
| `EXT-02` | PayOS Payment Webhook | `PayOS → PBS` | Inbound signed webhook (`POST /api/v1/payments/webhooks/payos`) notifying PBS of confirmed VietQR settlement; verified by HMAC checksum and processed idempotently by `PayosOrderCode`. |
| `EXT-03` | Cloudflare Turnstile SiteVerify | `PBS → Cloudflare` | Outbound verification call (`POST https://challenges.cloudflare.com/turnstile/v0/siteverify`, 15s timeout outside DB transaction) validating anti-bot CAPTCHA tokens on Guest booking (`BOOK-02`), Guest lookup (`BOOK-04`), and OTP requests (`AUTH-01`). |
| `EXT-04` | OTP Delivery Service | `PBS → Email/SMS Provider` | Outbound notification channel delivering 6-digit OTP codes (`OTP_REGISTER`, `OTP_RESET`) triggered by `AUTH-01` under 60-second cooldown and 5/day rate limits. |

*(Technical Clarification: The AI Hair Style Consultation on `SCR-06` (`/styles`) executes 100% locally inside the user's browser via WebAssembly MediaPipe FaceLandmarker assets served from `/mediapipe/`; it makes zero calls to external AI APIs. Real-time counter updates use the internal ASP.NET Core SignalR Hub `HUB-01` at `/hubs/reception`.)*

---

### 5.3 Background Job Inventory

All scheduled background tasks execute inside a single ASP.NET Core hosted service (`MinuteCronWorker`) driven by a 60-second `PeriodicTimer`.

| # | Job Name | Group | Description |
|---|---|---|---|
| `JOB-01` | Auto-Unblock Expired Customer Lockouts | Scheduled (Every 60s) | Scans `Customers` where `BlockedUntilAt <= now`, resets `BlockedUntilAt = NULL`, and persists changes. |
| `JOB-02` | Overdue Pending Confirmation Alert | Scheduled (Every 60s) | Finds `PENDING_CONFIRMATION` bookings older than `GUEST_CONFIRM_EXPIRE_MINUTES` (default 30m) and pushes a deduplicated (30m cache TTL) SignalR `PENDING_CONFIRM_OVERDUE` alert to `branch:{BranchId}`; never auto-cancels bookings. |
| `JOB-03` | Grace Period Exceeded Alert | Scheduled (Every 60s) | Finds today's `CONFIRMED` bookings past grace period (`NOSHOW_ALERT_MINUTES = 10m` for Guest/Phone/Walk-in, `GRACE_PERIOD_CUSTOMER_MINUTES = 15m` for Customer) and pushes a deduplicated (30m cache TTL) SignalR `GRACE_PERIOD_EXCEEDED` alert to `branch:{BranchId}`; never auto-cancels or auto-inserts violations. |
