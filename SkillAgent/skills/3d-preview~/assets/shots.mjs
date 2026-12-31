// Mở trang bằng Chrome/Edge chạy ẩn, bắt lỗi console, bấm thử mọi nút, chụp ảnh. Cần Node 22 trở lên, không cài thêm gì. Có lỗi thì thoát mã 1.
//   node shots.mjs <trang.html> <thư mục ảnh> [giây,giây,..] [light|dark]
//       page.jpg: cả trang; sheet.jpg: mỗi hàng 1 mẫu, mỗi cột 1 thời điểm
//   node shots.mjs <trang.html> <thư mục ảnh> --vs <ảnh Unity> <A|B|..> <giây> [light|dark]
//       vs.jpg: preview bên trái, Unity bên phải, cùng cỡ và cùng góc camera game
import fs from 'fs';
import os from 'os';
import path from 'path';
import { spawn } from 'child_process';
import { pathToFileURL } from 'url';

const AB = 'ABCDEFGHIJKL', [page, out, ...rest] = process.argv.slice(2);
if (!page || !out) { console.error('Cách dùng: node shots.mjs <trang.html> <thư mục ảnh> [giây,..] [light|dark]'); process.exit(1); }
const exe = [process.env.CHROME, 'C:/Program Files/Google/Chrome/Application/chrome.exe', 'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe',
  '/Applications/Google Chrome.app/Contents/MacOS/Google Chrome', '/usr/bin/google-chrome'].find(f => f && fs.existsSync(f));
if (!exe) { console.error('LỖI không thấy Chrome hoặc Edge, đặt biến môi trường CHROME'); process.exit(1); }
fs.mkdirSync(out, { recursive: true });

const prof = fs.mkdtempSync(path.join(os.tmpdir(), 'p3d-chrome-')), errs = [], nap = ms => new Promise(r => setTimeout(r, ms));
let bad = 0;
const ok = (n, v, x = '') => { if (!v) bad++; console.log(v ? 'ĐẠT' : 'LỖI', n, x); };
const ch = spawn(exe, ['--headless=new', '--remote-debugging-port=0', '--user-data-dir=' + prof, '--no-first-run', '--no-default-browser-check', '--ignore-gpu-blocklist', 'about:blank'], { stdio: ['ignore', 'ignore', 'pipe'] });
const guard = setTimeout(() => { console.error('LỖI quá 60 giây'); ch.kill(); process.exit(1); }, 60000);

// chạy trong trang: ghép ảnh các mẫu thành 1 tấm
async function sheet(ts, bg) {
  const n = T3.n, many = ts.length > 1, w = many ? 340 : 520, h = many ? 270 : 400, k = many ? ts.length : Math.min(2, n), c = document.createElement('canvas');
  c.width = w * k; c.height = h * (many ? n : Math.ceil(n / k)); const x = c.getContext('2d'); x.font = '15px sans-serif';
  for (let i = 0; i < n; i++) for (let j = 0; j < ts.length; j++) {
    const m = new Image(); m.src = T3.shot(i, ts[j], w, h, bg); await m.decode();
    const X = (many ? j : i % k) * w, Y = (many ? i : Math.floor(i / k)) * h; x.drawImage(m, X, Y);
    x.fillStyle = '#000a'; x.fillRect(X, Y, 86, 22); x.fillStyle = '#fff'; x.fillText('ABCDEFGHIJKL'[i] + ' ' + ts[j] + 's', X + 6, Y + 16);
  }
  return c.toDataURL('image/jpeg', .88);
}
// chạy trong trang: đặt preview cạnh ảnh Unity
async function versus(src, i, t, bg) {
  const load = async s => { const m = new Image(); m.src = s; await m.decode(); return m; }, u = await load(src), h = Math.min(720, u.height), w = Math.round(u.width * h / u.height);
  const p = await load(T3.shot(i, t, w, h, bg)), c = document.createElement('canvas'); c.width = w * 2 + 6; c.height = h + 26; const x = c.getContext('2d');
  x.fillStyle = '#111'; x.fillRect(0, 0, c.width, c.height); x.drawImage(p, 0, 26); x.drawImage(u, w + 6, 26, w, h);
  x.fillStyle = '#fff'; x.font = '16px sans-serif'; x.fillText('Preview ' + 'ABCDEFGHIJKL'[i] + ' ' + t + 's', 6, 19); x.fillText('Unity', w + 12, 19); return c.toDataURL('image/jpeg', .9);
}

try {
  // ---------- nối Chrome qua DevTools ----------
  const ws = await new Promise((r, j) => {
    let s = ''; ch.stderr.on('data', d => { const m = /ws:\/\/\S+/.exec(s += d); if (m) r(m[0]); }); ch.on('error', j); ch.on('exit', () => j(new Error('Chrome tự thoát: ' + s.slice(0, 300))));
  });
  const S = new WebSocket(ws), wait = new Map(), on = {}; let n = 0, sid;
  await new Promise((r, j) => { S.onopen = r; S.onerror = () => j(new Error('không nối được Chrome')); });
  S.onmessage = e => { const m = JSON.parse(e.data); if (!m.id) return on[m.method]?.(m.params); const [r, j] = wait.get(m.id); wait.delete(m.id); if (m.error) j(new Error(m.error.message)); else r(m.result); };
  const cdp = (method, params = {}) => new Promise((r, j) => { wait.set(++n, [r, j]); S.send(JSON.stringify({ id: n, method, params, sessionId: sid })); });
  let tab; for (let i = 0; i < 50 && !tab; i++) { tab = (await cdp('Target.getTargets')).targetInfos.find(x => x.type === 'page'); if (!tab) await nap(50); }
  sid = (await cdp('Target.attachToTarget', { targetId: tab.targetId, flatten: true })).sessionId;
  const short = s => String(s).replace(/data:\S{80,}/g, 'data:…').slice(0, 600);
  on['Runtime.exceptionThrown'] = p => { const d = p.exceptionDetails; errs.push(short(d.exception?.description || d.text)); };
  on['Runtime.consoleAPICalled'] = p => { if (!['error', 'warning', 'assert'].includes(p.type)) return; const s = p.args.map(a => a.value ?? a.description).join(' '); errs.push((s.match(/ERROR:.*/g) || [short(s)]).join('\n')); };
  on['Log.entryAdded'] = p => { if (['error', 'warning'].includes(p.entry.level)) errs.push(short(p.entry.text)); };
  on['Network.requestWillBeSent'] = p => { if (/^(https?|wss?):/.test(p.request.url)) errs.push('gọi mạng: ' + p.request.url); };
  for (const d of ['Runtime', 'Log', 'Network', 'Page']) await cdp(d + '.enable');
  const ev = async x => {
    const r = await cdp('Runtime.evaluate', { expression: x, awaitPromise: true, returnByValue: true, userGesture: true });
    if (r.exceptionDetails) throw new Error(short(r.exceptionDetails.exception?.description || r.exceptionDetails.text)); return r.result.value;
  };
  const call = (f, ...a) => ev(`(${f})(${a.map(x => JSON.stringify(x)).join(',')})`);
  const jpg = (f, d) => { fs.writeFileSync(path.join(out, f), Buffer.from(d.replace(/^data:[^,]*,/, ''), 'base64')); console.log('Ảnh', path.resolve(out, f)); };
  const view = (width, height) => cdp('Emulation.setDeviceMetricsOverride', { width, height, deviceScaleFactor: 1, mobile: false });
  const open = async () => {
    await cdp('Page.navigate', { url: 'about:blank' }); await cdp('Page.navigate', { url: pathToFileURL(path.resolve(page)).href });
    for (let i = 0; i < 300; i++) { if (await ev('window.READY===true').catch(() => 0)) return true; if (errs.length && i > 20) return false; await nap(50); } return false;
  };
  await view(1280, 860);

  if (!await open()) ok('mở trang', false);
  else if (rest[0] === '--vs') {
    const [, img, ab, at, bg = 'light'] = rest, i = AB.indexOf((ab || '').toUpperCase());
    if (!ab || i < 0 || i >= await ev('T3.n') || isNaN(+at)) throw new Error('--vs cần: <ảnh Unity> <A|B|..> <giây>');
    jpg('vs.jpg', await call(versus, `data:image/${/png$/i.test(img) ? 'png' : 'jpeg'};base64,` + fs.readFileSync(img).toString('base64'), i, +at, bg));
  } else {
    const end = await ev('T3.end'), num = await ev('T3.n'), bg = rest.find(x => /^(light|dark)$/.test(x)) || 'light', want = rest.find(x => /^[\d.,]+$/.test(x));
    const ts = !end ? [0] : want ? want.split(',').map(Number) : [.05, .2, .4, .6, .85].map(k => +(k * end).toFixed(2));
    jpg('sheet.jpg', await call(sheet, ts, bg));

    // ---------- bấm thử bằng chuột thật ----------
    const I = () => ev('T3.info()'), text = () => ev('T3.text()'), pix = () => ev('T3.shot(0,0,64,48)');
    const mouse = (type, x, y, o = {}) => cdp('Input.dispatchMouseEvent', { type, x, y, button: 'left', buttons: type === 'mouseReleased' ? 0 : 1, clickCount: 1, ...o });
    const at = s => call(s => { const e = document.querySelector(s), r = e.getBoundingClientRect(), x = r.x + r.width / 2, y = r.y + r.height / 2, h = document.elementFromPoint(x, y); return { x, y, hit: r.width > 0 && (e === h || e.contains(h)) }; }, s);
    const click = async s => { const p = await at(s); if (!p.hit) { ok('bấm được ' + s, false, 'bị ẩn hoặc bị che'); return; } await mouse('mousePressed', p.x, p.y); await mouse('mouseReleased', p.x, p.y); await nap(60); };
    const choose = (s, v) => call((s, v) => { const e = document.querySelector(s); e.value = v; e.dispatchEvent(new Event('change', { bubbles: true })); }, s, v);

    let a = await I(), b; const c = await at('.cell .zm');
    await mouse('mousePressed', c.x, c.y); await mouse('mouseMoved', c.x + 80, c.y + 20); await mouse('mouseReleased', c.x + 80, c.y + 20); await nap(60); b = await I();
    ok('kéo để xoay, không bị tính là bấm', b.yaw !== a.yaw && b.pitch !== a.pitch && b.one === -1);
    await cdp('Input.dispatchMouseEvent', { type: 'mouseWheel', x: c.x, y: c.y, deltaX: 0, deltaY: -300 }); await nap(60); ok('lăn chuột để zoom', (await I()).zoom > b.zoom);
    await click('#cam'); b = await I(); ok('về góc camera game', b.yaw === a.yaw && b.pitch === a.pitch && b.zoom === 1);
    let good = 0; for (let i = 0; i < num; i++) { await click(`.cell:nth-child(${i + 1}) .zm`); const z = (await I()).one; await click('#all'); good += z === i && (await I()).one === -1; }
    ok('phóng to từng mẫu rồi về', good === num, `${good}/${num}`);
    if (end) {
      await click('#re'); a = await I(); await nap(200); b = await I(); ok('phát', b.play && b.t !== a.t, `${a.t.toFixed(2)}s -> ${b.t.toFixed(2)}s`);
      await click('#pp'); a = await I(); await nap(150); b = await I(); ok('dừng', !b.play && a.t === b.t);
      const s = await at('#sk'); await mouse('mousePressed', s.x, s.y); await mouse('mouseReleased', s.x, s.y); await nap(60); b = await I(); ok('tua', Math.abs(b.t - end / 2) < end * .05, b.t.toFixed(2) + 's');
      await choose('#sp', '.25'); ok('tốc độ', (await I()).spd === .25); await choose('#sp', '1');
      await click('#re'); b = await I(); ok('phát lại', b.play && b.t < end / 2);
    }
    a = await pix(); await choose('#bg', 'dark'); await nap(40); ok('đổi nền tối', (await pix()) !== a); await choose('#bg', 'light');
    good = 0; for (let i = 0; i < num; i++) { await click(`.cell:nth-child(${i + 1}) .pk`); good += (await text()).includes(`chọn ${AB[i]} - `) && await ev(`document.querySelectorAll('.cell.on').length===1`); }
    ok('chọn từng mẫu', good === num, `${good}/${num}`);
    await click('#note'); await cdp('Input.insertText', { text: 'thử ghi chú' });
    { const s = sid; sid = undefined; await cdp('Browser.grantPermissions', { permissions: ['clipboardReadWrite', 'clipboardSanitizedWrite'] }).catch(() => 0); sid = s; }
    await click('#copy'); const cp = await ev('navigator.clipboard.readText()').catch(e => 'không đọc được clipboard: ' + e.message);
    ok('chép kết quả', cp === await text() && cp.includes('thử ghi chú'), cp);
    await open(); ok('mở lại vẫn nhớ lựa chọn và ghi chú', await text() === cp);
    if (end) { await call(v => { const e = document.querySelector('#sk'); e.value = v; e.dispatchEvent(new Event('input')); }, ts[Math.floor(ts.length / 2)]); }
    await choose('#bg', bg); await nap(100); jpg('page.jpg', (await cdp('Page.captureScreenshot', { format: 'jpeg', quality: 88 })).data);
    await view(420, 800); await nap(120); ok('màn hẹp không tràn ngang', await ev('document.documentElement.scrollWidth<=innerWidth'));
  }
  sid = undefined; await cdp('Browser.close').catch(() => 0);
} catch (e) { bad++; console.error('LỖI', e.message); }
clearTimeout(guard);
for (let i = 0; i < 30 && ch.exitCode === null; i++) await nap(100);
if (ch.exitCode === null) ch.kill();
for (let i = 0; i < 8; i++) try { fs.rmSync(prof, { recursive: true, force: true }); break; } catch (e) { await nap(250); }
const u = [...new Set(errs)];
console.log(u.length ? `LỖI CONSOLE (${u.length}):\n` + u.join('\n') : 'Console sạch');
process.exit(bad || u.length ? 1 : 0);
