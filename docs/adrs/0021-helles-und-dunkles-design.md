# 0021. Helles und dunkles Design

Datum: 2026-12-19

## Status

Accepted

## Kontext

Die Oberfläche wird auf sehr verschiedenen Geräten und bei wechselndem Licht genutzt: am Schreibtisch, am Ziel in
praller Sonne, beim Abendlauf. Laptops und Handys haben meist schon ein helles oder dunkles Design eingestellt.

## Entscheidung

- Alle Oberflächen gibt es hell und dunkel: Verwaltung, Zeitnahme-App und Live-Anzeige.
- Zur Wahl stehen drei Einstellungen: **Wie das Gerät** (Standard), **Hell**, **Dunkel**.
- „Wie das Gerät“ richtet sich nach dem Gerät, auf dem die Oberfläche angezeigt wird, nicht nach dem Rechner, auf
  dem die Software läuft. Ändert sich die Einstellung dort, zieht die Oberfläche ohne Neuladen nach. Technisch ist
  das die Browser-Abfrage `prefers-color-scheme`.
- Die Wahl wird pro Gerät und Browser gespeichert, nicht pro Verein oder Benutzerkonto.
- Ausdrucke und PDFs sind immer hell.

Ergänzt am 24.12.2026 **[E]**: In der Verwaltung wechselt ein einzelner Knopf mit Sonne oder Mond zwischen hell und dunkel. Wer damit zum Design des Geräts zurückkehrt, folgt wieder dem Gerät. Die drei Einstellungen bleiben für die Seite „Für mich“ vorgesehen.

## Konsequenzen

- Farben werden nur über Design-Variablen verwendet, nie fest im Code. Das passt zu den Vereinsfarben.
- Vereinsfarben und Logos müssen auf beiden Hintergründen funktionieren. Die Kontrastprüfung (WCAG AA) gilt
  deshalb für beide Designs, bei Bedarf wird die Akzentfarbe je Design angepasst.
- Die UI-Bibliothek muss beide Designs unterstützen. Das kommt als Kriterium zu
  [ADR 0005](0005-vue-fuer-die-verwaltungsoberflaeche.md) hinzu.
- Jede Ansicht ist in beiden Designs zu prüfen, das erhöht den Testaufwand etwas.
- In praller Sonne ist das helle Design meist besser lesbar. Die Zeitnahme-App braucht die Umschaltung deshalb gut
  erreichbar. Das prüfen wir im Feldtest.

Siehe auch: [Gesamtdesign](../specs/2026-12-18-gesamtdesign-design.md)
