# SPEC.md — `feat-002-be-fe-skeleton-auth` (Phase 1: Khung xương BE & FE + Xác thực — API v2.1 / V4.3)

> **Feature Slug:** `feat-002-be-fe-skeleton-auth`
> **Version:** `2.2.0` (SemVer — Minor Sync: `AppDbContext` 32 bảng, `PolicyService` & `ADM-15..16` 21 khóa `PolicySettings`)
> **Status:** `DRAFT`
> **Spec Depth:** `Detailed` (8 thành phần đầy đủ — JWT/Refresh rotation `AUTH-03`/`AUTH-04`, BCrypt, brute-force lockout, DB Transaction gộp `Customers`, `allergyTags`/`allergyNote`, RBAC 6 vai trò, `AppDbContext` **32 bảng**, `IMemoryCache` cho **21 `PolicySettings`**, 4 chuẩn hiệu năng & resilience ở `Program.cs`, 3 layout FE)
> **Architecture Profile:** `.sdd/architecture-profile.md` (`v1.0.0` — `APPROVED` ngày `2026-12-09T00:33:13+07:00`)
> **Context Reference:** `.sdd/features/feat-002-be-fe-skeleton-auth/CONTEXT.md` (`DRAFT — PENDING HUMAN REVIEW`)
> **Single Source of Truth:** `docs/BUSINESS_SPEC_V4.3.md`, `docs/API_REGISTRY.md` (`v2.4.0` — `AUTH-01..07`, `ADM-15..16`), `docs/FRONTEND_STANDARDS.md`, `pbs-be/sql/10_remove_slot_hold.sql`, `pbs-be/sql/13_remove_unused_policies.sql`

---

## Confirmed Assumptions (Đã Xác nhận tại Clarification-First)

1. **Token & OTP TTL:** `accessToken` JWT = `30 phút`, `refreshToken` = `7 ngày` (rotation khi `AUTH-03` với `grantType: "REFRESH"`: thu hồi token cũ, cấp cặp mới), OTP = `6 chữ số`, hiệu lực `5 phút`, dùng 1 lần.
2. **FE Token Storage & Refresh Queue:** Lưu `accessToken`/`refreshToken` trong `localStorage`; `pbs-fe/src/api/client.ts` bật `withCredentials: true`, tự gắn `Authorization: Bearer`, và dùng 1 promise refresh dùng chung gọi `AUTH-03 (grantType: "REFRESH")` khi nhiều request nhận `401` cùng lúc.
3. **Gộp `Customers` theo SĐT (`AUTH-02`):** SĐT đã có trong `Users` → `409 PHONE_ALREADY_REGISTERED`; SĐT chưa có `Users` nhưng có `Customers (UserId = NULL, GuestMobilePhone = phone)` → gán `UserId = NewUserId` trong DB Transaction; chưa có → tạo mới `Customers`.
4. **Hồ sơ Dị ứng Khách hàng (V4.3 §3.9 & §3.14):** `AllergyTags` (`NVARCHAR(200)`) và `AllergyNote` (`NVARCHAR(300)`) được lưu trên bảng `Customers`, đọc ra ở `AUTH-06` (`GET /api/v1/auth/me`) và cập nhật qua `AUTH-07` (`PATCH /api/v1/auth/me`) khi `Role == 'CUSTOMER'`.
5. **Dev Mode (`CONTEXT.md`):** Môi trường `Development` log mã OTP ra server console và cho phép bypass Turnstile khi chưa cấu hình secret; BE chạy `http://localhost:5000`, FE Vite chạy `http://localhost:5173` proxy `/api/v1`, `/hubs`, `/uploads` sang `5000`.

---

## 1. Context & Goal

### 1.1. Mục tiêu
Khởi tạo khung xương hoàn chỉnh cho Backend (`pbs-be/Pbs.Api` + `pbs-be/Pbs.Tests`) và Frontend (`pbs-fe`) theo chuẩn **API v2.1 (V4.3)** và phong cách **Ponytail** (gọn nhẹ, ~400 dòng/file, không over-engineer), triển khai đầy đủ **9 API nền tảng** (`AUTH-01..07`, `ADM-15..16`), ánh xạ 1:1 **32 bảng** V4.3 trong `AppDbContext`, quản trị **21 khóa `PolicySettings`**, 4 middleware hiệu năng & resilience (`AddRateLimiter`, `AddResponseCompression`, named `HttpClient` timeout `15s`, `IMemoryCache`) và 3 khung giao diện (`PublicLayout`, `AccountLayout`, `ConsoleLayout`).

### 1.2. Giá trị nghiệp vụ
Cung cấp luồng xác thực hợp nhất (`AUTH-01..05`), hồ sơ khách hàng kèm trạng thái vi phạm & dị ứng hóa chất phục vụ Fast-Track `/book` (`AUTH-06..07`), quản trị 21 khóa `PolicySettings` có cache (`ADM-15..16`), và nền tảng kiến trúc sạch/bảo vệ tải cho Phase 2–7.

---

## 2. Actors & Roles

| Actor / Role | Quyền trong Phase 1 (API v2.1) | Màn hình / Layout |
| :--- | :--- | :--- |
| `GUEST` (Chưa đăng nhập) | Gọi `AUTH-01`, `AUTH-02`, `AUTH-03`, `AUTH-05`. | `PublicLayout` (`/`, `/login`, `/register`, `/reset-password`). |
| `CUSTOMER` | Gọi `AUTH-04`, `AUTH-06` (kèm `violationCount90d`, `blockedUntilAt`, `isRegularCustomer`, `allergyTags`, `allergyNote`), `AUTH-07` (cập nhật họ tên, avatar, `allergyTags`, `allergyNote`, đổi mật khẩu). | `PublicLayout` + `AccountLayout` (`/account/profile`, placeholder `/account/bookings`). |
| `BARBER` | Gọi `AUTH-04`, `AUTH-06`, `AUTH-07`. Bị chặn `ADM-15..16`. | `ConsoleLayout` (menu động riêng cho `BARBER`). |
| `STAFF` | Gọi `AUTH-04`, `AUTH-06`, `AUTH-07`. Bị chặn `ADM-15..16`. | `ConsoleLayout` (menu động riêng cho `STAFF`). |
| `BRANCH_MANAGER` | Gọi `AUTH-04`, `AUTH-06`, `AUTH-07`. Bị chặn `ADM-15..16`. | `ConsoleLayout` (menu động riêng cho `BRANCH_MANAGER`). |
| `ADMIN` | Gọi `AUTH-04`, `AUTH-06`, `AUTH-07`, `ADM-15`, `ADM-16`. | `ConsoleLayout` (menu động toàn chuỗi + `/console/admin/policies`). |

---

## 3. Functional Requirements (EARS Notation)

### 3.1. Khung xương Backend, 32 Bảng EF Core & Middleware Hiệu năng (`pbs-be/Pbs.Api`)
- **REQ-001 (Ubiquitous):** The `Pbs.Api` backend project SHALL follow the single-project flat Feature Slice architecture on `.NET 8` (`net8.0`, zero MediatR/AutoMapper/Repository wrappers), map all **32 SQL tables** (including `ShiftSwapRequests`, `ManagerAttendances`, `PayosPendingOrders`, `CustomerReports`, and all columns from migrations `06`–`14`) 1:1 in `Data/AppDbContext.cs` and `Data/Entities/PbsEntities.cs`, and return the unified JSON envelope `{ "success": true, "data": ... }` or `{ "success": false, "error": { "code": "...", "message": "..." } }` across every endpoint.
- **REQ-002 (Event-driven):** WHEN a service throws a `BusinessException`, the global exception middleware SHALL catch it and return the corresponding HTTP status code (`400`, `401`, `403`, `404`, `409`, `429`, `504`) with `{ "success": false, "error": { "code", "message" } }`.
- **REQ-003 (Unwanted):** IF an unhandled exception occurs during request processing, THEN the global exception middleware SHALL log the exception internally and return HTTP `500` with `{ "success": false, "error": { "code": "INTERNAL_SERVER_ERROR", "message": "Đã xảy ra lỗi hệ thống, vui lòng thử lại sau." } }` without leaking stack traces or secrets.
- **REQ-004 (Event-driven):** WHEN `CurrentUser.EnsureBranchAccess(int branchId)` is called for a user with `Role IN ('BARBER', 'STAFF', 'BRANCH_MANAGER')`, the system SHALL verify that `currentUser.BranchId == branchId`.
- **REQ-005 (Unwanted):** IF `currentUser.BranchId != branchId` for a branch-scoped user, THEN `CurrentUser.EnsureBranchAccess` SHALL throw `BusinessException("FORBIDDEN_BRANCH", ..., 403)`.
- **REQ-006 (Ubiquitous):** The `PolicyService` SHALL read all **21 active `PolicySettings` keys** (after removing `SLOT_HOLD_MINUTES` and 5 unused policy keys in migrations `10` & `13`) from `IMemoryCache` (populating from `PhantomBarberDb` on cache miss) and expose typed getters; `GuestCookieHelper` SHALL sign and verify the `pbs_guest_token` HttpOnly cookie using ASP.NET Core Data Protection (`SameSite=Lax; HttpOnly`).
- **REQ-007 (Ubiquitous):** `Program.cs` SHALL register:
  1. ASP.NET Core `AddRateLimiter` with named policies (`"public"`, `"auth-strict"`, `"booking-strict"`) returning HTTP `429` with JSON envelope `{ "success": false, "error": { "code": "RATE_LIMITED", "message": "..." } }`,
  2. `AddResponseCompression` with Brotli and Gzip providers enabled for `/api/v1/*` JSON responses,
  3. Named `HttpClient` registrations (`"Turnstile"` and `"PayOS"`) configured with a hard `Timeout = TimeSpan.FromSeconds(15)`.
- **REQ-008 (Unwanted):** IF any service invokes an external HTTP endpoint (Turnstile or PayOS), THEN it SHALL NOT hold an open database transaction during the HTTP call, and IF the call exceeds `15s` or fails transport, THEN it SHALL abort cleanly and return HTTP `502`/`504` (`EXTERNAL_SERVICE_TIMEOUT` / `CAPTCHA_INVALID`) without leaving locks in SQL Server.

### 3.2. Gửi OTP & Đăng ký Gộp `CustomerId` (`AUTH-01`, `AUTH-02`)
- **REQ-009 (Event-driven):** WHEN `POST /api/v1/auth/otp` (`AUTH-01`) receives a valid `mobilePhone`, `purpose` (`REGISTER` or `RESET_PASSWORD`), and valid Turnstile token (verified via named `"Turnstile"` `HttpClient` with `15s` timeout outside any DB Transaction; bypassed only when `Development` has no configured secret), the system SHALL generate a 6-digit OTP valid for 5 minutes, store its SHA-256 hash in `AuthTokens` (`OTP_REGISTER` or `OTP_RESET`), and enforce a 60-second cooldown and a maximum of 5 OTPs per day per phone and per IP alongside the `"auth-strict"` rate limiter.
- **REQ-010 (Unwanted):** IF `AUTH-01` violates the rate limiter, is called within 60 seconds of the previous OTP, exceeds 5 OTPs/day for the same phone or IP, or fails Turnstile verification, THEN the system SHALL reject the request with HTTP `429` (`RATE_LIMITED` / `OTP_COOLDOWN` / `OTP_DAILY_LIMIT_EXCEEDED`) or HTTP `400` (`CAPTCHA_INVALID`).
- **REQ-011 (Event-driven):** WHEN `POST /api/v1/auth/register` (`AUTH-02`) receives a valid `fullName`, `mobilePhone`, `password`, and valid unexpired unrevoked `OTP_REGISTER` code, the system SHALL open a DB Transaction, mark the OTP token revoked, create a `Users` row (`Role = 'CUSTOMER'`, `BranchId = NULL`, BCrypt password hash), and either link the existing `Customers (UserId = NULL, GuestMobilePhone = mobilePhone)` row to `NewUserId` or insert a new `Customers` row, then return `accessToken`, `refreshToken`, and user info.
- **REQ-012 (Unwanted):** IF `AUTH-02` receives an already-registered `mobilePhone` in `Users`, an invalid/expired/used OTP, or a password shorter than 6 characters, THEN the system SHALL roll back any write and return HTTP `409` (`PHONE_ALREADY_REGISTERED`) or HTTP `400` (`INVALID_OTP` / `VALIDATION_ERROR`).

### 3.3. Cấp/Làm mới Token Hợp nhất, Đăng xuất & Quên Mật khẩu (`AUTH-03`, `AUTH-04`, `AUTH-05`)
- **REQ-013 (Event-driven):** WHEN `POST /api/v1/auth/token` (`AUTH-03`, protected by `"auth-strict"` rate limiter) receives `grantType == "PASSWORD"` with a matching `identifier` (`MobilePhone` or `Email`) and valid BCrypt `password` for an active, unlocked user, the system SHALL reset `FailedLoginCount = 0` and `LockoutEndAt = NULL`, issue a 30-minute Bearer JWT (`UserId`, `Role`, `BranchId`) and a 7-day `refreshToken` (stored SHA-256 hashed in `AuthTokens`), and return tokens plus user info.
- **REQ-014 (Event-driven):** WHEN `POST /api/v1/auth/token` (`AUTH-03`) receives `grantType == "REFRESH"` with a valid, unexpired, unrevoked `refreshToken` matching `AuthTokens`, the system SHALL revoke the old `refreshToken`, issue a new 30-minute `accessToken` and a new 7-day `refreshToken` (rotation) inside a DB Transaction, and return them.
- **REQ-015 (Unwanted):** IF `AUTH-03` receives an unknown `grantType`, THEN return HTTP `400` (`VALIDATION_ERROR`); IF `grantType == "PASSWORD"` fails password check, THEN increment `FailedLoginCount`, lock for 5 minutes (`LockoutEndAt = SYSDATETIME() + 5m`) upon 5 consecutive failures, and return HTTP `401` (`INVALID_CREDENTIALS`) or HTTP `429` (`ACCOUNT_LOCKED`); IF `IsActive == 0`, THEN return HTTP `403` (`ACCOUNT_DISABLED`); IF `grantType == "REFRESH"` receives a missing/unknown/expired/revoked `refreshToken`, THEN return HTTP `401` (`INVALID_REFRESH_TOKEN`).
- **REQ-016 (Event-driven):** WHEN an authenticated user calls `DELETE /api/v1/auth/token` (`AUTH-04`) with their `refreshToken`, the system SHALL set `RevokedAt = SYSDATETIME()` on the matching `AuthTokens` row belonging to `currentUser.UserId`.
- **REQ-017 (Unwanted):** IF an unauthenticated request calls `AUTH-04`, THEN the system SHALL return HTTP `401` (`UNAUTHORIZED`).
- **REQ-018 (Event-driven):** WHEN `POST /api/v1/auth/password-reset` (`AUTH-05`) receives a registered `mobilePhone`, valid `OTP_RESET` code, and valid `newPassword`, the system SHALL update `Users.PasswordHash` (BCrypt), reset `FailedLoginCount = 0` and `LockoutEndAt = NULL`, revoke the OTP and all active `REFRESH` tokens for that user inside a DB Transaction.
- **REQ-019 (Unwanted):** IF `AUTH-05` receives an unregistered `mobilePhone` or an invalid/expired/used `OTP_RESET`, THEN the system SHALL reject the request with HTTP `400` (`INVALID_OTP`) or HTTP `404` (`USER_NOT_FOUND`).

### 3.4. Hồ sơ Cá nhân (Kèm Dị ứng V4.3) & 27 Chính sách Hệ thống (`AUTH-06`, `AUTH-07`, `ADM-15`, `ADM-16`)
- **REQ-020 (Event-driven):** WHEN an authenticated user calls `GET /api/v1/auth/me` (`AUTH-06`), the system SHALL return their profile (`UserId`, `Role`, `BranchId`, `FullName`, `MobilePhone`, `Email`, `AvatarUrl`); WHERE `Role == 'CUSTOMER'`, the system SHALL also include `violationCount90d` (unexcused violations within `VIOLATION_WINDOW_DAYS`), `blockedUntilAt`, `isRegularCustomer` (`CompletedBookingCount >= 1`), **`allergyTags`**, and **`allergyNote`** read from `Customers` (supporting V4.3 §3.9 & §3.14 Fast-Track).
- **REQ-021 (Unwanted):** IF an unauthenticated request calls `AUTH-06` or `AUTH-07`, THEN the system SHALL return HTTP `401` (`UNAUTHORIZED`).
- **REQ-022 (Event-driven):** WHEN an authenticated user calls `PATCH /api/v1/auth/me` (`AUTH-07`) with optional `fullName`, `avatarUrl`, password change (`currentPassword` + `newPassword`), or (for `CUSTOMER`) **`allergyTags`** (`<= 200` chars) and **`allergyNote`** (`<= 300` chars), the system SHALL validate inputs (verifying `currentPassword` via BCrypt when changing password), update `Users`, and persist `AllergyTags`/`AllergyNote` on the user's `Customers` row.
- **REQ-023 (Unwanted):** IF `AUTH-07` attempts to change password with an incorrect `currentPassword` or invalid `newPassword`, or supplies `allergyTags > 200` chars or `allergyNote > 300` chars, THEN the system SHALL reject the request with HTTP `400` (`INVALID_CURRENT_PASSWORD` / `VALIDATION_ERROR`).
- **REQ-024 (Event-driven):** WHEN an `ADMIN` calls `GET /api/v1/admin/policies` (`ADM-15`) or `PUT /api/v1/admin/policies` (`ADM-16`), the system SHALL return all **21 `PolicySettings`** rows (`ADM-15`) or update only values of existing keys among the 21 standard keys and immediately evict both `PolicyService` `IMemoryCache` and `CAT-01` bootstrap cache (`ADM-16`).
- **REQ-025 (Unwanted):** IF a non-`ADMIN` calls `ADM-15`/`ADM-16`, THEN the system SHALL return HTTP `403` (`FORBIDDEN`); IF `ADM-16` contains an unknown `PolicyKey` or empty value, THEN the system SHALL reject the request with HTTP `400` (`INVALID_POLICY_KEY` / `VALIDATION_ERROR`).

### 3.5. Khung xương Frontend & 3 Layouts (`pbs-fe`)
- **REQ-026 (Ubiquitous):** The `pbs-fe` application SHALL route all HTTP requests exclusively through `src/api/client.ts` (`baseURL: '/api/v1'`, `withCredentials: true`) and `src/api/*.api.ts` (annotated with `// API_ID:`), implement **"The Dark Room"** design system (`docs/FRONTEND_STANDARDS.md`: CSS Modules thuần, 0 Tailwind, 0 JS animation/tween), adhere to **Ponytail** lite-code maintainability (`~400` lines max/file, zero unnecessary wrappers), expose `allergyTags`/`allergyNote` editing on `/account/profile` (`CUSTOMER`), display all 27 policy keys on `/console/admin/policies` (`ADMIN`), and render 3 role-guarded layouts (`PublicLayout`, `AccountLayout`, `ConsoleLayout`).
- **REQ-027 (Event-driven):** WHEN `src/api/client.ts` receives HTTP `401` on a non-auth request while a `refreshToken` exists, the interceptor SHALL invoke `AUTH-03` (`POST /api/v1/auth/token` with `grantType: "REFRESH"`) once (queuing concurrent 401 requests onto a single refresh promise) and retry the original request with the new `accessToken`.
- **REQ-028 (Unwanted):** IF `AUTH-03 (REFRESH)` fails or a user navigates to a route outside their authorized role, THEN `pbs-fe` SHALL clear stored tokens (on refresh failure) and redirect immediately to `/login` or the user's authorized home route without rendering unauthorized console views.

---

## 4. Non-Functional Requirements (Measurable)

- **NFR-001 (Backend Build & Unit Tests):** `dotnet build` and `dotnet test` in `pbs-be` MUST exit with code `0`, `0` compilation errors, and `100%` passing xUnit tests (1 small focused test per non-trivial logic: `CustomerId` merge, 5-fail lockout, `PASSWORD|REFRESH` rotation, `AUTH-06`/`AUTH-07` allergy fields, `PolicyService` 27 keys + `CAT-01` eviction, `CurrentUser.EnsureBranchAccess`).
- **NFR-002 (Frontend Lint, Typecheck & Build):** `npm run lint`, `npx tsc --noEmit`, and `npm run build` in `pbs-fe` MUST exit with code `0` and `0` errors.
- **NFR-003 (Zero Prohibited Patterns & Ponytail Budget):** `pbs-fe/src` MUST contain `0` Tailwind classes/configs, `0` JS animation libraries, `0` direct `fetch`/`axios` calls inside `*.tsx`, `100%` `// API_ID:` comments on every `src/api/*.api.ts` function and Backend Controller action, and keep source files `<= ~400` lines with zero MediatR/AutoMapper/Repository wrappers on BE.
- **NFR-004 (API Whitelist Compliance — v2.1.0):** `Pbs.Api` MUST expose ONLY the **9 registered endpoints** (`AUTH-01..07`, `ADM-15..16`) in Phase 1 — `0` unregistered routes.
- **NFR-005 (Security):** Passwords MUST be hashed with BCrypt (`cost >= 11`); refresh tokens and OTP codes MUST be stored hashed (SHA-256) in `AuthTokens`, never plaintext; JWT signing key MUST be read from configuration (`Jwt:SecretKey`).
- **NFR-006 (Rate Limiting & Compression Resilience):** `AddRateLimiter` MUST return HTTP `429 RATE_LIMITED` when thresholds on `AUTH-01`/`AUTH-03` are exceeded; `AddResponseCompression` MUST serve `Content-Encoding: br` or `gzip` for `/api/v1/*`; named `HttpClient` instances (`"Turnstile"`, `"PayOS"`) MUST enforce `Timeout = 15s` and NEVER run inside a DB Transaction.

---

## 5. Data & API Contract Summary (API v2.1.0)

- **Database Tables Mapped (All 29 V4.3 Tables):** `AppDbContext` maps all 29 tables from `01_schema_v4_3.sql` 1:1 (including `ShiftSwapRequests` and all V4.3 columns on `Branches`, `Customers`, `Services`, `Products`, `Bookings`, `Orders`, `OrderItems`). Phase 1 actively queries `Users`, `AuthTokens`, `Customers`, `Violations`, `PolicySettings`, `Branches`.
- **Registered Endpoints (9):**
  - `AUTH-01` `POST /api/v1/auth/otp` (`Public`, `"auth-strict"` rate limit)
  - `AUTH-02` `POST /api/v1/auth/register` (`Public`)
  - `AUTH-03` `POST /api/v1/auth/token` (`Public`, `"auth-strict"` rate limit, `grantType: "PASSWORD" | "REFRESH"`)
  - `AUTH-04` `DELETE /api/v1/auth/token` (`Auth`)
  - `AUTH-05` `POST /api/v1/auth/password-reset` (`Public`)
  - `AUTH-06` `GET /api/v1/auth/me` (`Auth`, returns `allergyTags` & `allergyNote` for `CUSTOMER`)
  - `AUTH-07` `PATCH /api/v1/auth/me` (`Auth`, updates `allergyTags` & `allergyNote` on `Customers` for `CUSTOMER`)
  - `ADM-15` `GET /api/v1/admin/policies` (`ADMIN`, 27 keys)
  - `ADM-16` `PUT /api/v1/admin/policies` (`ADMIN`, updates among 27 keys + evicts `PolicyService` & `CAT-01` cache)

---

## 6. Error Handling Contract

| HTTP | Error Code | Trigger |
| :--- | :--- | :--- |
| `400` | `VALIDATION_ERROR`, `INVALID_OTP`, `CAPTCHA_INVALID`, `INVALID_CURRENT_PASSWORD`, `INVALID_POLICY_KEY` | Dữ liệu không hợp lệ (`grantType`, `allergyTags > 200`, `allergyNote > 300`), OTP sai/hết hạn, mật khẩu cũ sai, policy key không thuộc 21 khóa chuẩn. |
| `401` | `UNAUTHORIZED`, `INVALID_CREDENTIALS`, `INVALID_REFRESH_TOKEN` | Thiếu/hết hạn JWT, sai mật khẩu, refresh token không hợp lệ/đã thu hồi. |
| `403` | `FORBIDDEN`, `FORBIDDEN_BRANCH`, `ACCOUNT_DISABLED` | Sai vai trò, truy cập lệch `BranchId`, tài khoản bị khóa `IsActive = 0`. |
| `404` | `USER_NOT_FOUND` | SĐT chưa đăng ký khi gọi `AUTH-05`. |
| `409` | `PHONE_ALREADY_REGISTERED` | Đăng ký trùng SĐT đã tồn tại trong `Users`. |
| `429` | `RATE_LIMITED`, `ACCOUNT_LOCKED`, `OTP_COOLDOWN`, `OTP_DAILY_LIMIT_EXCEEDED` | Vượt rate limiter, sai mật khẩu 5 lần (khóa 5p), gửi OTP chưa đủ 60s hoặc vượt 5 lần/ngày. |
| `500` | `INTERNAL_SERVER_ERROR` | Lỗi ngoài dự kiến (không lộ stack trace). |
| `504` | `EXTERNAL_SERVICE_TIMEOUT` | Gọi Turnstile/PayOS vượt quá `15s` hard timeout. |

---

## 7. Acceptance Criteria (BDD)

### Scenario 1: Đăng nhập cả 5 vai trò mẫu & phân luồng Layout đúng quyền (`AUTH-03`)
- **Given** `PhantomBarberDb` (V4.3) đã seed 5 tài khoản mẫu (`ADMIN`, `BRANCH_MANAGER`, `STAFF`, `BARBER`, `CUSTOMER`) với hash BCrypt của `Admin@123`
- **When** từng vai trò đăng nhập qua `/login` gọi `POST /api/v1/auth/token` (`AUTH-03`, `grantType: "PASSWORD"`)
- **Then** Backend trả `200` (nén Gzip/Brotli khi client hỗ trợ) với `accessToken` + `refreshToken`, `CUSTOMER` vào `AccountLayout`, 4 vai trò nội bộ vào `ConsoleLayout` hiển thị đúng menu theo quyền của mình.

### Scenario 2: Đăng ký `AUTH-02` gộp `CustomerId` & cập nhật dị ứng `AUTH-06`/`AUTH-07`
- **Given** bảng `Customers` có 1 dòng `UserId = NULL`, `GuestMobilePhone = '0912345678'`, `CompletedBookingCount = 2`
- **When** khách đăng ký `AUTH-02` với `mobilePhone = '0912345678'`, sau đó gọi `PATCH /api/v1/auth/me` (`AUTH-07`) gửi `allergyTags = "Thuốc tẩy, Amoniac"` và `allergyNote = "Da đầu nhạy cảm"`
- **Then** hệ thống gộp chính dòng `Customers` cũ sang `UserId = NewUserId` và lưu thông tin dị ứng; `GET /api/v1/auth/me` (`AUTH-06`) trả `isRegularCustomer = true`, `allergyTags = "Thuốc tẩy, Amoniac"`, `allergyNote = "Da đầu nhạy cảm"`.

### Scenario 3: Khóa 5 phút sau 5 lần sai mật khẩu, Refresh Rotation & Logout (`AUTH-03`, `AUTH-04`)
- **Given** tài khoản `0900000005` đang hoạt động
- **When** nhập sai mật khẩu 5 lần liên tiếp vào `AUTH-03 (PASSWORD)`
- **Then** lần thứ 5 trở đi trả `429 ACCOUNT_LOCKED` trong 5 phút; sau khi đăng nhập lại, gọi `AUTH-03 (REFRESH)` thu hồi token cũ và cấp cặp mới; gọi `DELETE /api/v1/auth/token` (`AUTH-04`) khiến `refreshToken` cũ bị từ chối `401 INVALID_REFRESH_TOKEN`.

### Scenario 4: `ADMIN` quản trị đủ 21 khóa `PolicySettings` & xóa cache ngay lập tức (`ADM-15`, `ADM-16`)
- **Given** `ADMIN` đăng nhập và mở `/console/admin/policies`
- **When** xem danh sách (`ADM-15`) và sửa giá trị `SLOT_HOLD_MINUTES` qua `PUT /api/v1/admin/policies` (`ADM-16`)
- **Then** `ADM-15` trả đủ `27` khóa, DB cập nhật giá trị mới, cache `PolicyService` và `CAT-01` bị xóa ngay; `STAFF` gọi `ADM-16` bị chặn `403 FORBIDDEN`.

### Scenario 5: Middleware Rate Limiting & 15s External Timeout (`NFR-006`)
- **Given** `Pbs.Api` đang chạy với `AddRateLimiter` và named `HttpClient("Turnstile")` timeout `15s`
- **When** client gửi burst vượt ngưỡng vào `AUTH-01` hoặc `AUTH-03`
- **Then** hệ thống trả `429` với `{ "success": false, "error": { "code": "RATE_LIMITED", ... } }`.

---

## 8. Out of Scope

- Không triển khai CRUD chi nhánh, dịch vụ, sản phẩm, nhân sự, `/shop`, `/styles`, upload ảnh (`CAT-01..06`, `ADM-01..14`, `HR-01`, `CNT-05` thuộc Phase 2).
- Không triển khai đặt lịch, slot 20 phút, slot-holds, `Reception`, SignalR Hub, Cron 60s, thanh toán, POS, kho, ca làm, đổi ca, nghỉ phép, blog, báo cáo (Phase 3–7).
- Không tích hợp SMS Gateway production thật ở Phase 1 (chỉ interface + dev logger).

---

## Changelog

### v2.2.0 (2026-12-17)
- **Codebase Sync (`API_REGISTRY.md` `v2.4.0`):** Nâng `AppDbContext` & `PbsEntities.cs` lên **32 bảng** (thêm `ManagerAttendances`, `PayosPendingOrders`, `CustomerReports`); cập nhật `PolicyService` & `ADM-15..16` từ 27 → **21 khóa `PolicySettings`** (sau migrations `10` & `13`). Ảnh hưởng: `REQ-001`, `REQ-006`, `REQ-024`.

### v2.1.0 (2026-12-13)
- **V4.3 & API v2.1 Alignment:** Bổ sung `allergyTags` & `allergyNote` (lưu trên `Customers`) vào `AUTH-06` (`GET /auth/me`) và `AUTH-07` (`PATCH /auth/me`) cho Fast-Track §3.9/§3.14; nâng cấp `AppDbContext` + `Entities` lên **32 bảng** (thêm `ShiftSwapRequests` và các cột V4.3); nâng cấp `PolicyService` & `ADM-15..16` lên **21 khóa `PolicySettings`**.
- **Ponytail Maintainability:** Khóa rõ chuẩn ~400 dòng/file, 1-project flat slices, 0 wrapper thừa, 1 unit test gọn cho mỗi logic không tầm thường.

### v2.0.0 (2026-12-10)
- **Major Breaking Change (API v2.0 Minimal Consolidation):** Rút gọn Phase 1 xuống **9 endpoints** (`AUTH-01..07`, `ADM-15..16`), bổ sung `AddRateLimiter`, `AddResponseCompression`, named `HttpClient` `15s`.

### v1.1.0 (2026-12-09)
- Cập nhật chuẩn Frontend sang **"The Dark Room"** (`docs/FRONTEND_STANDARDS.md`) và áp dụng bắt buộc `ponytail`.

### v1.0.0 (2026-12-09)
- Khởi tạo `SPEC.md` cho `feat-002-be-fe-skeleton-auth` (Phase 1).

---

## Definition of Done (Spec DoD)
- [x] Khớp 100% `docs/BUSINESS_SPEC_V4.3.md` (32 bảng, 27 `PolicySettings`, `allergyTags`/`allergyNote`) và `docs/API_REGISTRY.md` `v2.1.0` (`AUTH-01..07`, `ADM-15..16`).
- [x] Đủ 8 thành phần bắt buộc, 28 yêu cầu EARS (`REQ-001`..`REQ-028`) và 6 NFR đo được (`NFR-001`..`NFR-006`).
- [ ] `Human Final Review` đạt `APPROVED` để khóa `v2.1.0`.

---

## AI Agent Recommendation
- Status: PENDING HUMAN REVIEW
- Scope: `.sdd/features/feat-002-be-fe-skeleton-auth/SPEC.md` (`v2.2.0` — Đồng bộ `AppDbContext` 32 bảng & `PolicyService`/`ADM-15..16` 21 khóa)
- Recommendation: Human Director duyệt `SPEC.md` `v2.2.0` khớp mã nguồn hiện tại.
- Evidence: `pbs-be/Pbs.Api/Data/AppDbContext.cs`, `Data/Entities/PbsEntities.cs`, `Common/PolicyService.cs`, `docs/API_REGISTRY.md` (`v2.4.0`).
- Required human decision: Phê duyệt `SPEC.md` `v2.2.0` qua `/sdd-review`.

## Human Final Review
- Status: APPROVED
- Decision: Phê duyệt đồng bộ v2.2.0 (AUTH-01..07, ADM-15..16 21 chính sách, AppDbContext 32 bảng).
- Reviewer: Nam, Human Director
- Reviewed at: 2026-12-17T14:20:15+07:00
- Follow-up: SPEC đã khóa APPROVED & LOCKED; dùng làm nguồn sự thật duy nhất cho PLAN/TASKS và kiểm định.
