// The test page: starts the runtime like Fuju.Web's host/fuju.js (including its crypto.subtle shim for plain-HTTP
// origins), then exposes the application's test functions as globalThis.fujuTest for the test process, which
// drives the page through the browser's automation protocol.
//
// Query parameters: app=events|counter, inactive=1, fuju-backend=webgpu|webgl (read by Fuju.Web itself).

const params = new URLSearchParams(location.search);
const state = globalThis.fujuState = {
  marks: { 'test.js': performance.now() },
  errors: [],
  ready: false,
  backend: null,
  firstFrame: null,
  exited: false,
  failed: null,
};

for (const level of ['error', 'warn']) {
  const original = console[level].bind(console);
  console[level] = (...args) => { state.errors.push(level + ': ' + args.map(String).join(' ')); original(...args); };
}
addEventListener('error', (e) => state.errors.push('error: ' + (e.error && e.error.stack || e.message)));
addEventListener('unhandledrejection', (e) => state.errors.push('rejection: ' + (e.reason && e.reason.stack || e.reason)));

const host = document.getElementById('fuju');
host.addEventListener('fuju:backend', (e) => { state.backend = e.detail; state.marks.backend = performance.now(); });
host.addEventListener('fuju:first-frame', (e) => { state.firstFrame = e.detail.time; state.marks['first-frame'] = e.detail.time; });
host.addEventListener('fuju:exit', () => { state.exited = true; });
host.addEventListener('fuju:error', (e) => { state.failed = e.detail.message; });

// The same crypto.subtle shim as host/fuju.js: present only while dotnet.js is evaluated.
async function importDotnet() {
  const shim = globalThis.crypto && typeof globalThis.crypto.subtle !== 'object';
  if (shim) {
    Object.defineProperty(globalThis.crypto, 'subtle', { value: {}, configurable: true });
    state.cryptoShim = true;
  }
  try {
    return await import('./_framework/dotnet.js');
  } finally {
    if (shim) delete globalThis.crypto.subtle;
  }
}

let glCanvas = null;
try {
  const { dotnet } = await importDotnet();
  state.marks['dotnet.js'] = performance.now();
  const runtime = await dotnet.create();
  state.marks['runtime-ready'] = performance.now();
  runtime.setModuleImports('test-page', {
    query: (name) => params.get(name) || '',
    mark: (name) => { state.marks[name] = performance.now(); },
    ready: () => { state.ready = true; state.marks.ready = performance.now(); },
    glCanvas: () => {
      if (!glCanvas) {
        glCanvas = document.createElement('canvas');
        glCanvas.id = 'fuju-test-gl';
        glCanvas.width = 1;
        glCanvas.height = 1;
        glCanvas.style.cssText = 'position:fixed;left:0;top:0;width:1px;height:1px;opacity:0;pointer-events:none;';
        document.body.appendChild(glCanvas);
      }
      return glCanvas.id;
    },
  });
  const exports = await runtime.getAssemblyExports('Fuju.Web.TestApp');
  const api = exports.Fuju.Web.TestApp.TestApi;
  globalThis.fujuTest = {
    info: () => JSON.parse(api.Info()),
    events: () => api.Events(),
    appearance: () => JSON.parse(api.Appearance()),
    requestFrame: () => api.RequestFrame(),
    setTextInput: (active, purpose, x, y, w, h) => api.SetTextInput(active, purpose, x, y, w, h),
    setCursor: (shape) => api.SetCursor(shape),
    openSecondWindow: () => api.OpenSecondWindow(),
    closeWindow: () => api.CloseWindow(),
    quit: () => api.Quit(),
    postOrder: () => api.PostOrder(),
    simulateGpuLoss: () => api.SimulateGpuLoss(),
    throwFromCallback: () => api.ThrowFromCallback(),
    checks: () => JSON.parse(api.RunChecks()),
    render: (backend, script) => api.Render(backend, script),
    maxTextureSize: (backend) => api.MaxTextureSize(backend),
    textureChecks: (backend) => api.TextureChecks(backend),
    layerChecks: (backend) => JSON.parse(api.LayerChecks(backend)),
    // Reads the window's canvas as the page shows it, through a 2D canvas: base64 RGBA.
    readCanvas: (id) => {
      const source = document.getElementById(id || host.querySelector('canvas').id);
      const copy = document.createElement('canvas');
      copy.width = source.width;
      copy.height = source.height;
      const context = copy.getContext('2d', { willReadFrequently: true });
      context.drawImage(source, 0, 0);
      const data = context.getImageData(0, 0, copy.width, copy.height).data;
      let binary = '';
      for (let i = 0; i < data.length; i += 0x8000) binary += String.fromCharCode.apply(null, data.subarray(i, i + 0x8000));
      return { width: copy.width, height: copy.height, rgba: btoa(binary) };
    },
    // Draws the window's scene and reads the canvas in the same task, before the browser presents it.
    renderAndRead: () => { api.RenderNow(); return globalThis.fujuTest.readCanvas(); },
    loseContext: () => {
      const canvas = host.querySelector('canvas');
      const gl = canvas.getContext('webgl2');
      const extension = gl && gl.getExtension('WEBGL_lose_context');
      if (!extension) return false;
      state.loseContext = extension;
      extension.loseContext();
      return true;
    },
    restoreContext: () => { if (state.loseContext) state.loseContext.restoreContext(); },
  };
  state.marks['api-ready'] = performance.now();
  const code = await runtime.runMain();
  state.exitCode = code;
} catch (error) {
  const message = String(error);
  const stack = error && error.stack ? String(error.stack) : '';
  // Firefox/SpiderMonkey omits the error message from error.stack; also keep fuju:error's full message if already set.
  const text = stack ? (message && !stack.includes(message) ? message + '\n' + stack : stack) : message;
  if (!state.failed) state.failed = text;
  state.errors.push('startup: ' + text);
}
