// Bật, tắt, cập nhật thanh tiến độ agent. Dùng: node install.js on|off|refresh <thư mục project>
const fs = require('fs'), path = require('path'), os = require('os');

const HOME = process.env.VTC_AP_HOME || path.join(os.homedir(), '.vtc', 'agent-progress');
const FILES = ['server.js', 'hook.js', 'install.js', 'bar.js'];
const EVENTS = ['SessionStart', 'SubagentStart'];
const MARK = 'vtc-agent-progress';
const PORT = 47831;
// dòng gắn vào index.html: thử nạp bar.js, server chưa chạy thì 5 giây sau thử lại
const LINE = `<script id="${MARK}">(function l(){if(document.hidden)return setTimeout(l,5000);var s=document.createElement('script');s.src='http://127.0.0.1:${PORT}/bar.js';s.onerror=function(){s.remove();setTimeout(l,5000)};document.head.appendChild(s)})()</script>\n`;

const readJson = (f, def) => { try { return JSON.parse(fs.readFileSync(f, 'utf8').replace(/^\uFEFF/, '')); } catch (e) { if (e.code === 'ENOENT') return def; throw e; } };
const ls = d => { try { return fs.readdirSync(d); } catch { return []; } };

// ghi qua file tạm để không bao giờ để lại file viết dở
function write(f, text) {
  fs.mkdirSync(path.dirname(f), { recursive: true });
  fs.writeFileSync(f + '.tmp', text);
  fs.renameSync(f + '.tmp', f);
}

// mọi file index.html của khung chat Swttch trên máy này
function chatPages() {
  const h = os.homedir();
  const roots = process.env.VTC_AP_CHAT ? [process.env.VTC_AP_CHAT]
    : [process.env.LOCALAPPDATA && path.join(process.env.LOCALAPPDATA, 'JetBrains'), path.join(h, 'Library', 'Caches', 'JetBrains'), path.join(h, '.cache', 'JetBrains')].filter(Boolean);
  const out = [];
  for (const r of roots) for (const ide of ls(r)) {
    const d = path.join(r, ide, 'plugins', 'claude-code-gui');
    for (const v of ls(d)) { const f = path.join(d, v, 'webview', 'index.html'); if (fs.existsSync(f)) out.push(f); }
  }
  return out;
}

// gắn hoặc gỡ dòng nạp thanh bar, trả về số trang đang có thanh bar
function patchChat(on = true) {
  let n = 0;
  for (const f of chatPages()) try {
    const html = fs.readFileSync(f, 'utf8'), clean = html.replace(new RegExp(`<script id="${MARK}">[\\s\\S]*?</script>\\n?`, 'g'), '');
    const at = clean.lastIndexOf('</body>');
    if (on && at < 0) continue;
    const next = on ? clean.slice(0, at) + LINE + clean.slice(at) : clean;
    if (on) n++;
    if (next === html) continue;
    if (on && !fs.existsSync(f + '.vtc-bak')) fs.writeFileSync(f + '.vtc-bak', clean);
    write(f, next);
    if (!on) fs.rmSync(f + '.vtc-bak', { force: true });
  } catch (e) { console.error(`Không sửa được ${f}: ${e.message}`); }
  return n;
}

// thêm hoặc gỡ hook của thanh bar, giữ nguyên mọi hook khác
function patchHooks(root, on) {
  const f = path.join(root, '.claude', 'settings.local.json'), old = fs.existsSync(f) ? fs.readFileSync(f, 'utf8') : '';
  const s = readJson(f, {});
  if (!s || typeof s !== 'object' || Array.isArray(s)) throw Error('.claude/settings.local.json không phải một object JSON');
  s.hooks = s.hooks || {};
  const ours = h => /agent-progress\/hook\.js/.test(h.command || '');
  for (const k of Object.keys(s.hooks)) {
    if (!Array.isArray(s.hooks[k])) continue;
    // chỉ bỏ đúng lệnh của mình, nhóm có hook khác nằm chung thì giữ lại
    s.hooks[k] = s.hooks[k].flatMap(g => {
      if (!Array.isArray(g.hooks) || !g.hooks.some(ours)) return [g];
      const rest = g.hooks.filter(h => !ours(h));
      return rest.length ? [{ ...g, hooks: rest }] : [];
    });
    if (!s.hooks[k].length) delete s.hooks[k];
  }
  // macOS: hook có thể chạy với PATH thiếu thư mục cài Node nên ghi đường dẫn đầy đủ
  const node = process.platform === 'win32' ? 'node' : `"${process.execPath}"`;
  const command = `${node} "${path.join(HOME, 'hook.js').replace(/\\/g, '/')}"`;
  if (on) for (const k of EVENTS) (s.hooks[k] = s.hooks[k] || []).push({ hooks: [{ type: 'command', command, timeout: 10 }] });
  if (!Object.keys(s.hooks).length) delete s.hooks;
  if (!on && !old) return;
  const text = JSON.stringify(s, null, 2) + '\n';
  if (text === old) return;
  if (old && fs.existsSync(path.join(root, 'Library'))) write(path.join(root, 'Library', 'SkillAgentBackup', 'settings.local.json'), old);
  write(f, text);
}

// chép bản chạy ra thư mục dùng chung của máy
function copyFiles() {
  fs.mkdirSync(HOME, { recursive: true });
  if (path.resolve(__dirname) === path.resolve(HOME)) return;
  for (const n of FILES) {
    const src = fs.readFileSync(path.join(__dirname, n), 'utf8'), dst = path.join(HOME, n);
    if (!fs.existsSync(dst) || fs.readFileSync(dst, 'utf8') !== src) write(dst, src);
  }
}

// chạy lệnh từ menu Unity
function main(cmd, root) {
  if (!['on', 'off', 'refresh'].includes(cmd) || !root) throw Error('Dùng: node install.js on|off|refresh <thư mục project>');
  if (+process.versions.node.split('.')[0] < 18) throw Error(`Cần Node.js 18 trở lên, đang có ${process.version}`);
  root = path.resolve(root);
  const reg = path.join(HOME, 'projects.json'), key = p => process.platform === 'win32' ? p.toLowerCase() : p;
  const others = readJson(reg, []).filter(p => key(p) !== key(root) && fs.existsSync(p));
  if (cmd === 'off') {
    patchHooks(root, false);
    if (fs.existsSync(HOME)) write(reg, JSON.stringify(others, null, 2));
    // project khác còn bật thì giữ thanh bar trong khung chat
    if (!others.length) patchChat(false);
    console.log('Đã tắt thanh tiến độ agent.' + (others.length ? ` Còn ${others.length} project khác đang bật.` : ''));
    return;
  }
  copyFiles();
  patchHooks(root, true);
  write(reg, JSON.stringify([...others, root], null, 2));
  const n = patchChat(true);
  console.log(n ? `Đã bật. Gắn vào ${n} khung chat Swttch.` : 'Đã bật, nhưng chưa thấy plugin Swttch: mở khung chat một lần rồi mở phiên Claude mới.');
  if (!fs.existsSync(path.join(HOME, 'sprites', 'forms.json'))) console.log(`Chưa có ảnh nhân vật trong ${path.join(HOME, 'sprites')}, thanh bar vẫn chạy nhưng không có nhân vật.`);
}

module.exports = { patchChat };
if (require.main === module) try { main(process.argv[2], process.argv[3]); } catch (e) { console.error(e.message); process.exit(1); }
