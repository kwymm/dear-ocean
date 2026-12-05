// Browser helpers for the WebGL build.
// Unity's InputField has no IME support on WebGL, so Korean cannot be typed into it.
// While a field is being edited we lay a real HTML text box over it; C# polls its value each frame.
mergeInto(LibraryManager.library, {
  DO_OpenTextInput: function (valuePtr, multiline, maxLength, x, y, w, h, fontSize) {
    if (!Module.doInputs) Module.doInputs = { next: 1, items: {} };
    var canvas = Module.canvas;
    var r = canvas.getBoundingClientRect();
    var sx = r.width / canvas.width, sy = r.height / canvas.height;
    var el = document.createElement(multiline ? 'textarea' : 'input');
    el.value = UTF8ToString(valuePtr);
    if (maxLength > 0) el.maxLength = maxLength;
    var s = el.style;
    s.position = 'fixed';
    s.zIndex = '1000';
    s.boxSizing = 'border-box';
    s.left = (r.left + x * sx) + 'px';
    s.top = (r.top + (canvas.height - y - h) * sy) + 'px'; // Unity rects start bottom-left, CSS top-left
    s.width = (w * sx) + 'px';
    s.height = (h * sy) + 'px';
    s.fontSize = Math.max(16, fontSize * sy) + 'px'; // under 16px an iPhone zooms the page in when the box takes the focus
    s.padding = Math.max(4, fontSize * 0.6 * sy) + 'px';
    s.border = '2px solid #6FB3D6';
    s.borderRadius = Math.max(6, 16 * sy) + 'px';
    s.outline = 'none';
    s.resize = 'none';
    s.background = '#ffffff';
    s.color = '#5B4636';
    s.fontFamily = '"Noto Sans KR", "Apple SD Gothic Neo", "Malgun Gothic", sans-serif';
    s.lineHeight = '1.45';
    document.body.appendChild(el);
    var id = Module.doInputs.next++;
    var item = { el: el, open: true };
    Module.doInputs.items[id] = item;
    // A touch elsewhere in the game closes the box, as a click there does on a computer (by taking the focus).
    function outside(e) { if (e.target !== el) item.close(); }
    item.close = function () {
      if (!item.open) return;
      item.open = false;
      window.removeEventListener('touchstart', outside, true);
      if (el.parentNode) el.parentNode.removeChild(el);
    };
    el.addEventListener('blur', item.close);
    window.addEventListener('touchstart', outside, true);
    if (!multiline) {
      el.addEventListener('keydown', function (e) {
        if (e.key === 'Enter' && !e.isComposing) el.blur();
      });
    }
    if (matchMedia('(pointer: coarse)').matches) {
      // A phone opens its keyboard only for focus given inside a touch, and the box opens while the finger is still
      // down: focus it as the finger lifts, and keep that lift from becoming a click that gives the canvas the focus.
      window.addEventListener('touchend', function (e) {
        if (!item.open) return;
        e.preventDefault();
        el.focus();
      }, { capture: true, once: true, passive: false });
    } else {
      el.focus();
    }
    return id;
  },

  DO_TextInputValue: function (id) {
    var item = Module.doInputs && Module.doInputs.items[id];
    var str = item ? item.el.value : '';
    var size = lengthBytesUTF8(str) + 1;
    var buffer = _malloc(size);
    stringToUTF8(str, buffer, size);
    return buffer;
  },

  // 1 while the box is open. C# reads the value first, so the final text is never lost.
  DO_TextInputOpen: function (id) {
    var items = Module.doInputs && Module.doInputs.items;
    var item = items && items[id];
    if (!item) return 0;
    if (item.open) return 1;
    delete items[id];
    return 0;
  },

  DO_CloseTextInput: function (id) {
    var item = Module.doInputs && Module.doInputs.items[id];
    if (item) item.close();
  },

  // persistentDataPath lives in IndexedDB; flush after each save so a closed tab keeps the data.
  DO_SyncFs: function () {
    FS.syncfs(false, function (err) {
      if (err) console.warn('[DearOcean] could not persist save data', err);
    });
  }
});
