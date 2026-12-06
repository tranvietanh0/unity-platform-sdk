// adapter-poki: Poki SDK (https://developers.poki.com/guide/sdk-html5). Poki has no data module: storage stays localStorage.
(function (root) {
  'use strict';

  function create(g) {
    var ctx = null, adActive = false;

    function breakWith(kind) {
      adActive = true;
      var onStart = function () { ctx.emit('mute', true); };
      var run = kind === 'rewarded' ? g.PokiSDK.rewardedBreak(onStart) : g.PokiSDK.commercialBreak(onStart);
      return run.then(function (result) {
        adActive = false;
        ctx.emit('mute', false);
        // rewardedBreak resolves true only when the reward was earned. commercialBreak gives no impression
        // signal ("Not every commercialBreak() triggers an ad"), so whether an ad ran is undetermined: the
        // interstitial outcome is always 'undetermined' (public bool false). The game must not depend on that value.
        return kind === 'rewarded' ? { outcome: result === true ? 'shown' : 'undetermined' } : { outcome: 'undetermined', reason: 'noImpressionSignal' };
      }, function (e) { adActive = false; ctx.emit('mute', false); throw e; });
    }

    return {
      id: 'poki',
      features: ['interstitial', 'rewarded'],
      init: function (c) {
        ctx = c;
        if (!g.PokiSDK) throw new Error('PokiSDK global missing (script blocked?)');
        // UNVERIFIED: the docs do not say how init() behaves under an ad blocker. Poki requires the game to
        // keep working, so a rejected init is logged and the game continues.
        // Poki has no cloud storage: progress stays in localStorage, which Poki mirrors up to about 1 MB.
        var meta = { storageQuotaBytes: 1024 * 1024 };
        return g.PokiSDK.init().then(function () { return meta; }, function (e) {
          ctx.log.warn('[PSDK] PokiSDK.init rejected (ad blocker?), continuing', e);
          return meta;
        });
      },
      // UNVERIFIED: gameLoadingStart / gameLoadingProgress are not in the fetched docs, so only Finished is sent.
      loadingFinished: function () { g.PokiSDK.gameLoadingFinished(); },
      // Poki rule: no SDK events while an ad runs. Gameplay events arriving then are dropped, not queued.
      gameplayStart: function () { if (adActive) return; g.PokiSDK.gameplayStart(); },
      gameplayStop: function () { if (adActive) return; g.PokiSDK.gameplayStop(); },
      interstitial: function () { return breakWith('interstitial'); },
      rewarded: function () { return breakWith('rewarded'); }
    };
  }

  if (typeof module !== 'undefined' && module.exports) module.exports = { create: create };
  if (root && root.PSDK) root.PSDK.register(create(root));
})(typeof window !== 'undefined' ? window : globalThis);
