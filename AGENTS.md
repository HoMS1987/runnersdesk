# Agent instructions

RunnersDesk is software for small clubs that organise running events: registration, timing with phones, results,
certificates and, later, cup scoring across clubs. The name was decided on 2026-12-19;
write it as one word with a capital R and D.

## Project status

Building, before the feedback of the first clubs. Until 2026-12-30 every domain feature and page had to wait for that feedback and for a go-ahead of
its own. On 2026-12-30 the owner lifted that rule. What applies instead:

- **Order:** first what depends least on the answers of the clubs and is least likely to change much. `docs/feste-anforderungen.md` sorts the requirements by that. The finish line, fees, waiting list, hour run and cup come last, because there the answers decide.
- **Pages are meant to last:** no throwaway code. They use the components and translations of the admin interface (ADR 0042, `docs/oberflaeche.md`), work with keyboard and screen reader, and have tests. The owner sees a sketch before a new page is built.
- **Still the owner's decision:** releases, merges, making the repository public and updates in the interface (step 3 of `docs/specs/2026-12-25-start-tray-installer-design.md`).

Built so far: timing with phones, connecting by QR code (ADR 0040), backup and restore (ADR 0041), sign-in with users (ADR 0043), start and installer on Windows (ADR 0045), the Android app from the server (ADR 0018), PDFs (`docs/specs/2026-12-30-pdf-design.md`), reading files (`docs/specs/2026-12-30-dateien-einlesen-design.md`), and the data model with the way from a file to result list and certificates (ADR 0050, `docs/specs/2026-12-30-datenmodell-design.md`). The pages for the first test run are being built from the accepted sketches; order, status and decisions are in `docs/specs/2026-12-30-seiten-testlauf-design.md`.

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
