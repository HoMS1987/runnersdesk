# 0033. Lizenz: AGPL-3.0 mit App-Store-Erlaubnis für Code, CC BY-SA 4.0 für Texte

Datum: 2026-12-21

## Status

Accepted

## Kontext

[ADR 0012](0012-lizenzen-und-code-signatur.md) hat die Projektlizenz offen gelassen, Favorit war AGPL-3.0. Der
Eigentümer hat am 2026-12-21 festgelegt, was die Lizenz leisten soll:

- RunnersDesk ist ein Hobbyprojekt. Spenden sollen möglich bleiben.
- Niemand soll den Code kopieren und eine geschlossene Bezahlversion daraus machen. Mit Run-Desk gibt es bereits
  kommerzielle Angebote für dieselbe Zielgruppe (siehe [Marktanalyse](../marktanalyse.md)).
- Eine iOS-App soll später nicht verbaut sein.

Die GPL-Lizenzen verbieten, Empfängern zusätzliche Einschränkungen aufzuerlegen. Die Bedingungen von App-Stores,
vor allem von Apple, tun das. 2011 wurde VLC deshalb aus dem App Store genommen. Viele Projekte unter AGPL oder GPL
lösen das mit einer zusätzlichen Erlaubnis nach §7 der GPLv3, etwa die Fitness-App wger. Nextcloud gibt für seine
iOS-App eine Zusage ab, solche Verstöße nicht zu verfolgen.

Für Dokumente und die Texte der Website passt eine Software-Lizenz schlecht, weil sie von Quellcode und Programmen
spricht.

## Entscheidung

Festgelegt durch den Eigentümer **[E]**, 2026-12-21:

- **Code:** GNU Affero General Public License, Version 3 oder neuer (`AGPL-3.0-or-later`), mit einer zusätzlichen
  Erlaubnis nach §7. Sie erlaubt die Verteilung über App-Stores, auch wenn deren Bedingungen der AGPL
  widersprechen, solange der vollständige Quellcode zugleich unter der AGPL über einen Weg ohne diese
  Einschränkungen verfügbar ist. Der Wortlaut steht in `LICENSING.md`. Er ist an der Erlaubnis von wger
  ausgerichtet und nicht anwaltlich geprüft.
- **Texte:** Creative Commons Attribution-ShareAlike 4.0 International (`CC-BY-SA-4.0`) für alle Markdown-Dokumente
  und die Seiten der Website.
- **Name und Logo:** Keine der Lizenzen gibt den Namen „RunnersDesk“, das Logo und die Icons frei. Veränderte
  Fassungen brauchen einen eigenen Namen und ein eigenes Logo.
- **Beiträge:** Sie stehen unter denselben Lizenzen, einschließlich der App-Store-Erlaubnis. Jeder Commit in einem
  Pull Request trägt eine Zustimmung nach dem Developer Certificate of Origin 1.1 (`Signed-off-by`, `git commit -s`).
  Die Rechte bleiben bei den Beitragenden. Eine Beitragsvereinbarung (CLA), die dem Eigentümer weitere Rechte
  einräumt, gibt es nicht.
- **Beiträge mit KI:** erlaubt, wenn sie demselben Standard folgen wie alle Beiträge: Tests zuerst, Ursache und
  5-Why bei Fehlerbehebungen, Entscheidungen der ADRs. Wer beiträgt, verantwortet jede Zeile, gibt die Zustimmung
  nach dem DCO selbst und nennt das Werkzeug. Details in `CONTRIBUTING.md`.
- **Dateien:** `LICENSE` enthält den unveränderten AGPL-Text, damit GitHub die Lizenz erkennt. `LICENSING.md` ordnet
  die Teile des Repositorys den Lizenzen zu und enthält die Erlaubnis. `LICENSES/CC-BY-SA-4.0.txt` enthält den
  Lizenztext für die Dokumente. `CONTRIBUTING.md` regelt die Beiträge.

## Konsequenzen

- Wer RunnersDesk verändert und weitergibt oder als Online-Dienst anbietet, muss den geänderten Quellcode unter der
  AGPL offenlegen. Eine geschlossene Bezahlversion ist damit ausgeschlossen. Verkaufen oder gegen Geld betreiben
  darf man eine offene Fassung weiterhin; das verhindert keine Open-Source-Lizenz.
- Spenden, ein eigenes bezahltes Hosting und eine iOS-App bleiben möglich.
- Die AGPL verlangt, dass Nutzer eines Servers den Quellcode erhalten können (§13). Spätestens mit dem ersten
  öffentlichen Release zeigen Verwaltung und Zeitnahme einen Link auf den Quellcode der laufenden Version.
- Die AGPL ist von der OSI anerkannt; die Voraussetzung für SignPath aus ADR 0012 bleibt erfüllt. Ob SignPath eine
  Lizenz mit zusätzlicher Erlaubnis ohne Rückfrage akzeptiert, ist nicht geprüft. Die Erlaubnis gibt nur Rechte
  hinzu, sie nimmt keine weg.
- Ohne CLA kann der Eigentümer fremde Beiträge nicht unter eine andere Lizenz stellen. Wird das je nötig, braucht es
  die Zustimmung der Beitragenden oder eine CLA für künftige Beiträge.
- Nach §7 darf jeder die zusätzliche Erlaubnis aus seiner eigenen Kopie entfernen. In dieses Repository kommen nur
  Beiträge, die sie behalten; das sagt `CONTRIBUTING.md`.
- Die Zustimmung nach dem DCO prüft eine GitHub-App, sobald das Repository öffentlich ist. Bis dahin gibt es keine
  Fremdbeiträge.
- Abhängigkeiten bleiben unter ihren eigenen Lizenzen. Die Regeln aus ADR 0012 gelten weiter; MIT, Apache, BSD und
  die übrigen erlaubten Lizenzen sind mit der AGPL vereinbar.

Quellen:

- [GNU AGPL 3.0](https://www.gnu.org/licenses/agpl-3.0.html)
- [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/)
- [Developer Certificate of Origin](https://developercertificate.org/)
- [wger: App-Store-Erlaubnis im README](https://github.com/wger-project/flutter) und
  [Diskussion dazu](https://github.com/wger-project/flutter/issues/10)
- [Nextcloud iOS: Zusage zum App Store](https://github.com/nextcloud/ios)

Siehe auch: [ADR 0012](0012-lizenzen-und-code-signatur.md), [Gesamtdesign](../specs/2026-12-18-gesamtdesign-design.md)
