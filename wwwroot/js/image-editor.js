// Ordella image editor: crop, zoom, rotate, flip and adjust a photo in the browser before it is uploaded.
// It opens on its own after a file is chosen in any `.upload` field (logo, banner, product photo), and again
// from the "Edit image" button. The edited picture replaces the file in the real <input type="file">, so the
// server still receives an ordinary IFormFile and checks it as before. No libraries are needed.
(function () {
  'use strict';

  const ASPECTS = [
    { id: 'banner', label: 'Banner 8:3', value: 8 / 3 },
    { id: 'wide', label: '16:9', value: 16 / 9 },
    { id: 'square', label: 'Square', value: 1 },
    { id: 'portrait', label: '4:5', value: 4 / 5 },
    { id: 'landscape', label: '4:3', value: 4 / 3 },
    { id: 'original', label: 'Original', value: 0 }
  ];
  const FILTERS = [
    { id: 'none', label: 'Original', b: 100, c: 100, s: 100, w: 0 },
    { id: 'vivid', label: 'Vivid', b: 103, c: 112, s: 135, w: 0 },
    { id: 'warm', label: 'Warm', b: 104, c: 104, s: 110, w: 30 },
    { id: 'soft', label: 'Soft', b: 108, c: 88, s: 92, w: 8 },
    { id: 'fade', label: 'Fade', b: 110, c: 80, s: 75, w: 0 },
    { id: 'cool', label: 'Cool', b: 102, c: 104, s: 100, w: -28 },
    { id: 'mono', label: 'Mono', b: 102, c: 110, s: 0, w: 0 }
  ];
  const OUTPUT_MAX = { banner: 2400, default: 1600 };

  let dlg, els, st = null;   // st = state of the image being edited

  function build() {
    dlg = document.createElement('dialog');
    dlg.className = 'img-editor';
    dlg.setAttribute('aria-labelledby', 'imgEditorTitle');
    dlg.innerHTML = `
      <div class="ie-shell">
        <header class="ie-head">
          <div><span class="eyebrow">Edit photo</span><h2 id="imgEditorTitle">Crop &amp; adjust</h2></div>
          <button type="button" class="ie-x" data-ie="cancel" aria-label="Close editor">×</button>
        </header>
        <div class="ie-main">
          <div class="ie-stage" data-ie="stage" tabindex="0" aria-label="Crop area. Drag or use the arrow keys to move the photo; use + and - to zoom.">
            <img data-ie="img" alt="" draggable="false" />
            <div class="ie-shade" data-shade></div><div class="ie-shade" data-shade></div><div class="ie-shade" data-shade></div><div class="ie-shade" data-shade></div>
            <div class="ie-frame" data-ie="frame"><i></i><i></i><i></i><i></i></div>
          </div>
          <aside class="ie-panel">
            <div class="ie-tabs" role="tablist">
              <button type="button" role="tab" class="active" data-tab="crop" aria-selected="true">Crop</button>
              <button type="button" role="tab" data-tab="filters" aria-selected="false">Filters</button>
              <button type="button" role="tab" data-tab="adjust" aria-selected="false">Adjust</button>
            </div>
            <div class="ie-pane" data-pane="crop">
              <div class="ie-label">Shape</div>
              <div class="ie-chips" data-ie="aspects"></div>
              <label class="ie-label" for="ieZoom">Zoom</label>
              <input type="range" id="ieZoom" min="1" max="4" step="0.01" value="1" data-ie="zoom" />
              <label class="ie-label" for="ieStraighten">Straighten <output data-ie="straightenOut">0°</output></label>
              <input type="range" id="ieStraighten" min="-15" max="15" step="0.5" value="0" data-ie="straighten" />
              <div class="ie-label">Rotate &amp; flip</div>
              <div class="ie-tools">
                <button type="button" data-ie="rotL" title="Rotate left" aria-label="Rotate left">⟲</button>
                <button type="button" data-ie="rotR" title="Rotate right" aria-label="Rotate right">⟳</button>
                <button type="button" data-ie="flipH" title="Flip horizontally" aria-label="Flip horizontally">⇋</button>
                <button type="button" data-ie="flipV" title="Flip vertically" aria-label="Flip vertically">⇵</button>
              </div>
              <p class="ie-tip">Drag the photo to choose what stays inside the frame.</p>
            </div>
            <div class="ie-pane" data-pane="filters" hidden>
              <div class="ie-filters" data-ie="filters"></div>
            </div>
            <div class="ie-pane" data-pane="adjust" hidden>
              ${slider('b', 'Brightness', 50, 150)}
              ${slider('c', 'Contrast', 50, 150)}
              ${slider('s', 'Saturation', 0, 200)}
              ${slider('w', 'Warmth', -50, 50)}
            </div>
          </aside>
        </div>
        <footer class="ie-foot">
          <button type="button" class="btn btn-ghost btn-sm" data-ie="reset">Reset</button>
          <span class="ie-size" data-ie="size" aria-live="polite"></span>
          <span class="flex-grow-1"></span>
          <button type="button" class="btn btn-ghost" data-ie="original">Use as is</button>
          <button type="button" class="btn btn-ink" data-ie="apply">Apply</button>
        </footer>
      </div>`;
    document.body.appendChild(dlg);
    els = {};
    dlg.querySelectorAll('[data-ie]').forEach(e => { els[e.dataset.ie] = e; });
    els.adj = {};
    dlg.querySelectorAll('[data-adj]').forEach(e => { els.adj[e.dataset.adj] = e; });

    els.aspects.innerHTML = ASPECTS.map(a => `<button type="button" data-aspect="${a.id}">${a.label}</button>`).join('');
    els.filters.innerHTML = FILTERS.map(f => `<button type="button" data-filter="${f.id}"><span class="ie-thumb"><img alt="" /></span>${f.label}</button>`).join('');

    // Tabs
    dlg.querySelectorAll('[data-tab]').forEach(t => t.addEventListener('click', () => {
      dlg.querySelectorAll('[data-tab]').forEach(x => { x.classList.toggle('active', x === t); x.setAttribute('aria-selected', String(x === t)); });
      dlg.querySelectorAll('[data-pane]').forEach(p => { p.hidden = p.dataset.pane !== t.dataset.tab; });
    }));

    els.aspects.addEventListener('click', e => {
      const b = e.target.closest('[data-aspect]'); if (!b) return;
      st.aspect = b.dataset.aspect; layout(); st.tx = st.ty = 0; clamp(); render();
    });
    els.filters.addEventListener('click', e => {
      const b = e.target.closest('[data-filter]'); if (!b) return;
      const f = FILTERS.find(x => x.id === b.dataset.filter);
      Object.assign(st.adj, { b: f.b, c: f.c, s: f.s, w: f.w }); st.filter = f.id; render();
    });
    Object.values(els.adj).forEach(r => r.addEventListener('input', () => {
      st.adj[r.dataset.adj] = +r.value; st.filter = null; render();
    }));
    els.zoom.addEventListener('input', () => zoomTo(+els.zoom.value));
    els.straighten.addEventListener('input', () => { st.straighten = +els.straighten.value; layout(); clamp(); render(); });
    els.rotL.addEventListener('click', () => { st.rot = (st.rot + 270) % 360; layout(); st.tx = st.ty = 0; clamp(); render(); });
    els.rotR.addEventListener('click', () => { st.rot = (st.rot + 90) % 360; layout(); st.tx = st.ty = 0; clamp(); render(); });
    els.flipH.addEventListener('click', () => { st.flipX *= -1; render(); });
    els.flipV.addEventListener('click', () => { st.flipY *= -1; render(); });
    els.reset.addEventListener('click', () => { resetState(); layout(); render(); });
    els.cancel.addEventListener('click', () => finish('cancel'));
    els.original.addEventListener('click', () => finish('original'));
    els.apply.addEventListener('click', () => finish('apply'));
    dlg.addEventListener('cancel', e => { e.preventDefault(); finish('cancel'); });

    // Drag to pan
    let drag = null;
    els.stage.addEventListener('pointerdown', e => {
      drag = { x: e.clientX, y: e.clientY, tx: st.tx, ty: st.ty };
      els.stage.setPointerCapture(e.pointerId); els.stage.classList.add('is-dragging');
    });
    els.stage.addEventListener('pointermove', e => {
      if (!drag) return;
      st.tx = drag.tx + e.clientX - drag.x; st.ty = drag.ty + e.clientY - drag.y; clamp(); render();
    });
    const end = () => { drag = null; els.stage.classList.remove('is-dragging'); };
    els.stage.addEventListener('pointerup', end); els.stage.addEventListener('pointercancel', end);
    els.stage.addEventListener('wheel', e => { e.preventDefault(); zoomTo(st.zoom * (e.deltaY < 0 ? 1.08 : 1 / 1.08)); }, { passive: false });
    els.stage.addEventListener('keydown', e => {
      const step = e.shiftKey ? 30 : 8;
      const moves = { ArrowLeft: [step, 0], ArrowRight: [-step, 0], ArrowUp: [0, step], ArrowDown: [0, -step] };
      if (moves[e.key]) { st.tx += moves[e.key][0]; st.ty += moves[e.key][1]; clamp(); render(); e.preventDefault(); }
      else if (e.key === '+' || e.key === '=') zoomTo(st.zoom * 1.1);
      else if (e.key === '-') zoomTo(st.zoom / 1.1);
    });
    window.addEventListener('resize', () => { if (dlg.open) { layout(); clamp(); render(); } });
  }

  function slider(key, label, min, max) {
    return `<label class="ie-label" for="ieAdj${key}">${label} <output data-out="${key}"></output></label>
            <input type="range" id="ieAdj${key}" min="${min}" max="${max}" step="1" data-adj="${key}" />`;
  }

  function resetState() {
    Object.assign(st, { rot: 0, straighten: 0, flipX: 1, flipY: 1, zoom: 1, tx: 0, ty: 0, filter: 'none',
      aspect: st.defaultAspect, adj: { b: 100, c: 100, s: 100, w: 0 } });
  }

  // ---- Geometry ----------------------------------------------------------------
  // Size of the photo once rotated by 90° steps (straightening is handled by the cover scale).
  const rotated = () => (st.rot % 180 === 0 ? { w: st.img.naturalWidth, h: st.img.naturalHeight } : { w: st.img.naturalHeight, h: st.img.naturalWidth });
  const aspectValue = () => {
    const a = ASPECTS.find(x => x.id === st.aspect) || ASPECTS[ASPECTS.length - 1];
    if (a.value) return a.value;
    const r = rotated(); return r.w / r.h;
  };
  function layout() {
    const box = { width: els.stage.clientWidth, height: els.stage.clientHeight };   // not affected by the opening animation
    const pad = 28, ar = aspectValue();
    let fw = Math.max(80, box.width - pad * 2), fh = fw / ar;
    if (fh > box.height - pad * 2) { fh = Math.max(80, box.height - pad * 2); fw = fh * ar; }
    st.fw = fw; st.fh = fh;
    Object.assign(els.frame.style, { width: fw + 'px', height: fh + 'px' });
    // Darken everything outside the crop frame (top, bottom, left, right panels).
    const x = (box.width - fw) / 2, y = (box.height - fh) / 2, px = v => v + 'px';
    const [sT, sB, sL, sR] = dlg.querySelectorAll('[data-shade]');
    Object.assign(sT.style, { left: 0, right: 0, top: 0, height: px(y) });
    Object.assign(sB.style, { left: 0, right: 0, bottom: 0, height: px(y) });
    Object.assign(sL.style, { left: 0, top: px(y), width: px(x), height: px(fh) });
    Object.assign(sR.style, { right: 0, top: px(y), width: px(x), height: px(fh) });
    // Smallest scale at which the (straightened) photo still covers the whole frame.
    const r = rotated(), t = Math.abs(st.straighten) * Math.PI / 180;
    const needW = fw * Math.cos(t) + fh * Math.sin(t), needH = fw * Math.sin(t) + fh * Math.cos(t);
    st.base = Math.max(needW / r.w, needH / r.h);
    dlg.querySelectorAll('[data-aspect]').forEach(b => b.classList.toggle('active', b.dataset.aspect === st.aspect));
  }
  function clamp() {
    const r = rotated(), sc = st.base * st.zoom, t = Math.abs(st.straighten) * Math.PI / 180;
    // Keep the frame covered: allowed travel shrinks a little when the photo is tilted.
    const mx = Math.max(0, (r.w * sc - (st.fw * Math.cos(t) + st.fh * Math.sin(t))) / 2);
    const my = Math.max(0, (r.h * sc - (st.fw * Math.sin(t) + st.fh * Math.cos(t))) / 2);
    st.tx = Math.max(-mx, Math.min(mx, st.tx)); st.ty = Math.max(-my, Math.min(my, st.ty));
  }
  function zoomTo(z) {
    const nz = Math.max(1, Math.min(4, z)), k = nz / st.zoom;
    st.zoom = nz; st.tx *= k; st.ty *= k; clamp(); render();
  }
  const angle = () => (st.rot + st.straighten) * Math.PI / 180;

  // ---- Colour adjustments (identical maths for the preview and the export) ----
  function cssFilter(a) {
    return `brightness(${a.b}%) contrast(${a.c}%) saturate(${a.s}%)` + (a.w > 0 ? ` sepia(${a.w * 0.6}%)` : '') +
      (a.w < 0 ? ` hue-rotate(${a.w * 0.35}deg)` : '');
  }

  function render() {
    const sc = st.base * st.zoom;
    els.img.style.transform = `translate(-50%,-50%) translate(${st.tx}px,${st.ty}px) scale(${st.flipX},${st.flipY}) rotate(${angle()}rad) scale(${sc})`;
    els.img.style.filter = cssFilter(st.adj);
    els.zoom.value = st.zoom; els.straighten.value = st.straighten;
    els.straightenOut.textContent = st.straighten + '°';
    for (const k in els.adj) {
      els.adj[k].value = st.adj[k];
      dlg.querySelector(`[data-out="${k}"]`).textContent = k === 'w' ? st.adj[k] : st.adj[k] + '%';
    }
    dlg.querySelectorAll('[data-filter]').forEach(b => b.classList.toggle('active', b.dataset.filter === st.filter));
    const o = outputSize(); els.size.textContent = `${o.w} × ${o.h} px`;
  }

  function outputSize() {
    const sc = st.base * st.zoom;
    const cw = st.fw / sc, ch = st.fh / sc;          // frame size measured in photo pixels
    const limit = st.aspect === 'banner' ? OUTPUT_MAX.banner : OUTPUT_MAX.default;
    const k = Math.min(1, limit / Math.max(cw, ch));
    return { w: Math.max(1, Math.round(cw * k)), h: Math.max(1, Math.round(ch * k)) };
  }

  function exportBlob(type, quality) {
    const o = outputSize(), f = o.w / st.fw, sc = st.base * st.zoom;
    const cv = document.createElement('canvas'); cv.width = o.w; cv.height = o.h;
    const ctx = cv.getContext('2d');
    if (type === 'image/jpeg') { ctx.fillStyle = '#fff'; ctx.fillRect(0, 0, o.w, o.h); }
    ctx.imageSmoothingQuality = 'high';
    const useCtxFilter = typeof ctx.filter === 'string';
    if (useCtxFilter) ctx.filter = cssFilter(st.adj);
    ctx.translate(o.w / 2 + st.tx * f, o.h / 2 + st.ty * f);
    ctx.scale(st.flipX, st.flipY);
    ctx.rotate(angle());
    ctx.scale(sc * f, sc * f);
    ctx.drawImage(st.img, -st.img.naturalWidth / 2, -st.img.naturalHeight / 2);
    if (!useCtxFilter) pixelAdjust(ctx, o.w, o.h, st.adj);   // Safari < 18 has no canvas filter
    return new Promise(res => cv.toBlob(res, type, quality));
  }

  // Fallback with the same formulas the CSS filters use.
  function pixelAdjust(ctx, w, h, a) {
    if (a.b === 100 && a.c === 100 && a.s === 100 && a.w === 0) return;
    const d = ctx.getImageData(0, 0, w, h), p = d.data, b = a.b / 100, c = a.c / 100, s = a.s / 100, wm = a.w / 100;
    for (let i = 0; i < p.length; i += 4) {
      let r = p[i] * b, g = p[i + 1] * b, bl = p[i + 2] * b;
      r = (r - 128) * c + 128; g = (g - 128) * c + 128; bl = (bl - 128) * c + 128;
      const l = 0.2126 * r + 0.7152 * g + 0.0722 * bl;
      r = l + (r - l) * s; g = l + (g - l) * s; bl = l + (bl - l) * s;
      r += 40 * wm; bl -= 40 * wm;
      p[i] = r; p[i + 1] = g; p[i + 2] = bl;
    }
    ctx.putImageData(d, 0, 0);
  }

  // ---- Open / close -------------------------------------------------------------
  function open(input, source, name, mime) {
    if (!dlg) build();
    return new Promise((resolve, reject) => {
      const img = new Image();
      img.onload = () => {
        const def = input.dataset.aspect || 'original';
        const prev = input._ieState && input._ieState.src === source ? input._ieState : null;
        st = prev ? Object.assign(prev, { img }) : { src: source, img, defaultAspect: def, adj: {} };
        st.name = name; st.mime = mime; st.input = input; st.resolve = resolve;
        if (!prev) resetState();
        els.img.src = source;
        dlg.querySelector('[data-tab="crop"]').click();   // always start on the Crop tab
        dlg.querySelectorAll('[data-aspect]').forEach(b => b.classList.toggle('active', b.dataset.aspect === st.aspect));
        dlg.querySelectorAll('.ie-thumb img').forEach((t, i) => { t.src = source; t.style.filter = cssFilter(FILTERS[i]); });
        if (typeof dlg.showModal === 'function') dlg.showModal(); else dlg.setAttribute('open', '');
        document.documentElement.classList.add('ie-open');
        layout(); clamp(); render();   // draw at once (reading the size forces layout), then again once painted
        requestAnimationFrame(() => { layout(); clamp(); render(); els.stage.focus(); });
      };
      img.onerror = () => reject(new Error('This image could not be opened for editing.'));
      img.src = source;
    });
  }

  async function finish(action) {
    const s = st;
    if (action === 'apply') {
      els.apply.disabled = true; els.apply.textContent = 'Saving…';
      try {
        const max = parseInt(s.input.dataset.maxBytes || '5242880', 10);
        const type = s.mime === 'image/png' ? 'image/png' : s.mime === 'image/webp' ? 'image/webp' : 'image/jpeg';
        let blob = await exportBlob(type, 0.9);
        // Very large edits: fall back to a smaller JPEG so the server's size limit is respected.
        for (let q = 0.85; blob && blob.size > max && q >= 0.5; q -= 0.1) blob = await exportBlob('image/jpeg', q);
        if (!blob) throw new Error('Your browser could not save the edited image.');
        const ext = blob.type === 'image/png' ? '.png' : blob.type === 'image/webp' ? '.webp' : '.jpg';
        const base = (s.name || 'photo').replace(/\.[^.]+$/, '').replace(/-edited$/, '');
        s.input._ieState = s;
        close();
        s.resolve({ action, file: new File([blob], base + '-edited' + ext, { type: blob.type, lastModified: Date.now() }) });
      } catch (err) {
        alert(err.message);
      } finally { els.apply.disabled = false; els.apply.textContent = 'Apply'; }
      return;
    }
    close();
    s.resolve({ action });
  }
  function close() {
    if (dlg.open && typeof dlg.close === 'function') dlg.close(); else dlg.removeAttribute('open');
    document.documentElement.classList.remove('ie-open');
  }

  window.OrdellaImageEditor = { open };
})();
