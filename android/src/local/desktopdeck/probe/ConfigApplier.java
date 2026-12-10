package local.desktopdeck.probe;

import org.json.JSONObject;

import java.io.IOException;
import java.util.concurrent.CountDownLatch;
import java.util.concurrent.TimeUnit;

/** Validates a configuration, installs it on the UI thread, persists it and rolls back on failure. */
final class ConfigApplier {
    static final class Snapshot {
        final JSONObject config;
        final long revision;
        final String activeId;

        Snapshot(JSONObject config, long revision, String activeId) {
            this.config = config;
            this.revision = revision;
            this.activeId = activeId;
        }
    }

    interface Target {
        boolean isRunning();

        void postToUi(Runnable action);

        Snapshot snapshot();

        void install(JSONObject next) throws Exception;

        void restore(Snapshot snapshot);
    }

    private final ConfigValidator validator;
    private final ConfigStore store;
    private final Target target;

    ConfigApplier(ConfigValidator validator, ConfigStore store, Target target) {
        this.validator = validator;
        this.store = store;
        this.target = target;
    }

    void apply(final JSONObject next) throws Exception {
        validator.validate(next);
        final CountDownLatch done = new CountDownLatch(1);
        final Exception[] failure = new Exception[1];
        target.postToUi(
                new Runnable() {
                    public void run() {
                        Snapshot previous = target.snapshot();
                        if (!target.isRunning()) {
                            failure[0] = new IOException("Activity destroyed");
                            done.countDown();
                            return;
                        }
                        try {
                            target.install(next);
                            // Save only a fully validated document; AtomicFile retains last
                            // good bytes on I/O failure.
                            store.save(next);
                        } catch (Exception e) {
                            target.restore(previous);
                            failure[0] = e;
                        } finally {
                            done.countDown();
                        }
                    }
                });
        if (!done.await(8, TimeUnit.SECONDS)) throw new IOException("UI apply timeout");
        if (failure[0] != null) throw failure[0];
    }
}
