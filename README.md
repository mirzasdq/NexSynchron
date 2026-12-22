# NexScholar — Research Event & Workshop Management System

Clean ASP.NET Core MVC (.NET 10) web application built by **Team Synchron** (UTM SECP3106 WBL) with a **Modern Soft UI & Subtle Neumorphism** design system.

## Solution Structure
- `src/NexScholar.Web` — Main ASP.NET Core MVC web application (`https://localhost:5001` / `http://localhost:5101`)
- `tests/NexScholar.Tests` — Automated xUnit tests (showcase service, PII masking, caching, strict security headers)

## Current Implemented Scope (Milestone 1 — Main Front Page)
- Shared **Modern Soft UI + Subtle Neumorphism** header, footer, and responsive mobile navigation with 5 redirectable tabs:
  - **Home** (`/`) — Active main front page
  - **Explore** (`/Explore`) — Placeholder ready for Jay's module
  - **My Booking** (`/MyBookings`) — Placeholder ready for Joshua's module
  - **Notifications** (`/Notifications`) — Placeholder ready for notifications module
  - **Profile** (`/Profile`) — Placeholder ready for Joshua's profile module
- **Homepage Sections (`/`)**:
  1. **Past Workshops Slideshow** (interactive carousel with auto-advance, pause/play, keyboard & touch swipe)
  2. **Recommended Events** (live capacity progress, fees, deadlines, status badges)
  3. **Participant Reviews** (verified ratings and privacy-masked participant feedback)

## Quick Start in Visual Studio
1. Open `NexScholar.sln` in Visual Studio.
2. Confirm **`NexScholar.Web`** is set as the Startup Project.
3. Press **`Ctrl + F5`** (or `F5`).
   - On first run, EF Core automatically creates and seeds **`NexScholar_DB`** on `(localdb)\MSSQLLocalDB`.
4. To run tests: **Test → Test Explorer → Run All Tests** (or `dotnet test`).
