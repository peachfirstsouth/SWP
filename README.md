# Phantom Barber Shop (PBS)

<p align="center">
  <img src="https://encrypted-tbn0.gstatic.com/images?q=tbn:ANd9GcS0ZBuyrYSUMyv4KeADZMTJGZo3O9XcVP3l93PHukzuhgxYZc934C8qtwU&s=10" alt="Phantom Barber Shop" />
</p>

**Phantom Barber Shop (Hallo Barber / PBS)** is a full-stack multi-branch barbershop management and booking system, combining 20-minute slot online booking, realtime reception dispatch, walk-in/POS retail counter operations, inventory tracking, shift/leave scheduling, and client-side AI face-shape hairstyle recommendation.

---

## Tech Stack

- **Frontend (`pbs-fe`):** React 19, TypeScript, Vite, React Router v7, TanStack Query, pure CSS Modules (no animation/tween), `@microsoft/signalr`, `@mediapipe/tasks-vision` (100% client-side AI face analysis).
- **Backend (`pbs-be`):** ASP.NET Core Web API (.NET 8), Entity Framework Core, SignalR (`/hubs/reception`), `IMemoryCache`, `BackgroundService` (`MinuteCronWorker`), JWT + HttpOnly Signed Cookie (`GuestAccessToken`), xUnit.
- **Database:** Microsoft SQL Server (28 tables, 6 Composite Indexes, UTC+7 `SE Asia Standard Time`, AWS RDS).
- **CI/CD & Deployment:** GitHub Actions (PR Build/Test CI on `ubuntu-latest` + Self-Hosted Runner CD to Windows EC2).

---

## User Roles (6 Roles)

- **Guest:** Browse branches, services, grooming products (with live branch stock), blog posts, and offline AI hairstyle recommendations (`/styles`); book appointments online and track/cancel via HttpOnly cookie or lookup code.
- **Customer:** Register/sign in with phone + OTP, manage profile, book appointments, view booking history, reschedule or cancel within policy windows.
- **Barber:** View daily and calendar cutting schedules, update private `BarberNote`, register weekly shifts, submit leave requests, write blog drafts, and view personal commissions/leaderboard.
- **Staff (Receptionist):** Coordinate branch reception queue in realtime via SignalR, approve/check-in/assign barbers, handle late arrivals and walk-ins, collect booking payments, and process retail POS orders.
- **Branch Manager:** Full branch-scoped operations — publish weekly shift rosters, approve/reject leave requests (with capacity checks), manage branch inventory (`StockIn`, `StockTransfer`), and view branch dashboard/reports.
- **Admin:** Chain-wide governance — manage branches, holiday closures, categories, services (20-minute increments), products, shift templates, staff/barbers, cancel reasons, 24 `PolicySettings`, customer violations/online blocks, blog publishing, and chain-wide reports.

---

## Core Features

### 1. Authentication & Security
- Phone/password login with BCrypt hashing, lockout protection, JWT access tokens, and rotating refresh tokens.
- OTP registration & password reset, with automatic guest-to-customer profile merging by phone number.
- Branch isolation enforced at the service layer for `BARBER`, `STAFF`, and `BRANCH_MANAGER`.

### 2. Online Booking & Client-Side AI Face Analysis
- 20-minute time-slot availability engine honoring branch hours, closures, barber rosters, approved leaves, and active bookings.
- 7-state booking lifecycle (`PENDING_CONFIRMATION`, `CONFIRMED`, `CHECKED_IN`, `IN_SERVICE`, `COMPLETED`, `CANCELLED`, `NO_SHOW`) with violation tracking and automatic online-booking blocks.
- Offline MediaPipe Face Landmarker (`/styles`) running entirely in the browser (no face images uploaded to server).

### 3. Realtime Reception, Payments & POS
- Live branch queue updates via SignalR (`/hubs/reception`) and 60-second background cron checks (`MinuteCronWorker`).
- Counter booking settlement and retail POS checkout supporting Cash and PayOS QR (15-minute `IMemoryCache` cart TTL + webhook verification).
- Branch-level inventory management with `StockIn`, stock adjustments, and 2-line manual `StockTransfer`.

### 4. Workforce, Content & Analytics
- Weekly shift registration and roster publishing, plus leave request/approval workflow.
- Editorial blog workflow (draft -> pending approval -> published).
- Executive dashboard, cashflow/revenue/barber productivity reports, and barber leaderboard.

---

## Repository Structure

```text
.
├── AGENTS.md                       # Engineering & SDD/ADD standards
├── docs/
│   ├── BUSINESS_SPEC_V4.2.md       # Business specification (28 SQL tables, 24 policies)
│   ├── API_REGISTRY.md             # Registered REST API & SignalR Hub catalog
│   └── FRONTEND_STANDARDS.md       # Frontend architecture & CSS Modules rules
├── pbs-be/
│   ├── sql/                        # MSSQL v4.2 schema & seed scripts
│   ├── Pbs.Api/                    # ASP.NET Core 8 Web API (Feature Slice)
│   └── Pbs.Tests/                  # xUnit tests
├── pbs-fe/                         # React + TypeScript + Vite SPA
├── deploy/windows/                 # Windows EC2 PowerShell deploy script & guide
└── .github/workflows/              # PR CI & Windows EC2 CD workflows
```

---

## Local Development

### Database
Run the SQL scripts in order on SQL Server (UTC+7):
1. `pbs-be/sql/01_schema_v4_2.sql`
2. `pbs-be/sql/02_seed_v4_2.sql`

### Backend (`pbs-be`)
```powershell
dotnet build pbs-be/Pbs.Api/Pbs.Api.csproj
dotnet test pbs-be/Pbs.Tests/Pbs.Tests.csproj
dotnet run --project pbs-be/Pbs.Api/Pbs.Api.csproj
```

### Frontend (`pbs-fe`)
```powershell
cd pbs-fe
npm ci
npm run dev
```

### Verification Commands
```powershell
# Backend
dotnet build pbs-be/Pbs.Api/Pbs.Api.csproj
dotnet test pbs-be/Pbs.Tests/Pbs.Tests.csproj

# Frontend
cd pbs-fe
npx tsc --noEmit
npm run build
```

---

## Documentation

- [AGENTS.md](./AGENTS.md) — Development rules & architecture constraints
- [docs/BUSINESS_SPEC_V4.2.md](./docs/BUSINESS_SPEC_V4.2.md) — Full business specification
- [docs/API_REGISTRY.md](./docs/API_REGISTRY.md) — API contract registry
- [docs/FRONTEND_STANDARDS.md](./docs/FRONTEND_STANDARDS.md) — Frontend conventions
- [deploy/windows/README.md](./deploy/windows/README.md) — Windows EC2 Self-Hosted Runner & rollback guide
