# 0028. Oberflächentests mit Vitest

Datum: 2026-12-21

## Status

Accepted

## Kontext

Die Verwaltung und die Zeitnahme sind Vue-Projekte mit Vite ([ADR 0005](0005-vue-fuer-die-verwaltungsoberflaeche.md)). Auch dort gilt
testgetriebene Entwicklung, und Bugfixes bekommen zuerst einen Regressionstest. [ADR 0027](0027-tests-mit-xunit-und-awesomeassertions.md)
hat die Wahl für die Oberflächen offengelassen. Der Eigentümer entwickelt mit Visual Studio, die Tests sollen dort im
Test-Explorer erscheinen. Alle Abhängigkeiten müssen OSI-lizenziert sein ([ADR 0012](0012-lizenzen-und-code-signatur.md)).

## Entscheidung

- Test-Framework für beide Oberflächen ist **Vitest** (MIT). Es liest die `vite.config.ts` mit, die Tests laufen also mit
  denselben Einstellungen wie die App.
- Komponenten werden mit **Vue Test Utils** (MIT) dargestellt und bedient, in einer Browser-Umgebung aus **jsdom** (MIT).
- Tests liegen als `*.spec.ts` neben dem Code, den sie prüfen. `npm test` führt sie einmal aus, `npm run test:watch`
  bei jeder Änderung. Die CI führt sie nach den .NET-Tests aus.
- Die esproj-Dateien setzen `JavaScriptTestFramework` auf `Vitest`, damit der Test-Explorer von Visual Studio die Tests
  findet.
- Vitest bleibt vorerst auf **Version 4**. Die Anbindung in Visual Studio 2026 braucht `vitest/runners`, das Vitest 5
  nicht mehr enthält. Geprüft am 2026-12-21: Das Skript, mit dem Visual Studio Tests findet, findet mit Vitest 4.1
  alle Tests. Vitest 5.1 führt `vitest/runners` nicht mehr unter seinen Exporten.
- Ende-zu-Ende-Tests in einem echten Browser bekommen eine eigene Entscheidung, sobald die Zeitnahme sie braucht, etwa
  um zu prüfen, dass nach einem Neuladen ohne Netz keine Zeit verloren geht. jsdom kann das nicht ehrlich nachstellen.

## Konsequenzen

- Oberflächentests laufen in rund zwei Sekunden ohne Browser, in Visual Studio, auf der Kommandozeile und in der CI.
- jsdom ist kein echter Browser. Was vom Browser abhängt (IndexedDB, Wake Lock, Service Worker), prüfen erst die
  Ende-zu-Ende-Tests.
- Sobald Visual Studio Vitest 5 unterstützt, lässt sich die Version anheben. Wie lange Vitest 4 noch gepflegt wird, ist
  nicht geprüft.
- Vue Test Utils bringt über `js-beautify` eine ältere Version von `minimatch` mit, für die `npm audit` eine Schwachstelle
  mittlerer Stufe meldet. Sie betrifft nur die Entwicklung, nicht die ausgelieferte App.
