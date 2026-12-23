package com.runnersdesk;

import android.os.Bundle;
import android.view.WindowManager;
import androidx.activity.EdgeToEdge;
import com.getcapacitor.BridgeActivity;

/** The timing app: Capacitor shows the bundled timing page in a WebView (ADR 0018). */
public class MainActivity extends BridgeActivity {

    @Override
    protected void onCreate(Bundle savedInstanceState) {
        // The app's own plugins must be registered before the bridge starts in super.onCreate.
        registerPlugin(EventBackupPlugin.class);
        registerPlugin(LocalNetworkPlugin.class);
        super.onCreate(savedInstanceState);
        EdgeToEdge.enable(this);
        // Keeps the screen on while the app is in front: a phone that locks after a few seconds would make the
        // helper unlock it before every tap at the finish (hand test 2026-12-21). It applies only to this window,
        // so the phone locks as usual once the app is left.
        getWindow().addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON);
    }
}
