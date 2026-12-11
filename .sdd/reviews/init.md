# SDD + ADD Bootstrap Review — Phantom Barber (PBS)

> **Review Target:** Khởi tạo khung SDD + ADD (`/sdd-init`) cho `C:\Nam\PBS`
> **Generated At:** 2026-12-09
> **Protocol:** `.claude/skills/_shared/ai-review-protocol.md`

---

## 1. Detected Stack & Repository Evidence

- **Tài liệu nguồn hiện có (giữ nguyên 100%):**
  - `AGENTS.md`, `pbs-be/AGENTS.md`, `pbs-fe/AGENTS.md`
  - `docs/BUSINESS_SPEC_V4.2.md`, `docs/API_REGISTRY.md`, `docs/FRONTEND_STANDARDS.md`, `docs/IMPLEMENTATION_PLAN.md`
- **Tech stack ghi nhận từ tài liệu dự án (chưa có manifest thực thi):**
  - **Backend (`pbs-be`):** ASP.NET Core Web API (`.NET 8` hoặc `.NET 10` — chưa chốt), Entity Framework Core, Microsoft SQL Server (28 bảng, AWS RDS `UTC+7`), SignalR (`/hubs/reception`), Modular Monolith 1 project (`Pbs.Api`, Feature Slice).
  - **Frontend (`pbs-fe`):** React 19 + TypeScript + Vite, CSS Modules thuần, TanStack Query, Axios (`withCredentials: true`), `@microsoft/signalr`, `@mediapipe/tasks-vision` (offline `/styles`).
  - **Hạ tầng:** AWS EC2 (Ubuntu + Nginx + systemd) + AWS RDS MSSQL + Cloudflare DNS/WAF/Turnstile.
- **Tình trạng mã nguồn hiện tại:** Chưa có `.csproj`, `package.json`, script SQL, hoặc `.git` repository.

## 2. Governance Assumptions (Giả định Quản trị Đã Áp dụng)

1. **Bảo toàn tuyệt đối quy chuẩn Phantom Barber:** Không ghi đè Mục 1–5 của `AGENTS.md`; chỉ bổ sung Mục 6 (8 sections SDD/ADD governance) vào cuối `AGENTS.md`.
2. **Tuân thủ layout thực tế:** Không tạo `src/{domain,usecase,interface,infra,shared}/` và `tests/` ở thư mục gốc vì dự án sử dụng layout `pbs-be/` + `pbs-fe/` và cấm tách nhiều project Clean Architecture.
3. **Giữ `ENG-03` ở trạng thái chưa khóa:** Chưa điền cứng verification command vào `CONSTITUTION.md` khi chưa có `.csproj` / `package.json` và Human chưa chốt test runner / linter.
4. **Cài đặt giao thức cục bộ:** Sao chép `_shared/ai-review-protocol.md` và `_shared/architecture-profile-protocol.md` vào `.claude/skills/_shared/` để đường dẫn nội bộ trong repo luôn hợp lệ (các slash command SDD/ADD đã sẵn có trong plugin `sddadd`).

## 3. Missing Setup (Trạng thái Sau Khi Chốt Binding)

- [x] **Git repository:** Không sử dụng (`Local-only` theo yêu cầu Human Director; bỏ qua `/git-commit` và `/git-pr`).
- [x] **Chốt phiên bản .NET SDK:** `.NET 8 LTS` (`8.0.100`, `net8.0`).
- [x] **Chốt Verification Commands (`ENG-03`):** BE dùng `DataAnnotations` + manual validation + `xUnit` (`dotnet build`, `dotnet test`); FE dùng `ESLint` + `npx tsc --noEmit` + `npm run build`.
- [ ] **Khởi tạo mã nguồn Phase 0 & Phase 1:** Sẽ thực hiện trong các feature đầu tiên sau khi `Human Final Review` được ghi nhận `APPROVED`.

## 4. Migration & Alignment Risks

- **Xung đột mẫu Clean Architecture vs Feature Slice:** Một số skill SDD/ADD mặc định nhắc tới 4 lớp `domain/usecase/interface/infra`. Rủi ro đã được giảm thiểu bằng cách ghi tường minh quy tắc 1-project Feature Slice trong `CONSTITUTION.md` (`ARC-01`), `CLAUDE.md`, `AGENTS.md` và `.sdd/architecture-profile.md`; tuy nhiên cần Human phê duyệt profile để khóa cứng ràng buộc này cho mọi pha sau.
- **Lệch `CONSTITUTION.md` về sau:** Sau khi Human chốt `ENG-03` verification commands, mọi sửa đổi đối với `CONSTITUTION.md` sau khi đã khóa cần đi qua `/sdd-rfc`.

## 5. Danh sách Artifact Đã Khởi tạo

- Governance: `CONSTITUTION.md`, `CLAUDE.md`, `AGENTS.md` (bổ sung Mục 6), `.agentignore`, `.gitignore`
- SDD Workspace: `.sdd/README.md`, `.sdd/architecture-profile.md`, `.sdd/shared_context.md`, `.sdd/mcp-config.yaml`, `.sdd/constraints/{global,business,safety}.md`, `.sdd/reviews/init.md`
- Protocols & Guides: `.claude/skills/_shared/{ai-review-protocol,architecture-profile-protocol}.md`, `docs/{sdd-add-guide,architecture-profile-guide,multi-agent-orchestration-guide}.md`
- Thư mục sẵn sàng: `.sdd/features/`, `.sdd/reviews/`, `.sdd/rfcs/`, `scripts/`

---

## AI Agent Recommendation
- Status: PENDING HUMAN REVIEW
- Scope: Bootstrap khung SDD + ADD (`/sdd-init`) cho Phantom Barber (PBS)
- Recommendation: Human Director rà soát và phê duyệt phạm vi bootstrap tại `.sdd/reviews/init.md` và chốt các `CONFIGURATION GAP` trong `.sdd/architecture-profile.md` (`.NET 8` vs `.NET 10`, test runner, exact verification commands) trước khi chạy `/sdd-plan` hoặc `/sdd-tasks`. Có thể chạy trước `/sdd-context --feature=feat-001-<feature-name>` và `/sdd-spec` nếu muốn bắt đầu đặc tả Phase 0/Phase 1 ngay.
- Evidence: Toàn bộ file đã tạo và kiểm tra cấu trúc thực tế của `C:\Nam\PBS` (`AGENTS.md`, `pbs-be/AGENTS.md`, `pbs-fe/AGENTS.md`, `docs/BUSINESS_SPEC_V4.2.md`, `docs/API_REGISTRY.md`, `docs/FRONTEND_STANDARDS.md`, `docs/IMPLEMENTATION_PLAN.md`; chưa có `.git`, `.csproj`, `package.json`).
- Risks and assumptions: Giữ nguyên kiến trúc Modular Monolith 1-project Feature Slice (BE) và 3-file flat CSS Modules (FE) thay cho cấu trúc `src/{domain,usecase,interface,infra,shared}` mặc định; `ENG-03` verification commands để `PENDING HUMAN REVIEW` đến khi chốt binding.
- Alternatives considered: (1) Ghi đè `AGENTS.md` bằng template 8 mục chuẩn và tạo `src/{domain,usecase,...}` — loại bỏ vì sẽ phá hủy quy chuẩn Phantom Barber đang có hiệu lực. (2) Tự ý chọn `.NET 8` + `xUnit` + `Vitest` — loại bỏ vì vi phạm nguyên tắc không tự suy đoán binding trong Architecture Profile Protocol.
- Required human decision: Human Director phê duyệt phạm vi bootstrap trong `.sdd/reviews/init.md` và xác nhận technology bindings + verification commands trong `.sdd/architecture-profile.md` bằng `/sdd-review`.

## Human Final Review
- Status: APPROVED
- Decision: Phê duyệt phạm vi bootstrap SDD + ADD cho Phantom Barber (PBS), chế độ Local-only (không dùng Git), giữ nguyên quy chuẩn AGENTS.md và layout pbs-be/ + pbs-fe/.
- Reviewer: Nam, Human Director
- Reviewed at: 2026-12-09T00:33:13+07:00
- Follow-up: Triển khai feature đầu tiên feat-001-db-schema-seed theo quy trình SDD.
