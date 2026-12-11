# Safety Constraints — Phantom Barber (PBS)

1. **Zero Secret Leakage:** Không ghi cứng mật khẩu, JWT secret, connection string, PayOS secret, Turnstile secret vào mã nguồn, log, hoặc artifact `.sdd/`.
2. **Sensitive Field Isolation:**
   - `Bookings.BarberNote` tuyệt đối không trả về trong bất kỳ DTO nào của `Guest` và `Customer`.
   - `CommissionAmount` của thợ khác tuyệt đối không trả về trên API Leaderboard của `Barber`.
3. **Privacy-First AI (`/styles`):** Quét mặt AI chạy 100% offline tại trình duyệt bằng `@mediapipe/tasks-vision`; tuyệt đối không gửi ảnh khuôn mặt lên bất kỳ endpoint nào.
4. **Cookie & Auth Safety:** `GuestAccessToken` phải là HttpOnly Signed Cookie (`SameSite=Lax`, `Secure` trên HTTPS); `pbs-fe/src/api/client.ts` bắt buộc bật `withCredentials: true`.
5. **Privilege Escalation Guard:** Chặn `ADMIN` tự hạ quyền của chính mình; mọi thao tác quản trị kiểm tra Role tường minh.
6. **Destructive Action Gate:** Cấm chạy lệnh xóa/reset dữ liệu production hoặc sửa `CONSTITUTION.md` khi chưa có xác nhận tường minh / RFC được duyệt.
