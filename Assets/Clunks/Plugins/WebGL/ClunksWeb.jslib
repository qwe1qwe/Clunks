// Browser-Hilfen für Clunks (nur im WebGL-Build aktiv).
mergeInto(LibraryManager.library, {
  // Bevorzugte Sprache des Browsers, z. B. "de-DE" oder "en-US"
  ClunksBrowserLang: function () {
    var s = "";
    try { s = (navigator.languages && navigator.languages[0]) || navigator.language || ""; } catch (e) {}
    var size = lengthBytesUTF8(s) + 1;
    var buf = _malloc(size);
    stringToUTF8(s, buf, size);
    return buf;
  },

  // ?join=CODE aus der Adresszeile entfernen (Streamer: Code nicht im Bild)
  ClunksClearQuery: function () {
    try {
      if (window.location.search) {
        window.history.replaceState(null, "", window.location.pathname + window.location.hash);
      }
    } catch (e) {}
  },

  // Text in die echte Zwischenablage des Browsers kopieren.
  // Unitys GUIUtility.systemCopyBuffer bleibt im Browser nur innerhalb von Unity.
  ClunksCopyText: function (ptr) {
    var text = UTF8ToString(ptr);
    function fallback() {
      var ta = document.createElement("textarea");
      ta.value = text;
      ta.setAttribute("readonly", "");
      ta.style.position = "fixed";
      ta.style.top = "-1000px";
      document.body.appendChild(ta);
      ta.select();
      try { document.execCommand("copy"); } catch (e) {}
      document.body.removeChild(ta);
      var c = document.getElementById("unity-canvas");
      if (c) c.focus();
    }
    try {
      if (navigator.clipboard && window.isSecureContext) {
        navigator.clipboard.writeText(text).catch(fallback);
      } else {
        fallback();
      }
    } catch (e) { fallback(); }
  }
});
