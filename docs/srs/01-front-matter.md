# Step 1 — Front Matter (Cover Page, Change Log, Definitions & Acronyms)

---

## Cover Page

**SWP391 PROJECT REPORT**

# Software Requirement Specification
### Phantom Barber Shop (PBS) — Multi-Branch Barbershop Booking, Reception, Lounge POS & Operations Platform

- **Project Code:** PBS
- **Course / Class:** `[SWP391 — Class Placeholder]`
- **Team / Group:** `[Group Name Placeholder]`
- **Team Members:** `[Member 1, Member 2, Member 3, Member 4, Member 5 — Placeholder]`
- **Supervisor:** `[Supervisor Name Placeholder]`
- **Document Version:** `v1.0`
- **Location & Date:** `– Hanoi, Dec 2026 –`

---

## Change Log

| Date | A*M, D | In charge | Change Description |
|---|---|---|---|
| 2026-12-09 | A | MinhNT, NamDN, ThanhDT, BinhDG, ManhNT | Initialized SRS baseline from Business Specification V4.2 and API Registry v2.0 (28 entities, 6 actors, 7 booking statuses, 20 policy keys). |
| 2026-12-13 | M | MinhNT, NamDN, ThanhDT, BinhDG, ManhNT | Updated SRS to V4.3: added Lounge Pre-order (`Orders` with `PREORDER_PENDING`/`LOUNGE_SERVED`), Chemical Allergy Safety Ack, Early Pull-Up suggestions, Walk-in Pause toggle, Shift Handover notes, and Peer Shift Swap (`ShiftSwapRequests`). |
| 2026-12-15 | M | MinhNT, NamDN, ThanhDT, BinhDG, ManhNT | Synchronized with production codebase: added Staff Daily Attendance & Branch Manager Self-Attendance (`ManagerAttendances`), Staff Phone Booking (`PHONE`), removed temporary slot hold (`BOOK-06`), opened all in-shift 20m slots for unassigned bookings, and expanded schema to 30 entities / 70 REST APIs + 1 SignalR Hub. |
| 2026-12-16 | M | MinhNT, NamDN, ThanhDT, BinhDG, ManhNT | Removed per-slot service duration cap (a single 20m slot accepts unlimited total service minutes); changed slot occupancy so each booking locks only one 20m base slot (`[StartAt, StartAt + 20m)`) instead of the full `[StartAt, EndAt]` block to support multi-chair dye wait times. |
| 2026-12-16 | M | MinhNT, NamDN, ThanhDT, BinhDG, ManhNT | Synchronized payment and inventory rules with code fixes: PayOS pending orders persisted in `PayosPendingOrders` (31 entities) instead of `IMemoryCache`; webhook amount verification and paid-QR discount re-application (`PAYOS_AMOUNT_MISMATCH`); booking QR no longer mutates the booking before payment; 0 VND Cash settlement (`Payments.Amount >= 0`); row locking for concurrent settlement; symmetric transfer `ReferenceCode` with counterpart-branch selector. |
| 2026-12-16 | A | MinhNT, NamDN, ThanhDT, BinhDG, ManhNT | Compiled complete SWP391 SRS v1.0 (Overall Requirements, Functional Requirements for 51 screens, Background Jobs, External APIs, and Requirement Appendix). |
| 2026-12-17 | A | MinhNT, NamDN, ThanhDT, BinhDG, ManhNT | Added Staff/BM customer violation reports with Admin review: `REC-08` (submit), `ADM-19` (list), `ADM-20` (approve → `STAFF_REPORT` violation + optional block / reject with note); new table `CustomerReports` (32 entities, 73 REST endpoints). Removed 5 unused policy keys incl. `GUEST_MAX_DURATION_MINUTES` (21 remain). Admin-set block now stops self-service online booking (`CUSTOMER_BLOCKED`). |
| 2026-12-17 | M | MinhNT, NamDN, ThanhDT, BinhDG, ManhNT | SRS sync: new `UC-49`/`UC-50`, `BF-11` swimlane and ERD-C `CustomerReport`; "Shift Handover" renamed "Shift Note" (`SCR-18`); console menu shows a top **Notifications** item with a yellow unread badge hidden at 0; discounts documented as disabled (`DISCOUNT_DISABLED`, BF-04a/BF-04b redrawn); customers/Staff choose a cancel reason from `CancelReasons`. |

*\*A - Added · M - Modified · D - Deleted*

## Team Responsibilities

Work split of the five-member team (source: `PBS_Team_Work_Split_5_Members`). Each member owns one end-to-end workflow: its screens, the REST APIs/SignalR hub behind them, and the related tests.

| Member | Responsibility | Screens owned | Count | APIs owned |
|---|---|---|---|---|
| MinhNT (Member 1) | Customer booking, guest lookup, My Bookings, profile, notifications, AI style scan | `SCR-01`, `SCR-02`, `SCR-03`, `SCR-06`, `SCR-12`, `SCR-13`, `SCR-14`, `SCR-15`, `SCR-16`, `SCR-37`, `SCR-38` | 11 | `AUTH-06`, `AUTH-07`, `BOOK-01`, `BOOK-02`, `BOOK-03`, `BOOK-04`, `BOOK-05`, `CAT-01`, `CAT-02`, `CNT-06`, `CNT-07` [11] |
| NamDN (Member 2) | Reception board, walk-in, console booking detail, barber screens, shift notes, customer reports (UC-49) | `SCR-17`, `SCR-18`, `SCR-19`, `SCR-20`, `SCR-21`, `SCR-22`, `SCR-23`, `SCR-24`, `SCR-25` | 9 | `HUB-01`, `REC-01`, `REC-02`, `REC-03`, `REC-04`, `REC-05`, `REC-06`, `REC-07`, `RPT-02` [9] |
| ThanhDT (Member 3) | Admin catalog (categories, services, products), shop, inventory, POS, orders, payments | `SCR-04`, `SCR-05`, `SCR-26`, `SCR-27`, `SCR-28`, `SCR-29`, `SCR-45`, `SCR-46`, `SCR-47` | 9 | `ADM-05`, `ADM-06`, `ADM-07`, `ADM-08`, `ADM-09`, `ADM-10`, `CAT-03`, `CAT-04`, `CNT-05`, `INV-01`, `INV-02`, `INV-03`, `PAY-01`, `PAY-02`, `PAY-03`, `PAY-04` [16] |
| BinhDG (Member 4) | Admin team & shifts, rosters, attendance, leave requests & shift swap | `SCR-30`, `SCR-31`, `SCR-32`, `SCR-33`, `SCR-34`, `SCR-48`, `SCR-49` | 7 | `ADM-11`, `ADM-12`, `ADM-13`, `HR-01`, `HR-02`, `HR-03`, `HR-04`, `HR-05`, `HR-06`, `HR-07`, `HR-08`, `HR-09`, `HR-10`, `HR-11` [14] |
| ManhNT (Member 5) | Login/register/reset, branches & closures, policies, cancel reasons, violations & staff report review (UC-50), blog, dashboard & reports | `SCR-07`, `SCR-08`, `SCR-09`, `SCR-10`, `SCR-11`, `SCR-35`, `SCR-36`, `SCR-39`, `SCR-40`, `SCR-41`, `SCR-42`, `SCR-43`, `SCR-44`, `SCR-50`, `SCR-51` | 15 | `ADM-01`, `ADM-02`, `ADM-03`, `ADM-04`, `ADM-14`, `ADM-15`, `ADM-16`, `ADM-17`, `ADM-18`, `AUTH-01`, `AUTH-02`, `AUTH-03`, `AUTH-04`, `AUTH-05`, `CAT-05`, `CAT-06`, `CNT-01`, `CNT-02`, `CNT-03`, `CNT-04`, `RPT-01` [21] |

---

## Definition and Acronyms

| Acronym / Term | Definition |
|---|---|
| **PBS** | **Phantom Barber Shop** — the multi-branch barbershop booking, reception dispatch, lounge POS, inventory, HR roster, and analytics software system specified in this document. |
| **SRS** | **Software Requirement Specification** — formal document specifying overall, functional, and non-functional requirements of the system. |
| **BM** | **Branch Manager** — branch-scoped operational manager (`Role = BRANCH_MANAGER`) responsible for rosters, attendance, leave/swap approvals, inventory ledger, shift notes, and branch reports. |
| **Staff** | **Receptionist / Front-Desk Staff** (`Role = STAFF`) — branch-scoped operator handling live reception dispatch, booking confirmations, check-in, walk-ins, phone bookings, shift notes, and checkout. |
| **Barber** | **Stylist / Barber** (`Role = BARBER`) — branch-scoped service provider classified by tier (`JUNIOR`, `SENIOR`, `MASTER`) and qualified skill set (`BarberServices`). |
| **Customer** | **Registered Customer** (`Role = CUSTOMER`) — authenticated client with unified booking history, allergy profile, self-reschedule/cancel rights, and automatic `CONFIRMED` fast-track eligibility when meeting trust criteria. |
| **Guest** | **Unauthenticated Visitor** — client browsing or booking online without logging in; identified by mobile phone and tracked via HttpOnly signed cookie (`pbs_guest_token`) or `/lookup`. |
| **Admin** | **Chain Administrator** (`Role = ADMIN`) — single chain-wide owner managing branches, closures, master catalog, team accounts, 21 system policies, blog approvals, and violation excuses. |
| **POS** | **Point of Sale** — counter retail checkout module for grooming products and lounge beverages/snacks (`Orders`, `OrderItems`, `Payments`). |
| **Lounge Pre-order** | Optional beverages, snacks, or 18+ cocktails ordered alongside an online booking (`Orders.Status = PREORDER_PENDING`), prepared upon check-in (`LOUNGE_SERVED`), and settled together with the booking without deducting inventory until final payment. |
| **Soft Lock (`PENDING_CONFIRMATION`)** | Initial unconfirmed booking state (for Guests, new Customers, or Customers with active violations) that awaits Staff phone verification and **does not** lock barber/branch slot capacity until confirmed. |
| **Hard Lock** | Confirmed or active booking states (`CONFIRMED`, `CHECKED_IN`, `IN_PROGRESS`) that occupy one base slot (`[StartAt, StartAt + 20m)`) for the assigned barber or unassigned branch capacity. |
| **Slot Base Unit (`20m`)** | Fundamental time-grid unit (`SLOT_BASE_UNIT_MINUTES = 20`) generating bookable ticks at `:00`, `:20`, and `:40`. Each booking locks one 20-minute slot and places **no upper limit** on total service minutes so barbers can serve another client during chemical/dye wait periods. |
| **Pre-slotting Stride (`40m`)** | Anti-fragmentation alignment rule (`MIN_SLOT_GAP_MINUTES = 40`) applied **only** when a client chooses a specific barber, aligning bookable ticks to 40-minute offsets from shift start (with a 20-minute exact-gap exception). Unassigned bookings (*"Let the shop assign"*) bypass this stride. |
| **Group Booking (`GroupCode`)** | A single online booking submission for 1–3 seats (`MAX_GROUP_SIZE = 3`) automatically split into independent `Bookings` rows sharing one `GroupCode` (e.g., `GRP-20261216-ABC123`) for independent barber assignment, check-in, and settlement. |
| **Walk-In (`WALK_IN`)** | Counter-created booking for an unscheduled customer arriving directly at the branch, entering `CHECKED_IN` or `IN_PROGRESS` immediately (blocked when `WalkInPausedDate == Today`). |
| **Phone Booking (`PHONE`)** | Booking created on `/book` by an authenticated `STAFF` member on behalf of a caller; bypasses Guest CAPTCHA/rate limits and enters `CONFIRMED` directly. |
| **No-Show (`NO_SHOW`)** | Terminal status recorded manually by Staff/Admin when a `CONFIRMED` customer fails to arrive past the grace period (`NOSHOW_ALERT_MINUTES = 10` for Guest, `GRACE_PERIOD_CUSTOMER_MINUTES = 15` for Customer). |
| **Traffic Light Badge** | Three-tier visual trust indicator on Reception based on 90-day violation history (`VIOLATION_WINDOW_DAYS = 90`): Green (regular, 0 violations), Yellow (new customer or 1 violation), Red (≥ 2 unexcused violations). Flag-only — never auto-blocks online booking. |
| **BarberNote** | Private technical hair/styling formula note (`<= 500` chars) written by the assigned Barber during `IN_PROGRESS` or within 24 hours after `COMPLETED`; strictly hidden from Guest and Customer views/DTOs. |
| **Chemical Safety Ack** | Mandatory explicit acknowledgment (`ChemicalAlertAck = true`) required before booking whenever a selected service has `HasChemical = true` and the customer profile contains `AllergyTags` or `AllergyNote`. |
| **Early Pull-Up** | Reception recommendation (`earlyPullUpSuggestions`) surfacing already `CHECKED_IN` customers who can be moved to an idle qualified barber's chair earlier than scheduled. |
| **Shift Note** (formerly *Shift Handover*) | Daily branch-level operational note (`HandoverNote`, menu "Ghi chú ca") recorded by outgoing Staff/BM and acknowledged (`HandoverAckByUserId`) by an incoming colleague (self-acknowledgment hidden). |
| **Shift Swap (`ShiftSwapRequests`)** | Peer-to-peer swap request between two published `WorkSchedules` of the same branch and same role (`Barber ↔ Barber`, `Staff ↔ Staff`), requiring peer acceptance followed by BM/Admin approval. |
| **Commission Snapshot** | Immutable `CommissionAmount` computed and saved on `Bookings` at `COMPLETED` (`FinalAmount × CommissionPercentSnapshot / 100`) so subsequent policy edits never alter historical payroll. |
| **COGS** | **Cost of Goods Sold** — retail product cost snapshotted onto `OrderItems.UnitCost` at checkout for accurate gross-profit reporting. |
| **Three Time Anchors** | Reporting separation rule preventing cross-day accounting drift: Cashflow filters by `Payments.PaidAt`, Revenue/COGS filters by `Bookings.CompletedAt` and `Orders.CreatedAt`, and Barber Productivity filters by `Bookings.StartAt`. |
| **PayOS** | External Vietnamese VietQR payment gateway integrated via outbound payment-link creation (`EXT-01`) and HMAC-signed idempotent webhook (`EXT-02`). |
| **Cloudflare Turnstile** | External anti-bot CAPTCHA verification service (`EXT-03`) protecting public OTP, Guest booking, and Guest lookup endpoints. |
| **SignalR (`HUB-01`)** | ASP.NET Core real-time WebSocket hub (`/hubs/reception`) pushing live booking arrivals, board updates, barber assignments, and cron alerts to branch groups (`branch:{BranchId}`) and user groups (`user:{UserId}`). |
| **MediaPipe FaceLandmarker** | Client-side WebAssembly AI model running 100% offline in the browser on `/styles` to classify face shape and recommend haircut styles without uploading customer photos. |
| **JWT** | **JSON Web Token** — stateless bearer access token paired with database-persisted rotating refresh tokens (`AuthTokens`). |
| **OTP** | **One-Time Password** — 6-digit verification code for registration and password reset with 60-second cooldown and 5-per-day rate cap. |
| **RBAC** | **Role-Based Access Control** — authorization model combining role checks with strict server-side `BranchId` isolation for branch-scoped personnel. |
| **HttpOnly Signed Cookie** | Tamper-resistant cookie (`pbs_guest_token`, `SameSite=Lax; HttpOnly; Secure`) preserving Guest booking visibility across page refreshes without requiring login. |
| **Exclusive Arc** | Database `CHECK` constraint on `Payments` ensuring every payment row references **either** a `BookingId` (`Purpose = BOOKING`) **or** an `OrderId` (`Purpose = POS`), never both and never neither. |
| **ERD** | **Entity Relationship Diagram** — Crow's Foot conceptual data model illustrating system entities and business relationships. |
| **BF / UC / GBR / DBR** | Identifier prefixes for **Business Flow**, **Use Case**, **General Business Rule**, and **Data Business Rule**, respectively. |
