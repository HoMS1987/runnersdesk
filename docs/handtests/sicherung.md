# Handtests: Sicherung

Wie ein Ergebnis eingetragen wird, steht in der [Übersicht](README.md). **R** heißt: neu prüfen, bevor ein Verein eine neue Version bekommt.

Nur mit Testdaten. S-05 schaltet den Laptop hart aus. Dafür einen Laptop nehmen, auf dem sonst nichts offen ist.

| Nr. | Was tun | Was passieren muss | Zuletzt geprüft |
|---|---|---|---|
| S-01 **R** | USB-Stick anstecken, „Auf Stick kopieren“ | Kopie liegt auf dem Stick, die Kopfzeile und die Übersicht erinnern nicht mehr | bestanden 29.12.2026, Surface Pro 7, 0.1.0-alpha07 (Teststand), Stick mit NTFS |
| S-02 | Stick während des Kopierens abziehen | Verständliche Meldung, die halbe Datei gilt nicht als Kopie, die Erinnerung bleibt | offen. Mit einer kleinen Datenbank (70 KB) nicht prüfbar, das Kopieren ist zu schnell |
| S-03 | Zwei Sticks anstecken | Es gibt eine Auswahl, die Kopie liegt auf dem gewählten | bestanden 29.12.2026, Surface Pro 7, 0.1.0-alpha07 (Teststand), Sticks mit NTFS und FAT |
| S-04 **R** | Neuer Rechner: RunnersDesk starten, Stick anstecken, „Aus Datei …“ wählen, mit dem alten Passwort anmelden | Alle Zeiten und Benutzer sind da | bestanden 29.12.2026, vom Surface Pro 7 auf einen Windows-PC, 0.1.0-alpha07 (Teststand), 59 Zeiten und 3 Benutzer |
| S-05 | Laptop während des Wiederherstellens hart ausschalten, wieder starten | Entweder der alte oder der neue Stand ist vollständig da, das Programm startet | offen |
| S-06 | Sichern, danach drei Zeiten am Handy tippen, die Sicherung wiederherstellen | Das Handy sendet die drei Zeiten noch einmal, keine ist doppelt | bestanden 29.12.2026, Surface Pro 7, 0.1.0-alpha07 (Teststand), Edge auf Android |
| S-07 | Sichern, ein Handy trennen, wiederherstellen | Der Dialog hat vorher darauf hingewiesen, dass das Handy wieder Zugang hat, und so ist es | bestanden 29.12.2026, Surface Pro 7, 0.1.0-alpha07 (Teststand), Edge auf Android |
