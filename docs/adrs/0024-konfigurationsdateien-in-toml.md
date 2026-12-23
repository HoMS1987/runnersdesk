# 0024. Konfigurationsdateien in TOML

Datum: 2026-12-20

## Status

Accepted

## Kontext

Einige Einstellungen braucht das Programm schon vor dem Start, z. B. Port und Datenbank. ASP.NET Core nutzt dafür
üblicherweise JSON. JSON erlaubt nach Standard keine Kommentare, und ein fehlendes Komma macht die Datei unlesbar. YAML
hängt an der Einrückung.

## Entscheidung

- Einstellungs- und Konfigurationsdateien von RunnersDesk sind [TOML](https://toml.io/)-Dateien.
- Änderungen an der Datei erkennt das Programm zur Laufzeit und übernimmt sie ohne Neustart, wo das möglich ist.

Vorschläge zur Umsetzung, bis zum ersten Release änderbar:

- Es gibt eine Datei, `runnersdesk.toml`, im Datenordner. Sie enthält nur, was den Betrieb betrifft: Port, Adresse,
  Datenbank, Ordner, Protokollierung.
- Ohne Datei startet das Programm mit sinnvollen Standardwerten. Ehrenamtliche müssen sie nie öffnen.
- Ergänzung vom 2026-12-21, vom Eigentümer entschieden: Die Oberfläche zeigt die Betriebswerte unter Einstellungen ›
  Betrieb. Bei der lokalen Installation lassen sie sich dort ändern; die Oberfläche schreibt dann `runnersdesk.toml` und
  meldet „Neustart nötig“, wo das zutrifft. Auf dem Server sind sie nur zu sehen, mit Herkunft (Datei oder
  Umgebungsvariable), weil die Datei dort meist schreibgeschützt ist und der Betreiber sie pflegt.
- Ergänzung vom 2026-12-23, vom Eigentümer entschieden: Schalter und Werte des Demo-Modus stehen nur in der Konfiguration (Datei, Umgebungsvariablen, Helm-Werte). Die Oberfläche kann sie nie ändern, auch nicht bei der lokalen Installation. Siehe [Oberfläche](../oberflaeche.md), Abschnitt „Demo-Modus auf dem Server“.
- Einstellungen des Vereins und der Personen, z. B. Altersklassen, Farben und Sortierung, bleiben in der Datenbank. Dort
  sind sie je Verein getrennt, Teil der Sicherung und über die Oberfläche änderbar.
- Umgebungsvariablen haben Vorrang vor der Datei. Auf dem Server kommen Passwörter so aus Kubernetes-Secrets und stehen
  nicht in der Datei.
- Ein Fehler in der Datei wird mit Zeile und verständlichem Text gemeldet, nicht stillschweigend übergangen. Passiert das im
  laufenden Betrieb, gelten die letzten gültigen Werte weiter.
- Port, Adresse, Datenbank und Ordner wirken erst nach einem Neustart. Ein Wechsel im laufenden Betrieb würde am Ziel die
  Verbindung zu den Handys trennen. Die Oberfläche zeigt dann „Neustart nötig“ und nennt die geänderten Werte.
- Alles andere, z. B. die Protokollierung, gilt sofort. Neue Einstellungen werden so gebaut, dass sie ohne Neustart
  wirken, oder in der Datei als Ausnahme gekennzeichnet.
- Updates überschreiben die Datei nicht.

```toml
# Port, unter dem RunnersDesk im Browser erreichbar ist
[server]
port = 5080

[database]
type = "sqlite"
# Windows-Pfade in einfachen Anführungszeichen schreiben
path = 'D:\RunnersDesk\data\runnersdesk.db'
```

## Konsequenzen

- ASP.NET Core bringt keine Unterstützung für TOML mit. Vorgesehen sind
  [Tomlyn](https://github.com/xoofx/Tomlyn) (BSD-2-Clause), das der Eigentümer aus der Praxis kennt, und
  [Tomlyn.Extensions.Configuration](https://github.com/bugproof/Tomlyn.Extensions.Configuration) (MIT) für die Anbindung
  an die Konfiguration von ASP.NET Core samt Nachladen. Beide sind für .NET 10 verfügbar (Stand 2026-12-20).
  Der Eigentümer setzt beruflich genau diese Kombination ein (bestätigt am 2026-12-21). Code von dort wird nicht
  übernommen.
- Kurztest am 2026-12-20 unter Windows (Tomlyn 2.11.6, Anbindung 2.0.1): Änderungen kommen zur Laufzeit an. Wird die Datei
  fehlerhaft oder gelöscht, sind danach aber alle Werte leer. Die letzten gültigen Werte zu behalten, müssen wir selbst
  ergänzen und mit Tests absichern.
- Der Programmcode darf Werte nicht einmalig beim Start merken, sondern fragt sie über `IOptionsMonitor` ab.
- Editoren speichern teils in mehreren Schritten. Das Programm wartet deshalb kurz, bevor es die Datei liest.
- In Docker und Kubernetes kommen Dateiänderungen nicht überall als Ereignis an, dort ist eventuell regelmäßiges Nachsehen
  nötig. Das ist beim Bau zu testen. Geänderte Umgebungsvariablen wirken immer erst nach einem Neustart.
- In doppelten Anführungszeichen leitet `\` in TOML ein Sonderzeichen ein. Windows-Pfade gehören deshalb in einfache.
- Dateien, deren Format ein Werkzeug vorgibt, bleiben, wie sie sind: `package.json`, `launchSettings.json`, Helm-Werte und
  GitHub Actions in YAML.

Siehe auch: [ADR 0003](0003-sqlite-lokal-postgresql-im-server.md), [ADR 0013](0013-auslieferung-und-plattformen.md)
