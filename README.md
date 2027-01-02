<picture>
  <source media="(prefers-color-scheme: dark)" srcset="assets/brand/icon-dark.svg">
  <img src="assets/brand/icon-light.svg" alt="RunnersDesk icon" width="112">
</picture>

# RunnersDesk

Software that helps small clubs plan and run road-running events: runner management, bib assignment, timing, results
and certificates.

Status: early development, not ready for real events. Timing with phones, sign-in and backup work, and events with their registrations can be prepared; pages for times and results are still missing. Work happens on the `dev` branch. The placeholder page for
runnersdesk.com is in [`website/`](website/).

## Development

Requirements: .NET SDK 10.0.100 or later with the .NET 10 runtime, Node.js 24 or later. Visual Studio 2026 needs the
workload "ASP.NET and web development".

| Path | Content |
|---|---|
| `src/RunnersDesk.Server` | ASP.NET Core server, serves both interfaces |
| `src/RunnersDesk.Desktop` | Program for Windows: starts the server and shows its symbol near the clock (ADR 0045) |
| `src/RunnersDesk.Admin` | Admin interface (Vue), served at `/` |
| `src/RunnersDesk.Timing` | Timing app for phones (Vue), served at `/t/` |
| `tests/RunnersDesk.Server.Tests` | xUnit v3 tests for the server |
| `tests/RunnersDesk.EndToEnd.Tests` | Browser tests (Playwright, Chromium) for the timing cases: offline, reload, restart, two phones, clock skew |
| `src/*/src/**/*.spec.ts` | Vitest tests for the interfaces, next to the code they test |

In Visual Studio, open `RunnersDesk.slnx` and start the launch profile "RunnersDesk": it runs the server on port
5080 and the Vite dev servers on ports 5173 (admin) and 5174 (timing). From the command line:

```
npm ci --prefix src/RunnersDesk.Admin
npm ci --prefix src/RunnersDesk.Timing
dotnet build RunnersDesk.slnx
dotnet test --solution RunnersDesk.slnx
npm test --prefix src/RunnersDesk.Admin
npm test --prefix src/RunnersDesk.Timing
dotnet run --project src/RunnersDesk.Server
```

`dotnet run --project src/RunnersDesk.Desktop` starts the server with its symbol near the clock instead, but without the web pages; the package built by `build/package/make-packages.sh` has both. Only one server at a time can use a data folder.

The tests against PostgreSQL start a container and need Docker. Without Docker they are skipped locally; CI always runs
them.

### Database

RunnersDesk uses a SQLite file in the data folder by default. For a server, set PostgreSQL in `runnersdesk.toml` and pass
the connection string, which contains the password, as an environment variable. Both take effect after a restart:

```toml
[database]
type = "postgresql"
```

```
RUNNERSDESK_DATABASE__CONNECTION=Host=db;Database=runnersdesk;Username=runnersdesk;Password=<password>
```

The server updates the database when it starts, forward only. Before that it backs up a SQLite file; back up PostgreSQL
yourself before an update (see below). An older version refuses to start on a database that a
newer one has changed.

To move a club from a laptop to a server with PostgreSQL, use its backup (ADR 0053):

1. On the laptop, make a backup and download it.
2. Open the new, empty server and restore the backup on the first page. A server that already holds data refuses it.
3. Sign in as before. Whose password is shorter than the server demands has to choose a new one first.
4. Connect the phones again, because the address is a different one.

For the way back, and for a copy of the club, `GET /api/backups/export` gives out the same kind of file. It needs the right to manage backups; there is no button for it yet.

A reverse proxy has to let the file through and wait for the answer, which comes only when everything is copied. nginx allows [1 MB](https://nginx.org/en/docs/http/ngx_http_core_module.html#client_max_body_size) and waits [60 seconds](https://nginx.org/en/docs/http/ngx_http_proxy_module.html#proxy_read_timeout) unless told otherwise:

```
client_max_body_size 500m;
proxy_read_timeout 15m;
```

If the proxy gives up while it waits, the page shows an error, but the server goes on copying. Reload the page after a while: either the sign-in appears, or the server is still empty and you can try again.

Texts of the interface live only in `src/locales/de.json` and `src/locales/en.json` of each interface (ADR 0038). Add a text to both files; a test fails if one is missing or if a template contains fixed text.

### Backups

With SQLite the server backs up by itself: at the start, every hour if something has changed, and before an update. The backups are in the folder `backups` in the data folder, checked and compressed. All backups of today stay, of earlier days the last one each. The limits can be changed on the page Settings › Backup › Retention or in `runnersdesk.toml`, and apply without a restart (ADR 0041):

```toml
[backup]
keep_days = 30
max_size_mb = 500
```

A disk failure takes these backups along, so copy them elsewhere too. With Docker, back up the volume mounted at `/data`; the files in `backups` are complete at any time, the database file itself is not while the server runs.

With PostgreSQL, the operator makes the backups:

- **Kubernetes:** the `common` library of the chart can back up to object storage on a schedule. It needs the Barman Cloud plugin of CloudNativePG in the cluster. Schedules have six fields, the first is seconds:

  ```yaml
  credentials:
    backup:
      type: s3
      url: https://s3.example.org
      bucket: runnersdesk
      accessKey: <key>
      secretKey: <secret>
      encrKey: <any text, the library insists on it>
  dependencies:
    postgresql:
      operator:
        backups:
          enabled: true
          credentials: backup
          retentionPolicy: 30d
          scheduledBackups:
            - name: daily
              schedule: "0 0 3 * * *"
  ```

- **Docker:** the PostgreSQL image brings no scheduled backup. Let the scheduler of the host run `pg_dump`, which is consistent while the server runs, and delete old files:

  ```
  docker exec <postgres-container> pg_dump -U runnersdesk -Fc runnersdesk > runnersdesk-$(date +%F).dump
  ```

After restoring a PostgreSQL backup, run this before you start RunnersDesk. It makes the phones send all their times again; without it, times that arrived after the backup are missing:

```sql
UPDATE "Installations" SET "RestoreId" = gen_random_uuid();
```

Each database has its own migrations. After a change to the model, create both, from `src/RunnersDesk.Server`:

```
dotnet tool restore
dotnet ef migrations add <Name> --context RunnersDeskDbContext -o Migrations/Sqlite
dotnet ef migrations add <Name> --context PostgresDbContext -o Migrations/Postgres
```

### Experimental settings

These settings are off by default, may change or disappear in any version, and are not shown in the interface. They apply without a restart:

```toml
[experimental]
# Creates several PDFs at the same moment instead of one after the other. For servers with many clubs.
# The PDF library does not promise that this is safe, so look at the certificates before you print them.
# No page creates PDFs yet, so the setting has no effect so far.
parallel_pdf = true
```

### Laptop or server

At the first start the page asks for the name of the club, a user name and a password. By default RunnersDesk takes itself for a program on a laptop: whoever sits at that computer always sees the times, and passwords need 8 characters. On a server that nobody sits at, or behind a reverse proxy on the same computer, set the mode in `runnersdesk.toml`. Then no computer is known without a sign-in, and passwords need 15 characters. The container image does that by itself (ADR 0043).

```toml
[server]
mode = "server"
# Optional: the first page asks for it, also before a backup is restored on an empty server. Without effect once the club is set up.
setup_password = "choose your own"
```

A server takes passwords only over HTTPS (ADR 0049), so it needs a reverse proxy with a certificate in front of it. Set `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true`, so that RunnersDesk learns from the proxy (`X-Forwarded-Proto`, `X-Forwarded-For`) which protocol and address the browser used. It then believes every sender, so only the proxy may reach its port. Phones that are connected keep sending their times in any case.

After ten wrong passwords or keys the next attempt has to wait a minute, on a laptop as well. Nobody is locked out for good, and attempts of strangers do not slow down browsers somebody has signed in on before.

### Container

The image for a server is built from `build/container` (ADR 0039). A release will publish it as
`ghcr.io/homs1987/runnersdesk:<version>`; there is none yet. It needs a reverse proxy that ends HTTPS, because it takes no passwords
without (see above). For the internet, set a setup password before the first start.

```
docker run -d --name runnersdesk -p 127.0.0.1:5080:5080 -v runnersdesk:/data ghcr.io/homs1987/runnersdesk:<version>
```

- Whoever opens the page first sets up the club, so do that right after the first start, or set
  `RUNNERSDESK_SERVER__SETUP_PASSWORD` before.
- Keep `/data` in a volume, also with PostgreSQL. The server runs as user 1654, which must be allowed to write there.
- For PostgreSQL set `RUNNERSDESK_DATABASE__TYPE=postgresql` and `RUNNERSDESK_DATABASE__CONNECTION` (see above). The server
  waits about a minute for a database that is still starting.
- `/health/live` tells whether the server runs, `/health/ready` whether it reaches the database as well.
- The image already sets `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true`. Only the proxy may reach the port, so the command
  above opens it only for the computer itself.
- Run one instance only.

To build and test it yourself with Docker and the APK of a CI run, after `npm ci` in both interfaces (Bash with `curl` and `jq`):

```
bash build/container/make-context.sh <dir> <apk>
docker build -t runnersdesk:test <dir>
bash build/container/test-image.sh runnersdesk:test <version>
```

### Helm chart (prototype)

`charts/runnersdesk` installs the server on Kubernetes with PostgreSQL. It uses the `common` library of TrueCharts
(ADR 0014) and needs the CloudNativePG operator in the cluster. Set your own database password
(`dependencies.postgresql.depconfig.password`) before the first start,
with letters and digits only. It needs an ingress with HTTPS; if that can be reached from the internet, set the setup
password first (see `values.yaml`). CI installs the chart into a throwaway cluster on every full run.

### Browser tests

The browser tests need Chromium once per machine, about 150 MB in your user profile (no autostart, no service).
Build first, then download it:

```
pwsh tests/RunnersDesk.EndToEnd.Tests/bin/Debug/net10.0/playwright.ps1 install chromium
```

## Hand test of the timing spike

The service worker only exists in the built app, so the hand test needs the published server, not F5 or `dotnet run`
(the latter has an empty `wwwroot`). Use a fixed data folder so restarts keep the stored times:

```
dotnet publish src/RunnersDesk.Server -c Release -o <dir>
set RUNNERSDESK_DATA=<data-dir>
<dir>\RunnersDesk.Server.exe
```

Allow the Windows firewall prompt for private networks; the server listens on port 5080. The page
`http://localhost:5080/timing` on the laptop shows a QR code after the setup of the club; scan it with a phone in the same Wi-Fi. The server only takes times
from phones that have joined this way (ADR 0040). A plain HTTP address is not a secure context, so in Edge for Android open
`edge://flags/#unsafely-treat-insecure-origin-as-secure`, add `http://<LAN-IP>:5080`, enable the flag and restart the
browser. The live list is on the admin page as well. The steps are in section 8 of
`docs/specs/2026-12-21-zeitnahme-durchstich-design.md`.

### Android app

The same timing page also runs as an Android app (ADR 0018). It starts without the server and keeps its times
without a secure connection, so the browser flag above is not needed. The server hands it out: scan the QR code with an Android phone and tap
"App installieren" ("Install the app"). The packages and the container image bring the APK along; a build of your own has none and
does not offer it. To try it there, put an APK into the folder `android` next to the server as `RunnersDesk.apk`.

CI builds the APK in the `android` job and signs it in the `sign` job; to install it without a server, download the
artifact `runnersdesk-timing-apk` from the workflow run and install it with `adb install`, or copy it to the phone and
allow the installation from that source. With the repository secrets `ANDROID_KEYSTORE_BASE64` and
`ANDROID_KEYSTORE_PASSWORD` the APK is signed with the permanent key (alias `runnersdesk`), so a newer one installs
over an older one and keeps the stored times; without them it is a debug APK with a new key on every run. With the key, the artifact also holds
`runnersdesk-timing-debug-handtest.apk`, signed with the same key, for hand tests only: it lets `chrome://inspect` open
the app's WebView. On first start the
app shows how to connect: scan the QR code on the admin page with the phone's camera and tap "In der App öffnen" ("Open in
the app") on the page that opens, or type the address and the code shown next to the QR code.
The steps are in `docs/specs/2026-12-21-android-prototyp-design.md`.

To build the app page and copy it into the Android project locally, run `npm run android:sync` in
`src/RunnersDesk.Timing`. Building the APK itself needs Java 21 and the Android SDK, so it is left to CI.
The libraries of the Android project appear in "Über RunnersDesk" only after `./gradlew :app:checkLicense` and another `npm run android:sync`; CI does both.

Settings live in `runnersdesk.toml` in the data directory (ADR 0024). While developing that is `.data/` in the
repository, which Git ignores.

Visual Studio's Test Explorer lists the .NET tests. It does not support Vitest 5 yet, so the tests of the interfaces run on
the command line: `npm test` in an interface folder runs them once, `npm run test:watch` on every change.

## Releases

A release is made by changing the version in `Directory.Build.props` in a pull request to `dev`. Pre-releases
(`alpha`, `beta`, `rc`) are released when that pull request is merged into `dev`; final versions only when `main` is
fast-forwarded to `dev`. `main` is never merged through a pull request:

```
git fetch origin
git push origin origin/dev:main
```

Git rejects the push if it is not a fast-forward. A run that finds an earlier successful run for exactly the same files
(everything outside `docs/` and `website/`) skips build, tests and packaging and releases that run's files. CI tags the commit with the plain version (for example `0.1.0-alpha01`, no leading `v`) and creates
a GitHub release with the portable server packages for Windows and Linux, the installer for Windows and the signed APK (ADR 0034). Every pull request already builds the packages (artifact
`runnersdesk-packages`), so a broken package shows up before the release. To build them locally, run
`bash build/package/make-packages.sh <out-dir> [<apk>]` after `npm ci` in both web apps.

`dev` accepts a pull request only when the check `passed` is green. It sums up all jobs of a run, and a pull request that
changes only documents gets it without building anything (ADR 0051).

The installer (ADR 0046) is made of the unpacked package for Windows, on Windows with
[Inno Setup](https://jrsoftware.org/isinfo.php) 6.7 or newer: `build/installer/build.ps1 -Package <folder> -Out <out-dir>`.
CI builds it only when something it depends on has changed and before a release (artifact `runnersdesk-installer`). It also
installs, updates and removes it with `build/installer/test-installer.ps1`. On your own computer, build with `-Trial` for
that, so that a real installation stays as it is.

## Dependency updates

Renovate opens pull requests against `dev` once a week (`.github/renovate.json5`): one per ecosystem for minor and
patch updates of npm, NuGet and Gradle packages, one for GitHub Actions, and one each for major updates. The dashboard
issue lists what is pending. Nothing is merged automatically.

## Licence

The code is licensed under the GNU Affero General Public License, version 3 or later, with an additional permission
for app stores. Documents and texts are licensed under CC BY-SA 4.0. The name and the logo are not licensed. See
[LICENSING.md](LICENSING.md) for which part is under which terms, and [CONTRIBUTING.md](CONTRIBUTING.md) before you
contribute.

The dialog "Über RunnersDesk" in both interfaces shows the licence, the source code and the delivered libraries with their licences. The build creates the list (`build/web/about.mts`) from the packages that are already there, so it needs no internet. `npm run build` alone knows the packages of the server only after a `dotnet restore`. If a library brings no licence text, the build stops and names the file to add.

## Documents (German)

- [Requirements for the club (draft)](docs/anforderungen-verein.md)
- [Requirements (2019)](docs/anforderungen.md)
- [Market analysis](docs/marktanalyse.md)
- [Clubs, race series and Poland](docs/vereine-und-cups.md)
- [Analysis of Tria and TriaZeit](docs/tria-analyse.md)
- [Secure context for phones in the local network](docs/https-im-lokalen-netz.md)
- [Data protection research](docs/datenschutz.md)
- [Visual identity](docs/erscheinungsbild.md)
- [User interface](docs/oberflaeche.md)
- [Name ideas](docs/namensideen.md)
- [Feature ideas](docs/feature-ideen.md)
- [Technical analysis](docs/tech-analyse.md)
- [Overall design (draft)](docs/specs/2026-12-18-gesamtdesign-design.md)
- [Architecture Decision Records](docs/adrs/)
