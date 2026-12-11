package local.desktopdeck.probe;

/** Mutable per-tile mixer state: scroll offset, current gesture and icon caches. */
final class MixerState {
    final MixerIcons icons = new MixerIcons();
    float scroll;
    float startScroll;
    String target = "";
    boolean slider;
    boolean iconTap;
    boolean moved;
}
