package com.runnersdesk;

import java.util.Collections;
import java.util.List;
import java.util.Objects;

/**
 * Decides when the app's connections are tied to the Wi-Fi.
 *
 * <p>Without internet in the Wi-Fi, Android moves apps to mobile data after a while, and the laptop is then out of
 * reach although the phone is still in its Wi-Fi (measured 2026-12-22, docs/https-im-lokalen-netz.md). The app is
 * therefore tied to the Wi-Fi, but only while the server lies in the Wi-Fi's own subnet: a server on the internet or
 * behind a VPN keeps the phone's normal route.
 *
 * <p>Free of Android classes, so that plain unit tests cover it; {@link LocalNetworkPlugin} connects it to the system.
 *
 * @param <N> The system's handle of a network.
 */
final class WifiServerBinding<N> {

    /** Ties all new connections of the app to a network. */
    interface Binder<N> {
        /**
         * @param network Network to use, or {@code null} for the phone's normal route.
         * @return False if the network no longer exists.
         */
        boolean bind(N network);
    }

    /** One address of the phone in the Wi-Fi together with the length of its network part. */
    static final class Subnet {
        private final byte[] address;
        private final int prefixLength;

        /**
         * @param address The phone's address, 4 bytes for IPv4 or 16 for IPv6.
         * @param prefixLength Number of leading bits that all devices of the network share, such as 24.
         */
        Subnet(byte[] address, int prefixLength) {
            this.address = address;
            this.prefixLength = prefixLength;
        }

        /** True if {@code other} is in this subnet; an address of the other IP version never is. */
        boolean contains(byte[] other) {
            // A prefix of 0 would cover every address and says nothing about the local network.
            if (other.length != address.length || prefixLength <= 0) return false;
            for (int bit = 0; bit < prefixLength; bit++) {
                int mask = 0x80 >> (bit % 8);
                if ((address[bit / 8] & mask) != (other[bit / 8] & mask)) return false;
            }
            return true;
        }
    }

    private final Binder<N> binder;
    /** IPv4 address of the server; null while there is none or it has a name instead. */
    private byte[] server;
    /** The Wi-Fi the phone is in; null without one. */
    private N wifi;
    private List<Subnet> subnets = Collections.emptyList();
    /** The network the app is tied to; null while it uses the normal route. */
    private N bound;

    WifiServerBinding(Binder<N> binder) {
        this.binder = binder;
    }

    /** Sets the server's IPv4 address; {@code null} if there is none. */
    synchronized void setServer(byte[] address) {
        server = address;
        update();
    }

    /** The phone is in this Wi-Fi with these addresses; called again whenever they change. */
    synchronized void onSubnets(N network, List<Subnet> addresses) {
        wifi = network;
        subnets = addresses;
        update();
    }

    /** The phone left this Wi-Fi. A late report about an earlier Wi-Fi changes nothing. */
    synchronized void onLost(N network) {
        if (!network.equals(wifi)) return;
        wifi = null;
        subnets = Collections.emptyList();
        update();
    }

    /** Ties or releases the app if the situation calls for something other than what is set now. */
    private void update() {
        N wanted = wifi != null && serverIsInWifi() ? wifi : null;
        if (Objects.equals(wanted, bound)) return;
        if (binder.bind(wanted)) {
            bound = wanted;
        } else {
            // The new network is already gone. Release, or the app would stay tied to the one before it.
            binder.bind(null);
            bound = null;
        }
    }

    private boolean serverIsInWifi() {
        if (server == null) return false;
        for (Subnet subnet : subnets) {
            if (subnet.contains(server)) return true;
        }
        return false;
    }

    /** Reads an address such as {@code 192.168.1.20}; {@code null} for anything else. Never asks DNS. */
    static byte[] parseIpv4(String text) {
        if (text == null || !text.matches("\\d{1,3}(\\.\\d{1,3}){3}")) return null;
        String[] parts = text.split("\\.");
        byte[] address = new byte[4];
        for (int i = 0; i < 4; i++) {
            int value = Integer.parseInt(parts[i]);
            if (value > 255) return null;
            address[i] = (byte) value;
        }
        return address;
    }
}
