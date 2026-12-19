# 0005. Vue 3 mit TypeScript für die Verwaltungsoberfläche

Datum: 2026-12-18

## Status

Accepted

## Kontext

Für die Verwaltungsoberfläche kommen Vue, React, Svelte oder Blazor in Frage. Blazor ist für die
Zeitnahme-Handys ungeeignet (WebAssembly zu groß, Blazor Server braucht eine Dauerverbindung).
Das Projekt workoutcalendar nutzt bereits Vue. Es ist mit KI-Unterstützung entstanden, die eigene
Vue-Erfahrung des Eigentümers ist gering (klargestellt am 2026-12-19).

## Entscheidung

Die Verwaltungsoberfläche wird mit Vue 3, TypeScript und Vite gebaut. Die UI-Bibliothek wird in
einem eigenen ADR gewählt (Kriterien: OSI-Lizenz, Barrierefreiheit, Theming für Vereinsfarben).

**Alternative (geprüft am 2026-12-19): SolidJS 2.0.** Klein, schnell, MIT-Lizenz, stabil seit November 2026.
Vorerst nicht gewählt: sehr neu, weniger fertige UI-Bausteine, weniger Anleitungen für 2.0. Die
Server-Funktionen von Solid nützen mit einem .NET-Backend wenig. Für die eigenständige Zeitnahme-App
([ADR 0006](0006-zeitnahme-als-eigene-web-app.md)) bleibt Solid eine Option, falls Vue dort auf älteren
Handys zu langsam ist. Quelle: [Ankündigung](https://www.solidjs.com/blog/solid-2-0-the-long-hold).

## Konsequenzen

- Großes Ökosystem, viele fertige Bausteine, gute i18n-Unterstützung, gute Unterstützung durch
  KI-Werkzeuge. Der workoutcalendar kann als Vorlage dienen.
- Der Code muss für jemanden mit wenig Vue-Erfahrung verständlich bleiben: einfache Komponenten, wenige
  Zusatzbibliotheken, Fachlogik im C#-Backend.
- Zweite Sprache (TypeScript) neben C# im Projekt.
- Vereinsfarben lassen sich über CSS-Variablen zur Laufzeit umsetzen.

Siehe auch: [Gesamtdesign](../specs/2026-12-18-gesamtdesign-design.md)
