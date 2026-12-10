# Phantom Barber Shop (PBS) — Business Plan & Product Brief

*Written for the engineering team and AI assistants so everyone understands the real business behind the code before writing a single line.*

---

## 1. Why We Are Building This

I am running Phantom Barber Shop, a modern men's grooming and barbershop chain that operates across multiple branches in the city under a single brand and single owner. When we only had one shop, a paper notebook at the front desk and a Zalo group chat for the barbers were enough. The moment we expanded to multiple branches, everything started breaking at the same time.

Customers would book by messaging Facebook or calling the hotline, and two receptionists would accidentally promise the same Master Barber at 3:00 PM. Walk-in customers would sit in the waiting area for forty minutes without knowing when their turn was coming, while a booked customer who was fifteen minutes late held up an empty chair. On busy weekends, people booked fake appointments under throwaway phone numbers and never showed up, costing our barbers real income. Meanwhile, at the end of the month, calculating payroll was a nightmare because each barber earns a base salary minus unexcused absences, plus a 10% commission on actual collected service revenue, plus KPI bonuses.

We are not trying to build a generic e-commerce marketplace or a bloated ERP. We want one clean, fast, multi-branch web platform that handles the entire daily life of a Phantom Barber shop — from the moment a customer discovers a hairstyle on their phone, to sitting in the chair with a cocktail or coffee, to paying at the counter, to the manager closing the books at night.

---

## 2. Our Business Model & Deliberate Boundaries

Before jumping into features, it is just as important to understand what we **do** and what we **deliberately refuse to do**. Keeping these boundaries strict is how we keep the software simple, reliable, and actually usable by busy receptionists.

First, we operate as **one owner, multiple branches**. Pricing for services and grooming products, company policies, cancel reasons, and blog articles are controlled centrally by the chain Admin so the brand feels consistent everywhere. However, physical reality is per-branch: each branch has its own opening hours, holiday closures, team roster, reception queue, and retail stock.

Second, **we do not collect online deposits and we do not build a refund workflow**. In our market, forcing a new customer to pay a deposit online kills conversion, and handling partial refunds creates accounting headaches. Instead, we prevent fake bookings through smart trust tiers: guests and brand-new customers go into a `PENDING_CONFIRMATION` state where a receptionist calls to confirm before locking the chair, while returning customers with a clean history (`>= 1` completed visit and zero violations) get fast-tracked straight to `CONFIRMED`. If someone repeatedly cancels late or no-shows, the system records a violation and automatically blocks their phone number from online booking across the entire chain for 30 days.

Third, **our online shop is a catalog with live branch stock, not a shipping store**. Customers can browse pomades, shampoos, and grooming kits online and see which branch actually has them on the shelf, but all purchases happen in person at the counter (POS). Once sold at the counter, items are non-returnable. Similarly, we do not need online vouchers, tipping flows, split payments, or loyalty points right now. If a customer brings a physical paper voucher, the receptionist verifies it and enters the discount at checkout (with Branch Manager approval if the discount exceeds the counter threshold).

---

## 3. The Signature Customer Experience

What makes Phantom Barber Shop different from a regular corner barbershop is the lounge atmosphere and thoughtful details:

- **Frictionless 20-Minute Slot Booking:** Every service duration is a clean multiple of 20 minutes (20, 40, 60 minutes). A customer can book for 1 to 3 people at once — for example, a father bringing his son or three friends coming together — and the system splits that group into linked individual chairs (`GroupCode`) so each person can pick their own barber or choose *"Let the shop assign"*, check in independently, and generate accurate 10% commission for the exact barber who cut their hair.
- **Guest Booking Without Forced Registration:** A first-time visitor should never hit a registration wall just to get a haircut. Guests can book with just their name and phone number, keep tracking their appointment after refreshing the browser via a secure HttpOnly cookie, and if they decide to register an account later with that same phone number, all their past bookings and notes merge automatically into their profile.
- **Pre-Order Lounge Refreshments (18+ Safe):** While booking online, customers can pre-order a craft cocktail, mocktail, coffee, or light pastry from that branch's available stock. For cocktails, the customer must explicitly confirm they are 18+ and stay within per-person limits. Critically, pre-ordering does not deduct inventory yet; the bar only prepares it once the customer physically checks in, and stock is only deducted when the final bill is paid.
- **Allergy & Chemical Safety Alerts:** Hair perms, dyes, and strong menthol oils can cause real allergic reactions. Customers can note scalp sensitivities or chemical allergies on their profile or during booking. Whenever they book a chemical service, the system asks them to confirm, and it flashes a bright red safety alert on both the receptionist's screen and the barber's screen at every branch in the chain.
- **Offline AI Face-Shape Style Recommender (`/styles`):** Many guys walk in saying *"just cut whatever suits my face."* We provide a quick face-scan tool right on the website that suggests hairstyles and links straight into booking with the matching service pre-selected. Because customers care deeply about privacy, this AI model (MediaPipe) must run **100% inside the browser** — zero face photos are ever uploaded to or stored on our server. We also offer a 3-question fallback for users without a camera.

---

## 4. The Six People Who Use This System

Everything in the system revolves around six clear roles:

1. **Guest (Not Logged In):** Browses branches, service prices, barbers, live branch product stock, blog articles, and the offline AI style tool. Can book online (enters `PENDING_CONFIRMATION`) and look up or cancel their booking.
2. **Customer:** Logs in with phone and password (OTP for registration and password reset). Manages personal profile and allergy notes, gets fast-tracked booking once trusted, reschedules or cancels within policy rules, and receives notifications.
3. **Barber (Junior / Senior / Master):** Works at one assigned branch. Sees their daily and weekly cutting schedule, reads the last 3–5 internal `BarberNote` hair-preference records for each customer across the chain (strictly hidden from customers!), updates notes after a cut, registers weekly shifts, swaps shifts with colleagues, submits leave requests, drafts blog posts, and tracks their own commission and branch leaderboard (seeing cut counts and KPI %, never another barber's private commission income).
4. **Staff (Receptionist):** The heartbeat of a branch. Operates the live realtime reception board (powered by SignalR), calls to confirm pending bookings, takes phone bookings on behalf of callers, checks customers in, assigns or swaps barbers when needed, handles walk-in queues and early pull-ups when a chair frees up, records shift handover notes for the next receptionist, reports abusive/problematic customers, collects payment (Cash or PayOS QR), and rings up retail POS orders.
5. **Branch Manager:** Runs one branch end-to-end. Publishes weekly shift rosters, approves or rejects leave requests (with automatic branch capacity checks so we never understaff a shift) and 3-step shift swaps, takes daily shift attendance for the team and themselves, stocks in inventory (`StockIn`) and records manual branch-to-branch transfers, and monitors branch dashboards and reports. On the counter screens, the manager has read-only visibility except when authorizing above-threshold discounts.
6. **Admin:** Oversees the entire chain. Configures branches, holiday closures, service/product catalogs, shift templates, staff accounts and barber skill matrices, cancel reasons, and the centralized `PolicySettings`. Publishes blog posts, reviews staff-submitted customer violation reports, decides whether to excuse violations or lift chain-wide online blocks, and views chain-wide financial and productivity reports.

---

## 5. How a Full Month of Operations Flows Together

When designing and testing this system, think of it as one continuous five-act story:

- **Act 1 — Opening the Chain (Day 0):** The Admin sets up branches, holiday schedules, company policies, cancel reasons, service/product catalogs, and approves launch blog posts, then verifies the public storefront.
- **Act 2 — Building the Team & Schedule (Week 0 to Month-End):** The Admin and Branch Manager onboard barbers with skill matrices and tiers, open weekly shift registration, publish rosters, process leave requests and 3-step shift swaps, record daily attendance, and export the monthly payroll Excel sheet.
- **Act 3 — Customer Discovery & Booking (Day 1, Before Arrival):** A customer browses the branch shop or tries the offline AI face scan, books a 20-minute slot with optional lounge refreshments and allergy flags, tracks or reschedules their booking, and manages their account.
- **Act 4 — Live Counter & Chair Operations (Day 1, During Business Hours):** Reception coordinates the live SignalR queue, handles phone bookings and walk-ins, checks customers in, triggers lounge preparation, manages chair work with barbers, settles bills via Cash or PayOS QR, and runs retail POS sales.
- **Act 5 — Closing the Day, Inventory, Audit & Reports (End of Day to Month-End):** The team resolves unclosed end-of-day bookings, reconciles Cash vs. PayOS payments and orders, audits branch inventory and batch stock-ins, reviews customer violations/blocks, and reviews executive dashboards and 3-timestamp financial reports.

---

## 6. Technical Direction for the Engineering Team & AI

To keep hosting costs low and maintenance straightforward, we are deploying on **one AWS EC2 instance** behind Cloudflare (DNS/WAF/Turnstile) connected to **one AWS RDS SQL Server** (running in `SE Asia Standard Time`, UTC+7).

- **Backend (`pbs-be`):** A single clean ASP.NET Core 8 Web API project organized by Feature Slices (no over-engineered multi-project Clean Architecture, no MediatR, no AutoMapper). EF Core connects directly to our SQL Server schema, SignalR handles live reception updates in-memory, `IMemoryCache` holds policy settings and 15-minute PayOS POS carts, and a single `MinuteCronWorker` runs every 60 seconds for late warnings, pending timeouts, and automatic block expirations.
- **Frontend (`pbs-fe`):** React + TypeScript + Vite using pure CSS Modules (no Tailwind, no animation libraries or tweens — instant UI feedback for fast counter work), TanStack Query for server state, and strict separation between API client files, hooks, JSX, and CSS.
- **Single Source of Truth:** Every endpoint, table, and policy key is formally documented in `docs/BUSINESS_SPEC_V4.3.md`, `docs/API_REGISTRY.md`, `docs/FRONTEND_STANDARDS.md`, `docs/srs/`, and `docs/sds/`. AI agents and developers must strictly follow `AGENTS.md` and never invent unregistered APIs or extra tables outside the specification.
