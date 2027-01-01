// What the game asks of the web page around it: keeping the trained player, and which extra keys a phone shows.
mergeInto(LibraryManager.library, {
  PageSave: function (key, text) {
    try { localStorage.setItem(UTF8ToString(key), UTF8ToString(text)); } catch (e) { /* no storage: it does not survive a reload */ }
  },
  PageLoad: function (key) {
    var text = '';
    try { text = localStorage.getItem(UTF8ToString(key)) || ''; } catch (e) { /* the same */ }
    var size = lengthBytesUTF8(text) + 1;
    var at = _malloc(size);
    stringToUTF8(text, at, size);
    return at;
  },
  PageKeys: function (label, list) {
    if (!window.setTouchExtra) return;
    var text = UTF8ToString(list);
    window.setTouchExtra(text ? text.split('|').map(function (k) { return k.split('='); }) : [], UTF8ToString(label));
  }
});
