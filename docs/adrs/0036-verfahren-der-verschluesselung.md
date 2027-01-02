# 0036. Verfahren für die Verschlüsselung der Personendaten

Datum: 2026-12-23

## Status

Accepted

## Kontext

[ADR 0009](0009-verschluesselung-der-personendaten.md) legt fest, welche Angaben verschlüsselt werden, dass jeder Verein einen eigenen Datenschlüssel hat und dass Argon2id die Passwörter schützt. Offen sind das genaue Verfahren, die Bibliothek und die Werte. Eine spätere Änderung verlangt, alle Personendaten neu zu verschlüsseln. Deshalb wird das vor dem ersten gespeicherten Namen entschieden.

Randbedingungen: nur OSI-Lizenzen (ADR 0012), läuft auf einem älteren Laptop ohne Installation, geringe Datenmenge.

## Entscheidung

### Datenschlüssel und Hüllen

- Je Verein gibt es einen zufälligen Datenschlüssel mit 256 Bit. Er steht nie unverschlüsselt in der Datenbank.
- Je Benutzer eines Vereins gibt es eine Hülle: den Datenschlüssel, verschlüsselt mit einem Schlüssel aus dem Passwort. Ein Passwortwechsel ersetzt nur die Hülle, nicht die Daten.
- Der Schlüssel aus dem Passwort entsteht mit Argon2id: 64 MiB Speicher, 3 Durchläufe, Parallelität 1, Salz mit 128 Bit je Hülle. Die Werte stehen in der Hülle, damit sie sich später erhöhen lassen. Sie liegen über dem Mindestwert von [OWASP](https://cheatsheetseries.owasp.org/cheatsheets/Password_Storage_Cheat_Sheet.html) (19 MiB, 2 Durchläufe, Parallelität 1). Speicher und Durchläufe entsprechen der zweiten Empfehlung aus [RFC 9106](https://www.rfc-editor.org/rfc/rfc9106.html), die dazu Parallelität 4 nennt.
- Passwörter werden vor der Berechnung nach Unicode NFC vereinheitlicht, wie es [NIST SP 800-63B-4](https://pages.nist.gov/800-63-4/sp800-63b.html) empfiehlt. Sonst könnte dasselbe „ü“ von zwei Geräten zwei verschiedene Schlüssel ergeben.
- Lässt sich die Hülle öffnen, war das Passwort richtig. Einen zweiten Passwort-Hash speichert die Anwendung für diese Benutzer nicht.
- Jede Hülle trägt ihre Art (Passwort, Wiederherstellung, Einladung), und ein Benutzer kann mehrere haben. So lässt sich später ein Passkey ergänzen, ohne die Daten neu zu verschlüsseln.
- Verein und Benutzer gehen als Zusatzdaten in den Prüfwert der Hülle ein. Wer nur die Datenbank ändern kann, kann also keine Hülle zu einem anderen Benutzer kopieren und sich als dieser anmelden (ergänzt beim Bauen, 2026-12-23).
- Das Betreiberkonto eines Servers gehört zu keinem Verein und hat keine Hülle. Sein Passwort wird als eigener Argon2id-Hash gespeichert; Personendaten kann es damit nicht öffnen.

### Einladung und vergessenes Passwort

- Ein neuer Benutzer hat noch kein Passwort. Die angemeldete Vereinsverwaltung erzeugt deshalb einen Link oder QR-Code mit einem zufälligen Geheimnis (256 Bit). Eine vorläufige Hülle verpackt den Datenschlüssel damit, abgeleitet mit HKDF-SHA256.
- Beim Annehmen wählt die Person ihr Passwort, die eigene Hülle entsteht, und die vorläufige wird gelöscht. Der Link gilt einmal und höchstens 7 Tage.
- Das Geheimnis steht in der Adresse hinter `#`, damit es nicht in den Protokollen des Servers landet. Gespeichert wird es nicht.
- Ein vergessenes Passwort wird auf demselben Weg ersetzt. Kann sich niemand aus der Vereinsverwaltung mehr anmelden, hilft nur der Wiederherstellungsschlüssel. Die Software rät deshalb zu einer zweiten Person in der Vereinsverwaltung.
- Ein „Passwort vergessen“ nur per E-Mail gibt es nicht: Es könnte die Personendaten nicht öffnen.

### Wiederherstellungsschlüssel

- Er besteht aus 160 zufälligen Bit und wird als 32 Zeichen in Vierergruppen gedruckt, ohne leicht verwechselbare Zeichen, dazu ein Prüfzeichen gegen Tippfehler. Es erkennt jedes einzelne falsche Zeichen und jeden Dreher zweier Nachbarn. Beim Eintippen zählen O als 0 sowie I und L als 1.
- Er hat eine eigene Hülle. Weil er zufällig und lang ist, genügt HKDF-SHA256 statt Argon2id.
- Wird er benutzt oder neu gedruckt, entsteht ein neuer, und der alte gilt nicht mehr.

### Regeln für Passwörter

Vom Eigentümer entschieden am 2026-12-23:

- Beim Eintippen zeigt die Software, wie gut das Passwort ist, mit dem Tipp „Nimm vier bis fünf Wörter“. Ein schwaches Passwort über der Untergrenze ist erlaubt, mit einem deutlichen Hinweis auf die Läuferdaten.
- Feste Untergrenze: 8 Zeichen am Laptop, 15 auf dem Server. Sehr häufige Passwörter werden überall abgelehnt.
- Die Vereinsverwaltung kann die Mindestlänge für den ganzen Verein erhöhen, nicht unter die Untergrenze senken.
- Die Vereinsverwaltung kann zusätzlich Großbuchstaben, Kleinbuchstaben, Zahlen und Sonderzeichen verlangen, jedes einzeln. Alle vier sind ausgeschaltet. Beim Einschalten steht dabei: Länge schützt besser, solche Vorgaben führen oft zu vorhersehbaren Passwörtern wie „Passwort1!“.
- Ein regelmäßiger Passwortwechsel ist möglich, aber ausgeschaltet. Wer ihn einschaltet, liest dazu: Er führt oft zu einfacheren Passwörtern und wird nicht empfohlen.

Begründung und Umsetzung:

- [NIST SP 800-63B-4](https://pages.nist.gov/800-63-4/sp800-63b.html) verlangt 15 Zeichen, wenn das Passwort der einzige Faktor ist, und den Abgleich mit einer Liste häufiger Passwörter. Vorgaben zur Zusammensetzung und den regelmäßigen Wechsel schließt es aus. Am Laptop weichen wir bei der Länge bewusst ab, weil dort niemand aus dem Internet die Anmeldung versuchen kann. Schaltet der Verein den Wechsel oder Vorgaben zu Zeichen ein, weicht er ebenfalls ab.
- Leerzeichen zählen als Sonderzeichen, damit mehrere Wörter mit Leerzeichen erlaubt bleiben und die Vorgabe erfüllen. Beim Eintippen zeigt die Software, welche Vorgaben schon erfüllt sind.
- Die Anwendung kennt bestehende Passwörter nicht. Eine höhere Mindestlänge und neue Vorgaben zu Zeichen prüft sie bei der nächsten Anmeldung und bittet dann um ein neues Passwort. Das gilt auch, wenn ein Verein vom Laptop auf einen Server umzieht.
- Für den regelmäßigen Wechsel speichert die Hülle, wann das Passwort gesetzt wurde. Während eine Veranstaltung läuft, verlangt die Software kein neues Passwort.
- Vom Eigentümer entschieden am 2026-12-25: Vorerst bittet die Software nur um ein neues Passwort, mit „Später“ geht es ohne weiter. Die Bitte kommt bei jeder Anmeldung wieder.
- Vom Eigentümer entschieden am 2027-01-02: Liegt ein Passwort unter der Untergrenze der Umgebung, zum Beispiel nach dem Umzug vom Laptop auf einen Server, geht es nur mit einem neuen Passwort weiter ([ADR 0053](0053-umzug-mit-der-sicherung.md)). Für die eigenen Vorgaben des Vereins bleibt es bei der Bitte.

### Zweiter Faktor auf dem Server

Vom Eigentümer am 2026-12-23 für den Server gutgeheißen, am Laptop gibt es ihn nicht. Die Ausgestaltung ist ein Vorschlag:

- Freiwillig je Person. Die Vereinsverwaltung kann ihn für den ganzen Verein verlangen.
- Einmalcodes aus einer Authenticator-App (TOTP, [RFC 6238](https://www.rfc-editor.org/rfc/rfc6238.html)), keine SMS. Das Handy braucht dafür kein Netz.
- Abgefragt wird er nach dem Passwort und nur bei der Anmeldung. Die Zeitnahme braucht keine Anmeldung und ist nicht betroffen.
- Bei der Einrichtung gibt es Ersatzcodes zum Ausdrucken. Ist das Handy weg, kann auch die Vereinsverwaltung den zweiten Faktor zurücksetzen.
- Er schützt die Anmeldung, nicht die Hülle: Wer die Datenbank stiehlt, braucht ihn nicht. Deshalb bleibt es auf dem Server auch mit zweitem Faktor bei mindestens 15 Zeichen.
- Auf einem Laptop, der eine Veranstaltung ausgeliehen hat, reicht das Passwort.

### Sperre und Zeitnahme

Vom Eigentümer entschieden am 2026-12-23: Eine Sperre darf die Zeitnahme auf keinen Fall beeinträchtigen. Daraus folgt:

- Die Zeitnahme braucht weder eine Anmeldung noch den Datenschlüssel. Startnummern, Zeiten und Plätze sind nicht verschlüsselt.
- „Sperren“ blendet nur auf diesem Gerät die Namen aus. Start auslösen, Zeiten annehmen und Startnummern erfassen gehen auch im gesperrten Zustand. Die Handys merken davon nichts.
- Solange eine Veranstaltung läuft, sperrt sich nichts automatisch und keine Sitzung läuft ab, weder am Laptop noch auf dem Server. Sie läuft, sobald jemand sie so markiert oder der erste Start ausgelöst ist, und endet mit dem Abschluss.
- Der Zugang der Handys läuft frühestens mit dem Abschluss der Veranstaltung ab. Vorher endet er nur, wenn ihn jemand ausdrücklich entzieht.
- Nach einem Neustart des Laptops nimmt die Software sofort wieder Zeiten an, noch bevor sich jemand anmeldet. Nur Namen erscheinen erst nach der Anmeldung.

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
- Wer einen Einladungslink abfängt, bevor er benutzt wird, bekommt Zugang. Der Link gehört deshalb direkt zur Person, und die Vereinsverwaltung kann ihn zurückziehen. Verliert jemand die Vereinsverwaltung, enden alle offenen Links.
- Passkeys, Social Login und Single Sign-on öffnen die Personendaten nicht von selbst. Ein Passkey könnte es nur mit der WebAuthn-Erweiterung PRF und nur unter der Adresse des Servers, nicht auf dem ausgeliehenen Laptop. Für Stufe 1 bleibt es beim Passwort.
- Die Datenbank kann verschlüsselte Felder weder durchsuchen noch sortieren noch auf Dubletten prüfen. Das geschieht im Speicher (Gesamtdesign, 6.8).
- Wer während einer Veranstaltung an einen unbeaufsichtigten Laptop kommt, kann ohne „Sperren“ Namen sehen und auch gesperrt einen Start auslösen. Das nehmen wir in Kauf, weil eine verlorene Zeit schwerer wiegt.
- Wird ein Laptop gestohlen, lassen sich Passwörter ohne Sperre durchprobieren. Mit einem kurzen Passwort schützt die Verschlüsselung dann wenig; darauf weist die Anzeige hin.
- Die ungefähre Länge eines Namens bleibt am Geheimtext erkennbar.
- Wer aus dem Verein ausscheidet, verliert seine Hülle. Hat er vorher eine alte Sicherung kopiert, öffnet sein altes Passwort diese weiterhin. Ein Wechsel des Datenschlüssels hilft nur für neue Daten; die Schlüsselnummer macht ihn möglich, gebaut wird er erst bei Bedarf.
- Jede Anmeldung belegt kurz 64 MiB. Auf dem Server laufen deshalb nur wenige Berechnungen gleichzeitig, weitere warten.
- Zufällige Nonces sind laut [NIST SP 800-38D](https://nvlpubs.nist.gov/nistpubs/Legacy/SP/nistspecialpublication800-38d.pdf), Abschnitt 8.3, für höchstens 2³² Verschlüsselungen je Schlüssel zugelassen. Ein Verein erreicht das nicht.
- Auf einem älteren Laptop dauert die Anmeldung länger als gemessen; wie lange, zeigt die Generalprobe auf dem Surface.

Siehe auch: [ADR 0012](0012-lizenzen-und-code-signatur.md), [Gesamtdesign](../specs/2026-12-18-gesamtdesign-design.md)
