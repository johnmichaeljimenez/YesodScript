import { dotnet } from './_framework/dotnet.js';

const status = document.getElementById('status');
const canvas = document.getElementById('canvas');
const supportsDvh =
  typeof CSS !== 'undefined' &&
  typeof CSS.supports === 'function' &&
  CSS.supports('height', '100dvh');
const viewportHeightUnit = supportsDvh ? 'dvh' : 'vh';
const viewportHeight = supportsDvh ? '100dvh' : '100vh';

const yesodCommandHandlers = new Map();
const yesodApi = {
  config: null,
  on(command, handler) {
    if (typeof command !== 'string' || typeof handler !== 'function') {
      return () => {};
    }
    let handlers = yesodCommandHandlers.get(command);
    if (!handlers) {
      handlers = new Set();
      yesodCommandHandlers.set(command, handlers);
    }
    handlers.add(handler);
    return () => handlers.delete(handler);
  },
  off(command, handler) {
    yesodCommandHandlers.get(command)?.delete(handler);
  },
};
globalThis.Yesod = yesodApi;
globalThis.__yesodWebSend = (command, args = '') => {
  if (typeof command !== 'string' || !command) return;
  const detail = { command, args: args == null ? '' : String(args) };

  let handled = false;
  const handlers = yesodCommandHandlers.get(command);
  if (handlers) {
    for (const handler of Array.from(handlers)) {
      handled = true;
      try {
        handler(detail.args, detail);
      } catch (err) {
        console.error(`[Yesod] "${command}" handler failed:`, err);
      }
    }
  }

  if (!handled) {
    const direct = globalThis[command];
    if (typeof direct === 'function') {
      try {
        direct.call(globalThis, detail.args, detail);
      } catch (err) {
        console.error(`[Yesod] "${command}" function failed:`, err);
      }
    }
  }

  window.dispatchEvent(new CustomEvent('yesod:command', { detail }));
};

async function tryFetchOk(url) {
  try {
    const response = await fetch(url, { cache: 'no-store' });
    return response.ok ? response : null;
  } catch {
    return null;
  }
}

async function loadOptionalGameWebAssets() {
  const cssUrl = './game/webgl/custom.css';
  if (await tryFetchOk(cssUrl)) {
    const link = document.createElement('link');
    link.rel = 'stylesheet';
    link.href = cssUrl;
    link.dataset.yesodCustom = 'css';
    await new Promise((resolve) => {
      link.onload = resolve;
      link.onerror = resolve;
      document.head.appendChild(link);
    });
  }

  const jsUrl = './game/webgl/custom.js';
  if (await tryFetchOk(jsUrl)) {
    const script = document.createElement('script');
    script.src = jsUrl;
    script.dataset.yesodCustom = 'js';
    await new Promise((resolve) => {
      script.onload = resolve;
      script.onerror = () => {
        console.error('[Yesod] Failed to load custom.js');
        resolve();
      };
      document.body.appendChild(script);
    });
  }
}

function showStatus(message, isError = false) {
  status.textContent = message;
  status.hidden = false;
  if (isError) {
    status.style.whiteSpace = 'pre-wrap';
    status.style.overflowWrap = 'anywhere';
    status.style.maxHeight = '60vh';
    status.style.overflowY = 'auto';
  }
}

async function loadGameConfig() {
  const response = await fetch('./game/webgl/game.json');
  if (!response.ok) {
    throw new Error(`Failed to load game.json: ${response.status} ${response.statusText}`);
  }

  const config = await response.json();
  if (!config || typeof config !== 'object') {
    throw new Error('game.json must contain a JSON object');
  }

  if (
    !Number.isInteger(config.virtualWidth) ||
    !Number.isInteger(config.virtualHeight) ||
    config.virtualWidth <= 0 ||
    config.virtualHeight <= 0
  ) {
    throw new Error('game.json must define positive integer virtualWidth and virtualHeight values');
  }

  if (config.pixelArt !== undefined && typeof config.pixelArt !== 'boolean') {
    throw new Error('game.json pixelArt must be a boolean');
  }

  return config;
}

function prepareCanvas(virtualWidth, virtualHeight, pixelArt) {
  const widthLimit = `${(virtualWidth / virtualHeight) * 100}${viewportHeightUnit}`;
  const heightLimit = `${(virtualHeight / virtualWidth) * 100}vw`;

  canvas.width = virtualWidth;
  canvas.height = virtualHeight;

  canvas.style.setProperty('--canvas-width-limit', widthLimit);
  canvas.style.setProperty('--canvas-height-limit', heightLimit);
  canvas.style.setProperty(
    'image-rendering',
    pixelArt ? 'pixelated' : 'auto',
    'important'
  );

  restoreCanvasCss(widthLimit, heightLimit);
}

function restoreCanvasCss(
  widthLimit = canvas.style.getPropertyValue('--canvas-width-limit'),
  heightLimit = canvas.style.getPropertyValue('--canvas-height-limit')
) {
  if (
    typeof widthLimit !== 'string' ||
    typeof heightLimit !== 'string' ||
    !widthLimit ||
    !heightLimit
  ) {
    return;
  }

  const width = `min(100vw, ${widthLimit})`;
  const height = `min(${viewportHeight}, ${heightLimit})`;
  const imageRendering = canvas.style.getPropertyValue('image-rendering') || 'pixelated';
  const needRestore =
    canvas.style.getPropertyValue('max-width') !== '100vw' ||
    canvas.style.getPropertyValue('max-height') !== viewportHeight ||
    canvas.style.getPropertyValue('width') !== width ||
    canvas.style.getPropertyValue('height') !== height ||
    !canvas.style.getPropertyValue('image-rendering');

  if (!needRestore) {
    return;
  }

  canvas.style.setProperty('max-width', '100vw', 'important');
  canvas.style.setProperty('max-height', viewportHeight, 'important');
  canvas.style.setProperty('width', width, 'important');
  canvas.style.setProperty('height', height, 'important');
  canvas.style.setProperty('image-rendering', imageRendering, 'important');
}

window.addEventListener('resize', () => restoreCanvasCss());
window.addEventListener('orientationchange', () => {
  restoreCanvasCss();
  window.setTimeout(() => restoreCanvasCss(), 250);
});

try {
  const gameConfig = await loadGameConfig();
  yesodApi.config = gameConfig;
  if (typeof gameConfig.title === 'string' && gameConfig.title) {
    document.title = gameConfig.title;
  }
  prepareCanvas(
    gameConfig.virtualWidth,
    gameConfig.virtualHeight,
    gameConfig.pixelArt === true
  );

  await loadOptionalGameWebAssets();

  const { getAssemblyExports, runMain } = await dotnet
    .withDiagnosticTracing(false)
    .create();

  dotnet.instance.Module.canvas = canvas;
  await runMain();

  const exports = await getAssemblyExports('YesodScript.Runtime.Raylib.Web.dll');
  const program = exports.YesodScript.Runtime.Raylib.Web.BrowserHost;
  restoreCanvasCss();
  status.hidden = true;

  const resizeRaylibWindowToCanvas = (forceRefresh = false) => {
    restoreCanvasCss();
    const bounds = canvas.getBoundingClientRect();
    const width = Math.round(bounds.width);
    const height = Math.round(bounds.height);
    if (width <= 0 || height <= 0) {
      return;
    }

    if (forceRefresh) {
      program.ResizeWindow(width + 1, height);
    }
    program.ResizeWindow(width, height);
  };

  let resizeFrame = 0;
  const scheduleResize = () => {
    cancelAnimationFrame(resizeFrame);
    resizeFrame = requestAnimationFrame(() => {
      resizeRaylibWindowToCanvas();
    });
  };

  const resizeObserver = new ResizeObserver(scheduleResize);
  resizeObserver.observe(canvas);
  resizeRaylibWindowToCanvas(true);

  window.addEventListener('resize', scheduleResize);
  window.visualViewport?.addEventListener('resize', scheduleResize);
  window.visualViewport?.addEventListener('scroll', scheduleResize);

  const cssGuard = new MutationObserver(() => restoreCanvasCss());
  cssGuard.observe(canvas, { attributes: true, attributeFilter: ['style'] });

  function loop() {
    try {
      if (!program.UpdateFrame()) {
        return;
      }

      const fatalError = program.GetFatalErrorText();
      if (fatalError) {
        showStatus(fatalError, true);
      }
      requestAnimationFrame(loop);
    } catch (err) {
      showStatus('Failed: ' + (err && err.message ? err.message : err), true);
      console.error(err);
    }
  }
  requestAnimationFrame(loop);

  // pagehide also fires when the page enters the back/forward cache
  // cleaning up there leaves a dead game when the user navigates back on mobile browsers
  window.addEventListener('pagehide', (event) => {
    if (!event.persisted) {
      program.Cleanup();
    }
  });
  window.addEventListener('pageshow', (event) => {
    if (event.persisted) {
      resizeRaylibWindowToCanvas(true);
    }
  });
} catch (err) {
  showStatus('Failed: ' + (err && err.message ? err.message : err), true);
  console.error(err);
}
