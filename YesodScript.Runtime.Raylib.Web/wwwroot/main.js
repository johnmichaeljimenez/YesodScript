import { dotnet } from './_framework/dotnet.js';

const status = document.getElementById('status');
const canvas = document.getElementById('canvas');
const overlay = document.getElementById('yesod-ui-overlay');
const loading = document.getElementById('loading');
const loadingTitle = document.getElementById('loading-title');
const loadingFile = document.getElementById('loading-file');
const loadingFill = document.getElementById('loading-fill');
const loadingPercent = document.getElementById('loading-percent');

let loadingHidden = false;

function setLoadingTitle(message) {
  if (loadingHidden || !loadingTitle) return;
  if (typeof message === 'string' && message) {
    loadingTitle.textContent = message;
  }
}

function setLoadingFile(name) {
  if (loadingHidden || !loadingFile) return;
  const text = String(name || '')
    .replace(/^.*\//, '')
    .replace(/^\d+_/, '');
  loadingFile.textContent = text ? `Loading ${text}...` : 'Loading...';
}

function setLoadingProgress(loaded, total) {
  if (loadingHidden) return;
  const ratio = total > 0 ? Math.max(0, Math.min(1, loaded / total)) : 0;
  const percent = Math.round(ratio * 100);
  if (loadingFill) loadingFill.style.width = `${percent}%`;
  if (loadingPercent) loadingPercent.textContent = `${percent}%`;
}

function finishLoading() {
  if (loadingHidden) return;
  loadingHidden = true;
  if (loadingFill) loadingFill.style.width = '100%';
  if (loadingPercent) loadingPercent.textContent = '100%';
  if (loading) loading.hidden = true;
  if (status) status.hidden = true;
  window.dispatchEvent(new CustomEvent('yesod:ready'));
}
const supportsDvh =
  typeof CSS !== 'undefined' &&
  typeof CSS.supports === 'function' &&
  CSS.supports('height', '100dvh');
const viewportHeightUnit = supportsDvh ? 'dvh' : 'vh';
const viewportHeight = supportsDvh ? '100dvh' : '100vh';

const yesodCommandHandlers = new Map();
let yesodCallInvoker = null;
const yesodApi = {
  config: null,
  overlay,
  call(command, args = '') {
    if (typeof command !== 'string' || !command) return false;
    if (!yesodCallInvoker) {
      console.warn('[Yesod] Runtime is not ready yet.');
      return false;
    }
    try {
      yesodCallInvoker(command, args == null ? '' : String(args));
      return true;
    } catch (err) {
      console.error(`[Yesod] call "${command}" failed:`, err);
      return false;
    }
  },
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

function resolveAssetUrl(value, baseUrl) {
  if (!value) return value;
  const trimmed = value.trim();
  if (!trimmed || /^(?:[a-z][a-z0-9+.-]*:|\/\/|\/|#)/i.test(trimmed)) {
    return value;
  }
  try {
    return new URL(trimmed, baseUrl).href;
  } catch {
    return value;
  }
}

function resolveHtmlAssetUrls(root, baseUrl) {
  if (!root) return;
  const rewriteCssUrls = (cssText) =>
    cssText.replace(/url\(\s*(['"]?)([^'")]+)\1\s*\)/gi, (match, quote, value) => {
      const resolved = resolveAssetUrl(value, baseUrl);
      return resolved === value ? match : `url("${resolved}")`;
    });

  for (const el of Array.from(root.querySelectorAll('*'))) {
    for (const attr of ['src', 'href', 'poster', 'xlink:href']) {
      if (!el.hasAttribute(attr)) continue;
      const value = el.getAttribute(attr);
      const resolved = resolveAssetUrl(value, baseUrl);
      if (resolved !== value) {
        el.setAttribute(attr, resolved);
      }
    }
    if (el.hasAttribute('style')) {
      const style = el.getAttribute('style') || '';
      const rewritten = rewriteCssUrls(style);
      if (rewritten !== style) {
        el.setAttribute('style', rewritten);
      }
    }
    if (el.tagName === 'STYLE') {
      const css = el.textContent || '';
      const rewritten = rewriteCssUrls(css);
      if (rewritten !== css) {
        el.textContent = rewritten;
      }
    }
  }
}

async function loadOptionalHtmlOverlay() {
  const htmlUrl = './game/webgl/custom.html';
  const response = await tryFetchOk(htmlUrl);
  if (!response || !overlay) return;

  const html = await response.text();
  if (!html.trim()) return;

  const baseUrl = new URL(htmlUrl, window.location.href).href;
  const doc = new DOMParser().parseFromString(html, 'text/html');
  if (doc.querySelector('script')) {
    console.warn('[Yesod] Scripts inside custom.html do not execute in the overlay; use custom.js.');
  }
  resolveHtmlAssetUrls(doc.head, baseUrl);
  resolveHtmlAssetUrls(doc.body, baseUrl);

  for (const node of Array.from(doc.head.querySelectorAll('style, link[rel="stylesheet"]'))) {
    document.head.appendChild(document.importNode(node, true));
  }

  const fragment = document.createDocumentFragment();
  for (const node of Array.from(doc.body.childNodes)) {
    fragment.appendChild(document.importNode(node, true));
  }
  overlay.replaceChildren(fragment);
}

async function loadOptionalGameWebAssets() {
  const assetVersion = Date.now();

  const cssUrl = './game/webgl/custom.css';
  if (await tryFetchOk(cssUrl)) {
    const link = document.createElement('link');
    link.rel = 'stylesheet';
    link.href = `${cssUrl}?v=${assetVersion}`;
    link.dataset.yesodCustom = 'css';
    await new Promise((resolve) => {
      link.onload = resolve;
      link.onerror = resolve;
      document.head.appendChild(link);
    });
  }

  await loadOptionalHtmlOverlay();

  const jsUrl = './game/webgl/custom.js';
  if (await tryFetchOk(jsUrl)) {
    const script = document.createElement('script');
    script.src = `${jsUrl}?v=${assetVersion}`;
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
  if (isError) {
    loadingHidden = true;
    if (loading) loading.hidden = true;
  }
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

function syncOverlayToCanvas() {
  if (!overlay || !yesodApi.config) return;
  const rect = canvas.getBoundingClientRect();
  if (rect.width <= 0 || rect.height <= 0) return;

  overlay.style.width = `${yesodApi.config.virtualWidth}px`;
  overlay.style.height = `${yesodApi.config.virtualHeight}px`;
  const scaleX = rect.width / yesodApi.config.virtualWidth;
  const scaleY = rect.height / yesodApi.config.virtualHeight;
  overlay.style.transform = `translate(${rect.left}px, ${rect.top}px) scale(${scaleX}, ${scaleY})`;
}

window.addEventListener('resize', () => {
  restoreCanvasCss();
  syncOverlayToCanvas();
});
window.addEventListener('orientationchange', () => {
  restoreCanvasCss();
  syncOverlayToCanvas();
  window.setTimeout(() => {
    restoreCanvasCss();
    syncOverlayToCanvas();
  }, 250);
});

try {
  setLoadingFile('game.json');
  const gameConfig = await loadGameConfig();
  yesodApi.config = gameConfig;
  if (typeof gameConfig.title === 'string' && gameConfig.title) {
    document.title = gameConfig.title;
  }
  setLoadingTitle(gameConfig.title || 'Loading game...');
  prepareCanvas(
    gameConfig.virtualWidth,
    gameConfig.virtualHeight,
    gameConfig.pixelArt === true
  );
  syncOverlayToCanvas();

  setLoadingFile('game interface');
  await loadOptionalGameWebAssets();

  setLoadingFile('engine');
  setLoadingProgress(0, 0);
  const { getAssemblyExports, runMain } = await dotnet
    .withDiagnosticTracing(false)
    .withModuleConfig({
      onDownloadResourceProgress(loaded, total) {
        setLoadingProgress(loaded, total);
      },
    })
    .withResourceLoader((type, name, defaultUrl) => {
      if (name) setLoadingFile(name);
      if (type === 'manifest' || type === 'dotnetjs') return defaultUrl;
      return fetch(defaultUrl, {
        cache: 'no-cache',
        credentials: 'include',
      }).then((response) => {
        if (!response.ok) {
          throw new Error(`Failed to load ${name}: ${response.status} ${response.statusText}`);
        }
        return response;
      });
    })
    .create();

  dotnet.instance.Module.canvas = canvas;
  setLoadingFile('game scripts');
  await runMain();

  const exports = await getAssemblyExports('YesodScript.Runtime.Raylib.Web.dll');
  const program = exports.YesodScript.Runtime.Raylib.Web.BrowserHost;
  yesodCallInvoker = (command, args) => program.Call(command, args);
  restoreCanvasCss();

  const resizeRaylibWindowToCanvas = (forceRefresh = false) => {
    restoreCanvasCss();
    syncOverlayToCanvas();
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
      } else {
        finishLoading();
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
