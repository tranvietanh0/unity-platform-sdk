// adapter-poki: Poki SDK (https://developers.poki.com/guide/sdk-html5). Poki has no data module: storage stays localStorage.
(function (root) {
  'use strict';

  var QUOTA_BYTES = 1024 * 1024; // Poki mirrors localStorage up to about 1 MB and silently stops beyond it

  function create(g) {
    var ctx = null, adActive = false, queued = null;

    // Poki rule: no SDK events while an ad runs. A gameplay event requested then is held and replayed after the ad.
    function endAd() {
      adActive = false;
      var next = queued; queued = null;
      if (next) g.PokiSDK[next]();
    }

    function gameplay(method) {
      if (adActive) { queued = method; return; }
      g.PokiSDK[method]();
    }

    function breakWith(kind) {
      adActive = true; queued = null;
      var onStart = function () { ctx.emit('mute', true, 'ad'); };
      var run;
      try { run = kind === 'rewarded' ? g.PokiSDK.rewardedBreak(onStart) : g.PokiSDK.commercialBreak(onStart); } catch (e) { endAd(); ctx.emit('mute', false, 'ad'); return Promise.reject(e); }
      return run.then(function (result) {
        endAd();
        ctx.emit('mute', false, 'ad');
        // rewardedBreak resolves true only when the reward was earned. commercialBreak gives no impression signal
        // ("Not every commercialBreak() triggers an ad"), so its outcome is always 'undetermined' (public bool false).
        if (kind === 'rewarded') return result === true ? { outcome: 'shown' } : { outcome: 'notShown', reason: 'notRewarded' };
        return { outcome: 'undetermined', reason: 'noImpressionSignal' };
      }, function (e) { endAd(); ctx.emit('mute', false, 'ad'); throw e; });
    }

    return {
      id: 'poki',
      features: ['interstitial', 'rewarded'],
      init: function (c) {
        ctx = c;
        // The packaged page loads poki-sdk.js async so the Unity download is not blocked: wait for the global.
        return ctx.waitFor(function () { return g.PokiSDK; }).then(function () {
          // UNVERIFIED: the docs do not say how init() behaves under an ad blocker. Poki requires the game to
          // keep working, so a rejected init is logged and the game continues.
          var meta = { storageQuotaBytes: QUOTA_BYTES };
          return g.PokiSDK.init().then(function () { return meta; }, function (e) {
            ctx.log.warn('[PSDK] PokiSDK.init rejected (ad blocker?), continuing', e);
            return meta;
          });
        });
      },
      // UNVERIFIED: gameLoadingStart / gameLoadingProgress are not in the fetched docs, so only Finished is sent.
      loadingFinished: function () { g.PokiSDK.gameLoadingFinished(); },
      gameplayStart: function () { gameplay('gameplayStart'); },
      gameplayStop: function () { gameplay('gameplayStop'); },
      interstitial: function () { return breakWith('interstitial'); },
      rewarded: function () { return breakWith('rewarded'); }
    };
  }

  if (typeof module !== 'undefined' && module.exports) module.exports = { create: create };
  if (root && root.PSDK) root.PSDK.register(create(root));
})(typeof window !== 'undefined' ? window : globalThis);
