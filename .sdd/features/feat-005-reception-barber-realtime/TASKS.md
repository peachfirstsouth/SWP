# TASKS.md — `feat-005-reception-barber-realtime` (Phase 4: Reception Board, Lounge Queue, Chemical Alert, Early Pull-Up, Branch Ops, SignalR, Violations & Customer Reports — API v2.4)

> **Feature Slug:** `feat-005-reception-barber-realtime`
> **Spec Reference:** `.sdd/features/feat-005-reception-barber-realtime/SPEC.md` (`v2.2.0` — `DRAFT — PENDING HUMAN REVIEW`)
> **Plan Reference:** `.sdd/features/feat-005-reception-barber-realtime/PLAN.md` (`v2.2.0` — `DRAFT — PENDING HUMAN REVIEW`)
> **Architecture Profile:** `.sdd/architecture-profile.md` (`v1.0.0` — `APPROVED`)
> **Status:** `DRAFT (PENDING HUMAN REVIEW)`
> **Updated At:** 2026-12-17

---

## Task Execution Overview

| Task ID | Title | Layer / Binding | Dependencies (`blockedBy`) | Status |
| :--- | :--- | :--- | :--- | :--- |
| `TASK-001` | SignalR Hub (`HUB-01`), `MinuteCronWorker` (60s), `Program.cs` Wiring & `BookingService` SignalR Hookup | BE Realtime & Worker (`.NET 8`, SignalR, `BackgroundService`, `IMemoryCache`) | `[]` | `DONE` |
| `TASK-002` | Reception & Barber Slice (`REC-01..07`: Board/Lounge/Chemical/Early Pull-Up, Walk-in Pause, 12-action `REC-05`, `REC-07` Branch Ops) | BE Feature Slice (`.NET 8`, EF Core, DB Tx, `SlotCalculator`) | `[TASK-001]` | `DONE` |
| `TASK-003` | Admin Violations (`ADM-17..18`) & Focused Backend Tests (`Phase4ReceptionTests.cs`) | BE Feature Slice + Test (`xUnit`) | `[TASK-002]` | `DONE` |
| `TASK-004` | FE `reception.api.ts` (`REC-01..07`), `useSignalRReception.ts` (`HUB-01`) & `/console/reception` (Lounge Queue, Chemical Alert, Early Pull-Up, Handover, Pause Walk-in) | FE API + Realtime + UI (React 19, TS, CSS Modules, TanStack Query) | `[TASK-002]` | `DONE` |
| `TASK-005` | FE `/console/bookings/:id`, `/console/barber/*`, `/console/admin/violations`, Router/Nav Wiring & Full Verification Gate | FE Feature UI + Verification Gate | `[TASK-003, TASK-004]` | `DONE` |
| `TASK-006` | *(Merged `plans/261217-staff-report-customer-violation/`)* Fix UPPER_SNAKE_CASE violation codes, add `REC-08` & `ADM-19..20` (`CustomerReports`), FE report modal + Admin review tab, `Phase8CustomerReportTests.cs` (6 tests) | BE + FE + xUnit | `[TASK-005]` | `DONE` |

---

## Detailed Task Breakdown (Ponytail: ~400 lines/file, smallest complete change, zero unnecessary wrappers)

### `TASK-001`: SignalR Hub (`HUB-01`), `MinuteCronWorker` (60s), `Program.cs` Wiring & `BookingService` SignalR Hookup
- **Owner:** Backend Engineer (Agent)
- **Architecture Layer:** Realtime Hub + Background Worker + Host Configuration
- **Profile Binding:** `.NET 8 LTS`, ASP.NET Core SignalR in-memory, `BackgroundService`, `IMemoryCache`
- **Dependencies:** `blockedBy: []`
- **Requirements:** `@ears .sdd/features/feat-005-reception-barber-realtime/SPEC.md#REQ-011`, `#REQ-012`
- **File Boundary:**
  - `pbs-be/Pbs.Api/Hubs/ReceptionHub.cs` (~90 lines): `// API_ID: HUB-01`, `user:{UserId}`, `branch:{BranchId}`, `JoinBranch` (`ADMIN`), thin `IReceptionNotifier`.
  - `pbs-be/Pbs.Api/Jobs/MinuteCronWorker.cs` (~140 lines): 60s `PeriodicTimer` + `RunCycleAsync` (auto-unblock `BlockedUntilAt <= NOW`, deduplicated `ReceptionAlert`, never auto-cancel).
  - `pbs-be/Pbs.Api/Features/Bookings/BookingService.cs`: null-safe post-commit SignalR pushes on `BOOK-02` & `BOOK-05`.
  - `pbs-be/Pbs.Api/Program.cs`: `AddSignalR()`, JWT `access_token` query handler, `AddHostedService<MinuteCronWorker>()`, `MapHub<ReceptionHub>("/hubs/reception")`.
- **Verification Command:**
  ```powershell
  dotnet build C:\Nam\PBS\pbs-be\Pbs.sln
  ```

### `TASK-002`: Reception & Barber Slice (`REC-01..07`)
- **Owner:** Backend Engineer (Agent)
- **Architecture Layer:** Contract DTOs + Query/Command Services + Thin Controller
- **Profile Binding:** `.NET 8 LTS`, EF Core `AsNoTracking()` + `BeginTransactionAsync`, `SlotCalculator`, `PolicyService`
- **Dependencies:** `blockedBy: [TASK-001]`
- **Requirements:** `@ears .sdd/features/feat-005-reception-barber-realtime/SPEC.md#REQ-001`..`#REQ-010`
- **File Boundary:**
  - `pbs-be/Pbs.Api/Features/Reception/ReceptionDtos.cs` (~200 lines): DTOs for `REC-01..07` (`PreOrderDto`, `ChemicalSafetyAlert`, `Allergy*`, `EarlyPullUpSuggestionDto`, `HandoverNoteDto`, 12-action `PatchConsoleBookingRequest`, `BranchOpsRequest`).
  - `pbs-be/Pbs.Api/Features/Reception/ReceptionQueryService.cs` (~350 lines): `REC-01` (4-tab board + Lounge queue + `chemicalSafetyAlert` + `earlyPullUpSuggestions` + `walkInPaused` + `handoverNote`, or `BARBER` schedule), `REC-02`, `REC-03` (3–5 chain-wide `BarberNote`s + `preOrder` + `chemicalSafetyAlert`/`allergy*`), `REC-06` (with `allergyTags`/`allergyNote`).
  - `pbs-be/Pbs.Api/Features/Reception/ReceptionService.cs` (~390 lines): `REC-04` (Walk-in blocked when `WalkInPausedDate == Today`), `REC-05` (12 actions with per-action RBAC, including `MARK_LOUNGE_SERVED`, `UPDATE_PREORDER`, and auto-cancel `preOrder` on `REJECT`/`NO_SHOW`/`CANCEL_BY_SHOP`), `REC-07` (`PAUSE_WALKIN`, `SAVE_HANDOVER`, `ACK_HANDOVER`).
  - `pbs-be/Pbs.Api/Features/Reception/ReceptionController.cs` (~120 lines): `// API_ID: REC-01..07`.
  - `pbs-be/Pbs.Api/Program.cs`: register `ReceptionQueryService`, `ReceptionService`.
- **Verification Command:**
  ```powershell
  dotnet build C:\Nam\PBS\pbs-be\Pbs.sln
  ```

### `TASK-003`: Admin Violations (`ADM-17..18`) & Focused Backend Tests (`Phase4ReceptionTests.cs`)
- **Owner:** Backend Engineer (Agent)
- **Architecture Layer:** Admin Feature Slice + Test (`xUnit`)
- **Profile Binding:** `.NET 8 LTS`, EF Core, `xUnit` (`pbs-be/Pbs.Tests`)
- **Dependencies:** `blockedBy: [TASK-002]`
- **Requirements:** `@ears .sdd/features/feat-005-reception-barber-realtime/SPEC.md#REQ-013`, `#AC-01`..`#AC-04`
- **File Boundary:**
  - `pbs-be/Pbs.Api/Features/Admin/AdminViolationService.cs` & `AdminViolationsController.cs` (`// API_ID: ADM-17..18`).
  - `pbs-be/Pbs.Tests/Phase4ReceptionTests.cs` (~320 lines — 1 small test per non-trivial logic):
    1. `REC-05` Lounge (`MARK_LOUNGE_SERVED`, `UPDATE_PREORDER` recalculation/cancel) & auto-cancel `preOrder` on `REJECT`/`NO_SHOW`/`CANCEL_BY_SHOP`.
    2. `REC-07` (`PAUSE_WALKIN` RBAC + blocks `REC-04` with `409 WALKIN_PAUSED`; `SAVE_HANDOVER` + `ACK_HANDOVER`).
    3. `REC-01`/`REC-03`/`REC-06`: `chemicalSafetyAlert` + `allergyTags`/`allergyNote`, read-only `earlyPullUpSuggestions` (never auto-starts).
    4. `REC-05` per-action RBAC & `BarberNote` 24h lock (`403` wrong role/barber, `409 BARBER_NOTE_LOCKED`).
    5. `ADM-18` (`EXCUSE` auto-unblocks, `SET_BLOCK`) & `MinuteCronWorker.RunCycleAsync` (auto-unblock + alert, never auto-cancel).
- **Verification Command:**
  ```powershell
  dotnet test C:\Nam\PBS\pbs-be\Pbs.sln
  ```

### `TASK-004`: FE `reception.api.ts` (`REC-01..07`), `useSignalRReception.ts` & `/console/reception`
- **Owner:** Frontend Engineer (Agent)
- **Architecture Layer:** FE API Boundary + Realtime Hook + Feature UI
- **Profile Binding:** React 19 + TS + Vite, pure CSS Modules ("The Dark Room", zero transitions/animations), TanStack Query, `@microsoft/signalr`, Ponytail (~400 lines/file)
- **Dependencies:** `blockedBy: [TASK-002]`
- **Requirements:** `@ears .sdd/features/feat-005-reception-barber-realtime/SPEC.md#REQ-014`
- **File Boundary:**
  - `pbs-fe/src/types/reception.ts`, `pbs-fe/src/api/reception.api.ts` (`// API_ID: REC-01..07`), `pbs-fe/src/hooks/useSignalRReception.ts` (`// API_ID: HUB-01`).
  - `pbs-fe/src/features/reception/useReceptionPage.ts` (~250 lines), `ReceptionPage.tsx` (~320 lines), `ReceptionModals.tsx` (~320 lines), `ReceptionPage.module.css`: 4-tab board, Lounge Prep Queue (`MARK_LOUNGE_SERVED`, `UPDATE_PREORDER`), red `Chemical Safety Alert` badge, Early Pull-Up highlight with manual confirm button (`REC-05 START`), `Pause Walk-in` toggle, Shift Handover banner (`SAVE`/`ACK`), bell chime + mute.
- **Verification Command:**
  ```powershell
  Set-Location C:\Nam\PBS\pbs-fe; npx tsc --noEmit; npm run lint
  ```

### `TASK-005`: FE `/console/bookings/:id`, `/console/barber/*`, `/console/admin/violations`, Router/Nav Wiring & Full Verification Gate
- **Owner:** Frontend Engineer (Agent)
- **Architecture Layer:** FE Feature UI + Navigation + Full Verification Gate
- **Profile Binding:** React 19 + TS + Vite, pure CSS Modules, Ponytail (~400 lines/file)
- **Dependencies:** `blockedBy: [TASK-003, TASK-004]`
- **Requirements:** `@ears .sdd/features/feat-005-reception-barber-realtime/SPEC.md#REQ-014`
- **File Boundary:**
  - `pbs-fe/src/types/admin.ts` & `pbs-fe/src/api/admin.api.ts` (`// API_ID: ADM-17..18`).
  - `pbs-fe/src/features/console-booking/ConsoleBookingDetailPage.tsx` & `.module.css` (`preOrder`, red `Chemical Safety Alert` banner, 3–5 chain-wide `BarberNote`s, 24h editor).
  - `pbs-fe/src/features/barber/BarberSchedulePages.tsx` & `.module.css` (`REC-01` + `chemicalSafetyAlert`).
  - `pbs-fe/src/features/admin/AdminViolationsPage.tsx` (`ADM-17..18`).
  - `pbs-fe/src/router.tsx` & `pbs-fe/src/layouts/Layouts.tsx`.
- **Verification Command:**
  ```powershell
  dotnet build C:\Nam\PBS\pbs-be\Pbs.sln; dotnet test C:\Nam\PBS\pbs-be\Pbs.sln; Set-Location C:\Nam\PBS\pbs-fe; npm run lint; npx tsc --noEmit; npm run build
  ```

---

## Task Decomposition DoD

- [x] Every task is atomic, dependency-ordered (`blockedBy`), and independently verifiable.
- [x] Every file stays within Ponytail (~400 lines/file, smallest complete change, zero unnecessary wrappers).
- [x] Strictly bounded to `REC-01..07`, `HUB-01`, `ADM-17..18` (`docs/API_REGISTRY.md` `v2.1.0`).
- [x] `Human Final Review` `APPROVED` before `/add-execute --feature=feat-005-reception-barber-realtime`.

---

## AI Agent Recommendation
- Status: PENDING HUMAN REVIEW
- Scope: `.sdd/features/feat-005-reception-barber-realtime/TASKS.md` (`v2.2.0` — `TASK-001..TASK-006`, merged `plans/261217-staff-report-customer-violation/`)
- Recommendation: Human Director approve `TASKS.md` `v2.2.0` reflecting completed implementation (`49` tests pass).
- Evidence: `pbs-be/Pbs.Tests/Phase4ReceptionTests.cs`, `Phase8CustomerReportTests.cs`, `plans/261217-staff-report-customer-violation/plan.md`.
- Required human decision: Approve `TASKS.md` `v2.2.0` via `/sdd-review`.

## Human Final Review
- Status: APPROVED
- Decision: Phê duyệt đồng bộ v2.2.0 (REC-01..08, ADM-17..20, HUB-01, ghép plan báo cáo khách vi phạm STAFF_REPORT).
- Reviewer: Nam, Human Director
- Reviewed at: 2026-12-17T14:20:15+07:00
- Follow-up: Hoàn tất duyệt SDD; chạy /sdd-trace --diff khi cần kiểm tra truy vết.
