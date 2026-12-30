package com.evgeniusg.craftandroll.billing;

import android.os.Handler;
import android.os.Looper;
import android.app.Activity;
import com.unity3d.player.UnityPlayer;
import com.android.billingclient.api.*;
import com.google.android.gms.ads.*;
import com.google.android.gms.ads.interstitial.*;
import com.google.android.gms.ads.rewarded.*;
import com.google.android.ump.*;
import java.util.*;
import org.json.*;

/**
 * Native Play channel. Expose opaque, local grant IDs to Unity, never raw Play purchase tokens.
 * Product fulfillment is local. Add server verification before enabling real purchases.
 */
public final class Channel implements PurchasesUpdatedListener {
  private final Activity host;
  private final String receiver;
  private static final String REWARDED = "@CRAFT_REWARDED@";
  private static final String INTERSTITIAL = "@CRAFT_INTERSTITIAL@";
  private BillingClient billing;
  private volatile boolean closed = false;
  private boolean adsInit = false;
  private boolean noAds = false;
  private boolean reconciling = false;
  private ConsentInformation consent;
  private InterstitialAd interstitial;
  private RewardedAd rewarded;
  private final List<String> skus = Arrays.asList("no_ads", "gems_50", "gems_150");
  private final Map<String, ProductDetails> offers = new HashMap<>();
  private final Map<String, Purchase> awaiting = new HashMap<>();
  private final Set<String> inFlight = new HashSet<>();
  private final Handler ui = new Handler(Looper.getMainLooper());

  public Channel(Activity activity, String receiver) {
    this.host = activity;
    this.receiver = receiver;
  }

  private void send(Object... fields) {
    if (closed) return;
    try {
      JSONObject e = new JSONObject();
      for (int i = 0; i < fields.length; i += 2) e.put((String) fields[i], fields[i + 1]);
      UnityPlayer.UnitySendMessage(receiver, "StoreMessage", e.toString());
    } catch (JSONException ignored) {
    }
  }

  private void notice(String text) {
    send("kind", "message", "text", text);
  }

  private static boolean ok(BillingResult r) {
    return r.getResponseCode() == BillingClient.BillingResponseCode.OK;
  }

  public void post(String message) {
    if (message == null || message.length() > 1024 || closed) return;
    try {
      JSONObject json = new JSONObject(message);
      String cmd = json.optString("op"), sku = json.optString("sku"), key = json.optString("key");
      ui.post(
          () -> {
            if (closed) return;
            switch (cmd) {
              case "init":
                if (billing == null) {
                  connect();
                  consentFlow();
                }
                break;
              case "buy":
                if (skus.contains(sku)) buy(sku);
                break;
              case "confirm":
                confirm(sku, key);
                break;
              case "resume":
                resume();
                break;
              case "restore":
                if (billing != null && billing.isReady()) restore(true);
                else connect();
                break;
              case "privacy":
                if (consent != null
                    && consent.getPrivacyOptionsRequirementStatus()
                        == ConsentInformation.PrivacyOptionsRequirementStatus.REQUIRED)
                  UserMessagingPlatform.showPrivacyOptionsForm(
                      host,
                      err -> {
                        if (err != null) notice("Настройки пока недоступны");
                      });
                else notice("Дополнительных настроек сейчас нет");
                break;
              case "reward":
                ad(true);
                break;
              case "break":
                ad(false);
                break;
            }
          });
    } catch (JSONException ignored) {
    }
  }

  private void connect() {
    if (billing == null)
      billing =
          BillingClient.newBuilder(host)
              .setListener(this)
              .enablePendingPurchases(
                  PendingPurchasesParams.newBuilder().enableOneTimeProducts().build())
              .enableAutoServiceReconnection()
              .build();
    billing.startConnection(
        new BillingClientStateListener() {
          @Override
          public void onBillingSetupFinished(BillingResult r) {
            if (closed || !ok(r)) return;
            products();
            restore(false);
          }

          @Override
          public void onBillingServiceDisconnected() {}
        });
  }

  private void products() {
    List<QueryProductDetailsParams.Product> list = new ArrayList<>();
    for (String sku : skus)
      list.add(
          QueryProductDetailsParams.Product.newBuilder()
              .setProductId(sku)
              .setProductType(BillingClient.ProductType.INAPP)
              .build());
    billing.queryProductDetailsAsync(
        QueryProductDetailsParams.newBuilder().setProductList(list).build(),
        (result, details) ->
            ui.post(
                () -> {
                  if (closed || !ok(result)) return;
                  Map<String, String> prices = new HashMap<>();
                  for (ProductDetails p : details.getProductDetailsList()) {
                    ProductDetails.OneTimePurchaseOfferDetails offer =
                        p.getOneTimePurchaseOfferDetails();
                    if (offer != null) {
                      offers.put(p.getProductId(), p);
                      prices.put(p.getProductId(), offer.getFormattedPrice());
                    }
                  }
                  send("kind", "prices", "prices", new JSONObject(prices));
                }));
  }

  private void buy(String sku) {
    ProductDetails p = offers.get(sku);
    if (p == null || !billing.isReady()) {
      notice("Google Play пока недоступен");
      return;
    }
    BillingFlowParams.ProductDetailsParams item =
        BillingFlowParams.ProductDetailsParams.newBuilder().setProductDetails(p).build();
    BillingResult r =
        billing.launchBillingFlow(
            host,
            BillingFlowParams.newBuilder()
                .setProductDetailsParamsList(Collections.singletonList(item))
                .build());
    if (!ok(r)) notice("Не удалось открыть покупку");
  }

  void resume() {
    if (!closed && billing != null && billing.isReady() && !reconciling) restore(false);
  }

  private void restore(boolean announce) {
    if (reconciling) return;
    reconciling = true;
    billing.queryPurchasesAsync(
        QueryPurchasesParams.newBuilder().setProductType(BillingClient.ProductType.INAPP).build(),
        (result, list) ->
            ui.post(
                () -> {
                  if (closed) return;
                  reconciling = false;
                  if (!ok(result)) {
                    if (announce) notice("Проверка покупок недоступна");
                    return;
                  }
                  boolean owned = false;
                  for (Purchase p : list) {
                    if (p.getPurchaseState() == Purchase.PurchaseState.PURCHASED
                        && p.getProducts().contains("no_ads")) owned = true;
                    resolve(p);
                  }
                  boolean previouslyOwned = noAds;
                  noAds = owned;
                  if (noAds) {
                    interstitial = null;
                    rewarded = null;
                  } else if (previouslyOwned) loadAds();
                  send("kind", "status", "owned", owned);
                  if (announce) notice(owned ? "Покупка восстановлена" : "Покупки проверены");
                }));
  }

  @Override
  public void onPurchasesUpdated(BillingResult r, List<Purchase> list) {
    ui.post(
        () -> {
          if (closed) return;
          if (ok(r) && list != null) {
            for (Purchase p : list) resolve(p);
          } else if (r.getResponseCode() == BillingClient.BillingResponseCode.ITEM_ALREADY_OWNED)
            restore(true);
          else if (r.getResponseCode() != BillingClient.BillingResponseCode.USER_CANCELED)
            notice("Покупка не завершена");
        });
  }

  private void resolve(Purchase p) {
    if (p.getPurchaseState() != Purchase.PurchaseState.PURCHASED || p.getProducts().size() != 1)
      return;
    String sku = p.getProducts().get(0);
    if (!skus.contains(sku) || !host.getPackageName().equals(p.getPackageName())) return;
    String key =
        UUID.nameUUIDFromBytes(
                p.getPurchaseToken().getBytes(java.nio.charset.StandardCharsets.UTF_8))
            .toString();
    if ("no_ads".equals(sku)) {
      noAds = true;
      rewarded = null;
      interstitial = null;
    }
    awaiting.put(key, p);
    send("kind", "item", "sku", sku, "key", key);
  }

  // Acknowledge/consume only after Unity persists the grant to the on-device notebook.
  private void confirm(String sku, String key) {
    Purchase p = awaiting.get(key);
    if (p == null || !p.getProducts().contains(sku) || !inFlight.add(key)) return;
    String token = p.getPurchaseToken();
    if ("no_ads".equals(sku)) {
      if (p.isAcknowledged()) {
        awaiting.remove(key);
        inFlight.remove(key);
        return;
      }
      billing.acknowledgePurchase(
          AcknowledgePurchaseParams.newBuilder().setPurchaseToken(token).build(),
          r -> confirmed(key, r));
    } else
      billing.consumeAsync(
          ConsumeParams.newBuilder().setPurchaseToken(token).build(), (r, t) -> confirmed(key, r));
  }

  private void confirmed(String key, BillingResult result) {
    ui.post(
        () -> {
          inFlight.remove(key);
          if (ok(result)) awaiting.remove(key);
          else notice("Повторим подтверждение при входе");
        });
  }

  private void consentFlow() {
    consent = UserMessagingPlatform.getConsentInformation(host);
    consent.requestConsentInfoUpdate(
        host,
        new ConsentRequestParameters.Builder().setTagForUnderAgeOfConsent(true).build(),
        () -> UserMessagingPlatform.loadAndShowConsentFormIfRequired(host, err -> initializeAds()),
        err -> initializeAds());
  }

  private void initializeAds() {
    if (closed || adsInit || !consent.canRequestAds()) return;
    adsInit = true;
    MobileAds.setRequestConfiguration(
        new RequestConfiguration.Builder()
            .setTagForChildDirectedTreatment(
                RequestConfiguration.TAG_FOR_CHILD_DIRECTED_TREATMENT_TRUE)
            .setMaxAdContentRating(RequestConfiguration.MAX_AD_CONTENT_RATING_G)
            .build());
    MobileAds.initialize(host, status -> ui.post(this::loadAds));
  }

  private void loadAds() {
    if (closed || noAds || !adsInit || !consent.canRequestAds()) return;
    if (interstitial == null)
      InterstitialAd.load(
          host,
          INTERSTITIAL,
          new AdRequest.Builder().build(),
          new InterstitialAdLoadCallback() {
            @Override
            public void onAdLoaded(InterstitialAd ad) {
              if (!closed && !noAds) interstitial = ad;
            }
          });
    if (rewarded == null)
      RewardedAd.load(
          host,
          REWARDED,
          new AdRequest.Builder().build(),
          new RewardedAdLoadCallback() {
            @Override
            public void onAdLoaded(RewardedAd ad) {
              if (!closed && !noAds) rewarded = ad;
            }
          });
  }

  private void ad(boolean optIn) {
    if (noAds
        || !adsInit
        || !consent.canRequestAds()
        || (optIn ? rewarded == null : interstitial == null)) {
      if (optIn) notice("Сейчас нет доступного ролика");
      send("kind", "closed");
      loadAds();
      return;
    }
    FullScreenContentCallback cb =
        new FullScreenContentCallback() {
          @Override
          public void onAdDismissedFullScreenContent() {
            send("kind", "closed");
            loadAds();
          }

          @Override
          public void onAdFailedToShowFullScreenContent(AdError err) {
            send("kind", "closed");
            loadAds();
          }
        };
    if (optIn) {
      RewardedAd clip = rewarded;
      rewarded = null;
      clip.setFullScreenContentCallback(cb);
      clip.show(host, r -> send("kind", "reward"));
    } else {
      InterstitialAd clip = interstitial;
      interstitial = null;
      clip.setFullScreenContentCallback(cb);
      clip.show(host);
    }
  }

  public void close() {
    closed = true;
    ui.removeCallbacksAndMessages(null);
    ui.post(() -> {
      if (billing != null) billing.endConnection();
      awaiting.clear();
      offers.clear();
      inFlight.clear();
      rewarded = null;
      interstitial = null;
    });
  }
}
