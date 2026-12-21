# Android-Prototyp der Zeitnahme

Datum: 2026-12-21. Kurze Spec, vom Eigentümer im Gespräch freigegeben **[E]**.

## Ziel

Die Zeitnahme aus dem Durchstich ([Spec](2026-12-21-zeitnahme-durchstich-design.md)) läuft zusätzlich als Android-App.
Der Handtest hat gezeigt: Im Browser ohne sichere Verbindung gibt es keinen Offline-Start und keinen dauerhaften
Speicher. Die App soll beides liefern, ohne Zertifikat und ohne Browser-Flag. Es ist der Prototyp aus
[ADR 0018](../adrs/0018-android-paket-als-zusatz.md), vorgezogen vor die ersten Vereinstests.

## Nicht-Ziele

- Kein fertiges APK zum Verteilen: keine dauerhafte Signatur, keine Auslieferung über den Laptop, keine Beitrittsseite.
- Kein Wake Lock, keine Kamera, kein QR-Code, kein eigenes App-Icon.
- Keine iOS-App.
- Die Web-App im Browser verhält sich genau wie vorher.

## Entscheidungen

- **Capacitor 9** (MIT) verpackt dieselbe Vue-App in eine Android-App, wie in ADR 0018 festgelegt. Der Ordner
  `src/RunnersDesk.Timing/android/` ist das erzeugte Android-Projekt und liegt im Repository.
- **Eigener Build-Modus:** `npm run build:app` baut die App mit relativen Pfaden nach `dist-app/` und ohne Service
  Worker. Der normale Build für den Server bleibt unverändert.
- **Laptop-Adresse:** In der App liegt die Oberfläche auf dem Handy, deshalb fragt sie beim ersten Start nach der
  Adresse des Laptops (z. B. `192.168.1.20:5080`). Sie wird gespeichert und lässt sich über „Laptop ändern“ neu
  setzen. Im Browser bleibt alles relativ zur Seite.
- **Unverschlüsseltes HTTP im WLAN:** Die App läuft unter `http://localhost` und darf unverschlüsselt ins lokale Netz
  (`usesCleartextTraffic`).
- **CORS:** Der Server erlaubt der App (Ursprung `http://localhost`) nur die beiden Zeitnahme-Aufrufe
  `POST /api/clock` und `POST /api/timing/events`. Andere Ursprünge bekommen keine Freigabe.
- **Anzeige:** In der App steht „Offline-Start bereit“, weil die Oberfläche immer auf dem Handy liegt.
- **CI:** Ein eigener Job baut ein APK mit Testsignatur und legt es als Artefakt in GitHub Actions ab. Lokal ist keine
  Android-Installation nötig.

## Aufgaben

1. Server: CORS-Regel mit Tests (Preflight und Antwort für `http://localhost`, keine Freigabe für fremde Ursprünge).
2. Zeitnahme: Modul für die Laptop-Adresse (prüfen, vereinheitlichen, speichern) mit Tests; Uhrabgleich und Versand
   nehmen eine Basisadresse an.
3. Zeitnahme: Eingabe der Laptop-Adresse in der App, „Laptop ändern“, kein Service Worker in der App; mit Tests.
4. Capacitor einbinden, Build-Modus `app`, Android-Projekt erzeugen, HTTP im WLAN erlauben.
5. CI-Job für das APK, README-Abschnitt für den Handtest.

## Handtest

Auf einem Android-Handy im selben WLAN wie der Laptop:

1. APK aus GitHub Actions laden und installieren (Installation aus unbekannter Quelle erlauben, oder `adb install`).
2. Laptop-Adresse eingeben, ein paar Zeiten tippen: Sie kommen am Laptop an.
3. WLAN aus, App schließen und wieder öffnen: Sie startet, zeigt die Zeiten, neue Taps werden gespeichert.
4. WLAN an: Alle Zeiten kommen an.
5. Anzeige „Speicher dauerhaft“ prüfen.

## Offen für später

- Wake Lock, Kamera, QR-Code statt Eingabe, App-Icon, Auslieferung über den Laptop, dauerhafte Signatur (ADR 0018).
- Ob die Gradle-Abhängigkeiten des Android-Projekts (AndroidX, Apache-2.0) eine eigene Lizenzprüfung brauchen; die CI
  prüft bisher nur npm- und NuGet-Pakete.
