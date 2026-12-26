#!/usr/bin/env node
import { writeFile } from 'node:fs/promises';
import { resolve } from 'node:path';
import { pathToFileURL } from 'node:url';

const usage = `Usage: node shot.mjs <html file or url> <out.png> [options]
  --w <pixels> --h <pixels> --scale <factor> --wait <ms>
  --do <javascript> (repeatable) --pause <ms> --clip <css selector>
  --reduced --port <port> --help`;

function argumentsFrom(argv) {
  const options = { width: 1600, height: 1000, scale: 1, wait: 500, pause: 400, port: 9333, scripts: [] };
  const positional = [];
  for (let i = 0; i < argv.length; i++) {
    const arg = argv[i];
    if (arg === '--help') return { help: true };
    if (arg === '--reduced') { options.reduced = true; continue; }
    if (['--w', '--h', '--scale', '--wait', '--pause', '--port', '--do', '--clip'].includes(arg)) {
      if (i + 1 >= argv.length) throw new Error(`Missing value for ${arg}`);
      const value = argv[++i];
      if (arg === '--do') options.scripts.push(value);
      else if (arg === '--clip') options.clip = value;
      else {
        const key = { '--w': 'width', '--h': 'height', '--scale': 'scale', '--wait': 'wait', '--pause': 'pause', '--port': 'port' }[arg];
        options[key] = Number(value);
        if (!Number.isFinite(options[key]) || options[key] <= 0) throw new Error(`Invalid value for ${arg}`);
      }
      continue;
    }
    if (arg.startsWith('-')) throw new Error(`Unknown option: ${arg}`);
    positional.push(arg);
  }
  if (positional.length !== 2) throw new Error(usage);
  return { ...options, input: positional[0], output: positional[1] };
}

function pageUrl(input) {
  if (/^[a-z][a-z\d+.-]*:\/\//i.test(input) || input.startsWith('file:')) return input;
  const split = input.search(/[?#]/);
  const pathname = split < 0 ? input : input.slice(0, split);
  const suffix = split < 0 ? '' : input.slice(split);
  return pathToFileURL(resolve(pathname)).href + suffix;
}

const sleep = ms => new Promise(done => setTimeout(done, ms));
const deadline = AbortSignal.timeout(45000);
async function main() {
  let tabId;
  let socket;
  let saved = false;
  let pageErrors = [];
  const runTimer = setTimeout(() => socket?.close(), 45000);
  const opts = argumentsFrom(process.argv.slice(2));
  if (opts.help) { console.log(usage); return 0; }
  const base = `http://127.0.0.1:${opts.port}`;
  const request = async (path, init = {}) => {
    const response = await fetch(base + path, { ...init, signal: deadline });
    if (!response.ok) throw new Error(`HTTP ${response.status} for ${path}`);
    return response;
  };
  try {
    const created = await request('/json/new?about:blank', { method: 'PUT' }).catch(() => null);
    if (!created) {
      console.error('No browser on port 9333. Ask the main session to start it.');
      return 1;
    }
    const tab = await created.json();
    tabId = tab.id;
    socket = new WebSocket(tab.webSocketDebuggerUrl);
    await new Promise((resolveOpen, reject) => {
      socket.addEventListener('open', resolveOpen, { once: true });
      socket.addEventListener('error', () => reject(new Error('Could not connect to browser tab')), { once: true });
    });
    let nextId = 0;
    const pending = new Map();
    const eventHandlers = new Map();
    socket.addEventListener('close', () => {
      for (const item of pending.values()) item.reject(new Error('Run timed out or browser tab closed'));
      pending.clear();
    });
    socket.addEventListener('message', event => {
      const message = JSON.parse(event.data);
      if (message.id) {
        const item = pending.get(message.id);
        if (item) { pending.delete(message.id); message.error ? item.reject(new Error(message.error.message)) : item.resolve(message.result); }
      } else for (const handler of eventHandlers.get(message.method) ?? []) handler(message.params);
    });
    const on = (name, handler) => eventHandlers.set(name, [...(eventHandlers.get(name) ?? []), handler]);
    const send = (method, params = {}) => new Promise((resolveResult, reject) => {
      const id = ++nextId;
      pending.set(id, { resolve: resolveResult, reject });
      socket.send(JSON.stringify({ id, method, params }));
    });
    const addError = text => { if (pageErrors.length < 20) pageErrors.push(text.replace(/\s+/g, ' ').trim()); };
    on('Runtime.exceptionThrown', p => addError(`exception: ${p.exceptionDetails.exception?.description || p.exceptionDetails.text}`));
    on('Runtime.consoleAPICalled', p => { if (p.type === 'error' || p.type === 'warning') addError(`console ${p.type}: ${p.args.map(a => a.value ?? a.description).join(' ')}`); });
    on('Log.entryAdded', p => { if (p.entry.level === 'error' || p.entry.level === 'warning') addError(`${p.entry.level}: ${p.entry.text}`); });
    on('Network.loadingFailed', p => addError(`network failed: ${p.errorText}${p.canceled ? ' (canceled)' : ''}`));
    await Promise.all([send('Page.enable'), send('Runtime.enable'), send('Log.enable'), send('Network.enable')]);
    await send('Emulation.setDeviceMetricsOverride', { width: opts.width, height: opts.height, deviceScaleFactor: opts.scale, mobile: false });
    // Several pictures can be taken at the same time: without this, a page in the background stops its animations.
    await send('Page.bringToFront'); await send('Emulation.setFocusEmulationEnabled', { enabled: true });
    if (opts.reduced) await send('Emulation.setEmulatedMedia', { features: [{ name: 'prefers-reduced-motion', value: 'reduce' }] });
    const loaded = new Promise((resolveLoad, rejectLoad) => {
      const timer = setTimeout(() => rejectLoad(new Error('Page load timed out after 20 seconds')), 20000);
      on('Page.loadEventFired', () => { clearTimeout(timer); resolveLoad(); });
    });
    await send('Page.navigate', { url: pageUrl(opts.input) });
    await loaded;
    if (opts.wait) await sleep(opts.wait);
    await send('Runtime.evaluate', { expression: 'document.fonts.ready', awaitPromise: true, returnByValue: true });
    for (const expression of opts.scripts) {
      try {
        const result = await send('Runtime.evaluate', { expression, awaitPromise: true, userGesture: true, returnByValue: true });
        if (result.exceptionDetails) console.error(`script error: ${result.exceptionDetails.exception?.description || result.exceptionDetails.text}`);
        else if (result.result?.type !== 'undefined') console.log(`result: ${JSON.stringify(result.result?.value ?? result.result)}`);
      } catch (error) { console.error(`script error: ${error.message}`); }
      if (opts.pause) await sleep(opts.pause);
    }
    let clip;
    if (opts.clip) {
      const found = await send('Runtime.evaluate', { expression: `(() => { const e = document.querySelector(${JSON.stringify(opts.clip)}); if (!e) return null; const r = e.getBoundingClientRect(); return {x:r.left+scrollX,y:r.top+scrollY,width:r.width,height:r.height}; })()`, returnByValue: true });
      if (found.result?.value && found.result.value.width > 0 && found.result.value.height > 0) clip = { ...found.result.value, scale: 1 };
      else console.warn(`Warning: no matching visible element for ${opts.clip}; capturing viewport.`);
    }
    const capture = await send('Page.captureScreenshot', { format: 'png', captureBeyondViewport: true, ...(clip ? { clip } : {}) });
    const png = Buffer.from(capture.data, 'base64');
    await writeFile(opts.output, png);
    const width = png.readUInt32BE(16), height = png.readUInt32BE(20);
    saved = true;
    for (const error of pageErrors) console.error(error);
    console.log(`saved ${opts.output} ${width}x${height}, page errors: ${pageErrors.length}`);
    return 0;
  } catch (error) {
    console.error(error.message);
    return 1;
  } finally {
    clearTimeout(runTimer);
    try { socket?.close(); } catch {}
    if (tabId) try { await fetch(`${base}/json/close/${encodeURIComponent(tabId)}`, { signal: AbortSignal.timeout(2000) }); } catch {}
    if (!saved && pageErrors.length) for (const error of pageErrors) console.error(error);
  }
}

main().then(code => { process.exitCode = code; }).catch(error => { console.error(error.message); process.exitCode = 1; });
