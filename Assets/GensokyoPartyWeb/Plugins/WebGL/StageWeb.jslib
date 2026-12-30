mergeInto(LibraryManager.library, {
  StageWebGetToken: function () {
    var value = '';
    try { value = sessionStorage.getItem('gp-stage-web-seat') || ''; } catch (_) {}
    var size = lengthBytesUTF8(value) + 1;
    var pointer = _malloc(size);
    stringToUTF8(value, pointer, size);
    return pointer;
  },
  StageWebSaveToken: function (pointer) {
    try {
      var value = UTF8ToString(pointer);
      if (value) sessionStorage.setItem('gp-stage-web-seat', value);
      else sessionStorage.removeItem('gp-stage-web-seat');
    } catch (_) {}
  },
  StageWebPixelRatio: function () {
    return Module.canvas.width / Math.max(1, Module.canvas.getBoundingClientRect().width);
  },
  StageWebSafeTop: function () { return parseFloat(getComputedStyle(document.documentElement).getPropertyValue('--safe-top')) || 0; },
  StageWebSafeBottom: function () { return parseFloat(getComputedStyle(document.documentElement).getPropertyValue('--safe-bottom')) || 0; },
  StageWebReady: function () { document.documentElement.dataset.unityReady = 'true'; },
  StageWebProof: function (pointer) { window.gpStageProof = JSON.parse(UTF8ToString(pointer)); }
});
