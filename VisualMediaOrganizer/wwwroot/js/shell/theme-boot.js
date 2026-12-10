// Classic (blocking) script loaded in <head>: applies the stored colour theme before the first paint, so a page
// never flashes in the wrong theme. The key must match THEME_KEY in theme.js.
(function () {
  var theme = null;
  try { theme = localStorage.getItem('vmo.theme'); } catch (e) { /* storage unavailable: keep the default */ }
  document.documentElement.dataset.theme = theme === 'light' ? 'light' : 'dark';
})();
