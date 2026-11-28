# Housing Scheme Tracker — Business Requirements Document (BRD)

| Item | Detail |
|---|---|
| Document | Business Requirements Document |
| Version | 1.5 |
| Date | 28 November 2026 |
| Status | **Final — approved** |

### Change log

| Version | Date | Change |
|---|---|---|
| 0.1 | 26 November 2026 | First draft for review, with assumptions and open questions. |
| 1.0 | 27 November 2026 | Assumptions confirmed. Open questions resolved as decisions (§12) and folded into the scope and requirements. Document finalised. |
| 1.1 | 27 November 2026 | Removed self-service password reset. Only Admins can reset a user's password (FR-1.2a, D-7). |
| 1.2 | 27 November 2026 | Project named Housing Scheme Tracker. |
| 1.3 | 27 November 2026 | Users are added with a system-generated temporary password instead of an email invite (FR-1.4, D-8). Users can change their own password (FR-1.2b, D-9). |
| 1.4 | 27 November 2026 | Admins can restore removed users (FR-1.5, D-10). Added request traceability (NFR-11). |
| 1.5 | 28 November 2026 | Backups moved out of scope (NFR-8, §4.2). |

---

## 1. Purpose

This document sets out the business requirements for **Housing Scheme Tracker**, a web application that helps housing developers keep track of the **pipeline of housing schemes** they are planning and delivering.

It says **what** the application must do and **why**. It does not say how the application is built. Technology choices are out of scope for this document.

## 2. Background

A housing developer manages a pipeline of schemes. Each scheme:

- has a **name** and a **site address**;
- moves through a lifecycle of **statuses** (appraisal, planning, on site, complete);
- delivers a **mix of homes by tenure**: social rent, affordable rent, shared ownership and market sale. Each tenure has a **number of homes** and an **average value per home**.

Developers today often track this in spreadsheets, which are hard to share, error-prone, and don't give a reliable, consistent view of the whole pipeline. The application replaces that with one shared source of truth for each organisation.

## 3. Business objectives

| ID | Objective |
|---|---|
| BO-1 | Give each developer organisation one reliable record of every scheme in its pipeline. |
| BO-2 | Show at a glance how many homes, and how much value (GDV), the pipeline will deliver, by tenure and by status. |
| BO-3 | Make it easy to see the affordable-housing contribution of each scheme and of the whole pipeline. |
| BO-4 | Keep status changes controlled and traceable, so the pipeline reflects reality. |
| BO-5 | Keep each organisation's data private from every other organisation. |

## 4. Scope

### 4.1 In scope

- Several organisations, each with its own private pipeline and users.
- User roles within an organisation (Admin, Editor, Viewer).
- Creating, viewing, editing and deleting schemes, including their tenure mix.
- A pipeline list with search, filter and sort.
- Controlled status changes (lifecycle rules).
- Calculated metrics per scheme and across the pipeline.
- A dashboard with charts.
- Change history (audit trail).
- CSV export.

### 4.2 Out of scope (for this version)

- Detailed financial appraisal (build costs, land costs, profit, cash flow, residual land value).
- Grant funding, Section 106 obligations or planning-application tracking beyond status.
- Rent and income modelling (rented homes are recorded at a capital valuation only).
- Document storage (drawings, planning documents).
- Integration with external systems such as accounting software, Homes England or the Land Registry.
- Mobile apps (the web application must still be usable on a phone or tablet; see NFR-5).
- Phasing of a scheme into several sub-phases or blocks.
- Self-service sign-up of new organisations (organisations are set up by a platform operator).
- Single sign-on (for example Microsoft 365). Sign-in is by email and password.
- Self-service password reset (for example a "forgot password" email). Only Admins can reset passwords.
- Data backups of any kind. The business accepts that data cannot be recovered if the server or its storage is lost.
- Reopening a scheme that is Complete or Dropped.
- Extra scheme fields such as local authority, target start or completion dates, or scheme reference number.
- Affordable-housing targets and comparison against them.

## 5. Stakeholders and users

| Role | Description |
|---|---|
| **Organisation** | A housing developer (for example a housing association or private developer) using the application. Organisations are fully separate from one another. |
| **Admin** | Can do everything within their organisation: manage users and roles, and create, edit, change the status of and delete schemes. |
| **Editor** | Can create and edit schemes and change their status. Cannot manage users or delete schemes. |
| **Viewer** | Read-only. Can view schemes, the pipeline, the dashboard and history, and can export CSV. |

### 5.1 Permissions matrix

| Action | Admin | Editor | Viewer |
|---|:---:|:---:|:---:|
| View pipeline, schemes, dashboard | ✅ | ✅ | ✅ |
| Search, filter, sort | ✅ | ✅ | ✅ |
| Export CSV | ✅ | ✅ | ✅ |
| View change history | ✅ | ✅ | ✅ |
| Create scheme | ✅ | ✅ | ❌ |
| Edit scheme details and tenure mix | ✅ | ✅ | ❌ |
| Change scheme status | ✅ | ✅ | ❌ |
| Delete scheme | ✅ | ❌ | ❌ |
| Add, remove and restore users, and change roles | ✅ | ❌ | ❌ |
| Reset a user's password | ✅ | ❌ | ❌ |
| Change own password | ✅ | ✅ | ✅ |

## 6. Domain model

### 6.1 Scheme

| Field | Type | Required | Rules |
|---|---|:---:|---|
| Name | Text (max 150 chars) | Yes | Must be unique within the organisation, ignoring case. |
| Site address | Address lines, town, postcode | Yes | At least one address line and a postcode. The postcode must be in a valid UK format. |
| Status | One of the statuses in §6.3 | Yes | New schemes start at **Appraisal**. Changes follow the rules in §7.3. |
| Tenure mix | Four tenure lines (§6.2) | Yes | All four tenures are always present and default to 0 homes. |
| Created / last updated | Date, time and user | System | Set automatically. |

### 6.2 Tenure line

Each scheme has exactly one line for each of these four tenures:

| Tenure | Affordable? | Meaning of "average value" |
|---|:---:|---|
| Social rent | Yes | Average capital valuation per home (GBP) |
| Affordable rent | Yes | Average capital valuation per home (GBP) |
| Shared ownership | Yes | Average sale price, full market value per home (GBP) |
| Market sale | No | Average sale price per home (GBP) |

| Field | Type | Rules |
|---|---|---|
| Number of homes | Whole number | 0 or more. |
| Average value per home | Money (GBP, £) | 0 or more, to 2 decimal places. **Required and greater than 0 when number of homes is greater than 0.** Ignored when number of homes is 0. |

### 6.3 Statuses

| Status | Meaning | Final? |
|---|---|:---:|
| Appraisal | The site is being assessed for viability. | No |
| Planning | Planning permission is being sought. | No |
| On site | Under construction. | No |
| Complete | Construction finished and homes delivered. | Yes |
| On hold | Paused. The app remembers the status the scheme was in before it went on hold. | No |
| Dropped | Abandoned and no longer being pursued. | Yes |

## 7. Functional requirements

Priority uses MoSCoW: **M** = Must, **S** = Should, **C** = Could.

### 7.1 Organisations and users

| ID | Requirement | Priority |
|---|---|:---:|
| FR-1.1 | The system supports several organisations. Each organisation's schemes, users and history are visible only to its own users. | M |
| FR-1.2 | Users must sign in with their email address and password to use the application. Unauthenticated users see nothing except the sign-in page. | M |
| FR-1.2a | Users cannot reset their own password. Only an Admin can reset the password of a user in their organisation. | M |
| FR-1.2b | A signed-in user can change their own password by entering their current password. A forgotten password can only be reset by an Admin (FR-1.2a). | M |
| FR-1.3 | Each user belongs to one organisation and has exactly one role: Admin, Editor or Viewer. | M |
| FR-1.4 | An Admin can add users to their organisation, identified by their email address, and assign a role. The system generates a temporary password that the Admin passes to the user, who must change it at first sign-in. | M |
| FR-1.5 | An Admin can change a user's role, remove a user from the organisation, or restore a removed user. | M |
| FR-1.6 | Every organisation must always have at least one Admin, so the last Admin cannot be removed or downgraded. | M |
| FR-1.7 | The system enforces the permissions in §5.1 on the server as well as in the user interface. | M |
| FR-1.8 | New organisations are set up by a platform operator, who creates the organisation and its first Admin. There is no self-service sign-up. | M |

### 7.2 Scheme management

| ID | Requirement | Priority |
|---|---|:---:|
| FR-2.1 | Admins and Editors can create a scheme by entering a name, site address and tenure mix. The status is set to Appraisal. | M |
| FR-2.2 | All users can open a scheme to see its details, tenure mix, calculated metrics (§7.5), current status and history. | M |
| FR-2.3 | Admins and Editors can edit a scheme's name, address and tenure mix whatever its status, including Complete and Dropped, so that corrections can be made. | M |
| FR-2.4 | The validation rules in §6 are applied when a scheme is saved, with clear error messages next to the fields at fault. | M |
| FR-2.5 | Admins can delete a scheme after confirming. Deletion is permanent and is recorded in the history (§7.7). | M |
| FR-2.6 | The application warns the user if they try to leave a scheme form with unsaved changes. | S |
| FR-2.7 | If two users edit the same scheme at once, the second save is rejected with a message asking the user to reload, so that one user's changes do not silently overwrite another's. | S |

### 7.3 Status lifecycle

Allowed moves: **forward or back one step** through the main stages, plus moves to and from On hold, and to Dropped.

```
            ┌──────────┐     ┌──────────┐     ┌──────────┐     ┌──────────┐
            │ Appraisal│ ⇄   │ Planning │ ⇄   │ On site  │ →   │ Complete │ (final)
            └──────────┘     └──────────┘     └──────────┘     └──────────┘
                  │                │                │
                  └──── On hold (returns to the status it came from) ─┘
                  │                │                │
                  └──────────────── Dropped (final) ─┘
```

| ID | Requirement | Priority |
|---|---|:---:|
| FR-3.1 | A scheme can move **forward one step**: Appraisal → Planning → On site → Complete. | M |
| FR-3.2 | A scheme can move **back one step**: Planning → Appraisal, or On site → Planning (for example after a refused planning application). | M |
| FR-3.3 | A scheme in Appraisal, Planning or On site can be put **On hold**. The system records the status it came from. | M |
| FR-3.4 | A scheme On hold can only be **resumed** to the status it was in before going on hold, or be **Dropped**. | M |
| FR-3.5 | A scheme in Appraisal, Planning, On site or On hold can be **Dropped**. | M |
| FR-3.6 | **Complete** and **Dropped** are final. No status change is allowed from them, and no user (including Admins) can reopen them. | M |
| FR-3.7 | Skipping stages (for example Appraisal → On site) is not allowed. | M |
| FR-3.8 | The user interface offers only the moves that are allowed from the current status. The server rejects any other move. | M |
| FR-3.9 | A scheme cannot move to **Complete** unless it has at least one home in total. | M |
| FR-3.10 | When changing status, the user can add an optional comment (for example "planning refused"), which is stored in the history. | S |

### 7.4 Pipeline view, search, filter and sort

| ID | Requirement | Priority |
|---|---|:---:|
| FR-4.1 | All users can see a pipeline list of their organisation's schemes, showing name, address (town and postcode), status, total homes, affordable homes and %, and total GDV. | M |
| FR-4.2 | Users can **search** schemes by name or address (any part of the text, ignoring case). | M |
| FR-4.3 | Users can **filter** the list by one or more statuses. | M |
| FR-4.4 | Users can **sort** the list by name, status (in lifecycle order), total homes, affordable %, total GDV or last updated date. | M |
| FR-4.5 | By default the list shows active schemes (Appraisal, Planning, On site, On hold). Complete and Dropped schemes are shown when the user includes them in the status filter. | S |
| FR-4.6 | The list shows the totals (§7.5.2) for the schemes currently filtered. | S |
| FR-4.7 | The list is paginated, or loads more as the user scrolls, once there are more than 50 schemes. | S |

### 7.5 Calculations and metrics

All money values are in GBP (£) and shown to whole pounds, with thousands separators (for example £12,450,000). Percentages are shown to 1 decimal place. Calculations use the stored values. Only the displayed values are rounded.

#### 7.5.1 Per scheme

| ID | Metric | Definition |
|---|---|---|
| FR-5.1 | **Tenure GDV** | Number of homes × average value per home, for each tenure. |
| FR-5.2 | **Total homes** | Sum of homes across all four tenures. |
| FR-5.3 | **Total GDV** | Sum of the four tenure GDVs. |
| FR-5.4 | **Affordable homes** | Social rent + affordable rent + shared ownership homes. |
| FR-5.5 | **Affordable housing % (by homes)** | Affordable homes ÷ total homes × 100. |
| FR-5.6 | **Affordable housing % (by value)** | GDV of the affordable tenures ÷ total GDV × 100. |
| FR-5.7 | **Tenure split %** | Each tenure's share of total homes and of total GDV. |
| FR-5.8 | **Blended average value per home** | Total GDV ÷ total homes. |

When total homes (or total GDV) is 0, percentages and averages are shown as "–" and are never shown as an error or as 0%.

#### 7.5.2 Pipeline (organisation-wide or filtered)

| ID | Requirement | Priority |
|---|---|:---:|
| FR-5.9 | Totals across the selected schemes for total homes, homes per tenure, total GDV, GDV per tenure, affordable homes and affordable % (by homes and by value). | M |
| FR-5.10 | The same totals broken down **by status**. | M |
| FR-5.11 | **Dropped schemes are left out of pipeline totals** unless the user explicitly includes them through the filter. | M |
| FR-5.12 | Pipeline percentages are worked out from the summed totals. They are not an average of each scheme's percentage. | M |

### 7.6 Dashboard

| ID | Requirement | Priority |
|---|---|:---:|
| FR-6.1 | A dashboard shows headline figures: number of schemes, total homes, total GDV and affordable %, for active schemes. | M |
| FR-6.2 | A chart of **homes by status**, split by tenure. | M |
| FR-6.3 | A chart of **GDV by status**, split by tenure. | M |
| FR-6.4 | A chart of the pipeline's **tenure mix** (share of homes by tenure). | S |
| FR-6.5 | Clicking a status on a chart opens the pipeline list filtered to that status. | C |
| FR-6.6 | Charts use colours that people with colour-vision deficiencies can tell apart, and they also show values as labels or in a table. | S |

### 7.7 Change history (audit trail)

| ID | Requirement | Priority |
|---|---|:---:|
| FR-7.1 | The system records every create, edit, status change and delete of a scheme, with the user, date and time, and the old and new value of each changed field. | M |
| FR-7.2 | Status changes record the from-status, the to-status and the optional comment. | M |
| FR-7.3 | All users can see a scheme's history, newest first, on the scheme's page. | M |
| FR-7.4 | History cannot be edited or deleted by any user. It is kept for the life of the organisation's account. When a scheme is deleted, its history is kept and Admins can still see it. | M |
| FR-7.5 | Changes to users and roles (users added, role changes, removals, restores, password resets) are recorded and Admins can see them. | S |

### 7.8 CSV export

| ID | Requirement | Priority |
|---|---|:---:|
| FR-8.1 | All users can export the pipeline list to CSV, honouring the current search, filter and sort. | M |
| FR-8.2 | The export has one row per scheme with: name, address fields, status, and homes, average value and GDV for each tenure, plus total homes, total GDV, affordable homes, affordable % (homes) and affordable % (value). | M |
| FR-8.3 | Money values are exported as plain numbers without the £ symbol or thousands separators, and percentages as numbers, so the file can be analysed in a spreadsheet. | M |
| FR-8.4 | The file is UTF-8 encoded, opens correctly in Microsoft Excel, and is named with the organisation and export date, for example `pipeline_2026-11-26.csv`. | S |

## 8. Non-functional requirements

| ID | Category | Requirement |
|---|---|---|
| NFR-1 | Security | All traffic uses HTTPS. Passwords, if used, are stored using an industry-standard hash. Sessions expire after a period of inactivity. |
| NFR-2 | Data isolation | Every data request is limited to the user's organisation. Separation between organisations is checked by automated tests. |
| NFR-3 | Privacy | Personal data (user names and emails) is handled in line with UK GDPR. |
| NFR-4 | Performance | The pipeline list and dashboard load in under 2 seconds for an organisation with up to 1,000 schemes. |
| NFR-5 | Usability | The application works in current versions of Chrome, Edge, Firefox and Safari, and is usable at tablet and phone widths. |
| NFR-6 | Accessibility | Meets WCAG 2.2 AA. |
| NFR-7 | Accuracy | Money calculations use exact decimal arithmetic, not floating point, so totals do not drift. |
| NFR-8 | Reliability | No data is lost once a save is confirmed to the user. Backups are out of scope for this project (§4.2). |
| NFR-9 | Localisation | UK English, GBP currency and UK date format (DD/MM/YYYY). |
| NFR-10 | Maintainability | Business rules such as status changes, validation and calculations are covered by automated tests. |
| NFR-11 | Traceability | Every response from the system carries a unique trace identifier for the request, which is also recorded in the system's logs, so that support staff can trace any problem back to the original request. Users see this reference when an unexpected error occurs. |

## 9. Key user stories

1. **As an Editor**, I want to add a new scheme with its address and tenure mix, so that it appears in our pipeline.
2. **As an Editor**, I want to move a scheme from Planning back to Appraisal when planning is refused, so that the pipeline shows where the scheme really is.
3. **As an Editor**, I want to put a scheme on hold and later resume it at the stage it left, so that a pause doesn't lose its place.
4. **As a Viewer**, I want to see total homes and GDV by tenure and status, so that I can report on what the pipeline will deliver.
5. **As a Viewer**, I want to see the affordable-housing percentage of each scheme and of the pipeline, so that I can check it against our targets.
6. **As any user**, I want to search and filter schemes, so that I can quickly find the ones I need.
7. **As any user**, I want to export the pipeline to CSV, so that I can use it in other reports.
8. **As any user**, I want to see who changed a scheme and when, so that I can trust the figures.
9. **As an Admin**, I want to add colleagues and set their roles, so that the right people can view or edit our pipeline.
10. **As an Admin**, I want to delete a scheme entered by mistake, without losing the record that it existed.

## 10. Acceptance criteria (examples)

**Worked example: calculations**

A scheme has 20 social rent homes at £150,000, 10 affordable rent homes at £180,000, 15 shared ownership homes at £250,000 and 55 market sale homes at £320,000.

| Metric | Expected |
|---|---|
| Total homes | 100 |
| Tenure GDV | £3,000,000 / £1,800,000 / £3,750,000 / £17,600,000 |
| Total GDV | £26,150,000 |
| Affordable homes | 45 |
| Affordable % (homes) | 45.0% |
| Affordable % (value) | 32.7% (£8,550,000 ÷ £26,150,000) |
| Blended average value | £261,500 |

**Status rules**

- *Given* a scheme in Appraisal, *when* an Editor tries to move it to On site, *then* the move is refused.
- *Given* a scheme in Planning that was put On hold, *when* it is resumed, *then* its status returns to Planning.
- *Given* a Complete scheme, *when* any user tries to change its status, *then* no status change is offered and the server rejects any attempt.

**Permissions and isolation**

- *Given* a Viewer, *when* they open a scheme, *then* there are no edit, status-change or delete controls, and calls made directly to the server to change data are refused.
- *Given* users in Organisation A, *when* they search, list or export, *then* no data from Organisation B is ever returned.

**Validation**

- *Given* a tenure with 10 homes and no average value, *when* the scheme is saved, *then* the save is refused with an error on that field.

## 11. Assumptions

The business has reviewed and confirmed the following assumptions.

| ID | Assumption |
|---|---|
| A-1 | "Average value" means the average value of **one home** in GBP: the sale price for market sale and shared ownership (full market value), and a capital valuation for rented homes. GDV = homes × average value. |
| A-2 | Shared ownership is counted as affordable housing, and market sale is the only tenure that is not affordable. |
| A-3 | Each user belongs to exactly one organisation. |
| A-4 | Delete is not listed as an Editor permission, so only Admins can delete schemes. Editors can mark a scheme **Dropped** instead. |
| A-5 | Moving "back one step" applies only to the main stages. Complete is final and cannot move back to On site. |
| A-6 | A scheme has a single tenure mix. There is no phasing and no version history of the mix beyond the audit trail. |
| A-7 | Each tenure has one figure for homes and one for average value. Different home types, such as house or flat and number of bedrooms, are not recorded. |

## 12. Decisions

These questions were open in the draft and have now been settled. Each decision is reflected in the requirements referenced.

| ID | Question | Decision | Reflected in |
|---|---|---|---|
| D-1 | How are new organisations created? | A platform operator sets up each organisation and creates its first Admin. There is no self-service sign-up. | FR-1.8, §4.2 |
| D-2 | How do users sign in? | Email and password. Single sign-on is a possible later addition. | FR-1.2, §4.2 |
| D-7 | Can users reset their own password? | No. Only an Admin can reset a user's password. Self-service reset is not in this version. | FR-1.2a, §5.1, §4.2 |
| D-8 | How do new users get a password, and how does an Admin reset one? | The system generates a temporary password, shown once to the Admin, who passes it to the user. The user must change it at their next sign-in. The system sends no emails. | FR-1.4, FR-1.2a |
| D-9 | Can users change their own password? | Yes, from their profile, by entering their current password. | FR-1.2b |
| D-10 | Can removed users be brought back? | Yes. An Admin can restore a removed user. | FR-1.5 |
| D-3 | Can a Dropped or Complete scheme be reopened? | No. Both statuses are final, but scheme details can still be edited to correct mistakes. | FR-2.3, FR-3.6 |
| D-4 | Are extra scheme fields needed (local authority, target dates, reference number)? | Not in this version. | §4.2 |
| D-5 | Should the dashboard compare against an affordable-housing target? | No target in this version. | §4.2 |
| D-6 | How long is change history kept? | For the life of the organisation's account. | FR-7.4 |

## 13. Glossary

| Term | Meaning |
|---|---|
| **Scheme** | A housing development project on a specific site. |
| **Pipeline** | All of an organisation's schemes across every status. |
| **Tenure** | The type of ownership or occupancy of a home: social rent, affordable rent, shared ownership or market sale. |
| **Social rent** | Homes let at rents set by a government formula, typically around 50% of market rent. |
| **Affordable rent** | Homes let at up to 80% of local market rent. |
| **Shared ownership** | Homes where the occupant buys a share and pays rent on the rest. |
| **Market sale** | Homes sold at full market value on the open market. |
| **GDV** | Gross Development Value: the total value of the completed homes (homes × average value). |
| **Affordable housing %** | The share of a scheme or pipeline that is affordable tenures, measured by homes or by value. |
