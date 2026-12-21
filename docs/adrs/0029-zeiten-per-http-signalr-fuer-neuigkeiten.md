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
