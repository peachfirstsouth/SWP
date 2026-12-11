# TASKS.md — `feat-003-catalog-admin-styles` (Phase 2: Chain Catalog, Admin Management & Offline AI Face Scan — API v2.1 / V4.3)

> **Feature Slug:** `feat-003-catalog-admin-styles`
> **Version:** `2.2.0`
> **Spec Reference:** `.sdd/features/feat-003-catalog-admin-styles/SPEC.md` (`v2.2.0` — `DRAFT — PENDING HUMAN REVIEW`)
> **Plan Reference:** `.sdd/features/feat-003-catalog-admin-styles/PLAN.md` (`v2.2.0` — `DRAFT — PENDING HUMAN REVIEW`)
> **Architecture Profile:** `.sdd/architecture-profile.md` (`v1.0.0` — `APPROVED`)
> **Status:** `DRAFT (PENDING HUMAN REVIEW)`
> **Updated At:** 2026-12-17

---

## 1. Task Execution Overview

| Task ID | Title | Layer / Binding | Dependencies (`blockedBy`) | Status |
| :--- | :--- | :--- | :--- | :--- |
| `TASK-001` | Static Image Upload (`CNT-05`) & Cached Public Catalog Backend (`CAT-01..06` — 21 policies) | BE Flat Slice (`.NET 8`, EF Core, `IMemoryCache`) | `[]` | `DONE` |
| `TASK-002` | Admin Branches, Closures (date range), Catalog & Cancel Reasons Upserts (`ADM-01..10`, `ADM-14`) | BE Flat Slice (`.NET 8`, EF Core DB Tx) | `[TASK-001]` | `DONE` |
| `TASK-003` | Admin Shifts & Team/Barbers (`HR-01?view=shifts`, `ADM-11..13`, single-ADMIN guard) & `Phase2CatalogAdminTests.cs` | BE Flat Slice + `xUnit` | `[TASK-002]` | `DONE` |
| `TASK-004` | FE Typed API Clients (`catalog`, `admin`, `content`) & Public Storefront Pages | FE API + UI (React 19, TS, CSS Modules, TanStack Query) | `[TASK-001]` | `DONE` |
| `TASK-005` | Offline AI Face Scan (`/styles` with local `/mediapipe/` & Plan B) | FE Feature UI + Pure TS | `[TASK-004]` | `DONE` |
| `TASK-006` | Admin Console CRUD (5 Ponytail Modules), Router/Menu & Full Verification Gate | FE Feature UI + Full Verification | `[TASK-003, TASK-004, TASK-005]` | `DONE` |

---

## 2. Detailed Task Breakdown (Ponytail-Compliant)

### `TASK-001` — Static Image Upload (`CNT-05`) & Cached Public Catalog Backend (`CAT-01..06` V4.3)
- **Status:** `TODO`
- **Owner:** Backend Engineer (Agent)
- **Architecture Layer:** Flat Feature Slices (`Features/Uploads`, `Features/PublicCatalog`)
- **Profile Binding:** `.NET 8 LTS`, 1-project flat slice (0 Repository/AutoMapper wrappers), `IMemoryCache`, `Cache-Control`, `[EnableRateLimiting("public")]`
- **blockedBy:** `[]`
- **Traceability:** `@ears .sdd/features/feat-003-catalog-admin-styles/SPEC.md#REQ-001`..`REQ-008`, `#REQ-028`, `#REQ-029`, `NFR-001`..`NFR-003`
- **File Boundary:**
  - `pbs-be/Pbs.Api/Features/Uploads/{UploadService.cs,UploadsController.cs}` (`// API_ID: CNT-05`, `<= 5MB`, extension + JPEG/PNG/WebP magic bytes, GUID filename)
  - `pbs-be/Pbs.Api/Features/PublicCatalog/{PublicCatalogDtos.cs,PublicCatalogService.cs,PublicCatalogController.cs}` (`// API_ID: CAT-01..06`: `CAT-01` 27 policies + services `hasChemical` + `IMemoryCache`; `CAT-02` cached barbers; `CAT-03..04` live `StockQuantity`, `?preorderable=true` filtering `IsPreorderable && StockQuantity > 0`, `requiresAge18`, `isPreorderable`, 0 `CostPrice`; `CAT-05..06` cached posts)
  - `pbs-be/Pbs.Api/{Program.cs,appsettings.json}` (register services + `UseStaticFiles` `/uploads`)
- **Verification Command:**
  ```powershell
  dotnet build C:\Nam\PBS\pbs-be\Pbs.sln
  ```

---

### `TASK-002` — Admin Branches, Closures, Catalog & Cancel Reasons Upserts (`ADM-01..10`, `ADM-14`)
- **Status:** `TODO`
- **Owner:** Backend Engineer (Agent)
- **Architecture Layer:** Flat Feature Slices (`Features/Admin`)
- **Profile Binding:** `.NET 8 LTS`, EF Core DB Transactions, explicit validation + `BusinessException`, centralized `CacheKeys` eviction
- **blockedBy:** `[TASK-001]`
- **Traceability:** `@ears .sdd/features/feat-003-catalog-admin-styles/SPEC.md#REQ-009`..`REQ-019`, `#REQ-022`, `#REQ-023`, `#REQ-027`, `NFR-001`, `NFR-005`
- **File Boundary:**
  - `pbs-be/Pbs.Api/Features/Admin/{AdminBranchDtos.cs,AdminBranchService.cs,AdminBranchesController.cs}` (`// API_ID: ADM-01..04`, `[Authorize(Roles = "ADMIN")]`, open-booking guards, `BranchInventories = 0` init, evict `cat:bootstrap`)
  - `pbs-be/Pbs.Api/Features/Admin/{AdminCatalogDtos.cs,AdminCatalogService.cs,AdminCatalogController.cs}` (`// API_ID: ADM-05..10`, `ADM-14`: Services `% 20 == 0` + **`hasChemical`**; Products `CostPrice` + **`requiresAge18`** + **`isPreorderable`** + `BranchInventories = 0` init; CancelReasons; evict `cat:bootstrap`)
  - `pbs-be/Pbs.Api/Program.cs` (register services)
- **Verification Command:**
  ```powershell
  dotnet build C:\Nam\PBS\pbs-be\Pbs.sln
  ```

---

### `TASK-003` — Admin Shifts & Team/Barbers (`HR-01?view=shifts`, `ADM-11..13`) & `Phase2CatalogAdminTests.cs`
- **Status:** `TODO`
- **Owner:** Backend Engineer (Agent)
- **Architecture Layer:** Flat Feature Slice (`Features/Admin`) + Tests (`Pbs.Tests`)
- **Profile Binding:** `.NET 8 LTS`, EF Core DB Tx, `BCrypt.Net-Next`, `xUnit` (1 small focused test per non-trivial logic)
- **blockedBy:** `[TASK-002]`
- **Traceability:** `@ears .sdd/features/feat-003-catalog-admin-styles/SPEC.md#REQ-020`, `#REQ-021`, `#REQ-024`..`REQ-027`, `NFR-001`..`NFR-005`
- **File Boundary:**
  - `pbs-be/Pbs.Api/Features/Admin/{AdminTeamDtos.cs,AdminTeamService.cs,AdminTeamController.cs}` (`// API_ID: HR-01`, `ADM-11..13`; `ADMIN` self-mod guard `403`, barber open-booking & shift-capacity guard `409`, evict `cat:barbers`)
  - `pbs-be/Pbs.Api/Program.cs` (register `AdminTeamService`)
  - `pbs-be/Pbs.Tests/Phase2CatalogAdminTests.cs` (1 small test/logic: `CAT-01` `hasChemical` + cache eviction on `ADM-08`; `ADM-08` rejects `45m`; `CAT-03?preorderable=true` filters `IsPreorderable && StockQuantity > 0` & omits `CostPrice`; `ADM-02`/`ADM-10` auto-init `BranchInventories = 0` + persist `requiresAge18`/`isPreorderable`; `ADM-02`/`ADM-03`/`ADM-13` `409` guards & `403` self-mod; `CNT-05` magic-byte & `> 5MB` validation)
- **Verification Command:**
  ```powershell
  dotnet build C:\Nam\PBS\pbs-be\Pbs.sln; if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }; dotnet test C:\Nam\PBS\pbs-be\Pbs.sln --no-build
  ```

---

### `TASK-004` — FE Typed API Clients (`catalog`, `admin`, `content`) & Public Storefront Pages
- **Status:** `TODO`
- **Owner:** Frontend Engineer (Agent)
- **Architecture Layer:** API Boundary (`src/api/`) + Feature UI (`src/features/`)
- **Profile Binding:** React 19 + TS + Vite, CSS Modules ("The Dark Room"), TanStack Query, Ponytail (`<= ~400` lines/file, minimal components, direct typed API calls)
- **blockedBy:** `[TASK-001]`
- **Traceability:** `@ears .sdd/features/feat-003-catalog-admin-styles/SPEC.md#REQ-001`..`REQ-008`, `#REQ-030`, `NFR-005`
- **File Boundary:**
  - `pbs-fe/vite.config.ts` (proxy `/uploads` -> `:5000`)
  - `pbs-fe/src/types/{catalog.ts,admin.ts}`
  - `pbs-fe/src/api/{catalog.api.ts,admin.api.ts,content.api.ts}` (`// API_ID: CAT-01..06`, `ADM-01..16`, `HR-01`, `CNT-05`)
  - `pbs-fe/src/features/home/HomePage.tsx` (wire live `CAT-01`)
  - `pbs-fe/src/features/catalog/{CatalogPages.tsx,CatalogPages.module.css}` (`/branches`, `/services` hiển thị `hasChemical` badge)
  - `pbs-fe/src/features/shop/{ShopPages.tsx,ShopPages.module.css}` (`/shop`, `/shop/:id` — display-only, branch stock filter, `18+`/Pre-order badges, zero cart)
  - `pbs-fe/src/features/blog-public/BlogPublicPages.tsx` (`/blog`, `/blog/:slug`)
- **Verification Command:**
  ```powershell
  Set-Location C:\Nam\PBS\pbs-fe; npx tsc --noEmit; if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }; npm run lint
  ```

---

### `TASK-005` — Offline AI Face Scan (`/styles` with local `/mediapipe/` & Plan B)
- **Status:** `TODO`
- **Owner:** Frontend Engineer (Agent)
- **Architecture Layer:** Feature UI + Pure TS (`src/features/styles-ai/`) + Local Offline Assets (`public/mediapipe/`)
- **Profile Binding:** `@mediapipe/tasks-vision` (100% local `/mediapipe/`), CSS Modules, Ponytail (`<= ~400` lines/file)
- **blockedBy:** `[TASK-004]`
- **Traceability:** `@ears .sdd/features/feat-003-catalog-admin-styles/SPEC.md#REQ-031`..`REQ-033`, `NFR-004`
- **File Boundary:**
  - `pbs-fe/package.json` (`@mediapipe/tasks-vision`) + `pbs-fe/public/mediapipe/{wasm/*,face_landmarker.task}`
  - `pbs-fe/src/features/styles-ai/{faceClassifier.ts,StylesAiPage.tsx,StylesAiPage.module.css}` (Consent modal, local offline scan, 0 image network requests, error on no face, *"Đổi nếu sai"*, Plan B 3-question quiz, max 3 styles → `/book?serviceId=...`)
- **Verification Command:**
  ```powershell
  Set-Location C:\Nam\PBS\pbs-fe; npx tsc --noEmit; if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }; npm run lint
  ```

---

### `TASK-006` — Admin Console CRUD (5 Ponytail Modules), Router/Menu & Full Verification Gate
- **Status:** `TODO`
- **Owner:** Frontend Engineer (Agent)
- **Architecture Layer:** Feature UI (`src/features/admin/`) + Layout/Routing + Verification Gate
- **Profile Binding:** React 19 + TS + CSS Modules, Ponytail (`<= ~400` lines/file, minimal components, direct typed API calls)
- **blockedBy:** `[TASK-003, TASK-004, TASK-005]`
- **Traceability:** `@ears .sdd/features/feat-003-catalog-admin-styles/SPEC.md#REQ-009`..`REQ-030`, `NFR-005`
- **File Boundary:**
  - `pbs-fe/src/features/admin/{AdminBranchesPage.tsx,AdminCatalogPage.tsx,AdminProductsPage.tsx,AdminTeamPage.tsx,AdminConfigPage.tsx,AdminPages.module.css}` (`AdminCatalogPage` có toggle `hasChemical`; `AdminProductsPage` có `CostPrice`, `requiresAge18`, `isPreorderable`, `CNT-05` upload)
  - `pbs-fe/src/{router.tsx,layouts/Layouts.tsx}` (wire public routes + `/styles` + 8 `/console/admin/*` routes under `RequireRole roles={['ADMIN']}`)
- **Verification Command:**
  ```powershell
  dotnet build C:\Nam\PBS\pbs-be\Pbs.sln; if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }; dotnet test C:\Nam\PBS\pbs-be\Pbs.sln --no-build; if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }; Set-Location C:\Nam\PBS\pbs-fe; npm run lint; if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }; npx tsc --noEmit; if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }; npm run build
  ```

---

## 3. Definition of Done (Tasks DoD)

- [x] 6 task Atomic, dependency-ordered (`blockedBy`), independently verifiable.
- [x] Khớp 100% API `v2.1.0` (`CAT-01..06`, `ADM-01..14`, `HR-01?view=shifts`, `CNT-05`) và trường V4.3 (`hasChemical`, `preorderable=true`, `requiresAge18`, `isPreorderable`).
- [x] Tuân thủ Ponytail lite-code maintainability (~400 dòng/file, minimal components, direct typed API calls, 0 wrapper thừa, 1 test nhỏ/logic).
- [ ] `Human Final Review` đạt `APPROVED` trước `/add-execute --feature=feat-003-catalog-admin-styles`.

---

## AI Agent Recommendation
- Status: PENDING HUMAN REVIEW
- Scope: `.sdd/features/feat-003-catalog-admin-styles/TASKS.md` (`v2.2.0` — Synced DONE status, 21 policies, `BranchClosures` date range)
- Recommendation: Human Director approve `TASKS.md` `v2.2.0`.
- Evidence: `pbs-be/Pbs.Tests/Phase2CatalogAdminTests.cs`, `docs/API_REGISTRY.md` (`v2.4.0`).
- Required human decision: Approve `TASKS.md` `v2.2.0` via `/sdd-review`.

## Human Final Review
- Status: APPROVED
- Decision: Phê duyệt đồng bộ v2.2.0 (CAT-01..06 21 chính sách, ADM-01..14, BranchClosures khoảng ngày, HR-01, CNT-05).
- Reviewer: Nam, Human Director
- Reviewed at: 2026-12-17T14:20:15+07:00
- Follow-up: Hoàn tất duyệt SDD; chạy /sdd-trace --diff khi cần kiểm tra truy vết.
