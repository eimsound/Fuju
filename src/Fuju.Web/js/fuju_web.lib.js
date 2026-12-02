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
    channel: null,
    pendingRead: -1,
    pendingCopy: null,
    pendingCopyHtml: null,
    keyDispatching: false,
    keyKeepsDefault: false,
    host: null,
    firstFrameReported: false,
    uriFrame: null,

    // Callback slots; the order matches Browser.Callbacks in C#.
    FRAME: 0, RESIZE: 1, POINTER: 2, WHEEL: 3, KEY: 4, TEXT: 5, FOCUS: 6, CLIPBOARD: 7, POSTED: 8,
    CONTEXT: 9, SCRATCH: 10, APPEARANCE: 11,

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

    text(pointer, length) {
      return length > 0 ? UTF16ToString(pointer, length * 2) : '';
    },

    hostElement() {
      if (FujuWeb.host) return FujuWeb.host;
      FujuWeb.host = document.getElementById('fuju') || document.querySelector('[data-fuju]') || document.body;
      return FujuWeb.host;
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

    pointer(w, e, kind, button, clicks) {
      const [x, y] = FujuWeb.position(w, e);
      const type = e.pointerType === 'touch' ? 1 : e.pointerType === 'pen' ? 2 : 0;
      const id = type === 0 ? 0 : e.pointerId >>> 0;
      FujuWeb.deliver(() => FujuWeb.call(FujuWeb.POINTER, w.id, kind, id, type, button, clicks, x, y, FujuWeb.modifiers(e)));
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
        FujuWeb.focusInput(w);
        const b = FujuWeb.button(e.button);
        if (b > 0) FujuWeb.pointer(w, e, FujuWeb.DOWN, b, e.detail);
      });
      on('mouseup', (e) => {
        const b = FujuWeb.button(e.button);
        if (b > 0) FujuWeb.pointer(w, e, FujuWeb.UP, b, e.detail);
      });
      on('pointerdown', (e) => {
        try { canvas.setPointerCapture(e.pointerId); } catch (_) { /* the pointer is already gone */ }
        if (e.pointerType === 'mouse') return;
        // Suppresses the compatibility mouse events (mousedown, mouseup) the browser would send after a touch or
        // pen press, which would arrive as a second press of the mouse.
        e.preventDefault();
        FujuWeb.focusInput(w);
        const b = FujuWeb.button(e.button);
        if (b > 0) FujuWeb.pointer(w, e, FujuWeb.DOWN, b, 0);
      });
      on('pointerup', (e) => {
        if (e.pointerType === 'mouse') return;
        const b = FujuWeb.button(e.button);
        if (b > 0) FujuWeb.pointer(w, e, FujuWeb.UP, b, 0);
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
      on('pointercancel', (e) => FujuWeb.pointer(w, e, FujuWeb.CANCEL, 0, 0));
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
        FujuWeb.deliver(() => FujuWeb.call(FujuWeb.WHEEL, w.id, x, y, e.deltaX, e.deltaY, e.deltaMode, notched, FujuWeb.modifiers(e)));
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

    focusInput(w) {
      const input = w.textInput.active && w.textInput.purpose === 2 ? w.password : w.input;
      if (document.activeElement !== input) input.focus({ preventScroll: true });
    },

    createInput(w, tag) {
      const input = document.createElement(tag);
      if (tag === 'input') input.type = 'password';
      input.setAttribute('autocomplete', 'off');
      input.setAttribute('autocorrect', 'off');
      input.setAttribute('autocapitalize', 'off');
      input.setAttribute('spellcheck', 'false');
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
      FujuWeb.attachInput(w, input);
      return input;
    },

    sendText(w, kind, text, start, length) {
      if (!FujuWeb.writeStrings(text)) return;
      FujuWeb.deliver(() => FujuWeb.call(FujuWeb.TEXT, w.id, kind, text.length, start, length));
    },

    reportComposition(w, input) {
      if (!w.composing) return;
      const text = input.value;
      const start = input.selectionStart || 0;
      const length = Math.max(0, (input.selectionEnd || 0) - start);
      if (text === w.lastComposition && start === w.lastSelection && length === w.lastSelectionLength) return;
      w.lastComposition = text;
      w.lastSelection = start;
      w.lastSelectionLength = length;
      FujuWeb.sendText(w, 2, text, start, length);
    },

    attachInput(w, input) {
      const on = (type, fn) => input.addEventListener(type, fn);
      on('keydown', (e) => {
        if (e.isComposing || e.keyCode === 229) return; // the input method owns the key
        FujuWeb.key(w, e, 0);
      });
      on('keyup', (e) => {
        if (e.isComposing) return;
        FujuWeb.key(w, e, 1);
      });
      on('beforeinput', (e) => {
        if (!w.textInput.active) e.preventDefault();
      });
      on('input', (e) => {
        if (!w.textInput.active) { input.value = ''; return; }
        if (e.isComposing || w.composing) { FujuWeb.reportComposition(w, input); return; }
        const type = e.inputType || '';
        if (type === 'insertCompositionText' || type === 'insertFromComposition' || w.compositionJustEnded) return;
        if (type === 'insertText' || type === 'insertReplacementText') {
          const data = e.data !== null && e.data !== undefined ? e.data : input.value;
          if (data) FujuWeb.sendText(w, 0, data, 0, 0);
        } else if ((type === 'insertLineBreak' || type === 'insertParagraph') && w.textInput.purpose === 1) {
          FujuWeb.sendText(w, 0, '\n', 0, 0);
        }
        input.value = '';
      });
      on('compositionstart', () => {
        if (!w.textInput.active || w.discardComposition) return;
        w.composing = true;
        w.lastComposition = null;
        input.value = '';
        FujuWeb.sendText(w, 1, '', 0, 0);
      });
      // The element's value and selection change after compositionupdate: the input event that follows reports
      // the update. A later task reports what changed without an input event (the caret moving inside the
      // composition); reportComposition drops repeats.
      on('compositionupdate', () => setTimeout(() => FujuWeb.reportComposition(w, input), 0));
      on('compositionend', (e) => {
        if (!w.composing) return;
        w.composing = false;
        if (w.discardComposition) return;
        const data = e.data || '';
        if (data) FujuWeb.sendText(w, 0, data, 0, 0);
        FujuWeb.sendText(w, 3, '', 0, 0);
        w.compositionJustEnded = true;
        setTimeout(() => { w.compositionJustEnded = false; if (!w.composing) input.value = ''; }, 0);
      });
      on('focus', () => FujuWeb.setFocus(w, document.hasFocus()));
      on('blur', () => queueMicrotask(() => {
        if (document.activeElement !== w.input && document.activeElement !== w.password) FujuWeb.setFocus(w, false);
      }));
      on('paste', (e) => {
        const text = e.clipboardData ? e.clipboardData.getData('text/plain') : '';
        e.preventDefault();
        if (FujuWeb.pendingRead >= 0) {
          const request = FujuWeb.pendingRead;
          FujuWeb.pendingRead = -1;
          FujuWeb.clipboardResult(request, 1, text);
        } else if (w.textInput.active && text) {
          FujuWeb.sendText(w, 0, text, 0, 0); // a paste from the browser's own menu
        }
      });
    },

    setFocus(w, focused) {
      if (w.closed || w.focused === focused) return;
      w.focused = focused;
      if (!focused && w.composing) w.composing = false; // the platform discards it; the core ends its own
      FujuWeb.deliver(() => FujuWeb.call(FujuWeb.FOCUS, w.id, focused ? 1 : 0));
    },

    key(w, e, up) {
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
            FujuWeb.clipboardResult(request, 0, '');
          }
        }, 0);
      }
    },

    clipboardResult(request, status, text) {
      if (status === 1 && !FujuWeb.writeStrings(text)) status = 0;
      FujuWeb.deliver(() => FujuWeb.call(FujuWeb.CLIPBOARD, request, status, status === 1 ? text.length : 0));
    },

    // Without the asynchronous clipboard (plain HTTP): a copy command, allowed while handling user input, raises a
    // copy event whose handler puts the text, and the HTML if there is any, on the clipboard.
    copyCommand(value, html) {
      FujuWeb.pendingCopy = value;
      FujuWeb.pendingCopyHtml = html;
      let ok = false;
      try {
        ok = document.execCommand('copy');
      } catch (_) {
        ok = false;
      } finally {
        FujuWeb.pendingCopy = null;
        FujuWeb.pendingCopyHtml = null;
      }
      return ok ? 1 : -1;
    },
  },

  fuju_web_init__deps: ['$FujuWeb'],
  fuju_web_init: (callbacks, count, scratch, scratchChars) => {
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
      });
    });
    window.addEventListener('blur', () => { for (const w of FujuWeb.windows.values()) FujuWeb.setFocus(w, false); });
    window.addEventListener('focus', () => {
      for (const w of FujuWeb.windows.values()) {
        if (document.activeElement === w.input || document.activeElement === w.password) FujuWeb.setFocus(w, true);
      }
    });
    FujuWeb.onCopy = (e) => {
      if (FujuWeb.pendingCopy === null) return;
      e.clipboardData.setData('text/plain', FujuWeb.pendingCopy);
      if (FujuWeb.pendingCopyHtml !== null) e.clipboardData.setData('text/html', FujuWeb.pendingCopyHtml);
      e.preventDefault();
    };
    let flags = 0;
    if (globalThis.isSecureContext) flags |= 1;
    if (navigator.gpu) flags |= 2;
    if (FujuWeb.isApple()) flags |= 4;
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
      document.body.appendChild(element);
    }
    const w = {
      id, element, canvas: null, closed: false, cursor: 0, frameRequested: false, frameHandle: 0, metrics: null,
      focused: false, composing: false, discardComposition: false, compositionJustEnded: false,
      lastComposition: null, lastSelection: 0, lastSelectionLength: 0,
      textInput: { active: false, purpose: 0 },
    };
    FujuWeb.windows.set(id, w);
    w.input = FujuWeb.createInput(w, 'textarea');
    w.password = FujuWeb.createInput(w, 'input');
    FujuWeb.createCanvas(w, FujuWeb.text(canvasId, canvasIdLength));
    const m = FujuWeb.measure(w, null);
    FujuWeb.applySize(w, m);
    FujuWeb.watchScale(w);
    if ((flags & 2) === 0) FujuWeb.focusInput(w);
    w.focused = document.hasFocus() && document.activeElement === w.input;
    const out = metrics >> 3;
    HEAPF64[out] = m.cssWidth;
    HEAPF64[out + 1] = m.cssHeight;
    HEAPF64[out + 2] = m.pxWidth;
    HEAPF64[out + 3] = m.pxHeight;
    HEAPF64[out + 4] = m.dpr;
    HEAPF64[out + 5] = w.focused ? 1 : 0;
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
    if (w.frameHandle) cancelAnimationFrame(w.frameHandle);
    w.observer.disconnect();
    if (w.scaleQuery) w.scaleQuery.removeEventListener('change', w.onScale);
    w.element.remove();
    FujuWeb.windows.delete(id);
  }),

  fuju_web_window_request_frame__deps: ['$FujuWeb'],
  fuju_web_window_request_frame: (id) => {
    const w = FujuWeb.windows.get(id);
    if (!w || w.frameRequested) return;
    w.frameRequested = true;
    w.frameHandle = requestAnimationFrame((time) => FujuWeb.runFrame(w, time));
  },

  fuju_web_window_set_title__deps: ['$FujuWeb'],
  fuju_web_window_set_title: (id, title, titleLength) => {
    const w = FujuWeb.windows.get(id);
    if (!w) return;
    const text = FujuWeb.text(title, titleLength);
    if (w.element.classList.contains('fuju-main-window')) document.title = text;
    else w.element.setAttribute('aria-label', text);
  },

  fuju_web_window_set_cursor__deps: ['$FujuWeb'],
  fuju_web_window_set_cursor: (id, shape) => {
    const w = FujuWeb.windows.get(id);
    if (!w) return;
    w.cursor = shape >= 0 && shape < FujuWeb.CURSORS.length ? shape : 0;
    w.canvas.style.cursor = FujuWeb.CURSORS[w.cursor];
  },

  fuju_web_window_set_text_input__deps: ['$FujuWeb'],
  fuju_web_window_set_text_input: (id, active, purpose, x, y, width, height) => FujuWeb.guard(() => {
    const w = FujuWeb.windows.get(id);
    if (!w) return;
    const was = w.textInput;
    const target = active && purpose === 2 ? w.password : w.input;
    for (const input of [w.input, w.password]) {
      input.style.left = x + 'px';
      input.style.top = y + 'px';
      input.style.width = Math.max(1, width) + 'px';
      input.style.height = Math.max(1, height) + 'px';
    }
    if (was.active === !!active && was.purpose === purpose) return;
    if (w.composing) {
      // The core has ended the composition on its side; this side drops it without reporting it.
      w.discardComposition = true;
      const hadFocus = document.activeElement === w.input || document.activeElement === w.password;
      w.input.blur();
      w.password.blur();
      w.composing = false;
      if (hadFocus) target.focus({ preventScroll: true });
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
    const focusedHere = document.activeElement === w.input || document.activeElement === w.password;
    if (focusedHere && document.activeElement !== target) target.focus({ preventScroll: true });
  }),

  fuju_web_post_wake__deps: ['$FujuWeb'],
  fuju_web_post_wake: () => FujuWeb.channel.port2.postMessage(0),

  // Returns 1 when the text is on the clipboard already, 0 when the result arrives through the clipboard
  // callback, -1 on failure.
  fuju_web_clipboard_write__deps: ['$FujuWeb'],
  fuju_web_clipboard_write: (request, text, length) => {
    const value = FujuWeb.text(text, length);
    if (navigator.clipboard && navigator.clipboard.writeText) {
      navigator.clipboard.writeText(value).then(() => FujuWeb.clipboardResult(request, 2, ''), () => FujuWeb.clipboardResult(request, 0, ''));
      return 0;
    }
    return FujuWeb.copyCommand(value, null);
  },

  // As fuju_web_clipboard_write, with HTML beside the text: one clipboard item of text/plain and text/html.
  fuju_web_clipboard_write_html__deps: ['$FujuWeb'],
  fuju_web_clipboard_write_html: (request, text, length, html, htmlLength) => {
    const value = FujuWeb.text(text, length);
    const markup = FujuWeb.text(html, htmlLength);
    if (navigator.clipboard && navigator.clipboard.write && globalThis.ClipboardItem) {
      const item = new ClipboardItem({
        'text/plain': new Blob([value], { type: 'text/plain' }),
        'text/html': new Blob([markup], { type: 'text/html' }),
      });
      navigator.clipboard.write([item]).then(() => FujuWeb.clipboardResult(request, 2, ''), () => FujuWeb.clipboardResult(request, 0, ''));
      return 0;
    }
    if (navigator.clipboard && navigator.clipboard.writeText) {
      navigator.clipboard.writeText(value).then(() => FujuWeb.clipboardResult(request, 2, ''), () => FujuWeb.clipboardResult(request, 0, ''));
      return 0;
    }
    return FujuWeb.copyCommand(value, markup);
  },

  // Returns 0 when the result will arrive through the clipboard callback, -1 when the clipboard cannot be
  // read now.
  fuju_web_clipboard_read__deps: ['$FujuWeb'],
  fuju_web_clipboard_read: (request) => {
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

  fuju_web_observe_appearance__deps: ['$FujuWeb'],
  fuju_web_observe_appearance: (observe) => {
    if (!FujuWeb.appearanceQueries) {
      FujuWeb.appearanceQueries = ['(prefers-color-scheme: dark)', '(prefers-contrast: more)', '(forced-colors: active)',
        '(prefers-reduced-motion: reduce)'].map((query) => matchMedia(query));
      FujuWeb.onAppearance = () => FujuWeb.deliver(() => FujuWeb.call(FujuWeb.APPEARANCE));
    }
    for (const query of FujuWeb.appearanceQueries) {
      query.removeEventListener('change', FujuWeb.onAppearance);
      if (observe) query.addEventListener('change', FujuWeb.onAppearance);
    }
  },

  fuju_web_log__deps: ['$FujuWeb'],
  fuju_web_log: (level, text, length) => {
    const message = FujuWeb.text(text, length);
    if (level >= 2) console.error(message);
    else if (level === 1) console.warn(message);
    else console.log(message);
  },
});
