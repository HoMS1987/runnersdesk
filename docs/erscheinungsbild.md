# Erscheinungsbild

Stand: 2026-12-19. Icon und die Farbrichtung Dunkelblau mit Rot hat der Eigentümer ausgewählt **[E]**. Die Farbwerte
für die Oberfläche sind ein Vorschlag **[V]** und werden mit den ersten Ansichten überprüft.

## Icon

Das Zeichen ist ein laufendes R aus zwei Laufbahnen. Sie kommen von links, gehen durch die Kurve und laufen auf zwei
Beinen weiter. Die Kurve erinnert zugleich an das D von „Desk“. Die innere Bahn ist rot, äußere Bahn und Beine haben eine Farbe.

Alle Dateien liegen in [`assets/brand/`](../assets/brand/). Die SVG-Dateien sind die Vorlage, die PNGs und die
`favicon.ico` sind daraus erzeugt.

| Datei | Verwendung |
|---|---|
| `icon-dark.svg`, `icon-dark-512.png` | Haupticon, dunkelblauer Grund |
| `icon-light.svg`, `icon-light-512.png` | Icon mit hellem Grund |
| `mark-on-dark.svg` | Zeichen ohne Grundfläche für dunkle Hintergründe |
| `mark-on-light.svg` | Zeichen ohne Grundfläche für helle Hintergründe, Urkunden und Ausdrucke |
| `mark-mono.svg` | einfarbig, übernimmt eingebettet die Textfarbe |
| `favicon.svg`, `favicon.ico` | Browser-Tab, mit dickeren Linien für sehr kleine Größen |
| `social-preview.png` | Vorschaubild für Links, 1280 × 640 |

Die Android-App nutzt ein adaptives Icon: dunkelblauer Grund (`#14206B`), darauf das Zeichen aus `mark-on-dark.svg`
mit 55 von 108 dp, damit es in jeder Maskenform des Launchers vollständig bleibt. Für Icons im Design des Systems
(Android 13 und neuer) gibt es eine einfarbige Ebene aus `mark-mono.svg`. Der Startbildschirm zeigt das Zeichen auf
Dunkelblau. Die PNGs unter `src/RunnersDesk.Timing/android/app/src/main/res/` sind aus den SVGs erzeugt.

### Ähnliche Marken

Bildsuche in TMview durch den Eigentümer am 2026-12-19. Ähnlichster gemeldeter Treffer: EU-Bildmarke 018679056
(AcceleRail Advisors GmbH, eingetragen, Klassen 35, 39 und 42).

- **Gemeinsam:** ein R aus zwei Linien, die von links kommen, weiß auf dunkelblauer Kachel.
- **Anders:** dort Gleise mit Schwellen und Leiterbahnen, dünne Linien, kein Rot, anderer Unterbau. Bei uns ein
  laufendes R mit roter Innenbahn.
- **Klasse 42 laut Eintrag:** Supply-Chain-Management- und E-Business-Portale, IT-Beratung einschließlich
  Prozessanalyse und Anforderungsmanagement. Nichts zu Sport, Veranstaltungen oder Zeitmessung.
- **Einschätzung, keine Rechtsberatung:** Verwechslung unwahrscheinlich.

Zweiter Treffer: Bildmarke „R“ der ROOQ GmbH, Aachen (Sensoren und App für Boxtraining), UK00917926712, eingetragen,
Klassen 9, 25, 28, 41 und 42, darunter Software, Apps und die Organisation von Sportveranstaltungen. Das Bild fehlte
in TMview. Auf archivierten Seiten der Firma (2021) ist das Logo ein weißes, links offenes R mit rotem Fuß auf
dunkelblauem Grund. Ob genau dieses Bild eingetragen ist, ist nicht bestätigt.

- **Gemeinsam:** links offenes R, Weiß und Rot auf Dunkelblau, Sportsoftware. Der erste Entwurf hatte zusätzlich ein rotes Bein.
- **Anders:** ein kantiger, massiver Buchstabe statt zweier runder Bahnen; das Rot ist dort ein Pfeil unten links,
  bei uns die innere Bahn im Bogen.
- **Einschätzung, keine Rechtsberatung:** gut zu unterscheiden, aber näher als der erste Treffer.
- **Entscheidung [E], 2026-12-19:** Das Rot sitzt in der inneren Bahn statt im Bein, um Ähnlichkeiten von vornherein
  zu vermeiden. Es gehört immer dazu, die einfarbige Fassung nur dort, wo Farbe nicht möglich ist.
- **EU-Marke geprüft am 2026-12-21** (EUIPO-Register, Nummer 017926712): Ja, die UK-Marke ist der Ableger dieser
  EU-Marke. Bildmarke „R“, ROOQ GmbH, Aachen, angemeldet 2018-07-05, eingetragen 2020-01-08, gültig bis 2028-07-05,
  Klassen 9, 25, 28, 41 und 42; dazu eine internationale Registrierung (WIPO 1476802). Eingetragen ist: ein massives,
  kantiges R in Dunkelblau auf **roter** Kachel mit runden Ecken, unten links ein abgesetztes Pfeilstück.
- **Vergleich mit dem eingetragenen Bild:** Die Farben sind dort umgekehrt (dunkles R auf Rot, bei uns helles R auf
  Dunkelblau mit roter Innenbahn). Das R ist dort ein gefüllter, kantiger Block, bei uns zwei runde Bahnen mit
  laufenden Beinen. Gemeinsam bleiben der Buchstabe R, die Kachel und das Farbpaar Rot und Dunkelblau.
- **Einschätzung, keine Rechtsberatung:** Der Gesamteindruck unterscheidet sich deutlich; eine Verwechslung halte ich
  für unwahrscheinlich. Ein einzelner Buchstabe in üblichen Farben gibt der Marke nur einen engen Schutzbereich.
  Sicherheit gibt nur eine Markenrecherche durch eine Fachperson, falls das Logo selbst als Marke angemeldet werden soll.

## Animation

Auf der [Website](../website/) laufen die beiden Bahnen vom linken Fensterrand ein und werden zum R. Dem Eigentümer
gefällt das **[E]**, 2026-12-19. Umgesetzt ist es nur mit SVG und CSS, siehe `website/index.html` und
`website/style.css`.

Ideen für die Software **[V]**:

- beim Start der Anwendung
- auf der Live-Anzeige, wenn jemand ins Ziel kommt

Dabei gilt:

- Die Animation ist kurz (auf der Website rund 1,6 Sekunden) und läuft einmal, nicht in Schleife.
- Sie hält niemanden auf: Bedienung und Zeitnahme warten nie darauf. In der Zeitnahme-App selbst gibt es sie nicht.
- Wer auf dem Gerät Animationen reduziert hat (`prefers-reduced-motion`), sieht sofort das fertige Zeichen.

## Farben

| Rolle | Helles Design | Dunkles Design |
|---|---|---|
| Hintergrund | `#FFFFFF` | `#101218` |
| Fläche | `#EEF0F6` | `#1A1E2B` |
| Text | `#12151C` | `#F3F4F6` |
| Hauptfarbe für Schaltflächen und Links | `#14206B` | `#A9B8FF` |
| Akzent für Grafik | `#E8442A` | `#FF5A3C` |
| Akzent für Text | `#C2351D` | `#FF5A3C` |

- Alle Textfarben erreichen auf Hintergrund und Fläche mindestens 4,5:1 (WCAG AA).
- Auf Schaltflächen steht im hellen Design weißer, im dunklen Design dunkler Text.
- Rot ist Markenfarbe. Fehler brauchen deshalb immer zusätzlich Symbol und Text, nie nur die Farbe.
- Diese Farben sind die Voreinstellung. Vereine können eigene Farben einstellen. Für helles und dunkles Design gilt
  [ADR 0021](adrs/0021-helles-und-dunkles-design.md).

## Schrift

Der Schriftzug im Vorschaubild und die Website nutzen Archivo (SIL Open Font License). Die Schrift der Oberfläche ist noch offen.
