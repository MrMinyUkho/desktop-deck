package local.desktopdeck.probe;

/** What a tile needs from the screen that hosts it. */
interface TileHost {
    boolean isConnected();

    long stateReceived();

    long stateValidMillis();

    void command(Tile tile, double value);

    void command(Tile tile, double value, String application);

    void command(Tile tile, double value, String application, String operation);
}
