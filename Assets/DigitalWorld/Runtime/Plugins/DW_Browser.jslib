// ブラウザ版だけの機能。Esc でマウスが外れても Unity の Cursor.lockState は変わらないので、ブラウザに直接聞く。
mergeInto(LibraryManager.library, {
  DW_IsPointerLocked: function () { return document.pointerLockElement ? 1 : 0; },
  DW_Copy: function (s) { if (navigator.clipboard) navigator.clipboard.writeText(UTF8ToString(s)).catch(function () {}); },
  // オンライン対戦の通信。届いたものを箱にためておき、ゲームが毎フレーム取り出す
  $DWS: { s: null, q: [] },
  DW_WsOpen__deps: ['$DWS'],
  DW_WsOpen: function (url) {
    if (DWS.s) { DWS.s.onmessage = null; try { DWS.s.close(); } catch (e) {} } DWS.q = [];
    try { var s = DWS.s = new WebSocket(UTF8ToString(url)); s.binaryType = 'arraybuffer'; s.onmessage = function (e) { if (DWS.s !== s) return; var t = typeof e.data === 'string'; DWS.q.push({ t: t, b: t ? new TextEncoder().encode(e.data) : new Uint8Array(e.data) }); }; } catch (e) { DWS.s = null; }
  },
  DW_WsState__deps: ['$DWS'], DW_WsState: function () { return DWS.s ? DWS.s.readyState : 3; },
  DW_WsNext__deps: ['$DWS'], DW_WsNext: function () { var m = DWS.q[0]; return m ? m.b.length * 2 + (m.t ? 1 : 0) : -1; },
  DW_WsTake__deps: ['$DWS'], DW_WsTake: function (p) { HEAPU8.set(DWS.q.shift().b, p); },
  DW_WsSend__deps: ['$DWS'], DW_WsSend: function (p, n, text) { if (!DWS.s || DWS.s.readyState !== 1) return; var b = HEAPU8.slice(p, p + n); DWS.s.send(text ? new TextDecoder().decode(b) : b); },
  DW_WsClose__deps: ['$DWS'], DW_WsClose: function () { if (DWS.s) { DWS.s.onmessage = null; try { DWS.s.close(); } catch (e) {} } DWS.s = null; DWS.q = []; }
});
