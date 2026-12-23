package com.runnersdesk;

import android.Manifest;
import android.content.Intent;
import android.net.ConnectivityManager;
import android.net.LinkAddress;
import android.net.LinkProperties;
import android.net.Network;
import android.net.NetworkCapabilities;
import android.net.NetworkRequest;
import android.net.Uri;
import android.os.Build;
import android.provider.Settings;
import androidx.annotation.NonNull;
import com.getcapacitor.JSObject;
import com.getcapacitor.PermissionState;
import com.getcapacitor.Plugin;
import com.getcapacitor.PluginCall;
import com.getcapacitor.PluginMethod;
import com.getcapacitor.annotation.CapacitorPlugin;
import com.getcapacitor.annotation.Permission;
import com.getcapacitor.annotation.PermissionCallback;
import java.util.ArrayList;
import java.util.List;

/**
 * Keeps the app on the Wi-Fi while the server is in it, even if that Wi-Fi has no internet and mobile data is on.
 * The page tells it the server's address; {@link WifiServerBinding} decides.
 *
 * <p>The binding covers this app only, including its WebView; other apps keep using mobile data.
 *
 * <p>It also handles the permission for the local network that Android demands from version 17 on.
 */
@CapacitorPlugin(
    name = "LocalNetwork",
    permissions = @Permission(alias = LocalNetworkPlugin.LOCAL_ACCESS, strings = Manifest.permission.ACCESS_LOCAL_NETWORK)
)
public class LocalNetworkPlugin extends Plugin {

    static final String LOCAL_ACCESS = "localAccess";
    /** Android 17, the first version with the permission. Older ones do not know it and would report it as refused. */
    private static final int FIRST_SDK_WITH_PERMISSION = 37;

    private ConnectivityManager connectivity;
    private WifiServerBinding<Network> binding;
    /** Set once the Wi-Fi is being watched, which starts with the first server address. */
    private ConnectivityManager.NetworkCallback wifiCallback;

    @Override
    public void load() {
        connectivity = getContext().getSystemService(ConnectivityManager.class);
        binding = new WifiServerBinding<>(connectivity::bindProcessToNetwork);
    }

    /** Takes the server's IPv4 address as {@code ip}; without it the app uses the phone's normal route. */
    @PluginMethod
    public void setServer(PluginCall call) {
        byte[] server = WifiServerBinding.parseIpv4(call.getString("ip"));
        try {
            if (server != null) watchWifi();
        } catch (RuntimeException e) {
            // The app still works as it would without this plugin.
            call.reject("Could not watch the Wi-Fi", e);
            return;
        }
        binding.setServer(server);
        call.resolve();
    }

    /**
     * Asks for a Wi-Fi and follows it. A request rather than a mere listener, so that Android keeps a Wi-Fi without
     * internet connected while the app needs it.
     */
    private synchronized void watchWifi() {
        if (wifiCallback != null) return;
        NetworkRequest wifi = new NetworkRequest.Builder()
            .addTransportType(NetworkCapabilities.TRANSPORT_WIFI)
            // The laptop's Wi-Fi often has no internet, so it must not be asked for.
            .removeCapability(NetworkCapabilities.NET_CAPABILITY_INTERNET)
            .build();
        ConnectivityManager.NetworkCallback callback = new ConnectivityManager.NetworkCallback() {
            // Always follows onAvailable from Android 8 on, the oldest version the app supports.
            @Override
            public void onLinkPropertiesChanged(@NonNull Network network, @NonNull LinkProperties properties) {
                List<WifiServerBinding.Subnet> subnets = new ArrayList<>();
                for (LinkAddress address : properties.getLinkAddresses()) {
                    subnets.add(new WifiServerBinding.Subnet(address.getAddress().getAddress(), address.getPrefixLength()));
                }
                binding.onSubnets(network, subnets);
            }

            @Override
            public void onLost(@NonNull Network network) {
                binding.onLost(network);
            }
        };
        connectivity.requestNetwork(wifi, callback);
        wifiCallback = callback;
    }

    /** Answers whether the app may reach the local network, without asking the helper. */
    @PluginMethod
    public void localAccess(PluginCall call) {
        JSObject result = new JSObject();
        result.put("state", accessState().toString());
        call.resolve(result);
    }

    /** Shows Android's question unless the permission is there already; answers with the state afterwards. */
    @PluginMethod
    public void requestLocalAccess(PluginCall call) {
        if (accessState() == PermissionState.GRANTED) {
            localAccess(call);
        } else {
            requestPermissionForAlias(LOCAL_ACCESS, call, "localAccessAnswered");
        }
    }

    @PermissionCallback
    private void localAccessAnswered(PluginCall call) {
        localAccess(call);
    }

    private PermissionState accessState() {
        return Build.VERSION.SDK_INT < FIRST_SDK_WITH_PERMISSION
            ? PermissionState.GRANTED
            : getPermissionState(LOCAL_ACCESS);
    }

    /** Opens the page of this app in the settings, the only way once Android no longer asks. */
    @PluginMethod
    public void openAppSettings(PluginCall call) {
        Uri app = Uri.fromParts("package", getContext().getPackageName(), null);
        getActivity().startActivity(new Intent(Settings.ACTION_APPLICATION_DETAILS_SETTINGS, app));
        call.resolve();
    }

    /** The binding belongs to the process, which can outlive the activity, so it is released here. */
    @Override
    protected synchronized void handleOnDestroy() {
        if (wifiCallback != null) {
            connectivity.unregisterNetworkCallback(wifiCallback);
            wifiCallback = null;
        }
        binding.setServer(null);
    }
}
