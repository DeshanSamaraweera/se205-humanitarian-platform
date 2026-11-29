# User acceptance test (UAT) script

Run on a fresh database with the API (`http://localhost:5080`) and the client (`http://localhost:5173`) running.
Password for every demo account: `Demo@2026!`. For each scenario, record Pass or Fail, take a screenshot of the
result, and log any failure as a Git issue with the scenario number.

| # | Scenario | Steps | Expected result | Pass/Fail | Evidence |
|---|---|---|---|---|---|
| 1 | Sign in and sign out | Sign in as `affected@demo.local`; sign out; sign in with a wrong password | First sign-in opens the dashboard; the wrong password shows "Invalid email or password" | | |
| 2 | Ask for help | As the affected person, open Ask for help; enter an address, press "Find this address on the map"; describe a need; choose urgency; send | A confirmation appears; the request is listed under My requests as Submitted, then Awaiting review | | |
| 3 | Role-based access | As the affected person, open `/audit`, `/reports` and `/stock` | Each shows "You don't have access to this page" | | |
| 4 | Review and approve | As `coordinator@demo.local`, open the Review queue; open the new request; read the assessment; approve | Status becomes Approved; the decision is shown in the timeline | | |
| 5 | Override with a reason | Open another waiting request; choose Change; raise the urgency without a reason; then add a reason | Without a reason the form refuses; with one the change is saved and recorded | | |
| 6 | Critical request rule | As `casemanager@demo.local`, try to approve a Critical request | Refused: only the emergency coordinator can decide critical requests | | |
| 7 | Allocate stock | As the coordinator, open an approved request; check the proposed stock and distances; confirm | Status becomes Assigned; stock reserved; distances say "by road" or "straight-line" | | |
| 8 | Shortage | Run `scripts/demo-shortage.ps1`; open the three requests in Active work | The most urgent requests keep stock; the shortfall is shown and not lost | | |
| 9 | Dispatch, deliver, close | On the assigned request press Dispatch, Deliver, Close | Statuses move InProgress, Fulfilled, Closed; the next step cannot be skipped | | |
| 10 | Notifications | As the affected person, open Messages | A "completed" message is listed, once only | | |
| 11 | Audit trail | As the coordinator, open the Audit log | Submission, decision, allocation and sign-ins are listed with time and user | | |
| 12 | Shelter capacity | As `shelter@demo.local`, open Manage shelters; try to set a capacity below the people placed | Refused with a clear message | | |
| 13 | Stock management | As `logistics@demo.local`, open Manage stock; add units to a row | On-hand quantity rises; the change is in the audit log | | |
| 14 | Volunteers | As `volunteer@demo.local`, verify "Joel Fernando"; create a task; Suggest volunteers; assign; record acceptance; complete with hours | Task moves Open, Assigned, Accepted, Completed; hours appear on the volunteer | | |
| 15 | Donations | As `donor@demo.local`, record a 12,000 donation; open Donations | It is flagged for review and not counted until cleared; clearing it raises "Raised" | | |
| 16 | Campaign spending | On Campaigns, record spending higher than the money held | Refused with the available amount | | |
| 17 | Reports | As the coordinator, open Reports | Unresolved cases, response time, stock use, shelter occupancy and AI override rate are shown | | |
| 18 | Crisis events | As the coordinator, open Crisis events; add an area; create and activate a new crisis | The area is listed; new requests attach to the newest active crisis | | |
| 19 | Users and roles | As `admin@demo.local`, create a staff account; change its role; switch it off | The account can sign in with its role, then cannot sign in when off; you cannot change your own role | | |
| 20 | Map service failure | Set `"Mapping": { "Provider": "None" }`, restart the API, repeat scenario 7 | The plan still works and says distances are straight-line | | |
