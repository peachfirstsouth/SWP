# Hướng dẫn Multi-Agent Orchestration — Phantom Barber (PBS)

Tài liệu này định nghĩa cách phối hợp nhiều Agent an toàn trong khung SDD + ADD cho `C:\Nam\PBS`.

## 1. Phân tách vai trò và ownership

- **Spec / Context Agent:** Đọc `docs/BUSINESS_SPEC_V4.2.md` và `docs/API_REGISTRY.md`, viết `CONTEXT.md` và `SPEC.md` (không sửa code).
- **Backend Agent (`pbs-be`):** Chỉ sửa `pbs-be/sql/` và `pbs-be/Pbs.Api/Features/<Module>/` đúng `API_ID` trong `TASKS.md`.
- **Frontend Agent (`pbs-fe`):** Chỉ sửa `pbs-fe/src/api/<module>.api.ts` và `pbs-fe/src/features/<Module>/` đúng 3 file phẳng.
- **Audit / Review Agent:** Chạy `/sdd-audit`, `/sdd-lint`, `/sdd-trace`, `/api-security-auditor`, `/sql-performance-tuner` (chỉ đọc và xuất báo cáo `PENDING HUMAN REVIEW`).

## 2. Luật chống xung đột

1. Không để 2 Agent cùng ghi vào 1 file đồng thời; phân chia ownership theo `TASKS.md`.
2. Mọi thay đổi hợp đồng API hoặc schema đều phải dừng và xin Human duyệt cập nhật `docs/API_REGISTRY.md` / `docs/BUSINESS_SPEC_V4.2.md` trước.
3. Khi kết thúc phiên dở dang, chạy `/sdd-handoff` để lưu trạng thái; phiên mới khôi phục bằng `/sdd-resume`.
4. Mọi kết quả cuối cùng trước khi chuyển pha hoặc merge đều đi qua Human Director (`/sdd-review`).
