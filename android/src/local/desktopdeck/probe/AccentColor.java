package local.desktopdeck.probe;

/** Picks an icon's accent colour: dominant chromatic hue, forced to full saturation. Pure Java. */
final class AccentColor {
    static final int NONE = 0;

    private static final int BINS = 24;
    private static final int MIN_ALPHA = 128;
    private static final float MIN_SATURATION = .25f;
    private static final float MIN_VALUE = .2f;
    private static final float MIN_OUTPUT_VALUE = .75f;

    private AccentColor() {
    }

    /** Returns an opaque ARGB colour, or NONE when the icon has no chromatic pixels. */
    static int fromPixels(int[] argb) {
        float[] hsv = new float[3];
        double[] bins = new double[BINS];
        for (int i = 0; i < argb.length; i++) {
            if (chromatic(argb[i], hsv)) {
                bins[bin(hsv[0])] += weight(hsv);
            }
        }
        int peak = -1;
        double best = 0;
        for (int b = 0; b < BINS; b++) {
            double sum = bins[b] + bins[(b + 1) % BINS] + bins[(b + BINS - 1) % BINS];
            if (sum > best) {
                best = sum;
                peak = b;
            }
        }
        if (peak < 0) {
            return NONE;
        }
        return average(argb, peak, hsv);
    }

    private static int average(int[] argb, int peak, float[] hsv) {
        double sx = 0;
        double sy = 0;
        double sv = 0;
        double total = 0;
        for (int i = 0; i < argb.length; i++) {
            if (!chromatic(argb[i], hsv)) {
                continue;
            }
            int distance = Math.abs(bin(hsv[0]) - peak);
            if (Math.min(distance, BINS - distance) > 1) {
                continue;
            }
            double w = weight(hsv);
            double radians = Math.toRadians(hsv[0]);
            sx += w * Math.cos(radians);
            sy += w * Math.sin(radians);
            sv += w * hsv[2];
            total += w;
        }
        double hue = Math.toDegrees(Math.atan2(sy, sx));
        float value = (float) Math.max(MIN_OUTPUT_VALUE, Math.min(1, sv / total));
        return hsvToRgb((float) ((hue + 360) % 360), 1f, value);
    }

    private static double weight(float[] hsv) {
        return hsv[1] * hsv[2];
    }

    private static int bin(float hue) {
        return Math.min(BINS - 1, (int) (hue / 360f * BINS));
    }

    private static boolean chromatic(int pixel, float[] out) {
        if ((pixel >>> 24) < MIN_ALPHA) {
            return false;
        }
        int r = (pixel >> 16) & 255;
        int g = (pixel >> 8) & 255;
        int b = pixel & 255;
        int max = Math.max(r, Math.max(g, b));
        int delta = max - Math.min(r, Math.min(g, b));
        if (max == 0 || delta == 0) {
            return false;
        }
        out[1] = delta / (float) max;
        out[2] = max / 255f;
        if (out[1] < MIN_SATURATION || out[2] < MIN_VALUE) {
            return false;
        }
        float hue;
        if (max == r) {
            hue = (g - b) / (float) delta;
        } else if (max == g) {
            hue = (b - r) / (float) delta + 2;
        } else {
            hue = (r - g) / (float) delta + 4;
        }
        hue *= 60;
        out[0] = hue < 0 ? hue + 360 : hue;
        return true;
    }

    static int hsvToRgb(float hue, float saturation, float value) {
        float c = value * saturation;
        float x = c * (1 - Math.abs((hue / 60f) % 2 - 1));
        float m = value - c;
        float r;
        float g;
        float b;
        int sector = (int) (hue / 60f) % 6;
        if (sector == 0) {
            r = c;
            g = x;
            b = 0;
        } else if (sector == 1) {
            r = x;
            g = c;
            b = 0;
        } else if (sector == 2) {
            r = 0;
            g = c;
            b = x;
        } else if (sector == 3) {
            r = 0;
            g = x;
            b = c;
        } else if (sector == 4) {
            r = x;
            g = 0;
            b = c;
        } else {
            r = c;
            g = 0;
            b = x;
        }
        return 0xFF000000
                | (Math.round((r + m) * 255) << 16)
                | (Math.round((g + m) * 255) << 8)
                | Math.round((b + m) * 255);
    }
}
