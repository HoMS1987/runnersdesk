# Handtests: Zeitnahme mit Handys

Wie ein Ergebnis eingetragen wird, steht in der [Übersicht](README.md). **R** heißt: neu prüfen, bevor ein Verein eine neue Version bekommt.

## Vorbereitung

- Das veröffentlichte Programm starten, nicht aus der Entwicklungsumgebung. Dort fehlt der Service Worker, und die Daten liegen woanders.
- Handys und Laptop im selben WLAN.
- Gebraucht werden ein iPhone, ein Android-Handy und für Z-12 bis Z-14 ein zweiter Laptop oder ein zweiter Datenordner.

## Verbinden und tippen

| Nr. | Was tun | Was passieren muss | Zuletzt geprüft |
|---|---|---|---|
| Z-01 **R** | Android: QR-Code am Laptop mit der Kamera scannen, Zeit tippen | Zeitnahme öffnet sich, Zeit steht am Laptop | bestanden 24.12.2026, Honor Magic5 Pro über VPN, #57 |
| Z-02 **R** | iPhone: dasselbe | wie Z-01 | bestanden 29.12.2026, iPhone 13 mit iOS 27.2.1, 0.1.0-alpha07 (Teststand) |
| Z-03 | Code von Hand eintippen, mit und ohne Bindestrich | Handy ist verbunden | bestanden 24.12.2026, Honor Magic5 Pro und Surface über VPN, #57 |
| Z-04 | Ein Handy am Laptop trennen, dort eine Zeit tippen, neu scannen | Die Zeit kommt nach, ein zweites Gerät bleibt die ganze Zeit verbunden | bestanden 24.12.2026, Honor Magic5 Pro und Surface über VPN, #57 |
| Z-05 | iPhone: nach dem Scannen „Zum Home-Bildschirm“, von dort öffnen, Zeit tippen | Zeitnahme ist verbunden, ohne neu zu scannen | bestanden 29.12.2026, iPhone 13 mit iOS 27.2.1, 0.1.0-alpha07 (Teststand) |
| Z-06 | iPhone und Android: zehnmal so schnell wie möglich tippen | Zehn Zeiten in der Liste, die Seite vergrößert sich nicht | bestanden 29.12.2026, iPhone 13 mit iOS 27.2.1 (Safari) und Honor Magic5 Pro (Browser), Windows-PC, 0.1.0-alpha08 (Teststand) |
| Z-23 | iPhone und Android: 20-mal tippen und den Finger dabei jedes Mal ein Stück über den Knopf rutschen lassen | Genau 20 Zeiten kommen dazu | bestanden 29.12.2026, 0.1.0-alpha08 (Teststand), Windows-PC: iPhone 13 mit iOS 27.2.1 (Safari) sowie Honor Magic5 Pro im Browser und in der Android-App |
| Z-07 | iPhone und Android: in der Liste nach oben und über den Anfang hinaus ziehen | Die Seite lädt nicht neu | bestanden 29.12.2026, iPhone 13 mit iOS 27.2.1 (Safari) und Honor Magic5 Pro (Browser), Windows-PC, 0.1.0-alpha08 (Teststand). Mit 0.1.0-alpha07 lud die Seite auf dem iPhone neu |
| Z-08 | Eine Zeit tippen und dabei auf den Knopf achten | Er leuchtet auf, Android vibriert kurz | bestanden 29.12.2026, Surface Pro 7, 0.1.0-alpha07 (Teststand), Edge auf Android |
| Z-09 | Gerät am Laptop umbenennen | Name und Nummer stimmen am Laptop und auf dem Handy | bestanden 24.12.2026, Honor Magic5 Pro und Surface, #58; danach noch Wortlaut geändert |

## Verbindung weg

| Nr. | Was tun | Was passieren muss | Zuletzt geprüft |
|---|---|---|---|
| Z-10 **R** | WLAN am Handy aus, drei Zeiten tippen, WLAN an | Alle drei kommen einmal und in der richtigen Reihenfolge an | bestanden 21.12.2026, Android (Edge) und iPhone (Safari), Durchstich; seitdem viel geändert |
| Z-11 | Programm am Laptop beenden, auf beiden Handys tippen, wieder starten | Alle Zeiten kommen an, die Liste am Laptop zeigt sie ohne Neuladen | bestanden 21.12.2026, Android (Edge) und iPhone (Safari), Durchstich; seitdem viel geändert |

Weitere Ergebnisse zu Hotspot, WLAN ohne Internet und HTTPS stehen in [https-im-lokalen-netz.md](../https-im-lokalen-netz.md).

## Zwei Laptops oder zwei Vereine

Mit der Android-App. Im Browser kommt die Frage nur, wenn beide Laptops nacheinander dieselbe Adresse haben, denn er speichert die Zeiten je Adresse getrennt.

| Nr. | Was tun | Was passieren muss | Zuletzt geprüft |
|---|---|---|---|
| Z-12 | Mit Laptop A verbinden, WLAN aus, zwei Zeiten tippen, WLAN an und den Code von Laptop B scannen | Das Handy fragt, ob die zwei Zeiten hierher gehören. B bekommt sie nicht von selbst | bestanden 29.12.2026, Android-App (#92) auf Honor Magic5 Pro, Surface Pro 7 und Windows-PC, 0.1.0-alpha07 (Teststand) |
| Z-13 | Bei der Frage weiter tippen | Neue Zeiten gehen sofort an B | bestanden 29.12.2026, Android-App (#92) auf Honor Magic5 Pro, Surface Pro 7 und Windows-PC, 0.1.0-alpha07 (Teststand) |
| Z-14 | „Nein“ antworten, wieder den Code von A scannen | Die zwei Zeiten kommen bei A an, bei B stehen sie nicht | bestanden 29.12.2026, Android-App (#92) auf Honor Magic5 Pro, Surface Pro 7 und Windows-PC, 0.1.0-alpha07 (Teststand) |

## Uhr

| Nr. | Was tun | Was passieren muss | Zuletzt geprüft |
|---|---|---|---|
| Z-15 | Zwei Handys, gleichzeitig tippen | Beide Zeiten sind am Laptop höchstens 0,2 s auseinander | bestanden 21.12.2026, Android und iPhone, Durchstich: gleiche Zehntelsekunde |
| Z-16 | Handy verbunden. Zeit tippen, Uhr des Laptops um 5 Minuten verstellen, eine Minute warten, wieder tippen. Dabei eine Stoppuhr mitlaufen lassen | Der Abstand der beiden Zeiten am Laptop stimmt mit der Stoppuhr überein. Die Uhrzeiten beider Zeiten sind verschoben | bestanden 29.12.2026, Surface Pro 7, 0.1.0-alpha07 (Teststand), Edge auf Android, 180,56 s auf beiden Uhren |
| Z-17 | Wie Z-16, statt die Uhr zu verstellen das Programm beenden und neu starten | wie Z-16, ohne Verschiebung | bestanden 29.12.2026, Surface Pro 7, 0.1.0-alpha07 (Teststand), Edge auf Android. Stoppuhr 60,83 s, gemessen 60,86 s |
| Z-18 | Bildschirm eine Minute sperren, entsperren, tippen | Die Zeit stimmt mit der Uhr überein | bestanden 21.12.2026, Android (Edge) und iPhone (Safari), Durchstich |

Danach die Uhr des Laptops wieder automatisch stellen lassen.

## Anzeige

| Nr. | Was tun | Was passieren muss | Zuletzt geprüft |
|---|---|---|---|
| Z-19 | Bildschirm über HTTPS zehn Minuten nicht berühren | Er bleibt an | bestanden 22.12.2026, Android (Edge), iPhone in Safari und als Web-App |
| Z-20 | Im Menü ☰ „Protokoll zur Fehlersuche“ öffnen, kopieren, teilen und schließen | Text ist vollständig, keine Zeit fehlt danach | offen, seit 30.12.2026 im Menü. Vorher bestanden 29.12.2026, Surface Pro 7, 0.1.0-alpha07 (Teststand), Edge auf Android |
| Z-21 | Verwaltung am Handy öffnen | Schloss, Menü und Hilfe stehen oben rechts, nichts ist abgeschnitten | bestanden 29.12.2026, Surface Pro 7, 0.1.0-alpha07 (Teststand), Edge auf Android |
| Z-22 | iPhone: im Menü ☰ „Über RunnersDesk“ öffnen und neben das Fenster tippen, dasselbe mit dem Menü | Beide schließen sich, und es kommt keine Zeit dazu | offen, seit 30.12.2026 im Menü. Vorher bestanden 29.12.2026, iPhone 13 mit iOS 27.2.1 (Safari) und Honor Magic5 Pro (Browser), Windows-PC, 0.1.0-alpha08 (Teststand). Mit 0.1.0-alpha07 blieb es auf dem iPhone offen |
