# 0034. Releases entstehen in der CI, sobald sich die Version ändert; finale nur aus main

Datum: 2026-12-22

## Status

Accepted, ergänzt durch [ADR 0051](0051-ci-mit-festen-actions-und-einer-pflichtpruefung.md): feste Actions und eine Pflichtprüfung vor dem Merge nach `dev`.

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
- **`main` per Fast-Forward:** `main` wird nicht per PR gemergt, sondern auf einen geprüften Commit von `dev`
  nachgezogen: `git fetch` und dann `git push origin <commit>:main`, ohne Force **[E]**, 22.12.2026. Git lehnt das ab,
  wenn es kein Fast-Forward ist. So enthält `main` nie einen Commit, den `dev` nicht hat, und beide laufen nicht
  auseinander. Über die Oberfläche von GitHub geht das nicht: Auch „Rebase and merge“ erzeugt neue Commits.
- **Pre-Release:** Versionen mit `alpha`, `beta` oder `rc` werden als Pre-Release markiert, finale Versionen nicht.
- **Pakete im Release:** Server für Windows (`.zip`) und Linux (`.tar.gz`) als portable Pakete mit eingebautem .NET,
  Startskript und Daten im Ordner `data` daneben ([ADR 0013](0013-auslieferung-und-plattformen.md)), dazu das mit dem
  dauerhaften Schlüssel signierte APK. Ohne signiertes APK bricht das Release ab. Lizenzdateien und eine kurze Anleitung zum Starten und Umsteigen liegen in jedem Paket.
- **Geprüft wird vorher:** Die Pakete entstehen bei jedem PR, nur ohne Tag und Release. Ein kaputter Paketbau fällt so im
  PR auf.
- **Einmal prüfen, dann wiederverwenden:** Hat schon ein Lauf genau dieselben Dateien geprüft, laufen Tests und Paketbau
  nicht noch einmal. Das Release nimmt dann die Pakete und das APK dieses Laufs **[E]**, 22.12.2026. Maßstab ist ein
  Fingerabdruck über alle Dateien außer `docs/` und `website/`, die die CI ohnehin nicht auslösen. Typisch teilen sich
  der PR nach `dev`, der Push nach `dev` und der Fast-Forward von `main` einen Lauf. Es zählen nur Läufe aus diesem
  Repository, nicht aus Forks. Die Markierung verfällt einen Tag vor den Paketen; danach wird wieder alles gebaut. Die Pakete
  bleiben 3 Tage liegen **[E]**, 25.12.2026, denn GitHub zählt den Speicher über den ganzen Monat. Ein
  Tag, den jemand von Hand setzt, wird immer vollständig geprüft.
- **Release-Text:** CHANGELOG und Release Notes beginnen erst mit der ersten Version, die nicht nur zum Testen gedacht
  ist **[E]**. Bis dahin bekommen Pre-Releases den Hinweis „Test build …, not for use at events“ und die von GitHub aus
  den PR-Titeln erzeugten Notizen. Sobald `CHANGELOG.md` existiert, gilt der Ablauf aus dem Skill
  `changelog-release-notes`: Pre-Release mit dem Abschnitt aus `CHANGELOG.md`, finale Version mit dem Abschnitt aus
  `RELEASE_NOTES.md` und Link auf den CHANGELOG. Fehlt der Abschnitt, entsteht kein Release. Eine finale Version ohne
  CHANGELOG wird abgelehnt.
- **Start-Test vor dem Release:** Bevor das Release entsteht, startet die CI das Linux-Paket und prüft, ob Status mit
  dieser Version und beide Seiten antworten. Schlägt das fehl, entsteht kein Release. Der Test läuft nur vor einem
  Release, nicht bei jedem PR **[E]**, 22.12.2026. Das Windows-Paket prüft der Eigentümer von Hand.
- **Container-Image**, ergänzt am 24.12.2026: Mit dem Release lädt die CI auch das Image für den Server hoch
  ([ADR 0039](0039-container-image-fuer-den-server.md)).
- **Link zum Quellcode**, ergänzt am 24.12.2026: Der Dialog „Über RunnersDesk“ führt in einem Release zum Tag der Version. Den Tag gibt es beim Bauen noch nicht, deshalb fragt die CI vorher, ob die Version schon veröffentlicht ist (`build/release/source-ref.sh`). Ist sie es nicht, kann aus dem Lauf ein Release werden, und der Link nennt den Tag. Jeder andere Stand verweist auf seinen Commit.
- **Installer für Windows**, ergänzt am 26.12.2026: Zum Release gehört auch der Installer ([ADR 0046](0046-installer-mit-inno-setup.md)). Er entsteht aus demselben Paket wie das ZIP. Der Job dafür läuft auf Windows, richtet RunnersDesk probeweise ein und entfernt es wieder. Er läuft, solange die Version noch keinen Tag hat, sonst nur, wenn sich etwas ändert, von dem der Installer abhängt, und spätestens nach 14 Tagen erneut. Andere Änderungen warten so nicht auf den Job.
- **Reihenfolge**, ergänzt am 25.12.2026: Zuerst prüft der Release-Job, ob Pakete, Installer, signiertes APK und Release-Text vollständig sind. Erst dann geht das Image hinaus, denn ein Image, das schon jemand geladen hat, lässt sich nicht zurückholen. Zwei Release-Jobs laufen nie gleichzeitig, sonst könnten Image und Tag aus verschiedenen Ständen stammen.
- **Signieren getrennt vom Bauen**, ergänzt am 25.12.2026: npm- und Gradle-Pakete führen beim Bauen eigenen Code aus, auch in einem PR, den noch niemand angesehen hat. Der dauerhafte Schlüssel steht deshalb nur einem eigenen Job zur Verfügung, der das fertige APK signiert und nichts aus dem Repository ausführt.
- **Lauf von Hand**, ergänzt am 29.12.2026: Über „Run workflow“ lässt sich auf GitHub ein vollständiger Lauf starten, etwa auf `dev`. Er prüft alles, auch wenn ein früherer Lauf dieselben Dateien schon geprüft hat. Er bekommt den dauerhaften Schlüssel nicht, baut also nur das Debug-APK, und veröffentlicht nie etwas. Ein Release verwendet seine Pakete deshalb auch später nicht.
- **Kontrolle danach:** Die CI liest das Release zurück und prüft Tag, Pre-Release-Markierung und die vier Dateien.

Umsetzung: Jobs `reuse`, `android`, `sign`, `package`, `installer`, `verified`, `passed` und `release` in `.github/workflows/ci.yml`, Skripte unter `build/package/`, `build/installer/` und
`build/release/`. Die Auswahl des Release-Textes hat eigene Tests (`build/release/release-notes.test.sh`).

## Konsequenzen

- Jede Version hat einen Tag, eine Release-Seite und ihre Pakete. Vereine laden von dort.
- Wer die Version in `Directory.Build.props` ändert, veröffentlicht: ein Pre-Release mit dem Merge nach `dev`, eine
  finale Version mit dem Merge nach `main`. Eine finale Version lässt sich nicht aus Versehen auf `dev` veröffentlichen.
- Die portablen Pakete sind etwa 115 MB groß, weil sie .NET mitbringen. Helfer müssen dafür nichts installieren.
- Ein Release aus `main` dauert nur so lange wie das Hochladen der Pakete, wenn `dev` vorher geprüft wurde.
- Branch-Schutz gibt es seit dem 30.12.2026, als das Repository öffentlich wurde: Nach `dev` führt nur ein PR, und `main`
  nimmt nur Fast-Forwards an.
- Noch offen: Code-Signatur für Windows, Installer für Linux und macOS. Sie kommen als eigene Schritte dazu.
- Tags, die der Release-Job mit dem Token der CI anlegt, starten keine weiteren Workflows. Das ist gewollt: Die Prüfung
  von Tag gegen Version läuft nur bei Tags, die jemand von Hand setzt.
