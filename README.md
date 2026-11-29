# Housing Scheme Tracker

A tool for housing development teams to manage their scheme pipeline. Users can add and edit schemes, track their status, and see home counts, affordable housing percentages and gross development value (GDV). Start with **Pipeline --> New scheme**, then use the **Dashboard** to review the active portfolio. The Pipeline totals follow the selected filters.

## Live demo

[Open Housing Scheme Tracker](https://hst.zourwa.com/)

Sign in with the demo credentials in my submission email. The [tester guide](./TESTER-GUIDE.md) walks through the main features with sample data and expected results.

## Run locally

1. From the repository root, copy `.env.example` to `.env`. Keep `HST_DOMAIN=localhost` and `HST_VERSION=local`. Set `MONGO_ROOT_PASSWORD` and `MONGO_APP_PASSWORD` to different random values. Generate an operator key and set `Operator__ApiKeyHash` to `sha256:` followed by its SHA-256 hex digest. Keep the original key for the next step. [Credential setup](deploy/README.md#23-create-the-env-file)
2. With Docker Engine and Compose running, start the stack.

   ```sh
   docker compose up -d --build
   ```

3. Open <https://localhost/api/docs>. Caddy issues a local certificate, so your browser may need to trust Caddy’s local CA. In Swagger, select **Authorize**, enter the operator key under **operator**, and call `POST /api/v1/operator/organisations`. For example, use `{"organisationName":"Demo Housing","adminName":"Demo Admin","adminEmail":"admin@demo.example"}`.
4. Open <https://localhost>, sign in with the returned temporary password, and choose a new password when prompted.

## Run the tests

Use the .NET 10 SDK, Node.js 24 and Docker. The backend integration tests start their own MongoDB replica set with Testcontainers.

```sh
# From the repository root
dotnet test housing-scheme-tracker-backend/housing-scheme-tracker-backend.sln

cd housing-scheme-tracker-frontend
npm ci
npm test
```

The suites cover scheme calculations and validation, status transitions, role and organisation boundaries, audit transactions, and frontend input and calculation behaviour.

## Data design and trade-offs

- MongoDB stores one document per scheme with four embedded tenure rows. The API computes authoritative metrics using C# decimals, persists money as Decimal128, and saves each scheme write and its audit event in the same transaction. A single-node replica set enables transactions and keeps the demo deployment small.
- The API validates required fields, UK postcode format, integer home counts and money ranges. A case-insensitive unique index enforces scheme name uniqueness within each organisation. Social rent, affordable rent and shared ownership count as affordable.
- The React app provides live calculation feedback. The ASP.NET Core API applies the final validation and scopes data to the signed-in organisation. A version check protects scheme edits from overwriting a newer save.
- I kept automated coverage focused on unit and integration tests. Automated browser tests, performance testing and backups were outside the exercise scope. With more time, I’d address the concurrent Admin change below, add a deployed HTTPS smoke check and exercise a database restore.

## Project documentation

- [Business Requirements (BRD)](./docs/Housing-Scheme-Tracker-BRD.md) - project scope, user needs, and acceptance criteria.
- [Functional Specification (FSD)](./docs/Housing-Scheme-Tracker-FSD.md) - screens, workflows, business rules, and expected behaviour.
- [Technical Specification (TSD)](./docs/Housing-Scheme-Tracker-TSD.md) - architecture, data model, security, and deployment.
- [UI Style Guide](./docs/Housing-Scheme-Tracker-UI-Style-Guide.md) - colours, typography, layout, and component styling.

## How I used AI

I used **Claude Code (`claude-opus-5-5`)** for drafting specifications, implementing features branch by branch, writing tests and diagnosing CI failures. It could work from the repository and run checks as each feature was added. I checked the results against the specifications, test output, release runs and what I saw in the browser.

I used **ChatGPT (`GPT-6.2 Sol`)** to draft and refine the README and tester guide, and organise the AI evidence. It helped me make the setup instructions and test steps easier for a reviewer to follow.

Claude’s branch-plan review caught missing filtered Pipeline totals and first-sign-in requirements. Its CI investigation found a Windows/Linux line-ending mismatch in the generated OpenAPI specification. It also helped add readable logs with optional, masked payloads. I refined the technical-design prompt by stating the scope and naming my existing architecture as a reference. I corrected Claude’s production status-card advice after checking the live app. [prompts and outcomes](AI-EVIDENCE-SCREENSHOTS.md)

I configured the GitHub repository settings and deployment secrets, and set up the SSH account and deployment configuration on my test VPS myself. Claude helped draft the workflow in the repository. I ran the setup commands by hand and kept SSH access, credentials and privileged operations under my control. The VPS already ran other proof-of-concept projects, so I wanted to decide exactly what ran on that server.

### AI code review

The read-only review covered security, edge cases and test gaps at commit `25642e1`.

- **Fixed during development:** Normalised line endings in the OpenAPI comparison after Linux CI failed. Claude’s Linux verification recorded 218 passing backend tests. The misleading browser health card was also moved behind a development-only check, preserving Caddy’s public health-route restriction. [OpenAPI fix](https://github.com/Pierre-Abou-Serhal/housing-scheme-tracker/commit/379ac81) · [Status-card fix](https://github.com/Pierre-Abou-Serhal/housing-scheme-tracker/commit/aeb676b)
- **Suggestion I deferred:** I kept the existing `apiFetch` wrapper and deferred the proposed `openapi-fetch` migration. The wrapper already handles CSRF and API errors, and CI checks that the generated types match the API specification.
- **Open at review:** Concurrent Admin changes may defeat the last-Admin check because each transaction updates its own user document before counting remaining Admins. The existing integration test covers sequential changes. The review also found that the deploy check verifies API readiness inside Docker, leaving the public HTTPS route outside its coverage. Both findings came from static review.

[Deployment notes](deploy/README.md)
