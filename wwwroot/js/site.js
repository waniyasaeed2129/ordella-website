// Ordella UI helpers: reveal-on-scroll, sticky header, confirm dialogs, loading buttons,
// image upload previews, quantity steppers, copy-to-clipboard and the seller mobile menu.
(function () {
  'use strict';
  const $$ = (sel, root = document) => Array.from(root.querySelectorAll(sel));

  // Reveal on scroll (disabled by CSS for prefers-reduced-motion)
  const revealEls = $$('[data-reveal]');
  if ('IntersectionObserver' in window && revealEls.length) {
    const io = new IntersectionObserver(entries => entries.forEach(e => {
      if (e.isIntersecting) { e.target.classList.add('is-visible'); io.unobserve(e.target); }
    }), { threshold: 0.12 });
    revealEls.forEach(el => io.observe(el));
  } else revealEls.forEach(el => el.classList.add('is-visible'));

  // Header shadow on scroll
  const header = document.querySelector('.site-header');
  if (header) {
    const onScroll = () => header.classList.toggle('is-scrolled', window.scrollY > 8);
    onScroll(); window.addEventListener('scroll', onScroll, { passive: true });
  }

  // Confirmation for important actions: <form data-confirm="Delete this product?">
  document.addEventListener('submit', e => {
    const form = e.target;
    let message = form.getAttribute('data-confirm') || (e.submitter && e.submitter.getAttribute('data-confirm'));
    const statusSelect = form.querySelector('select[name=status]');
    if (!message && statusSelect && ['Completed', 'Cancelled'].includes(statusSelect.value))
      message = 'Mark this order as ' + statusSelect.value + '? Final statuses cannot be changed later.';
    if (message && !window.confirm(message)) { e.preventDefault(); return; }
    if (form.hasAttribute('data-no-loading') || e.defaultPrevented) return;
    if (window.jQuery && jQuery(form).valid && !jQuery(form).valid()) return;
    // Loading state on the submit button
    const btn = e.submitter || form.querySelector('button[type=submit],button:not([type])');
    if (btn && !btn.classList.contains('is-loading')) {
      btn.classList.add('is-loading');
      btn.setAttribute('aria-busy', 'true');
      if (btn.dataset.loadingText) btn.innerHTML = '<span class="spinner-border" aria-hidden="true"></span> ' + btn.dataset.loadingText;
      setTimeout(() => { btn.classList.remove('is-loading'); btn.removeAttribute('aria-busy'); }, 8000);
    }
  });

  // Pages restored from the back/forward cache must not keep a spinning button
  window.addEventListener('pageshow', ev => {
    if (ev.persisted) $$('.is-loading').forEach(b => { b.classList.toggle('is-loading', false); b.removeAttribute('aria-busy'); });
  });

  // Image upload preview + client-side checks (the server validates again).
  // After a photo is chosen the editor (image-editor.js) opens so the seller can crop and adjust it;
  // "Edit image" reopens it later, also for the image that is already saved.
  $$('.upload input[type=file]').forEach(input => {
    const box = input.closest('.upload');
    const field = box.parentElement;
    const preview = box.querySelector('.upload-preview');
    const nameEl = box.querySelector('.upload-name');
    const titleEl = box.querySelector('.upload-title');
    const editBtn = field.querySelector('[data-edit-image]');
    const max = parseInt(input.dataset.maxBytes || '5242880', 10);
    const allowed = ['image/jpeg', 'image/png', 'image/webp'];
    const err = field.querySelector('.upload-error');
    const editor = window.OrdellaImageEditor;

    const show = (file, edited) => {
      preview.style.backgroundImage = 'url("' + URL.createObjectURL(file) + '")';
      preview.classList.add('has-image');
      if (titleEl) titleEl.textContent = 'Replace image';
      if (nameEl) nameEl.textContent = file.name + ' · ' + (file.size / 1024).toFixed(0) + ' KB' + (edited ? ' · edited ✓' : '');
      if (editBtn) editBtn.hidden = !editor;
      const clear = field.querySelector('input[type=checkbox][name^=Remove]');
      if (clear) clear.checked = false;
    };
    const setFile = file => {
      try { const dt = new DataTransfer(); dt.items.add(file); input.files = dt.files; return true; }
      catch { return false; }   // very old browsers: keep the original file
    };
    const edit = async () => {
      if (!editor) return;
      let src, name, type;
      if (input._original) { src = input._originalUrl; name = input._original.name; type = input._original.type; }
      else if (input.dataset.currentUrl) {
        src = input.dataset.currentUrl; name = src.split('/').pop().split('?')[0];
        type = /\.png$/i.test(name) ? 'image/png' : /\.webp$/i.test(name) ? 'image/webp' : 'image/jpeg';
      } else return;
      try {
        const res = await editor.open(input, src, name, type);
        if (res.action === 'apply' && res.file.size <= max && setFile(res.file)) show(res.file, true);
        else if (res.action === 'apply' && err) err.textContent = 'The edited image is larger than ' + Math.round(max / 1048576) + ' MB. Try a smaller crop.';
        else if (res.action === 'original' && input._original && setFile(input._original)) show(input._original, false);
      } catch (e) { if (err) err.textContent = e.message; }
    };

    input.addEventListener('change', () => {
      const file = input.files && input.files[0];
      if (err) err.textContent = '';
      if (!file) return;
      if (!allowed.includes(file.type) || file.size > max) {
        if (err) err.textContent = !allowed.includes(file.type) ? 'Choose a JPG, PNG or WebP image.' : 'This image is larger than ' + Math.round(max / 1048576) + ' MB.';
        input.value = '';
        return;
      }
      if (input._originalUrl) URL.revokeObjectURL(input._originalUrl);
      input._original = file; input._originalUrl = URL.createObjectURL(file); input._ieState = null;
      show(file, false);
      edit();
    });
    if (editBtn) editBtn.addEventListener('click', edit);
    ['dragenter', 'dragover'].forEach(ev => input.addEventListener(ev, () => box.classList.add('is-dragover')));
    ['dragleave', 'drop'].forEach(ev => input.addEventListener(ev, () => box.classList.remove('is-dragover')));
  });

  // Shop Settings: section font colours. The colour picker and the text box stay in step, and the
  // little preview shows the section heading / product text in the chosen colour. Empty = template default.
  $$('[data-section-color]').forEach(row => {
    row.querySelectorAll('[data-color-field]').forEach(f => {
      const picker = f.querySelector('[data-color-picker]'), text = f.querySelector('[data-color-text]');
      const preview = row.querySelector('[data-preview="' + f.dataset.colorField + '"]');
      const apply = () => { preview.style.color = /^#[0-9a-f]{6}$/i.test(text.value) ? text.value : ''; f.classList.toggle('is-default', !text.value); };
      picker.addEventListener('input', () => { text.value = picker.value; apply(); });
      text.addEventListener('input', () => { if (/^#[0-9a-f]{6}$/i.test(text.value)) picker.value = text.value; apply(); });
      f.querySelector('[data-color-reset]').addEventListener('click', () => { text.value = ''; apply(); });
      apply();
    });
  });

  // Quantity steppers
  document.addEventListener('click', e => {
    const btn = e.target.closest('[data-qty]');
    if (!btn) return;
    const input = btn.parentElement.querySelector('input');
    const min = parseInt(input.min || '0', 10), max = parseInt(input.max || '50', 10);
    input.value = Math.min(max, Math.max(min, (parseInt(input.value, 10) || 0) + parseInt(btn.dataset.qty, 10)));
    input.dispatchEvent(new Event('change', { bubbles: true }));
  });
  // Cart quantity forms submit themselves after a short pause
  $$('form[data-autosubmit] input[type=number]').forEach(i => i.addEventListener('change', () => {
    clearTimeout(i._t); i._t = setTimeout(() => i.form.requestSubmit(), 500);
  }));

  // Copy to clipboard: <button data-copy="#selector">
  document.addEventListener('click', async e => {
    const btn = e.target.closest('[data-copy]');
    if (!btn) return;
    const target = document.querySelector(btn.dataset.copy);
    const text = target ? (target.value || target.textContent).trim() : '';
    try { await navigator.clipboard.writeText(text); }
    catch { if (target && target.select) { target.select(); document.execCommand('copy'); } }
    const old = btn.textContent; btn.textContent = 'Copied ✓'; setTimeout(() => { btn.textContent = old; }, 1800);
  });

  // Onboarding: reveal step 2 and the suggested sections for the selected business category
  const nicheInputs = $$('input[name=Category]');
  if (nicheInputs.length) {
    const sync = () => {
      const v = (nicheInputs.find(i => i.checked) || {}).value;
      $$('[data-niche-sections]').forEach(g => {
        const on = g.dataset.nicheSections === v;
        g.hidden = !on;
        g.querySelectorAll('input').forEach(i => { i.disabled = !on; });
      });
      const step2 = document.getElementById('step-details');
      if (step2) step2.hidden = !v;
    };
    nicheInputs.forEach(i => i.addEventListener('change', () => {
      sync();
      const s = document.getElementById('step-details');
      if (s) s.scrollIntoView({ behavior: 'smooth', block: 'start' });
    }));
    sync();
  }

  // Seller mobile menu
  const menuBtn = document.querySelector('[data-seller-menu]');
  if (menuBtn) {
    const side = document.querySelector('.seller-sidebar'), back = document.querySelector('.seller-backdrop');
    const toggle = open => { side.classList.toggle('open', open); back.classList.toggle('open', open); menuBtn.setAttribute('aria-expanded', String(open)); };
    menuBtn.addEventListener('click', () => toggle(!side.classList.contains('open')));
    back.addEventListener('click', () => toggle(false));
    document.addEventListener('keydown', e => { if (e.key === 'Escape') toggle(false); });
  }

  // Fade out success messages after a while
  $$('.flash[data-autohide]').forEach(f => setTimeout(() => {
    f.style.transition = 'opacity .4s'; f.style.opacity = '0';
    setTimeout(() => { f.hidden = true; }, 450);
  }, 6000));
})();
