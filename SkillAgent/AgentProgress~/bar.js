// Thanh tiến độ agent nằm ngay trên ô chat. Lỗi ở đây chỉ làm mất thanh bar, không ảnh hưởng khung chat.
(() => {
  if (window.__vtcAgentProgress) return;
  window.__vtcAgentProgress = true;
  const BASE = new URL(document.currentScript.src).origin;
  const calm = matchMedia('(prefers-reduced-motion:reduce)').matches;
  const ROW = { move: 0, idle: 1, victory: 2, damage: 3 }, CNT = { move: 12, idle: 8, victory: 12, damage: 3 };
  const BAR_W = 240; // bề rộng tối đa của một bar (px)
  const HOLD = 4;   // số giây ăn mừng trước khi thu gọn
  // không có bộ ảnh thì chỉ dùng màu
  let chains = ['#f0701a,#ffb27a', '#3d62d8,#a9bdff', '#8f78c4,#dccfff', '#74a824,#cdf08a', '#1f9be0,#9fe0ff', '#e6a817,#ffe08a'].map(c => [[null, '', ...c.split(',')]]), meta = {};

  const CSS = `
:host{all:initial;display:block;font:12px/18px Inter,"Segoe UI",system-ui,sans-serif;color:var(--text-primary,#dfe1e5)}
*{box-sizing:border-box}button{font:inherit;color:inherit;cursor:pointer}
:focus-visible{outline:2px solid var(--border-focus,#5a8dee);outline-offset:2px}
.wrap{padding-top:8px}
.tray{display:flex;align-items:flex-end;gap:8px;margin-bottom:5px;padding:0 4px}.tray[hidden]{display:none}
.chips{display:flex;flex-wrap:wrap;gap:4px;flex:1}
.sum,.m,.pc{font-variant-numeric:tabular-nums}.sum,.m{opacity:.65;white-space:nowrap}
.row{display:grid;gap:10px 12px;margin-bottom:10px}
.ag{--c:#888;--c2:#ccc;position:relative;min-width:0}
.cap{display:flex;gap:8px;margin-bottom:3px;padding:0 4px}
.t{flex:1;min-width:0;overflow:hidden;text-overflow:ellipsis;white-space:nowrap}
.bar{position:relative;height:42px;border-radius:10px;background:#242529;box-shadow:inset 0 0 0 1px color-mix(in srgb,var(--c) 45%,#33353a)}
.clip{position:absolute;inset:1px;border-radius:9px;overflow:hidden}
.lane{position:absolute;inset:0 50px 0 0}.clip .lane{overflow:hidden}
.fill{position:absolute;inset:0;transform-origin:0 50%;transform:scaleX(0);background:linear-gradient(90deg,color-mix(in srgb,var(--c) 14%,transparent),var(--c))}
.pc{position:absolute;right:0;top:0;width:50px;height:100%;display:grid;place-items:center;font-weight:650;font-size:14px;color:var(--c2);text-shadow:0 0 3px #000,0 1px 2px #000}
.run{position:absolute;left:0;bottom:3px;width:0;height:0}
.spr{position:absolute;background-repeat:no-repeat;transform-origin:0 0}
.flash{position:absolute;left:-28px;bottom:-8px;width:56px;height:56px;border-radius:50%;background:radial-gradient(circle,#fff 0,var(--c2) 35%,transparent 70%);opacity:0;pointer-events:none}
.streak{position:absolute;height:2px;border-radius:2px;background:#fff;opacity:.4;width:26px;animation:st .5s linear infinite}
@keyframes st{from{transform:translateX(230px)}to{transform:translateX(-40px)}}
.ag:not(.running) .streak{display:none}
.ag.fail{--c:#c9474c!important;--c2:#ff9a9d!important}.ag.fail .spr{filter:grayscale(.6)}
.x{position:absolute;right:-6px;top:12px;width:20px;height:20px;padding:0;border-radius:50%;border:1px solid #55585e;background:#2b2d30;color:#dfe1e5;line-height:1;display:none}
.ag.fail .x{display:block}
.chip{--c:#777;position:relative;width:54px;height:54px;padding:0;border:0;background:none}
.chip::before{content:"";position:absolute;left:9px;right:9px;bottom:0;height:7px;border-radius:50%;background:var(--c);opacity:.75}
.chip:hover::before{opacity:1;box-shadow:0 0 8px var(--c)}
.chip .run{left:50%;bottom:4px}
.chip.bare{width:30px;height:24px}.chip.bare::before{left:3px;right:3px;height:20px;border-radius:10px}
.ok{position:absolute;right:2px;bottom:-3px;width:16px;height:16px;border-radius:50%;background:#2f9e5b;border:2px solid var(--surface-base,#191a1c);display:grid;place-items:center}
.ok svg{width:8px;height:8px}
.tip{position:absolute;left:-2px;bottom:calc(100% + 6px);z-index:20;background:#393b40;color:#dfe1e5;border-radius:6px;padding:4px 10px;white-space:nowrap;opacity:0;pointer-events:none;transition:opacity .12s}
.chip:hover .tip,.chip:focus-visible .tip{opacity:1}
@media(prefers-reduced-motion:reduce){.streak{animation:none}}`;

  const host = document.createElement('div');
  host.setAttribute('data-vtc-agent-progress', '');
  const root = host.attachShadow({ mode: 'open' });
  root.innerHTML = `<style>${CSS}</style><div class="wrap"><div class="tray" hidden><div class="chips"></div><span class="sum"></span></div><div class="row"></div></div>`;
  const $ = s => root.querySelector(s), wrap = $('.wrap'), row = $('.row'), tray = $('.tray'), chips = $('.chips');

  const ags = new Map();
  let session = null, order = 0, skew = 0, loaded = false, raf = 0, last = 0;
  const hidden = new Set(JSON.parse(sessionStorage.getItem('vtc-ap-hidden') || '[]'));
  const clock = s => { s = Math.max(0, Math.floor(s)); return String(Math.floor(s / 60)).padStart(2, '0') + ':' + String(s % 60).padStart(2, '0'); };

  // phát sprite, gốc toạ độ là chân nhân vật
  class Sprite {
    constructor(el, sc) { this.el = el; this.sc = sc; this.a = 'move'; this.t = 0; }
    set(id) {
      if (this.id === id) return;
      this.id = id;
      const m = meta[id], s = this.sc;
      this.el.style.cssText = m ? `width:${m.w}px;height:${m.h}px;left:${-m.ox * s}px;top:${-m.oy * s}px;transform:scale(${s});background-image:url(${BASE}/sprites/${id}.webp)` : '';
    }
    play(a, once) { if (this.a === a && !once) return; this.a = a; this.t = 0; this.once = once; }
    tick(dt) {
      const m = meta[this.id]; if (!m) return;
      this.t += calm ? 0 : dt;
      const n = CNT[this.a], d = this.a === 'move' ? Math.max(.45, m.d.move) : m.d[this.a] || 1;
      let i = Math.floor(this.t / d * n);
      if (this.once && i >= n) { if (this.a === 'victory') { this.play('idle'); i = 0; } else i = n - 1; } else i %= n;
      const pos = `${-i * m.w}px ${-ROW[this.a] * m.h}px`;
      if (pos !== this.pos) this.el.style.backgroundPosition = this.pos = pos;
    }
  }
  const formOf = a => { const f = chains[a.who % chains.length]; return f[Math.min(f.length - 1, Math.floor(a.p * f.length))]; };
  const secs = a => ((a.d.st === 'running' ? Date.now() + skew : a.d.last) - a.d.start) / 1000;
  const setText = (el, s) => { if (el.textContent !== s) el.textContent = s; };

  // tạo bar cho agent mới
  function add(d) {
    const el = document.createElement('div'), a = { d, el, who: order++, p: 0, shown: 0, wait: 0 };
    el.className = 'ag';
    el.innerHTML = `<div class="cap"><span class="t"></span><span class="m"></span></div><div class="bar"><div class="clip"><div class="fill"></div><div class="lane">${[9, 20, 31].map((y, k) => `<i class="streak" style="top:${y}px;animation-delay:${-k * .19}s"></i>`).join('')}</div></div><div class="lane"><div class="run"><div class="flash"></div><div class="spr"></div></div></div><div class="pc"></div></div><button class="x" aria-label="Tắt bar lỗi">✕</button>`;
    for (const k of ['fill', 'run', 'pc', 'm', 't', 'x', 'flash']) a[k] = el.querySelector('.' + k);
    a.lane = el.querySelector('.bar>.lane');
    a.sp = new Sprite(el.querySelector('.spr'), .5);
    a.x.onclick = e => { e.stopPropagation(); hidden.add(d.id); sessionStorage.setItem('vtc-ap-hidden', JSON.stringify([...hidden])); shift(() => remove(a)); };
    el.onclick = () => { if (a.d.st === 'done') fold(a); else if (a.d.st === 'running') a.who++; };
    ags.set(d.id, a);
    row.append(el);
    // agent đã xong từ trước khi mở khung chat thì đứng idle luôn
    if (!loaded && d.st === 'done') { a.p = a.shown = 1; a.folded = true; el.style.display = 'none'; addChip(a); }
    return a;
  }
  // bỏ hẳn một agent
  function remove(a) { a.el.remove(); a.chip?.remove(); ags.delete(a.d.id); }
  // số cột theo bề rộng ô chat, mỗi bar rộng tối đa BAR_W, sắp xếp lại phần tổng kết
  function layout() {
    const all = [...ags.values()], open = all.filter(a => !a.folded).length;
    host.style.display = all.length ? '' : 'none';
    const fit = Math.max(1, Math.min(4, Math.floor((wrap.clientWidth + 12) / 212)));
    row.style.gridTemplateColumns = `repeat(${fit},minmax(0,${BAR_W}px))`;
    row.style.display = open ? '' : 'none';
    tray.hidden = open === all.length;
    setText($('.sum'), `${all.filter(a => a.d.st === 'done').length}/${all.length} xong`);
  }
  // đổi bố cục rồi cho các bar còn lại trượt sang chỗ mới
  function shift(change) {
    const vis = [...ags.values()].filter(a => !a.folded), o = vis.map(a => a.el.getBoundingClientRect());
    change(); layout();
    if (calm) return;
    vis.forEach((a, i) => {
      if (a.folded || !a.el.isConnected) return;
      const n = a.el.getBoundingClientRect(), dx = o[i].left - n.left, dy = o[i].top - n.top;
      if (dx || dy) a.el.animate([{ transform: `translate(${dx}px,${dy}px)` }, { transform: 'none' }], { duration: 320, easing: 'cubic-bezier(.22,1,.36,1)' });
    });
  }
  // cho nhân vật dạng cuối đứng idle phía trên các bar
  function addChip(a) {
    const v = formOf(a), b = document.createElement('button');
    b.className = 'chip' + (meta[v[0]] ? '' : ' bare');
    b.style.setProperty('--c', v[2]);
    b.innerHTML = '<span class="run"><span class="spr"></span></span><span class="ok"><svg viewBox="0 0 10 10" fill="none" stroke="#fff" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round"><path d="M1.5 5.5 4 8l4.5-6"/></svg></span><span class="tip"></span>';
    b.querySelector('.tip').textContent = `${a.d.name} · ${clock(secs(a))}`;
    b.setAttribute('aria-label', `${a.d.name}, xong sau ${clock(secs(a))}, bấm để mở lại`);
    a.cs = new Sprite(b.querySelector('.spr'), .5);
    a.cs.set(v[0]); a.cs.play('idle'); a.cs.tick(a.who * .23);
    b.onclick = () => unfold(a, true);
    a.chip = b;
    chips.append(b);
  }
  // thu bar đã xong thành nhân vật đứng idle
  function fold(a) {
    const o = a.el.getBoundingClientRect();
    shift(() => { a.folded = true; a.open = false; a.el.style.display = 'none'; addChip(a); });
    const n = a.chip.getBoundingClientRect();
    if (!calm) a.chip.animate([{ transform: `translate(${o.right - 78 - n.left}px,${o.top + 6 - n.top}px)` }, { transform: 'none' }], { duration: 420, easing: 'cubic-bezier(.22,1,.36,1)' });
  }
  // mở lại bar đầy đủ
  function unfold(a, open) { shift(() => { a.folded = false; a.open = open; a.chip.remove(); a.chip = null; a.el.style.display = ''; }); }

  // cập nhật một agent mỗi khung hình
  function step(a, dt) {
    if (a.folded) { a.cs.tick(dt); return; }
    const d = a.d, done = d.st === 'done', unknown = !d.total && !done;
    // chưa thật sự xong thì không hiện 100%
    a.p = done ? 1 : d.total ? Math.min(.99, d.step / d.total) : 0;
    a.shown += (a.p - a.shown) * Math.min(1, dt * 4);
    if (Math.abs(a.p - a.shown) < .002) a.shown = a.p;
    if (done && a.shown === 1) { a.wait += dt; if (!a.open && a.wait > HOLD) { fold(a); return; } }
    const f = formOf(a), key = a.who + '/' + f[0] + f[2];
    if (a.key !== key) {
      a.sp.set(f[0]);
      a.el.style.setProperty('--c', f[2]); a.el.style.setProperty('--c2', f[3]);
      if (a.key && !calm) a.flash.animate([{ opacity: 0, transform: 'scale(.3)' }, { opacity: 1, transform: 'scale(1.1)', offset: .3 }, { opacity: 0, transform: 'scale(1.5)' }], { duration: 480, easing: 'ease-out' });
      a.key = key;
    }
    if (a.mode !== d.st) {
      a.mode = d.st;
      a.el.classList.toggle('running', d.st === 'running');
      a.el.classList.toggle('fail', d.st === 'fail');
      if (done) a.sp.play('victory', true); else if (d.st === 'fail') a.sp.play('damage', true); else a.sp.play('move');
    }
    a.sp.tick(dt);
    const W = a.W || (a.W = a.lane.clientWidth);
    let x = 24 + a.shown * (W - 48), flip = 1;
    // chưa biết tổng số bước: chạy qua lại, không bịa %
    if (unknown && d.st === 'running') { const u = calm ? .5 : (performance.now() / 5200 + a.who * .3) % 2; x = 24 + (u < 1 ? u : 2 - u) * (W - 48); flip = u < 1 ? 1 : -1; }
    a.run.style.transform = `translateX(${x.toFixed(1)}px) scaleX(${flip})`;
    a.fill.style.transform = `scaleX(${unknown ? 0 : a.shown >= .999 ? 1 : (x / (W + 50)).toFixed(4)})`;
    setText(a.pc, d.st === 'fail' ? 'Dừng' : unknown ? '...' : Math.round(a.shown * 100) + '%');
    setText(a.t, d.name); if (a.t.title !== d.name) a.t.title = d.name;
    setText(a.m, [done ? 'Xong' : d.total ? `${d.step}/${d.total}` : '', d.st === 'running' ? d.tool : '', clock(secs(a))].filter(Boolean).join(' · '));
  }
  // vòng vẽ, chỉ chạy khi có agent và tab đang mở
  function draw(now) {
    raf = 0;
    if (!ags.size || document.hidden || !host.isConnected) return;
    if (now - last > 30) { const dt = Math.min(.1, (now - last) / 1000); last = now; for (const a of [...ags.values()]) step(a, dt); }
    raf = requestAnimationFrame(draw);
  }
  // gắn vào đầu khối ô chat và canh đúng bề rộng ô nhập
  function mount() {
    const box = document.querySelector('[data-chat-composer]');
    if (!box) return false;
    if (host.parentNode !== box) box.prepend(host);
    // cột chứa ô nhập của Swttch, trừ padding là ra đúng hai mép khung ô nhập
    const COL = '[class*="chat-column-max"]';
    const el = box.querySelector('textarea,[contenteditable]:not([contenteditable="false"])');
    const col = el?.closest(COL) || box.querySelector(COL);
    if (!col || !col.offsetWidth) return true;
    const full = box.getBoundingClientRect(), r = col.getBoundingClientRect(), cs = getComputedStyle(col);
    // Swttch phóng to bằng CSS zoom nên đổi khoảng cách trên màn hình về px của CSS
    const z = r.width / col.offsetWidth;
    const pad = `${Math.max(0, Math.round((r.left - full.left) / z + parseFloat(cs.paddingLeft)))}px`;
    const padR = `${Math.max(0, Math.round((full.right - r.right) / z + parseFloat(cs.paddingRight)))}px`;
    if (wrap.style.marginLeft !== pad || wrap.style.marginRight !== padR) { wrap.style.marginLeft = pad; wrap.style.marginRight = padR; resize(); }
    return true;
  }
  function resize() { for (const a of ags.values()) a.W = 0; layout(); }

  // hỏi server trạng thái mới
  async function poll() {
    let wait = 5000;
    try {
      const id = (/^\/sessions\/([\w-]+)/.exec(location.pathname) || [])[1];
      if (id !== session) { session = id; order = 0; loaded = false; for (const a of [...ags.values()]) remove(a); layout(); }
      if (!document.hidden && id && id !== 'new' && mount()) {
        const s = await (await fetch(`${BASE}/state?session=${id}`)).json();
        if (id === session) {
          skew = s.now - Date.now();
          const list = s.agents.filter(d => !hidden.has(d.id)), ids = new Set(list.map(d => d.id)), n = ags.size;
          const gone = [...ags.values()].filter(a => !ids.has(a.d.id));
          if (gone.length) shift(() => gone.forEach(remove));
          for (const d of list) {
            const a = ags.get(d.id) || add(d);
            a.d = d;
            if (d.st !== 'done') { a.wait = 0; if (a.folded) unfold(a, false); }
          }
          loaded = true;
          if (n !== ags.size || gone.length) resize(); else layout();
          if (ags.size) wait = 1000;
          if (ags.size && !raf) { last = performance.now(); raf = requestAnimationFrame(draw); }
        }
      }
    } catch { /* server đang tắt, lát thử lại */ }
    setTimeout(poll, wait);
  }

  addEventListener('resize', () => { mount(); resize(); });
  fetch(`${BASE}/sprites/forms.json`).then(r => r.ok ? r.json() : null).then(j => { if (j) { chains = j.chains; meta = j.meta; } }).catch(() => { }).finally(poll);
})();
