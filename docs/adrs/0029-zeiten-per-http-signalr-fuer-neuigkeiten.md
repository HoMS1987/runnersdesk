# 0029. Zeiten per HTTP, SignalR für Neuigkeiten

Datum: 2026-12-21

## Status

Accepted. Ersetzt [ADR 0008](0008-signalr-fuer-echtzeit.md) im Punkt „Übertragung der Erfassungen“.

## Kontext

ADR 0008 sieht SignalR als Weg für die Erfassungen vor und HTTP-Batches als Rückfall, wenn die Verbindung abbricht.
Das sind zwei Wege für denselben Zweck. Die heiklen Fälle für „keine Zeit geht verloren“ und „keine Zeit doppelt“
liegen genau am Übergang zwischen beiden: Was ist halb über SignalR angekommen, was geht noch per HTTP? Beim Entwurf des
Zeitnahme-Durchstichs ([Design](../specs/2026-12-21-zeitnahme-durchstich-design.md)) stand die Wahl zwischen beiden
Wegen, nur HTTP und nur SignalR.

### Weitere geprüfte Wege

Abgewogen am 2026-12-21 aus dem Kenntnisstand, ohne eigene Recherche **[ungeprüft]**:

| Weg | Warum nicht |
|---|---|
| NATS mit JetStream als Nachrichtenbus | Der Browser-Client puffert während einer Unterbrechung nur im Arbeitsspeicher; nach einem Neuladen wäre der Puffer weg, IndexedDB bliebe nötig. Die Erkennung doppelter Nachrichten gilt nur in einem Zeitfenster (Standard 2 Minuten), die idempotente Speicherung in SQLite bliebe also auch nötig. Dazu käme ein eigener Serverprozess auf dem Laptop mit Einrichtung, Port, Zugriffsschutz und Auslieferung. Seine Stärke, viele Dienste zu verbinden, braucht es hier nicht. |
| PouchDB mit CouchDB | Fertiger Abgleich zwischen Browser und Server, auch offline, aber CouchDB wäre eine zweite Datenbank neben SQLite und PostgreSQL ([ADR 0003](0003-sqlite-lokal-postgresql-im-server.md)) mit dokumentbasiertem Modell, für Daten, die nur angehängt werden. |
| Background Sync des Browsers | Sendet nach, auch wenn die Seite geschlossen ist, gibt es aber nur in Chromium-Browsern und nur in sicheren Kontexten, also nicht auf iPhones und nicht über HTTP im LAN. |
| SignalR mit eigener Bestätigung | Machbar, braucht aber denselben Puffer und dieselbe idempotente Speicherung und verliert den einfachen Rückfallweg. |

Die Sicherheit kommt aus drei Regeln, nicht aus dem Transport: erst auf dem Gerät speichern, dann senden; jede Zeit
hat eine eindeutige ID; der Server bestätigt erst nach dem dauerhaften Festschreiben.

## Entscheidung

- Handys übertragen Zeit-Ereignisse und Uhrmessungen **nur per HTTP**: Sie senden alles Unbestätigte, der Server
  speichert idempotent nach Ereignis-ID und bestätigt, was er dauerhaft hat. Klappt es nicht, senden sie später erneut.
- Den Uhrabgleich messen die Handys ebenfalls mit kurzen HTTP-Anfragen.
- **SignalR** bleibt für Nachrichten vom Server an die Geräte: Live-Anzeigen am Laptop und auf Bildschirmen, später die
  gemeinsame Warteliste auf den Handys.

## Konsequenzen

- Verlust und Doppelte hängen an einem einzigen Weg, der sich gründlich testen lässt.
- Im LAN ist eine HTTP-Anfrage pro Tipp schnell genug **[Einschätzung]**. Mehrere offene Ereignisse gehen gebündelt.
- Live-Anzeigen sehen eine Zeit erst, wenn sie gespeichert ist, nie vorher.
- Die Handys brauchen den SignalR-Client erst mit der Warteliste.
