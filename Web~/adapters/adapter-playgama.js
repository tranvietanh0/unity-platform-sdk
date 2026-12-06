// adapter-playgama: Playgama Bridge (https://wiki.playgama.com/playgama/bridge-sdk/). Bridge is the global 'bridge'.
(function (root) {
  'use strict';

  var STORE_KEY = 'psdk';

  function create(g) {
    var ctx = null, current = null, started = false;

    function onAdState(kind, state) {
      if (!current || current.kind !== kind) return;
      if (state === 'opened') ctx.emit('mute', true, 'ad');
      if (state === 'rewarded') current.rewarded = true;
      if (state === 'closed' || state === 'failed') {
        var ok = state === 'failed' ? { outcome: 'notShown', reason: 'failed' }
          : (kind === 'rewarded' && !current.rewarded ? { outcome: 'notShown', reason: 'notRewarded' } : { outcome: 'shown' });
        var resolve = current.resolve;
        current = null;
        ctx.emit('mute', false, 'ad');
        resolve(ok);
      }
    }

    function show(kind, placement) {
      return new Promise(function (resolve) {
        current = { kind: kind, rewarded: false, resolve: resolve };
        var ad = g.bridge.advertisement;
        try {
          var p = kind === 'rewarded' ? ad.showRewarded(placement || undefined) : ad.showInterstitial(placement || undefined);
          // UNVERIFIED: the return value of show*() is not documented; a rejected promise is treated as a failed ad.
          if (p && typeof p.catch === 'function') p.catch(function () { onAdState(kind, 'failed'); });
        } catch (e) {
          ctx.log.error('[PSDK] Playgama show' + kind + ' threw', e);
          current = null;
          resolve({ outcome: 'notShown', reason: 'error' });
        }
      });
    }

    // A repeated game_ready is a rejected promise (docs): logged, never unhandled.
    function message(name) {
      return Promise.resolve(g.bridge.platform.sendMessage(name)).catch(function (e) { ctx.log.warn('[PSDK] Playgama message ' + name + ' rejected', e); });
    }

    return {
      id: 'playgama',
      features: ['interstitial', 'rewarded', 'cloudSave'],
      init: function (c) {
        ctx = c;
        // Bridge is the one portal SDK loaded synchronously (docs: first in head); waiting is harmless.
        return ctx.waitFor(function () { return g.bridge; }).then(function () { return g.bridge.initialize(); }).then(function () {
          var b = g.bridge;
          var ev = b.EVENT_NAME;
          b.advertisement.on(ev.INTERSTITIAL_STATE_CHANGED, function (s) { onAdState('interstitial', s); });
          b.advertisement.on(ev.REWARDED_STATE_CHANGED, function (s) { onAdState('rewarded', s); });
          // UNVERIFIED: value semantics. PAUSE_STATE_CHANGED is assumed to carry isPaused, AUDIO_STATE_CHANGED isAudioEnabled.
          b.platform.on(ev.PAUSE_STATE_CHANGED, function (paused) { ctx.emit('pause', !!paused); });
          b.platform.on(ev.AUDIO_STATE_CHANGED, function (enabled) { ctx.emit('mute', !enabled); });
          // Docs: start muted when the platform audio is off, then follow AUDIO_STATE_CHANGED.
          if (b.platform.isAudioEnabled === false) ctx.emit('mute', true);
          var device = b.device && b.device.type;
          return { language: b.platform.language, mobile: device === 'mobile' || device === 'tablet' };
        });
      },
      loadingStart: function () { message('in_game_loading_started'); },
      loadingProgress: function (p) { if (typeof g.bridge.setGameLoadingProgress === 'function') g.bridge.setGameLoadingProgress(Math.round(p * 100)); },
      loadingFinished: function () { message('in_game_loading_stopped'); message('game_ready'); },
      // Bridge has no gameplay start/stop; the nearest messages are level_started / level_resumed / level_paused.
      gameplayStart: function () { message(started ? 'level_resumed' : 'level_started'); started = true; },
      gameplayStop: function () { message('level_paused'); },
      interstitial: function (placement) { return show('interstitial', placement); },
      rewarded: function (placement) { return show('rewarded', placement); },
      storage: {
        load: function () {
          return g.bridge.storage.get([STORE_KEY]).then(function (data) {
            return data && data[0] ? JSON.parse(data[0]) : {};
          });
        },
        save: function (snapshot) { return g.bridge.storage.set([STORE_KEY], [JSON.stringify(snapshot)]); }
      }
    };
  }

  if (typeof module !== 'undefined' && module.exports) module.exports = { create: create };
  if (root && root.PSDK) root.PSDK.register(create(root));
})(typeof window !== 'undefined' ? window : globalThis);
