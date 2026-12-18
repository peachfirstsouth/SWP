# TASKS.md — `feat-002-be-fe-skeleton-auth` (Phase 1: Khung xương BE & FE + Xác thực — API v2.1 / V4.3)

> **Feature Slug:** `feat-002-be-fe-skeleton-auth`
> **Version:** `2.2.0`
> **Spec Reference:** `.sdd/features/feat-002-be-fe-skeleton-auth/SPEC.md` (`v2.2.0` — `DRAFT — PENDING HUMAN REVIEW`)
> **Plan Reference:** `.sdd/features/feat-002-be-fe-skeleton-auth/PLAN.md` (`v2.2.0` — `DRAFT — PENDING HUMAN REVIEW`)
> **Architecture Profile:** `.sdd/architecture-profile.md` (`v1.0.0` — `APPROVED`)
> **Status:** `DRAFT (PENDING HUMAN REVIEW)`
> **Updated At:** 2026-12-17

---

## 1. Dependency Graph

```text
TASK-001 (Pbs.sln + Pbs.Api + Pbs.Tests + 4 Resilience Pillars + Common/)
    │
    ▼
TASK-002 (AppDbContext + 29 Entities khớp 1:1 01_schema_v4_3.sql)
    │
    ▼
TASK-003 (Features/Auth AUTH-01..07 + Allergy + Features/Admin ADM-15..16 [27 policies] + xUnit Tests)
    │
    ├──▶ TASK-004 (pbs-fe Dark Room + Ponytail + 3 Layouts + Auth / Profile [Allergy] / Policies [27])
    │
    ▼ (sau TASK-003 & TASK-004)
TASK-005 (Smoke Test HTTP BE :5000 <-> PhantomBarberDb V4.3)
```

---

## 2. Danh sách Task Chi tiết (Ponytail-Compliant)

### `TASK-001` — Khởi tạo `Pbs.sln`, `Pbs.Api` (`.NET 8`), `Pbs.Tests` (`xUnit`), 4 Resilience Pillars & `Common/`
- **Status:** `DONE` *(PolicyService đồng bộ 21 khóa `PolicySettings`)*
- **Owner:** Backend Agent (`pbs-be`)
- **Architecture Layer:** Backend Bootstrap & Common (`pbs-be/Pbs.Api/Common/`)
- **Profile Binding:** `.NET 8 LTS` (`net8.0`), 1-project flat Feature Slice (0 MediatR/AutoMapper/Repository wrappers), `JwtBearer`, `BCrypt.Net-Next`, `AddRateLimiter`, `AddResponseCompression`, named `HttpClient` (`15s`), `IMemoryCache`, `xUnit`
- **File Boundary:**
  - `pbs-be/Pbs.sln`, `pbs-be/Pbs.Api/{Pbs.Api.csproj,Program.cs,appsettings.json,appsettings.Development.json}`, `pbs-be/Pbs.Tests/Pbs.Tests.csproj`
  - `pbs-be/Pbs.Api/Common/{ApiResponse.cs,BusinessException.cs,CurrentUser.cs,PolicyService.cs,GuestCookieHelper.cs,CacheKeys.cs}` (`PolicyService` hỗ trợ đủ **21 khóa `PolicySettings`**)
- **blockedBy:** *(Không)*
- **Traceability:** `@ears .sdd/features/feat-002-be-fe-skeleton-auth/SPEC.md#REQ-001`..`REQ-008`, `NFR-001`, `NFR-005`, `NFR-006`
- **Verification Command:**
  ```powershell
  dotnet build C:\Nam\PBS\pbs-be\Pbs.sln
  ```
- **Pass Criteria:** Exit code `0`, `0` lỗi biên dịch; `Program.cs` có đủ `AddRateLimiter`, `AddResponseCompression`, named `HttpClient("Turnstile"|"PayOS")` timeout `15s`.

---

### `TASK-002` — Tạo `AppDbContext` + 32 Entities khớp 1:1 `01_schema_v4_3.sql`
- **Status:** `DONE` *(đã thêm `ManagerAttendance`, `PayosPendingOrder`, `CustomerReport`)*
- **Owner:** Backend Agent (`pbs-be`)
- **Architecture Layer:** Data Access (`pbs-be/Pbs.Api/Data/`)
- **Profile Binding:** `Microsoft.EntityFrameworkCore.SqlServer` (`DECIMAL(18,0)`, `DeleteBehavior.NoAction`, không Repository wrapper)
- **File Boundary:** `pbs-be/Pbs.Api/Data/AppDbContext.cs`, `pbs-be/Pbs.Api/Data/Entities/PbsEntities.cs` (đủ **32 bảng**, gồm `ShiftSwapRequests` và các cột V4.3: `Branches.WalkInPausedDate/Handover*`, `Customers.AllergyTags/AllergyNote`, `Services.HasChemical`, `Products.RequiresAge18/IsPreorderable`, `Bookings.ChemicalAlertAck`, `Orders.BookingId/Status/Age18Confirmed/nullable StaffUserId`, `OrderItems.PrepNote`)
- **blockedBy:** `TASK-001`
- **Traceability:** `@ears .sdd/features/feat-002-be-fe-skeleton-auth/SPEC.md#REQ-001`, `NFR-001`
- **Verification Command:**
  ```powershell
  dotnet build C:\Nam\PBS\pbs-be\Pbs.sln
  ```
- **Pass Criteria:** Exit code `0`, đủ 29 `DbSet<>` khớp 1:1 schema V4.3.

---

### `TASK-003` — Triển khai `Features/Auth` (`AUTH-01..07`), `Features/Admin` (`ADM-15..16`) & `Phase1AuthTests.cs`
- **Status:** `DONE`
- **Owner:** Backend Agent (`pbs-be`)
- **Architecture Layer:** Feature Slices (`Features/Auth`, `Features/Admin`) + Tests (`Pbs.Tests`)
- **Profile Binding:** Flat controllers (gắn `// API_ID:`), explicit validation + `BusinessException`, `BCrypt.Net-Next`, `IMemoryCache`, `xUnit` + EF Core InMemory
- **File Boundary:**
  - `pbs-be/Pbs.Api/Features/Auth/{AuthController.cs,AuthService.cs,AuthDtos.cs}` (`AUTH-01..07`: `POST /auth/otp`, `POST /auth/register` merge `Customers`, `POST /auth/token` `PASSWORD|REFRESH`, `DELETE /auth/token`, `POST /auth/password-reset`, `GET /auth/me` kèm `allergyTags`/`allergyNote`, `PATCH /auth/me` cập nhật `allergyTags`/`allergyNote` trên `Customers`)
  - `pbs-be/Pbs.Api/Features/Admin/{AdminPoliciesController.cs,AdminPolicyService.cs,AdminPolicyDtos.cs}` (`ADM-15..16` cho **21 khóa** + evict `PolicyService` & `CAT-01`)
  - `pbs-be/Pbs.Tests/Phase1AuthTests.cs` (1 test nhỏ cho mỗi logic không tầm thường: `CustomerId` merge, 5-fail lockout, `PASSWORD|REFRESH` rotation, `DELETE /auth/token` revoke, `AUTH-06/07` allergy fields, `ADM-15..16` 27 keys + cache eviction, `EnsureBranchAccess`)
- **blockedBy:** `TASK-002`
- **Traceability:** `@ears .sdd/features/feat-002-be-fe-skeleton-auth/SPEC.md#REQ-009`..`REQ-025`, `NFR-001`, `NFR-004`, `NFR-005`
- **Verification Command:**
  ```powershell
  dotnet build C:\Nam\PBS\pbs-be\Pbs.sln; if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }; dotnet test C:\Nam\PBS\pbs-be\Pbs.sln --no-build
  ```
- **Pass Criteria:** `dotnet build` và `dotnet test` exit code `0`, 100% tests PASS, chỉ lộ đúng 9 endpoint đã đăng ký.

---

### `TASK-004` — Khởi tạo `pbs-fe` ("The Dark Room", Ponytail ~400 dòng/file) + 3 Layouts + Auth / Profile / Policies
- **Status:** `DONE`
- **Owner:** Frontend Agent (`pbs-fe`)
- **Architecture Layer:** Frontend SPA (`pbs-fe/`)
- **Profile Binding:** React 19 + TS + Vite + CSS Modules thuần (0 Tailwind, 0 animation, ~400 dòng/file, không abstraction thừa), `@tanstack/react-query`, `react-router-dom`, `axios` (`withCredentials: true`, single-flight 401 refresh gọi `AUTH-03`), `lucide-react`, `ESLint`
- **File Boundary:**
  - `pbs-fe/{package.json,vite.config.ts,tsconfig.json,eslint.config.js,index.html}`
  - `pbs-fe/src/{main.tsx,router.tsx,styles/*,types/*,api/client.ts,api/auth.api.ts,api/admin.api.ts,hooks/useAuth.ts,components/ui/*,layouts/*}`
  - `pbs-fe/src/features/{home/HomePage.tsx,auth/*,profile/ProfilePage.tsx,admin/AdminPoliciesPage.tsx}` (`ProfilePage` có chỉnh `allergyTags`/`allergyNote` cho `CUSTOMER`; `AdminPoliciesPage` quản trị đủ 21 khóa)
- **blockedBy:** `TASK-003`
- **Traceability:** `@ears .sdd/features/feat-002-be-fe-skeleton-auth/SPEC.md#REQ-026`..`REQ-028`, `NFR-002`, `NFR-003`
- **Verification Command:**
  ```powershell
  Set-Location C:\Nam\PBS\pbs-fe; npm run lint; if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }; npx tsc --noEmit; if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }; npm run build
  ```
- **Pass Criteria:** `lint`, `tsc --noEmit`, `build` đều exit code `0`; mọi hàm `src/api/*.api.ts` có `// API_ID:`; mỗi file `<= ~400` dòng.

---

### `TASK-005` — Smoke test HTTP tích hợp BE (`:5000`) ↔ `.\P1MAN / PhantomBarberDb` (V4.3)
- **Status:** `DONE`
- **Owner:** Verification Agent
- **Architecture Layer:** Integration Smoke Verification
- **Profile Binding:** `Pbs.Api` (`.NET 8`) ↔ `PhantomBarberDb` V4.3 (`.\P1MAN`)
- **File Boundary:** Không sửa mã nguồn (chỉ chạy tạm `Pbs.Api` kiểm chứng HTTP rồi dừng process)
- **blockedBy:** `TASK-003`, `TASK-004`
- **Traceability:** BDD Scenarios 1–5 (`SPEC.md` §7)
- **Verification Command:** Khởi chạy `dotnet run --project C:\Nam\PBS\pbs-be\Pbs.Api\Pbs.Api.csproj --urls http://localhost:5000`, kiểm chứng `POST /api/v1/auth/token` (`grantType: "PASSWORD"`) cho cả 5 tài khoản mẫu (`Admin@123`), `GET/PATCH /api/v1/auth/me` (cập nhật & đọc lại `allergyTags`/`allergyNote`), `GET /api/v1/admin/policies` (`ADMIN` → `200` đủ 21 khóa, `STAFF` → `403`), header `Content-Encoding`, và `429 RATE_LIMITED`, rồi dừng server.
- **Pass Criteria:** Cả 5 vai trò đăng nhập `200`, `allergyTags`/`allergyNote` lưu & đọc lại đúng, `ADMIN` đọc đủ 27 `PolicySettings`, `STAFF` bị chặn `403`.

---

## 3. Definition of Done (Tasks DoD)

- [x] 5 task Atomic, `blockedBy` rõ ràng, Verification Command chính xác từ `.sdd/architecture-profile.md`.
- [x] Khớp 100% API `v2.1.0` (`AUTH-01..07`, `ADM-15..16`), 32 bảng, 27 `PolicySettings`, `allergyTags`/`allergyNote`.
- [x] Tuân thủ Ponytail lite-code maintainability (~400 dòng/file, 0 wrapper thừa, 1 test nhỏ/logic).
- [ ] `Human Final Review` đạt `APPROVED` trước `/add-execute`.

---

## AI Agent Recommendation
- Status: PENDING HUMAN REVIEW
- Scope: `.sdd/features/feat-002-be-fe-skeleton-auth/TASKS.md` (`v2.2.0` — Đồng bộ trạng thái DONE, 32 entities, 21 policies)
- Recommendation: Human Director duyệt `TASKS.md` `v2.2.0` khớp mã nguồn hiện tại.
- Evidence: `pbs-be/Pbs.Api/Data/AppDbContext.cs`, `pbs-be/Pbs.Tests/Phase1AuthTests.cs`, `docs/API_REGISTRY.md` (`v2.4.0`).
- Required human decision: Phê duyệt `TASKS.md` `v2.2.0` qua `/sdd-review`.

## Human Final Review
- Status: APPROVED
- Decision: Phê duyệt đồng bộ v2.2.0 (AUTH-01..07, ADM-15..16 21 chính sách, AppDbContext 32 bảng).
- Reviewer: Nam, Human Director
- Reviewed at: 2026-12-17T14:20:15+07:00
- Follow-up: Hoàn tất duyệt SDD; chạy /sdd-trace --diff khi cần kiểm tra truy vết.
