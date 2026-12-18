# Step 3 — I.3 Conceptual Data Model

---

## 3. Conceptual Data Model

### 3.1 Entity Relationship Diagram

The PBS conceptual data model comprises **32 entities** organized into **6 functional zones** plus one high-level overview diagram. All diagrams use **Crow's Foot notation** with business verb-ing relationship labels.

#### 3.1.1 Overview of Core Entities

![Figure — Overview ERD (Core 10 Entities)](diagrams/out/ERD-Overview.png)

#### 3.1.2 Zone A: Identity, Auth & Branch Management

![Figure — Zone A ERD](diagrams/out/ERD-A.png)

#### 3.1.3 Zone B: Master Catalog & Barber Skills

![Figure — Zone B ERD](diagrams/out/ERD-B.png)

#### 3.1.4 Zone C: Bookings & Customer Violations

![Figure — Zone C ERD](diagrams/out/ERD-C.png)

#### 3.1.5 Zone D: Lounge/POS Orders, Payments & Branch Inventory

![Figure — Zone D ERD](diagrams/out/ERD-D.png)

#### 3.1.6 Zone E: HR, Rosters, Attendance, Shift Swaps & Leaves

![Figure — Zone E ERD](diagrams/out/ERD-E.png)

#### 3.1.7 Zone F: Content, Notifications & System Configuration

![Figure — Zone F ERD](diagrams/out/ERD-F.png)

---

### 3.2 Entity Descriptions

Each of the **32 entities** is described below with its business purpose, key business attributes, identity rules, and lifecycle.

#### Zone A — Identity, Auth & Branch

##### Entity: Branch (`Branches`)
| Field | Value |
|---|---|
| **Purpose** | Represents a physical Phantom Barber Shop location with its operating hours, daily walk-in pause flag, and latest shift note (*Ghi chú ca*; columns keep the `Handover*` names). |
| **Key business attributes** | Code, Name, Address, Phone, OpenTime, CloseTime, WalkInPausedDate, HandoverNote, HandoverDate, HandoverByUserId, HandoverAckByUserId, IsActive. |
| **Business identity** | `Code` is unique across the entire chain (e.g., `PB-Q1`). |
| **Status / lifecycle** | `Active` (`IsActive = true`) · `Inactive` (`IsActive = false`, blocked if branch still has open bookings). |

##### Entity: Branch Closure (`BranchClosures`)
| Field | Value |
|---|---|
| **Purpose** | Records scheduled holiday or maintenance closures for a specific branch (`BranchId`) or the entire chain (`BranchId = NULL`). |
| **Key business attributes** | BranchId (nullable), ClosureDate, ClosureEndDate, Reason, CreatedByUserId, CreatedAt. |
| **Business identity** | Non-overlapping `(BranchId, ClosureDate..ClosureEndDate)` range per scope. |
| **Status / lifecycle** | Active once created; may be deleted only before `ClosureDate` has started. |

##### Entity: User (`Users`)
| Field | Value |
|---|---|
| **Purpose** | Stores every authenticated account in PBS across all 5 authenticated roles (`CUSTOMER`, `BARBER`, `STAFF`, `BRANCH_MANAGER`, `ADMIN`). |
| **Key business attributes** | Role, BranchId (NULL for Customer/Admin; required for Barber/Staff/BM), FullName, MobilePhone, Email, PasswordHash, AvatarUrl, FailedLoginCount, LockoutEndAt, IsActive. |
| **Business identity** | `MobilePhone` unique system-wide; `Email` unique when provided. |
| **Status / lifecycle** | `Active` (`IsActive = true`) · `Temporarily Locked` (`LockoutEndAt > now` after 5 failed logins for 5m) · `Inactive` (`IsActive = false`, never hard-deleted). |

##### Entity: Auth Token (`AuthTokens`)
| Field | Value |
|---|---|
| **Purpose** | Persists rotating JWT refresh tokens and hashed OTP verification tokens for registration and password reset. |
| **Key business attributes** | UserId (nullable for pre-registration OTP), TokenHash, TokenType (`REFRESH`, `OTP_REGISTER`, `OTP_RESET`), TargetPhone, ExpiresAt, RevokedAt, CreatedAt. |
| **Business identity** | Unique `AuthTokenId`; active token identified by `TokenHash` where `RevokedAt IS NULL AND ExpiresAt > now`. |
| **Status / lifecycle** | `Valid` → `Revoked` (upon rotation, logout, OTP consumption, or password reset) or `Expired`. |

##### Entity: Customer (`Customers`)
| Field | Value |
|---|---|
| **Purpose** | Unified client profile for both unauthenticated Guests (`UserId = NULL`) and registered Customers (`UserId != NULL`), preserving history, allergy profile, and trust count. |
| **Key business attributes** | UserId (nullable), GuestFullName, GuestMobilePhone, AllergyTags, AllergyNote, CompletedBookingCount, BlockedUntilAt. |
| **Business identity** | Unique `UserId` (when registered) or unique `GuestMobilePhone` (when Guest); Guest record auto-merges into `UserId` upon registration with the same phone. |
| **Status / lifecycle** | `Active` (default; `BlockedUntilAt = NULL`) · `Manually Blocked` (`BlockedUntilAt > now`, auto-cleared by `JOB-01` upon expiry). |

##### Entity: Barber (`Barbers`)
| Field | Value |
|---|---|
| **Purpose** | Role extension of `Users` (`BarberId = UserId`) storing stylist tier, biography, and active working availability. |
| **Key business attributes** | BarberId (PK/FK to `Users`), TierLevel (`JUNIOR`, `SENIOR`, `MASTER`), Bio, IsWorking. |
| **Business identity** | 1:1 with `Users.UserId` where `Role = BARBER`. |
| **Status / lifecycle** | `Working` (`IsWorking = true`) · `Not Working` (`IsWorking = false`, blocked if open assigned bookings exist or removal violates branch capacity). |

---

#### Zone B — Catalog & Skills

##### Entity: Category (`Categories`)
| Field | Value |
|---|---|
| **Purpose** | Classifies either grooming services (`SERVICE`) or retail/lounge products (`PRODUCT`) for storefront and booking display. |
| **Key business attributes** | Type (`SERVICE` / `PRODUCT`), Name, DisplayOrder, IsActive. |
| **Business identity** | Unique `(Type, Name)` combination. |
| **Status / lifecycle** | `Active` (`IsActive = true`) · `Hidden` (`IsActive = false`). |

##### Entity: Service (`Services`)
| Field | Value |
|---|---|
| **Purpose** | Defines a bookable barbershop service with standard estimated duration, price, and chemical safety indicator. |
| **Key business attributes** | CategoryId, Name, Description, ImageUrl, DurationMinutes (positive multiple of 20), Price, HasChemical, IsActive. |
| **Business identity** | Unique `ServiceId`. |
| **Status / lifecycle** | `Active` (`IsActive = true`) · `Discontinued` (`IsActive = false`, retained for historical snapshots). |

##### Entity: Barber Service (`BarberServices`)
| Field | Value |
|---|---|
| **Purpose** | Many-to-many skill matrix declaring which services a specific barber is qualified to perform. |
| **Key business attributes** | BarberId, ServiceId. |
| **Business identity** | Composite key `(BarberId, ServiceId)`. |
| **Status / lifecycle** | Managed via Admin Team screen (`ADM-13`); enforces eligibility during slot computation and chair assignment. |

##### Entity: Product (`Products`)
| Field | Value |
|---|---|
| **Purpose** | Master catalog item for retail grooming products and Lounge beverages/snacks/18+ cocktails. |
| **Key business attributes** | CategoryId, Sku, Name, Description, ImageUrl, UnitPrice, CostPrice (chain-wide COGS), RequiresAge18, IsPreorderable, IsActive. |
| **Business identity** | `Sku` unique across the entire chain. |
| **Status / lifecycle** | `Active` (`IsActive = true`) · `Inactive` (`IsActive = false`). |

##### Entity: Cancel Reason (`CancelReasons`)
| Field | Value |
|---|---|
| **Purpose** | Standardized cancellation reason taxonomy controlling whether a cancellation triggers a customer violation flag. |
| **Key business attributes** | Code, Label, ApplicableTo (`CUSTOMER`, `SHOP`, `BOTH`), HasViolation, IsActive. |
| **Business identity** | `Code` unique system-wide. |
| **Status / lifecycle** | `Active` (`IsActive = true`) · `Inactive` (`IsActive = false`). |

---

#### Zone C — Bookings & Violations

##### Entity: Booking (`Bookings`)
| Field | Value |
|---|---|
| **Purpose** | Core single-seat appointment record tracking source, schedule, pricing, discount, commission snapshot, private `BarberNote`, and lifecycle timestamps. |
| **Key business attributes** | BookingCode, GroupCode (nullable, shared by 2–3 seats), BranchId, CustomerId, BarberId (nullable until `IN_PROGRESS`), BookingSource (`ONLINE_GUEST`, `ONLINE_CUSTOMER`, `PHONE`, `WALK_IN`), Status, StartAt, EndAt, TotalDurationMinutes, Subtotal, DiscountAmount, DiscountReason, DiscountByUserId, FinalAmount, CommissionPercentSnapshot, CommissionAmount, GuestAccessToken, RescheduleCount, RescheduleReason, CancelReasonId, CustomerNote, BarberNote, ChemicalAlertAck, ConfirmedAt, CheckedInAt, CompletedAt, CancelledAt. |
| **Business identity** | `BookingCode` unique system-wide (e.g., `BK-20261216-A1B2C3`). |
| **Status / lifecycle** | 7 states: `PENDING_CONFIRMATION` → `CONFIRMED` → `CHECKED_IN` → `IN_PROGRESS` → `COMPLETED` (terminal); alternative terminals: `CANCELLED`, `NO_SHOW`. |

##### Entity: Booking Service Item (`BookingServices`)
| Field | Value |
|---|---|
| **Purpose** | Line item capturing each service selected for a booking with immutable price/name/duration snapshots. |
| **Key business attributes** | BookingId, ServiceId, ServiceNameSnapshot, DurationMinutesSnapshot, UnitPrice. |
| **Business identity** | Unique `BookingServiceId` per line item. |
| **Status / lifecycle** | Created at booking; editable by Staff only while parent booking is `CHECKED_IN` or `IN_PROGRESS`; immutable upon `COMPLETED`. |

##### Entity: Violation (`Violations`)
| Field | Value |
|---|---|
| **Purpose** | Logs customer offenses (late cancel, no-show, approved staff report) for 90-day Reception Traffic Light visibility and Admin excuse auditing. |
| **Key business attributes** | CustomerId, BookingId (nullable), ViolationType (`NO_SHOW`, `LATE_CANCEL`, `ABUSE_CANCEL`, `STAFF_REPORT`), IsExcused, ExcusedByUserId, ExcusedReason, ExcusedAt, CreatedAt. |
| **Business identity** | Unique `ViolationId`. |
| **Status / lifecycle** | `Active` (`IsExcused = false`) → `Excused` (`IsExcused = true`, permanent audit record). |

##### Entity: Customer Report (`CustomerReports`)
| Field | Value |
|---|---|
| **Purpose** | A Staff/BM report that a customer behaved badly, waiting for Admin review; approval is the only way it turns into a violation. |
| **Key business attributes** | CustomerId, BookingId (nullable), BranchId, ReportedByUserId, ReasonCode (`ABUSIVE`, `FAKE_INFO`, `SPAM_BOOKING`, `OTHER`), Note (1–500), Status, ReviewedByUserId, ReviewNote, ReviewedAt, ViolationId (nullable, set on approval), CreatedAt. |
| **Business identity** | Unique `ReportId`; at most one `PENDING` row per (`CustomerId`, `ReportedByUserId`). |
| **Status / lifecycle** | `PENDING` → `APPROVED` (creates `Violations` `STAFF_REPORT`, optional block) or `REJECTED` (review note required); processed reports are immutable. |

---

#### Zone D — Orders, Payments & Inventory

##### Entity: Branch Inventory (`BranchInventories`)
| Field | Value |
|---|---|
| **Purpose** | Tracks real-time available stock quantity of each product at each branch. |
| **Key business attributes** | BranchId, ProductId, StockQuantity (`>= 0`), UpdatedAt. |
| **Business identity** | Composite key `(BranchId, ProductId)`. |
| **Status / lifecycle** | Auto-initialized to `0` when a new Branch or Product is created; mutated only inside DB transactions via POS/Lounge checkout or `InventoryTransactions`. |

##### Entity: Inventory Transaction (`InventoryTransactions`)
| Field | Value |
|---|---|
| **Purpose** | Append-only stock ledger recording every stock increase, sale deduction, adjustment, or manual inter-branch transfer leg. |
| **Key business attributes** | BranchId, ProductId, Type (`STOCK_IN`, `SALE`, `INTERNAL_USE`, `DAMAGED`, `ADJUSTMENT`, `TRANSFER_OUT`, `TRANSFER_IN`), QuantityDelta (non-zero), ReferenceCode, Note, PerformedByUserId, CreatedAt. |
| **Business identity** | Unique `TransactionId`; transfer pairs correlated by `ReferenceCode = TRANSFER-<Src>-<Dst>-<YYYYMMDD>`, where `<Src>`/`<Dst>` are the source and target branches of the transfer (identical on the `TRANSFER_OUT` and `TRANSFER_IN` rows, otherwise the pair is reported as imbalanced). |
| **Status / lifecycle** | Append-only immutable audit ledger (never edited or deleted). |

##### Entity: Order (`Orders`)
| Field | Value |
|---|---|
| **Purpose** | Represents either a counter retail POS sale (`BookingId = NULL`) or an attached Lounge Pre-order (`BookingId != NULL`). |
| **Key business attributes** | OrderCode, BranchId, BookingId (nullable), StaffUserId, CustomerId, Status, Age18Confirmed, Subtotal, DiscountAmount, DiscountReason, DiscountByUserId, FinalAmount, CreatedAt. |
| **Business identity** | `OrderCode` unique system-wide (e.g., `ORD-20261216-X1Y2Z3`). |
| **Status / lifecycle** | Retail POS: `COMPLETED` directly upon payment. Lounge Pre-order: `PREORDER_PENDING` → `LOUNGE_SERVED` → `COMPLETED` (at booking checkout) or `CANCELLED`. |

##### Entity: Order Item (`OrderItems`)
| Field | Value |
|---|---|
| **Purpose** | Line item for a retail or Lounge order snapshotting product name, selling price, COGS (`UnitCost`), and drink preparation note. |
| **Key business attributes** | OrderId, ProductId, ProductNameSnapshot, Quantity (`> 0`), UnitPrice, UnitCost, PrepNote (`<= 200` chars). |
| **Business identity** | Unique `OrderItemId`. |
| **Status / lifecycle** | Created with parent `Order`; quantity may only be reduced/removed by Staff on open Lounge Pre-orders prior to settlement. |

##### Entity: Payment (`Payments`)
| Field | Value |
|---|---|
| **Purpose** | Financial settlement record linking Cash or PayOS VietQR inflows to either a `Booking` or an `Order`. |
| **Key business attributes** | BranchId, BookingId (nullable), OrderId (nullable), Purpose (`BOOKING`, `POS`), Method (`CASH`, `PAYOS`), Status (`PENDING`, `PAID`, `FAILED`), Amount, PayosOrderCode (nullable, unique when set), PaidAt, CreatedByUserId, CreatedAt. |
| **Business identity** | Unique `PaymentId`; unique `PayosOrderCode` (ensuring webhook idempotency). |
| **Status / lifecycle** | Cash: `PAID` immediately. PayOS: `PENDING` → `PAID` (via signed webhook `PAY-02`) or `FAILED`. |
| **Amount** | `Amount >= 0`. A 0 VND row is valid for Cash settlement of a 0 VND booking; PayOS payments are always `> 0`. |

##### Entity: Payos Pending Order (`PayosPendingOrders`)
| Field | Value |
|---|---|
| **Purpose** | Durable snapshot of a PayOS VietQR payment that has been generated but not yet confirmed. Replaces in-memory caching so a payment made just before an API restart or QR expiry is still recorded when the webhook arrives. |
| **Key business attributes** | PayosOrderCode (identity), Purpose (`BOOKING`, `POS`), BranchId, PayloadJson (payable amount, subtotal, discount amount/reason/approver, linked booking/pre-order, and the validated cart for `POS`), ExpiresAt, CreatedAt. |
| **Business identity** | Unique `PayosOrderCode`, the same value later stored in `Payments.PayosOrderCode`. |
| **Status / lifecycle** | Created when the QR is generated (no `Bookings`/`Orders`/stock change yet); deleted once the webhook settles it; rows older than 2 days past `ExpiresAt` are purged. |

---

#### Zone E — HR, Rosters, Attendance & Leaves

##### Entity: Shift (`Shifts`)
| Field | Value |
|---|---|
| **Purpose** | Reusable chain-wide shift template (e.g., Morning `09:00–13:00`, Afternoon `14:00–21:00`) encoding lunch breaks as separate shifts. |
| **Key business attributes** | Name, StartTime, EndTime (`EndTime > StartTime`), IsActive. |
| **Business identity** | Unique `ShiftId`. |
| **Status / lifecycle** | `Active` (`IsActive = true`) · `Inactive` (`IsActive = false`). |

##### Entity: Weekly Roster (`WeeklyRosters`)
| Field | Value |
|---|---|
| **Purpose** | Weekly scheduling cycle per branch collecting employee shift registrations before publishing official schedules. |
| **Key business attributes** | BranchId, WeekStartDate (Monday), RegistrationDeadline, MinShiftsPerStaff, Status (`OPEN`, `PUBLISHED`), PublishedByUserId, PublishedAt. |
| **Business identity** | Unique `(BranchId, WeekStartDate)`. |
| **Status / lifecycle** | `OPEN` (accepting registrations) → `PUBLISHED` (locked, one-way). |

##### Entity: Roster Requirement (`RosterRequirements`)
| Field | Value |
|---|---|
| **Purpose** | Defines target headcount of Barbers and Staff required for each date and shift in a `WeeklyRoster`. |
| **Key business attributes** | RosterId, WorkDate, ShiftId, RequiredBarbers, RequiredStaff. |
| **Business identity** | Unique `(RosterId, WorkDate, ShiftId)`. |
| **Status / lifecycle** | Editable while parent `WeeklyRoster` is `OPEN`; frozen upon `PUBLISHED`. |

##### Entity: Shift Registration (`ShiftRegistrations`)
| Field | Value |
|---|---|
| **Purpose** | Captures an employee's self-submitted shift availability preferences for an `OPEN` weekly roster. |
| **Key business attributes** | RosterId, UserId, WorkDate, ShiftId, CreatedAt. |
| **Business identity** | Unique `(RosterId, UserId, WorkDate, ShiftId)`. |
| **Status / lifecycle** | Upserted by `Barber`/`Staff` prior to `RegistrationDeadline`; read-only after deadline or publish. |

##### Entity: Work Schedule (`WorkSchedules`)
| Field | Value |
|---|---|
| **Purpose** | Official published shift assignment for a `Barber` or `Staff` member, governing booking availability and daily attendance tracking. |
| **Key business attributes** | BranchId, RosterId (nullable), UserId, WorkDate, ShiftId, CreatedAt, AttendedAt (nullable), AttendedByUserId (nullable). |
| **Business identity** | Unique `(UserId, WorkDate, ShiftId)`. |
| **Status / lifecycle** | `Scheduled` (`AttendedAt = NULL`) → `Attended` (`AttendedAt != NULL`, set by BM on `WorkDate == Today`; blocks shift swaps) or removed upon approved leave. |

##### Entity: Manager Attendance (`ManagerAttendances`)
| Field | Value |
|---|---|
| **Purpose** | Records daily self-attendance check-ins for `Branch Manager` users (visible read-only to `Admin`). |
| **Key business attributes** | UserId, BranchId, WorkDate, AttendedAt, AttendedByUserId. |
| **Business identity** | Unique `(UserId, WorkDate)`. |
| **Status / lifecycle** | Created when BM marks self present (`HR-11`, `present = true`); deleted if toggled off (`present = false`). |

##### Entity: Shift Swap Request (`ShiftSwapRequests`)
| Field | Value |
|---|---|
| **Purpose** | Manages peer-to-peer shift exchange requests between two published, unattended `WorkSchedules` of the same branch and role. |
| **Key business attributes** | BranchId, RequesterUserId, TargetUserId, FromScheduleId, ToScheduleId, Status, Reason, ReviewedByUserId, CreatedAt. |
| **Business identity** | Unique `SwapId`; at most one active pending swap per schedule pair. |
| **Status / lifecycle** | `PENDING_PEER` → `PENDING_MANAGER` → `APPROVED` (terminal, swaps `WorkSchedules.UserId`); alternative terminals: `REJECTED`, `CANCELLED`. |

##### Entity: Leave Request (`LeaveRequests`)
| Field | Value |
|---|---|
| **Purpose** | Tracks multi-day employee leave applications subject to manager capacity and booking-conflict verification. |
| **Key business attributes** | BranchId, UserId, StartDate, EndDate (`EndDate >= StartDate`), Reason, Status, ReviewedByUserId, ReviewNote, ReviewedAt. |
| **Business identity** | Unique `LeaveRequestId`; non-overlapping active date ranges per user. |
| **Status / lifecycle** | `PENDING` → `APPROVED` / `REJECTED` (by BM/Admin) or `WITHDRAWN` (by requester while `PENDING`). |

---

#### Zone F — Content, Notifications & Config

##### Entity: Blog Post (`BlogPosts`)
| Field | Value |
|---|---|
| **Purpose** | Editorial grooming articles written by internal staff and moderated by Admin for public display on `/blog`. |
| **Key business attributes** | Slug, Title, Summary, Content, ThumbnailUrl, Status, AuthorUserId, ReviewedByUserId, RejectReason, PublishedAt. |
| **Business identity** | `Slug` unique system-wide. |
| **Status / lifecycle** | `DRAFT` → `PENDING` → `PUBLISHED` or `REJECTED` (can be revised and resubmitted). |

##### Entity: Notification (`Notifications`)
| Field | Value |
|---|---|
| **Purpose** | In-app notification inbox delivering barber assignments, shift/leave decisions, and moderation updates to authenticated users. |
| **Key business attributes** | UserId, Type, Title, Body, ReferenceId, IsRead, CreatedAt. |
| **Business identity** | Unique `NotificationId`. |
| **Status / lifecycle** | `Unread` (`IsRead = false`) → `Read` (`IsRead = true`). |

##### Entity: Policy Setting (`PolicySettings`)
| Field | Value |
|---|---|
| **Purpose** | Centralized key-value configuration table storing the 21 runtime business parameters cached in `IMemoryCache`. |
| **Key business attributes** | PolicyKey, PolicyValue, Description, UpdatedByUserId, UpdatedAt. |
| **Business identity** | `PolicyKey` primary key (strictly whitelisted to `PolicyService.StandardKeys`). |
| **Status / lifecycle** | Seeded at deployment; updated in-place by `Admin` (`ADM-16`), evicting cache immediately. |

---

### 3.3 Data Business Rules

#### 3.3.1 Value Format & Ranges

| DBR-ID | Data / Entity | Rule Description | Enforced On |
|---|---|---|---|
| `DBR-01` | `Services.DurationMinutes` | Must be `> 0` and an exact multiple of `SLOT_BASE_UNIT_MINUTES` (20 minutes). | `ADM-08` (Service upsert) |
| `DBR-02` | `Branches.OpenTime` / `CloseTime` | `CloseTime` must be strictly greater than `OpenTime` (no overnight single-day shift). | `ADM-02` (Branch upsert) |
| `DBR-03` | `Shifts.StartTime` / `EndTime` | `EndTime` must be strictly greater than `StartTime`. | `ADM-11` (Shift upsert) |
| `DBR-04` | `Bookings.CustomerNote` / `BarberNote` | `CustomerNote` max 300 chars; `BarberNote` max 500 chars; `AllergyTags` max 200 chars; `AllergyNote` max 300 chars; `OrderItems.PrepNote` max 200 chars. | `BOOK-02`, `AUTH-07`, `REC-05` |
| `DBR-05` | `BranchInventories.StockQuantity` | Must always remain `>= 0`; any deduction causing negative stock is aborted inside DB transaction. | `PAY-01`, `PAY-02`, `INV-03` |
| `DBR-06` | `Bookings.DiscountAmount` / `Orders.DiscountAmount` | **Discounts are disabled:** checkout accepts only `0` and rejects any other value with `DISCOUNT_DISABLED`; the columns remain for historical rows. Historical rule: must be `>= 0` and `<= Subtotal`. If `> 0`, `DiscountReason` is mandatory. Staff cap is `MIN(30% of Subtotal, 100,000 VND)`; exceeding cap requires `BRANCH_MANAGER`. | `PAY-01` |
| `DBR-07` | `Orders` Lounge Limits | Attached Lounge Pre-order total quantity `<= MAX_LOUNGE_ITEMS_PER_BOOKING (5)` and 18+ cocktail quantity `<= seatCount × MAX_COCKTAILS_PER_GUEST (2)`. | `BOOK-02` |
| `DBR-08` | `Uploads` Image File | Uploaded images must be `.jpg`, `.jpeg`, `.png`, or `.webp` and `<= 5 MB`. | `CNT-05` |

#### 3.3.2 Uniqueness & Mandatory Data

| DBR-ID | Data / Entity | Rule Description | Enforced On |
|---|---|---|---|
| `DBR-09` | `Users.MobilePhone` / `Email` | `MobilePhone` (normalized 9–15 digits) is unique across all users; `Email` is unique when non-null. | `AUTH-02`, `ADM-13` |
| `DBR-10` | `Branches.Code`, `Products.Sku`, `CancelReasons.Code`, `BlogPosts.Slug` | Each code/SKU/slug must be globally unique across the chain. | `ADM-02`, `ADM-10`, `ADM-14`, `CNT-02` |
| `DBR-11` | `Payments` Exclusive Arc | Every `Payments` row must have **either** `(Purpose = 'BOOKING' AND BookingId IS NOT NULL AND OrderId IS NULL)` **or** `(Purpose = 'POS' AND OrderId IS NOT NULL AND BookingId IS NULL)`. | DB `CHECK` constraint & `PAY-01`/`PAY-02` |
| `DBR-12` | `Payments.PayosOrderCode` | Must be unique when non-null to guarantee idempotent webhook processing. | DB `UNIQUE` index & `PAY-02` |
| `DBR-31` | `Payments.Amount` | Must be `>= 0`. A 0 VND booking settled by Cash records `Amount = 0`; PayOS refuses to create a link when the payable amount is `<= 0` (`PAYOS_ZERO_AMOUNT`). | DB `CHECK` constraint & `PAY-01` |
| `DBR-32` | PayOS webhook amount | The webhook `amount` must equal the payable amount of the matching `PayosPendingOrders` snapshot; the `FinalAmount` recorded on the booking is that of the paid QR, not of any later QR. Mismatch is rejected (`PAYOS_AMOUNT_MISMATCH`) with nothing recorded. | `PAY-02` |
| `DBR-33` | Concurrent settlement | Settling a booking or deducting stock locks the affected `Bookings` / `BranchInventories` rows inside the transaction; a booking is collected at most once and stock never drops below the true remaining quantity. | `PAY-01`, `PAY-02` |
| `DBR-13` | `Bookings.BarberId` | Nullable during `PENDING_CONFIRMATION`, `CONFIRMED`, `CHECKED_IN`, `CANCELLED`, `NO_SHOW`; strictly mandatory (`NOT NULL`) when transitioning to `IN_PROGRESS` or `COMPLETED`. | `REC-04`, `REC-05` (`START`) |
| `DBR-14` | `Bookings` Customer Time Overlap | One `CustomerId` cannot hold two open bookings (`PENDING_CONFIRMATION`, `CONFIRMED`, `CHECKED_IN`, `IN_PROGRESS`) with overlapping `[StartAt, EndAt]` across any branch. | `BOOK-02`, `BOOK-05` (`RESCHEDULE`) |
| `DBR-15` | `Bookings` Slot Occupancy & Unlimited Duration | Each Hard-Locked booking locks **only one 20-minute base slot** `[StartAt, StartAt + 20m)` for its barber or unassigned branch capacity; a slot imposes **no upper limit** on total service duration. | `BOOK-01`, `BOOK-02`, `BOOK-05`, `REC-05` |

#### 3.3.3 States & Transitions

| DBR-ID | Data / Entity | Rule Description | Enforced On |
|---|---|---|---|
| `DBR-16` | `Bookings.Status` Lifecycle | Strictly limited to 7 states: `PENDING_CONFIRMATION`, `CONFIRMED`, `CHECKED_IN`, `IN_PROGRESS`, `COMPLETED`, `CANCELLED`, `NO_SHOW`. Terminal states (`COMPLETED`, `CANCELLED`, `NO_SHOW`) are irreversible. | `BOOK-02`, `BOOK-05`, `REC-04`, `REC-05`, `PAY-01`, `PAY-02` |
| `DBR-17` | `Orders.Status` Cascade | Canceling or marking `NO_SHOW` on a booking automatically sets any attached `PREORDER_PENDING` or `LOUNGE_SERVED` order to `CANCELLED` with zero inventory mutation. | `BOOK-05`, `REC-05` |
| `DBR-18` | `WeeklyRosters.Status` | One-way transition `OPEN → PUBLISHED`; once published, registrations and requirements are locked. | `HR-03` |
| `DBR-19` | `ShiftSwapRequests.Status` | Linear flow `PENDING_PEER → PENDING_MANAGER → APPROVED`; cannot approve if either `WorkSchedule` has `AttendedAt != NULL`. | `HR-07`, `HR-08`, `HR-09` |
| `DBR-20` | `LeaveRequests.Status` | `PENDING` may transition to `WITHDRAWN` (employee) or `APPROVED`/`REJECTED` (BM/Admin); approval blocked if barber has assigned open bookings or branch capacity drops below booked load. | `HR-05`, `HR-06` |
| `DBR-46` | `CustomerReports.Status` | `PENDING` → `APPROVED` or `REJECTED` only; a filtered unique index allows one `PENDING` report per reporter per customer; `REJECTED` requires `ReviewNote`; `APPROVED` links the created `STAFF_REPORT` violation. | `REC-08`, `ADM-20` |
| `DBR-21` | `BlogPosts.Status` | `DRAFT` / `PENDING` → `PUBLISHED` or `REJECTED` (mandatory `RejectReason`); only `PUBLISHED` posts appear on public `/blog`. | `CNT-02`, `CNT-03`, `CAT-05` |

#### 3.3.4 Derived & Snapshotted Values

| DBR-ID | Data / Entity | Rule Description | Enforced On |
|---|---|---|---|
| `DBR-22` | `BookingServices` Snapshots | `ServiceNameSnapshot`, `DurationMinutesSnapshot`, and `UnitPrice` are copied from `Services` at booking creation/update so future catalog edits never alter past bookings. | `BOOK-02`, `REC-04`, `REC-05` (`UPDATE_SERVICES`) |
| `DBR-23` | `Bookings.CommissionAmount` | Computed and frozen at `COMPLETED` as `FinalAmount × CommissionPercentSnapshot / 100` (service revenue only, excluding Lounge/POS). Never recalculated if `BARBER_COMMISSION_PERCENT` changes later. | `PAY-01`, `PAY-02` |
| `DBR-24` | `OrderItems.UnitCost` | Copied from `Products.CostPrice` at checkout/pre-order creation to freeze historical COGS for gross-profit reporting. | `BOOK-02`, `PAY-01`, `PAY-02` |
| `DBR-25` | `Bookings.EndAt` | Derived as `StartAt + TotalDurationMinutes` (where `TotalDurationMinutes = SUM(BookingServices.DurationMinutesSnapshot)`). | `BOOK-02`, `BOOK-05`, `REC-04`, `REC-05` |

#### 3.3.5 Security, Privacy & Retention

| DBR-ID | Data / Entity | Rule Description | Enforced On |
|---|---|---|---|
| `DBR-26` | `Bookings.BarberNote` Isolation | `BarberNote` is strictly excluded from all Guest/Customer DTOs and editable by the assigned Barber only during `IN_PROGRESS` or within 24 hours after `CompletedAt`. | `BOOK-03`, `BOOK-04`, `REC-05` |
| `DBR-27` | Soft Deactivation Only | `Users`, `Branches`, `Services`, `Products`, and `Categories` are deactivated (`IsActive = false`), never hard-deleted, preserving referential integrity and financial history. | `ADM-02`, `ADM-06`, `ADM-08`, `ADM-10`, `ADM-13` |
| `DBR-28` | Guest-to-Customer Phone Merge | When a Guest/Walk-in registers an account (`AUTH-02`) with the same `MobilePhone`, the existing `Customers` row (`UserId = NULL`) is linked to the new `UserId` inside a DB transaction, preserving all history and violations. | `AUTH-02` |
| `DBR-29` | Single-Admin Self-Protection | The single `ADMIN` account cannot modify its own `Role`, `BranchId`, or deactivate itself (`ADMIN_SELF_MODIFICATION_FORBIDDEN`). | `ADM-13` |
| `DBR-30` | Attendance Role Boundary | Only `BRANCH_MANAGER` may write `WorkSchedules.AttendedAt` (`HR-09`, today + own branch) and `ManagerAttendances` (`HR-11`, own record); `ADMIN` has read-only visibility. | `HR-09`, `HR-10`, `HR-11` |
