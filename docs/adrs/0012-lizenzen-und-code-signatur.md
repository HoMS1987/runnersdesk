# 0012. OSI-Lizenzen und Code-Signatur über SignPath

Datum: 2026-12-18

## Status

Accepted, ergänzt durch ADR 0033 (Projektlizenz)

## Kontext

Code-Signatur ist nötig, damit Windows das Programm nicht blockiert. Kostenpflichtige Wege sind
teuer oder für Einzelpersonen in der EU nicht verfügbar. Die SignPath Foundation signiert
kostenlos, verlangt aber OSI-Lizenz, öffentliches Repository und keine proprietären
Abhängigkeiten. Eine kleine Aufwandsentschädigung (z. B. bezahltes Hosting) soll möglich bleiben.

## Entscheidung

- Alle Abhängigkeiten müssen OSI-lizenziert sein und kommerzielle Nutzung erlauben; CI prüft das.
- Ausnahme seit 2026-12-21 **[E]**: Pakete, die nur beim Bauen gebraucht und nicht ausgeliefert werden, dürfen
  auch unter CC-BY-4.0 stehen. Anlass ist `caniuse-lite`, eine Datentabelle zur Browser-Unterstützung, die über
  `vite-plugin-pwa` beim Bau des Service Workers mitkommt. Die CI prüft ausgelieferte Pakete weiter streng nach OSI.
- Zwei Ausnahmen seit 2026-12-25 **[E]**, beide für Windows. SignPath signiert in der Praxis Projekte mit denselben Teilen ([Entwurf zum Installer](../specs/2026-12-25-start-tray-installer-design.md)), eine Zusage für unser Projekt ist das nicht:
  - Inno Setup, von dem ein kleiner Teil in jedem Installer steckt. Seine Lizenz ist frei, aber nicht von der OSI anerkannt.
  - `coreclr.dll` und `Microsoft.DiaSymReader.Native.*.dll` aus der .NET-Laufzeit unter der .NET Library License. Ohne sie läuft das Programm nicht ohne installiertes .NET.
- Windows-Pakete werden über SignPath signiert.
- Die Projektlizenz wird kurz vor der Veröffentlichung gewählt; Favorit ist AGPL-3.0. Gewählt am 2026-12-21, siehe
  [ADR 0033](0033-lizenz-agpl-und-cc-by-sa.md).
- Bis zum ersten Release bleibt das Repository privat. Der Eigentümer hat es am 30.12.2026 früher veröffentlicht **[E]**. Bis zur Lizenzwahl keine Fremdbeiträge
  ohne Zustimmungserklärung.

## Konsequenzen

- Kostenlose Signatur, aber Veröffentlichung des Quellcodes nötig.
- Einschränkung bei der Wahl von Bibliotheken.
- Ausgelieferte und nur zum Bauen genutzte npm-Pakete werden getrennt geprüft; ein Paket mit CC-BY-4.0 darf nicht in
  `dependencies` landen.
- Die Lizenzentscheidung bleibt offen, bis mehr Klarheit über das Geschäftsmodell besteht (entschieden in ADR 0033).

Siehe auch: [Gesamtdesign](../specs/2026-12-18-gesamtdesign-design.md)
