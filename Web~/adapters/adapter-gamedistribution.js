// adapter-gamedistribution: GD HTML5 SDK (https://github.com/GameDistribution/GD-HTML5/wiki). Needs a gameId.
(function (root) {
  'use strict';

  function create(g) {
    var ctx = null, rewardWatched = false;

    function preload() {
      // preloadAd must name its format: without an argument the SDK warms the rewarded inventory.
      if (g.gdsdk && typeof g.gdsdk.preloadAd === 'function') {
        Promise.resolve(g.gdsdk.preloadAd('rewarded')).catch(function (e) { ctx.log.warn('[PSDK] GD preloadAd(rewarded) failed', e); });
      }
    }

    // GD passes an event OBJECT; matching String(event) would never see pause/resume/reward.
    function onEvent(event) {
      if (!event || typeof event.name !== 'string') return;
      switch (event.name) {
        case 'SDK_READY': preload(); break;
        case 'SDK_GAME_PAUSE': ctx.emit('pause', true, 'ad'); ctx.emit('mute', true, 'ad'); break;
        case 'SDK_GAME_START': ctx.emit('pause', false, 'ad'); ctx.emit('mute', false, 'ad'); break;
        case 'SDK_REWARDED_WATCH_COMPLETE': rewardWatched = true; break;
        case 'SDK_ERROR': ctx.log.error('[PSDK] GameDistribution SDK_ERROR', event); break;
        default: break;
      }
    }

    return {
      id: 'gamedistribution',
      features: ['interstitial', 'rewarded'],
      init: function (c) {
        ctx = c;
        if (!ctx.config.gameId) throw new Error('GameDistribution needs a gameId (PlatformSdkSettings > portals)');
        // Options (and so the pause handler) exist before the SDK script: a syndicated page can show a preroll at SDK_READY.
        // Local tests show no ads: open the page with ?psdk_debug=1 (advertisementSettings.debug) or call gdsdk.openConsole().
        // Rewarded must also be ticked for the game on the GameDistribution dashboard.
        g.GD_OPTIONS = { gameId: ctx.config.gameId, onEvent: onEvent, advertisementSettings: { debug: !!ctx.config.debug } };
        return ctx.loadScript(ctx.config.sdkUrl).then(function () { return ctx.waitFor(function () { return g.gdsdk; }); }).then(function () { return {}; });
      },
      // UNVERIFIED: showAd() resolve payload is undocumented. A resolved interstitial counts as shown, a rejection as not.
      interstitial: function () {
        return g.gdsdk.showAd().// "Ad process done" is not an impression (docs), so a resolve is undetermined.
        then(function () { return { outcome: 'undetermined', reason: 'noImpressionSignal' }; }, function (e) { ctx.log.warn('[PSDK] GD interstitial failed', e); return { outcome: 'notShown', reason: 'error' }; });
      },
      // Reward only when SDK_REWARDED_WATCH_COMPLETE arrived (wiki Rewarded-Ads: "don't give reward" on catch).
      rewarded: function () {
        rewardWatched = false;
        return g.gdsdk.showAd('rewarded').then(function () { preload(); return rewardWatched ? { outcome: 'shown' } : { outcome: 'notShown', reason: 'notRewarded' }; }, function (e) {
          ctx.log.warn('[PSDK] GD rewarded failed', e); return { outcome: 'notShown', reason: 'error' };
        });
      }
    };
  }

  if (typeof module !== 'undefined' && module.exports) module.exports = { create: create };
  if (root && root.PSDK) root.PSDK.register(create(root));
})(typeof window !== 'undefined' ? window : globalThis);
