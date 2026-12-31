// The browser side of Fuju.Web's platform: an Emscripten JavaScript library, linked into dotnet.native.js
// with --js-library (build/Fuju.Web.targets). C# calls these functions through [DllImport("fuju_web")]
// (src/Fuju.Web/Interop/Browser.cs) as direct WebAssembly imports, and the library calls back into C#
// through [UnmanagedCallersOnly] function pointers that C# hands over in fuju_web_init.
//
// Only numbers cross the boundary. Strings travel as UTF-16 in a scratch buffer that C# owns: C# passes
// (pointer, length) pairs; this library writes strings there and passes lengths back.
//
// Events never re-enter C#: a callback that would run while C# is already on the stack (a focus event
// raised by an element this library is moving, say) is queued and delivered in a microtask.

addToLibrary({
  $FujuWeb__deps: ['$UTF16ToString'],
  $FujuWeb: {
    callbacks: null,
    scratch: 0,
    scratchChars: 0,
    busy: 0,
    queue: [],
    flushScheduled: false,
    windows: new Map(),
    popups: new Map(),
    channel: null,
    pendingRead: -1,
    pendingReadType: 'text/plain', // what the pending read wants from the paste event; 'Files' is its files
    pendingReadCheck: false, // whether it only asks whether the type is there
    pasted: null, // what the last paste event carried, until the next key, click or write
    pendingCopy: null,
    pendingCopyHtml: null,
    keyDispatching: false,
    keyKeepsDefault: false,
    host: null,
    firstFrameReported: false,
    uriFrame: null,
    safeAreaProbe: null,
    externalImages: new Map(),
    nextExternalImageId: 1,

    ensureExternalImageRegistry() {
      if (globalThis.__fujuExternalImages) return globalThis.__fujuExternalImages;
      const registry = {
        register(source) {
          if (!source) return 0;
          const id = FujuWeb.nextExternalImageId++;
          FujuWeb.externalImages.set(id, source);
          return id;
        },
        get(id) {
          return FujuWeb.externalImages.get(id) || null;
        },
        unregister(id) {
          return FujuWeb.externalImages.delete(id);
        },
      };
      globalThis.__fujuExternalImages = registry;
      return registry;
    },

    getExternalImage(id) {
      return FujuWeb.externalImages.get(id) || null;
    },

    // Callback slots; the order matches Browser.Callbacks in C#.
    FRAME: 0, RESIZE: 1, POINTER: 2, WHEEL: 3, KEY: 4, TEXT: 5, FOCUS: 6, CLIPBOARD: 7, POSTED: 8,
    CONTEXT: 9, SCRATCH: 10, APPEARANCE: 11, FETCH: 12, IMAGE: 13, CLOSE_REQUESTED: 14,
    SAFE_AREA: 15, ACCESSIBILITY: 16, STATE: 17, FILE: 18, LIFECYCLE: 19, PINCH: 20, PERMISSION: 21, DROP: 22,

    call(slot, ...args) {
      return FujuWeb.callbacks[slot](...args);
    },

    // Runs fn now unless C# is on the stack, in which case it runs in a microtask, in order.
    deliver(fn) {
      if (FujuWeb.busy > 0) {
        FujuWeb.queue.push(fn);
        FujuWeb.scheduleFlush();
        return undefined;
      }
      FujuWeb.busy++;
      try {
        return fn();
      } finally {
        FujuWeb.busy--;
        if (FujuWeb.busy === 0 && FujuWeb.queue.length > 0) FujuWeb.scheduleFlush();
      }
    },

    scheduleFlush() {
      if (FujuWeb.flushScheduled) return;
      FujuWeb.flushScheduled = true;
      queueMicrotask(() => {
        FujuWeb.flushScheduled = false;
        while (FujuWeb.queue.length > 0 && FujuWeb.busy === 0) FujuWeb.deliver(FujuWeb.queue.shift());
      });
    },

    // Brackets a call from C# that changes the page: events it raises synchronously are queued.
    guard(fn) {
      FujuWeb.busy++;
      try {
        return fn();
      } finally {
        FujuWeb.busy--;
        if (FujuWeb.busy === 0 && FujuWeb.queue.length > 0) FujuWeb.scheduleFlush();
      }
    },

    // Writes strings into C#'s scratch buffer back to back; returns false if C# could not make room.
    writeStrings(...strings) {
      let total = 0;
      for (const s of strings) total += s.length;
      if (total > FujuWeb.scratchChars) {
        const pointer = FujuWeb.call(FujuWeb.SCRATCH, total);
        if (!pointer) return false;
        FujuWeb.scratch = pointer;
        FujuWeb.scratchChars = total;
      }
      let index = FujuWeb.scratch >> 1;
      for (const s of strings) {
        for (let i = 0; i < s.length; i++) HEAPU16[index++] = s.charCodeAt(i);
      }
      return true;
    },

    // Copies a Uint8Array into C#'s scratch buffer; returns false if C# could not grow it.
    writeBytes(bytes) {
      const neededChars = (bytes.length + 1) >> 1;
      if (neededChars > FujuWeb.scratchChars) {
        const pointer = FujuWeb.call(FujuWeb.SCRATCH, neededChars);
        if (!pointer) return false;
        FujuWeb.scratch = pointer;
        FujuWeb.scratchChars = neededChars;
      }
      if (bytes.length > 0) HEAPU8.set(bytes, FujuWeb.scratch);
      return true;
    },

    bytesToBase64(bytes) {
      let binary = '';
      const chunk = 0x8000;
      for (let i = 0; i < bytes.length; i += chunk)
        binary += String.fromCharCode.apply(null, bytes.subarray(i, i + chunk));
      return btoa(binary);
    },

    base64ToBytes(text) {
      const binary = atob(text);
      const bytes = new Uint8Array(binary.length);
      for (let i = 0; i < binary.length; i++) bytes[i] = binary.charCodeAt(i);
      return bytes;
    },

    async blobToPng(blob, type) {
      if (type === 'image/png') return new Uint8Array(await blob.arrayBuffer());
      const bitmap = await createImageBitmap(blob, { imageOrientation: 'from-image' });
      try {
        const canvas = document.createElement('canvas');
        canvas.width = bitmap.width;
        canvas.height = bitmap.height;
        const ctx = canvas.getContext('2d');
        if (!ctx) throw new Error('Canvas 2D context is unavailable.');
        ctx.drawImage(bitmap, 0, 0);
        const png = await new Promise((resolve, reject) => canvas.toBlob(
          (result) => result ? resolve(result) : reject(new Error('Could not encode PNG.')), 'image/png'));
        return new Uint8Array(await png.arrayBuffer());
      } finally {
        bitmap.close();
      }
    },

    sniffImageMime(bytes) {
      if (bytes.length >= 3 && bytes[0] === 0xff && bytes[1] === 0xd8 && bytes[2] === 0xff) return 'image/jpeg';
      if (bytes.length >= 8 && bytes[0] === 0x89 && bytes[1] === 0x50 && bytes[2] === 0x4e && bytes[3] === 0x47) return 'image/png';
      if (bytes.length >= 6 && bytes[0] === 0x47 && bytes[1] === 0x49 && bytes[2] === 0x46 && bytes[3] === 0x38) return 'image/gif';
      if (bytes.length >= 12 && bytes[0] === 0x52 && bytes[1] === 0x49 && bytes[2] === 0x46 && bytes[3] === 0x46
          && bytes[8] === 0x57 && bytes[9] === 0x45 && bytes[10] === 0x42 && bytes[11] === 0x50) return 'image/webp';
      if (bytes.length >= 12 && bytes[4] === 0x66 && bytes[5] === 0x74 && bytes[6] === 0x79 && bytes[7] === 0x70) {
        const brand = String.fromCharCode(bytes[8], bytes[9], bytes[10], bytes[11]);
        if (brand === 'avif' || brand === 'avis') return 'image/avif';
      }
      if (bytes.length >= 2 && bytes[0] === 0x42 && bytes[1] === 0x4d) return 'image/bmp';
      if (bytes.length >= 4 && bytes[0] === 0x00 && bytes[1] === 0x00 && (bytes[2] === 0x01 || bytes[2] === 0x02) && bytes[3] === 0x00) return 'image/x-icon';
      return '';
    },

    imageCoverSize(w, h, desiredW, desiredH) {
      if (w <= 0 || h <= 0) return [1, 1];
      if (desiredW <= 0 && desiredH <= 0) return [w, h];
      const sw = desiredW > 0 ? desiredW / w : 0;
      const sh = desiredH > 0 ? desiredH / h : 0;
      const scale = Math.max(sw, sh);
      if (scale <= 0 || scale >= 0.999) return [w, h];
      return [
        Math.max(1, Math.min(w, Math.ceil(w * scale - 1e-6))),
        Math.max(1, Math.min(h, Math.ceil(h * scale - 1e-6))),
      ];
    },

    imageError(request, message) {
      const text = message ? String(message) : 'Image decode failed.';
      FujuWeb.deliver(() => {
        if (FujuWeb.writeStrings(text)) FujuWeb.call(FujuWeb.IMAGE, request, 0, text.length, 0, 0, 0, 0, 0);
        else FujuWeb.call(FujuWeb.IMAGE, request, 0, 0, 0, 0, 0, 0, 0);
      });
    },

    imageCanvasPixels(source, width, height) {
      const canvas = document.createElement('canvas');
      canvas.width = width;
      canvas.height = height;
      const ctx = canvas.getContext('2d', { willReadFrequently: true });
      if (!ctx) throw new Error('Canvas 2D context is unavailable.');
      ctx.drawImage(source, 0, 0, width, height);
      const data = ctx.getImageData(0, 0, width, height).data;
      return new Uint8Array(data.buffer, data.byteOffset, data.byteLength);
    },

    async decodeImage(request, bytes, wantPixels, desiredW, desiredH) {
      const mime = FujuWeb.sniffImageMime(bytes);
      const canUseImageDecoder = typeof ImageDecoder === 'function'
        && (mime === 'image/gif' || mime === 'image/webp' || mime === 'image/avif')
        && await ImageDecoder.isTypeSupported(mime).catch(() => false);

      if (canUseImageDecoder) {
        let decoder = null;
        try {
          decoder = new ImageDecoder({ data: bytes, type: mime, preferAnimation: true });
          await decoder.tracks.ready;
          const track = decoder.tracks.selectedTrack;
          if (!track) throw new Error('The image has no decodable track.');
          const frameCount = Math.max(1, track.frameCount | 0);
          const animated = track.animated || frameCount > 1;
          const first = await decoder.decode({ frameIndex: 0, completeFramesOnly: true });
          let intrinsicW = 0;
          let intrinsicH = 0;
          try {
            intrinsicW = first.image.displayWidth || first.image.codedWidth || 0;
            intrinsicH = first.image.displayHeight || first.image.codedHeight || 0;
            if (intrinsicW <= 0 || intrinsicH <= 0) throw new Error('The image has no size.');
            if (!wantPixels) {
              FujuWeb.deliver(() => FujuWeb.call(FujuWeb.IMAGE, request, 1, intrinsicW, intrinsicH, animated ? 1 : 0, 0, 0, 0));
              return;
            }
            const [targetW, targetH] = FujuWeb.imageCoverSize(intrinsicW, intrinsicH, desiredW, desiredH);
            const rawLoops = track.repetitionCount;
            const loopCount = !animated ? 1 : (!Number.isFinite(rawLoops) ? 0 : Math.max(1, Math.round(rawLoops) + 1));
            FujuWeb.deliver(() => FujuWeb.call(FujuWeb.IMAGE, request, 2, targetW, targetH, intrinsicW, intrinsicH, frameCount, loopCount));

            for (let i = 0; i < frameCount; i++) {
              const res = i === 0 ? first : await decoder.decode({ frameIndex: i, completeFramesOnly: true });
              try {
                const pixels = FujuWeb.imageCanvasPixels(res.image, targetW, targetH);
                const durationMs = animated ? Math.max(0, Math.round((res.image.duration || 0) / 1000)) : 0;
                FujuWeb.deliver(() => {
                  if (!FujuWeb.writeBytes(pixels)) {
                    FujuWeb.call(FujuWeb.IMAGE, request, 0, 0, 0, 0, 0, 0, 0);
                    return;
                  }
                  FujuWeb.call(FujuWeb.IMAGE, request, 3, i, durationMs, pixels.length, 0, 0, 0);
                });
              } finally {
                if (i !== 0 && res.image) res.image.close();
              }
            }
            FujuWeb.deliver(() => FujuWeb.call(FujuWeb.IMAGE, request, 4, 0, 0, 0, 0, 0, 0));
          } finally {
            if (first.image) first.image.close();
          }
          return;
        } finally {
          if (decoder) decoder.close();
        }
      }

      const blob = mime ? new Blob([bytes], { type: mime }) : new Blob([bytes]);
      const bitmap = await createImageBitmap(blob, { imageOrientation: 'from-image', premultiplyAlpha: 'none' });
      try {
        const intrinsicW = bitmap.width | 0;
        const intrinsicH = bitmap.height | 0;
        if (intrinsicW <= 0 || intrinsicH <= 0) throw new Error('The image has no size.');
        if (!wantPixels) {
          FujuWeb.deliver(() => FujuWeb.call(FujuWeb.IMAGE, request, 1, intrinsicW, intrinsicH, 0, 0, 0, 0));
          return;
        }
        const [targetW, targetH] = FujuWeb.imageCoverSize(intrinsicW, intrinsicH, desiredW, desiredH);
        const pixels = FujuWeb.imageCanvasPixels(bitmap, targetW, targetH);
        FujuWeb.deliver(() => FujuWeb.call(FujuWeb.IMAGE, request, 2, targetW, targetH, intrinsicW, intrinsicH, 1, 1));
        FujuWeb.deliver(() => {
          if (!FujuWeb.writeBytes(pixels)) {
            FujuWeb.call(FujuWeb.IMAGE, request, 0, 0, 0, 0, 0, 0, 0);
            return;
          }
          FujuWeb.call(FujuWeb.IMAGE, request, 3, 0, 0, pixels.length, 0, 0, 0);
        });
        FujuWeb.deliver(() => FujuWeb.call(FujuWeb.IMAGE, request, 4, 0, 0, 0, 0, 0, 0));
      } finally {
        bitmap.close();
      }
    },

    // The 2D context that measures and draws text in the browser's fonts, set to a font. The canvas is in the page,
    // hidden, so that its lang attribute chooses regional forms (which Han glyphs) where the context has no lang.
    textCanvas: null,
    textFont: null,
    textContext(family, language, weight, italic, rtl, size) {
      if (!FujuWeb.textCanvas) {
        const canvas = document.createElement('canvas');
        canvas.width = canvas.height = 64;
        canvas.setAttribute('aria-hidden', 'true');
        canvas.style.cssText = 'position:fixed;left:0;top:0;width:1px;height:1px;visibility:hidden;pointer-events:none;';
        document.body.appendChild(canvas);
        FujuWeb.textCanvas = canvas.getContext('2d', { willReadFrequently: true });
      }
      const ctx = FujuWeb.textCanvas;
      const lang = language || navigator.language || '';
      const font = (italic ? 'italic ' : '') + weight + ' ' + size + 'px ' + (family ? JSON.stringify(family) + ', ' : '') + 'sans-serif';
      const key = font + '|' + lang + '|' + rtl;
      if (FujuWeb.textFont !== key) {
        FujuWeb.textFont = key;
        if (ctx.canvas.lang !== lang) ctx.canvas.lang = lang;
        if ('lang' in ctx) ctx.lang = lang;
        ctx.font = font;
        ctx.direction = rtl ? 'rtl' : 'ltr';
        ctx.textAlign = 'left';
        ctx.textBaseline = 'alphabetic';
        ctx.fillStyle = '#000';
      }
      return ctx;
    },

    text(pointer, length) {
      return length > 0 ? UTF16ToString(pointer, length * 2) : '';
    },

    hostElement() {
      if (FujuWeb.host) return FujuWeb.host;
      FujuWeb.host = document.getElementById('fuju') || document.querySelector('[data-fuju]') || document.body;
      return FujuWeb.host;
    },

    // The main window is full screen while the host element is the page's full-screen element.
    isFullScreen() {
      return (document.fullscreenElement || document.webkitFullscreenElement || null) === FujuWeb.hostElement();
    },

    // Where secondary windows and popups go: the body, or the host element while it is full screen, since only
    // the full-screen element's subtree is shown then.
    layer() {
      return FujuWeb.isFullScreen() ? FujuWeb.hostElement() : document.body;
    },

    // Reports a window's state (WindowState: 0 normal, 3 full screen) as it is, also after a request that changed
    // nothing (refused, or a state a page cannot have), so that the core does not keep the state it asked for.
    reportState(w) {
      if (!w || w.closed) return;
      const state = w.main && FujuWeb.isFullScreen() ? 3 : 0;
      FujuWeb.deliver(() => FujuWeb.call(FujuWeb.STATE, w.id, state));
    },

    onFullScreenChange() {
      const layer = FujuWeb.layer();
      for (const w of FujuWeb.windows.values()) {
        if (!w.main && w.element.parentNode !== layer) layer.appendChild(w.element);
      }
      for (const w of FujuWeb.windows.values()) {
        if (w.main) FujuWeb.reportState(w);
      }
    },

    modifiers(e) {
      let m = 0;
      if (e.shiftKey) m |= 1;
      if (e.ctrlKey) m |= 2;
      if (e.altKey) m |= 4;
      if (e.metaKey) m |= 8;
      if (e.getModifierState) {
        if (e.getModifierState('CapsLock')) m |= 256;
        if (e.getModifierState('NumLock')) m |= 512;
      }
      return m;
    },

    isApple() {
      const platform = (navigator.userAgentData && navigator.userAgentData.platform) || navigator.platform || '';
      return /mac|iphone|ipad|ipod/i.test(platform);
    },

    CURSORS: ['default', 'pointer', 'text', 'vertical-text', 'crosshair', 'grab', 'grabbing', 'not-allowed', 'copy',
      'alias', 'context-menu', 'help', 'wait', 'progress', 'move', 'ew-resize', 'ns-resize', 'nwse-resize', 'nesw-resize',
      'col-resize', 'row-resize', 'zoom-in', 'zoom-out', 'none'],

    // inputmode / enterkeyhint per TextInputPurpose: Text, MultilineText, Password, Number, Phone, Email, Url, Search.
    INPUT_MODES: ['text', 'text', 'text', 'decimal', 'tel', 'email', 'url', 'search'],

    createCanvas(w, canvasId) {
      const canvas = document.createElement('canvas');
      canvas.id = canvasId;
      canvas.setAttribute('aria-hidden', 'true');
      canvas.style.cssText = 'display:block;position:absolute;left:0;top:0;width:100%;height:100%;' +
        'touch-action:none;user-select:none;-webkit-user-select:none;outline:none;cursor:' + FujuWeb.CURSORS[w.cursor];
      w.element.insertBefore(canvas, w.element.firstChild);
      w.canvas = canvas;
      FujuWeb.attachCanvas(w);
      return canvas;
    },

    // Device pixels of the canvas's content box: devicePixelContentBoxSize where the browser has it (exact),
    // otherwise the CSS size times devicePixelRatio, rounded. An exact size is remembered with the CSS size and
    // ratio it belongs to, so that a measurement without an observer entry (a ratio or window change) keeps it
    // while neither has changed. An exact size more than a pixel away from the rounded one is not believed:
    // Firefox reports the unemulated size while devicePixelRatio is overridden by automation.
    measure(w, entry) {
      const rect = w.canvas.getBoundingClientRect();
      let cssWidth = rect.width, cssHeight = rect.height;
      if (entry && entry.contentBoxSize && entry.contentBoxSize[0]) {
        cssWidth = entry.contentBoxSize[0].inlineSize;
        cssHeight = entry.contentBoxSize[0].blockSize;
      }
      const dpr = window.devicePixelRatio || 1;
      let pxWidth = Math.round(cssWidth * dpr), pxHeight = Math.round(cssHeight * dpr);
      const exact = entry && entry.devicePixelContentBoxSize && entry.devicePixelContentBoxSize[0];
      if (exact && Math.abs(exact.inlineSize - pxWidth) <= 1 && Math.abs(exact.blockSize - pxHeight) <= 1) {
        pxWidth = exact.inlineSize;
        pxHeight = exact.blockSize;
        w.exact = { cssWidth, cssHeight, dpr, pxWidth, pxHeight };
      } else if (!entry && w.exact && w.exact.cssWidth === cssWidth && w.exact.cssHeight === cssHeight && w.exact.dpr === dpr) {
        pxWidth = w.exact.pxWidth;
        pxHeight = w.exact.pxHeight;
      }
      return { cssWidth, cssHeight, pxWidth, pxHeight, dpr };
    },

    applySize(w, m) {
      if (w.canvas.width !== m.pxWidth) w.canvas.width = m.pxWidth;
      if (w.canvas.height !== m.pxHeight) w.canvas.height = m.pxHeight;
      w.metrics = m;
    },

    onResize(w, entry) {
      if (w.closed) return;
      const m = FujuWeb.measure(w, entry);
      const old = w.metrics;
      if (old && old.cssWidth === m.cssWidth && old.cssHeight === m.cssHeight && old.pxWidth === m.pxWidth &&
          old.pxHeight === m.pxHeight && old.dpr === m.dpr) return;
      FujuWeb.applySize(w, m);
      FujuWeb.deliver(() => FujuWeb.call(FujuWeb.RESIZE, w.id, m.cssWidth, m.cssHeight, m.pxWidth, m.pxHeight, m.dpr));
      // Setting a canvas's size clears it, and this callback runs after this frame's animation callbacks:
      // a frame the core asked for is drawn now, so a live resize never shows an empty canvas.
      if (w.frameRequested && !w.closed) {
        cancelAnimationFrame(w.frameHandle);
        FujuWeb.runFrame(w, performance.now());
      }
    },

    watchScale(w) {
      // Fires when devicePixelRatio changes (zoom, moving to another display). ResizeObserver reports the
      // new device-pixel size as well where it supports devicePixelContentBoxSize; this covers the rest.
      if (w.scaleQuery) w.scaleQuery.removeEventListener('change', w.onScale);
      w.scaleQuery = matchMedia('(resolution: ' + (window.devicePixelRatio || 1) + 'dppx)');
      w.onScale = () => { FujuWeb.onResize(w, null); FujuWeb.watchScale(w); };
      w.scaleQuery.addEventListener('change', w.onScale);
    },

    runFrame(w, time) {
      w.frameRequested = false;
      w.frameHandle = 0;
      if (w.closed) return;
      FujuWeb.deliver(() => FujuWeb.call(FujuWeb.FRAME, w.id, time));
      if (!FujuWeb.firstFrameReported) {
        FujuWeb.firstFrameReported = true;
        const host = FujuWeb.hostElement();
        host.removeAttribute('data-fuju-loading');
        host.dispatchEvent(new CustomEvent('fuju:first-frame', { bubbles: true, detail: { time: performance.now() } }));
      }
    },

    position(w, e) {
      const rect = w.canvas.getBoundingClientRect();
      return [e.clientX - rect.left, e.clientY - rect.top];
    },

    // When an event happened, in milliseconds on the clock of performance.now() and of a frame's time, or 0 where the
    // browser does not say on that clock (an event made by a script, an old engine's time since 1970).
    time(e) {
      const t = e.timeStamp;
      return t > 0 && t <= performance.now() ? t : 0;
    },

    pointer(w, e, kind, button, clicks) {
      const [x, y] = FujuWeb.position(w, e);
      const type = e.pointerType === 'touch' ? 1 : e.pointerType === 'pen' ? 2 : 0;
      const id = type === 0 ? 0 : e.pointerId >>> 0;
      FujuWeb.deliver(() => FujuWeb.call(FujuWeb.POINTER, w.id, kind, id, type, button, clicks, x, y, FujuWeb.modifiers(e), FujuWeb.time(e)));
    },

    // When the last touch or pen press or release was, and whether a mouse press now is the compatibility event a
    // browser sends after one (at once in practice; a second is generous and loses only a real mouse press made
    // within it of a touch).
    touchAt: -Infinity,
    followsTouch() {
      return performance.now() - FujuWeb.touchAt < 1000;
    },

    // Pointer kinds and buttons as the C# enumerations number them.
    MOVE: 0, DOWN: 1, UP: 2, LEAVE: 3, CANCEL: 4,
    button(b) { return b === 0 ? 1 : b === 2 ? 2 : b === 1 ? 3 : -1; },

    attachCanvas(w) {
      const canvas = w.canvas;
      const on = (type, fn, options) => canvas.addEventListener(type, fn, options);

      // Mouse presses come from mousedown and mouseup, whose detail is the browser's click count (it follows
      // the system's double-click rules). Touch and pen presses come from pointer events, and C# counts them.
      on('mousedown', (e) => {
        e.preventDefault(); // keeps the focus in the text input element and stops text selection
        if (FujuWeb.followsTouch()) return;
        if (!w.isPopup) FujuWeb.focusInput(w);
        const b = FujuWeb.button(e.button);
        if (b > 0) FujuWeb.pointer(w, e, FujuWeb.DOWN, b, e.detail);
      });
      on('mouseup', (e) => {
        if (FujuWeb.followsTouch()) return;
        const b = FujuWeb.button(e.button);
        if (b > 0) FujuWeb.pointer(w, e, FujuWeb.UP, b, e.detail);
        if (!w.isPopup && w.textInput && w.textInput.active) FujuWeb.focusInput(w);
      });
      on('pointerdown', (e) => {
        FujuWeb.pasted = null;
        try { canvas.setPointerCapture(e.pointerId); } catch (_) { /* the pointer is already gone */ }
        if (e.pointerType === 'mouse') return;
        // Suppresses the compatibility mouse events (mousedown, mouseup) the browser would send after a touch or
        // pen press, which would arrive as a second press of the mouse. Safari on iOS sends them anyway, so
        // followsTouch drops them too.
        e.preventDefault();
        FujuWeb.touchAt = performance.now();
        if (e.pointerType === 'touch') w.fingers = (w.fingers || 0) + 1;
        if (!w.isPopup) FujuWeb.focusInput(w);
        const b = FujuWeb.button(e.button);
        if (b > 0) FujuWeb.pointer(w, e, FujuWeb.DOWN, b, 0);
      });
      on('pointerup', (e) => {
        if (e.pointerType === 'mouse') return;
        FujuWeb.touchAt = performance.now();
        if (e.pointerType === 'touch') w.fingers = Math.max(0, (w.fingers || 0) - 1);
        const b = FujuWeb.button(e.button);
        if (b > 0) FujuWeb.pointer(w, e, FujuWeb.UP, b, 0);
        if (w.isPopup || !w.textInput || !w.textInput.active) return;
        // A touch keyboard opens only when an element gains focus during a gesture, not when the element that
        // has it becomes editable, so one focused while read-only is focused again.
        const focused = document.activeElement;
        if (FujuWeb.isTextElement(w, focused) && w.focusedReadOnly) focused.blur();
        FujuWeb.focusInput(w);
      });
      on('pointermove', (e) => {
        // A move with a button is a chorded press or release on touch and pen; mice report those through
        // mousedown and mouseup.
        if (e.button >= 0 && e.pointerType !== 'mouse') {
          const b = FujuWeb.button(e.button);
          if (b > 0) FujuWeb.pointer(w, e, (e.buttons & (1 << e.button)) ? FujuWeb.DOWN : FujuWeb.UP, b, 0);
          return;
        }
        FujuWeb.pointer(w, e, FujuWeb.MOVE, 0, 0);
      });
      on('pointercancel', (e) => {
        if (e.pointerType === 'touch') w.fingers = Math.max(0, (w.fingers || 0) - 1);
        FujuWeb.pointer(w, e, FujuWeb.CANCEL, 0, 0);
      });
      // Safari's pinch and rotation on a trackpad come as its gesture events (other browsers send only the pinch, as
      // the wheel with Control): passed on as the platform's pinch, its scale and its rotation (degrees clockwise)
      // since the gesture began. Fingers on a touch screen make gesture events too; the core pinches them from their
      // pointer events, so a gesture that begins while a finger is down is dropped. The phase: 0 started, 1 changed,
      // 2 ended.
      let gesturing = false;
      const gesture = (e, phase) => {
        const [x, y] = FujuWeb.position(w, e);
        const scale = e.scale > 0 ? e.scale : 1;
        const rotation = Number.isFinite(e.rotation) ? e.rotation : 0;
        FujuWeb.deliver(() => FujuWeb.call(FujuWeb.PINCH, w.id, phase, x, y, scale, rotation, FujuWeb.time(e)));
      };
      on('gesturestart', (e) => {
        e.preventDefault(); // the page must not zoom
        gesturing = !(w.fingers > 0);
        if (gesturing) gesture(e, 0);
      });
      on('gesturechange', (e) => {
        e.preventDefault();
        if (gesturing) gesture(e, 1);
      });
      on('gestureend', (e) => {
        e.preventDefault();
        if (gesturing) gesture(e, 2);
        gesturing = false;
      });
      on('pointerleave', (e) => FujuWeb.pointer(w, e, FujuWeb.LEAVE, 0, 0));
      on('contextmenu', (e) => e.preventDefault());
      on('wheel', (e) => {
        e.preventDefault(); // the canvas scrolls its own content; ctrl+wheel (a pinch) must not zoom the page
        const [x, y] = FujuWeb.position(w, e);
        // Chromium and WebKit report a wheel notch in pixel mode; their legacy wheelDelta is then a multiple
        // of 120, which a trackpad's continuous deltas almost never are.
        const legacy = e.wheelDeltaY !== undefined ? e.wheelDeltaY : 0;
        const legacyX = e.wheelDeltaX !== undefined ? e.wheelDeltaX : 0;
        const notched = e.deltaMode !== 0 || ((legacy !== 0 || legacyX !== 0) && legacy % 120 === 0 && legacyX % 120 === 0) ? 1 : 0;
        FujuWeb.deliver(() => FujuWeb.call(FujuWeb.WHEEL, w.id, x, y, e.deltaX, e.deltaY, e.deltaMode, notched, FujuWeb.modifiers(e), FujuWeb.time(e)));
      }, { passive: false });
      on('webglcontextlost', (e) => {
        e.preventDefault(); // without this the browser never restores the context
        FujuWeb.deliver(() => FujuWeb.call(FujuWeb.CONTEXT, w.id, 0));
      });
      on('webglcontextrestored', () => FujuWeb.deliver(() => FujuWeb.call(FujuWeb.CONTEXT, w.id, 1)));

      w.observer = new ResizeObserver((entries) => {
        for (const entry of entries) FujuWeb.onResize(w, entry);
      });
      try {
        w.observer.observe(canvas, { box: 'device-pixel-content-box' });
      } catch (_) {
        w.observer.observe(canvas);
      }
    },

    // Gives the browser's focus to the element that stands for the window's focused element (focusTarget).
    focusInput(w) {
      const target = FujuWeb.focusTarget(w);
      if (document.activeElement !== target) FujuWeb.focusElement(w, target);
    },

    // The element that has the browser's focus while the window has it: what assistive technologies see as focused
    // and where keys and text arrive. While text input is active, the focused element's mirror if it is a text field
    // of the same kind (a password field for a password), else the hidden input of the kind; otherwise the focused
    // element's mirror, the window's, or (without a mirror: accessibility off) the hidden input.
    focusTarget(w) {
      const focused = w.a11yFocused && w.a11yFocused.isConnected ? w.a11yFocused : null;
      if (w.textInput.active) {
        const password = w.textInput.purpose === 2;
        if (focused && focused.__fujuEditable && (focused.type === 'password') === password) return focused;
        return password ? w.password : w.input;
      }
      return focused || (w.a11yWindow && w.a11yWindow.isConnected ? w.a11yWindow : null) || w.input;
    },

    focusElement(w, element) {
      if (element.__fujuEditable) FujuWeb.textMode(w, element);
      FujuWeb.a11yFocusing = true;
      try {
        element.focus({ preventScroll: true });
      } finally {
        FujuWeb.a11yFocusing = false;
      }
      FujuWeb.exposeInputs(w);
    },

    // The touch keyboard a text field's mirror asks for: the purpose's while text input is active, none otherwise.
    textMode(w, input) {
      const active = w.textInput.active;
      const mode = active ? FujuWeb.INPUT_MODES[w.textInput.purpose] || 'text' : 'none';
      if (input.getAttribute('inputmode') !== mode) input.setAttribute('inputmode', mode);
      if (active && w.textInput.purpose === 7) input.setAttribute('enterkeyhint', 'search');
      else input.removeAttribute('enterkeyhint');
    },

    // An element text is typed into: a hidden input, or a text field's mirror.
    isTextElement(w, element) {
      return !!element && (element === w.input || element === w.password || (element.__fujuEditable === true && w.element.contains(element)));
    },

    // A hidden input is hidden from assistive technologies, but not while it has the focus (no mirror stands for the
    // focused element, or that mirror is not a text field): then it carries the focused element's name, or the
    // window's title.
    exposeInputs(w) {
      for (const input of [w.input, w.password]) {
        if (document.activeElement === input) {
          input.removeAttribute('aria-hidden');
          const focused = w.a11yFocused && w.a11yFocused.isConnected ? w.a11yFocused : null;
          const label = (focused && (focused.getAttribute('aria-label') || (focused.__fujuText && focused.__fujuText.data))) || (w.main ? document.title : w.element.getAttribute('aria-label')) || '';
          if (input.getAttribute('aria-label') !== label) input.setAttribute('aria-label', label);
        } else if (input.getAttribute('aria-hidden') !== 'true') {
          input.setAttribute('aria-hidden', 'true');
          input.removeAttribute('aria-label');
        }
      }
    },

    // The attributes of an element text is typed into.
    makeTextElement(element) {
      element.setAttribute('autocomplete', 'off');
      element.setAttribute('autocorrect', 'off');
      element.setAttribute('autocapitalize', 'off');
      element.setAttribute('spellcheck', 'false');
    },

    createInput(w, tag) {
      const input = document.createElement(tag);
      if (tag === 'input') input.type = 'password';
      FujuWeb.makeTextElement(input);
      input.setAttribute('aria-hidden', 'true');
      input.tabIndex = -1;
      input.readOnly = true;
      input.setAttribute('inputmode', 'none');
      // Invisible but present at the caret, so that an input method's candidate window opens next to it.
      // 16px avoids iOS zooming into a focused field.
      input.style.cssText = 'position:absolute;left:0;top:0;width:1px;height:1px;padding:0;margin:0;border:0;' +
        'outline:none;resize:none;overflow:hidden;opacity:0;color:transparent;background:transparent;' +
        'caret-color:transparent;font-size:16px;line-height:1;white-space:pre;z-index:-1;';
      w.element.appendChild(input);
      return input;
    },

    sendText(w, kind, text, start, length) {
      if (!FujuWeb.writeStrings(text)) return;
      FujuWeb.deliver(() => FujuWeb.call(FujuWeb.TEXT, w.id, kind, text.length, start, length));
    },

    // A composition is the part of the element's text between what was before the selection and what was after it
    // when it started (a hidden input is empty then).
    reportComposition(w, input) {
      if (!w.composing) return;
      const base = w.compositionBase || { before: 0, after: 0 };
      const value = input.value;
      const text = value.slice(base.before, Math.max(base.before, value.length - base.after));
      const start = Math.max(0, (input.selectionStart || 0) - base.before);
      const length = Math.max(0, (input.selectionEnd || 0) - (input.selectionStart || 0));
      if (text === w.lastComposition && start === w.lastSelection && length === w.lastSelectionLength) return;
      w.lastComposition = text;
      w.lastSelection = start;
      w.lastSelectionLength = length;
      FujuWeb.sendText(w, 2, text, start, length);
    },

    // An edit the browser made in a mirror, found by comparing its text with Fuju's: the range it replaced is selected
    // in Fuju and replaced by what took its place (or deleted).
    sendEdit(w, before, after) {
      if (before === after) return;
      let start = 0;
      while (start < before.length && start < after.length && before[start] === after[start]) start++;
      let tail = 0;
      while (tail < before.length - start && tail < after.length - start &&
        before[before.length - 1 - tail] === after[after.length - 1 - tail]) tail++;
      FujuWeb.sendText(w, 4, '', start, before.length - tail - start);
      const text = after.slice(start, after.length - tail);
      if (text) {
        FujuWeb.sendText(w, 0, text, 0, 0);
      } else {
        const k = { code: 'Delete', key: 'Delete', shiftKey: false, ctrlKey: false, altKey: false, metaKey: false, repeat: false };
        FujuWeb.key(w, k, 0);
        FujuWeb.key(w, k, 1);
      }
    },

    // Puts back what an element text is typed into holds: nothing for a hidden input, the field's text and selection for
    // a mirror (whatever was typed reaches the field through Fuju, and comes back with the mirror's next update).
    resetText(w, input) {
      if (input.__fujuEditable) {
        if (input.value !== input.__fujuValue) input.value = input.__fujuValue;
        FujuWeb.applySelection(w);
      } else {
        input.value = '';
      }
    },

    // The focused field's selection, from the core, on its mirror while the mirror holds the same text.
    applySelection(w) {
      const input = document.activeElement;
      const selection = w.selection;
      if (!input || !input.__fujuEditable || w.composing || !selection || selection.anchor < 0 || !w.textInput.active) return;
      if (input.value.length !== selection.length) return;
      const start = Math.min(selection.anchor, selection.caret), end = Math.max(selection.anchor, selection.caret);
      const direction = selection.anchor > selection.caret ? 'backward' : 'forward';
      if (input.selectionStart !== start || input.selectionEnd !== end || input.selectionDirection !== direction) {
        try { input.setSelectionRange(start, end, direction); } catch (_) { /* not a text field */ }
      }
    },

    // The focused field's mirror keeps the field's bounds (what assistive technologies show) and puts its content box,
    // where its caret is, at the core's caret, so that an input method's candidate window opens next to it.
    placeText(w) {
      const input = document.activeElement;
      const placed = w.placedText;
      if (placed && placed !== input) {
        placed.style.padding = '0';
        placed.style.lineHeight = '';
        w.placedText = null;
      }
      if (!input || !input.__fujuEditable || !w.textInput.active || !w.caret || !input.__fujuAbs) return;
      const [x, y, width, height] = input.__fujuAbs;
      const c = w.caret;
      const left = Math.min(Math.max(0, c.x - x), Math.max(0, width - 1));
      const top = Math.min(Math.max(0, c.y - y), Math.max(0, height - 1));
      const lineHeight = Math.max(1, Math.min(c.height, height - top));
      input.style.padding = top + 'px ' + Math.max(0, width - left - 1) + 'px ' + Math.max(0, height - top - lineHeight) + 'px ' + left + 'px';
      input.style.lineHeight = lineHeight + 'px';
      w.placedText = input;
    },

    // The window's keys, text and focus, from whichever of its elements has the focus: a hidden input or a mirror.
    attachInput(w) {
      const on = (type, fn) => w.element.addEventListener(type, fn);
      const onText = (type, fn) => on(type, (e) => { if (FujuWeb.isTextElement(w, e.target)) fn(e, e.target); });
      on('keydown', (e) => {
        if (e.isComposing || e.keyCode === 229) return; // the input method owns the key
        if (e.code === 'Backspace' || e.code === 'Delete') w.lastDeleteKeyAt = performance.now();
        FujuWeb.key(w, e, 0);
        FujuWeb.keepMirrorDefault(w, e);
      });
      on('keyup', (e) => {
        if (e.isComposing) return;
        FujuWeb.key(w, e, 1);
        FujuWeb.keepMirrorDefault(w, e);
      });
      onText('beforeinput', (e, input) => {
        if (!w.textInput.active || input !== FujuWeb.focusTarget(w)) { e.preventDefault(); return; }
        const type = e.inputType || '';
        if (e.isComposing || w.composing) return;
        if (type === 'deleteContentBackward' || type === 'deleteContentForward') {
          if (performance.now() - (w.lastDeleteKeyAt || 0) > 50) {
            e.preventDefault();
            const k = type === 'deleteContentForward' ? 'Delete' : 'Backspace';
            const synth = { code: k, key: k, shiftKey: false, ctrlKey: false, altKey: false, metaKey: false, repeat: false };
            FujuWeb.key(w, synth, 0);
            FujuWeb.key(w, synth, 1);
          }
        } else if (input.__fujuEditable && e.cancelable && (type === 'insertText' || type === 'insertLineBreak' || type === 'insertParagraph')) {
          // A mirror holds the field's text and Fuju's selection: what is typed goes to Fuju, and the mirror takes the
          // result from it. Other edits (a replacement, a cut) change the mirror and are read from it (input below).
          e.preventDefault();
          if (type === 'insertText') {
            if (e.data) FujuWeb.sendText(w, 0, e.data, 0, 0);
          } else if (w.textInput.purpose === 1) {
            FujuWeb.sendText(w, 0, '\n', 0, 0);
          }
        }
      });
      onText('input', (e, input) => {
        if (!w.textInput.active || input !== FujuWeb.focusTarget(w)) { FujuWeb.resetText(w, input); return; }
        if (e.isComposing || w.composing) { FujuWeb.reportComposition(w, input); return; }
        const type = e.inputType || '';
        if (type === 'insertCompositionText' || type === 'insertFromComposition' || w.compositionJustEnded) return;
        if (input.__fujuEditable) {
          FujuWeb.sendEdit(w, input.__fujuValue, input.value);
          FujuWeb.resetText(w, input);
          return;
        }
        if (type === 'insertText' || type === 'insertReplacementText') {
          const data = e.data !== null && e.data !== undefined ? e.data : input.__fujuEditable ? '' : input.value;
          if (data) FujuWeb.sendText(w, 0, data, 0, 0);
        } else if ((type === 'insertLineBreak' || type === 'insertParagraph') && w.textInput.purpose === 1) {
          FujuWeb.sendText(w, 0, '\n', 0, 0);
        }
        FujuWeb.resetText(w, input);
      });
      onText('compositionstart', (e, input) => {
        if (!w.textInput.active || w.discardComposition) return;
        w.composing = true;
        w.lastComposition = null;
        if (!input.__fujuEditable) input.value = '';
        const start = input.selectionStart || 0, end = input.selectionEnd || 0;
        w.compositionBase = { before: start, after: input.value.length - end };
        // A composition over text already there (a reconversion, a keyboard's word being corrected) replaces the
        // range the browser selected for it: Fuju selects that range first.
        const selection = w.selection;
        if (input.__fujuEditable && selection && selection.anchor >= 0 &&
            (Math.min(selection.anchor, selection.caret) !== start || Math.max(selection.anchor, selection.caret) !== end)) {
          FujuWeb.sendText(w, 4, '', start, end - start);
        }
        FujuWeb.sendText(w, 1, '', 0, 0);
      });
      // The element's value and selection change after compositionupdate: the input event that follows reports
      // the update. A later task reports what changed without an input event (the caret moving inside the
      // composition); reportComposition drops repeats.
      onText('compositionupdate', (e, input) => setTimeout(() => FujuWeb.reportComposition(w, input), 0));
      onText('compositionend', (e, input) => {
        if (!w.composing) return;
        w.composing = false;
        if (w.discardComposition) return;
        const data = e.data || '';
        if (data) FujuWeb.sendText(w, 0, data, 0, 0);
        FujuWeb.sendText(w, 3, '', 0, 0);
        w.compositionJustEnded = true;
        setTimeout(() => { w.compositionJustEnded = false; if (!w.composing) FujuWeb.resetText(w, input); }, 0);
      });
      on('focusin', (e) => {
        const target = e.target;
        w.focusedReadOnly = !!target.readOnly;
        // Focus an assistive technology moved to an element (not the one Fuju focused) is asked of Fuju.
        if (!FujuWeb.a11yFocusing && target.__fujuFocus && target !== w.a11yFocused) {
          FujuWeb.deliver(() => FujuWeb.call(FujuWeb.ACCESSIBILITY, w.id, target.__fujuLo, target.__fujuHi, 1, 0));
        }
        FujuWeb.setFocus(w, document.hasFocus());
        FujuWeb.exposeInputs(w);
        FujuWeb.placeText(w);
      });
      on('focusout', () => queueMicrotask(() => {
        if (!w.element.contains(document.activeElement)) FujuWeb.setFocus(w, false);
        FujuWeb.exposeInputs(w);
      }));
      on('paste', (e) => {
        e.preventDefault();
        FujuWeb.rememberPaste(e.clipboardData);
        if (FujuWeb.pendingRead >= 0) {
          const request = FujuWeb.pendingRead;
          const type = FujuWeb.pendingReadType, check = FujuWeb.pendingReadCheck;
          FujuWeb.pendingRead = -1;
          FujuWeb.pendingReadType = 'text/plain';
          FujuWeb.pendingReadCheck = false;
          FujuWeb.answerFromPaste(FujuWeb.pasted, request, type, check);
        } else if (w.textInput.active) {
          FujuWeb.sendText(w, 5, '', 0, 0); // a paste from the browser's own menu
        }
      });
    },

    // The browser gives a paste's data only during its event, and its files at no other time. A handler that waits for one
    // of them and then asks for another is answered from here.
    rememberPaste(data) {
      const formats = new Map();
      for (const type of data ? data.types : []) {
        if (type !== 'Files') formats.set(type, data.getData(type));
      }
      FujuWeb.pasted = { formats, files: data ? Array.from(data.files) : [] };
    },

    answerFromPaste({ formats, files }, request, type, check) {
      if (type === 'Files') FujuWeb.clipboardResult(request, 1, files.length ? FujuWeb.fileEntries(files) : '');
      else if (check) FujuWeb.clipboardResult(request, 1, formats.has(type) ? '1' : '');
      else FujuWeb.clipboardResult(request, 1, formats.get(type) || '');
    },

    // Answers a read from the paste just made, once C# has registered it. Returns whether there is one.
    readPaste(request, type, check) {
      const paste = FujuWeb.pasted;
      if (paste) queueMicrotask(() => FujuWeb.answerFromPaste(paste, request, type, check));
      return !!paste;
    },

    // The keys a mirror element would act on by itself (a button's click, a check box's toggle, a slider's step, the
    // page's scrolling) do nothing there even when Fuju leaves them: Fuju has had them, as from the hidden input.
    MIRROR_KEYS: ['Enter', ' ', 'Spacebar', 'ArrowUp', 'ArrowDown', 'ArrowLeft', 'ArrowRight', 'Home', 'End', 'PageUp', 'PageDown'],
    keepMirrorDefault(w, e) {
      if (!e.defaultPrevented && !FujuWeb.isTextElement(w, e.target) && FujuWeb.MIRROR_KEYS.includes(e.key)) e.preventDefault();
    },

    setFocus(w, focused) {
      if (w.closed || w.focused === focused) return;
      w.focused = focused;
      if (!focused && w.composing) w.composing = false; // the platform discards it; the core ends its own
      FujuWeb.deliver(() => FujuWeb.call(FujuWeb.FOCUS, w.id, focused ? 1 : 0));
    },

    key(w, e, up) {
      if (!up) FujuWeb.pasted = null;
      if (!FujuWeb.writeStrings(e.code || '', e.key || '')) return;
      FujuWeb.keyDispatching = true;
      FujuWeb.keyKeepsDefault = false;
      let handled = 0;
      try {
        handled = FujuWeb.deliver(() => FujuWeb.call(FujuWeb.KEY, w.id, up, (e.code || '').length, (e.key || '').length,
          FujuWeb.modifiers(e), e.repeat ? 1 : 0)) || 0;
      } finally {
        FujuWeb.keyDispatching = false;
      }
      // A key the core handled has no default action, unless the core asked for the clipboard while
      // handling it and only the browser's paste event can deliver it (no asynchronous clipboard API).
      if (handled && !FujuWeb.keyKeepsDefault) e.preventDefault();
      if (FujuWeb.pendingRead >= 0 && FujuWeb.keyKeepsDefault) {
        // The paste event, if the browser fires one for this key, comes in this task.
        const request = FujuWeb.pendingRead;
        setTimeout(() => {
          if (FujuWeb.pendingRead === request) {
            FujuWeb.pendingRead = -1;
            FujuWeb.pendingReadType = 'text/plain';
            FujuWeb.pendingReadCheck = false;
            FujuWeb.clipboardResult(request, 0, '');
          }
        }, 0);
      }
    },

    clipboardResult(request, status, text) {
      if (status === 1 && !FujuWeb.writeStrings(text)) status = 0;
      FujuWeb.deliver(() => FujuWeb.call(FujuWeb.CLIPBOARD, request, status, status === 1 ? text.length : 0));
    },

    // Start the write in the input handler. A synchronous exception and a rejected promise both mean refusal.
    writeClipboard(request, value, html) {
      FujuWeb.pasted = null;
      try {
        const clipboard = navigator.clipboard;
        let write;
        if (html !== null && clipboard && clipboard.write && globalThis.ClipboardItem) {
          const item = new ClipboardItem({
            'text/plain': new Blob([value], { type: 'text/plain' }),
            'text/html': new Blob([html], { type: 'text/html' }),
          });
          write = clipboard.write([item]);
        } else if (clipboard && clipboard.writeText) {
          write = clipboard.writeText(value);
        } else {
          return FujuWeb.copyCommand(value, html);
        }
        write.then(() => FujuWeb.clipboardResult(request, 2, ''), () => FujuWeb.clipboardResult(request, 0, ''));
        return 0;
      } catch (_) {
        return -1;
      }
    },

    // Without the asynchronous clipboard (plain HTTP): a copy command, allowed while handling user input, raises a
    // copy event whose handler puts the text, and the HTML if there is any, on the clipboard.
    copyCommand(value, html) {
      FujuWeb.pendingCopy = value;
      FujuWeb.pendingCopyHtml = html;
      try {
        // The command may succeed without our handler receiving the event.
        return document.execCommand('copy') && FujuWeb.pendingCopy === null ? 1 : -1;
      } finally {
        FujuWeb.pendingCopy = null;
        FujuWeb.pendingCopyHtml = null;
      }
    },

    measureInsets() {
      if (!FujuWeb.safeAreaProbe) {
        const p = document.createElement('div');
        p.setAttribute('aria-hidden', 'true');
        p.style.cssText = 'position:fixed;left:0;top:0;width:0;height:0;visibility:hidden;pointer-events:none;' +
          'padding:env(safe-area-inset-top,0px) env(safe-area-inset-right,0px) env(safe-area-inset-bottom,0px) env(safe-area-inset-left,0px);';
        FujuWeb.safeAreaProbe = p;
      }
      const probe = FujuWeb.safeAreaProbe;
      if (!probe.isConnected && document.body) document.body.appendChild(probe);
      let st = 0, sr = 0, sb = 0, sl = 0;
      if (probe.isConnected) {
        const cs = getComputedStyle(probe);
        st = parseFloat(cs.paddingTop) || 0;
        sr = parseFloat(cs.paddingRight) || 0;
        sb = parseFloat(cs.paddingBottom) || 0;
        sl = parseFloat(cs.paddingLeft) || 0;
      }
      let kb = 0;
      const vv = window.visualViewport;
      if (vv) kb = Math.max(0, Math.round(window.innerHeight - (vv.height + vv.offsetTop)));
      return { st, sr, sb, sl, kt: 0, kr: 0, kb, kl: 0 };
    },

    pushInsetsForWindow(w) {
      if (!w || w.closed || w.isPopup) return;
      const ins = FujuWeb.measureInsets();
      const prev = w.lastInsets;
      if (prev && prev.st === ins.st && prev.sr === ins.sr && prev.sb === ins.sb && prev.sl === ins.sl && prev.kb === ins.kb) return;
      w.lastInsets = ins;
      FujuWeb.deliver(() => FujuWeb.call(FujuWeb.SAFE_AREA, w.id, ins.st, ins.sr, ins.sb, ins.sl, ins.kt, ins.kr, ins.kb, ins.kl));
    },

    pushAllInsets() {
      for (const w of FujuWeb.windows.values()) {
        if (!w.isPopup) FujuWeb.pushInsetsForWindow(w);
      }
    },

    handleGlobalPointerDown(e) {
      if (FujuWeb.popups.size === 0) return;
      const target = e.target;
      const list = Array.from(FujuWeb.popups.values());
      for (const p of list) {
        if (p.element && target && p.element.contains(target)) return;
      }
      for (let i = list.length - 1; i >= 0; i--) {
        const p = list[i];
        let rootId = p.ownerId;
        while (FujuWeb.popups.has(rootId)) rootId = FujuWeb.popups.get(rootId).ownerId;
        const owner = FujuWeb.windows.get(rootId);
        if (owner && owner.element && target && owner.element.contains(target)) continue;
        FujuWeb.deliver(() => FujuWeb.call(FujuWeb.CLOSE_REQUESTED, p.id));
      }
    },

    // ---- The accessibility mirror ----
    //
    // C# (WebAccessibility.cs) sends the whole tree on each change as JSON: per element its id (lo, hi), tag, input type,
    // attributes (role and ARIA, all decided in C#), text, value, checked, bounds relative to its parent's and what it
    // does. The mirror keeps one DOM element per id across updates and changes only what differs, so the focused
    // element, a screen reader's place in the page and live regions survive; the browser's focus follows Fuju's.

    a11yFocusing: false,

    a11yCreate(w, node) {
      const tag = node.tag || 'div';
      const el = document.createElement(tag);
      if (tag === 'input') el.type = node.type || 'text';
      if (tag === 'button') el.type = 'button'; // never a form's submit button
      el.__fujuTag = tag;
      el.__fujuType = node.type || '';
      el.__fujuLo = node.lo | 0;
      el.__fujuHi = node.hi | 0;
      el.__fujuAttrs = {};
      el.__fujuValue = '';
      el.setAttribute('data-fuju-a11y-id', String(node.hi >>> 0) + ':' + String(node.lo >>> 0));
      el.style.cssText = 'position:absolute;box-sizing:border-box;margin:0;padding:0;border:0;pointer-events:auto;';
      const act = (kind, length) => FujuWeb.deliver(() => FujuWeb.call(FujuWeb.ACCESSIBILITY, w.id, el.__fujuLo, el.__fujuHi, kind, length));
      el.addEventListener('click', (e) => {
        e.stopPropagation();
        // A native check box or radio button changes only when Fuju says so.
        if (tag === 'input' && (el.type === 'checkbox' || el.type === 'radio')) e.preventDefault();
        if (el.__fujuClick) act(0, 0);
      });
      if (tag === 'input' && el.type === 'range') {
        el.addEventListener('input', () => {
          const val = el.value || '';
          if (el.__fujuSetValue && FujuWeb.writeStrings(val)) act(2, val.length);
          el.value = el.__fujuValue; // until Fuju's value comes back
        });
      }
      if (node.editable) {
        el.__fujuEditable = true;
        FujuWeb.makeTextElement(el);
        el.style.fontSize = '16px'; // iOS zooms into a focused field with a smaller font
        el.style.whiteSpace = 'pre';
        el.style.overflow = 'hidden';
        el.style.resize = 'none';
      }
      return el;
    },

    a11yUpdate(w, el, node, ax, ay, top) {
      const attrs = node.attrs || {};
      const old = el.__fujuAttrs;
      for (const name in old) {
        if (!(name in attrs)) el.removeAttribute(name);
      }
      for (const name in attrs) {
        if (old[name] !== attrs[name]) el.setAttribute(name, attrs[name]);
      }
      el.__fujuAttrs = attrs;

      if (node.text !== undefined && node.text !== null) {
        if (!el.__fujuText) {
          el.__fujuText = document.createTextNode('');
          el.insertBefore(el.__fujuText, el.firstChild);
        }
        if (el.__fujuText.data !== node.text) el.__fujuText.data = node.text;
      } else if (el.__fujuText) {
        el.__fujuText.remove();
        el.__fujuText = null;
      }

      if (node.value !== undefined) {
        el.__fujuValue = node.value;
        const composingHere = w.composing && document.activeElement === el;
        if (!composingHere && el.value !== node.value) el.value = node.value;
      }
      if (node.checked !== undefined) {
        el.checked = !!node.checked;
        el.indeterminate = !!node.indeterminate;
      }

      const b = node.bounds || [0, 0, 0, 0];
      const style = el.style;
      const left = b[0] + 'px', topPx = b[1] + 'px', width = Math.max(1, b[2]) + 'px', height = Math.max(1, b[3]) + 'px';
      if (style.left !== left) style.left = left;
      if (style.top !== topPx) style.top = topPx;
      if (style.width !== width) style.width = width;
      if (style.height !== height) style.height = height;
      el.__fujuAbs = [ax + b[0], ay + b[1], Math.max(1, b[2]), Math.max(1, b[3])];

      el.__fujuClick = !!node.click;
      el.__fujuFocus = !!node.focus;
      el.__fujuSetValue = !!node.setValue;
      // Out of the page's tab order: Fuju moves the focus. Only what can take it is focusable.
      const tag = el.__fujuTag;
      const focusable = top || node.focus || node.editable || tag === 'button' || tag === 'input' || tag === 'textarea';
      if (focusable) {
        if (el.getAttribute('tabindex') !== '-1') el.setAttribute('tabindex', '-1');
      } else if (el.hasAttribute('tabindex')) {
        el.removeAttribute('tabindex');
      }
      if (node.focused) {
        if (!el.hasAttribute('data-fuju-focused')) el.setAttribute('data-fuju-focused', 'true');
        w.a11yNextFocused = el;
      } else if (el.hasAttribute('data-fuju-focused')) {
        el.removeAttribute('data-fuju-focused');
      }
    },

    a11yReconcile(w, node, seen, ax, ay, top) {
      const key = String(node.hi >>> 0) + ':' + String(node.lo >>> 0);
      seen.add(key);
      let el = w.a11yNodes.get(key);
      if (el && (el.__fujuTag !== (node.tag || 'div') || el.__fujuType !== (node.type || '') || !!el.__fujuEditable !== !!node.editable)) {
        w.a11yStale.push(el); // its children move to the new element below; it goes once the focus is placed
        el = null;
      }
      if (!el) {
        el = FujuWeb.a11yCreate(w, node);
        w.a11yNodes.set(key, el);
      }
      FujuWeb.a11yUpdate(w, el, node, ax, ay, top);
      const children = [];
      if (node.children) {
        const b = node.bounds || [0, 0, 0, 0];
        for (const child of node.children) children.push(FujuWeb.a11yReconcile(w, child, seen, ax + b[0], ay + b[1], false));
      }
      FujuWeb.a11yOrder(el, children);
      return el;
    },

    // Puts an element's children in order after its text, moving the others around the one that holds the focus:
    // moving that one would take the focus away.
    a11yOrder(parent, children) {
      let ref = parent.__fujuText ? parent.__fujuText.nextSibling : parent.firstChild;
      const focused = document.activeElement;
      for (const el of children) {
        if (ref === el) {
          ref = el.nextSibling;
          continue;
        }
        if (el.parentNode === parent && focused && el.contains(focused)) {
          const after = el.nextSibling;
          for (let n = ref; n && n !== el;) {
            const next = n.nextSibling;
            parent.insertBefore(n, after);
            n = next;
          }
          ref = el.nextSibling;
          continue;
        }
        parent.insertBefore(el, ref);
      }
    },

    // An announcement goes into a live region the mirror keeps: a region added with its text is not announced.
    a11yAnnounce(w, root, announce) {
      if (!announce) return;
      const key = String(announce.hi >>> 0) + ':' + String(announce.lo >>> 0);
      if (w.a11yAnnounced === key) return;
      w.a11yAnnounced = key;
      const live = announce.live === 'assertive' ? 'assertive' : 'polite';
      w.a11yLive = w.a11yLive || {};
      let region = w.a11yLive[live];
      if (!region) {
        region = document.createElement('div');
        region.setAttribute('aria-live', live);
        region.setAttribute('aria-atomic', 'true');
        region.style.cssText = 'position:absolute;left:0;top:0;width:1px;height:1px;overflow:hidden;';
        root.appendChild(region);
        w.a11yLive[live] = region;
      }
      region.lang = announce.lang || '';
      region.textContent = '';
      setTimeout(() => { if (region.isConnected) region.textContent = announce.text || ''; }, 50);
    },

    a11ySync(w, data) {
      let root = w.a11yRoot;
      if (!root) {
        root = document.createElement('div');
        root.className = 'fuju-a11y';
        root.style.cssText = 'position:absolute;inset:0;overflow:hidden;pointer-events:none;opacity:0;z-index:-2;';
        w.element.appendChild(root);
        w.a11yRoot = root;
        w.a11yNodes = new Map();
      }
      const hadFocus = w.element.contains(document.activeElement);
      const seen = new Set();
      w.a11yStale = [];
      w.a11yNextFocused = null;
      const top = FujuWeb.a11yReconcile(w, data, seen, 0, 0, true);
      if (root.firstChild !== top) root.insertBefore(top, root.firstChild);
      w.a11yWindow = top;
      w.a11yFocused = w.a11yNextFocused || top;
      // The focus moves before anything is removed, so that it never falls to the page's body.
      if (hadFocus) FujuWeb.focusInput(w);
      for (const el of w.a11yStale) el.remove();
      w.a11yStale = [];
      for (const [key, el] of w.a11yNodes) {
        if (!seen.has(key)) {
          el.remove();
          w.a11yNodes.delete(key);
        }
      }
      FujuWeb.a11yAnnounce(w, root, data.announce);
      FujuWeb.exposeInputs(w);
      FujuWeb.placeText(w);
      FujuWeb.applySelection(w);
    },

    a11yDestroy(w) {
      if (!w.a11yRoot) return;
      const hadFocus = w.a11yRoot.contains(document.activeElement);
      w.a11yRoot.remove();
      w.a11yRoot = null;
      w.a11yNodes = new Map();
      w.a11yFocused = null;
      w.a11yWindow = null;
      w.a11yLive = null;
      w.placedText = null;
      if (hadFocus && !w.closed) FujuWeb.focusInput(w);
    },

    // ---- Files: the pickers, the items' handles and File objects, their reads and writes ----

    // What C# holds by number: a FileSystemFileHandle or FileSystemDirectoryHandle, a File from an <input>, the bytes
    // of a read waiting to be taken, or an open writable ({ stream, chain }).
    files: new Map(),
    nextFile: 1,
    // The file requests C# still waits for. One it cancelled is no longer here, and its late answer is dropped.
    fileRequests: new Set(),
    fileDatabase: null,

    keepFile(value) {
      const id = FujuWeb.nextFile++;
      FujuWeb.files.set(id, value);
      return id;
    },

    // Answers a file request: status 0 done, 1 nothing (cancelled, gone), below 0 an error (fileError). make() runs only
    // if C# still waits, and returns { handle, number, text }; drop() runs instead when it no longer does.
    fileResult(request, status, make, drop) {
      FujuWeb.deliver(() => {
        if (!FujuWeb.fileRequests.delete(request)) {
          if (drop) drop();
          return;
        }
        let handle = 0, number = 0, text = '';
        if (make) ({ handle = 0, number = 0, text = '' } = make());
        if (text && !FujuWeb.writeStrings(text)) {
          status = -1;
          text = '';
        }
        FujuWeb.call(FujuWeb.FILE, request, status, handle, number, text.length);
      });
    },

    // Errors as C# maps them: -2 access refused, -3 not found, -4 a file where a folder was expected or the reverse,
    // -1 anything else. The message goes with it.
    fileError(request, e) {
      const name = e && e.name;
      const status = name === 'NotAllowedError' || name === 'SecurityError' ? -2
        : name === 'NotFoundError' ? -3 : name === 'TypeMismatchError' ? -4 : -1;
      const message = String((e && e.message) || e || 'The file could not be used.');
      FujuWeb.fileResult(request, status, () => ({ text: message }));
    },

    // Items for C#, one per value, separated by NUL: a kind ('f' a file handle, 'd' a folder handle, 'b' a File
    // without a handle), the number C# holds it by, '/', and the name (which has no '/').
    fileEntries(values) {
      return values.map((v) => (v.kind === 'directory' ? 'd' : v.kind === 'file' ? 'f' : 'b') +
        FujuWeb.keepFile(v) + '/' + v.name.replace(/\0/g, '')).join('\0');
    },

    fileItems(request, values) {
      FujuWeb.fileResult(request, 0, () => ({ text: FujuWeb.fileEntries(values) }));
    },

    // Runs an asynchronous step for a request and answers with its error if it fails.
    fileTask(request, step) {
      FujuWeb.fileRequests.add(request);
      Promise.resolve().then(step).catch((e) => FujuWeb.fileError(request, e));
    },

    fileHandle(id, kind) {
      const value = FujuWeb.files.get(id);
      if (!value || value.kind !== kind) throw new DOMException('The ' + kind + ' is no longer available.', 'NotFoundError');
      return value;
    },

    // Asks for access to a handle in a mode ('read' or 'readwrite') unless the page has it. The browser shows its
    // prompt only shortly after a click or key press; otherwise requestPermission throws.
    async permit(handle, mode) {
      if (!handle.queryPermission || (await handle.queryPermission({ mode })) === 'granted') return;
      if ((await handle.requestPermission({ mode })) !== 'granted') {
        throw new DOMException('The user did not allow access to ' + handle.name + '.', 'NotAllowedError');
      }
    },

    // Settles a request when a writable's queued writes have: request 0 asks for no answer (a synchronous Write).
    fileSettle(request, promise) {
      if (!request) {
        promise.catch(() => {});
        return;
      }
      FujuWeb.fileRequests.add(request);
      promise.then(() => FujuWeb.fileResult(request, 0), (e) => FujuWeb.fileError(request, e));
    },

    // The application's database of remembered handles, opened once.
    openFileDatabase(name) {
      if (!FujuWeb.fileDatabase) {
        FujuWeb.fileDatabase = new Promise((resolve, reject) => {
          const open = indexedDB.open(name, 1);
          open.onupgradeneeded = () => open.result.createObjectStore('handles');
          open.onsuccess = () => resolve(open.result);
          open.onerror = () => reject(open.error);
        });
        FujuWeb.fileDatabase.catch(() => { FujuWeb.fileDatabase = null; });
      }
      return FujuWeb.fileDatabase;
    },

    fileStore(database, mode, act) {
      return new Promise((resolve, reject) => {
        const transaction = database.transaction('handles', mode);
        const request = act(transaction.objectStore('handles'));
        transaction.oncomplete = () => resolve(request.result);
        transaction.onerror = () => reject(transaction.error);
        transaction.onabort = () => reject(transaction.error);
      });
    },
  },

  fuju_web_init__deps: ['$FujuWeb'],
  fuju_web_init: (callbacks, count, scratch, scratchChars) => {
    FujuWeb.ensureExternalImageRegistry();
    FujuWeb.callbacks = [];
    for (let i = 0; i < count; i++) {
      const pointer = HEAPU32[(callbacks >> 2) + i];
      FujuWeb.callbacks.push({{{ makeDynCall('v', 'pointer') }}});
    }
    FujuWeb.scratch = scratch;
    FujuWeb.scratchChars = scratchChars;
    FujuWeb.channel = new MessageChannel();
    FujuWeb.channel.port1.onmessage = () => FujuWeb.deliver(() => FujuWeb.call(FujuWeb.POSTED));
    document.addEventListener('copy', (e) => FujuWeb.onCopy(e));
    document.addEventListener('cut', (e) => FujuWeb.onCopy(e));
    // A change of devicePixelRatio does not always reach the observer or the media query (browser zoom in some
    // browsers, device emulation): the window's resize event, after which the ratio is current by the next
    // animation frame, catches the rest.
    let resizePending = false;
    window.addEventListener('resize', () => {
      if (resizePending) return;
      resizePending = true;
      requestAnimationFrame(() => {
        resizePending = false;
        for (const w of FujuWeb.windows.values()) FujuWeb.onResize(w, null);
        FujuWeb.pushAllInsets();
      });
    });
    window.addEventListener('orientationchange', () => requestAnimationFrame(() => FujuWeb.pushAllInsets()));
    if (window.visualViewport) {
      window.visualViewport.addEventListener('resize', () => FujuWeb.pushAllInsets());
      window.visualViewport.addEventListener('scroll', () => FujuWeb.pushAllInsets());
    }
    window.addEventListener('pointerdown', (e) => FujuWeb.handleGlobalPointerDown(e), true);
    for (const name of ['fullscreenchange', 'webkitfullscreenchange', 'fullscreenerror', 'webkitfullscreenerror']) {
      document.addEventListener(name, () => FujuWeb.onFullScreenChange());
    }
    // The page's lifecycle: hidden (every window is occluded), and frozen or kept in the back-forward cache (the
    // application is suspended). Each is told before the browser stops running the page's code.
    const lifecycle = (kind, value) => FujuWeb.deliver(() => FujuWeb.call(FujuWeb.LIFECYCLE, kind, value));
    document.addEventListener('visibilitychange', () => lifecycle(0, document.visibilityState === 'hidden' ? 1 : 0));
    document.addEventListener('freeze', () => lifecycle(1, 1));
    document.addEventListener('resume', () => lifecycle(1, 0));
    // A page hidden for good is unloaded: the application ends here, in the last code the browser runs for it.
    window.addEventListener('pagehide', (e) => lifecycle(e.persisted ? 1 : 2, 1));
    window.addEventListener('pageshow', (e) => { if (e.persisted) lifecycle(1, 0); });
    window.addEventListener('blur', () => { for (const w of FujuWeb.windows.values()) FujuWeb.setFocus(w, false); });
    window.addEventListener('focus', () => {
      for (const w of FujuWeb.windows.values()) {
        if (w.input && w.element.contains(document.activeElement)) FujuWeb.setFocus(w, true);
      }
    });
    FujuWeb.onCopy = (e) => {
      if (FujuWeb.pendingCopy === null || !e.clipboardData) return;
      e.clipboardData.setData('text/plain', FujuWeb.pendingCopy);
      if (FujuWeb.pendingCopyHtml !== null) e.clipboardData.setData('text/html', FujuWeb.pendingCopyHtml);
      e.preventDefault();
      FujuWeb.pendingCopy = null;
    };
    let flags = 0;
    if (globalThis.isSecureContext) flags |= 1;
    if (navigator.gpu) flags |= 2;
    if (FujuWeb.isApple()) flags |= 4;
    if (document.visibilityState === 'hidden') flags |= 8;
    return flags;
  },

  // 0: choose, 1: WebGPU only, 2: WebGL 2 only. The query parameter fuju-backend wins over the host
  // element's data-fuju-backend attribute, so that a page can be tested with either backend.
  fuju_web_backend_preference__deps: ['$FujuWeb'],
  fuju_web_backend_preference: () => {
    const value = new URLSearchParams(location.search).get('fuju-backend') ||
      FujuWeb.hostElement().getAttribute('data-fuju-backend') || 'auto';
    return value === 'webgpu' ? 1 : value === 'webgl' ? 2 : 0;
  },

  fuju_web_report_backend__deps: ['$FujuWeb'],
  fuju_web_report_backend: (backend, reason, reasonLength) => {
    const host = FujuWeb.hostElement();
    const name = backend === 1 ? 'webgpu' : 'webgl';
    host.setAttribute('data-fuju-active-backend', name);
    const detail = { backend: name, reason: FujuWeb.text(reason, reasonLength) };
    host.dispatchEvent(new CustomEvent('fuju:backend', { bubbles: true, detail }));
  },

  // flags: 1 = the main window (fills the host element), 2 = open without taking the keyboard focus.
  // metrics receives six doubles: CSS width, CSS height, device-pixel width, height, devicePixelRatio, focused.
  fuju_web_window_create__deps: ['$FujuWeb'],
  fuju_web_window_create: (id, canvasId, canvasIdLength, title, titleLength, width, height, flags, metrics) => FujuWeb.guard(() => {
    const main = (flags & 1) !== 0;
    const element = document.createElement('div');
    element.className = main ? 'fuju-window fuju-main-window' : 'fuju-window fuju-secondary-window';
    element.setAttribute('data-fuju-window-id', String(id));
    if (main) {
      element.style.cssText = 'position:absolute;inset:0;overflow:hidden;';
      const host = FujuWeb.hostElement();
      if (getComputedStyle(host).position === 'static') host.style.position = 'relative';
      host.appendChild(element);
      document.title = FujuWeb.text(title, titleLength);
    } else {
      element.style.cssText = 'position:fixed;left:50%;top:50%;transform:translate(-50%,-50%);overflow:hidden;' +
        'width:' + width + 'px;height:' + height + 'px;max-width:100vw;max-height:100vh;' +
        'box-shadow:0 8px 32px rgba(0,0,0,.35);z-index:' + (1000 + id) + ';';
      element.setAttribute('aria-label', FujuWeb.text(title, titleLength));
      FujuWeb.layer().appendChild(element);
    }
    const w = {
      id, element, canvas: null, closed: false, isPopup: false, main, cursor: 0, frameRequested: false, frameHandle: 0, delayTimer: 0, metrics: null,
      focused: false, composing: false, discardComposition: false, compositionJustEnded: false,
      lastComposition: null, lastSelection: 0, lastSelectionLength: 0, lastDeleteKeyAt: 0,
      textInput: { active: false, purpose: 0 }, lastInsets: null, caret: null, selection: null, compositionBase: null,
      a11yRoot: null, a11yNodes: new Map(), a11yFocused: null, a11yWindow: null, a11yNextFocused: null, a11yStale: [],
      a11yAnnounced: null, a11yLive: null, placedText: null,
    };
    FujuWeb.windows.set(id, w);
    w.input = FujuWeb.createInput(w, 'textarea');
    w.password = FujuWeb.createInput(w, 'input');
    FujuWeb.attachInput(w);
    FujuWeb.createCanvas(w, FujuWeb.text(canvasId, canvasIdLength));
    const m = FujuWeb.measure(w, null);
    FujuWeb.applySize(w, m);
    FujuWeb.watchScale(w);
    if ((flags & 2) === 0) FujuWeb.focusInput(w);
    w.focused = document.hasFocus() && w.element.contains(document.activeElement);
    const out = metrics >> 3;
    HEAPF64[out] = m.cssWidth;
    HEAPF64[out + 1] = m.cssHeight;
    HEAPF64[out + 2] = m.pxWidth;
    HEAPF64[out + 3] = m.pxHeight;
    HEAPF64[out + 4] = m.dpr;
    HEAPF64[out + 5] = w.focused ? 1 : 0;
    queueMicrotask(() => FujuWeb.pushInsetsForWindow(w));
  }),

  // A canvas that has had one kind of context cannot get another: falling back from WebGPU to WebGL 2
  // after the first canvas has been tried needs a new element.
  fuju_web_window_replace_canvas__deps: ['$FujuWeb'],
  fuju_web_window_replace_canvas: (id, canvasId, canvasIdLength) => FujuWeb.guard(() => {
    const w = FujuWeb.windows.get(id);
    if (!w) return;
    w.observer.disconnect();
    w.canvas.remove();
    FujuWeb.createCanvas(w, FujuWeb.text(canvasId, canvasIdLength));
    FujuWeb.applySize(w, w.metrics || FujuWeb.measure(w, null));
  }),

  fuju_web_window_destroy__deps: ['$FujuWeb'],
  fuju_web_window_destroy: (id) => FujuWeb.guard(() => {
    const w = FujuWeb.windows.get(id);
    if (!w) return;
    w.closed = true;
    if (w.delayTimer) { clearTimeout(w.delayTimer); w.delayTimer = 0; }
    if (w.frameHandle) cancelAnimationFrame(w.frameHandle);
    w.observer.disconnect();
    if (w.scaleQuery) w.scaleQuery.removeEventListener('change', w.onScale);
    FujuWeb.a11yDestroy(w);
    w.element.remove();
    FujuWeb.windows.delete(id);
  }),

  fuju_web_window_request_frame__deps: ['$FujuWeb'],
  fuju_web_window_request_frame: (id) => {
    const w = FujuWeb.windows.get(id);
    if (!w || w.closed) return;
    if (w.delayTimer) { clearTimeout(w.delayTimer); w.delayTimer = 0; }
    if (w.frameRequested) return;
    w.frameRequested = true;
    w.frameHandle = requestAnimationFrame((time) => FujuWeb.runFrame(w, time));
  },

  fuju_web_window_request_frame_after__deps: ['$FujuWeb'],
  fuju_web_window_request_frame_after: (id, delayMs) => {
    const w = FujuWeb.windows.get(id);
    if (!w || w.closed) return;
    if (w.delayTimer) { clearTimeout(w.delayTimer); w.delayTimer = 0; }
    w.delayTimer = setTimeout(() => {
      w.delayTimer = 0;
      if (!w.closed && !w.frameRequested) {
        w.frameRequested = true;
        w.frameHandle = requestAnimationFrame((time) => FujuWeb.runFrame(w, time));
      }
    }, Math.max(0, delayMs));
  },

  fuju_web_window_viewport_rect__deps: ['$FujuWeb'],
  fuju_web_window_viewport_rect: (id, rectOut) => {
    const w = FujuWeb.windows.get(id);
    const out = rectOut >> 3;
    const vv = window.visualViewport;
    const vw = vv ? vv.width : window.innerWidth;
    const vh = vv ? vv.height : window.innerHeight;
    if (!w || !w.canvas) {
      HEAPF64[out] = 0; HEAPF64[out + 1] = 0; HEAPF64[out + 2] = 0; HEAPF64[out + 3] = 0;
      HEAPF64[out + 4] = vw; HEAPF64[out + 5] = vh;
      return;
    }
    const r = w.canvas.getBoundingClientRect();
    HEAPF64[out] = r.left;
    HEAPF64[out + 1] = r.top;
    HEAPF64[out + 2] = r.width;
    HEAPF64[out + 3] = r.height;
    HEAPF64[out + 4] = vw;
    HEAPF64[out + 5] = vh;
  },

  fuju_web_popup_create__deps: ['$FujuWeb'],
  fuju_web_popup_create: (id, ownerId, canvasId, canvasIdLength, left, top, width, height, zIndex, metrics) => FujuWeb.guard(() => {
    const element = document.createElement('div');
    element.className = 'fuju-popup';
    element.setAttribute('data-fuju-popup-id', String(id));
    element.style.cssText = 'position:fixed;left:' + left + 'px;top:' + top + 'px;width:' + width + 'px;height:' + height + 'px;' +
      'overflow:hidden;visibility:hidden;z-index:' + (2000 + zIndex) + ';';
    FujuWeb.layer().appendChild(element);
    const w = {
      id, ownerId, element, canvas: null, closed: false, isPopup: true, cursor: 0,
      frameRequested: false, frameHandle: 0, delayTimer: 0, metrics: null,
    };
    FujuWeb.windows.set(id, w);
    FujuWeb.popups.set(id, w);
    FujuWeb.createCanvas(w, FujuWeb.text(canvasId, canvasIdLength));
    const m = FujuWeb.measure(w, null);
    FujuWeb.applySize(w, m);
    FujuWeb.watchScale(w);
    const out = metrics >> 3;
    HEAPF64[out] = m.cssWidth;
    HEAPF64[out + 1] = m.cssHeight;
    HEAPF64[out + 2] = m.pxWidth;
    HEAPF64[out + 3] = m.pxHeight;
    HEAPF64[out + 4] = m.dpr;
    HEAPF64[out + 5] = 0;
  }),

  fuju_web_popup_move__deps: ['$FujuWeb'],
  fuju_web_popup_move: (id, left, top, width, height, metrics) => FujuWeb.guard(() => {
    const w = FujuWeb.popups.get(id);
    if (!w || w.closed) return;
    w.element.style.left = left + 'px';
    w.element.style.top = top + 'px';
    w.element.style.width = width + 'px';
    w.element.style.height = height + 'px';
    const m = FujuWeb.measure(w, null);
    FujuWeb.applySize(w, m);
    const out = metrics >> 3;
    HEAPF64[out] = m.cssWidth;
    HEAPF64[out + 1] = m.cssHeight;
    HEAPF64[out + 2] = m.pxWidth;
    HEAPF64[out + 3] = m.pxHeight;
    HEAPF64[out + 4] = m.dpr;
    HEAPF64[out + 5] = 0;
  }),

  fuju_web_popup_show__deps: ['$FujuWeb'],
  fuju_web_popup_show: (id) => {
    const w = FujuWeb.popups.get(id);
    if (w && !w.closed) w.element.style.visibility = 'visible';
  },

  fuju_web_popup_destroy__deps: ['$FujuWeb'],
  fuju_web_popup_destroy: (id) => FujuWeb.guard(() => {
    const w = FujuWeb.popups.get(id) || FujuWeb.windows.get(id);
    if (!w) return;
    w.closed = true;
    if (w.delayTimer) { clearTimeout(w.delayTimer); w.delayTimer = 0; }
    if (w.frameHandle) cancelAnimationFrame(w.frameHandle);
    w.observer.disconnect();
    if (w.scaleQuery) w.scaleQuery.removeEventListener('change', w.onScale);
    w.element.remove();
    FujuWeb.popups.delete(id);
    FujuWeb.windows.delete(id);
  }),

  fuju_web_storage_get__deps: ['$FujuWeb'],
  fuju_web_storage_get: (keyPtr, keyLen) => {
    try {
      const val = globalThis.localStorage ? globalThis.localStorage.getItem(FujuWeb.text(keyPtr, keyLen)) : null;
      if (val === null) return -1;
      if (!FujuWeb.writeStrings(val)) return -1;
      return val.length;
    } catch (_) {
      return -1;
    }
  },

  fuju_web_storage_set__deps: ['$FujuWeb'],
  fuju_web_storage_set: (keyPtr, keyLen, valPtr, valLen) => {
    try {
      if (globalThis.localStorage) globalThis.localStorage.setItem(FujuWeb.text(keyPtr, keyLen), FujuWeb.text(valPtr, valLen));
    } catch (_) { }
  },

  fuju_web_storage_remove__deps: ['$FujuWeb'],
  fuju_web_storage_remove: (keyPtr, keyLen) => {
    try {
      if (globalThis.localStorage) globalThis.localStorage.removeItem(FujuWeb.text(keyPtr, keyLen));
    } catch (_) { }
  },

  fuju_web_a11y_sync__deps: ['$FujuWeb'],
  fuju_web_a11y_sync: (id, jsonPtr, jsonLen) => FujuWeb.guard(() => {
    const w = FujuWeb.windows.get(id);
    if (!w || w.closed) return;
    FujuWeb.a11ySync(w, JSON.parse(FujuWeb.text(jsonPtr, jsonLen)));
  }),

  fuju_web_a11y_destroy__deps: ['$FujuWeb'],
  fuju_web_a11y_destroy: (id) => FujuWeb.guard(() => {
    const w = FujuWeb.windows.get(id);
    if (w) FujuWeb.a11yDestroy(w);
  }),

  fuju_web_external_image_copy_webgpu__deps: ['$FujuWeb', '$WebGPU'],
  fuju_web_external_image_copy_webgpu: (queuePtr, texturePtr, sourceHandle, width, height) => {
    const entry = FujuWeb.getExternalImage(sourceHandle);
    if (!entry) return 0;
    if (typeof HTMLVideoElement !== 'undefined' && entry instanceof HTMLVideoElement && entry.readyState < 2) return -1;
    if (typeof VideoFrame !== 'undefined' && entry instanceof VideoFrame && (entry.codedWidth <= 0 || entry.codedHeight <= 0)) return -1;
    const queue = WebGPU.getJsObject(queuePtr);
    const texture = WebGPU.getJsObject(texturePtr);
    if (!queue || !texture) return 0;
    try {
      const sw = entry.videoWidth || entry.displayWidth || entry.codedWidth || entry.naturalWidth || entry.width || width;
      const sh = entry.videoHeight || entry.displayHeight || entry.codedHeight || entry.naturalHeight || entry.height || height;
      const cw = Math.min(width, sw | 0);
      const ch = Math.min(height, sh | 0);
      if (cw <= 0 || ch <= 0) return -1;
      queue.copyExternalImageToTexture({ source: entry }, { texture, premultipliedAlpha: true }, [cw, ch]);
      return 1;
    } catch (e) {
      console.warn('Fuju: copyExternalImageToTexture failed:', e);
      return -1;
    }
  },

  fuju_web_external_image_upload_webgl__deps: ['$FujuWeb', '$GL'],
  fuju_web_external_image_upload_webgl: (glTextureId, sourceHandle) => {
    const entry = FujuWeb.getExternalImage(sourceHandle);
    if (!entry) return 0;
    const tex = GL.textures[glTextureId];
    const gl = GL.currentContext && GL.currentContext.GLctx;
    if (!tex || !gl) return 0;
    const notReady = (typeof HTMLVideoElement !== 'undefined' && entry instanceof HTMLVideoElement && entry.readyState < 2) ||
      (typeof VideoFrame !== 'undefined' && entry instanceof VideoFrame && (entry.codedWidth <= 0 || entry.codedHeight <= 0));
    if (notReady) {
      if (!tex.__fujuHasStorage) {
        gl.activeTexture(gl.TEXTURE0 + 7);
        gl.bindTexture(gl.TEXTURE_2D, tex);
        gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA, 1, 1, 0, gl.RGBA, gl.UNSIGNED_BYTE, new Uint8Array(4));
        tex.__fujuHasStorage = true;
      }
      return -1;
    }
    try {
      gl.activeTexture(gl.TEXTURE0 + 7);
      gl.bindTexture(gl.TEXTURE_2D, tex);
      gl.pixelStorei(gl.UNPACK_PREMULTIPLY_ALPHA_WEBGL, 1);
      gl.pixelStorei(gl.UNPACK_FLIP_Y_WEBGL, 0);
      gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA, gl.RGBA, gl.UNSIGNED_BYTE, entry);
      gl.pixelStorei(gl.UNPACK_PREMULTIPLY_ALPHA_WEBGL, 0);
      tex.__fujuHasStorage = true;
      return 1;
    } catch (e) {
      try { gl.pixelStorei(gl.UNPACK_PREMULTIPLY_ALPHA_WEBGL, 0); } catch (_) { }
      console.warn('Fuju: WebGL external image upload failed:', e);
      return -1;
    }
  },

  fuju_web_window_set_title__deps: ['$FujuWeb'],
  fuju_web_window_set_title: (id, title, titleLength) => {
    const w = FujuWeb.windows.get(id);
    if (!w) return;
    const text = FujuWeb.text(title, titleLength);
    if (w.element.classList.contains('fuju-main-window')) document.title = text;
    else w.element.setAttribute('aria-label', text);
  },

  // Makes the main window full screen (WindowState 3), or leaves full screen for any other state. The browser
  // allows full screen only after a click or a key press, and not at all on an iPhone; the state the window ends up
  // in is reported through the STATE callback either way. Other windows are never full screen.
  fuju_web_window_set_state__deps: ['$FujuWeb'],
  fuju_web_window_set_state: (id, state) => FujuWeb.guard(() => {
    const w = FujuWeb.windows.get(id);
    if (!w || w.closed) return;
    const host = FujuWeb.hostElement();
    const full = FujuWeb.isFullScreen();
    let change = null;
    if (w.main && state === 3 && !full) {
      change = host.requestFullscreen ? () => host.requestFullscreen()
        : host.webkitRequestFullscreen ? () => host.webkitRequestFullscreen() : null;
    } else if (w.main && state !== 3 && full) {
      change = document.exitFullscreen ? () => document.exitFullscreen()
        : document.webkitExitFullscreen ? () => document.webkitExitFullscreen() : null;
    }
    if (!change) {
      FujuWeb.reportState(w);
      return;
    }
    try {
      const done = change();
      if (done && done.catch) done.catch(() => FujuWeb.reportState(w));
    } catch {
      FujuWeb.reportState(w);
    }
  }),

  fuju_web_window_set_cursor__deps: ['$FujuWeb'],
  fuju_web_window_set_cursor: (id, shape) => {
    const w = FujuWeb.windows.get(id);
    if (!w) return;
    w.cursor = shape >= 0 && shape < FujuWeb.CURSORS.length ? shape : 0;
    w.canvas.style.cursor = FujuWeb.CURSORS[w.cursor];
  },

  fuju_web_window_set_text_input__deps: ['$FujuWeb'],
  fuju_web_window_set_text_input: (id, active, purpose, x, y, width, height, anchor, caret, length) => FujuWeb.guard(() => {
    const w = FujuWeb.windows.get(id);
    if (!w) return;
    const was = w.textInput;
    for (const input of [w.input, w.password]) {
      input.style.left = x + 'px';
      input.style.top = y + 'px';
      input.style.width = Math.max(1, width) + 'px';
      input.style.height = Math.max(1, height) + 'px';
    }
    w.caret = { x, y, width, height };
    w.selection = { anchor, caret, length };
    if (was.active === !!active && was.purpose === purpose) {
      FujuWeb.placeText(w);
      FujuWeb.applySelection(w);
      return;
    }
    const focused = document.activeElement;
    const hadFocus = w.element.contains(focused);
    if (w.composing) {
      // The core has ended the composition on its side; this side drops it without reporting it.
      w.discardComposition = true;
      if (hadFocus) focused.blur();
      w.composing = false;
      if (hadFocus) focused.focus({ preventScroll: true });
      w.discardComposition = false;
    }
    w.textInput = { active: !!active, purpose };
    for (const input of [w.input, w.password]) {
      input.value = '';
      input.readOnly = !active;
      input.setAttribute('inputmode', active ? FujuWeb.INPUT_MODES[purpose] || 'text' : 'none');
      if (active && purpose === 7) input.setAttribute('enterkeyhint', 'search');
      else input.removeAttribute('enterkeyhint');
    }
    if (document.activeElement && document.activeElement.__fujuEditable) FujuWeb.textMode(w, document.activeElement);
    if (!hadFocus) return;
    // A touch keyboard stays open while the element that opened it keeps the focus, even once it is read-only.
    if (was.active && !active && FujuWeb.isTextElement(w, document.activeElement)) document.activeElement.blur();
    FujuWeb.focusInput(w);
    FujuWeb.placeText(w);
    FujuWeb.applySelection(w);
  }),

  fuju_web_post_wake__deps: ['$FujuWeb'],
  fuju_web_post_wake: () => FujuWeb.channel.port2.postMessage(0),

  // Returns 1 when the text is on the clipboard already, 0 when the result arrives through the clipboard
  // callback, -1 on failure.
  fuju_web_clipboard_write__deps: ['$FujuWeb'],
  fuju_web_clipboard_write: (request, text, length) =>
    FujuWeb.writeClipboard(request, FujuWeb.text(text, length), null),

  // As fuju_web_clipboard_write, with HTML beside the text: one clipboard item of text/plain and text/html.
  fuju_web_clipboard_write_html__deps: ['$FujuWeb'],
  fuju_web_clipboard_write_html: (request, text, length, html, htmlLength) =>
    FujuWeb.writeClipboard(request, FujuWeb.text(text, length), FujuWeb.text(html, htmlLength)),

  // Writes a PNG image, base64-encoded, as one image/png ClipboardItem. Returns as fuju_web_clipboard_write does.
  fuju_web_clipboard_write_image__deps: ['$FujuWeb'],
  fuju_web_clipboard_write_image: (request, data, length) => {
    if (!(navigator.clipboard && navigator.clipboard.write && globalThis.ClipboardItem)) return -1;
    FujuWeb.pasted = null;
    const bytes = FujuWeb.base64ToBytes(FujuWeb.text(data, length));
    const item = new ClipboardItem({ 'image/png': new Blob([bytes], { type: 'image/png' }) });
    navigator.clipboard.write([item]).then(() => FujuWeb.clipboardResult(request, 2, ''), () => FujuWeb.clipboardResult(request, 0, ''));
    return 0;
  },

  // Reads the first image of the clipboard as PNG, base64-encoded through the clipboard callback. Returns as
  // fuju_web_clipboard_read does.
  fuju_web_clipboard_read_image__deps: ['$FujuWeb'],
  fuju_web_clipboard_read_image: (request) => {
    if (FujuWeb.pasted) {
      const image = FujuWeb.pasted.files.find((file) => file.type.startsWith('image/'));
      Promise.resolve(image ? FujuWeb.blobToPng(image, image.type).then((png) => FujuWeb.bytesToBase64(png)) : '')
        .then((data) => FujuWeb.clipboardResult(request, 1, data), () => FujuWeb.clipboardResult(request, 0, ''));
      return 0;
    }
    if (!(navigator.clipboard && navigator.clipboard.read)) return -1;
    navigator.clipboard.read().then(async (items) => {
      let chosen = null;
      for (const item of items) {
        if (item.types.includes('image/png')) {
          chosen = [item, 'image/png'];
          break;
        }
      }
      if (!chosen) {
        for (const item of items) {
          const type = item.types.find((t) => t.startsWith('image/'));
          if (type) {
            chosen = [item, type];
            break;
          }
        }
      }
      if (!chosen) return '';
      const blob = await chosen[0].getType(chosen[1]);
      const png = await FujuWeb.blobToPng(blob, chosen[1]);
      return FujuWeb.bytesToBase64(png);
    }).then((data) => FujuWeb.clipboardResult(request, 1, data), () => FujuWeb.clipboardResult(request, 0, ''));
    return 0;
  },

  // Returns 0 when the result will arrive through the clipboard callback, -1 when the clipboard cannot be
  // read now.
  fuju_web_clipboard_read__deps: ['$FujuWeb'],
  fuju_web_clipboard_read: (request) => {
    if (FujuWeb.readPaste(request, 'text/plain', false)) return 0;
    if (navigator.clipboard && navigator.clipboard.readText) {
      navigator.clipboard.readText().then((text) => FujuWeb.clipboardResult(request, 1, text), () => FujuWeb.clipboardResult(request, 0, ''));
      return 0;
    }
    // No asynchronous clipboard (plain HTTP): only the paste event of the key being handled carries the
    // clipboard's text, so that key keeps its default action.
    if (!FujuWeb.keyDispatching || FujuWeb.pendingRead >= 0) return -1;
    FujuWeb.pendingRead = request;
    FujuWeb.keyKeepsDefault = true;
    return 0;
  },

  // Reads the clipboard's files, answered as a file picker's items ('' for none). navigator.clipboard.read gives none,
  // so they come only from the paste event of the key being handled. Returns as fuju_web_clipboard_read does.
  fuju_web_clipboard_read_files__deps: ['$FujuWeb'],
  fuju_web_clipboard_read_files: (request) => {
    if (FujuWeb.readPaste(request, 'Files', false)) return 0;
    if (!FujuWeb.keyDispatching || FujuWeb.pendingRead >= 0) return -1;
    FujuWeb.pendingRead = request;
    FujuWeb.pendingReadType = 'Files';
    FujuWeb.keyKeepsDefault = true;
    return 0;
  },

  // Reads a format of the clipboard by MIME type (check: only whether it is there, answered '1' or ''): the first
  // clipboard item that has the type, through navigator.clipboard.read, which Chromium gives text/html of without
  // scripts; without it (plain HTTP), from the paste event of the key being handled, as fuju_web_clipboard_read.
  // Returns as fuju_web_clipboard_read does; the result is '' where the clipboard has no such type.
  fuju_web_clipboard_read_format__deps: ['$FujuWeb'],
  fuju_web_clipboard_read_format: (request, type, length, check) => {
    const mime = FujuWeb.text(type, length).toLowerCase(); // as the browser lists types
    if (FujuWeb.readPaste(request, mime, !!check)) return 0;
    if (navigator.clipboard && navigator.clipboard.read) {
      navigator.clipboard.read().then(async (items) => {
        for (const item of items) {
          if (!item.types.includes(mime)) continue;
          if (check) return '1';
          return await (await item.getType(mime)).text();
        }
        return '';
      }).then((data) => FujuWeb.clipboardResult(request, 1, data), () => FujuWeb.clipboardResult(request, 0, ''));
      return 0;
    }
    if (!FujuWeb.keyDispatching || FujuWeb.pendingRead >= 0) return -1;
    FujuWeb.pendingRead = request;
    FujuWeb.pendingReadType = mime;
    FujuWeb.pendingReadCheck = !!check;
    FujuWeb.keyKeepsDefault = true;
    return 0;
  },

  // Opens a URI the core has checked and C# has refused javascript: for. An http or https one opens in a new tab
  // that has no reference to this page (noopener) and is not told where it came from (noreferrer); with noopener
  // window.open returns null whether or not a popup blocker stopped it. Any other scheme (mailto:, tel:) is handed
  // to the browser's handler for it by navigating a hidden frame of this page: the page itself is not navigated away,
  // and no new tab is left empty behind an external program. Returns 1 when the browser was asked, 0 when it threw.
  fuju_web_open_uri__deps: ['$FujuWeb'],
  fuju_web_open_uri: (uri, length) => {
    const url = FujuWeb.text(uri, length);
    try {
      const scheme = url.slice(0, url.indexOf(':') + 1).toLowerCase();
      if (scheme === 'javascript:') return 0;
      if (scheme === 'http:' || scheme === 'https:') {
        window.open(url, '_blank', 'noopener,noreferrer');
        return 1;
      }
      let frame = FujuWeb.uriFrame;
      if (!frame || !frame.isConnected) {
        frame = FujuWeb.uriFrame = document.createElement('iframe');
        frame.setAttribute('aria-hidden', 'true');
        frame.tabIndex = -1;
        frame.style.cssText = 'position:absolute;width:0;height:0;border:0;visibility:hidden;';
        document.body.appendChild(frame);
      }
      frame.src = url;
      return 1;
    } catch (_) {
      return 0;
    }
  },

  // kind 0: the application has ended (code); 1: it failed (message).
  fuju_web_report_exit__deps: ['$FujuWeb'],
  fuju_web_report_exit: (kind, code, message, messageLength) => {
    const host = FujuWeb.hostElement();
    host.removeAttribute('data-fuju-loading');
    const detail = { code, message: FujuWeb.text(message, messageLength) };
    host.setAttribute(kind === 0 ? 'data-fuju-exited' : 'data-fuju-failed', '');
    host.dispatchEvent(new CustomEvent(kind === 0 ? 'fuju:exit' : 'fuju:error', { bubbles: true, detail }));
  },

  // A hidden canvas for the WebGPU renderer's synchronous read-back.
  fuju_web_readback_canvas__deps: ['$FujuWeb'],
  fuju_web_readback_canvas: (canvasId, canvasIdLength, width, height) => {
    const id = FujuWeb.text(canvasId, canvasIdLength);
    let canvas = document.getElementById(id);
    if (!canvas) {
      canvas = document.createElement('canvas');
      canvas.id = id;
      canvas.style.cssText = 'position:fixed;left:0;top:0;width:1px;height:1px;opacity:0;pointer-events:none;';
      canvas.setAttribute('aria-hidden', 'true');
      document.body.appendChild(canvas);
    }
    canvas.width = width;
    canvas.height = height;
  },

  // Reads a read-back canvas (premultiplied colour on the left half, alpha on the right) into RGBA bytes.
  fuju_web_readback_read__deps: ['$FujuWeb'],
  fuju_web_readback_read: (canvasId, canvasIdLength, width, height, rgba) => {
    const canvas = document.getElementById(FujuWeb.text(canvasId, canvasIdLength));
    if (!canvas) return 0;
    if (!FujuWeb.readbackContext || FujuWeb.readbackContext.canvas.width !== width * 2 || FujuWeb.readbackContext.canvas.height !== height) {
      const copy = document.createElement('canvas');
      copy.width = width * 2;
      copy.height = height;
      FujuWeb.readbackContext = copy.getContext('2d', { willReadFrequently: true, alpha: false });
    }
    const context = FujuWeb.readbackContext;
    context.drawImage(canvas, 0, 0);
    const data = context.getImageData(0, 0, width * 2, height).data;
    const rowBytes = width * 8;
    let o = rgba;
    for (let y = 0; y < height; y++) {
      const row = y * rowBytes;
      for (let x = 0; x < width; x++) {
        const left = row + x * 4;
        HEAPU8[o] = data[left];
        HEAPU8[o + 1] = data[left + 1];
        HEAPU8[o + 2] = data[left + 2];
        HEAPU8[o + 3] = data[left + width * 4];
        o += 4;
      }
    }
    return 1;
  },

  fuju_web_preferred_canvas_format: () =>
    navigator.gpu && navigator.gpu.getPreferredCanvasFormat() === 'rgba8unorm' ? 1 : 2,

  // The appearance media queries, in the order of the flags fuju_web_appearance writes.
  fuju_web_appearance__deps: ['$FujuWeb'],
  fuju_web_appearance: (values) => {
    const q = (query) => globalThis.matchMedia && matchMedia(query).matches;
    const forced = q('(forced-colors: active)');
    let flags = 0;
    if (q('(prefers-color-scheme: dark)')) flags |= 1;
    if (q('(prefers-contrast: more)') || forced) flags |= 2;
    if (forced) flags |= 4;
    if (q('(prefers-reduced-motion: reduce)')) flags |= 8;
    // CSS system colours resolve through a style: an unsupported keyword (AccentColor in Chrome) leaves the
    // property empty. getComputedStyle answers rgb()/rgba() for every supported one.
    if (!FujuWeb.probe) {
      FujuWeb.probe = document.createElement('span');
      FujuWeb.probe.style.cssText = 'position:absolute;width:0;height:0;overflow:hidden;visibility:hidden;';
      FujuWeb.probe.setAttribute('aria-hidden', 'true');
    }
    const probe = FujuWeb.probe;
    if (!probe.isConnected) document.body.appendChild(probe);
    const colour = (keyword, out) => {
      probe.style.color = '';
      probe.style.color = keyword;
      if (!probe.style.color) return false;
      const m = /rgba?\(([^)]*)\)/.exec(getComputedStyle(probe).color);
      if (!m) return false;
      const parts = m[1].split(/[\s,\/]+/).filter((p) => p.length > 0).map(Number);
      const o = (values >> 3) + out;
      HEAPF64[o] = parts[0] / 255;
      HEAPF64[o + 1] = parts[1] / 255;
      HEAPF64[o + 2] = parts[2] / 255;
      HEAPF64[o + 3] = parts.length > 3 ? parts[3] : 1;
      return true;
    };
    if (colour('AccentColor', 1)) flags |= 16;
    const palette = ['Canvas', 'CanvasText', 'ButtonFace', 'ButtonText', 'Highlight', 'HighlightText', 'GrayText', 'LinkText'];
    for (let i = 0; i < palette.length; i++) colour(palette[i], 5 + i * 4);
    HEAPF64[values >> 3] = flags;
  },

  // A permission's state, now and on each change: 0 prompt (also for a name the browser does not know), 1 granted,
  // 2 denied.
  fuju_web_permission_watch__deps: ['$FujuWeb'],
  fuju_web_permission_watch: (id, namePtr, nameLength) => {
    const name = FujuWeb.text(namePtr, nameLength);
    const state = (s) => s === 'granted' ? 1 : s === 'denied' ? 2 : 0;
    const report = (value) => FujuWeb.deliver(() => FujuWeb.call(FujuWeb.PERMISSION, id, value));
    let query;
    try {
      query = navigator.permissions ? navigator.permissions.query({ name }) : null;
    } catch {
      query = null;
    }
    // 3: the browser cannot say (no Permissions API, or a name it does not know, as Firefox for "camera").
    if (!query) {
      queueMicrotask(() => report(3));
      return;
    }
    query.then((status) => {
      report(state(status.state));
      status.addEventListener('change', () => report(state(status.state)));
    }, () => report(3));
  },

  fuju_web_locale__deps: ['$FujuWeb'],
  fuju_web_locale: () => {
    const settings = new Intl.DateTimeFormat(undefined, { hour: 'numeric' }).resolvedOptions();
    const languages = navigator.languages?.length ? navigator.languages : [navigator.language];
    const text = [settings.locale, settings.hour12 ? 12 : 24, ...languages].join(',');
    return FujuWeb.writeStrings(text) ? text.length : 0;
  },

  fuju_web_observe_appearance__deps: ['$FujuWeb'],
  fuju_web_observe_appearance: (observe) => {
    if (!FujuWeb.appearanceQueries) {
      FujuWeb.appearanceQueries = ['(prefers-color-scheme: dark)', '(prefers-contrast: more)', '(forced-colors: active)',
        '(prefers-reduced-motion: reduce)'].map((query) => matchMedia(query));
      FujuWeb.onAppearance = () => FujuWeb.deliver(() => FujuWeb.call(FujuWeb.APPEARANCE));
    }
    window.removeEventListener('languagechange', FujuWeb.onAppearance);
    if (observe) window.addEventListener('languagechange', FujuWeb.onAppearance);
    for (const query of FujuWeb.appearanceQueries) {
      query.removeEventListener('change', FujuWeb.onAppearance);
      if (observe) query.addEventListener('change', FujuWeb.onAppearance);
    }
  },

  fuju_web_fetch_bytes__deps: ['$FujuWeb'],
  fuju_web_fetch_bytes: (request, urlPtr, urlLength) => {
    const url = FujuWeb.text(urlPtr, urlLength);
    fetch(url).then(
      async (response) => {
        if (!response.ok) {
          FujuWeb.deliver(() => FujuWeb.call(FujuWeb.FETCH, request, response.status, 0));
          return;
        }
        const bytes = new Uint8Array(await response.arrayBuffer());
        FujuWeb.deliver(() => {
          if (!FujuWeb.writeBytes(bytes)) {
            FujuWeb.call(FujuWeb.FETCH, request, -2, 0);
            return;
          }
          FujuWeb.call(FujuWeb.FETCH, request, 0, bytes.length);
        });
      },
      () => {
        FujuWeb.deliver(() => FujuWeb.call(FujuWeb.FETCH, request, -1, 0));
      });
  },

  fuju_web_image_info__deps: ['$FujuWeb'],
  fuju_web_image_info: (request, dataPtr, length) => {
    const copy = HEAPU8.slice(dataPtr, dataPtr + length);
    FujuWeb.decodeImage(request, copy, false, 0, 0).catch((e) => FujuWeb.imageError(request, e && e.message ? e.message : e));
  },

  fuju_web_image_decode__deps: ['$FujuWeb'],
  fuju_web_image_decode: (request, dataPtr, length, desiredWidth, desiredHeight) => {
    const copy = HEAPU8.slice(dataPtr, dataPtr + length);
    FujuWeb.decodeImage(request, copy, true, desiredWidth, desiredHeight).catch((e) => FujuWeb.imageError(request, e && e.message ? e.message : e));
  },

  // Text no font of the application covers, in the browser's own fonts (Shared/Typography/IFallbackGlyphSource.cs).
  // Measures text at a size in CSS pixels into out: the advance, the font's ascent and descent, and how far the ink
  // reaches left of the origin, right of it, above the baseline and below it.
  fuju_web_text_measure__deps: ['$FujuWeb'],
  fuju_web_text_measure: (text, length, family, familyLength, language, languageLength, weight, italic, rtl, size, out) => {
    const ctx = FujuWeb.textContext(FujuWeb.text(family, familyLength), FujuWeb.text(language, languageLength), weight, italic, rtl, size);
    const m = ctx.measureText(FujuWeb.text(text, length));
    const ascent = m.fontBoundingBoxAscent, descent = m.fontBoundingBoxDescent;
    HEAPF64.set([m.width, ascent >= 0 ? ascent : size * 0.8, descent >= 0 ? descent : size * 0.2,
      m.actualBoundingBoxLeft, m.actualBoundingBoxRight, m.actualBoundingBoxAscent, m.actualBoundingBoxDescent], out >> 3);
  },

  // Draws text in black with its origin at (x, y) of a width by height canvas and copies the pixels, unpremultiplied
  // RGBA, to pixels.
  fuju_web_text_draw__deps: ['$FujuWeb'],
  fuju_web_text_draw: (text, length, family, familyLength, language, languageLength, weight, italic, rtl, size, x, y, width, height, pixels) => {
    const ctx = FujuWeb.textContext(FujuWeb.text(family, familyLength), FujuWeb.text(language, languageLength), weight, italic, rtl, size);
    const canvas = ctx.canvas;
    if (canvas.width < width || canvas.height < height) {
      canvas.width = Math.max(canvas.width, width);
      canvas.height = Math.max(canvas.height, height);
      FujuWeb.textFont = null; // resizing resets the context's state
      FujuWeb.textContext(FujuWeb.text(family, familyLength), FujuWeb.text(language, languageLength), weight, italic, rtl, size);
    }
    ctx.clearRect(0, 0, width, height);
    // Browsers move the baseline of level text to a whole pixel. Text that slopes keeps the fraction asked for: one pixel in
    // 2000 is enough for that (Chromium takes one in 4000 for level) and too little to see.
    ctx.setTransform(1, 5e-4, 0, 1, 0, 0);
    ctx.fillText(FujuWeb.text(text, length), x, y);
    ctx.setTransform(1, 0, 0, 1, 0, 0);
    HEAPU8.set(ctx.getImageData(0, 0, width, height).data, pixels);
  },

  // Listen on the surface so replacing its canvas keeps the target. A child gets dragenter before the
  // previous child gets dragleave. Count the pair as one drag across the canvas and its input elements.
  fuju_web_enable_drop__deps: ['$FujuWeb'],
  fuju_web_enable_drop: (id) => {
    const w = FujuWeb.windows.get(id) || FujuWeb.popups.get(id);
    if (!w || w.closed) return;
    let depth = 0;
    const send = (e, phase) => {
      const transfer = e.dataTransfer;
      const [x, y] = FujuWeb.position(w, e);
      const modifiers = FujuWeb.modifiers(e);
      const copy = transfer && /^(all|uninitialized|copy|copyLink|copyMove)$/.test(transfer.effectAllowed);
      // Only drop can access the files, and it must take them before the event returns.
      const files = phase === 3 && copy ? Array.from(transfer.files) : [];
      const effect = FujuWeb.deliver(() => {
        if (w.closed) return 0;
        const first = FujuWeb.nextFile;
        const text = files.length ? FujuWeb.fileEntries(files) : '';
        if (text && !FujuWeb.writeStrings(text)) {
          for (let n = first; n < FujuWeb.nextFile; n++) FujuWeb.files.delete(n);
          return FujuWeb.call(FujuWeb.DROP, id, 2, x, y, 0, modifiers, 0);
        }
        return FujuWeb.call(FujuWeb.DROP, id, phase, x, y, copy ? 1 : 0, modifiers, text.length);
      });
      if (transfer && phase !== 2) transfer.dropEffect = effect === 1 ? 'copy' : 'none';
    };
    const handle = (e) => {
      if (e.type === 'dragleave') {
        if (depth && --depth === 0) send(e, 2);
        return;
      }
      if (!e.dataTransfer || !e.dataTransfer.types.includes('Files')) return;
      e.preventDefault(); // A refused drop must not navigate away from the application.
      if (e.type === 'dragenter') {
        if (++depth === 1) send(e, 0);
      } else {
        if (!depth) { depth = 1; send(e, 0); }
        if (e.type === 'drop') { depth = 0; send(e, 3); }
        else send(e, 1);
      }
    };
    for (const type of ['dragenter', 'dragover', 'dragleave', 'drop']) w.element.addEventListener(type, handle);
  },

  // What the page offers for files: 1 showOpenFilePicker, 2 showSaveFilePicker, 4 showDirectoryPicker (the File
  // System Access API, in secure contexts of the browsers that have it).
  fuju_web_file_features__deps: ['$FujuWeb'],
  fuju_web_file_features: () =>
    (typeof globalThis.showOpenFilePicker === 'function' ? 1 : 0) |
    (typeof globalThis.showSaveFilePicker === 'function' ? 2 : 0) |
    (typeof globalThis.showDirectoryPicker === 'function' ? 4 : 0),

  // Shows a picker (kind 0 open, 1 save, 2 folder) and answers with its items. With the File System Access API the
  // options are its own (JSON from C#), and startIn names a handle to start in; without it, an open picker is a hidden
  // <input type="file"> with accept and multiple, and the others answer nothing. The picker is asked for before this
  // returns, while the page still handles the input event that made C# ask: browsers show one only then.
  fuju_web_file_pick__deps: ['$FujuWeb'],
  fuju_web_file_pick: (request, kind, multiple, options, optionsLength, accept, acceptLength, startIn) => FujuWeb.guard(() => {
    FujuWeb.fileRequests.add(request);
    const refused = () => {
      console.warn('A file picker opens only while the page handles a click or a key press; this one was asked for at another time.');
      FujuWeb.fileResult(request, 1);
    };
    if (navigator.userActivation && !navigator.userActivation.isActive) {
      refused();
      return;
    }
    const picker = kind === 0 ? globalThis.showOpenFilePicker : kind === 1 ? globalThis.showSaveFilePicker : globalThis.showDirectoryPicker;
    if (typeof picker === 'function') {
      let shown;
      try {
        const o = JSON.parse(FujuWeb.text(options, optionsLength));
        const start = startIn ? FujuWeb.files.get(startIn) : null;
        if (start && start.kind) o.startIn = start;
        shown = picker.call(globalThis, o);
      } catch (e) {
        shown = Promise.reject(e);
      }
      shown.then(
        (chosen) => FujuWeb.fileItems(request, Array.isArray(chosen) ? chosen : [chosen]),
        (e) => {
          if (e && e.name === 'AbortError') FujuWeb.fileResult(request, 1);
          else if (e && e.name === 'SecurityError') refused();
          else FujuWeb.fileError(request, e);
        });
      return;
    }
    if (kind !== 0) {
      FujuWeb.fileResult(request, 1);
      return;
    }
    const input = document.createElement('input');
    input.type = 'file';
    input.multiple = multiple !== 0;
    const types = FujuWeb.text(accept, acceptLength);
    if (types) input.accept = types;
    input.tabIndex = -1;
    input.setAttribute('aria-hidden', 'true');
    input.style.cssText = 'position:fixed;left:0;top:0;width:1px;height:1px;opacity:0;pointer-events:none;';
    let answered = false;
    const answer = (files) => {
      if (answered) return;
      answered = true;
      input.remove();
      if (files && files.length > 0) FujuWeb.fileItems(request, Array.from(files));
      else FujuWeb.fileResult(request, 1);
    };
    // Browsers without the cancel event leave a cancelled picker unanswered.
    input.addEventListener('change', () => answer(input.files));
    input.addEventListener('cancel', () => answer(null));
    document.body.appendChild(input);
    input.click();
  }),

  // Forgets a request C# no longer waits for; its answer is dropped.
  fuju_web_file_cancel__deps: ['$FujuWeb'],
  fuju_web_file_cancel: (request) => {
    FujuWeb.fileRequests.delete(request);
  },

  // Lets go of what C# held by number.
  fuju_web_file_release__deps: ['$FujuWeb'],
  fuju_web_file_release: (id) => {
    const value = FujuWeb.files.get(id);
    FujuWeb.files.delete(id);
    if (value && value.stream && value.chain) value.chain.then(() => value.stream.close()).catch(() => value.stream.abort().catch(() => {}));
  },

  // Reads a file (a handle, after asking for read access if needed, or a File) into memory; answers with the bytes'
  // number and their length, for fuju_web_file_take.
  fuju_web_file_read__deps: ['$FujuWeb'],
  fuju_web_file_read: (request, id) => FujuWeb.fileTask(request, async () => {
    let file = FujuWeb.files.get(id);
    if (file && file.kind === 'file') {
      await FujuWeb.permit(file, 'read');
      file = await file.getFile();
    }
    if (!(file instanceof Blob)) throw new DOMException('The file is no longer available.', 'NotFoundError');
    const bytes = new Uint8Array(await file.arrayBuffer());
    FujuWeb.fileResult(request, 0, () => ({ handle: FujuWeb.keepFile(bytes), number: bytes.length }));
  }),

  // Copies bytes a read left into C#'s memory and lets go of them.
  fuju_web_file_take__deps: ['$FujuWeb'],
  fuju_web_file_take: (id, destination, length) => {
    const bytes = FujuWeb.files.get(id);
    FujuWeb.files.delete(id);
    if (bytes instanceof Uint8Array) HEAPU8.set(bytes.subarray(0, length), destination);
  },

  // Opens a file handle for writing (createWritable, after asking for write access if needed); answers with the
  // writable's number.
  fuju_web_file_write_open__deps: ['$FujuWeb'],
  fuju_web_file_write_open: (request, id) => FujuWeb.fileTask(request, async () => {
    const handle = FujuWeb.fileHandle(id, 'file');
    await FujuWeb.permit(handle, 'readwrite');
    const stream = await handle.createWritable();
    FujuWeb.fileResult(request, 0, () => ({ handle: FujuWeb.keepFile({ stream, chain: Promise.resolve() }) }),
      () => stream.abort().catch(() => {}));
  }),

  // Queues bytes, copied now, to be written after those before them; request 0 asks for no answer.
  fuju_web_writable_write__deps: ['$FujuWeb'],
  fuju_web_writable_write: (request, id, data, length) => {
    const w = FujuWeb.files.get(id);
    if (!w || !w.stream) {
      FujuWeb.fileSettle(request, Promise.reject(new DOMException('The file is closed.', 'InvalidStateError')));
      return;
    }
    const chunk = HEAPU8.slice(data, data + length);
    w.chain = w.chain.then(() => w.stream.write(chunk));
    FujuWeb.fileSettle(request, w.chain);
  },

  // Answers once every queued write is done, or with the first that failed.
  fuju_web_writable_flush__deps: ['$FujuWeb'],
  fuju_web_writable_flush: (request, id) => {
    const w = FujuWeb.files.get(id);
    FujuWeb.fileSettle(request, w && w.stream ? w.chain : Promise.resolve());
  },

  // Closes a writable after its queued writes, which saves what they wrote; after a failed write it is discarded.
  fuju_web_writable_close__deps: ['$FujuWeb'],
  fuju_web_writable_close: (request, id) => {
    const w = FujuWeb.files.get(id);
    FujuWeb.files.delete(id);
    if (!w || !w.stream) {
      FujuWeb.fileSettle(request, Promise.resolve());
      return;
    }
    FujuWeb.fileSettle(request, w.chain.then(() => w.stream.close(), (e) => {
      w.stream.abort().catch(() => {});
      throw e;
    }));
  },

  // Lists a folder handle's entries, after asking for read access if needed.
  fuju_web_folder_list__deps: ['$FujuWeb'],
  fuju_web_folder_list: (request, id) => FujuWeb.fileTask(request, async () => {
    const folder = FujuWeb.fileHandle(id, 'directory');
    await FujuWeb.permit(folder, 'read');
    const entries = [];
    for await (const entry of folder.values()) entries.push(entry);
    FujuWeb.fileItems(request, entries);
  }),

  // Gets or creates (empty) a file of a folder handle, after asking for write access if needed.
  fuju_web_folder_create_file__deps: ['$FujuWeb'],
  fuju_web_folder_create_file: (request, id, name, nameLength) => FujuWeb.fileTask(request, async () => {
    const folder = FujuWeb.fileHandle(id, 'directory');
    const fileName = FujuWeb.text(name, nameLength);
    await FujuWeb.permit(folder, 'readwrite');
    FujuWeb.fileItems(request, [await folder.getFileHandle(fileName, { create: true })]);
  }),

  // Stores a handle in the application's database under a key. 1 when it is being stored, 0 when there is nothing to
  // store (not a handle, no IndexedDB).
  fuju_web_file_remember__deps: ['$FujuWeb'],
  fuju_web_file_remember: (id, key, keyLength, database, databaseLength) => {
    const handle = FujuWeb.files.get(id);
    if (!handle || !handle.kind || !globalThis.indexedDB) return 0;
    const k = FujuWeb.text(key, keyLength);
    FujuWeb.openFileDatabase(FujuWeb.text(database, databaseLength))
      .then((db) => FujuWeb.fileStore(db, 'readwrite', (store) => store.put(handle, k)))
      .catch((e) => console.warn('A file could not be remembered: ' + ((e && e.message) || e)));
    return 1;
  },

  // Answers with the handle stored under a key, or with nothing when there is none, the user has refused access, or a
  // handle the page may read no longer exists. A handle whose access the browser would ask for again is answered:
  // its first read or write asks.
  fuju_web_file_restore__deps: ['$FujuWeb'],
  fuju_web_file_restore: (request, key, keyLength, database, databaseLength) => {
    FujuWeb.fileRequests.add(request);
    const k = FujuWeb.text(key, keyLength);
    const name = FujuWeb.text(database, databaseLength);
    (async () => {
      if (!globalThis.indexedDB) return null;
      const db = await FujuWeb.openFileDatabase(name);
      const handle = await FujuWeb.fileStore(db, 'readonly', (store) => store.get(k));
      if (!handle || !handle.kind) return null;
      const state = handle.queryPermission ? await handle.queryPermission({ mode: 'read' }) : 'granted';
      if (state === 'denied') return null;
      if (state === 'granted') {
        try {
          if (handle.kind === 'file') await handle.getFile();
          else for await (const _ of handle.keys()) break;
        } catch (e) {
          if (e && e.name === 'NotFoundError') return null;
        }
      }
      return handle;
    })().then(
      (handle) => (handle ? FujuWeb.fileItems(request, [handle]) : FujuWeb.fileResult(request, 1)),
      () => FujuWeb.fileResult(request, 1));
  },

  // Offers bytes as a download under a name, the browser's way of saving without a save picker. The object URL is
  // revoked a minute later: no event says when the browser has read it.
  fuju_web_file_download__deps: ['$FujuWeb'],
  fuju_web_file_download: (name, nameLength, data, length) => FujuWeb.guard(() => {
    const url = URL.createObjectURL(new Blob([HEAPU8.slice(data, data + length)], { type: 'application/octet-stream' }));
    const link = document.createElement('a');
    link.href = url;
    link.download = FujuWeb.text(name, nameLength);
    link.style.display = 'none';
    document.body.appendChild(link);
    link.click();
    link.remove();
    setTimeout(() => URL.revokeObjectURL(url), 60000);
  }),

  fuju_web_log__deps: ['$FujuWeb'],
  fuju_web_log: (level, text, length) => {
    const message = FujuWeb.text(text, length);
    if (level >= 2) console.error(message);
    else if (level === 1) console.warn(message);
    else console.log(message);
  },
});
