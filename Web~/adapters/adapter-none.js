// adapter-none: no portal (self hosting, itch.io). Ads resolve false, storage is localStorage (core default).
(function (root) {
  'use strict';

  function create() {
    return { id: 'none', features: [], init: function () { return Promise.resolve({}); } };
  }

  if (typeof module !== 'undefined' && module.exports) module.exports = { create: create };
  if (root && root.PSDK) root.PSDK.register(create(root));
})(typeof window !== 'undefined' ? window : globalThis);
