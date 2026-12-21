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
- Commit messages are English and start with a type in brackets, for example `[FEATURE]` or `[BUGFIX]`.
- Bug fixes start with a failing test.
- Never put real runner data, result lists or personal contact details into code, tests or examples.
