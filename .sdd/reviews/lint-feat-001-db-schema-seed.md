# SDD Spec Lint Report — `feat-001-db-schema-seed`

> **Target:** `.sdd/features/feat-001-db-schema-seed/SPEC.md` (`v1.0.0`, `Status: DRAFT`)
> **Linted At:** 2026-12-09T00:39:03+07:00
> **Result:** `PASS WITH WARNINGS` (0 Blocking Errors, 1 Minor EARS Coverage Warning, 2 Edge-Case Coverage Warnings)

---

## 1. Kiểm tra Cú pháp EARS, REQ & Metadata

| Hạng mục | Kết quả | Chi tiết |
| :--- | :--- | :--- |
| SemVer & Header Status | `PASS` | `Version: 1.0.0`, `Status: DRAFT`, `Spec Depth: Detailed`. |
| Tính duy nhất & liên tục `REQ-XXX` | `PASS` | `REQ-001` đến `REQ-027` duy nhất, liên tục, không trùng lặp. |
| 5 mẫu EARS chuẩn | `PASS` | 27/27 yêu cầu khớp đúng 5 mẫu (`Ubiquitous`, `Event-driven`, `State-driven`, `Unwanted`). |
| Từ ngữ mơ hồ | `PASS` | 0 cụm từ mơ hồ ("nhanh chóng", "giao diện đẹp", "xử lý linh hoạt", "nếu cần thiết"). |
| NFR đo được | `PASS` | 6/6 NFR có ngưỡng số/boolean kiểm chứng được (`28`, `24`, `11`, `UTC+7`, `0` lỗi, `0` secret). |
| Unwanted Behavior Coverage | `WARNING` | 10/11 happy path (`WHEN`) có `IF ... THEN ...` đi kèm; `REQ-025` (`WHEN 02_seed_v4_2.sql is executed`) chưa có câu `IF ... THEN ...` riêng cho trường hợp chạy seed khi chưa có schema hoặc lỗi giữa chừng. |

---

## 2. Danh sách Warning & Đề xuất Chuẩn hóa

### W-01 (Minor — EARS Unwanted Coverage, `SPEC.md` dòng 83)
- **Vấn đề:** `REQ-025` (`WHEN 02_seed_v4_2.sql is executed...`) chưa có câu Unwanted EARS (`IF ... THEN ...`) tương ứng khi chạy seed trên DB chưa khởi tạo schema hoặc gặp lỗi giữa chừng.
- **Đề xuất EARS bổ sung (`REQ-028`):**
  > `IF 02_seed_v4_2.sql is executed before 01_schema_v4_2.sql has created the required tables or encounters a runtime constraint error, THEN SQL Server SHALL abort the batch with SET XACT_ABORT ON and roll back the transaction so no partial seed state is persisted.`

### W-02 (Advisory — Edge-case Coverage trên `CHECK` phụ, `SPEC.md` dòng 52–67)
- **Vấn đề:** `REQ-005`, `REQ-009`, `REQ-011` đã phủ các lỗi trọng yếu nhất (`BranchId IS NULL`, `DurationMinutes % 20 <> 0`, `BarberId IS NULL`), nhưng các nhánh phụ đã nêu trong Data Model §5.1 (`Users.Role` ngoài enum, `Services.Price < 0`, `Bookings.EndAt <= StartAt`) chưa được nhắc tường minh trong câu Unwanted EARS.
- **Đề xuất:** Có thể giữ nguyên (đã có trong §5.1 và §6) hoặc gộp thêm vào `REQ-005`/`REQ-009`/`REQ-011` trước khi lock Spec.

### W-03 (Advisory — `Shifts` & `LeaveRequests` Date/Time CHECK, `SPEC.md` dòng 142–147)
- **Vấn đề:** Ràng buộc `Shifts (EndTime > StartTime)` và `LeaveRequests (EndDate >= StartDate)` đã có ở §5.1 Data Model nhưng chưa có `REQ-XXX` riêng.
- **Đề xuất:** Rủi ro thấp; đã có trong Data Model nên vẫn được triển khai ở `01_schema_v4_2.sql` và kiểm định trong `PLAN.md`.

---

## 3. Residual Risk

- `0` lỗi cú pháp hoặc lỗi chặn (`Error`). Nếu chấp nhận bổ sung `REQ-028` (`SET XACT_ABORT ON` + transaction rollback cho `02_seed_v4_2.sql`), độ phủ Unwanted EARS đạt `100%` (11/11 happy path).

---

## AI Agent Recommendation
- Status: PENDING HUMAN REVIEW
- Scope: `.sdd/reviews/lint-feat-001-db-schema-seed.md` (Kết quả `/sdd-lint` cho `SPEC.md` `v1.0.0`)
- Recommendation: Bổ sung `REQ-028` (W-01 — `SET XACT_ABORT ON` + rollback khi `02_seed_v4_2.sql` gặp lỗi/thiếu schema) vào `SPEC.md`, sau đó Human Director phê duyệt và khóa `SPEC.md` (`APPROVED & LOCKED`) để sang `/sdd-plan --feature=feat-001-db-schema-seed`.
- Evidence: Kiểm định toàn văn `.sdd/features/feat-001-db-schema-seed/SPEC.md` (`REQ-001`..`REQ-027`, `NFR-001`..`NFR-006`, §5 Data Model, §6 Error Handling, §7 BDD).
- Risks and assumptions: Nếu bỏ qua W-01 và không bọc transaction trong `02_seed_v4_2.sql`, lỗi giữa chừng khi seed có thể để lại dữ liệu nửa vời; thêm `REQ-028` loại bỏ rủi ro này với chi phí rất thấp.
- Alternatives considered: (1) Khóa `SPEC.md` ngay không thêm `REQ-028` — chấp nhận được nhưng không đạt 100% tỷ lệ cặp `WHEN`/`IF` của `/sdd-lint`. (2) Thêm `REQ-XXX` riêng cho mọi cột `CHECK` nhỏ ở W-02/W-03 — loại bỏ vì làm Spec dài không cần thiết khi §5.1 đã định nghĩa rõ.
- Required human decision: Human Director quyết định có bổ sung `REQ-028` (W-01) vào `SPEC.md` hay không, và xác nhận khóa `SPEC.md` (`APPROVED & LOCKED`) bằng `/sdd-review`.

## Human Final Review
- Status: APPROVED
- Decision: Chấp thuận bổ sung REQ-028 (W-01) vào SPEC.md và chấp nhận disposition Advisory W-02/W-03; phê duyệt khóa SPEC.md v1.0.0.
- Reviewer: Nam, Human Director
- Reviewed at: 2026-12-09T00:39:48+07:00
- Follow-up: Khóa SPEC.md (APPROVED & LOCKED) và chạy /sdd-plan --feature=feat-001-db-schema-seed.
