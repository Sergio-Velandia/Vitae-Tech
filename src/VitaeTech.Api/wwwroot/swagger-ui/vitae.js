// Vitae Tech: activa el modo oscuro de Swagger UI según la preferencia del sistema y marca la página en español.
(function () {
  'use strict';
  var html = document.documentElement;
  var oscuro = window.matchMedia('(prefers-color-scheme: dark)');
  html.lang = 'es';
  function aplicar() {
    html.classList.toggle('dark-mode', oscuro.matches);
  }
  aplicar();
  oscuro.addEventListener('change', aplicar);
})();
