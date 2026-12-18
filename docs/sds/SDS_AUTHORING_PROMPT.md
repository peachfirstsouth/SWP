# Master Prompt Playbook — Authoring the Software Design Specification (SDS) for Phantom Barber Shop (PBS)

> **How to use this file:** Copy the entire prompt below (or tell any AI agent: *"Read `C:\Nam\PBS\docs\sds\SDS_AUTHORING_PROMPT.md` and execute it step by step, starting with Step 0 and waiting for my approval after each step."*).
> Designed so **any AI agent — even with zero prior software design instinct — can inspect the real codebase, plan systematically, and author an exact, SWP391-grade SDS `.docx` matching `SDS.docx` and the depth of `SDS - G5 (1) (1).docx`.**

---

## 1. Role, Objective & Ground-Truth Inputs

You are a **Senior Software Architect & Technical Writer** authoring the **Software Design Specification (SDS)** in **academic English (SWP391 format)** for **Phantom Barber Shop (PBS)**.

### Mandatory Reference Files (Read Before Writing Any Section)
1. **Official SDS Template (Structure & Word Styling Source):**
   `C:\Users\admin\Downloads\SDS.docx`
2. **Reference Sample SDS (Target Depth & Detail Level):**
   `C:\Users\admin\Downloads\SDS - G5 (1) (1).docx`
3. **PBS Single Sources of Truth (100% Ground Truth — Never Invent Outside These):**
   - `C:\Nam\PBS\AGENTS.md` (Architecture & coding rules)
   - `C:\Nam\PBS\docs\BUSINESS_SPEC_V4.3.md` (Business rules & latest 2026-12-16 slot rules)
   - `C:\Nam\PBS\docs\API_REGISTRY.md` (73 REST endpoints + 1 SignalR Hub `HUB-01`)
   - `C:\Nam\PBS\docs\srs\00-baseline-traceability.md` (Unified IDs: `UC-01..48`, `BF-01..10`, `SCR-01..51`, `JOB-01..03`, `EXT-01..04`, 6 ERD Zones)
   - `C:\Nam\PBS\pbs-be\sql\01_schema_v4_3.sql` + migration scripts `06`–`10` (Exact SQL columns, PK/FK, `CHECK` constraints, 6 composite indexes)
   - `C:\Nam\PBS\pbs-be\Pbs.Api\` (Real C# Controllers, Services, DTOs, `AppDbContext.cs`, `PbsEntities.cs`, `SlotCalculator.cs`, `ReceptionHub.cs`, `MinuteCronWorker.cs`, `Common\*.cs`)
   - `C:\Nam\PBS\pbs-fe\src\` (Real React Router, `src/api/*.api.ts`, `src/features/*`, `src/hooks/*`)

---

## 2. Hard Anti-Hallucination Rules (Strict — Do Not Violate)

1. **NO FAKE ARCHITECTURAL LAYERS:** PBS Backend (`Pbs.Api`) is a **single `.csproj` Feature-Slice Modular Monolith**. It does **NOT** use Clean Architecture multi-projects (`Domain`, `Application`, `Infrastructure`), does **NOT** use `MediatR`, does **NOT** use `AutoMapper`, and does **NOT** use `IGenericRepository<T>` / `IUnitOfWork` wrappers. Every Class Diagram and Sequence Diagram MUST show the **actual** classes (`*Controller`, `*Service`, `AppDbContext`, `PolicyService`, `CurrentUser`, `SlotCalculator`, `IReceptionNotifier`, `IMemoryCache`).
2. **EXACT DATABASE SCHEMA ONLY:** Document the exact **30 tables** present in `AppDbContext.cs` and `pbs-be/sql/`. Do NOT invent `AuditLogs`, `Deposits`, `Refunds`, `Reviews`, or `Promotions` tables. Read exact SQL column types (`INT`, `NVARCHAR(N)`, `DECIMAL(12,2)`, `DATETIME2`, `TIME`, `DATE`, `BIT`), nullability, defaults, PK/FK, and `CHECK` constraints directly from `01_schema_v4_3.sql` and migrations `06`–`10`.
3. **EXACT CODE SYMBOLS:** Every class name, method name, DTO record, HTTP route, SignalR method, and `BusinessException` code in Part II (`Detailed Code Design`) MUST be verified by reading the actual `.cs` / `.ts` file first.
4. **NO DIAGRAMS DRAWN YET — USE STRUCTURED PLACEHOLDERS:** Do not attempt to draw raw UML images during text steps. For every diagram required by `SDS.docx`, insert a clean blockquote:
   ```markdown
   > **[DIAGRAM PLACEHOLDER — <Section ID> <Diagram Title>]**
   > - **Type:** `<Architecture / Package / Physical ERD / UML Class / UML Sequence>`
   > - **Participants / Nodes:** `<exact list of real classes, lifelines, or tables>`
   > - **Key Relationships / Flow:** `<exact IS-A, HAS-A, association, or message sequence>`
   ```
5. **EXECUTE ONE STEP AT A TIME:** Write each step to its own Markdown file in `C:\Nam\PBS\docs\sds\`. Stop after completing each step, show a concise summary + file link, and **wait for user confirmation** before proceeding to the next step.

---

## 3. Exact 10-Step SDS Execution Plan

Follow these 10 steps strictly in order:

| Step | Output File (`C:\Nam\PBS\docs\sds\`) | SDS Section Covered | Exact Source Files to Inspect First |
|---|---|---|---|
| **Step 0** | `00-sds-baseline.md` | Baseline Inventory (Real C# Classes, Controllers, Services, Packages, 30 SQL Tables, 10 Feature Modules) | `pbs-be/Pbs.Api/` tree, `pbs-fe/src/` tree, `AppDbContext.cs` |
| **Step 1** | `01-changelog-architecture-packages.md` | `Change Log`, `I.1 Software Architecture`, `I.2 Package Diagram` | `AGENTS.md`, `Program.cs`, `pbs-be/Pbs.Api/` folders, `pbs-fe/src/` folders |
| **Step 2** | `02-database-design-overview-and-zones.md` | `I.3.1 Full DB Design`, `I.3.2 Key Entities Overview`, `I.3.3 DB Design by 6 Zones`, Composite Indexes | `01_schema_v4_3.sql`, `06`–`10` migrations, `AppDbContext.cs` |
| **Step 3** | `03-database-table-descriptions.md` | `I.3.4 Table Descriptions` (`3.4.1` – `3.4.30` — exact `Column \| Constraints \| Notes` tables for all 30 tables) | `01_schema_v4_3.sql`, `06`–`10` migrations, `PbsEntities.cs` |
| **Step 4** | `04-code-design-auth-catalog-booking.md` | `II.1 Authentication`, `II.2 Public Catalog & Offline AI`, `II.3 Online Booking & Slot Engine` (Class Diagrams + Sequence Diagrams) | `Features/Auth/*`, `Features/PublicCatalog/*`, `Features/Bookings/*`, `SlotCalculator.cs` |
| **Step 5** | `05-code-design-reception-pos-inventory.md` | `II.4 Reception Dispatch & SignalR`, `II.5 Payments, Lounge & Retail POS`, `II.6 Branch Inventory` (Class + Sequence Diagrams) | `Features/Reception/*`, `Hubs/ReceptionHub.cs`, `Features/Payments/*`, `Features/Inventory/*` |
| **Step 6** | `06-code-design-hr-blog-reports-admin.md` | `II.7 HR, Rosters, Attendance, Swaps & Leaves`, `II.8 Blog, Uploads & Notifications`, `II.9 Reports & Leaderboard`, `II.10 Chain Administration` | `Features/Rosters/*`, `Features/Leaves/*`, `Features/Blog/*`, `Features/Notifications/*`, `Features/Reports/*`, `Features/Admin/*` |
| **Step 7** | `07-other-design-algorithms-security.md` | `III.1 Core Algorithms`, `III.2 Security Design` (`Access Control`, `Credential Protection`, `Session Security`, `Data & Secret Protection`) | `SlotCalculator.cs`, `BookingService.cs`, `PaymentsService.cs`, `CurrentUser.cs`, `GuestCookieHelper.cs`, `Program.cs` |
| **Step 8** | `08-other-design-performance-deployment.md` | `III.3 Performance, Caching & Resilience`, `III.4 Background Worker Design (`MinuteCronWorker`)`, `III.5 Deployment & Infrastructure (EC2 + RDS UTC+7)` | `MinuteCronWorker.cs`, `PolicyService.cs`, `Program.cs`, `AGENTS.md` |
| **Step 9** | `PBS_SDS_Final.docx` | Final `.docx` Compilation & QA Verification | All `01`–`08` Markdown files + `C:\Users\admin\Downloads\SDS.docx` template |

---

## 4. Detailed Instructions for Each Step

### Step 0 — Codebase Inventory & SDS Baseline (`00-sds-baseline.md`)
- Run a directory listing of `pbs-be/Pbs.Api/` and `pbs-fe/src/`.
- Produce a verified catalog mapping:
  - Every Backend Feature Slice (`Auth`, `PublicCatalog`, `Bookings`, `Reception`, `Payments`, `Inventory`, `Rosters`, `Leaves`, `Blog`, `Uploads`, `Notifications`, `Reports`, `Admin`) → exact `.cs` files (Controller, Service, DTOs, Helpers).
  - Shared Infrastructure (`Common/`, `Data/`, `Hubs/`, `Jobs/`, `Program.cs`).
  - Frontend layers (`src/api/*.api.ts`, `src/layouts/`, `src/hooks/`, `src/features/*`, `public/mediapipe/`).
  - Exact 30 SQL tables grouped into the same **6 Zones (`Zone A` – `Zone F`)** used in the SRS.

### Step 1 — Change Log, Software Architecture & Package Diagram (`01-changelog-architecture-packages.md`)
- **Change Log:** Exact 4-column table (`Date | A*M, D | In charge | Change Description`) + footnote `*A - Added  M - Modified  D - Deleted`.
- **I.1 Software Architecture:**
  - `[DIAGRAM PLACEHOLDER — I.1 Software Architecture Diagram]` showing: Browser SPA (`pbs-fe` + Offline MediaPipe WASM) → Cloudflare (DNS/WAF/Turnstile) → AWS EC2 Nginx Reverse Proxy (`/`, `/uploads/*`, `/api/v1/*`, `/hubs/*`) → Single ASP.NET Core Kestrel Process (`Pbs.Api`: REST Controllers, Feature Services, `ReceptionHub`, `IMemoryCache`, `MinuteCronWorker`, EF Core `AppDbContext`) → AWS RDS SQL Server (`UTC+7`) + Outbound `HttpClient (15s)` to PayOS & Turnstile.
  - Exact 3-column table (`No | Component | Description`) describing ~20–25 concrete architecture components (matching the depth of `SDS - G5`).
- **I.2 Package Diagram:**
  - `[DIAGRAM PLACEHOLDER — I.2 Backend & Frontend Package Diagram]` showing `Pbs.Api` (`Common`, `Data`, `Hubs`, `Jobs`, `Features.*`) and `pbs-fe` (`api`, `layouts`, `hooks`, `components`, `features.*`, `types`).
  - Exact 3-column table (`No | Package | Description`) covering every backend namespace and frontend top-level directory.

### Step 2 — Database Design Overview, Zones & Indexes (`02-database-design-overview-and-zones.md`)
- **I.3.1 Full Database Design:** `[DIAGRAM PLACEHOLDER — Full 30-Table Physical ERD]` + database engine specs (SQL Server / AWS RDS, `SE Asia Standard Time / UTC+7`, `SYSDATETIME()`, `INT IDENTITY`, `CHECK` constraints, zero lookup tables).
- **I.3.2 Overview of Key Entities:** `[DIAGRAM PLACEHOLDER — Core 10 Tables Physical ERD]`.
- **I.3.3 Database Design By Zones:** 6 subsections (`a. Zone A` through `f. Zone F`) — each with a `[DIAGRAM PLACEHOLDER]` listing exact tables, foreign keys (`FK`), unique constraints (`UQ`), and `CHECK` constraints.
- **Composite Index Table:** Document all **6 Composite Indexes** from `01_schema_v4_3.sql` (`Index Name | Table | Columns | Query Purpose`).

### Step 3 — Database Table Descriptions (`03-database-table-descriptions.md`)
- **I.3.4 Table Descriptions (`3.4.1` – `3.4.30`):**
  - Read `01_schema_v4_3.sql` and migrations `06_branch_closures_range.sql`, `07_attendance_simple.sql`, `08_manager_attendance.sql`, `09_booking_source_phone.sql`, `10_remove_slot_hold.sql` **directly** (never guess column types!).
  - For each of the 30 tables, output a heading (`3.4.X TableName`) + 1-sentence purpose + exact 3-column table matching `SDS.docx`:
    `| Column | Constraints | Notes |`
    Include exact SQL data type, `PK`, `IDENTITY`, `FK -> Table(Col)`, `NOT NULL` / `NULL`, `UNIQUE`, `DEFAULT`, and `CHECK (...)` values.

### Steps 4, 5, 6 — Detailed Code Design (`II.1` – `II.10`)
For **each** of the 10 Feature Modules, read the actual `.cs` files in `pbs-be/Pbs.Api/Features/<Module>/` first, then write:
1. **`X.1 Class Diagram`**
   - `[DIAGRAM PLACEHOLDER — II.X.1 Class Diagram of <Module>]` listing exact classes, key properties, and method signatures.
   - Explicit UML **Class Relationships** list (matching `SDS.docx` prompt):
     - `IS-A` (inheritance / interface implementation, e.g. `ControllerBase`, `BackgroundService`, `IReceptionNotifier`)
     - `HAS-A` (composition / constructor DI injection, e.g. `BookingService` injects `AppDbContext`, `PolicyService`, `IMemoryCache`, `CurrentUser`)
     - `Association / Dependency` (uses `SlotCalculator`, returns `*Dto`, throws `BusinessException`).
2. **`X.2` – `X.N` Sequence Diagrams** (2–5 key flows per module, ~30–35 total sequence diagrams across PBS):
   - `[DIAGRAM PLACEHOLDER — II.X.Y Sequence Diagram of <Flow>]` listing exact lifelines (`Client/UI`, `*Controller`, `*Service`, `SlotCalculator` / `PolicyService`, `AppDbContext (SQL Server)`, `External API`, `ReceptionHub`).
   - Numbered step-by-step message flow explicitly marking:
     - Auth & `EnsureBranchAccess` checks
     - `BeginTransactionAsync` / `CommitAsync` boundaries (and confirming HTTP calls like PayOS/Turnstile stay **outside** DB transactions)
     - Exact `BusinessException` error paths (`alt` frames)
     - Post-commit SignalR broadcasts (`HUB-01`) or `IMemoryCache` evictions.

**Required Sequence Diagrams Checklist (Must Cover All Core Flows):**
- **II.1 Auth:** Send OTP (`AUTH-01`), Register + Guest Phone Merge (`AUTH-02`), Password Login + Lockout & Token Refresh Rotation (`AUTH-03`), Reset Password (`AUTH-05`).
- **II.2 Public Catalog & Offline AI:** Public Bootstrap with `IMemoryCache` (`CAT-01`), Client-Side AI Face Scan (`/styles` — browser-only flow).
- **II.3 Online Booking & Slot Engine:** Query 20m Slots (`BOOK-01` → `SlotCalculator.ComputeSlots`), Create Online/Phone Booking with Lounge Pre-Order & Chemical Ack (`BOOK-02`), Guest Lookup (`BOOK-04`), Self-Reschedule & Self-Cancel (`BOOK-05`).
- **II.4 Reception & SignalR:** Load Live Board + Pending Conflicts (`REC-01`), Confirm/Reject Pending Booking (`REC-05`), Create Walk-In (`REC-04`), Check-In / Assign Barber / Start Early Pull-Up (`REC-05`), Update Services / Lounge Served / `BarberNote` (`REC-05`), Shift Handover (`REC-07`).
- **II.5 Payments & POS:** Booking Cash Checkout + Merged Lounge Pre-Order (`PAY-01`), Booking/POS PayOS Link Creation (`PAY-01` → `EXT-01`), PayOS Signed Idempotent Webhook Settlement (`PAY-02` ← `EXT-02`), POS Cash Checkout (`PAY-01`).
- **II.6 Inventory:** Record Batch Stock-In / Adjustment / Manual Two-Row Inter-Branch Transfer (`INV-03`).
- **II.7 HR, Rosters, Attendance & Leaves:** Open & Publish Weekly Roster (`HR-02`, `HR-03`), Daily Staff & BM Attendance (`HR-09`, `HR-11`), Peer Shift Swap Approval (`HR-07`, `HR-08`), Capacity-Checked Leave Approval (`HR-06`).
- **II.8 Blog & Notifications:** Draft & Admin Blog Approval with Cache Eviction (`CNT-02`, `CNT-03`).
- **II.9 Reports & Leaderboard:** Three Time-Anchor Reports (`RPT-01`) & Barber Commission-Private Leaderboard (`RPT-02`).
- **II.10 Chain Administration:** Branch/Closure Upsert with Open-Booking Guard (`ADM-02`, `ADM-03`), Team/Barber Skill Upsert with Single-Admin Guard (`ADM-13`), Policy Update + Cache Eviction (`ADM-16`), Violation Excuse + Auto-Unblock (`ADM-18`).

### Step 7 — Core Algorithms & Security Design (`07-other-design-algorithms-security.md`)
- **III.1 Core Algorithms** (include concise pseudocode + complexity analysis):
  1. `SlotCalculator` Algorithm: 20m grid alignment, 1-slot occupancy `[StartAt, StartAt + 20m)`, unlimited service duration per slot, 40m named-barber stride + 20m exact-gap exception, unassigned block capacity + backtracking `HasDistinctMatching` (`N ≤ 3`).
  2. Merged Booking + Lounge Pre-Order Settlement Algorithm (atomic stock check `WHERE StockQuantity >= qty`, commission snapshot, dual Exclusive-Arc `Payments` rows).
  3. Three Time-Anchor Reporting Aggregation (`PaidAt`, `CompletedAt`/`CreatedAt`, `StartAt`).
  4. Leave & Shift-Swap Capacity Protection Algorithm.
- **III.2 Security Design** (matching `SDS - G5` subsections):
  - `2.1 Access Control` (JWT RBAC + server-side `BranchId` enforcement + Single-Admin guard + Attendance BM-only write guard).
  - `2.2 Credential Protection` (`bcrypt` password hashing, 5-failure / 5-minute login lockout, OTP hashing + 60s cooldown + 5/day limit).
  - `2.3 Session & Guest Cookie Security` (Rotating `AuthTokens` refresh tokens in DB transaction, revoke-all on password reset, `HttpOnly; SameSite=Lax; Secure` `pbs_guest_token`).
  - `2.4 Data & Secret Protection` (`BarberNote` DTO exclusion, Leaderboard commission hiding, PayOS HMAC-SHA256 verification, Cloudflare Turnstile + honeypot + Rate Limiter, 100% client-side MediaPipe privacy, zero hardcoded secrets).

### Step 8 — Performance, Background Worker & Deployment Design (`08-other-design-performance-deployment.md`)
- **III.3 Performance, Caching & Resilience:**
  - `IMemoryCache` Key & Eviction Matrix (Policies 10m, Public Bootstrap, Branch Barbers, Public Blog, POS PayOS Cart 15m, Cron Alert Dedup 30m).
  - 6 Composite SQL Indexes & `AsNoTracking()` read path.
  - 15-second `HttpClient` hard timeout strictly outside DB transactions + Response Compression + Rate Limiter.
- **III.4 Background Worker Design (`MinuteCronWorker`):** Lifecycle of 60s `PeriodicTimer`, `IServiceScopeFactory` DI scoping, `JOB-01`–`JOB-03` flow, exception isolation, and non-auto-cancel guarantee.
- **III.5 Deployment & Infrastructure Design:** `[DIAGRAM PLACEHOLDER — Deployment Diagram]` (Cloudflare → AWS EC2 Ubuntu + Nginx + `systemd pbs-api.service` → Private VPC AWS RDS SQL Server locked to `SE Asia Standard Time / UTC+7`).

### Step 9 — Final `.docx` Build & QA (`PBS_SDS_Final.docx`)
Build `C:\Nam\PBS\docs\sds\PBS_SDS_Final.docx` using Python (`python-docx`) with these **exact formatting rules**:
1. **Inherit `C:\Users\admin\Downloads\SDS.docx` verbatim** as the base template.
2. **Preserve the original first 2 pages of `SDS.docx` untouched** (Cover Page with FPT logo + native Word Table of Contents); mark the native TOC field `w:dirty="true"` and delete only from `Change Log` onward before inserting generated content.
3. **Table Styling (Exact User Preference):**
   - Plain white body cells + neutral `#BFBFBF` thin borders + no alternating row tint.
   - **Orange fill (`#ED7D31`) ONLY on the horizontal header row (row 0)** with **black bold text (`#000000`)**.
   - Repeat header rows across page breaks (`w:tblHeader`) and prevent row splits (`w:cantSplit`).
4. **Footer Page Numbers:**
   - Replace any hardcoded `/18` footer with dynamic Word fields `Page [PAGE] / [NUMPAGES]` right-aligned in the footer, hidden on Page 1 (`different_first_page_header_footer = True`).
5. **Diagram Placeholders:** Render `[DIAGRAM PLACEHOLDER ...]` blocks in clean blue-bordered callout boxes (`#EFF6FF` background, `#3B82F6` border) so diagrams can be pasted directly in Word.
6. **Automated QA Check (Must Pass Before Finishing):**
   - Zero leftover template text (`TalentHub`, `table_name1`, `Feature/Function Name1`, `HR Manager`, `Candidate`).
   - Verify exact counts: `H1 = 4` (`Change Log`, `I. High Level Design`, `II. Detailed Code Design`, `III. Other Design Specifications`), `30` table description blocks, `10` detailed code-design feature modules, and all diagram placeholder boxes accounted for.

---

## 5. Copy-Paste Starter Prompt for Any AI Agent

```text
Read C:\Nam\PBS\docs\sds\SDS_AUTHORING_PROMPT.md completely and follow every rule strictly.
We are creating the Software Design Specification (SDS) in English for Phantom Barber Shop (PBS) based on template C:\Users\admin\Downloads\SDS.docx and reference depth C:\Users\admin\Downloads\SDS - G5 (1) (1).docx.
Do NOT draw diagrams yet — insert structured [DIAGRAM PLACEHOLDER] blocks.
Do NOT invent classes, layers, or tables that do not exist in C:\Nam\PBS.
Execute ONE step at a time starting with Step 0 (C:\Nam\PBS\docs\sds\00-sds-baseline.md), and wait for my "ok" before moving to the next step.
```
