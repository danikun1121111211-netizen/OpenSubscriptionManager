(function () {
    'use strict';
    function iniciar() {
        var overlay = document.getElementById('nrglobal-overlay');
        var data = document.getElementById('nrglobal-data');
        if (!overlay || !data) return;
        var ventas = Array.from(data.querySelectorAll('.nrglobal-sale'));
        var prefijo = 'StreamingWeb-NoRenovar-Visto-v1-';
        var indice = 0;
        function visto(id) {
            try { return localStorage.getItem(prefijo + id) === '1'; }
            catch (_) { return false; }
        }
        function guardar(id) {
            try { localStorage.setItem(prefijo + id, '1'); }
            catch (_) { /* El navegador puede bloquear el almacenamiento. */ }
        }
        function mostrarSiguiente() {
            while (indice < ventas.length && visto(ventas[indice].dataset.id)) indice++;
            if (indice >= ventas.length) { overlay.hidden = true; return; }
            var v = ventas[indice].dataset;
            var esCompleta = (v.tipo || '').toLowerCase() === 'cuenta completa';
            document.getElementById('nrglobal-cliente').textContent = v.cliente || 'Sin nombre';
            document.getElementById('nrglobal-plataforma').textContent = v.plataforma || 'Sin plataforma';
            document.getElementById('nrglobal-fecha').textContent = v.fecha || '';
            document.getElementById('nrglobal-perfil').textContent = v.perfil || 'Sin nombre';
            document.getElementById('nrglobal-perfil-fila').hidden = esCompleta;
            document.getElementById('nrglobal-accion').textContent = esCompleta
                ? 'Cuenta completa: cambia la contraseña de la plataforma y cierra las sesiones anteriores.'
                : 'Venta por perfil: desconecta al cliente y elimina o limpia su perfil antes de volver a venderlo.';
            document.getElementById('nrglobal-numero').textContent = (indice + 1) + ' de ' + ventas.length;
            overlay.hidden = false;
        }
        document.getElementById('nrglobal-entendido').addEventListener('click', function () {
            if (indice < ventas.length) guardar(ventas[indice].dataset.id);
            indice++;
            mostrarSiguiente();
        });
        document.getElementById('nrglobal-cerrar').addEventListener('click', function () {
            overlay.hidden = true;
        });
        mostrarSiguiente();
    }
    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', iniciar);
    else iniciar();
})();
