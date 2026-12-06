// adapter-crazygames: CrazyGames SDK v3 (https://docs.crazygames.com/sdk/game/ , /video-ads/ , /data/).
(function (root) {
  'use strict';

  var STORE_KEY = 'psdk'; // the data module cannot list keys, so the whole store is one JSON item

  function create(g) {
    var ctx = null;

    function sdk() { return g.CrazyGames.SDK; }

    // Vendor error code -> reason. Unknown codes are neither "skipped" nor "no fill": they stay 'unknown'.
    function errorReason(err) {
      switch (err && err.code) {
        case 'unfilled': return 'noFill';
        case 'adblock': return 'adblock';
        case 'adCooldown': return 'cooldown';
        case 'adsDisabled': case 'adsDisabledBasicLaunch': return 'notEnabled';
        default: return 'unknown';
      }
    }

    function request(type) {
      return new Promise(function (resolve) {
        var started = false;
        function done(result) { if (started) ctx.emit('mute', false, 'ad'); resolve(result); }
        sdk().ad.requestAd(type, {
          adStarted: function () { started = true; ctx.emit('mute', true, 'ad'); },
          adFinished: function () { done({ outcome: 'shown' }); },
          adError: function (err) { ctx.log.warn('[PSDK] CrazyGames ad error', err); done({ outcome: 'notShown', reason: errorReason(err) }); }
        });
      });
    }

    var adapter = {
      id: 'crazygames',
      features: ['interstitial', 'rewarded', 'happyTime', 'cloudSave'],
      init: function (c) {
        ctx = c;
        // The packaged page loads the SDK async (Unity download is not blocked): wait for the global.
        return ctx.waitFor(function () { return g.CrazyGames && g.CrazyGames.SDK; }).then(function () { return sdk().init(); }).then(function () {
          // The data module needs "Progress Save" enabled on the developer portal; otherwise it reports dataModuleDisabled.
          try { sdk().data.getItem(STORE_KEY); } catch (e) {
            ctx.log.error('[PSDK] CrazyGames data module unavailable (' + String((e && (e.code || e.message)) || e) + '); enable Progress Save on the portal. Falling back to localStorage.');
            adapter.storage = null;
          }
          return {};
        });
      },
      loadingStart: function () { sdk().game.loadingStart(); },
      loadingFinished: function () { sdk().game.loadingStop(); },
      gameplayStart: function () { sdk().game.gameplayStart(); },
      gameplayStop: function () { sdk().game.gameplayStop(); },
      happyTime: function () { sdk().game.happytime(); },
      interstitial: function () { return request('midgame'); },
      rewarded: function () { return request('rewarded'); },
      storage: {
        load: function () {
          var raw = sdk().data.getItem(STORE_KEY);
          return raw ? JSON.parse(raw) : {};
        },
        save: function (snapshot) {
          try { sdk().data.setItem(STORE_KEY, JSON.stringify(snapshot)); } catch (e) {
            // "Excedeed" is misspelled by CrazyGames itself; the code must be matched exactly.
            var code = String((e && (e.code || e.message)) || e);
            if (code.indexOf('dataLimitExcedeed') >= 0) ctx.log.error('[PSDK] CrazyGames data limit (about 1 MB) exceeded, progress is NOT saved');
            throw e;
          }
        }
      }
    };
    return adapter;
  }

  if (typeof module !== 'undefined' && module.exports) module.exports = { create: create };
  if (root && root.PSDK) root.PSDK.register(create(root));
})(typeof window !== 'undefined' ? window : globalThis);
