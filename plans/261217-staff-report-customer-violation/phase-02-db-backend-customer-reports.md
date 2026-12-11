---
phase: 2
title: "DB + backend báo cáo khách vi phạm"
status: completed
priority: P1
dependencies: [1]
---

# Phase 2: DB + backend báo cáo khách vi phạm

## Overview
Thêm bảng `CustomerReports`, loại vi phạm `STAFF_REPORT`, và 3 endpoint: Staff/BM gửi báo cáo (`REC-08`), Admin xem (`ADM-19`) và duyệt/từ chối (`ADM-20`).

## Requirements
- Functional:
  - STAFF/BM báo cáo 1 khách (có/không gắn lịch) với `ReasonCode` + `Note` (bắt buộc, ≤ 500 ký tự). `BranchId` = chi nhánh của người báo cáo.
  - Một người chỉ có tối đa 1 báo cáo `PENDING` cho cùng khách → `409 REPORT_ALREADY_PENDING`.
  - Nếu có `BookingId`: lịch phải thuộc đúng khách và đúng chi nhánh người báo cáo.
  - Tạo báo cáo → thông báo cho mọi `ADMIN` đang hoạt động.
  - ADMIN xem danh sách theo `status` (mặc định `PENDING`), mới nhất trước, kèm tên/SĐT khách, số vi phạm 90 ngày, đang khóa đến, người báo cáo, chi nhánh, mã lịch.
  - `APPROVE`: chỉ từ `PENDING`; trong 1 transaction: ghi `Violations(STAFF_REPORT, BookingId)`, nếu `blockDays > 0` thì `BlockedUntilAt = max(BlockedUntilAt, now + blockDays)`; lưu `ReviewedByUserId/ReviewNote/ReviewedAt/ViolationId`; thông báo người báo cáo.
  - `REJECT`: chỉ từ `PENDING`; `reviewNote` bắt buộc; thông báo người báo cáo.
  - **Không tự khóa** dù vượt ngưỡng.
- Non-functional: Controller → Service → AppDbContext; không thêm module mới; ≤ 3 file/module giữ nguyên.

## Architecture
### Bảng mới (thêm vào `01_schema_v4_3.sql` + migration `14_customer_reports.sql` idempotent)
```sql
CREATE TABLE dbo.CustomerReports (
    ReportId          INT IDENTITY(1,1) NOT NULL,
    CustomerId        INT           NOT NULL,
    BookingId         INT           NULL,
    BranchId          INT           NOT NULL,
    ReportedByUserId  INT           NOT NULL,
    ReasonCode        VARCHAR(30)   NOT NULL,
    Note              NVARCHAR(500) NOT NULL,
    Status            VARCHAR(20)   NOT NULL CONSTRAINT DF_CustomerReports_Status DEFAULT ('PENDING'),
    ReviewedByUserId  INT           NULL,
    ReviewNote        NVARCHAR(300) NULL,
    ReviewedAt        DATETIME2(0)  NULL,
    ViolationId       INT           NULL,
    CreatedAt         DATETIME2(0)  NOT NULL CONSTRAINT DF_CustomerReports_CreatedAt DEFAULT (SYSDATETIME()),
    CONSTRAINT PK_CustomerReports PRIMARY KEY CLUSTERED (ReportId),
    CONSTRAINT FK_CustomerReports_Customers  FOREIGN KEY (CustomerId)       REFERENCES dbo.Customers (CustomerId),
    CONSTRAINT FK_CustomerReports_Bookings   FOREIGN KEY (BookingId)        REFERENCES dbo.Bookings (BookingId),
    CONSTRAINT FK_CustomerReports_Branches   FOREIGN KEY (BranchId)         REFERENCES dbo.Branches (BranchId),
    CONSTRAINT FK_CustomerReports_Reporter   FOREIGN KEY (ReportedByUserId) REFERENCES dbo.Users (UserId),
    CONSTRAINT FK_CustomerReports_Reviewer   FOREIGN KEY (ReviewedByUserId) REFERENCES dbo.Users (UserId),
    CONSTRAINT FK_CustomerReports_Violations FOREIGN KEY (ViolationId)      REFERENCES dbo.Violations (ViolationId),
    CONSTRAINT CK_CustomerReports_Reason CHECK (ReasonCode IN ('ABUSIVE','FAKE_INFO','SPAM_BOOKING','OTHER')),
    CONSTRAINT CK_CustomerReports_Status CHECK (Status IN ('PENDING','APPROVED','REJECTED'))
);
CREATE UNIQUE INDEX UX_CustomerReports_PendingPerReporter
    ON dbo.CustomerReports (CustomerId, ReportedByUserId) WHERE Status = 'PENDING';
CREATE INDEX IX_CustomerReports_Status_CreatedAt ON dbo.CustomerReports (Status, CreatedAt DESC);
```
- Sửa `CK_Violations_Type` thêm `'STAFF_REPORT'` (migration: DROP + ADD constraint).
- `00_drop_all.sql`: thêm `CustomerReports` trước `Violations`.

### API
| ID | Method | Path | Role | Body / Query | Kết quả |
|---|---|---|---|---|---|
| `REC-08` | POST | `/api/v1/console/customer-reports` | STAFF, BM | `{ customerId, bookingId?, reasonCode, note }` | `CustomerReportDto` |
| `ADM-19` | GET | `/api/v1/admin/customer-reports` | ADMIN | `?status=PENDING\|APPROVED\|REJECTED&branchId=` | `List<CustomerReportDto>` + `pendingCount` |
| `ADM-20` | PATCH | `/api/v1/admin/customer-reports/{reportId}` | ADMIN | `{ decision: APPROVE\|REJECT, reviewNote?, blockDays? }` | `CustomerReportDto` |

`CustomerReportDto`: reportId, customerId, customerName, customerPhone, activeViolations90d, blockedUntilAt, bookingId, bookingCode, branchId, branchName, reportedByName, reasonCode, note, status, reviewedByName, reviewNote, reviewedAt, createdAt.

Lỗi: `REPORT_ALREADY_PENDING` (409), `REPORT_NOT_PENDING` (409), `REVIEW_NOTE_REQUIRED` (400), `VALIDATION_ERROR` (lý do sai, note rỗng/quá dài, lịch không khớp khách/chi nhánh, blockDays ngoài 1–365).

## Related Code Files
- Create: `pbs-be/sql/14_customer_reports.sql`
- Modify: `pbs-be/sql/01_schema_v4_3.sql`, `00_drop_all.sql`, `README.md` (32 bảng, migration 06–14)
- Modify: `pbs-be/Pbs.Api/Data/Entities/PbsEntities.cs` — entity `CustomerReport`; `ViolationTypes.StaffReport = "STAFF_REPORT"`
- Modify: `pbs-be/Pbs.Api/Data/AppDbContext.cs` — `DbSet<CustomerReport>` + mapping
- Modify: `pbs-be/Pbs.Api/Features/Reception/{ReceptionController,ReceptionService,ReceptionDtos}.cs` — `REC-08`
- Modify: `pbs-be/Pbs.Api/Features/Admin/{AdminViolationsController,AdminViolationService}.cs` — `ADM-19/20` (DTO đặt cùng file service như hiện có)
- (Tùy) `sql/tools/gen_sample_data.py` → thêm 2–3 báo cáo mẫu (1 PENDING, 1 APPROVED, 1 REJECTED) rồi sinh lại `03`.

## Implementation Steps
1. Viết migration `14` (idempotent: `IF OBJECT_ID ... IS NULL`, đổi CHECK bằng `IF EXISTS ... DROP` rồi `ADD`), cập nhật `01` và `00`.
2. Thêm entity + DbSet + mapping (`ToTable("CustomerReports")`, `HasKey`).
3. `ReceptionService.CreateCustomerReportAsync`: kiểm role, branch, khách tồn tại, lịch khớp, trùng PENDING (kiểm trước + bắt `DbUpdateException` của unique index), insert, thêm `Notifications` cho admin, `SaveChanges`.
4. `AdminViolationService.GetCustomerReportsAsync`: lọc status/branch, join khách/người dùng/chi nhánh/lịch, tính `activeViolations90d` theo `VIOLATION_WINDOW_DAYS`.
5. `AdminViolationService.ReviewCustomerReportAsync`: transaction; APPROVE/REJECT như Requirements; thông báo người báo cáo.
6. Chạy migration `14` trên DB dev; cập nhật `docs/API_REGISTRY.md` (73 endpoint).

## Success Criteria
- [ ] Staff tạo báo cáo → Admin nhận thông báo; báo cáo trùng bị 409.
- [ ] Duyệt → có 1 `Violations` `STAFF_REPORT` gắn `ViolationId`; `blockDays` set thì khách bị chặn tự đặt online (`CUSTOMER_BLOCKED` sẵn có).
- [ ] Từ chối không có ghi chú → 400; có ghi chú → `REJECTED`, không sinh vi phạm.
- [ ] Barber/Customer gọi `REC-08` → 403; non-Admin gọi `ADM-19/20` → 403.

## Risk Assessment
- **Lạm dụng báo cáo** (staff báo cáo khách vì tư thù): giảm bằng — Admin bắt buộc xem & quyết; lưu người báo cáo; không tự khóa.
- **Duyệt 2 lần đồng thời**: kiểm `Status == PENDING` trong transaction và cập nhật có điều kiện; lần sau trả `REPORT_NOT_PENDING`.
- **Khách vãng lai (không tài khoản)**: vẫn có `CustomerId` theo SĐT → báo cáo & khóa hoạt động giống nhau.
