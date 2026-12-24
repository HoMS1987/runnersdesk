# Anmeldung

Stand: 24.12.2026. **[E]** = vom Eigentümer entschieden, **[V]** = Vorschlag, **[O]** = offen. Die Verschlüsselung dahinter regelt [ADR 0036](../adrs/0036-verfahren-der-verschluesselung.md).

## Auf einen Blick

- Der Eigentümer findet den Entwurf gut (24.12.2026). Gebaut wird, sobald die fünf Fragen im letzten Abschnitt beantwortet sind.
- Beim ersten Start legt der Verein seinen Namen, die erste Person und ein Passwort an und druckt einen Schlüssel für den Notfall.
- Wer nicht angemeldet ist, sieht nur die Anmeldeseite. Sicherungen, Einstellungen und der QR-Code sind damit geschützt.
- Ein Computer, an dem sich schon jemand angemeldet hat, bleibt bekannt: Ist er gesperrt, läuft die Zeitnahme weiter, nur die Namen fehlen.
- Handys merken von alldem nichts, sie behalten ihren Zugang über den QR-Code **[E]**.
- Weitere Personen lädt die Vereinsverwaltung per Link oder QR-Code ein und gibt ihnen Aufgaben wie „Meldestelle“ **[E]**.
- Umgesetzt wird in drei Schritten: erst Einrichten, Anmelden und Sperren, dann Benutzer, zuletzt die Besonderheiten eines Servers im Internet.

## Ziel

Heute kann jeder, der die Hauptseite erreicht, eine Sicherung herunterladen, einen alten Stand wiederherstellen und Geräte trennen. Die Anmeldung schließt das vor dem ersten Release **[E]**. Außerdem braucht die Läuferdatei sie: Der Datenschlüssel, mit dem Namen verschlüsselt werden, öffnet sich nur mit einem Passwort.

Umgesetzt werden damit A-81, A-82, A-84, A-112, A-113, A-115 und A-117. Das Verfahren und die Regeln für Passwörter sind schon entschieden und werden hier nicht neu verhandelt.

## Nicht-Ziele

- Kein zweiter Faktor (A-114, Stufe 2), keine Passkeys, keine Anmeldung über Google oder andere Anbieter.
- Kein Änderungsprotokoll (A-116). Es braucht Daten, die sich ändern, und folgt mit ihnen.
- Kein „Passwort vergessen“ per E-Mail. Es könnte die Namen nicht öffnen ([ADR 0036](../adrs/0036-verfahren-der-verschluesselung.md)).
- Vorerst ein Verein je Installation **[V]**. Mehrere Vereine auf einem Server und das Betreiberkonto kommen, wenn ein zweiter Verein sie braucht.

## Ablauf

### Erster Start

```
┌──────────────────────────────────────────────┐   ┌──────────────────────────────────────────────┐
│ Willkommen                   Schritt 1 von 2 │   │ Schlüssel für den Notfall    Schritt 2 von 2 │
│                                              │   │                                              │
│ Name des Vereins  [ SV Musterdorf         ]  │   │       7KQ2 M9XD 4HTR 0PWN                    │
│ Benutzername      [ Alex                  ]  │   │       C3VB 6ZFG 1JYE 5SA8 K                  │
│ Passwort          [ läufer mögen warmen t ]  │   │                                              │
│                   ■■■□ Gut                   │   │ [ Drucken ]  [ Als Datei speichern ]         │
│                                              │   │ Die letzten fünf Zeichen: [       ]          │
│ [ Weiter ]  Aus Sicherung wiederherstellen … │   │ [ Fertig ]                                   │
└──────────────────────────────────────────────┘   └──────────────────────────────────────────────┘
```

- **Benutzername:** So heißt das Feld überall **[E]**, 24.12.2026. Der Vorname oder eine Aufgabe wie „Meldestelle“ genügt. Er steht lesbar in der Datenbank, weil das Programm ihn vor dem Anmelden braucht.
- **Passwort:** Es ist beim Festlegen sichtbar und lässt sich verbergen **[V]**. Das erspart das zweite Eintippen. Darunter stehen Stärke und Tipp (A-112).
- **Notfallschlüssel:** Er öffnet die Namen, wenn niemand mehr ein Passwort weiß. Erst wer die letzten fünf Zeichen eintippt, kommt weiter **[V]**. Bricht jemand vorher ab, zeigt der nächste Besuch einen neuen Schlüssel.
- **Neuer Laptop:** „Aus Sicherung wiederherstellen“ steht gleich auf der ersten Seite. Danach gelten die Benutzer und Passwörter vom Tag der Sicherung.
- **Schon genutzte Installation:** Nach dem Update erscheint dieselbe Seite. Geräte und Zeiten bleiben erhalten, verbundene Handys nehmen währenddessen weiter Zeiten.

### Anmelden

Benutzername und Passwort eingeben, fertig. Gibt es nur eine Person, entfällt das Feld für den Benutzernamen; das ist der Fall „gemeinsame Anmeldung“ am Laptop (A-82). Der Browser merkt sich den zuletzt verwendeten.

Ist das Passwort falsch, steht da nur „Benutzername oder Passwort stimmt nicht“. Niemand wird gesperrt, sonst könnte ein Fremder den Verein aussperren. Stattdessen dauert jeder weitere Versuch von derselben Adresse länger **[V]**.

„Passwort vergessen?“ erklärt zwei Wege: Die Vereinsverwaltung schickt einen neuen Link, oder man gibt den Notfallschlüssel ein und wählt ein neues Passwort. Danach gibt es einen neuen Notfallschlüssel zum Ausdrucken.

### Sperren

```
┌─────────────────────────────────────────────────────────────────────────┐
│ R  SV Musterdorf                    2 Geräte verbunden   09:41 Uhr   ?  │
├─────────────────────────────────────────────────────────────────────────┤
│ Gesperrt. Zeiten laufen weiter, Namen sind ausgeblendet.  [ Entsperren ]│
│                                                                         │
│ 09:41:12,4   Ziel links    118   (ausgeblendet)                         │
│ 09:41:09,8   Ziel rechts    42   (ausgeblendet)                         │
└─────────────────────────────────────────────────────────────────────────┘
```

Ein Klick auf „Sperren“ in der Kopfzeile genügt (A-117). Entsperren kann jede Person des Vereins mit ihrem Passwort. Gesperrt bleiben Übersicht und Zeitnahme bedienbar, ohne Namen. Auch ein Ersatzhandy lässt sich weiter verbinden **[V]**, sonst könnte ein kaputtes Handy am Lauftag die Zeitnahme doch aufhalten. Einstellungen und Sicherungen sind weg.

### Benutzer

Die Seite steht in den Einstellungen im Bereich „Benutzer“ und ist nur für die Vereinsverwaltung da.

- **Einladen:** Benutzername und Aufgaben wählen, dann erscheint ein Link mit QR-Code. Er gilt einmal und sieben Tage. Sitzt die Person daneben, öffnet „Hier festlegen“ dieselbe Seite gleich am Laptop **[V]**.
- **Aufgaben** sind Vereinsverwaltung, Meldestelle, Zeitnahme und Auswertung, auch mehrere zugleich. Zunächst unterscheidet das Programm nur zwischen Vereinsverwaltung und allen anderen, weil es die übrigen Seiten noch nicht gibt.
- **Entfernen** beendet den Zugang sofort. Die letzte Person mit Vereinsverwaltung lässt sich nicht entfernen.
- **Hinweis:** Verwaltet nur eine Person den Verein, rät die Seite zu einer zweiten.

## Wer was darf

| | Unbekannter Browser | Bekannter Computer, gesperrt | Angemeldet | Vereinsverwaltung |
|---|---|---|---|---|
| Anmelden, Einladung annehmen | ja | ja | ja | ja |
| Eingegangene Zeiten, später Start und Startnummern | nein | ja | ja | ja |
| Namen von Läufern (später) | nein | nein | ja | ja |
| Neue Geräte verbinden (QR-Code) | nein | ja | ja | ja |
| Geräte umbenennen und trennen, neuer Code | nein | nein | ja | ja |
| Sicherungen, Einstellungen, Benutzer | nein | nein | nein | ja |

- **Handys** brauchen keine Anmeldung und behalten ihren eigenen Schlüssel ([ADR 0040](../adrs/0040-zugang-der-handys-per-qr-code.md)).
- **Der Laptop selbst gilt immer als bekannt [V].** Vergisst am Lauftag jemand das Passwort oder löscht den Browserverlauf, geht die Zeitnahme an diesem Laptop trotzdem. Wer davorsitzt, hätte ohnehin Zugriff auf die Dateien.
- **Stand der Sicherung** in der Kopfzeile sehen alle Angemeldeten, die Seite dazu nur die Vereinsverwaltung.

## Wie es funktioniert

- **Zwei Cookies [V]:** Eines kennzeichnet den bekannten Computer und gilt ein Jahr. Das andere gehört zur Anmeldung und endet mit dem Browser. Beide sind für Skripte unlesbar (`HttpOnly`) und gehen nicht an fremde Seiten (`SameSite=Strict`); über HTTPS sind sie als `Secure` markiert. In der Datenbank steht vom ersten nur ein Prüfwert, das zweite kennt nur der Arbeitsspeicher.
- **Datenschlüssel:** Er liegt nur im Arbeitsspeicher und nur, solange jemand angemeldet ist **[E]**. Sperren, Abmelden und ein Neustart des Programms entfernen ihn. Nach einem Neustart sind bekannte Computer deshalb gesperrt, und die Zeitnahme läuft weiter (A-113).
- **Ende einer Anmeldung [V]:** Zwölf Stunden, nachdem die letzte Seite geschlossen wurde. Eine offene Seite meldet sich nie von selbst ab. Die Ruhesperre für den Server und die Ausnahme „Veranstaltung läuft“ kommen mit den Veranstaltungen.
- **Jede Adresse des Servers ist gesperrt, solange sie nicht ausdrücklich freigegeben ist.** Ein Test geht alle Adressen durch und vergleicht sie mit der Tabelle oben. Eine neue Adresse ohne Eintrag lässt ihn scheitern.
- **Laptop oder Server:** Davon hängen die Mindestlänge (8 oder 15 Zeichen **[E]**) und die Sonderstellung des Laptops ab. Das Programm hält sich für einen Laptop, bis der Betreiber es anders einstellt; Container-Image und Helm-Chart setzen „Server“ von selbst **[V]**. Hinter einem Reverse Proxy sähe sonst jeder Besucher wie der Laptop selbst aus.
- **Erster Start auf einem Server:** Ohne Schutz könnte ein Fremder die Einrichtung übernehmen. Dort fragt die erste Seite deshalb nach einem Code, der im Protokoll des Servers steht oder in der Konfiguration festgelegt ist **[V]**.
- **Wiederherstellen einer Sicherung** beendet alle Anmeldungen. Der Dialog sagt dann zusätzlich, dass die Passwörter vom Tag der Sicherung gelten. Auf einem leeren Programm geht es ohne Anmeldung, weil es nichts zu überschreiben gibt.
- **Häufige Passwörter:** Der Server vergleicht mit einer mitgelieferten Liste, zum Beispiel aus [SecLists](https://github.com/danielmiessler/SecLists) (MIT). Die Anzeige der Stärke übernimmt [zxcvbn-ts](https://www.npmjs.com/package/@zxcvbn-ts/core) (MIT) mit deutschem und englischem Wörterbuch. Es wird nur beim Festlegen eines Passworts geladen. Wie groß das wird, ist noch zu messen **[O]**.
- **Tabellen:** `Users`, `KeyEnvelopes` (Hüllen für Passwort, Einladung und Notfall) und `KnownBrowsers`, alle einem Verein zugeordnet.

## Grenzen

- **Ohne HTTPS kann im selben WLAN jemand das Passwort mitlesen,** wenn man sich von einem anderen Computer oder Tablet aus anmeldet. Am Laptop selbst besteht das Problem nicht, dort verlässt nichts den Rechner. Handys brauchen kein Passwort.
- Wer den Laptop stiehlt, kann Passwörter ohne Wartezeit durchprobieren. Dagegen hilft nur ein gutes Passwort ([ADR 0036](../adrs/0036-verfahren-der-verschluesselung.md)).
- Wer an einem gesperrten Laptop sitzt, sieht Startnummern und Zeiten, kann ein Handy verbinden und später auch einen Start auslösen. Das ist gewollt **[E]**: Eine verlorene Zeit wiegt schwerer.

## Verworfene Varianten

| Variante | Warum nicht |
|---|---|
| Gesperrt heißt: nur die Anmeldeseite | widerspricht A-113, am Lauftag könnte ein vergessenes Passwort die Zeitnahme aufhalten |
| Liste aller Benutzernamen auf der Anmeldeseite | bequemer, zeigt aber jedem im Netz, wer mitarbeitet |
| Datenschlüssel nach dem Neustart automatisch öffnen | dafür müsste er lesbar auf der Festplatte liegen, die Verschlüsselung wäre wertlos |
| Fertige Benutzerverwaltung (ASP.NET Core Identity) | speichert einen eigenen Passwort-Hash neben der Hülle und kennt keinen Datenschlüssel; wir bräuchten nur einen kleinen Teil davon |

## Umsetzung

1. **Einrichten, Anmelden, Sperren:** alle Adressen geschützt, Notfallschlüssel, Laptop oder Server. Danach kann niemand Fremdes mehr an die Sicherungen.
2. **Benutzer:** einladen, Aufgaben, Passwort ändern, vergessenes Passwort und Notfallschlüssel einlösen, eigene Regeln für Passwörter.
3. **Server:** Code beim ersten Start, Bremse gegen Durchprobieren, Einstellungen in Image und Chart. Dieser Schritt muss fertig sein, bevor ein Server aus dem Internet erreichbar ist.

Jeder Schritt ist ein eigener PR. Bis Schritt 3 bleibt RunnersDesk im vertrauten Netz, auch auf dem Cluster.

## Offene Fragen

1. **Notfallschlüssel:** Müssen die letzten fünf Zeichen eingetippt werden, bevor es weitergeht? Vorschlag: ja. Die Alternative ist „Später“ mit einer Erinnerung in der Übersicht; bequemer, aber dann fehlt der Zettel vielleicht, wenn er gebraucht wird.
2. **Anmelden ohne HTTPS von einem anderen Gerät im WLAN:** erlauben mit deutlichem Hinweis oder ablehnen? Vorschlag: am Laptop-Betrieb erlauben mit Hinweis, auf einem Server ablehnen.
3. **Der Laptop selbst gilt immer als bekannt,** auch ohne frühere Anmeldung. Passt das?
4. **Neue Handys auch am gesperrten Laptop verbinden?** Vorschlag: ja, damit ein Ersatzhandy nie am Passwort scheitert. Der Preis: Wer am unbeaufsichtigten Laptop vorbeikommt, könnte ein fremdes Handy verbinden. Es sieht nur Nummern und Zeiten und lässt sich wieder trennen.
5. **Freigabe:** Darf Schritt 1 so gebaut werden?
