# 0027. Tests mit xUnit v3 und AwesomeAssertions

Datum: 2026-12-21

## Status

Accepted

## Kontext

Das Projekt arbeitet testgetrieben, Bugfixes bekommen zuerst einen Regressionstest. Für die .NET-Projekte braucht es ein
Test-Framework, eine Bibliothek für lesbare Prüfungen und einen Weg, den Server samt HTTP und SignalR im Test zu starten.
Alle Abhängigkeiten müssen OSI-lizenziert sein ([ADR 0012](0012-lizenzen-und-code-signatur.md)). FluentAssertions steht
ab Version 8 unter einer kommerziellen Lizenz.

## Entscheidung

- Test-Framework für alle .NET-Tests ist **xUnit v3** (`xunit.v3`, Apache-2.0).
- Prüfungen schreiben die Tests mit **AwesomeAssertions** (Apache-2.0), der freien Fortführung von FluentAssertions. Der
  Eigentümer kennt die Bibliothek aus seiner Arbeit.
- Der Server wird in Tests mit `Microsoft.AspNetCore.Mvc.Testing` (`WebApplicationFactory`) gestartet.
- Tests gegen PostgreSQL laufen mit Testcontainers, wie in [ADR 0003](0003-sqlite-lokal-postgresql-im-server.md)
  vorgesehen.
- Testprojekte liegen unter `tests/`, je Projekt unter `src/` eines, z. B. `RunnersDesk.Server.Tests`.
- Für die Vue-Oberflächen und Ende-zu-Ende-Tests gibt es eine eigene Entscheidung, sobald sie gebraucht werden.

## Konsequenzen

- Tests lesen sich wie Sätze, z. B. `result.Should().Be(…)`, und Fehlermeldungen zeigen erwarteten und tatsächlichen Wert.
- Visual Studio, `dotnet test` und die CI führen dieselben Tests aus.
- AwesomeAssertions ist ein Gemeinschaftsprojekt. Wird es nicht mehr gepflegt, lassen sich die Prüfungen mit
  überschaubarem Aufwand auf `Assert` von xUnit umstellen.
