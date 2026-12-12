# SQL Phantom Barber

| File | Việc |
|---|---|
| `00_drop_all.sql` | Xóa sạch mọi bảng + khóa ngoại (chỉ DEV, mất dữ liệu) |
| `01_schema_v4_3.sql` | Schema đầy đủ 32 bảng (đã gộp migration 06–12, 14) |
| `02_seed_reference_v4_3.sql` | 21 chính sách, 8 lý do hủy, 2 ca, 6 danh mục — idempotent, dùng được cho Production |
| `03_seed_sample_data.sql` | Dữ liệu mẫu DEV quy mô lớn (~100.000 giao dịch, 3.000 khách). **Sinh tự động, không sửa tay** |
| `run_init.ps1` | Chạy lần lượt các file trên bằng `sqlcmd` |
| `tools/gen_sample_data.py` | Bộ sinh `03_seed_sample_data.sql` (chỉ cần Python, không cần thư viện ngoài) |
| `06`–`14_*.sql` | Migration nâng cấp DB **cũ** (idempotent). DB dựng mới từ `01` không cần chạy |
| `_backup_before_v5/` | Bản sao các file seed cũ trước khi viết lại |

## Dựng lại DB
```powershell
cd pbs-be\sql
.\run_init.ps1 -Reset                       # xóa sạch PhantomBarberDb trên .\P1MAN rồi dựng lại + dữ liệu mẫu
.\run_init.ps1 -Database PhantomBarberDb_Test -Reset -NoSample   # chỉ schema + tham chiếu
```
Sau khi nạp: **khởi động lại backend** (cache chính sách) và đăng nhập lại.

## Dữ liệu mẫu (mật khẩu mọi tài khoản: `Admin@123`)
| Vai trò | SĐT đăng nhập |
|---|---|
| Admin (1) | `0900000001` |
| Branch Manager (2) | `0900000011` (Quận 1), `0900000012` (Thảo Điền) |
| Staff (4 — 2/chi nhánh) | `0900000021` … `0900000024` |
| Barber (10 — 5/chi nhánh) | `0900000101` … `0900000110` — `101`, `106` là MASTER |
| Khách có tài khoản (2.000) | `0900100001` … `0900102000` (`CustomerId` 7, 15, 23 đang bị khóa online) |

Quy mô: **2 chi nhánh** · **1 Admin** · **2 BM** · **4 Staff** · **10 Barber** · **3.000 khách** (2.000 có tài khoản + 1.000 vãng lai) · **10 dịch vụ** · **18 sản phẩm** · **~100.000 giao dịch `Payments`** (~70.000 dịch vụ + ~30.000 POS/Lounge) · lịch hẹn khớp logic ngày (quá khứ chỉ `COMPLETED`/`CANCELLED`/`NO_SHOW`, không có khách ngồi ghế trước hôm nay; hôm nay 2026-12-17 14:30 đủ 7 trạng thái; tương lai chỉ `CONFIRMED`/`PENDING_CONFIRMATION`).

Làm mới theo ngày/quy mô khác:
```powershell
python tools\gen_sample_data.py --today 2026-12-17 --now 14:30 --target-payments 100000 --customers 3000
```
