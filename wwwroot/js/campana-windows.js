/* Avisos Windows de StreamingWeb: una notificacion por venta y por fecha en este navegador.
   Requiere HTTPS (localhost sirve), permiso del navegador y web abierta.
   Windows/Navegador pueden bloquear el sonido automatico. */
(() => {
  'use strict';
  const KEY_ENABLED = 'sw_windows_alertas_enabled_v1';
  const KEY_SEEN = 'sw_windows_alertas_seen_v1';
  const KEY_SOUND = 'sw_windows_alertas_sound_v1';
  const roots = document.querySelectorAll('[data-campana-vencimientos]');
  if (!roots.length) return;
  const read = (key, fallback) => { try { return localStorage.getItem(key) ?? fallback; } catch { return fallback; } };
  const write = (key, value) => { try { localStorage.setItem(key, value); } catch {} };
  // Campanita suave: tres notas ascendentes, sin sonido estridente.
  // Se reproduce al activar avisos o cuando se detecta un nuevo vencimiento.
  function playSound() {
    try {
      const AudioContextClass = window.AudioContext || window.webkitAudioContext;
      if (!AudioContextClass) return;
      const ctx = new AudioContextClass();
      const play = async () => {
        if (ctx.state === 'suspended') await ctx.resume();
        const notes = [523.25, 659.25, 783.99]; // Do, Mi, Sol
        notes.forEach((frequency, index) => {
          const start = ctx.currentTime + 0.03 + index * 0.19;
          const oscillator = ctx.createOscillator();
          const gain = ctx.createGain();
          oscillator.type = 'sine';
          oscillator.frequency.setValueAtTime(frequency, start);
          gain.gain.setValueAtTime(0.0001, start);
          gain.gain.exponentialRampToValueAtTime(0.055, start + 0.025);
          gain.gain.exponentialRampToValueAtTime(0.0001, start + 0.42);
          oscillator.connect(gain);
          gain.connect(ctx.destination);
          oscillator.start(start);
          oscillator.stop(start + 0.44);
        });
        setTimeout(() => ctx.close().catch(() => {}), 1600);
      };
      play().catch(() => ctx.close().catch(() => {}));
    } catch (e) { console.debug('Sonido no disponible', e); }
  }
  function showAlert(root) {
    if (read(KEY_ENABLED, '0') !== '1' || !('Notification' in window) || Notification.permission !== 'granted') return;
    const today = root.dataset.alertDate || '';
    const records = [...root.querySelectorAll('.ccv-item[data-sale-id]')];
    let seen; try { seen = JSON.parse(read(KEY_SEEN, '{}')); } catch { seen = {}; }
    if (!seen || typeof seen !== 'object' || Array.isArray(seen)) seen = {};
    // Eliminar solo claves viejas de esta funcionalidad para no llenar el almacenamiento.
    for (const key of Object.keys(seen)) if (!key.startsWith(today + ':')) delete seen[key];
    let newAlerts = 0;
    for (const item of records) {
      const key = today + ':' + item.dataset.saleId;
      if (seen[key]) continue;
      const customer = item.dataset.customer || 'Cliente';
      const platform = item.dataset.platform || 'Streaming';
      const profile = item.dataset.profile ? ' · Perfil: ' + item.dataset.profile : '';
      try {
        const n = new Notification('StreamingWeb: vence hoy', {
          body: customer + ' · ' + platform + profile + '\nRevisar Registro de ventas',
          tag: 'streaming-venta-' + key,
          silent: true
        });
        n.onclick = () => { window.focus(); window.location.href = item.dataset.link || '/HistorialVentas'; n.close(); };
        seen[key] = true;
        newAlerts++;
      } catch (e) { console.warn('No fue posible mostrar la notificacion', e); }
    }
    write(KEY_SEEN, JSON.stringify(seen));
    if (newAlerts && read(KEY_SOUND, '') !== today) {
      playSound(); // Puede bloquearse hasta que se interactue con la pagina.
      write(KEY_SOUND, today);
    }
  }
  roots.forEach(root => {
    if (root.dataset.ready === '1') return;
    root.dataset.ready = '1';
    const target = document.querySelector('.topbar .top-right') || document.querySelector('.hv-topbar') || document.querySelector('.top-right') || document.querySelector('.topbar');
    if (target) {
      const user = target.querySelector('.usuario, .hv-online');
      if (user && user.parentElement === target) target.insertBefore(root, user);
      else target.appendChild(root);
      root.classList.add('ccv-anchored');
    }
    const bell = root.querySelector('.ccv-bell');
    const popup = root.querySelector('.ccv-popup');
    const close = root.querySelector('.ccv-close');
    const enable = root.querySelector('.ccv-enable-win');
    const status = root.querySelector('.ccv-win-status');
    function updateStatus() {
      if (!('Notification' in window)) { status.textContent = 'Tu navegador no permite notificaciones Windows.'; enable.disabled=true; return; }
      if (Notification.permission === 'denied') { status.textContent = 'Bloqueadas: habilita notificaciones para este sitio en los permisos del navegador.'; return; }
      if (read(KEY_ENABLED, '0') === '1' && Notification.permission === 'granted') {
        enable.textContent = '✓ Avisos Windows activados';
        status.textContent = 'Se avisara una sola vez por venta y dia, mientras StreamingWeb este abierto.';
      } else { enable.textContent='🔔 Activar avisos Windows'; status.textContent='Pulsa para permitir avisos y sonido de vencimientos de hoy.'; }
    }
    updateStatus();
    function setOpen(open) { popup.hidden = !open; bell.setAttribute('aria-expanded', String(open)); }
    bell.addEventListener('click', () => setOpen(popup.hidden));
    close.addEventListener('click', () => setOpen(false));
    document.addEventListener('click', event => { if (!root.contains(event.target)) setOpen(false); });
    document.addEventListener('keydown', event => { if (event.key === 'Escape') setOpen(false); });
    enable.addEventListener('click', async () => {
      if (!('Notification' in window)) return;
      try {
        const permission = Notification.permission === 'default' ? await Notification.requestPermission() : Notification.permission;
        if (permission !== 'granted') { status.textContent='No se ha concedido permiso para mostrar notificaciones.'; return; }
        write(KEY_ENABLED, '1');
        // El primer sonido se llama desde el clic para desbloquear audio donde sea posible.
        playSound();
        updateStatus();
        showAlert(root);
      } catch (err) { status.textContent = 'No se pudo activar. Revisa los permisos del navegador.'; }
    });
    // Al visitar cualquier pagina, mostrar las ventas de hoy que no se notificaron aun.
    showAlert(root);
  });
})();
