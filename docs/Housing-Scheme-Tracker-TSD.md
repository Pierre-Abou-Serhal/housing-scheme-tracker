# Housing Scheme Tracker — Technical Specification Document (TSD)

| Item | Detail |
|---|---|
| Document | Technical Specification Document |
| Version | 1.8 |
| Date | 28 November 2026 |
| Status | **Final — approved** |
| Based on | [Housing-Scheme-Tracker-BRD.md](Housing-Scheme-Tracker-BRD.md) v1.5, [Housing-Scheme-Tracker-FSD.md](Housing-Scheme-Tracker-FSD.md) v1.3 and [Housing-Scheme-Tracker-UI-Style-Guide.md](Housing-Scheme-Tracker-UI-Style-Guide.md) v1.1 |

### Change log

| Version | Date | Change |
|---|---|---|
| 1.0 | 27 November 2026 | First draft for review. |
| 1.1 | 28 November 2026 | Backend layers changed to API → bal → dal, with a shared common project. Separate backend and frontend projects in the monorepo. One root Compose file and one `.env`. Serilog log files mounted at `./logs/api`. Swagger UI at `/api/docs`. Releases run on every push to `main` with automatic versions and no approval. Removed backups, end-to-end tests, performance tests, coverage targets and OpenTelemetry export. Organisation-isolation tests cover key API flows. |
| 1.2 | 28 November 2026 | Backend and frontend folder structures set from the agreed blueprints (§3.2, §3.3), with RestoreUserDialog.tsx and eslint.config.js added. Frontend tests sit next to the code. `TreatWarningsAsErrors` removed: warnings no longer fail the build. |
| 1.3 | 28 November 2026 | Technical decisions (§12) approved. Document finalised. |
| 1.4 | 28 November 2026 | Frontend styling now follows the UI Style Guide v1.1 (§2.3, §3.1, §3.3). |
| 1.5 | 28 November 2026 | Logs changed from compact JSON to readable text (`api-.log`). Successful health probes logged at Debug. Optional request/response payload logging with secrets masked (`Logging__LogPayloads`, `Logging__PayloadMaxBytes`) (§5.7, §6.1, §6.2, §8.4, T-15). |
| 1.6 | 28 November 2026 | CI/CD implemented (§9): images also tagged `latest`; SSH user from the `PROD_SSH_USER` secret (port optional); GHCR sign-in with the run's `GITHUB_TOKEN` instead of a token stored on the VPS; readiness checked with `--healthcheck ready` inside the API container; image build argument renamed `APP_VERSION`; `.env` owned by the deploy user; set-up guide in `deploy/README.md` (§3.1, §5.7, §8.1, §9.2, §9.3, T-13). |
| 1.7 | 28 November 2026 | The first release's Trivy scan found fixable HIGH/CRITICAL issues in the web image (nginx 1.27, Alpine 3.21). Web image moved to `nginx-unprivileged:1.31-alpine` (mainline; no patched 1.30 image was published) with `apk upgrade` in the runtime stage. Image builds always pull the newest base images (§8.2, §9.2). |
| 1.8 | 28 November 2026 | Sign-in and tenancy implemented. Forwarded-headers setting renamed `ForwardedHeaders__KnownNetworks` and trusts Docker's private ranges (§5.5, §8.4). Local development uses unprefixed cookie names over plain HTTP (§5.1). Data Protection keys are stored unencrypted in MongoDB (§4.2). |

---

## 1. Introduction

### 1.1 Purpose

This document describes **how Housing Scheme Tracker is built, run and deployed**: technology stack, architecture, code structure, database design, security, tracing and logging, testing, and the CI/CD pipeline.

It implements the behaviour in the FSD. It does not change that behaviour. Where this document refers to FSD sections (for example FSD §4.3), the FSD is the authority on *what* happens; this document says *how*.

### 1.2 Technology stack

| Layer | Technology |
|---|---|
| Backend | **ASP.NET Core 10** Web API (C# 14, .NET 10 LTS), using controllers |
| API documentation | **Swagger UI** (Swashbuckle) at `/api/docs` |
| Database | **MongoDB 8.0**, self-hosted in a Docker container, run as a single-node replica set |
| Database access | Official **MongoDB C# driver** (`MongoDB.Driver` 3.x) |
| Frontend | **React 19 + TypeScript**, built with **Vite**, served as static files by **nginx** |
| Reverse proxy | **Caddy 2**: TLS with automatic Let's Encrypt certificates, and routing to the web and API containers |
| Packaging | Docker images: `api` and `web` |
| Image registry | GitHub Container Registry (**GHCR**) |
| CI/CD | **GitHub Actions** |
| Hosting | One Linux VPS running **Docker Compose**, deployed over SSH |
| Environments | **Local** (developer machines) and **Production** |

### 1.3 Out of scope for this project

- Backups of any kind (scheduled, manual, pre-deploy or off-VPS). See BRD NFR-8 v1.5.
- End-to-end (browser) tests and performance tests.
- Code coverage targets.
- Exporting traces or metrics to an external service (OpenTelemetry export).
- Zero-downtime deployment (§9.4).

---

## 2. Architecture

### 2.1 Runtime view

```
                       Internet (HTTPS 443, HTTP 80 → redirect)
                                     │
                         ┌───────────▼───────────┐
                         │   proxy  (Caddy 2)    │  TLS, HSTS, routing
                         └─────┬───────────┬─────┘
                  /api/*  and  │           │  everything else
                  /health/*    │           │
               ┌───────────────▼──┐   ┌────▼─────────────────┐
               │ api (ASP.NET 10) │   │ web (nginx + React)  │
               │  port 8080       │   │  port 8080           │
               │  /logs ──► ./logs/api on the host           │
               └────────┬─────────┘   └──────────────────────┘
                        │ mongodb://  (internal network)
               ┌────────▼─────────┐
               │ mongo (8.0, rs0) │  volume: mongo-data
               └──────────────────┘
```

- The browser sees **one origin**, for example `https://app.example.com`. The React app calls `/api/v1/...` on the same origin, so there is **no CORS** and the session cookie never has to be sent across sites.
- Only the proxy publishes ports to the internet (80 and 443). `api` and `web` are on an internal Docker network. MongoDB is published on `127.0.0.1:27017` only, so it can be reached from the VPS itself (or a developer's machine) but never from the internet (§8.3).
- `/health/*` is blocked from the internet by a Caddy rule. It is reachable from inside the Docker network and from the VPS itself.
- Swagger UI (`/api/docs`) is routed to the API like any other `/api/*` path (§7.2).

### 2.2 Backend layers

The backend follows the same four-project structure as the `service-provider-backend` reference project:

```
housing-scheme-tracker-backend (API)
        │
        ▼
housing-scheme-tracker-bal (business access layer)
        │
        ▼
housing-scheme-tracker-dal (data access layer)

housing-scheme-tracker-common  ◄── referenced by API, bal and dal
```

| Project | SDK | Responsibility | References |
|---|---|---|---|
| `housing-scheme-tracker-backend` | `Microsoft.NET.Sdk.Web` | **API layer.** `Program.cs`, controllers (thin: read the request, call a bal service, return the response), cookie authentication, authorisation policies, CSRF, the trace-ID middleware, the error-handling middleware, Swagger UI, health checks, rate limiting, Serilog set-up, and composition of dependency injection. | common, bal |
| `housing-scheme-tracker-bal` | `Microsoft.NET.Sdk` + `FrameworkReference Microsoft.AspNetCore.App` | **Business access layer.** One `*Service` class per area (`SchemeService`, `UserService`, `AuthService`, `DashboardService`, `ExportService`, `AuditService`, `OperatorService`). All business rules: validation (FSD §4.1), calculations (`SchemeMetricsCalculator`, FSD §4.2), status changes (`SchemeStatusMachine`, FSD §4.3), password rules and hashing, lockout, temporary passwords, the last-Admin and restore rules, and the CSV writer. Interfaces for services the API provides: `ICurrentUser`, `IRequestContext`. `DependencyInjection.cs` registers the layer. | dal (and common through it) |
| `housing-scheme-tracker-dal` | `Microsoft.NET.Sdk` | **Data access layer.** MongoDB documents, one `*Store` class per collection (`SchemeStore`, `UserStore`, `OrganisationStore`, `AuditEventStore`), a `Dal` helper class that wraps the MongoDB client and runs transactions, index creation, migrations, and Data Protection key storage. **No business rules.** `DependencyInjection.cs` registers the layer. | common |
| `housing-scheme-tracker-common` | `Microsoft.NET.Sdk` | **Shared by two or more layers.** Enums (`SchemeStatus`, `Tenure`, `Role`, `UserState`, `AuditAction`), request and response types (the API's JSON shapes, FSD §10), exceptions (`AppException` and one subclass per FSD error code), constants (error codes, validation rule IDs, limits), and settings classes bound from configuration (`MongoSettings`, `AuthSettings`, `RateLimitSettings`, `OperatorSettings`, `LoggingSettings`, `ForwardedHeadersSettings`). No dependencies on other projects. | — |

**Rules between layers**

- Controllers never call a store directly. They only call bal services.
- bal services never return dal documents to the API. They map them to common response types.
- dal stores never decide anything a user could see as a business rule. For example, `SchemeStore` saves the `metrics` it is given; it does not calculate them.
- bal services get the user's organisation from `ICurrentUser` (implemented in the API layer from the session) and never from the request body or URL (§5.6).

**Conventions** (as in the reference project):

- Project folders and assemblies in kebab case. Root namespaces in snake case (for example `housing_scheme_tracker_bal`), and `Common` for the common project.
- Nullable reference types and implicit usings enabled. Classes are `sealed` unless designed for inheritance. Primary constructors for dependency injection.

### 2.3 Frontend structure

| Concern | Choice |
|---|---|
| Routing | React Router 7. Page addresses as in FSD §2.2. Pipeline search, filter, sort and page live in the query string (FSD §5.4). |
| Server data | TanStack Query: caching, refetch after changes, loading and error states. |
| API client | Types generated from the API's OpenAPI document with `openapi-typescript` (`npm run gen:api`). Calls made with `openapi-fetch`. The release workflow checks that the generated file is up to date (§9.2). |
| Forms | React Hook Form with Zod schemas mirroring FSD §4.1. The server remains the final check. |
| UI components | MUI (Material UI) 7, chosen for its accessible components (dialogs, menus, focus handling). Colours, typography (Inter, bundled with `@fontsource/inter`), spacing and component styling follow the **[UI Style Guide](Housing-Scheme-Tracker-UI-Style-Guide.md)**, implemented in `src/theme.ts` (§3.3). |
| Charts | Recharts, using the tenure colours in UI Style Guide §2.5, with a "Show as table" option (FSD §5.3). |
| Money in the browser | `decimal.js` for the live totals on the scheme form, so the preview matches the server's exact decimal results. Display uses `Intl.NumberFormat('en-GB', { style: 'currency', currency: 'GBP' })`. |
| Dates | Displayed in `Europe/London` with `Intl.DateTimeFormat('en-GB')`. |
| Session expiry | Any `401 UNAUTHENTICATED` response sends the user to `/sign-in?returnUrl=…` with message M-04. |
| Trace reference | The API client reads `X-Trace-Id` from every response. Error messages M-19 and M-12 show it with a Copy button (FSD §10.1.1). |
| Configuration | **None in this version.** No `.env` file. The app always calls the API on its own origin at `/api/v1`. In local development, Vite's dev-server proxy (in `vite.config.ts`) forwards `/api` to the API. |

---

## 3. Repository structure

One Git repository (monorepo) holding **two separate projects**: the backend and the frontend. Each can be built, tested and run on its own.

### 3.1 Repository root

```
/
├─ housing-scheme-tracker-backend/           (§3.2)
├─ housing-scheme-tracker-frontend/          (§3.3)
├─ docker-compose.yml                        (all services: local and production)
├─ Caddyfile
├─ mongo/
│  └─ init-replica-set.js
├─ .env.example                              (template for the one .env file; the real .env is never committed)
├─ logs/                                     (created at run time; git-ignored)
│  └─ api/                                   (Serilog log files from the api container)
├─ .github/workflows/
│  └─ release.yml                            (release and deploy, §9)
├─ deploy/
│  └─ README.md                              (one-time VPS and secrets set-up, operations guide)
├─ .gitignore                                (includes .env and logs/)
├─ Housing-Scheme-Tracker-BRD.md
├─ Housing-Scheme-Tracker-FSD.md
├─ Housing-Scheme-Tracker-UI-Style-Guide.md
└─ Housing-Scheme-Tracker-TSD.md
```

**How to read the trees below:** the **folder structure is fixed**. Every file listed must exist. Other files may be added inside these folders when needed, for example more test classes in the test projects, or chart and temporary-password components in `components/shared/`.

### 3.2 Backend

```
housing-scheme-tracker-backend/
├── housing-scheme-tracker-backend.sln
├── Directory.Build.props                   # Shared build settings (see below)
├── .dockerignore
│
├── housing-scheme-tracker-backend/           # ASP.NET API
│   ├── Controllers/
│   │   ├── BaseApiController.cs
│   │   ├── AuthController.cs
│   │   ├── SchemesController.cs
│   │   ├── DashboardController.cs
│   │   ├── ExportController.cs
│   │   ├── UsersController.cs
│   │   ├── AuditController.cs
│   │   └── OperatorController.cs
│   ├── Middleware/
│   │   ├── TraceIdMiddleware.cs
│   │   └── ErrorHandlingMiddleware.cs
│   ├── Security/                           # Cookies, policies, CSRF, operator key
│   ├── RequestContext/                     # HTTP implementations of BAL interfaces
│   ├── OpenApi/                            # Swagger UI and OpenAPI configuration
│   ├── Program.cs
│   ├── appsettings.json
│   ├── housing-scheme-tracker-backend.csproj
│   └── Dockerfile
│
├── housing-scheme-tracker-bal/               # Business rules
│   ├── Services/
│   │   ├── AuthService.cs
│   │   ├── SchemeService.cs
│   │   ├── DashboardService.cs
│   │   ├── ExportService.cs
│   │   ├── UserService.cs
│   │   ├── AuditService.cs
│   │   └── OperatorService.cs
│   ├── Schemes/
│   │   ├── SchemeMetricsCalculator.cs
│   │   └── SchemeStatusMachine.cs
│   ├── Validation/
│   ├── Users/                              # Password rules and account lifecycle
│   ├── Export/
│   │   └── CsvWriter.cs
│   ├── Abstractions/
│   │   ├── ICurrentUser.cs
│   │   └── IRequestContext.cs
│   ├── DependencyInjection.cs
│   └── housing-scheme-tracker-bal.csproj
│
├── housing-scheme-tracker-dal/               # MongoDB access
│   ├── Documents/
│   │   ├── SchemeDocument.cs
│   │   ├── UserDocument.cs
│   │   ├── OrganisationDocument.cs
│   │   └── AuditEventDocument.cs
│   ├── Stores/
│   │   ├── SchemeStore.cs
│   │   ├── UserStore.cs
│   │   ├── OrganisationStore.cs
│   │   └── AuditEventStore.cs
│   ├── Indexes/
│   │   └── IndexInitializer.cs
│   ├── Migrations/
│   ├── DataProtection/                     # Persistence of cookie encryption keys
│   ├── Dal.cs                              # MongoDB client and transactions
│   ├── DependencyInjection.cs
│   └── housing-scheme-tracker-dal.csproj
│
├── housing-scheme-tracker-common/            # Shared contracts and types
│   ├── Contracts/                          # Request and response DTOs by API area
│   ├── Enums/                              # SchemeStatus, Tenure, Role, etc.
│   ├── Exceptions/
│   ├── Constants/                          # Error codes, validation rule IDs, limits
│   ├── Settings/                           # MongoSettings, AuthSettings, etc.
│   ├── Serialization/                      # Money and percentage JSON converters
│   └── housing-scheme-tracker-common.csproj
│
└── tests/
    ├── housing-scheme-tracker-bal-tests/
    │   ├── SchemeMetricsCalculatorTests.cs
    │   ├── SchemeStatusMachineTests.cs
    │   ├── SchemeServiceTests.cs
    │   └── housing-scheme-tracker-bal-tests.csproj
    └── housing-scheme-tracker-backend-tests/
        ├── TestApiFactory.cs
        ├── SchemeEndpointsTests.cs
        ├── OrganisationIsolationTests.cs
        ├── AuditTransactionTests.cs
        └── housing-scheme-tracker-backend-tests.csproj
```

**Notes**

- `ExportController` serves `GET /api/v1/schemes/export` (FSD §10.6). The route stays under `/schemes` even though the controller is separate.
- `RequestContext/` holds `HttpCurrentUser` and `HttpRequestContext`, which implement the bal's `ICurrentUser` and `IRequestContext` from the session and `HttpContext.TraceIdentifier`.
- Rate limiting, health checks and Serilog are set up in `Program.cs`.
- **`Directory.Build.props`** sets the target framework (`net10.0`), `Nullable` and `ImplicitUsings` to `enable`, and turns on the .NET analysers. It does **not** set `TreatWarningsAsErrors`, so warnings keep the default behaviour: they are reported but do not fail the build.
- Test classes beyond those listed go in the same two projects. Examples: `ValidationTests.cs`, `PasswordRulesTests.cs`, `UserServiceTests.cs` and `CsvWriterTests.cs` in the bal tests; `TraceIdTests.cs`, `SessionTests.cs`, `UserEndpointsTests.cs` and `AuthorisationPolicyTests.cs` in the backend tests.

### 3.3 Frontend

```
housing-scheme-tracker-frontend/
├── public/
├── src/
│   ├── assets/
│   ├── components/
│   │   ├── layout/
│   │   │   └── AppLayout.tsx
│   │   ├── schemes/
│   │   │   ├── SchemeForm.tsx
│   │   │   ├── schemeSchema.ts
│   │   │   ├── ChangeStatusDialog.tsx
│   │   │   ├── DeleteSchemeDialog.tsx
│   │   │   └── SchemeHistoryTab.tsx
│   │   ├── users/
│   │   │   ├── AddUserDialog.tsx
│   │   │   ├── ChangeRoleDialog.tsx
│   │   │   ├── ResetPasswordDialog.tsx
│   │   │   ├── RemoveUserDialog.tsx
│   │   │   └── RestoreUserDialog.tsx
│   │   └── shared/
│   ├── hooks/
│   │   ├── useSession.ts
│   │   ├── useSchemes.ts
│   │   └── useUsers.ts
│   ├── pages/
│   │   ├── SignInPage.tsx
│   │   ├── ForcedPasswordChangePage.tsx
│   │   ├── DashboardPage.tsx
│   │   ├── PipelinePage.tsx
│   │   ├── SchemeDetailPage.tsx
│   │   ├── SchemeFormPage.tsx
│   │   ├── UsersPage.tsx
│   │   ├── AuditPage.tsx
│   │   └── ProfilePage.tsx
│   ├── services/
│   │   ├── apiClient.ts
│   │   ├── api.generated.ts
│   │   ├── authService.ts
│   │   ├── dashboardService.ts
│   │   ├── schemeService.ts
│   │   ├── userService.ts
│   │   └── auditService.ts
│   ├── utils/
│   │   ├── formatMoney.ts
│   │   └── formatDate.ts
│   ├── App.tsx
│   ├── main.tsx
│   └── theme.ts
├── index.html
├── package.json
├── package-lock.json
├── tsconfig.json
├── vite.config.ts
├── eslint.config.js
├── nginx.conf
├── Dockerfile
└── .dockerignore
```

**Notes**

| Item | Role |
|---|---|
| `pages/` | One component per screen in FSD §5 (S-01 to S-09). `SchemeFormPage` serves both New and Edit scheme (S-06). |
| `components/` | Dialogs (FSD D-01 to D-07) and parts of pages, grouped by area. `shared/` holds reusable pieces such as the temporary-password panel, charts, status badge, money input and confirm dialog. |
| `schemeSchema.ts` | Zod schema for the scheme form, mirroring FSD §4.1. |
| `services/apiClient.ts` | The `openapi-fetch` client: adds the CSRF header, reads `X-Trace-Id`, and handles `401` (§2.3). |
| `services/api.generated.ts` | Generated by `npm run gen:api` from `/api/docs/v1/swagger.json`. Never edited by hand. |
| `services/*Service.ts` | One module per API area, wrapping the calls to the endpoints. |
| `hooks/` | TanStack Query hooks built on the services. More hooks (for example `useDashboard`, `useAudit`) may be added here. |
| `theme.ts` | MUI theme built from UI Style Guide §7: palette, typography, shape and spacing, plus the exported `tenureColours` and `brandGradient`. Components must take colours from the theme, never hard-coded hex values. |
| `eslint.config.js` | ESLint rules for TypeScript and React, used by the release workflow (§9.2). |
| Tests | Vitest test files sit **next to the code they test**, for example `utils/formatMoney.test.ts` and `components/schemes/SchemeForm.test.tsx`. |

---

## 4. Database design (MongoDB)

### 4.1 General

| Topic | Decision |
|---|---|
| Server | MongoDB 8.0 Community, Docker image `mongo:8.0`, started with `--replSet rs0 --auth`. A single-node replica set is needed for **multi-document transactions** (§4.5). |
| Database name | `hst` |
| Users | `hst_app`: `readWrite` on `hst` only, used by the API. A root user is used only for set-up. |
| IDs | `_id` is a UUID stored as BSON binary subtype 4 (`GuidRepresentation.Standard`). |
| Money | C# `decimal`, stored as **`Decimal128`** (`[BsonRepresentation(BsonType.Decimal128)]`), so values are exact (BRD NFR-7). Never `double`. |
| Dates | Stored as BSON `Date` in UTC. |
| Enums | Stored as strings (for example `"ON_SITE"`), so data stays readable and safe if enum order changes. |
| Field names | camelCase, through a driver `ConventionPack`. |
| Unknown fields | Ignored on read (`IgnoreExtraElements`), so rolling back a release does not fail on newer fields. |
| Write safety | The driver uses `writeConcern: majority` with journaling, so a save is only confirmed to the user once it is on disk (BRD NFR-8). |

### 4.2 Collections

#### `organisations`

```json
{ "_id": UUID, "name": "Acme Homes", "slug": "acme-homes", "createdAt": Date }
```

#### `users`

```json
{
  "_id": UUID, "organisationId": UUID,
  "name": "Sam Patel", "email": "sam@acme-homes.co.uk",
  "role": "EDITOR", "state": "ACTIVE",
  "passwordHash": "…", "securityStamp": "…",
  "mustChangePassword": false, "temporaryPasswordExpiresAt": null,
  "failedSignInCount": 0, "lockedUntil": null,
  "createdAt": Date, "updatedAt": Date
}
```

`securityStamp` is a random value replaced whenever the password changes or is reset, or the user is removed or restored. It is how all of a user's sessions are ended at once (§5.2).

#### `schemes`

The four tenure lines are **embedded** in the scheme document. They are always read and written together, and there are always exactly four.

```json
{
  "_id": UUID, "organisationId": UUID,
  "name": "Riverside Quarter",
  "addressLine1": "12 Wharf Road", "addressLine2": null, "town": "Leeds", "postcode": "LS1 4AP",
  "status": "PLANNING", "onHoldFromStatus": null,
  "tenures": {
    "socialRent":      { "homes": 20, "averageValue": Decimal128("150000.00") },
    "affordableRent":  { "homes": 10, "averageValue": Decimal128("180000.00") },
    "sharedOwnership": { "homes": 15, "averageValue": Decimal128("250000.00") },
    "marketSale":      { "homes": 55, "averageValue": Decimal128("320000.00") }
  },
  "metrics": {
    "totalHomes": 100, "totalGdv": Decimal128("26150000.00"),
    "affordableHomes": 45, "affordableGdv": Decimal128("8550000.00"),
    "affordablePercentHomes": Decimal128("45.0000"),
    "gdv": { "socialRent": Decimal128("3000000.00"), "…": "…" }
  },
  "searchText": "riverside quarter|12 wharf road|leeds|ls14ap|ls1 4ap",
  "version": 3,
  "createdAt": Date, "createdBy": { "id": UUID, "name": "Sam Patel" },
  "updatedAt": Date, "updatedBy": { "id": UUID, "name": "Sam Patel" }
}
```

- `metrics` holds **stored copies of calculated values**, worked out by the bal's `SchemeMetricsCalculator` on every save. They exist so the database can sort and total quickly (FSD §5.4, BRD NFR-4). The bal calculation is always the source of truth: `metrics` is rewritten on every save, and a migration (§4.6) recalculates it if a formula ever changes.
- `searchText` is a lower-case copy of name, address lines, town and postcode, with and without spaces in the postcode. It supports the "any part of the text" search (FSD §5.4) with an escaped, case-insensitive regex.

#### `auditEvents`

Same fields as FSD §3.7, including `traceId`. Insert-only: `AuditEventStore` has no update or delete methods.

#### `dataProtectionKeys`

Holds the ASP.NET Core Data Protection keys that encrypt session cookies and CSRF tokens, so they keep working after the API restarts or is redeployed. The keys themselves are stored unencrypted, like the rest of the database: they are protected by MongoDB authentication and by MongoDB never being reachable from outside the VPS (§2.1). Anyone with database access could forge sessions, so the database credentials must stay secret.

#### `migrations`

One document per data migration that has run (§4.6).

### 4.3 Indexes

Created on API start-up by an idempotent `IndexInitializer` in the dal (`CreateMany` with fixed index names).

| Collection | Index | Purpose |
|---|---|---|
| `organisations` | `{ name: 1 }` unique, collation `{ locale: "en", strength: 2 }` | Unique name, ignoring case. |
| `organisations` | `{ slug: 1 }` unique | Export file names. |
| `users` | `{ email: 1 }` unique | Platform-wide unique sign-in name (FSD §3.3). Email is stored in lower case. |
| `users` | `{ organisationId: 1, state: 1, name: 1 }` | Users screen. |
| `schemes` | `{ organisationId: 1, name: 1 }` unique, collation `{ locale: "en", strength: 2 }` | Name unique within the organisation, ignoring case (FSD V-03). |
| `schemes` | `{ organisationId: 1, status: 1, updatedAt: -1 }` | Default pipeline view. |
| `schemes` | `{ organisationId: 1, status: 1, "metrics.totalGdv": -1 }`, and similar for `metrics.totalHomes`, `metrics.affordablePercentHomes` | Sorting by figures. |
| `auditEvents` | `{ organisationId: 1, entityType: 1, entityId: 1, occurredAt: -1 }` | Scheme history. |
| `auditEvents` | `{ organisationId: 1, entityType: 1, action: 1, occurredAt: -1 }` | Deleted schemes and user activity (FSD §5.10). |
| `auditEvents` | `{ traceId: 1 }` | Finding the events caused by a request. |

Queries that rely on the case-insensitive indexes pass the same collation, so the index is used.

### 4.4 Key queries

| Need | How |
|---|---|
| Pipeline page | `Find` with filter `{ organisationId, status: { $in: [...] }, searchText: { $regex: <escaped q>, $options: "i" } }`, sort, `Skip` and `Limit`, plus a projection of the summary fields only. |
| Pipeline totals (FSD §5.4, FR-5.9, FR-5.10) | One aggregation on the same filter: `$group` by `status`, summing `tenures.*.homes` and `metrics.gdv.*`. `$sum` on `Decimal128` values is exact. The bal adds the status groups together and works out percentages in C# `decimal` (FSD §4.2). The page and the totals run in parallel. |
| Dashboard | One aggregation with `$group` by status, with Dropped left out (FSD §5.3). Headline figures are derived from the active-status groups in the bal. |
| CSV export | `Find` with the same filter and sort, streamed with a cursor straight into the CSV writer, so memory use stays flat whatever the size. |
| Scheme history | `Find` on `auditEvents` by `{ organisationId, entityType: "SCHEME", entityId }` with paging. |

### 4.5 Writes, transactions and conflicts

Every change to a scheme or user **and** its audit event are written in **one transaction**. The bal service calls `Dal.RunInTransactionAsync(...)`, which uses `IClientSessionHandle.WithTransactionAsync`. A change is therefore never saved without its history, or the other way round (BRD FR-7.1).

**Conflicting edits (FSD §4.5)** use a conditional update in `SchemeStore`:

```
UpdateOne(
  filter: { _id: id, organisationId: org, version: expectedVersion },
  update: { $set: { ...new fields, metrics, searchText, updatedAt, updatedBy }, $inc: { version: 1 } })
```

If nothing matched, a second read with `{ _id, organisationId }` decides the result: the document exists → `VERSION_CONFLICT`; it doesn't → `NOT_FOUND`. Deletes use the same version filter.

**Duplicate names and emails**: the unique index is the final check. The dal turns a duplicate-key error (code 11000) into `DuplicateNameException` or `DuplicateEmailException` from common. A friendly check runs in the bal before saving too, but the index protects against two saves at the same moment.

**Sign-in failures** are counted with an atomic `$inc` on `failedSignInCount`, and the lock is set in the same update when the count reaches 5 (FSD §4.6).

### 4.6 Migrations

- **Indexes** are created on start-up (§4.3).
- **Data changes** (for example a new field, or recalculating `metrics`) are classes in the dal implementing `IMigration`, each with a number and a name. On start-up the API runs, in order, every migration not yet recorded in the `migrations` collection, and records each one when it finishes. Migrations must be safe to run twice.
- Only one API instance runs migrations, protected by a lock document in `migrations`. In this version there is only ever one API container.
- Because there are no backups (§1.3), a migration must never delete or overwrite data in a way that cannot be undone. A migration that changes existing fields writes the new field alongside the old one, and the old field is removed only in a later release.

---

## 5. Security

### 5.1 Authentication

| Item | Implementation |
|---|---|
| Mechanism | ASP.NET Core **cookie authentication**. No JWTs in the browser. |
| Cookie | Name `__Host-hst-session`; `HttpOnly`, `Secure`, `SameSite=Lax` (as in FSD §10.1), `Path=/`, no `Domain`. The CSRF cookie is `__Host-hst-csrf` (`SameSite=Strict`). In local development, which runs over plain HTTP through the Vite dev server, browsers refuse `__Host-` cookies, so the names drop the prefix and `Secure` follows the request. |
| Session length | `ExpireTimeSpan` 30 minutes with `SlidingExpiration = true` (FSD §4.6). |
| API behaviour | Redirects to a login page are switched off. Unauthenticated calls return `401` with the FSD error body. |
| Password hashing | ASP.NET Core Identity's `PasswordHasher<T>` (PBKDF2 with HMAC-SHA512, 100,000 iterations, random salt), used in the bal on its own, without the full Identity framework. If the hasher reports that a hash needs upgrading, it is re-hashed at the next sign-in. |
| Temporary passwords | 16 characters from a set without easily confused characters (FSD §4.6), generated with `RandomNumberGenerator.GetItems`. Only the hash is stored. |
| Brute-force protection | Account lockout (FSD §4.6) **plus** ASP.NET Core rate limiting on `POST /auth/sign-in`: 10 requests per minute per IP address. |
| Operator API | A separate authentication scheme. `Authorization: Bearer <key>` is compared, in constant time, with a SHA-256 hash of the key held in configuration (`Operator__ApiKeyHash`). Operator endpoints accept only this scheme, and user endpoints never accept it. |

### 5.2 Ending sessions and applying role changes

The cookie holds the user ID, organisation ID and `securityStamp`. On every request, `CookieAuthenticationEvents.OnValidatePrincipal` loads the user (by `_id`, with a small projection):

- user missing, `REMOVED`, or stamp different → the session is rejected (`401`). This ends all sessions after a password reset, password change, removal or restore (FSD §4.6);
- role different from the cookie → the principal is rebuilt with the new role, so a role change applies from the next request (FSD §4.6);
- `mustChangePassword` set → only the endpoints marked `[AllowWhilePasswordChangeRequired]` are allowed (FSD §10.3). Others return `PASSWORD_CHANGE_REQUIRED`.

When a user changes their own password, a new stamp is written and **their current cookie is re-issued** with it, so only their other sessions end.

### 5.3 Authorisation

- Policies `RequireAdmin`, `RequireEditor` (Admin or Editor) and `RequireSignedIn` match the table in FSD §9, and are applied to every controller action. A test fails the build if any action has no policy or explicit `[AllowAnonymous]`.
- bal services check the role again. The interface hiding buttons is never relied on (BRD FR-1.7).

### 5.4 CSRF

- ASP.NET Core **antiforgery**, header name `X-CSRF-Token`. The token is returned by sign-in and `GET /auth/me` (FSD §10.1).
- Required on every `POST`, `PUT`, `PATCH` and `DELETE` except sign-in and the operator API, which does not use cookies.
- `SameSite=Lax` on the session cookie adds a second layer of protection.

### 5.5 Transport and headers

| Where | Setting |
|---|---|
| Caddy | HTTPS with automatic Let's Encrypt certificates. HTTP redirects to HTTPS. `Strict-Transport-Security: max-age=31536000; includeSubDomains`. |
| nginx (web) | `Content-Security-Policy: default-src 'self'; img-src 'self' data:; style-src 'self' 'unsafe-inline'; frame-ancestors 'none'; base-uri 'self'; form-action 'self'`, `X-Content-Type-Options: nosniff`, `Referrer-Policy: same-origin`, `Permissions-Policy` that turns off camera, microphone and location. `style-src 'unsafe-inline'` is needed by MUI's runtime styles. |
| API | `X-Content-Type-Options: nosniff` and `Cache-Control: no-store` on all API responses. The response that contains a temporary password is never cached (FSD §10.7). |
| API (Swagger UI) | Pages under `/api/docs` get their own Content-Security-Policy that allows the Swagger UI scripts and styles served by the API. All other API responses keep the strict defaults. |
| API | ASP.NET Core forwarded-headers middleware trusts `X-Forwarded-For` and `X-Forwarded-Proto` only from Docker's private address ranges (`ForwardedHeaders__KnownNetworks`), whatever subnet Docker picks; the API port is never published, so only Caddy can reach it. This gives correct client IP addresses (rate limiting, logs) and lets the API see that the browser used HTTPS, which the `Secure` CSRF cookie requires. |

### 5.6 Organisation isolation (BRD NFR-2)

- Every store method takes the organisation ID as a required parameter, and the bal always passes it from `ICurrentUser`. Stores add `organisationId` to every filter and offer **no** method that queries without it, except the operator and sign-in paths, which are reviewed separately.
- Requests for another organisation's data return `404` (FSD §4.8).
- Integration tests create two organisations and check, for **key API flows**, that Organisation B's data is never returned to, or changed by, Organisation A. The key flows are:
  - pipeline list and search, and the pipeline totals;
  - get, update, change status and delete a scheme;
  - scheme history;
  - CSV export;
  - dashboard;
  - list users, change a role, reset a password, remove and restore a user.

### 5.7 Secrets and data

| Item | Implementation |
|---|---|
| Configuration and secrets | **One `.env` file** next to the root `docker-compose.yml` (§8.4). In production it lives at `/opt/hst/.env` (owner: the deploy user, which updates `HST_VERSION` on each deploy; permissions `600`). It is never committed. `.env.example` lists every variable without real values. GitHub Actions holds only the SSH and registry details (§9.3). |
| Frontend | Has no configuration and no secrets (§2.3). |
| Logging | Passwords, temporary passwords, password hashes, cookies, CSRF tokens and the `Authorization` header are never logged. Headers are never logged. When payload logging is on (§6.2), `PayloadRedactor` masks the values of `password`, `currentPassword`, `newPassword`, `temporaryPassword`, `passwordHash`, `csrfToken`, `securityStamp`, `apiKey`, `token` and `authorization` at any depth, and JSON that cannot be parsed is not logged at all. Tests check this. |
| Containers | Run as a non-root user. Read-only root file system where possible. |
| MongoDB | `--auth` on. Published on `127.0.0.1` only. The API uses its own least-privilege user (§4.1). |
| Dependencies | Dependabot for NuGet, npm, Docker and GitHub Actions. `dotnet list package --vulnerable` and `npm audit --audit-level=high` in the release workflow. Trivy scans each image and fails the release on HIGH or CRITICAL issues that have a fix available. |

---

## 6. Tracing, logging and error handling

### 6.1 Trace identifier (FSD §10.1.1, BRD NFR-11)

| Step | Implementation |
|---|---|
| Source | ASP.NET Core creates an `Activity` for every request, in W3C format. If the request has a valid `traceparent` header, the activity continues that trace. Otherwise a new trace ID is generated. |
| Value | `TraceIdMiddleware`, early in the pipeline, sets `HttpContext.TraceIdentifier = Activity.Current.Id`, the full W3C ID, for example `00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-01`. **This one value is used everywhere:** header, error body, logs and audit events. |
| Header | The same middleware registers `Response.OnStarting(() => Response.Headers["X-Trace-Id"] = HttpContext.TraceIdentifier)`. The header is therefore added to **every** response, including `204`, CSV downloads, errors from the exception handler, and `401`/`403` from authentication. |
| Error body | The error-handling middleware always sets `error.traceId` from `HttpContext.TraceIdentifier`. |
| Audit events | bal services read the trace identifier from `IRequestContext` and store it on each audit event. |
| Proxy | Caddy passes `traceparent` through unchanged and logs the response's `X-Trace-Id` in its access log, so a request can be found in the proxy logs too. |
| Frontend | The API client keeps the last `X-Trace-Id` it received and attaches it to errors it shows (§2.3). |

**Finding a request:** every log line starts with the time, level and the 32-character trace ID in square brackets, for example `[4bf92f3577b34da6a3ce929d0e0e4736]`. Search the log files in `./logs/api` for that value (the middle part of `X-Trace-Id`). Also search `auditEvents` by `traceId`.

### 6.2 Logging

| Item | Implementation |
|---|---|
| Library | Serilog. |
| Sinks | **File:** readable text to `/logs/api-.log` inside the container, mounted on the host at **`./logs/api`** (next to the root Compose file). **Console:** the same text format to standard output, so `docker compose logs api` is readable too. |
| File rotation | Handled by Serilog: `rollOnFileSizeLimit: true`, `fileSizeLimitBytes: 20 MB`, `retainedFileCountLimit: 10`, `rollingInterval: Day`. Old files beyond 10 are deleted automatically. |
| Console rotation | Every container (`proxy`, `web`, `api`, `mongo`) uses Docker's `json-file` logging driver with `max-size: 20m` and `max-file: 10`. |
| Entry format | `{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level:u3}] [{TraceId}] {SourceContext}`, then the message on the next line, indented, then any exception. Example:<br>`2026-11-28 09:15:02.418 +00:00 [INF] [4bf92f3577b34da6a3ce929d0e0e4736] Serilog.AspNetCore.RequestLoggingMiddleware`<br>`    HTTP GET /api/v1/schemes responded 200 in 42.1 ms`<br>`Environment`, `Version` and `RequestId` (the full `X-Trace-Id`) are still attached to every event. |
| Request log | One entry per request (Serilog request logging): method, path template, status code, duration in ms, client IP. No query strings, which may contain search text. |
| Health probes | Successful `/health/*` requests are logged at `Debug`, so Docker's health checks every 15 seconds do not fill the production log. Failures are still logged. |
| Payload logging | Off by default. When `Logging__LogPayloads=true`, `PayloadLoggingMiddleware` logs the body of every `/api/*` request and response (not Swagger UI or health checks), as indented JSON or plain text, with secrets masked (§5.7). Only the first `Logging__PayloadMaxBytes` (default 16 KB) of each body is kept. Responses are passed straight through to the client while a copy of their first bytes is taken, so large CSV exports are never held in memory. Binary bodies are described, not logged. Turn it on only to investigate a problem, then turn it off again. |
| Levels | `Information` in production. `Debug` locally. Microsoft framework logs at `Warning`. |
| File permissions | The API container runs as the non-root `app` user (UID 1654). The host folder `./logs/api` must exist and be writable by that UID. The deploy step creates it (§9.3). |

### 6.3 Error handling

- Business-rule failures are thrown by the bal as exceptions from common (for example `InvalidTransitionException`, `VersionConflictException`), each carrying its FSD error code. The API's error-handling middleware maps them to HTTP statuses (FSD §10.2) in one place.
- Validation failures become `VALIDATION_FAILED`, with `fields[].rule` set to the FSD rule ID (for example `V-11`).
- Model-binding errors (for example invalid JSON) become `BAD_REQUEST`.
- Any other exception is logged at `Error` with full details, and the client receives only `INTERNAL_ERROR` with the trace ID. No stack traces or internal messages are ever returned.

### 6.4 Health checks

| Endpoint | Checks | Used by |
|---|---|---|
| `GET /health/live` | The process is running. | Docker `HEALTHCHECK` |
| `GET /health/ready` | MongoDB answers `ping` and migrations have finished. | Docker Compose `depends_on` conditions and the deploy step (§9.3) |

---

## 7. API implementation notes

### 7.1 General

| Topic | Implementation |
|---|---|
| Routing | Controllers under `/api/v1`, deriving from a `BaseApiController`. Route names and JSON shapes exactly as in FSD §10. |
| JSON | `System.Text.Json`, camelCase, enums as strings. `decimal` written as a **string** with fixed decimal places (2 for money, 4 for percentages) by custom converters in common, as required by FSD §10.1. |
| Time | `TimeProvider` is injected everywhere instead of `DateTime.UtcNow`, so tests can control the clock (lockouts, expiry). |
| Calculations | `SchemeMetricsCalculator` in the bal. Used for API responses, the stored `metrics` copy, the CSV export and tests. Percentages are worked out with `decimal` and rounded to 4 places using `MidpointRounding.AwayFromZero` (FSD §4.2). |
| Status changes | `SchemeStatusMachine` in the bal holds the table in FSD §4.3 as data. It provides both `AllowedTransitions(scheme)` and `EnsureCanMove(scheme, to)`, so the list shown to users and the check on the server can never disagree. |
| CSV | A streaming writer in the bal: UTF-8 byte-order mark, CRLF line endings, quoting, and the formula-injection guard (FSD §7). Rows come from a database cursor (§4.4). |
| Paging | `page`/`pageSize` checked against the FSD limits. Totals are counted with `CountDocumentsAsync` on the same filter. |

### 7.2 Swagger UI

| Item | Implementation |
|---|---|
| Library | Swashbuckle.AspNetCore (as in the reference project). |
| Swagger UI | `https://<domain>/api/docs`, available in **Local and Production**. |
| OpenAPI document | `/api/docs/v1/swagger.json`. Also used by the frontend's `npm run gen:api` (§2.3). |
| Content | Every endpoint in FSD §10, with request and response examples, error codes, and XML comments from the controllers. |
| Calling user endpoints | Call `POST /api/v1/auth/sign-in` from Swagger UI. The browser stores the session cookie, because Swagger UI is on the same origin. Copy the `csrfToken` from the response into Swagger UI's **Authorize** dialog (`X-CSRF-Token` API-key scheme). Changes are then sent with both. |
| Calling operator endpoints | Enter the operator key in the **Authorize** dialog (`Bearer` scheme). |
| Security | Swagger UI shows the API's structure but grants no access. Every call still needs a valid session and CSRF token, or the operator key (§12, T-12). |

---

## 8. Containers and configuration

### 8.1 `api` image (`housing-scheme-tracker-backend/housing-scheme-tracker-backend/Dockerfile`)

- Build context: `housing-scheme-tracker-backend/`.
- Multi-stage build: `mcr.microsoft.com/dotnet/sdk:10.0` to restore, build and publish; `mcr.microsoft.com/dotnet/aspnet:10.0-noble-chiseled` (a minimal, non-root image without a shell) to run.
- Listens on port `8080`. Writes log files to `/logs`.
- Chiseled images have no `curl`, so the API includes a small command-line health check mode: `--healthcheck` calls `/health/live` (used by Docker's `HEALTHCHECK`) and `--healthcheck ready` calls `/health/ready`, MongoDB included (used by the deploy step, §9.3).
- Build arguments `APP_VERSION` and `GIT_SHA` are written into image labels, and `APP_VERSION` into every log entry (§6.2). The argument is not called `VERSION`, because MSBuild would read it as the assembly version.

### 8.2 `web` image (`housing-scheme-tracker-frontend/Dockerfile`)

- Build context: `housing-scheme-tracker-frontend/`.
- Multi-stage build: `node:24-alpine` runs `npm ci` and `vite build`; `nginxinc/nginx-unprivileged:1.31-alpine` (nginx mainline, which nginx recommends for production) serves the files. The runtime stage runs `apk upgrade` to apply Alpine security fixes released after the base image was built, then switches back to the unprivileged user 101.
- Listens on port `8080`. No environment variables or runtime configuration.
- `try_files $uri /index.html` so page addresses work when opened directly (SPA fallback).
- Files with content hashes in their names (`/assets/*`) are cached for a year (`immutable`). `index.html` is sent with `no-cache`.
- Security headers as in §5.5.

### 8.3 Root `docker-compose.yml`

One Compose file at the repository root, used both locally and on the VPS.

| Service | Image | Notes |
|---|---|---|
| `proxy` | `caddy:2` | Publishes 80 and 443. Mounts `./Caddyfile` and volumes for certificates. Uses `${HST_DOMAIN}`. |
| `web` | `ghcr.io/<owner>/housing-scheme-tracker-web:${HST_VERSION}`, with a `build:` section pointing at `./housing-scheme-tracker-frontend` | Internal only. |
| `api` | `ghcr.io/<owner>/housing-scheme-tracker-api:${HST_VERSION}`, with a `build:` section pointing at `./housing-scheme-tracker-backend` | Internal only. Starts once `mongo` is healthy. Volume **`./logs/api:/logs`**. Receives only the backend variables it needs, listed one by one under `environment:` from the `.env` file, so the MongoDB root password never reaches it. |
| `mongo` | `mongo:8.0` | `--replSet rs0 --auth --bind_ip_all`. Published on **`127.0.0.1:27017`** only. Named volume `mongo-data`. On first start, `mongo/init-replica-set.js` starts the replica set and creates the `hst_app` user. Health check uses `mongosh --eval "db.adminCommand('ping')"`. |

- All services use `restart: unless-stopped` and the `json-file` log rotation in §6.2 (`max-size: 20m`, `max-file: 10`).
- **Locally**, `docker compose up --build` builds both images from source and runs the whole stack. With `HST_DOMAIN=localhost`, Caddy serves `https://localhost` with its own local certificate.
- **On the VPS**, `docker compose pull` then `docker compose up -d` uses the images from GHCR. The tag comes from `HST_VERSION` in `.env`, so a deploy or rollback is one variable change.
- For backend development without containers, run `docker compose up -d mongo`, then run the API with `dotnet run` and the frontend with `npm run dev`.

### 8.4 The `.env` file

One `.env` file sits next to `docker-compose.yml`. Docker Compose reads it automatically. It holds the backend configuration and the few values Compose itself needs. ASP.NET Core variables use `__` for nesting.

| Variable | Example | Used by | Purpose |
|---|---|---|---|
| `HST_VERSION` | `1.0.42` | Compose | Image tag for `api` and `web` |
| `HST_DOMAIN` | `app.example.com` | Compose (Caddy) | Public domain name |
| `GHCR_OWNER` | `my-github-user` | Compose | Registry owner in image names |
| `MONGO_ROOT_USERNAME` / `MONGO_ROOT_PASSWORD` | `root` / `…` | Compose (mongo only) | Root user, set-up only |
| `MONGO_APP_PASSWORD` | `…` | Compose (mongo init and api) | Password of the `hst_app` user |
| `ASPNETCORE_ENVIRONMENT` | `Production` | api | `Development` locally |
| `ConnectionStrings__Mongo` | `mongodb://hst_app:${MONGO_APP_PASSWORD}@mongo:27017/hst?replicaSet=rs0&authSource=hst` | api | Database |
| `Mongo__Database` | `hst` | api | Database name |
| `Operator__ApiKeyHash` | `sha256:…` | api | Operator API (§5.1) |
| `Auth__SessionMinutes` | `30` | api | Session timeout |
| `Auth__LockoutThreshold` / `Auth__LockoutMinutes` | `5` / `15` | api | Lockout |
| `Auth__TemporaryPasswordHours` | `72` | api | Temporary password life |
| `RateLimit__SignInPerMinute` | `10` | api | Sign-in rate limit |
| `ForwardedHeaders__KnownNetworks` | `172.16.0.0/12,10.0.0.0/8,192.168.0.0/16` | api | Trusted proxy networks, comma-separated. Replaces `ForwardedHeaders__KnownNetwork`, whose fixed `172.20.0.0/16` did not match the subnet Docker picks. |
| `Logging__FilePath` | `/logs/api-.log` | api | Serilog file path |
| `Logging__FileSizeLimitMb` / `Logging__RetainedFileCount` | `20` / `10` | api | Serilog file rotation |
| `Logging__LogPayloads` | `false` | api | Log request and response bodies, secrets masked (§6.2) |
| `Logging__PayloadMaxBytes` | `16384` | api | Largest part of each body that is logged |

The FSD's values (30 minutes, 5 attempts, 15 minutes, 72 hours) are the defaults in `appsettings.json`. The variables exist so they can be changed without a release.

---

## 9. CI/CD (GitHub Actions)

### 9.1 Branching

- `main` is **not protected**. Pushing to `main` (directly or by merging a pull request) **triggers a release and a deployment to Production**.
- No workflow runs on pull requests or other branches.
- Changes to Markdown files only (`**/*.md`) do not trigger a release.

### 9.2 `release.yml`, on every push to `main`

`concurrency: production` makes sure two releases never run at the same time. A newer push waits for the current one to finish.

**Version:** each run's version is **`1.0.<run number>`** (`github.run_number`), for example `1.0.42`, with Git tag `v1.0.42`. To start a new series, change the `1.0` prefix in the workflow.

| Job | Steps |
|---|---|
| `backend` | Set up .NET 10 → `dotnet restore` → `dotnet build` (warnings are reported but do not fail the build, §3.2) → unit tests → integration tests (Testcontainers starts a real MongoDB 8 replica set) → `dotnet list package --vulnerable`. |
| `frontend` | Set up Node 24 → `npm ci` → lint (ESLint) → type-check (`tsc --noEmit`) → Vitest unit tests → `vite build` → `npm audit --audit-level=high`. A check that the generated API types (`api.generated.ts`) are up to date is added once the API has endpoints to generate them from. |
| `images` (after both pass, one run per image) | Build each image once with `APP_VERSION` and `GIT_SHA`, always pulling the newest base images (`pull: true`) so their security fixes reach every release, and load it locally → Trivy scan of that exact image (`aquasec/trivy`, fails on fixable HIGH or CRITICAL issues) → push to GHCR with tags `1.0.<run number>`, `sha-<short sha>` and `latest`, using the built-in `GITHUB_TOKEN` (`packages: write`). Builds use the GitHub Actions layer cache. |
| `deploy` (after `images`) | Runs **without approval**, in the GitHub environment `production` (§9.3). |
| `release` (after `deploy` succeeds) | Create Git tag `v1.0.<run number>` on the pushed commit and a **GitHub Release** of the same name. The release notes are the **message of the head commit** of the push (`github.event.head_commit.message`). If a push contains several commits, only the last commit's message is used. |

If any job fails, the later jobs do not run: nothing is deployed and no release is created.

### 9.3 Deploy step

1. Check that the secrets exist, and stop with a clear error if one is missing:

   | Secret | Purpose |
   |---|---|
   | `PROD_HOST` | VPS host name or IP address |
   | `PROD_SSH_USER` | SSH user, normally `deploy`: a user in the `docker` group that owns `/opt/hst` |
   | `PROD_SSH_KEY` | Private key used only for deploys |
   | `PROD_SSH_KNOWN_HOSTS` | The VPS's host key, so the connection is verified (`StrictHostKeyChecking yes`) |
   | `PROD_SSH_PORT` | Optional; defaults to 22 |

2. Copy `docker-compose.yml`, `Caddyfile` and `mongo/init-replica-set.js` to `/opt/hst`. The `.env` file already on the VPS is never overwritten. If it is missing, the deploy stops.
3. Make sure `/opt/hst/logs/api` exists and is owned by UID 1654 (§6.2). The deploy user has no `sudo`, so the ownership is set with a short-lived `alpine` container.
4. Set `HST_VERSION=1.0.<run number>` in `.env`, remembering the previous value.
5. Sign in to GHCR with the run's own short-lived `GITHUB_TOKEN` (`packages: read`), run `docker compose pull`, then sign out again. **No registry token is stored on the VPS.** If the pull fails, `HST_VERSION` is put back and the job fails.
6. `docker compose up -d --no-build --remove-orphans`.
7. Run `--healthcheck ready` inside the API container every 5 seconds for up to 2 minutes (§8.1). This checks MongoDB too, and avoids going through Caddy, which blocks `/health/*` from public addresses. If it never becomes ready, print the last 100 API log lines, set `HST_VERSION` back to the previous value, run `docker compose up -d`, and fail the job. When it is ready, unused images are pruned.

The remote script is sent to the VPS over SSH's standard input, so the registry token never appears in a process list or in the job log.

The one-time set-up of the VPS and of these secrets, and day-to-day operations, are described in [`deploy/README.md`](deploy/README.md).

**Rollback by hand:** set `HST_VERSION` to the previous version in `/opt/hst/.env` and run `docker compose up -d`. Data migrations must therefore never stop the previous version from reading the data (§4.1, §4.6).

### 9.4 Downtime

There is one API container, so each deploy has a short interruption of a few seconds while the new container starts. Caddy retries upstream connections for up to 10 seconds, so most requests during that time just wait instead of failing.

---

## 10. Testing strategy (BRD NFR-10)

| Level | Project and tools | Covers |
|---|---|---|
| Business unit tests | `housing-scheme-tracker-bal-tests`: xUnit, Shouldly, NSubstitute (stores replaced by substitutes) | Every calculation in FSD §4.2, including the BRD §10 worked example and the "undefined" cases. Every allowed **and** refused status change in FSD §4.3, as a table-driven test. Every validation rule V-01 to V-11. Password rules, lockout and temporary-password expiry (using a fake `TimeProvider`). Role checks, the last-Admin rule and the restore rule. CSV formatting and the formula-injection guard. |
| API integration tests | `housing-scheme-tracker-backend-tests`: xUnit, Shouldly, `WebApplicationFactory`, Testcontainers.MongoDb | Each endpoint's main success and error responses against FSD §10. Organisation isolation for the key API flows (§5.6). Conflicting edits. Transactions (the audit event is written exactly when the change is). Sessions ending after a password reset. **`X-Trace-Id` present on every response, and the same value in the error body, logs and audit event.** The policy check from §5.3. |
| Frontend unit tests | Vitest, React Testing Library. Test files sit next to the code they test (§3.3). | Form validation, money formatting, live totals, status dialog options, "–" for undefined values. |

All three run in the release workflow (§9.2). A failure stops the release.

---

## 11. Local development

1. Copy `.env.example` to `.env` and fill in the passwords and the operator key hash. Set `ASPNETCORE_ENVIRONMENT=Development` and `HST_DOMAIN=localhost`.
2. Either run everything in containers with `docker compose up --build`, or run `docker compose up -d mongo` and then start the API (`dotnet run`, port 5080) and the frontend (`npm run dev`, which proxies `/api` to port 5080).
3. Open Swagger UI at `/api/docs` and call `POST /api/v1/operator/organisations` with the operator key to create an organisation and its first Admin. Sign in to the app with the temporary password returned.

---

## 12. Technical decisions

These are choices made in this document. They have been reviewed and approved.

| ID | Decision | Reason |
|---|---|---|
| T-1 | Tenure lines are embedded in the scheme document. | Always read and written together, and there are always exactly four. One document means one atomic write. |
| T-2 | Calculated `metrics` are stored on each scheme, as well as worked out on request. | Lets MongoDB sort and total by figures quickly. Always rewritten from the bal calculation, so it cannot drift. |
| T-3 | MongoDB runs as a single-node replica set. | Transactions (scheme change plus audit event) require a replica set. A single node keeps it to one VPS. |
| T-4 | Cookie sessions with a security stamp checked on every request, rather than JWTs. | Simplest secure option for a browser app on one origin. Makes "end all sessions" and immediate role changes reliable. |
| T-5 | PBKDF2 (ASP.NET Core Identity's hasher) for passwords. | Meets "industry-standard hash" (BRD NFR-1) with a well-maintained built-in library and no extra dependency. |
| T-6 | `X-Trace-Id` holds the full W3C activity ID, set as `HttpContext.TraceIdentifier`. | One value everywhere, and compatible with standard `traceparent` tracing. |
| T-7 | Caddy as the reverse proxy. | Automatic HTTPS certificates and short configuration. |
| T-8 | No zero-downtime deploys in this version. | One VPS and one API container. Each deploy causes a few seconds' interruption, which Caddy's retries mostly hide. |
| T-9 | MUI for UI components and Recharts for charts. | Accessible components out of the box, and widely used. |
| T-10 | Shouldly instead of FluentAssertions for test assertions. | FluentAssertions moved to a paid licence for commercial use. Shouldly is free. |
| T-11 | No backups. **Risk accepted:** if the VPS or its disk is lost, or data is damaged, the data cannot be recovered. | Backups are out of scope for this project. Migrations are written so they never destroy data (§4.6). |
| T-12 | Swagger UI is available in Production as well as Local. | Lets you call the API by hand anywhere. It grants no access: every call still needs a session and CSRF token, or the operator key. |
| T-13 | Every push to `main` releases and deploys, with version `1.0.<run number>` (images also tagged `latest`), no approval, and the head commit message as release notes. Markdown-only pushes are skipped. | Fast, simple releases for a single maintainer. Tests and the image scan still have to pass first. |
| T-14 | One root Compose file for all services, with MongoDB published on `127.0.0.1:27017`. | One file for local and production. The database can be inspected from the VPS or a developer machine, but is never reachable from the internet. |
| T-15 | Serilog writes its own rotated **text** log files to `./logs/api`, as well as to the console, in a readable one-entry-per-block format with the trace ID on every entry. Request and response bodies can be logged, with secrets masked, by setting `Logging__LogPayloads=true`. | Log files survive container replacement and can be read straight from the host without tools. Payload logging helps investigate problems without a code change, and is off by default to protect privacy and disk space. |
