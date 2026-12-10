# Hướng dẫn Cài đặt CI/CD & Rollback trên Windows EC2 (Hallo Barber / PBS)

Tài liệu này hướng dẫn cài đặt **GitHub Actions Self-Hosted Runner** trên máy chủ Windows EC2 và vận hành quy trình deploy tự động bằng [deploy.ps1](./deploy.ps1) và [.github/workflows/deploy.yml](../../.github/workflows/deploy.yml).

---

## 1. Điều kiện tiên quyết trên Windows EC2

Cài đặt trước trên máy chủ Windows EC2 (múi giờ `SE Asia Standard Time / UTC+7`):

1. **.NET 8 SDK** (`dotnet --version` trả `8.0.x`).
2. **Node.js 20 LTS** (`node -v` trả `v20.x`, đi kèm `npm`).
3. **Git for Windows**.
4. **Windows Service** (hoặc IIS AppPool) quản lý tiến trình API (mặc định tên `PbsApi`), chạy `Pbs.Api.exe` tại thư mục deploy Backend.
5. Tạo sẵn thư mục deploy (mặc định):
   - Backend: `C:\inetpub\pbs-be`
   - Frontend: `C:\inetpub\pbs-fe`

---

## 2. Cài đặt GitHub Self-Hosted Runner dạng Windows Service

Không cần đăng nhập tài khoản GitHub trên trình duyệt của EC2 — chỉ dùng registration token tạm thời.

1. Trên GitHub Repository: mở **Settings -> Actions -> Runners -> New self-hosted runner -> Windows (x64)**.
2. Mở **PowerShell (Run as Administrator)** trên Windows EC2 và chạy các lệnh tải runner do GitHub hiển thị:

```powershell
mkdir C:\actions-runner
cd C:\actions-runner
# Chạy lệnh Invoke-WebRequest tải actions-runner-win-x64-*.zip từ trang GitHub vừa mở
# Giải nén bằng Expand-Archive
```

3. Cấu hình runner chạy dạng Windows Service:

```powershell
.\config.cmd --url https://github.com/<OWNER>/<REPO> --token <REGISTRATION_TOKEN>
```

Khi được hỏi trong quá trình `config.cmd`:
- **Runner group:** nhấn `Enter` để chọn `Default`.
- **Runner name:** nhập tên nhận diện (ví dụ `pbs-windows-ec2`).
- **Additional labels:** nhấn `Enter` (mặc định có `self-hosted, Windows, X64`).
- **Work folder:** nhấn `Enter` (`_work`).
- **Run runner as service? (Y/N):** chọn `Y`.
- **User account for the service:** dùng tài khoản có quyền `Stop-Service` / `Start-Service` cho service `PbsApi` và quyền ghi vào `C:\inetpub\pbs-be`, `C:\inetpub\pbs-fe`.

4. Xác nhận service `actions.runner.*` đang ở trạng thái **Running** trong `services.msc` và hiển thị **Idle (xanh)** trên GitHub (**Settings -> Actions -> Runners**).

---

## 3. Khai báo GitHub Repository Variables

Vào **Settings -> Secrets and variables -> Actions -> Variables** và khai báo các biến sau (workflow [.github/workflows/deploy.yml](../../.github/workflows/deploy.yml) sẽ đọc tự động):

| Variable Name | Giá trị mặc định | Mô tả |
|---|---|---|
| `EC2_BE_DIR` | `C:\inetpub\pbs-be` | Thư mục chứa bản publish ASP.NET Core API trên EC2 |
| `EC2_FE_DIR` | `C:\inetpub\pbs-fe` | Thư mục chứa bản build tĩnh `pbs-fe/dist` trên EC2 |
| `EC2_SERVICE_NAME` | `PbsApi` | Tên Windows Service (hoặc IIS AppPool) của Backend |
| `EC2_HEALTH_URL` | `http://127.0.0.1:5000/api/v1/public/branches` | URL kiểm tra HTTP `200` sau khi khởi động lại service |

> **Zero Secret Policy:** Không lưu mật khẩu, JWT secret, Connection String production hay API key trong Repository Variables hoặc trong mã nguồn Git.

---

## 4. Đặt file `appsettings.Production.json` trực tiếp trên EC2

Tạo file `C:\inetpub\pbs-be\appsettings.Production.json` **trực tiếp trên EC2** (file này đã bị chặn trong `.gitignore`, tuyệt đối không commit lên Git):

```json
{
  "ConnectionStrings": {
    "Default": "Server=<RDS_ENDPOINT>,1433;Database=HalloBarberDb;User Id=<DB_USER>;Password=<DB_PASSWORD>;Encrypt=True;TrustServerCertificate=False;"
  },
  "Jwt": {
    "SecretKey": "<PRODUCTION_JWT_SECRET_MIN_32_CHARS>",
    "Issuer": "PhantomBarberShop",
    "Audience": "PhantomBarberShop.Clients",
    "AccessTokenMinutes": 30,
    "RefreshTokenDays": 7
  },
  "Turnstile": {
    "SecretKey": "<TURNSTILE_SECRET_KEY>"
  },
  "Uploads": {
    "RootPath": "C:\\inetpub\\pbs-be\\uploads"
  },
  "DataProtection": {
    "KeyDirectory": "C:\\inetpub\\pbs-be\\dp-keys"
  }
}
```

Khi `deploy/windows/deploy.ps1` chạy, `robocopy` dùng `/XD uploads /XF appsettings.Production.json` nên file cấu hình production và toàn bộ ảnh đã upload luôn được giữ nguyên.

---

## 5. Quy trình Deploy & Rollback nhanh

### Deploy tự động / thủ công
- **Tự động:** Mọi push hoặc PR merge vào nhánh `main` sẽ tự kích hoạt workflow `Deploy to Windows EC2` (`.github/workflows/deploy.yml`) theo hàng đợi tuần tự (`concurrency: prod-windows-ec2`).
- **Thủ công:** Vào tab **Actions -> Deploy to Windows EC2 -> Run workflow** (chọn nhánh `main`).

### Rollback khi gặp sự cố sau deploy
Nếu bản deploy mới gặp lỗi nghiệp vụ hoặc healthcheck không ổn định:

1. **Cách khuyến nghị (Git Revert trên `main`):**
   ```powershell
   git checkout main
   git pull origin main
   git log -n 5 --oneline
   git revert <BAD_COMMIT_SHA> --no-edit
   git push origin main
   ```
   GitHub Actions sẽ tự động build và deploy lại bản ổn định trước đó lên Windows EC2.

2. **Rollback khẩn cấp ngay tại EC2 (nếu GitHub không truy cập được):**
   Mở PowerShell (Administrator) tại thư mục checkout của runner (`C:\actions-runner\_work\<REPO>\<REPO>`):
   ```powershell
   git checkout <LAST_GOOD_COMMIT_SHA>
   .\deploy\windows\deploy.ps1 `
     -BeTargetDir 'C:\inetpub\pbs-be' `
     -FeTargetDir 'C:\inetpub\pbs-fe' `
     -ServiceName 'PbsApi' `
     -HealthUrl 'http://127.0.0.1:5000/api/v1/public/branches'
   ```
   Sau khi ổn định, nhớ thực hiện `git revert` trên nhánh `main` để đồng bộ trạng thái Git với server.
