# 0023. Semantische Versionierung mit Vorabversionen

Datum: 2026-12-20

## Status

Accepted

## Kontext

Vereine, Tester und der Server müssen erkennen, welche Version neuer ist, ob sie fertig ist und ob ein Update etwas
verändert, auf das sie achten müssen. Installer, Updates, Docker und Helm vergleichen Versionen automatisch.

## Entscheidung

- Die Version folgt [Semantic Versioning 2.0.0](https://semver.org/): `MAJOR.MINOR.PATCH`.
- Vorabversionen heißen `alpha`, `beta` und `rc`, klein geschrieben und mit zweistelliger Nummer ab `01`:
  `1.2.0-alpha01` < `1.2.0-beta01` < `1.2.0-rc01` < `1.2.0-rc02` < `1.2.0`.

Vorschläge zur Anwendung, bis zum ersten Release änderbar:

| Teil | Wird erhöht, wenn |
|---|---|
| MAJOR | Nutzer oder Betreiber selbst etwas anpassen müssen, z. B. an Konfiguration oder Schnittstellen |
| MINOR | Funktionen dazukommen und alles Bisherige weiter funktioniert |
| PATCH | nur Fehler behoben werden |

| Stufe | Bedeutung |
|---|---|
| `alpha` | unvollständig, für eigene Tests |
| `beta` | Funktionsumfang steht, für Feldtests mit Vereinen |
| `rc` | soll unverändert die fertige Version werden, nur noch Fehlerbehebungen |

- Die erste Version ist `0.1.0-alpha01` **[E]**, 2026-12-21 (vorher hier `1.0.0-alpha01`). Eine 1.0 klänge nach „fertig
  für Vereine“, so weit ist RunnersDesk noch nicht.
- Alle Teile (Anwendung, Zeitnahme-App, Docker-Image) tragen dieselbe Version **[E]**, vom Eigentümer am 2026-12-21
  bestätigt. Sie steht an genau einer Stelle, in `Directory.Build.props` (`VersionPrefix`, `VersionSuffix`). .NET liest
  sie dort direkt, die Android-App über `android/app/version.gradle`. Die `package.json` der Oberflächen tragen keine
  eigene Version.
- Ein Release bekommt als Git-Tag genau diese Version, ohne vorangestelltes `v`, z. B. `1.2.0-rc02` **[E]**, 2026-12-21. Die CI bricht ab, wenn Tag und Datei nicht
  übereinstimmen.
- Vorabversionen bekommt nur, wer sie ausdrücklich auswählt. Updates bieten sonst nur fertige Versionen an.

## Konsequenzen

- Die Kleinschreibung ist nötig: SemVer sortiert Buchstaben nach ASCII, Großbuchstaben kommen zuerst. `1.2.0-RC02`
  gälte damit als älter als `1.2.0-alpha01`.
- Die führende Null ist nötig: Ohne sie käme `alpha10` vor `alpha2`. Mit zwei Stellen reicht es für 99 Vorabversionen je
  Stufe. Die Schreibweise `alpha.1` hätte diese Grenze nicht, `alpha.01` ist nach SemVer ungültig.
- Windows-Dateiversionen und der `versionCode` von Android kennen nur Zahlen. Sie werden beim Bauen abgeleitet, angezeigt
  wird überall die vollständige Version.
- `versionCode` = MAJOR · 10.000.000 + MINOR · 100.000 + PATCH · 1.000 + Stufe, mit alpha = 0 + Nummer, beta = 300 +
  Nummer, rc = 600 + Nummer und 999 für die fertige Version. Beispiel: `0.1.0-alpha01` → 100.001, `0.1.0` → 100.999.
  Android installiert ein Update nur, wenn der `versionCode` nicht kleiner ist; so wächst er mit jeder neueren Version.
  MINOR und PATCH bleiben unter 100, MAJOR höchstens 209 (Grenze von Google: 2.100.000.000).

Siehe auch: [ADR 0013](0013-auslieferung-und-plattformen.md), [ADR 0014](0014-server-betrieb-docker-helm.md)
