# Moderne Funktionen: lokal und auf dem Server

Stand: 23.12.2026. Recherche und Vorschläge. Beschlossen sind bisher die Regeln für Passwörter und die Zahl der Konten am Laptop (Abschnitt 6). Keine Rechtsberatung.

## Auf einen Blick

- Lokal genügt wenig: Vereinspasswort, Zugang der Handys per QR-Code, ein Knopf „Sperren“ und eine automatische Sicherung.
- Der Server braucht zusätzlich Schutz gegen Ausprobieren von Passwörtern, Einladungen, Regeln für Sitzungen und ein Änderungsprotokoll.
- Das Passwort bleibt der Hauptweg, weil es auch die verschlüsselten Personendaten öffnet; Passkeys kommen höchstens später und nur auf dem Server dazu (Abschnitt 2).
- Viel Nutzen bei überschaubarem Aufwand bringen Sicherung, Einladung, Änderungsprotokoll, „Sperren“ und Barrierefreiheit von Anfang an (Abschnitt 3).
- Nicht sinnvoll sind Social Login, Wallet-Pass, Push-Nachrichten, SMS und eine eigene App für Teilnehmende (Abschnitt 4).
- Ein Preis oder Abo kann Pflichten aus dem Cyber Resilience Act auslösen und sollte vorher rechtlich geprüft werden (Abschnitt 5).
- Offen sind vier Entscheidungen des Eigentümers (Abschnitt 6).

## 1. Was lokal und auf dem Server nötig ist

Die Spalten sind Vorschläge, Belege stehen dabei.

| Thema | Lokal am Laptop | Auf dem Server |
|---|---|---|
| Konten | Der Verein entscheidet: ein gemeinsames Konto oder mehrere (entschieden am 23.12.2026) | Eigenes Konto für jede Person |
| Passwort | Mindestens 8 Zeichen, Anzeige der Stärke, Abgleich mit einer mitgelieferten Liste häufiger Passwörter (entschieden am 23.12.2026) | Mindestens 15 Zeichen ([NIST][nist]), sonst gleich. Beim Ausleihen geht das Passwort vom Server mit |
| Zweiter Faktor | Keiner | Möglich (entschieden am 23.12.2026). Vorschlag: freiwillig, Code aus einer Authenticator-App (A-114) |
| Fehlversuche | Keine Kontosperre | Wachsende Wartezeit und Grenze je Adresse; eine harte Sperre ließe Fremde Konten blockieren ([OWASP][owasp-auth]) |
| Sitzung | Kein Zeitlimit bei laufender Veranstaltung | Sperre nach längerer Ruhe, Ende nach einem Tag; beides nicht bei laufender Veranstaltung (A-113) |
| Sperren | Knopf „Sperren“; danach nur Startnummern (A-81), Start und Zeitnahme laufen weiter | Zusätzlich automatisch, außer bei laufender Veranstaltung |
| Handys | Zugang per QR-Code, gebunden an Veranstaltung und Aufgabe | Zusätzlich mit Widerruf und Ablauf, frühestens mit dem Abschluss der Veranstaltung |
| Änderungsprotokoll | Klein, gleiche Technik | Nötig, je Verein getrennt ([OWASP][owasp-log]) |
| Sicherung | Automatisch, mit Erinnerung an den USB-Stick | Täglich, Wiederherstellung geprobt |
| Updates | Hinweis nur mit Internet, nie während einer Veranstaltung, auch per USB-Stick | Durch den Betreiber |
| Mehrere Vereine | Meist nur einer | Strikte Trennung mit eigenen Tests ([OWASP][owasp-tenant]) |

Am Laptop nur im Weg wären Zwei-Faktor-Anmeldung, Bestätigung per E-Mail, erzwungener Passwortwechsel und automatische Abmeldung am Ziel.

Ein verlorener Laptop gibt keine Namen preis, wohl aber Jahrgang, Verein und Zeit. Das alte Passwort öffnet die Daten auf diesem Gerät weiter, deshalb zählt seine Stärke.

Zum Betrieb eines Servers gehören TLS, Updates, Sicherung und ein Vertrag zur Auftragsverarbeitung ([Art. 28 DSGVO](https://dsgvo-gesetz.de/art-28-dsgvo/)). Das gehört in eine Anleitung, nicht in die Software. Zunächst sollte genau eine Instanz laufen: Datenschlüssel und die [Anfragebegrenzung von ASP.NET Core][ms-rate] liegen im Speicher.

## 2. Anmeldung und Verschlüsselung

Das Passwort beweist, wer jemand ist, und öffnet zugleich den Datenschlüssel des Vereins. Passkey, Social Login und ein Link per E-Mail leisten nur das Erste. Danach wäre man angemeldet und sähe trotzdem nur Startnummern.

| Weg | Bewertung |
|---|---|
| Passwort und Wiederherstellungsschlüssel | **Vorschlag für Stufe 1**, überall gleich |
| Zusätzlich ein freiwilliger Passkey auf dem Server | Später, wenn fremde Vereine dort arbeiten |
| Passkey zur Anmeldung, dann Passwort für die Namen | Zwei Schritte, schwer zu erklären |
| Server verwahrt den Schlüssel | Widerspricht A-80, der Betreiber könnte mitlesen |

Ein Passkey kann Daten nur mit der Erweiterung [PRF][mdn-prf] öffnen. Laut [Corbado][corbado], einem Anbieter von Passkey-Diensten, geht das mit aktuellen Versionen von Windows 11, macOS, iOS und Android, nicht mit Windows 10; andere Passwortmanager verhalten sich uneinheitlich. Selbst getestet ist es nicht. Ein Passkey gilt außerdem nur für die Adresse des Servers, auf dem ausgeliehenen Laptop hilft er also nicht. ASP.NET Core bringt Passkeys [nur für die Anmeldung][ms-passkey] mit.

Einladung, vergessenes Passwort und Betreiberkonto stehen im Vorschlag für ADR 0036. Für die Online-Anmeldung (A-33) ist vorzumerken: Meldet sich nachts jemand an, ist kein Datenschlüssel im Speicher. Dann bräuchte jeder Verein ein Schlüsselpaar, dessen öffentlicher Teil nur verschlüsseln kann.

## 3. Mögliche Funktionen

Nutzen, Aufwand und Vorschlag sind Einschätzungen. „Stufe 1“ heißt: als Anforderung aufnehmen, nicht sofort bauen.

| Funktion | Nutzen für den Verein | Wo | Aufwand | Schon geplant? | Vorschlag |
|---|---|---|---|---|---|
| Automatische Sicherung mit Erinnerung | Kein Verlust durch Vergessen | beide | klein | teilweise (A-94) | Stufe 1 |
| Einladung per Link oder QR-Code | Helfer aufnehmen ohne Passwort auf Zetteln | vor allem Server | mittel | Lücke zu A-82 | Stufe 1 |
| Änderungsprotokoll: wer, wann, was | Klärt Fragen zu Ergebnissen | beide | mittel | teilweise (A-49) | Stufe 1, ohne Namen von Läufern |
| Barrierefreiheit nach [WCAG 2.2][wcag] AA | Gut lesbar, mit Tastatur bedienbar | beide | klein, wenn von Anfang an | teilweise | Stufe 1 |
| Knopf „Sperren“ | Laptop kann kurz allein stehen | lokal | klein | Grundlage A-81 | Stufe 1 |
| Öffentliche Live-Seite per QR-Code | Zuschauer sehen den Stand am eigenen Handy | Server | mittel | teilweise (A-50) | später, nur Startnummern |
| Passkey | Bequem, schützt vor gefälschten Seiten | Server | mittel bis groß | nein | später |
| Check-in per QR-Code | Schnellere Ausgabe der Nummern | beide | mittel | nein | später, nur mit A-33 |
| Eigene Ergebnisseite mit Urkunde | Urkunde ohne Drucken | Server | groß | nein | später |
| Einfache Statistik je Jahr | Für Vorstand und Sponsoren | beide | klein | nein | später |

Bei der Live-Seite sollten Zuschauer nicht ins WLAN der Zeitnahme, weil sie die Verbindung der Helfer belasten würden. Eine Urkunde ohne Anmeldung ist schwierig, weil der Server den Namen dann nicht lesen kann.

Zum Vergleich: [RunSignup RaceDay][runsignup] wirbt mit Check-in per QR-Code und Nachrichten beim Zieleinlauf, [RACE RESULT][raceresult] mit Selbst-Check-in, Live-Ergebnissen, E-Mail und SMS. Mehr Anbieter wurden dafür nicht ausgewertet. Unser Vorteil liegt eher bei einfacher Bedienung, Betrieb ohne Internet und Datenschutz.

## 4. Was wir nicht bauen sollten

| Funktion | Grund |
|---|---|
| Social Login, Single Sign-on | Öffnet keine Personendaten und bindet an Anbieter |
| Push-Nachrichten | Auf dem iPhone nur für Web-Apps auf dem Home-Bildschirm ([WebKit][webkit]); für einen Lauf im Jahr zu viel |
| SMS | Kosten je Nachricht |
| Wallet-Pass | Eine Startnummer aus Papier reicht |
| Papierlisten per Foto einlesen | Cloud-KI bekäme Namen; die Schnelleingabe (A-51) genügt |
| GPS-Verfolgung, Fotogalerie, App für Teilnehmende | Großer Aufwand und neue Fragen zum Datenschutz |
| Frei einstellbare Rechte und Vorgaben zu Sonderzeichen | Vier Rollen reichen; beim Passwort zählt die Länge |

## 5. Rechtliches

- **Cyber Resilience Act:** Die Meldepflichten gelten seit dem 11.09.2026, der Rest ab dem 11.12.2027 ([EU-Kommission][cra]). Nicht monetarisierte freie Software gilt nicht als kommerziell ([EU-Kommission][cra-os]). Ein Preis für Software oder Wartung kann das ändern; dazu liegen nur Sekundärquellen vor.
- **Barrierefreiheitsstärkungsgesetz:** Es betrifft Online-Dienste, die auf einen Vertrag mit Verbrauchern zielen, mit Ausnahme für Kleinstunternehmen ([BFSG][bfsg]). Für Stufe 1 ist kein Auslöser erkennbar. Eine bezahlte Online-Anmeldung könnte darunterfallen; ob Vereine als Kleinstunternehmen zählen, ist ungeprüft.

## 6. Entscheidungen

1. Entschieden am 23.12.2026: Untergrenze 8 Zeichen am Laptop und 15 auf dem Server, Mindestlänge durch den Verein erhöhbar, regelmäßiger Wechsel nur als Option mit Hinweis (A-112, [ADR 0036](adrs/0036-verfahren-der-verschluesselung.md)).
2. Passkeys: Vorschlag, sie jetzt nur technisch zu ermöglichen und später zu bauen.
3. Entschieden am 23.12.2026: Am Laptop entscheidet der Verein, ob ein einziges Konto reicht (A-82). Die Software weist auf die Nachteile hin: Im Änderungsprotokoll steht dann nicht, wer etwas geändert hat, und bei vergessenem Passwort hilft nur der Wiederherstellungsschlüssel. Auf dem Server hat jede Person ihr eigenes Konto.
4. Öffentliche Live-Seite: Vorschlag, nur Startnummern zu zeigen.
5. Neue Anforderungen für Sicherung, Einladung, Protokoll, Sperren und Barrierefreiheit: Vorschlag, sie nach der Rückmeldung des ersten Vereins aufzunehmen.
6. Vor einem Preis oder Abo den Cyber Resilience Act rechtlich prüfen lassen.

## 7. Wie belastbar das ist

Die Angaben aus NIST SP 800-63B-4 zu Passwörtern sind am Originaltext geprüft. Die übrigen Seiten wurden automatisch gelesen und zusammengefasst; vor einer Entscheidung, die daran hängt, gehört die Stelle am Original nachgelesen. Der Verordnungstext auf EUR-Lex war nicht abrufbar.

[nist]: https://pages.nist.gov/800-63-4/sp800-63b.html
[owasp-auth]: https://cheatsheetseries.owasp.org/cheatsheets/Authentication_Cheat_Sheet.html
[owasp-log]: https://cheatsheetseries.owasp.org/cheatsheets/Logging_Cheat_Sheet.html
[owasp-tenant]: https://cheatsheetseries.owasp.org/cheatsheets/Multi_Tenant_Security_Cheat_Sheet.html
[ms-rate]: https://learn.microsoft.com/en-us/aspnet/core/performance/rate-limit?view=aspnetcore-10.0
[ms-passkey]: https://learn.microsoft.com/en-us/aspnet/core/security/authentication/passkeys/?view=aspnetcore-10.0
[mdn-prf]: https://developer.mozilla.org/en-US/docs/Web/API/Web_Authentication_API/WebAuthn_extensions
[corbado]: https://www.corbado.com/blog/passkeys-prf-webauthn.md
[wcag]: https://www.w3.org/TR/WCAG22/
[runsignup]: https://info.runsignup.com/products/raceday/
[raceresult]: https://www.raceresult.com/en/software/index
[webkit]: https://webkit.org/blog/13878/web-push-for-web-apps-on-ios-and-ipados/
[cra]: https://digital-strategy.ec.europa.eu/en/policies/cra-summary
[cra-os]: https://digital-strategy.ec.europa.eu/en/policies/cra-open-source
[bfsg]: https://www.gesetze-im-internet.de/bfsg/BJNR297010021.html
