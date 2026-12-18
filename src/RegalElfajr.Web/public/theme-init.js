// Apply the saved theme before first paint, so neither light nor dark users see a wrong-theme frame.
// Same key and rules as src/app/core/theme.service.ts; keep the two in sync.
(function () {
  var setting = null;
  try { setting = localStorage.getItem('rf.theme'); } catch (e) {}
  var dark = setting === 'dark' ||
    (setting === 'system' && !(window.matchMedia && window.matchMedia('(prefers-color-scheme: light)').matches));
  document.documentElement.classList.toggle('light', !dark);
  var meta = document.querySelector('meta[name="theme-color"]');
  if (meta) meta.setAttribute('content', dark ? '#0B0A16' : '#F8F3EA');
})();
