// Woodada 홈페이지: 언어 전환, 가짜 작업표시줄 위 고양이, 냥뽑기 스킨 미리보기.
// 고양이 그림은 앱과 같은 RunCat 5프레임이고, 눈 구멍 찾기·눈 색 규칙·스킨 값은 앱 코드(Sprites/*.cs, Sprites/Skins/*.cs)를 따랐다.
(() => {
  'use strict';

  const $ = (s, r = document) => r.querySelector(s);
  const $$ = (s, r = document) => [...r.querySelectorAll(s)];
  const reduceMotion = matchMedia('(prefers-reduced-motion: reduce)').matches;
  const clamp = (v, a, b) => Math.max(a, Math.min(b, v));

  /* ───────── 언어 ───────── */
  const TITLES = {
    en: 'Woodada — a cat that gets the zoomies on your taskbar',
    ko: 'Woodada — 작업표시줄 위를 우다다 달리는 고양이',
  };
  let lang = document.documentElement.dataset.lang === 'ko' ? 'ko' : 'en';

  function applyLang(l) {
    lang = l;
    const root = document.documentElement;
    root.lang = l;
    root.dataset.lang = l;
    document.title = TITLES[l];
    try { localStorage.setItem('woodada-lang', l); } catch (e) { /* 저장 못 해도 화면은 바뀐다 */ }
    $$('[data-set-lang]').forEach(b => b.setAttribute('aria-pressed', String(b.dataset.setLang === l)));
    $$('[data-alt-' + l + ']').forEach(el => { el.alt = el.dataset['alt' + (l === 'ko' ? 'Ko' : 'En')]; });
    $$('[data-src-' + l + ']').forEach(el => { el.src = el.dataset['src' + (l === 'ko' ? 'Ko' : 'En')]; });
    $$('.swatch').forEach(b => b.setAttribute('aria-label', b.dataset[l]));
    tickClock();
  }
  $$('[data-set-lang]').forEach(b => b.addEventListener('click', () => applyLang(b.dataset.setLang)));

  /* ───────── 작업표시줄 시계 ───────── */
  function tickClock() {
    const now = new Date();
    const t = $('#clock-t'), d = $('#clock-d');
    if (!t) return;
    t.textContent = now.toLocaleTimeString(lang === 'ko' ? 'ko-KR' : 'en-US', { hour: 'numeric', minute: '2-digit' });
    const p = n => String(n).padStart(2, '0');
    d.textContent = `${now.getFullYear()}-${p(now.getMonth() + 1)}-${p(now.getDate())}`;
  }
  setInterval(tickClock, 15000);

  /* ───────── 최신 버전 표시 (실패하면 조용히 숨김) ───────── */
  fetch('https://api.github.com/repos/Hyuntae-Jeong/Woodada/releases/latest', { headers: { Accept: 'application/vnd.github+json' } })
    .then(r => (r.ok ? r.json() : null))
    .then(j => {
      if (!j || !j.tag_name) return;
      $$('.ver').forEach(a => { a.textContent = j.tag_name; });
      $$('.ver-wrap').forEach(w => { w.hidden = false; });
      updateScan(j);
    })
    .catch(() => {});

  // 백신 검사 링크를 최신 릴리즈 파일로 맞춘다. VirusTotal 주소는 파일 SHA-256이라 릴리즈 파일의 digest로 만들고,
  // 숫자는 릴리즈 워크플로가 본문에 적은 "`파일` — [N개 엔진 중 탐지 M]"에서 읽는다.
  // 숫자가 없으면(검사가 늦게 끝났거나 키가 없던 릴리즈) 링크만 둔다. 해시를 못 받으면 HTML에 적힌 값을 그대로 쓴다.
  function updateScan(rel) {
    const body = rel.body || '';
    $$('.scan-item[data-asset]').forEach(a => {
      const name = a.dataset.asset;
      const asset = (rel.assets || []).find(x => x.name === name);
      const sha = asset && /^sha256:([0-9a-f]{64})$/.exec(asset.digest || '');
      if (!sha) return;
      a.href = 'https://www.virustotal.com/gui/file/' + sha[1];
      const esc = name.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
      const m = new RegExp('`' + esc + '`\\s*—\\s*\\[(\\d+)개 엔진 중 탐지 (\\d+)\\]').exec(body);
      a.classList.toggle('no-count', !m);
      if (!m) return;
      $$('.scan-total', a).forEach(e => { e.textContent = m[1]; });
      $$('.scan-hits', a).forEach(e => { e.textContent = m[2]; });
      a.classList.toggle('has-hits', +m[2] > 0);
    });
  }

  /* ───────── 색 ───────── */
  // 앱의 기본 색 10가지 (Rewards/RewardCatalog.cs)
  const COLORS = [
    ['#1E1E22', 'Black', '까망'], ['#ECE7DF', 'White', '하양'], ['#F4A261', 'Ginger', '치즈'],
    ['#6D8BA8', 'Tabby', '고등어'], ['#9A9AA0', 'Gray', '회색'], ['#C9825B', 'Calico', '삼색'],
    ['#7FB8A4', 'Mint', '민트'], ['#E6C55A', 'Lemon', '레몬'], ['#AE8FC7', 'Lavender', '라벤더'],
    ['#D9626B', 'Cherry', '체리'],
  ];
  const hexRgb = h => { const n = parseInt(h.slice(1), 16); return [n >> 16 & 255, n >> 8 & 255, n & 255]; };
  const rgbHex = c => '#' + c.map(v => Math.round(clamp(v, 0, 255)).toString(16).padStart(2, '0')).join('');
  const mix = (a, b, t) => { const A = hexRgb(a), B = hexRgb(b); return rgbHex(A.map((v, i) => v + (B[i] - v) * t)); };
  const lum = h => { const [r, g, b] = hexRgb(h); return (0.299 * r + 0.587 * g + 0.114 * b) / 255; };
  // 앱의 FrameSprite와 같은 규칙: 밝은 몸이면 어두운 눈, 아니면 흰 눈
  const eyeFor = c => (lum(c) > 0.7 ? '#2D2A30' : '#FFFFFF');

  /* ───────── 고양이 프레임 준비 ───────── */
  const mk = (w, h) => { const c = document.createElement('canvas'); c.width = Math.max(1, Math.ceil(w)); c.height = Math.max(1, Math.ceil(h)); return c; };
  const loadImg = src => new Promise((res, rej) => { const i = new Image(); i.onload = () => res(i); i.onerror = rej; i.src = src; });

  // 프레임마다 {sil: 눈 구멍까지 채운 몸, eye: 눈 구멍} 흰색 마스크를 만든다. 다섯 장 모두 같은 틀로 잘라 발 위치가 흔들리지 않게 한다.
  async function loadMasks() {
    const imgs = await Promise.all([0, 1, 2, 3, 4].map(i => loadImg(`assets/cat/cat_running_${i}.png`)));
    const W = imgs[0].naturalWidth, H = imgs[0].naturalHeight;
    const alphas = imgs.map(img => {
      const c = mk(W, H), x = c.getContext('2d', { willReadFrequently: true });
      x.drawImage(img, 0, 0);
      const d = x.getImageData(0, 0, W, H).data, a = new Uint8Array(W * H);
      for (let i = 0; i < a.length; i++) a[i] = d[i * 4 + 3];
      return a;
    });
    let x0 = W, y0 = H, x1 = -1, y1 = -1;
    for (const a of alphas) for (let y = 0; y < H; y++) for (let x = 0; x < W; x++) {
      if (a[y * W + x] > 8) { if (x < x0) x0 = x; if (x > x1) x1 = x; if (y < y0) y0 = y; if (y > y1) y1 = y; }
    }
    // 1px 여백을 둬서 바깥 채우기가 몸 둘레를 돌 수 있게 한다
    const cw = x1 - x0 + 3, ch = y1 - y0 + 3;
    return alphas.map(a => {
      const al = new Uint8Array(cw * ch);
      for (let y = 0; y <= y1 - y0; y++) for (let x = 0; x <= x1 - x0; x++) al[(y + 1) * cw + x + 1] = a[(y + y0) * W + x + x0];
      // 테두리에서 투명한 곳을 따라 채운 곳 = 바깥. 바깥에 닿지 않는 투명한 곳 = 눈 구멍.
      const out = new Uint8Array(cw * ch), st = [0];
      out[0] = 1;
      while (st.length) {
        const i = st.pop(), x = i % cw, y = (i / cw) | 0;
        const nb = [x > 0 ? i - 1 : -1, x < cw - 1 ? i + 1 : -1, y > 0 ? i - cw : -1, y < ch - 1 ? i + cw : -1];
        for (const j of nb) if (j >= 0 && !out[j] && al[j] < 128) { out[j] = 1; st.push(j); }
      }
      const hole = new Uint8Array(cw * ch);
      for (let i = 0; i < hole.length; i++) hole[i] = !out[i] && al[i] < 128 ? 1 : 0;
      const grown = hole.slice();
      for (let y = 0; y < ch; y++) for (let x = 0; x < cw; x++) {
        if (!hole[y * cw + x]) continue;
        for (let dy = -1; dy <= 1; dy++) for (let dx = -1; dx <= 1; dx++) {
          const nx = x + dx, ny = y + dy;
          if (nx >= 0 && ny >= 0 && nx < cw && ny < ch) grown[ny * cw + nx] = 1;
        }
      }
      const sil = mk(cw, ch), eye = mk(cw, ch);
      const sx = sil.getContext('2d'), ex = eye.getContext('2d');
      const sd = sx.createImageData(cw, ch), ed = ex.createImageData(cw, ch);
      for (let i = 0; i < cw * ch; i++) {
        const k = i * 4;
        sd.data[k] = sd.data[k + 1] = sd.data[k + 2] = 255;
        sd.data[k + 3] = hole[i] ? 255 : al[i];
        ed.data[k] = ed.data[k + 1] = ed.data[k + 2] = 255;
        ed.data[k + 3] = grown[i] ? (hole[i] ? 255 : 255 - al[i]) : 0;
      }
      sx.putImageData(sd, 0, 0);
      ex.putImageData(ed, 0, 0);
      return { sil, eye, w: cw, h: ch };
    });
  }

  // 흰 마스크를 h(장치 픽셀) 높이로 줄여 색을 입힌다
  function paint(mask, color, h) {
    const s = h / mask.height, w = Math.max(1, Math.round(mask.width * s));
    const c = mk(w, h), x = c.getContext('2d');
    x.imageSmoothingQuality = 'high';
    x.drawImage(mask, 0, 0, w, h);
    x.globalCompositeOperation = 'source-in';
    x.fillStyle = color;
    x.fillRect(0, 0, w, h);
    x.globalCompositeOperation = 'source-over'; // 이 캔버스에 덧그리는 쪽(눈 등)이 몸을 지우지 않게 되돌린다
    return c;
  }

  const spriteCache = new Map();
  // 몸색 + 눈색까지 입힌 프레임 한 장
  function catFrame(masks, i, color, h, eyeColor) {
    const key = `${i}|${color}|${h}|${eyeColor || ''}`;
    let c = spriteCache.get(key);
    if (c) return c;
    const m = masks[i];
    c = paint(m.sil, color, h);
    const x = c.getContext('2d');
    x.drawImage(paint(m.eye, eyeColor || eyeFor(color), h), 0, 0);
    spriteCache.set(key, c);
    return c;
  }
  // 눈 없이 실루엣만 (잔상·글리치 갈라짐용)
  function silFrame(masks, i, color, h) {
    const key = `s${i}|${color}|${h}`;
    let c = spriteCache.get(key);
    if (!c) { c = paint(masks[i].sil, color, h); spriteCache.set(key, c); }
    return c;
  }

  // 앱과 비슷한 속도: 사용률 6% → 68px/s, 75% → 252px/s
  const speedFor = p => 50 + 270 * p;
  // 빨리 달릴수록 다리도 빨리 움직인다
  const fpsFor = v => 5 + v / 14;

  class Runner {
    constructor(x, dir) { this.x = x; this.dir = dir; this.frame = 0; }
    step(dt, v, minX, maxX) {
      this.x += this.dir * v * dt;
      if (this.x > maxX) { this.x = maxX; this.dir = -1; }
      if (this.x < minX) { this.x = minX; this.dir = 1; }
      this.frame = (this.frame + dt * fpsFor(v)) % 5;
    }
  }

  // 왼쪽으로 달릴 땐 좌우를 뒤집어 그린다. x, y, w, h는 CSS 픽셀.
  function drawFlipped(ctx, img, x, y, w, h, dir) {
    if (dir >= 0) { ctx.drawImage(img, x, y, w, h); return; }
    ctx.save();
    ctx.translate(x + w, y);
    ctx.scale(-1, 1);
    ctx.drawImage(img, 0, 0, w, h);
    ctx.restore();
  }

  function fitCanvas(canvas) {
    const dpr = Math.min(window.devicePixelRatio || 1, 2);
    const r = canvas.getBoundingClientRect();
    const w = Math.round(r.width * dpr), h = Math.round(r.height * dpr);
    if (canvas.width !== w || canvas.height !== h) { canvas.width = w; canvas.height = h; }
    const ctx = canvas.getContext('2d');
    ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
    return { ctx, w: r.width, h: r.height, dpr };
  }

  // 화면에 보일 때만 그린다
  function onVisible(el, cb) {
    if (!('IntersectionObserver' in window)) { cb(true); return; }
    new IntersectionObserver(es => es.forEach(e => cb(e.isIntersecting)), { rootMargin: '80px' }).observe(el);
  }

  /* ───────── 사용자 활동 → 가짜 CPU 사용률 ───────── */
  let busy = 0;
  let last = null;
  const bump = v => { busy = clamp(busy + v, 0, 1); };
  addEventListener('pointermove', e => {
    if (last) bump(Math.hypot(e.clientX - last.x, e.clientY - last.y) * 0.0011);
    last = { x: e.clientX, y: e.clientY };
  }, { passive: true });
  let lastScroll = scrollY;
  addEventListener('scroll', () => { bump(Math.abs(scrollY - lastScroll) * 0.0009); lastScroll = scrollY; }, { passive: true });
  addEventListener('keydown', () => bump(0.05));
  addEventListener('touchmove', () => bump(0.02), { passive: true });

  /* ───────── 메인 장면 ───────── */
  function heroScene(masks) {
    const scene = $('#hero-scene');
    const canvas = $('.scene-canvas', scene);
    const taskbar = $('.taskbar', scene);
    const cpuRunner = new Runner(40, 1);
    const memRunner = new Runner(260, -1);
    let cpuColor = COLORS[0][0];
    let cpu = 0.05, mem = 0.58, t = 0;
    let visible = true, lastT = 0, uiT = 0;

    // 색 고르기
    const box = $('#swatches');
    COLORS.forEach(([hex, en, ko], i) => {
      const b = document.createElement('button');
      b.type = 'button';
      b.className = 'swatch';
      b.style.background = hex;
      b.dataset.en = en; b.dataset.ko = ko;
      b.setAttribute('role', 'radio');
      b.setAttribute('aria-label', lang === 'ko' ? ko : en);
      b.setAttribute('aria-checked', String(i === 0));
      b.addEventListener('click', () => {
        cpuColor = hex;
        $$('.swatch', box).forEach(s => s.setAttribute('aria-checked', String(s === b)));
      });
      box.appendChild(b);
    });

    const cpuOut = $('#cpu-out'), memOut = $('#mem-out'), cpuBar = $('#cpu-bar'), memBar = $('#mem-bar'), tbCpu = $('#tb-cpu');

    function frame(now) {
      const dt = lastT ? Math.min(0.05, (now - lastT) / 1000) : 0;
      lastT = now;
      t += dt;
      busy *= Math.exp(-dt * 0.9);
      const target = 0.04 + 0.92 * busy + 0.015 * Math.sin(t * 2.3);
      cpu += (target - cpu) * Math.min(1, dt * 5);
      mem = 0.58 + 0.05 * Math.sin(t / 6) + 0.01 * Math.sin(t * 1.7);

      const { ctx, w, h, dpr } = fitCanvas(canvas);
      ctx.clearRect(0, 0, w, h);
      const base = h - taskbar.offsetHeight; // 고양이 발이 작업표시줄 윗변에 닿는다
      const catH = w < 600 ? 30 : 36;
      const devH = Math.round(catH * dpr);
      const aspect = masks[0].w / masks[0].h;
      const catW = catH * aspect;

      if (!reduceMotion) {
        cpuRunner.step(dt, speedFor(cpu), 4, w - catW - 4);
        memRunner.step(dt, speedFor(mem) * 0.9, 4, w - catW - 4);
      }
      const memImg = catFrame(masks, Math.floor(memRunner.frame), '#ECE7DF', devH);
      drawFlipped(ctx, memImg, memRunner.x, base - catH + 2, catW, catH, memRunner.dir);
      const cpuImg = catFrame(masks, Math.floor(cpuRunner.frame), cpuColor, devH);
      drawFlipped(ctx, cpuImg, cpuRunner.x, base - catH + 2, catW, catH, cpuRunner.dir);

      if (now - uiT > 100) {
        uiT = now;
        const c = Math.round(cpu * 100), m = Math.round(mem * 100);
        cpuOut.textContent = c + '%'; memOut.textContent = m + '%'; tbCpu.textContent = c + '%';
        cpuBar.style.width = c + '%'; memBar.style.width = m + '%';
      }
      if (visible && !document.hidden) requestAnimationFrame(frame);
      else lastT = 0;
    }

    const start = () => { lastT = 0; requestAnimationFrame(frame); };
    onVisible(scene, v => { const was = visible; visible = v; if (v && !was) start(); });
    document.addEventListener('visibilitychange', () => { if (!document.hidden && visible) start(); });
    start();
  }

  /* ───────── 냥뽑기 스킨 ───────── */
  // ── 스페셜 스킨 시작 ── Copyright (c) 2026 Hyuntae Jeong. All rights reserved.
  // 여기서 "스페셜 스킨 끝"까지는 MIT License 적용 대상이 아닙니다. 사용 조건: app/src/Woodada/Sprites/Skins/LICENSE

  // 작은 장면 배경: 어두운 바탕화면 + 작업표시줄
  function drawMiniScene(ctx, w, h, barH) {
    const g = ctx.createLinearGradient(0, 0, w, h);
    g.addColorStop(0, '#26294a'); g.addColorStop(1, '#1a1c2b');
    ctx.fillStyle = g; ctx.fillRect(0, 0, w, h);
    ctx.fillStyle = 'rgba(32,32,40,.96)'; ctx.fillRect(0, h - barH, w, barH);
    ctx.fillStyle = 'rgba(255,255,255,.07)'; ctx.fillRect(0, h - barH, w, 1);
    // 작업표시줄 아이콘 자리
    const cx = w / 2;
    ctx.fillStyle = 'rgba(255,255,255,.14)';
    for (let i = -2; i <= 2; i++) roundRect(ctx, cx + i * 22 - 7, h - barH / 2 - 7, 14, 14, 3);
  }
  // 크리스마스 한정 카드 배경: 바탕화면만 눈 내리는 겨울밤(도감 무대 cats.js drawWinter와 같은 색)으로 바꾸고,
  // 작업표시줄은 그대로 두되 위에 눈이 소복이 쌓인다. 고양이는 늘 그렇듯 작업표시줄 위를 달린다.
  const wHash = n => { const s = Math.sin(n * 127.1 + 311.7) * 43758.5453; return s - Math.floor(s); };
  function drawWinterMini(ctx, w, h, barH, t) {
    const hz = h - barH, TAU = Math.PI * 2;
    const sky = ctx.createLinearGradient(0, 0, 0, hz);
    sky.addColorStop(0, '#050816'); sky.addColorStop(1, '#1f3160');
    ctx.fillStyle = sky; ctx.fillRect(0, 0, w, hz);
    // 별
    ctx.fillStyle = '#fff';
    for (let i = 0; i < 40; i++) {
      ctx.globalAlpha = 0.2 + 0.55 * wHash(i + 7) * (0.6 + 0.4 * Math.sin(t * 2 + i));
      ctx.fillRect(Math.round(wHash(i) * w), Math.round(wHash(i + 99) * hz * 0.7), 1.3, 1.3);
    }
    ctx.globalAlpha = 1;
    // 달(오른쪽 위)
    const mr = 13, mx = w - 34, my = 26;
    let g = ctx.createRadialGradient(mx, my, mr * 0.6, mx, my, mr * 3.4);
    g.addColorStop(0, 'rgba(255,240,200,.3)'); g.addColorStop(1, 'rgba(160,185,240,0)');
    ctx.fillStyle = g; ctx.fillRect(mx - mr * 3.4, my - mr * 3.4, mr * 6.8, mr * 6.8);
    g = ctx.createRadialGradient(mx - mr * 0.25, my - mr * 0.3, mr * 0.1, mx, my, mr);
    g.addColorStop(0, '#fffbea'); g.addColorStop(0.8, '#f6e6bc'); g.addColorStop(1, '#e6d09c');
    ctx.fillStyle = g; ctx.beginPath(); ctx.arc(mx, my, mr, 0, TAU); ctx.fill();
    ctx.fillStyle = 'rgba(201,178,128,.25)';
    for (const [dx, dy, r] of [[-0.3, -0.2, 0.2], [0.26, 0.24, 0.27], [-0.12, 0.46, 0.12]]) {
      ctx.beginPath(); ctx.arc(mx + dx * mr, my + dy * mr, r * mr, 0, TAU); ctx.fill();
    }
    // 먼 언덕과 소나무 그림자
    const hillY = x => hz - hz * (0.16 + 0.05 * Math.sin(x / (w * 0.15) + 0.6) + 0.03 * Math.sin(x / (w * 0.06) + 2));
    ctx.fillStyle = '#1b2849';
    ctx.beginPath(); ctx.moveTo(0, hz);
    for (let x = 0; x <= w + 6; x += 6) ctx.lineTo(x, hillY(x));
    ctx.lineTo(w, hz); ctx.closePath(); ctx.fill();
    ctx.fillStyle = '#0f1730';
    const gap = 34;
    for (let i = 0; i * gap < w + gap; i++) {
      const x = i * gap + wHash(i + 40) * gap * 0.6, ph = hz * (0.2 + 0.12 * wHash(i + 60)), base = hillY(x) + 3;
      for (let k = 0; k < 3; k++) {
        const top = base - ph + k * ph * 0.26, bottom = base - ph * 0.28 + k * ph * 0.3, half = ph * 0.4 * (0.55 + k * 0.25);
        ctx.beginPath(); ctx.moveTo(x, top); ctx.lineTo(x + half, bottom); ctx.lineTo(x - half, bottom); ctx.closePath(); ctx.fill();
      }
    }
    // 작업표시줄(그대로) + 위에 쌓인 눈
    ctx.fillStyle = 'rgba(32,32,40,.96)'; ctx.fillRect(0, hz, w, barH);
    const cx = w / 2;
    ctx.fillStyle = 'rgba(255,255,255,.14)';
    for (let i = -2; i <= 2; i++) roundRect(ctx, cx + i * 22 - 7, h - barH / 2 - 7, 14, 14, 3);
    ctx.save();
    ctx.shadowColor = 'rgba(200,225,255,.8)'; ctx.shadowBlur = 6;
    ctx.fillStyle = '#e8f0ff';
    ctx.beginPath(); ctx.moveTo(0, hz + 2);
    for (let x = 0; x <= w + 4; x += 4) ctx.lineTo(x, hz - 1.2 - 1.6 * (0.5 + 0.5 * Math.sin(x * 0.09 + wHash(Math.floor(x / 40)) * 6)));
    ctx.lineTo(w, hz + 2); ctx.closePath(); ctx.fill();
    ctx.restore();
    // 내리는 눈
    ctx.fillStyle = '#f4f8ff';
    for (let i = 0; i < 36; i++) {
      const v = 10 + wHash(i + 500) * 18, r = 0.6 + wHash(i + 600) * 1.2;
      const y = (wHash(i + 700) * (h + 10) + t * v) % (h + 10) - 5;
      const x = ((wHash(i + 800) * w + Math.sin(t * 0.8 + i) * 8) % w + w) % w;
      ctx.globalAlpha = 0.45 + 0.4 * wHash(i + 900);
      ctx.beginPath(); ctx.arc(x, y, r, 0, TAU); ctx.fill();
    }
    ctx.globalAlpha = 1;
  }
  function roundRect(ctx, x, y, w, h, r) {
    ctx.beginPath();
    ctx.moveTo(x + r, y); ctx.arcTo(x + w, y, x + w, y + h, r); ctx.arcTo(x + w, y + h, x, y + h, r);
    ctx.arcTo(x, y + h, x, y, r); ctx.arcTo(x, y, x + w, y, r); ctx.closePath(); ctx.fill();
  }

  // 유령 (Sprites/Skins/GhostSkin.cs): 반투명 몸 45%, 외곽선 50%, 바깥 발광 55%, 키의 25% 떠서 ±10% 흔들림, 1.7초 주기
  const GHOST = '#DDEBFF';
  function ghostFrames(masks, devH) {
    const line = mix(GHOST, '#FFFFFF', 0.5);
    return masks.map(m => {
      const body = paint(m.sil, GHOST, devH);
      const pad = Math.ceil(devH * 0.35);
      const W = body.width + pad * 2, H = body.height + pad * 2;
      const c = mk(W, H), x = c.getContext('2d');
      // 발광: 몸 바깥에만
      x.save();
      x.shadowColor = 'rgba(221,235,255,.95)';
      x.shadowBlur = devH * 0.28;
      x.globalAlpha = 0.55;
      x.drawImage(body, pad, pad); x.drawImage(body, pad, pad);
      x.restore();
      x.globalCompositeOperation = 'destination-out';
      x.drawImage(body, pad, pad);
      x.globalCompositeOperation = 'source-over';
      // 외곽선: 사방으로 민 모양에서 몸을 뺀 테두리
      const ring = mk(W, H), rx = ring.getContext('2d'), lineImg = paint(m.sil, line, devH);
      const o = Math.max(1, Math.round(devH / 36));
      for (const [dx, dy] of [[1, 0], [-1, 0], [0, 1], [0, -1], [1, 1], [-1, -1], [1, -1], [-1, 1]]) rx.drawImage(lineImg, pad + dx * o, pad + dy * o);
      rx.globalCompositeOperation = 'destination-out';
      rx.drawImage(body, pad, pad);
      x.globalAlpha = 0.5; x.drawImage(ring, 0, 0);
      x.globalAlpha = 0.45; x.drawImage(body, pad, pad);
      x.globalAlpha = 1; x.drawImage(paint(m.eye, eyeFor(GHOST), devH), pad, pad);
      return { c, pad };
    });
  }

  // 플래시 (Sprites/Skins/FlashSkin.cs, Rendering/SkinPainter.cs AddFlashTrail): 값과 공식을 앱과 똑같이 맞췄다
  const FLASH = {
    afterimages: 8, trailLength: 0.90, firstOpacity: 0.60, minStrength: 0.35, fullUsage: 40,
    heatStart: 50, heatFull: 60, heatSteps: 5, heatColor: '#D9626B',
    wispCount: 4, wispLength: 1.30, wispSegments: 14,
  };
  const FIRE = ['#FF4D2E', '#FF8A3D', '#FFC24A', '#FFE9A0'];
  const flashStrength = u => FLASH.minStrength + (1 - FLASH.minStrength) * clamp(u / FLASH.fullUsage, 0, 1);
  const speedShare = u => 0.35 + 0.65 * clamp(u / 100, 0, 1);
  // 꼬리 쪽 위치 t(0 = 몸, 1 = 끝)의 색. 몸에 붙은 쪽은 몸색과 섞는다.
  function trailColor(t, body) {
    t = clamp(t, 0, 1);
    const x = t * (FIRE.length - 1), i = Math.min(FIRE.length - 2, Math.floor(x));
    const fire = mix(FIRE[i], FIRE[i + 1], x - i);
    return t < 0.2 ? mix(body, fire, 0.5 + t * 2.5) : fire;
  }
  // 흰 몸 기준. 붉은 몸이면 앱은 주황으로 달아오르지만 여기선 흰 고양이만 쓴다.
  function flashBody(chosen, u) {
    let heat = clamp((u - FLASH.heatStart) / (FLASH.heatFull - FLASH.heatStart), 0, 1);
    heat = Math.round(heat * FLASH.heatSteps) / FLASH.heatSteps;
    return heat <= 0 ? chosen : mix(chosen, FLASH.heatColor, heat);
  }
  // 불꽃 줄기: 등 한가운데쯤에서 뒤로 뻗는 가는 줄. 끝으로 갈수록 가늘고 옅어지며 위로 살짝 들리고 일렁인다.
  function drawWisps(ctx, bx, by, w, h, dir, u, seconds, phase, body, dpr) {
    const k = flashStrength(u);
    const back = bx + (dir > 0 ? w * 0.35 : w * 0.65);
    const maxWidth = Math.max(1.5, h * dpr * 0.07) / dpr;
    const bottom = by + h;
    ctx.lineCap = 'round';
    for (let j = 0; j < FLASH.wispCount; j++) {
      const rnd = 0.5 + 0.5 * Math.sin(j * 12.9898 + phase);
      const len = w * FLASH.wispLength * k * speedShare(u) * (0.55 + 0.45 * rnd);
      const yFrac = 0.12 + 0.6 * j / (FLASH.wispCount - 1);
      const y0 = bottom - h * (1 - yFrac);
      const at = q => [back - dir * len * q, y0 + Math.sin(q * 4.5 - seconds * 14 + j * 1.7 + phase) * h * 0.07 * q - h * 0.08 * q];
      for (let s = 0; s < FLASH.wispSegments; s++) {
        const a = s / FLASH.wispSegments, b = (s + 1) / FLASH.wispSegments;
        const [x1, y1] = at(a), [x2, y2] = at(b);
        ctx.globalAlpha = 0.75 * k * (1 - a);
        ctx.strokeStyle = trailColor(a, body);
        ctx.lineWidth = Math.max(0.6 / dpr, (1 - a) * maxWidth);
        ctx.beginPath(); ctx.moveTo(x1, y1); ctx.lineTo(x2, y2); ctx.stroke();
      }
    }
    ctx.globalAlpha = 1;
  }

  // 글리치 (Sprites/Skins/GlitchSkin.cs): 평소엔 빨강·청록이 옅게 번지고, 가끔 갈라지며 가로 줄이 밀리고 노이즈가 튄다
  const GL_A = '#FF2E63', GL_B = '#22E4FF';

  // 털실 (Sprites/Skins/YarnSkin.cs): 털실 뭉치를 툭툭 차며 달린다. 빨리 달릴수록 세게 차서 통통 튀며 멀리 굴러가고,
  // 털실이 뒤로 빠지면 뒷발로 머리 위로 넘긴다. 두 마리가 같이 입으면 털실 하나로 패스한다. 값과 공식은 앱과 같다.
  const YARN = {
    ball: 0.40, kickSoft: 1.5, kickHard: 2.4, hopSoft: 0.04, hopHard: 0.65, bounce: 0.35, lobHeight: 1.4,
    thread: 1.1, strands: 3, yieldBodies: 6, gravity: 30, cooldown: 0.15, segs: 10,
    // 굴러가는 거리(몸 너비). 앱 작업표시줄은 0.5~3.2, 무대는 폭이 몸 6~8개라 앱 설정 창 미리보기(YarnTuning.Preview) 값을 쓴다.
    softGap: 0.5, hardGap: 3.2, stageSoftGap: 0.5, stageHardGap: 2.0,
    colors: ['#E0474C', '#F28AB2', '#4C8BF5', '#F2C14E', '#5DBB63'], // 빨강·분홍·파랑·노랑·초록
  };
  const lerp = (a, b, k) => a + (b - a) * k;
  const yarnJitter = (a, b) => a + Math.random() * (b - a);
  // 차는 힘: 앱은 달리는 속도로 정하는데, 그 값은 사용률^0.7과 같다(0 살포시 ~ 1 세게).
  const yarnPower = u => Math.pow(clamp(u / 100, 0, 1), 0.7);
  const yarnKick = p => lerp(YARN.kickSoft, YARN.kickHard, p);
  const yarnHop = p => lerp(YARN.hopSoft, YARN.hopHard, p);
  const yarnGap = p => lerp(YARN.softGap, YARN.hardGap, p);
  const stageGap = p => lerp(YARN.stageSoftGap, YARN.stageHardGap, p);
  function hsl(hex) {
    const [r, g, b] = hexRgb(hex).map(v => v / 255), mx = Math.max(r, g, b), mn = Math.min(r, g, b), l = (mx + mn) / 2, d = mx - mn;
    if (!d) return { h: 0, s: 0, l };
    const s = d / (1 - Math.abs(2 * l - 1));
    const h = mx === r ? ((g - b) / d + 6) % 6 : mx === g ? (b - r) / d + 2 : (r - g) / d + 4;
    return { h: h * 60, s, l };
  }
  // 털실 색: 입은 고양이들 색과 색상환에서 가장 먼 것. 모두 무채색이면 빨강.
  function yarnColor(bodies) {
    const hues = bodies.map(hsl).filter(c => c.s >= 0.25 && c.l >= 0.15 && c.l <= 0.85).map(c => c.h);
    if (!hues.length) return YARN.colors[0];
    const dist = (a, b) => { const d = Math.abs(a - b) % 360; return d > 180 ? 360 - d : d; };
    let best = YARN.colors[0], far = -1;
    for (const y of YARN.colors) {
      const d = Math.min(...hues.map(h => dist(h, hsl(y).h)));
      if (d > far) { far = d; best = y; }
    }
    return best;
  }

  // 털실 하나와 그걸 차는 고양이들(앱의 YarnPlay). 고양이는 { x: 몸 왼쪽, dir, w, h, v: px/s, p: 차는 힘 } 이고,
  // 프레임마다 같은 객체의 값을 고쳐 넘긴다. 털실 좌표는 x(가운데)와 바닥에서 뜬 높이 h, 실 꼬리 ry도 바닥에서 위로 잰다.
  function makeYarn() {
    const b = {
      x: 0, h: 0, vx: 0, vh: 0, decel: 0, angle: 0, squash: 0, power: 0, lob: false, last: null, cool: 0, owner: null,
      r: 2, bh: 1, bw: 1, time: 0, spark: NaN, sparkX: 0, sparkDir: 1, sparkP: 0, rx: [], ry: [], px: [], py: [], ready: false,
    };
    let acc = 0;
    const center = c => c.x + c.w / 2;
    const decelFor = (w, v, p) => Math.max(w * 0.03, Math.pow((yarnKick(p) - 1) * v, 2) / (2 * stageGap(p) * w));
    function respawn(cat, drop) {
      const w = cat.w, p = cat.p;
      b.x = center(cat) + cat.dir * (w / 2 + b.r + stageGap(p) * w * 0.5);
      b.h = drop ? cat.h * 0.9 : 0;
      b.vx = cat.dir * cat.v; b.vh = 0; b.decel = decelFor(w, cat.v, p);
      b.squash = 0; b.power = p; b.lob = false; b.last = cat; b.cool = 0; b.spark = NaN;
      for (let i = 0; i <= YARN.segs; i++) { b.rx[i] = b.px[i] = b.x; b.ry[i] = b.py[i] = 0; }
    }
    function touched(cat, p, x) {
      b.power = p; b.last = cat; b.cool = YARN.cooldown;
      b.spark = b.time; b.sparkX = x; b.sparkDir = cat.dir; b.sparkP = p;
    }
    function kick(cat, front) {
      const g = YARN.gravity * b.bh, p = cat.p;
      b.vx = cat.dir * yarnKick(p) * cat.v * yarnJitter(0.9, 1.1);
      b.decel = decelFor(cat.w, cat.v, p);
      b.vh = yarnHop(p) * Math.sqrt(2 * g * b.bh * 0.6) * yarnJitter(0.7, 1.15);
      b.squash = 0.25 + 0.75 * p; // 살포시 차면 거의 안 찌그러지고, 세게 차면 확 찌그러진다
      touched(cat, p, front);
    }
    // 뒷발로 넘기기: 머리 위로 띄워 앞으로 보낸다. 날아가는 동안 고양이가 달린 거리까지 셈해서 앞에 떨어지게.
    function lob(cat) {
      const g = YARN.gravity * b.bh, p = cat.p;
      const vh = Math.sqrt(2 * g * b.bh * YARN.lobHeight * lerp(0.6, 1.25, p)), flight = 2 * vh / g;
      const land = center(cat) + cat.dir * (cat.v * flight + cat.w / 2 + b.r + stageGap(p) * cat.w * 0.6);
      b.vx = (land - b.x) / flight; b.vh = vh; b.lob = true;
      b.decel = decelFor(cat.w, cat.v, p);
      b.squash = 0.25 + 0.75 * p;
      touched(cat, p, b.x);
    }
    // 누가 차고, 넘기고, 맡기는지
    function play(cats) {
      for (const c of cats) {
        if (b.owner && c !== b.owner) continue;
        const front = c.dir > 0 ? c.x + c.w : c.x;
        if (c.dir * (b.x - center(c)) > 0 && c.dir * (b.x - front) < b.r * 0.4 && b.h < b.bh * 0.45 && c.dir * b.vx < c.v * 1.05) {
          kick(c, front);
          return;
        }
      }
      if (b.h >= b.bh * 0.2) return;
      // 털실이 내 뒤로 빠졌으면 넘긴다. 같이 쓰는 털실이면, 털실을 앞에 두고 다가오는 고양이가 가까이 있을 때는 맡긴다.
      let behind = null, coming = false;
      for (const c of cats) {
        if (b.owner && c !== b.owner) continue;
        const ahead = c.dir * (b.x - center(c));
        if (ahead <= 0 && -ahead < c.w * 2.5 && (!behind || Math.abs(center(c) - b.x) < Math.abs(center(behind) - b.x))) behind = c;
        if (ahead > 0 && ahead < c.w * YARN.yieldBodies) coming = true;
      }
      if (behind) { if (!coming) lob(behind); }
      else if (b.owner && b.owner.dir * (center(b.owner) - b.x) >= b.owner.w * 2.5) respawn(b.owner, true);
    }
    // 실 꼬리: 털실 가운데에 매달린 짧은 밧줄(버렛 적분). 바닥에 닿은 마디는 끌리며 느려진다.
    function stepRope(dt) {
      const air = Math.pow(0.98, dt * 30), drag = Math.pow(0.55, dt * 30);
      const seg = Math.max(0.5, YARN.thread * b.bw / YARN.segs), g = YARN.gravity * b.bh * 0.6;
      const x = b.rx, y = b.ry, px = b.px, py = b.py;
      x[0] = b.x; y[0] = b.h + b.r;
      for (let i = 1; i <= YARN.segs; i++) {
        const vx = (x[i] - px[i]) * (y[i] <= 0.1 ? drag : air), vy = (y[i] - py[i]) * air;
        px[i] = x[i]; py[i] = y[i];
        x[i] += vx; y[i] += vy - g * dt * dt;
      }
      for (let k = 0; k < 6; k++) {
        for (let i = 1; i <= YARN.segs; i++) {
          const dx = x[i] - x[i - 1], dy = y[i] - y[i - 1], d = Math.max(1e-6, Math.hypot(dx, dy)), diff = (d - seg) / d;
          if (i === 1) { x[i] -= dx * diff; y[i] -= dy * diff; }
          else { x[i - 1] += dx * diff * 0.5; y[i - 1] += dy * diff * 0.5; x[i] -= dx * diff * 0.5; y[i] -= dy * diff * 0.5; }
        }
        for (let i = 1; i <= YARN.segs; i++) if (y[i] < 0) y[i] = 0;
      }
    }
    function stepBall(dt, cats, left, right) {
      const g = YARN.gravity * b.bh;
      b.cool = Math.max(0, b.cool - dt);
      b.vh -= g * dt; b.h += b.vh * dt;
      if (b.h <= 0) {
        b.h = 0;
        // 넘긴 털실이 처음 땅에 닿으면 찬 것처럼 고양이보다 조금 빠른 속도만 남긴다
        if (b.lob && b.vh < 0 && b.last) b.vx = Math.sign(b.vx) * Math.min(Math.abs(b.vx), yarnKick(b.power) * b.last.v);
        if (b.vh < -Math.sqrt(2 * g * b.bh * 0.04)) { b.vh = -b.vh * YARN.bounce; b.squash = Math.max(b.squash, 0.7); }
        else b.vh = 0;
        if (b.vh === 0) b.lob = false;
      }
      if (b.h === 0) { const m = Math.abs(b.vx) - b.decel * dt; b.vx = m > 0 ? Math.sign(b.vx) * m : 0; }
      b.x += b.vx * dt;
      if (b.x < left + b.r) { b.x = left + b.r; b.vx = Math.abs(b.vx) * 0.5; }
      if (b.x > right - b.r) { b.x = right - b.r; b.vx = -Math.abs(b.vx) * 0.5; }
      b.angle += b.vx * dt / b.r;
      b.squash *= Math.exp(-dt * 14);
      if (!b.lob && b.cool <= 0) play(cats);
      stepRope(dt);
    }
    // 고양이들이 움직인 바로 뒤에 부른다. left·right는 털실이 굴러갈 수 있는 끝.
    b.step = (dt, cats, left, right) => {
      if (!cats.length) return;
      const owner = cats.length === 1 ? cats[0] : null;
      b.bh = cats.reduce((s, c) => s + c.h, 0) / cats.length;
      b.bw = cats.reduce((s, c) => s + c.w, 0) / cats.length;
      b.r = Math.max(2, b.bh * YARN.ball / 2);
      if (!b.ready || b.owner !== owner || b.x < left - b.r || b.x > right + b.r) { b.ready = true; b.owner = owner; respawn(owner || cats[0], false); }
      // 앱처럼 1/60초씩 나눠 진행해서 화면 fps와 상관없이 같은 움직임이 나오게 한다
      acc = Math.min(acc + dt, 0.25);
      while (acc >= 1 / 60) { acc -= 1 / 60; b.time += 1 / 60; stepBall(1 / 60, cats, left, right); }
    };
    return b;
  }

  // 멈춘 털실 한 장(공유 이미지·작은 그림): 고양이 앞에서 막 차여 떠오른 털실과 바닥에 늘어진 실 꼬리.
  function stillYarn(catX, catW, catH, p) {
    const r = catH * YARN.ball / 2, x = catX + catW + r * 1.7, h = catH * 0.32 * p;
    const b = { x, h, vx: 0, r, bh: catH, bw: catW, angle: 0.7, squash: 0, time: 0.05, spark: p > 0.2 ? 0 : NaN, sparkX: catX + catW, sparkDir: 1, sparkP: p, rx: [], ry: [] };
    const seg = YARN.thread * catW / YARN.segs;
    let rx = x, ry = h + r;
    for (let i = 0; i <= YARN.segs; i++) {
      b.rx[i] = rx; b.ry[i] = ry;
      const down = Math.min(ry, seg * 0.8);
      ry -= down;
      rx -= Math.sqrt(Math.max(0, seg * seg - down * down)) * (0.9 + 0.2 * Math.sin(i * 1.7));
    }
    return b;
  }

  // 몸 뒤에 깔리는 것: 실 꼬리와 바닥 그림자. floor는 바닥 줄의 y(CSS 픽셀).
  function drawYarnBack(ctx, b, color, floor, dpr) {
    const lw = Math.max(1 / dpr, b.bh / 28);
    ctx.save();
    ctx.strokeStyle = mix(color, '#000000', 0.12); ctx.lineWidth = lw; ctx.lineCap = 'round'; ctx.lineJoin = 'round';
    ctx.beginPath();
    for (let i = 0; i <= YARN.segs; i++) ctx[i ? 'lineTo' : 'moveTo'](b.rx[i], floor - b.ry[i] - lw / 2);
    ctx.stroke();
    // 높이 뜰수록 작고 옅은 그림자
    const up = Math.min(1, b.h / (b.bh * 1.5));
    ctx.fillStyle = `rgba(0,0,0,${0.35 * (1 - up * 0.7)})`;
    ctx.beginPath(); ctx.ellipse(b.x, floor, b.r * (1 - up * 0.4), Math.max(0.8 / dpr, b.r * 0.22), 0, 0, Math.PI * 2); ctx.fill();
    ctx.restore();
  }

  // 몸 앞에 그리는 것: 바람 줄, 털실, 찰 때 발끝에서 튄 선.
  function drawYarnFront(ctx, b, color, floor, dpr) {
    const r = b.r, cx = b.x, cy = floor - b.h - r, body = b.bh;
    ctx.save();
    ctx.lineCap = 'round';
    // 바람 줄: 세게 차서 빨리 굴러갈 때만 뒤로 끌린다
    const fast = Math.min(1, (Math.abs(b.vx) / Math.max(1, b.bw) - 5) / 8);
    if (fast > 0) {
      const dir = Math.sign(b.vx), x0 = cx - dir * r * 1.3;
      ctx.strokeStyle = '#FFFFFF'; ctx.globalAlpha = 0.55 * fast; ctx.lineWidth = Math.max(1 / dpr, body / 32);
      for (const [dy, len] of [[-0.45, 0.8], [0, 1.2], [0.45, 0.7]]) {
        ctx.beginPath(); ctx.moveTo(x0, cy + dy * r); ctx.lineTo(x0 - dir * r * 2.2 * len * fast, cy + dy * r); ctx.stroke();
      }
      ctx.globalAlpha = 1;
    }
    // 털실. 차이거나 바닥에 떨어진 순간 바닥 쪽을 축으로 옆으로 퍼졌다가 돌아온다.
    const sq = b.squash * 0.22, bottom = floor - b.h, dark = mix(color, '#000000', 0.38);
    ctx.save();
    ctx.translate(cx, bottom); ctx.scale(1 + sq, 1 - sq); ctx.translate(-cx, -bottom);
    ctx.fillStyle = color;
    ctx.beginPath(); ctx.arc(cx, cy, r, 0, Math.PI * 2); ctx.fill();
    // 감긴 실 줄: 구르는 만큼 돌아간다
    ctx.strokeStyle = dark; ctx.lineWidth = Math.max(1 / dpr, r / 5);
    for (let i = 0; i < YARN.strands; i++) {
      ctx.beginPath(); ctx.ellipse(cx, cy, r * 0.9, r * (0.28 + 0.5 * (i % 2)), b.angle + i * Math.PI / YARN.strands, 0, Math.PI * 2); ctx.stroke();
    }
    // 하이라이트와 테두리
    ctx.fillStyle = mix(color, '#FFFFFF', 0.45); ctx.globalAlpha = 0.7;
    ctx.beginPath(); ctx.arc(cx - r * 0.35, cy - r * 0.38, r * 0.28, 0, Math.PI * 2); ctx.fill();
    ctx.globalAlpha = 1;
    const outline = Math.max(1 / dpr, r / 6);
    ctx.lineWidth = outline;
    ctx.beginPath(); ctx.arc(cx, cy, r - outline / 2, 0, Math.PI * 2); ctx.stroke();
    ctx.restore();
    // 찰 때 튀는 짧은 선. 살포시 차면 옅은 선 하나, 세게 차면 길고 많은 선이 오래 남는다.
    const p = b.sparkP, age = (b.time - b.spark) / lerp(0.12, 0.22, p);
    if (age >= 0 && age < 1) {
      const len = body * 0.18 * lerp(0.45, 1.5, p) * (0.5 + age), off = body * 0.1 + body * 0.15 * age * lerp(0.6, 1.4, p);
      ctx.strokeStyle = '#FFFFFF'; ctx.globalAlpha = (1 - age) * lerp(0.45, 1, p); ctx.lineWidth = Math.max(1 / dpr, body / 28 * lerp(0.8, 1.4, p));
      const angles = p < 0.3 ? [-0.35] : p < 0.6 ? [-0.9, -0.35, 0.2] : [-1.15, -0.75, -0.35, 0.05, 0.4];
      for (const a of angles) {
        const dx = Math.cos(a) * b.sparkDir, dy = Math.sin(a), sx = b.sparkX + dx * off, sy = floor - r + dy * off;
        ctx.beginPath(); ctx.moveTo(sx, sy); ctx.lineTo(sx + dx * len, sy + dy * len); ctx.stroke();
      }
    }
    ctx.restore();
  }

  // 다꾸 (Sprites/Skins/DakuSkin.cs): 흰 테두리를 두른 스티커 고양이가 지나간 자리에 가끔 스티커를 붙인다.
  // 큰 스티커 13종(모양 8 + 고양이 자세 5)과 그 둘레에 작은 스티커 0~3장, 색은 붙일 때마다 아무 파스텔색.
  // 빨리 달릴수록 자주 붙이고 큰 스티커끼리는 몸 3개만큼 띄운다. 남았다가 귀퉁이부터 들려 떨어진다. 값과 공식은 앱과 같다.
  // 앱 작업표시줄은 12~3초마다 붙이고 1분 남는데, 무대는 폭이 좁아 앱 설정 창 미리보기(DakuTuning.Preview) 값을 쓴다.
  const DAKU = {
    outline: 0.07, shadow: 0.30, mainMin: 0.45, mainMax: 0.85, smallMin: 0.22, smallMax: 0.40, smallCount: 3, spread: 0.30,
    tilt: 20, gap: 3, pop: 0.22, peel: 1.1, fold: 0.65, drop: 0.55,
    appSlow: 12, appFast: 3, slow: 5, fast: 1.5, life: 20, first: 0.8,
  };
  const DAKU_BODY = '#FFB0DA'; // 앱 뽑기 무대·도감처럼 솜사탕 분홍 몸(흰 테두리가 잘 보인다)
  const DAKU_MAIN = 13, DAKU_SMALL = 8, DAKU_CAT = 8;
  const DAKU_LIVE = { n: 0, max: 1, size: 0.65 }; // 무대에 지금 붙은 큰 스티커 수, 들어갈 수 있는 수, 마지막 크기(능력치용)
  const dRand = (a, b) => a + Math.random() * (b - a);
  const dakuPower = u => Math.pow(clamp(u / 100, 0, 1), 0.7); // 앱은 달리는 속도로 정하는데, 그 값은 사용률^0.7과 같다
  function dakuHsl(h, s, l) {
    h = ((h % 360) + 360) % 360;
    const c = (1 - Math.abs(2 * l - 1)) * s, x = c * (1 - Math.abs((h / 60) % 2 - 1)), m = l - c / 2;
    const [r, g, b] = h < 60 ? [c, x, 0] : h < 120 ? [x, c, 0] : h < 180 ? [0, c, x] : h < 240 ? [0, x, c] : h < 300 ? [x, 0, c] : [c, 0, x];
    return '#' + [r, g, b].map(v => Math.round(clamp((v + m) * 255, 0, 255)).toString(16).padStart(2, '0')).join('');
  }
  const dakuPastel = h => dakuHsl(h, dRand(0.62, 0.85), dRand(0.76, 0.84));
  function dakuTint(c, color) {
    const t = mk(c.width, c.height), x = t.getContext('2d');
    x.drawImage(c, 0, 0); x.globalCompositeOperation = 'source-in'; x.fillStyle = color; x.fillRect(0, 0, t.width, t.height);
    return t;
  }
  // 그림(둘레에 여백이 있는 캔버스)을 스티커로: 동그란 붓으로 민 흰 테두리 + 아래로 살짝 뜬 그림자. 떨어질 때 쓸 뒷면도 만든다.
  function dakuStickerize(art, b) {
    const W = art.width, H = art.height, white = mk(W, H), wx = white.getContext('2d');
    for (let dy = -b; dy <= b; dy++) for (let dx = -b; dx <= b; dx++) if (dx * dx + dy * dy <= b * b + b * 0.5) wx.drawImage(art, dx, dy);
    wx.globalCompositeOperation = 'source-in'; wx.fillStyle = '#fff'; wx.fillRect(0, 0, W, H);
    const out = mk(W, H), o = out.getContext('2d');
    o.save();
    o.filter = `blur(${Math.max(0.5, b * 0.6)}px)`; o.globalAlpha = DAKU.shadow;
    o.drawImage(dakuTint(white, '#000'), 0, Math.max(1, Math.round(b * 0.7)));
    o.restore();
    o.drawImage(white, 0, 0); o.drawImage(art, 0, 0);
    out.back = dakuTint(white, '#f3f1ee'); out.shade = dakuTint(white, '#000');
    return out;
  }
  // 스티커 모양 (가운데 0,0 · 키 s, 장치 픽셀). 앱 DakuSkin.Shapes와 같다.
  function dakuShape(x, kind, s, color, hue) {
    const dark = mix(color, '#000000', 0.25), P = Math.PI;
    x.lineJoin = 'round'; x.lineCap = 'round'; x.lineWidth = Math.max(1, s / 16); x.strokeStyle = dark; x.fillStyle = color;
    const fs = () => { x.fill(); x.stroke(); };
    const star = r0 => { x.beginPath(); for (let i = 0; i < 10; i++) { const r = i % 2 ? r0 * 0.48 : r0, a = -P / 2 + i * P / 5; x.lineTo(Math.cos(a) * r, Math.sin(a) * r + s * 0.04); } x.closePath(); fs(); };
    const heart = k => { x.beginPath(); x.moveTo(0, k * 0.42); x.bezierCurveTo(-k * 0.62, k * 0.02, -k * 0.5, -k * 0.5, 0, -k * 0.2); x.bezierCurveTo(k * 0.5, -k * 0.5, k * 0.62, k * 0.02, 0, k * 0.42); fs(); };
    switch (kind) {
      case 0: star(s * 0.52); break;
      case 1: heart(s); break;
      case 2:
        for (let i = 0; i < 5; i++) { const a = -P / 2 + i * P * 2 / 5; x.beginPath(); x.arc(Math.cos(a) * s * 0.26, Math.sin(a) * s * 0.26, s * 0.21, 0, P * 2); fs(); }
        x.beginPath(); x.arc(0, 0, s * 0.15, 0, P * 2); x.fillStyle = '#fff2a6'; fs(); break;
      case 3:
        x.beginPath(); x.arc(-s * 0.26, s * 0.08, s * 0.2, P * 0.5, P * 1.5); x.arc(-s * 0.04, -s * 0.08, s * 0.26, P * 1.05, P * 1.85);
        x.arc(s * 0.27, s * 0.06, s * 0.2, P * 1.4, P * 0.5); x.closePath(); fs(); break;
      case 4:
        for (const d of [-1, 1]) {
          x.beginPath(); x.moveTo(0, 0); x.quadraticCurveTo(d * s * 0.3, -s * 0.42, d * s * 0.52, -s * 0.22);
          x.quadraticCurveTo(d * s * 0.6, s * 0.02, d * s * 0.5, s * 0.2); x.quadraticCurveTo(d * s * 0.3, s * 0.3, 0, 0); fs();
          x.beginPath(); x.moveTo(d * s * 0.05, s * 0.06); x.lineTo(d * s * 0.26, s * 0.46); x.lineTo(d * s * 0.12, s * 0.42); x.lineTo(d * s * 0.02, s * 0.5); x.closePath(); fs();
        }
        x.beginPath(); x.arc(0, 0, s * 0.11, 0, P * 2); fs(); break;
      case 5:
        x.beginPath(); x.moveTo(0, s * 0.48); x.quadraticCurveTo(-s * 0.5, s * 0.1, -s * 0.36, -s * 0.18);
        x.quadraticCurveTo(0, -s * 0.34, s * 0.36, -s * 0.18); x.quadraticCurveTo(s * 0.5, s * 0.1, 0, s * 0.48); fs();
        x.fillStyle = '#ffffff';
        for (const [px, py] of [[-0.16, -0.04], [0.14, -0.06], [0, 0.1], [-0.12, 0.22], [0.12, 0.2], [0, 0.34]]) { x.beginPath(); x.ellipse(px * s, py * s, Math.max(0.6, s * 0.035), Math.max(0.8, s * 0.05), 0, 0, P * 2); x.fill(); }
        x.fillStyle = '#9fd99b'; x.strokeStyle = '#5f9e5b'; x.beginPath();
        for (let i = 0; i < 10; i++) { const r = i % 2 ? s * 0.08 : s * 0.24, a = P + i * P / 9; x.lineTo(Math.cos(a) * r, -s * 0.24 + Math.sin(a) * r * 0.55); }
        x.closePath(); fs(); break;
      case 6:
        x.beginPath(); x.ellipse(0, s * 0.18, s * 0.27, s * 0.21, 0, 0, P * 2); fs();
        for (const [px, py, a] of [[-0.33, -0.08, -0.4], [-0.12, -0.3, -0.12], [0.12, -0.3, 0.12], [0.33, -0.08, 0.4]]) { x.beginPath(); x.ellipse(px * s, py * s, s * 0.11, s * 0.14, a, 0, P * 2); fs(); }
        break;
      case 7: {
        const outer = s * 0.56, th = s * 0.1, cy = s * 0.26;
        x.lineCap = 'butt';
        for (let i = 0; i < 4; i++) { x.beginPath(); x.arc(0, cy, outer - th * (i + 0.5), P, P * 2); x.strokeStyle = dakuHsl(hue + i * 55, 0.74, 0.8); x.lineWidth = th + 0.6; x.stroke(); }
        x.lineCap = 'round'; x.strokeStyle = dark; x.lineWidth = Math.max(1, s / 16);
        x.beginPath(); x.arc(0, cy, outer, P, P * 2); x.stroke();
        x.beginPath(); x.arc(0, cy, outer - th * 4, P, P * 2); x.stroke();
        x.beginPath(); x.moveTo(-outer, cy); x.lineTo(-outer + th * 4, cy); x.moveTo(outer, cy); x.lineTo(outer - th * 4, cy); x.stroke();
        break;
      }
      case DAKU_MAIN: { // 반짝이
        const R = s * 0.52, r = s * 0.12;
        x.beginPath(); x.moveTo(0, -R);
        for (let i = 0; i < 4; i++) { const a = -P / 2 + i * P / 2, b = a + P / 4, c = a + P / 2; x.quadraticCurveTo(Math.cos(b) * r, Math.sin(b) * r, Math.cos(c) * R, Math.sin(c) * R); }
        x.closePath(); fs(); break;
      }
      case DAKU_MAIN + 1: x.beginPath(); x.arc(0, 0, s * 0.42, 0, P * 2); fs(); break;
      case DAKU_MAIN + 2: heart(s * 1.1); break;
      case DAKU_MAIN + 3: star(s * 0.52); break;
      case DAKU_MAIN + 4:
        x.beginPath(); x.ellipse(-s * 0.14, s * 0.3, s * 0.18, s * 0.13, -0.4, 0, P * 2); fs();
        x.lineWidth = Math.max(1, s * 0.09); x.beginPath(); x.moveTo(s * 0.03, s * 0.28); x.lineTo(s * 0.03, -s * 0.44);
        x.quadraticCurveTo(s * 0.22, -s * 0.3, s * 0.32, -s * 0.12); x.strokeStyle = color; x.stroke(); break;
      case DAKU_MAIN + 5: {
        const R = s * 0.46;
        x.beginPath(); x.arc(0, 0, R, P * 0.35, P * 1.65); x.arc(R * 0.42, -R * 0.08, R * 0.8, P * 1.45, P * 0.55, true); x.closePath(); fs(); break;
      }
      case DAKU_MAIN + 6:
        x.beginPath(); x.moveTo(0, -s * 0.48); x.bezierCurveTo(s * 0.18, -s * 0.2, s * 0.36, 0, s * 0.36, s * 0.16);
        x.arc(0, s * 0.16, s * 0.36, 0, P); x.bezierCurveTo(-s * 0.36, 0, -s * 0.18, -s * 0.2, 0, -s * 0.48); fs(); break;
      case DAKU_MAIN + 7:
        for (let i = 0; i < 4; i++) { const a = P / 4 + i * P / 2; x.beginPath(); x.arc(Math.cos(a) * s * 0.19, Math.sin(a) * s * 0.19 - s * 0.04, s * 0.19, 0, P * 2); fs(); }
        x.beginPath(); x.moveTo(0, s * 0.1); x.quadraticCurveTo(s * 0.06, s * 0.32, s * 0.2, s * 0.46); x.stroke(); break;
    }
  }
  // 스티커 한 장을 그린다(장치 픽셀). k: {kind, s(CSS px), bodyH(CSS px), tilt, color, flip, hue, frame}
  function dakuSticker(masks, k, dpr) {
    if (k.img && k.dpr === dpr) return k.img;
    const S = Math.max(2, Math.round(k.s * dpr)), body = k.bodyH * dpr;
    const b = Math.max(1, Math.round(Math.max(1, Math.round(body * DAKU.outline)) * clamp(S / (body * 0.6), 0.5, 1)));
    const pad = Math.ceil(S * 0.9 + b * 3 + 4), art = mk(pad * 2, pad * 2), x = art.getContext('2d');
    x.translate(pad, pad); x.rotate(k.tilt);
    if (k.kind >= DAKU_CAT && k.kind < DAKU_MAIN) {
      // 고양이 자세 스티커: 파스텔 몸 + 눈. 키를 s로 맞추면 고양이는 옆으로 길어서 조금 줄인다.
      const h = Math.max(2, Math.round(S * 0.85)), f = catFrame(masks, k.kind - DAKU_CAT, k.color, h), w = f.width;
      if (k.flip) x.scale(-1, 1);
      x.drawImage(f, -w / 2, -h / 2);
    } else dakuShape(x, k.kind, S, k.color, k.hue);
    k.img = dakuStickerize(art, b); k.dpr = dpr; k.b = b;
    return k.img;
  }
  // 몸: 고른 색 + 눈에 흰 테두리·그림자. 프레임 다섯 장을 만들어 둔다.
  function dakuFrames(masks, color, devH) {
    const b = Math.max(1, Math.round(devH * DAKU.outline)), pad = b + Math.max(1, Math.round(b * 0.7)) + Math.ceil(b * 1.2) + 2;
    return masks.map((_, i) => {
      const f = catFrame(masks, i, color, devH), art = mk(f.width + pad * 2, f.height + pad * 2);
      art.getContext('2d').drawImage(f, pad, pad);
      return { c: dakuStickerize(art, b), pad };
    });
  }
  // 붙은 스티커 한 장. 붙는 순간 톡 눌리고, 떨어질 때 귀퉁이부터 접혀 넘어간 뒤 툭 떨어진다.
  function drawDakuSticker(ctx, masks, k, t, floor, dpr) {
    if (t < k.popAt) return;
    const img = dakuSticker(masks, k, dpr), W = img.width / dpr, H = img.height / dpr, cx = k.x, cy = floor - k.y;
    ctx.save();
    ctx.translate(cx, cy);
    if (k.goneAt !== undefined && t >= k.goneAt) {
      const q = t - k.goneAt, fold = DAKU.peel * DAKU.fold, drop = DAKU.peel * DAKU.drop;
      if (k.peelAngle === undefined) k.peelAngle = dRand(0, Math.PI * 2);
      const ux = Math.cos(k.peelAngle), uy = Math.sin(k.peelAngle), R = k.s / 2 + (k.b + 1) / dpr;
      const e = Math.min(1, q / fold), d = R * (1 - 1.55 * e * e * (3 - 2 * e));
      if (q > fold) {
        const g = Math.min(1, (q - fold) / drop), body = k.bodyH;
        ctx.translate(ux * body * 0.15 * g, -body * 0.25 * g + body * 1.6 * g * g);
        ctx.rotate(k.spin * 2.2 * g); ctx.scale(1 - 0.25 * g, 1 - 0.25 * g);
        ctx.globalAlpha = 1 - g;
      }
      const half = (c, from, to) => {
        const vx = -uy, vy = ux, far = Math.max(W, H) * 3;
        c.beginPath();
        c.moveTo(ux * from + vx * far, uy * from + vy * far); c.lineTo(ux * from - vx * far, uy * from - vy * far);
        c.lineTo(ux * to - vx * far, uy * to - vy * far); c.lineTo(ux * to + vx * far, uy * to + vy * far);
        c.closePath(); c.clip();
      };
      const far = Math.max(W, H) * 3;
      ctx.save(); half(ctx, d - far, d); ctx.drawImage(img, -W / 2, -H / 2, W, H); ctx.restore();
      ctx.save(); half(ctx, d - far, d);
      ctx.transform(1 - 2 * ux * ux, -2 * ux * uy, -2 * ux * uy, 1 - 2 * uy * uy, 2 * d * ux, 2 * d * uy);
      half(ctx, d, d + far);
      ctx.drawImage(img.back, -W / 2, -H / 2, W, H);
      const band = W / 16;
      for (let i = 0; i < 4; i++) {
        ctx.save(); half(ctx, d + band * i, d + band * (i + 1));
        ctx.globalAlpha *= 0.18 * (1 - (i + 0.5) / 4); ctx.drawImage(img.shade, -W / 2, -H / 2, W, H);
        ctx.restore();
      }
      ctx.restore();
    } else {
      const p = Math.min(1, (t - k.popAt) / DAKU.pop);
      const sx = p < 0.5 ? 1.25 - 0.13 * (p / 0.5) : 1.12 - 0.12 * ((p - 0.5) / 0.5);
      const sy = p < 0.5 ? 1.25 - 0.4 * (p / 0.5) : 0.85 + 0.15 * ((p - 0.5) / 0.5);
      ctx.globalAlpha = Math.min(1, p * 4); ctx.scale(sx, sy);
      ctx.drawImage(img, -W / 2, -H / 2, W, H);
    }
    ctx.restore();
  }
  // 무대 하나의 스티커 판. step(dt, cat{x 몸 왼쪽, dir, w, h, p}, left, right)로 진행하고 draw로 그린다.
  function makeDaku() {
    const list = [];
    let t = 0, next = DAKU.first, lastH = 0;
    const vanish = DAKU.peel * (DAKU.fold + DAKU.drop);
    function sticker(cat, kind, s) {
      return { kind, s, bodyH: cat.h, tilt: dRand(-DAKU.tilt, DAKU.tilt) * Math.PI / 180, color: dakuPastel(dRand(0, 360)),
        flip: Math.random() < 0.5, hue: dRand(0, 360), spin: dRand(-1, 1), born: t };
    }
    function place(cat, left, right) {
      const s = cat.h * dRand(DAKU.mainMin, DAKU.mainMax), x = cat.x + cat.w / 2 - cat.dir * cat.w * 0.7;
      if (x < left + s * 0.6 || x > right - s * 0.6) return false;
      if (list.some(k => k.main && Math.abs(k.x - x) < DAKU.gap * cat.w)) return false;
      const main = Object.assign(sticker(cat, Math.floor(Math.random() * DAKU_MAIN), s), { x, y: dRand(s * 0.5, Math.max(s * 0.5, cat.h - s * 0.5)), popAt: t, main: true });
      list.push(main);
      DAKU_LIVE.size = s / cat.h;
      // 작은 스티커는 큰 스티커 둘레에만 0~3장, 하나씩 톡톡 뒤따라 붙는다
      const want = Math.floor(Math.random() * (DAKU.smallCount + 1));
      for (let tries = 0, n = 0; tries < want * 30 && n < want; tries++) {
        const ss = cat.h * dRand(DAKU.smallMin, DAKU.smallMax), r = ss / 2, mr = s / 2;
        const a = dRand(0, Math.PI * 2), d = lerp(mr * 0.6, mr + r + cat.h * DAKU.spread, Math.sqrt(Math.random()));
        const sx = main.x + Math.cos(a) * d * 1.6, sy = main.y - Math.sin(a) * d;
        if (sx < left + r || sx > right - r || sy < r || sy > cat.h - r) continue;
        if (list.some(k => k !== main && Math.hypot(k.x - sx, k.y - sy) < k.s / 2 + r + cat.h * 0.12)) continue;
        n++;
        list.push(Object.assign(sticker(cat, DAKU_MAIN + Math.floor(Math.random() * DAKU_SMALL), ss), { x: sx, y: sy, born: main.born, popAt: t + 0.09 * n, order: n }));
      }
      return true;
    }
    return {
      list,
      get t() { return t; },
      step(dt, cat, left, right) {
        t += dt;
        // 크기가 바뀌면(창 크기) 앱처럼 우수수 뗀다
        if (lastH && Math.abs(lastH - cat.h) > 0.5) for (const k of list) if (k.goneAt === undefined) k.goneAt = t + dRand(0, 0.5);
        lastH = cat.h;
        if (t >= next) next = t + (place(cat, left, right) ? lerp(DAKU.slow, DAKU.fast, cat.p) * dRand(0.7, 1.3) : 0.5);
        for (const k of list) if (k.goneAt === undefined && t - k.born >= DAKU.life) k.goneAt = t + (k.main ? 0 : 0.12 * k.order);
        for (let i = list.length - 1; i >= 0; i--) if (list[i].goneAt !== undefined && t - list[i].goneAt >= vanish) list.splice(i, 1);
        DAKU_LIVE.n = list.filter(k => k.main && k.goneAt === undefined).length;
        DAKU_LIVE.max = Math.floor((right - left) / (DAKU.gap * cat.w)) + 1;
      },
      draw(ctx, masks, floor, dpr) { for (const k of list) drawDakuSticker(ctx, masks, k, t, floor, dpr); },
    };
  }
  // 멈춘 한 장(공유 이미지·썸네일): 몸 뒤로 정해 둔 스티커들. x: 몸 왼쪽, y: 몸 위, 오른쪽을 보고 달린다.
  const DAKU_STILL = [
    { kind: 0, dx: -1.15, y: 0.55, s: 0.62, tilt: -0.25, color: '#a9d8ff' },
    { kind: DAKU_MAIN, dx: -0.72, y: 0.92, s: 0.28, tilt: 0.2, color: '#fff3a0' },
    { kind: 10, dx: -2.35, y: 0.42, s: 0.8, tilt: 0.18, color: '#c8f5c0', flip: true },
    { kind: DAKU_MAIN + 1, dx: -1.75, y: 0.86, s: 0.24, tilt: 0, color: '#ffc7a8' },
    { kind: 1, dx: -3.55, y: 0.5, s: 0.66, tilt: -0.12, color: '#ffb0d0' },
    { kind: DAKU_MAIN + 7, dx: -3.05, y: 0.22, s: 0.3, tilt: 0.3, color: '#d9c8ff' },
  ];
  function drawDakuStill(ctx, masks, x, y, catW, catH, devH, dpr, count = DAKU_STILL.length) {
    const floor = y + catH;
    for (const d of DAKU_STILL.slice(0, count)) {
      const k = d.k || (d.k = { kind: d.kind, s: catH * d.s, bodyH: catH, tilt: d.tilt, color: d.color, flip: !!d.flip, hue: 200, popAt: -1, spin: 0 });
      if (k.bodyH !== catH) Object.assign(k, { s: catH * d.s, bodyH: catH, img: null });
      k.x = x + catW / 2 + d.dx * catW; k.y = d.y * catH;
      drawDakuSticker(ctx, masks, k, 1, floor, dpr);
    }
    if (!DAKU_STILL.frames || DAKU_STILL.devH !== devH) { DAKU_STILL.frames = dakuFrames(masks, DAKU_BODY, devH); DAKU_STILL.devH = devH; }
    const f = DAKU_STILL.frames[1], pad = f.pad / dpr;
    ctx.drawImage(f.c, x - pad, y - pad, f.c.width / dpr, f.c.height / dpr);
  }

  // 네온 (Sprites/Skins/NeonSkin.cs): 몸 테두리를 따라 네온관이 빛나고(안쪽에 하얀 심), 몸 안은 고른 색이 어둡게 살짝 비친다.
  // 관 둘레로 빛이 번지고, 가끔 접촉 불량 난 간판처럼 깜빡인다. 사용률이 높을수록 더 환하고(40%에서 가장) 더 자주 깜빡인다.
  // 값과 공식은 앱과 같다. 앱 작업표시줄 고양이는 관 두께가 1단위라, 크게 그리는 카드에서는 키 30px마다 1단위로 관과 번짐을 키운다.
  const NEON = {
    core: 0.80, fill: 0.10, dimEye: 0.35, glow: 5.0, glowOpacity: 0.80, minStrength: 0.40, fullUsage: 40,
    buzz: 0.06, rateIdle: 0.08, rateFull: 0.2,
    body: '#1E1E22', tube: '#3EF0FF', // 앱 뽑기 무대·도감처럼 까망 고양이에 청록 네온
  };
  const neonStrength = u => NEON.minStrength + (1 - NEON.minStrength) * clamp(u / NEON.fullUsage, 0, 1);
  const neonRate = u => NEON.rateIdle + (NEON.rateFull - NEON.rateIdle) * clamp(u / 100, 0, 1);
  const neonRand = (a, b) => a + Math.random() * (b - a);
  function neonTint(src, color) {
    const c = mk(src.width, src.height), x = c.getContext('2d');
    x.drawImage(src, 0, 0); x.globalCompositeOperation = 'source-in'; x.fillStyle = color; x.fillRect(0, 0, c.width, c.height);
    return c;
  }
  // 프레임마다 앱과 같은 네 층(발광 · 바탕 · 관 · 심)을 만들어 둔다. 밝기는 층마다 불투명도로만 바꾼다.
  function neonFrames(masks, devH) {
    const unit = Math.max(1, Math.round(devH / 30)), blur = NEON.glow * unit, pad = Math.ceil(blur * 2.5) + unit + 2;
    const core = mix(NEON.tube, '#FFFFFF', 0.7), dim = mix(NEON.tube, '#555560', 0.72), fill = mix(NEON.body, '#000000', 0.45);
    const disk = [];
    for (let dy = -unit; dy <= unit; dy++) for (let dx = -unit; dx <= unit; dx++) if (dx * dx + dy * dy <= unit * unit + unit * 0.5) disk.push([dx, dy]);
    return masks.map(m => {
      const sil = paint(m.sil, '#FFFFFF', devH), W = sil.width + pad * 2, H = sil.height + pad * 2;
      const layer = () => { const c = mk(W, H); return [c, c.getContext('2d')]; };
      const [body, bx] = layer(); bx.drawImage(sil, pad, pad);
      const [eye, ex] = layer(); ex.drawImage(paint(m.eye, '#FFFFFF', devH), pad, pad);
      // 관: 몸에서 안쪽으로 1단위 깎은 몸을 뺀 테두리
      const [inner, ix] = layer(); ix.drawImage(body, 0, 0); ix.globalCompositeOperation = 'destination-in';
      for (const [dx, dy] of disk) ix.drawImage(body, dx, dy);
      const [ring, rx] = layer(); rx.drawImage(body, 0, 0); rx.globalCompositeOperation = 'destination-out'; rx.drawImage(inner, 0, 0);
      const tube = neonTint(ring, NEON.tube), eyeLit = neonTint(eye, core);
      // 발광: 넓게 번진 빛 + 좁게 번진 빛. 가는 관을 흐리면 빛이 흩어지니 여러 번 겹친다(앱은 같은 이유로 세기를 곱한다).
      const [glow, gx] = layer();
      gx.filter = `blur(${blur}px)`; for (let i = 0; i < 3; i++) gx.drawImage(tube, 0, 0);
      gx.filter = `blur(${Math.max(0.5, blur * 0.35)}px)`; for (let i = 0; i < 2; i++) gx.drawImage(tube, 0, 0);
      // 바탕: 어둡게 비친 몸 + 꺼진 유리관 + 희미한 눈. 늘 그대로 찍는다.
      const [base, sx] = layer();
      sx.globalAlpha = NEON.fill; sx.drawImage(neonTint(body, fill), 0, 0);
      sx.globalAlpha = 1; sx.drawImage(neonTint(ring, dim), 0, 0);
      sx.globalAlpha = NEON.dimEye; sx.drawImage(eyeLit, 0, 0);
      // 켜진 관 + 켜진 눈
      const [lit, lx] = layer(); lx.drawImage(tube, 0, 0); lx.drawImage(eyeLit, 0, 0);
      return { glow, base, tube: lit, core: neonTint(ring, core), pad };
    });
  }
  // 깜빡임(앱 NeonSkin.Advance·StartFlicker). 깜빡임 한 번은 꺼졌다 켜졌다 하는 단계 몇 개이고 끝은 늘 켜짐이다.
  // 멈췄다가 다시 그리면(dt 0) 앱이 새로 입었을 때처럼 꺼진 채 잠깐 있다가 몇 번 더듬고 켜진다.
  function makeNeon() {
    const s = { t: 0, steps: [], lit: 1 };
    const start = boot => {
      let at = s.t;
      s.steps = [];
      if (boot) { at += neonRand(0.25, 0.4); s.steps.push([at, 0]); }
      const n = boot ? 5 + Math.floor(Math.random() * 3) : 2 + Math.floor(Math.random() * 4);
      for (let i = 0; i < n; i++) {
        const off = i % 2 === 0;
        at += off ? neonRand(0.03, 0.09) : neonRand(0.04, 0.16);
        s.steps.push([at, off ? neonRand(0, 0.25) : neonRand(0.6, 1)]);
      }
    };
    s.step = (dt, u) => {
      if (reduceMotion) { s.lit = 1; return; }
      if (dt === 0 && !s.steps.length) start(true);
      s.t += dt;
      while (s.steps.length && s.t >= s.steps[0][0]) s.steps.shift();
      if (!s.steps.length && Math.random() < neonRate(u) * dt) start(false);
      s.lit = (s.steps.length ? s.steps[0][1] : 1) * (1 - NEON.buzz * Math.random());
    };
    return s;
  }
  // 네온 한 프레임. x, y: 몸 왼쪽 위(CSS 픽셀), lit: 켜진 정도(0~1).
  function drawNeon(ctx, f, x, y, dpr, dir, u, lit) {
    const pad = f.pad / dpr, W = f.base.width / dpr, H = f.base.height / dpr, k = neonStrength(u);
    const put = (img, a) => { if (a <= 0.004) return; ctx.globalAlpha = Math.min(1, a); drawFlipped(ctx, img, x - pad, y - pad, W, H, dir); };
    put(f.glow, NEON.glowOpacity * k * lit);
    put(f.base, 1);
    put(f.tube, lit);
    put(f.core, lit * NEON.core * (0.6 + 0.4 * k));
    ctx.globalAlpha = 1;
  }

  // 산타냥·루돌프냥 (Sprites/Skins/ChristmasSkin.cs, docs/cats/cats.js와 같은 코드): 크리스마스 기간 한정 스킨. 색·좌표·공식은 앱과 같다.
  //  · 산타냥: 산타 모자, 벨트 산타복(목둘레·소매 끝 흰 털, 검은 벨트와 금 버클), 등에 초록 자루. 자루에서 선물을 뒤로 던지고,
  //    바닥에 떨어진 선물은 뚜껑이 튀며 색종이가 터진다. 사용률이 높을수록 자주 던진다(7초 → 1.8초, 80%를 넘으면 가끔 하나 더).
  //  · 루돌프냥: 몽글 뿔, 빨간 목줄과 금방울, 빨간 코. 코는 숨 쉬듯 빛나다 55%부터 앞길을 비추고, 70%를 넘으면 반짝반짝 깜빡인다.
  //    50%를 넘으면 방울에서 음표가 나온다. 썰매(두 마리가 같이 입을 때)는 홈페이지에서 보여 주지 않는다.
  // 부품 좌표는 앱처럼 고양이 프레임 픽셀(키 73) 기준이다. 홈페이지 마스크는 앱 프레임 둘레에 1px씩 여백을 둬서(키 75) 1px 밀어 그린다.
  const XMAS = {
    hat: '#D6283B', hatDark: '#97142A', hatLight: '#EE5A66', hatEdge: 'rgba(90,8,20,.55)', fur: '#FFFFFF', furShade: '#D9D2C6',
    belt: '#26262B', gold: '#E8B53A', goldDark: '#8C6210',
    sack: '#2F7A4D', sackDark: '#1B4D31', sackLight: '#4FA06E',
    antlerNear: '#C98B55', antlerNearEdge: '#6B4122', antlerFar: '#B97D4A', antlerFarEdge: '#5E3719', antlerShine: '#F2C996',
    collar: '#C62B36', collarEdge: '#6E0F18', bell: '#F2C14E', bellEdge: '#8A5A12', bellShine: '#FFF1B8',
    noseEdge: '#8A0A16', noseDim: '#D81B2B', noseLit: '#FF3A44', noseShineDim: '#FF8A8A', noseShineLit: '#FFD6D6',
    glow: '255,60,55', beam: '255,70,60', note: '247,212,106', poof: '255,240,190',
    gifts: [['#D6283B', '#F2C14E'], ['#2F7A4D', '#F05A64'], ['#F4F1EA', '#D6283B'], ['#E8B53A', '#2F7A4D'], ['#3D72C2', '#F4F1EA']], // 상자, 리본
    confetti: ['#D6283B', '#2F9A5F', '#F2C14E', '#FFFFFF', '#5B8FE0'],
    giftSlow: 7, giftFast: 1.8, demoEvery: 2.4, maxBits: 220, burst: 16, maxGifts: 4,
    noteSlow: 1.5, noteFast: 0.45, noteFrom: 0.5, beamFrom: 0.55, beamFull: 0.8, blinkFrom: 0.7,
    demoLevels: [0.3, 0.65, 0.9], demoStep: 4,
    // 앱 도감·냥뽑기 무대 몸색(RewardCatalog.ShowcaseColor): 산타냥은 하얀 고양이, 루돌프냥은 갈색
    santaBody: '#ECE7DF', rudolphBody: '#C9825B',
  };
  const XMAS_H = 73, TAU = Math.PI * 2;
  const XMAS_CACHE = new Map();
  const xRand = (a, b) => a + Math.random() * (b - a);
  const xSeg = (t, a, b) => clamp((t - a) / (b - a), 0, 1);
  const xHash = i => { const v = Math.sin(i * 127.1 + 311.7) * 43758.5453; return v - Math.floor(v); };
  // 산타냥 선물 간격(초), 루돌프냥 코 밝기(0~1)·앞길 빛 세기·음표 간격. 앱 공식 그대로.
  const giftEvery = level => lerp(XMAS.giftSlow, XMAS.giftFast, clamp(level, 0, 1));
  const noseBright = (level, t) => level >= XMAS.blinkFrom
    ? 0.3 + 0.7 * clamp(Math.sin(t * TAU * 2.2) * 2.5 + 0.5, 0, 1)
    : clamp(0.45 + 0.4 * level + 0.12 * Math.sin(t * 2.4), 0, 1);
  const beamStrength = (level, bright) => xSeg(level, XMAS.beamFrom, XMAS.beamFull) * bright;
  const noteEvery = level => lerp(XMAS.noteSlow, XMAS.noteFast, xSeg(level, XMAS.noteFrom, 1));
  // 모자 끝이 꺾인 방향(0 위, π/2 뒤). 바쁠수록 바람에 덜 눕고 꼿꼿해지며, 달리는 박자에 흔들린다.
  const hatPhi = (level, ph) => lerp(2.05, 1.4, clamp(level, 0, 1)) + 0.16 * Math.sin(ph - 1.1);

  // 프레임마다 부품 자리(앱 FrameSprite.FindAnchors와 같은 방법): 눈 구멍 중 가장 큰 둘의 가운데와 기울기, 등선 위 자루 자리.
  // 좌표는 앱 프레임 픽셀(마스크 좌표 - 1). 산타복을 자를 몸 윤곽(눈 구멍은 비운 것)도 같이 만든다.
  function xmasAnchors(masks) {
    if (masks.xmas) return masks.xmas;
    masks.xmas = masks.map(m => {
      const W = m.w, H = m.h, w = W - 2, h = H - 2;
      const sd = m.sil.getContext('2d').getImageData(0, 0, W, H).data, ed = m.eye.getContext('2d').getImageData(0, 0, W, H).data;
      const alpha = new Uint8Array(w * h), hole = new Uint8Array(w * h);
      const body = mk(W, H), bx = body.getContext('2d'), bd = bx.createImageData(W, H);
      for (let y = 0; y < h; y++) for (let x = 0; x < w; x++) {
        // 마스크에서 눈 구멍은 몸(sil)과 눈(eye) 둘 다 꽉 찬 곳이다
        const k = ((y + 1) * W + x + 1) * 4, i = y * w + x;
        hole[i] = sd[k + 3] === 255 && ed[k + 3] === 255 ? 1 : 0;
        alpha[i] = hole[i] ? 0 : sd[k + 3];
        bd.data[k] = bd.data[k + 1] = bd.data[k + 2] = 255; bd.data[k + 3] = alpha[i];
      }
      bx.putImageData(bd, 0, 0);
      const blobs = mask => {
        const seen = new Uint8Array(w * h), out = [];
        for (let s = 0; s < mask.length; s++) {
          if (!mask[s] || seen[s]) continue;
          const cells = [s];
          seen[s] = 1;
          for (let q = 0; q < cells.length; q++) {
            const i = cells[q], x = i % w, y = (i / w) | 0;
            for (const j of [x > 0 ? i - 1 : -1, x < w - 1 ? i + 1 : -1, y > 0 ? i - w : -1, y < h - 1 ? i + w : -1]) {
              if (j >= 0 && mask[j] && !seen[j]) { seen[j] = 1; cells.push(j); }
            }
          }
          let sx = 0, sy = 0;
          for (const i of cells) { sx += i % w; sy += (i / w) | 0; }
          out.push({ n: cells.length, cells, x: sx / cells.length, y: sy / cells.length });
        }
        return out;
      };
      // 눈: 작은 구멍 중 머리 쪽(오른쪽)에 있는 것을 1px 넓힌다. 고양이는 귀 안쪽도 구멍이라 가장 큰 둘만 눈으로 쓴다.
      const eye = new Uint8Array(w * h);
      for (const b of blobs(hole)) if (b.n <= w * h / 100 && b.x >= w * 0.55) for (const i of b.cells) eye[i] = 1;
      const grown = eye.slice();
      for (let y = 0; y < h; y++) for (let x = 0; x < w; x++) {
        if (!eye[y * w + x]) continue;
        for (let dy = -1; dy <= 1; dy++) for (let dx = -1; dx <= 1; dx++) {
          const nx = x + dx, ny = y + dy;
          if (nx >= 0 && ny >= 0 && nx < w && ny < h) grown[ny * w + nx] = 1;
        }
      }
      const eyes = blobs(grown).sort((p, q) => q.n - p.n);
      const [back, front] = eyes.length >= 2 ? (eyes[0].x <= eyes[1].x ? [eyes[0], eyes[1]] : [eyes[1], eyes[0]])
        : eyes.length ? [eyes[0], { x: eyes[0].x + 1, y: eyes[0].y }] : [{ x: w * 0.82, y: h * 0.33 }, { x: w * 0.82 + 1, y: h * 0.33 }];
      const top = [];
      let tailX = -1;
      for (let x = 0; x < w; x++) {
        top[x] = h;
        for (let y = 0; y < h; y++) if (alpha[y * w + x] >= 128) { top[x] = y; break; }
        if (tailX < 0 && top[x] < h) tailX = x;
      }
      const Top = x => top[clamp(Math.round(x), 0, w - 1)];
      const eyeMid = { x: (back.x + front.x) / 2, y: (back.y + front.y) / 2 };
      // 자루 자리: 두 눈 가운데에서 44만큼 뒤 등선
      const seatX = eyeMid.x - Math.min(44, (eyeMid.x - Math.max(0, tailX)) * 0.55);
      return {
        w, h, alpha, body, eye: eyeMid, tilt: Math.atan2(front.y - back.y, front.x - back.x),
        seat: { x: seatX, y: Top(seatX) }, seatAngle: Math.atan2(Top(seatX + 8) - Top(seatX - 8), 16) * 0.6,
      };
    });
    return masks.xmas;
  }
  // 머리 좌표(두 눈 가운데가 0, 두 눈을 잇는 선이 x축) → 프레임 픽셀
  function xHead(a, lx, ly) {
    const c = Math.cos(a.tilt), s = Math.sin(a.tilt);
    return [a.eye.x + lx * c - ly * s, a.eye.y + lx * s + ly * c];
  }

  // 산타복이 덮는 곳(앱 ChristmasSkin.CatSuits, 프레임 픽셀, 오른쪽을 볼 때). 허리 밑단은 xHem이 둥글게 잇는다.
  const xP = (...v) => { const o = []; for (let i = 0; i < v.length; i += 2) o.push([v[i], v[i + 1]]); return o; };
  function xHem(front) {
    const b = front[0], f = front[front.length - 1], p1 = [b[0] + 1.5, b[1] + (f[1] - b[1]) * 0.7], p2 = [b[0] + (f[0] - b[0]) * 0.35, f[1] + 1];
    const pts = front.slice();
    for (let i = 1; i < 24; i++) {
      const t = 1 - i / 24, m = 1 - t, c = [m * m * m, 3 * m * m * t, 3 * m * t * t, t * t * t];
      pts.push([0, 1].map(j => c[0] * b[j] + c[1] * p1[j] + c[2] * p2[j] + c[3] * f[j]));
    }
    return pts;
  }
  const XMAS_SUITS = [
    { poly: xHem(xP(54, 11, 124, 11, 124, 51, 98, 51, 98, 64, 78, 64)), cuffs: [xP(98, 52, 98, 63), xP(79, 63.5, 96, 63.5)], belt: [73, 15, 76, 57] },
    { poly: xHem(xP(49, 8, 119, 8, 119, 63, 70, 63)), cuffs: [xP(69, 63, 84, 63)], belt: [62, 13, 65, 63] },
    { poly: xHem(xP(55, 13, 119, 13, 119, 56, 72, 56)), cuffs: [xP(71, 56, 86, 56)], belt: [68, 15, 71, 55] },
    { poly: xHem(xP(49, 11, 124, 11, 124, 35, 99, 35, 99, 51, 84, 51)), cuffs: [xP(99, 35, 99, 51)], belt: [67, 13, 70, 47] },
    { poly: xHem(xP(52, 11, 124, 11, 124, 39, 100, 39, 100, 61, 85, 61, 84, 52)), cuffs: [xP(100, 39, 100, 61)], belt: [69, 13, 71, 49] },
  ];

  /* 그리기 도우미 (좌표는 지금 변환 기준) */
  const xPath = (c, pts) => { c.beginPath(); pts.forEach(([x, y], i) => (i ? c.lineTo(x, y) : c.moveTo(x, y))); };
  function xRect(c, x, y, w, h, color, alpha = 1) {
    if (alpha < 1) { c.save(); c.globalAlpha *= alpha; }
    c.fillStyle = color; c.fillRect(x, y, w, h);
    if (alpha < 1) c.restore();
  }
  function xDot(c, x, y, rx, color, alpha = 1, ry = rx) {
    if (alpha < 1) { c.save(); c.globalAlpha *= alpha; }
    c.fillStyle = color; c.beginPath(); c.ellipse(x, y, rx, ry, 0, 0, TAU); c.fill();
    if (alpha < 1) c.restore();
  }
  function xRound(c, x, y, w, h, r, color) {
    c.fillStyle = color; c.beginPath();
    c.moveTo(x + r, y); c.arcTo(x + w, y, x + w, y + h, r); c.arcTo(x + w, y + h, x, y + h, r);
    c.arcTo(x, y + h, x, y, r); c.arcTo(x, y, x + w, y, r); c.closePath(); c.fill();
  }
  function xLine(c, pts, color, width) {
    c.lineCap = 'round'; c.lineJoin = 'round'; c.strokeStyle = color; c.lineWidth = width;
    xPath(c, pts); c.stroke();
  }

  // 산타복 한 장을 몸 프레임과 같은 크기(장치 픽셀)로 만든다(앱 ComposeSuit). 몸 그림 위에 그대로 겹쳐 찍는다.
  // 1) 옷 영역을 빨간 천으로 칠하고 목둘레와 얼굴 앞쪽을 빼고 몸 윤곽으로 자른다. 2) 천 위에만 벨트와 금 버클.
  // 3) 목둘레·소매 끝 흰 털을 몸보다 살짝 부푼 윤곽까지만 남긴다.
  function xmasSuit(masks, i, devH) {
    const key = `suit${i}|${devH}`;
    if (XMAS_CACHE.has(key)) return XMAS_CACHE.get(key);
    const m = masks[i], a = xmasAnchors(masks)[i], S = XMAS_SUITS[i], s = devH / m.h, W = Math.max(1, Math.round(m.w * s));
    const layer = () => { const cv = mk(W, devH), c = cv.getContext('2d'); c.imageSmoothingQuality = 'high'; c.setTransform(s, 0, 0, s, s, s); return [cv, c]; };
    const [cloth, c] = layer();
    const g = c.createLinearGradient(0, a.eye.y - 12, 0, a.eye.y + 28);
    g.addColorStop(0, XMAS.hatLight); g.addColorStop(0.4, XMAS.hat); g.addColorStop(1, XMAS.hatDark);
    xPath(c, S.poly); c.closePath(); c.fillStyle = g; c.fill();
    // 머리 빼기: 목둘레 원 + 얼굴 앞쪽(턱 높이 위). 앞으로 뻗은 다리는 턱보다 아래라 남는다.
    c.globalCompositeOperation = 'destination-out';
    const neck = xHead(a, -4, 1.5);
    xDot(c, neck[0], neck[1], 13.5, '#000');
    c.save(); c.translate(a.eye.x, a.eye.y); c.rotate(a.tilt); c.fillRect(-1, -40, 40, 52.5); c.restore();
    c.globalCompositeOperation = 'destination-in';
    c.drawImage(a.body, -1, -1);
    c.globalCompositeOperation = 'source-atop';
    const [x1, y1, x2, y2] = S.belt;
    c.lineCap = 'butt'; c.strokeStyle = XMAS.belt; c.lineWidth = 4.4;
    c.beginPath(); c.moveTo(x1, y1); c.lineTo(x2, y2); c.stroke();
    c.strokeStyle = 'rgba(255,255,255,.16)'; c.lineWidth = 0.7;
    c.beginPath(); c.moveTo(x1 - 1.4, y1); c.lineTo(x2 - 1.4, y2); c.stroke();
    // 벨트 선에서 몸 안에 든 구간의 가운데보다 조금 등 쪽에 버클을 단다
    let first = -1, last = -1;
    for (let j = 0; j <= 100; j++) {
      const t = j / 100, px = Math.round(lerp(x1, x2, t)), py = Math.round(lerp(y1, y2, t));
      if (px < 0 || py < 0 || px >= a.w || py >= a.h || a.alpha[py * a.w + px] <= 100) continue;
      if (first < 0) first = t;
      last = t;
    }
    const mid = first >= 0 ? (first + last) / 2 : 0.5, span = first >= 0 ? last - first : 0.5, tb = mid - span * 0.08;
    c.save();
    c.translate(lerp(x1, x2, tb), lerp(y1, y2, tb)); c.rotate(Math.atan2(y2 - y1, x2 - x1) - Math.PI / 2);
    xRound(c, -3, -3.3, 6, 6.6, 1.2, XMAS.goldDark); xRound(c, -2.7, -3, 5.4, 6, 1, XMAS.gold);
    xRect(c, -1.5, -1.8, 3, 3.6, XMAS.belt); xRect(c, -0.35, -1.8, 0.7, 3.6, XMAS.gold);
    c.restore();
    // 흰 털. 많이 줄여 그릴 때는 보송이가 1픽셀도 안 돼 지저분하니 매끈한 띠만.
    const [fur, f] = layer(), fluffy = s >= 0.7, ring = [];
    for (let q = 1.4; q <= 3.8; q += 0.08) ring.push(xHead(a, -4 + Math.cos(q) * 13.5, 1.5 + Math.sin(q) * 13.5));
    xFur(f, ring, 4.4, fluffy);
    for (const cuff of S.cuffs) xFur(f, cuff, 3.6, fluffy);
    const [swollen, d] = layer();
    d.drawImage(a.body, -1, -1);
    for (let j = 0; j < 8; j++) d.drawImage(a.body, -1 + Math.cos(j * TAU / 8) * 1.1, -1 + Math.sin(j * TAU / 8) * 1.1);
    f.setTransform(1, 0, 0, 1, 0, 0); f.globalCompositeOperation = 'destination-in'; f.drawImage(swollen, 0, 0);
    c.setTransform(1, 0, 0, 1, 0, 0); c.globalCompositeOperation = 'source-over'; c.drawImage(fur, 0, 0);
    if (XMAS_CACHE.size > 60) XMAS_CACHE.clear();
    XMAS_CACHE.set(key, cloth);
    return cloth;
  }
  // 흰 털 띠: 그늘 한 겹 + 흰 띠 + (fluffy면) 가장자리 보송이(양쪽 번갈아)
  function xFur(c, pts, w, fluffy) {
    c.save(); c.translate(0.3, 0.6); xLine(c, pts, XMAS.furShade, w + 0.5); c.restore();
    xLine(c, pts, XMAS.fur, w);
    if (!fluffy) return;
    let n = 0;
    for (let i = 1; i < pts.length; i++) {
      const [x0, y0] = pts[i - 1], dx = pts[i][0] - x0, dy = pts[i][1] - y0, len = Math.hypot(dx, dy);
      if (len < 1e-6) continue;
      const nx = -dy / len, ny = dx / len;
      for (let q = 0; q < len; q += 2.2, n++) {
        const o = (n % 2 === 1 ? 1 : -1) * w * 0.42;
        xDot(c, x0 + dx * q / len + nx * o, y0 + dy * q / len + ny * o, w * 0.34, XMAS.fur);
      }
    }
  }

  // 선물 상자 하나. 가운데가 0이고 한 변이 size다. 열린 상자는 뚜껑 없이 안쪽이 어둡게 보인다.
  function xGift(c, size, gift, open) {
    const [box, ribbon] = XMAS.gifts[gift], q = size / 2;
    xRect(c, -q, -q, size, size, box);
    xRect(c, q * 0.25, -q, q * 0.75, size, '#000', 0.16);
    xRect(c, -size * 0.09, -q, size * 0.18, size, ribbon);
    if (open) { xRect(c, -q, -q, size, size * 0.14, '#000', 0.35); return; }
    xRect(c, -q * 1.12, -q * 1.12, size * 1.12, size * 0.28, box);
    xRect(c, -q * 1.12, -q * 1.12, size * 1.12, size * 0.07, '#FFF', 0.2);
    xRect(c, -size * 0.09, -q * 1.12, size * 0.18, size * 0.28, ribbon);
    xBow(c, 0, -q * 1.12, size * 0.2, ribbon);
  }
  function xBow(c, cx, cy, r, color) {
    for (const side of [-1, 1]) {
      c.save(); c.translate(cx + side * r * 0.85, cy - r * 0.45); c.rotate(-side * 0.5);
      xDot(c, 0, 0, r * 0.9, color, 1, r * 0.55);
      c.restore();
    }
    xDot(c, cx, cy - r * 0.2, r * 0.38, color);
  }

  // 산타 모자(머리 좌표). 원뿔 꼭대기에서 끝이 뒤로 꺾여 방울이 달린다.
  function xHat(c, phi) {
    const b = [-3, -11], k = [-5, -29], t = [k[0] - 14 * Math.sin(phi), k[1] - 14 * Math.cos(phi)], L = [], R = [];
    for (let i = 0; i <= 16; i++) {
      const q = i / 16, m = 1 - q;
      const px = m * m * b[0] + 2 * m * q * k[0] + q * q * t[0], py = m * m * b[1] + 2 * m * q * k[1] + q * q * t[1];
      let tx = 2 * m * (k[0] - b[0]) + 2 * q * (t[0] - k[0]), ty = 2 * m * (k[1] - b[1]) + 2 * q * (t[1] - k[1]);
      const l = Math.max(1e-6, Math.hypot(tx, ty)), w = lerp(12.5, 1.6, Math.pow(q, 0.8));
      tx /= l; ty /= l;
      L.push([px + ty * w, py - tx * w]); R.push([px - ty * w, py + tx * w]);
    }
    xPath(c, L.concat(R.reverse())); c.closePath();
    const g = c.createLinearGradient(-16, -20, 10, -16);
    g.addColorStop(0, XMAS.hatDark); g.addColorStop(0.5, XMAS.hat); g.addColorStop(1, XMAS.hatLight);
    c.fillStyle = g; c.fill();
    c.lineJoin = 'round'; c.strokeStyle = XMAS.hatEdge; c.lineWidth = 0.8; c.stroke();
    // 흰 털 테두리
    c.save(); c.translate(-3, -10.5); c.rotate(-0.06);
    xRound(c, -16.5, -3, 31, 7.6, 3.8, XMAS.furShade);
    xRound(c, -16.5, -4.4, 31, 7.2, 3.6, XMAS.fur);
    for (const x of [-12.5, -7.5, -2.5, 2.5, 7.5, 11]) xDot(c, x, -4.2, 2.1, XMAS.fur);
    c.restore();
    // 방울
    xDot(c, t[0] + 0.7, t[1] + 0.9, 4.9, XMAS.furShade);
    xDot(c, t[0], t[1], 4.6, XMAS.fur);
    for (const [dx, dy] of [[-2.6, -2.2], [2.4, -2.6], [3.2, 1.4], [-3.0, 1.8], [0, 3.6], [0, -3.8]]) xDot(c, t[0] + dx * 0.9, t[1] + dy * 0.9, 1.7, XMAS.fur);
  }

  // 자루 자리와 기울기(프레임 픽셀): 등 가운데 등선 위에 얹고, 달리는 박자보다 조금 늦게 출렁인다.
  const xSackPose = (a, ph) => ({ x: a.seat.x, y: a.seat.y + 5 + 1.3 * Math.sin(ph * 2 - 0.9), angle: a.seatAngle + 0.05 * Math.sin(ph * 2 - 1.4) });
  const xSackMouth = (a, ph) => { const p = xSackPose(a, ph); return [p.x + 18 * Math.sin(p.angle), p.y - 18 * Math.cos(p.angle)]; };
  // 초록 끈 자루(프레임 픽셀). 던지는 순간(kick) 위로 불룩 튄다.
  function xSack(c, a, ph, kick) {
    const p = xSackPose(a, ph);
    c.save();
    c.translate(p.x, p.y); c.rotate(p.angle); c.scale(1 - 0.05 * kick, 1 + 0.14 * kick);
    xDot(c, 0, -16.5, 7, XMAS.sackDark, 1, 1.8);
    // 입구로 삐죽 나온 선물 둘
    for (const [gx, gy, size, rot, gift] of [[-3.5, -20.5, 8.5, -0.28, 0], [4.0, -19.5, 7.0, 0.3, 2]]) {
      c.save(); c.translate(gx, gy - kick * 3); c.rotate(rot); xGift(c, size, gift, false); c.restore();
    }
    c.beginPath();
    c.moveTo(-10, 0); c.bezierCurveTo(-15.5, -3, -15, -13, -7, -16.5); c.lineTo(7, -16.5);
    c.bezierCurveTo(15, -13, 15.5, -3, 10, 0); c.quadraticCurveTo(0, 2.6, -10, 0); c.closePath();
    const g = c.createLinearGradient(-12, -16, 10, 2);
    g.addColorStop(0, XMAS.sackLight); g.addColorStop(0.5, XMAS.sack); g.addColorStop(1, XMAS.sackDark);
    c.fillStyle = g; c.fill();
    c.lineJoin = 'round'; c.strokeStyle = XMAS.sackDark; c.lineWidth = 0.9; c.stroke();
    // 주름
    c.lineCap = 'round'; c.strokeStyle = 'rgba(0,0,0,.22)'; c.lineWidth = 0.8;
    c.beginPath(); c.moveTo(-4, -14); c.quadraticCurveTo(-6, -8, -3, -3); c.moveTo(4, -14); c.quadraticCurveTo(6, -9, 5, -4); c.stroke();
    // 금 끈과 매듭
    c.strokeStyle = XMAS.gold; c.lineWidth = 1.6;
    c.beginPath(); c.moveTo(-7.5, -14.5); c.quadraticCurveTo(0, -12.5, 7.5, -14.5); c.stroke();
    xBow(c, 2, -13.6, 2.2, XMAS.gold);
    c.restore();
  }

  // 몽글 뿔(머리 좌표). 뿔 좌표는 뿌리가 0, 위가 -y. 굵은 테두리 위에 속을 한 번 더 긋는다.
  function xPlush(c, rx, ry, scale, rot, color, edge, shine) {
    c.save(); c.translate(rx, ry); c.rotate(rot); c.scale(scale, scale);
    c.lineCap = 'round'; c.lineJoin = 'round';
    c.beginPath();
    c.moveTo(0, 0); c.quadraticCurveTo(-2.5, -6, -2, -11.5);
    c.moveTo(-1.6, -6.5); c.quadraticCurveTo(1.6, -7.6, 3, -10.6);
    c.moveTo(-2, -11.5); c.quadraticCurveTo(-4.5, -13, -5.5, -15.5);
    c.strokeStyle = edge; c.lineWidth = 7.2; c.stroke();
    c.strokeStyle = color; c.lineWidth = 5.6; c.stroke();
    if (shine) {
      c.beginPath(); c.moveTo(-1.1, -2); c.quadraticCurveTo(-2.6, -6, -2.5, -9.5);
      c.strokeStyle = XMAS.antlerShine; c.lineWidth = 1.4; c.stroke();
    }
    c.restore();
  }
  // 빨간 목줄과 금방울(머리 좌표). 방울은 달리는 박자에 달랑인다.
  function xCollar(c, ph) {
    c.lineCap = 'round';
    for (const [color, width] of [[XMAS.collarEdge, 4.4], [XMAS.collar, 3]]) {
      c.beginPath(); c.moveTo(-19.5, 1.5); c.quadraticCurveTo(-12, 12.5, -1.5, 15.2);
      c.strokeStyle = color; c.lineWidth = width; c.stroke();
    }
    c.save(); c.translate(-4, 16); c.rotate(0.35 * Math.sin(ph * 2 + 0.6));
    xDot(c, 0, 2.6, 2.6, XMAS.bellEdge);
    xDot(c, -0.25, 2.35, 2.15, XMAS.bell);
    xDot(c, -0.8, 1.6, 0.8, XMAS.bellShine, 0.9);
    xLine(c, [[-1.5, 3.7], [1.5, 3.7]], XMAS.bellEdge, 0.6);
    c.restore();
  }
  // 빨간 코(머리 좌표). 밝을수록 속이 환해진다.
  function xNose(c, bright) {
    xDot(c, 1.8, 7.2, 3.4, XMAS.noseEdge);
    xDot(c, 1.45, 6.85, 2.85, mix(XMAS.noseDim, XMAS.noseLit, bright));
    xDot(c, 1.0, 6.4, 1.35, mix(XMAS.noseShineDim, XMAS.noseShineLit, bright), 0.85);
    xDot(c, 0.7, 5.9, 0.9, '#FFFFFF', 0.6 + 0.3 * bright);
  }
  // 코 둘레 붉은 빛(화면 좌표). 넓은 빛은 몸 뒤에 깔아 몸 둘레로만 번지게 하고, 몸 앞에는 코에 붙은 작은 빛만.
  function xGlow(ctx, nx, ny, h, bright, behind) {
    const r = h * (behind ? 0.14 + 0.2 * bright : 0.05 + 0.05 * bright);
    for (const [q, a] of behind ? [[1, 0.06], [0.7, 0.08], [0.45, 0.12]] : [[1, 0.1], [0.65, 0.14]]) {
      ctx.fillStyle = `rgba(${XMAS.glow},${a * bright})`;
      ctx.beginPath(); ctx.arc(nx, ny, r * q, 0, TAU); ctx.fill();
    }
  }
  // 앞길을 비추는 붉은 빛(55%부터 80%까지 점점 진하게, 화면 좌표). 넓고 옅은 원뿔부터 좁은 원뿔까지 겹치고 바닥에 닿은 곳을 밝힌다.
  function xBeam(ctx, nx, ny, bright, level, dir, h, ground) {
    const strength = beamStrength(level, bright);
    if (strength < 0.01) return;
    const far = nx + dir * h * 2.2;
    ctx.save();
    ctx.beginPath(); ctx.rect(Math.min(nx, far) - h, ground - h * 4, Math.abs(far - nx) + h * 2, h * 4); ctx.clip();
    // 원뿔 끝보다 조금 앞에서 다 옅어지게 해서 끝에 경계선이 비치지 않게 한다
    const g = ctx.createLinearGradient(nx, 0, lerp(nx, far, 0.85), 0);
    g.addColorStop(0, `rgba(${XMAS.beam},${0.13 * strength})`); g.addColorStop(1, `rgba(${XMAS.beam},0)`);
    ctx.fillStyle = g;
    for (const w of [1, 0.7, 0.45]) {
      ctx.beginPath();
      ctx.moveTo(nx, ny - h * 0.02); ctx.lineTo(far, ny - h * 0.3 * w); ctx.lineTo(far, ny + h * 1.1 * w); ctx.lineTo(nx, ny + h * 0.03);
      ctx.closePath(); ctx.fill();
    }
    if (ny + h * 0.9 >= ground) {
      const sx = nx + dir * h * 1.2, sr = h * 0.8;
      ctx.fillStyle = `rgba(${XMAS.beam},${0.07 * strength})`;
      for (const q of [1, 0.7, 0.45, 0.25]) { ctx.beginPath(); ctx.ellipse(sx, ground, sr * q, sr * 0.12 * q, 0, 0, TAU); ctx.fill(); }
    }
    ctx.restore();
  }

  // 고양이 한 마리와 몸에 붙은 것. x, y: 몸 왼쪽 위(CSS 픽셀), f: 프레임, ph: 달리는 박자(라디안), look: { level, kick, bright }.
  //  · 산타냥: 몸·산타복 → 자루 → 모자.
  //  · 루돌프냥: 앞길 빛·코 둘레 넓은 빛 → 먼 뿔 → 몸 → 목줄·방울 → 가까운 뿔 → 코 → 코에 붙은 작은 빛.
  function drawXmasCat(ctx, masks, kind, f, x, y, catW, catH, devH, dir, ph, look) {
    const a = xmasAnchors(masks)[f], k = catH / masks[f].h, h = XMAS_H * k;
    const frame = () => { ctx.save(); ctx.translate(dir > 0 ? x : x + catW, y); ctx.scale(dir * k, k); ctx.translate(1, 1); };
    const head = () => { ctx.translate(a.eye.x, a.eye.y); ctx.rotate(a.tilt); };
    if (kind === 'santa') {
      drawFlipped(ctx, catFrame(masks, f, XMAS.santaBody, devH), x, y, catW, catH, dir);
      drawFlipped(ctx, xmasSuit(masks, f, devH), x, y, catW, catH, dir);
      frame(); xSack(ctx, a, ph, look.kick); head(); xHat(ctx, hatPhi(look.level, ph)); ctx.restore();
      return;
    }
    const [nx, ny] = xScreen(a, xHead(a, 1.8, 7.2), x, y, catW, k, dir);
    xBeam(ctx, nx, ny, look.bright, look.level, dir, h, y + 74 * k);
    xGlow(ctx, nx, ny, h, look.bright, true);
    frame(); head();
    xPlush(ctx, -8.5, -11.5, 0.85, -0.22 + 0.03 * Math.sin(ph * 2 + 0.5), XMAS.antlerFar, XMAS.antlerFarEdge, false);
    ctx.restore();
    drawFlipped(ctx, catFrame(masks, f, XMAS.rudolphBody, devH), x, y, catW, catH, dir);
    frame(); head();
    xCollar(ctx, ph);
    xPlush(ctx, 1.5, -12.5, 1, 0.06 + 0.04 * Math.sin(ph * 2), XMAS.antlerNear, XMAS.antlerNearEdge, true);
    xNose(ctx, look.bright);
    ctx.restore();
    xGlow(ctx, nx, ny, h, look.bright, false);
  }
  // 프레임 픽셀 → 화면(CSS 픽셀)
  const xScreen = (a, [px, py], x, y, catW, k, dir) => [dir > 0 ? x + (px + 1) * k : x + catW - (px + 1) * k, y + (py + 1) * k];

  /* 선물·색종이·음표 (앱 ChristmasSkin.Throw·Burst·Step·DrawBits). 좌표는 x: 화면, y: 바닥에서 아래로 +(바닥 위는 음수) */
  function makeXmas(kind, demo) {
    return { kind, demo, bits: [], clock: 0, giftDue: demo ? 0.6 : 1.5, secondDue: 0, noteDue: 0.4, kick: 0, level: XMAS.demoLevels[0] };
  }
  const xAdd = (st, b) => { if (st.bits.length < XMAS.maxBits) st.bits.push(Object.assign({ age: 0, life: 0, rot: 0, vr: 0, alpha: 1 }, b)); };
  // 선물은 달리던 속도를 그대로 갖고 뒤로 던져진다
  function xThrow(st, mouth, dir, catV, h) {
    st.kick = 1;
    xAdd(st, {
      kind: 'gift', x: mouth[0], y: mouth[1], vx: catV - dir * xRand(0.45, 0.85) * h, vy: -xRand(1.6, 2.1) * h, vr: -dir * xRand(2, 4),
      s: h * xRand(0.28, 0.32), gift: Math.floor(Math.random() * XMAS.gifts.length), bounces: 0,
    });
  }
  // 바닥에 떨어진 선물이 열린다: 뚜껑이 튀고, 색종이가 터지고, 반짝이가 오르고, 빛이 퍼진다.
  function xBurst(st, g, h) {
    xAdd(st, { kind: 'lid', x: g.x, y: g.y - g.s * 0.55, vx: xRand(-0.3, 0.3) * h, vy: -xRand(1.3, 1.7) * h, vr: xRand(-9, 9), s: g.s, gift: g.gift, life: 0.9 });
    for (let i = 0; i < XMAS.burst; i++) {
      xAdd(st, {
        kind: 'confetti', x: g.x + xRand(-0.3, 0.3) * g.s, y: g.y - g.s * 0.5, vx: xRand(-0.9, 0.9) * h, vy: -xRand(1.1, 2.1) * h,
        rot: xRand(0, TAU), vr: xRand(-14, 14), w: h * xRand(0.028, 0.042), color: XMAS.confetti[i % XMAS.confetti.length], life: xRand(0.9, 1.4),
      });
    }
    for (let i = 0; i < 5; i++) {
      xAdd(st, {
        kind: 'star', front: true, x: g.x + xRand(-0.5, 0.5) * g.s, y: g.y - g.s * xRand(0.5, 1.2), vx: xRand(-0.2, 0.2) * h, vy: -xRand(0.3, 0.7) * h,
        r: h * xRand(0.035, 0.06), color: i % 2 ? '#FFF3B0' : '#FFFFFF', life: xRand(0.6, 0.9),
      });
    }
    xAdd(st, { kind: 'poof', x: g.x, y: g.y - g.s * 0.4, r: g.s * 1.4, life: 0.35 });
  }
  // 한 프레임 진행. mouth·bell: 자루 입구·방울 자리(x 화면, y 바닥 기준), catV: 달리는 속도(px/s, 방향 포함), h: 키(px).
  function stepXmas(st, dt, level, h, dir, catV, mouth, bell) {
    st.clock += dt;
    st.kick = Math.max(0, st.kick - dt * 4);
    if (st.kind === 'santa') {
      if (st.secondDue > 0) { st.secondDue -= dt; if (st.secondDue <= 0) xThrow(st, mouth, dir, catV, h); }
      st.giftDue -= dt;
      if (st.giftDue <= 0) {
        xThrow(st, mouth, dir, catV, h);
        st.giftDue = (st.demo ? XMAS.demoEvery : giftEvery(level)) * xRand(0.85, 1.15);
        // 아주 바쁠 때는 가끔 하나 더 던진다
        if (!st.demo && level > 0.8 && Math.random() < 0.45) st.secondDue = 0.22;
      }
    } else if (level < XMAS.noteFrom) st.noteDue = Math.min(st.noteDue, 0.6);
    else {
      st.noteDue -= dt;
      if (st.noteDue <= 0) {
        st.noteDue = noteEvery(level) * xRand(0.8, 1.2);
        xAdd(st, { kind: 'note', front: true, x: bell[0], y: bell[1], vx: -dir * 0.12 * h, vy: -0.5 * h, s: h * xRand(0.07, 0.09), wob: xRand(0, TAU), life: 1.3 });
      }
    }
    const bits = st.bits;
    // 뒤에서부터 돌아서, 선물이 열리며 새로 붙인 입자는 이번 프레임에 건너뛴다
    for (let i = bits.length - 1; i >= 0; i--) {
      const p = bits[i];
      p.age += dt;
      if (p.kind === 'gift' && !p.landed) {
        p.vy += 7 * h * dt; p.x += p.vx * dt; p.y += p.vy * dt; p.rot += p.vr * dt;
        if (p.y >= -p.s / 2) {
          p.y = -p.s / 2;
          // 한 번 통 튀고 선다
          if (p.bounces < 1) { p.vy *= -0.3; p.vr *= 0.4; p.vx *= 0.4; p.bounces++; }
          else { p.landed = true; p.vy = 0; p.landedAt = p.age; }
        }
      } else if (p.kind === 'gift') {
        p.vx = lerp(p.vx, 0, Math.min(1, dt * 14)); p.x += p.vx * dt;
        // 리본이 위로 오게 똑바로 선다
        p.rot = lerp(p.rot, Math.round(p.rot / TAU) * TAU, Math.min(1, dt * 14));
        if (!p.opened && p.age - p.landedAt > 0.3) { p.opened = true; p.openedAt = p.age; xBurst(st, p, h); }
        if (p.opened) {
          const k = p.age - p.openedAt;
          p.alpha = 1 - xSeg(k, 1.0, 1.4);
          if (k > 1.4) { bits.splice(i, 1); continue; }
        }
      } else if (p.kind === 'lid') {
        p.vy += 6 * h * dt; p.vx = lerp(p.vx, 0, Math.min(1, dt * 1.5)); p.x += p.vx * dt; p.y += p.vy * dt; p.rot += p.vr * dt;
      } else if (p.kind === 'confetti') {
        // 팔랑이며 천천히 떨어진다
        p.vy = Math.min(p.vy + 3 * h * dt, 0.5 * h); p.vx = lerp(p.vx, 0, Math.min(1, dt * 2.2));
        p.x += p.vx * dt; p.y += p.vy * dt; p.rot += p.vr * dt;
      } else if (p.kind !== 'poof') {
        p.vx = lerp(p.vx, 0, Math.min(1, dt * 1.2)); p.x += p.vx * dt; p.y += p.vy * dt;
      }
      if (p.life > 0 && p.age > p.life) bits.splice(i, 1);
    }
  }
  // 입자를 그린다. front면 몸 앞에 오는 것(반짝이·음표), 아니면 몸 뒤에 깔리는 것(선물·뚜껑·색종이·빛). floor: 바닥 y.
  function drawXmasBits(ctx, bits, front, floor, h) {
    for (const p of bits) {
      if (!!p.front !== front) continue;
      const ax = p.x, ay = floor + p.y;
      ctx.save();
      if (p.kind === 'gift' && p.alpha > 0.01) {
        ctx.globalAlpha *= p.alpha; ctx.translate(ax, ay); ctx.rotate(p.rot);
        xGift(ctx, p.s, p.gift, p.opened);
      } else if (p.kind === 'lid') {
        const al = 1 - xSeg(p.age, p.life * 0.6, p.life), s = p.s, [box, ribbon] = XMAS.gifts[p.gift];
        if (al > 0.01) {
          ctx.globalAlpha *= al; ctx.translate(ax, ay); ctx.rotate(p.rot);
          xRect(ctx, -s * 0.56, -s * 0.14, s * 1.12, s * 0.28, box);
          xRect(ctx, -s * 0.09, -s * 0.14, s * 0.18, s * 0.28, ribbon);
          xBow(ctx, 0, -s * 0.14, s * 0.2, ribbon);
        }
      } else if (p.kind === 'confetti') {
        const al = 1 - xSeg(p.age, p.life * 0.7, p.life), w = p.w, flip = 0.3 + 0.7 * Math.abs(Math.sin(p.age * 10 + p.vr));
        ctx.globalAlpha *= al; ctx.translate(ax, ay); ctx.rotate(p.rot); ctx.scale(1, flip);
        xRect(ctx, -w / 2, -w * 0.35, w, w * 0.7, p.color);
      } else if (p.kind === 'star') {
        const k = Math.sin(Math.PI * clamp(p.age / p.life, 0, 1)), r = p.r * (0.6 + 0.4 * k);
        ctx.globalAlpha *= k; ctx.fillStyle = p.color;
        ctx.beginPath(); ctx.moveTo(ax, ay - r);
        ctx.quadraticCurveTo(ax, ay, ax + r, ay); ctx.quadraticCurveTo(ax, ay, ax, ay + r);
        ctx.quadraticCurveTo(ax, ay, ax - r, ay); ctx.quadraticCurveTo(ax, ay, ax, ay - r); ctx.fill();
      } else if (p.kind === 'poof') {
        // 가운데가 진하고 바깥으로 옅어지는 빛. 동심원을 겹쳐 흉내 낸다.
        const k = p.age / p.life, r = p.r * (0.5 + 0.7 * k);
        ctx.fillStyle = `rgba(${XMAS.poof},${0.5 * (1 - k) / 5})`;
        for (const q of [1, 0.8, 0.6, 0.4, 0.2]) { ctx.beginPath(); ctx.arc(ax, ay, r * q, 0, TAU); ctx.fill(); }
      } else if (p.kind === 'note') {
        const al = xSeg(p.age, 0, 0.15) * (1 - xSeg(p.age, p.life * 0.6, p.life));
        if (al > 0.01) {
          ctx.translate(ax + Math.sin(p.age * 5 + p.wob) * h * 0.03, ay); ctx.scale(p.s / 10, p.s / 10);
          ctx.fillStyle = `rgba(${XMAS.note},${al})`;
          ctx.beginPath(); ctx.ellipse(0, 0, 3.2, 2.4, -0.4, 0, TAU); ctx.fill();
          ctx.fillRect(2.1, -10, 1.3, 10);
          ctx.beginPath(); ctx.moveTo(3.4, -10); ctx.quadraticCurveTo(7, -8, 6, -4); ctx.quadraticCurveTo(5.6, -7, 3.4, -7.4); ctx.closePath(); ctx.fill();
        }
      }
      ctx.restore();
    }
  }

  // 무대 한 프레임: 진행하고(dt) 입자 뒤 → 고양이 → 입자 앞 순서로 그린다. v: 달리는 속도(px/s), runner: { x, dir, frame }.
  function runXmas(ctx, masks, st, dt, level, runner, v, y, catW, catH, devH) {
    const f = Math.floor(runner.frame), dir = runner.dir, a = xmasAnchors(masks)[f], k = catH / masks[f].h, h = XMAS_H * k;
    const floor = y + 74 * k, ph = runner.frame / 5 * TAU;
    const at = p => { const s = xScreen(a, p, runner.x, y, catW, k, dir); return [s[0], s[1] - floor]; };
    stepXmas(st, dt, level, h, dir, dir * v, st.kind === 'santa' ? at(xSackMouth(a, ph)) : null, st.kind === 'santa' ? null : at(xHead(a, -4, 19.5)));
    drawXmasBits(ctx, st.bits, false, floor, h);
    drawXmasCat(ctx, masks, st.kind, f, runner.x, y, catW, catH, devH, dir, ph, { level, kick: st.kick, bright: noseBright(level, st.clock) });
    drawXmasBits(ctx, st.bits, true, floor, h);
  }

  function skinScene(canvas, masks) {
    const kind = canvas.dataset.skin;
    const runner = new Runner(30, 1);
    const trail = []; // 플래시 잔상용 지나온 자리
    let t = 0, lastT = 0, visible = false;
    let ghostCache = null, ghostH = 0;
    let glitch = { until: 0, next: 0.8, shape: null };
    const yarn = kind === 'yarn' ? makeYarn() : null, yarnCat = {}, yarnBody = '#ECE7DF', yarnTint = yarnColor([yarnBody]);
    const daku = kind === 'daku' ? makeDaku() : null;
    let dakuF = null, dakuH = 0;
    const neon = kind === 'neon' ? makeNeon() : null;
    let neonF = null, neonH = 0;
    const xmas = kind === 'santa' || kind === 'rudolph' ? makeXmas(kind, true) : null;

    function glitchShape(w, h) {
      const bands = [];
      for (let i = 0; i < 3; i++) bands.push({ top: Math.random() * 0.85, height: 0.06 + Math.random() * 0.12, shift: (Math.random() * 2 - 1) * 0.18 * w });
      const noise = [];
      for (let i = 0; i < 4; i++) noise.push({ x: Math.random() * 1.2 - 0.1, y: Math.random(), w: 0.08 + Math.random() * 0.22, h: 0.03 + Math.random() * 0.06, c: [GL_A, GL_B, '#FFFFFF'][i % 3] });
      return { split: 2.2 * (0.6 + Math.random() * 0.8), side: Math.random() < 0.5 ? 1 : -1, bands, noise };
    }

    function frame(now) {
      const dt = lastT ? Math.min(0.05, (now - lastT) / 1000) : 0;
      lastT = now;
      t += dt;
      const { ctx, w, h, dpr } = fitCanvas(canvas);
      const barH = 26, base = h - barH;
      const catH = 40, devH = Math.round(catH * dpr);
      const catW = catH * masks[0].w / masks[0].h;
      if (xmas) drawWinterMini(ctx, w, h, barH, t);
      else drawMiniScene(ctx, w, h, barH);

      if (kind === 'ghost') {
        if (!ghostCache || ghostH !== devH) { ghostCache = ghostFrames(masks, devH); ghostH = devH; }
        if (!reduceMotion) runner.step(dt, speedFor(0.25), 8, w - catW - 8);
        const g = ghostCache[Math.floor(runner.frame)];
        const lift = catH * (0.25 + 0.10 * Math.sin(t * 2 * Math.PI / 1.7));
        const pad = g.pad / dpr;
        drawFlipped(ctx, g.c, runner.x - pad, base - catH + 2 - lift - pad, g.c.width / dpr, g.c.height / dpr, runner.dir);
      }

      if (kind === 'neon') {
        // 속도가 천천히 오르내려서 한가할 땐 은은하다가 바쁠 땐 환해지는 걸 보여 준다
        const p = 0.05 + 0.75 * (0.5 + 0.5 * Math.sin(t * 0.5 - 1.6));
        const v = speedFor(p) * 1.15, y = base - catH + 2;
        if (!reduceMotion) runner.step(dt, v, 8, w - catW - 8);
        if (!neonF || neonH !== devH) { neonF = neonFrames(masks, devH); neonH = devH; }
        neon.step(dt, p * 100);
        drawNeon(ctx, neonF[Math.floor(runner.frame)], runner.x, y, dpr, runner.dir, p * 100, neon.lit);
      }

      if (kind === 'flash') {
        // 속도가 천천히 오르내려서 꼬리 길이와 달아오름이 바뀌는 걸 보여 준다
        const p = 0.3 + 0.65 * (0.5 + 0.5 * Math.sin(t * 0.7 - 1.2));
        const v = speedFor(p) * 1.15;
        if (!reduceMotion) runner.step(dt, v, 8, w - catW - 8);
        trail.unshift({ x: runner.x, f: Math.floor(runner.frame), dir: runner.dir });
        if (trail.length > 120) trail.length = 120;
        // 지나온 길을 따라 d만큼 뒤에 있던 자리 (앱의 RunnerInstance.Behind)
        const behind = d => {
          let acc = 0;
          for (let i = 1; i < trail.length; i++) {
            acc += Math.abs(trail[i].x - trail[i - 1].x);
            if (acc >= d) return trail[i];
          }
          return null;
        };
        const u = p * 100, y = base - catH + 2;
        // 불꽃 잔상과 대비가 나도록 하얀 고양이로 보여 준다
        const body = flashBody('#ECE7DF', u);
        // 앱과 같은 순서: 불꽃 줄기 → 잔상(꼬리 끝부터 몸 쪽으로) → 몸
        drawWisps(ctx, runner.x, y, catW, catH, runner.dir, u, t, 0.7, body, dpr);
        const tail = catW * FLASH.trailLength * flashStrength(u) * speedShare(u);
        for (let i = FLASH.afterimages; i >= 1; i--) {
          const q = i / FLASH.afterimages;
          const s = behind(tail * q);
          if (!s) continue;
          ctx.globalAlpha = FLASH.firstOpacity * flashStrength(u) * Math.pow(1 - (i - 1) / FLASH.afterimages, 1.3);
          drawFlipped(ctx, silFrame(masks, s.f, trailColor(q, body), devH), s.x, y, catW, catH, s.dir);
        }
        ctx.globalAlpha = 1;
        drawFlipped(ctx, catFrame(masks, Math.floor(runner.frame), body, devH), runner.x, y, catW, catH, runner.dir);
      }

      if (kind === 'yarn') {
        // 속도가 천천히 오르내려서 코앞에 살포시 굴리다가 세게 차서 통통 튀는 걸 보여 준다(하얀 고양이라 털실은 빨강)
        const p = 0.15 + 0.8 * (0.5 + 0.5 * Math.sin(t * 0.5 - 1.6));
        const v = speedFor(p) * 1.15, y = base - catH + 2;
        if (!reduceMotion) runner.step(dt, v, 8, w - catW - 8);
        Object.assign(yarnCat, { x: runner.x, dir: runner.dir, w: catW, h: catH, v, p: Math.pow(p, 0.7) });
        yarn.step(reduceMotion ? 0 : dt, [yarnCat], 0, w);
        drawYarnBack(ctx, yarn, yarnTint, y + catH, dpr);
        drawFlipped(ctx, catFrame(masks, Math.floor(runner.frame), yarnBody, devH), runner.x, y, catW, catH, runner.dir);
        drawYarnFront(ctx, yarn, yarnTint, y + catH, dpr);
      }

      if (kind === 'daku') {
        // 속도가 천천히 오르내려서 한가할 땐 가끔, 바쁠 땐 자주 붙이는 걸 보여 준다
        const p = 0.2 + 0.7 * (0.5 + 0.5 * Math.sin(t * 0.45 - 1.2));
        const v = speedFor(p) * 1.15, y = base - catH + 2;
        if (!reduceMotion) runner.step(dt, v, 8, w - catW - 8);
        if (!dakuF || dakuH !== devH) { dakuF = dakuFrames(masks, DAKU_BODY, devH); dakuH = devH; }
        daku.step(reduceMotion ? 0 : dt, { x: runner.x, dir: runner.dir, w: catW, h: catH, p: Math.pow(p, 0.7) }, 0, w);
        daku.draw(ctx, masks, y + catH, dpr);
        const f = dakuF[Math.floor(runner.frame)], pad = f.pad / dpr;
        drawFlipped(ctx, f.c, runner.x - pad, y - pad, f.c.width / dpr, f.c.height / dpr, runner.dir);
      }

      if (xmas) {
        // 앱 시연(냥뽑기 무대·설정 미리보기)과 같다: 산타냥은 2.4초마다 선물을 던지고,
        // 루돌프냥은 코 은은하게(30%) → 앞길 비추기(65%) → 반짝반짝 깜빡(90%)을 4초씩 차례로 보여 준다. 빛날수록 빨리 달린다.
        if (kind === 'rudolph') {
          const want = XMAS.demoLevels[Math.floor(xmas.clock / XMAS.demoStep) % XMAS.demoLevels.length];
          xmas.level += (want - xmas.level) * Math.min(1, dt * 2.5);
        } else xmas.level = 0.45;
        const v = speedFor(xmas.level) * 1.15, y = base - catH + 2;
        if (!reduceMotion) runner.step(dt, v, 8, w - catW - 8);
        runXmas(ctx, masks, xmas, reduceMotion ? 0 : dt, xmas.level, runner, v, y, catW, catH, devH);
      }

      if (kind === 'glitch') {
        const p = 0.45;
        if (!reduceMotion) runner.step(dt, speedFor(p), 8, w - catW - 8);
        // 1초에 1.6번쯤 터진다 (앱은 CPU 사용률에 따라 0.4~3번)
        if (t >= glitch.next && t > glitch.until) {
          glitch.until = t + 0.22 * (0.6 + Math.random() * 0.8);
          glitch.next = glitch.until + (-Math.log(1 - Math.random()) / 1.6);
          glitch.shape = glitchShape(catW, catH);
        }
        const bursting = t < glitch.until;
        if (bursting && Math.random() < 0.6) glitch.shape = glitchShape(catW, catH);
        const f = Math.floor(runner.frame), y = base - catH + 2;

        // 한 장에 합쳐 그린 뒤 가로 줄을 밀어낸다
        const pad = 20;
        const off = mk((catW + pad * 2) * dpr, (catH + pad * 2) * dpr), ox = off.getContext('2d');
        ox.setTransform(dpr, 0, 0, dpr, 0, 0);
        const sp = bursting ? glitch.shape.split * glitch.shape.side : 1;
        ox.globalAlpha = bursting ? 0.85 : 0.35;
        drawFlipped(ox, silFrame(masks, f, GL_A, devH), pad - sp, pad, catW, catH, runner.dir);
        drawFlipped(ox, silFrame(masks, f, GL_B, devH), pad + sp, pad, catW, catH, runner.dir);
        ox.globalAlpha = 1;
        drawFlipped(ox, catFrame(masks, f, '#AE8FC7', devH), pad, pad, catW, catH, runner.dir);

        if (bursting) {
          const out = mk(off.width, off.height), qx = out.getContext('2d');
          qx.drawImage(off, 0, 0);
          for (const b of glitch.shape.bands) {
            const sy = Math.round((pad + b.top * catH) * dpr), sh = Math.max(1, Math.round(b.height * catH * dpr));
            qx.clearRect(0, sy, out.width, sh);
            qx.drawImage(off, 0, sy, off.width, sh, Math.round(b.shift * dpr), sy, off.width, sh);
          }
          for (const n of glitch.shape.noise) {
            qx.fillStyle = n.c; qx.globalAlpha = 0.8;
            qx.fillRect((pad + n.x * catW) * dpr, (pad + n.y * catH) * dpr, n.w * catW * dpr, n.h * catH * dpr);
          }
          ctx.drawImage(out, runner.x - pad, y - pad, catW + pad * 2, catH + pad * 2);
        } else {
          ctx.drawImage(off, runner.x - pad, y - pad, catW + pad * 2, catH + pad * 2);
        }
      }

      if (visible && !document.hidden) requestAnimationFrame(frame);
      else lastT = 0;
    }

    const start = () => { lastT = 0; requestAnimationFrame(frame); };
    onVisible(canvas, v => { const was = visible; visible = v; if (v && !was) start(); });
    document.addEventListener('visibilitychange', () => { if (!document.hidden && visible) start(); });
  }

  // ── 스페셜 스킨 끝 ──

  /* ───────── 다운로드 클릭 통계 ───────── */
  // 다운로드 링크를 누르면 GA에 app_download 이벤트를 보낸다. GA가 꺼진 곳(유럽·로컬)에서는 아무것도 안 한다.
  // platform: windows / mac_arm64 / mac_x64, link_location: 누른 위치(hero, install, cta …)
  function platformOf(href) {
    if (/\.exe$/i.test(href)) return 'windows';
    if (/arm64\.dmg$/i.test(href)) return 'mac_arm64';
    if (/x64\.dmg$/i.test(href)) return 'mac_x64';
    return 'other';
  }
  document.addEventListener('click', e => {
    const a = e.target.closest('a[href*="/releases/latest/download/"]');
    if (!a || typeof window.gtag !== 'function') return;
    const sec = a.closest('section');
    window.gtag('event', 'app_download', {
      platform: platformOf(a.getAttribute('href')),
      link_location: sec ? (sec.id || sec.classList[0] || 'page') : 'page',
    });
  });

  /* ───────── 다운로드 직후 카드 ───────── */
  // 다운로드 링크를 누르면 아래에서 카드를 올린다.
  // - 맥(.dmg)이면 처음 열 때 막히는 경고를 넘기는 길을 매번 보여 준다(서명이 없어 Gatekeeper가 막는다).
  // - 응원 부탁은 한 번만: 닫거나 별 주기를 누르면 이 브라우저에선 다시 안 띄운다.
  // 별 버튼을 누르면 GA에 github_star_click 이벤트를 보낸다(link_location: toast).
  const THANKS_KEY = 'woodada-star-asked';
  const thanks = $('.thanks');
  const guide = $('.guide');
  const thanksSeen = () => { try { return localStorage.getItem(THANKS_KEY) === '1'; } catch (e) { return false; } };
  function closeThanks() {
    thanks.hidden = true;
    try { localStorage.setItem(THANKS_KEY, '1'); } catch (e) { /* 저장 못 하면 다음에 또 뜰 뿐이다 */ }
  }
  document.addEventListener('click', e => {
    const a = e.target.closest('a[href*="/releases/latest/download/"]');
    if (!a) return;
    const mac = /\.dmg$/i.test(a.getAttribute('href'));
    setTimeout(() => {
      if (mac && guide) guide.hidden = false;
      if (thanks && !thanksSeen()) thanks.hidden = false;
    }, 600);
  });
  if (guide) $('.toast-close', guide).addEventListener('click', () => { guide.hidden = true; });
  if (thanks) {
    $('.toast-close', thanks).addEventListener('click', closeThanks);
    $('.thanks-star', thanks).addEventListener('click', closeThanks);
  }
  document.addEventListener('click', e => {
    const a = e.target.closest('[data-star]');
    if (!a || typeof window.gtag !== 'function') return;
    window.gtag('event', 'github_star_click', { link_location: a.dataset.star });
  });

  /* ───────── 시작 ───────── */
  applyLang(lang);
  loadMasks().then(masks => {
    heroScene(masks);
    $$('.skin-canvas').forEach(c => skinScene(c, masks));
  }).catch(err => console.error('고양이 그림을 불러오지 못했어요', err));
})();
