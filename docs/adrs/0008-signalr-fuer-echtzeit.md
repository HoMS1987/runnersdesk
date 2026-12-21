# 0008. SignalR für Zeitnahme und Live-Anzeigen

Datum: 2026-12-18

## Status

Accepted. Die Übertragung der Erfassungen ist ersetzt durch [ADR 0029](0029-zeiten-per-http-signalr-fuer-neuigkeiten.md).

## Kontext

Handys senden Erfassungen, messen den Uhr-Offset und Live-Anzeigen zeigen Zwischenstände.
Optionen: HTTP-Polling, Server-Sent Events, WebSocket direkt, SignalR.

## Entscheidung

SignalR (in ASP.NET Core enthalten) für Zeitnahme, Uhrabgleich und Live-Anzeigen. Bricht die
Verbindung ab, senden die Handys gepufferte Ereignisse zusätzlich per HTTP-Batch.

## Konsequenzen

- Eingebaut, mit automatischer Wiederverbindung und JavaScript-Client.
- Zusätzliches Client-Paket in der Zeitnahme-App.
- Der HTTP-Fallback hält die Zeitnahme unabhängig von der Echtzeitverbindung.

Siehe auch: [Gesamtdesign](../specs/2026-12-18-gesamtdesign-design.md)
