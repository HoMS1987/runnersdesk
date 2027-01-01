# Handtests: Anmeldung und Benutzer

Wie ein Ergebnis eingetragen wird, steht in der [Übersicht](README.md). **R** heißt: neu prüfen, bevor ein Verein eine neue Version bekommt.

| Nr. | Was tun | Was passieren muss | Zuletzt geprüft |
|---|---|---|---|
| B-01 **R** | Leerer Datenordner: Verein einrichten, Blatt mit dem Notfallschlüssel drucken | Der Ausdruck ist vollständig und lesbar, der Schlüssel lässt sich davon abtippen | bestanden 29.12.2026, Windows-PC, 0.1.0-alpha07 (Teststand), mit echtem Drucker |
| B-02 | Von einem zweiten Computer im WLAN anmelden | Hinweis auf die unverschlüsselte Verbindung, danach geht die Anmeldung | bestanden 29.12.2026, Windows-PC mit Edge an einem Surface Pro 7, 0.1.0-alpha07 (Teststand) |
| B-03 | Netzwerkkabel oder WLAN des zweiten Computers trennen und wieder verbinden | Die Seite sagt, dass der Server nicht erreichbar ist, und erholt sich ohne Neuladen | bestanden 29.12.2026, Windows-PC mit Edge an einem Surface Pro 7, 0.1.0-alpha07 (Teststand) |
| B-04 **R** | Jemanden einladen, den QR-Code mit einem echten Handy scannen, Passwort wählen | Anmeldung mit dem neuen Passwort geht, der Code gilt kein zweites Mal | bestanden 29.12.2026, Surface Pro 7, 0.1.0-alpha07 (Teststand), Edge auf Android |
| B-05 | Passwort ändern, während ein Passwortmanager im Browser aktiv ist | Der Manager bietet an, das neue Passwort zum richtigen Benutzernamen zu speichern | bestanden 29.12.2026, Surface Pro 7, 0.1.0-alpha07 (Teststand), KeePassXC im Browser. Der eingebaute Passwortmanager von Edge ist nicht geprüft |
| B-06 | „Sperren“, danach am Handy eine Zeit tippen | Namen sind ausgeblendet, die Zeit kommt an | bestanden 29.12.2026, Surface Pro 7, 0.1.0-alpha07 (Teststand), Edge auf Android |
| B-07 | Passwort vergessen: mit dem Notfallschlüssel vom Ausdruck ein neues setzen | Anmeldung geht, danach wird ein neuer Schlüssel angeboten | bestanden 29.12.2026, Windows-PC, 0.1.0-alpha07 (Teststand) |
