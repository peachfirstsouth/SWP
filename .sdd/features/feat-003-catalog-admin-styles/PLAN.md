# PLAN.md — `feat-003-catalog-admin-styles` (Phase 2: Chain Catalog, Admin Management & Offline AI Face Scan — API v2.1 / V4.3)

> **Feature Slug:** `feat-003-catalog-admin-styles`
> **Version:** `2.2.0`
> **Spec Reference:** `.sdd/features/feat-003-catalog-admin-styles/SPEC.md` (`v2.2.0` — `DRAFT — PENDING HUMAN REVIEW`)
> **Architecture Profile:** `.sdd/architecture-profile.md` (`v1.0.0` — `APPROVED` on `2026-12-09T00:33:13+07:00`)
> **Status:** `DRAFT (PENDING HUMAN REVIEW)`
> **Updated At:** 2026-12-17

---

## 1. Architecture Profile Reference & Verified Commands

- **Profile:** `.sdd/architecture-profile.md` (`v1.0.0`, `APPROVED`).
- **Approved Bindings Used:**
  - **BE:** `.NET 8 LTS` (`net8.0`), ASP.NET Core Web API 1-project flat Feature Slice (`pbs-be/Pbs.Api`), EF Core (`Microsoft.EntityFrameworkCore.SqlServer`), `IMemoryCache`, `AddRateLimiter`, `AddResponseCompression`, `BCrypt.Net-Next`, `xUnit` (`pbs-be/Pbs.Tests`).
  - **FE:** React 19 + TypeScript + Vite (`pbs-fe`), CSS Modules ("The Dark Room"), TanStack Query, Axios (`withCredentials: true`), React Router, `@mediapipe/tasks-vision` (local offline `public/mediapipe/`).
  - **DB:** `PhantomBarberDb` (Phase 0 `feat-001` `v2.0.0`, **32 tables**, **21 `PolicySettings`**, `BranchClosures` date range).
- **Verified Commands (`ENG-03`):** `dotnet build pbs-be/Pbs.sln`, `dotnet test pbs-be/Pbs.sln`, `npm run lint`, `npx tsc --noEmit`, `npm run build` (`pbs-fe`).

---

## 2. Architectural Approach (API v2.1 + Ponytail Lite-Code Maintainability)

### 2.1. Nguyên tắc Ponytail Bắt buộc (BE & FE)
- **Smallest complete change:** Chỉ xây đúng 22 endpoints (`CAT-01..06`, `ADM-01..14`, `HR-01?view=shifts`, `CNT-05`), public storefront, offline `/styles`, và Admin CRUD screens.
- **Zero unnecessary wrappers/abstractions:**
  - BE: Flat Feature Slices trong 1 project `Pbs.Api` (tối đa 3 file/slice: `Controller`, `Service`, `Dtos`); dùng trực tiếp `AppDbContext` + hàm map C# thuần; không MediatR/AutoMapper/Repository.
  - FE: Mỗi file tối đa `~400` dòng; minimal components (gộp màn quản trị liên quan gọn trong 5 module thay vì 15 wrapper rải rác); gọi trực tiếp hàm typed trong `src/api/{catalog,admin,content}.api.ts` qua TanStack Query.
- **Explicit error handling & validation:** Validate tường minh (`DurationMinutes % 20 == 0`, `CloseTime > OpenTime`, magic-byte ảnh `<= 5MB`, self-mod & open-booking/capacity guards) và ném `BusinessException`.
- **Focused unit tests:** Viết **1 test nhỏ cho mỗi logic không tầm thường** trong `Phase2CatalogAdminTests.cs`.

### 2.2. Backend (`pbs-be/Pbs.Api`) — V4.3 Fields & Centralized Cache Eviction
- **Public Catalog Caching (`CAT-01..06`):**
  - `CAT-01` (`cat:bootstrap`): đọc **21 `PolicySettings`**, chi nhánh + closures 14 ngày (khoảng ngày `ClosureDate..ClosureEndDate`), dịch vụ kèm **`hasChemical`**, `CancelReasons`; cache `IMemoryCache` + `Cache-Control: public, max-age=60`.
  - `CAT-02` (`cat:barbers:{branchId}`), `CAT-05..06` (`cat:posts:*`): `IMemoryCache` + `Cache-Control: public, max-age=60`.
  - `CAT-03..04` (`/public/products`): luôn query live `BranchInventories.StockQuantity` với `AsNoTracking()`, trả **`requiresAge18`**, **`isPreorderable`**, hỗ trợ lọc **`?preorderable=true`** (`IsPreorderable == true && StockQuantity > 0`), tuyệt đối không có `CostPrice`.
  - `[EnableRateLimiting("public")]` trên `PublicCatalogController`.
- **Consolidated Admin Upserts (`ADM-01..14` + `HR-01?view=shifts`):**
  - `AdminBranches` (`ADM-01..04`): `GET ?includeClosures=true`, `PUT` upsert, `POST/DELETE` closures → evict `cat:bootstrap`.
  - `AdminCatalog` (`ADM-05..10`, `ADM-14`): Categories, Services (`DurationMinutes % 20 == 0`, **`hasChemical`**), Products (`CostPrice`, **`requiresAge18`**, **`isPreorderable`**, auto-init `BranchInventories = 0`), CancelReasons → evict `cat:bootstrap`.
  - `AdminTeam` (`HR-01?view=shifts`, `ADM-11..13`): Shifts, Users/Barbers upsert + self-protection + open-booking/shift-capacity guards → evict `cat:barbers`.
- **Static Image Upload (`CNT-05`):** `<= 5MB`, extension + JPEG/PNG/WebP magic bytes, GUID filename trong `Uploads:RootPath`, phục vụ tại `/uploads`.

### 2.3. Frontend (`pbs-fe`) — Ponytail (~400 Lines/File) + "The Dark Room"
- `src/api/catalog.api.ts` (`CAT-01..06`), `src/api/admin.api.ts` (`ADM-01..16`, `HR-01`), `src/api/content.api.ts` (`CNT-05`) — mọi hàm gắn `// API_ID:`.
- `AdminCatalogPage.tsx` có toggle `hasChemical` cho dịch vụ; `AdminProductsPage.tsx` có toggle `requiresAge18` và `isPreorderable` cho sản phẩm; `ShopPages.tsx` hiển thị badge `18+` / `Pre-order` và tồn kho theo chi nhánh (0 giỏ hàng).
- Offline AI `/styles`: `faceClassifier.ts` (`R1..R4` → 5 `FACE_SHAPES`) + `StylesAiPage.tsx` (Consent modal, local `/mediapipe/`, Plan B 3 câu hỏi, tối đa 3 kiểu tóc → `/book?serviceId=...`).

---

## 3. Components, Ownership & Exact File Paths

### 3.1. Backend (`pbs-be/Pbs.Api` & `pbs-be/Pbs.Tests`)

| Component | Layer / Role | Responsibility | File Path |
| :--- | :--- | :--- | :--- |
| Public Catalog Slice | Interface + Service + DTO | `CAT-01..06` (`bootstrap` kèm `hasChemical` & 27 policies, `barbers`, `products` kèm `?preorderable=true` & `requiresAge18`/`isPreorderable`, `posts`), `IMemoryCache`, `Cache-Control`, `[EnableRateLimiting("public")]`, 0 `CostPrice` | `pbs-be/Pbs.Api/Features/PublicCatalog/{PublicCatalogController,PublicCatalogService,PublicCatalogDtos}.cs` |
| Admin Branches & Closures | Interface + Service + DTO | `ADM-01..04`: `GET /admin/branches?includeClosures=true`, `PUT /admin/branches`, `POST/DELETE /admin/branch-closures` + evict `cat:bootstrap` | `pbs-be/Pbs.Api/Features/Admin/{AdminBranchesController,AdminBranchService,AdminBranchDtos}.cs` |
| Admin Catalog & Cancel Reasons | Interface + Service + DTO | `ADM-05..10`, `ADM-14`: Categories, Services (`% 20 == 0`, `hasChemical`), Products (`CostPrice`, `requiresAge18`, `isPreorderable`, `BranchInventories = 0`), CancelReasons + evict `cat:bootstrap` | `pbs-be/Pbs.Api/Features/Admin/{AdminCatalogController,AdminCatalogService,AdminCatalogDtos}.cs` |
| Admin Team & Shifts | Interface + Service + DTO | `HR-01` (`?view=shifts`), `ADM-11`, `ADM-12..13` (self-mod & capacity guards) + evict `cat:barbers` | `pbs-be/Pbs.Api/Features/Admin/{AdminTeamController,AdminTeamService,AdminTeamDtos}.cs` |
| Image Upload (`CNT-05`) | Interface + Infra Service | `POST /api/v1/uploads/images` (`<= 5MB`, magic bytes, GUID filename) | `pbs-be/Pbs.Api/Features/Uploads/{UploadsController,UploadService}.cs` |
| App Wiring | Host Composition | Register services + `UseStaticFiles` `/uploads` | `pbs-be/Pbs.Api/{Program.cs,appsettings.json}` |
| Phase 2 xUnit Tests | Verification (`xUnit`) | 1 small test/logic: `CAT-01` `hasChemical` + cache eviction, `CAT-03` `preorderable=true` + `StockQuantity > 0` + `CostPrice` omission, `ADM-08` 20m rule, `ADM-10` inventory init + V4.3 flags, deactivation/self-mod guards, `CNT-05` magic bytes | `pbs-be/Pbs.Tests/Phase2CatalogAdminTests.cs` |

### 3.2. Frontend (`pbs-fe`)

| Component | Layer / Role | Responsibility | File Path |
| :--- | :--- | :--- | :--- |
| API Clients & Types | API Boundary | Direct typed functions with `// API_ID:` for `CAT-01..06`, `ADM-01..16`, `HR-01`, `CNT-05` | `pbs-fe/src/types/{catalog.ts,admin.ts}`, `pbs-fe/src/api/{catalog.api.ts,admin.api.ts,content.api.ts}` |
| Offline Assets & Proxy | Config / Static | Proxy `/uploads` to `:5000`; stage local `/mediapipe/` WASM + `.task` | `pbs-fe/vite.config.ts`, `pbs-fe/public/mediapipe/*` |
| Public Storefront Pages | Feature UI (~400 lines/file) | Home, Branches, Services (`hasChemical` badge), Shop (`requiresAge18`/`isPreorderable`, branch stock, no cart), Blog | `pbs-fe/src/features/home/HomePage.tsx`, `pbs-fe/src/features/catalog/{CatalogPages.tsx,CatalogPages.module.css}`, `pbs-fe/src/features/shop/{ShopPages.tsx,ShopPages.module.css}`, `pbs-fe/src/features/blog-public/BlogPublicPages.tsx` |
| Offline AI (`/styles`) | Feature UI + Pure TS | Consent modal, local `/mediapipe/` FaceLandmarker, `faceClassifier.ts`, Plan B quiz → `/book?serviceId=...` | `pbs-fe/src/features/styles-ai/{faceClassifier.ts,StylesAiPage.tsx,StylesAiPage.module.css}` |
| Admin Console CRUD | Feature UI (~400 lines/file) | 8 `/console/admin/*` routes backed by 5 concise modules (`hasChemical`, `requiresAge18`, `isPreorderable`, `CNT-05` upload) | `pbs-fe/src/features/admin/{AdminBranchesPage,AdminCatalogPage,AdminProductsPage,AdminTeamPage,AdminConfigPage}.tsx`, `AdminPages.module.css` |
| Router & Menu | Layout / Navigation | Wire all Phase 2 routes + `RequireRole` guards | `pbs-fe/src/router.tsx`, `pbs-fe/src/layouts/Layouts.tsx` |

---

## 4. Data Flows

- **Cached Public Catalog (`CAT-01..06`):** `catalog.api.ts` → `ResponseCompression` → `RateLimiter("public")` → `PublicCatalogController` (`Cache-Control` on `CAT-01/02/05/06`) → `PublicCatalogService` (`IMemoryCache` or live `AsNoTracking()` stock query for `CAT-03..04` with `?preorderable=true` filtering `IsPreorderable && StockQuantity > 0`, omitting `CostPrice`).
- **Admin Upsert + Cache Eviction (`ADM-01..14`):** `admin.api.ts` → `[Authorize(Roles = "ADMIN")]` → Validate DTO → EF Core DB Transaction (guards + upsert + `BranchInventories`/`BarberServices` side effects) → Commit → `CacheKeys.EvictBootstrap()` / `EvictBranchBarbers()`.
- **Offline AI (`/styles`) & Upload (`CNT-05`):** `/styles` runs 100% locally via `/mediapipe/` (0 image bytes uploaded); `CNT-05` validates `<= 5MB` + binary magic bytes and writes GUID filename to `Uploads:RootPath`.

---

## 5. Dependencies & Implementation Order

1. **TASK-001:** `Uploads` (`CNT-05`) & `PublicCatalog` (`CAT-01..06` với `hasChemical`, `preorderable=true`, `requiresAge18`/`isPreorderable`, `IMemoryCache` + `Cache-Control`).
2. **TASK-002:** `AdminBranches` (`ADM-01..04`) & `AdminCatalog` (`ADM-05..10` kèm `hasChemical`/`requiresAge18`/`isPreorderable`, `ADM-14`) + cache eviction.
3. **TASK-003:** `AdminTeam` (`HR-01?view=shifts`, `ADM-11..13` + self-mod/capacity guards + cache eviction) & `Phase2CatalogAdminTests.cs`.
4. **TASK-004:** FE API clients (`catalog`, `admin`, `content`) & Public Storefront pages (`/`, `/branches`, `/services`, `/shop`, `/shop/:id`, `/blog`, `/blog/:slug`).
5. **TASK-005:** Offline AI Face Scan (`/styles` + local `/mediapipe/` + Plan B).
6. **TASK-006:** Admin Console CRUD screens (5 ponytail modules), Router/Menu wiring & full BE+FE verification gate.

---

## 6. Risks & Mitigations

| # | Risk Category | Risk Description | Mitigation |
| :--- | :--- | :--- | :--- |
| 1 | **Stale Public Cache** | Admin updates branch/service/barber/policy, `CAT-01`/`CAT-02` serves stale data. | Centralized `CacheKeys` eviction on every `ADM-*` commit + unit test assertion. |
| 2 | **Pre-Order Filter Leak (`CAT-03`)** | `?preorderable=true` returns out-of-stock or non-preorderable items, or leaks `CostPrice`. | Filter `p.IsPreorderable && stock > 0` in query; project into `PublicProductDto` without `CostPrice` + unit test assertion. |
| 3 | **Upload Spoofing (`CNT-05`)** | Non-image renamed `.png` or path traversal filename. | GUID filename, extension + JPEG/PNG/WebP magic bytes, hard `5MB` cap. |
| 4 | **Offline AI CDN Leak (`/styles`)** | MediaPipe accidentally loads assets from CDN. | Hardcode `/mediapipe/wasm` and `/mediapipe/face_landmarker.task`; verify 0 network image/CDN calls offline. |
| 5 | **Deactivation Race** | Booking inserted while Admin closes branch or deactivates barber. | Run open-booking & shift-capacity checks + mutation inside explicit EF Core DB Transaction. |

---

## 7. Plan Definition of Done (DoD)

- [x] Khớp 100% `SPEC.md` `v2.1.0` và `docs/API_REGISTRY.md` `v2.1.0` (`CAT-01..06`, `ADM-01..14`, `HR-01`, `CNT-05`).
- [x] Tích hợp đầy đủ trường V4.3 (`hasChemical`, `preorderable=true`, `requiresAge18`, `isPreorderable`).
- [x] Áp dụng tường minh quy tắc Ponytail (~400 dòng/file, minimal components, direct typed API calls, 0 wrapper thừa, 1 test gọn/logic).
- [ ] `Human Final Review` đạt `APPROVED`.

---

## AI Agent Recommendation
- Status: PENDING HUMAN REVIEW
- Scope: `.sdd/features/feat-003-catalog-admin-styles/PLAN.md` (`v2.2.0` — Synced 21 policies, 32 tables, `BranchClosures` date range)
- Recommendation: Human Director approve `PLAN.md` `v2.2.0`.
- Evidence: `pbs-be/Pbs.Api/Features/PublicCatalog/`, `Features/Admin/`, `docs/API_REGISTRY.md` (`v2.4.0`).
- Required human decision: Approve `PLAN.md` `v2.2.0` via `/sdd-review`.

## Human Final Review
- Status: APPROVED
- Decision: Phê duyệt đồng bộ v2.2.0 (CAT-01..06 21 chính sách, ADM-01..14, BranchClosures khoảng ngày, HR-01, CNT-05).
- Reviewer: Nam, Human Director
- Reviewed at: 2026-12-17T14:20:15+07:00
- Follow-up: Dùng PLAN.md đã duyệt để đối chiếu TASKS.md và mã nguồn.
