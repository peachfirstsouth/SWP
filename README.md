# Phantom Barber Shop (PBS)

<p align="center">
  <img src="https://encrypted-tbn0.gstatic.com/images?q=tbn:ANd9GcS0ZBuyrYSUMyv4KeADZMTJGZo3O9XcVP3l93PHukzuhgxYZc934C8qtwU&s=10" alt="Phantom Barber Shop" />
</p>

**Phantom Barber Shop (PBS v4.3)** is a multi-branch barbershop booking, lounge pre-order, realtime reception dispatch, retail POS, inventory, workforce scheduling, payroll, and client-side AI hairstyle recommendation platform.

---

## Single Source of Truth (AI & Engineering Requirements)

Read these documents in order before writing or modifying code:

1. **[docs/BUSINESS_PLAN.md](docs/BUSINESS_PLAN.md)** *(also [docs/BUSINESS_PLAN.docx](docs/BUSINESS_PLAN.docx))* — Human-readable business essay explaining the domain, boundaries, customer experience, and 5-act operations story.
2. **[docs/BUSINESS_SPEC_V4.3.md](docs/BUSINESS_SPEC_V4.3.md)** — Full business specification (**32 SQL tables**, 6 roles, 7 booking states, 21 `PolicySettings`, lounge pre-order, allergy safety, shift swap, attendance, staff customer reports).
3. **[docs/API_REGISTRY.md](docs/API_REGISTRY.md)** — Strict registry (`v2.4.0`) of all **73 REST API endpoints (`API_ID`) + 1 SignalR Hub (`/hubs/reception`)**. No unregistered APIs allowed.
4. **[docs/FRONTEND_STANDARDS.md](docs/FRONTEND_STANDARDS.md)** & **[pbs-fe/DESIGN.md](pbs-fe/DESIGN.md)** — Frontend architecture, pure CSS Modules rules (no Tailwind, no animations/tweens), design tokens, and route-to-`API_ID` mapping.
5. **[docs/srs/SRS_PBS.docx](docs/srs/SRS_PBS.docx)** & **[docs/srs/](docs/srs/)** — Software Requirements Specification, use-case diagrams, ERD diagrams, business flow diagrams, and UI screenshots.
6. **[docs/sds/PBS_SDS_Final.docx](docs/sds/PBS_SDS_Final.docx)** — Software Design Specification.
7. **[docs/IMPLEMENTATION_PLAN.md](docs/IMPLEMENTATION_PLAN.md)** & **[docs/team-roadmap/PBS_Team_Work_Split_5_Members_NEW.xlsx](docs/team-roadmap/PBS_Team_Work_Split_5_Members_NEW.xlsx)** — Phased implementation roadmap and 5-member work split.
8. **[AGENTS.md](AGENTS.md)**, **[CONSTITUTION.md](CONSTITUTION.md)**, and **[.sdd/](.sdd/)** — AI agent governance, architecture profile, and Spec-Driven Development (SDD/ADD) feature specs, plans, and tasks.

---

## Tech Stack

- **Frontend (`pbs-fe`):** React 19, TypeScript, Vite, React Router v7, TanStack Query, pure CSS Modules (instant UI, zero animations), `@microsoft/signalr`, `@mediapipe/tasks-vision` (100% offline client-side AI face-shape analysis).
- **Backend (`pbs-be`):** ASP.NET Core Web API (.NET 8, single Feature-Slice project — no MediatR/AutoMapper), Entity Framework Core, SignalR (`/hubs/reception`), `IMemoryCache`, `BackgroundService` (`MinuteCronWorker`), JWT + HttpOnly Signed Cookie (`GuestAccessToken`), xUnit.
- **Database:** Microsoft SQL Server (**32 tables** across 6 ERD Zones, 13 custom indexes, UTC+7 `SE Asia Standard Time`, AWS RDS).
- **CI/CD & Deployment:** GitHub Actions (PR Build & Test CI + Self-Hosted Runner CD) and AWS EC2 deployment scripts (`deploy/`).

---

## User Roles (6 Roles)

- **Guest:** Browse branches, services, barbers, live branch product stock, blog, and offline AI face-scan style recommender (`/styles`); book 1–3 chairs online with optional lounge pre-order; track/cancel via HttpOnly cookie or lookup code.
- **Customer:** Phone + OTP registration (auto-merges prior guest history by phone), profile & chemical allergy safety flags, fast-tracked booking for trusted returning customers, reschedule/cancel, notifications.
- **Barber (`JUNIOR` / `SENIOR` / `MASTER`):** Branch-scoped cutting schedule, cross-branch customer `BarberNote` history (hidden from customers), weekly shift registration, 3-step shift swap, leave requests, blog drafts, personal commissions & leaderboard.
- **Staff (Receptionist):** Live SignalR reception board, pending booking confirmation calls, phone booking mode, walk-in & early pull-up dispatch, shift handover notes, customer violation reporting, Cash/PayOS booking settlement, and retail POS.
- **Branch Manager:** Branch-scoped roster publishing, leave & shift-swap approvals (with capacity checks), daily shift attendance, inventory `StockIn`/transfers, payroll Excel export, and branch dashboards/reports.
- **Admin:** Chain-wide branches, holiday closures, categories/services/products, shift templates, team & barber skill matrix, cancel reasons, 21 `PolicySettings`, blog approval, violation audit & chain-wide online blocks, global dashboards & 3-timestamp reports.

---

## Project Structure

```text
.
├── README.md                       # Project overview, AI requirements index & structure
├── AGENTS.md                       # Engineering & AI agent governance rules
├── CLAUDE.md                       # Agent entry instructions
├── CONSTITUTION.md                 # SDD/ADD architectural constitution
├── .sdd/                           # SDD/ADD feature contexts, specs, plans & tasks
├── plans/                          # Feature implementation sub-plans
├── docs/
│   ├── BUSINESS_PLAN.md / .docx    # Human-readable business plan essay
│   ├── BUSINESS_SPEC_V4.3.md       # Authoritative v4.3 business specification
│   ├── API_REGISTRY.md             # Locked REST API & SignalR Hub registry
│   ├── FRONTEND_STANDARDS.md       # Frontend architecture & CSS Modules rules
│   ├── IMPLEMENTATION_PLAN.md      # Phased build roadmap
│   ├── srs/                        # SRS document, markdown sections, diagrams & screenshots
│   ├── sds/                        # SDS document & authoring prompt
│   ├── team-roadmap/               # 5-member work split & 36-step linear demo script
│   └── project-management/         # Project tracking & weekly reports
├── pbs-be/
│   ├── Pbs.sln                     # .NET 8 solution
│   ├── sql/                        # MSSQL v4.3 schema, reference seed, migrations & sample seed
│   ├── Pbs.Api/                    # ASP.NET Core 8 Web API (Feature Slices)
│   │   ├── Common/                 # ApiResponse, BusinessException, PolicyService, Auth helpers
│   │   ├── Data/                   # AppDbContext & flat Entities
│   │   ├── Hubs/                   # ReceptionHub (SignalR)
│   │   ├── Jobs/                   # MinuteCronWorker (60s cron)
│   │   └── Features/               # Admin, Auth, Blog, Bookings, Inventory, Leaves,
│   │                               # Notifications, Payments, PublicCatalog, Reception,
│   │                               # Reports, Rosters, Uploads
│   └── Pbs.Tests/                  # xUnit phase test suites (Phase 1–8)
├── pbs-fe/
│   ├── DESIGN.md                   # Visual design system & token reference
│   ├── public/                     # Static images & offline MediaPipe WASM/task models
│   └── src/
│       ├── api/                    # Typed HTTP clients (1:1 with API_REGISTRY.md)
│       ├── components/             # RouteGuards, Pagination, TurnstileWidget
│       ├── features/               # Screen modules (admin, attendance, auth, barber, blog,
│       │                           # booking, catalog, home, inventory, leaves, payments,
│       │                           # pos, profile, reception, reports, rosters, shop, styles-ai)
│       ├── hooks/                  # useAuth, useSignalRReception, useUnreadNotifications
│       ├── layouts/                # PublicLayout, AccountLayout, ConsoleLayout
│       ├── styles/                 # reset.css & tokens.css
│       └── types/                  # TypeScript DTO interfaces
├── scripts/                        # Database verification scripts
├── deploy/                         # Linux EC2 (Nginx/systemd) & Windows EC2 deploy scripts
└── .github/workflows/              # PR CI & CD workflows
```

---

## Local Development

### 1. Database (SQL Server — UTC+7)
Run `pbs-be/sql/run_init.ps1` (or execute `01_schema_v4_3.sql`, `02_seed_reference_v4_3.sql`, migrations `06`–`14`, and `03_seed_sample_data.sql` in order).

### 2. Backend (`pbs-be`)
```powershell
dotnet restore pbs-be/Pbs.sln
dotnet build pbs-be/Pbs.sln
dotnet test pbs-be/Pbs.Tests/Pbs.Tests.csproj
dotnet run --project pbs-be/Pbs.Api
```

### 3. Frontend (`pbs-fe`)
```powershell
cd pbs-fe
npm ci
npx tsc --noEmit
npm run build
npm run dev
```
