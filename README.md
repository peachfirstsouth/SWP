# Phantom Barber Shop

<p align="center">
  <img src="https://encrypted-tbn0.gstatic.com/images?q=tbn:ANd9GcS0ZBuyrYSUMyv4KeADZMTJGZo3O9XcVP3l93PHukzuhgxYZc934C8qtwU&s=10" alt="Phantom Barber Shop" />
</p>

**Phantom Barber Shop** is a web application for a modern barber shop, combining online appointment booking, walk-in/POS management, barber shift scheduling, and a grooming product store.

---

## Tech Stack

- **UI / Frontend:** ReactJS (deployed on Amazon EC2)
- **API / Backend:** C# Asp .Net (deployed on Amazon EC2)
- **Database:** MSSQL (deployed on Amazon RDS)

---

## User Roles

- **Guest:** Browse services, products, and blog posts; use a temporary shopping cart; book walk-in appointments at the shop.
- **Customer:** Register/sign in, book appointments online, manage orders, pay deposits or full amounts, and leave reviews.
- **Barber:** Manage professional profile, register weekly shifts, view daily schedules, and submit leave requests.
- **Staff:** Handle walk-in bookings, POS product orders, check-ins, and counter payments.
- **Admin:** Manage services, products, users, weekly shift rosters, leave approvals, blog publishing, violation records, and shop policies.

---

## Core Features

### 1. Authentication & User Profiles
- Email/password registration and login with OTP verification and password reset.
- Google OAuth sign-in support.
- Dedicated profiles for customers (including saved addresses) and barbers (bio, experience, skill level, specialties, daily booking limits).

### 2. Services & Appointment Booking
- Service catalog organized by category with pricing, duration, service steps, and tags.
- Real-time availability check matching barber schedules, break times, leave days, and service skill requirements.
- Multi-channel booking (Online, Phone, Walk-in) with option to pick a specific barber or auto-assign.
- Deposit support, booking status tracking, violation tracking (no-show / late cancel), and automatic refund handling for eligible cancellations.

### 3. Shift Roster & Leave Management
- Weekly roster planning with daily staffing requirements and shop closure dates.
- Barber shift registration with admin review and adjustments.
- Daily barber schedules including shift hours and break windows.
- Leave request submission and approval workflow that automatically updates barber availability.

### 4. Grooming Store & POS Orders
- Retail product catalog with categories, brands, stock tracking, and best-seller highlights.
- Persistent shopping cart for logged-in customers and session-based cart for guests.
- Online checkout and in-shop POS orders (can be combined with a haircut booking).
- Payment tracking for deposits, full payments, and refunds, with automatic stock restoration on order cancellation.

### 5. Reviews, Blog, Notifications & Shop Policies
- 1–5 star ratings and comments for completed bookings and purchased products.
- Grooming and hairstyle blog with editorial review/approval workflow and view tracking.
- System notifications for booking updates, order status, payments, and leave approvals.
- Configurable shop policies (time slot intervals, minimum advance booking time, cancellation deadlines).
