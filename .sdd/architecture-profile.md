# Architecture Profile — Phantom Barber Shop (PBS)

> **Profile Version:** 2.0.0
> **Last Updated:** 2026-12-18
> **Status:** PENDING HUMAN REVIEW *(upgraded from v1.0.0 APPROVED to match SRS, SDS & API Registry v2.4.0)*

Tài liệu này là nguồn sự thật cho mọi SDD/ADD skill khi sinh `PLAN.md`, `TASKS.md`, và thực thi code. Skill đọc profile này thay vì suy đoán từ văn bản tự do.

---

## 1. Repository Evidence (Bằng chứng Đã Quan sát — 2026-12-18)

| Nguồn | Quan sát thực tế |
| :--- | :--- |
| `AGENTS.md` (root) | Xác định dự án Phantom Barber Shop (PBS), kiến trúc Modular Monolith 1 project `pbs-be/Pbs.Api` (Feature Slice, cấm MediatR/AutoMapper/Generic Repository), Frontend `pbs-fe` (React 19 + TypeScript + Vite + CSS Modules + TanStack Query), MSSQL **32 bảng** (`UTC+7`), triển khai AWS EC2 + Nginx + AWS RDS + Cloudflare. |
| `docs/BUSINESS_SPEC_V4.3.md` | Đặc tả nghiệp vụ đầy đủ V4.3: 6 vai trò, 7 trạng thái Booking, 4 nguồn Booking (`ONLINE_GUEST`, `ONLINE_CUSTOMER`, `WALK_IN`, `PHONE`), **21 khóa `PolicySettings`**, Lounge Pre-order 18+, cảnh báo dị ứng, điểm danh, đổi ca chéo 3 bước, báo cáo khách vi phạm từ nhân viên, xuất Excel bảng lương & doanh thu. |
| `docs/API_REGISTRY.md` (`v2.4.0`) | Danh mục khóa cứng **`73` REST Endpoints + `1` SignalR Hub (`/hubs/reception`)** (đã bỏ `BOOK-06` slot hold ở `v2.3.0`; thêm `HR-09..11` điểm danh, `REC-08` & `ADM-19..20` báo cáo khách vi phạm ở `v2.4.0`). Mọi Controller Action BE và `src/api/*.api.ts` FE gắn comment `// API_ID: <Mã>`. |
| `docs/srs/SRS_PBS.docx` & `docs/srs/00-baseline-traceability.md` | SRS chuẩn SWP391: **11 Business Flows (`BF-01`–`BF-11`)**, **50 Use Cases (`UC-01`–`UC-50`)**, **49 Screens (`SCR-01`–`SCR-49`)**, **32 Entities (6 ERD Zones A–F)**, **3 Background Jobs (`JOB-01`–`JOB-03`)**, **4 External APIs (`EXT-01`–`EXT-04`)**. |
| `docs/sds/PBS_SDS_Final.docx` | SDS chuẩn SWP391: High Level Design (Feature Slice Modular Monolith, Package Diagram), Database Design 6 Zones A–F (32 bảng, 13 custom indexes), Detailed Design cho toàn bộ module. |
| `docs/FRONTEND_STANDARDS.md` & `pbs-fe/DESIGN.md` | Quy chuẩn "The Dark Room" CSS Modules thuần, không Tailwind, không animation/tween, tách 3 file phẳng. |
| Build manifests & source code | **Đã hoàn thiện:** `pbs-be/Pbs.sln` (`Pbs.Api` + `Pbs.Tests` 53 xUnit tests), `pbs-be/sql/01_schema_v4_3.sql` + `02_seed_reference_v4_3.sql` + `03_seed_sample_data.sql` + migrations `06`–`14`, `pbs-fe/package.json` (React 19 + TS + Vite), `.github/workflows/{ci,deploy}.yml`, `deploy/`. |

---

## 2. Technology Bindings

### 2.1. Bindings Đã Chốt bởi Human Director

| Hạng mục | Binding Đã Chọn | Trạng thái | Ghi chú |
| :--- | :--- | :--- | :--- |
| **Architecture Style (BE)** | Modular Monolith — 1 project `pbs-be/Pbs.Api` theo Feature Slice | `APPROVED (v1.0.0)` | Khớp `AGENTS.md` và SDS §I.1–I.2; cấm tách nhiều project Clean Architecture. |
| **Architecture Style (FE)** | Feature-based + 3-file flat page (`<Page>.tsx`, `use<Page>.ts`, `<Page>.module.css`) | `APPROVED (v1.0.0)` | Khớp `docs/FRONTEND_STANDARDS.md` & `pbs-fe/DESIGN.md`, cấm Tailwind & animation. |
| **Backend Runtime & Framework** | `.NET 8 LTS` (`net8.0`) + ASP.NET Core Web API (`pbs-be/Pbs.Api`) | `APPROVED (v1.0.0)` | Verified `dotnet build` 0 errors. |
| **Backend Validation** | `DataAnnotations` + manual validation trong `<Module>Service` | `APPROVED (v1.0.0)` | Lỗi nghiệp vụ ném `BusinessException` map sang `MSG01`–`MSG40` (SRS). |
| **Backend ORM / Database** | Entity Framework Core (`Microsoft.EntityFrameworkCore.SqlServer`) + Microsoft SQL Server (`UTC+7`) | `UPDATED (v2.0.0)` | Khớp 1:1 `01_schema_v4_3.sql` + migrations `06`–`14` (**32 bảng**, 6 ERD Zones A–F, 13 custom indexes). |
| **Backend Test & Build Commands** | `xUnit` (`pbs-be/Pbs.Tests`) — `dotnet build pbs-be/Pbs.sln` & `dotnet test pbs-be/Pbs.Tests/Pbs.Tests.csproj` | `APPROVED (v1.0.0)` | 49 unit/integration tests + 4 SQL concurrency tests (`PBS_TEST_SQL`). |
| **Realtime & Background Jobs** | ASP.NET Core SignalR (`/hubs/reception`, `HUB-01`) + `MinuteCronWorker` (`JOB-01`–`JOB-03`, 60s) | `APPROVED (v1.0.0)` | In-memory trên 1 process EC2. |
| **Frontend Runtime & Framework** | React 19 + TypeScript + Vite (`pbs-fe`), TanStack Query, Axios (`withCredentials: true`), React Router v7, ExcelJS | `APPROVED (v1.0.0)` | 49 screens (`SCR-01`–`SCR-49`) khớp `pbs-fe/src/router.tsx` & SRS. |
| **Frontend Lint / Typecheck / Build** | `npm run lint` (ESLint) + `npx tsc --noEmit` + `npm run build` (trong `pbs-fe`) | `APPROVED (v1.0.0)` | Chạy tự động trên GitHub Actions CI (`ci.yml`). |
| **Offline AI** | `@mediapipe/tasks-vision` (`.task` + `.wasm` trong `pbs-fe/public/mediapipe/`) | `APPROVED (v1.0.0)` | Chạy 100% ở trình duyệt cho `/styles` (`SCR-06`), 0 upload ảnh sinh trắc. |
| **Version Control & CI/CD** | Git + GitHub (`SWP.git`: `feat/* -> dev -> main`) + GitHub Actions CI/CD | `UPDATED (v2.0.0)` | Nâng cấp từ `Local-only` ở v1.0.0 sang repo nhóm 5 thành viên có PR CI. |

---

## 3. Quy tắc Áp dụng theo Trạng thái Profile

- Mọi thay đổi schema, API hoặc screen phải đồng bộ đồng thời `docs/BUSINESS_SPEC_V4.3.md`, `docs/API_REGISTRY.md`, `docs/srs/`, `docs/sds/` và `.sdd/`.

---

## AI Agent Recommendation
- Status: PENDING HUMAN REVIEW
- Scope: .sdd/architecture-profile.md (v2.0.0)
- Recommendation: Phê duyệt bản cập nhật Architecture Profile `v2.0.0` đồng bộ 100% với SRS (`32` thực thể, `49` màn hình, `50` UC, `11` BF), SDS (6 ERD Zones A–F, Feature Slice) và `API_REGISTRY.md` `v2.4.0` (`73` REST + `1` SignalR Hub, `21` PolicySettings).
- Evidence: `docs/srs/00-baseline-traceability.md`, `docs/sds/PBS_SDS_Final.docx`, `docs/API_REGISTRY.md` (`v2.4.0`), `docs/BUSINESS_SPEC_V4.3.md`, `pbs-be/Pbs.sln`, `pbs-fe/package.json`.
- Risks and assumptions: Khối `Human Final Review` v1.0.0 bên dưới được giữ nguyên làm lịch sử; v2.0.0 chờ Human Director xác nhận qua `/sdd-review`.
- Required human decision: Human Director xác nhận `v2.0.0` cho `.sdd/architecture-profile.md`.

## Human Final Review
- Status: APPROVED
- Decision: Phê duyệt Architecture Profile v1.0.0: .NET 8 LTS (8.0.100) + ASP.NET Core 1-project Feature Slice + EF Core + MSSQL (UTC+7) + DataAnnotations/manual validation + xUnit (dotnet build, dotnet test); React 19 + TS + Vite + CSS Modules + ESLint + tsc --noEmit + npm run build; Local-only (không dùng Git).
- Reviewer: Nam, Human Director
- Reviewed at: 2026-12-09T00:33:13+07:00
- Follow-up: Sử dụng profile đã APPROVED này cho mọi pha /sdd-plan, /sdd-tasks và /add-execute.
