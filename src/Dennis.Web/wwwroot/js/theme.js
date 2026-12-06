// Theme management: system detection + persistent user preference.
// Inline in head would avoid FOUC; kept tiny and loaded early with defer-less script.
(function () {
  const stored = localStorage.getItem('dennis-theme');
  if (stored === 'light' || stored === 'dark') {
    document.documentElement.setAttribute('data-theme', stored);
  }
})();

export function setTheme(theme) {
  if (theme === 'system') {
    localStorage.removeItem('dennis-theme');
    document.documentElement.removeAttribute('data-theme');
  } else {
    localStorage.setItem('dennis-theme', theme);
    document.documentElement.setAttribute('data-theme', theme);
  }
  document.cookie = `dennis-theme=${theme}; path=/; max-age=31536000; samesite=lax`;
}

export function getTheme() {
  return localStorage.getItem('dennis-theme') || 'system';
}
