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
- **Aussehen:** eigenes CSS mit Variablen für alle Farben, keine Bibliothek mit fertigem Aussehen.
- **Eigene Bausteine:** Sie entstehen nach und nach in einem eigenen Ordner, sobald eine Seite sie braucht. Ein eigenes Paket wird daraus erst, wenn ein zweites Projekt sie nutzt.
- **Schwierige Bausteine**, etwa ein Auswahlfeld mit Suche oder eine Datumsauswahl, bauen auf Reka UI (MIT) auf. Es liefert Verhalten und Tastaturbedienung, aber kein Aussehen. Die Seiten verwenden nur unsere Bausteine, nie Reka UI direkt.
- **Zeitpunkt und Version:** Reka UI kommt erst mit dem ersten Baustein dazu, der es braucht. Ist Version 3 dann fertig, nehmen wir sie, sonst Version 2. Am 24.12.2026 war 2.12.0 aktuell und Version 3 in der Alpha-Phase.
- **Schrift:** Archivo (SIL Open Font License 1.1, von der OSI anerkannt) aus dem Paket `@fontsource-variable/archivo`. Sie wird mitgeliefert.
- **Verbindung zum Server:** Sie gehört zum Rahmen, nicht zu einer Seite. Alle Seiten nutzen dieselben Daten.

**Alternativen:**

- **Bibliothek mit fertigem Aussehen** (Vuetify, Element Plus, Quasar, Nuxt UI): viele fertige Bausteine, aber ein eigener Stil, den wir überdecken müssten, und große Versionssprünge, die viele Seiten auf einmal betreffen.
- **PrimeVue:** scheidet aus. Version 5 hat keine von der OSI anerkannte Lizenz mehr und verlangt einen Lizenzschlüssel ([Lizenztext](https://cdn.jsdelivr.net/npm/primevue@5.0.6/LICENSE.md)).
- **Alles selbst bauen:** völlig unabhängig, aber schwierige Bausteine für Tastatur, Screenreader und Touch bedeuten viel Arbeit und dauerhafte Pflege.
- **Headless UI:** ebenfalls ohne eigenes Aussehen, die Fassung für Vue hatte aber seit September 2024 keine neue Version.
- **vue-router 4:** weniger zusätzliche Pakete beim Bauen, aber die ältere Reihe. Laut [Anleitung zum Umstieg](https://router.vuejs.org/guide/migration/v4-to-v5.html) ändert Version 5 für uns nichts.

## Konsequenzen

- Vereinsfarben lassen sich später über die Variablen setzen, ohne die Seiten zu ändern.
- Barrierefreiheit müssen wir selbst sicherstellen: Beim Seitenwechsel wandert der Fokus auf die Seite, und jede Seite hat einen eigenen Titel.
- Ein Wechsel von Reka UI oder ein großer Versionssprung betrifft nur unsere Bausteine, nicht die Seiten.
- Für lange Tabellen wie die Meldeliste ist eine eigene Entscheidung nötig. Ein Kandidat ist TanStack Table (MIT).
- `vue-router` 5 bringt beim Bauen rund 40 weitere Pakete mit. Ausgeliefert wird davon nur der Router selbst.

Siehe auch: [ADR 0021](0021-helles-und-dunkles-design.md), [oberflaeche.md](../oberflaeche.md)
