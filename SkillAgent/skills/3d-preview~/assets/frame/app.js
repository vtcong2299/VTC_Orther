// Trang xem và chọn mẫu 3D. Nội dung mẫu nằm ở options.js của từng preview; file này dùng chung, không sửa theo từng việc.
import { THREE, model, vec, fromUnityAngles, pending } from 'kit';
import CFG from 'options';

const $ = id => document.getElementById(id), AB = 'ABCDEFGHIJKL', OPTS = CFG.options, END = CFG.duration || 0;
const KEY = '3d-preview:' + window.PREVIEW_ID;
const state = { pick: '', name: '', note: '' };
try { Object.assign(state, JSON.parse(localStorage.getItem(KEY) || '{}')); } catch (e) { }
// mẫu đã đổi tên sau khi sửa thì bỏ lựa chọn cũ
if (state.pick && OPTS[AB.indexOf(state.pick)]?.name !== state.name) state.pick = state.name = '';
const save = () => { try { localStorage.setItem(KEY, JSON.stringify(state)); } catch (e) { } };

let rd;
try { rd = new THREE.WebGLRenderer({ canvas: $('cv'), antialias: false }); } catch (e) {
  $('err').hidden = false; $('err').textContent = 'Trình duyệt không bật được WebGL. Hãy mở bằng Chrome hoặc Edge và bật tăng tốc phần cứng.'; throw e;
}
rd.shadowMap.enabled = true; rd.shadowMap.type = THREE.PCFSoftShadowMap;

// Vẽ ở không gian linear rồi mới đổi sang sRGB, nên cộng sáng và trong suốt trộn giống project Unity để Linear
const rt = new THREE.WebGLRenderTarget(4, 4, { type: THREE.HalfFloatType, samples: 4 });
const quad = new THREE.Mesh(new THREE.PlaneGeometry(2, 2), new THREE.ShaderMaterial({
  uniforms: { map: { value: rt.texture } }, depthTest: false, depthWrite: false,
  vertexShader: 'varying vec2 v;void main(){v=uv;gl_Position=vec4(position.xy,0.,1.);}',
  fragmentShader: 'uniform sampler2D map;varying vec2 v;void main(){gl_FragColor=vec4(clamp(texture2D(map,v).rgb,0.,1.),1.);\n#include <colorspace_fragment>\n}',
}));
const flat = new THREE.Scene(), screenCam = new THREE.OrthographicCamera(-1, 1, 1, -1, 0, 1); quad.frustumCulled = false; flat.add(quad);

// ---------- cảnh của từng mẫu ----------
const LIGHT = { sun: { color: '#fff4e0', intensity: 1, yaw: -30, pitch: 50 }, sky: '#8f9cb8', ground: '#6b6a70', ...CFG.light };
const BACK = { light: { back: '#b9cfdd', floor: '#93a883' }, dark: { back: '#232a40', floor: '#343d57' }, ...CFG.background };
// ánh sáng nền: bầu trời 2 màu, cho cả phần tối lẫn phản chiếu trên kim loại
const envScene = new THREE.Scene();
envScene.add(new THREE.Mesh(new THREE.SphereGeometry(10, 32, 16), new THREE.ShaderMaterial({
  side: THREE.BackSide, uniforms: { a: { value: new THREE.Color(LIGHT.sky) }, b: { value: new THREE.Color(LIGHT.ground) } },
  vertexShader: 'varying float y;void main(){y=normalize(position).y;gl_Position=projectionMatrix*modelViewMatrix*vec4(position,1.);}',
  fragmentShader: 'uniform vec3 a,b;varying float y;void main(){gl_FragColor=vec4(mix(b,a,smoothstep(-.4,.4,y)),1.);}',
})));
const env = new THREE.PMREMGenerator(rd).fromScene(envScene).texture;
const floorMat = new THREE.ShaderMaterial({
  uniforms: { c: { value: new THREE.Color() }, b: { value: new THREE.Color() } },
  vertexShader: 'varying vec2 p;void main(){p=uv*2.-1.;gl_Position=projectionMatrix*modelViewMatrix*vec4(position,1.);}',
  fragmentShader: 'uniform vec3 c,b;varying vec2 p;void main(){gl_FragColor=vec4(mix(c,b,smoothstep(.25,.95,length(p))),1.);}',
});

function build(o) {
  const scene = new THREE.Scene(), E = { scene, size: 1 };
  scene.environment = env; scene.background = new THREE.Color();
  // tạo model rồi thêm vào cảnh; model đầu tiên quyết định cỡ khung nhìn
  E.add = (d, x = 0, y = 0, z = 0) => {
    const m = model(d); m.position.set(x, y, z); scene.add(m);
    if (!E.box) { E.box = m.box.clone(); E.size = m.box.getSize(vec()).length() / 2; }
    return m;
  };
  CFG.setup?.(E);
  const update = o.build(E) || (() => { }), S = E.size;
  const sun = new THREE.DirectionalLight(LIGHT.sun.color, LIGHT.sun.intensity * Math.PI); // cường độ 1 của Unity = PI của three.js
  sun.position.copy(fromUnityAngles(LIGHT.sun.yaw, LIGHT.sun.pitch)).multiplyScalar(S * 6);
  sun.castShadow = true; sun.shadow.mapSize.set(1024, 1024); sun.shadow.normalBias = S * .01;
  const c = sun.shadow.camera; c.left = c.bottom = -S * 3; c.right = c.top = S * 3; c.near = S * .1; c.far = S * 14; scene.add(sun);
  if (CFG.floor !== false) {
    const g = new THREE.CircleGeometry(S * 14, 48).rotateX(-Math.PI / 2), f = new THREE.Mesh(g, floorMat);
    const s = new THREE.Mesh(g, new THREE.ShadowMaterial({ opacity: .35, depthWrite: false }));
    f.renderOrder = -2; s.renderOrder = -1; s.position.y = S * .003; s.receiveShadow = true; scene.add(f, s);
  }
  return { scene, update, E };
}
const built = OPTS.map(build), E0 = built[0].E;

// ---------- camera, theo số của Unity: fov dọc, pitch, yaw, dist, aim (điểm nhìn so với gốc model) ----------
const box = E0.box || new THREE.Box3(vec(-1, 0, -1), vec(1, 2, 1));
const G = { fov: 34, pitch: 30, yaw: 150, aim: null, dist: null, aspect: 0, ortho: 0, ...CFG.camera };
const aim = G.aim ? vec(-G.aim[0], G.aim[1], G.aim[2]) : box.getCenter(vec()), dist = G.dist || E0.size * 1.2 / Math.sin(G.fov * Math.PI / 360);
const cam = G.ortho ? new THREE.OrthographicCamera() : new THREE.PerspectiveCamera(G.fov);
$('cam').textContent = CFG.camera ? 'Góc camera game' : 'Về góc ban đầu';
let yaw, pitch, zoom, bg = 'light', t = 0, spd = 1, one = -1, play = END > 0, dirty = true, W = 1, H = 1;
const home = () => { yaw = G.yaw; pitch = G.pitch; zoom = 1; dirty = true; };
home();

// vẽ mẫu i vào ô x, y, w, h (pixel CSS, gốc trên trái) của khung cao FH
function drawCell(i, x, y, w, h, FH) {
  const pr = rd.getPixelRatio(), pw = Math.max(1, Math.round(w * pr)), ph = Math.max(1, Math.round(h * pr)), { scene, update } = built[i];
  if (rt.width !== pw || rt.height !== ph) rt.setSize(pw, ph);
  const a = w / h, fit = Math.max(1, (G.aspect || 1) / a), d = dist * (G.ortho ? 1 : fit) / zoom; // ô hẹp hơn màn game thì lùi camera cho đủ bề ngang
  cam.position.copy(fromUnityAngles(yaw, pitch)).multiplyScalar(d).add(aim);
  if (G.ortho) { const s = G.ortho * fit / zoom; cam.top = s; cam.bottom = -s; cam.left = -s * a; cam.right = s * a; } else cam.aspect = a;
  cam.near = Math.max(.01, d / 100); cam.far = d * 3 + E0.size * 40; cam.lookAt(aim); cam.updateProjectionMatrix();
  scene.background.set(BACK[bg].back); floorMat.uniforms.c.value.set(BACK[bg].floor); floorMat.uniforms.b.value.set(BACK[bg].back);
  update(t); rd.setRenderTarget(rt); rd.render(scene, cam); rd.setRenderTarget(null);
  rd.setViewport(x, FH - y - h, w, h); rd.render(flat, screenCam);
}
function rects() {
  if (one >= 0) return [[one, 0, 0, W, H]];
  const n = OPTS.length, c = W < 700 ? (n < 3 ? 1 : 2) : n <= 3 ? n : n === 4 ? 2 : n <= 6 ? 3 : 4, r = Math.ceil(n / c), g = 2, w = (W - g * (c - 1)) / c, h = (H - g * (r - 1)) / r;
  return OPTS.map((_, i) => [i, (i % c) * (w + g), Math.floor(i / c) * (h + g), w, h]);
}
function draw() {
  dirty = false; rd.setScissorTest(true);
  for (const [i, x, y, w, h] of rects()) { rd.setScissor(x, H - y - h, w, h); drawCell(i, x, y, w, h, H); }
  $('sk').value = t; $('tm').textContent = t.toFixed(2) + 's';
}
function size() {
  const r = $('stage').getBoundingClientRect(); W = r.width; H = r.height;
  rd.setPixelRatio(Math.min(devicePixelRatio, 2)); rd.setSize(W, H, false); rd.setScissorTest(false); rd.setClearColor('#0f1320'); rd.clear();
  const m = new Map(rects().map(q => [q[0], q]));
  cells.forEach(({ c }, i) => {
    const q = m.get(i); c.hidden = !q;
    if (q) { c.style.transform = `translate(${q[1]}px,${q[2]}px)`; c.style.width = q[3] + 'px'; c.style.height = q[4] + 'px'; }
  });
  draw();
}

// ---------- giao diện ----------
const el = (n, c, s) => { const e = document.createElement(n); if (c) e.className = c; if (s) e.textContent = s; return e; };
let moved = false, drag = null;
const cells = OPTS.map((o, i) => {
  const c = el('div', 'cell'), z = el('button', 'zm'), h = el('div', 'hd'), d = el('div'), p = el('button', 'pk');
  d.append(el('strong', '', o.name)); if (o.desc) d.append(el('p', '', o.desc));
  if (o.unity) d.append(el('small', '', 'Unity: ' + o.unity)); if (o.warn) d.append(el('small', 'w', '⚠ ' + o.warn));
  h.append(el('b', '', AB[i]), d); z.setAttribute('aria-label', 'Phóng to ' + AB[i] + ' ' + o.name);
  z.onclick = () => { if (!moved) show(one === i ? -1 : i); moved = false; };
  p.onclick = () => { const off = state.pick === AB[i]; state.pick = off ? '' : AB[i]; state.name = off ? '' : o.name; save(); ui(); };
  c.append(z, h, p); $('lab').append(c); return { c, p };
});
function show(i) { one = i; $('all').hidden = i < 0; size(); }
function ui() {
  cells.forEach(({ c, p }, i) => { const on = state.pick === AB[i]; c.classList.toggle('on', on); p.textContent = (on ? 'Đã chọn ' : 'Chọn ') + AB[i]; p.setAttribute('aria-pressed', on); });
  $('st').textContent = state.pick ? `Đã chọn ${state.pick}: ${state.name}` : 'Chưa chọn'; $('pp').textContent = play ? 'Dừng' : 'Phát';
}
const text = () => `Preview 3D "${CFG.title}" (UIPreview/${window.PREVIEW_ID}.html): ${state.pick ? `chọn ${state.pick} - ${state.name}` : 'chưa chọn mẫu'}${state.note.trim() ? `. Ghi chú: ${state.note.trim()}` : ''}`;
const setPlay = v => { play = v; ui(); };
$('ttl').textContent = document.title = CFG.title; $('note').value = state.note; $('sk').max = END; if (!END) $('play').hidden = true;
for (const [s, n] of CFG.marks || []) { const i = el('i', '', n); i.style.left = s / END * 100 + '%'; $('mk').append(i); }
$('pp').onclick = () => setPlay(!play); $('re').onclick = () => { t = 0; setPlay(true); }; $('all').onclick = () => show(-1); $('cam').onclick = home;
$('sk').oninput = e => { setPlay(false); t = +e.target.value; dirty = true; }; $('sp').onchange = e => { spd = +e.target.value; };
$('bg').onchange = e => { bg = e.target.value; dirty = true; }; $('note').oninput = e => { state.note = e.target.value; save(); };
$('copy').onclick = async () => {
  let ok = false;
  try { await navigator.clipboard.writeText(text()); ok = true; } catch (e) { const a = el('textarea'); a.value = text(); document.body.append(a); a.select(); ok = document.execCommand('copy'); a.remove(); }
  $('copy').textContent = ok ? 'Đã chép' : 'Không chép được'; setTimeout(() => { $('copy').textContent = 'Chép kết quả'; }, 1600);
};
$('stage').addEventListener('pointerdown', e => { moved = false; if (!e.target.closest('.pk')) drag = [e.clientX, e.clientY]; });
addEventListener('pointermove', e => {
  if (!drag) return;
  const x = e.clientX - drag[0], y = e.clientY - drag[1]; if (!moved && Math.hypot(x, y) < 5) return;
  moved = true; yaw += x * .45; pitch = Math.min(89, Math.max(-5, pitch + y * .35)); drag = [e.clientX, e.clientY]; dirty = true;
});
for (const k of ['pointerup', 'pointercancel']) addEventListener(k, () => { drag = null; });
$('stage').addEventListener('wheel', e => { e.preventDefault(); zoom = Math.min(5, Math.max(.3, zoom * Math.exp(-e.deltaY * .001))); dirty = true; }, { passive: false });
addEventListener('keydown', e => {
  if (e.key === 'Escape') show(-1);
  if (e.key === ' ' && END && !e.target.matches('input,select,button')) { e.preventDefault(); setPlay(!play); }
});
addEventListener('resize', size);

let last = 0;
function loop(n) {
  const d = Math.min(.05, (n - last) / 1000); last = n;
  if (play) { t += d * spd; if (t > END) t = 0; }
  if (play || dirty) draw();
  requestAnimationFrame(loop);
}

// cửa cho shots.mjs: chụp 1 mẫu đúng thời điểm, đúng cỡ, ở góc camera game
window.T3 = {
  n: OPTS.length, end: END, text, info: () => ({ yaw, pitch, zoom, t, spd, bg, one, play }),
  shot(i, time, w, h, back) {
    const old = [yaw, pitch, zoom, t, bg]; home(); t = time; bg = back || bg;
    rd.setPixelRatio(1); rd.setSize(w, h, false); rd.setScissorTest(false); drawCell(i, 0, 0, w, h, h);
    const url = rd.domElement.toDataURL('image/png'); [yaw, pitch, zoom, t, bg] = old; size(); return url;
  },
};
Promise.all(pending).then(() => { ui(); size(); requestAnimationFrame(loop); window.READY = true; });
