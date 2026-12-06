// Applies the persisted theme before first paint (loaded synchronously in <head>).
(function () {
  var t = localStorage.getItem('dennis-theme');
  if (t === 'light' || t === 'dark') document.documentElement.setAttribute('data-theme', t);
})();
