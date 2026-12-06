// adapter-gamemonetize: GameMonetize SDK (https://gamemonetize.com/sdk). Interstitial only: no rewarded API is documented.
(function (root) {
  'use strict';

  var START_GRACE_MS = 3000;

  function create(g) {
    var ctx = null, waiting = null;

    var paused = false;

    // Two documented-or-observed channels (onEvent and pauseGame/resumeGame); both feed the same idempotent switch.
    function setPaused(value) {
      if (paused === value) return;
      paused = value;
      ctx.emit('pause', value, 'ad'); ctx.emit('mute', value, 'ad');
      if (value && waiting) waiting.started = true;
      if (!value && waiting && waiting.started) waiting.finish({ outcome: 'shown' });
    }

    function onEvent(a) {
      if (!a || typeof a.name !== 'string') return;
      if (a.name === 'SDK_GAME_PAUSE') setPaused(true);
      else if (a.name === 'SDK_GAME_START') setPaused(false);
    }

    return {
      id: 'gamemonetize',
      features: ['interstitial'],
      init: function (c) {
        ctx = c;
        if (!ctx.config.gameId) throw new Error('GameMonetize needs a gameId (PlatformSdkSettings > portals)');
        g.SDK_OPTIONS = {
          gameId: ctx.config.gameId, onEvent: onEvent,
          // UNVERIFIED which channel is authoritative: the served script lists pauseGame/resumeGame, the docs list onEvent.
          pauseGame: function () { setPaused(true); }, resumeGame: function () { setPaused(false); }
        };
        return ctx.loadScript(ctx.config.sdkUrl).then(function () { return ctx.waitFor(function () { return g.sdk; }); }).then(function () { return {}; });
      },
      // UNVERIFIED: showBanner() return value is undocumented. The ad is treated as shown when SDK_GAME_PAUSE fires
      // within START_GRACE_MS and finished on the following SDK_GAME_START; no pause means no ad was shown.
      interstitial: function () {
        return new Promise(function (resolve) {
          var timer = ctx.setTimer(function () { if (waiting && !waiting.started) waiting.finish({ outcome: 'notShown', reason: 'noFill' }); }, START_GRACE_MS);
          waiting = { started: false, finish: function (ok) { ctx.clearTimer(timer); waiting = null; resolve(ok); } };
          g.sdk.showBanner();
        });
      }
    };
  }

  if (typeof module !== 'undefined' && module.exports) module.exports = { create: create };
  if (root && root.PSDK) root.PSDK.register(create(root));
})(typeof window !== 'undefined' ? window : globalThis);
