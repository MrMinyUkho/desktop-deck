package local.desktopdeck.probe;

import android.graphics.Color;
import android.view.View;
import android.widget.TextView;

import java.net.Inet4Address;
import java.net.InetAddress;
import java.net.NetworkInterface;
import java.util.Collections;

/** Header connection/battery label and the waiting-for-Windows address overlay. */
final class StatusPanel {
    private final TextView connectionLabel;
    private final TextView addressView;

    StatusPanel(TextView connectionLabel, TextView addressView) {
        this.connectionLabel = connectionLabel;
        this.addressView = addressView;
    }

    volatile String address;

    static String localAddress() {
        try {
            for (NetworkInterface n : Collections.list(NetworkInterface.getNetworkInterfaces())) {
                if (!n.isUp() || n.isLoopback()) continue;
                for (InetAddress a : Collections.list(n.getInetAddresses()))
                    if (a instanceof Inet4Address && a.isSiteLocalAddress())
                        return a.getHostAddress();
            }
        } catch (Exception ignored) {
        }
        return null;
    }

    void update(boolean connected, int battery, boolean charging) {
        address = localAddress();
        addressView.setVisibility(connected ? View.GONE : View.VISIBLE);
        if (!connected)
            addressView.setText(
                    "Нет соединения с компьютером\n" + (address == null ? "USB: проверь кабель и приложение на ПК.\nWi-Fi: нет подключения к сети." : "USB: проверь кабель. Wi-Fi: адрес " + address + ":" + ProtocolConstants.PORT));
        String next =
                (connected ? "Connected" : "Disconnected")
                        + "   ·   "
                        + (battery < 0 ? "—" : battery + "%")
                        + (charging ? " +" : "");
        if (!next.contentEquals(connectionLabel.getText())) {
            connectionLabel.setText(next);
            connectionLabel.setTextColor(
                    connected ? Color.rgb(163, 230, 53) : Color.rgb(239, 68, 68));
        }
    }
}
