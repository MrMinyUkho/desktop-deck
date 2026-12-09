package local.desktopdeck.probe;

import android.content.BroadcastReceiver;
import android.content.Context;
import android.content.Intent;

/** Starts the deck terminal after the tablet boots so Windows can connect over Wi-Fi. */
public final class BootReceiver extends BroadcastReceiver {
    @Override
    public void onReceive(Context context, Intent intent) {
        if (!Intent.ACTION_BOOT_COMPLETED.equals(intent.getAction())) return;
        Intent launch = new Intent(context, DeckActivity.class);
        launch.addFlags(Intent.FLAG_ACTIVITY_NEW_TASK);
        context.startActivity(launch);
    }
}
