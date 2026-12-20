// Aplica el tema guardado antes de que se pinte la página, para que no parpadee al cargar. El oscuro es el de siempre.
// Los colores de theme-color son los tokens de fondo de src/estilos.css (--fondo de cada tema).
(function () {
  var tema = 'oscuro';
  try {
    if (localStorage.getItem('vitae-tema') === 'claro') tema = 'claro';
  } catch {
    // Sin acceso a localStorage (modo privado estricto): queda el oscuro.
  }
  document.documentElement.dataset.tema = tema;
  var meta = document.querySelector('meta[name="theme-color"]');
  if (meta) meta.setAttribute('content', tema === 'claro' ? '#F6F6F4' : '#141619');
})();
