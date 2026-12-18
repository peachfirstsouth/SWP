# Step 4 — I.4 User Requirements

---

## 4. User Requirements

### 4.1 Actors

| # | Actor | Type | Description |
|---|---|---|---|
| 1 | **Guest** | Human | Unauthenticated public visitor who browses branches, services, products, published blog posts, uses the offline AI Hair Style Consultation (`/styles`), books 1–3 seats online (entering `PENDING_CONFIRMATION`), and views/cancels bookings via HttpOnly `pbs_guest_token` cookie or `/lookup`. |
| 2 | **Customer** | Human | Authenticated client (`Role = CUSTOMER`) with persistent booking history, saved allergy profile, fast-track online booking (direct `CONFIRMED` for regular customers with zero active violations), self-reschedule (≥ 120m, max 2 times), self-cancellation, and one-click re-booking. |
| 3 | **Barber** | Human | Branch-scoped stylist (`Role = BARBER`, bound to `BranchId`) with tier (`JUNIOR`/`SENIOR`/`MASTER`) and skill matrix (`BarberServices`). Manages personal daily queue, schedule calendar, private technical `BarberNote` (24h edit window), personal commissions, leaderboard (own commission only), shift registration/swaps, leave requests, and blog drafts. |
| 4 | **Staff (Receptionist)** | Human | Branch-scoped front-desk operator (`Role = STAFF`, bound to `BranchId`). Operates the real-time Reception Board, approves/rejects pending bookings, creates `PHONE` and `WALK_IN` bookings, handles check-in/barber assignment/service & pre-order updates, processes Cash/PayOS booking & retail POS checkout (within Staff discount cap), records shift notes, views branch inventory, manages own shifts/leaves, and drafts blog posts. |
| 5 | **Branch Manager (BM)** | Human | Branch-scoped manager (`Role = BRANCH_MANAGER`, bound to `BranchId`). Oversees weekly roster creation and publishing, daily Staff shift attendance & BM self-attendance, shift-swap and leave approvals, walk-in intake pause toggle, branch inventory ledger & inter-branch transfers, shift notes, and branch-level dashboard/reports. |
| 6 | **Admin** | Human | Single chain-wide administrator (`Role = ADMIN`, `BranchId = NULL`). Manages branches, holiday closures, categories, services, products, shift templates, cancel reasons, team accounts & barber skills, 21 system policy settings, blog moderation, staff customer-report review, customer violation excuses/manual blocks, and chain-wide reports. Restricted from self-deactivating/changing own role and from writing daily attendance. |
| 7 | **PayOS Payment Gateway** | External System | External VietQR payment provider receiving payment-link creation requests (`EXT-01`) and pushing HMAC-signed payment confirmation webhooks (`EXT-02`). |
| 8 | **Cloudflare Turnstile** | External System | External anti-bot CAPTCHA verification service (`EXT-03`) validating public OTP, Guest booking, and Guest lookup requests. |
| 9 | **OTP Delivery Gateway** | External System | External SMS/Email delivery service (`EXT-04`) transmitting 6-digit registration and password-reset OTP codes. |
| 10 | **System Scheduler (`MinuteCronWorker`)** | System Timer | Internal 60-second background job runner executing `JOB-01` (expired block auto-unlock), `JOB-02` (overdue pending-confirmation alert), and `JOB-03` (grace-period exceeded alert). |

---

### 4.2 Use Cases (UC)

| ID | Use Case | Feature | Use Case Description |
|---|---|---|---|
| `UC-01` | Browse Public Catalog | Public Discovery | Guest or Customer views active branches (with upcoming 14-day closures), services (with duration, price, chemical indicator), retail products (with per-branch stock), and published blog articles (`CAT-01..06`). |
| `UC-02` | Scan Face for Offline AI Hair Style Suggestion | AI Consultation | Guest or Customer runs 100% client-side MediaPipe FaceLandmarker on `/styles` to analyze face shape, receive recommended haircut services, and jump directly to `/book?serviceId=...` without uploading face photos. |
| `UC-03` | Register Customer Account | Authentication | Guest requests a registration OTP (`AUTH-01`, Turnstile-protected), submits phone/password/full name (`AUTH-02`), and automatically merges any prior Guest/Walk-in `Customers` record sharing the same phone number. |
| `UC-04` | Sign In, Refresh Token & Sign Out | Authentication | Registered user authenticates with phone/email and password (`AUTH-03`, 5-attempt / 5-minute lockout), rotates JWT refresh tokens atomically, or revokes refresh token on logout (`AUTH-04`). |
| `UC-05` | Reset Password via OTP | Authentication | User requests a password-reset OTP (`AUTH-01`), sets a new password (`AUTH-05`), and revokes all active refresh tokens across devices. |
| `UC-06` | View & Update Personal Profile | Personal Account | Authenticated user views (`AUTH-06`) and updates (`AUTH-07`) full name, avatar, password, and (for Customers) chemical `AllergyTags` and `AllergyNote`. |
| `UC-07` | Query Available Booking Slots | Online Booking | Guest, Customer, or Staff queries bookable 20-minute slots (`BOOK-01`) for 1–3 seats on a branch and date, applying 40m stride for named barbers and opening all free in-shift 20m slots for unassigned seats without capping service duration. |
| `UC-08` | Book Online Appointment | Online Booking | Guest or Customer creates 1–3 seat bookings (`BOOK-02`) with optional Lounge Pre-order (18+ confirmation) and Chemical Safety Ack, locking one 20m base slot per seat and triggering SignalR updates (`HUB-01`). A customer blocked by Admin (also as Guest with the same phone) is refused with `CUSTOMER_BLOCKED`; Staff phone booking is not affected. |
| `UC-09` | Create Phone Booking on Behalf of Caller | Online Booking | Staff books on `/book` for a phone caller (`BOOK-02`), locked to Staff's branch, bypassing Guest CAPTCHA/rate limits and entering `CONFIRMED` directly (`BookingSource = PHONE`). |
| `UC-10` | Look Up Guest Booking | Online Booking | Guest searches bookings on `/lookup` using mobile phone and `BookingCode`/`GroupCode` (`BOOK-04`, Turnstile-protected) and receives/refreshes HttpOnly cookie `pbs_guest_token` (excluding `BarberNote`). |
| `UC-11` | View Personal / Guest Bookings & Re-Book | Customer Self-Service | Guest (via cookie) or Customer (via JWT) views active and historical bookings (`BOOK-03`, excluding `BarberNote`) and initiates one-click re-booking on `/book?rebook={id}`. |
| `UC-12` | Self-Cancel Booking | Customer Self-Service | Guest or Customer picks a reason from the active `CancelReasons` and cancels a `PENDING_CONFIRMATION` or `CONFIRMED` booking (`BOOK-05`), auto-canceling any attached Lounge Pre-order without touching inventory and logging a `LATE_CANCEL` flag if `CONFIRMED` < 120m before `StartAt`. |
| `UC-13` | Self-Reschedule Booking | Customer Self-Service | Customer reschedules an open booking on the same branch (`BOOK-05`) ≥ 120m before `StartAt` (max 2 times), validating 1-slot availability and preserving any attached Lounge Pre-order. |
| `UC-14` | Monitor Realtime Reception Board | Reception Dispatch | Staff, BM, or Admin views live branch queues (`PENDING_CONFIRMATION`, `CHECKED_IN`, `IN_PROGRESS`, `CONFIRMED`), Traffic Light badges, `pendingConflicts[]`, `earlyPullUpSuggestions`, Lounge prep queue, and real-time SignalR alerts (`REC-01`, `HUB-01`). |
| `UC-15` | Search Bookings & Customer History | Reception Dispatch | Staff, BM, or Admin filters branch bookings (`REC-02`), views internal booking detail with last 3–5 chain-wide `BarberNote` records and allergy alerts (`REC-03`), or searches customer directory (`REC-06`). |
| `UC-16` | Approve or Reject Pending Booking | Reception Dispatch | Staff or Admin confirms (`CONFIRM`, verifying 1-slot barber conflict and optional reassignment) or rejects (`REJECT`, zero violation, auto-canceling Lounge Pre-order) a `PENDING_CONFIRMATION` booking (`REC-05`). |
| `UC-17` | Create Walk-In Booking | Reception Dispatch | Staff registers an unscheduled counter visitor (`REC-04`) directly into `CHECKED_IN` or `IN_PROGRESS` (blocked if branch `WalkInPausedDate == Today`). |
| `UC-18` | Check-In, Assign Barber & Start Service | Reception Dispatch | Staff checks in a `CONFIRMED` client (`CHECK_IN`), assigns or changes a qualified barber (`ASSIGN_BARBER`), and starts service (`START`, including Early Pull-Up) requiring `BarberId NOT NULL` (`REC-05`). |
| `UC-19` | Update In-Chair Services & Lounge Pre-Order | Reception Dispatch | Staff adds/edits services (`UPDATE_SERVICES`), reduces/removes out-of-stock pre-order items (`UPDATE_PREORDER`), or marks Lounge drinks served (`MARK_LOUNGE_SERVED`) during `CHECKED_IN`/`IN_PROGRESS` (`REC-05`). |
| `UC-20` | Reschedule, Mark No-Show or Cancel by Shop | Reception Dispatch | Staff or Admin reschedules with mandatory reason (`RESCHEDULE_BY_SHOP`), marks `NO_SHOW` (logging violation and surfacing walk-in candidates), or cancels with a `CancelReasonId` selected from the active shop cancel reasons (`CANCEL_BY_SHOP`) (`REC-05`); a reason flagged `HasViolation` records a violation, but PBS never blocks automatically. |
| `UC-21` | Pause / Resume Branch Walk-In Intake | Reception Dispatch | BM or Admin toggles `Branches.WalkInPausedDate` for today (`REC-07`, `PAUSE_WALKIN`) to halt or resume new Walk-in creation at the counter. |
| `UC-22` | Record & Acknowledge Shift Note | Reception Dispatch | Staff or BM saves today's shift note (`HandoverNote`, `SAVE_HANDOVER`; menu "Ghi chú ca"), and a different incoming Staff/BM acknowledges receipt (`ACK_HANDOVER`) (`REC-07`). |
| `UC-23` | View Barber Today Queue & Calendar | Barber Workspace | Barber views assigned daily appointments (`SCR-22`), date-range calendar (`SCR-23`), chemical allergy flags, and client's prior technical `BarberNote` history (`REC-01`, `REC-03`). |
| `UC-24` | Write / Edit Private Technical `BarberNote` | Barber Workspace | Assigned Barber records or edits technical styling notes (`<= 500` chars) during `IN_PROGRESS` or within 24 hours after `CompletedAt` (`REC-05`, `UPDATE_NOTE`). |
| `UC-25` | Collect Booking Payment (Cash / PayOS) | POS & Payments | Staff or BM settles an `IN_PROGRESS` booking (with tiered discount rules), freezing 10% commission snapshot and atomically settling any attached Lounge Pre-order + stock deduction (`PAY-01`, `PAY-02`). |
| `UC-26` | Process Retail POS Checkout (Cash / PayOS) | POS & Payments | Staff or BM sells counter retail/lounge products via Cash (atomic stock deduction + COGS snapshot) or PayOS VietQR (cart snapshot persisted in `PayosPendingOrders` + webhook settlement) (`PAY-01`, `PAY-02`). |
| `UC-27` | View Payment Transactions & Retail Orders | POS & Payments | Staff, BM, or Admin browses paginated branch payments (`PAY-03`, with PayOS order status lookup) and retail/lounge orders (`PAY-04`). |
| `UC-28` | View Branch Inventory & Low-Stock Alerts | Inventory | Staff, BM, or Admin views branch product stock quantities and low-stock indicators (`StockQuantity <= LOW_STOCK_THRESHOLD`) (`INV-01`). |
| `UC-29` | Record Stock-In, Adjustment & Inter-Branch Transfer | Inventory | BM or Admin audits stock ledger (`INV-02`) and records atomic `STOCK_IN`, `INTERNAL_USE`, `DAMAGED`, `ADJUSTMENT`, or manual two-row `TRANSFER_OUT`/`TRANSFER_IN` transactions (`INV-03`). |
| `UC-30` | Create Weekly Roster & Headcount Requirements | HR & Rosters | BM or Admin creates a Monday–Sunday `WeeklyRoster` (`HR-02`) with registration deadline, minimum shifts per staff, and per-shift `RosterRequirements`. |
| `UC-31` | Register Weekly Shift Availability | HR & Rosters | Barber or Staff submits/updates preferred shifts for an `OPEN` roster prior to `RegistrationDeadline` (`HR-03`, `REGISTER`). |
| `UC-32` | Publish Official Weekly Work Schedules | HR & Rosters | BM or Admin finalizes and publishes `WorkSchedules` (`HR-03`, `PUBLISH`), locking the roster and notifying staff. |
| `UC-33` | Record Staff Shift Attendance & BM Self-Attendance | HR & Attendance | BM toggles today's attendance on branch `WorkSchedules` (`HR-09`) and self-checks in via `ManagerAttendances` (`HR-11`); Admin views read-only (`HR-01`, `HR-10`). |
| `UC-34` | Request, Respond to & Approve Peer Shift Swaps | HR & Rosters | Barber/Staff proposes swapping two published, unattended same-role shifts (`HR-07`); peer accepts/rejects and BM/Admin approves/rejects after conflict checks (`HR-08`). |
| `UC-35` | Submit & Withdraw Leave Requests | HR & Leaves | Barber or Staff submits non-overlapping leave dates (`HR-05`) and may withdraw while `PENDING` (`HR-06`, `WITHDRAW`). |
| `UC-36` | Review Leave Requests with Capacity Check | HR & Leaves | BM or Admin approves or rejects employee leave (`HR-06`, `REVIEW`), blocked if barber has assigned open bookings or branch capacity falls below booked load. |
| `UC-37` | Draft, Edit, Submit & Delete Blog Posts | Blog Console | Barber, Staff, or Admin creates (`CNT-02`), uploads images (`CNT-05`), edits/resubmits (`CNT-03`), or deletes unpublished own posts (`CNT-04`). |
| `UC-38` | Approve or Reject Submitted Blog Posts | Blog Console | Admin publishes (`PUBLISHED`, evicting public blog cache) or rejects (`REJECTED` with mandatory reason) submitted blog posts (`CNT-03`, `REVIEW`). |
| `UC-39` | View & Mark Notifications Read | Notifications | Any authenticated user reads in-app notifications (`CNT-06`) and marks individual or all items as read (`CNT-07`). Console users open them from a dedicated top menu item with a yellow unread badge (hidden at 0). |
| `UC-40` | View Barber Commissions & Leaderboard | Reports & Analytics | Barber views personal completed-booking commissions and weekly/monthly leaderboard (`RPT-02`) with other barbers' commission amounts strictly hidden. |
| `UC-41` | View Management Dashboard & 3-Anchor Reports | Reports & Analytics | BM (own branch) or Admin (chain-wide) views KPI dashboard, Cashflow (`PaidAt`), Revenue/COGS (`CompletedAt`/`CreatedAt`), Productivity (`StartAt` + retention rate), and full Leaderboard (`RPT-01`). |
| `UC-42` | Manage Branches & Branch Closures | Chain Administration | Admin creates/updates/deactivates branches (`ADM-01`, `ADM-02`) and schedules/deletes branch or chain-wide holiday closures (`ADM-03`, `ADM-04`), blocking deactivation/closure if open bookings exist. |
| `UC-43` | Manage Categories, Services & Products Catalog | Chain Administration | Admin manages categories (`ADM-05`, `ADM-06`), 20m-multiple services with `HasChemical` (`ADM-07`, `ADM-08`), and retail/lounge products with `CostPrice`, `RequiresAge18`, `IsPreorderable` (`ADM-09`, `ADM-10`). |
| `UC-44` | Manage Shift Templates | Chain Administration | Admin creates, updates, or deactivates reusable chain-wide shift templates (`HR-01`, `ADM-11`). |
| `UC-45` | Manage Team Accounts & Barber Skills | Chain Administration | Admin creates/updates internal accounts, transfers branches, assigns `BarberServices` skills, or deactivates staff (`ADM-12`, `ADM-13`), enforcing Single-Admin self-protection and open-booking/capacity guards. |
| `UC-46` | Manage Cancel Reasons | Chain Administration | Admin maintains standardized cancellation reasons with `ApplicableTo` and `HasViolation` flags (`CAT-01`, `ADM-14`). |
| `UC-47` | Configure 21 System Policy Settings | Chain Administration | Admin views (`ADM-15`) and updates (`ADM-16`) the 21 whitelisted `PolicySettings` keys, immediately evicting policy and bootstrap caches. |
| `UC-48` | Review Violations, Excuse Offenses & Manual Block | Chain Administration | Admin views chain-wide violations (`ADM-17`), excuses offenses (`EXCUSE`, auto-unblocking if below threshold), or manually sets/clears `BlockedUntilAt` (`SET_BLOCK`) (`ADM-18`). The system never blocks automatically; an Admin block only stops self-service online booking (`CUSTOMER_BLOCKED`), while Staff phone bookings and walk-ins stay allowed. |
| `UC-49` | Report Customer Violation for Admin Review | Reception Dispatch | Staff or BM reports an abusive or fraudulent customer from Customers (`SCR-21`) or Booking Detail (`SCR-20`) with a reason (`ABUSIVE`, `FAKE_INFO`, `SPAM_BOOKING`, `OTHER`) and a 1–500 char description (`REC-08`); one open report per reporter per customer (`REPORT_ALREADY_PENDING`); every active Admin is notified. The report never blocks anyone by itself. |
| `UC-50` | Review Staff Violation Reports | Chain Administration | Admin lists pending/processed reports (`ADM-19`, tab "Staff reports" on `SCR-51`) and approves — adding a `STAFF_REPORT` violation and optionally blocking online booking for 1–365 days — or rejects with a mandatory note (`ADM-20`); the reporter is notified of the result. |

---

### 4.3 Use Case Diagrams

#### 4.3.1 UCs for Guest
![Figure — Use Case Diagram: Guest](diagrams/out/UC-Guest.png)

#### 4.3.2 UCs for Customer
![Figure — Use Case Diagram: Customer](diagrams/out/UC-Customer.png)

#### 4.3.3 UCs for Barber
![Figure — Use Case Diagram: Barber](diagrams/out/UC-Barber.png)

#### 4.3.4 UCs for Staff (Receptionist)
![Figure — Use Case Diagram: Staff (Receptionist)](diagrams/out/UC-Staff-1.png)

![Figure — Use Case Diagram: Staff (Receptionist)](diagrams/out/UC-Staff-2.png)

#### 4.3.5 UCs for Branch Manager (BM)
![Figure — Use Case Diagram: Branch Manager](diagrams/out/UC-BM-1.png)

![Figure — Use Case Diagram: Branch Manager](diagrams/out/UC-BM-2.png)

#### 4.3.6 UCs for Admin
![Figure — Use Case Diagram: Admin](diagrams/out/UC-Admin-1.png)

![Figure — Use Case Diagram: Admin](diagrams/out/UC-Admin-2.png)

---

### 4.4 Permission Matrix

*Legend: **Full** = unrestricted across chain · **Restricted** = scoped or conditional (see footnotes) · **No** = denied.*

| Entity / Module | Action | Admin | Branch Manager | Staff | Barber | Customer | Guest |
|---|---|---|---|---|---|---|---|
| **Branches & Closures** | View active public | Full | Full | Full | Full | Full | Full |
| **Branches & Closures** | Create / Update / Deactivate / Closures | Full | No | No | No | No | No |
| **Branch Ops (Walk-in Pause)** | Toggle `PAUSE_WALKIN` | Full | Restricted [1] | No | No | No | No |
| **Branch Ops (Shift Note)** | Save / Acknowledge shift note (`HandoverNote`) | No | Restricted [1][2] | Restricted [1][2] | No | No | No |
| **Catalog (Categories, Services, Products)** | View public | Full | Full | Full | Full | Full | Full |
| **Catalog (Categories, Services, Products)** | Create / Update / Deactivate | Full | No | No | No | No | No |
| **Users & Barber Skills** | View / Upsert team & skills | Restricted [3] | No | No | No | No | No |
| **Personal Profile & Allergy** | View / Update own profile | Restricted [4] | Restricted [4] | Restricted [4] | Restricted [4] | Restricted [4] | No |
| **Bookings (Online / Phone)** | Query slots & Create booking | No | No | Restricted [1][5] | No | Full | Restricted [6] |
| **Bookings (Self-Service)** | View own / Cancel | No | No | No | No | Restricted [4][7] | Restricted [6][7] |
| **Bookings (Self-Service)** | Reschedule own | No | No | No | No | Restricted [4][8] | No |
| **Bookings (Reception Board & List)** | View board / list / detail | Full | Restricted [1] | Restricted [1] | Restricted [9] | No | No |
| **Bookings (Reception)** | Create `WALK_IN` | No | No | Restricted [1] | No | No | No |
| **Bookings (Reception)** | Confirm / Reject / Reschedule / No-Show / Cancel by Shop | Full | No | Restricted [1] | No | No | No |
| **Bookings (Reception)** | Check-in / Assign Barber / Start / Update Services & Pre-order | No | No | Restricted [1] | No | No | No |
| **Bookings (`BarberNote`)** | View historical & current `BarberNote` | Full | Restricted [1] | Restricted [1] | Restricted [9] | No [7] | No [7] |
| **Bookings (`BarberNote`)** | Write / Edit `BarberNote` | No | No | No | Restricted [9][10] | No | No |
| **Customers Directory** | Search & view customer history | Full | Restricted [1] | Restricted [1] | No | No | No |
| **Payments & POS Checkout** | Collect Cash / Create PayOS link | No | Restricted [1][11] | Restricted [1][11] | No | No | No |
| **Payments & Orders History** | View transactions & orders | Full | Restricted [1] | Restricted [1] | No | No | No |
| **Branch Inventory** | View stock levels | Full | Restricted [1] | Restricted [1] | No | Restricted [12] | Restricted [12] |
| **Inventory Ledger** | View ledger / Stock-In / Adjust / Transfer | Full | Restricted [1] | No | No | No | No |
| **Shifts (Templates)** | View / Upsert | Full | Restricted [13] | Restricted [13] | Restricted [13] | No | No |
| **Weekly Rosters** | Create / Publish | Full | Restricted [1] | No | No | No | No |
| **Shift Registrations** | Register availability | No | No | Restricted [1][14] | Restricted [1][14] | No | No |
| **Daily Attendance (Staff & BM)** | View attendance | Full | Restricted [1] | Restricted [4] | Restricted [4] | No | No |
| **Daily Attendance (Staff & BM)** | Mark present / absent | No | Restricted [1][15] | No | No | No | No |
| **Shift Swap Requests** | Propose / Peer respond / Cancel | No | No | Restricted [1][16] | Restricted [1][16] | No | No |
| **Shift Swap Requests** | Manager Approve / Reject | Full | Restricted [1] | No | No | No | No |
| **Leave Requests** | Submit / Withdraw own | No | No | Restricted [4] | Restricted [4] | No | No |
| **Leave Requests** | Approve / Reject | Full | Restricted [1] | No | No | No | No |
| **Blog Posts** | View `PUBLISHED` | Full | Full | Full | Full | Full | Full |
| **Blog Posts** | Draft / Edit / Delete own unpublished | Full | No | Restricted [4] | Restricted [4] | No | No |
| **Blog Posts** | Approve / Reject / Delete any | Full | No | No | No | No | No |
| **Reports & Dashboard** | Dashboard, Cashflow, Revenue, Productivity | Full | Restricted [1] | No | No | No | No |
| **Leaderboard & Commissions** | View leaderboard / commissions | Full | Restricted [1] | No | Restricted [17] | No | No |
| **Notifications** | View / Mark own read | Restricted [4] | Restricted [4] | Restricted [4] | Restricted [4] | Restricted [4] | No |
| **Policy Settings (21 Keys)** | View / Update | Full | No | No | No | No | No |
| **Cancel Reasons** | View / Upsert | Full | Restricted [13] | Restricted [13] | Restricted [13] | Restricted [13] | Restricted [13] |
| **Violations & Manual Blocks** | View / Excuse / Set Block | Full | No | No | No | No | No |
| **Customer Violation Reports** | Submit report (`REC-08`) | No | Restricted [1][18] | Restricted [1][18] | No | No | No |
| **Customer Violation Reports** | List / Approve / Reject (`ADM-19`, `ADM-20`) | Full | No | No | No | No | No |

**Footnotes:**
- **[1] Branch Scope:** Server enforces `BranchId` from authenticated JWT; cross-branch access is denied (`403 BRANCH_ACCESS_DENIED`).
- **[2] Shift Note Ack:** `ACK_HANDOVER` is only permitted for a user **other than** `HandoverByUserId`.
- **[3] Single-Admin Guard:** Admin cannot modify own `Role`, `BranchId`, or deactivate own account (`ADMIN_SELF_MODIFICATION_FORBIDDEN`).
- **[4] Self-Owned Scope:** Restricted strictly to records owned by `currentUser.UserId`.
- **[5] Staff Phone Booking:** Staff creates `BookingSource = PHONE` directly in `CONFIRMED` for their own branch without Guest CAPTCHA/cookie.
- **[6] Guest Anti-Spam & Cookie:** Protected by Cloudflare Turnstile, honeypot, IP rate limit (3/15m, 5/day); access to own bookings requires HttpOnly `pbs_guest_token` cookie or `/lookup`.
- **[7] Strict `BarberNote` Isolation:** `BarberNote` is never returned in any Customer or Guest DTO.
- **[8] Self-Reschedule Limits:** Same branch only, ≥ 120 minutes before `StartAt`, maximum 2 reschedules per booking.
- **[9] Barber Assignment Scope:** Barber can only view/edit bookings assigned to `BarberId == currentUser.UserId`.
- **[10] 24-Hour Edit Window:** `BarberNote` editable only during `IN_PROGRESS` or within 24 hours after `CompletedAt`.
- **[11] Discounts Disabled:** Vouchers/discounts are turned off; any `discountAmount > 0` is rejected with `DISCOUNT_DISABLED` (`MAX_DISCOUNT_PERCENT` / `MAX_DISCOUNT_AMOUNT` are kept only for history).
- **[12] Public Stock Visibility:** Guests/Customers only view public stock availability on `/shop` and `/book` Lounge menu.
- **[13] Read-Only Reference:** View-only via `CAT-01` or `HR-01?view=shifts`; mutations restricted to `ADMIN`.
- **[14] Registration Deadline:** Allowed only while `WeeklyRoster.Status == OPEN` and `now <= RegistrationDeadline`.
- **[15] Attendance Boundary:** BM may mark Staff/Barber attendance only for `WorkDate == Today` at own branch (`HR-09`) and self-check in (`HR-11`).
- **[16] Same-Role Unattended Swap:** Only between two published, unattended schedules of the same branch and same role (`Barber ↔ Barber`, `Staff ↔ Staff`).
- **[17] Commission Privacy:** Barber views own commissions and leaderboard KPI%, with all other barbers' `CommissionAmount` strictly omitted.
- **[18] Staff Report:** Only a customer who has booked at the reporter's branch can be reported; a linked booking must belong to that customer and branch; at most one `PENDING` report per reporter per customer. The report itself never blocks the customer — only Admin approval can.
