# Anmeldung

Stand: 30.12.2026. **[E]** = vom Eigentümer entschieden, **[V]** = Vorschlag, **[O]** = offen. Die Verschlüsselung dahinter regelt [ADR 0036](../adrs/0036-verfahren-der-verschluesselung.md), Cookies und Rechte [ADR 0043](../adrs/0043-anmeldung-mit-cookies-und-rechten.md).

## Auf einen Blick

- Der Eigentümer hat den Entwurf am 24.12.2026 angenommen. Umgesetzt sind alle drei Schritte, zuletzt am 30.12.2026 der Schutz für einen Server ([ADR 0049](../adrs/0049-server-nur-ueber-https-mit-bremse.md)).
- Beim ersten Start legt der Verein seinen Namen, die erste Person und ein Passwort an und druckt einen Schlüssel für den Notfall.
- Wer nicht angemeldet ist, sieht nur die Anmeldeseite. Sicherungen, Einstellungen und der QR-Code sind damit geschützt.
- Ein Computer, an dem sich schon jemand angemeldet hat, bleibt bekannt: Ist er gesperrt, läuft die Zeitnahme weiter, nur die Namen fehlen.
- Handys merken von alldem nichts, sie behalten ihren Zugang über den QR-Code **[E]**.
- Zum Zeitnehmen braucht niemand einen Benutzer. Für alles andere lädt die Vereinsverwaltung Personen per Link oder QR-Code ein und gibt ihnen Aufgaben wie „Meldestelle“ **[E]**.
- Auf einem Server richtet ein, wer zuerst kommt, wie bei anderen Programmen auch. Wer das absichern will, legt in der Konfiguration ein Einrichtungspasswort fest.
- Ein Server nimmt Passwörter nur über HTTPS. Wer zu oft falsch rät, muss warten, wird aber nie ausgesperrt.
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
- **Notfallschlüssel:** Er öffnet die Namen, wenn niemand mehr ein Passwort weiß. Erst wer die letzten fünf Zeichen eintippt, kommt weiter **[E]**, 24.12.2026. Bis dahin zeigt jede Seite denselben Schlüssel, auch auf einem zweiten Computer. So kann kein abgehefteter Ausdruck unbemerkt wertlos sein. Einen neuen gibt es erst nach dem Bestätigen, nach einem Neustart oder nach dem Wiederherstellen einer Sicherung. Wer dann noch den alten bestätigen will, erfährt, dass sein Ausdruck nicht mehr gilt.
- **Notfallschlüssel kopieren:** Neben „Drucken“ und „Als Datei speichern“ legt ein Symbol ihn in die Zwischenablage **[E]**, 01.01.2027. Das ist für alle gedacht, die ihn in einem Passwort-Manager aufbewahren.
- **Notfallschlüssel ersetzen [V]:** Unter Einstellungen › Sicherung lässt sich jederzeit ein neuer drucken, zum Beispiel wenn der Ausdruck verloren ist. Der bisherige gilt, bis der neue bestätigt ist.
- **Neuer Laptop:** „Aus Sicherung wiederherstellen“ steht gleich auf der ersten Seite. Danach gelten die Benutzer und Passwörter vom Tag der Sicherung.
- **Auf einem Server** sieht der erste Start genauso aus. Einzelheiten stehen unter „Erster Start auf einem Server“.
- **Schon genutzte Installation:** Nach dem Update erscheint dieselbe Seite. Geräte und Zeiten bleiben erhalten, verbundene Handys nehmen währenddessen weiter Zeiten.

### Anmelden

Benutzername und Passwort eingeben, fertig. Gibt es nur eine Person, entfällt das Feld für den Benutzernamen; das ist der Fall „gemeinsame Anmeldung“ am Laptop (A-82). Der Browser merkt sich den zuletzt verwendeten.

Ist das Passwort falsch, steht da nur „Benutzername oder Passwort stimmt nicht“. Niemand wird gesperrt, sonst könnte ein Fremder den Verein aussperren. Stattdessen dauert jeder weitere Versuch von derselben Adresse länger **[V]**.

„Passwort vergessen?“ erklärt zwei Wege: Die Vereinsverwaltung schickt einen neuen Link, oder man gibt den Notfallschlüssel ein und wählt ein neues Passwort. Das geht nur für jemanden aus der Vereinsverwaltung **[V]**, alle anderen bekommen danach von dort einen Link. Der benutzte Schlüssel gilt nicht mehr, und es gibt einen neuen zum Ausdrucken.

Ein neues Passwort beendet alle anderen Anmeldungen dieser Person **[V]**. Das alte gilt, bis der neue Link benutzt ist: Fällt es der Person doch noch ein, ist nichts verloren. Wer ausgesperrt werden soll, wird entfernt.

### Kopfzeile und Menü

```
┌──────────────────────────────────────────────────────────────────────────────┐
│ R  SV Musterdorf     2 Geräte verbunden   Gesichert 09:07   09:41 Uhr  ⚿ ☰ ? │
└───────────────────────────────────────────────────────┬──────────────────────┤
                                                        │ Alex                 │
                                                        │ Vereinsverwaltung    │
                                                        ├──────────────────────┤
                                                        │ Einstellungen        │
                                                        │ Passwort ändern      │
                                                        │ Dunkles Design       │
                                                        │ Über RunnersDesk     │
                                                        │ Abmelden             │
                                                        └──────────────────────┘
```

Damit die Kopfzeile nicht überladen wirkt, kommt für die Anmeldung nur ein Schloss dazu, und alles Seltene wandert in ein Menü **[E]**, 24.12.2026:

- **Schloss:** Ein Klick sperrt sofort (A-117). Der Text „Sperren“ erscheint beim Darüberfahren und für Bildschirmleser.
- **Menü ☰:** Oben steht, wer angemeldet ist und mit welchen Aufgaben. Darunter „Einstellungen“ mit einem Zahnrad (nur für die Vereinsverwaltung), „Passwort ändern“, der Wechsel zwischen hell und dunkel, „Über RunnersDesk“ und „Abmelden“. Diese Knöpfe stehen dann nicht mehr in der Kopfzeile.
- **Direkt sichtbar bleiben** verbundene Geräte, letzte Sicherung, Uhrzeit und das „?“, weil man sie am Lauftag braucht.
- **Abmelden** sperrt und vergisst zusätzlich den Computer. Das ist für fremde oder geliehene Geräte gedacht. Am Laptop, auf dem RunnersDesk läuft, wirkt es wie Sperren.

### Sperren

```
┌─────────────────────────────────────────────────────────────────────────┐
│ R  SV Musterdorf                2 Geräte verbunden   09:41 Uhr   ☰   ?  │
├─────────────────────────────────────────────────────────────────────────┤
│ Gesperrt. Zeiten laufen weiter, Namen sind ausgeblendet.  [ Entsperren ]│
│                                                                         │
│ 09:41:12,4   Ziel links    118   (ausgeblendet)                         │
│ 09:41:09,8   Ziel rechts    42   (ausgeblendet)                         │
└─────────────────────────────────────────────────────────────────────────┘
```

Entsperren kann jede Person des Vereins mit ihrem Passwort. Gesperrt bleiben Übersicht und Zeitnahme bedienbar, ohne Namen. Einstellungen und Sicherungen sind weg.

Ob sich am gesperrten Computer neue Handys verbinden lassen, stellt die Vereinsverwaltung ein **[E]**, 24.12.2026. Der Schalter steht unter Einstellungen › Benutzer › Passwörter und Sperren. Voreingestellt ist „ja“ **[V]**, damit ein Ersatzhandy am Lauftag nie am Passwort scheitert. Wer den Laptop unbeaufsichtigt stehen lässt, schaltet es aus: Sonst könnte jemand im Vorbeigehen ein fremdes Handy verbinden. Es sieht nur Nummern und Zeiten und lässt sich wieder trennen.

### Benutzer

Die Seite steht in den Einstellungen im Bereich „Benutzer“ und ist nur für die Vereinsverwaltung da.

- **Einladen:** Benutzername und Aufgaben wählen, dann erscheint ein Link mit QR-Code. Er gilt einmal und sieben Tage. Sitzt die Person daneben, öffnet „Hier festlegen“ dieselbe Seite gleich am Laptop **[V]**. Wer dort angemeldet ist, bleibt es. Der Link steht nur einmal da, weil der Server ihn nicht aufhebt; ein neuer macht den alten ungültig.
- **Aufgaben:** Eine Person kann mehrere haben. Was jede darf, steht im nächsten Abschnitt. Mindestens eine muss es sein. Zunächst unterscheidet das Programm nur zwischen Vereinsverwaltung und allen anderen, weil es die übrigen Seiten noch nicht gibt.
- **Entfernen** beendet den Zugang sofort. Computer, an denen sich nur diese Person angemeldet hat, sind danach unbekannt **[V]**. Ein Gerät, das mehrere benutzen, bleibt bekannt, bis die letzte von ihnen entfernt ist, damit dort die Zeitnahme nicht stehen bleibt. Verbundene Handys bleiben verbunden; soll auch der bisherige QR-Code nicht mehr gelten, hilft „Neuer Code“. Verliert jemand die Vereinsverwaltung, durch Entfernen oder durch andere Aufgaben, enden alle offenen Einladungen, denn die Person könnte die Links kennen **[V]**. Die Seite rät dann auch zu einem neuen Notfallschlüssel. Der alte endet nicht von selbst, sonst stünde der Verein ohne da. Die letzte Person mit Vereinsverwaltung lässt sich nicht entfernen und behält diese Aufgabe. Wer nur eingeladen ist, zählt dabei noch nicht. Geänderte Aufgaben gelten sofort, auch auf offenen Seiten.
- **Hinweis:** Verwaltet nur eine Person den Verein, rät die Seite zu einer zweiten.

### Regeln für Passwörter

Sie stehen mit dem Schalter für neue Handys auf der Seite „Passwörter und Sperren“ im Bereich „Benutzer“. Was sich einstellen lässt, legt [ADR 0036](../adrs/0036-verfahren-der-verschluesselung.md) fest: eine größere Mindestlänge, vier Arten von Zeichen und ein regelmäßiger Wechsel.

- **Grenzen [V]:** Die Mindestlänge reicht bis 64 Zeichen, sonst käme nach einem Tippfehler niemand mehr zu einem gültigen Passwort. Der Wechsel ist frühestens nach 30 Tagen möglich, vorgeschlagen ist ein Jahr.
- **Für jedes neue Passwort** gelten die Regeln sofort, auch bei Einladungen und mit dem Notfallschlüssel. Unter dem Feld steht, was noch fehlt.
- **Passt ein altes Passwort nicht mehr,** bittet das Programm gleich nach dem Anmelden um ein neues **[E]**, 25.12.2026. Mit „Später“ geht es weiter, bei der nächsten Anmeldung kommt die Bitte wieder. Niemand wird ausgesperrt: Solange es keine Veranstaltungen gibt, weiß das Programm nicht, wann Lauftag ist. Verlangen lässt es sich später immer noch.
- **Nur beim Anmelden** lässt sich das prüfen, denn das Programm kennt die Passwörter nicht. Als neues Passwort zählt das bisherige nicht.
- **Umzug auf einen Server:** Die Regeln stehen in der Datenbank beim Verein und ziehen mit der Sicherung um. Die Untergrenze des Servers gilt trotzdem: Wer ein kürzeres Passwort hat, kommt dort erst mit einem neuen hinein, ohne „Später“ **[E]**, 02.01.2027 ([Umzug](2027-01-02-umzug-design.md)).

### Aufgaben

| Aufgabe | Darf | Sieht von Läufern |
|---|---|---|
| Ohne Benutzer | Zeiten nehmen: am Handy mit QR-Code und am gesperrten Computer, dort auch starten und Startnummern erfassen | nur Startnummern |
| Meldestelle | Anmeldungen aufnehmen und ändern, Startnummern vergeben, Zahlungen abhaken | Namen und Kontaktdaten |
| Auswertung | Zeiten prüfen und korrigieren, Ergebnisse und Urkunden erstellen | Namen, keine Kontaktdaten |
| Vereinsverwaltung | alles, auch Benutzer, Einstellungen, Sicherungen und Löschen | alles |

- **Eine Aufgabe „Zeitnahme“ entfällt [E]**, 24.12.2026. Wer Zeiten nimmt, braucht keinen Benutzer, und das Prüfen und Korrigieren gehört zur Auswertung.
- **Weitere Aufgaben sind später möglich [E]**, 24.12.2026. Das Programm fragt deshalb nie nach einer Aufgabe, sondern immer nach einem einzelnen Recht, zum Beispiel „Sicherungen verwalten“. Eine Aufgabe ist nur eine Liste solcher Rechte an einer einzigen Stelle. Eine neue braucht dort eine Zeile, einen Namen und einen Satz zur Erklärung, sonst ändert sich nichts. In der Datenbank steht je Person die Liste ihrer Aufgaben als Text. Kennt eine ältere Version eine Aufgabe nicht, gibt sie dafür kein Recht.
- **Wo das in der Software steht:** Beim Einladen und Bearbeiten steht neben jeder Aufgabe ein Satz, was sie darf. Das „?“ auf der Seite „Benutzer“ zeigt die Tabelle. Im Menü sieht jede Person ihre eigenen Aufgaben.
- Was es noch nicht gibt, etwa Anmeldungen und Urkunden, bekommt seine Rechte zusammen mit der Funktion. Die Tabelle legt nur fest, wohin es gehört.

## Wer was darf

Diese Tabelle zeigt den Zugriff nach Schritt 1 und 2. Die Unterschiede zwischen Meldestelle und Auswertung kommen mit deren Seiten. Den ersten gibt es bei den Meldungen: Die Meldestelle trägt sie ein und ändert sie, die Auswertung sieht sie nur ([Entwurf zu den Seiten](2026-12-30-seiten-testlauf-design.md)).


| | Unbekannter Browser | Bekannter Computer, gesperrt | Angemeldet | Vereinsverwaltung |
|---|---|---|---|---|
| Anmelden, Einladung annehmen | ja | ja | ja | ja |
| Eingegangene Zeiten, später Start und Startnummern | nein | ja | ja | ja |
| Namen von Läufern (später) | nein | nein | ja | ja |
| Neue Geräte verbinden (QR-Code) | nein | einstellbar, sonst ja | ja | ja |
| Geräte umbenennen und trennen, neuer Code | nein | nein | ja | ja |
| Veranstaltungen und Wettbewerbe sehen | nein | nein | ja | ja |
| Veranstaltungen und Wettbewerbe anlegen, ändern und löschen | nein | nein | nein | ja |
| Sicherungen, Einstellungen, Benutzer | nein | nein | nein | ja |

- **Handys** brauchen keine Anmeldung und behalten ihren eigenen Schlüssel ([ADR 0040](../adrs/0040-zugang-der-handys-per-qr-code.md)).
- **Der Laptop selbst gilt immer als bekannt [E]**, 24.12.2026. Vergisst am Lauftag jemand das Passwort oder löscht den Browserverlauf, geht die Zeitnahme an diesem Laptop trotzdem. Wer davorsitzt, hätte ohnehin Zugriff auf die Dateien. Das gilt nur, wenn im Browser `localhost`, eine IP-Adresse oder der Name des Laptops steht **[V]**. Eine fremde Webseite kann ihren eigenen Namen auf den Laptop zeigen lassen und käme sonst über dessen Browser hinein.
- **Stand der Sicherung** in der Kopfzeile sehen alle Angemeldeten, die Seite dazu nur die Vereinsverwaltung.

## Wie es funktioniert

- **Zwei Cookies [V]:** Eines kennzeichnet den bekannten Computer und gilt ein Jahr. Das andere gehört zur Anmeldung und endet mit dem Browser. Beide sind für Skripte unlesbar (`HttpOnly`) und gehen nicht an fremde Seiten (`SameSite=Strict`); über HTTPS sind sie als `Secure` markiert. In der Datenbank steht vom ersten nur ein Prüfwert und, wer sich an dem Computer schon angemeldet hat. Das zweite kennt nur der Arbeitsspeicher.
- **Datenschlüssel:** Er liegt nur im Arbeitsspeicher und nur, solange jemand angemeldet ist **[E]**. Sperren, Abmelden und ein Neustart des Programms entfernen ihn. Nach einem Neustart sind bekannte Computer deshalb gesperrt, und die Zeitnahme läuft weiter (A-113).
- **Ende einer Anmeldung [V]:** Zwölf Stunden, nachdem die letzte Seite geschlossen wurde. Eine offene Seite meldet sich nie von selbst ab. Die Ruhesperre für den Server und die Ausnahme „Veranstaltung läuft“ kommen mit den Veranstaltungen.
- **Jede Adresse des Servers ist gesperrt, solange sie nicht ausdrücklich freigegeben ist.** Ein Test geht alle Adressen durch und vergleicht sie mit der Tabelle oben. Eine neue Adresse ohne Eintrag lässt ihn scheitern.
- **Größe einer Anfrage [V]:** Höchstens 64 KB, für Zeiten und Protokolle der Handys 1 MB, für Sicherungen ohne Grenze. Sonst könnte jeder im Netz ohne Anmeldung den Arbeitsspeicher füllen. Eine Anfrage muss ganz angekommen sein, bevor sie die Datenbank benutzt, damit eine langsame kein Wiederherstellen aufhält.
- **Laptop oder Server:** Davon hängen die Mindestlänge (8 oder 15 Zeichen **[E]**) und die Sonderstellung des Laptops ab. Das Programm hält sich für einen Laptop, bis der Betreiber es anders einstellt; Container-Image und Helm-Chart setzen „Server“ von selbst **[V]**. Hinter einem Reverse Proxy sähe sonst jeder Besucher wie der Laptop selbst aus.
- **Wiederherstellen einer Sicherung** beendet alle Anmeldungen. Der Dialog sagt dann zusätzlich, dass die Passwörter vom Tag der Sicherung gelten. Auf einem leeren Programm geht es ohne Anmeldung, weil es nichts zu überschreiben gibt. Leer heißt: kein Verein, keine Geräte und keine Zeiten. Geprüft wird das ein zweites Mal direkt vor dem Tausch, weil eine große Datei lange unterwegs sein kann. Auch wer inzwischen gesperrt oder sich abgemeldet hat, stellt nichts mehr wieder her.
- **Sicherung von vor der Anmeldung:** Sie enthält keinen Verein. Der jetzige Verein und seine Benutzer bleiben dann erhalten, sonst könnte der Erste, der die Seite öffnet, die Installation übernehmen. Das gilt auch für alles, was sich in einer beschädigten Datenbank noch lesen lässt. Kann sich danach niemand mehr anmelden, wird der Verein neu eingerichtet.
- **Beschädigte Datenbank [V]:** Dann kann sich niemand anmelden. Direkt am Laptop lässt sich trotzdem eine Sicherung wiederherstellen, denn wer davorsitzt, hat ohnehin Zugriff auf die Dateien. Andere Computer sehen nur einen Hinweis. Am Laptop startet das Programm auch mit einer beschädigten Datenbank, damit diese Seite erreichbar ist. Auf einem Server bricht der Start ab, damit der Betreiber es bemerkt. Als beschädigt gilt, was die Anmeldung braucht. Ist etwas anderes betroffen, meldet man sich wie gewohnt an und sieht, dass die Sicherung fehlschlägt.
- **Häufige Passwörter:** Der Server vergleicht mit einer mitgelieferten Liste aus [SecLists](https://github.com/danielmiessler/SecLists) (MIT) mit rund 46.000 Passwörtern ab 8 Zeichen. Die Anzeige der Stärke übernimmt der Rechenkern von [zxcvbn-ts](https://www.npmjs.com/package/@zxcvbn-ts/core) (MIT) mit den 10.000 häufigsten Einträgen derselben Liste. Das sind 128 KB, gepackt 55 KB, und sie werden nur beim Festlegen eines Passworts geladen.
- **Ohne die Wörterbücher von zxcvbn-ts [V]:** Die Pakete für Deutsch und Englisch nennen MIT, ihre Wortlisten stehen aber unter einer Datenbank-Lizenz (ODC-BY), und bei einer Liste ist keine Lizenz angegeben. Das passt nicht zur Vorgabe, nur von der OSI anerkannte Lizenzen zu verwenden. Statt der Wörterbücher zählt die Anzeige aneinandergereihte Wörter mit je 10.000 Möglichkeiten: Zwei Wörter sind „Gut“, drei „Sehr gut“.
- **Tabellen:** `Users`, `KeyEnvelopes` (Hüllen für Passwort, Einladung und Notfall) und `KnownBrowsers`, alle einem Verein zugeordnet.

## Erster Start auf einem Server

Wer die Seite zuerst öffnet, richtet den Verein ein, genau wie am Laptop **[E]**, 24.12.2026. Das ist üblich und braucht keine Erklärung.

- **Risiko:** Ist der Server schon aus dem Internet erreichbar, könnte ein Fremder schneller sein. Verloren geht dabei nichts, denn die Datenbank ist noch leer: Der Betreiber sieht statt der Einrichtung die Anmeldeseite, leert die Datenbank und fängt neu an. Anders ist es bei einem Server, der vor dem Update schon genutzt wurde: Dort lägen Zeiten offen, deshalb gehört das Einrichtungspasswort vor dem Update gesetzt.
- **Einrichtungspasswort, freiwillig:** Steht in der Konfiguration `setup_password` im Abschnitt `[server]` oder die Umgebungsvariable `RUNNERSDESK_SERVER__SETUP_PASSWORD`, fragt die erste Seite zusätzlich danach. Das gilt auch für „Aus Sicherung wiederherstellen“. Nach dem Einrichten ist der Wert wirkungslos und kann weg.
- **Falsches Einrichtungspasswort [V]:** Die Seite sagt es, und die Bremse zählt mit. Leerzeichen am Anfang und Ende sind egal. Ist es gesetzt, gilt es auch im Laptop-Betrieb. Sind Geräte und Zeiten schon da, aber kein Verein, wird es ebenso verlangt.
- **Es ist nicht das Passwort der ersten Person.** Dieses wählt sie selbst. Sonst stünde ein gültiges Passwort dauerhaft in einer Datei, und niemand bekäme den Notfallschlüssel zu sehen.
- **Hinweis:** Solange nichts eingerichtet ist und kein Einrichtungspasswort gesetzt ist, steht bei jedem Start eine Warnung im Protokoll des Servers. Die Anleitung empfiehlt, zuerst im eigenen Netz einzurichten oder das Passwort zu setzen.
- **HTTPS:** Weil ein Server Passwörter nur über HTTPS annimmt, gilt das auch für das Einrichten im eigenen Netz. Ohne HTTPS sagt die Seite, was zu tun ist.
- **Die Seite ohne HTTPS [V]:** Steht in der Adresse kein Port, führt ein Knopf auf dieselbe Seite mit https://. Benutzt der Browser schon HTTPS und nur der Server weiß es nicht, nennt sie die fehlende Einstellung. Ein bekannter, gesperrter Computer sieht auch ohne HTTPS die Zeiten, kann aber nicht entsperrt werden.

So machen es andere: [Nextcloud](https://hub.docker.com/_/nextcloud) und [Paperless-ngx](https://docs.paperless-ngx.com/configuration/) übernehmen Name und Passwort der ersten Person auf Wunsch aus der Konfiguration. [Portainer](https://docs.portainer.io/faqs/installing/i-just-installed-portainer-but-i-cant-access-the-ui-how-do-i-fix-this) lässt den ersten Besucher einrichten, schließt aber nach fünf Minuten und muss dann neu gestartet werden.

## Bremse gegen Durchprobieren

Sie gilt am Laptop und auf dem Server für jedes Passwort, den Notfallschlüssel und das Einrichtungspasswort. Handys und die Zeitnahme berührt sie nie. Begründung und Alternativen stehen in [ADR 0049](../adrs/0049-server-nur-ueber-https-mit-bremse.md).

- **Zehn Fehlversuche sind frei, danach geht jede Minute einer [E]**, 30.12.2026. Die Meldung bittet, eine Minute zu warten. Ein Tippfehler im Notfallschlüssel zählt nicht, weil der Schlüssel ihn selbst verrät.
- **Niemand wird ausgesperrt [V]:** Wer angemeldet ist oder an einem bekannten Browser sitzt, zählt als Person für sich. Wer von außen rät, hält sie nicht auf.
- **Alle Fremden zusammen [E]** haben 60 Fehlversuche, danach alle zwei Sekunden einen. Während eines Angriffs von vielen Adressen aus kann es deshalb dauern, bis sich jemand an einem neuen Computer anmelden kann.
- **Direkt am Laptop** bremst nichts, denn wer davorsitzt, hätte ohnehin Zugriff auf die Dateien **[V]**.
- **Dass jemand rät, steht vorerst nur im Protokoll des Servers [E]**, 30.12.2026. Später könnte das Betreiberkonto das Protokoll in der Oberfläche ansehen ([Feature-Ideen](../feature-ideen.md), Abschnitt K).

## Grenzen

- **Ohne HTTPS kann im selben WLAN jemand das Passwort mitlesen,** wenn man sich von einem anderen Computer oder Tablet aus anmeldet. Am Laptop ist das erlaubt, mit einem deutlichen Hinweis auf der Anmeldeseite; ein Server lehnt es ab **[E]**, 24.12.2026. Wer direkt am Laptop sitzt, hat das Problem nicht, dort verlässt nichts den Rechner. Handys brauchen kein Passwort.
- Einen Server darf man nur über seinen Reverse Proxy erreichen. Ist sein Port auch direkt offen, kann jemand HTTPS und Adresse vortäuschen. Dann bremst nur noch die gemeinsame Grenze für Fremde.
- Wer den Laptop stiehlt, kann Passwörter ohne Wartezeit durchprobieren. Dagegen hilft nur ein gutes Passwort ([ADR 0036](../adrs/0036-verfahren-der-verschluesselung.md)).
- Wer an einem gesperrten Laptop sitzt, sieht Startnummern und Zeiten, kann je nach Einstellung ein Handy verbinden und später auch einen Start auslösen. Das ist gewollt **[E]**: Eine verlorene Zeit wiegt schwerer.

## Verworfene Varianten

| Variante | Warum nicht |
|---|---|
| Gesperrt heißt: nur die Anmeldeseite | widerspricht A-113, am Lauftag könnte ein vergessenes Passwort die Zeitnahme aufhalten |
| Liste aller Benutzernamen auf der Anmeldeseite | bequemer, zeigt aber jedem im Netz, wer mitarbeitet |
| Datenschlüssel nach dem Neustart automatisch öffnen | dafür müsste er lesbar auf der Festplatte liegen, die Verschlüsselung wäre wertlos |
| Beim ersten Start ein Code aus dem Protokoll des Servers | sicher, aber umständlich: Wer nur eine Webseite bedient, kommt an das Protokoll nicht heran |
| „Sperren“ und „Einstellungen“ mit Text in der Kopfzeile | überlädt sie, neben Geräten, Sicherung und Uhrzeit |
| Fertige Benutzerverwaltung (ASP.NET Core Identity) | speichert einen eigenen Passwort-Hash neben der Hülle und kennt keinen Datenschlüssel; wir bräuchten nur einen kleinen Teil davon |

## Umsetzung

1. **Einrichten, Anmelden, Sperren:** Schloss und Menü in der Kopfzeile, alle Adressen geschützt, Notfallschlüssel, Laptop oder Server. Danach kann niemand Fremdes mehr an die Sicherungen.
2. **Benutzer:** einladen, Aufgaben mit Erklärung, Schalter für neue Handys, Passwort ändern, vergessenes Passwort und Notfallschlüssel einlösen, eigene Regeln für Passwörter.
3. **Server:** Einrichtungspasswort, Anmelden nur über HTTPS, Bremse gegen Durchprobieren, Einstellungen in Image und Chart. Dieser Schritt muss fertig sein, bevor ein Server aus dem Internet erreichbar ist. Umgesetzt am 30.12.2026. Image (amd64) und Chart sind am 30.12.2026 auf dem Entwicklungsrechner mit Docker und kind geprüft. Offen sind das Image für ARM und ein echter Reverse Proxy mit Zertifikat **[O]**.

Jeder Schritt ist ein eigener PR, Schritt 2 sind zwei: zuerst Benutzer und Passwörter, dann der Schalter und die Passwortregeln. Bis Schritt 3 veröffentlicht ist, bleibt RunnersDesk im vertrauten Netz, auch auf dem Cluster.

## Entscheidungen

Vom Eigentümer am 24.12.2026 entschieden **[E]**:

- Die letzten fünf Zeichen des Notfallschlüssels müssen eingetippt werden.
- Ohne HTTPS ist das Anmelden im Laptop-Betrieb erlaubt, auf einem Server nicht.
- Der Laptop selbst gilt immer als bekannt.
- Ob ein gesperrter Computer neue Handys verbinden darf, ist einstellbar.
- In der Kopfzeile steht nur das Schloss. Einstellungen, Passwort, Design, „Über RunnersDesk“ und Abmelden stehen im Menü.
- Es gibt die Aufgaben Meldestelle, Auswertung und Vereinsverwaltung. Weitere sind später möglich.
- Auf einem Server richtet der erste Besucher ein, das Einrichtungspasswort ist freiwillig.
- Schritt 1 wird gebaut. Schritt 2 und 3 folgen danach.
