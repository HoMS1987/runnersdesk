# Agent instructions

RunnersDesk is software for small clubs that organise running events: registration, timing with phones, results,
certificates and, later, cup scoring across clubs. The name was decided on 2026-12-19;
write it as one word with a capital R and D.

## Project status

Requirements phase, with the technical frame started on 2026-12-21. The owner allowed the project frame (solution,
build, CI) and a timing spike: phones record times offline and hand them to the laptop. On 2026-12-23 the owner also allowed three
foundations that do not depend on the club's answers: the database foundation (SQLite and PostgreSQL, separation of
clubs), the encryption of personal data and the age classes as pure calculation. On 2026-12-24 the owner allowed connecting phones by QR code (ADR 0040), backup and restore (ADR 0041), and the frame of the admin interface (ADR 0042). On the same day the owner also allowed rounding, places and duplicate times as pure calculation (ADR 0037), and step 1 of the sign-in: setup, sign-in and locking (ADR 0043, `docs/specs/2026-12-24-anmeldung-design.md`). On 2026-12-25 the owner also allowed step 2: users, new passwords and the settings for both. On the same day the owner also allowed step 1 of the start on Windows: symbol near the clock, one start per data folder and the permission of the firewall (ADR 0045, `docs/specs/2026-12-25-start-tray-installer-design.md`). On the same day the owner also allowed that the server hands out the Android app (ADR 0018) and step 2, the installer for Windows. Updates in the interface (step 3) need their own go-ahead. On 2026-12-29 the owner also allowed, in this order: result lists and certificates as PDF without a page in the program (`docs/specs/2026-12-30-pdf-design.md`), reading Excel and CSV files without storing anything (`docs/specs/2026-12-30-dateien-einlesen-design.md`), and step 3 of the sign-in. On 2026-12-30 the owner also allowed, in this order: more age class standards (ADR 0015), the domain data model without pages (club or team, runner, event, race, entry), after a short design the owner reads first, and joining the existing parts from an imported file to result list and certificates, still without pages (`docs/feste-anforderungen.md`). All three are built (ADR 0050, `docs/specs/2026-12-30-datenmodell-design.md`). Do not build other domain features
or screens until the first club has reviewed the requirements and the owner gives the go-ahead.

All changes, whether code, documents or website, go through a branch and a pull request against `dev`. `main` holds
releases only, and the website goes live from `dev` (ADR 0032). Identifiers, code comments and commit messages are English; texts in the user interface are
German and English (A-95) and belong in translation files, so other code returns codes and values, never display texts. C# declarations name the type;
`var` only where C# needs it (`.editorconfig`, checked by the build).

## Where to find what

| File | Content |
|---|---|
| `docs/adrs/` | Architecture decisions |
| `docs/specs/2026-12-18-gesamtdesign-design.md` | Overall design |
| `docs/anforderungen-verein.md` | Requirements for the club, with stages |
| `docs/feste-anforderungen.md` | Which requirements do not depend on the answers of the clubs, with sources |
| `docs/vereine-und-cups.md` | Clubs, rules of two race series (cup test cases), Poland |
| `docs/tria-analyse.md` | Analysis of Tria and TriaZeit, software used by clubs in the region |
| `docs/handzeitnahme.md` | Research: athletics rules for hand timing, rounding, places, compared with the design |
| `docs/https-im-lokalen-netz.md` | Research: secure context for phones in the local network, the owner's QR-code-only requirement |
| `docs/datenschutz.md` | Data protection: legal basis, retention periods |
| `docs/erscheinungsbild.md` | Icon files and colours for light and dark design |
| `docs/anleitung-installation.md` | Guide for volunteers: download, warnings of Edge and Windows, set up, update, remove. Its pictures in `docs/bilder/` are own drawings, because Microsoft allows screenshots only unaltered and uncropped |
| `docs/handtests/` | Checklists of what only people with real devices can test, with the last result |
| `docs/oberflaeche.md` | User interface: structure, behaviour, screen sizes, wording |
| `website/` | Placeholder page for runnersdesk.com. Everything on `dev` goes live (ADR 0022, 0032) |
| `docs/namensideen.md` | Name ideas with availability checks, including rejected ones |
| `docs/feature-ideen.md` | Ideas, not decided |
| `docs/moderne-funktionen.md` | Research: modern features, sign-in and security, local compared with server |
| `docs/tech-analyse.md`, `docs/marktanalyse.md` | Background research |
| `docs/anforderungen.md` | Original notes from 2019, kept unchanged |

Accepted ADRs take precedence over the design, and the design over the research documents. If the
club requirements contradict the design, ask the owner.

## Working on the documents

- Documents in `docs/` are German. `README.md` and this file are English.
- The design marks statements as **[E]** decided by the owner, **[V]** proposal, **[O]** open. Only
  use **[E]** for something the owner actually decided.
- Requirement numbers (`A-01` etc.) are stable. Append new ones, never renumber or reuse them.
- `docs/anforderungen-verein.md` is written for volunteers: plain language, no technical terms.
  It goes to several clubs, so it names no club, cup or place.
  Update its date when the content changes.
- A change to a requirement usually affects both the club document and the design. Keep them in step.
- New architecture decisions get an ADR based on `docs/adrs/template.md`.
- Mark unverified claims as such and list sources for research.
- Longer documents for people start with an unnumbered section `Auf einen Blick`: 4 to 8 bullets, one sentence each,
  updated together with the document. ADRs, plans and files for Claude have none.
- Dates in German text are written `TT.MM.JJJJ` (22.12.2026). File names, links, ADR headers and code keep ISO dates.
- Do not commit PDFs. They are generated outside the repository when needed.

## Guardrails for every design choice

- Easy for volunteers who use the software once a year, without training.
- Works at the finish line without internet. No recorded time may be lost if a phone, the Wi-Fi or
  the laptop fails.
- Simplicity beats completeness. Prefer one sensible default over another setting. Duties of the
  club outside the software, such as its website, do not become features.
- No special hardware required.
- Runs locally on a single computer and on a server, from the same code base.
- Versions follow Semantic Versioning with lower-case, two-digit pre-releases such as `1.2.0-rc02` (ADR 0023).
- The project's own settings and configuration files are TOML. Changes apply at runtime where possible (ADR 0024).
- Only dependencies with an OSI-approved licence. The project's code is AGPL-3.0-or-later with an app store
  permission, texts are CC BY-SA 4.0, and name and logo are not licensed (`LICENSING.md`, ADR 0033).
- New tables with data of a club implement `IClubOwned`, so that several clubs on one server stay possible (ADR 0010, design 6.2.1).
- Personal data is encrypted with the club key. Never put real runner data, result lists or
  personal contact details into the repository, tests or examples.
