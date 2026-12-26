// Packs the three directions into one single HTML file that works anywhere, without other files.
//   node tools/pack.mjs   ->   directions-single.html
import { readFileSync as read, writeFileSync, readdirSync } from 'node:fs';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
const root = resolve(dirname(fileURLToPath(import.meta.url)), '..'), text = f => read(join(root, f), 'utf8');
const pictures = {}; for (const f of readdirSync(join(root, 'shared/img'))) pictures[f] = `data:image/${f.endsWith('png') ? 'png' : 'jpeg'};base64,` + read(join(root, 'shared/img', f)).toString('base64');
const safe = s => s.replace(/<\/script/gi, '<\\/script');
const page = dir => text(`${dir}/index.html`)
  .replace(/<link[^>]+href="([^"]+)"[^>]*>/g, (m, f) => /\.css/.test(f) ? `<style>${text(join(dir, f))}</style>` : m)
  .replace(/<script[^>]*src="([^"]+)"[^>]*><\/script>/g, (m, f) => `<script>${safe(text(join(dir, f)))}</script>`)
  .replace(/<meta charset="utf-8">/i, m => m + '<script>window.IMG = parent.IMG</script>');
const pages = ['stage', 'glass', 'map'].map(page), left = pages.flatMap(p => p.match(/(?:src|href)="(?!data:|#)[^"$]+"|url\((?!["']?(?:data:|#|\$))[^)]+\)/g) ?? []);
const out = text('directions.html').replace('<script>', () => `<script>window.IMG = ${JSON.stringify(pictures)}; window.PAGES = ${JSON.stringify(pages).replace(/<\//g, '<\\/')};</script>\n<script>`);
writeFileSync(join(root, 'directions-single.html'), out);
console.log(`directions-single.html: ${(out.length / 1048576).toFixed(1)} MB`, left.length ? 'still points to other files: ' + [...new Set(left)].slice(0, 6).join(' ') : 'nothing points outside');
