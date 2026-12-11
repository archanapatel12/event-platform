# EventPlatform: Event Management & Registration Platform

Take-home assignment for Addon Shareware Private Limited. Organizations sign up, create events, build a public landing page without code, design their own registration form, set ticket categories with seat limits, publish a shareable link, and manage participants (search, filter, CSV export) from a dashboard. Registration is free, so there is no payment gateway.

## Tech stack and why

| Layer | Choice | Why |
|---|---|---|
| Web framework | ASP.NET Core 8 MVC (Razor views) | Server-rendered pages are fast and SEO-friendly for public event pages, and one project keeps API, views and auth together. |
| Data access | Entity Framework Core 8 | Typed queries, relationships and cascade rules in code. |
| Database | PostgreSQL (Npgsql) | The schema is relational (organizations, events, tickets, registrations) and needs transactions for seat limits. Postgres also gives `jsonb` for flexible form answers and has free hosting (Neon, Supabase, Render). |
| Auth | Cookie authentication + ASP.NET `PasswordHasher` (PBKDF2) | Built in, HttpOnly cookies, hashed and salted passwords. |
| UI | Bootstrap 5 + a small custom stylesheet | Responsive with little code. |
| Email | MailKit (SMTP) | Works with Mailtrap, Gmail SMTP, SendGrid SMTP. Falls back to logging when SMTP is not configured. |
| Files | Local `wwwroot/uploads` behind a `FileStorage` class | Simple. Swap the class for Cloudinary or S3 without touching controllers. |
| QR codes | QRCoder | Pure managed library. |

## Run it locally

Requirements: .NET 8 SDK (a newer SDK also works) and PostgreSQL 13+.

```bash
# 1. create an empty database
createdb eventplatform            # or use pgAdmin / any client

# 2. set your connection string (pick one)
dotnet user-secrets set "ConnectionStrings:Default" "Host=localhost;Port=5432;Database=eventplatform;Username=postgres;Password=YOUR_PASSWORD"
#    or edit appsettings.json, or export ConnectionStrings__Default (see .env.example)

# 3. run
dotnet run
```

Open http://localhost:5080. Tables are created automatically on first start and a demo organization with a published sample event is added (set `Seed:DemoData=false` to skip).

Optional email: set the `Smtp__*` values from `.env.example` (a Mailtrap sandbox works). Without them, confirmation emails are written to the console log instead.

### Environment variables

See `.env.example`. .NET reads them as environment variables (`__` separates nested keys). Real secrets are never committed: `appsettings.Development.json`, `.env` and `wwwroot/uploads/*` are in `.gitignore`.

## Test credentials

| Account | Email | Password |
|---|---|---|
| Demo organization | `demo@example.com` | `Demo@12345` |

The demo organization owns a published event at `/event/techfest-<year>` (see the dashboard for the exact link). Create a second organization to check that data is isolated between organizations.

## Features

### Completed (Core modules 1 to 9)
1. **Organization registration and authentication**: sign-up (name, email, phone, password, logo, description), login, logout, per-organization dashboard. Passwords are hashed. Access control is enforced on the server (see Security).
2. **Dashboard**: total events, active events, total registrations, upcoming and past events, recent registrations, quick "Create event".
3. **Event creation**: name, description, category, date, start/end time, venue or online, organizer and contact details, banner and logo. Guided flow: create the basics, then a setup checklist (details, page, form, tickets, publish).
4. **Landing page builder**: two templates (Classic, Modern), colours, fonts, heading, tagline, highlights, banner. Seven section types (About, Schedule, Speakers, Sponsors, Venue, FAQ, Contact) that can be added, edited, hidden, removed and reordered with up/down buttons. Optional image per section. Preview before publishing.
5. **Dynamic registration form builder**: field types short text, long text, email, phone, number, dropdown, radio, checkbox, date. Required or optional, custom options, min/max length or number range, quick-add presets (college, branch, year, company, designation, age, gender, address). The form appears on the public page automatically.
6. **Ticket categories and capacity**: any number of categories with quantities, an overall maximum, registration start and end. Remaining seats are shown publicly. Registration stops automatically when seats run out or the end date passes.
7. **Publishing and public link**: readable unique URL (`/event/techfest-2027`), publish, unpublish, close and reopen registrations, cancel, delete.
8. **Participant registration**: all answers saved, unique registration ID, ticket category stored, confirmation page, confirmation email.
9. **Event management dashboard**: totals, per-category counts, seats remaining, 14-day registrations chart; participant list with details, search (name, email, phone, ID), filters (ticket category, date range), pagination and CSV export.

### Bonus items included
Two landing-page templates, QR-code ticket page (print or save as PDF), registrations-over-time chart, custom validation rules (min/max length and number range).

### Skipped
Admin panel (module 10), drag-and-drop reordering (up/down buttons instead), file-upload form fields, multiple event images and promo video, automated tests.

## Database schema

```mermaid
erDiagram
    Organization ||--o{ Event : owns
    Event ||--o{ EventSection : has
    Event ||--o{ FormField : has
    Event ||--o{ TicketCategory : has
    Event ||--o{ Registration : receives
    TicketCategory ||--o{ Registration : "chosen in"

    Organization { int Id PK
      string Name
      string Email UK
      string Phone
      string PasswordHash
      string LogoPath
      string Description
      bool IsActive }
    Event { int Id PK
      int OrganizationId FK
      string Name
      string Slug UK
      string Description
      string Category
      date EventDate
      time StartTime
      time EndTime
      bool IsOnline
      string Venue
      string Status "Draft|Published|Closed|Cancelled"
      int MaxRegistrations
      datetime RegStart
      datetime RegEnd
      string Template
      string PrimaryColor
      string FontFamily }
    EventSection { int Id PK
      int EventId FK
      string Type
      string Title
      string Content
      string ImagePath
      bool IsVisible
      int SortOrder }
    FormField { int Id PK
      int EventId FK
      string Label
      string FieldType
      bool IsRequired
      string Options
      int MinValue
      int MaxValue
      int SortOrder }
    TicketCategory { int Id PK
      int EventId FK
      string Name
      int Quantity
      int SortOrder }
    Registration { int Id PK
      int EventId FK
      int TicketCategoryId FK
      string Code UK
      string Name
      string Email
      string Phone
      jsonb AnswersJson
      datetime CreatedAt }
```

Design notes:
- **Form answers are stored as `jsonb`** with the field label snapshotted next to each answer. Organizers can edit or delete form fields later without corrupting old registrations, and no schema change is needed per event. Name, email and phone are real columns so they can be searched and indexed.
- **Section content is plain text with a tiny `a | b | c` line format** (for example `10:00 AM | Keynote | Opening talk`). It keeps the builder simple and the data easy to query and edit.
- Deleting an event cascades to its sections, fields, tickets and registrations. A ticket category that already has registrations cannot be deleted on its own.

## Security and data handling
- **Server-side access control**: every organizer controller derives from `OrgController`, whose `OwnedEvents` query always filters by the logged-in organization id. Child records (sections, participants) are looked up through the same ownership check. Requesting another organization's event returns 404.
- Passwords hashed with ASP.NET Identity `PasswordHasher`. Generic "invalid email or password" message. Cookie is HttpOnly, SameSite=Lax. A deactivated or deleted organization is signed out on its next request.
- CSRF: anti-forgery tokens required on every POST.
- Input validation on client (HTML5 and jQuery validation) and server (data annotations plus `FieldValidator` for dynamic fields). All output is HTML-encoded by Razor; colours and fonts are validated or whitelisted before being written into CSS.
- Uploads: extension, content-type and size checks; files get random names; SVG is not allowed.
- CSV export neutralises spreadsheet formulas (cells starting with `=`, `+`, `-`, `@`).
- Seat limits are enforced in a database transaction that locks the event row (`SELECT ... FOR UPDATE`), so two people cannot take the last seat.
- No secrets in the repository.

## Assumptions
- Full name, email and ticket category are always collected. The organizer configures everything else. Phone is read from the first Phone-type field.
- One registration per email per event. One ticket per registration.
- All event times are treated as IST (Asia/Kolkata) wall-clock times, regardless of server time zone.
- "Active events" on the dashboard means published and not yet past.
- Draft events are not public. Closed events stay visible with registration disabled. Cancelled events show a cancelled notice.
- The online join link is shown only after registration (confirmation page), not on the public page.
- Tables are created with `EnsureCreated()` at startup for simple setup. For a production system with evolving schemas, switch to EF Core migrations (`dotnet ef migrations add Initial`).

## Known issues and limitations
- Uploaded images are stored on local disk. Free hosts with ephemeral disks lose them on redeploy. Swap `FileStorage` for Cloudinary or S3 for production.
- Confirmation emails are sent in the background without retry.
- No automated tests yet.
- No rate limiting or account lockout on login.
- Registration IDs and tickets are accessible to anyone who has the unguessable code (the code is the credential).
- Targets .NET 8, which reached end of support in November 2026; upgrading the target framework and packages to .NET 10 is a one-line change in the `.csproj` plus package versions.

## Deployment (Render example)
1. Create a free PostgreSQL database (Neon, Supabase or Render) and copy its connection URL.
2. Push this repo to GitHub. On Render create a **Web Service** from the repo, runtime **Docker** (a `Dockerfile` is included).
3. Add environment variables: `ConnectionStrings__Default` (a `postgres://...` URL works), optionally `Smtp__*`.
4. Deploy. The app creates tables and demo data on first start.

## Code tour (where to look in the interview)
- `Controllers/OrgController.cs`: ownership-checked event queries.
- `Controllers/PublicController.cs`: public page, registration POST, transaction and seat locking, QR.
- `Services/Registration.cs`: seat calculation and the single `GetState` rule for open/closed/sold out.
- `Services/FieldValidator.cs`: server-side validation of dynamic fields.
- `Controllers/BuilderController.cs`, `FormBuilderController.cs`, `TicketsController.cs`: the three builders.
- `Views/Public/Landing.cshtml` and `_Section.cshtml`: how sections, theme and the dynamic form render.
- `Data/AppDbContext.cs`: relationships, indexes, jsonb column.
