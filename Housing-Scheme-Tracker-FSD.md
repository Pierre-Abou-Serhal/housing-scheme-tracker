# Housing Scheme Tracker — Functional Specification Document (FSD)

| Item | Detail |
|---|---|
| Document | Functional Specification Document |
| Version | 1.4 |
| Date | 28 November 2026 |
| Status | **Final — approved** |
| Based on | [Housing-Scheme-Tracker-BRD.md](Housing-Scheme-Tracker-BRD.md), version 1.5 |

### Change log

| Version | Date | Change |
|---|---|---|
| 1.0 | 27 November 2026 | First draft for review. |
| 1.1 | 27 November 2026 | Admins can restore removed users (S-5, §4.7, §5.9, §6.8, §10.7). Added a trace identifier to every API response, error body, log entry and audit event (§10.1.1, S-12). |
| 1.2 | 27 November 2026 | Specification decisions (§13) approved. Document finalised. |
| 1.3 | 28 November 2026 | Removed daily backups from NFR-8 (§11), following BRD v1.5. |
| 1.4 | 28 November 2026 | `currentPassword` may be left out of `POST /auth/change-password` while a temporary password must be replaced (§10.4). Added error `TOO_MANY_REQUESTS` (429) for sign-in rate limiting (§10.2). |

---

## 1. Introduction

### 1.1 Purpose

This document describes **how Housing Scheme Tracker behaves**: its data, business rules, screens, user workflows, CSV export and REST API. It turns each business requirement in the BRD into a precise, testable specification.

Where this document and the BRD differ, the BRD states the business need and this document states the agreed behaviour. Requirement IDs from the BRD (for example FR-3.2) are quoted so every behaviour can be traced back. A full traceability matrix is in §12.

### 1.2 Out of scope for this document

Technology choices (language, framework, database, hosting), infrastructure and deployment are covered by a separate Technical Specification Document (TSD).

### 1.3 Conventions

- **Must / must not** describe mandatory behaviour.
- Field names in `code font` are the names used in the data model and the API.
- Money is in GBP (£). Dates and times shown to users use UK format and the Europe/London time zone (DD/MM/YYYY HH:mm). The API uses ISO 8601 in UTC.

---

## 2. System overview

### 2.1 Actors

| Actor | Description | How they use the system |
|---|---|---|
| Platform operator | Runs the service. Creates organisations and their first Admin (BRD FR-1.8). | Operator API only (§10.9). No user interface in this version. |
| Admin | Full control within one organisation. | Web application |
| Editor | Creates and edits schemes and changes their status. | Web application |
| Viewer | Read-only access. | Web application |

### 2.2 Site map

```
Sign in
 └─ Change password (forced, after a temporary password)
App (signed in)
 ├─ Dashboard                          (home page)
 ├─ Pipeline                           (scheme list)
 │   ├─ New scheme                     (Admin, Editor)
 │   └─ Scheme detail
 │       ├─ Edit scheme                (Admin, Editor)
 │       ├─ Change status dialog       (Admin, Editor)
 │       ├─ Delete dialog              (Admin)
 │       └─ History tab
 ├─ Users                              (Admin)
 │   ├─ Add user dialog
 │   ├─ Change role dialog
 │   ├─ Reset password dialog
 │   └─ Remove user dialog
 ├─ Audit                              (Admin)
 │   ├─ Deleted schemes
 │   └─ User activity
 └─ My profile                         (all users: change own password, sign out)
```

### 2.3 Global layout

Every signed-in page has:

- a **top bar** showing the product name, the organisation name, and a user menu with the user's name, role, **My profile** and **Sign out**;
- a **navigation menu**: Dashboard, Pipeline, and, for Admins only, Users and Audit. Below 768 px wide it collapses into a menu button;
- a **message area** for success and error messages, which disappear after 5 seconds or when closed. Error messages stay until closed.

Menu items and buttons a user's role does not allow are **hidden**, not just disabled.

---

## 3. Data model

### 3.1 Entities

```
Organisation 1 ──< User
Organisation 1 ──< Scheme 1 ──< TenureLine (exactly 4)
Organisation 1 ──< AuditEvent
```

### 3.2 Organisation

| Field | Type | Rules |
|---|---|---|
| `id` | UUID | System-generated. |
| `name` | Text, 1–150 chars | Required. Unique across the platform, ignoring case. |
| `slug` | Text | Lower-case, hyphenated version of the name, used in export file names. System-generated. |
| `createdAt` | Date-time | System-set. |

### 3.3 User

| Field | Type | Rules |
|---|---|---|
| `id` | UUID | System-generated. |
| `organisationId` | UUID | Required. A user belongs to exactly one organisation. |
| `name` | Text, 1–100 chars | Required. Shown in history. |
| `email` | Email, max 254 chars | Required. Valid email format. Stored in lower case. **Unique across the platform**, because it is the sign-in name. |
| `role` | `ADMIN` \| `EDITOR` \| `VIEWER` | Required. |
| `state` | `ACTIVE` \| `REMOVED` | Removed users cannot sign in but are kept so that history still shows their name. An Admin can restore them (§4.7). |
| `passwordHash` | Text | Industry-standard hash (for example Argon2id or bcrypt). Never returned by the API. |
| `mustChangePassword` | Boolean | `true` after a temporary password is issued. |
| `temporaryPasswordExpiresAt` | Date-time or empty | Set when a temporary password is issued (72 hours later). |
| `failedSignInCount` | Whole number | Consecutive failed sign-ins. Reset to 0 on success. |
| `lockedUntil` | Date-time or empty | Set when the account is locked (§4.6). |
| `createdAt`, `updatedAt` | Date-time | System-set. |

### 3.4 Scheme

| Field | Type | Rules |
|---|---|---|
| `id` | UUID | System-generated. |
| `organisationId` | UUID | Set from the signed-in user. Cannot be changed. |
| `name` | Text, 1–150 chars | Required. Leading and trailing spaces trimmed. Unique within the organisation, ignoring case (BRD §6.1). |
| `addressLine1` | Text, 1–100 chars | Required. |
| `addressLine2` | Text, 0–100 chars | Optional. |
| `town` | Text, 0–60 chars | Optional. |
| `postcode` | Text | Required. Must be a valid UK postcode format (§4.1). Stored in upper case with a single space before the last three characters, for example `SW1A 1AA`. |
| `status` | Status (§3.6) | Required. Set to `APPRAISAL` on creation. Changed only through a status change (§4.3). |
| `onHoldFromStatus` | Status or empty | Set when a scheme goes on hold, to the status it came from. Cleared when it is resumed or dropped. |
| `tenures` | 4 tenure lines (§3.5) | Required. Exactly one line per tenure. |
| `version` | Whole number | Starts at 1. Goes up by 1 on every save or status change. Used to detect conflicting edits (§4.5). |
| `createdAt`, `createdBy`, `updatedAt`, `updatedBy` | Date-time, user | System-set. |

### 3.5 Tenure line

| Field | Type | Rules |
|---|---|---|
| `tenure` | `SOCIAL_RENT` \| `AFFORDABLE_RENT` \| `SHARED_OWNERSHIP` \| `MARKET_SALE` | One line of each per scheme. |
| `homes` | Whole number | 0 to 10,000. Default 0. |
| `averageValue` | Decimal, 2 decimal places | 0.00 to 10,000,000.00. **Required and greater than 0 when `homes` is greater than 0.** When `homes` is 0, the value is stored as 0.00 and ignored. |

In the API, tenure keys are written in camel case: `socialRent`, `affordableRent`, `sharedOwnership`, `marketSale`.

Affordable tenures are `SOCIAL_RENT`, `AFFORDABLE_RENT` and `SHARED_OWNERSHIP` (BRD A-2).

### 3.6 Status

| Code | Label | Lifecycle order (for sorting) | Active? | Final? |
|---|---|:---:|:---:|:---:|
| `APPRAISAL` | Appraisal | 1 | Yes | No |
| `PLANNING` | Planning | 2 | Yes | No |
| `ON_SITE` | On site | 3 | Yes | No |
| `ON_HOLD` | On hold | 4 | Yes | No |
| `COMPLETE` | Complete | 5 | No | Yes |
| `DROPPED` | Dropped | 6 | No | Yes |

"Active" schemes are those shown by default in the pipeline and on the dashboard (BRD FR-4.5, FR-6.1).

### 3.7 Audit event

Audit events are append-only. No user or API call can change or delete them (BRD FR-7.4).

| Field | Type | Rules |
|---|---|---|
| `id` | UUID | System-generated. |
| `organisationId` | UUID | Organisation the event belongs to. |
| `occurredAt` | Date-time (UTC) | System-set. |
| `actorUserId`, `actorName` | UUID, text | The user who made the change. The name is copied at the time of the event, so it stays correct if the user is later renamed or removed. For operator actions, the actor name is "Platform operator". |
| `entityType` | `SCHEME` \| `USER` | |
| `entityId` | UUID | The scheme or user changed. Kept after the scheme is deleted. |
| `entityLabel` | Text | Scheme name or user name at the time of the event. |
| `action` | See below | |
| `changes` | List of { `field`, `oldValue`, `newValue` } | Fields changed. Empty for actions where it does not apply. |
| `comment` | Text, 0–500 chars | Status-change comment, if given. |
| `traceId` | Text, max 128 chars | Trace identifier of the request that caused the event (§10.1.1). Not shown on screen. |

Actions:

| `entityType` | `action` | Recorded when | `changes` contains |
|---|---|---|---|
| SCHEME | `SCHEME_CREATED` | A scheme is created. | Every field's starting value. |
| SCHEME | `SCHEME_UPDATED` | Name, address or tenure mix is saved with at least one change. | Only the fields that changed, for example `tenures.marketSale.homes`. |
| SCHEME | `STATUS_CHANGED` | A status change is made. | `status` old and new. |
| SCHEME | `SCHEME_DELETED` | A scheme is deleted. | Every field's final value. |
| USER | `USER_ADDED` | An Admin or the operator adds a user. | `name`, `email`, `role`. |
| USER | `ROLE_CHANGED` | An Admin changes a role. | `role` old and new. |
| USER | `USER_REMOVED` | An Admin removes a user. | `state` old and new. |
| USER | `USER_RESTORED` | An Admin restores a removed user. | `state` old and new. |
| USER | `PASSWORD_RESET` | An Admin resets a user's password. | Nothing. The password is never recorded. |

A save that changes nothing records no event and does not change `version`.

---

## 4. Business rules

### 4.1 Scheme validation

Validation runs in the browser as the user types or leaves a field, and again on the server. The server is always the final check. All errors for a form are returned together, not one at a time.

| Rule ID | Field | Rule | Message |
|---|---|---|---|
| V-01 | Name | Required. | Enter a scheme name. |
| V-02 | Name | At most 150 characters. | Scheme name must be 150 characters or fewer. |
| V-03 | Name | Not already used by another scheme in the organisation, ignoring case. | A scheme called "{name}" already exists. |
| V-04 | Address line 1 | Required. | Enter the first line of the site address. |
| V-05 | Address line 1, line 2 | At most 100 characters each. | Address lines must be 100 characters or fewer. |
| V-06 | Town | At most 60 characters. | Town must be 60 characters or fewer. |
| V-07 | Postcode | Required. | Enter a postcode. |
| V-08 | Postcode | Valid UK postcode format, ignoring case and spaces: `^[A-Z]{1,2}[0-9][A-Z0-9]? ?[0-9][A-Z]{2}$`, plus the special case `GIR 0AA`. | Enter a valid UK postcode, for example SW1A 1AA. |
| V-09 | Homes (each tenure) | Whole number from 0 to 10,000. | Number of homes must be a whole number between 0 and 10,000. |
| V-10 | Average value (each tenure) | Number from 0 to 10,000,000 with at most 2 decimal places. | Average value must be between £0 and £10,000,000. |
| V-11 | Average value (each tenure) | Required and greater than 0 when that tenure's homes is greater than 0 (BRD FR-2.4, §10). | Enter an average value for {tenure label}. |

The postcode check is a format check only. The system does not check that the postcode exists.

### 4.2 Calculations

All calculations use exact decimal arithmetic (BRD NFR-7) on the stored values. Only displayed values are rounded: money to whole pounds, percentages to 1 decimal place, using round-half-up.

For one scheme, with `h(t)` = homes and `v(t)` = average value for tenure `t`:

| Metric | Formula | When undefined |
|---|---|---|
| Tenure GDV | `gdv(t) = h(t) × v(t)` | — |
| Total homes | `H = Σ h(t)` over all four tenures | — |
| Total GDV | `G = Σ gdv(t)` | — |
| Affordable homes | `A = h(SOCIAL_RENT) + h(AFFORDABLE_RENT) + h(SHARED_OWNERSHIP)` | — |
| Affordable GDV | `AG = gdv(SOCIAL_RENT) + gdv(AFFORDABLE_RENT) + gdv(SHARED_OWNERSHIP)` | — |
| Affordable % (homes) | `A ÷ H × 100` | `H = 0` |
| Affordable % (value) | `AG ÷ G × 100` | `G = 0` |
| Tenure share of homes | `h(t) ÷ H × 100` | `H = 0` |
| Tenure share of GDV | `gdv(t) ÷ G × 100` | `G = 0` |
| Blended average value | `G ÷ H` | `H = 0` |

For a set of schemes (the pipeline, a filtered list, or one status group), every total is the **sum over the schemes**, and every percentage and average is **worked out from those sums**, never by averaging each scheme's percentage (BRD FR-5.12).

Undefined values are shown as "–" on screen, returned as `null` by the API, and left empty in CSV files.

### 4.3 Status changes

The **only** allowed status changes are listed below (BRD FR-3.1 to FR-3.9). Any other change is refused with error `INVALID_TRANSITION`.

| From | Allowed to | Extra condition |
|---|---|---|
| Appraisal | Planning, On hold, Dropped | — |
| Planning | Appraisal, On site, On hold, Dropped | — |
| On site | Planning, Complete, On hold, Dropped | Complete only if total homes is at least 1. Otherwise refused with error `NO_HOMES`. |
| On hold | The status in `onHoldFromStatus` ("Resume"), Dropped | — |
| Complete | None | Final. |
| Dropped | None | Final. |

When a status changes:

1. Moving to **On hold** sets `onHoldFromStatus` to the current status.
2. **Resuming** sets the status to `onHoldFromStatus` and then clears it.
3. Moving from On hold to **Dropped** clears `onHoldFromStatus`.
4. `version` goes up by 1, `updatedAt` and `updatedBy` are set, and a `STATUS_CHANGED` audit event is recorded with the optional comment (0–500 characters).

Every scheme returned by the API includes `allowedTransitions`, the list of statuses it can move to now. This list is empty for Viewers and for final statuses. The user interface offers only these moves (BRD FR-3.8).

Editing a scheme's details never changes its status. Name, address and tenure mix can still be edited when the scheme is Complete or Dropped (BRD FR-2.3).

### 4.4 Deleting a scheme

- Only Admins can delete a scheme (BRD FR-2.5).
- Deletion is permanent. The scheme and its tenure lines are removed.
- A `SCHEME_DELETED` audit event is recorded, holding every field's final value. All earlier audit events for that scheme are kept, and Admins can still see them in **Audit → Deleted schemes** (BRD FR-7.4).
- After deletion, the scheme's name can be used again for a new scheme.

### 4.5 Conflicting edits

Each scheme has a `version` number (BRD FR-2.7).

- The edit form and the status-change dialog send the `version` they loaded.
- If the stored version is different, because someone else saved in the meantime, the server refuses the change with error `VERSION_CONFLICT` and saves nothing.
- The user sees message M-12 with a **Reload** button. Reloading discards their unsaved changes and shows the latest version.

### 4.6 Sign-in, passwords and sessions

These rules apply BRD FR-1.2, FR-1.2a, FR-1.2b, FR-1.4 and NFR-1, and decisions D-7 to D-9.

**Passwords**

| Rule | Value |
|---|---|
| Length | 12 to 128 characters. Any characters allowed, including spaces. |
| Must not be | the same as the user's email address, or the same as their current password. |
| Temporary passwords | 16 characters, generated at random from letters (upper and lower case, without easily confused characters such as `O`, `0`, `l`, `1`, `I`) and digits. Valid for **72 hours**. |

**Temporary passwords.** A temporary password is created when a user is added (§6.4), when an Admin resets a password (§6.6), when an Admin restores a removed user (§6.8), and when the operator creates an organisation's first Admin (§10.9). It is:

- shown **once** to the Admin (or returned once to the operator) and never stored in readable form;
- passed on to the user by the Admin, outside the system. **The system sends no emails**;
- usable only to sign in and then set a new password. Until the user does so, every other page and API call is refused with error `PASSWORD_CHANGE_REQUIRED`;
- refused after it expires, with message M-03. The user must ask an Admin for a new one.

**Lockout**

- After **5 failed sign-ins in a row**, the account is locked for **15 minutes**. Sign-in is refused during that time even with the correct password.
- The counter resets to 0 after a successful sign-in.
- An Admin resetting the password also unlocks the account.
- To avoid revealing which email addresses have accounts, sign-in errors always use message M-01, whether the email exists or not. When an account is locked, message M-02 is shown instead.

**Sessions**

- A session ends after **30 minutes without activity**, or when the user signs out. After that, the next action takes the user to the sign-in page with message M-04, and then back to the page they were on after signing in.
- When a user's password is changed or reset, or the user is removed, **all of their sessions end** at once, except the session the user is using to change their own password.
- When a user's role is changed, the new role applies from their next request.

### 4.7 Users and roles

| Rule | Error code |
|---|---|
| Email must not already belong to any user on the platform, including removed users. | `DUPLICATE_EMAIL` |
| An organisation must always have at least one active Admin (BRD FR-1.6). The last Admin cannot be removed or given another role. | `LAST_ADMIN` |
| Removing a user sets their state to `REMOVED`. They cannot sign in, but their name stays in history. | — |
| An Admin can restore a removed user. The user's state returns to `ACTIVE` with **the role they had when removed**, and a **new temporary password** is issued (their old password no longer works). The Admin can change the role afterwards. | — |
| Only a user whose state is `REMOVED` can be restored. | `NOT_REMOVED` |
| An Admin can remove themselves, or change their own role, unless they are the last Admin. | `LAST_ADMIN` |

### 4.8 Organisation isolation

- Every request is limited to the signed-in user's organisation (BRD FR-1.1, NFR-2).
- A request for a scheme, user or audit event in another organisation returns **404 Not found**, exactly as if it did not exist. It never returns 403, which would reveal that it exists.
- Search, lists, totals, the dashboard and exports only ever include the user's own organisation.

---

## 5. Screens

Each screen lists who can use it, what it shows, and what the user can do. Requirement references are to the BRD.

### 5.1 Sign in (S-01)

**Access:** Everyone not signed in.

| Element | Detail |
|---|---|
| Email | Text field, required. |
| Password | Password field, required, with a show/hide button. |
| Sign in | Button. Signs the user in (§4.6). |
| Help text | "Forgotten your password? Ask an Admin in your organisation to reset it." No reset link (BRD D-7). |

**After sign-in:** if the user has a temporary password, go to S-02. Otherwise go to the page they first asked for, or the Dashboard.

### 5.2 Change password — forced (S-02)

**Access:** A user signed in with a temporary password. They cannot leave this page except by signing out.

| Element | Detail |
|---|---|
| Message | "You signed in with a temporary password. Choose a new password to continue." |
| New password | Required. Rules in §4.6 are shown under the field. |
| Confirm new password | Must match. Message M-06 if not. |
| Save password | Sets the password, clears `mustChangePassword`, and goes to the Dashboard with message M-07. |
| Sign out | Link. |

### 5.3 Dashboard (S-03)

**Access:** All roles. Home page after sign-in. (BRD FR-6.1 to FR-6.6)

**Headline tiles,** for active schemes (Appraisal, Planning, On site, On hold):

| Tile | Value |
|---|---|
| Active schemes | Number of active schemes |
| Total homes | Sum of homes |
| Total GDV | Sum of GDV |
| Affordable housing | Affordable % (homes), with affordable % (value) underneath |

**Charts.** Charts cover all statuses **except Dropped** (BRD FR-5.11). Status bars are in lifecycle order.

| Chart | Type | Detail |
|---|---|---|
| Homes by status | Stacked bar | One bar per status, split into the four tenures. |
| GDV by status | Stacked bar | Same as above, using GDV. |
| Tenure mix | Bar showing share of total homes by tenure | Active schemes. |

- Each tenure always uses the same colour on every chart. The colours must be distinguishable for people with colour-vision deficiencies, and each chart has a **Show as table** option with the same figures (FR-6.6).
- Hovering over or tapping a bar segment shows the tenure, status, homes or GDV, and its share.
- Clicking a status bar opens the Pipeline filtered to that status (FR-6.5).

**Empty state:** if the organisation has no schemes, the tiles show 0, the charts are replaced by "No schemes yet", and Admins and Editors see a **New scheme** button.

### 5.4 Pipeline (S-04)

**Access:** All roles. (BRD FR-4.1 to FR-4.7, FR-5.9, FR-5.10, FR-8.1)

**Toolbar**

| Element | Detail |
|---|---|
| Search | Text box. Searches name, address line 1, address line 2, town and postcode, matching any part of the text and ignoring case. Postcode matching also ignores spaces. The list updates 300 ms after the user stops typing. |
| Status filter | Multi-select of the six statuses. **Default: the four active statuses.** A **Reset filters** link returns to the default. |
| Sort | Choice of: Name, Status (lifecycle order), Total homes, Affordable % (homes), Total GDV, Last updated. Each can be ascending or descending. **Default: Last updated, newest first.** Column headers can also be clicked to sort. |
| New scheme | Button. Admin and Editor only. Opens S-06. |
| Export CSV | Button. All roles. Downloads the list as filtered and sorted (§7). |

**Table columns**

| Column | Content |
|---|---|
| Name | Scheme name, as a link to S-05. |
| Location | Town and postcode, for example "Leeds, LS1 4AP". Postcode only if there is no town. |
| Status | Status label, shown as a badge. On hold also shows the status it came from, for example "On hold (from Planning)". |
| Total homes | Number. |
| Affordable | Affordable homes and affordable % (homes), for example "45 (45.0%)". |
| Total GDV | Money. |
| Last updated | Date. |

**Totals panel,** above the table, for **every scheme matching the current search and filter** (not just the current page):

- Number of schemes, total homes, total GDV, affordable homes, affordable % (homes) and affordable % (value).
- An expandable **Breakdown** table: one row per status in the current filter, and one column per tenure, showing homes and GDV, with row and column totals (FR-5.10).

**Paging:** 50 schemes per page, with page numbers, previous and next. Changing the search, filter or sort returns to page 1.

**Remembering the view:** the search, filter, sort and page are kept in the page address, so a user can bookmark or share a view and the browser Back button works.

**Empty states**

- No schemes at all: "No schemes yet." plus **New scheme** for Admins and Editors.
- No matches: "No schemes match your search or filters." plus **Reset filters**.

On narrow screens (below 768 px) each scheme is shown as a card with the same information instead of a table row.

### 5.5 Scheme detail (S-05)

**Access:** All roles. (BRD FR-2.2, FR-7.3)

**Header:** scheme name, status badge, full site address, and "Last updated {date} by {name}".

**Actions,** shown according to role:

| Action | Shown to | Opens |
|---|---|---|
| Edit | Admin, Editor | S-06 |
| Change status | Admin, Editor, when `allowedTransitions` is not empty | D-01 |
| Delete | Admin | D-02 |

**Overview tab**

*Tenure mix table:*

| Tenure | Homes | Average value | GDV | Share of homes | Share of GDV |
|---|---|---|---|---|---|
| Social rent | | | | | |
| Affordable rent | | | | | |
| Shared ownership | | | | | |
| Market sale | | | | | |
| **Total** | H | blended average | G | 100% | 100% |

*Key figures:* total homes, total GDV, affordable homes, affordable % (homes), affordable % (value), blended average value per home. Undefined values are shown as "–" (§4.2).

**History tab:** the scheme's audit events, newest first, 25 at a time with **Load more**. Each entry shows:

- date and time, and the user's name;
- a plain-English summary, for example "Changed status from Planning to Appraisal", "Updated Market sale homes from 50 to 55", "Created the scheme";
- the comment, if there is one.

**Not found:** if the scheme does not exist, has been deleted, or belongs to another organisation, show "This scheme could not be found." with a link back to the Pipeline.

### 5.6 New / Edit scheme (S-06)

**Access:** Admin, Editor. (BRD FR-2.1, FR-2.3, FR-2.4, FR-2.6, FR-2.7)

| Section | Fields |
|---|---|
| Scheme | Name |
| Site address | Address line 1, Address line 2, Town, Postcode |
| Tenure mix | For each of the four tenures: Number of homes, Average value (£) |

- The **status is not on this form.** New schemes start at Appraisal. Status changes use D-01.
- The tenure mix section shows **live totals** as the user types: tenure GDVs, total homes, total GDV and affordable % (homes and value).
- When a tenure's homes is 0, its average value field is cleared and disabled.
- Money fields accept input with or without "£" and commas, for example "£150,000" or "150000".

**Buttons**

| Button | Behaviour |
|---|---|
| Create scheme / Save changes | Validates (§4.1). If valid, saves and goes to S-05 with message M-08 or M-09. If not, shows errors next to each field and a summary at the top linking to each field. |
| Cancel | Goes back without saving. |

If the user tries to leave the page with unsaved changes, the browser asks them to confirm (FR-2.6). If someone else saved the scheme in the meantime, message M-12 is shown (§4.5).

### 5.7 Change status dialog (D-01)

**Access:** Admin, Editor. (BRD FR-3.1 to FR-3.10)

| Element | Detail |
|---|---|
| Current status | Shown as text. |
| New status | Radio buttons, one per entry in `allowedTransitions`, labelled clearly: "Move forward to Planning", "Move back to Appraisal", "Put on hold", "Resume (back to Planning)", "Mark as Complete", "Drop scheme". |
| Comment | Optional text, up to 500 characters, for example "Planning refused". |
| Final-status warning | When Complete or Dropped is selected: "This is final. The scheme's status cannot be changed again." |
| Confirm / Cancel | Confirm makes the change, closes the dialog, refreshes S-05 and shows message M-10. |

If Complete is offered but the scheme has no homes, the option is shown disabled with the reason "Add at least one home before marking the scheme complete."

### 5.8 Delete scheme dialog (D-02)

**Access:** Admin. (BRD FR-2.5)

- Text: "Delete {scheme name}? This permanently removes the scheme. Its history will still be available to Admins under Audit. This cannot be undone."
- The user must type the scheme name to enable the **Delete scheme** button.
- On success, go to the Pipeline with message M-11.

### 5.9 Users (S-07)

**Access:** Admin. (BRD FR-1.3 to FR-1.6, FR-1.2a)

**Table:** name, email, role, state (Active or Removed), date added. Removed users are hidden unless **Show removed users** is ticked.

**Actions on each active user:** Change role, Reset password, Remove. **Actions on each removed user:** Restore. **Add user** button above the table.

| Dialog | Fields and behaviour |
|---|---|
| Add user (D-03) | Name, email, role. On success, shows the temporary-password panel (below). |
| Change role (D-04) | Role choice. Refused with message M-15 if it would leave no Admin. |
| Reset password (D-05) | "Reset the password for {name}? They will be signed out everywhere and must sign in with a new temporary password." On confirm, shows the temporary-password panel. |
| Remove user (D-06) | "Remove {name}? They will no longer be able to sign in. Their name will stay in the history. You can restore them later." Refused with message M-15 if they are the last Admin. |
| Restore user (D-07) | "Restore {name} as {role}? They will need a new temporary password to sign in." On confirm, shows message M-20 and the temporary-password panel. |

**Temporary-password panel:**

- Shows the temporary password in large, clear text, with a **Copy** button.
- Text: "Give this password to {name} securely. It is shown only once and expires on {date, time}. They will be asked to choose a new password when they sign in."
- **Done** closes the panel. The password cannot be shown again. If it is lost, the Admin must reset it again.

### 5.10 Audit (S-08)

**Access:** Admin. (BRD FR-7.4, FR-7.5)

| Tab | Content |
|---|---|
| Deleted schemes | List of deleted schemes: name, deleted on, deleted by. Opening one shows its last recorded details and its full history, as on S-05's History tab. |
| User activity | All `USER` audit events, newest first: date and time, Admin's name, action, user affected, and the change, for example "Changed role from Viewer to Editor". |

Both tabs show 25 entries at a time with **Load more**.

### 5.11 My profile (S-09)

**Access:** All roles. (BRD FR-1.2b)

- Shows the user's name, email, role and organisation. These are read-only; only an Admin can change the role.
- **Change password:** current password, new password, confirm new password. On success, the user's other sessions end and message M-07 is shown. A wrong current password shows message M-05.
- **Sign out** button.

---

## 6. Workflows

### 6.1 Sign in

1. The user enters email and password on S-01.
2. If the account is locked, show M-02 and stop.
3. If the email or password is wrong, add 1 to the failure count. If it reaches 5, lock the account for 15 minutes. Show M-01 and stop.
4. If the password is a temporary one that has expired, show M-03 and stop.
5. Reset the failure count and start a session.
6. If `mustChangePassword` is set, go to S-02. Otherwise go to the requested page or the Dashboard.

### 6.2 Create a scheme

1. An Admin or Editor selects **New scheme** on the Pipeline or Dashboard.
2. They fill in S-06 and select **Create scheme**.
3. The system validates the input (§4.1). If invalid, errors are shown and nothing is saved.
4. The scheme is saved with status Appraisal and version 1, and a `SCHEME_CREATED` event is recorded.
5. S-05 opens with message M-08.

### 6.3 Change a scheme's status

1. An Admin or Editor selects **Change status** on S-05.
2. D-01 shows only the allowed moves (§4.3). They choose one and optionally add a comment.
3. The system checks that the move is still allowed and that the version matches. If not, it shows the error and changes nothing.
4. The status is updated and a `STATUS_CHANGED` event is recorded.

### 6.4 Add a user

1. An Admin selects **Add user** on S-07 and enters name, email and role.
2. The system checks the email is valid and not already used (§4.7).
3. The user is created with a temporary password, `mustChangePassword` set, and the password expiring in 72 hours. A `USER_ADDED` event is recorded.
4. The temporary-password panel shows the password once.
5. The Admin gives the password to the user outside the system.
6. The user signs in and must set a new password (S-02).

### 6.5 Change own password

1. The user opens S-09 and enters their current and new password.
2. The system checks the current password and the new password rules (§4.6).
3. The password is changed and the user's other sessions end.

### 6.6 Admin resets a password

1. The user tells an Admin they have forgotten their password, or are locked out.
2. The Admin selects **Reset password** for that user on S-07 and confirms.
3. The system sets a new temporary password, sets `mustChangePassword`, unlocks the account, ends all the user's sessions and records a `PASSWORD_RESET` event.
4. The temporary-password panel shows the password once. The Admin passes it on.

### 6.7 Export the pipeline

1. Any user sets the search, filter and sort they want on S-04 and selects **Export CSV**.
2. The browser downloads a CSV file of **every** matching scheme (all pages), in the current sort order (§7).

### 6.8 Restore a removed user

1. An Admin ticks **Show removed users** on S-07 and selects **Restore** for the user.
2. The Admin confirms in D-07.
3. The system sets the user's state to `ACTIVE` with their previous role, issues a new temporary password (valid 72 hours, `mustChangePassword` set) and records a `USER_RESTORED` event.
4. The temporary-password panel shows the password once. The Admin passes it on, and the user must set a new password at sign-in (S-02).

---

## 7. CSV export

(BRD FR-8.1 to FR-8.4)

| Property | Value |
|---|---|
| File name | `{organisation-slug}_pipeline_{YYYY-MM-DD}.csv`, using the export date in UK time, for example `acme-homes_pipeline_2026-11-27.csv`. |
| Encoding | UTF-8 with a byte-order mark, so Excel shows characters such as "£" and accents correctly. |
| Format | Comma-separated. Line endings CRLF. Text containing commas, quotes or line breaks is wrapped in double quotes, with any quotes inside doubled. |
| Content | One header row, then one row per matching scheme, in the current sort order. No totals row. |
| Safety | A text value starting with `=`, `+`, `-`, `@`, tab or carriage return has a single quote (`'`) added in front, so that a spreadsheet does not run it as a formula. |

**Columns, in order:**

| # | Header | Content |
|---:|---|---|
| 1 | Scheme name | Text |
| 2 | Address line 1 | Text |
| 3 | Address line 2 | Text, may be empty |
| 4 | Town | Text, may be empty |
| 5 | Postcode | Text |
| 6 | Status | Label, for example `On site` |
| 7 | On hold from | Status label if On hold, otherwise empty |
| 8–10 | Social rent homes / Social rent average value / Social rent GDV | Numbers |
| 11–13 | Affordable rent homes / Affordable rent average value / Affordable rent GDV | Numbers |
| 14–16 | Shared ownership homes / Shared ownership average value / Shared ownership GDV | Numbers |
| 17–19 | Market sale homes / Market sale average value / Market sale GDV | Numbers |
| 20 | Total homes | Whole number |
| 21 | Total GDV | Number |
| 22 | Affordable homes | Whole number |
| 23 | Affordable % (homes) | Number, 1 decimal place, empty if undefined |
| 24 | Affordable % (value) | Number, 1 decimal place, empty if undefined |
| 25 | Last updated | `YYYY-MM-DD HH:mm`, UK time |

Money values are plain numbers with 2 decimal places, with no "£" and no thousands separators, for example `150000.00` (FR-8.3).

---

## 8. Messages

| ID | Where | Text |
|---|---|---|
| M-01 | Sign in | Email or password is incorrect. |
| M-02 | Sign in | Too many failed attempts. Try again in 15 minutes, or ask an Admin to reset your password. |
| M-03 | Sign in | Your temporary password has expired. Ask an Admin to reset your password. |
| M-04 | Sign in | Your session has ended. Sign in again to continue. |
| M-05 | Change password | Your current password is incorrect. |
| M-06 | Change password | The passwords do not match. |
| M-07 | Change password | Your password has been changed. |
| M-08 | Scheme | Scheme created. |
| M-09 | Scheme | Changes saved. |
| M-10 | Scheme | Status changed to {status}. |
| M-11 | Scheme | {name} has been deleted. |
| M-12 | Scheme | Someone else has changed this scheme since you opened it. Reload to see the latest version. Your changes have not been saved. |
| M-13 | Users | {name} has been added. |
| M-14 | Users | A user with this email address already exists. |
| M-15 | Users | Your organisation must have at least one Admin. |
| M-16 | Users | {name}'s role has been changed to {role}. |
| M-17 | Users | {name} has been removed. |
| M-20 | Users | {name} has been restored as {role}. |
| M-18 | Any | You do not have permission to do this. |
| M-19 | Any | Something went wrong. Please try again. If the problem continues, contact support and quote reference {traceId}. |

Validation messages are listed in §4.1.

---

## 9. Access control summary

| Function | Admin | Editor | Viewer | Server check |
|---|:---:|:---:|:---:|---|
| Dashboard, Pipeline, Scheme detail, History | ✅ | ✅ | ✅ | Signed in |
| Export CSV | ✅ | ✅ | ✅ | Signed in |
| Create and edit schemes | ✅ | ✅ | ❌ | Role ∈ {Admin, Editor} |
| Change status | ✅ | ✅ | ❌ | Role ∈ {Admin, Editor} |
| Delete scheme | ✅ | ❌ | ❌ | Role = Admin |
| Users: add, change role, reset password, remove, restore | ✅ | ❌ | ❌ | Role = Admin |
| Audit: deleted schemes, user activity | ✅ | ❌ | ❌ | Role = Admin |
| My profile, change own password | ✅ | ✅ | ✅ | Signed in |

Every API endpoint checks the user's role and organisation on the server (BRD FR-1.7). Hiding buttons in the interface is for convenience only and is not relied on for security.

---

## 10. REST API

### 10.1 General

| Item | Rule |
|---|---|
| Base path | `/api/v1` |
| Format | JSON (UTF-8), except the CSV export. Field names in camel case. |
| Authentication | Session cookie set at sign-in: `HttpOnly`, `Secure`, `SameSite=Lax`. Requests that change data must also send the `X-CSRF-Token` header returned by sign-in and `GET /auth/me`. |
| Money | Decimal **strings** with 2 decimal places, for example `"150000.00"`, so no precision is lost (BRD NFR-7). |
| Percentages | Decimal strings with 4 decimal places, for example `"45.0000"`, or `null` when undefined. |
| Dates | ISO 8601 in UTC, for example `"2026-11-27T10:15:00Z"`. |
| IDs | UUIDs. |
| Trace identifier | Every response carries an `X-Trace-Id` header (§10.1.1). |

#### 10.1.1 Trace identifier

So that any request can be traced back when there is a problem (BRD NFR-11):

- **Every** API response, successful or not, including the CSV export, `204 No Content` responses and the operator API, includes the header `X-Trace-Id`. Its value is the trace identifier of the HTTP request that produced the response (for example the request context's `TraceIdentifier`).
- Every error body also includes the same value as `error.traceId` (§10.2).
- The value is an opaque text string of at most 128 characters. Clients must not rely on its format.
- If a request arrives with a valid W3C `traceparent` header, the system continues that trace instead of starting a new one, so that a request can be followed from end to end.
- The trace identifier is written to every server log entry made while handling the request, and to every audit event the request records (§3.7). It is never used for security decisions.
- When the user interface shows message M-19 (unexpected error) or M-12 (conflicting edit), it also shows "Reference: {traceId}" with a **Copy** button, so the user can quote it to support.

How trace identifiers are generated, propagated and stored in logs is covered in the TSD.

### 10.2 Errors

Every error uses this shape:

```json
{
  "error": {
    "code": "VALIDATION_FAILED",
    "message": "Some fields are not valid.",
    "traceId": "00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-01",
    "fields": [
      { "field": "tenures.socialRent.averageValue", "rule": "V-11", "message": "Enter an average value for Social rent." }
    ]
  }
}
```

`traceId` is always present (§10.1.1). `fields` is only present for validation errors.

| HTTP status | `code` | When |
|---|---|---|
| 400 | `VALIDATION_FAILED` | Input breaks a rule in §4.1 or §4.6. |
| 400 | `BAD_REQUEST` | Badly formed request, for example invalid JSON or an unknown query value. |
| 401 | `UNAUTHENTICATED` | No valid session, or the session has expired. |
| 401 | `INVALID_CREDENTIALS` | Wrong email or password at sign-in. |
| 401 | `TEMPORARY_PASSWORD_EXPIRED` | Sign-in with an expired temporary password. |
| 403 | `FORBIDDEN` | The user's role does not allow the action. |
| 403 | `PASSWORD_CHANGE_REQUIRED` | The user must change their temporary password first. |
| 403 | `CSRF_FAILED` | Missing or wrong CSRF token. |
| 404 | `NOT_FOUND` | The item does not exist or belongs to another organisation. |
| 409 | `DUPLICATE_NAME` | Scheme name already used in the organisation. |
| 409 | `DUPLICATE_EMAIL` | Email already used. |
| 409 | `VERSION_CONFLICT` | Someone else changed the scheme first (§4.5). |
| 422 | `INVALID_TRANSITION` | Status change not allowed (§4.3). |
| 422 | `NO_HOMES` | Moving to Complete with no homes. |
| 422 | `LAST_ADMIN` | Would leave the organisation without an Admin. |
| 422 | `NOT_REMOVED` | Restoring a user who is not removed. |
| 423 | `ACCOUNT_LOCKED` | Account temporarily locked. |
| 429 | `TOO_MANY_REQUESTS` | Too many sign-in attempts from one IP address in a minute (TSD §5.1). |
| 500 | `INTERNAL_ERROR` | Unexpected error. No internal details are returned. |

### 10.3 Endpoint summary

| Method | Path | Purpose | Roles |
|---|---|---|---|
| POST | `/auth/sign-in` | Sign in | Public |
| POST | `/auth/sign-out` | Sign out | Signed in |
| GET | `/auth/me` | Current user and organisation | Signed in* |
| POST | `/auth/change-password` | Change own password | Signed in* |
| GET | `/schemes` | List, search, filter, sort, with totals | All |
| POST | `/schemes` | Create scheme | Admin, Editor |
| GET | `/schemes/{id}` | Get one scheme | All |
| PUT | `/schemes/{id}` | Update details and tenure mix | Admin, Editor |
| DELETE | `/schemes/{id}` | Delete scheme | Admin |
| POST | `/schemes/{id}/status` | Change status | Admin, Editor |
| GET | `/schemes/{id}/history` | Scheme history | All |
| GET | `/schemes/export` | CSV export | All |
| GET | `/dashboard` | Dashboard figures | All |
| GET | `/users` | List users | Admin |
| POST | `/users` | Add user | Admin |
| PATCH | `/users/{id}` | Change role | Admin |
| DELETE | `/users/{id}` | Remove user | Admin |
| POST | `/users/{id}/reset-password` | Reset password | Admin |
| POST | `/users/{id}/restore` | Restore removed user | Admin |
| GET | `/audit/deleted-schemes` | List deleted schemes | Admin |
| GET | `/audit/deleted-schemes/{id}` | Deleted scheme details and history | Admin |
| GET | `/audit/users` | User activity | Admin |
| POST | `/operator/organisations` | Create organisation and first Admin | Platform operator |

\* Also allowed while `mustChangePassword` is set. Every other endpoint returns `PASSWORD_CHANGE_REQUIRED` in that case.

### 10.4 Authentication

**`POST /auth/sign-in`**

```json
{ "email": "sam@acme-homes.co.uk", "password": "••••••••••••" }
```

`200 OK` sets the session cookie and returns:

```json
{
  "user": { "id": "…", "name": "Sam Patel", "email": "sam@acme-homes.co.uk", "role": "EDITOR", "mustChangePassword": false },
  "organisation": { "id": "…", "name": "Acme Homes" },
  "csrfToken": "…"
}
```

Errors: `INVALID_CREDENTIALS`, `ACCOUNT_LOCKED`, `TEMPORARY_PASSWORD_EXPIRED`.

**`POST /auth/sign-out`** — `204 No Content`. Ends the session.

**`GET /auth/me`** — `200 OK` with the same body as sign-in.

**`POST /auth/change-password`**

```json
{ "currentPassword": "…", "newPassword": "…" }
```

`204 No Content`. Clears `mustChangePassword` and ends the user's other sessions. Errors: `VALIDATION_FAILED` (wrong current password, or new password breaks the rules).

`currentPassword` may be left out **only while the user must replace a temporary password**: the forced change page (S-02) does not ask for it, because the user typed the temporary password to sign in moments before. In every other case it is required.

### 10.5 Schemes

**Scheme object** (returned by create, get, update and status change):

```json
{
  "id": "6f1c…",
  "name": "Riverside Quarter",
  "addressLine1": "12 Wharf Road",
  "addressLine2": null,
  "town": "Leeds",
  "postcode": "LS1 4AP",
  "status": "PLANNING",
  "onHoldFromStatus": null,
  "tenures": {
    "socialRent":      { "homes": 20, "averageValue": "150000.00", "gdv": "3000000.00",  "shareOfHomes": "20.0000", "shareOfGdv": "11.4723" },
    "affordableRent":  { "homes": 10, "averageValue": "180000.00", "gdv": "1800000.00",  "shareOfHomes": "10.0000", "shareOfGdv": "6.8834" },
    "sharedOwnership": { "homes": 15, "averageValue": "250000.00", "gdv": "3750000.00",  "shareOfHomes": "15.0000", "shareOfGdv": "14.3403" },
    "marketSale":      { "homes": 55, "averageValue": "320000.00", "gdv": "17600000.00", "shareOfHomes": "55.0000", "shareOfGdv": "67.3040" }
  },
  "metrics": {
    "totalHomes": 100,
    "totalGdv": "26150000.00",
    "affordableHomes": 45,
    "affordableGdv": "8550000.00",
    "affordablePercentHomes": "45.0000",
    "affordablePercentValue": "32.6960",
    "blendedAverageValue": "261500.00"
  },
  "allowedTransitions": ["APPRAISAL", "ON_SITE", "ON_HOLD", "DROPPED"],
  "version": 3,
  "createdAt": "2026-11-20T09:00:00Z",
  "createdBy": { "id": "…", "name": "Sam Patel" },
  "updatedAt": "2026-11-27T10:15:00Z",
  "updatedBy": { "id": "…", "name": "Sam Patel" }
}
```

**`GET /schemes`** — query parameters:

| Parameter | Type | Default | Notes |
|---|---|---|---|
| `q` | Text | none | Search (§5.4). |
| `status` | Repeatable status code | The four active statuses | For example `?status=PLANNING&status=ON_SITE`. |
| `sort` | `name` \| `status` \| `totalHomes` \| `affordablePercentHomes` \| `totalGdv` \| `updatedAt` | `updatedAt` | Ties are broken by name, A to Z. |
| `order` | `asc` \| `desc` | `desc` | |
| `page` | Whole number, from 1 | 1 | |
| `pageSize` | Whole number, 1 to 100 | 50 | |

`200 OK`:

```json
{
  "items": [ { "…": "summary of each scheme: id, name, town, postcode, status, onHoldFromStatus, metrics, updatedAt" } ],
  "page": 1,
  "pageSize": 50,
  "totalItems": 132,
  "totalPages": 3,
  "summary": {
    "schemeCount": 132,
    "totals": { "totalHomes": 0, "totalGdv": "0.00", "affordableHomes": 0, "affordablePercentHomes": null, "affordablePercentValue": null, "byTenure": { "socialRent": { "homes": 0, "gdv": "0.00" }, "…": {} } },
    "byStatus": [ { "status": "APPRAISAL", "schemeCount": 0, "totalHomes": 0, "totalGdv": "0.00", "byTenure": { "…": {} } } ]
  }
}
```

`summary` covers **all** matching schemes, not just the current page.

**`POST /schemes`** — body:

```json
{
  "name": "Riverside Quarter",
  "addressLine1": "12 Wharf Road",
  "addressLine2": null,
  "town": "Leeds",
  "postcode": "ls14ap",
  "tenures": {
    "socialRent":      { "homes": 20, "averageValue": "150000" },
    "affordableRent":  { "homes": 10, "averageValue": "180000" },
    "sharedOwnership": { "homes": 15, "averageValue": "250000" },
    "marketSale":      { "homes": 55, "averageValue": "320000" }
  }
}
```

All four tenures must be present. `status` must not be sent; if it is, the request is refused with `BAD_REQUEST`. `201 Created` returns the scheme object, with a `Location` header. Errors: `VALIDATION_FAILED`, `DUPLICATE_NAME`, `FORBIDDEN`.

**`GET /schemes/{id}`** — `200 OK` with the scheme object. Error: `NOT_FOUND`.

**`PUT /schemes/{id}`** — same body as create, plus `"version": 3`. Replaces name, address and tenure mix. `200 OK` returns the updated scheme object. Errors: `VALIDATION_FAILED`, `DUPLICATE_NAME`, `VERSION_CONFLICT`, `NOT_FOUND`, `FORBIDDEN`.

**`DELETE /schemes/{id}?version=3`** — `204 No Content`. Errors: `VERSION_CONFLICT`, `NOT_FOUND`, `FORBIDDEN`.

**`POST /schemes/{id}/status`**

```json
{ "toStatus": "APPRAISAL", "comment": "Planning refused", "version": 3 }
```

To resume a scheme that is on hold, send `toStatus` equal to its `onHoldFromStatus`. `200 OK` returns the updated scheme object. Errors: `INVALID_TRANSITION`, `NO_HOMES`, `VERSION_CONFLICT`, `VALIDATION_FAILED` (comment too long), `NOT_FOUND`, `FORBIDDEN`.

**`GET /schemes/{id}/history?page=1&pageSize=25`** — `200 OK`:

```json
{
  "items": [
    {
      "id": "…",
      "occurredAt": "2026-11-27T10:15:00Z",
      "actor": { "id": "…", "name": "Sam Patel" },
      "action": "STATUS_CHANGED",
      "changes": [ { "field": "status", "oldValue": "PLANNING", "newValue": "APPRAISAL" } ],
      "comment": "Planning refused"
    }
  ],
  "page": 1, "pageSize": 25, "totalItems": 7, "totalPages": 1
}
```

### 10.6 Export and dashboard

**`GET /schemes/export`** — accepts `q`, `status`, `sort` and `order`, as for `GET /schemes`. Ignores paging. `200 OK` with `Content-Type: text/csv; charset=utf-8` and `Content-Disposition: attachment; filename="…"`. Body as in §7.

**`GET /dashboard`** — `200 OK`:

```json
{
  "headline": { "activeSchemes": 0, "totalHomes": 0, "totalGdv": "0.00", "affordablePercentHomes": null, "affordablePercentValue": null },
  "byStatus": [ { "status": "APPRAISAL", "byTenure": { "socialRent": { "homes": 0, "gdv": "0.00" }, "…": {} } } ],
  "tenureMix": { "socialRent": { "homes": 0, "shareOfHomes": null }, "…": {} }
}
```

`headline` and `tenureMix` cover active schemes. `byStatus` covers every status except Dropped, in lifecycle order (§5.3).

### 10.7 Users

**User object:** `{ "id", "name", "email", "role", "state", "createdAt" }`.

| Endpoint | Body | Success | Errors |
|---|---|---|---|
| `GET /users?includeRemoved=false` | — | `200` with `{ "items": [user, …] }` | `FORBIDDEN` |
| `POST /users` | `{ "name", "email", "role" }` | `201` with `{ "user": {…}, "temporaryPassword": "…", "temporaryPasswordExpiresAt": "…" }` | `VALIDATION_FAILED`, `DUPLICATE_EMAIL`, `FORBIDDEN` |
| `PATCH /users/{id}` | `{ "role" }` | `200` with the user | `LAST_ADMIN`, `NOT_FOUND`, `FORBIDDEN` |
| `DELETE /users/{id}` | — | `204` | `LAST_ADMIN`, `NOT_FOUND`, `FORBIDDEN` |
| `POST /users/{id}/reset-password` | — | `200` with `{ "temporaryPassword": "…", "temporaryPasswordExpiresAt": "…" }` | `NOT_FOUND`, `FORBIDDEN` |
| `POST /users/{id}/restore` | — | `200` with `{ "user": {…}, "temporaryPassword": "…", "temporaryPasswordExpiresAt": "…" }` | `NOT_REMOVED`, `NOT_FOUND`, `FORBIDDEN` |

The temporary password appears **only** in these responses and is never available again. Responses containing it are sent with `Cache-Control: no-store`.

### 10.8 Audit

| Endpoint | Success |
|---|---|
| `GET /audit/deleted-schemes?page=&pageSize=` | `200` with items `{ "schemeId", "name", "deletedAt", "deletedBy": { "id", "name" } }` |
| `GET /audit/deleted-schemes/{schemeId}` | `200` with `{ "lastKnown": { scheme fields as at deletion }, "history": [ audit events ] }` |
| `GET /audit/users?page=&pageSize=` | `200` with paged `USER` audit events |

All three are Admin only. Errors: `FORBIDDEN`, `NOT_FOUND`.

### 10.9 Operator

**`POST /operator/organisations`** — authenticated with an operator API key in the `Authorization: Bearer …` header. This key is separate from user sessions and is never given to organisations.

```json
{ "organisationName": "Acme Homes", "adminName": "Alex Morgan", "adminEmail": "alex@acme-homes.co.uk" }
```

`201 Created`:

```json
{
  "organisation": { "id": "…", "name": "Acme Homes", "slug": "acme-homes" },
  "admin": { "id": "…", "name": "Alex Morgan", "email": "alex@acme-homes.co.uk", "role": "ADMIN" },
  "temporaryPassword": "…",
  "temporaryPasswordExpiresAt": "…"
}
```

Errors: `UNAUTHENTICATED` (missing or wrong key), `VALIDATION_FAILED`, `DUPLICATE_EMAIL`, `DUPLICATE_NAME` (organisation name).

---

## 11. Non-functional requirements — how they are met

| BRD | Specification |
|---|---|
| NFR-1 Security | HTTPS only, with HTTP redirected to HTTPS. Password hashing, lockout and session rules in §4.6. Secure cookies and CSRF tokens in §10.1. |
| NFR-2 Data isolation | Every query is limited by `organisationId` (§4.8). Automated tests check that each endpoint returns 404 for another organisation's data. |
| NFR-3 Privacy | Only the personal data needed is stored: user name and email. Passwords are never logged or shown in history. |
| NFR-4 Performance | `GET /schemes` (with totals) and `GET /dashboard` respond within 2 seconds for an organisation with 1,000 schemes. Search, filter, sort and totals are done on the server. |
| NFR-5 Usability | Responsive layouts from 360 px wide (§5.4 cards, §2.3 menu). Supported browsers as in the BRD. |
| NFR-6 Accessibility | WCAG 2.2 AA: every field has a label, errors are linked to their fields, everything works by keyboard, dialogs keep keyboard focus inside them, and charts have a table view (§5.3). |
| NFR-7 Accuracy | Exact decimal arithmetic and decimal strings in the API (§4.2, §10.1). |
| NFR-8 Reliability | A save is only confirmed to the user once it is stored. No backups (out of scope, BRD v1.5). |
| NFR-9 Localisation | UK English, £, DD/MM/YYYY, Europe/London time zone (§1.3). |
| NFR-10 Maintainability | Automated tests cover the validation rules (§4.1), calculations (§4.2), every allowed and refused status change (§4.3), permissions (§9) and the acceptance criteria in BRD §10. |
| NFR-11 Request traceability | `X-Trace-Id` header on every response, `traceId` in every error body, server logs and audit events, and a reference shown to users on unexpected errors (§10.1.1). |

---

## 12. Traceability matrix

| BRD requirement | FSD section(s) |
|---|---|
| FR-1.1 Organisation isolation | §4.8, §10.1 |
| FR-1.2 Sign-in | §4.6, §5.1, §6.1, §10.4 |
| FR-1.2a Admin-only password reset | §4.6, §5.9, §6.6, §10.7 |
| FR-1.2b Change own password | §5.11, §6.5, §10.4 |
| FR-1.3 One organisation and role per user | §3.3 |
| FR-1.4 Add users | §5.9, §6.4, §10.7 |
| FR-1.5 Change role, remove and restore users | §4.7, §5.9, §6.8, §10.7 |
| FR-1.6 At least one Admin | §4.7 |
| FR-1.7 Server-side permissions | §9 |
| FR-1.8 Operator creates organisations | §2.1, §10.9 |
| FR-2.1 to FR-2.4 Create, view, edit, validate | §3.4, §3.5, §4.1, §5.5, §5.6, §6.2, §10.5 |
| FR-2.5 Delete | §4.4, §5.8, §10.5 |
| FR-2.6 Unsaved-changes warning | §5.6 |
| FR-2.7 Conflicting edits | §4.5 |
| FR-3.1 to FR-3.10 Status lifecycle | §3.6, §4.3, §5.7, §6.3, §10.5 |
| FR-4.1 to FR-4.7 Pipeline | §5.4, §10.5 |
| FR-5.1 to FR-5.12 Calculations | §4.2, §5.4, §5.5, §10.5 |
| FR-6.1 to FR-6.6 Dashboard | §5.3, §10.6 |
| FR-7.1 to FR-7.5 Change history | §3.7, §5.5, §5.10, §10.5, §10.8 |
| FR-8.1 to FR-8.4 CSV export | §6.7, §7, §10.6 |
| NFR-1 to NFR-10 | §11 |
| NFR-11 Request traceability | §3.7, §8 (M-19), §10.1.1, §10.2, §11 |

---

## 13. Specification decisions

These details are not set by the BRD. They were chosen here to make the behaviour precise and have been reviewed and approved.

| ID | Decision |
|---|---|
| S-1 | Upper limits: 10,000 homes per tenure and £10,000,000 average value per home, to catch typing mistakes. |
| S-2 | Town is optional. The BRD only requires one address line and a postcode. |
| S-3 | Temporary passwords are valid for 72 hours. |
| S-4 | Email addresses are unique across the whole platform, because the email is the sign-in name and each user belongs to one organisation. |
| S-5 | **Changed in v1.1:** an Admin can restore a removed user. The user gets back the role they had and a new temporary password (§4.7, §6.8). Because a removed user can come back, their email address cannot be reused for a new user. |
| S-6 | Deleting a scheme frees its name for reuse. |
| S-7 | Deleting a scheme requires typing its name to confirm. |
| S-8 | The dashboard charts include Complete schemes but not Dropped ones. The headline tiles cover active schemes only. |
| S-9 | The default pipeline sort is Last updated, newest first. |
| S-10 | The CSV file name includes the organisation, for example `acme-homes_pipeline_2026-11-27.csv`. This follows BRD FR-8.4 (the BRD's example name left the organisation out). |
| S-11 | The platform operator works only through the operator API. There is no operator user interface in this version. |
| S-12 | **Added in v1.1:** the trace identifier is returned in the `X-Trace-Id` header and in error bodies, and shown to users only on unexpected errors and conflicting edits. Its generation, propagation and logging are left to the TSD. |
