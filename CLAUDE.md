# CLAUDE.md — Ngữ cảnh Dự án Phantom Barber (PBS)

## 1. TL;DR (30 giây)

- **Dự án:** Phantom Barber (PBS; tên cũ trong tài liệu: Phantom Barber) — Hệ thống đặt lịch cắt tóc, điều phối quầy lễ tân realtime, thanh toán (Cash/PayOS), bán lẻ POS, quản lý kho, lịch ca/nghỉ phép, blog và báo cáo chuỗi chi nhánh.
- **Giao thức chính:** REST API (`/api/v1/*`, **73 endpoints** khóa cứng trong `docs/API_REGISTRY.md` v2.4) + SignalR WebSocket Hub (`/hubs/reception`, 1 hub) + HttpOnly Signed Cookie cho `Guest`.
- **Stack thực tế (mã đã chạy; `.sdd/architecture-profile.md` có thể chưa cập nhật):**
  - Backend (`pbs-be`): ASP.NET Core Web API (**.NET 8**) + EF Core + Microsoft SQL Server (dev: instance local `.\P1MAN`, DB `PhantomBarberDb`; prod dự kiến AWS RDS, `UTC+7`). **32 bảng**; schema `pbs-be/sql/01_schema_v4_3.sql` (đã gộp sẵn điểm danh, `ManagerAttendances`, nguồn lịch `PHONE`). Dựng DB: `pbs-be/sql/run_init.ps1` (`00_drop_all` → `01_schema` → `02_seed_reference` → `03_seed_sample_data` ~10.000 trường do `sql/tools/gen_sample_data.py` sinh; mật khẩu mẫu `Admin@123`). Các file `06`–`14` chỉ để nâng cấp DB cũ.
  - Frontend (`pbs-fe`): React 19 + TypeScript + Vite + CSS Modules thuần + TanStack Query + Axios + `@microsoft/signalr` + `@mediapipe/tasks-vision` (offline `/styles`).
  - Hạ tầng: 1 AWS EC2 (Ubuntu + Nginx + systemd) + 1 AWS RDS MSSQL + Cloudflare DNS/WAF/Turnstile.

## 2. Architecture

> Nguồn sự thật về technology binding nằm tại `.sdd/architecture-profile.md` (hiện `PENDING HUMAN REVIEW`). Mọi SDD/ADD skill phải đọc profile thay vì suy đoán từ văn bản.

- **Kiến trúc Backend (`pbs-be/Pbs.Api`):** Modular Monolith 1 project duy nhất theo Feature Slice. Không tách nhiều project Clean Architecture, không dùng `MediatR`, `AutoMapper`, hay Generic Repository.
  - `Common/` — `ApiResponse`, `BusinessException`, `CurrentUser`, `PolicyService`, `GuestCookieHelper`.
  - `Data/` — `AppDbContext` + Entity khớp với `pbs-be/sql/01_schema_v4_3.sql` và các migration sau đó.
  - `Hubs/` — `ReceptionHub.cs`.
  - `Jobs/` — `MinuteCronWorker.cs` (chạy mỗi 60s).
  - `Features/<Module>/` — Tối đa 3 file phẳng mỗi module (`Controller`, `Service`, `Dtos`).
- **Kiến trúc Frontend (`pbs-fe/src`):**
  - `api/` — Tầng duy nhất gọi HTTP (`client.ts` + `<module>.api.ts` gắn `// API_ID`).
  - `layouts/` — `PublicLayout`, `AccountLayout`, `ConsoleLayout`.
  - `features/` — Mỗi màn hình tối đa 3 file phẳng (`<Page>.tsx`, `use<Page>.ts`, `<Page>.module.css`).
- **Quy tắc chiều phụ thuộc:**
  - Backend: `Controller` -> `<Module>Service` -> `AppDbContext` / `Common`. Cấm `Controller` gọi `AppDbContext` trực tiếp.
  - Frontend: `<Page>.tsx` -> `use<Page>.ts` -> `src/api/*.api.ts` -> `client.ts`. Cấm gọi `fetch`/`axios` trực tiếp trong component.

## 3. Lesson Learned

- `[2026-12]` Khởi tạo khung SDD + ADD trên dự án đã có bộ đặc tả hoàn chỉnh (`docs/BUSINESS_SPEC_V4.2.md`, `docs/API_REGISTRY.md`, `docs/FRONTEND_STANDARDS.md`, `docs/IMPLEMENTATION_PLAN.md`) nhưng chưa có mã nguồn hoặc manifest (`.csproj`, `package.json`). Cần Human Director chốt `.sdd/architecture-profile.md` (phiên bản .NET, test runner, lint/build command) trước khi chạy `/sdd-plan` và `/sdd-tasks`.
- `[2026-12]` Quy chuẩn dự án `AGENTS.md` cấm tách Backend thành nhiều project Clean Architecture; SDD/ADD phải tuân thủ layout Feature Slice (`pbs-be/Pbs.Api/Features/*`) và không tạo thư mục `src/{domain,usecase,interface,infra,shared}` ngoài layout thực tế.

- `[2026-12]` **Mã nguồn là chuẩn, không phải tài liệu.** Chủ dự án đã chủ động đổi mã khác với đặc tả; `docs/BUSINESS_SPEC_V4.3.md` và `docs/API_REGISTRY.md` đã được đồng bộ lại theo mã ngày 2026-12-15 (xem §12.1 của spec). Khi khác nhau, tin mã nguồn và hỏi người dùng.
- `[2026-12]` Dự án **chưa dùng git** (chủ dự án chưa muốn triển khai). Backup tài liệu trước khi sửa hàng loạt.
- `[2026-12]` Phân quyền: **BM chỉ xem khu quầy**, **Admin chỉ xem điểm danh** và không có Danh sách lịch/Giao dịch trên menu. Mọi vai trò console có mục **Thông báo** riêng trên đầu menu kèm ô vàng đếm số chưa đọc (2026-12-17). Backend một số endpoint vẫn rộng hơn UI (vd `REC-07` cho BM lưu bàn giao) — đó là chênh lệch đã biết, chưa siết.
- `[2026-12]` Lỗi `Không thể kết nối máy chủ` ở frontend là thông báo dự phòng khi API trả lỗi **không có thân JSON** (vd 404 do backend chạy bản cũ chưa nạp route mới) — kiểm tra backend đã khởi động lại chưa trước khi nghi mạng.

## 4. Current Sprint Focus

- **Trạng thái hiện tại:** Mã backend + frontend đã chạy được; đang hoàn thiện nghiệp vụ vận hành (điểm danh, đặt lịch qua tổng đài, menu theo vai trò) và chuẩn bị phân công nhóm theo workflow (`docs/team-roadmap/PBS_Team_Work_Split_5_Members.xlsx`).
- **Việc còn mở:** gắn widget Cloudflare Turnstile thật ở frontend + `Turnstile:SecretKey` (hiện để trống, chỉ qua ở Development); siết quyền backend cho khớp UI; 16 cảnh báo ESLint `exhaustive-deps`; frontend chưa có test.
