package local.desktopdeck.probe;

import android.util.AtomicFile;

import org.json.JSONObject;

import java.io.File;
import java.io.FileOutputStream;

/** Persists the applied configuration; AtomicFile keeps the last good bytes on I/O failure. */
final class ConfigStore {
    private final File file;

    ConfigStore(File filesDir) {
        file = new File(filesDir, "config.json");
    }

    JSONObject load() throws Exception {
        return new JSONObject(new String(new AtomicFile(file).readFully(), "UTF-8"));
    }

    void save(JSONObject config) throws Exception {
        AtomicFile atomic = new AtomicFile(file);
        FileOutputStream out = null;
        try {
            out = atomic.startWrite();
            out.write(config.toString().getBytes("UTF-8"));
            atomic.finishWrite(out);
        } catch (Exception e) {
            if (out != null) atomic.failWrite(out);
            throw e;
        }
    }
}
