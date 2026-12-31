// Đồ nghề chung: easing giống DOTween, đọc model xuất từ Unity, material, hạt, mảnh vỡ.
// Mọi chuyển động là hàm của thời gian t (giây) để dừng, tua, chạy chậm đều đúng.
import * as THREE from 'three';
export { THREE };

export const clamp01 = x => Math.min(1, Math.max(0, x));
export const lerp = (a, b, k) => a + (b - a) * k;
export const smooth = (a, b, x) => { x = clamp01((x - a) / (b - a)); return x * x * (3 - 2 * x); };
// tiến độ 0..1 của đoạn bắt đầu ở t0, dài dur
export const seg = (t, t0, dur) => clamp01((t - t0) / dur);
// số ngẫu nhiên cố định theo chỉ số, tua lại vẫn ra đúng hình cũ
export const rnd = (i, k = 0) => { const x = Math.sin(i * 127.1 + k * 311.7 + 7.3) * 43758.5453; return x - Math.floor(x); };
export const vec = (x = 0, y = 0, z = 0) => new THREE.Vector3(x, y, z);

// tên và công thức trùng Ease của DOTween
const pow = n => ({ in: x => x ** n, out: x => 1 - (1 - x) ** n, io: x => x < .5 ? 2 ** (n - 1) * x ** n : 1 - (2 - 2 * x) ** n / 2 });
const [p2, p3, p4] = [2, 3, 4].map(pow);
const outBounce = x => x < 1 / 2.75 ? 7.5625 * x * x : x < 2 / 2.75 ? 7.5625 * (x -= 1.5 / 2.75) * x + .75
  : x < 2.5 / 2.75 ? 7.5625 * (x -= 2.25 / 2.75) * x + .9375 : 7.5625 * (x -= 2.625 / 2.75) * x + .984375;
const EASE = {
  Linear: x => x,
  InSine: x => 1 - Math.cos(x * Math.PI / 2), OutSine: x => Math.sin(x * Math.PI / 2), InOutSine: x => (1 - Math.cos(x * Math.PI)) / 2,
  InQuad: p2.in, OutQuad: p2.out, InOutQuad: p2.io, InCubic: p3.in, OutCubic: p3.out, InOutCubic: p3.io,
  InQuart: p4.in, OutQuart: p4.out, InOutQuart: p4.io,
  InExpo: x => x ? 2 ** (10 * x - 10) : 0, OutExpo: x => x < 1 ? 1 - 2 ** (-10 * x) : 1,
  InBack: (x, s = 1.70158) => x * x * ((s + 1) * x - s), OutBack: (x, s = 1.70158) => (x -= 1) * x * ((s + 1) * x + s) + 1,
  OutElastic: x => x <= 0 ? 0 : x >= 1 ? 1 : 2 ** (-10 * x) * Math.sin((x - .075) * Math.PI * 2 / .3) + 1,
  OutBounce: outBounce, InBounce: x => 1 - outBounce(1 - x),
};
export const ease = Object.fromEntries(Object.entries(EASE).map(([n, f]) => [n, (x, ...a) => f(clamp01(x), ...a)]));

// góc Euler của Unity (yaw, pitch theo độ) đổi ra hướng từ mục tiêu tới camera hoặc đèn trong three.js (trục X lật dấu)
export const fromUnityAngles = (yaw, pitch) => {
  const y = yaw * Math.PI / 180, p = pitch * Math.PI / 180;
  return vec(Math.sin(y) * Math.cos(p), Math.sin(p), -Math.cos(y) * Math.cos(p));
};

// ---------- model xuất bằng export-model.cs.txt ----------
export const pending = []; // ảnh đang giải mã, trang chờ xong mới vẽ
const buf = s => Uint8Array.from(atob(s), c => c.charCodeAt(0)).buffer;
const cache = new Map();

function decodeMat(m) {
  const lit = !/unlit/i.test(m.shader), clear = m.surface === 1;
  const o = {
    name: m.name, color: m.color, side: m.cull === 0 ? THREE.DoubleSide : m.cull === 1 ? THREE.BackSide : THREE.FrontSide,
    transparent: clear, depthWrite: !clear, opacity: clear ? m.alpha : 1, alphaTest: m.clip || 0,
  };
  if (lit) Object.assign(o, { roughness: 1 - m.smooth, metalness: m.metal, emissive: m.emission || '#000000', emissiveIntensity: m.emission ? m.emissionPower : 1 });
  const r = lit ? new THREE.MeshStandardMaterial(o) : new THREE.MeshBasicMaterial(o);
  if (m.tex) {
    const img = new Image(), t = new THREE.Texture(img);
    t.colorSpace = THREE.SRGBColorSpace; t.wrapS = t.wrapT = THREE.RepeatWrapping; t.anisotropy = 4;
    t.repeat.fromArray(m.st); t.offset.fromArray(m.st, 2); img.src = 'data:image/png;base64,' + m.tex;
    pending.push(img.decode().then(() => { t.needsUpdate = true; })); r.map = t;
  }
  return r;
}
function decode(d) {
  if (cache.has(d)) return cache.get(d);
  const mats = d.mats.map(decodeMat);
  const parts = d.parts.map(p => {
    const at = {
      position: new THREE.BufferAttribute(Float32Array.from(new Int16Array(buf(p.p)), v => v * p.k), 3),
      normal: new THREE.BufferAttribute(Float32Array.from(new Int8Array(buf(p.o)), v => v / 127), 3),
    };
    if (p.u) at.uv = new THREE.BufferAttribute(new Float32Array(buf(p.u)), 2);
    if (p.c) at.color = new THREE.BufferAttribute(new Uint8Array(buf(p.c)), 4, true);
    const subs = p.s.map(s => {
      const g = new THREE.BufferGeometry(); for (const k in at) g.setAttribute(k, at[k]);
      g.setIndex(new THREE.BufferAttribute(s.w === 4 ? new Uint32Array(buf(s.i)) : new Uint16Array(buf(s.i)), 1));
      if (p.c) mats[s.m].vertexColors = true;
      return { g, m: s.m };
    });
    return { name: p.n, pivot: p.v, subs };
  });
  const r = { mats, parts }; cache.set(d, r); return r;
}

// Mỗi lần gọi ra 1 bản riêng (material riêng). part('Head') lấy bộ phận theo tên, xoay quanh pivot thật; mat('Body') lấy material.
export function model(d) {
  const { mats, parts } = decode(d), root = new THREE.Group(), own = mats.map(m => m.clone());
  root.name = d.name;
  for (const p of parts) {
    const g = new THREE.Group(); g.name = p.name; g.position.fromArray(p.pivot);
    for (const s of p.subs) {
      const m = new THREE.Mesh(s.g, own[s.m]);
      m.position.set(-p.pivot[0], -p.pivot[1], -p.pivot[2]); m.castShadow = m.receiveShadow = true; g.add(m);
    }
    root.add(g);
  }
  const find = (l, n, what) => {
    const r = l.find(x => x.name === n) || l.find(x => x.name.toLowerCase().includes(n.toLowerCase()));
    if (!r) throw new Error(`Không có ${what} "${n}", chỉ có: ${l.map(x => x.name).join(', ')}`);
    return r;
  };
  root.part = n => find(parts.map((p, i) => root.children[i]), n, 'bộ phận');
  root.mat = n => find(own, n, 'material'); root.mats = own;
  root.box = new THREE.Box3().setFromObject(root);
  return root;
}

// phủ thêm 1 lớp material lên model, bám theo từng bộ phận (Unity: thêm material thứ 2 vào Renderer)
export function overlay(root, mat, order = 1) {
  const l = []; root.traverse(x => { if (x.isMesh && !x.userData.overlay) l.push(x); });
  return l.map(x => { const m = new THREE.Mesh(x.geometry, mat); m.userData.overlay = true; m.renderOrder = order; x.add(m); return m; });
}

// ---------- material hiệu ứng, tương ứng material uber của vtc-vfx ----------
// kiểu trộn: nguồn, đích giống ParticleSystem / uber của Unity
export function setBlend(m, blend) {
  m.transparent = true; m.depthWrite = false; m.blending = THREE.CustomBlending; m.blendEquation = THREE.AddEquation;
  [m.blendSrc, m.blendDst] = {
    add: [THREE.SrcAlphaFactor, THREE.OneFactor], alpha: [THREE.SrcAlphaFactor, THREE.OneMinusSrcAlphaFactor],
    premul: [THREE.OneFactor, THREE.OneMinusSrcAlphaFactor], mul: [THREE.DstColorFactor, THREE.ZeroFactor],
  }[blend];
  return m;
}
const NOISE = `float hh(vec2 q){q=fract(q*vec2(.1031,.1137));q+=dot(q,q.yx+33.33);return fract((q.x+q.y)*q.x*7.);}
float vn(vec2 q){vec2 i=floor(q),f=fract(q);f=f*f*(3.-2.*f);return mix(mix(hh(i),hh(i+vec2(1,0)),f.x),mix(hh(i+vec2(0,1)),hh(i+vec2(1,1)),f.x),f.y);}
float fbm(vec2 p){return vn(p)*.55+vn(p*2.1+3.)*.3+vn(p*4.3+9.)*.15;}`;
const PATTERN = {
  solid: '1.', noise: 'fbm(uv)', stripes: '.5+.5*sin(uv.x*6.2832)', glow: 'pow(max(0.,1.-length(vUv*2.-1.)),2.)',
  ring: 'smoothstep(.18,0.,abs(length(vUv*2.-1.)-.8))', fadeUp: 'pow(1.-vUv.y,1.5)*(.35+.65*fbm(uv))',
};
// o: pattern, blend, color, color2, intensity, tiling, scroll, fresnel, edge, side. Đổi theo thời gian: mat.set({t, alpha, dissolve})
export function uber(o = {}) {
  const u = {
    t: 0, alpha: 1, dissolve: 0, intensity: o.intensity ?? 1, fresnel: o.fresnel ?? 0,
    c1: new THREE.Color(o.color ?? '#fff'), c2: new THREE.Color(o.color2 ?? o.color ?? '#fff'), edge: new THREE.Color(o.edge ?? o.color ?? '#fff'),
    tiling: new THREE.Vector2(...(o.tiling ?? [1, 1])), scroll: new THREE.Vector2(...(o.scroll ?? [0, 0])),
  };
  const m = new THREE.ShaderMaterial({
    side: o.side ?? THREE.DoubleSide, uniforms: Object.fromEntries(Object.entries(u).map(([k, value]) => [k, { value }])),
    vertexShader: 'varying vec2 vUv;varying vec3 vN,vD;void main(){vUv=uv;vec4 v=modelViewMatrix*vec4(position,1.);vN=normalMatrix*normal;vD=-v.xyz;gl_Position=projectionMatrix*v;}',
    fragmentShader: `uniform float t,alpha,dissolve,intensity,fresnel;uniform vec3 c1,c2,edge;uniform vec2 tiling,scroll;varying vec2 vUv;varying vec3 vN,vD;${NOISE}
void main(){vec2 uv=vUv*tiling+scroll*t;float a=${PATTERN[o.pattern ?? 'solid']};vec3 col=mix(c2,c1,a)*intensity;
if(fresnel>0.)a*=pow(max(0.,1.-abs(dot(normalize(vN),normalize(vD)))),fresnel);
if(dissolve>0.){float n=fbm(vUv*6.)*.98+.01-dissolve;if(n<0.)discard;col=mix(edge*intensity,col,smoothstep(0.,.08,n));}
gl_FragColor=vec4(col,clamp(a*alpha,0.,1.));}`,
  });
  m.set = v => { for (const k in v) m.uniforms[k].value = v[k]; };
  return setBlend(m, o.blend ?? 'add');
}

// ---------- hạt và mảnh ----------
const SHAPE = {
  glow: 'pow(max(0.,1.-l),2.2)', soft: 'smoothstep(1.,.2,l)', dot: 'smoothstep(1.,.9,l)', ring: 'smoothstep(.16,0.,abs(l-.8))',
  star: 'pow(max(0.,1.-sqrt(abs(u.x))-sqrt(abs(u.y))),1.2)*3.', smoke: 'smoothstep(1.,.35,l+.3*sin(u.x*5.+vA*9.)*sin(u.y*5.+vA*20.))*.75',
};
// hạt billboard, 1 draw call. update(i, t, o) điền o.pos, o.w, o.h, o.a, o.rot, o.color; đặt o.dir để kéo dài theo hướng bay
export function particles(parent, { n, shape = 'glow', blend = 'add', color = '#fff', order = 5, update }) {
  const g = new THREE.InstancedBufferGeometry(), q = new THREE.PlaneGeometry(2, 2);
  g.index = q.index; g.setAttribute('position', q.attributes.position); g.instanceCount = n;
  const at = (k, s) => { const a = new THREE.InstancedBufferAttribute(new Float32Array(n * s), s).setUsage(THREE.DynamicDrawUsage); g.setAttribute(k, a); return a; };
  const P = at('iP', 3), S = at('iS', 4), C = at('iC', 3), D = at('iD', 3), cols = [].concat(color).map(c => new THREE.Color(c));
  const m = setBlend(new THREE.ShaderMaterial({
    side: THREE.DoubleSide,
    vertexShader: `attribute vec3 iP,iC,iD;attribute vec4 iS;varying vec2 u;varying vec3 vC;varying float vA;
void main(){u=position.xy;vC=iC;vA=iS.z;vec4 v=modelViewMatrix*vec4(iP,1.);vec2 q=position.xy*iS.xy*.5;float s=sin(iS.w),c=cos(iS.w);vec3 off=vec3(q.x*c-q.y*s,q.x*s+q.y*c,0.);
if(dot(iD,iD)>0.){vec3 y=normalize((modelViewMatrix*vec4(iD,0.)).xyz);vec3 x=normalize(cross(y,-v.xyz));off=x*q.x+y*q.y;}
v.xyz+=off;gl_Position=iS.z<=0.?vec4(2.,2.,2.,1.):projectionMatrix*v;}`,
    fragmentShader: `varying vec2 u;varying vec3 vC;varying float vA;void main(){float l=length(u);gl_FragColor=vec4(vC,clamp(${SHAPE[shape]},0.,1.)*min(vA,1.));}`,
  }), blend);
  const mesh = new THREE.Mesh(g, m); mesh.frustumCulled = false; mesh.renderOrder = order; parent.add(mesh);
  const o = { pos: vec(), color: new THREE.Color() };
  return t => {
    for (let i = 0; i < n; i++) {
      o.pos.set(0, 0, 0); o.color.copy(cols[i % cols.length]); o.w = 0; o.h = null; o.a = 0; o.rot = 0; o.dir = null; update(i, t, o);
      o.pos.toArray(P.array, i * 3); o.color.toArray(C.array, i * 3); S.setXYZW(i, o.w, o.h ?? o.w, o.w ? o.a : 0, o.rot);
      if (o.dir) o.dir.toArray(D.array, i * 3); else D.setXYZ(i, 0, 0, 0);
    }
    P.needsUpdate = S.needsUpdate = C.needsUpdate = D.needsUpdate = true;
  };
}
// mảnh mesh đặc, 1 draw call. update(i, t, obj) đặt obj.position, rotation, scale; scale 0 là ẩn
export function shards(parent, { n, geo, mat, color, update }) {
  const m = new THREE.InstancedMesh(geo, mat ?? new THREE.MeshStandardMaterial({ roughness: .6 }), n), d = new THREE.Object3D();
  m.frustumCulled = false; m.castShadow = true;
  if (color) { const c = [].concat(color).map(x => new THREE.Color(x)); for (let i = 0; i < n; i++) m.setColorAt(i, c[i % c.length]); }
  parent.add(m);
  return t => {
    for (let i = 0; i < n; i++) { d.position.set(0, 0, 0); d.rotation.set(0, 0, 0); d.scale.setScalar(1); update(i, t, d); d.updateMatrix(); m.setMatrixAt(i, d.matrix); }
    m.instanceMatrix.needsUpdate = true;
  };
}
// mặt phẳng nằm trên đất (vòng sóng, vết cháy), cạnh dài 2 * size
export function decal(parent, mat, size = 1, y = .02) {
  const m = new THREE.Mesh(new THREE.PlaneGeometry(2, 2).rotateX(-Math.PI / 2), mat);
  m.position.y = y; m.scale.set(size, 1, size); m.renderOrder = 2; parent.add(m); return m;
}
