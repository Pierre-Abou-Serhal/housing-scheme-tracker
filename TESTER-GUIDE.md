# Housing Scheme Tracker tester guide

Allow about 10 minutes. Use a demo organisation and sign in as an Admin or Editor with the credentials provided separately. For a local run, follow the setup in the [project README](README.md). [Open the hosted app](https://hst.zourwa.com/)

## 1. Create a scheme

Open **Pipeline --> New scheme**. Enter **Meadow Court QA** as the name, **12 Meadow Lane** as Address line 1, **Leeds** as Town, and **LS1 4AP** as Postcode. Add your initials to the name if someone has already used it.

| Tenure | Homes | Average value per home |
|---|---:|---:|
| Social rent | 6 | £150,000 |
| Affordable rent | 4 | £175,000 |
| Shared ownership | 5 | £220,000 |
| Market sale | 10 | £330,000 |

**Expected** - The form shows **25 homes**, **£6,000,000 total GDV**, **60.0% affordable by homes**, and **45.0% affordable by value**. The first three tenures contribute **15 affordable homes**. Select **Create scheme** and check that the saved scheme starts at **Appraisal** with the same figures.

## 2. Edit, change status, and refresh

Open the scheme and select **Edit**. Change **Market sale** from 10 to **11 homes**, keep its average value at £330,000, and select **Save changes**. Use **Change status --> Move forward to Planning --> Confirm**, then refresh the page.

**Expected** - The scheme remains in **Planning** with **26 homes**, **£6,330,000 total GDV**, **15 affordable homes**, and **57.7% affordable by homes**. The **History** tab records the creation, edit, and status change.

## 3. Verify the Pipeline and Dashboard

- Search the Pipeline for your exact scheme name. In **Status**, select **Planning** only. The scheme appears and the Pipeline totals match its saved figures. Switch to **Appraisal** only and verify the scheme disappears.
- Clear the filters. If there are schemes at different statuses, choose **Sort by --> Status** and toggle the sort direction to verify the order reverses.
- Open the **Dashboard**. If this is the organisation’s only active scheme, expect **1 active scheme, 26 homes, £6,330,000 GDV, and 57.7% affordable housing**. With other active schemes present, the headline totals include them too, regardless of the Pipeline filter.

## 4. Check validation

Open **New scheme**, fill in the name and address, and use `INVALID` as the postcode. Select **Create scheme**.

**Expected** - A postcode validation message appears and the scheme is not saved.

If something differs from the expected result, record the step, what you saw, and any error reference displayed.
