package local.desktopdeck.probe;

import org.json.JSONObject;

import java.io.BufferedInputStream;
import java.io.Closeable;
import java.io.EOFException;
import java.io.InputStream;
import java.io.OutputStream;
import java.net.InetSocketAddress;
import java.net.ServerSocket;
import java.net.Socket;
import java.util.concurrent.ArrayBlockingQueue;
import java.util.concurrent.RejectedExecutionException;
import java.util.concurrent.ThreadPoolExecutor;
import java.util.concurrent.TimeUnit;

/** TCP server transport: accepts one client at a time and serializes outgoing frames. */
final class TcpDeckTransport {
    interface Listener {
        boolean isRunning();

        boolean isConnected();

        void onSession(Socket socket, InputStream input) throws Exception;

        void onSessionFailed(Exception e);

        void onDisconnecting();

        void onDisconnected();

        void onServerFailed(Exception e);
    }

    volatile ServerSocket server;
    volatile Socket client;
    private OutputStream output;
    private final Listener listener;
    private final ThreadPoolExecutor events =
            new ThreadPoolExecutor(
                    1,
                    1,
                    0L,
                    TimeUnit.MILLISECONDS,
                    new ArrayBlockingQueue<Runnable>(8),
                    new ThreadPoolExecutor.AbortPolicy());

    TcpDeckTransport(Listener listener) {
        this.listener = listener;
    }

    void serve() {
        try {
            ServerSocket acceptor = new ServerSocket();
            server = acceptor;
            acceptor.setReuseAddress(true);
            acceptor.bind(new InetSocketAddress(ProtocolConstants.PORT), 1);
            if (!listener.isRunning()) {
                close(acceptor);
                return;
            }
            while (listener.isRunning()) {
                Socket socket = acceptor.accept();
                client = socket;
                try {
                    socket.setSoTimeout(ProtocolConstants.SOCKET_TIMEOUT_MILLIS);
                    socket.setTcpNoDelay(true);
                    synchronized (this) {
                        output = socket.getOutputStream();
                    }
                    listener.onSession(socket, new BufferedInputStream(socket.getInputStream()));
                } catch (Exception e) {
                    listener.onSessionFailed(e);
                } finally {
                    listener.onDisconnecting();
                    synchronized (this) {
                        output = null;
                        client = null;
                    }
                    events.getQueue().clear();
                    close(socket);
                    listener.onDisconnected();
                }
            }
        } catch (Exception e) {
            if (listener.isRunning()) {
                listener.onServerFailed(e);
            }
        } finally {
            close(server);
        }
    }

    synchronized void write(JSONObject message, Socket target) throws Exception {
        if (target != client || output == null) throw new EOFException();
        NdjsonCodec.write(output, message);
    }

    boolean enqueue(final JSONObject message) {
        final Socket target = client;
        if (!listener.isConnected() || target == null) return false;
        try {
            events.execute(
                    new Runnable() {
                        public void run() {
                            try {
                                if (listener.isConnected() && client == target) {
                                    write(message, target);
                                }
                            } catch (Exception e) {
                                close(target);
                            }
                        }
                    });
            return true;
        } catch (RejectedExecutionException e) {
            return false;
        }
    }

    void shutdown() {
        close(client);
        close(server);
        events.shutdownNow();
    }

    static void close(Closeable c) {
        if (c != null)
            try {
                c.close();
            } catch (Exception ignored) {
            }
    }
}
