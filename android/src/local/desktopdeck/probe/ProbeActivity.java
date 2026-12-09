package local.desktopdeck.probe;

import android.app.Activity;
import android.os.Bundle;
import android.view.View;
import android.view.WindowManager;
import android.widget.Button;
import android.widget.TextView;

import org.json.JSONObject;

import java.io.*;
import java.net.*;
import java.util.UUID;
import java.util.concurrent.*;

/** Phase-one diagnostic only: no remote command execution. */
public final class ProbeActivity extends Activity {
    private static final int LIMIT = 65536;
    private volatile boolean running;
    private volatile ServerSocket server;
    private volatile Socket client;
    private OutputStream output;
    private boolean ready;
    private TextView status;
    private Button send;
    private Thread worker;
    private final ThreadPoolExecutor events =
            new ThreadPoolExecutor(
                    1,
                    1,
                    0L,
                    TimeUnit.MILLISECONDS,
                    new ArrayBlockingQueue<Runnable>(8),
                    new ThreadPoolExecutor.DiscardPolicy());

    @Override
    public void onCreate(Bundle state) {
        super.onCreate(state);
        getWindow().addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON);
        getWindow().getDecorView().setSystemUiVisibility(5894); // API 19 immersive sticky
        setContentView(local.desktopdeck.probe.R.layout.main);
        status = (TextView) findViewById(R.id.status);
        send = (Button) findViewById(R.id.send);
        send.setEnabled(false);
        send.setOnClickListener(
                new View.OnClickListener() {
                    public void onClick(View view) {
                        final Socket target = client;
                        events.execute(
                                new Runnable() {
                                    public void run() {
                                        try {
                                            synchronized (ProbeActivity.this) {
                                                if (ready && client == target)
                                                    write(
                                                            new JSONObject()
                                                                    .put("v", 1)
                                                                    .put("type", "tablet_event")
                                                                    .put(
                                                                            "id",
                                                                            UUID.randomUUID()
                                                                                    .toString()));
                                            }
                                        } catch (Exception ex) {
                                            close(target);
                                        }
                                    }
                                });
                    }
                });
        running = true;
        worker =
                new Thread(
                        new Runnable() {
                            public void run() {
                                serve();
                            }
                        },
                        "deck-usb-server");
        worker.start();
    }

    private void display(final String text, final boolean connected) {
        runOnUiThread(
                new Runnable() {
                    public void run() {
                        if (!running) return;
                        status.setText(text);
                        send.setEnabled(connected);
                    }
                });
    }

    private void serve() {
        try {
            ServerSocket listener = new ServerSocket();
            server = listener;
            listener.setReuseAddress(true);
            listener.bind(new InetSocketAddress(InetAddress.getByName("127.0.0.1"), 8765), 1);
            if (!running) {
                close(listener);
                return;
            }
            while (running) {
                Socket socket = listener.accept();
                client = socket;
                try {
                    socket.setSoTimeout(15000);
                    socket.setTcpNoDelay(true);
                    synchronized (this) {
                        output = socket.getOutputStream();
                        ready = false;
                    }
                    InputStream input = new BufferedInputStream(socket.getInputStream());
                    int count = 0;
                    while (running) {
                        JSONObject message = new JSONObject(readLine(input));
                        if (message.getInt("v") != 1) throw new IOException("Unsupported version");
                        String type = message.getString("type");
                        String id = message.getString("id");
                        if (id.length() > 128) throw new IOException("Invalid ID");
                        synchronized (this) {
                            if (!ready) {
                                if (!"hello".equals(type))
                                    throw new IOException("Handshake required");
                                write(
                                        new JSONObject()
                                                .put("v", 1)
                                                .put("type", "hello_ack")
                                                .put("id", id)
                                                .put("api", android.os.Build.VERSION.SDK_INT)
                                                .put("model", android.os.Build.MODEL));
                                ready = true;
                                display("USB connected / handshake OK", true);
                            } else if ("ping".equals(type)) {
                                write(
                                        new JSONObject()
                                                .put("v", 1)
                                                .put("type", "pong")
                                                .put("id", id)
                                                .put("payload", message.optString("payload", "")));
                                count++;
                                if (count % 100 == 0)
                                    display("USB connected / " + count + " round trips", true);
                            } else if (!"event_ack".equals(type))
                                throw new IOException("Unknown message");
                        }
                    }
                } catch (Exception error) {
                    display(
                            "Disconnected: "
                                    + error.getClass().getSimpleName()
                                    + ". Waiting for Windows…",
                            false);
                } finally {
                    synchronized (this) {
                        ready = false;
                        output = null;
                        client = null;
                    }
                    events.getQueue().clear();
                    close(socket);
                }
            }
        } catch (Exception error) {
            if (running) display("Server error: " + error.getMessage(), false);
        } finally {
            close(server);
        }
    }

    private static String readLine(InputStream input) throws IOException {
        ByteArrayOutputStream buffer = new ByteArrayOutputStream();
        int value;
        while ((value = input.read()) != -1) {
            if (value == 10) return new String(buffer.toByteArray(), "UTF-8");
            if (buffer.size() >= LIMIT) throw new IOException("Frame too large");
            buffer.write(value);
        }
        throw new EOFException("Peer closed");
    }

    private synchronized void write(JSONObject message) throws IOException {
        if (output == null) throw new EOFException();
        byte[] bytes = message.toString().getBytes("UTF-8");
        if (bytes.length > LIMIT) throw new IOException("Frame too large");
        output.write(bytes);
        output.write(10);
        output.flush();
    }

    private static void close(Closeable resource) {
        if (resource != null)
            try {
                resource.close();
            } catch (IOException ignored) {
            }
    }

    @Override
    public void onDestroy() {
        running = false;
        close(client);
        close(server);
        events.shutdownNow();
        super.onDestroy();
    }

    @Override
    public void onConfigurationChanged(android.content.res.Configuration next) {
        super.onConfigurationChanged(next);
        getWindow().getDecorView().setSystemUiVisibility(5894);
    }
}
