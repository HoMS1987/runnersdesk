# 0049. Ein Server nimmt Passwörter nur über HTTPS und bremst das Durchprobieren

Datum: 2026-12-30

## Status

Accepted

## Kontext

Mit [ADR 0043](0043-anmeldung-mit-cookies-und-rechten.md) hat die Verwaltung eine Anmeldung. Für einen Server, den Fremde erreichen, fehlten drei Dinge aus dem [Entwurf zur Anmeldung](../specs/2026-12-24-anmeldung-design.md): Passwörter nur über HTTPS **[E]**, eine Bremse gegen das Durchprobieren und ein freiwilliges Einrichtungspasswort **[E]**. Eine Bremse kann selbst zur Waffe werden: Wer ein Konto nach einigen falschen Passwörtern sperrt, lässt Fremde den Verein aussperren. Die Zeitnahme darf sie nie berühren.

Hinter einem Reverse Proxy kennt der Server Protokoll und Adresse des Aufrufers nur aus den Kopfzeilen des Proxys. Ist sein Port auch direkt erreichbar, kann jeder sie frei erfinden. Auf Adressen allein darf sich die Bremse deshalb nicht verlassen.

## Entscheidung

- **Nur über HTTPS:** Im Betrieb als Server lehnt RunnersDesk ohne HTTPS jede Anfrage ab, die etwas sendet (POST und PUT). Ausgenommen sind die Anfragen der Handys und der gesperrten Computer, denn sie enthalten nie ein Passwort. Eine neue Adresse ist damit von selbst geschützt. Im Laptop-Betrieb bleibt es beim Hinweis.
- **Bremse als Vorrat:** Jeder hat zehn Fehlversuche, danach kommt jede Minute einer dazu. Gezählt wird vor der Prüfung, ein richtiges Passwort gibt seinen Versuch zurück. Wer warten muss, erhält auch mit dem richtigen Passwort nur die Bitte zu warten.
- **Wer zählt zusammen:** Angemeldete und bekannte Browser je Person, Fremde je Adresse (bei IPv6 je Anschluss, also die ersten 64 Bit). Alle Fremden teilen sich zusätzlich 60 Versuche, von denen alle zwei Sekunden einer nachwächst. Direkt am Laptop bremst nichts. Ein bekannter Browser zählt nicht für sich selbst, weil er mit jeder Anmeldung ein neuer wird: Ein Mitglied bekäme sonst mit dem eigenen Passwort immer neue Versuche für fremde.
- **Was gebremst wird:** Passwort, bisheriges Passwort, Notfallschlüssel und Einrichtungspasswort. Der Link einer Einladung nicht: Seine 256 Bit lassen sich nicht erraten.
- **Nur im Arbeitsspeicher**, weil es nur eine Instanz gibt. Ein voller Vorrat braucht keinen Eintrag, und jeder Eintrag eines Fremden kostet einen der gemeinsamen Versuche. Dadurch bleiben es wenige Hundert.
- **Einrichtungspasswort** (`setup_password` im Abschnitt `[server]`): Es wird beim Einrichten und beim Wiederherstellen auf einem leeren Server verlangt und wirkt danach nicht mehr.
- **Container-Image:** Es glaubt den Kopfzeilen eines Reverse Proxys von selbst (`ASPNETCORE_FORWARDEDHEADERS_ENABLED`). Ohne sie könnte sich dort niemand anmelden.

**Alternativen:**

- **Benutzer nach einigen Fehlversuchen sperren:** einfach, aber jeder Fremde könnte den Verein aussperren.
- **Nur je Adresse zählen:** wirkungslos gegen viele oder erfundene Adressen.
- **Die eingebaute Begrenzung von ASP.NET Core:** Sie zählt alle Anfragen, auch richtige, und kennt das Ergebnis der Prüfung nicht.
- **Umleiten auf HTTPS:** Der Server kennt die richtige Adresse nicht, und ein Passwort wäre bis dahin schon gesendet. Das Umleiten übernimmt der Reverse Proxy.

## Konsequenzen

- Ein Server braucht einen Reverse Proxy mit Zertifikat. Wer ihn ohne HTTPS betrieben hat, kann sich nach dem Update dort nicht mehr anmelden; die Seite sagt, was fehlt. Handys senden weiter.
- Solange jemand von vielen Adressen aus rät, müssen sich auch ehrliche Personen an unbekannten Browsern gedulden. Bekannte Computer und Angemeldete merken nichts davon.
- Sendet ein Reverse Proxy die Adresse nicht mit, teilen sich alle unbekannten Browser zehn Versuche.
- Ein Neustart füllt alle Vorräte wieder auf.

Siehe auch: [ADR 0036](0036-verfahren-der-verschluesselung.md), [ADR 0039](0039-container-image-fuer-den-server.md)
