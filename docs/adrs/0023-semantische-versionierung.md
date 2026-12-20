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

- Die erste Version ist `1.0.0-alpha01`.
- Alle Teile (Anwendung, Zeitnahme-App, Docker-Image) tragen dieselbe Version. Quelle ist der Git-Tag, z. B. `v1.2.0-rc02`.
- Vorabversionen bekommt nur, wer sie ausdrücklich auswählt. Updates bieten sonst nur fertige Versionen an.

## Konsequenzen

- Die Kleinschreibung ist nötig: SemVer sortiert Buchstaben nach ASCII, Großbuchstaben kommen zuerst. `1.2.0-RC02`
  gälte damit als älter als `1.2.0-alpha01`.
- Die führende Null ist nötig: Ohne sie käme `alpha10` vor `alpha2`. Mit zwei Stellen reicht es für 99 Vorabversionen je
  Stufe. Die Schreibweise `alpha.1` hätte diese Grenze nicht, `alpha.01` ist nach SemVer ungültig.
- Windows-Dateiversionen und der `versionCode` von Android kennen nur Zahlen. Sie werden beim Bauen abgeleitet, angezeigt
  wird überall die vollständige Version.

Siehe auch: [ADR 0013](0013-auslieferung-und-plattformen.md), [ADR 0014](0014-server-betrieb-docker-helm.md)
