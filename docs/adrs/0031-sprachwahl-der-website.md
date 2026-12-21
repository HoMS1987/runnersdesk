# 0031. Sprachwahl der Website

Datum: 2026-12-21

## Status

Accepted

## Kontext

Die Platzhalterseite unter `runnersdesk.com` zeigte Deutsch und Englisch untereinander. Sie soll vor allem weitere
Vereine erreichen, die an den Anforderungen mitreden, und über Suchmaschinen gefunden werden. Der Eigentümer möchte
zwischen Deutsch und Englisch umschalten können, vorausgewählt nach der Sprache des Browsers **[E]**, 2026-12-21.

Zwei Grenzen kommen aus ADR 0022 und dem Server im Cluster:

- Die Seite war ohne Skripte geplant, und die Sicherheitsregel des Servers (Content-Security-Policy) verbot sie.
- Die Dateien kommen als flache Liste in eine ConfigMap. Unterordner wie `/en/` gehen nicht ohne weitere Änderung.

Geprüft wurden eine Umschaltung nur mit Links, eine Weiche im Webserver nach der Sprache, die der Browser sendet, und
ein kleines eigenes Skript.

## Entscheidung

- Deutsch steht unter `/`, Englisch unter `/en.html`. Beide Seiten verweisen mit `hreflang` aufeinander, Deutsch ist
  die Vorgabe (`x-default`). Oben rechts führt ein Link zur anderen Sprache.
- Ein eigenes Skript `lang.js` ohne fremde Bibliotheken leitet beim ersten Besuch der deutschen Seite auf Englisch
  um, wenn die erste Sprache des Browsers nicht Deutsch ist. Wer über den Link umschaltet, behält diese Wahl. Dazu
  speichert der Browser nur die Sprache (`localStorage`), es gibt kein Cookie.
- Suchmaschinen werden nicht umgeleitet. Sie melden meist Englisch und würden die deutsche Seite sonst nie sehen.
- Die Sicherheitsregel des Servers erlaubt dafür Skripte, aber nur von der eigenen Adresse (`script-src 'self'`).
  Fremde und eingebettete Skripte bleiben verboten.
- Ohne JavaScript funktioniert die Seite weiter, nur ohne Vorauswahl.

Damit gilt der Satz „ohne Skripte“ aus ADR 0022 nicht mehr. Cookies und fremde Server bleiben ausgeschlossen.

## Konsequenzen

- Englischsprachige Besucher landen ohne Umweg auf ihrer Sprache, Suchmaschinen finden beide Fassungen.
- Die Weiche im Webserver wurde verworfen: Suchmaschinen fragen ohne Sprachangabe und hätten nur eine Fassung gesehen.
  Außerdem läge die Logik dann im öffentlichen Cluster-Repository statt hier.
- Die Adresse `/en.html` ist weniger schön als `/en/`, braucht aber keine Änderung an der ConfigMap.
- Jede weitere Sprache braucht eine eigene Datei und einen Eintrag in `hreflang`, im Skript und in
  `website/kustomization.yaml`.
- Die Änderung der Sicherheitsregel liegt im Cluster-Repository und muss vor oder mit dieser Seite live gehen, sonst
  blockiert der Browser `lang.js`. Die Seite bleibt dann trotzdem benutzbar.
