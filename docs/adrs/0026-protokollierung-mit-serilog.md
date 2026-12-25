# 0026. Protokollierung mit Serilog

Datum: 2026-12-21

## Status

Accepted

## Kontext

RunnersDesk läuft lokal auf einem Vereins-Laptop und als Server in Docker/Helm ([ADR 0013](0013-auslieferung-und-plattformen.md),
[ADR 0014](0014-server-betrieb-docker-helm.md)). Geht am Lauftag etwas schief, braucht es Logdateien, die sich später
ansehen lassen. Das eingebaute Logging von .NET schreibt auf die Konsole, aber nicht in Dateien. Die Protokollierung soll
sich zur Laufzeit über `runnersdesk.toml` ändern lassen ([ADR 0024](0024-konfigurationsdateien-in-toml.md)). Logdateien
sind nicht verschlüsselt, Personendaten dagegen schon ([ADR 0009](0009-verschluesselung-der-personendaten.md)).

## Entscheidung

- Der Code schreibt ausschließlich über `ILogger<T>` aus `Microsoft.Extensions.Logging`. Kein Code hängt direkt an
  Serilog.
- Serilog ist ein Logging-Provider dahinter (`Serilog.Extensions.Logging`), Lizenz Apache-2.0. Er hängt sich in die
  normale Logger-Fabrik von .NET ein, damit deren Filter greifen.
- Lokale Installation: Dateien im Datenordner über `Serilog.Sinks.File`, eine Datei pro Tag, alte Dateien werden nach
  einer festen Zahl von Tagen gelöscht. Server: Ausgabe auf die Konsole, das Sammeln übernimmt die Plattform.
- Welche Stufe protokolliert wird, regeln die Filter von `Microsoft.Extensions.Logging` aus dem Abschnitt `[logging]` in
  `runnersdesk.toml`. Sie gelten ohne Neustart.
- Bestandene Zustandsabfragen einer Container-Plattform (`/health/…`) werden nicht protokolliert, weil sie alle paar
  Sekunden kommen. Warnungen und Fehler daraus bleiben (ergänzt am 24.12.2026).
- In Logs stehen keine Personendaten: keine Namen, Geburtsdaten, Kontaktdaten oder Vereinsschlüssel. Erlaubt sind IDs,
  Startnummern, Gerätenamen und technische Angaben. Ein Test sichert das für die Stellen ab, die mit Personendaten
  arbeiten.
- Ausnahme: Bei einer abgelehnten Anmeldung steht die IP-Adresse im Log, damit ein Betreiber erkennt, wer Passwörter durchprobiert, und die Adresse sperren kann. Der eingegebene Benutzername steht nicht dabei. Die Adresse verschwindet mit der Logdatei nach der festen Zahl von Tagen (ergänzt am 25.12.2026).

## Konsequenzen

- Serilog lässt sich später ersetzen, ohne den übrigen Code anzufassen.
- Logdateien kann ein Verein an den Support weitergeben. Namen stehen nicht darin; nach abgelehnten Anmeldungen enthalten sie IP-Adressen, im Vereins-WLAN also Adressen aus dem eigenen Netz.
- Auf einem Server im Internet kann eine IP-Adresse ein Personenbezug sein. Dort sammelt die Plattform die Logs, und der Betreiber legt fest, wie lange sie bleiben.
- Fehlersuche ist bei Personendaten schwerer, weil Werte fehlen. Dafür reichen IDs, über die sich der Datensatz in der
  Anwendung finden lässt.
- Drei Abhängigkeiten mehr (`Serilog.Extensions.Logging`, `Serilog.Sinks.File`, `Serilog.Sinks.Console`), alle
  OSI-lizenziert.
