package jp.lazykickers.store;

import android.app.Activity;
import java.util.concurrent.ConcurrentLinkedQueue;

/** Main-thread SDK calls; Unity drains the queue on its own player thread. */
public final class PlayStoreBridge {
    interface Events { void send(String type, String value); }
    private final ConcurrentLinkedQueue<String> events = new ConcurrentLinkedQueue<>();
    private final Activity activity;
    private final ClubPurchases purchases;
    private final ClubRewardedAds ads;

    public PlayStoreBridge(Activity activity) {
        this.activity = activity;
        Events sink = (type, value) -> events.add(type + "|" + value);
        purchases = new ClubPurchases(activity, sink);
        ads = new ClubRewardedAds(activity, sink);
    }

    public String poll() { return events.poll(); }
    public void refresh() { activity.runOnUiThread(purchases::refresh); }
    public void buy() { activity.runOnUiThread(purchases::buy); }
    public void buy(String productId) { activity.runOnUiThread(() -> purchases.buy(productId)); }
    public void watchAd(String token) { activity.runOnUiThread(() -> ads.watch(token)); }
    public void cancelAd(String token) { activity.runOnUiThread(() -> ads.cancel(token)); }
    public String completedReward() { return ads.completedReward(); }
    public void acknowledgeReward(String token) { ads.acknowledgeReward(token); }
    public void privacyOptions() { activity.runOnUiThread(ads::privacyOptions); }
    public void close() { activity.runOnUiThread(purchases::close); }
}
