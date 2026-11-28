# AI evidence — Housing Scheme Tracker

Screenshots from my Claude Code conversation. For each exchange, I explain what I decided and how I checked the outcome.

## 1. Claude changed my feature plan

**My request**

![My prompt asking Claude to check the eight-branch feature plan against the requirements](./docs/ai-evidence/01-feature-plan-request.png)

**Claude’s response**

![Claude identifies missing filtered totals for the Pipeline](./docs/ai-evidence/01-feature-plan-response.png)

I kept the eight-branch sequence and changed the branch scopes. The Pipeline branch gained filter-aware totals, and the sign-in branch covered the operator API and forced first password change. Seeing the requirements mapped to branches exposed gaps before implementation. [Pipeline implementation](https://github.com/Pierre-Abou-Serhal/housing-scheme-tracker/commit/58c7637)

## 2. Claude diagnosed a Linux CI failure

**Claude’s diagnosis**

![Claude explains the failed Linux CI run, the CRLF and LF difference, and the fix](./docs/ai-evidence/02-linux-ci-diagnosis.png)

![Claude explains the failed Linux CI run, the CRLF and LF difference, and the fix](./docs/ai-evidence/02-linux-ci-diagnosis-1.png)

The OpenAPI check had passed locally on Windows. Claude reproduced the discrepancy, normalised line endings in the comparison and regenerated the specification. The Linux run in the transcript records 218 passing backend tests, and release #13 deployed `v1.0.13`. [Line-ending fix](https://github.com/Pierre-Abou-Serhal/housing-scheme-tracker/commit/379ac81)

## 3. Claude saved time on logging

**My request**

![My request for configurable request and response payload logging](./docs/ai-evidence/03-logging-request.png)

**Claude’s verification**

![Claude confirms readable logs, masked passwords and trace IDs](./docs/ai-evidence/03-logging-verification.png)

Claude added the optional payload logger, a size limit and masking for sensitive fields. The transcript contains passing test output and a Docker log with a test password masked as `***`. I kept payload logging off by default. [Logging change](https://github.com/Pierre-Abou-Serhal/housing-scheme-tracker/commit/791363d)

## Prompt I refined

**First version**

![My initial prompt asking Claude to start the technical specification](./docs/ai-evidence/04-tsd-first-prompt.png)

**Refined version**

![My follow-up sets out the backend architecture, scope exclusions and deployment requirements](./docs/ai-evidence/04-tsd-refined-prompt.png)

![My follow-up sets out the backend architecture, scope exclusions and deployment requirements](./docs/ai-evidence/04-tsd-refined-prompt-1.png)

The first request gave Claude a document name and room to make scope decisions. The follow-up named the architecture and set explicit exclusions and deployment constraints. Claude revised the TSD and found that the BRD and FSD still promised daily backups, so those documents were made consistent too.

## Output I corrected

**Claude’s instruction after `v1.0.3`**

![Claude expects the production dashboard to show the API and database as connected](./docs/ai-evidence/05-dashboard-original-advice.png)

**My observation**

![I report the dashboard warning and point out Caddy’s restriction on public health checks](./docs/ai-evidence/05-dashboard-correction.png)

I spotted it by opening the deployed Dashboard. The page loaded and Docker showed healthy services, while the card reported a failed connection. Its browser request used `/health/ready`, which Caddy blocks publicly. I asked for the card to stay **“Local dev only”**. Claude checked that the production bundle no longer contained the call, and the change shipped in `v1.0.4`. [Status-card fix](https://github.com/Pierre-Abou-Serhal/housing-scheme-tracker/commit/aeb676b)
