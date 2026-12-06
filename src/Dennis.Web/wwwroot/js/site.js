import { setTheme, getTheme } from './theme.js';

// ----- Theme toggle -----
document.querySelectorAll('[data-theme-choice]').forEach((btn) => {
  btn.addEventListener('click', () => {
    setTheme(btn.dataset.themeChoice);
    updateThemeButtons();
  });
});

function updateThemeButtons() {
  const current = getTheme();
  document.querySelectorAll('[data-theme-choice]').forEach((btn) => {
    btn.setAttribute('aria-pressed', String(btn.dataset.themeChoice === current));
    btn.classList.toggle('is-active', btn.dataset.themeChoice === current);
  });
}
updateThemeButtons();

// Simple cycle toggle in the top bar.
const cycleBtn = document.getElementById('theme-cycle');
if (cycleBtn) {
  cycleBtn.addEventListener('click', () => {
    const order = ['system', 'light', 'dark'];
    const next = order[(order.indexOf(getTheme()) + 1) % order.length];
    setTheme(next);
    updateThemeButtons();
    const labels = { system: 'Systemtema', light: 'Ljust tema', dark: 'Mörkt tema' };
    cycleBtn.setAttribute('title', labels[next]);
    announce(labels[next]);
  });
}

function announce(text) {
  let live = document.getElementById('aria-live');
  if (!live) return;
  live.textContent = '';
  requestAnimationFrame(() => { live.textContent = text; });
}

// ----- Close user menu on outside click / Escape -----
document.querySelectorAll('details.user-menu').forEach((menu) => {
  document.addEventListener('click', (ev) => {
    if (menu.open && !menu.contains(ev.target)) menu.removeAttribute('open');
  });
  document.addEventListener('keydown', (ev) => {
    if (ev.key === 'Escape') menu.removeAttribute('open');
  });
});

// ----- PWA service worker (conservative: static assets only) -----
if ('serviceWorker' in navigator) {
  navigator.serviceWorker.register('/sw.js').catch(() => { /* non-critical */ });
}
