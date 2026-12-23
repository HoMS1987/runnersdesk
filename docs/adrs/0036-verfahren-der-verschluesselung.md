# 0036. Verfahren für die Verschlüsselung der Personendaten

Datum: 2026-12-23

## Status

Proposed

## Kontext

[ADR 0009](0009-verschluesselung-der-personendaten.md) legt fest, welche Angaben verschlüsselt werden, dass jeder Verein einen eigenen Datenschlüssel hat und dass Argon2id die Passwörter schützt. Offen sind das genaue Verfahren, die Bibliothek und die Werte. Eine spätere Änderung verlangt, alle Personendaten neu zu verschlüsseln. Deshalb wird das vor dem ersten gespeicherten Namen entschieden.

Randbedingungen: nur OSI-Lizenzen (ADR 0012), läuft auf einem älteren Laptop ohne Installation, geringe Datenmenge.

## Entscheidung

### Datenschlüssel und Hüllen

- Je Verein gibt es einen zufälligen Datenschlüssel mit 256 Bit. Er steht nie unverschlüsselt in der Datenbank.
- Je Benutzer gibt es eine Hülle: den Datenschlüssel, verschlüsselt mit einem Schlüssel aus dem Passwort. Ein Passwortwechsel ersetzt nur die Hülle, nicht die Daten.
- Der Schlüssel aus dem Passwort entsteht mit Argon2id: 64 MiB Speicher, 3 Durchläufe, Parallelität 1, Salz mit 128 Bit je Hülle. Die Werte stehen in der Hülle, damit sie sich später erhöhen lassen. Sie liegen über dem Mindestwert von [OWASP](https://cheatsheetseries.owasp.org/cheatsheets/Password_Storage_Cheat_Sheet.html) (19 MiB, 2 Durchläufe, Parallelität 1). Speicher und Durchläufe entsprechen der zweiten Empfehlung aus [RFC 9106](https://www.rfc-editor.org/rfc/rfc9106.html), die dazu Parallelität 4 nennt.
- Passwörter werden vor der Berechnung nach Unicode NFKC vereinheitlicht. Sonst könnte dasselbe „ü“ von zwei Geräten zwei verschiedene Schlüssel ergeben.
- Lässt sich die Hülle öffnen, war das Passwort richtig. Einen zweiten Passwort-Hash speichert die Anwendung nicht.

### Wiederherstellungsschlüssel

- Er besteht aus 160 zufälligen Bit und wird als 32 Zeichen in Vierergruppen gedruckt, ohne leicht verwechselbare Zeichen, dazu ein Prüfzeichen gegen Tippfehler.
- Er hat eine eigene Hülle. Weil er zufällig und lang ist, genügt HKDF-SHA256 statt Argon2id.
- Wird er benutzt oder neu gedruckt, entsteht ein neuer, und der alte gilt nicht mehr.

### Verschlüsselte Felder

- AES-256-GCM aus .NET, je Wert eine neue zufällige Nonce mit 96 Bit und ein Prüfwert mit 128 Bit.
- Verein, Tabelle, Spalte und ID der Zeile gehen als Zusatzdaten in den Prüfwert ein. Ein Wert, der in der Datenbank in eine andere Zeile oder Spalte kopiert wird, lässt sich dann nicht mehr öffnen.
- Gespeichert wird: Formatversion, Nummer des Datenschlüssels, Nonce, Geheimtext, Prüfwert. Über die beiden Nummern lassen sich Verfahren und Schlüssel später wechseln.
- Ein beschädigter oder fremder Wert führt zu einer Fehlermeldung, nie zu einem leeren Namen.

### Bibliothek für Argon2id

.NET 10 bringt kein Argon2 mit. Messung vom 2026-12-23 auf dem PC des Eigentümers, 64 MiB und 3 Durchläufe, Parallelität 1; alle drei lieferten dasselbe Ergebnis:

| Bibliothek | Lizenz | Letzte Version | Dauer | Bemerkung |
|---|---|---|---|---|
| **BouncyCastle.Cryptography 2.7.0** | MIT | 30.07.2026 | 278 ms | reines .NET, keine weiteren Pakete |
| Konscious Argon2 1.3.1 | MIT | 19.06.2024 | 227 ms | reines .NET, seit zweieinhalb Jahren ohne neue Version |
| NSec 26.4.0 | MIT | 30.04.2026 | 82 ms | braucht libsodium je Betriebssystem, nur Parallelität 1 |

Gewählt wird BouncyCastle: gepflegt, überall gleich lauffähig, und die Dauer fällt nur beim Anmelden an.

## Konsequenzen

- Gehen alle Passwörter und der Wiederherstellungsschlüssel verloren, sind die Personendaten verloren. Die Einrichtung muss deshalb zum Ausdrucken führen.
- Die Datenbank kann verschlüsselte Felder weder durchsuchen noch sortieren noch auf Dubletten prüfen. Das geschieht im Speicher (Gesamtdesign, 6.8).
- Die ungefähre Länge eines Namens bleibt am Geheimtext erkennbar.
- Wer aus dem Verein ausscheidet, verliert seine Hülle. Hat er vorher eine alte Sicherung kopiert, öffnet sein altes Passwort diese weiterhin. Ein Wechsel des Datenschlüssels hilft nur für neue Daten; die Schlüsselnummer macht ihn möglich, gebaut wird er erst bei Bedarf.
- Jede Anmeldung belegt kurz 64 MiB. Auf dem Server laufen deshalb nur wenige Berechnungen gleichzeitig, weitere warten.
- Zufällige Nonces sind laut [NIST SP 800-38D](https://nvlpubs.nist.gov/nistpubs/Legacy/SP/nistspecialpublication800-38d.pdf), Abschnitt 8.3, für höchstens 2³² Verschlüsselungen je Schlüssel zugelassen. Ein Verein erreicht das nicht.
- Auf einem älteren Laptop dauert die Anmeldung länger als gemessen; wie lange, zeigt die Generalprobe auf dem Surface.

## Offen

- Mindestlänge für Passwörter. Vorschlag: 12 Zeichen, ohne Vorgaben zu Sonderzeichen, mit dem Hinweis, mehrere Wörter zu verwenden.

Siehe auch: [ADR 0012](0012-lizenzen-und-code-signatur.md), [Gesamtdesign](../specs/2026-12-18-gesamtdesign-design.md)
