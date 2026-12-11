# CONSTITUTION.md — Hiến pháp Kỹ thuật Phantom Barber Shop (PBS)

> **Version:** 2.0.0 (Synced with SRS, SDS & API Registry v2.4.0 — Approved by Human Director)
> **Status:** Approved
> **Thay đổi tài liệu này bắt buộc đi qua quy trình RFC (`/sdd-rfc --approve=<rfc-number>`). `/sdd-review` không thay thế RFC khi sửa `CONSTITUTION.md`.**

---

## Layer 1: Hard Rules (Luật Bất Khả Xâm Phạm)

### SEC-01 — Không lộ Secret và Dữ liệu Nhạy cảm
- Tuyệt đối không hardcode API key, connection string, JWT secret, mật khẩu, chứng chỉ, hoặc khóa PayOS/Turnstile trong mã nguồn hay commit.
- `Bookings.BarberNote` tuyệt đối không xuất hiện trong bất kỳ DTO nào trả về cho `Guest` và `Customer`.
- `CommissionAmount` của thợ khác tuyệt đối không xuất hiện trong API Leaderboard của `Barber`.
- Ảnh khuôn mặt từ luồng Quét mặt AI (`/styles`) xử lý 100% ở trình duyệt, tuyệt đối không gửi lên server.

### SEC-02 — Kiểm soát Phạm vi Quyền & Chi nhánh
- Mọi nhân sự có `Role IN ('BARBER', 'STAFF', 'BRANCH_MANAGER')` bắt buộc bị ép lọc theo `currentUser.BranchId` ở tầng Service; không tin `branchId` gửi từ client nếu không phải `ADMIN` (trừ các endpoint xem chung được nêu tường minh trong đặc tả).
- Cookie `GuestAccessToken` phải dùng `HttpOnly; SameSite=Lax; Secure` (trên HTTPS/Production) và ký bằng ASP.NET Core Data Protection.

### GOV-01 — Human Final Review & Không Self-Approve
- AI Agent không bao giờ được tự `APPROVED` artifact, review report, Architecture Profile, hoặc RFC của chính mình.
- Mọi thay đổi xuống pha lập kế hoạch (`PLAN.md`), phân rã (`TASKS.md`), và thực thi (`/add-execute`) phải đọc block `Human Final Review` đã lưu bền vững với `Status: APPROVED`.

### GOV-02 — Single Source of Truth & Anti-Hallucination
- Mọi tính năng phải tuân thủ tài liệu gốc: `docs/BUSINESS_SPEC_V4.3.md`, `docs/API_REGISTRY.md` (`v2.4.0`: **73 REST Endpoints + 1 SignalR Hub**), `docs/FRONTEND_STANDARDS.md`, `docs/IMPLEMENTATION_PLAN.md`, `docs/srs/SRS_PBS.docx`, `docs/sds/PBS_SDS_Final.docx`.
- Cấm tự ý tạo REST endpoint hoặc SignalR Hub ngoài danh mục `docs/API_REGISTRY.md` (`v2.4.0`). Mọi Controller Action và hàm gọi API ở `pbs-fe/src/api/*.api.ts` phải gắn comment `// API_ID: <Mã_API>`.
- Cấm tự ý thêm bảng, cột, hoặc trạng thái `Bookings.Status` ngoài **32 bảng** (6 ERD Zones A–F) và 7 trạng thái đã chốt.

---

## Layer 2: Architectural Constraints (Ràng buộc Kiến trúc)

### ARC-01 — Kiến trúc Backend (`pbs-be`): Modular Monolith 1 Project (Feature Slice)
- Chỉ dùng 1 project API duy nhất (`pbs-be/Pbs.Api`) và tùy chọn 1 project test (`pbs-be/Pbs.Tests`).
- Không tách thành 4–5 project Clean Architecture rườm rà (`Domain`/`Application`/`Infrastructure`/`Presentation`), không dùng `MediatR`, không dùng `AutoMapper`, không bọc `IGenericRepository<T>` / `IUnitOfWork` ngoài `AppDbContext`.
- Controller mỏng (không gọi `AppDbContext` trực tiếp); nghiệp vụ viết thẳng trong `<Module>Service` với map DTO tường minh bằng C# thuần / extension method.
- Các thao tác nhạy cảm (đặt lịch, duyệt lịch, gán ghế, trừ kho POS, thanh toán `Completed`) bắt buộc bọc trong DB Transaction để chống race condition.

### ARC-02 — Kiến trúc Frontend (`pbs-fe`): Tách biệt 3 Tầng Phẳng & Không Animation
- Mọi HTTP request đi qua `pbs-fe/src/api/<module>.api.ts` (bật `withCredentials: true`).
- Mỗi màn hình tổ chức tối đa 3 file phẳng: `<Page>.tsx` (JSX thuần), `use<Page>.ts` (logic + TanStack Query), `<Page>.module.css` (CSS Modules thuần). Không dùng Tailwind, CSS-in-JS, inline `style={{...}}`, hoặc thư viện animation/`transition`/`@keyframes`.

### ARC-03 — Đồng nhất Dữ liệu & Thời gian
- Schema SQL Server (`pbs-be/sql/01_schema_v4_3.sql` + migrations `06`–`14`) là chuẩn dữ liệu gốc: **32 bảng** (6 ERD Zones A–F), **13 custom indexes**, **21 khóa `PolicySettings`**.
- Múi giờ thống nhất `UTC+7` (`SE Asia Standard Time` trên AWS RDS, `Asia/Ho_Chi_Minh` trên EC2).

### ARC-04 — Tuân thủ Architecture Profile
- Mọi binding công nghệ (phiên bản SDK, thư viện test, linter, build command) phải lấy từ `.sdd/architecture-profile.md` đã `APPROVED`. Không tự suy đoán package hoặc command ngoài profile.

---

## Layer 3: Engineering Standards (Chuẩn Kỹ thuật)

### ENG-01 — Chuẩn JSON Response & Xử lý Lỗi
- Thành công: `{ "success": true, "data": ... }` (kèm `"meta"` khi phân trang).
- Thất bại: `{ "success": false, "error": { "code": "MÃ_LỖI_VIẾT_HOA", "message": "Thông báo tiếng Việt rõ ràng" } }`.
- Lỗi nghiệp vụ ném `BusinessException` (400/403/404/409) để Global Exception Middleware xử lý thống nhất.

### ENG-02 — Đặt tên & Khả năng Truy vết
- Đặt tên biến/DTO/trường khớp tuyệt đối thuật ngữ trong `docs/BUSINESS_SPEC_V4.3.md` (`GroupCode`, `GuestAccessToken`, `BarberNote`, `CommissionAmount`, `StockQuantity`, `BlockedUntilAt`).
- Mọi task thực thi phải truy vết được ngược về `SPEC.md` (EARS ID) và `API_ID` trong `docs/API_REGISTRY.md`.

### ENG-03 — Verification Commands (Cổng Kiểm định Bắt buộc)
- Backend (`pbs-be`, `.NET 8 LTS` + `xUnit`): `dotnet build` và `dotnet test`.
- Frontend (`pbs-fe`, React 19 + TypeScript + Vite): `npm run lint` (`ESLint`), `npx tsc --noEmit`, và `npm run build`.
- Không báo hoàn thành task khi verification command tương ứng chưa chạy và đạt `PASS`.
