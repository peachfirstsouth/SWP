# Step 6 — II. Functional Requirements: Public Discovery, Auth & Online Booking (`II.1` – `II.3`)

---

## II. Functional Requirements

### 1. Public Discovery & AI Hair Style Consultation

#### 1.1 Storefront & Catalog Browsing (`UC-01`)

##### 1.1.1 Home Page (`SCR-01` — `/`)

**Owner:** MinhNT (Member 1) — Booking & customer self-service
> **[SCREENSHOT PLACEHOLDER — `SCR-01` Home Page (`pbs-fe`)]**

This screen allows `Guest` and `Customer` visitors to:
- View brand introduction, primary booking CTA (`/book`), and offline AI consultation CTA (`/styles`).
- Preview active branches, highlighted grooming services, and featured retail products loaded from `CAT-01` and `CAT-03`.
- Navigate to any public section via the top navigation bar or jump directly into `/book?serviceId={id}` or `/book?branchId={id}`.

**Field Description**

| Field Name | Description |
|---|---|
| Hero CTA ("Book Now") | Primary action button navigating to `SCR-12` (`/book`). |
| AI Style Banner ("Try AI Face Scan") | Navigates to `SCR-06` (`/styles`). |
| Featured Branches Grid | Read-only cards displaying active branch name, address, phone, and operating hours (`OpenTime – CloseTime`); clicking opens `/book?branchId={branchId}`. |
| Featured Services Grid | Read-only cards displaying service name, duration (`20m` multiple), price (VND), and optional `Chemical` badge; clicking opens `/book?serviceId={serviceId}`. |
| Navigation Header | Links to Home, Branches, Services, Shop, AI Styles, Blog, Lookup, Login/Register (Guest), or Account/Console shortcut (authenticated). |

---

##### 1.1.2 Branches Directory (`SCR-02` — `/branches`)

**Owner:** MinhNT (Member 1) — Booking & customer self-service
> **[SCREENSHOT PLACEHOLDER — `SCR-02` Branches Directory (`pbs-fe`)]**

This screen allows `Guest` and `Customer` visitors to (`UC-01`, `CAT-01`):
- View all active Phantom Barber Shop branches across the chain.
- Inspect upcoming 14-day scheduled holiday closures (`BranchClosures`) per branch.
- Start a booking pre-filtered to a selected branch.

**Field Description**

| Field Name | Description |
|---|---|
| Branch Card | Displays `Branch.Name`, `Code`, `Address`, `Phone`, and daily operating hours (`HH:mm – HH:mm`). |
| Upcoming Closures Notice | Conditional alert badge listing active `BranchClosures` (`ClosureDate – ClosureEndDate` and `Reason`) within the next 14 days. |
| "Book at This Branch" Button | Navigates to `/book?branchId={branchId}`. |

---

##### 1.1.3 Services Catalog (`SCR-03` — `/services`)

**Owner:** MinhNT (Member 1) — Booking & customer self-service
> **[SCREENSHOT PLACEHOLDER — `SCR-03` Services Catalog (`pbs-fe`)]**

This screen allows `Guest` and `Customer` visitors to (`UC-01`, `CAT-01`):
- Browse all active grooming services grouped by `SERVICE` categories (`DisplayOrder` ascending).
- Filter by category or inspect duration, price, and chemical indicator before booking.

**Field Description**

| Field Name | Description |
|---|---|
| Category Tabs / Sections | Groups active `Services` by `Category.Name` (`Type = SERVICE`). |
| Service Card | Displays thumbnail (`ImageUrl` or fallback icon), `Name`, `Description`, `DurationMinutes` (multiples of 20p), `Price` (VND), and conditional `Chemical` tag (`HasChemical = true`). |
| "Book Service" Button | Navigates to `/book?serviceId={serviceId}` pre-selecting the service on Seat 1. |

---

##### 1.1.4 Retail Shop List (`SCR-04` — `/shop`)

**Owner:** ThanhDT (Member 3) — Catalog, inventory, POS & PayOS payments
> **[SCREENSHOT PLACEHOLDER — `SCR-04` Retail Shop List (`pbs-fe`)]**

This screen allows `Guest` and `Customer` visitors to (`UC-01`, `CAT-03`):
- Search, filter, and sort retail grooming products and Lounge items across branches.
- Inspect real-time stock status before visiting a branch or pre-ordering during booking.

**Field Description**

| Field Name | Description |
|---|---|
| Search Input (`q`) | Text input filtering products by name, SKU, or description; resets pagination to page 1. |
| Category Filter (`categoryId`) | Dropdown of active `PRODUCT` categories; default `"All"`. |
| Branch Filter (`branchId`) | Dropdown of active branches to display branch-specific `StockQuantity`. |
| Sort Selector | Options: Default, Bestseller (`soldCount` desc), Price Low → High, Price High → Low. |
| Product Grid & Pagination | Cards showing `ImageUrl`, `Name`, `UnitPrice`, `18+` badge (`RequiresAge18`), `Lounge Pre-order` badge (`IsPreorderable`), and stock badge. Clicking opens `SCR-05`. |

---

##### 1.1.5 Product Detail & Branch Stock (`SCR-05` — `/shop/:id`)

**Owner:** ThanhDT (Member 3) — Catalog, inventory, POS & PayOS payments
> **[SCREENSHOT PLACEHOLDER — `SCR-05` Product Detail & Branch Stock (`pbs-fe`)]**

This screen allows `Guest` and `Customer` visitors to (`UC-01`, `CAT-04`):
- View full product specifications, selling price, and live stock availability at every active branch.

**Field Description**

| Field Name | Description |
|---|---|
| Product Summary | Read-only display of `ImageUrl`, `Name`, `Sku`, `CategoryName`, `UnitPrice` (VND), `Description`, `RequiresAge18`, and `IsPreorderable`. |
| Branch Stock Table | Lists every active branch with current `StockQuantity` (`In Stock` / `Out of Stock`). |
| Back to Shop Link | Navigates back to `SCR-04` (`/shop`). |

---

#### 1.2 Offline AI Hair Style Consultation (`UC-02`)

##### 1.2.1 AI Hair Style Consultation (`SCR-06` — `/styles`)

**Owner:** MinhNT (Member 1) — Booking & customer self-service
> **[SCREENSHOT PLACEHOLDER — `SCR-06` AI Hair Style Consultation (`pbs-fe`)]**

This screen allows `Guest` and `Customer` visitors to (`UC-02`, zero backend upload):
- Capture a live webcam frame or select a local photo to analyze facial geometry 100% locally in the browser using MediaPipe FaceLandmarker (`/mediapipe/` `.wasm` and `.task` assets).
- Receive a detected face-shape classification and recommended haircut services mapped from `CAT-01`.
- Jump directly to `/book?serviceId={id}` with the recommended service pre-selected.

**Field Description**

| Field Name | Description |
|---|---|
| Privacy Assurance Notice | Static notice confirming face images are processed strictly on-device and never transmitted to any server. |
| Camera / Local Photo Input | Activates browser WebRTC webcam or accepts local image file (`.jpg/.png/.webp`) rendered on local `<canvas>`. |
| "Analyze Face" Button | Runs MediaPipe FaceLandmarker inference locally; disabled while WASM model is loading. |
| Result Panel | Displays classified face shape (e.g., Oval, Square, Round, Diamond, Heart), landmark ratio summary, and matching hairstyle recommendations. |
| Recommended Service Cards | Lists matching active services from `CAT-01` with "Book This Style" button linking to `/book?serviceId={serviceId}`. |

---

#### 1.3 Public Blog (`UC-01`)

##### 1.3.1 Public Blog List (`SCR-07` — `/blog`)

**Owner:** ManhNT (Member 5) — Chain configuration, policy, violations, content & reports (+ Auth)
> **[SCREENSHOT PLACEHOLDER — `SCR-07` Public Blog List (`pbs-fe`)]**

This screen allows `Guest` and `Customer` visitors to (`UC-01`, `CAT-05`):
- Browse paginated `PUBLISHED` grooming articles cached by the server.

**Field Description**

| Field Name | Description |
|---|---|
| Article Cards Grid | Displays `ThumbnailUrl`, `Title`, `Summary`, author name, and `PublishedAt`. Clicking opens `SCR-08` (`/blog/:slug`). |
| Pagination Controls | Previous / Next / Page indicator controls. |

---

##### 1.3.2 Public Blog Detail (`SCR-08` — `/blog/:slug`)

**Owner:** ManhNT (Member 5) — Chain configuration, policy, violations, content & reports (+ Auth)
> **[SCREENSHOT PLACEHOLDER — `SCR-08` Public Blog Detail (`pbs-fe`)]**

This screen allows `Guest` and `Customer` visitors to (`UC-01`, `CAT-06`):
- Read the full published article content and navigate back to `/blog` or `/book`.

**Field Description**

| Field Name | Description |
|---|---|
| Article Header & Body | Displays `Title`, `PublishedAt`, author name, cover `ThumbnailUrl`, and full formatted `Content`. |
| Back & Booking CTA | Links back to `SCR-07` (`/blog`) or `SCR-12` (`/book`). |

---

### 2. User Authentication & Personal Account

#### 2.1 User Authentication (`UC-03`, `UC-04`, `UC-05`)

##### 2.1.1 Login (`SCR-09` — `/login`)

**Owner:** ManhNT (Member 5) — Chain configuration, policy, violations, content & reports (+ Auth)
> **[SCREENSHOT PLACEHOLDER — `SCR-09` Login (`pbs-fe`)]**

This screen allows any registered user to (`UC-04`, `AUTH-03`):
- Authenticate using Mobile Phone or Email plus Password.
- Receive JWT `accessToken` + rotating `refreshToken` and redirect automatically to their role-specific landing page (`CUSTOMER` → `/`, `STAFF` → `/console/reception`, `BARBER` → `/console/barber/today`, `BRANCH_MANAGER` / `ADMIN` → `/console/dashboard`).

**Field Description**

| Field Name | Description |
|---|---|
| Mobile Phone / Email (`identifier`) | Text input, required. Matches `Users.MobilePhone` or `Users.Email`. |
| Password (`password`) | Password input (masked), required. 5 consecutive failures trigger a 5-minute temporary lockout (`ACCOUNT_LOCKED`). Deactivated accounts receive `ACCOUNT_DISABLED`. |
| "Sign In" Button | Submits `POST /api/v1/auth/token` (`grantType = "PASSWORD"`); disabled while pending. |
| Inline Error Alert | Displays localized error message without revealing whether an unknown identifier exists (`INVALID_CREDENTIALS`). |
| Navigation Links | Links to `SCR-10` (`/register`) and `SCR-11` (`/reset-password`). |

---

##### 2.1.2 Customer Register (`SCR-10` — `/register`)

**Owner:** ManhNT (Member 5) — Chain configuration, policy, violations, content & reports (+ Auth)
> **[SCREENSHOT PLACEHOLDER — `SCR-10` Customer Register (`pbs-fe`)]**

This screen allows a `Guest` to (`UC-03`, `AUTH-01`, `AUTH-02`):
- Request a 6-digit registration OTP (Turnstile-protected, 60s cooldown, max 5/day per phone & IP).
- Register a new `CUSTOMER` account, automatically linking any historical Guest/Walk-in `Customers` record with the same phone number inside a DB transaction.

**Field Description**

| Field Name | Description |
|---|---|
| Full Name (`fullName`) | Text input, required, trimmed non-empty string. |
| Mobile Phone (`mobilePhone`) | Tel input, required, 9–15 digits after normalization; must not belong to an existing `Users` account (`PHONE_ALREADY_REGISTERED`). |
| "Send OTP" Button | Calls `POST /api/v1/auth/otp` (`purpose = "REGISTER"`); disabled if phone empty or request pending. |
| OTP Code (`otpCode`) | Text input, required, 6-digit code validated against `AuthTokens(OTP_REGISTER)` (`INVALID_OTP`). |
| Password (`password`) | Password input, required, minimum 6 characters. |
| "Complete Registration" Button | Calls `POST /api/v1/auth/register`, stores tokens, and navigates to `SCR-14` (`/account/profile`). |

---

##### 2.1.3 Reset Password (`SCR-11` — `/reset-password`)

**Owner:** ManhNT (Member 5) — Chain configuration, policy, violations, content & reports (+ Auth)
> **[SCREENSHOT PLACEHOLDER — `SCR-11` Reset Password (`pbs-fe`)]**

This screen allows any registered user to (`UC-05`, `AUTH-01`, `AUTH-05`):
- Request a password-reset OTP and set a new password, immediately revoking all active refresh tokens across devices.

**Field Description**

| Field Name | Description |
|---|---|
| Mobile Phone (`mobilePhone`) | Tel input, required, registered phone number. |
| "Send OTP" Button | Calls `POST /api/v1/auth/otp` (`purpose = "RESET_PASSWORD"`). |
| OTP Code (`otpCode`) | Text input, required, 6-digit code validated against `AuthTokens(OTP_RESET)`. |
| New Password (`newPassword`) | Password input, required, minimum 6 characters. |
| "Reset Password" Button | Calls `POST /api/v1/auth/password-reset` and redirects to `SCR-09` (`/login`). |

---

#### 2.2 Personal Profile (`UC-06`)

##### 2.2.1 Customer Profile & Allergy (`SCR-14` — `/account/profile`)

**Owner:** MinhNT (Member 1) — Booking & customer self-service
> **[SCREENSHOT PLACEHOLDER — `SCR-14` Customer Profile & Allergy (`pbs-fe`)]**

This screen allows an authenticated `Customer` to (`UC-06`, `AUTH-06`, `AUTH-07`):
- View account summary (regular-customer trust badge, 90-day unexcused violation count, manual block status if any).
- Update full name, avatar, password, and chemical allergy profile (`AllergyTags`, `AllergyNote`) used for fast-track safety checks on `/book`.

**Field Description**

| Field Name | Description |
|---|---|
| Account Trust Summary | Read-only display of `MobilePhone`, `CompletedBookingCount`, `isRegularCustomer` status, and `activeViolations90d`. |
| Full Name (`fullName`) | Text input, required. |
| Avatar URL (`avatarUrl`) | Optional image URL or uploaded image preview. |
| Allergy Preset Tags (`allergyTags`) | Multi-select preset chips (`PPD`, `Ammonia`, `Perm/Straightening`, `Essential Oils/Fragrance`), stored as comma-separated string ≤ 200 chars. |
| Allergy Note (`allergyNote`) | Text input, optional, max 300 chars. |
| Change Password Section | Optional `currentPassword` + `newPassword` (≥ 6 chars); validates current password (`INVALID_CURRENT_PASSWORD`). |
| "Save Changes" Button | Submits `PATCH /api/v1/auth/me` and refreshes `AUTH_ME_KEY` query cache. |

---

### 3. Online Booking & Customer Self-Service

#### 3.1 Multi-Step Online & Phone Booking (`UC-07`, `UC-08`, `UC-09`)

##### 3.1.1 Online Booking Wizard (`SCR-12` — `/book`)

**Owner:** MinhNT (Member 1) — Booking & customer self-service
> **[SCREENSHOT PLACEHOLDER — `SCR-12` Online Booking Wizard (`pbs-fe`)]**

This 5-step wizard allows `Guest`, `Customer`, and `Staff` (phone booking mode) to (`UC-07`, `UC-08`, `UC-09`, `BOOK-01`, `BOOK-02`):
- **Step 1 (Branch & Guests):** Choose 1–3 seats (`MAX_GROUP_SIZE`) and an active branch *(locked to `Staff.BranchId` in Staff Phone Booking mode)*.
- **Step 2 (Barber, Date & Time Slot):** Choose a specific barber or *"Let the shop assign"* per seat, pick a date within `MAX_ADVANCE_BOOKING_DAYS (14)` excluding closed dates, and select an available 20-minute slot (`BOOK-01`).
- **Step 3 (Services):** Pick one or more services per seat with **no limit on total service minutes per slot** (only barber skill eligibility `BarberServices` is enforced when a specific barber is selected).
- **Step 4 (Lounge Pre-Order — Optional):** Add pre-orderable drinks/snacks/18+ cocktails (`MAX_LOUNGE_ITEMS_PER_BOOKING = 5`, `MAX_COCKTAILS_PER_GUEST = 2`) with preparation notes and mandatory 18+ checkbox when cocktails are selected.
- **Step 5 (Contact, Allergy & Confirm):** Enter contact info *(Guest & Staff Phone mode; auto-filled for Customer)*, customer note, optional allergy tags/note, mandatory `ChemicalAlertAck` if a chemical service overlaps with an allergy, and submit `BOOK-02`.

**Field Description**

| Field Name | Description |
|---|---|
| Active Guest Banner | Shown only to `Guest` when HttpOnly cookie `pbs_guest_token` has open bookings (`BOOK-03`); links to `/lookup`. |
| Staff Phone Mode Banner | Shown only when `user.role === 'STAFF'`; indicates booking enters `CONFIRMED` directly (`BookingSource = PHONE`). |
| **Step 1 — Branch & Seats** | |
| Guest Count Pills (`1–3`) | Selects number of seats (`1 ≤ N ≤ MAX_GROUP_SIZE`); adding/removing seats resets `selectedStartAt`. |
| Branch Cards | Lists active branches with address, phone, operating hours (`OpenTime – CloseTime`). |
| **Step 2 — Barber, Date & Slot** | |
| Seat Switcher Pills | Shown when `seats.length > 1`; selects active seat for barber/service configuration. |
| Barber Scroll Picker | Options: *"Let the shop assign"* (`null`) or any active working barber at the branch (`JUNIOR`/`SENIOR`/`MASTER`, no tier restriction for Guests). |
| Date Bar & 7-Day Dropdown | Quick tabs (Today, Tomorrow, Day After) + calendar dropdown; `BranchClosures` dates are disabled with closure reason badge. |
| 20-Minute Slot Matrix (`:00`, `:20`, `:40`) | Displays slots from `BOOK-01`. Named barbers follow 40m stride; unassigned seats open every free in-shift 20m slot. Busy slots are disabled. |
| **Step 3 — Services** | |
| Service Category Grid | Multi-select service cards showing duration (`20m` multiples), price, and `Chemical` tag. Cards unsupported by a chosen specific barber are disabled. Total duration per slot is unlimited. |
| Barber-Conflict Warning Banner | Appears only if the selected slot has no qualified free barber for newly picked services; offers one-click jump back to Step 2. |
| **Step 4 — Lounge Pre-Order (Optional)** | |
| Search, Sort & Category Tabs | Filters `preorderable = true` products (`CAT-03`) with pagination (8 items/page) and quota pills (`totalLoungeQty/5`, `18+ totalCocktailQty/(2 × seats)`). |
| Quantity Stepper (`+` / `-`) & Prep Note | Adjusts item quantity within quota; per-item `prepNote` text input (max 200 chars). Zero stock deducted until checkout. |
| 18+ Confirmation Checkbox (`confirmAge18`) | Required when `totalCocktailQty > 0`; blocks Next/Submit until checked (`AGE_18_CONFIRMATION_REQUIRED`). |
| **Step 5 — Contact & Confirm** | |
| Full Name (`fullName`) & Phone (`mobilePhone`) | Required for `Guest` and `Staff` (phone 9–15 digits); read-only banner for authenticated `Customer`. |
| Honeypot Field (`honeypot`) | Hidden anti-bot input for `Guest`; non-empty value rejected (`CAPTCHA_INVALID`). |
| Customer Note (`customerNote`) | Optional text input, max 300 chars. |
| Allergy Panel & `chemicalAlertAck` | Preset tags (≤ 200 chars), allergy note (≤ 300 chars), and mandatory red checkbox when `hasChemicalService && hasAllergy`. |
| Sticky Live Receipt & Submit Button | Displays live branch, date/time, services, total minutes, barber(s), Lounge items, and estimated total (VND); submits `BOOK-02` and renders confirmation card with `BookingCode`/`GroupCode`. |

---

#### 3.2 Guest Lookup & Customer Self-Service (`UC-10`, `UC-11`, `UC-12`, `UC-13`)

##### 3.2.1 Guest Booking Lookup (`SCR-13` — `/lookup`)

**Owner:** MinhNT (Member 1) — Booking & customer self-service
> **[SCREENSHOT PLACEHOLDER — `SCR-13` Guest Booking Lookup (`pbs-fe`)]**

This screen allows a `Guest` to (`UC-10`, `UC-11`, `UC-12`, `BOOK-03`, `BOOK-04`, `BOOK-05`):
- Auto-load active cookie-bound bookings on page load/refresh (`BOOK-03`).
- Look up any booking or group by `MobilePhone` + `BookingCode`/`GroupCode` (`BOOK-04`), refreshing the HttpOnly `pbs_guest_token` cookie.
- Self-cancel bookings in `PENDING_CONFIRMATION` or `CONFIRMED` state (`BOOK-05`, `action = CANCEL`, optional `cancelReasonId` picked from active `CancelReasons`). `BarberNote` is never displayed.

**Field Description**

| Field Name | Description |
|---|---|
| Mobile Phone (`mobilePhone`) | Tel input, required, 9–15 digits. |
| Booking / Group Code (`code`) | Text input, required (e.g., `BK-...` or `GRP-...`), trimmed and uppercased. |
| "Look Up Booking" Button | Submits `POST /api/v1/bookings/lookup` (Turnstile-protected). |
| Booking Result Cards | Displays `BookingCode`, optional `GroupCode`, localized status badge, branch, `StartAt`, total duration, barber name (or *"Shop assigned"*), services list, attached Lounge Pre-order, and `FinalAmount`. |
| "Cancel Booking" Button | Visible only when status is `PENDING_CONFIRMATION` or `CONFIRMED`; calls `PATCH /api/v1/bookings/me/{id}` (`CANCEL`). |

---

##### 3.2.2 My Bookings List (`SCR-15` — `/account/bookings`)

**Owner:** MinhNT (Member 1) — Booking & customer self-service
> **[SCREENSHOT PLACEHOLDER — `SCR-15` My Bookings List (`pbs-fe`)]**

This screen allows an authenticated `Customer` to (`UC-11`, `BOOK-03`):
- View paginated open and historical bookings across all branches (excluding `BarberNote`).
- Open booking details (`SCR-16`) or trigger one-click Re-booking (`/book?rebook={bookingId}`).

**Field Description**

| Field Name | Description |
|---|---|
| Booking History Cards | Displays `BookingCode`, status badge, branch name, `StartAt`, duration, barber name, service summary, `FinalAmount`, and optional Lounge Pre-order badge. |
| "View Details" Link | Navigates to `SCR-16` (`/account/bookings/:id`). |
| "Re-Book" Link | Navigates to `/book?rebook={bookingId}` pre-filling branch, services, and barber. |
| Pagination Controls | Previous / Next page buttons (page size up to 50). |

---

##### 3.2.3 My Booking Detail (`SCR-16` — `/account/bookings/:id`)

**Owner:** MinhNT (Member 1) — Booking & customer self-service
> **[SCREENSHOT PLACEHOLDER — `SCR-16` My Booking Detail (`pbs-fe`)]**

This screen allows an authenticated `Customer` to (`UC-11`, `UC-12`, `UC-13`, `BOOK-01`, `BOOK-03`, `BOOK-05`):
- Inspect full service breakdown, Lounge Pre-order items, reschedule count (`rescheduleCount / 2`), and customer note (`BarberNote` strictly hidden).
- Self-cancel the booking after choosing a reason from the active `CancelReasons` (warning if `< 120m` before `StartAt` logs a `LATE_CANCEL` violation).
- Self-reschedule to a new valid slot on the same branch (`≥ 120m` prior, max 2 times, preserving attached Lounge Pre-order).

**Field Description**

| Field Name | Description |
|---|---|
| Booking Summary Card | Read-only display of `BookingCode`, `Status`, `BranchName`, `StartAt`, `TotalDurationMinutes`, `BarberName`, `RescheduleCount / 2`, `CustomerNote`, itemized services, `FinalAmount`, and optional `PreOrder`. |
| "Reschedule" Toggle & Panel | Enabled when status is `PENDING_CONFIRMATION` or `CONFIRMED`, `(StartAt - now) >= 120m`, and `RescheduleCount < 2`. Opens date picker + available 20m slots (`BOOK-01`) + Confirm button (`BOOK-05`, `RESCHEDULE`). |
| "Cancel Booking" Button | Visible for `PENDING_CONFIRMATION` or `CONFIRMED`; triggers `BOOK-05` (`CANCEL`) and auto-cancels attached Lounge Pre-order. |
| Inline Status / Error Banner | Displays confirmation message or localized API error (`RESCHEDULE_TOO_LATE`, `RESCHEDULE_LIMIT_EXCEEDED`, `SLOT_UNAVAILABLE`, `BOOKING_TIME_OVERLAP`). |
