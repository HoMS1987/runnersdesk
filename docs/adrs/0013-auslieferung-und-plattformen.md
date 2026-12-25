# 0013. Auslieferung als Installer und portable Version, Windows zuerst

Datum: 2026-12-18

## Status

Accepted

## Kontext

Ehrenamtliche müssen die Software ohne Hilfe installieren können. macOS verlangt für eine
reibungslose Installation eine kostenpflichtige Notarisierung.

## Entscheidung

- Windows zuerst, signiert: Installer (Daten im Benutzerprofil, Firewall-Regel, Startmenü) und
  portable ZIP-Version (Daten im Unterordner `data`).
- Werkzeug für Installer und Updates: Velopack oder Inno Setup, Entscheidung in eigenem ADR.
- Der Installer bringt eine vorhandene Installation von selbst auf den neuen Stand. Niemand muss dafür Daten kopieren (ergänzt am 25.12.2026).
- macOS wird gebaut und getestet, aber unsigniert ausgeliefert, mit Anleitung zum Öffnen.
- Linux über Tarball und Docker.

## Konsequenzen

- Zwei Pakettypen aus demselben Build.
- macOS-Nutzer brauchen einen zusätzlichen Schritt beim ersten Start.
- Bei der portablen Version muss die Firewall-Freigabe beim ersten Start erklärt werden.

Siehe auch: [Gesamtdesign](../specs/2026-12-18-gesamtdesign-design.md)
