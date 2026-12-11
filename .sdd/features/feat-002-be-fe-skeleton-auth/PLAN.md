# PLAN.md — `feat-002-be-fe-skeleton-auth` (Phase 1: Khung xương BE & FE + Xác thực — API v2.1 / V4.3)

> **Feature Slug:** `feat-002-be-fe-skeleton-auth`
> **Version:** `2.2.0`
> **Spec Reference:** `.sdd/features/feat-002-be-fe-skeleton-auth/SPEC.md` (`v2.2.0` — `DRAFT — PENDING HUMAN REVIEW`)
> **Architecture Profile:** `.sdd/architecture-profile.md` (`v1.0.0` — `APPROVED` ngày `2026-12-09T00:33:13+07:00`)
> **Status:** `DRAFT (PENDING HUMAN REVIEW)`
> **Updated At:** 2026-12-17

---

## 1. Architecture Profile & Verified Environment Evidence

| Hạng mục | Approved Binding & Evidence |
| :--- | :--- |
| **Backend (`pbs-be`)** | `.NET 8 LTS` (`net8.0`), ASP.NET Core Web API 1-project flat Feature Slice (`Pbs.Api`) + `xUnit` (`Pbs.Tests`), EF Core SQL Server, `JwtBearer`, `BCrypt.Net-Next`, `AddRateLimiter`, `AddResponseCompression` (Brotli/Gzip), named `HttpClient` (`15s` timeout), `IMemoryCache`. |
| **Backend Verification (`ENG-03`)** | `dotnet build pbs-be/Pbs.sln` và `dotnet test pbs-be/Pbs.sln`. |
| **Frontend (`pbs-fe`)** | React 19 + TypeScript + Vite, CSS Modules thuần ("The Dark Room", cấm Tailwind & JS animation), `@tanstack/react-query`, `react-router-dom`, `axios`, `@microsoft/signalr`, `lucide-react`. |
| **Frontend Verification (`ENG-03`)** | `npm run lint`, `npx tsc --noEmit`, `npm run build` (trong `pbs-fe`). |
| **Database** | `PhantomBarberDb` trên SQL Server local `.\P1MAN` (Phase 0 `feat-001` `v2.0.0` — **32 bảng**, **21 `PolicySettings`**). |

---

## 2. Architectural Approach (API v2.1 + Ponytail Lite-Code Maintainability)

### 2.1. Nguyên tắc Ponytail Bắt buộc (BE & FE)
- **Smallest complete change:** Chỉ viết đúng mã cần cho `AUTH-01..07`, `ADM-15..16`, `AppDbContext` 32 bảng, `PolicyService` 21 khóa, 4 resilience middleware và 3 layouts FE.
- **Zero unnecessary wrappers/abstractions:**
  - BE: 1 project `Pbs.Api` duy nhất, Feature Slice phẳng (tối đa 3 file/module: `Controller`, `Service`, `Dtos`); **KHÔNG** MediatR, **KHÔNG** AutoMapper, **KHÔNG** `IGenericRepository<T>` / `IUnitOfWork` (dùng trực tiếp `AppDbContext`), map Entity → DTO bằng hàm C# thuần.
  - FE: giữ mỗi file `~400` dòng tối đa, không tạo abstraction/context thừa; gọi trực tiếp các hàm typed trong `src/api/*.api.ts` qua TanStack Query.
- **Explicit error handling & validation:** Validate DTO đầu vào tường minh (gồm giới hạn `allergyTags <= 200`, `allergyNote <= 300`, `grantType`, `PolicyKey` thuộc 21 khóa) và ném `BusinessException(code, message, statusCode)` để `GlobalExceptionMiddleware` chuẩn hóa JSON.
- **Focused unit tests:** Viết **1 test nhỏ, rõ ràng cho mỗi logic không tầm thường** trong `Phase1AuthTests.cs`.

### 2.2. Backend (`pbs-be/Pbs.Api`) — 4 Resilience Pillars & 29-Table EF Core
1. **Rate Limiting (`AddRateLimiter`):** Partition policy `"public"`, `"auth-strict"`, `"booking-strict"` trả `429 RATE_LIMITED` dạng JSON envelope.
2. **Response Compression (`AddResponseCompression`):** Brotli + Gzip cho `/api/v1/*`.
3. **Cache Registry (`Common/CacheKeys.cs` + `PolicyService.cs`):** Cache đủ **21 khóa `PolicySettings`** (thêm `MAX_COCKTAILS_PER_GUEST`, `MAX_LOUNGE_ITEMS_PER_BOOKING`, `SLOT_HOLD_MINUTES`); `ADM-16` evict ngay cả `policy:all` lẫn `cat:bootstrap`.
4. **Named `HttpClient` (`15s` Hard Timeout):** `"Turnstile"` và `"PayOS"` chạy hoàn toàn ngoài DB Transaction.
5. **Thin Controllers (`// API_ID:`):**
   - `AuthController.cs` (`AUTH-01..07`): `AUTH-06` trả kèm `allergyTags`, `allergyNote` từ `Customers`; `AUTH-07` cho phép `CUSTOMER` cập nhật `allergyTags`, `allergyNote` trên `Customers`.
   - `AdminPoliciesController.cs` (`ADM-15..16`): đọc & cập nhật 21 khóa `PolicySettings`.

### 2.3. Frontend (`pbs-fe`) — "The Dark Room" + Ponytail (~400 Lines/File)
- `src/api/client.ts`: `baseURL: '/api/v1'`, `withCredentials: true`, Bearer JWT, single-flight `refreshPromise` gọi `AUTH-03 (REFRESH)`.
- `src/api/auth.api.ts`: 7 hàm `AUTH-01..07` (`ProfileDto` có `allergyTags`, `allergyNote`).
- `src/api/admin.api.ts`: `ADM-15..16` (27 `PolicySettings`).
- `ProfilePage.tsx`: Hiển thị & cho `CUSTOMER` chỉnh sửa `allergyTags`, `allergyNote` cùng họ tên/mật khẩu.
- `AdminPoliciesPage.tsx`: Hiển thị & cập nhật đủ 21 khóa `PolicySettings`.

---

## 3. Components & File Paths

### 3.1. Backend (`pbs-be/`)
| Layer / Slice | File Paths | Trách nhiệm |
| :--- | :--- | :--- |
| Solution & Projects | `pbs-be/Pbs.sln`, `pbs-be/Pbs.Api/Pbs.Api.csproj`, `pbs-be/Pbs.Tests/Pbs.Tests.csproj` | `.NET 8`, EF Core SqlServer, JwtBearer, BCrypt.Net-Next, xUnit, EF Core InMemory. |
| Bootstrap & Middleware | `pbs-be/Pbs.Api/Program.cs`, `appsettings.json`, `appsettings.Development.json` | `AppDbContext`, `JwtBearer`, `IMemoryCache`, `DataProtection`, `AddRateLimiter`, `AddResponseCompression`, named `HttpClient` (`15s`), `GlobalExceptionMiddleware`, CORS dev, port `5000`. |
| Common (6 files) | `Common/{ApiResponse,BusinessException,CurrentUser,PolicyService,GuestCookieHelper,CacheKeys}.cs` | Envelope JSON, error middleware/exception, JWT claims & `EnsureBranchAccess`, cache **27 `PolicySettings`**, cookie `pbs_guest_token`, khóa cache dùng chung. |
| Data (EF Core 1:1) | `Data/AppDbContext.cs`, `Data/Entities/PbsEntities.cs` | Ánh xạ 1:1 **32 bảng** khớp `01_schema_v4_3.sql` (gồm `ShiftSwapRequests`, `ManagerAttendances`, `PayosPendingOrders`, `CustomerReports` và toàn bộ cột migrations `06`–`14`), `DECIMAL(18,0)`, `DeleteBehavior.NoAction`. |
| Feature Auth (3 files) | `Features/Auth/{AuthController,AuthService,AuthDtos}.cs` | **7 endpoints `AUTH-01..07`**: OTP 60s/5-per-day + Turnstile `15s` ngoài Tx, Register + merge `Customers` trong Tx, `POST /auth/token` (`PASSWORD|REFRESH`), `DELETE /auth/token`, `password-reset`, `GET/PATCH /auth/me` kèm `allergyTags`/`allergyNote`. |
| Feature Admin Policies (3 files) | `Features/Admin/{AdminPoliciesController,AdminPolicyService,AdminPolicyDtos}.cs` | **`ADM-15`** & **`ADM-16`** cho **21 `PolicySettings`** + evict `PolicyService` & `CAT-01`. |
| Unit Tests (`xUnit`) | `pbs-be/Pbs.Tests/Phase1AuthTests.cs` | 1 test nhỏ/logic: `CustomerId` merge, 5-fail lockout, `PASSWORD|REFRESH` rotation, `DELETE /auth/token` revoke, `AUTH-06/07` allergy fields, `ADM-15..16` 27 keys + cache eviction, `EnsureBranchAccess`. |

### 3.2. Frontend (`pbs-fe/`)
| Layer / Folder | File Paths | Trách nhiệm |
| :--- | :--- | :--- |
| Config & Entry | `pbs-fe/{package.json,vite.config.ts,tsconfig.json,eslint.config.js}`, `src/{main.tsx,router.tsx}` | Vite + React 19 + TS, proxy `/api/v1`, `/hubs`, `/uploads` -> `:5000`, Route guards theo Role. |
| Styles | `src/styles/{reset.css,tokens.css}` | Reset tối giản + tokens "The Dark Room" (0 Tailwind, 0 JS animation). |
| API & Types | `src/types/{api.ts,auth.ts}`, `src/api/{client.ts,auth.api.ts,admin.api.ts}` | Axios (`withCredentials: true`, single-flight 401 refresh via `AUTH-03`), 9 hàm gắn `// API_ID:`. |
| Hooks & UI | `src/hooks/useAuth.ts`, `src/components/ui/{Button,Input,Card,Badge}.tsx` + `*.module.css` | Session hook (`AUTH-06`) & component UI tối giản (mỗi file `~400` dòng max). |
| 3 Layouts | `src/layouts/Layouts.tsx` + `Layouts.module.css` | `PublicLayout`, `AccountLayout`, `ConsoleLayout` (lọc menu động 6 vai trò). |
| Screens | `src/features/auth/{LoginPage,RegisterPage,ResetPasswordPage}.tsx`, `src/features/profile/ProfilePage.tsx`, `src/features/admin/AdminPoliciesPage.tsx`, `src/features/home/HomePage.tsx` | Đăng nhập, đăng ký OTP, quên mật khẩu, hồ sơ + dị ứng (`allergyTags`/`allergyNote`) + vi phạm 90d, quản trị 27 `PolicySettings`. |

---

## 4. Data Flow

```text
[Browser (pbs-fe :5173)]
   ├── <Page>.tsx (~400 lines max) ──► TanStack Query
   │                                       │
   │                                       ▼
   │                             src/api/{auth,admin}.api.ts (// API_ID: AUTH-01..07, ADM-15..16)
   │                                       │
   │                                       ▼
   │                             src/api/client.ts (Bearer JWT + withCredentials + 401 AUTH-03 REFRESH)
   ▼ (Vite Proxy /api/v1) ─────────────────┘
[ASP.NET Core Pbs.Api :5000]
   ├── ResponseCompression (Brotli/Gzip) ──► RateLimiter (429 RATE_LIMITED) ──► GlobalExceptionMiddleware
   ├── JWT Auth Middleware ──► Thin Controller (// API_ID)
   ├── External HTTP (Turnstile, named HttpClient 15s — OUTSIDE DB Tx)
   ├── AuthService / AdminPolicyService (DB Tx where required; evicts Policy + CAT-01 cache)
   └── AppDbContext (EF Core, 29 tables) ──► SQL Server .\P1MAN (PhantomBarberDb V4.3)
```

---

## 5. Dependencies & Implementation Order

1. **TASK-001:** Khởi tạo `Pbs.sln`, `Pbs.Api`, `Pbs.Tests`, `Program.cs` (4 resilience pillars) và 6 file `Common/` (kèm `PolicyService` 21 khóa).
2. **TASK-002:** Xây dựng `AppDbContext` + `PbsEntities.cs` khớp 1:1 **32 bảng** `01_schema_v4_3.sql`.
3. **TASK-003:** Triển khai `Features/Auth` (`AUTH-01..07` kèm `allergyTags`/`allergyNote`), `Features/Admin` (`ADM-15..16` 21 khóa) và `Phase1AuthTests.cs`.
4. **TASK-004:** Khởi tạo `pbs-fe` ("The Dark Room", Ponytail ~400 dòng/file), `client.ts`, `auth.api.ts`, `admin.api.ts`, 3 Layouts, Auth/Profile (kèm dị ứng)/Policies (21 khóa).
5. **TASK-005:** Smoke test HTTP tích hợp BE `:5000` ↔ `PhantomBarberDb` (5 vai trò mẫu, `AUTH-03/04/06/07`, `ADM-15/16`, Gzip/Brotli, `429 RATE_LIMITED`).

---

## 6. Risks & Mitigations

| # | Rủi ro kỹ thuật | Mức độ | Biện pháp giảm thiểu |
| :--- | :--- | :--- | :--- |
| **R1** | **`DELETE /api/v1/auth/token` (`AUTH-04`) bị proxy lọc body.** | Trung bình | Đọc `[FromBody] LogoutRequest? body` kèm fallback header `X-Refresh-Token`; FE gửi `apiClient.delete('/auth/token', { data: { refreshToken } })`. |
| **R2** | **Refresh token race condition** khi nhiều request nhận `401` đồng thời. | Cao | 1 biến `refreshPromise` dùng chung trong `src/api/client.ts`. |
| **R3** | **EF Core map thiếu cột V4.3 hoặc lệch tên bảng `ShiftSwapRequests`.** | Cao | Đối chiếu từng entity/property trong `PbsEntities.cs` với `01_schema_v4_3.sql` và kiểm chứng qua smoke test thật vào `PhantomBarberDb`. |
| **R4** | **Turnstile HTTP treo > 15s giữ khóa DB.** | Cao | Gọi named `HttpClient("Turnstile")` (`Timeout = 15s`) hoàn toàn ngoài DB Transaction; trả `504 EXTERNAL_SERVICE_TIMEOUT`. |

---

## 7. Definition of Done (Plan DoD)

- [x] Khớp 100% `SPEC.md` `v2.1.0`, `docs/BUSINESS_SPEC_V4.3.md` (32 bảng, 27 `PolicySettings`) và `docs/API_REGISTRY.md` `v2.1.0`.
- [x] Áp dụng tường minh quy tắc Ponytail (1-project flat slices, 0 wrapper thừa, ~400 dòng/file, 1 test gọn/logic).
- [ ] `Human Final Review` đạt `APPROVED`.

---

## AI Agent Recommendation
- Status: PENDING HUMAN REVIEW
- Scope: `.sdd/features/feat-002-be-fe-skeleton-auth/PLAN.md` (`v2.2.0` — Đồng bộ 32 bảng & 21 `PolicySettings`)
- Recommendation: Human Director duyệt `PLAN.md` `v2.2.0` khớp mã nguồn hiện tại.
- Evidence: `pbs-be/Pbs.Api/Data/AppDbContext.cs`, `Common/PolicyService.cs`, `docs/API_REGISTRY.md` (`v2.4.0`).
- Required human decision: Phê duyệt `PLAN.md` `v2.2.0` qua `/sdd-review`.

## Human Final Review
- Status: APPROVED
- Decision: Phê duyệt đồng bộ v2.2.0 (AUTH-01..07, ADM-15..16 21 chính sách, AppDbContext 32 bảng).
- Reviewer: Nam, Human Director
- Reviewed at: 2026-12-17T14:20:15+07:00
- Follow-up: Dùng PLAN.md đã duyệt để đối chiếu TASKS.md và mã nguồn.
