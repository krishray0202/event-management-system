# Book My Event – AI-Powered Event Booking & Management Platform

Full-stack Event Booking & Management System built with **ASP.NET Core 8**, **Entity Framework Core 8**, **SQLite / Azure SQL**, **JWT Authentication**, and **Google Gemini AI**.
It replaces manual Excel/email/Teams event registrations with a secure, capacity-controlled web application and digital event passes.

**Swagger API Docs:** `/swagger` &nbsp;|&nbsp; **Health Check:** `/health`

## What Makes Book My Event Unique

- **Modern Midnight Slate & Coral-Rose UI:** Featured Spotlight Hero banner, Grid/List view toggle, category filter pills (`Workshop`, `Conference`, `Meetup`, `Hackathon`, `Webinar`), and a client-side **Saved ★** wishlist.
- **Event Categories & Ticket Pricing:** Organisers can tag events by category and set `TicketPrice` (`0` for Free or paid tier).
- **Digital E-Ticket Pass:** Every confirmed reservation generates a unique `BME-XXXXXX` booking code and a printable **Digital Event Pass** modal in **My Passes**.
- **Bookie AI Concierge:** Floating AI chat assistant with one-click quick-prompt chips (`Free events`, `Open seats`, `Workshops`), plus AI event description writer (`POST /api/ai/describe`) and AI analytics brief (`GET /api/ai/insights`) with automatic offline fallback.

## Problems Solved

| Problem | How Book My Event Solves It |
|---|---|
| Duplicate registrations | Unique DB index on `(EventId, UserId)` + service-level check |
| Overbooking / race conditions | Capacity verified inside a `Serializable` transaction on every booking |
| Missing access control | JWT Bearer authentication, BCrypt password hashing, 3 roles (`Participant`, `Organiser`, `SuperAdmin`) |
| Manual attendee tracking | Organiser dashboard, status filters, unique pass codes, and CSV export |

## Tech Stack

- **Backend:** ASP.NET Core 8 Web API, Entity Framework Core 8
- **Database:** SQLite (local development) / Azure SQL Server (cloud)
- **Auth:** JWT Bearer + role-based authorization, BCrypt hashing
- **Frontend:** Vanilla HTML/CSS/JS single-page app (`wwwroot`) served by the API
- **AI:** Google Gemini REST API (`ILlmClient`) with deterministic offline fallback
- **Docs & Tests:** Swagger UI + xUnit tests against in-memory SQLite (`tests/BookMyEvent.Tests`)
- **CI/CD:** GitHub Actions (`.github/workflows/ci-cd.yml`)

## Run Locally on Your Laptop

### 1. Prerequisites
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) (`dotnet --version` should show `8.0.x`)

### 2. Restore, Test & Run
```bash
cd BookMyEvent
dotnet restore
dotnet test
dotnet run --project src/BookMyEvent.Api
```

Open the URL printed in the terminal (for example `http://localhost:5000` or `https://localhost:5001`). The SQLite database (`bookmyevent.db`) and demo data are created automatically on first run.

### 3. Demo Accounts

| Role | Email | Password |
|---|---|---|
| Super Admin | `admin@bookmyevent.com` | `Admin@123` |
| Organiser | `organiser@bookmyevent.com` | `Org@123` |
| Participant | `participant@bookmyevent.com` | `Part@123` |

> To reset local demo data, stop the app and delete `src/BookMyEvent.Api/bookmyevent.db`.

## Configuration

Settings can be configured in `src/BookMyEvent.Api/appsettings.json`, `dotnet user-secrets`, or environment variables:

| Setting (Env Var Form) | Purpose | Default |
|---|---|---|
| `Database__Provider` | `Sqlite` or `SqlServer` | `Sqlite` |
| `ConnectionStrings__Default` | Database connection string | `Data Source=bookmyevent.db` |
| `Jwt__Key` | JWT signing secret (min 32 chars; change in production) | Dev key in `appsettings.json` |
| `Jwt__Issuer` / `Jwt__Audience` | JWT token issuer and audience | `BookMyEventApi` / `BookMyEventClient` |
| `Ai__ApiKey` | Optional Google Gemini API key (free at [Google AI Studio](https://aistudio.google.com/apikey)) | Empty (uses offline fallback) |
| `Ai__Model` | Gemini model name | `gemini-2.5-flash` |
| `SeedDemoData` | Seed demo users, events, and bookings on empty DB | `true` |
