# Hướng dẫn SDD + ADD — Phantom Barber (PBS)

Tài liệu này tóm tắt quy trình Spec-Driven Development (SDD) và Agent-Driven Development (ADD) áp dụng cho dự án `C:\Nam\PBS`.

## 1. Luồng làm việc 6 pha

| Pha | Lệnh | Đầu ra | Gate |
| :--- | :--- | :--- | :--- |
| Bootstrap | `/sdd-init` | `CONSTITUTION.md`, `CLAUDE.md`, `.sdd/architecture-profile.md`, `.sdd/reviews/init.md` | Human approve qua `/sdd-review` |
| Pha 0 — Context | `/sdd-context --feature=feat-001-<slug>` | `.sdd/features/feat-001-<slug>/CONTEXT.md` | Có thể chạy khi profile chưa lock |
| Pha 1 — Spec | `/sdd-spec --feature=feat-001-<slug>` | `.sdd/features/feat-001-<slug>/SPEC.md` | `/sdd-lint` + Human approve (`APPROVED & LOCKED`) |
| Pha 2 — Plan | `/sdd-plan --feature=feat-001-<slug>` | `.sdd/features/feat-001-<slug>/PLAN.md` | Yêu cầu `architecture-profile.md` đã `APPROVED` |
| Pha 3 — Tasks | `/sdd-tasks --feature=feat-001-<slug>` | `.sdd/features/feat-001-<slug>/TASKS.md` | Verification command tường minh + Human approve |
| Pha 4–5 — Execute | `/add-execute --feature=feat-001-<slug>` | Code + Test + Build `PASS` | Tuân thủ `docs/API_REGISTRY.md` & `CONSTITUTION.md` |

## 2. Nguyên tắc Human Final Review

- Mọi artifact đều có hai block chuẩn theo `.claude/skills/_shared/ai-review-protocol.md`: `## AI Agent Recommendation` và `## Human Final Review`.
- Agent chỉ sinh `Status: PENDING HUMAN REVIEW`, tuyệt đối không tự duyệt.
- Human Director ghi quyết định bằng `/sdd-review` (hoặc `/sdd-rfc --approve=<rfc-number>` nếu sửa `CONSTITUTION.md`).
- Nếu artifact thay đổi sau khi đã `APPROVED`, review cũ mất hiệu lực và quay về `PENDING`.

## 3. Đồng bộ với 4 tài liệu gốc Phantom Barber

Mọi `SPEC.md` và `PLAN.md` phải tham chiếu trực tiếp:
- `docs/BUSINESS_SPEC_V4.2.md` (luật nghiệp vụ, 28 bảng, 24 policy keys)
- `docs/API_REGISTRY.md` (`API_ID` bắt buộc)
- `docs/FRONTEND_STANDARDS.md` (3-file flat page, CSS Modules, không animation)
- `docs/IMPLEMENTATION_PLAN.md` (phạm vi Phase 0–8)
