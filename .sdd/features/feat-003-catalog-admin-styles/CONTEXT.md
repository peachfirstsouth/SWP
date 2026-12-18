# CONTEXT.md — `feat-003-catalog-admin-styles` (Phase 2: Chain Catalog, Admin Management & Offline AI Face Scan)

> **SRS / SDS / API Registry Alignment (2026-12-18):** SRS `BF-02`, `UC-07..15`, `SCR-01..08, 35..44` · SDS Zone A (`Branches`, `BranchClosures`, `Barbers`) & Zone B (`Categories`, `Services`, `BarberServices`, `Products`, `CancelReasons`) · `API_REGISTRY.md` `v2.4.0`: `CAT-01..06`, `ADM-01..14`, `HR-01`, `CNT-05`.

> **Feature Slug:** `feat-003-catalog-admin-styles`
> **Phase Reference:** Phase 2 — `docs/IMPLEMENTATION_PLAN.md`
> **Architecture Profile:** `.sdd/architecture-profile.md` (`v1.0.0` — `APPROVED` on `2026-12-09T00:33:13+07:00`)
> **API Scope:** `CAT-01..06`, `ADM-01..14`, `HR-01?view=shifts`, `CNT-05` (`docs/API_REGISTRY.md` `v2.4.0`)
> **Status:** `DRAFT (PENDING HUMAN REVIEW)`
> **Updated At:** 2026-12-17

---

## 1. Architecture Profile Preflight

- **Governance & Constraints reviewed:** `CONSTITUTION.md`, `AGENTS.md`, `.sdd/architecture-profile.md` (`v1.0.0 APPROVED`), `.sdd/constraints/{global,business,safety}.md`, `docs/BUSINESS_SPEC_V4.3.md` (§2, §3.5, §4, §4.1, §6, §8.3, §9, §11), `docs/API_REGISTRY.md`, `docs/FRONTEND_STANDARDS.md`.
- **Approved bindings applied to this feature:**
  - Backend: `.NET 8 LTS` (`net8.0`), single-project Modular Monolith Feature Slice (`pbs-be/Pbs.Api`), EF Core (`Microsoft.EntityFrameworkCore.SqlServer`), `DataAnnotations` + manual validation, `BusinessException`, `xUnit` (`pbs-be/Pbs.Tests`, `dotnet build`, `dotnet test`).
  - Frontend: React 19 + TypeScript + Vite (`pbs-fe`), pure CSS Modules ("The Dark Room" design tokens), TanStack Query, Axios (`withCredentials: true`), React Router, `@mediapipe/tasks-vision` offline in `pbs-fe/public/mediapipe/`, `ponytail` mode (~400 lines/file), `ESLint` + `npx tsc --noEmit` + `npm run build`.
  - Database: `PhantomBarberDb` (**32 tables**, **21 `PolicySettings`** per `feat-001` `v2.0.0`; `BranchClosures` supports date range `ClosureDate..ClosureEndDate`).
- **Unknowns / Gaps specific to this feature (surfaced for Human Director):**
  1. **Listing Shifts & Inactive Cancel Reasons on Admin screens:** `docs/API_REGISTRY.md` defines `ADM-16` (`POST /api/v1/admin/shifts`) and `ADM-17` (`PUT /api/v1/admin/shifts/{shiftId}`) without a dedicated `GET /api/v1/admin/shifts`; `HR-01` (`GET /api/v1/rosters/shifts`, `Auth`) is the registered read endpoint for `Shifts` (scheduled in Phase 6). Similarly, `ADM-21`/`ADM-22` mutate `CancelReasons` while `CAT-09` (`GET /api/v1/cancel-reasons`) returns active reasons.
  2. **MediaPipe offline assets in `pbs-fe/public/mediapipe/`:** `@mediapipe/tasks-vision` requires `face_landmarker.task` and WASM runtime files bundled locally under `public/mediapipe/` so `/styles` works with Wi-Fi disabled.
  3. **Static Upload Root Path (`CNT-05`):** Production uses `/var/lib/pbs/uploads` served by Nginx at `/uploads/*`; local dev needs a configurable `Uploads:RootPath` (defaulting to local `uploads/` directory) served via ASP.NET Core static files + Vite `/uploads` proxy.

---

## 2. Problem Statement & Desired Behavior

### 2.1. Business Problem
- Phase 1 delivered the Backend/Frontend skeleton, Authentication (`AUTH-01..08`), and Policy management (`ADM-15..16`), but the system has no public catalog APIs, no chain master-data management screens for `ADMIN`, no static image upload pipeline, and no offline AI hairstyle recommender (`/styles`).
- Without branch, closure, category, service, product, shift, team/barber capability, and cancel-reason management, Phases 3–7 (Booking, Reception, POS, Inventory, Rosters, Reports) cannot operate on real chain data.

### 2.2. Business / User Pain if Implemented Incorrectly
- Allowing non-20-minute service durations breaks the Phase 3 Pre-slotting 20-minute grid (`DurationMinutes > 0 AND DurationMinutes % 20 = 0`).
- Allowing `ADMIN` to close a branch, add a closure date, or deactivate a barber (`IsWorking = 0`) while open bookings exist strands customers and breaks capacity invariants.
- Exposing `Products.CostPrice` on public `/shop` endpoints (`CAT-05`/`CAT-06`) leaks sensitive wholesale margin data.
- Sending customer face photos over the network on `/styles` violates Vietnam Decree 13/2023 biometric privacy rules and the zero-upload offline contract.
- Allowing `ADMIN` to demote or deactivate their own account locks out the sole chain owner.

### 2.3. Desired Behavior
- **Public Catalog (`CAT-01..09`):** Guests and customers browse active branches (with 14-day closures), active services/categories, working barbers with tier and skills, `/shop` products with per-branch stock availability (display-only, no cart, no `CostPrice`), published blog posts, booking config, and cancel reasons.
- **Chain Admin (`ADM-01..22`):** `ADMIN` manages branches (auto-initializing `BranchInventories = 0` on create, blocking deactivation with open bookings), branch closures (blocking on open bookings, deleting only upcoming closures), categories, services (strict 20-minute multiple), products (with `CostPrice`, auto-initializing `BranchInventories = 0`), shifts, team users & barbers (`TierLevel`, `BarberServices`, safe deactivation & self-protection), and cancel reasons (`HasViolation`).
- **Image Uploads (`CNT-05`):** Authorized staff/barber/BM/admin upload `.jpg/.png/.webp` images up to `5MB` into `/uploads` and receive a relative `/uploads/...` URL.
- **Offline AI Face Scan (`/styles`):** Runs 100% in-browser using `@mediapipe/tasks-vision` from `public/mediapipe/` with mandatory Consent modal, 0 image network uploads, 4 geometric ratios (`R1..R4`) -> 5 `FACE_SHAPES`, manual *"Đổi nếu sai"* override, Plan B (3 quick questions), hair texture filter -> max 3 recommended styles -> `/book?serviceId=...`.

---

## 3. Domain Glossary & Scope

- **API Scope (22 registered endpoints in `docs/API_REGISTRY.md` `v2.4.0`):**
  - `CAT-01..06`: Consolidated public bootstrap (`21` policies, branches + 14d closures, services with `hasChemical`, `CancelReasons`), branch barbers, `/shop` & Lounge preorderable products (`?preorderable=true`, `requiresAge18`, `isPreorderable`, live stock, 0 `CostPrice`), product detail, published blog list & slug detail.
  - `ADM-01..14`: Consolidated Admin upserts for branches & date-range closures (`01..04`), categories (`05..06`), services (`07..08`, `% 20 == 0`, `hasChemical`), products (`09..10`, `CostPrice`, `requiresAge18`, `isPreorderable`), shifts (`11`), team users/barbers (`12..13`, single-ADMIN guard), cancel reasons (`14`).
  - `HR-01?view=shifts` & `CNT-05`: Read shifts + static image upload (`POST /api/v1/uploads/images`, `<= 5MB`).
- **Key Domain Terms:**
  - `Open Bookings`: Bookings with `Status IN ('PENDING_CONFIRMATION', 'CONFIRMED', 'CHECKED_IN', 'IN_PROGRESS')`.
  - `Soft Deactivation`: Closing a branch (`Branches.IsActive = 0`) or marking a barber not working (`Barbers.IsWorking = 0`) never deletes rows.
  - `FACE_SHAPES`: Exact 5 labels (`round`, `long`, `square`, `oval`, `heart`) derived from MediaPipe Face Landmarker ratios `R1..R4` or Plan B 3-question fallback.
  - `BranchInventories`: Per-branch stock projection initialized to `0` whenever a new branch (`ADM-02`) or new product (`ADM-14`) is created.

---

## 4. Stakeholders, Decision Maker & Constraints

- **Decision Maker:** `Nam, Human Director`.
- **Stakeholders:** `GUEST`, `CUSTOMER` (public catalog, `/shop`, `/styles`, `/blog`), `BARBER`/`STAFF`/`BRANCH_MANAGER` (`CNT-05` uploads), `ADMIN` (`ADM-01..22` full chain management).
- **Hard Constraints:**
  - **No Unregistered APIs:** Only endpoints in `docs/API_REGISTRY.md` (with `// API_ID:` on every BE action and FE API function).
  - **28 Tables Fixed:** Zero new tables or columns; `/styles` uses 0 DB tables and 0 backend image APIs.
  - **Backend:** 1-project `Pbs.Api` Feature Slice (`Features/PublicCatalog`, `Features/Admin`, `Features/Blog` or `Features/Uploads` for `CNT-05`); DB Transactions for multi-row writes (`ADM-02`, `ADM-14`, `ADM-19`, `ADM-20`).
  - **Frontend:** "The Dark Room" CSS Modules (`--radius: 0`, Prata 400 + Spectral `lining-nums tabular-nums`, `prefers-reduced-motion: reduce`), `ponytail` ~400 lines/file, no Tailwind, no shopping cart on `/shop`.
  - **Security:** Never return `CostPrice` on `CAT-05`/`CAT-06`; enforce `ADMIN` role on `ADM-01..22`; validate file size (`<= 5MB`), extension, and magic bytes on `CNT-05`; block `ADMIN` self-demotion/self-deactivation.

---

## 5. Open Questions & Transparent Assumptions

1. **Reading Shifts (`ADM-16..17`) and Inactive Cancel Reasons (`ADM-21..22`) in Admin UI:**
   - *Assumption:* Implement `HR-01` (`GET /api/v1/rosters/shifts`, already registered in `docs/API_REGISTRY.md`) in Phase 2 so the Admin Shifts screen can list existing shifts without inventing an unregistered endpoint. For `CancelReasons`, support optional query `?includeInactive=true` on `CAT-09` only when the caller is `ADMIN` (or list active reasons by default for public callers), keeping strictly within `CAT-09` without adding any new route.
2. **Capacity Check on Barber Deactivation (`ADM-20`):**
   - *Assumption:* When `Barbers.IsWorking` is set to `0` (or `User.IsActive = 0` / branch transfer for a barber), block if (a) any open booking has `BarberId == userId`, OR (b) on any future date where the barber has a `WorkSchedule`, removing the barber leaves fewer remaining working barbers scheduled on that shift/date than the concurrent open bookings in that branch/shift.
3. **MediaPipe Offline Assets (`/styles`):**
   - *Assumption:* Install `@mediapipe/tasks-vision` in `pbs-fe` and place local WASM files (copied from `node_modules/@mediapipe/tasks-vision/wasm`) + `face_landmarker.task` in `pbs-fe/public/mediapipe/`. If `face_landmarker.task` cannot be downloaded in an offline build environment, document the exact fetch script/path while ensuring Plan B (3-question quiz) and the face-ratio classifier remain 100% functional offline.
4. **Local Upload Storage (`CNT-05`):**
   - *Assumption:* Store uploaded images under `Uploads:RootPath` (default `pbs-be/Pbs.Api/uploads`, served at `/uploads/*` via `UseStaticFiles` and proxied by Vite in dev), generating collision-free GUID filenames with sanitized extensions.

---

## 6. Definition of Done (Context DoD)

- [x] Business problem and desired behavior clearly separated from technical implementation.
- [x] Domain glossary and 32-endpoint API scope match `docs/API_REGISTRY.md` 100%.
- [x] Business, technical, privacy (Decree 13/2023), and security constraints documented.
- [x] Decision Maker (`Nam, Human Director`) and stakeholders identified.
- [x] Open questions surfaced with transparent assumptions.

---

## AI Agent Recommendation
- Status: PENDING HUMAN REVIEW
- Scope: `.sdd/features/feat-003-catalog-admin-styles/CONTEXT.md` (Synced 2026-12-17: 22 consolidated endpoints `CAT-01..06`, `ADM-01..14`, `HR-01?view=shifts`, `CNT-05`; 32 tables; 21 policies; `BranchClosures` date range)
- Recommendation: Human Director approve synced `CONTEXT.md`.
- Evidence: `pbs-be/Pbs.Api/Features/PublicCatalog/`, `Features/Admin/`, `Features/Uploads/`, `docs/API_REGISTRY.md` (`v2.4.0`).
- Required human decision: Approve `CONTEXT.md` via `/sdd-review`.

## Human Final Review
- Status: APPROVED
- Decision: Phê duyệt đồng bộ v2.2.0 (CAT-01..06 21 chính sách, ADM-01..14, BranchClosures khoảng ngày, HR-01, CNT-05).
- Reviewer: Nam, Human Director
- Reviewed at: 2026-12-17T14:20:15+07:00
- Follow-up: Duyệt đồng bộ SPEC.md, PLAN.md và TASKS.md của feature.
