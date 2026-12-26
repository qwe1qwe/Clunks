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

  // Eingabedialog für Handys: liegt oben, damit ihn die Bildschirmtastatur nicht verdeckt
  ClunksTextPrompt: function (goPtr, titlePtr, valuePtr, max, okPtr, cancelPtr) {
    var go = UTF8ToString(goPtr), title = UTF8ToString(titlePtr), value = UTF8ToString(valuePtr);
    var ok = UTF8ToString(okPtr), cancel = UTF8ToString(cancelPtr);
    var old = document.getElementById("clunks-prompt");
    if (old) old.remove();
    var back = document.createElement("div");
    back.id = "clunks-prompt";
    back.style.cssText = "position:fixed;inset:0;z-index:50;background:rgba(0,0,0,.55);display:flex;align-items:flex-start;justify-content:center;padding:10px;";
    var form = document.createElement("form");
    form.style.cssText = "display:flex;flex-wrap:wrap;gap:8px;align-items:center;width:min(640px,100%);background:#241a24;border-radius:10px;padding:12px;box-sizing:border-box;font:16px system-ui,sans-serif;color:#f0e6dc;";
    var label = document.createElement("label");
    label.textContent = title;
    label.style.cssText = "width:100%;";
    var input = document.createElement("input");
    input.type = "text";
    input.value = value;
    if (max > 0) input.maxLength = max;
    input.autocomplete = "off";
    input.setAttribute("autocorrect", "off");
    input.spellcheck = false;
    input.enterKeyHint = "done";
    input.style.cssText = "flex:1 1 180px;min-width:0;font-size:20px;padding:10px;border-radius:6px;border:1px solid #777;background:#100c12;color:#fff;";
    function button(text, type, bg) {
      var b = document.createElement("button");
      b.type = type;
      b.textContent = text;
      b.style.cssText = "font-size:18px;padding:11px 16px;border:0;border-radius:6px;color:#fff;background:" + bg + ";";
      return b;
    }
    var bOk = button(ok, "submit", "#c8701e"), bNo = button(cancel, "button", "#4a3740");
    form.append(label, input, bOk, bNo);
    back.appendChild(form);
    var done = false;
    function close(text) {
      if (done) return;
      done = true;
      input.blur();
      back.remove();
      if (text === null) SendMessage(go, "OnWebTextCancel", "");
      else SendMessage(go, "OnWebText", text);
      var c = document.getElementById("unity-canvas");
      if (c) c.focus();
    }
    form.addEventListener("submit", function (e) { e.preventDefault(); close(input.value); });
    bNo.addEventListener("click", function () { close(null); });
    // Tasten und Berührungen nicht ans Spiel weiterreichen
    ["keydown", "keyup", "keypress", "touchstart", "touchmove", "touchend", "mousedown", "mouseup"].forEach(function (n) {
      back.addEventListener(n, function (e) {
        e.stopPropagation();
        if (n === "keydown" && e.key === "Escape") close(null);
      });
    });
    document.body.appendChild(back);
    input.focus();
    input.select();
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
