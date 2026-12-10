package local.desktopdeck.probe;

import org.json.JSONObject;

import java.io.File;
import java.io.FileOutputStream;
import java.io.RandomAccessFile;

/** Size-bounded JSON-lines event log with one rotated previous file. */
final class DiagnosticsJournal {
    private final File file;
    private final File previous;

    DiagnosticsJournal(File filesDir) {
        file = new File(filesDir, "diagnostics.jsonl");
        previous = new File(filesDir, "diagnostics.previous.jsonl");
    }

    synchronized void log(String event, String detail) {
        try {
            if (file.length() > 60000) {
                previous.delete();
                file.renameTo(previous);
            }
            String line =
                    new JSONObject()
                                    .put("time", System.currentTimeMillis())
                                    .put("event", event)
                                    .put(
                                            "detail",
                                            detail.length() > 160
                                                    ? detail.substring(0, 160)
                                                    : detail)
                                    .toString()
                            + "\n";
            FileOutputStream out = new FileOutputStream(file, true);
            try {
                out.write(line.getBytes("UTF-8"));
            } finally {
                out.close();
            }
        } catch (Exception ignored) {
        }
    }

    synchronized String readTail() {
        try {
            RandomAccessFile in = new RandomAccessFile(file, "r");
            try {
                long start = Math.max(0, in.length() - 16000);
                in.seek(start);
                if (start > 0) in.readLine();
                byte[] bytes = new byte[(int) (in.length() - in.getFilePointer())];
                in.readFully(bytes);
                return new String(bytes, "UTF-8");
            } finally {
                in.close();
            }
        } catch (Exception e) {
            return "";
        }
    }
}
