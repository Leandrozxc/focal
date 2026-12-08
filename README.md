# FOCAL

**Find your focus. Make it count.**

FOCAL is an adaptive study and productivity web application built with **C#**, **ASP.NET Core**, **Blazor Web App (Interactive Server)**, **Entity Framework Core**, and **SQLite**. Rather than acting as a rigid Pomodoro timer, FOCAL uses a transparent, rule-based **Adaptive Focus Engine** to gently calibrate focus intervals and breaks around your completion history, concentration ratings, difficulty feedback, and interruptions.

---

## Key Features

- **Personalized Onboarding (`/onboarding`):** Guided, skippable 3-step setup that recommends an initial focus/break rhythm and comfort bounds based on your study purpose.
- **Adaptive Focus Engine (`AdaptiveFocusEngine`):** Transparent, deterministic, rule-based engine (no black-box AI claims) that steps focus durations up after consistent strong sessions, steps down when you repeatedly struggle, prevents single-session whiplash, respects your min/max bounds, and explains every recommendation in plain English.
- **Server-Authoritative Focus Sessions (`/`, `/focus/active`):** Elapsed and remaining time are computed from server-persisted UTC timestamps (`StartedAtUtc`, `PausedAtUtc`, `AccumulatedPausedSeconds`), ensuring drift-free countdowns, automatic recovery across browser refreshes or SignalR disconnects, and single-active-session enforcement per user.
- **Distraction-Free Focus Mode:** Dedicated `FocusLayout` hiding navigation chrome, centering the countdown and study objective, with Fullscreen mode, deliberate exit confirmation, optional completion sound chime, and optional browser notifications.
- **Guided Break Experience:** Server-tracked Short and Long Breaks (automatically scheduled every *N* completed focus sessions) with optional stretching and hydration cues and one-click Return-to-Study.
- **Lightweight Study Tasks & Subjects (`/tasks`):** Create, edit, prioritize, set deadlines, group by subject, mark complete, and launch a focus session directly from any open task.
- **Post-Session Reflection:** Short, optional reflection after completed or ended-early sessions (Focus 1–5, Difficulty 1–5, Interruptions, Duration Preference, Notes) that immediately recalibrates your next recommendation.
- **Study History (`/history`):** Calm, chronological record of completed sessions, reflections, associated tasks/subjects, and recommendation rationales — without decorative chart clutter.
- **Personalization & Privacy (`/settings`):** Light, Dark, and System themes, configurable durations and comfort bounds, adaptation pace (`Gentle`, `Balanced`, `Responsive`), break/notification toggles, and per-user data isolation via ASP.NET Core Identity.

---

## Prerequisites & Installation

- **.NET SDK:** `.NET 10.0` SDK (`net10.0`) — verified on `.NET 10.0.400`.
- **Database:** SQLite (embedded via `Microsoft.EntityFrameworkCore.Sqlite`; no separate database server required).

### Clone / Open the Workspace

```powershell
cd "c:\Users\LOQ\Documents\2026-2027 First Sem Files\AppDev\finalproj"
dotnet restore Focal.slnx
```

### Database Initialization

FOCAL automatically applies pending EF Core migrations (`InitialCreate`) to `focal.db` on startup and enables SQLite WAL mode.

To run or manage migrations manually using the local `dotnet-ef` tool manifest:

```powershell
dotnet tool restore
dotnet tool run dotnet-ef database update --project src/Focal.Web
```

The connection string can be configured in `src/Focal.Web/appsettings.json` (`ConnectionStrings:DefaultConnection`, default: `Data Source=focal.db`).

### Running the Application

```powershell
dotnet run --project src/Focal.Web
```

Then open the displayed `https://localhost:<port>` or `http://localhost:<port>` URL in your browser.

### Running Tests & Release Build

```powershell
dotnet build Focal.slnx -c Release
dotnet test Focal.slnx -c Release
```

---

## Architecture Overview

```text
Focal.slnx
├── src/Focal.Web/
│   ├── Components/
│   │   ├── Focus/            # BreakReminders, ReflectionCard
│   │   ├── Layout/           # MainLayout, FocusLayout, ReconnectModal
│   │   ├── Pages/            # Home, ActiveFocus, Tasks, History, Settings, Onboarding, Account/*
│   │   └── Shared/           # PageHeader, EmptyState, LoadingState, ErrorBanner, ConfirmDialog, StatusBadge
│   ├── Data/
│   │   ├── Configurations/   # Fluent API entity configs (incl. single-active-session partial unique index)
│   │   ├── Migrations/       # EF Core SQLite migrations
│   │   └── FocalDbContext.cs
│   ├── Domain/
│   │   ├── Adaptive/         # Pure deterministic AdaptiveFocusEngine
│   │   ├── Entities/         # ApplicationUser, UserPreferences, Subject, StudyTask, FocusSession, SessionReflection
│   │   └── Enums/            # SessionStatus, SessionPhase, TaskPriority, etc.
│   ├── Endpoints/            # Antiforgery-protected HTTP POST auth endpoints
│   ├── Models/               # ServiceResult<T>, DTOs, validated request models
│   ├── Services/             # IDbContextFactory-backed user-scoped application services
│   └── wwwroot/              # Custom CSS design system (tokens, base, components, focus) & minimal focal.js
└── tests/Focal.Tests/
    ├── Domain/               # AdaptiveFocusEngine unit tests
    ├── Services/             # Real SQLite persistence, session lifecycle, and QA isolation tests
    └── TestHelpers/          # SqliteTestDbFactory, FakeTimeProvider
```

### Adaptive Focus Engine Algorithm

`AdaptiveFocusEngine` (`src/Focal.Web/Domain/Adaptive/AdaptiveFocusEngine.cs`) evaluates up to the **5 most recent finalized focus sessions**:

1. **Per-Session Score ($S_i \in [-1.0, +1.0]$):** Combines completion outcome (`+0.40` completed, `0.00` ended early at $\ge 75\%$, `-0.50` ended early $< 75\%$), Focus rating (`-0.40` to `+0.40`), Difficulty rating (`-0.15` to `+0.10`), Interruptions (`+0.15` None, `-0.10` Few, `-0.30` Many), and explicit Duration Preference (`+0.25` Longer, `-0.25` Shorter).
2. **Recency-Weighted Trend:** Applies normalized recency weights `[0.40, 0.30, 0.15, 0.10, 0.05]`.
3. **Anti-Whiplash Guardrails:**
   - **Step Up (`+3` / `+5` / `+8` min by sensitivity):** Requires $\ge 2$ consecutive completed sessions, weighted score $\ge +0.35$, and no `Shorter` preference or `Many` interruptions on the latest session.
   - **Step Down:** Triggered when weighted score $\le -0.30$ or $\ge 2$ consecutive struggling sessions occur.
   - **Gentle Trim:** If the user explicitly requests `Shorter` with Focus $\le 3$, trims by $\lceil \text{step}/2 \rceil$.
   - **Bounds:** Always clamped strictly within `[MinFocusMinutes, MaxFocusMinutes]`.
4. **Break Calibration:** Recommends a Long Break every `SessionsBeforeLongBreak` completed sessions today; otherwise recommends a Short Break with a `+2 min` recovery bonus after high-difficulty ($\ge 4$) or long ($\ge 45$ min) focus sessions.

---

## Quick User Guide

1. **Create an Account:** Visit `/account/register` to create your private local account.
2. **Complete Onboarding:** Pick your study purpose, adjust your starting pace and theme (or skip to use balanced 25/5 defaults).
3. **Add Study Tasks (Optional):** Visit **Tasks** (`/tasks`) to organize subjects and study goals, then click **Focus** on any task to launch immediately.
4. **Focus Without Distractions:** On **Focus** (`/`), accept FOCAL's adaptive recommendation or override the duration, then click **Start Focus Session**. Use **Fullscreen**, **Pause/Resume**, or **End Session** (with confirmation).
5. **Reflect & Take a Break:** After finishing, submit the optional 4-question reflection to calibrate your next interval, then start your recommended Short or Long Break.
6. **Review & Tune:** Visit **History** (`/history`) to review past sessions and rationales, or **Settings** (`/settings`) to tune bounds, adaptation pace, theme, and notifications.

---

## Known Limitations

- **Browser Security Boundaries:** As a standard web application, FOCAL cannot block other desktop applications or external browser tabs without native OS software or browser extensions. Distraction management is provided through distraction-free UI, Fullscreen mode, and optional browser notifications.
- **Target Framework:** Built on `.NET 10` (`net10.0`) to match the host machine's installed `.NET 10.0.400` SDK and `Microsoft.AspNetCore.App 10.0.11` runtime.
- **Audio Autoplay:** Browser autoplay policies may mute the synthesized Web Audio completion chime if the tab has not received prior user interaction.
- **Local SQLite Concurrency:** SQLite with WAL mode is well-suited for personal and small-group deployments; high-concurrency multi-tenant hosting would benefit from PostgreSQL or SQL Server via EF Core.
