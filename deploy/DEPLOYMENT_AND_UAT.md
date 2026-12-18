# Phantom Barber (PBS) — AWS Production Deployment & V4.3 / API v2.1.0 UAT Runbook

Single-node production architecture: **1× AWS EC2 (Ubuntu 24.04 LTS, `Asia/Ho_Chi_Minh`) + 1× AWS RDS SQL Server (`SE Asia Standard Time`)** behind **Cloudflare (DNS + WAF + Turnstile + Origin Cert `Full (Strict)`)** and **Nginx**.

---

## 1. AWS RDS for SQL Server Setup

1. Create RDS SQL Server instance inside a **Private VPC** (port `1433` open **only** to EC2 Security Group).
2. **Mandatory Timezone Option:** Attach an Option Group with **`Time Zone = SE Asia Standard Time`** (`UTC+7`) so `SYSDATETIME()` matches EC2 `TZ=Asia/Ho_Chi_Minh`.
3. Create database `PhantomBarberDb` and execute the V4.3 scripts in order:
   - `pbs-be/sql/01_schema_v4_3.sql`
   - `pbs-be/sql/02_seed_reference_v4_3.sql` (dữ liệu tham chiếu, an toàn cho Production)
   - (chỉ DEV/UAT) `pbs-be/sql/03_seed_sample_data.sql` — KHÔNG chạy trên Production
4. Verify schema & seed counts:
   ```sql
   SELECT COUNT(*) AS TableCount FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_TYPE = 'BASE TABLE'; -- Expect: 29 (incl. ShiftSwapRequests)
   SELECT COUNT(*) AS PolicyCount FROM PolicySettings;                                           -- Expect: 27
   SELECT SYSDATETIME() AS ServerLocalTime;                                                      -- Expect: UTC+7
   ```

---

## 2. AWS EC2 (Ubuntu 24.04 LTS) Provisioning

```bash
sudo timedatectl set-timezone Asia/Ho_Chi_Minh
sudo apt-get update && sudo apt-get install -y nginx dotnet-runtime-8.0 rsync

# Create persistent directories
sudo mkdir -p /opt/pbs-api /var/www/pbs-fe /var/lib/pbs/uploads /var/lib/pbs/dp-keys /etc/pbs /etc/ssl/cloudflare
sudo chown -R www-data:www-data /opt/pbs-api /var/www/pbs-fe /var/lib/pbs
sudo chmod 700 /var/lib/pbs/dp-keys
```

1. Install Cloudflare Origin Certificate to `/etc/ssl/cloudflare/origin.pem` and `/etc/ssl/cloudflare/origin.key` (`chmod 600`).
2. Copy `deploy/pbs.env.example` to `/etc/pbs/pbs.env`, fill real production credentials (DB, JWT, Turnstile, PayOS), and lock permissions:
   ```bash
   sudo chown root:www-data /etc/pbs/pbs.env
   sudo chmod 640 /etc/pbs/pbs.env
   ```
3. Install `systemd` service & Nginx config:
   ```bash
   sudo cp deploy/pbs-api.service /etc/systemd/system/pbs-api.service
   sudo systemctl daemon-reload && sudo systemctl enable pbs-api

   sudo cp deploy/nginx-pbs.conf /etc/nginx/sites-available/pbs
   # Replace <YOUR_DOMAIN> in /etc/nginx/sites-available/pbs
   sudo ln -sf /etc/nginx/sites-available/pbs /etc/nginx/sites-enabled/pbs
   sudo rm -f /etc/nginx/sites-enabled/default
   sudo nginx -t && sudo systemctl reload nginx
   ```

---

## 3. Release & Restart SOP (Off-Peak Window)

> **Important (`IMemoryCache`):** `pbs-api` stores active 5-minute Slot Holds (`BOOK-06`) and 15-minute POS PayOS carts (`PAY-01`) in process memory. Always run `deploy/deploy.sh` or `systemctl restart pbs-api` **outside peak operating hours** (e.g. after 21:30 UTC+7).

```bash
EC2_HOST="ubuntu@<ec2-ip>" SSH_KEY="~/.ssh/pbs.pem" ./deploy/deploy.sh
```

Verify service health:
```bash
sudo systemctl status pbs-api --no-pager
sudo journalctl -u pbs-api -n 50 --no-pager
```

---

## 4. V4.3 & API v2.1.0 UAT Sign-Off Checklist

### 4.1. Infrastructure, DB & API Surface
- [ ] **UAT-01 (DB & Timezone):** RDS has exact **29 tables** (including `ShiftSwapRequests`), **27 `PolicySettings`**, and `SYSDATETIME()` matches `Asia/Ho_Chi_Minh`.
- [ ] **UAT-02 (Complete Surface — 68 REST + 1 Hub):** All registered endpoints respond per `docs/API_REGISTRY.md` `v2.1.0` (`AUTH`: 7, `CAT`: 6, `BOOK`: 6, `REC`: 7, `PAY`: 4, `INV`: 3, `HR`: 8, `CNT`: 7, `RPT`: 2, `ADM`: 18) + SignalR `HUB-01` (`/hubs/reception`) delivers realtime reception alerts.
- [ ] **UAT-03 (DataProtection & Guest Cookie):** Create a Guest booking, run `sudo systemctl restart pbs-api`, refresh `/lookup` — `pbs_guest_token` cookie remains valid (keys persisted in `/var/lib/pbs/dp-keys`).
- [ ] **UAT-04 (Offline AI Face Scan `/styles`):** Load `/styles`, inspect DevTools Network tab — `/mediapipe/*.wasm` and `.task` load cleanly and **0** face-image upload requests are sent to the server.

### 4.2. V4.3 End-to-End Business Scenarios
- [ ] **UAT-05 (Lounge Pre-order 18+):** On `/book`, pre-order Lounge Cocktail with 18+ confirmation (`MAX_COCKTAILS_PER_GUEST = 2`, `MAX_LOUNGE_ITEMS_PER_BOOKING = 5`). Verify `BranchInventories` is **not** deducted at booking; `MARK_LOUNGE_SERVED` works at reception; `PAY-01` deducts stock atomically and writes 2 `Payments` rows (`BOOKING` + `POS`); cancelling/no-show booking auto-cancels the pre-order.
- [ ] **UAT-06 (Chemical Safety Alert):** Customer sets `allergyTags`/`allergyNote` (`AUTH-07`), books a `HasChemical = 1` service -> requires `chemicalAlertAck` and displays red `chemicalSafetyAlert` badge on Reception (`REC-01`) & Barber (`REC-03`).
- [ ] **UAT-07 (Slot Hold 5p — `BOOK-06`):** `POST /api/v1/bookings/slot-holds` (`HOLD`) hides held slot from `BOOK-01` for other sessions for `SLOT_HOLD_MINUTES = 5`, then is consumed by `BOOK-02` or released via `RELEASE`.
- [ ] **UAT-08 (`←`/`→` Category Panels on `/book`):** Navigate service & Lounge category panels with `←`/`→` buttons and verify selected services/pre-order items persist across panels.
- [ ] **UAT-09 (Pause Walk-in & Shift Handover — `REC-07`):** `BM`/`ADMIN` toggles `PAUSE_WALKIN` -> `REC-04` blocks walk-in for today; `STAFF`/`BM` saves (`SAVE_HANDOVER`) and acknowledges (`ACK_HANDOVER`) daily handover note visible on `REC-01`.
- [ ] **UAT-10 (3-Step Shift Swap — `HR-07..08`):** `PENDING_PEER -> PENDING_MANAGER -> APPROVED` enforces same-branch/same-role, overlap, 60-min lunch break, and assigned-booking guards, atomically swaps `WorkSchedules`, and emits `Notifications`.
- [ ] **UAT-11 (Reports, Retention Rate & Commission Privacy — `RPT-01..02`):** Verify 366-day range returns `400 VALIDATION_ERROR`; `cashflow` filters by `Payments.PaidAt` (0 JOIN); `revenue` excludes non-`COMPLETED` orders; `productivity` returns exact `retentionRate`; `RPT-02?type=leaderboard` contains zero `commissionAmount` fields.

### 4.3. API v2.1.0 Performance & Resilience NFRs
- [ ] **NFR-01 (Rate Limiting `429`):** Burst requests to `AUTH-01`, `AUTH-03`, `BOOK-01`, `BOOK-06`, `BOOK-02`, `BOOK-04`, and `/api/v1/public/*` return HTTP `429`.
- [ ] **NFR-02 (Response Compression):** `curl -H "Accept-Encoding: gzip, br" -I https://<YOUR_DOMAIN>/api/v1/public/bootstrap` returns `Content-Encoding: gzip` or `br`.
- [ ] **NFR-03 (Public Catalog Cache & Eviction):** `CAT-01..02` and `CAT-05..06` return `Cache-Control` headers and reflect changes immediately after `ADM-*` or `CNT-03..04` updates.
- [ ] **NFR-04 (15s HttpClient Hard Timeout):** PayOS and Turnstile named `HttpClient`s enforce `15s` timeout strictly outside DB transactions.
