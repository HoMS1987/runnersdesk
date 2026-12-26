# 0013. Auslieferung als Installer und portable Version, Windows zuerst

Datum: 2026-12-18

## Status

Accepted

## Kontext

Ehrenamtliche müssen die Software ohne Hilfe installieren können. macOS verlangt für eine
reibungslose Installation eine kostenpflichtige Notarisierung.

## Entscheidung

- Windows zuerst, signiert: Installer (Daten im Benutzerprofil, bei „für alle“ seit dem 25.12.2026 gemeinsam unter `%ProgramData%`, Firewall-Regel, Startmenü) und
  portable ZIP-Version (Daten im Unterordner `data`).
- Werkzeug für den Installer: Inno Setup, vorgeschlagen in [ADR 0046](0046-installer-mit-inno-setup.md).
- Der Installer liegt bei den Releases auf GitHub und richtet RunnersDesk für alle Benutzer oder nur für einen ein. Eine vorhandene Installation beider Arten erkennt er und bietet sie zum Update an. Niemand muss dafür Daten kopieren (ergänzt am 25.12.2026).
- Mit Internet zeigt die Oberfläche eine neue Version an und bietet auf Windows das Update an. Auf einem Server zeigt sie nur den Hinweis, das Update läuft über Image oder Chart (ergänzt am 25.12.2026).
- macOS wird gebaut und getestet, aber unsigniert ausgeliefert, mit Anleitung zum Öffnen.
- Linux über Tarball und Docker.

## Konsequenzen

- Zwei Pakettypen aus demselben Build.
- macOS-Nutzer brauchen einen zusätzlichen Schritt beim ersten Start.
- Bei der portablen Version muss die Firewall-Freigabe beim ersten Start erklärt werden.

Siehe auch: [Gesamtdesign](../specs/2026-12-18-gesamtdesign-design.md)
