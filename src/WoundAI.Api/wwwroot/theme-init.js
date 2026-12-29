// Applies the saved theme before first paint (no flash). External file so a strict CSP can allow it.
(function () {
  try {
    var m = localStorage.getItem('wai.theme');
    if (m === 'light' || m === 'dark') document.documentElement.setAttribute('data-theme', m);
  } catch (e) {}
})();
