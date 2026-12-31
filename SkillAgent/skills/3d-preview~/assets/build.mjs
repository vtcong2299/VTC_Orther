// Gộp 1 preview thành 1 file HTML chạy offline, không cần cài gì ngoài Node.
//   node build.mjs new <UIPreview/tên-src>     tạo khung mới từ template
//   node build.mjs <UIPreview/tên-src>         dựng ra UIPreview/tên.html
import fs from 'fs';
import path from 'path';
import { spawnSync } from 'child_process';
import { fileURLToPath } from 'url';

const HERE = path.dirname(fileURLToPath(import.meta.url)), FRAME = path.join(HERE, 'frame');
const fail = m => { console.error('LỖI ' + m); process.exit(1); };
const [a, b] = process.argv.slice(2), make = a === 'new', dir = path.resolve((make ? b : a) || fail('thiếu thư mục, ví dụ UIPreview/ten-src'));
if (!/.-src$/.test(path.basename(dir))) fail('tên thư mục phải có dạng <tên>-src: ' + dir);
const id = path.basename(dir).slice(0, -4), out = path.join(path.dirname(dir), id + '.html');

if (make) {
  if (fs.existsSync(dir)) fail('đã có ' + dir + ', sửa tiếp trong đó');
  fs.cpSync(path.join(HERE, 'template'), dir, { recursive: true }); fs.mkdirSync(path.join(dir, 'models'));
  const r = path.join(dir, 'README.md'); fs.writeFileSync(r, fs.readFileSync(r, 'utf8').replaceAll('{id}', id));
  console.log('Đã tạo', dir); process.exit();
}

const mods = {};
// nạp 1 module; import đường dẫn tương đối được đổi thành tên trong import map
function load(key, file) {
  if (key in mods) return;
  if (!fs.existsSync(file)) fail('không thấy file ' + file);
  if (/\.json$/i.test(file)) { mods[key] = 'export default ' + JSON.stringify(JSON.parse(fs.readFileSync(file, 'utf8'))); return; }
  const img = /\.(png|jpe?g|webp)$/i.exec(file);
  if (img) { mods[key] = `export default "data:image/${img[1].toLowerCase().replace('jpg', 'jpeg')};base64,${fs.readFileSync(file).toString('base64')}"`; return; }
  mods[key] = ''; // chặn vòng lặp import
  let js = fs.readFileSync(file, 'utf8');
  if (key !== 'three') {
    const r = spawnSync(process.execPath, ['--input-type=module', '--check', '-'], { input: js, encoding: 'utf8' });
    if (r.status) fail(`cú pháp ${file}\n${r.stderr.split('\n').slice(0, 6).join('\n')}`);
    js = js.replace(/((?:\bfrom|\bimport)\s*)(['"])(\.{1,2}\/[^'"]+)\2/g, (_, p, q, rel) => {
      const f = path.resolve(path.dirname(file), rel), k = 'src/' + path.relative(dir, f).replaceAll('\\', '/');
      load(k, f); return p + q + k + q;
    });
  }
  mods[key] = js + `\n//# sourceURL=${key.replace(/\.js$/, '')}.js`;
}
load('three', path.join(FRAME, 'three.module.min.js')); load('kit', path.join(FRAME, 'kit.js'));
load('options', path.join(dir, 'options.js')); load('app', path.join(FRAME, 'app.js'));

const imports = Object.fromEntries(Object.entries(mods).map(([k, v]) => [k, 'data:text/javascript;charset=utf-8;base64,' + Buffer.from(v).toString('base64')]));
const app = `<script type="importmap">${JSON.stringify({ imports })}</script><script>window.PREVIEW_ID=${JSON.stringify(id)}</script><script type="module">import 'app'</script>`;
fs.writeFileSync(out, fs.readFileSync(path.join(FRAME, 'page.html'), 'utf8').replace('<!--APP-->', () => app));
console.log('Đã dựng', out, (fs.statSync(out).size / 1048576).toFixed(1) + ' MB');
