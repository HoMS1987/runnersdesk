# 0034. Releases entstehen in der CI, sobald sich die Version ändert; finale nur aus main

Datum: 2026-12-22

## Status

Accepted

## Kontext

Bisher gibt es keine Releases. Die APKs und Server-Stände liegen nur als Artefakte der CI vor, die nach 14 Tagen
verschwinden. Vereine und Tester brauchen eine feste Stelle, an der jede Version mit ihren Paketen liegt. Die Version
steht an genau einer Stelle, in `Directory.Build.props`, und ein Tag ist die Versionsnummer ohne `v`
([ADR 0023](0023-semantische-versionierung.md)). `main` enthält nur Releases ([ADR 0032](0032-arbeit-ueber-dev-main-nur-fuer-releases.md)).

## Entscheidung

Der Eigentümer hat den Ablauf am 22.12.2026 so festgelegt **[E]**:

- **Auslöser:** Ein Push, dessen Version noch keinen Tag hat. Die CI legt dann den Tag an und erstellt das
  GitHub-Release. Gibt es den Tag schon, passiert nichts.
- **Welcher Branch:** Finale Versionen entstehen nur auf `main`, Pre-Releases auf `main` und auf `dev` **[E]**,
  22.12.2026. Ein Pre-Release entsteht also schon, wenn der PR mit der neuen Versionsnummer in `dev` gemergt ist. Eine
  finale Version wird auf `dev` vorbereitet und erst mit dem Merge von `dev` nach `main` veröffentlicht. Das ergänzt
  [ADR 0032](0032-arbeit-ueber-dev-main-nur-fuer-releases.md): `main` hält weiterhin nur Releases, aber nicht jedes
  Pre-Release muss dort ankommen.
- **Pre-Release:** Versionen mit `alpha`, `beta` oder `rc` werden als Pre-Release markiert, finale Versionen nicht.
- **Pakete im Release:** Server für Windows (`.zip`) und Linux (`.tar.gz`) als portable Pakete mit eingebautem .NET,
  Startskript und Daten im Ordner `data` daneben ([ADR 0013](0013-auslieferung-und-plattformen.md)), dazu das mit dem
  dauerhaften Schlüssel signierte APK. Ohne signiertes APK bricht das Release ab. Lizenzdateien liegen in jedem Paket.
- **Geprüft wird vorher:** Die Pakete entstehen bei jedem PR, nur ohne Tag und Release. Ein kaputter Paketbau fällt so im
  PR auf.
- **Release-Text:** CHANGELOG und Release Notes beginnen erst mit der ersten Version, die nicht nur zum Testen gedacht
  ist **[E]**. Bis dahin bekommen Pre-Releases den Hinweis „Test build …, not for use at events“ und die von GitHub aus
  den PR-Titeln erzeugten Notizen. Sobald `CHANGELOG.md` existiert, gilt der Ablauf aus dem Skill
  `changelog-release-notes`: Pre-Release mit dem Abschnitt aus `CHANGELOG.md`, finale Version mit dem Abschnitt aus
  `RELEASE_NOTES.md` und Link auf den CHANGELOG. Fehlt der Abschnitt, entsteht kein Release. Eine finale Version ohne
  CHANGELOG wird abgelehnt.
- **Kontrolle danach:** Die CI liest das Release zurück und prüft Tag, Pre-Release-Markierung und die drei Dateien.

Umsetzung: Jobs `package` und `release` in `.github/workflows/ci.yml`, Skripte unter `build/package/` und
`build/release/`. Die Auswahl des Release-Textes hat eigene Tests (`build/release/release-notes.test.sh`).

## Konsequenzen

- Jede Version hat einen Tag, eine Release-Seite und ihre Pakete. Vereine laden von dort.
- Wer die Version in `Directory.Build.props` ändert, veröffentlicht: ein Pre-Release mit dem Merge nach `dev`, eine
  finale Version mit dem Merge nach `main`. Eine finale Version lässt sich nicht aus Versehen auf `dev` veröffentlichen.
- Die portablen Pakete sind etwa 115 MB groß, weil sie .NET mitbringen. Helfer müssen dafür nichts installieren.
- Noch offen: Installer und Code-Signatur für Windows, macOS, Docker-Image. Sie kommen als eigene Schritte dazu.
- Tags, die der Release-Job mit dem Token der CI anlegt, starten keine weiteren Workflows. Das ist gewollt: Die Prüfung
  von Tag gegen Version läuft nur bei Tags, die jemand von Hand setzt.
