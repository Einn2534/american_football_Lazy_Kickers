package jp.lazykickers.store;

import android.app.Activity;
import android.content.Context;
import android.content.SharedPreferences;
import com.google.android.libraries.ads.mobile.sdk.MobileAds;
import com.google.android.libraries.ads.mobile.sdk.common.AdLoadCallback;
import com.google.android.libraries.ads.mobile.sdk.common.AdRequest;
import com.google.android.libraries.ads.mobile.sdk.common.FullScreenContentError;
import com.google.android.libraries.ads.mobile.sdk.common.LoadAdError;
import com.google.android.libraries.ads.mobile.sdk.common.RequestConfiguration;
import com.google.android.libraries.ads.mobile.sdk.initialization.InitializationConfig;
import com.google.android.libraries.ads.mobile.sdk.rewarded.RewardedAd;
import com.google.android.libraries.ads.mobile.sdk.rewarded.RewardedAdEventCallback;
import com.google.android.ump.ConsentInformation;
import com.google.android.ump.ConsentRequestParameters;
import com.google.android.ump.UserMessagingPlatform;
import java.util.ArrayList;
import java.util.List;

final class ClubRewardedAds {
    private final Activity activity;
    private final PlayStoreBridge.Events events;
    private final String appId, unitId;
    private final SharedPreferences receipts;
    private final Object receiptLock = new Object();
    private final List<Runnable> onInitializedCallbacks = new ArrayList<>();
    private final List<Runnable> onInitFailedCallbacks = new ArrayList<>();
    private String pending;
    private RewardedAd preloadedAd;
    private boolean rewarded, showing, initializing, preloading, privacyBusy;

    ClubRewardedAds(Activity activity, PlayStoreBridge.Events events) {
        this.activity = activity;
        this.events = events;
        receipts = activity.getSharedPreferences("club_reward_receipts", Context.MODE_PRIVATE);
        appId = activity.getString(R.string.club_ads_app);
        unitId = activity.getString(R.string.club_reward_unit);
        activity.runOnUiThread(this::preload);
    }

    private void status(String text) {
        String prefix = unitId.startsWith("ca-app-pub-3940256099942544/") ? "テスト広告 ・ " : "";
        events.send("adStatus", prefix + text);
    }

    private void emitPrivacyRequired(ConsentInformation consent) {
        boolean required = consent.getPrivacyOptionsRequirementStatus()
            == ConsentInformation.PrivacyOptionsRequirementStatus.REQUIRED;
        events.send("privacyRequired", required ? "1" : "0");
    }

    void preload() {
        ConsentInformation consent = UserMessagingPlatform.getConsentInformation(activity);
        consent.requestConsentInfoUpdate(activity, new ConsentRequestParameters.Builder().build(),
            () -> activity.runOnUiThread(() -> {
                emitPrivacyRequired(consent);
                if (!consent.canRequestAds()) return;
                ensureInitialized(this::loadPreloadedAd, null);
            }),
            error -> activity.runOnUiThread(() -> emitPrivacyRequired(consent)));
    }

    void watch(String token) {
        if (token == null || token.isEmpty()) return;
        if (!completedReward().isEmpty()) {
            status("前回の視聴報酬を確認中です");
            events.send("adDone", token);
            return;
        }
        if (pending != null) {
            if (!pending.equals(token)) events.send("adDone", token);
            return;
        }
        pending = token;
        rewarded = false;
        status("広告のプライバシー設定を確認しています");
        ConsentInformation consent = UserMessagingPlatform.getConsentInformation(activity);
        consent.requestConsentInfoUpdate(activity, new ConsentRequestParameters.Builder().build(),
            () -> activity.runOnUiThread(() -> {
                emitPrivacyRequired(consent);
                if (!token.equals(pending)) return;
                UserMessagingPlatform.loadAndShowConsentFormIfRequired(activity, error ->
                    activity.runOnUiThread(() -> {
                        emitPrivacyRequired(consent);
                        if (!token.equals(pending)) return;
                        if (error != null || !consent.canRequestAds()) {
                            finish(token, "広告を利用できません。試合はそのまま続けられます");
                            return;
                        }
                        prepare(token);
                    }));
            }),
            error -> activity.runOnUiThread(() -> {
                emitPrivacyRequired(consent);
                finish(token, "接続を確認してから、もう一度お試しください");
            }));
    }

    private void prepare(String token) {
        status("広告を準備しています");
        ensureInitialized(() -> load(token), () -> finish(token, "広告の準備に失敗しました"));
    }

    private void ensureInitialized(Runnable onReady, Runnable onFailure) {
        if (MobileAds.isInitialized()) {
            if (onReady != null) onReady.run();
            return;
        }
        if (onReady != null) onInitializedCallbacks.add(onReady);
        if (onFailure != null) onInitFailedCallbacks.add(onFailure);
        if (initializing) return;
        initializing = true;
        RequestConfiguration config = new RequestConfiguration.Builder()
            .setCoarseLocationCollectionEnabled(false)
            .setMaxAdContentRating(RequestConfiguration.MaxAdContentRating.MAX_AD_CONTENT_RATING_G)
            .build();
        new Thread(() -> {
            try {
                MobileAds.initialize(activity.getApplicationContext(),
                    new InitializationConfig.Builder(appId).setRequestConfiguration(config).build(),
                    result -> activity.runOnUiThread(() -> {
                        initializing = false;
                        List<Runnable> callbacks = new ArrayList<>(onInitializedCallbacks);
                        onInitializedCallbacks.clear();
                        onInitFailedCallbacks.clear();
                        for (Runnable callback : callbacks) callback.run();
                        if (pending == null) loadPreloadedAd();
                    }));
            } catch (RuntimeException error) {
                activity.runOnUiThread(() -> {
                    initializing = false;
                    List<Runnable> failures = new ArrayList<>(onInitFailedCallbacks);
                    onInitializedCallbacks.clear();
                    onInitFailedCallbacks.clear();
                    for (Runnable failure : failures) failure.run();
                });
            }
        }, "ClubRewardedAds-init").start();
    }

    private void loadPreloadedAd() {
        if (preloadedAd != null || preloading || !MobileAds.isInitialized()) return;
        preloading = true;
        RewardedAd.load(new AdRequest.Builder(unitId).build(), new AdLoadCallback<RewardedAd>() {
            @Override public void onAdLoaded(RewardedAd ad) {
                activity.runOnUiThread(() -> {
                    preloading = false;
                    preloadedAd = ad;
                });
            }
            @Override public void onAdFailedToLoad(LoadAdError error) {
                activity.runOnUiThread(() -> preloading = false);
            }
        });
    }

    private void load(String token) {
        if (!token.equals(pending)) return;
        if (preloadedAd != null) {
            RewardedAd cached = preloadedAd;
            preloadedAd = null;
            show(token, cached);
            return;
        }
        RewardedAd.load(new AdRequest.Builder(unitId).build(), new AdLoadCallback<RewardedAd>() {
            @Override public void onAdLoaded(RewardedAd ad) {
                activity.runOnUiThread(() -> show(token, ad));
            }
            @Override public void onAdFailedToLoad(LoadAdError error) {
                activity.runOnUiThread(() -> finish(token, "広告を読み込めませんでした。しばらくしてからお試しください"));
            }
        });
    }

    private void show(String token, RewardedAd ad) {
        if (!token.equals(pending)) return;
        if (activity.isFinishing() || activity.isDestroyed() || !activity.hasWindowFocus()) {
            finish(token, "試合に戻ってもう一度お試しください");
            return;
        }
        ad.setAdEventCallback(new RewardedAdEventCallback() {
            @Override public void onAdDismissedFullScreenContent() {
                activity.runOnUiThread(() -> {
                    finish(token, rewarded ? "広告の視聴が完了しました" : "広告を閉じました");
                    loadPreloadedAd();
                });
            }
            @Override public void onAdFailedToShowFullScreenContent(FullScreenContentError error) {
                activity.runOnUiThread(() -> finish(token, "広告を表示できませんでした"));
            }
        });
        showing = true;
        ad.show(activity, item -> activity.runOnUiThread(() -> {
            if (token.equals(pending) && !rewarded) {
                rewarded = true;
                boolean saved;
                synchronized (receiptLock) {
                    saved = receipts.edit().putString("earned", token).commit();
                }
                if (!saved) {
                    status("端末に視聴記録を保存できませんでした");
                }
                events.send("reward", token);
            }
        }));
    }

    private void finish(String token, String text) {
        if (!token.equals(pending)) return;
        pending = null;
        showing = false;
        status(text);
        events.send("adDone", token);
    }

    void cancel(String token) {
        if (!showing && token != null) finish(token, "広告の準備をキャンセルしました");
    }

    String completedReward() {
        synchronized (receiptLock) {
            return receipts.getString("earned", "");
        }
    }

    void acknowledgeReward(String token) {
        synchronized (receiptLock) {
            if (token != null && token.equals(receipts.getString("earned", ""))) {
                receipts.edit().remove("earned").commit();
            }
        }
    }

    void privacyOptions() {
        if (privacyBusy) return;
        privacyBusy = true;
        ConsentInformation consent = UserMessagingPlatform.getConsentInformation(activity);
        consent.requestConsentInfoUpdate(activity, new ConsentRequestParameters.Builder().build(),
            () -> activity.runOnUiThread(() -> {
                emitPrivacyRequired(consent);
                if (consent.getPrivacyOptionsRequirementStatus() != ConsentInformation.PrivacyOptionsRequirementStatus.REQUIRED) {
                    privacyBusy = false;
                    events.send("privacyStatus", "現在の地域では広告の設定フォームは提供されていません");
                    return;
                }
                UserMessagingPlatform.showPrivacyOptionsForm(activity, error ->
                    activity.runOnUiThread(() -> {
                        privacyBusy = false;
                        emitPrivacyRequired(consent);
                        events.send("privacyStatus", error == null ? "広告の設定を閉じました" : "設定を開けませんでした");
                    }));
            }),
            error -> activity.runOnUiThread(() -> {
                privacyBusy = false;
                events.send("privacyStatus", "通信を確認してもう一度お試しください");
            }));
    }
}
