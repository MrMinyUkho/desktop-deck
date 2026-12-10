package local.desktopdeck.probe;

import android.graphics.BitmapFactory;
import android.util.AtomicFile;
import android.util.Base64;

import org.json.JSONArray;
import org.json.JSONObject;

import java.io.File;
import java.io.FileOutputStream;
import java.io.IOException;
import java.security.MessageDigest;
import java.util.HashSet;
import java.util.Locale;

/** Disk cache of PNG icons addressed by SHA-256, restricted to icons announced by Windows. */
final class IconStore {
    private final File directory;
    private final HashSet<String> announced = new HashSet<String>();

    IconStore(File filesDir) {
        directory = new File(filesDir, "icons");
    }

    JSONArray cachedIds() {
        JSONArray cached = new JSONArray();
        File[] files = directory.listFiles();
        if (files != null)
            for (File f : files)
                if (f.getName().matches("[a-f0-9]{64}\\.png"))
                    cached.put(f.getName().substring(0, 64));
        return cached;
    }

    void announce(JSONArray ids) throws Exception {
        if (ids.length() > 64) throw new IOException("Too many resources");
        announced.clear();
        for (int i = 0; i < ids.length(); i++) {
            String hash = ids.getString(i);
            if (!hash.matches("[a-f0-9]{64}")) throw new IOException("Invalid resource ID");
            announced.add(hash);
        }
    }

    HashSet<String> announcedIds() {
        return new HashSet<String>(announced);
    }

    boolean store(String id, JSONObject message) {
        try {
            if (!id.matches("[a-f0-9]{64}")) throw new IOException("Invalid icon ID");
            byte[] data = Base64.decode(message.getString("data"), Base64.DEFAULT);
            if (data.length > 24576) throw new IOException("Icon too large");
            StringBuilder hash = new StringBuilder();
            for (byte part : MessageDigest.getInstance("SHA-256").digest(data))
                hash.append(String.format(Locale.US, "%02x", part & 255));
            if (!id.equals(hash.toString())) throw new IOException("Icon hash mismatch");
            BitmapFactory.Options options = new BitmapFactory.Options();
            options.inJustDecodeBounds = true;
            BitmapFactory.decodeByteArray(data, 0, data.length, options);
            if (options.outWidth < 1
                    || options.outHeight < 1
                    || options.outWidth > 128
                    || options.outHeight > 128
                    || !"image/png".equals(options.outMimeType))
                throw new IOException("Invalid icon bounds/format");
            if (!announced.contains(id)) throw new IOException("Unannounced icon");
            directory.mkdirs();
            File[] old = directory.listFiles();
            File destination = new File(directory, id + ".png");
            if (!destination.exists() && old != null && old.length >= 128)
                throw new IOException("Icon cache full");
            AtomicFile file = new AtomicFile(destination);
            FileOutputStream out = null;
            try {
                out = file.startWrite();
                out.write(data);
                file.finishWrite(out);
            } catch (Exception e) {
                if (out != null) file.failWrite(out);
                throw e;
            }
            return true;
        } catch (Exception e) {
            return false;
        }
    }

    void prune(HashSet<String> keep) {
        File[] files = directory.listFiles();
        if (files != null)
            for (File file : files) {
                String name = file.getName();
                if (name.matches("[a-f0-9]{64}\\.png") && !keep.contains(name.substring(0, 64)))
                    file.delete();
            }
    }
}
