# Contributing

RunnersDesk is in its requirements phase. Ideas and questions are welcome; please ask before you start larger work.

## Licence of contributions

By contributing you agree that your contribution is published under the terms in [LICENSING.md](LICENSING.md):

- Code under the GNU Affero General Public License, version 3 or later, **including the app store permission**
  described there. Do not remove that permission from code you contribute.
- Documents and texts under Creative Commons Attribution-ShareAlike 4.0 International.

You keep the copyright in your contribution.

## Developer Certificate of Origin

Every commit in a pull request carries a sign-off line. With it you confirm the
[Developer Certificate of Origin 1.1](https://developercertificate.org/): you wrote the change or have the right to
submit it under the licences above.

```
git commit -s
```

adds the line `Signed-off-by: Your Name <your.address@example.org>`. A GitHub noreply address is fine.

## How changes are made

- Branch from `dev` and open the pull request against `dev`; `main` receives releases only.
- Read [AGENTS.md](AGENTS.md) and the decisions in `docs/adrs/`. They apply to people and AI tools alike.
- Commit messages are English and start with a type in brackets, for example `[FEATURE]` or `[BUGFIX]`. The subject
  names the result of the analysis, not the symptom.
- New behaviour comes with tests, written first (test-driven development).
- Bug fixes start with a failing test that proves the bug. The commit body names the cause, the deepest cause found
  by asking "why?" until it points to a process or structure, and the new test:

  ```
  [BUGFIX] Average calculation handles empty series instead of dividing by zero

  Cause: ...
  5-Why: ...
  Test: ...
  ```

- Tests, build and the licence checks pass locally before you open the pull request.
- Never put real runner data, result lists or personal contact details into code, tests or examples.

## Contributions made with AI

Contributions written with the help of AI tools are welcome, under the same standard as any other contribution:

- **You are responsible.** You have read and understood every line, can explain it in the review and have run the
  tests yourself. The sign-off is yours; an AI tool cannot give it.
- **Same rules.** Tests first, the cause of every bug fix in the commit body, small and focused pull requests, and
  the decisions in `docs/adrs/`. A pull request that does not meet them is closed, however it was made.
- **Say so.** Name the tool in the pull request description, and add a trailer to commits it substantially wrote, for
  example `Assisted-by: <tool and model>` or the `Co-Authored-By:` line the tool suggests.
- **No foreign code.** AI output must not copy code whose licence does not fit the AGPL. If a tool reproduces a
  recognisable piece of someone else's code, leave it out or credit it under its licence.
- **No invented facts.** Check APIs, versions and sources the tool names; mark anything unverified as such.
