// Generic bridge between C# (Platform) and window.PSDK (psdk-core.js). Portal-agnostic.
// No SendMessage, no GameObject lookups: results come back through function pointers.
var PlatformSdkLib = {
  $PSDKBridge: {
    resultCb: 0,
    eventCb: 0,

    // Copies a JS string into the wasm heap, calls cb(intArg, ptr), frees the buffer.
    // C# copies the string during the call, so freeing right after is safe.
    dispatch: function (cb, intArg, str) {
      var size = lengthBytesUTF8(str) + 1;
      var buf = _malloc(size);
      stringToUTF8(str, buf, size);
      try {
        {{{ makeDynCall('vii', 'cb') }}}(intArg, buf);
      } finally {
        _free(buf);
      }
    },

    // Returns a malloc'd UTF-8 copy of str, or 0 for null. C# must release it with PSDK_Free.
    allocString: function (str) {
      if (str === null || str === undefined) return 0;
      var size = lengthBytesUTF8(str) + 1;
      var buf = _malloc(size);
      stringToUTF8(str, buf, size);
      return buf;
    }
  },

  // Returns 1 when window.PSDK exists (psdk-core.js was loaded by the packaged index.html).
  PSDK_Init: function (resultCb, eventCb) {
    PSDKBridge.resultCb = resultCb;
    PSDKBridge.eventCb = eventCb;
    if (typeof window.PSDK === 'undefined') {
      console.error('[PSDK] window.PSDK is missing: build with "Tools/Platform SDK/Build & Package All" so psdk-core.js is injected');
      return 0;
    }
    window.PSDK.on(function (name, value) {
      PSDKBridge.dispatch(PSDKBridge.eventCb, 0, name + '\n' + JSON.stringify(value));
    });
    return 1;
  },

  // Async call. Answers via resultCb(reqId, '{"ok":bool,"v":"<json text>","error":"..."}').
  PSDK_Call: function (reqId, methodPtr, argsPtr) {
    var method, args;
    try {
      method = UTF8ToString(methodPtr);
      args = argsPtr ? JSON.parse(UTF8ToString(argsPtr)) : null;
    } catch (err) {
      // Never leave the C# request pending: an unanswered ad request would keep the game paused.
      console.error('[PSDK] bad arguments for ' + method, err);
      PSDKBridge.dispatch(PSDKBridge.resultCb, reqId, JSON.stringify({ ok: false, error: 'bad arguments: ' + ((err && err.message) || err) }));
      return;
    }
    window.PSDK.call(method, args).then(function (value) {
      PSDKBridge.dispatch(PSDKBridge.resultCb, reqId, JSON.stringify({ ok: true, v: JSON.stringify(value === undefined ? null : value) }));
    }, function (err) {
      console.error('[PSDK] call ' + method + ' failed', err);
      PSDKBridge.dispatch(PSDKBridge.resultCb, reqId, JSON.stringify({ ok: false, error: String((err && err.message) || err) }));
    });
  },

  // Sync call for storage/info. Returns a malloc'd string pointer or 0 (null).
  PSDK_CallSync: function (methodPtr, argsPtr) {
    var method = '';
    try {
      method = UTF8ToString(methodPtr);
      var args = argsPtr ? JSON.parse(UTF8ToString(argsPtr)) : null;
      return PSDKBridge.allocString(window.PSDK.callSync(method, args));
    } catch (err) {
      console.error('[PSDK] callSync ' + method + ' failed', err);
      return 0;
    }
  },

  PSDK_Free: function (ptr) {
    _free(ptr);
  }
};

autoAddDeps(PlatformSdkLib, '$PSDKBridge');
mergeInto(LibraryManager.library, PlatformSdkLib);
