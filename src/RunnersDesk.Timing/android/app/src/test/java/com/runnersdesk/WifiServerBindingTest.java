package com.runnersdesk;

import static org.junit.Assert.assertArrayEquals;
import static org.junit.Assert.assertEquals;
import static org.junit.Assert.assertFalse;
import static org.junit.Assert.assertNull;
import static org.junit.Assert.assertTrue;

import com.runnersdesk.WifiServerBinding.Subnet;
import java.util.ArrayList;
import java.util.Arrays;
import java.util.Collections;
import java.util.List;
import org.junit.Test;

/** Checks when the app is tied to the Wi-Fi; networks are plain strings here, so no Android is needed. */
public class WifiServerBindingTest {

    private static final byte[] LAPTOP = WifiServerBinding.parseIpv4("192.168.137.1");
    private static final List<Subnet> HOTSPOT = subnets("192.168.137.105", 24);
    private static final List<Subnet> HOME = subnets("192.168.2.185", 24);

    /** Every binding that was set, in order; `null` stands for "released". */
    private final List<String> bindings = new ArrayList<>();
    /** Networks the fake system refuses, as Android does for one that is already gone. */
    private final List<String> gone = new ArrayList<>();
    private final WifiServerBinding<String> binding = new WifiServerBinding<>(network -> {
        if (gone.contains(network)) return false;
        bindings.add(network);
        return true;
    });

    private static List<Subnet> subnets(String address, int prefixLength) {
        return Collections.singletonList(new Subnet(WifiServerBinding.parseIpv4(address), prefixLength));
    }

    @Test
    public void bindsToTheWifiThatContainsTheServer() {
        binding.setServer(LAPTOP);
        binding.onSubnets("hotspot", HOTSPOT);
        assertEquals(Collections.singletonList("hotspot"), bindings);
    }

    /** The helper may enter the address long after the phone joined the Wi-Fi. */
    @Test
    public void bindsWhenTheServerIsEnteredAfterTheWifiConnected() {
        binding.onSubnets("hotspot", HOTSPOT);
        assertTrue(bindings.isEmpty());
        binding.setServer(LAPTOP);
        assertEquals(Collections.singletonList("hotspot"), bindings);
    }

    /** A server on the internet or behind a VPN must stay reachable over the phone's normal route. */
    @Test
    public void leavesTheAppAloneWhenTheServerIsNotInTheWifi() {
        binding.onSubnets("home", HOME);
        binding.setServer(LAPTOP);
        binding.setServer(WifiServerBinding.parseIpv4("203.0.113.7"));
        assertTrue(bindings.isEmpty());
    }

    @Test
    public void releasesWhenTheServerMovesOutOfTheWifi() {
        binding.onSubnets("hotspot", HOTSPOT);
        binding.setServer(LAPTOP);
        binding.setServer(null);
        assertEquals(Arrays.asList("hotspot", null), bindings);
    }

    /** Android gives a network a new identity every time the phone reconnects, so the old binding is useless. */
    @Test
    public void releasesOnLossAndBindsToTheNextWifi() {
        binding.setServer(LAPTOP);
        binding.onSubnets("hotspot 1", HOTSPOT);
        binding.onLost("hotspot 1");
        binding.onSubnets("hotspot 2", HOTSPOT);
        assertEquals(Arrays.asList("hotspot 1", null, "hotspot 2"), bindings);
    }

    /** The loss of the previous Wi-Fi can be reported after the new one is already in use. */
    @Test
    public void ignoresTheLateLossOfAnOlderWifi() {
        binding.setServer(LAPTOP);
        binding.onSubnets("hotspot 1", HOTSPOT);
        binding.onSubnets("hotspot 2", HOTSPOT);
        binding.onLost("hotspot 1");
        assertEquals(Arrays.asList("hotspot 1", "hotspot 2"), bindings);
    }

    /** Address updates arrive repeatedly; binding again each time would be pointless. */
    @Test
    public void bindsOnlyOnceForRepeatedReports() {
        binding.setServer(LAPTOP);
        binding.onSubnets("hotspot", HOTSPOT);
        binding.onSubnets("hotspot", HOTSPOT);
        assertEquals(Collections.singletonList("hotspot"), bindings);
    }

    /** Must not stay tied to a dead network, and must try again with the next report. */
    @Test
    public void releasesAndRetriesWhenTheSystemRefusesTheNetwork() {
        binding.setServer(LAPTOP);
        binding.onSubnets("hotspot 1", HOTSPOT);
        gone.add("hotspot 2");
        binding.onSubnets("hotspot 2", HOTSPOT);
        gone.clear();
        binding.onSubnets("hotspot 2", HOTSPOT);
        assertEquals(Arrays.asList("hotspot 1", null, "hotspot 2"), bindings);
    }

    @Test
    public void comparesExactlyThePrefixBits() {
        Subnet subnet = new Subnet(WifiServerBinding.parseIpv4("172.20.10.5"), 28);
        assertTrue(subnet.contains(WifiServerBinding.parseIpv4("172.20.10.1")));
        assertTrue(subnet.contains(WifiServerBinding.parseIpv4("172.20.10.15")));
        assertFalse(subnet.contains(WifiServerBinding.parseIpv4("172.20.10.16")));
        assertFalse(subnet.contains(WifiServerBinding.parseIpv4("172.21.10.1")));
    }

    /** A Wi-Fi also reports IPv6 addresses, and a prefix of 0 would match every server in the world. */
    @Test
    public void neverMatchesIpv6OrAnEmptyPrefix() {
        assertFalse(new Subnet(new byte[16], 64).contains(new byte[4]));
        assertFalse(new Subnet(WifiServerBinding.parseIpv4("192.168.137.105"), 0).contains(LAPTOP));
    }

    @Test
    public void parsesOnlyDottedIpv4() {
        assertArrayEquals(new byte[] {(byte) 192, (byte) 168, (byte) 137, 1}, LAPTOP);
        for (String text : new String[] {null, "", "laptop.local", "192.168.137", "192.168.137.256", "1.2.3.4.5", "::1"}) {
            assertNull(text, WifiServerBinding.parseIpv4(text));
        }
    }
}
