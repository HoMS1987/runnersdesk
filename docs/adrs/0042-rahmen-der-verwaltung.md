# 0042. Rahmen der Verwaltung mit vue-router und eigenem CSS

Datum: 2026-12-24

## Status

Accepted

## Kontext

Die Verwaltung bestand aus einer einzigen Testseite. Mit der Sicherung kommt die erste weitere Seite. Statt einer Übergangslösung soll gleich der Rahmen entstehen, der bleiben kann (Wunsch des Eigentümers, 24.12.2026). [ADR 0005](0005-vue-fuer-die-verwaltungsoberflaeche.md) hat die Wahl einer UI-Bibliothek einem eigenen ADR überlassen.

## Entscheidung

Der Eigentümer hat Aufbau und Aussehen am 24.12.2026 anhand einer Skizze bestätigt.

- **Aufbau:** Kopfzeile mit dem Stand auf einen Blick, links die Navigation, rechts die Seite. Es gibt nur Menüpunkte für vorhandene Seiten.
- **Seiten:** `vue-router` 5 (MIT) mit normalen Adressen wie `/timing`. Neu laden und Lesezeichen funktionieren auf jeder Seite.
- **Aussehen:** eigenes CSS mit Variablen für alle Farben, vorerst keine UI-Bibliothek.
- **Schrift:** Archivo (SIL Open Font License 1.1, von der OSI anerkannt) aus dem Paket `@fontsource-variable/archivo`. Sie wird mitgeliefert.
- **Verbindung zum Server:** Sie gehört zum Rahmen, nicht zu einer Seite. Alle Seiten nutzen dieselben Daten.

**Alternativen:**

- **UI-Bibliothek jetzt:** Bisher braucht die Oberfläche Knöpfe, Listen und ein Auswahlfeld. Dafür reicht der Browser. Eine Bibliothek brächte eigene Updates und ein eigenes Aussehen mit.
- **vue-router 4:** weniger zusätzliche Pakete beim Bauen, aber die ältere Reihe. Laut [Anleitung zum Umstieg](https://router.vuejs.org/guide/migration/v4-to-v5.html) ändert Version 5 für uns nichts.

## Konsequenzen

- Vereinsfarben lassen sich später über die Variablen setzen, ohne die Seiten zu ändern.
- Barrierefreiheit müssen wir selbst sicherstellen: Beim Seitenwechsel wandert der Fokus auf die Seite, und jede Seite hat einen eigenen Titel.
- Kommen schwierige Bausteine dazu, etwa eine Tabelle mit Tausenden Zeilen oder eine Datumsauswahl, ist eine Bibliothek neu zu prüfen.
- `vue-router` 5 bringt beim Bauen rund 40 weitere Pakete mit. Ausgeliefert wird davon nur der Router selbst.

Siehe auch: [ADR 0021](0021-helles-und-dunkles-design.md), [oberflaeche.md](../oberflaeche.md)
