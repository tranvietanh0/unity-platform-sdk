// adapter-yandex: Yandex Games SDK (https://yandex.com/dev/games/doc/en/sdk/). /sdk.js is served by Yandex.
(function (root) {
  'use strict';

  var STORE_KEY = 'psdk';
  var SET_DATA_BUDGET = 90;
  var SET_DATA_WINDOW_MS = 5 * 60 * 1000;

  function create(g) {
    var ctx = null, ysdk = null;

    function showFullscreen() {
      return new Promise(function (resolve) {
        // UNVERIFIED: the wrapper key "callbacks" is from memory; the fetched doc lists only the callback names.
        ysdk.adv.showFullscreenAdv({ callbacks: {
          onOpen: function () { ctx.emit('mute', true); },
          onClose: function (wasShown) { ctx.emit('mute', false); resolve(wasShown ? { outcome: 'shown' } : { outcome: 'notShown', reason: 'cooldown' }); },
          onError: function (e) { ctx.log.warn('[PSDK] Yandex interstitial error', e); ctx.emit('mute', false); resolve({ outcome: 'notShown', reason: 'error' }); }
        } });
      });
    }

    function showRewarded() {
      return new Promise(function (resolve) {
        var rewarded = false;
        ysdk.adv.showRewardedVideo({ callbacks: {
          onOpen: function () { ctx.emit('mute', true); },
          onRewarded: function () { rewarded = true; },
          onClose: function () { ctx.emit('mute', false); resolve(rewarded ? { outcome: 'shown' } : { outcome: 'notShown', reason: 'notRewarded' }); },
          // onRewarded alone decides the reward: an onError after it must not take the reward away.
          onError: function (e) { ctx.log.warn('[PSDK] Yandex rewarded error', e); ctx.emit('mute', false); resolve(rewarded ? { outcome: 'shown' } : { outcome: 'notShown', reason: 'error' }); }
        } });
      });
    }

    // player.setData is limited to 100 calls per 5 minutes; stay at 90 and keep only the latest pending snapshot.
    function makeStorage(player) {
      var sent = [], pending = null, timer = null;
      function drain() {
        if (!pending) return undefined;
        var t = ctx.now();
        while (sent.length && t - sent[0] >= SET_DATA_WINDOW_MS) sent.shift();
        if (sent.length >= SET_DATA_BUDGET) {
          if (timer === null) timer = ctx.setTimer(function () { timer = null; drain(); }, sent[0] + SET_DATA_WINDOW_MS - t + 1);
          return undefined;
        }
        var data = {};
        data[STORE_KEY] = JSON.stringify(pending);
        pending = null;
        sent.push(t);
        return player.setData(data, false);
      }
      return {
        load: function () {
          return player.getData([STORE_KEY]).then(function (data) { return data && data[STORE_KEY] ? JSON.parse(data[STORE_KEY]) : {}; });
        },
        save: function (snapshot) { pending = snapshot; return drain(); }
      };
    }

    var adapter = {
      id: 'yandex',
      features: ['interstitial', 'rewarded', 'cloudSave'],
      storage: null,
      init: function (c) {
        ctx = c;
        return ctx.waitFor(function () { return g.YaGames; }).then(function () { return g.YaGames.init(); }).then(function (sdk) {
          ysdk = sdk;
          return Promise.resolve(ysdk.getPlayer()).then(function (player) { adapter.storage = makeStorage(player); }, function (e) {
            ctx.log.warn('[PSDK] Yandex getPlayer failed, using localStorage', e);
          });
        }).then(function () {
          var lang = ysdk.environment && ysdk.environment.i18n && ysdk.environment.i18n.lang;
          // UNVERIFIED: deviceInfo fields were not in the fetched docs; isMobile() is from memory.
          var mobile = ysdk.deviceInfo && typeof ysdk.deviceInfo.isMobile === 'function' ? ysdk.deviceInfo.isMobile() : undefined;
          return { language: lang, mobile: mobile };
        });
      },
      loadingFinished: function () { if (ysdk.features.LoadingAPI) ysdk.features.LoadingAPI.ready(); },
      gameplayStart: function () { if (ysdk.features.GameplayAPI) ysdk.features.GameplayAPI.start(); },
      gameplayStop: function () { if (ysdk.features.GameplayAPI) ysdk.features.GameplayAPI.stop(); },
      interstitial: showFullscreen,
      rewarded: showRewarded
    };
    return adapter;
  }

  if (typeof module !== 'undefined' && module.exports) module.exports = { create: create };
  if (root && root.PSDK) root.PSDK.register(create(root));
})(typeof window !== 'undefined' ? window : globalThis);
