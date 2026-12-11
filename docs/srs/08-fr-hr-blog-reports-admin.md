# Step 8 — II. Functional Requirements: HR, Blog, Reports & Chain Administration (`II.8` – `II.11`)

---

### 8. HR, Rosters, Attendance & Leaves

#### 8.1 Shift Registration, Roster Publishing & Peer Shift Swaps (`UC-30`, `UC-31`, `UC-32`, `UC-34`)

##### 8.1.1 My Shifts & Shift Swap (`SCR-30` — `/console/my-shifts`)

**Owner:** BinhDG (Member 4) — HR: team, rosters, attendance & leave
> **[SCREENSHOT PLACEHOLDER — `SCR-30` My Shifts & Shift Swap (`pbs-fe`)]**

This screen allows `Barber` and `Staff` to (`UC-31`, `UC-34`, `HR-01`, `HR-03`, `HR-07`, `HR-08`):
- Register or update weekly shift availability for an `OPEN` branch `WeeklyRoster` before `RegistrationDeadline`.
- View published personal `WorkSchedules` (with attendance indicator).
- Propose a peer shift swap (`PENDING_PEER`) with a same-branch, same-role colleague (`Barber ↔ Barber`, `Staff ↔ Staff`), respond to incoming swap requests (`PEER_ACCEPT` / `PEER_REJECT`), or cancel an unapproved outgoing request (`CANCEL`).

**Field Description**

| Field Name | Description |
|---|---|
| Open Roster Registration Grid | Displays Monday–Sunday × active `Shifts` checkboxes for the branch's `OPEN` roster; shows `RegistrationDeadline` and `MinShiftsPerStaff`. Disabled after deadline (`REGISTRATION_DEADLINE_PASSED`) or publish (`ROSTER_LOCKED`). |
| "Submit Shift Registration" Button | Calls `PATCH /api/v1/hr/rosters/{rosterId}` (`action = REGISTER`). |
| Published Personal Schedule List | Displays assigned `WorkDate`, `ShiftName`, `StartTime – EndTime`, and `AttendedAt` badge if already marked present. |
| Shift Swap Request Form (`HR-07`) | Selects own unattended `FromScheduleId`, same-role peer's unattended `ToScheduleId`, and optional `Reason`; rejects attended shifts (`SHIFT_ATTENDED`) or role mismatch (`SWAP_ROLE_MISMATCH`). |
| Swap Requests Table (`HR-08`) | Shows outgoing and incoming swaps (`PENDING_PEER`, `PENDING_MANAGER`, `APPROVED`, `REJECTED`, `CANCELLED`) with `PEER_ACCEPT` / `PEER_REJECT` (for target) and `CANCEL` (for requester). |

---

##### 8.1.2 Weekly Roster Management (`SCR-31` — `/console/rosters`)

**Owner:** BinhDG (Member 4) — HR: team, rosters, attendance & leave
> **[SCREENSHOT PLACEHOLDER — `SCR-31` Weekly Roster Management (`pbs-fe`)]**

This screen allows `Branch Manager` (own branch) and `Admin` (any branch) to (`UC-30`, `UC-32`, `UC-34`, `HR-01`, `HR-02`, `HR-03`, `HR-08`):
- Open a new Monday–Sunday `WeeklyRoster` with `RegistrationDeadline`, `MinShiftsPerStaff`, and per-shift `RosterRequirements` (`RequiredBarbers`, `RequiredStaff`).
- Review employee registrations, adjust shift assignments, and publish locked `WorkSchedules` (`PUBLISH`).
- Approve or reject `PENDING_MANAGER` peer shift swaps (`MANAGER_APPROVE` / `MANAGER_REJECT`) with automated conflict checks (overlap, lunch break, attended status, assigned barber bookings).

**Field Description**

| Field Name | Description |
|---|---|
| Create Roster Modal (`HR-02`) | Fields: `WeekStartDate` (must be Monday, unique per branch → `ROSTER_EXISTS`), `RegistrationDeadline`, `MinShiftsPerStaff`, and per-day/shift `RequiredBarbers` / `RequiredStaff`. |
| Roster Assignment Matrix | Matrix of branch employees × week shifts highlighting registered preferences, headcount coverage vs. `RosterRequirements`, and warnings if an employee has `< MinShiftsPerStaff` (`ROSTER_UNDER_MIN_SHIFTS`). |
| "Publish Roster" Button (`HR-03`) | Locks roster (`Status = PUBLISHED`), commits `WorkSchedules`, and sends schedule notifications. |
| Pending Shift Swaps Queue (`HR-08`) | Lists `PENDING_MANAGER` swaps with one-click "Approve" (`MANAGER_APPROVE` — swaps both `WorkSchedules.UserId` in one DB transaction) and "Reject" (`MANAGER_REJECT`). |

---

#### 8.2 Daily Shift & Manager Attendance (`UC-33`)

##### 8.2.1 Daily Shift & Manager Attendance (`SCR-32` — `/console/attendance`)

**Owner:** BinhDG (Member 4) — HR: team, rosters, attendance & leave
> **[SCREENSHOT PLACEHOLDER — `SCR-32` Daily Shift & Manager Attendance (`pbs-fe`)]**

This screen allows `Branch Manager` (write access for today + own branch) and `Admin` (chain-wide read-only) to (`UC-33`, `HR-01`, `HR-09`, `HR-10`, `HR-11`):
- Record daily presence for scheduled `Barber` and `Staff` shifts (`WorkSchedules.AttendedAt`) on `WorkDate == Today`.
- Record Branch Manager's own daily presence (`ManagerAttendances`).
- View historical/branch attendance read-only (`Admin` write controls are hidden and rejected by API with `403 FORBIDDEN`).

**Field Description**

| Field Name | Description |
|---|---|
| Date & Branch Filter | Date picker (default Today); `BM` locked to own branch; `Admin` may filter any branch. |
| Manager Self-Attendance Bar (`HR-10`, `HR-11`) | Displays today's BM check-in status and toggle button (`present: true` / `false`) visible **only** to `BRANCH_MANAGER` for their own account. |
| Staff & Barber Shift Attendance Table (`HR-09`) | Columns: Employee Name, Role, Shift (`StartTime – EndTime`), Attendance Status (`AttendedAt`, `AttendedByName`), and Present/Absent toggle enabled **only** for `BM` on `WorkDate == Today`. Marked shifts immediately block shift swaps (`SHIFT_ATTENDED`). |

---

#### 8.3 Leave Management (`UC-35`, `UC-36`)

##### 8.3.1 My Leave Requests (`SCR-33` — `/console/my-leaves`)

**Owner:** BinhDG (Member 4) — HR: team, rosters, attendance & leave
> **[SCREENSHOT PLACEHOLDER — `SCR-33` My Leave Requests (`pbs-fe`)]**

This screen allows `Barber` and `Staff` to (`UC-35`, `HR-04`, `HR-05`, `HR-06`):
- Submit multi-day leave applications (blocking overlapping dates via `LEAVE_DATE_OVERLAP`).
- Track status (`PENDING`, `APPROVED`, `REJECTED`, `WITHDRAWN`) and withdraw `PENDING` requests.

**Field Description**

| Field Name | Description |
|---|---|
| Leave Request Form (`HR-05`) | Fields: `StartDate` (required), `EndDate` (`>= StartDate`), `Reason` (required). |
| My Leave History Table (`HR-04`, `HR-06`) | Displays date range, reason, status badge, reviewer note, and "Withdraw" button (`action = WITHDRAW`) enabled only while `Status = PENDING`. |

---

##### 8.3.2 Leave Request Approval (`SCR-34` — `/console/leaves`)

**Owner:** BinhDG (Member 4) — HR: team, rosters, attendance & leave
> **[SCREENSHOT PLACEHOLDER — `SCR-34` Leave Request Approval (`pbs-fe`)]**

This screen allows `Branch Manager` (own branch) and `Admin` (chain-wide) to (`UC-36`, `HR-04`, `HR-06`):
- Review pending leave requests and approve/reject them with automated capacity and assigned-booking protection.

**Field Description**

| Field Name | Description |
|---|---|
| Filter Bar | Filters by `status` (`PENDING`/`APPROVED`/`REJECTED`/`WITHDRAWN`) and `branchId` (`ADMIN` only). |
| Leave Requests Table | Shows employee name, role, branch, `StartDate – EndDate`, `Reason`, `Status`. |
| Review Controls (`HR-06`, `REVIEW`) | Optional `ReviewNote` + "Approve" / "Reject" buttons. Approval is blocked if a Barber has open assigned bookings (`LEAVE_BARBER_HAS_ASSIGNED_BOOKINGS`) or if removing their shift drops branch capacity below booked load (`LEAVE_CAPACITY_CONFLICT`). |

---

### 9. Blog Console, Notifications & Console Profile

#### 9.1 Blog Authoring & Moderation (`UC-37`, `UC-38`)

##### 9.1.1 Blog Editor & My Posts (`SCR-35` — `/console/blog/write`)

**Owner:** ManhNT (Member 5) — Chain configuration, policy, violations, content & reports (+ Auth)
> **[SCREENSHOT PLACEHOLDER — `SCR-35` Blog Editor & My Posts (`pbs-fe`)]**

This screen allows `Barber`, `Staff`, and `Admin` to (`UC-37`, `CNT-01..05`):
- Create, edit, upload cover images (≤ 5 MB, `.jpg/.png/.webp`), save as `DRAFT`, submit as `PENDING`, revise `REJECTED` articles (viewing Admin's `RejectReason`), or delete unpublished own posts.

**Field Description**

| Field Name | Description |
|---|---|
| Post Editor Form (`CNT-02`, `CNT-03`) | Fields: `Title` (required), `Slug` (unique), `Summary`, `ThumbnailUrl` (via `CNT-05` image uploader), `Content` (required), and target action ("Save Draft" → `DRAFT` or "Submit for Approval" → `PENDING`). |
| My Posts List (`CNT-01`, `CNT-04`) | Displays title, status badge, `RejectReason` (if rejected), `UpdatedAt`, Edit button, and Delete button (restricted to unpublished own posts for `Barber`/`Staff`). |

---

##### 9.1.2 Blog Approval Queue (`SCR-36` — `/console/blog/approval`)

**Owner:** ManhNT (Member 5) — Chain configuration, policy, violations, content & reports (+ Auth)
> **[SCREENSHOT PLACEHOLDER — `SCR-36` Blog Approval Queue (`pbs-fe`)]**

This screen allows `Admin` to (`UC-38`, `CNT-01`, `CNT-03`, `CNT-04`):
- Review all submitted articles, publish approved posts (`PUBLISHED`, evicting `CAT-05`/`CAT-06` caches), reject posts with a mandatory reason (`REJECT_REASON_REQUIRED`), or delete any post.

**Field Description**

| Field Name | Description |
|---|---|
| Status Filter & Post List | Filters by `PENDING`, `PUBLISHED`, `REJECTED`, `DRAFT`; shows title, author, date, preview drawer. |
| Moderation Actions (`CNT-03`, `REVIEW`) | "Approve & Publish" button; "Reject" button requiring non-empty `RejectReason`; "Delete" button (`CNT-04`). |

---

#### 9.2 Notifications & Internal Profile (`UC-06`, `UC-39`)

##### 9.2.1 Notifications Center (`SCR-37` — `/console/notifications`)

**Owner:** MinhNT (Member 1) — Booking & customer self-service
> **[SCREENSHOT PLACEHOLDER — `SCR-37` Notifications Center (`pbs-fe`)]**

This screen allows any authenticated internal user to (`UC-39`, `UC-50`, `CNT-06`, `CNT-07`):
- Open notifications from a dedicated **Notifications** item at the top of the console menu, which shows the unread count in a yellow badge (hidden when there is nothing unread, "99+" above 99).
- View personal in-app notifications (barber assignments, roster publications, shift-swap/leave outcomes, blog review decisions, customer reports for Admin `CUSTOMER_REPORT`, report results for the reporter `CUSTOMER_REPORT_REVIEWED`) and mark individual or all notifications as read.

**Field Description**

| Field Name | Description |
|---|---|
| Unread Counter & "Mark All Read" Button | Displays unread count; button calls `PATCH /api/v1/notifications/read` (`{ all: true }`). |
| Notifications Feed | Lists `Title`, `Body`, `Type`, `CreatedAt`, unread dot, and click-to-mark-read (`{ notificationId }`). |
| Inline Links | Gold, underlined hyperlinks inside a notification (e.g. "Xem báo cáo →" on `CUSTOMER_REPORT` opens `SCR-51?tab=reports`). |

---

##### 9.2.2 Console Profile (`SCR-38` — `/console/profile`)

**Owner:** MinhNT (Member 1) — Booking & customer self-service
> **[SCREENSHOT PLACEHOLDER — `SCR-38` Console Profile (`pbs-fe`)]**

This screen allows internal staff (`Barber`, `Staff`, `BM`, `Admin`) to (`UC-06`, `AUTH-06`, `AUTH-07`):
- View assigned role and branch, update full name and avatar, and change password (`currentPassword` + `newPassword`).

**Field Description**

| Field Name | Description |
|---|---|
| Account Info Header | Read-only `Role`, `BranchName` (or *"All Branches"* for Admin), `MobilePhone`, `Email`. |
| Profile & Password Form | Editable `fullName`, `avatarUrl`, and optional `currentPassword` + `newPassword` (≥ 6 chars); submits `PATCH /api/v1/auth/me`. |

---

### 10. Management Dashboard & Analytics Reports

#### 10.1 Executive Dashboard & Three Time-Anchor Reports (`UC-41`)

##### 10.1.1 Management Dashboard (`SCR-39` — `/console/dashboard`)

**Owner:** ManhNT (Member 5) — Chain configuration, policy, violations, content & reports (+ Auth)
> **[SCREENSHOT PLACEHOLDER — `SCR-39` Management Dashboard (`pbs-fe`)]**

This landing screen for `Branch Manager` (own branch) and `Admin` (chain-wide or filtered branch) provides (`UC-41`, `RPT-01?type=dashboard`):
- Live KPI summary cards for today, current week, and current month (total bookings, completed rate, revenue, cashflow, pending approvals, low-stock count).

**Field Description**

| Field Name | Description |
|---|---|
| Scope Filter | Branch selector (`ADMIN` only; `BM` locked to JWT `BranchId`) and period quick-selector. |
| KPI Summary Cards & Quick Links | Displays booking counts, revenue, cash vs. PayOS totals, and deep links to `SCR-40`, `SCR-41`, `SCR-42`, and `SCR-25`. |

---

##### 10.1.2 Cashflow Report (`SCR-40` — `/console/reports/cashflow`)

**Owner:** ManhNT (Member 5) — Chain configuration, policy, violations, content & reports (+ Auth)
> **[SCREENSHOT PLACEHOLDER — `SCR-40` Cashflow Report (`pbs-fe`)]**

This screen allows `BM` and `Admin` to (`UC-41`, `RPT-01?type=cashflow`):
- Reconcile physical cash drawer vs. PayOS VietQR inflows strictly anchored to **`Payments.PaidAt`** and `BranchId` (zero cross-table drift, max 365-day range).

**Field Description**

| Field Name | Description |
|---|---|
| Filter Bar | `fromDate`, `toDate` (`<= 365` days), optional `branchId` (`ADMIN`). |
| Cashflow Breakdown Cards & Table | Displays total `CASH`, total `PAYOS`, split by `Purpose` (`BOOKING` vs. `POS`), and daily reconciliation rows. |

---

##### 10.1.3 Revenue & COGS Report (`SCR-41` — `/console/reports/revenue`)

**Owner:** ManhNT (Member 5) — Chain configuration, policy, violations, content & reports (+ Auth)
> **[SCREENSHOT PLACEHOLDER — `SCR-41` Revenue & COGS Report (`pbs-fe`)]**

This screen allows `BM` and `Admin` to (`UC-41`, `RPT-01?type=revenue`):
- Analyze service revenue, retail/lounge revenue, COGS (`OrderItems.UnitCost`), gross profit, Barber commissions, and voucher discounts anchored to **`Bookings.CompletedAt`** and **`Orders.CreatedAt`**.

**Field Description**

| Field Name | Description |
|---|---|
| Filter Bar | `fromDate`, `toDate` (`<= 365` days), optional `branchId` (`ADMIN`). |
| Financial Summary & Voucher Audit Table | Displays Service Revenue, Retail Revenue, Total COGS, Gross Profit, Total Commissions, and itemized discounted bookings/orders with `DiscountAmount`, `DiscountReason`, and approver (`DiscountByUserId`). |

---

##### 10.1.4 Barber Productivity Report (`SCR-42` — `/console/reports/productivity`)

**Owner:** ManhNT (Member 5) — Chain configuration, policy, violations, content & reports (+ Auth)
> **[SCREENSHOT PLACEHOLDER — `SCR-42` Barber Productivity Report (`pbs-fe`)]**

This screen allows `BM` and `Admin` to (`UC-41`, `RPT-01?type=productivity`):
- Evaluate per-barber booking volume, completion/no-show counts, snapshotted commissions, and repeat-client `retentionRate` (% of returning clients choosing the same barber ≥ 2 times), anchored to **`Bookings.StartAt`**.

**Field Description**

| Field Name | Description |
|---|---|
| Filter Bar | `fromDate`, `toDate` (`<= 365` days), optional `branchId` (`ADMIN`). |
| Productivity Table | Columns: Barber Name, Tier, Branch, Total Scheduled, Completed, No-Show/Cancelled, Service Revenue, Snapshotted `CommissionAmount`, and `RetentionRate (%)`. |

---

### 11. Chain Administration (Admin Only)

#### 11.1 System Configuration, Master Data & Governance (`UC-42` – `UC-48`)

##### 11.1.1 Admin System Policies (`SCR-43` — `/console/admin/policies`)

**Owner:** ManhNT (Member 5) — Chain configuration, policy, violations, content & reports (+ Auth)
> **[SCREENSHOT PLACEHOLDER — `SCR-43` Admin System Policies (`pbs-fe`)]**

This screen allows `Admin` to (`UC-47`, `ADM-15`, `ADM-16`):
- View and edit all **21 whitelisted `PolicySettings`** keys, immediately evicting `PolicyService` and `CAT-01` caches on save.

**Field Description**

| Field Name | Description |
|---|---|
| Policy Settings Table | Displays `PolicyKey` (read-only), `Description`, editable `PolicyValue` input (validated by type/range), `UpdatedAt`, and "Save Policies" button (`PUT /api/v1/admin/policies`; rejects unknown keys with `INVALID_POLICY_KEY`). |

---

##### 11.1.2 Admin Branches & Closures (`SCR-44` — `/console/admin/branches`)

**Owner:** ManhNT (Member 5) — Chain configuration, policy, violations, content & reports (+ Auth)
> **[SCREENSHOT PLACEHOLDER — `SCR-44` Admin Branches & Closures (`pbs-fe`)]**

This screen allows `Admin` to (`UC-42`, `ADM-01..04`):
- Create, edit, or deactivate branches (auto-initializing zero-stock `BranchInventories` on creation; blocking deactivation if open bookings exist via `BRANCH_HAS_OPEN_BOOKINGS`).
- Schedule branch-specific or chain-wide (`BranchId = NULL`) `BranchClosures` (blocking if open bookings exist via `CLOSURE_HAS_OPEN_BOOKINGS`) and delete future unstarted closures.

**Field Description**

| Field Name | Description |
|---|---|
| Branch Upsert Form (`ADM-02`) | Fields: `Code` (unique → `BRANCH_CODE_EXISTS`), `Name`, `Address`, `Phone`, `OpenTime`, `CloseTime` (`CloseTime > OpenTime` → `INVALID_OPERATING_HOURS`), `IsActive`. |
| Branch Closures Panel (`ADM-03`, `ADM-04`) | Fields: `BranchId` (optional; blank = all branches), `ClosureDate`, `ClosureEndDate` (`>= ClosureDate`), `Reason`; Delete button disabled once closure has started (`CLOSURE_ALREADY_STARTED`). |

---

##### 11.1.3 Admin Categories (`SCR-45` — `/console/admin/categories`)

**Owner:** ThanhDT (Member 3) — Catalog, inventory, POS & PayOS payments
> **[SCREENSHOT PLACEHOLDER — `SCR-45` Admin Categories (`pbs-fe`)]**

This screen allows `Admin` to (`UC-43`, `ADM-05`, `ADM-06`):
- Create, update, reorder (`DisplayOrder`), or hide `SERVICE` and `PRODUCT` categories, evicting `CAT-01` cache.

**Field Description**

| Field Name | Description |
|---|---|
| Category Table & Upsert Modal | Fields: `Type` (`SERVICE` / `PRODUCT`), `Name` (required), `DisplayOrder` (integer), `IsActive` toggle. |

---

##### 11.1.4 Admin Services Catalog (`SCR-46` — `/console/admin/catalog`)

**Owner:** ThanhDT (Member 3) — Catalog, inventory, POS & PayOS payments
> **[SCREENSHOT PLACEHOLDER — `SCR-46` Admin Services Catalog (`pbs-fe`)]**

This screen allows `Admin` to (`UC-43`, `ADM-07`, `ADM-08`, `CNT-05`):
- Manage all grooming services enforcing `DurationMinutes > 0` as an exact multiple of 20 minutes (`INVALID_SERVICE_DURATION`) and configuring the `HasChemical` safety flag.

**Field Description**

| Field Name | Description |
|---|---|
| Service Table & Upsert Form | Fields: `CategoryId` (`SERVICE`), `Name`, `Description`, `ImageUrl` (`CNT-05`), `DurationMinutes` (positive multiple of 20), `Price` (`>= 0`), `HasChemical` checkbox, `IsActive` toggle. |

---

##### 11.1.5 Admin Products Catalog (`SCR-47` — `/console/admin/products`)

**Owner:** ThanhDT (Member 3) — Catalog, inventory, POS & PayOS payments
> **[SCREENSHOT PLACEHOLDER — `SCR-47` Admin Products Catalog (`pbs-fe`)]**

This screen allows `Admin` to (`UC-43`, `ADM-09`, `ADM-10`, `CNT-05`):
- Manage retail grooming and Lounge products (including `CostPrice`, `RequiresAge18`, `IsPreorderable`), auto-initializing zero-stock `BranchInventories` rows for all active branches on creation.

**Field Description**

| Field Name | Description |
|---|---|
| Product Table & Upsert Form | Fields: `CategoryId` (`PRODUCT`), `Sku` (unique), `Name`, `Description`, `ImageUrl`, `UnitPrice` (`>= 0`), `CostPrice` (`>= 0`), `RequiresAge18` checkbox, `IsPreorderable` checkbox, `IsActive` toggle. |

---

##### 11.1.6 Admin Team & Barber Skills (`SCR-48` — `/console/admin/team`)

**Owner:** BinhDG (Member 4) — HR: team, rosters, attendance & leave
> **[SCREENSHOT PLACEHOLDER — `SCR-48` Admin Team & Barber Skills (`pbs-fe`)]**

This screen allows `Admin` to (`UC-45`, `ADM-12`, `ADM-13`):
- Create and update internal accounts (`BARBER`, `STAFF`, `BRANCH_MANAGER`, `ADMIN`), transfer staff between branches, configure `Barber.TierLevel`, `Barber.IsWorking`, and `BarberServices` skills, while enforcing Single-Admin self-protection (`ADMIN_SELF_MODIFICATION_FORBIDDEN`) and open-booking/capacity guards (`BARBER_HAS_OPEN_BOOKINGS`, `BARBER_REMOVAL_EXCEEDS_CAPACITY`).

**Field Description**

| Field Name | Description |
|---|---|
| Filter Bar & Team Table | Filters by `branchId` and `role`; displays `FullName`, `MobilePhone`, `Email`, `Role`, `BranchName`, `TierLevel`, `IsWorking`, `IsActive`. |
| Team Member Upsert Modal (`ADM-13`) | Fields: `FullName`, `MobilePhone`, `Email`, `Password` (on create), `Role`, `BranchId`, `IsActive`; when `Role = BARBER`: `TierLevel` (`JUNIOR`/`SENIOR`/`MASTER`), `Bio`, `IsWorking`, and multi-select `ServiceIds` (`BarberServices`). |

---

##### 11.1.7 Admin Shifts (`SCR-49` — `/console/admin/shifts`)

**Owner:** BinhDG (Member 4) — HR: team, rosters, attendance & leave
> **[SCREENSHOT PLACEHOLDER — `SCR-49` Admin Shifts (`pbs-fe`)]**

This screen allows `Admin` to (`UC-44`, `HR-01?view=shifts`, `ADM-11`):
- Create, edit, and deactivate chain-wide shift templates (`StartTime < EndTime` → `INVALID_SHIFT_TIME`).

**Field Description**

| Field Name | Description |
|---|---|
| Shifts Table & Upsert Form | Fields: `Name` (required), `StartTime` (`HH:mm`), `EndTime` (`HH:mm`, strictly `> StartTime`), `IsActive` toggle. |

---

##### 11.1.8 Admin Cancel Reasons (`SCR-50` — `/console/admin/cancel-reasons`)

**Owner:** ManhNT (Member 5) — Chain configuration, policy, violations, content & reports (+ Auth)
> **[SCREENSHOT PLACEHOLDER — `SCR-50` Admin Cancel Reasons (`pbs-fe`)]**

This screen allows `Admin` to (`UC-46`, `CAT-01`, `ADM-14`):
- Manage standardized cancellation reasons controlling `ApplicableTo` (`CUSTOMER`/`SHOP`/`BOTH`) and whether usage logs a violation (`HasViolation`).

**Field Description**

| Field Name | Description |
|---|---|
| Cancel Reasons Table & Upsert Form | Fields: `Code` (unique → `CANCEL_REASON_CODE_EXISTS`), `Label` (required), `ApplicableTo` dropdown, `HasViolation` checkbox, `IsActive` toggle. |

---

##### 11.1.9 Admin Violations, Blocks & Staff Reports (`SCR-51` — `/console/admin/violations`)

**Owner:** ManhNT (Member 5) — Chain configuration, policy, violations, content & reports (+ Auth)
> **[SCREENSHOT PLACEHOLDER — `SCR-51` Admin Violations & Blocks (`pbs-fe`)]**

This screen allows `Admin` to (`UC-48`, `UC-50`, `ADM-17`, `ADM-18`, `ADM-19`, `ADM-20`):
- Audit chain-wide customer violations and manually blocked accounts.
- Excuse a violation (`EXCUSE`, mandatory reason) with automatic recalculation of the 90-day window and auto-unblock if unexcused violations drop below `BLOCK_VIOLATION_THRESHOLD (2)`.
- Manually set or clear `Customers.BlockedUntilAt` (`SET_BLOCK`). PBS never blocks automatically; a block only stops self-service online booking (`CUSTOMER_BLOCKED`).
- Review Staff/BM customer reports on the "Staff reports" tab (`?tab=reports`): approve (adds a `STAFF_REPORT` violation, optional 1–365 day block) or reject with a note.

**Field Description**

| Field Name | Description |
|---|---|
| Violations Table (`ADM-17`) | Displays `ViolationId`, customer name & phone, `BookingCode`, `ViolationType` (`NO_SHOW` / `LATE_CANCEL` / `ABUSE_CANCEL` / `STAFF_REPORT`), `CreatedAt`, `IsExcused`, `ExcusedReason`. |
| "Excuse Violation" Action (`ADM-18`) | Requires `Reason`; marks `IsExcused = true` (`ALREADY_EXCUSED` if already excused) and clears `BlockedUntilAt` when below threshold. |
| Blocked Customers Panel (`ADM-18`) | Lists customers with active `BlockedUntilAt` and provides "Manual Block / Unblock" (`SET_BLOCK`) controls with mandatory reason. |
| Tabs | "Violations" and "Staff reports"; the second tab title shows the number of `PENDING` reports. |
| Reports Filter (`ADM-19`) | Status (`PENDING` default, `APPROVED`, `REJECTED`, `ALL`) and branch; up to 300 newest reports. |
| Reports Table (`ADM-19`) | Customer name & phone, branch, reporter, reason, description, linked `BookingCode`, `CreatedAt`, status, reviewer and review note. |
| "Approve" Action (`ADM-20`) | Optional `ReviewNote` and optional `BlockDays` (1–365); creates the `STAFF_REPORT` violation, extends `BlockedUntilAt` to `MAX(current, now + BlockDays)`, notifies the reporter. |
| "Reject" Action (`ADM-20`) | `ReviewNote` required (`REVIEW_NOTE_REQUIRED`); notifies the reporter; already processed reports return `REPORT_NOT_PENDING`. |
