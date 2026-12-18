# 0006. Zeitnahme als eigene Web-App mit Ereignisprotokoll

Datum: 2026-12-18

## Status

Accepted

## Kontext

Die Zeitnahme erfolgt mit Handys von Helfern über den Browser, oft ohne Internet und mit
instabilem WLAN. Es darf keine Zeit verloren gehen ([Technische Analyse](../tech-analyse.md), Abschnitte 3.3 bis 3.5).

## Entscheidung

- Die Zeitnahme ist eine eigene, minimale Web-App, getrennt von der Verwaltungsoberfläche.
- Geräte treten per QR-Code mit Einladungstoken bei; das Token bindet Gerät, Veranstaltung und
  Rolle.
- Alle Erfassungen sind Ereignisse in einem append-only Protokoll (Geräte-ID, laufende Nummer,
  monotone Zeit). Korrekturen sind eigene Ereignisse. Ergebnisse sind eine Projektion.
- Handys puffern in IndexedDB und senden nach; der Server speichert idempotent.
- Uhrabgleich NTP-artig gegen den Server; Messungen werden als Ereignisse gespeichert.
- Der Laptop ist jederzeit eine vollwertige Rückfall-Station.

## Konsequenzen

- Keine Schreibkonflikte, nur fachliche Widersprüche, die in einer Prüfliste landen.
- Ergebnisse lassen sich jederzeit neu berechnen, auch nach Korrektur von Uhr-Offsets.
- Mehr Logik auf dem Handy (Puffer, Abgleich), die auf echten Geräten getestet werden muss.

Siehe auch: [Gesamtdesign](../specs/2026-12-18-gesamtdesign-design.md)
