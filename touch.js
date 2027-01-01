// On-screen controls for phones. They press the keys of the keyboard, so the game itself needs to know nothing about them.
// Shared by both games: table-tennis/src/touch.js and table-tennis-3d/Assets/WebGLTemplates/Full/touch.js are the same file.
// The page may set window.TOUCH_EXTRA = [[code, label], ...]: keys that are kept behind the "···" button.
// A game may change them later with window.setTouchExtra(list, label).
(() => {
  const KEY = { Space: [' ', 32], Escape: ['Escape', 27], ArrowLeft: ['ArrowLeft', 37], ArrowUp: ['ArrowUp', 38], ArrowRight: ['ArrowRight', 39], ArrowDown: ['ArrowDown', 40] };
  const SHORTEST = 50; // ms: a quicker tap could begin and end between two frames and be missed

  // A browser keeps sound off until a touch. The games only listen on their own canvas, so wake their sound from here.
  const sounds = [];
  for (const name of ['AudioContext', 'webkitAudioContext']) {
    const Real = window[name];
    if (Real) window[name] = class extends Real { constructor(...args) { super(...args); sounds.push(this); } };
  }
  const wake = () => sounds.forEach((s) => s.state !== 'running' && s.state !== 'closed' && s.resume());
  for (const type of ['touchend', 'pointerup']) window.addEventListener(type, wake, true);

  const downAt = {};
  function send(type, code) {
    const [key, number] = KEY[code] ?? [code.replace(/^(Key|Digit)/, '').toLowerCase(), code.charCodeAt(code.length - 1)];
    const e = new KeyboardEvent(type, { code, key, bubbles: true, cancelable: true });
    for (const field of ['keyCode', 'which']) Object.defineProperty(e, field, { value: number });
    (document.querySelector('canvas') ?? document.body).dispatchEvent(e);
  }
  function press(code) {
    downAt[code] = performance.now();
    send('keydown', code);
  }
  /** Lets go of all of these at the same moment: one key after the other would count as two strokes. */
  function release(codes) {
    const pressed = codes.map((c) => downAt[c]);
    const wait = Math.max(0, ...pressed.map((t) => SHORTEST - (performance.now() - t)));
    const up = () => codes.forEach((c, n) => { if (downAt[c] === pressed[n]) send('keyup', c); });
    if (wait) setTimeout(up, wait); else up();
  }

  const STYLE = `
    .t-all { position: fixed; inset: 0; z-index: 20; pointer-events: none; font: 700 14px system-ui, sans-serif; color: #fff; -webkit-user-select: none; user-select: none; -webkit-touch-callout: none; }
    .t-all * { box-sizing: border-box; touch-action: none; -webkit-tap-highlight-color: transparent; }
    .t-zone { position: absolute; left: 0; bottom: 0; width: 38%; height: 72%; pointer-events: auto; }
    .t-pad { position: absolute; left: calc(18px + env(safe-area-inset-left)); bottom: calc(18px + env(safe-area-inset-bottom)); width: 148px; height: 148px; border-radius: 50%; background: rgba(20, 24, 40, .42); border: 2px solid rgba(255, 255, 255, .28); }
    .t-pad i { position: absolute; width: 40px; height: 40px; line-height: 40px; text-align: center; font-style: normal; font-size: 21px; opacity: .6; }
    .t-pad i.on { opacity: 1; color: #ffe478; }
    .t-dot { position: absolute; left: 50%; top: 50%; width: 50px; height: 50px; margin: -25px; border-radius: 50%; background: rgba(255, 255, 255, .24); }
    .t-key { position: absolute; display: grid; place-content: center; text-align: center; pointer-events: auto; border-radius: 50%; background: rgba(20, 24, 40, .46); border: 2px solid rgba(255, 255, 255, .32); line-height: 1.25; }
    .t-key small { display: block; font-size: 10px; font-weight: 600; opacity: .75; }
    .t-key.on { background: rgba(255, 228, 120, .55); border-color: #ffe478; }
    .t-smash { right: calc(20px + env(safe-area-inset-right)); bottom: calc(22px + env(safe-area-inset-bottom)); width: 104px; height: 104px; font-size: 18px; border-color: rgba(255, 110, 96, .8); }
    .t-lob { right: calc(132px + env(safe-area-inset-right)); bottom: calc(18px + env(safe-area-inset-bottom)); width: 68px; height: 68px; }
    .t-top { position: absolute; top: calc(8px + env(safe-area-inset-top)); right: calc(10px + env(safe-area-inset-right)); display: flex; gap: 6px; }
    .t-top .t-key, .t-more .t-key { position: static; min-width: 40px; height: 36px; padding: 0 8px; border-radius: 10px; border-width: 1px; font-size: 13px; }
    .t-more { position: absolute; top: calc(50px + env(safe-area-inset-top)); right: calc(10px + env(safe-area-inset-right)); width: 236px; display: none; flex-wrap: wrap; gap: 6px; justify-content: flex-end; padding: 8px; border-radius: 12px; background: rgba(12, 14, 26, .86); pointer-events: auto; }
    .t-more.open { display: flex; }
    .t-turn { position: absolute; inset: 0; display: none; place-content: center; text-align: center; font-size: 19px; line-height: 1.7; background: #0b0d17; pointer-events: auto; }
    @media (orientation: portrait) { .t-turn { display: grid; } }`;

  function make(parent, className, html = '') {
    const o = document.createElement('div');
    o.className = className;
    o.innerHTML = html;
    parent.append(o);
    return o;
  }

  function button(parent, className, html, code) {
    const o = make(parent, `t-key ${className}`, html);
    let finger = null;
    o.addEventListener('pointerdown', (e) => {
      e.preventDefault();
      if (finger !== null) return;
      finger = e.pointerId;
      o.setPointerCapture(finger);
      o.classList.add('on');
      press(code);
    });
    for (const type of ['pointerup', 'pointercancel']) {
      o.addEventListener(type, (e) => {
        if (e.pointerId !== finger) return;
        finger = null;
        o.classList.remove('on');
        release([code]);
      });
    }
    return o;
  }

  /** Hold a direction to load up spin, lift the finger to hit. */
  function pad(all) {
    const zone = make(all, 't-zone');
    const ring = make(all, 't-pad');
    const dot = make(ring, 't-dot');
    const arrows = { ArrowUp: ['↑', 52, 2], ArrowDown: ['↓', 52, 102], ArrowLeft: ['←', 2, 52], ArrowRight: ['→', 102, 52] };
    for (const [code, [sign, left, top]] of Object.entries(arrows)) {
      const i = document.createElement('i');
      i.textContent = sign;
      i.style.cssText = `left:${left}px;top:${top}px`;
      ring.append(i);
      arrows[code] = i;
    }
    let finger = null;
    let held = [];
    const show = () => Object.entries(arrows).forEach(([code, i]) => i.classList.toggle('on', held.includes(code)));
    const move = (e) => {
      const box = ring.getBoundingClientRect();
      const x = e.clientX - box.left - box.width / 2;
      const y = e.clientY - box.top - box.height / 2;
      const far = Math.hypot(x, y);
      const pull = Math.min(1, 46 / (far || 1));
      dot.style.transform = `translate(${x * pull}px, ${y * pull}px)`;
      if (far < 16) return;
      // Straight directions are a little wider than the diagonals.
      const [across, up] = [Math.abs(x) / far, Math.abs(y) / far];
      const next = [];
      if (across > 0.454) next.push(x < 0 ? 'ArrowLeft' : 'ArrowRight');
      if (up > 0.454) next.push(y < 0 ? 'ArrowUp' : 'ArrowDown');
      // The game hits as soon as one key of two is let go, so sliding off a diagonal keeps it.
      if (next.length < held.length) return;
      const old = held.filter((c) => !next.includes(c));
      next.filter((c) => !held.includes(c)).forEach(press);
      old.forEach((c) => send('keyup', c));
      held = next;
      show();
    };
    zone.addEventListener('pointerdown', (e) => {
      e.preventDefault();
      if (finger !== null) return;
      finger = e.pointerId;
      zone.setPointerCapture(finger);
      move(e);
    });
    zone.addEventListener('pointermove', (e) => { if (e.pointerId === finger) move(e); });
    for (const type of ['pointerup', 'pointercancel']) {
      zone.addEventListener(type, (e) => {
        if (e.pointerId !== finger) return;
        finger = null;
        release(held);
        held = [];
        dot.style.transform = '';
        show();
      });
    }
  }

  let fill = () => {};
  window.setTouchExtra = (list, label) => {
    window.TOUCH_EXTRA = list;
    window.TOUCH_EXTRA_LABEL = label;
    fill();
  };

  let shown = false;
  function open() {
    if (shown) return;
    shown = true;
    document.documentElement.classList.add('touch');
    const style = document.createElement('style');
    style.textContent = STYLE;
    document.head.append(style);
    const all = make(document.body, 't-all');
    all.addEventListener('contextmenu', (e) => e.preventDefault());
    pad(all);
    button(all, 't-smash', '스매시<small>확인 · Space</small>', 'Space');
    button(all, 't-lob', '로브<small>C</small>', 'KeyC');
    const top = make(all, 't-top');
    const more = make(all, 't-more');
    const toggle = make(top, 't-key');
    toggle.addEventListener('pointerdown', () => more.classList.toggle('open'));
    fill = () => {
      const list = window.TOUCH_EXTRA ?? [];
      more.replaceChildren();
      more.classList.remove('open');
      for (const [code, label] of list) button(more, '', label, code);
      toggle.textContent = window.TOUCH_EXTRA_LABEL ?? '···';
      toggle.style.display = list.length ? '' : 'none';
    };
    fill();
    button(top, '', '소리', 'KeyM');
    button(top, '', '멈춤', 'KeyP');
    button(top, '', '메뉴', 'Escape');
    if (document.fullscreenEnabled) {
      make(top, 't-key', '전체').addEventListener('click', async () => {
        try {
          if (document.fullscreenElement) await document.exitFullscreen();
          else {
            await document.documentElement.requestFullscreen();
            await screen.orientation.lock('landscape');
          }
        } catch { /* not every phone allows it */ }
      });
    }
    make(all, 't-turn', '휴대폰을 가로로<br>돌려 주세요');
  }

  const start = () => {
    if (matchMedia('(hover: none) and (pointer: coarse)').matches) open();
    else window.addEventListener('touchstart', open, { once: true });
  };
  if (document.body) start(); else document.addEventListener('DOMContentLoaded', start);
})();
