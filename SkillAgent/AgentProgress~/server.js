// Đọc log subagent của Claude Code và trả tiến độ cho thanh bar trong khung chat. Chỉ nghe trên 127.0.0.1.
const fs = require('fs'), path = require('path'), http = require('http');

const PORT = +process.env.VTC_AP_PORT || 47831;
const HOME = process.env.VTC_AP_HOME || __dirname;
const SESSIONS = path.join(HOME, 'sessions');
const IDLE_EXIT = 2 * 3600e3;   // không có phiên nào hoạt động thì tự tắt
const STALE = 30 * 60e3;        // agent im lặng quá lâu mà chưa báo xong thì coi như đã mất
const KILLED = 5000;            // log báo xong nhưng dừng giữa chừng quá mức này là bị ngắt
const STEP = /^\s*[*`]*\[(\d{1,2})\/(\d{1,2})\]/gm;

const agents = new Map(), prompts = new Map();
let lastUse = Date.now();

// đọc phần mới thêm của file jsonl, gọi cb cho từng dòng hoàn chỉnh
function tail(st, file, cb, maxFirst) {
  let fd;
  try {
    fd = fs.openSync(file, 'r');
    const { size, mtimeMs } = fs.fstatSync(fd);
    st.mtime = mtimeMs;
    if (size < st.pos) { st.pos = 0; st.rest = Buffer.alloc(0); }
    if (!st.pos && maxFirst && size > maxFirst) { st.pos = size - maxFirst; st.skip = true; }
    while (st.pos < size) {
      const buf = Buffer.alloc(Math.min(1 << 20, size - st.pos)), n = fs.readSync(fd, buf, 0, buf.length, st.pos);
      if (!n) break;
      st.pos += n;
      const all = Buffer.concat([st.rest, buf.subarray(0, n)]), end = all.lastIndexOf(10);
      if (end < 0) { st.rest = all; continue; }
      st.rest = Buffer.from(all.subarray(end + 1));
      const lines = all.toString('utf8', 0, end).split('\n');
      if (st.skip) { lines.shift(); st.skip = false; }
      for (const l of lines) { let o; try { o = JSON.parse(l); } catch { continue; } cb(o); }
    }
  } catch { /* file chưa có hoặc đang bị khoá, lượt sau đọc lại */ }
  finally { if (fd !== undefined) fs.closeSync(fd); }
}

// ghi nhận một dòng log của agent
function readEntry(a, o) {
  const t = Date.parse(o.timestamp) || 0, m = o.message, blocks = Array.isArray(m?.content) ? m.content : [];
  if (t) { a.start = a.start || t; a.last = t; }
  if (o.type === 'assistant') {
    a.end = m?.stop_reason === 'end_turn' || m?.stop_reason === 'stop_sequence';
    a.error = !!o.isApiErrorMessage;
    for (const b of blocks) {
      if (b.type === 'tool_use') a.tool = String(b.name || '').replace(/^mcp__.*__/, '');
      if (b.type !== 'text') continue;
      for (const s of b.text.matchAll(STEP)) {
        const k = +s[1], n = +s[2];
        if (n >= 2 && k <= n) { a.step = k; a.total = n; }
      }
    }
  } else if (o.type === 'user') {
    a.end = !!o.toolEndsTurn;
    a.error = false;
  }
}

// tìm mọi file log agent của một phiên, kể cả agent trong workflow
function* logs(dir) {
  let list; try { list = fs.readdirSync(dir, { withFileTypes: true }); } catch { return; }
  for (const e of list) {
    const f = path.join(dir, e.name);
    if (e.isDirectory()) yield* logs(f);
    else if (/^agent-.*\.jsonl$/.test(e.name)) yield f;
  }
}

// danh sách agent còn cần hiện của một phiên
function state(id) {
  let reg; try { reg = JSON.parse(fs.readFileSync(path.join(SESSIONS, id + '.json'), 'utf8')); } catch { return []; }
  const now = Date.now(), dir = path.join(reg.transcript.replace(/\.jsonl$/, ''), 'subagents'), list = [];
  let p = prompts.get(id); if (!p) prompts.set(id, p = { pos: 0, rest: Buffer.alloc(0), times: [] });
  tail(p, reg.transcript, o => {
    if (o.type !== 'user' || o.isMeta || o.isSidechain || o.promptSource === 'system') return;
    const c = o.message?.content;
    if (Array.isArray(c) && c.some(x => x.type === 'tool_result')) return;
    if (typeof c === 'string' && c.startsWith('<task-notification')) return;
    p.times.push(Date.parse(o.timestamp) || 0);
  }, 4 << 20);

  for (const f of logs(dir)) {
    let a = agents.get(f);
    if (!a) {
      agents.set(f, a = { id: path.basename(f, '.jsonl').slice(6), pos: 0, rest: Buffer.alloc(0) });
      // log cũ từ trước khi bật tính năng thì bỏ qua, khỏi đọc
      try { if (fs.statSync(f).mtimeMs < reg.since) a.old = true; } catch { }
    }
    if (a.old) { try { if (fs.statSync(f).mtimeMs < reg.since) continue; a.old = false; } catch { continue; } }
    tail(a, f, o => readEntry(a, o));
    if (!a.start) continue;
    try {
      const mf = f.replace(/\.jsonl$/, '.meta.json'), m = JSON.parse(fs.readFileSync(mf, 'utf8'));
      a.name = m.description || m.agentType || 'Agent';
      a.finished = !!m.finished; a.metaTime = fs.statSync(mf).mtimeMs;
    } catch { a.name = a.name || 'Agent'; }
    // agent chạy tiếp sau khi đã xong (được nhắn thêm) thì quay lại trạng thái đang chạy
    const stopped = a.finished && a.mtime <= a.metaTime + KILLED && now - a.mtime > KILLED;
    a.st = a.error && a.end ? 'fail' : a.end ? 'done' : stopped ? 'fail' : 'running';
    if (a.st === 'running' && now - a.mtime > STALE) continue;
    list.push(a);
  }
  // agent xong rồi mà người dùng đã gửi tin mới, lúc đó không còn agent nào chạy, thì ẩn
  const busy = t => list.some(x => x.start < t && (x.st === 'running' || x.last > t));
  return list.filter(a => a.st === 'running' || !p.times.some(t => t > a.last && !busy(t)))
    .sort((x, y) => x.start - y.start)
    .map(a => ({ id: a.id, name: a.name, st: a.st, step: a.step || 0, total: a.total || 0, tool: a.tool || '', start: a.start, last: a.last }));
}

const TYPES = { '.js': 'text/javascript; charset=utf-8', '.json': 'application/json', '.webp': 'image/webp' };
// trả một file tĩnh trong thư mục cài
function sendFile(res, rel) {
  fs.readFile(path.join(HOME, rel), (e, d) => {
    if (e) { res.writeHead(404); res.end(); return; }
    res.writeHead(200, { 'Content-Type': TYPES[path.extname(rel)], 'Cache-Control': rel.endsWith('.webp') ? 'max-age=86400' : 'no-store' });
    res.end(d);
  });
}

const server = http.createServer((req, res) => {
  const origin = req.headers.origin;
  let url; try { url = new URL(req.url, 'http://x'); } catch { res.writeHead(400); res.end(); return; }
  // chỉ nhận yêu cầu từ trang chạy trên chính máy này
  const local = /^(127\.0\.0\.1|localhost)(:\d+)?$/.test(req.headers.host || '') && (!origin || /^http:\/\/(127\.0\.0\.1|localhost)(:\d+)?$/.test(origin));
  if (!local || req.method !== 'GET') { res.writeHead(403); res.end(); return; }
  if (origin) { res.setHeader('Access-Control-Allow-Origin', origin); res.setHeader('Vary', 'Origin'); }
  const p = url.pathname;
  if (p === '/state') {
    const id = url.searchParams.get('session') || '';
    let body = [];
    if (/^[\w-]+$/.test(id)) try { body = state(id); } catch (e) { console.error(e); }
    if (body.some(a => a.st === 'running')) lastUse = Date.now();
    res.writeHead(200, { 'Content-Type': 'application/json', 'Cache-Control': 'no-store' });
    res.end(JSON.stringify({ now: Date.now(), agents: body }));
  } else if (p === '/bar.js') sendFile(res, 'bar.js');
  else if (p === '/sprites/forms.json' || /^\/sprites\/[\w-]+\.webp$/.test(p)) sendFile(res, p.slice(1));
  else { res.writeHead(404); res.end(); }
});
// đã có bản khác đang chạy thì thôi
server.on('error', () => process.exit(0));
server.listen(PORT, '127.0.0.1');

const self = fs.statSync(__filename).mtimeMs;
setInterval(() => {
  let on = false, changed = true;
  try { on = JSON.parse(fs.readFileSync(path.join(HOME, 'projects.json'), 'utf8')).length > 0; } catch { }
  try { changed = fs.statSync(__filename).mtimeMs !== self; } catch { }
  try {
    for (const f of fs.readdirSync(SESSIONS)) {
      const t = fs.statSync(path.join(SESSIONS, f)).mtimeMs;
      lastUse = Math.max(lastUse, t);
      if (Date.now() - t > 7 * 86400e3) fs.unlinkSync(path.join(SESSIONS, f));
    }
  } catch { }
  // đã tắt tính năng, vừa cập nhật bản mới hoặc không ai dùng thì thoát
  if (!on || changed || Date.now() - lastUse > IDLE_EXIT) process.exit(0);
}, 5000);
