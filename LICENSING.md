# Licensing

RunnersDesk is free software. Different parts of the repository are under different terms. ADR 0033 explains why
(`docs/adrs/0033-lizenz-agpl-und-cc-by-sa.md`, German).

| What | Licence |
|---|---|
| Source code and everything else not listed below: `src/`, `tests/`, `build/`, `.github/`, project and configuration files, `website/*.js` and `website/*.css` | GNU Affero General Public License, version 3 or later, **with the app store permission below** ([LICENSE](LICENSE)) |
| Documents and texts: all Markdown files (`*.md`) except the licence files, the drawings `docs/bilder/*.svg`, and the pages `website/*.html` | Creative Commons Attribution-ShareAlike 4.0 International ([LICENSES/CC-BY-SA-4.0.txt](LICENSES/CC-BY-SA-4.0.txt)) |
| The name "RunnersDesk", the logo and the icons: `assets/brand/`, every `favicon.*`, `website/social-preview.png`, `src/RunnersDesk.Timing/public/*.png`, and in `src/RunnersDesk.Timing/android/app/src/main/res/` every `ic_launcher*` and `splash.png` | Not licensed, see "Name and logo" |
| Dependencies, and the texts of their licences in `build/web/license-texts/` | Their own licences |
| The GitHub symbol: `website/github.svg` | MIT, from [Octicons](https://github.com/primer/octicons), Copyright (c) 2026 GitHub Inc. The logo is a trademark of GitHub, Inc. |
| The lists of common passwords: `src/RunnersDesk.Admin/src/common-passwords.txt` and `src/RunnersDesk.Server/SignIn/common-passwords.txt.gz` | MIT, from [SecLists](https://github.com/danielmiessler/SecLists), Copyright (c) 2018 Daniel Miessler |

SPDX identifiers: `AGPL-3.0-or-later WITH LicenseRef-RunnersDesk-app-store-permission` for the code,
`CC-BY-SA-4.0` for the documents.

Copyright (C) 2026 The RunnersDesk authors

## Additional permission under GNU AGPL version 3 section 7

As an additional permission under section 7 of the GNU Affero General Public License, version 3, you may convey
RunnersDesk, or a work based on it, in object code form through an application store or distribution platform (for
example the Apple App Store or Google Play), even if the terms and conditions of that store or platform impose
restrictions that are incompatible with the GNU AGPL, provided that the Corresponding Source is also made available
under the GNU AGPL, with or without this permission, through a channel without those restrictions.

## Name and logo

The name "RunnersDesk", the logo and the icons are not covered by any of the licences above. You may use the name to
refer to this project. A modified version or a service built on it must use a different name, logo and icons, so that
nobody mistakes it for RunnersDesk. Replace the files listed in the table before you publish such a version.

## Source code of modified versions

If you modify RunnersDesk and let others use it over a network, section 13 of the licence obliges you to offer them your source code. The dialog "Über RunnersDesk" ("About RunnersDesk") does that with a link. Enter the address of your source code as `SourceCodeUrl` in `Directory.Build.props` before you build; `{ref}` in it becomes the commit.

## Contributions

Contributions are accepted under the same terms, including the app store permission. See
[CONTRIBUTING.md](CONTRIBUTING.md).
