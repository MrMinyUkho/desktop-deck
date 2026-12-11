package local.desktopdeck.probe;

/** Plain-JVM checks for AccentColor and MixerLayout (no JUnit in the toolchain). */
public final class MixerTests {
    private static int failures;

    public static void main(String[] args) {
        accentIsFullySaturated();
        accentPicksDominantHue();
        accentIgnoresGrayAndTransparent();
        layoutScrollsOnlyWhenNeeded();
        layoutHitTesting();
        namesAreTruncated();
        if (failures > 0) {
            System.out.println(failures + " Android mixer test(s) failed");
            System.exit(1);
        }
        System.out.println("Android mixer tests passed");
    }

    private static void accentIsFullySaturated() {
        int color = AccentColor.fromPixels(fill(0xFF8A4A4A, 100));
        int r = (color >> 16) & 255;
        int g = (color >> 8) & 255;
        int b = color & 255;
        check("saturation is 100%", Math.min(r, Math.min(g, b)) == 0 && r > 150);
    }

    private static void accentPicksDominantHue() {
        int[] pixels = new int[100];
        for (int i = 0; i < 100; i++) {
            pixels[i] = i < 70 ? 0xFF2040E0 : 0xFFE02020;
        }
        int color = AccentColor.fromPixels(pixels);
        check("dominant hue is blue", (color & 255) > (color >> 16 & 255));
    }

    private static void accentIgnoresGrayAndTransparent() {
        int[] pixels = new int[10];
        for (int i = 0; i < 10; i++) {
            pixels[i] = i < 5 ? 0xFF808080 : 0x00FF0000;
        }
        check("no accent for gray", AccentColor.fromPixels(pixels) == AccentColor.NONE);
    }

    private static void layoutScrollsOnlyWhenNeeded() {
        MixerLayout few = new MixerLayout(600, 300, 1, 100, 3);
        check("few columns do not scroll", few.maxScroll() == 0);
        MixerLayout many = new MixerLayout(600, 300, 1, 80, 10);
        check("many columns scroll", many.maxScroll() == 10 * 80 - 600);
        check("scroll is clamped", many.clamp(9999) == many.maxScroll() && many.clamp(-5) == 0);
        check("column at x", many.columnAt(85, 0) == 1 && many.columnAt(5, 80) == 1);
    }

    private static void layoutHitTesting() {
        MixerLayout layout = new MixerLayout(600, 300, 1, 100, 3);
        float mid = (layout.trackTop() + layout.trackBottom()) / 2;
        check("track zone", layout.zoneAt(mid) == MixerLayout.ZONE_TRACK);
        check("icon zone", layout.zoneAt(layout.iconCenterY()) == MixerLayout.ZONE_ICON);
        check("volume bottom", layout.volumeAt(layout.trackBottom()) == 0);
        check("volume top", layout.volumeAt(layout.trackTop()) == 100);
    }

    private static void namesAreTruncated() {
        check("short name kept", MixerLayout.shortName("Chrome").equals("Chrome"));
        check("long name cut", MixerLayout.shortName("Spotify Premium").equals("Spotify Pr..."));
        check("exactly 10 kept", MixerLayout.shortName("0123456789").equals("0123456789"));
    }

    private static int[] fill(int color, int count) {
        int[] pixels = new int[count];
        for (int i = 0; i < count; i++) {
            pixels[i] = color;
        }
        return pixels;
    }

    private static void check(String name, boolean ok) {
        if (!ok) {
            failures++;
            System.out.println("FAIL: " + name);
        }
    }

    private MixerTests() {
    }
}
