# Moderation and trust policy (how Tholana decides what becomes public)

This document explains the rules the software enforces and the rules people must follow. It is written for moderators, the team and the competition judges. It is a student project policy, not legal advice. Have a South African legal adviser review it before any real use.

## 1. Principles

1. A human decides. Software suggests, people approve.
2. Nothing is public until a moderator approves it.
3. Collect the minimum and protect children and vulnerable people.
4. Tholana never claims SAPS or government endorsement. Approval by a moderator is not SAPS verification.
5. Every sensitive action is written to the audit trail.

## 2. Who can be a moderator

Moderators are **appointed by an administrator**. Signing up only ever creates a Member. Moderators are not chosen from "whoever volunteers", and they are not automatically police officers.

| Role | Who | What they can do |
|---|---|---|
| Member | Any verified user | Report, send tips, follow areas, update their own case |
| Moderator | A trained, vetted person from the organisation running Tholana or a partner such as an NGO, community safety group or university | Review reports, sightings and update requests |
| Administrator | An accountable senior person | Everything above, plus the audit trail and status corrections |

**Selection criteria**

- Verified identity and a reference check. Consider a police clearance, because moderators see children's information.
- No conflict of interest. Not related to the person or the reporter.
- Good judgement and attention to detail, and the languages the community uses.
- Signed confidentiality agreement and code of conduct.
- Completed training: POPIA and confidentiality, child safeguarding, spotting false reports, handling distressing cases, using the tool, and when to call SAPS.
- Agreed hours and response time, with backup cover.
- A probation period where a senior moderator checks early decisions.
- Access to wellbeing support.

**Enforced by the software today:** a moderator cannot review a report they submitted or an update they requested; moderators and administrators are assigned by an administrator; every action is audited.

**Still to add** (see `docs/ADDING_FEATURES.md`): multi-factor sign-in, a training and agreement record, and two-person approval for children's cases.

## 3. How a moderator judges a missing-person report

A form cannot prove a report is true. Build confidence in layers. The approval screen asks the moderator to confirm five things before **Approve** works:

1. The photograph is recent and clear, and is not a stock, celebrity or copied image.
2. The details are consistent: age, dates, clothing and place.
3. The reporter's contact details look genuine, and the moderator has no conflict of interest.
4. Safeguarding was considered: children, domestic abuse, custody disputes and stalking.
5. It is not a duplicate of another report or of a person already found.

**Signals that raise confidence:** a SAPS case number (SAPS guidance refers to the SAPS 55(A) process); verified email; a plausible relationship to the person; specific, consistent details; willingness to take a callback.

**Red flags:** no police report and no callback; a stock or AI-generated photo; contradictions; one email, phone or device behind several accounts; pressure to publish an exact address; an ex-partner asking to publish a person's location (possible stalking); an adult who may have left an abusive relationship; a custody dispute; duplicates; adverts, jokes or test names.

**Decisions:** Approve (after the checklist), **Ask for more information** (the report stays private and the reporter is told exactly what is needed), or Reject with a reason. Suspected trafficking, abuse or stalking is referred to SAPS and is not published.

## 4. When a reporter says the person is found

A reporter cannot change a case directly. They open **My reports > Update case** and choose:

| Choice | What happens |
|---|---|
| Found safe | A moderator confirms (call back the reporter, or ask the SAPS officer), then the alert closes and sightings are hidden |
| Person located | A moderator records who was told (for example the investigating officer). The case stays active and nothing about the location becomes public |
| Found deceased | Needs two different moderators and a record of who confirmed it (see section 5) |
| New information | A moderator checks it, then it is added to the alert text |
| Close my report | A moderator closes it |

Moderators and administrators are told at once, and urgent types appear first in the **Update requests** list. The reporter is told the decision. The form always reminds the reporter to call SAPS first.

## 5. Deceased persons

Tholana never decides that someone has died. Confirmation must come from outside the app: the SAPS investigating officer, the family, or official records. As we understand it, unidentified bodies are identified through SAPS and forensic pathology services, and Home Affairs registers deaths and issues the death certificate. Confirm the exact process with SAPS and a legal adviser. A live link to Home Affairs would need a formal agreement and is not built.

**What the software enforces:**

- A moderator cannot set Found Deceased directly. It must be proposed as an update request with a note of who confirmed it.
- A different moderator must give a second approval, and the requester and the report's owner cannot approve it.
- Both approvals and the evidence note are in the audit trail.

**What people must do:** make sure the next of kin have been told by SAPS or the family **before** approving, and keep the public notice factual and brief.

## 6. Facial recognition and ID checks

Not built. The recommended rules are:

- Face comparison may only ever be a suggestion to a moderator. It is never proof of identity and never a public search.
- Matching a face to a Home Affairs record needs an authorised verification provider or a formal agreement. Biometric data is special personal information under POPIA, so get consent, collect the minimum, and take legal advice.
- Do not make ID numbers or face scans compulsory for everyone: an ID number alone proves nothing, and families in an emergency must not be blocked. See `docs/ADDING_FEATURES.md`, item 5 for an optional "Verified reporter" step.

## 7. Spam and misuse

Email verification, rate limits, the moderator checklist, the audit trail, and the "conflict of interest" block are built. A public "report this alert" button, phone verification and reporter reputation are in `docs/ADDING_FEATURES.md`.
