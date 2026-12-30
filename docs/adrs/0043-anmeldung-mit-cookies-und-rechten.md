# 0043. Anmeldung mit zwei Cookies und Rechten je Adresse

Datum: 2026-12-24

## Status

Accepted

## Kontext

Bisher konnte jeder, der die Hauptseite erreicht, Sicherungen herunterladen und wiederherstellen. [ADR 0036](0036-verfahren-der-verschluesselung.md) legt fest, wie ein Passwort den Datenschlüssel öffnet, aber nicht, wie der Browser angemeldet bleibt und wer welche Adresse des Servers benutzen darf. Eine Sperre darf die Zeitnahme nie aufhalten (A-113). Den Ablauf hat der Eigentümer am 24.12.2026 im [Entwurf zur Anmeldung](../specs/2026-12-24-anmeldung-design.md) angenommen.

## Entscheidung

- **Zwei Cookies:** Eines kennzeichnet den bekannten Computer und gilt ein Jahr, das andere gehört zur Anmeldung. Beide enthalten nur einen Zufallswert. Skripte können sie nicht lesen, und fremde Seiten lösen sie nicht aus.
- **Datenschlüssel nur im Arbeitsspeicher**, bei der Anmeldung. Sperren, Abmelden, das Wiederherstellen einer Sicherung und ein Neustart entfernen ihn.
- **Jede Adresse ist geschlossen, solange sie keine Regel hat.** Die Regel steht dort, wo die Adresse angelegt wird. Ein Test vergleicht alle Adressen mit einer Tabelle.
- **Rechte statt Aufgaben:** Server und Oberfläche fragen nach einem einzelnen Recht wie „Sicherungen verwalten“. Eine Aufgabe wie „Vereinsverwaltung“ ist eine Liste von Rechten an einer Stelle.
- **Laptop oder Server** (`mode` im Abschnitt `[server]`): Am Laptop ist der Rechner selbst immer bekannt, und 8 Zeichen genügen für ein Passwort. Auf einem Server gilt beides nicht, dort sind es 15 Zeichen. Voreingestellt ist der Laptop, das Container-Image setzt „Server“.
- **Wiederherstellen ohne Anmeldung** geht nur in zwei Fällen: solange es weder Verein noch Geräte noch Zeiten gibt, und am Laptop selbst, wenn die Datenbank beschädigt ist und sich deshalb niemand anmelden kann. Direkt vor dem Tausch wird das noch einmal geprüft.
- **Eine Sicherung ohne Verein** ersetzt den vorhandenen Verein und seine Benutzer nicht.

**Alternativen:**

- **ASP.NET Core Identity:** speichert einen eigenen Passwort-Hash neben der Hülle und kennt keinen Datenschlüssel.
- **Cookie-Anmeldung von ASP.NET Core:** verschlüsselt die Angaben im Cookie selbst. Der Datenschlüssel bräuchte trotzdem einen Speicher auf dem Server, und ein einzelner Zufallswert ist leichter zu widerrufen.
- **Aufgaben direkt abfragen:** kürzer, aber jede neue Aufgabe würde Änderungen an vielen Stellen bedeuten.

## Konsequenzen

- Nach einem Neustart meldet sich jeder neu an. Die Zeitnahme läuft bis dahin weiter.
- Es gibt nur eine Instanz des Servers, denn die Anmeldungen liegen in ihrem Arbeitsspeicher. Das galt schon vorher ([ADR 0039](0039-container-image-fuer-den-server.md)).
- Eine vergessene Regel fällt sofort auf, weil die Adresse dann nicht funktioniert.
- Ohne HTTPS kann im selben WLAN jemand ein Passwort mitlesen. Die Anmeldeseite weist darauf hin. Ein Server lehnt das seit dem 30.12.2026 ab ([ADR 0049](0049-server-nur-ueber-https-mit-bremse.md)).

Siehe auch: [ADR 0009](0009-verschluesselung-der-personendaten.md), [ADR 0040](0040-zugang-der-handys-per-qr-code.md)
