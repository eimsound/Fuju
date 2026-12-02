// Starts a Fuju application in the page. Hand-written, no dependencies; loaded by index.html as a module.
//
// The host element (id="fuju", else [data-fuju], else the body) carries the state, for styles and for pages that
// embed the application:
//   data-fuju-loading            until the first frame has been drawn (removed then)
//   data-fuju-active-backend     "webgpu" or "webgl", once chosen
//   data-fuju-failed             the application failed; the text of the .fuju-failed child is the error
//   data-fuju-exited             the application ended
// and dispatches the events fuju:backend, fuju:first-frame, fuju:error and fuju:exit.
//
// The page may set globalThis.fujuConfig = { arguments: [...], environment: { NAME: 'value' } } before this runs.

const host = document.getElementById('fuju') || document.querySelector('[data-fuju]') || document.body;

function fail(error) {
  let text = String(error);
  if (error && error.stack) {
    const stack = String(error.stack);
    text = text && !stack.includes(text) ? text + '\n' + stack : stack;
  }
  host.removeAttribute('data-fuju-loading');
  host.setAttribute('data-fuju-failed', '');
  const box = host.querySelector('.fuju-failed');
  if (box && !box.textContent) box.textContent = text;
  console.error(text);
}

host.addEventListener('fuju:error', (e) => fail(e.detail.message));

// .NET 11's dotnet.js (the Mono browser runtime, src/mono/browser/runtime/loader/polyfills.ts) asserts, once, while
// the module is evaluated, that crypto.subtle exists. Browsers provide it only in secure contexts, so on a plain-HTTP
// LAN address the runtime would not start at all. Nothing in the runtime needs it afterwards (its one use, a cache key
// with interpreterPgo, checks for it first), so an empty object stands in only while dotnet.js is evaluated and is
// removed again: the runtime and the page then see the browser's own environment. Remove the shim when a runtime
// upgrade, without it, starts from a plain-HTTP LAN address and passes the WebGL 2 tests (PlatformTests'
// PlainHttpOnTheLanStartsWithWebGl, CounterTests), or when plain-HTTP LAN access stops being a requirement.
async function importDotnet() {
  const shim = globalThis.crypto && typeof globalThis.crypto.subtle !== 'object';
  if (shim) Object.defineProperty(globalThis.crypto, 'subtle', { value: {}, configurable: true });
  try {
    return await import('./_framework/dotnet.js');
  } finally {
    if (shim) delete globalThis.crypto.subtle;
  }
}

try {
  const { dotnet } = await importDotnet();
  const config = globalThis.fujuConfig || {};
  let builder = dotnet.withApplicationArguments(...(config.arguments || []));
  for (const [name, value] of Object.entries(config.environment || {})) builder = builder.withEnvironmentVariable(name, value);
  const runtime = await builder.create();
  const code = await runtime.runMain();
  if (code !== 0 && !host.hasAttribute('data-fuju-failed')) fail(new Error('The application exited with code ' + code + '.'));
} catch (error) {
  if (!host.hasAttribute('data-fuju-failed')) fail(error);
}
