# 0004. Lokaler Server mit Browser statt Desktop-Hülle

Datum: 2026-12-18

## Status

Accepted

## Kontext

Die Oberfläche soll als Webanwendung laufen, die Handys greifen ohnehin per HTTP auf den Laptop
zu. Desktop-Hüllen (Electron, Tauri, Photino, Wails) wurden geprüft ([Technische Analyse](../tech-analyse.md), Abschnitt 2).

## Entscheidung

Keine Desktop-Hülle. Die Anwendung startet einen lokalen Webserver und öffnet den
Standardbrowser. Ein Tray-Symbol bietet: Browser öffnen, QR-Code für Handys, Sicherung, Beenden.
Dieselbe Oberfläche dient lokal und im Server-Betrieb.

Ein zweiter Start auf demselben Rechner startet keinen zweiten Server, sondern öffnet nur die Oberfläche (ergänzt am 25.12.2026).

## Konsequenzen

- Eine Oberfläche für alle Betriebsarten, keine zweite Toolchain.
- Wirkt weniger wie ein klassisches Programm; Port-Konflikte und Browserwahl sind zu behandeln.
- Eine Hülle kann später ergänzt werden, falls Rückmeldungen das nahelegen.

Umsetzung auf Windows: [ADR 0045](0045-start-und-symbol-in-einem-prozess.md)

Siehe auch: [Gesamtdesign](../specs/2026-12-18-gesamtdesign-design.md)
