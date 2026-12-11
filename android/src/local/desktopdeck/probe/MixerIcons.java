package local.desktopdeck.probe;

import android.content.Context;
import android.graphics.Bitmap;
import android.graphics.BitmapFactory;

import java.io.File;
import java.util.ArrayList;
import java.util.HashMap;
import java.util.Set;

/** Decoded session icons and their accent colours, keyed by icon id. */
final class MixerIcons {
    private static final int MAX_ICONS = 16;

    private final HashMap<String, Bitmap> bitmaps = new HashMap<String, Bitmap>();
    private final HashMap<String, Integer> accents = new HashMap<String, Integer>();

    Bitmap get(Context context, String id) {
        if (!id.matches("[a-f0-9]{64}")) {
            return null;
        }
        Bitmap image = bitmaps.get(id);
        if (image == null && bitmaps.size() < MAX_ICONS) {
            File file = new File(context.getFilesDir(), "icons/" + id + ".png");
            image = BitmapFactory.decodeFile(file.getPath());
            if (image != null) {
                bitmaps.put(id, image);
            }
        }
        return image;
    }

    int accent(String id, Bitmap image, int fallback) {
        Integer cached = accents.get(id);
        if (cached == null) {
            int[] pixels = new int[image.getWidth() * image.getHeight()];
            image.getPixels(pixels, 0, image.getWidth(), 0, 0, image.getWidth(), image.getHeight());
            cached = AccentColor.fromPixels(pixels);
            accents.put(id, cached);
        }
        return cached == AccentColor.NONE ? fallback : cached;
    }

    void retain(Set<String> used) {
        for (String key : new ArrayList<String>(bitmaps.keySet())) {
            if (!used.contains(key)) {
                bitmaps.remove(key).recycle();
                accents.remove(key);
            }
        }
    }

    void recycle() {
        for (Bitmap image : bitmaps.values()) {
            if (!image.isRecycled()) {
                image.recycle();
            }
        }
        bitmaps.clear();
        accents.clear();
    }
}
