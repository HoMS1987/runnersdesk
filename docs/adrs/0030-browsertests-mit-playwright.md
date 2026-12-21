# 0030. Browsertests mit Playwright

Datum: 2026-12-21

## Status

Accepted

## Kontext

Die Zeitnahme muss Ausfälle überstehen: ohne WLAN weiter tippen, ohne Netz neu laden, Server-Neustart. Das hängt an
Browser-Funktionen (IndexedDB, Service Worker, Netz an und aus), die jsdom nicht ehrlich nachstellt
([ADR 0028](0028-oberflaechentests-mit-vitest.md)). Gebraucht werden Tests in einem echten Browser gegen den echten
Server. Der Eigentümer möchte die Tests im Test-Explorer von Visual Studio sehen. Alle Abhängigkeiten müssen
OSI-lizenziert sein ([ADR 0012](0012-lizenzen-und-code-signatur.md)).

## Entscheidung

- Browsertests laufen mit **Playwright für .NET** (`Microsoft.Playwright`, Apache-2.0) im Projekt
  `tests/RunnersDesk.EndToEnd.Tests`, mit xUnit v3 und AwesomeAssertions wie in
  [ADR 0027](0027-tests-mit-xunit-und-awesomeassertions.md).
- Der Test startet den echten Server mit Kestrel auf einem freien Port und eigenem Datenverzeichnis.
- Getestet wird mit Chromium. Weitere Browser kommen dazu, wenn ein Fehler nur dort auftritt.
- Playwright lädt seinen Browser selbst herunter: auf Entwicklerrechnern einmalig nach Absprache, in der CI in einem
  eigenen Schritt.

## Konsequenzen

- Browsertests, Servertests und Oberflächentests erscheinen gemeinsam im Test-Explorer und laufen mit `dotnet test`.
- Netz an und aus, verlorene Antworten, mehrere Geräte und Server-Neustarts lassen sich automatisch prüfen.
- Der Browser-Download kostet Platz und CI-Zeit. Chromium ist nicht Safari: Was nur auf iPhones auftritt, bleibt
  Sache des Handtests.
