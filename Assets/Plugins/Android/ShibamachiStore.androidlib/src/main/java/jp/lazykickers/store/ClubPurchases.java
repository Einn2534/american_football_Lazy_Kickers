package jp.lazykickers.store;

import android.app.Activity;
import android.util.Base64;
import com.android.billingclient.api.*;
import java.nio.charset.StandardCharsets;
import java.security.KeyFactory;
import java.security.Signature;
import java.security.spec.X509EncodedKeySpec;
import java.util.Collections;
import java.util.HashSet;
import java.util.List;
import java.util.Set;

final class ClubPurchases implements PurchasesUpdatedListener {
    private static final String PRODUCT = "shibamachi_club_colors";
    private final Activity activity;
    private final PlayStoreBridge.Events events;
    private final Set<String> acknowledging = new HashSet<>();
    private BillingClient client;
    private ProductDetails details;
    private ProductDetails.OneTimePurchaseOfferDetails offer;
    private int generation;
    private boolean connecting, checkout;

    ClubPurchases(Activity activity, PlayStoreBridge.Events events) {
        this.activity = activity;
        this.events = events;
    }

    private void status(String text) { events.send("storeStatus", text); }
    private static boolean ok(BillingResult result) { return result.getResponseCode() == BillingClient.BillingResponseCode.OK; }

    void refresh() {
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
                        details = null;
                        offer = null;
                        events.send("price", "");
                        status("Google Playとの接続が切れました。購入状況を再取得できます");
                    });
                }
            });
        }
    }

    private void query() {
        final int request = ++generation;
        QueryProductDetailsParams.Product product = QueryProductDetailsParams.Product.newBuilder()
            .setProductId(PRODUCT).setProductType(BillingClient.ProductType.INAPP).build();
        client.queryProductDetailsAsync(QueryProductDetailsParams.newBuilder()
            .setProductList(Collections.singletonList(product)).build(), (result, products) ->
            activity.runOnUiThread(() -> {
                if (request != generation) return;
                details = null;
                offer = null;
                if (ok(result)) {
                    for (ProductDetails item : products.getProductDetailsList()) {
                        if (!PRODUCT.equals(item.getProductId())) continue;
                        List<ProductDetails.OneTimePurchaseOfferDetails> offers = item.getOneTimePurchaseOfferDetailsList();
                        if (offers == null) continue;
                        for (ProductDetails.OneTimePurchaseOfferDetails candidate : offers) {
                            if (candidate.getOfferId() == null && candidate.getRentalDetails() == null &&
                                candidate.getPreorderDetails() == null) {
                                details = item;
                                offer = candidate;
                                break;
                            }
                        }
                        if (offer != null) break;
                    }
                }
                events.send("price", offer == null ? "" : offer.getFormattedPrice());
                if (offer == null) status("商品を取得できません。Google Playで提供中か確認してください");
            }));
        client.queryPurchasesAsync(QueryPurchasesParams.newBuilder().setProductType(BillingClient.ProductType.INAPP).build(),
            (result, purchases) -> activity.runOnUiThread(() -> {
                if (request != generation) return;
                if (ok(result)) applyPurchases(purchases, true);
                else status("購入状況を確認できません。接続後に復元をお試しください");
            }));
    }

    void buy() {
        if (checkout) return;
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
        for (Purchase purchase : purchases) {
            if (!purchase.getProducts().contains(PRODUCT) || purchase.isSuspended()) continue;
            if (purchase.getPurchaseState() == Purchase.PurchaseState.PENDING) {
                if (completeList) events.send("owned", "0");
                status("お支払いの完了を待っています。完了後に復元できます");
                return;
            }
            if (purchase.getPurchaseState() != Purchase.PurchaseState.PURCHASED) continue;
            if (!verified(purchase)) {
                if (completeList) events.send("owned", "0");
                status("購入記録の署名を確認できません。復元をお試しください");
                return;
            }
            events.send("owned", "1");
            status("サポーターテーマの所有を確認しました");
            if (!purchase.isAcknowledged()) acknowledge(purchase.getPurchaseToken());
            return;
        }
        if (completeList) events.send("owned", "0");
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
        client.acknowledgePurchase(AcknowledgePurchaseParams.newBuilder().setPurchaseToken(token).build(),
            result -> activity.runOnUiThread(() -> {
                acknowledging.remove(token);
                if (!ok(result)) status("購入確認の送信待ちです。接続後に復元してください");
            }));
    }

    void close() {
        ++generation;
        if (client != null) client.endConnection();
        client = null;
    }
}
