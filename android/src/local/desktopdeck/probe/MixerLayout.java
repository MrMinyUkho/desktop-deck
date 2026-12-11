package local.desktopdeck.probe;

/** Geometry of the audio_mixer tile: horizontally scrollable vertical-slider columns. Pure Java. */
final class MixerLayout {
    static final int HEADER_PX = 36;
    static final int ZONE_OTHER = 0;
    static final int ZONE_TRACK = 1;
    static final int ZONE_ICON = 2;

    private static final float TRACK_DP = 30;
    private static final float HIT_SLOP_DP = 12;
    private static final float SCROLLBAR_DP = 8;
    private static final int NAME_LIMIT = 10;

    private final float width;
    private final float height;
    private final float density;
    private final int columns;
    private final float cellWidth;

    /** cellWidth is the width of one cell of the global widget grid. */
    MixerLayout(float width, float height, float density, float cellWidth, int columns) {
        this.width = width;
        this.height = height;
        this.density = density;
        this.cellWidth = Math.max(1, cellWidth);
        this.columns = Math.max(1, columns);
    }

    float columnWidth() {
        return cellWidth;
    }

    float contentWidth() {
        return columnWidth() * columns;
    }

    float maxScroll() {
        return Math.max(0, contentWidth() - width);
    }

    float clamp(float scroll) {
        return Math.max(0, Math.min(maxScroll(), scroll));
    }

    float columnLeft(int index, float scroll) {
        float start = contentWidth() < width ? (width - contentWidth()) / 2 : 0;
        return start + index * columnWidth() - scroll;
    }

    int columnAt(float x, float scroll) {
        for (int i = 0; i < columns; i++) {
            float left = columnLeft(i, scroll);
            if (x >= left && x < left + columnWidth()) {
                return i;
            }
        }
        return -1;
    }

    int firstVisible(float scroll) {
        return Math.max(0, (int) Math.floor(scroll / columnWidth()));
    }

    int lastVisible(float scroll) {
        return Math.min(columns - 1, (int) Math.floor((scroll + width) / columnWidth()));
    }

    int columns() {
        return columns;
    }

    float trackWidth() {
        return Math.min(TRACK_DP * density, columnWidth() * .4f);
    }

    float percentY() {
        return HEADER_PX + body() * .12f;
    }

    float trackTop() {
        return HEADER_PX + body() * .20f;
    }

    float trackBottom() {
        return HEADER_PX + body() * .76f;
    }

    float iconCenterY() {
        return HEADER_PX + body() * .88f;
    }

    float scrollbarY() {
        return height - SCROLLBAR_DP * density / 2;
    }

    float volumeAt(float y) {
        float amount = 100 * (trackBottom() - y) / (trackBottom() - trackTop());
        return Math.max(0, Math.min(100, amount));
    }

    int zoneAt(float y) {
        float slop = HIT_SLOP_DP * density;
        if (y >= trackTop() - slop && y <= trackBottom() + slop) {
            return ZONE_TRACK;
        }
        return y > trackBottom() + slop ? ZONE_ICON : ZONE_OTHER;
    }

    private float body() {
        return height - HEADER_PX - SCROLLBAR_DP * density;
    }

    static String shortName(String name) {
        if (name.length() <= NAME_LIMIT) {
            return name;
        }
        return name.substring(0, NAME_LIMIT) + "...";
    }
}
