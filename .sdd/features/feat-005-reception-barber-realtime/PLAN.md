# PLAN.md — `feat-005-reception-barber-realtime` (Phase 4: Reception Board, Lounge Queue, Chemical Alert, Early Pull-Up, Branch Ops, SignalR, Violations & Customer Reports — API v2.4)

> **Feature Slug:** `feat-005-reception-barber-realtime`
> **Spec Reference:** `.sdd/features/feat-005-reception-barber-realtime/SPEC.md` (`v2.2.0` — `DRAFT — PENDING HUMAN REVIEW`)
> **Architecture Profile:** `.sdd/architecture-profile.md` (`v1.0.0` — `APPROVED` on `2026-12-09T00:33:13+07:00`)
> **Status:** `DRAFT (PENDING HUMAN REVIEW)`
> **Updated At:** 2026-12-17

---

## 1. Architecture Profile Reference & Verified Commands

- **Profile:** `.sdd/architecture-profile.md` (`v1.0.0`, `APPROVED`).
- **Approved Bindings Used:**
  - **BE:** `.NET 8 LTS` (`net8.0`), 1-project Feature Slice (`pbs-be/Pbs.Api`), EF Core (`Microsoft.EntityFrameworkCore.SqlServer`), SignalR in-memory (`/hubs/reception`), `BackgroundService` (`MinuteCronWorker`), `IMemoryCache`, `AddResponseCompression`, `PolicyService`, `xUnit` (`pbs-be/Pbs.Tests`).
  - **FE:** React 19 + TypeScript + Vite (`pbs-fe`), pure CSS Modules ("The Dark Room", zero transitions/animations), TanStack Query, `@microsoft/signalr`, Ponytail lite-code (~400 lines/file, smallest complete change, zero unnecessary wrappers).
  - **DB:** Existing `PhantomBarberDb` V4.3 (29 tables, zero new schema changes in Phase 4).
- **Verified Commands (`ENG-03`):** `dotnet build pbs-be/Pbs.sln`, `dotnet test pbs-be/Pbs.sln`, `npm run lint`, `npx tsc --noEmit`, `npm run build` (`pbs-fe`).

---

## 2. Architectural Approach (API v2.1 + Ponytail Lite-Code)

### 2.1. Backend (`pbs-be/Pbs.Api/`) — 9 REST Endpoints + 1 SignalR Hub + 60s Worker
1. **SignalR Hub (`Hubs/ReceptionHub.cs` — `HUB-01`) & 60s Cron (`Jobs/MinuteCronWorker.cs`):**
   - `HUB-01` joins `user:{UserId}` & `branch:{BranchId}` (`JoinBranch` for `ADMIN`), reads `access_token` from query string.
   - `MinuteCronWorker` runs every 60s (with public `RunCycleAsync` for tests): auto-unblocks `BlockedUntilAt <= NOW`, emits deduplicated `ReceptionAlert`, never auto-cancels.
   - `BookingService` (`BOOK-02`, `BOOK-05`) and `ReceptionService` (`REC-04`, `REC-05`, `REC-07`) push SignalR events strictly after DB Tx commit.
2. **Reception & Barber Slice (`Features/Reception/` — `REC-01..07`):**
   - `ReceptionDtos.cs` (~200 lines): internal DTOs with `PreOrderDto`, `ChemicalSafetyAlert`, `AllergyTags`/`AllergyNote`, `EarlyPullUpSuggestionDto`, `HandoverNoteDto`, `PatchConsoleBookingRequest` (12 actions), `BranchOpsRequest` (`PAUSE_WALKIN`, `SAVE_HANDOVER`, `ACK_HANDOVER`).
   - `ReceptionQueryService.cs` (~350 lines):
     - `REC-01` (`GET /console/board`, `AsNoTracking()` + DTO projection): role-based dispatch. For `STAFF`/`BM`/`ADMIN`, computes 4 tabs + `preOrder` + `chemicalSafetyAlert` + `earlyPullUpSuggestions` (matching free working barbers to `CHECKED_IN` bookings by `BarberServices`, preferred barber first, then oldest `CheckedInAt`) + `walkInPaused` + `handoverNote`. For `BARBER`, returns own schedule with `chemicalSafetyAlert` & `allergyTags`/`allergyNote`.
     - `REC-02` (`GET /console/bookings`), `REC-03` (`GET /console/bookings/{id}` with 3–5 chain-wide `BarberNote`s, `preOrder`, `chemicalSafetyAlert`/`allergy*`), `REC-06` (`GET /console/customers` with `allergyTags`/`allergyNote`).
   - `ReceptionService.cs` (~390 lines):
     - `REC-04` (`POST /console/bookings`): blocks when `Branches.WalkInPausedDate == Today` (`409 WALKIN_PAUSED`).
     - `REC-05` (`PATCH /console/bookings/{id}`): explicit per-action RBAC matrix across all **12 actions** (`CONFIRM`, `REJECT`, `CHECK_IN`, `ASSIGN_BARBER`, `START`, `UPDATE_SERVICES`, `MARK_LOUNGE_SERVED`, `UPDATE_PREORDER`, `RESCHEDULE_BY_SHOP`, `NO_SHOW`, `CANCEL_BY_SHOP`, `UPDATE_NOTE`). Shared 5-line helper `CancelAttachedPreOrderAsync` called by `REJECT`, `NO_SHOW`, `CANCEL_BY_SHOP`.
     - `REC-07` (`PATCH /console/branch-ops`): per-action RBAC for `PAUSE_WALKIN` (`BM`/`ADMIN`), `SAVE_HANDOVER` (`STAFF`/`BM`), `ACK_HANDOVER` (`STAFF`/`BM`), broadcasting `ReceptionBoardChanged` after commit.
   - `ReceptionController.cs` (~120 lines): Thin controller with `// API_ID: REC-01..07`.
3. **Admin Violations Slice (`Features/Admin/` — `ADM-17..18`):**
   - `AdminViolationService.cs` & `AdminViolationsController.cs`: `ADM-17` list + `ADM-18` `EXCUSE`/`SET_BLOCK`.

### 2.2. Frontend (`pbs-fe/`) — Ponytail (~400 Lines/File) + CSS Modules
- `src/api/reception.api.ts` (`// API_ID: REC-01..07`), `src/api/admin.api.ts` (`// API_ID: ADM-17..18`), `src/hooks/useSignalRReception.ts` (`// API_ID: HUB-01`).
- `/console/reception` (`useReceptionPage.ts`, `ReceptionPage.tsx`, `ReceptionModals.tsx`, `ReceptionPage.module.css`):
  - Pinned Shift Handover banner (`SAVE_HANDOVER` / `ACK_HANDOVER`), `Pause Walk-in` toggle (`BM`/`ADMIN`, disables Walk-in button when active), Early Pull-Up highlight strip with manual *"Lên ghế ngay"* button (`REC-05 START`), 4-tab board with red `Chemical Safety Alert` badges and Lounge Prep Queue controls (`MARK_LOUNGE_SERVED`, `UPDATE_PREORDER`, 18+ badge).
- `/console/bookings/:id` (`ConsoleBookingDetailPage.tsx`): red `Chemical Safety Alert` banner, `preOrder` breakdown, 3–5 chain-wide `BarberNote` history, 24h-guarded `BarberNote` editor.
- `/console/barber/today` & `/console/barber/calendar` (`BarberSchedulePages.tsx`): red `Chemical Safety Alert` badge on cards.
- `/console/admin/violations` (`AdminViolationsPage.tsx`): `ADM-17..18`.

---

## 3. Components, Ownership & Exact File Paths

| Component | Layer / Role | Responsibility | File Path |
| :--- | :--- | :--- | :--- |
| SignalR Hub & Cron | BE Realtime & Worker | `HUB-01` (`/hubs/reception`), `MinuteCronWorker` (60s), `BookingService` SignalR hookup | `pbs-be/Pbs.Api/Hubs/ReceptionHub.cs`<br>`pbs-be/Pbs.Api/Jobs/MinuteCronWorker.cs`<br>`pbs-be/Pbs.Api/Features/Bookings/BookingService.cs` |
| Reception Slice | BE Feature Slice | `REC-01..07` DTOs, Query Service (Lounge, Chemical Alert, Early Pull-Up, Handover), Command Service (12-action `REC-05` + `REC-07` + `REC-04` pause check), Controller | `pbs-be/Pbs.Api/Features/Reception/ReceptionDtos.cs`<br>`pbs-be/Pbs.Api/Features/Reception/ReceptionQueryService.cs`<br>`pbs-be/Pbs.Api/Features/Reception/ReceptionService.cs`<br>`pbs-be/Pbs.Api/Features/Reception/ReceptionController.cs` |
| Admin Violations & Customer Reports | BE Feature Slice | `ADM-17..20`: list violations, `EXCUSE`/`SET_BLOCK`, `GET/PATCH /admin/customer-reports` (`APPROVE` -> `STAFF_REPORT` + optional `blockDays`, `REJECT` + mandatory `reviewNote`) | `pbs-be/Pbs.Api/Features/Admin/AdminViolationService.cs`<br>`pbs-be/Pbs.Api/Features/Admin/AdminViolationsController.cs` |
| Host DI & Tests | BE Host + xUnit | Wire SignalR/Cron/Services in `Program.cs`; focused tests in `Phase4ReceptionTests.cs` & `Phase8CustomerReportTests.cs` (6 tests, incl. `NO_SHOW` snake_case) | `pbs-be/Pbs.Api/Program.cs`<br>`pbs-be/Pbs.Tests/Phase4ReceptionTests.cs`<br>`pbs-be/Pbs.Tests/Phase8CustomerReportTests.cs` |
| FE API & SignalR | FE API Boundary | `reception.api.ts` (`REC-01..08`), `admin.api.ts` (`ADM-17..20`), `useSignalRReception.ts` (`HUB-01`) | `pbs-fe/src/types/reception.ts`<br>`pbs-fe/src/api/reception.api.ts`<br>`pbs-fe/src/hooks/useSignalRReception.ts`<br>`pbs-fe/src/types/admin.ts`<br>`pbs-fe/src/api/admin.api.ts` |
| FE Reception Console | FE Feature UI | `/console/reception` (4 tabs, Lounge queue, Chemical Alert, Early Pull-Up, Handover, Pause Walk-in, modals) | `pbs-fe/src/features/reception/useReceptionPage.ts`<br>`pbs-fe/src/features/reception/ReceptionPage.tsx`<br>`pbs-fe/src/features/reception/ReceptionModals.tsx`<br>`pbs-fe/src/features/reception/ReceptionPage.module.css` |
| FE Detail, Barber & Violations | FE Feature UI + Nav | `/console/bookings/:id`, `/console/barber/*`, `/console/admin/violations`, `router.tsx`, `Layouts.tsx` | `pbs-fe/src/features/console-booking/ConsoleBookingDetailPage.tsx`<br>`pbs-fe/src/features/console-booking/ConsoleBookingDetailPage.module.css`<br>`pbs-fe/src/features/barber/BarberSchedulePages.tsx`<br>`pbs-fe/src/features/barber/BarberSchedulePages.module.css`<br>`pbs-fe/src/features/admin/AdminViolationsPage.tsx`<br>`pbs-fe/src/router.tsx`<br>`pbs-fe/src/layouts/Layouts.tsx` |

---

## 4. Risks & Mitigations

| # | Risk Category | Risk Description | Mitigation |
| :--- | :--- | :--- | :--- |
| 1 | **Per-Action RBAC Drift (`REC-05`/`REC-07`)** | Unauthorized role triggers restricted action (e.g., `STAFF` calling `PAUSE_WALKIN` or `UPDATE_NOTE`). | Explicit `switch (req.Action)` RBAC guard at top of `PatchBookingAsync` & `PatchBranchOpsAsync`; covered in `Phase4ReceptionTests.cs`. |
| 2 | **Auto-Starting Early Pull-Up** | System mutates `CHECKED_IN -> IN_PROGRESS` automatically. | `earlyPullUpSuggestions` is computed in read-only `REC-01` (`AsNoTracking()`); state change happens exclusively via manual `REC-05 (START)`. |
| 3 | **Orphaned Pre-order on Cancellation** | Booking rejected/no-show/cancelled leaves `Orders` in `PREORDER_PENDING`. | Shared `CancelAttachedPreOrderAsync` executes inside the same DB Tx for `REJECT`, `NO_SHOW`, `CANCEL_BY_SHOP`. |
| 4 | **`ReceptionService.cs` File Bloat** | 12 actions + `REC-04` + `REC-07` exceeding ~400 lines. | Keep each action handler concise (10–25 lines) with zero wrapper classes; split `REC-07` into `ReceptionQueryService` or a tiny static helper only if `ReceptionService.cs` exceeds ~400 lines. |

---

## 5. Planning DoD

- [x] Khớp 100% `SPEC.md` `v2.1.0`, `docs/BUSINESS_SPEC_V4.3.md`, và `docs/API_REGISTRY.md` `v2.1.0` (`REC-01..07`, `HUB-01`, `ADM-17..18`).
- [x] Tuân thủ Ponytail lite-code (~400 dòng/file, không abstraction thừa).
- [x] `TASKS.md` đã được tái sinh ở trạng thái `DRAFT (PENDING HUMAN REVIEW)` khớp `v2.1.0`.
- [ ] `Human Final Review` đạt `APPROVED`.

---

## AI Agent Recommendation
- Status: PENDING HUMAN REVIEW
- Scope: `.sdd/features/feat-005-reception-barber-realtime/PLAN.md` (`v2.2.0` — Merged `plans/261217-staff-report-customer-violation/`, `REC-01..08`, `ADM-17..20`)
- Recommendation: Human Director approve `PLAN.md` `v2.2.0`.
- Evidence: `pbs-be/Pbs.Api/Features/Reception/`, `Features/Admin/AdminViolation*`, `Phase8CustomerReportTests.cs`, `plans/261217-staff-report-customer-violation/plan.md`.
- Required human decision: Approve `PLAN.md` `v2.2.0` via `/sdd-review`.

## Human Final Review
- Status: APPROVED
- Decision: Phê duyệt đồng bộ v2.2.0 (REC-01..08, ADM-17..20, HUB-01, ghép plan báo cáo khách vi phạm STAFF_REPORT).
- Reviewer: Nam, Human Director
- Reviewed at: 2026-12-17T14:20:15+07:00
- Follow-up: Dùng PLAN.md đã duyệt để đối chiếu TASKS.md và mã nguồn.
