# SPEC.md — `feat-003-catalog-admin-styles` (Phase 2: Chain Catalog, Admin Management & Offline AI Face Scan — API v2.1 / V4.3)

> **Feature Slug:** `feat-003-catalog-admin-styles`
> **Version:** `2.2.0` (SemVer — Minor Sync: `CAT-01` 21 `PolicySettings` after migrations `10` & `13`, 32-table schema)
> **Status:** `DRAFT`
> **Spec Depth:** `Detailed` (All 8 mandatory sections — 22 consolidated APIs, `IMemoryCache` + HTTP `Cache-Control` with automatic eviction, `hasChemical`, `preorderable=true` + `requiresAge18`/`isPreorderable`, `BranchClosures` date range, single-`ADMIN` guard, file upload validation, 100% offline `/styles`)
> **Architecture Profile:** `.sdd/architecture-profile.md` (`v1.0.0` — `APPROVED` on `2026-12-09T00:33:13+07:00`)
> **Context Reference:** `.sdd/features/feat-003-catalog-admin-styles/CONTEXT.md` (`DRAFT — PENDING HUMAN REVIEW`)
> **Single Source of Truth:** `docs/BUSINESS_SPEC_V4.3.md`, `docs/API_REGISTRY.md` (`v2.4.0` — `CAT-01..06`, `ADM-01..14`, `HR-01` shifts view, `CNT-05`), `docs/FRONTEND_STANDARDS.md`

---

## Confirmed Assumptions (Carried & Updated for API v2.1 / V4.3)

1. **Consolidated Public Bootstrap (`CAT-01`):** `GET /api/v1/public/bootstrap` returns the **21 active `PolicySettings`** keys (`MAX_COCKTAILS_PER_GUEST`, `MAX_LOUNGE_ITEMS_PER_BOOKING` included; `SLOT_HOLD_MINUTES` and 5 unused keys removed in migrations `10` & `13`), active branches + 14-day `BranchClosures`, active categories + services (with `hasChemical`), and `CancelReasons` in a single cached payload (`IMemoryCache` + `Cache-Control`). When called by an authenticated `ADMIN` with `?includeInactiveCancelReasons=true`, `cancelReasons` includes inactive rows.
2. **Lounge Pre-Order Filter (`CAT-03`):** `GET /api/v1/public/products` supports `?preorderable=true` (used by `/book` Lounge menu) to return only active products with `IsPreorderable = 1` and live `StockQuantity > 0` (at `branchId` when specified, or at least one active branch), returning `requiresAge18` and `isPreorderable` while strictly omitting `CostPrice`.
3. **Admin Shifts Read (`HR-01`):** Admin Shifts UI reads the shift list from `GET /api/v1/hr/rosters?view=shifts` (`HR-01`, `Auth`), and creates/updates shifts via `PUT /api/v1/admin/shifts` (`ADM-11`).
4. **Barber Capacity Check on `ADM-13` (`IsWorking = 0` / Branch Transfer):** Check `Bookings` with `Status IN ('PENDING_CONFIRMATION','CONFIRMED','CHECKED_IN','IN_PROGRESS')` for (a) `BarberId == userId`, and (b) for every upcoming `WorkSchedules` row (`WorkDate >= TODAY`), verify `remainingActiveBarbersInShift >= maxConcurrentOpenBookingsInShift` on the 20-minute grid.
5. **Offline MediaPipe Model Assets (`/styles`) & Upload Root (`CNT-05`):** Bundle WASM + `face_landmarker.task` in `pbs-fe/public/mediapipe/` for 100% offline execution; configure `Uploads:RootPath` served at `/uploads` with extension + binary magic-byte validation (`<= 5MB`).

---

## 1. Context & Goal

### 1.1. Objective
Deliver the complete Phase 2 slice of Phantom Barber (PBS) on **API v2.1 (V4.3)** following **Ponytail** lite-code maintainability (~400 lines/file, minimal components, direct typed API calls):
- **Public Catalog Backend (`CAT-01..06`)** with `IMemoryCache` + HTTP `Cache-Control` caching (`CAT-01..02`, `CAT-05..06`), Gzip/Brotli compression, public rate limiting, `hasChemical` on services, and `preorderable=true` + `requiresAge18`/`isPreorderable` on products, plus **Public Web Pages** (`/`, `/branches`, `/services`, `/shop`, `/shop/:id`, `/blog`, `/blog/:slug`).
- **Chain Admin Backend (`ADM-01..14` + `HR-01?view=shifts`)** using consolidated `PUT` upsert endpoints (including `hasChemical` on `ADM-07..08` and `requiresAge18`/`isPreorderable` on `ADM-09..10`) with automatic cache eviction, plus **Admin Console Screens** (`/console/admin/branches`, `closures`, `categories`, `services`, `products`, `shifts`, `users`, `cancel-reasons`).
- **Static Image Upload (`CNT-05`)** for authorized console roles.
- **Offline AI Face Scan & Hairstyle Recommender (`/styles`)** running 100% client-side with `@mediapipe/tasks-vision` and Plan B fallback.

### 1.2. Business Value
Establishes chain master data (including V4.3 chemical-safety and Lounge 18+ pre-order flags) with strict integrity guards and fast cached public reads across **22 minimal endpoints**, while delivering an editorial storefront and privacy-first offline AI hairstyle advisor that funnels directly into `/book?serviceId=...`.

---

## 2. Actors & Roles

| Actor / Role | Permitted Scope in Phase 2 (API v2.1) | Routes / Layouts |
| :--- | :--- | :--- |
| `GUEST` / `CUSTOMER` | `CAT-01..06`, offline `/styles` (0 backend image calls). Cannot access `ADM-01..14`, `CNT-05`, or `Products.CostPrice`. | `PublicLayout` (`/`, `/branches`, `/services`, `/shop`, `/shop/:id`, `/blog`, `/blog/:slug`, `/styles`). |
| `BARBER`, `STAFF`, `BRANCH_MANAGER` | `CAT-01..06`, `CNT-05` (image upload), `HR-01?view=shifts` (read shifts). Forbidden (`403`) on `ADM-01..14`. | `ConsoleLayout`. |
| `ADMIN` | Full access to `CAT-01..06`, `CNT-05`, `HR-01?view=shifts`, and `ADM-01..14`. Blocked from self-demotion, self-deactivation, or changing own `BranchId`. | `ConsoleLayout` (`/console/admin/*`). |

---

## 3. Functional Requirements (EARS Notation)

### 3.1. Public Catalog & Caching (`CAT-01..06`)
- **REQ-001 (Event-driven):** WHEN a client calls `GET /api/v1/public/bootstrap` (`CAT-01`), the system SHALL return a single consolidated payload containing:
  - `bookingConfig` read from `PolicyService` (covering the **21 active `PolicySettings`** keys including `SLOT_BASE_UNIT_MINUTES`, `MIN_BOOKING_LEAD_MINS`, `MAX_ADVANCE_BOOKING_DAYS`, `MAX_GROUP_SIZE`, `FREE_CANCEL_MINUTES`, `MAX_COCKTAILS_PER_GUEST`, `MAX_LOUNGE_ITEMS_PER_BOOKING`),
  - `branches` (all active branches `IsActive = 1` with `OpenTime`, `CloseTime`, and upcoming `BranchClosures` including chain-wide `BranchId IS NULL` within `[TODAY, TODAY + 14]`),
  - `categories` & `services` (active `SERVICE` categories ordered by `DisplayOrder` with active `Services` where `DurationMinutes % 20 == 0`, including **`hasChemical`**),
  - `cancelReasons` (active `CancelReasons` with `ApplicableTo` and `HasViolation`; including inactive rows only when caller is `ADMIN` and `?includeInactiveCancelReasons=true`).
  The public response SHALL be cached in `IMemoryCache` (`cat:bootstrap`) and emit HTTP `Cache-Control: public, max-age=60`.
- **REQ-002 (Event-driven):** WHEN a client calls `GET /api/v1/public/branches/{branchId}/barbers` (`CAT-02`), the system SHALL return barbers belonging to `branchId` with `Barbers.IsWorking = 1` and `Users.IsActive = 1`, including `BarberId`, `FullName`, `AvatarUrl`, `TierLevel`, `Bio`, and active `serviceIds` from `BarberServices`, cached in `IMemoryCache` (`cat:barbers:{branchId}`) with HTTP `Cache-Control: public, max-age=60`.
- **REQ-003 (Unwanted):** IF `branchId` in `CAT-02` does not exist or is inactive, THEN `CAT-02` SHALL return HTTP `404` (`BRANCH_NOT_FOUND`).
- **REQ-004 (Event-driven):** WHEN a client calls `GET /api/v1/public/products` (`CAT-03`, paginated with optional `categoryId`, `branchId`, `q`, **`preorderable`**, `page`, `pageSize`) or `GET /api/v1/public/products/{productId}` (`CAT-04`), the system SHALL return active products (`Products.IsActive = 1`) with `requiresAge18`, `isPreorderable`, `inStock` boolean, and live `StockQuantity` across active branches, strictly omitting `CostPrice`; WHERE `preorderable=true` is passed on `CAT-03`, the system SHALL return only products with `IsPreorderable = 1` and `StockQuantity > 0` (at the requested `branchId` if provided, otherwise at any active branch).
- **REQ-005 (Unwanted):** IF `productId` in `CAT-04` does not exist or is inactive (`IsActive = 0`), THEN return HTTP `404` (`PRODUCT_NOT_FOUND`); `CAT-03` and `CAT-04` SHALL NEVER serialize `CostPrice`.
- **REQ-006 (Event-driven):** WHEN a client calls `GET /api/v1/public/posts` (`CAT-05`, paginated descending by `PublishedAt`) or `GET /api/v1/public/posts/{slug}` (`CAT-06`), the system SHALL return only `BlogPosts` with `Status = 'PUBLISHED'`, cached in `IMemoryCache` (`cat:posts:*`) with HTTP `Cache-Control: public, max-age=60`.
- **REQ-007 (Unwanted):** IF a requested `slug` in `CAT-06` does not exist or is not `PUBLISHED`, THEN return HTTP `404` (`POST_NOT_FOUND`).
- **REQ-008 (Unwanted):** IF a client exceeds the `"public"` rate limit on `CAT-01..06`, THEN the system SHALL return HTTP `429` (`RATE_LIMITED`).

### 3.2. Chain Admin — Branches & Closures (`ADM-01..04`)
- **REQ-009 (Event-driven):** WHEN an `ADMIN` calls `GET /api/v1/admin/branches` (`ADM-01`), the system SHALL return all branches (active and inactive); WHERE `?includeClosures=true` is passed, the response SHALL also include `closures[]` (all `BranchClosures` including chain-wide `BranchId = NULL`).
- **REQ-010 (Event-driven):** WHEN an `ADMIN` calls `PUT /api/v1/admin/branches` (`ADM-02` upsert):
  - WHERE `id == null`: validate unique `Code` and `CloseTime > OpenTime`, insert `Branches`, and initialize `BranchInventories (StockQuantity = 0)` for every existing `Products` row inside a DB Transaction.
  - WHERE `id != null`: validate `CloseTime > OpenTime` and update; IF `IsActive` transitions `1 -> 0`, verify zero open bookings (`PENDING_CONFIRMATION`, `CONFIRMED`, `CHECKED_IN`, `IN_PROGRESS`) exist for `branchId` inside a DB Transaction.
  On commit, evict `CAT-01` (`cat:bootstrap`) cache.
- **REQ-011 (Unwanted):** IF `ADM-02` receives a duplicate `Code`, `CloseTime <= OpenTime`, unknown `id`, or attempts to deactivate a branch with open bookings, THEN roll back and return HTTP `409` (`BRANCH_CODE_EXISTS` / `BRANCH_HAS_OPEN_BOOKINGS`), `400` (`INVALID_OPERATING_HOURS`), or `404` (`BRANCH_NOT_FOUND`).
- **REQ-012 (Event-driven):** WHEN an `ADMIN` calls `POST /api/v1/admin/branch-closures` (`ADM-03`) with `ClosureDate` (start date), optional `ClosureEndDate` (end date, defaulting to `ClosureDate`), `BranchId` (`NULL` = chain-wide), and `Reason`, the system SHALL validate `ClosureDate >= TODAY`, `ClosureEndDate >= ClosureDate`, range `<= 60` days, verify no overlapping closure exists for the same `BranchId` (`c.ClosureDate <= ClosureEndDate && c.ClosureEndDate >= ClosureDate`), and verify zero open bookings exist across `[ClosureDate, ClosureEndDate]` for the target branch (or all branches if `BranchId IS NULL`) inside a DB Transaction, insert the closure, and evict `CAT-01` cache; WHEN an `ADMIN` calls `DELETE /api/v1/admin/branch-closures/{closureId}` (`ADM-04`), the system SHALL delete the closure if `ClosureDate > TODAY` and evict `CAT-01` cache.
- **REQ-013 (Unwanted):** IF `ADM-03` targets a date range with open bookings, overlaps an existing closure for the same `BranchId`, has `ClosureDate < TODAY`, `ClosureEndDate < ClosureDate`, or range `> 60` days, THEN return HTTP `409` (`CLOSURE_HAS_OPEN_BOOKINGS` / `CLOSURE_ALREADY_EXISTS`) or `400` (`INVALID_CLOSURE_DATE`); IF `ADM-04` targets a missing closure or `ClosureDate <= TODAY`, THEN return HTTP `404` (`CLOSURE_NOT_FOUND`) or `409` (`CLOSURE_ALREADY_STARTED`).

### 3.3. Chain Admin — Categories, Services (`hasChemical`), Products (`requiresAge18`/`isPreorderable`), Shifts, Cancel Reasons (`ADM-05..11`, `ADM-14`, `HR-01`)
- **REQ-014 (Event-driven):** WHEN an `ADMIN` calls `GET /api/v1/admin/categories` (`ADM-05`) or `PUT /api/v1/admin/categories` (`ADM-06` upsert), the system SHALL list or create/update `Categories` (`Type IN ('SERVICE', 'PRODUCT')`) and evict `CAT-01` cache on mutation.
- **REQ-015 (Unwanted):** IF `ADM-06` receives an invalid `Type` or empty `Name`, THEN return HTTP `400` (`VALIDATION_ERROR`).
- **REQ-016 (Event-driven):** WHEN an `ADMIN` calls `GET /api/v1/admin/services` (`ADM-07`) or `PUT /api/v1/admin/services` (`ADM-08` upsert), the system SHALL list (including **`hasChemical`**) or create/update `Services` validating `Category.Type == 'SERVICE'`, `Price >= 0`, `DurationMinutes > 0 AND DurationMinutes % 20 == 0`, and persisting **`hasChemical`**, then evict `CAT-01` cache on mutation.
- **REQ-017 (Unwanted):** IF `ADM-08` receives `DurationMinutes <= 0` or `DurationMinutes % 20 != 0`, or a non-`SERVICE` category, THEN return HTTP `400` (`INVALID_SERVICE_DURATION` / `INVALID_CATEGORY_TYPE`).
- **REQ-018 (Event-driven):** WHEN an `ADMIN` calls `GET /api/v1/admin/products` (`ADM-09`) or `PUT /api/v1/admin/products` (`ADM-10` upsert), the system SHALL list all products including `CostPrice`, **`requiresAge18`**, and **`isPreorderable`** (`ADM-09`), or create (auto-generating a unique immutable `Sku` when blank/colliding, persisting `requiresAge18`, `isPreorderable`, plus initializing `BranchInventories (StockQuantity = 0)` for all branches inside a DB Transaction) / update a product (`ADM-10`, keeping existing `Sku` immutable).
- **REQ-019 (Unwanted):** IF `ADM-10` receives an empty `Name`, negative `UnitPrice`/`CostPrice`, or a non-`PRODUCT` category, THEN return HTTP `400` (`VALIDATION_ERROR` / `INVALID_CATEGORY_TYPE`).
- **REQ-020 (Event-driven):** WHEN an authenticated user calls `GET /api/v1/hr/rosters?view=shifts` (`HR-01`), the system SHALL return `Shifts`; WHEN an `ADMIN` calls `PUT /api/v1/admin/shifts` (`ADM-11` upsert), the system SHALL create or update a shift with `EndTime > StartTime`.
- **REQ-021 (Unwanted):** IF `ADM-11` receives `EndTime <= StartTime` or empty `Name`, THEN return HTTP `400` (`INVALID_SHIFT_TIME` / `VALIDATION_ERROR`).
- **REQ-022 (Event-driven):** WHEN an `ADMIN` calls `PUT /api/v1/admin/cancel-reasons` (`ADM-14` upsert), the system SHALL create or update `CancelReasons` (`Code`, `Label`, `ApplicableTo IN ('CUSTOMER','SHOP','BOTH')`, `HasViolation`, `IsActive`) and evict `CAT-01` cache.
- **REQ-023 (Unwanted):** IF `ADM-14` receives a duplicate `Code` or invalid `ApplicableTo`, THEN return HTTP `409` (`CANCEL_REASON_CODE_EXISTS`) or `400` (`VALIDATION_ERROR`).

### 3.4. Chain Admin — Team & Barbers (`ADM-12..13`)
- **REQ-024 (Event-driven):** WHEN an `ADMIN` calls `GET /api/v1/admin/users` (`ADM-12`) with optional `branchId` and `role`, the system SHALL return staff accounts (`STAFF`, `BARBER`, `BRANCH_MANAGER`, `ADMIN`), including `TierLevel`, `Bio`, `IsWorking`, and `serviceIds` for `BARBER` accounts.
- **REQ-025 (Event-driven):** WHEN an `ADMIN` calls `PUT /api/v1/admin/users` (`ADM-13` upsert) inside a DB Transaction:
  - WHERE `id == null`: create `Users` for branch roles (`STAFF`, `BARBER`, `BRANCH_MANAGER` with required `BranchId`; creating a new `ADMIN` is forbidden), plus persist `Barbers` before `BarberServices` when `Role == 'BARBER'`.
  - WHERE `id != null`: update user profile, `BranchId`, `IsActive`, and (for `BARBER`) `TierLevel`, `Bio`, `IsWorking`, and `BarberServices`.
  On commit, evict `CAT-02` (`cat:barbers:*`) cache for affected branch(es).
- **REQ-026 (Unwanted):** IF `ADM-13` attempts to create a new `ADMIN` (`id == null, Role == 'ADMIN'`), promote a non-`ADMIN` to `ADMIN`, or deactivate/demote any `ADMIN` account (including `currentUser.UserId`), THEN reject with HTTP `403` (`ADMIN_CREATION_FORBIDDEN` / `ADMIN_PROMOTION_FORBIDDEN` / `ADMIN_MODIFICATION_FORBIDDEN` / `ADMIN_SELF_MODIFICATION_FORBIDDEN`); IF `ADM-13` sets `IsWorking = 0`, `IsActive = 0`, or transfers `BranchId` for a `BARBER` with assigned open bookings OR whose removal reduces remaining shift capacity below concurrent open bookings on any upcoming scheduled date, THEN reject with HTTP `409` (`BARBER_HAS_OPEN_BOOKINGS` / `BARBER_REMOVAL_EXCEEDS_CAPACITY`); IF `MobilePhone`/`Email` conflicts, THEN return HTTP `409` (`PHONE_ALREADY_REGISTERED` / `EMAIL_ALREADY_REGISTERED`).
- **REQ-027 (Unwanted):** IF any non-`ADMIN` user calls `ADM-01..14`, THEN return HTTP `403` (`FORBIDDEN`).

### 3.5. Static Image Upload (`CNT-05`)
- **REQ-028 (Event-driven):** WHEN a `BARBER`, `STAFF`, `BRANCH_MANAGER`, or `ADMIN` calls `POST /api/v1/uploads/images` (`CNT-05`) with a multipart image file (`<= 5MB`, `.jpg`/`.jpeg`/`.png`/`.webp` matching binary magic bytes), the system SHALL save the file under `Uploads:RootPath` with a GUID filename and return `{ "url": "/uploads/<filename>" }`.
- **REQ-029 (Unwanted):** IF `CNT-05` receives an unauthorized caller, a file `> 5MB`, an unsupported extension/MIME/magic-byte signature, or an empty file, THEN reject with HTTP `401`/`403` or `400` (`FILE_TOO_LARGE` / `INVALID_IMAGE_FORMAT`) and write nothing to disk.

### 3.6. Frontend Public Pages, Admin Console & Offline AI `/styles` (`pbs-fe`)
- **REQ-030 (Ubiquitous):** The `pbs-fe` application SHALL wire public pages (`/`, `/branches`, `/services`, `/shop`, `/shop/:id`, `/blog`, `/blog/:slug`) exclusively through `src/api/catalog.api.ts` (`CAT-01..06`) and Admin pages (`/console/admin/*`) exclusively through `src/api/admin.api.ts` (`ADM-01..14`, `HR-01`) and `src/api/content.api.ts` (`CNT-05`), adhering to "The Dark Room" design tokens and **Ponytail** (`~400` lines/file, minimal components, direct typed API calls). `/shop` SHALL display per-branch stock availability and `18+`/Lounge badges with zero shopping cart or checkout controls; Admin Services & Products forms SHALL expose `hasChemical`, `requiresAge18`, and `isPreorderable` toggles.
- **REQ-031 (Event-driven):** WHEN a user opens `/styles` and clicks **"Quét mặt gợi ý kiểu tóc"**, the frontend SHALL display a mandatory Consent dialog before accessing camera or file input; IF the user declines, THEN remain on `/styles` without activating camera or reading any image.
- **REQ-032 (Event-driven):** WHEN the user consents and captures/uploads a photo on `/styles`, `@mediapipe/tasks-vision` (loaded locally from `/mediapipe/`) SHALL detect facial landmarks 100% in-browser (0 image network requests), compute geometric ratios `R1..R4` to classify one of 5 `FACE_SHAPES` (`round`, `long`, `square`, `oval`, `heart`), allow manual override via **"Đổi nếu sai"**, combine with hair texture in `recommend(face, hair)` to display at most `3` recommended styles (mapped to live `CAT-01` services), and navigate to `/book?serviceId=<id>` on **"Đặt kiểu này"**.
- **REQ-033 (Unwanted):** IF MediaPipe detects no face in the captured/uploaded image, THEN `/styles` SHALL display a clear error prompting retake/re-upload and SHALL NOT guess a face shape; WHERE camera is unavailable or declined, the user SHALL be able to use **Plan B (3 quick questions)** producing the same 5 `FACE_SHAPES`.

---

## 4. Non-Functional Requirements (Measurable)

- **NFR-001 (Caching & Performance):** `CAT-01..02` and `CAT-05..06` MUST use `IMemoryCache` + HTTP `Cache-Control: public, max-age=60` and respond in `< 50ms` p95 on cache hit (`< 200ms` p95 on cache miss); Admin mutations (`ADM-02..04`, `ADM-06`, `ADM-08`, `ADM-13..14`, `ADM-16`) MUST immediately evict the corresponding cache keys.
- **NFR-002 (Compression & Rate Limiting):** All `CAT-01..06` responses support Gzip/Brotli compression and enforce the `"public"` rate limit (`429 RATE_LIMITED`).
- **NFR-003 (Upload Safety):** `CNT-05` enforces hard size cap `5,242,880 bytes` (5MB), validates extension + binary magic bytes, and strips original filenames.
- **NFR-004 (Privacy / Offline AI):** `/styles` transmits `0 bytes` of customer facial imagery to any network host.
- **NFR-005 (Data Integrity & Ponytail Code Quality):** Multi-table writes (`ADM-02`, `ADM-10`, `ADM-13`) and guard mutations (`ADM-02`, `ADM-03`, `ADM-13`) execute inside explicit EF Core DB Transactions; `0` unregistered routes beyond the **22 Phase 2 endpoints**; FE files `<= ~400` lines, 0 wrapper bloat, 1 small focused xUnit test per non-trivial logic, `0` build/lint/test errors.

---

## 5. Data & API Contract Summary (API v2.1.0)

- **Database Tables Used (32-Table Schema — 0 New Tables):** `Branches`, `BranchClosures` (`ClosureDate..ClosureEndDate`), `Users`, `Barbers`, `Categories`, `Services` (`HasChemical`), `BarberServices`, `Products` (`RequiresAge18`, `IsPreorderable`), `BranchInventories`, `Shifts`, `WorkSchedules`, `Bookings` (guard queries), `CancelReasons`, `BlogPosts`, `PolicySettings` (**21 keys**).
- **Registered Endpoints (22):**
  - Public Catalog (`6`): `CAT-01` `GET /api/v1/public/bootstrap` (kèm `hasChemical` & 27 policy keys), `CAT-02` `GET /api/v1/public/branches/{branchId}/barbers`, `CAT-03` `GET /api/v1/public/products` (hỗ trợ `?preorderable=true`, trả `requiresAge18`/`isPreorderable`), `CAT-04` `GET /api/v1/public/products/{productId}`, `CAT-05` `GET /api/v1/public/posts`, `CAT-06` `GET /api/v1/public/posts/{slug}`.
  - Chain Admin (`14`): `ADM-01..04` (Branches & Closures), `ADM-05..06` (Categories), `ADM-07..08` (Services kèm `hasChemical`), `ADM-09..10` (Products kèm `CostPrice`, `requiresAge18`, `isPreorderable`), `ADM-11` (Shifts), `ADM-12..13` (Users/Barbers), `ADM-14` (CancelReasons).
  - Shared Reads & Upload (`2`): `HR-01` `GET /api/v1/hr/rosters?view=shifts`, `CNT-05` `POST /api/v1/uploads/images`.

---

## 6. Error Handling Contract

| HTTP | Error Code | Trigger |
| :--- | :--- | :--- |
| `400` | `VALIDATION_ERROR`, `INVALID_OPERATING_HOURS`, `INVALID_CLOSURE_DATE`, `INVALID_SERVICE_DURATION`, `INVALID_CATEGORY_TYPE`, `INVALID_SHIFT_TIME`, `FILE_TOO_LARGE`, `INVALID_IMAGE_FORMAT` | Invalid DTO, `DurationMinutes % 20 != 0`, `CloseTime <= OpenTime`, `EndTime <= StartTime`, bad upload file. |
| `401` | `UNAUTHORIZED` | Missing/invalid JWT on protected endpoint (`ADM-*`, `CNT-05`, `HR-01`). |
| `403` | `FORBIDDEN`, `ADMIN_SELF_MODIFICATION_FORBIDDEN` | Non-`ADMIN` calling `ADM-01..14`; `CUSTOMER` calling `CNT-05`; `ADMIN` self-demoting/deactivating. |
| `404` | `BRANCH_NOT_FOUND`, `CLOSURE_NOT_FOUND`, `CATEGORY_NOT_FOUND`, `SERVICE_NOT_FOUND`, `PRODUCT_NOT_FOUND`, `SHIFT_NOT_FOUND`, `USER_NOT_FOUND`, `CANCEL_REASON_NOT_FOUND`, `POST_NOT_FOUND` | Target entity missing or inactive on public detail route. |
| `409` | `BRANCH_CODE_EXISTS`, `BRANCH_HAS_OPEN_BOOKINGS`, `CLOSURE_HAS_OPEN_BOOKINGS`, `CLOSURE_ALREADY_EXISTS`, `CLOSURE_ALREADY_STARTED`, `SKU_ALREADY_EXISTS`, `PHONE_ALREADY_REGISTERED`, `EMAIL_ALREADY_REGISTERED`, `BARBER_HAS_OPEN_BOOKINGS`, `BARBER_REMOVAL_EXCEEDS_CAPACITY`, `CANCEL_REASON_CODE_EXISTS` | Uniqueness conflict or active-booking/capacity guard triggered. |
| `429` | `RATE_LIMITED` | Public catalog rate limit exceeded. |

---

## 7. Acceptance Criteria (BDD)

- **AC-01 (Bootstrap Cache, `hasChemical` & Eviction — `CAT-01`, `ADM-08`):**
  - *Given* `GET /api/v1/public/bootstrap` (`CAT-01`) has cached active services, *When* `ADMIN` upserts a `40m` service with `hasChemical = true` via `PUT /api/v1/admin/services` (`ADM-08`), *Then* `CAT-01` cache is evicted immediately and the next `CAT-01` call returns the new service with `hasChemical = true` and `Cache-Control: public, max-age=60`; calling `ADM-08` with `durationMinutes = 45` returns `400 INVALID_SERVICE_DURATION`.
- **AC-02 (Public Shop Preorder Filter & `CostPrice` Omission — `CAT-03`/`CAT-04`):**
  - *Given* seeded products including an 18+ cocktail (`IsPreorderable = 1, RequiresAge18 = 1, StockQuantity = 5, CostPrice = 40000`), an out-of-stock preorder item (`StockQuantity = 0`), and a retail wax (`IsPreorderable = 0`), *When* an unauthenticated user calls `CAT-03?preorderable=true`, *Then* only the in-stock preorderable item is returned with `requiresAge18 = true`, `isPreorderable = true`, live `stockQuantity`, and `costPrice` is completely absent.
- **AC-03 (Upsert Auto-Initialize Inventory & V4.3 Flags — `ADM-02`/`ADM-10`):**
  - *Given* 2 existing active branches, *When* `ADMIN` creates a product (`id = null`, `requiresAge18 = true`, `isPreorderable = true`) via `PUT /api/v1/admin/products` (`ADM-10`), *Then* `BranchInventories (StockQuantity = 0)` rows are created for every branch in the same transaction and `ADM-09` returns both flags plus `CostPrice`.
- **AC-04 (Deactivation & Self-Protection Guards — `ADM-02`/`ADM-03`/`ADM-13`):**
  - *Given* a branch or barber with an open `CONFIRMED` booking, *When* `ADMIN` deactivates the branch (`ADM-02`), adds a closure on that date (`ADM-03`), or sets `IsWorking = 0` (`ADM-13`), *Then* the API returns `409`; *When* `ADMIN` attempts to deactivate their own account (`ADM-13`), *Then* `403 ADMIN_SELF_MODIFICATION_FORBIDDEN`.
- **AC-05 (Image Upload Validation — `CNT-05`):**
  - *Given* an authenticated `STAFF` user, *When* uploading a valid `<= 5MB` `.png` image, *Then* it returns `{ "url": "/uploads/..." }`; spoofed `.exe` renamed `.png` or `> 5MB` returns `400`.
- **AC-06 (Offline AI `/styles`):**
  - *Given* `/styles` is loaded and network is disabled, *When* user accepts Consent and scans/uploads a face photo (or completes Plan B), *Then* 0 image requests are sent, 1 of 5 `FACE_SHAPES` is shown with *"Đổi nếu sai"*, up to 3 hairstyles are recommended, and *"Đặt kiểu này"* navigates to `/book?serviceId=...`.

---

## 8. Out of Scope

- Online booking & slot-holds (`BOOK-01..06` — Phase 3).
- Reception board, Walk-in, branch-ops, SignalR `HUB-01`, MinuteCronWorker, Violations (`REC-01..07`, `ADM-17..18` — Phase 4).
- Payments, PayOS webhooks, POS, Inventory (`PAY-01..04`, `INV-01..03` — Phase 5).
- Weekly roster registration/publish, shift swaps, leave requests, blog authoring/notifications (`HR-02..08`, `CNT-01..04`, `CNT-06..07` — Phase 6).
- Reports & Leaderboard (`RPT-01..02` — Phase 7).

---

## Changelog

### v2.2.0 (2026-12-17)
- **Codebase Sync (`API_REGISTRY.md` `v2.4.0`):** Cập nhật `CAT-01` bootstrap từ 27 → **21 `PolicySettings`** (bỏ `SLOT_HOLD_MINUTES` và `GUEST_MAX_DURATION_MINUTES` theo migrations `10` & `13`); đồng bộ schema 32 bảng & `BranchClosures` khoảng ngày (`REQ-001`, `REQ-012`).

### v2.1.0 (2026-12-13)
- **V4.3 & API v2.1 Alignment:** Bổ sung `hasChemical` cho `Services` trên `CAT-01` & `ADM-07..08`; bổ sung lọc `?preorderable=true` (kèm `StockQuantity > 0`) và các trường `requiresAge18`, `isPreorderable` cho `Products` trên `CAT-03..04` & `ADM-09..10`; cập nhật `CAT-01` đọc đủ 27 `PolicySettings`.
- **Ponytail Maintainability:** Khóa rõ chuẩn ~400 dòng/file, minimal components, direct typed API calls, 0 wrapper thừa, 1 test gọn cho mỗi logic không tầm thường.

### v2.0.0 (2026-12-10)
- **Major Breaking Change (API v2.0 Minimal Consolidation):** Rút gọn Phase 2 xuống **22 endpoints** (`CAT-01..06`, `ADM-01..14`, `HR-01?view=shifts`, `CNT-05`), thêm `IMemoryCache` + `Cache-Control` + cache eviction.

### v1.0.0 (2026-12-09)
- Initial Phase 2 specification covering public storefront/blog/shop, Admin Console CRUD, and offline `/styles` AI Face Scan.

---

## Definition of Done (Spec DoD)
- [x] Khớp 100% `docs/BUSINESS_SPEC_V4.3.md` và `docs/API_REGISTRY.md` `v2.1.0` (`CAT-01..06`, `ADM-01..14`, `HR-01?view=shifts`, `CNT-05`).
- [x] Đủ 8 thành phần bắt buộc, 33 yêu cầu EARS (`REQ-001`..`REQ-033`), 5 NFR và 6 BDD scenarios.
- [ ] `Human Final Review` đạt `APPROVED` để khóa `v2.1.0`.

---

## AI Agent Recommendation
- Status: PENDING HUMAN REVIEW
- Scope: `.sdd/features/feat-003-catalog-admin-styles/SPEC.md` (`v2.2.0` — Synced `CAT-01` 21 policies, 32-table schema)
- Recommendation: Human Director approve and lock `SPEC.md` `v2.2.0`.
- Evidence: `pbs-be/Pbs.Api/Features/PublicCatalog/`, `Features/Admin/`, `docs/API_REGISTRY.md` (`v2.4.0`).
- Required human decision: Approve `SPEC.md` `v2.2.0` via `/sdd-review`.

## Human Final Review
- Status: APPROVED
- Decision: Phê duyệt đồng bộ v2.2.0 (CAT-01..06 21 chính sách, ADM-01..14, BranchClosures khoảng ngày, HR-01, CNT-05).
- Reviewer: Nam, Human Director
- Reviewed at: 2026-12-17T14:20:15+07:00
- Follow-up: SPEC đã khóa APPROVED & LOCKED; dùng làm nguồn sự thật duy nhất cho PLAN/TASKS và kiểm định.
