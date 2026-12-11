package jp.lazykickers.store;

import android.app.Activity;
import android.os.Handler;
import android.os.Looper;
import android.util.Base64;
import com.android.billingclient.api.*;
import java.nio.charset.StandardCharsets;
import java.security.KeyFactory;
import java.security.Signature;
import java.security.spec.X509EncodedKeySpec;
import java.util.ArrayList;
import java.util.Collections;
import java.util.HashMap;
import java.util.HashSet;
import java.util.List;
import java.util.Map;
import java.util.Set;

final class ClubPurchases implements PurchasesUpdatedListener {
    static final String PRODUCT_COLORS = "shibamachi_club_colors";
    static final String PRODUCT_AD_FREE = "shibamachi_ad_free_boost";
    private static final String[] PRODUCTS = { PRODUCT_COLORS, PRODUCT_AD_FREE };
    private static final int MAX_ACK_RETRIES = 3;
    private static final long INITIAL_ACK_RETRY_DELAY_MS = 1000L;

    private final Activity activity;
    private final PlayStoreBridge.Events events;
    private final Handler mainHandler = new Handler(Looper.getMainLooper());
    private final Set<String> acknowledging = new HashSet<>();
    private final Map<String, ProductDetails> detailsMap = new HashMap<>();
    private final Map<String, ProductDetails.OneTimePurchaseOfferDetails> offerMap = new HashMap<>();
    private BillingClient client;
    private int generation;
    private boolean connecting, checkout;

    ClubPurchases(Activity activity, PlayStoreBridge.Events events) {
        this.activity = activity;
        this.events = events;
    }

    private void status(String text) { events.send("storeStatus", text); }
    private static boolean ok(BillingResult result) { return result.getResponseCode() == BillingClient.BillingResponseCode.OK; }

    private static boolean isKnownProduct(String productId) {
        for (String sku : PRODUCTS) {
            if (sku.equals(productId)) return true;
        }
        return false;
    }

    void refresh() {
        checkout = false;
        if (client == null) {
            client = BillingClient.newBuilder(activity).setListener(this)
                .enablePendingPurchases(PendingPurchasesParams.newBuilder().enableOneTimeProducts().build())
                .enableAutoServiceReconnection().build();
        }
        if (client.isReady()) {
            query();
        } else if (!connecting) {
            connecting = true;
            client.startConnection(new BillingClientStateListener() {
                @Override public void onBillingSetupFinished(BillingResult result) {
                    activity.runOnUiThread(() -> {
                        connecting = false;
                        if (client == null) return;
                        if (ok(result)) query();
                        else status("Google Playに接続できません。ストアにログインして再取得してください");
                    });
                }
                @Override public void onBillingServiceDisconnected() {
                    activity.runOnUiThread(() -> {
                        connecting = false;
                        status("Google Playとの接続が切れました。購入状況を再取得できます");
                    });
                }
            });
        }
    }

    private void query() {
        final int request = ++generation;
        List<QueryProductDetailsParams.Product> productList = new ArrayList<>(PRODUCTS.length);
        for (String sku : PRODUCTS) {
            productList.add(QueryProductDetailsParams.Product.newBuilder()
                .setProductId(sku).setProductType(BillingClient.ProductType.INAPP).build());
        }
        client.queryProductDetailsAsync(QueryProductDetailsParams.newBuilder()
            .setProductList(productList).build(), (result, products) ->
            activity.runOnUiThread(() -> {
                if (request != generation) return;
                detailsMap.clear();
                offerMap.clear();
                if (ok(result) && products != null) {
                    for (ProductDetails item : products.getProductDetailsList()) {
                        String sku = item.getProductId();
                        if (!isKnownProduct(sku)) continue;
                        List<ProductDetails.OneTimePurchaseOfferDetails> offers = item.getOneTimePurchaseOfferDetailsList();
                        if (offers == null) continue;
                        for (ProductDetails.OneTimePurchaseOfferDetails candidate : offers) {
                            if (candidate.getOfferId() == null && candidate.getRentalDetails() == null &&
                                candidate.getPreorderDetails() == null) {
                                detailsMap.put(sku, item);
                                offerMap.put(sku, candidate);
                                break;
                            }
                        }
                    }
                }
                for (String sku : PRODUCTS) {
                    ProductDetails.OneTimePurchaseOfferDetails offer = offerMap.get(sku);
                    events.send("price", sku + "|" + (offer == null ? "" : offer.getFormattedPrice()));
                }
                if (offerMap.isEmpty()) status("商品を取得できません。Google Playで提供中か確認してください");
            }));
        client.queryPurchasesAsync(QueryPurchasesParams.newBuilder().setProductType(BillingClient.ProductType.INAPP).build(),
            (result, purchases) -> activity.runOnUiThread(() -> {
                if (request != generation) return;
                if (ok(result)) applyPurchases(purchases, true);
                else status("購入状況を確認できません。接続後に復元をお試しください");
            }));
    }

    void buy() { buy(PRODUCT_COLORS); }

    void buy(String productId) {
        if (checkout) return;
        String sku = (productId == null || productId.isEmpty()) ? PRODUCT_COLORS : productId;
        ProductDetails details = detailsMap.get(sku);
        ProductDetails.OneTimePurchaseOfferDetails offer = offerMap.get(sku);
        if (client == null || !client.isReady() || details == null || offer == null) {
            status("購入前にGoogle Playから価格を取得してください");
            refresh();
            return;
        }
        if (activity.getString(R.string.club_license_public_key).isEmpty()) {
            status("この検証版では購入の照合が設定されていません");
            return;
        }
        BillingFlowParams.ProductDetailsParams.Builder selection = BillingFlowParams.ProductDetailsParams.newBuilder()
            .setProductDetails(details);
        String offerToken = offer.getOfferToken();
        if (offerToken != null && !offerToken.isEmpty()) selection.setOfferToken(offerToken);
        BillingFlowParams.ProductDetailsParams product = selection.build();
        BillingResult result = client.launchBillingFlow(activity, BillingFlowParams.newBuilder()
            .setProductDetailsParamsList(Collections.singletonList(product)).build());
        checkout = ok(result);
        if (!checkout) handleFlowError(result);
    }

    @Override public void onPurchasesUpdated(BillingResult result, List<Purchase> purchases) {
        activity.runOnUiThread(() -> {
            checkout = false;
            if (ok(result) && purchases != null) {
                ++generation;
                applyPurchases(purchases, false);
            } else handleFlowError(result);
        });
    }

    private void handleFlowError(BillingResult result) {
        switch (result.getResponseCode()) {
            case BillingClient.BillingResponseCode.ITEM_ALREADY_OWNED:
                refresh();
                break;
            case BillingClient.BillingResponseCode.USER_CANCELED:
                status("購入をキャンセルしました");
                break;
            default:
                status("購入を完了できませんでした。購入状況を再取得できます");
        }
    }

    private void applyPurchases(List<Purchase> purchases, boolean completeList) {
        boolean anyVerified = false;
        boolean anyPending = false;
        boolean anyUnverified = false;

        for (String sku : PRODUCTS) {
            List<Purchase> verifiedPurchased = new ArrayList<>();
            boolean hasPending = false;
            boolean hasUnverified = false;

            for (Purchase purchase : purchases) {
                if (!purchase.getProducts().contains(sku) || purchase.isSuspended()) continue;
                int state = purchase.getPurchaseState();
                if (state == Purchase.PurchaseState.PURCHASED) {
                    if (verified(purchase)) {
                        verifiedPurchased.add(purchase);
                    } else {
                        hasUnverified = true;
                    }
                } else if (state == Purchase.PurchaseState.PENDING) {
                    hasPending = true;
                }
            }

            if (!verifiedPurchased.isEmpty()) {
                events.send("owned", sku + "|1");
                anyVerified = true;
                for (Purchase purchase : verifiedPurchased) {
                    if (!purchase.isAcknowledged()) acknowledge(purchase.getPurchaseToken());
                }
            } else if (hasPending) {
                if (completeList) events.send("owned", sku + "|0");
                anyPending = true;
            } else if (hasUnverified) {
                if (completeList) events.send("owned", sku + "|0");
                anyUnverified = true;
            } else if (completeList) {
                events.send("owned", sku + "|0");
            }
        }

        if (anyPending) {
            status("お支払いの完了を待っています。完了後に復元できます");
        } else if (anyUnverified) {
            status("購入記録の署名を確認できません。復元をお試しください");
        } else if (anyVerified) {
            status("購入の所有を確認しました");
        }
    }

    private boolean verified(Purchase purchase) {
        if (!activity.getPackageName().equals(purchase.getPackageName()) || purchase.getPurchaseToken().isEmpty()) return false;
        try {
            byte[] encoded = Base64.decode(activity.getString(R.string.club_license_public_key), Base64.DEFAULT);
            Signature verifier = Signature.getInstance("SHA1withRSA");
            verifier.initVerify(KeyFactory.getInstance("RSA").generatePublic(new X509EncodedKeySpec(encoded)));
            verifier.update(purchase.getOriginalJson().getBytes(StandardCharsets.UTF_8));
            return verifier.verify(Base64.decode(purchase.getSignature(), Base64.DEFAULT));
        } catch (Exception invalid) {
            return false;
        }
    }

    private void acknowledge(String token) {
        if (client == null || !acknowledging.add(token)) return;
        acknowledgeWithRetry(token, 0);
    }

    private void acknowledgeWithRetry(String token, int attempt) {
        if (client == null) {
            acknowledging.remove(token);
            return;
        }
        client.acknowledgePurchase(AcknowledgePurchaseParams.newBuilder().setPurchaseToken(token).build(),
            result -> activity.runOnUiThread(() -> {
                if (ok(result)) {
                    acknowledging.remove(token);
                    return;
                }
                if (attempt < MAX_ACK_RETRIES && client != null) {
                    long delayMs = INITIAL_ACK_RETRY_DELAY_MS << attempt;
                    mainHandler.postDelayed(() -> acknowledgeWithRetry(token, attempt + 1), delayMs);
                } else {
                    acknowledging.remove(token);
                    status("購入確認の送信待ちです。接続後に復元してください");
                }
            }));
    }

    void close() {
        ++generation;
        checkout = false;
        connecting = false;
        mainHandler.removeCallbacksAndMessages(null);
        acknowledging.clear();
        detailsMap.clear();
        offerMap.clear();
        if (client != null) client.endConnection();
        client = null;
    }
}
