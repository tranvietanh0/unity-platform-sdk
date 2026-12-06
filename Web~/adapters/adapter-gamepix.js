// adapter-gamepix: GamePix JS SDK v3 (https://partners.gamepix.com/sdk/doc/javascript), manual lifecycle.
(function (root) {
  'use strict';

  function create(g) {
    var ctx = null;

    // "Not every interstitialAd() will trigger an ad" and success:false also covers an early skip, so both
    // interstitial answers are 'undetermined'. A rewarded success:true is the only earned reward.
    function ad(method) {
      return g.GamePix.ads[method]().then(function (r) {
        var ok = !!(r && r.success);
        if (method === 'interstitial') return { outcome: 'undetermined', reason: ok ? 'maybeNoAd' : 'noFillOrSkipped' };
        return ok ? { outcome: 'shown' } : { outcome: 'notShown', reason: 'notRewarded' };
      }, function (e) {
        ctx.log.warn('[PSDK] GamePix ' + method + ' failed', e); return { outcome: 'notShown', reason: 'error' };
      });
    }

    return {
      id: 'gamepix',
      features: ['interstitial', 'rewarded', 'happyTime'],
      init: function (c) {
        ctx = c;
        // Normally the packaged index.html already set GamePixConfig and loaded the SDK before the game bundle.
        var ready = Promise.resolve();
        if (!g.GamePix) {
          g.GamePixConfig = { lifecycle: 'manual' }; // must exist before the SDK script loads
          ready = ctx.loadScript(ctx.config.sdkUrl);
        }
        return ready.then(function () { return ctx.waitFor(function () { return g.GamePix; }); }).then(function () {
          // Handlers are idempotent (the SDK also calls them around its own ads) and the pause handler mutes.
          var paused = false;
          function set(value) { if (paused === value) return; paused = value; ctx.emit('pause', value, 'ad'); ctx.emit('mute', value, 'ad'); }
          g.GamePix.events.on('pause', function () { set(true); });
          g.GamePix.events.on('resume', function () { set(false); });
          return {};
        });
      },
      loadingProgress: function (p) { g.GamePix.lifecycle.loading(Math.round(p * 100)); },
      // Ads called before loaded() resolves return success:false, so the promise is surfaced to the core.
      loadingFinished: function () { return g.GamePix.lifecycle.loaded(); },
      gameplayStart: function () { g.GamePix.lifecycle.gameStart(); },
      // GamePix.gameStop() is documented only as a legacy call.
      gameplayStop: function () { if (typeof g.GamePix.gameStop === 'function') g.GamePix.gameStop(); },
      happyTime: function () { g.GamePix.happyMoment(); },
      interstitial: function () { return ad('interstitial'); },
      rewarded: function () { return ad('reward'); }
    };
  }

  if (typeof module !== 'undefined' && module.exports) module.exports = { create: create };
  if (root && root.PSDK) root.PSDK.register(create(root));
})(typeof window !== 'undefined' ? window : globalThis);
