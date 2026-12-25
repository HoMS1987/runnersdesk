package com.runnersdesk;

import com.getcapacitor.JSObject;
import com.getcapacitor.Plugin;
import com.getcapacitor.PluginCall;
import com.getcapacitor.PluginMethod;
import com.getcapacitor.annotation.CapacitorPlugin;
import java.io.File;
import java.io.FileOutputStream;
import java.io.IOException;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;

/**
 * Backup file of the timing events, outside the WebView's IndexedDB (docs/specs/2026-12-21-sicherungsdatei-app-design.md).
 * The page appends one JSON line per event; after the WebView storage was lost it reads the file back.
 *
 * The file lies in the app's private files directory, so "Speicher löschen" and uninstalling remove it as well. Android
 * copies it neither to the cloud nor to another phone (AndroidManifest.xml).
 */
@CapacitorPlugin(name = "EventBackup")
public class EventBackupPlugin extends Plugin {

    /** Name of the backup file in the app's private files directory. */
    private static final String FILE_NAME = "runnersdesk-events.jsonl";

    /** Serialises appends and reads, so two lines never interleave and a read never sees half a line. */
    private final Object lock = new Object();

    private File file() {
        return new File(getContext().getFilesDir(), FILE_NAME);
    }

    /**
     * Appends the given line and syncs the file to storage before resolving.
     * The page counts a time as saved only after this resolves, so it must survive a crash or power loss right after.
     */
    @PluginMethod
    public void append(PluginCall call) {
        String line = call.getString("line");
        if (line == null || line.isEmpty()) {
            call.reject("line is missing");
            return;
        }
        synchronized (lock) {
            try (FileOutputStream out = new FileOutputStream(file(), true)) {
                out.write(line.getBytes(StandardCharsets.UTF_8));
                out.flush();
                // fsync: without it the line may still sit in the page cache when the phone loses power.
                out.getFD().sync();
            } catch (IOException e) {
                call.reject("Could not write the backup file", e);
                return;
            }
        }
        call.resolve();
    }

    /** Returns the whole file as text; an empty text when nothing was written yet. */
    @PluginMethod
    public void read(PluginCall call) {
        String text;
        synchronized (lock) {
            File f = file();
            try {
                text = f.exists() ? new String(Files.readAllBytes(f.toPath()), StandardCharsets.UTF_8) : "";
            } catch (IOException e) {
                call.reject("Could not read the backup file", e);
                return;
            }
        }
        JSObject result = new JSObject();
        result.put("text", text);
        call.resolve(result);
    }
}
