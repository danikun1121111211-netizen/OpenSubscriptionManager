// StreamingControl: paginacion visual de clientes; NO modifica SQL ni acciones.
(function () {
  'use strict';
  function iniciar() {
    const tabla = document.querySelector('.clientes-tabla');
    const listado = tabla && tabla.closest('.listado');
    const desplazamiento = tabla && tabla.closest('.tabla-scroll');
    const cuerpo = tabla && tabla.tBodies[0];
    if (!tabla || !listado || !desplazamiento || !cuerpo) return;
    const filas = Array.from(cuerpo.rows).filter(fila => !fila.querySelector('.sin-datos'));
    if (!filas.length) return;
    document.body.classList.add('clientes-paginado');
    const porPagina = 7;
    const totalPaginas = Math.ceil(filas.length / porPagina);
    let pagina = 1;
    const pie = document.createElement('div');
    pie.className = 'clientes-paginas';
    const contador = document.createElement('span');
    contador.className = 'clientes-paginas-contador';
    const numeros = document.createElement('nav');
    numeros.className = 'clientes-paginas-botones';
    numeros.setAttribute('aria-label', 'Páginas de clientes');
    pie.append(contador, numeros);
    desplazamiento.insertAdjacentElement('afterend', pie);
    function boton(texto, numero, actual, deshabilitado) {
      const el = document.createElement('button');
      el.type = 'button'; el.className = 'clientes-pagina-btn' + (actual ? ' actual' : '');
      el.textContent = texto; el.disabled = deshabilitado;
      if (actual) el.setAttribute('aria-current','page');
      el.addEventListener('click', function () { mostrar(numero); });
      numeros.appendChild(el);
    }
    function mostrar(numero) {
      pagina = Math.min(Math.max(numero, 1), totalPaginas);
      filas.forEach(function (fila, i) {
        fila.hidden = !(i >= (pagina-1)*porPagina && i < pagina*porPagina);
      });
      const desde = (pagina-1)*porPagina+1;
      const hasta = Math.min(pagina*porPagina,filas.length);
      contador.textContent = 'Mostrando ' + desde + '–' + hasta + ' de ' + filas.length + ' clientes';
      numeros.replaceChildren();
      if(totalPaginas>1){
        boton('‹',pagina-1,false,pagina===1);
        // Mostrar ventana de siete paginas para evitar controles excesivos.
        let primero=Math.max(1,pagina-3);
        let ultimo=Math.min(totalPaginas,primero+6);
        primero=Math.max(1,ultimo-6);
        for(let n=primero;n<=ultimo;n++) boton(String(n),n,n===pagina,false);
        boton('›',pagina+1,false,pagina===totalPaginas);
      }
      desplazamiento.scrollTop=0;
    }
    mostrar(1);
  }
  if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded',iniciar);
  else iniciar();
})();
