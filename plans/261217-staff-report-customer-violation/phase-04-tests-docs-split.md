---
phase: 4
title: "Test, tài liệu, Excel phân công"
status: completed
priority: P2
dependencies: [2, 3]
---

# Phase 4: Test, tài liệu, Excel phân công

## Overview
Khóa hành vi bằng test, đồng bộ đặc tả theo nguyên tắc "mã là chuẩn", cập nhật file phân công 5 người.

## Requirements
- Functional: test bao phủ các nhánh chính của `REC-08`, `ADM-19`, `ADM-20`.
- Non-functional: test chạy được trên InMemory như bộ test hiện tại; có 1 bước kiểm tay trên SQL Server (vì CHECK constraint không chạy ở InMemory — chính là lý do lỗi Phase 1 lọt).

## Related Code Files
- Create: `pbs-be/Pbs.Tests/Phase8CustomerReportTests.cs`
- Modify: `docs/BUSINESS_SPEC_V4.3.md` (mục vi phạm §3.2, bảng dữ liệu 32 bảng, §12.1 dòng 16), `docs/API_REGISTRY.md` (REC-08, ADM-19, ADM-20; 73 endpoint), `docs/HUONG_DAN_ON_TAP_CODE.md`
- Modify: `CLAUDE.md` §1 (31 → 32 bảng, 70 → 73 endpoint)
- Modify: `docs/team-roadmap/PBS_Team_Work_Split_5_Members_NEW.xlsx` (qua script sinh lại): REC-08 + nút báo cáo → M4; ADM-19/20 + tab duyệt → M5; thêm bước vào kịch bản tuyến tính (Hồi 4: staff báo cáo; Hồi 5: admin duyệt); Handoff M4 → M5

## Implementation Steps
1. Test:
   - Staff tạo báo cáo → PENDING + 1 thông báo / admin.
   - Báo cáo trùng PENDING → `REPORT_ALREADY_PENDING`.
   - BookingId của khách khác hoặc chi nhánh khác → `VALIDATION_ERROR`.
   - Barber gọi → 403.
   - APPROVE không khóa → 1 vi phạm `STAFF_REPORT`, `BlockedUntilAt` không đổi.
   - APPROVE + blockDays → `BlockedUntilAt` ≈ now + N; sau đó `BOOK-02` của khách → `CUSTOMER_BLOCKED`.
   - REJECT thiếu ghi chú → `REVIEW_NOTE_REQUIRED`; có ghi chú → REJECTED, 0 vi phạm.
   - Duyệt lại báo cáo đã xử lý → `REPORT_NOT_PENDING`.
2. Kiểm tay trên DB `.\P1MAN`: No-Show, tạo báo cáo, duyệt có khóa → không lỗi CHECK.
3. Cập nhật tài liệu + Excel.

## Success Criteria
- [ ] `dotnet test` xanh, test mới ≥ 8 trường hợp.
- [ ] Kiểm tay SQL Server đạt.
- [ ] Không còn tài liệu ghi 31 bảng / 70 endpoint.

## Risk Assessment
- InMemory không kiểm CHECK/unique filtered index → bước kiểm tay bắt buộc; cân nhắc sau này thêm test SQL Server giống `Phase5SqlConcurrencyTests` (đang Skip khi không có DB).
