# Hướng dẫn Architecture Profile — Phantom Barber (PBS)

`.sdd/architecture-profile.md` là nguồn sự thật duy nhất về technology binding và verification command cho toàn bộ skill SDD/ADD (xem giao thức đầy đủ tại `.claude/skills/_shared/architecture-profile-protocol.md`).

## 1. Thứ tự phân giải binding

1. `.sdd/architecture-profile.md` có `Human Final Review.Status: APPROVED`.
2. Repository evidence rõ ràng (`.csproj`, `package.json`, SQL schema, config).
3. Tham số explicit người dùng truyền vào command.
4. Core-only baseline (chỉ áp dụng khi không có evidence/docs).

## 2. Quy tắc chặn (Blocking Rules)

- `/sdd-context` và `/sdd-spec` được phép chạy khi còn `CONFIGURATION GAP` (giữ đặc tả trung lập với framework/ORM).
- `/sdd-plan`, `/sdd-tasks`, `/add-execute` và `/sdd-layer-edit` bắt buộc dừng nếu feature cần binding chưa được duyệt (ví dụ phiên bản .NET SDK, test runner, hoặc exact build/test command).
- Khi manifest nền tảng thay đổi (ví dụ nâng cấp .NET SDK hoặc đổi test runner), profile đã approve sẽ mất hiệu lực và phải refresh recommendation `PENDING HUMAN REVIEW`.

## 3. Cập nhật Profile

1. Agent cập nhật bảng binding và refresh block `AI Agent Recommendation` với `Status: PENDING HUMAN REVIEW`.
2. Human Director rà soát các mục `CONFIGURATION GAP` và xác nhận bằng `/sdd-review`.
