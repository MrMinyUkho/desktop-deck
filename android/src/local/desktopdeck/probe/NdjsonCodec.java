package local.desktopdeck.probe;

import org.json.JSONObject;

import java.io.ByteArrayOutputStream;
import java.io.EOFException;
import java.io.IOException;
import java.io.InputStream;
import java.io.OutputStream;
import java.nio.ByteBuffer;
import java.nio.charset.Charset;
import java.nio.charset.CodingErrorAction;

/** NDJSON framing for the deck protocol: one JSON object per line. */
final class NdjsonCodec {
    private NdjsonCodec() {
    }

    static JSONObject read(InputStream input) throws Exception {
        ByteArrayOutputStream bytes = new ByteArrayOutputStream();
        int b;
        while ((b = input.read()) != -1) {
            if (b == 10) {
                String text =
                        Charset.forName("UTF-8")
                                .newDecoder()
                                .onMalformedInput(CodingErrorAction.REPORT)
                                .decode(ByteBuffer.wrap(bytes.toByteArray()))
                                .toString();
                int depth = 0;
                boolean quoted = false, escaped = false;
                for (int i = 0; i < text.length(); i++) {
                    char ch = text.charAt(i);
                    if (quoted) {
                        if (escaped) escaped = false;
                        else if (ch == '\\') escaped = true;
                        else if (ch == '"') quoted = false;
                    } else if (ch == '"') quoted = true;
                    else if (ch == '{' || ch == '[') {
                        if (++depth > 16) throw new IOException("JSON too deep");
                    } else if (ch == '}' || ch == ']') depth--;
                }
                JSONObject m = new JSONObject(text);
                if (m.getInt("v") != 1
                        || m.getString("id").length() < 1
                        || m.getString("id").length() > 128)
                    throw new IOException("Invalid envelope");
                return m;
            }
            if (bytes.size() >= ProtocolConstants.LIMIT) throw new IOException("Message too large");
            bytes.write(b);
        }
        throw new EOFException();
    }

    static void write(OutputStream output, JSONObject message) throws Exception {
        byte[] bytes = message.toString().getBytes("UTF-8");
        if (bytes.length > ProtocolConstants.LIMIT) throw new IOException("Message too large");
        output.write(bytes);
        output.write(10);
        output.flush();
    }
}
