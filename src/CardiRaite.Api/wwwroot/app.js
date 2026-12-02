// Cardi Raite — PWA en JavaScript puro (vanilla JS), sin frameworks.
// Consume la API en /api/... con sesión HttpOnly; localStorage solo conserva
// estado visual no sensible para restaurar la pantalla tras recargar.
// Tiempo real con SignalR (CDN @microsoft/signalr); si no conecta, el
// chat se actualiza solo cada 15 s (ver 'Tiempo real'). Paleta y estilos
// en styles.css. No hay pagos ni GPS en tiempo real (v1/v2).
(function () {
  'use strict';

  /* ---------------- Utilidades ---------------- */
  var $ = function (id) { return document.getElementById(id); };
  var $$ = function (sel, root) { return Array.prototype.slice.call((root || document).querySelectorAll(sel)); };

  function esc(texto) {
    return String(texto == null ? '' : texto)
      .replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;')
      .replace(/"/g, '&quot;').replace(/'/g, '&#39;');
  }

  var ESTADO_VIAJE = { 0: 'Publicado', 1: 'Completo', 2: 'Cancelado' };
  var ESTADO_RESERVA = { 0: 'Activa', 1: 'Cancelada', 2: 'Completada', 3: 'Solicitada', 4: 'Rechazada' };
  var ESTADO_CONDUCTOR = { 0: 'Sin solicitud', 1: 'Pendiente', 2: 'Aprobado', 3: 'Rechazado' };
  var ROL = { 0: 'Pasajero', 1: 'Conductor', 2: 'Administrador' };
  var ESTADO_REPORTE = { 0: 'Pendiente', 1: 'En revisión', 2: 'Resuelto', 3: 'Desestimado' };

  function fmtDinero(n) {
    var v = Number(n || 0);
    return '$' + v.toLocaleString('es-MX', { maximumFractionDigits: 2 });
  }
  function fechaDe(iso) { return new Date(iso); }
  function fmtHora(iso) {
    return fechaDe(iso).toLocaleTimeString('es-MX', { hour: '2-digit', minute: '2-digit' });
  }
  function fmtFecha(iso) {
    return fechaDe(iso).toLocaleDateString('es-MX', { weekday: 'short', day: 'numeric', month: 'short' });
  }
  function fmtFechaHora(iso) {
    return fmtFecha(iso) + ' · ' + fmtHora(iso);
  }
  function fmtFechaLarga(iso) {
    return fechaDe(iso).toLocaleDateString('es-MX', { weekday: 'long', day: 'numeric', month: 'long', year: 'numeric' });
  }
  function esFuturo(iso) { return fechaDe(iso).getTime() > Date.now(); }
  function iniciales(nombre) {
    var partes = String(nombre || '?').trim().split(/\s+/);
    return (partes[0].charAt(0) + (partes[1] ? partes[1].charAt(0) : '')).toUpperCase();
  }
  // Avatar con la foto real si el usuario tiene una; si no, iniciales.
  // Si la imagen falla al cargar (se borró, no existe), fotoRota la
  // reemplaza por las iniciales para que nunca se vea un hueco roto.
  function avatarHtml(nombre, fotoUrl, grande) {
    var cls = 'avatar' + (grande ? ' grande' : '');
    if (fotoUrl) {
      return '<img class="' + cls + ' avatar-foto" src="' + esc(fotoUrl) + '" alt="Foto de ' + esc(nombre) +
        '" data-iniciales="' + esc(iniciales(nombre)) + '">';
    }
    return '<span class="' + cls + '" aria-hidden="true">' + esc(iniciales(nombre)) + '</span>';
  }
  window.fotoRota = function (img) {
    var span = document.createElement('span');
    span.className = img.className.replace('avatar-foto', '').replace(/\s+/g, ' ').trim();
    span.setAttribute('aria-hidden', 'true');
    span.textContent = img.getAttribute('data-iniciales') || '?';
    img.replaceWith(span);
  };
  // Fallback de imágenes roto sin handlers inline: compatible con CSP.
  document.addEventListener('error', function (evento) {
    var elemento = evento.target;
    if (elemento && elemento.matches && elemento.matches('img.avatar-foto')) {
      window.fotoRota(elemento);
    }
  }, true);
  function estrellasHtml(promedio) {
    var p = Number(promedio || 0);
    if (!p) return '<span class="estrellas">Sin reseñas</span>';
    var llenas = '★'.repeat(Math.round(p));
    var vacias = '☆'.repeat(Math.max(0, 5 - Math.round(p)));
    return '<span class="estrellas" title="Promedio ' + p.toFixed(1) + ' de 5">' + llenas + vacias + ' ' + p.toFixed(1) + '</span>';
  }
  function puntosLugares(total, disponibles) {
    var html = '';
    for (var i = 0; i < total; i++) {
      html += i < disponibles
        ? '<span aria-hidden="true">●</span>'
        : '<span class="vacio" aria-hidden="true">○</span>';
    }
    return '<span class="puntos-lugares">' + html + '</span>';
  }
  function aISOlocal(fecha, hora) {
    // datetime-local sin zona: se interpreta como hora local y se manda en UTC.
    return new Date(fecha + 'T' + (hora || '00:00') + ':00').toISOString();
  }
  function hoyISO() {
    var d = new Date();
    return d.getFullYear() + '-' + String(d.getMonth() + 1).padStart(2, '0') + '-' + String(d.getDate()).padStart(2, '0');
  }
  // "Salida en 2 h" / "en 45 min" / "mañana" para las tarjetas de Mis viajes.
  function tiempoHasta(iso) {
    var ms = fechaDe(iso).getTime() - Date.now();
    if (ms <= 0) return 'ya salió';
    var min = Math.round(ms / 60000);
    if (min < 60) return 'en ' + min + ' min';
    var h = Math.floor(min / 60);
    if (h < 24) return 'en ' + h + ' h';
    var d = Math.floor(h / 24);
    return d === 1 ? 'mañana' : 'en ' + d + ' días';
  }
  // Turno del día según la hora de salida (para el resumen de publicar).
  function turnoDe(iso) {
    var h = fechaDe(iso).getHours();
    return h < 12 ? 'Turno Matutino' : h < 19 ? 'Turno Vespertino' : 'Turno Nocturno';
  }
  // Avatar circular de la cabecera (foto o iniciales, enlaza a Perfil).
  function actualizarAvatarHeader(nombre, fotoUrl) {
    var btn = $('header-avatar');
    if (!btn) return;
    btn.innerHTML = avatarHtml(nombre, fotoUrl, false);
    btn.classList.toggle('oculto', !nombre);
  }

  /* ---------------- Estado ---------------- */
  var state = {
    usuario: null,
    busqueda: { origen: '', destino: '', fecha: '', minLugares: '', ordenar: 'hora', aportacionMax: '', soloVerificados: false, horaDesde: '', horaHasta: '' },
    resultados: [],
    detalle: null,
    detalleViajeId: null,
    asientosElegidos: 1,
    misVehiculos: [],
    misReservas: [],
    misViajes: [],
    tabMisViajes: 'proximos',
    chatViajeId: null,
    chatReservaId: null,
    chatTimer: null,
    // Datos del viaje del chat abierto (para la sub-cabecera, el aviso
    // de efectivo y el punto de encuentro). Los pone abrirChat.
    chatViaje: null,
    chatConductorId: null,
    chatSoyConductor: false,
    chatParticipantes: null,
    detallePasajeros: [],
    pubFolio: null,
    // Mensajes sin leer por viaje (para el badge de Mensajes).
    // Se guarda en localStorage para que sobreviva al recargar.
    noLeidos: {},
    // Estado de la conexión SignalR: 'conectado' | 'conectando' | 'desconectado'.
    signalR: { conexion: null, estado: 'desconectado' },
    perfilPublicoId: null,
    perfilPublicoOrigen: 'resultados',
    pubPaso: 1,
    admin: {
      usuariosPagina: 1, reportesPagina: 1,
      usuariosBuscar: '', reportesBuscar: ''
    },
    // Verificación de correo (Fase 1): correo pendiente de
    // verificar y el temporizador de la cuenta atrás de reenvío.
    verif: { correo: '', timer: null }
  };

  /* ---------------- Mensajes ---------------- */
  var mensajeTimer = null;
  function mostrarMensaje(tipo, texto) {
    var el = $('mensaje');
    el.className = 'mensaje ' + tipo;
    el.textContent = texto;
    window.scrollTo({ top: 0, behavior: 'smooth' });
    clearTimeout(mensajeTimer);
    mensajeTimer = setTimeout(function () { el.classList.add('oculto'); }, 8000);
  }
  // Avisos en tiempo real: un toast que se puede tocar para ir al viaje.
  function toast(texto, viajeId) {
    var cont = $('toasts');
    if (!cont) return;
    var el = document.createElement('button');
    el.type = 'button';
    el.className = 'toast';
    el.textContent = texto;
    el.addEventListener('click', function () {
      el.remove();
      if (viajeId) abrirChat(viajeId);
    });
    cont.appendChild(el);
    setTimeout(function () { if (el.parentNode) el.remove(); }, 9000);
  }

  function guardarNoLeidos() {
    try { localStorage.setItem('cr_noleidos', JSON.stringify(state.noLeidos)); } catch (e) { /* sin almacenamiento: el badge no persiste */ }
  }
  function cargarNoLeidos() {
    try { state.noLeidos = JSON.parse(localStorage.getItem('cr_noleidos') || '{}') || {}; } catch (e) { state.noLeidos = {}; }
  }
  function marcarNoLeido(viajeId) {
    var id = String(viajeId);
    state.noLeidos[id] = (state.noLeidos[id] || 0) + 1;
    guardarNoLeidos();
    actualizarBadgeMensajes();
  }
  function actualizarBadgeMensajes() {
    var badge = $('mensajes-badge');
    if (!badge) return;
    var total = 0;
    Object.keys(state.noLeidos).forEach(function (k) { total += Number(state.noLeidos[k]) || 0; });
    badge.textContent = total > 99 ? '99+' : String(total);
    badge.classList.toggle('oculto', total === 0);
  }

  function mostrarErrorCampo(id, texto) {
    var el = $(id);
    if (!el) return;
    if (texto) { el.textContent = texto; el.classList.remove('oculto'); }
    else { el.textContent = ''; el.classList.add('oculto'); }
  }
  function amigable(msg) {
    if (!msg) return 'Algo salió mal. Inténtalo de nuevo.';
    if (msg === 'One or more validation errors occurred.') return 'Uno o más datos ingresados son incorrectos. Revisa los campos.';
    if (msg.length > 300) return 'El servidor respondió con un error. Inténtalo de nuevo.';
    return msg;
  }

  /* ---------------- API ---------------- */
  async function api(ruta, opciones) {
    opciones = opciones || {};
    var headers = { 'Content-Type': 'application/json' };
    var res;
    try {
      res = await fetch(ruta, {
        method: opciones.method || 'GET',
        headers: headers,
        credentials: 'same-origin',
        body: opciones.body ? JSON.stringify(opciones.body) : undefined
      });
    } catch (e) {
      throw new Error('No pudimos conectarnos al servidor. Revisa tu conexión e inténtalo de nuevo.');
    }
    if (res.status === 401) {
      cerrarSesion(true);
      throw new Error('Tu sesión venció. Inicia sesión de nuevo.');
    }
    var texto = await res.text();
    var datos = null;
    if (texto) { try { datos = JSON.parse(texto); } catch (e) { datos = texto; } }
    if (!res.ok) {
      var msg = '';
      if (typeof datos === 'string') {
        msg = datos;
      } else if (datos && datos.errors && typeof datos.errors === 'object') {
        var errList = [];
        Object.keys(datos.errors).forEach(function (campo) {
          var val = datos.errors[campo];
          if (Array.isArray(val)) {
            val.forEach(function (m) { if (m) errList.push(m); });
          } else if (typeof val === 'string') {
            errList.push(val);
          }
        });
        if (errList.length > 0) msg = errList.join(' ');
      }
      if (!msg && datos) {
        msg = datos.mensaje || datos.message || datos.title;
      }
      if (!msg) {
        msg = 'Error ' + res.status;
      }
      // Se guarda el código de error de la API (ej.
      // CORREO_NO_VERIFICADO) y el status en el Error, para que
      // quien llama pueda reaccionar según el caso.
      var err = new Error(amigable(msg));
      err.codigo = datos && datos.codigo;
      err.status = res.status;
      err.datos = datos;
      throw err;
    }
    return datos;
  }

  /* ---------------- Tiempo real (SignalR) ---------------- */
  // El cliente SignalR viene del CDN (ver index.html). Si el CDN está
  // bloqueado o no hay red, la app sigue funcionando: el chat hace
  // polling cada 15 s y el estado se muestra en el header del chat.
  var HUB_URL = '/hubs/cardi-raite';
  function haySignalR() { return typeof window.signalR !== 'undefined' && !!window.signalR; }

  function actualizarEstadoChat() {
    var texto = $('chat-estado-texto');
    if (!texto) return;
    // El estado es el real de SignalR; el grupo es el del viaje abierto.
    // El número de alumnos solo se muestra cuando lo conocemos de verdad
    // (conductor: lista de pasajeros; pasajero: participantes del chat).
    var grupo = state.chatViajeId ? ' · Grupo del viaje' + (state.chatParticipantes ? ' (' + state.chatParticipantes + ' alumnos)' : '') : '';
    var textos = {
      conectado: 'En línea' + grupo + ' · los mensajes llegan al instante',
      conectando: 'Conectando…' + grupo,
      desconectado: 'Sin conexión' + grupo + ' — actualizando cada 15 s'
    };
    texto.textContent = textos[state.signalR.estado] || textos.desconectado;
    var punto = document.querySelector('#chat-estado .punto-estado');
    if (punto) punto.className = 'punto-estado ' + (state.signalR.estado === 'conectado' ? 'verde' : state.signalR.estado === 'conectando' ? 'ambar' : 'gris');
  }

  async function conectarSignalR() {
    if (!haySignalR() || state.signalR.conexion) { actualizarEstadoChat(); return; }
    if (!state.usuario) return;
    state.signalR.estado = 'conectando';
    actualizarEstadoChat();
    var conexion = new signalR.HubConnectionBuilder()
      .withUrl(HUB_URL, { withCredentials: true })
      .withAutomaticReconnect([0, 2000, 5000, 10000, 30000])
      .build();
    state.signalR.conexion = conexion;
    conexion.on('MensajeNuevo', alRecibirMensaje);
    conexion.on('NotificacionNueva', alRecibirNotificacion);
    conexion.on('ReservaNueva', alRecibirReserva);
    conexion.on('ReservaActualizada', alRecibirReserva);
    conexion.on('ViajeActualizado', alRecibirViajeActualizado);
    conexion.onreconnecting(function () { state.signalR.estado = 'conectando'; actualizarEstadoChat(); });
    conexion.onreconnected(function () {
      state.signalR.estado = 'conectado';
      actualizarEstadoChat();
      if (state.chatViajeId) unirseGrupoViaje(state.chatViajeId);
      if ($('vista-chat').classList.contains('activa')) cargarChat();
    });
    conexion.onclose(function () { state.signalR.estado = 'desconectado'; actualizarEstadoChat(); });
    try {
      await conexion.start();
      state.signalR.estado = 'conectado';
      if (state.chatViajeId) unirseGrupoViaje(state.chatViajeId);
    } catch (e) {
      state.signalR.estado = 'desconectado';
      state.signalR.conexion = null;
    }
    actualizarEstadoChat();
  }

  function desconectarSignalR() {
    if (state.signalR.conexion) {
      try { state.signalR.conexion.stop(); } catch (e) { /* ya estaba cerrada */ }
      state.signalR.conexion = null;
    }
    state.signalR.estado = 'desconectado';
    actualizarEstadoChat();
  }

  async function unirseGrupoViaje(viajeId) {
    var c = state.signalR.conexion;
    if (!c || c.state !== 'Connected') return;
    try { await c.invoke('UnirseViaje', Number(viajeId)); } catch (e) { /* sin permiso o sin red: el polling cubre */ }
  }
  async function salirGrupoViaje(viajeId) {
    var c = state.signalR.conexion;
    if (!c || c.state !== 'Connected') return;
    try { await c.invoke('SalirViaje', Number(viajeId)); } catch (e) { /* no pasa nada */ }
  }

  function alRecibirMensaje(m) {
    if (!m) return;
    var esMiChat = state.chatViajeId === Number(m.viajeId) && $('vista-chat').classList.contains('activa');
    if (esMiChat) {
      agregarMensajeChat(m);
    } else {
      marcarNoLeido(m.viajeId);
      toast('Nuevo mensaje de ' + (m.remitenteNombre || 'un compañero') + ' en tu viaje', m.viajeId);
    }
  }
  function alRecibirNotificacion(n) {
    if (!n) return;
    toast((n.titulo || 'Aviso') + ': ' + (n.mensaje || ''), n.viajeId);
    actualizarBadge();
  }
  function alRecibirReserva(r) {
    if (!r) return;
    var texto = r.estado === 'Solicitada' ? 'Nueva solicitud de reserva en tu viaje'
      : r.estado === 'Activa' ? 'Tu reserva fue confirmada'
      : r.estado === 'Rechazada' ? 'Tu solicitud de reserva fue rechazada'
      : r.estado === 'Cancelada' ? 'Una reserva fue cancelada' : 'Tu reserva cambió';
    toast(texto, r.viajeId);
    actualizarBadge();
    if ($('vista-misviajes').classList.contains('activa')) cargarMisViajes();
    else if (state.detalleViajeId === Number(r.viajeId) && $('vista-detalle').classList.contains('activa')) abrirDetalle(r.viajeId);
  }
  function alRecibirViajeActualizado(v) {
    if (!v) return;
    if (state.detalleViajeId === Number(v.id) && $('vista-detalle').classList.contains('activa')) {
      abrirDetalle(v.id);
      toast('Tu viaje cambió. Revisa los nuevos datos.');
    } else if ($('vista-misviajes').classList.contains('activa')) {
      cargarMisViajes();
    }
  }

  /* ---------------- Navegación ---------------- */
  var VISTAS_NAV = ['buscar', 'publicar', 'misviajes', 'mensajes', 'perfil'];
  function mostrarVista(nombre) {
    // El administrador tiene una experiencia separada: no puede navegar
    // accidentalmente a funciones de alumno aunque intente abrirlas por URL.
    if (esAdmin() && nombre !== 'admin' && nombre !== 'auth') nombre = 'admin';
    if (state.chatTimer) { clearInterval(state.chatTimer); state.chatTimer = null; }
    if (nombre !== 'chat' && state.chatViajeId) salirGrupoViaje(state.chatViajeId);
    // En login/registro no hay cabecera ni navegación inferior (Stitch).
    document.body.classList.toggle('en-auth', nombre === 'auth');
    $$('.vista').forEach(function (v) { v.classList.remove('activa'); });
    var vista = $('vista-' + nombre);
    if (vista) vista.classList.add('activa');
    $$('#nav-inferior button').forEach(function (b) {
      b.classList.toggle('activo', b.dataset.vista === nombre);
    });
    window.scrollTo({ top: 0 });
    if (nombre === 'buscar') {
      // Saludo con el nombre real del alumno.
      var saludo = $('buscar-saludo');
      if (saludo && state.usuario && state.usuario.nombreCompleto) {
        saludo.textContent = '¡Hola, ' + state.usuario.nombreCompleto.split(' ')[0] + '!';
      }
      cargarFavoritas();
    }
    if (nombre === 'publicar') prepararPublicar();
    if (nombre === 'misviajes') cargarMisViajes();
    if (nombre === 'mensajes') cargarConversaciones();
    if (nombre === 'perfil') cargarPerfil();
    if (nombre === 'admin') cargarAdmin();
    if (nombre === 'notificaciones') cargarNotificaciones();
  }

  /* ---------------- Sesión / Auth ---------------- */
  function guardarSesion(auth) {
    state.usuario = {
      usuarioId: auth.usuarioId,
      nombreCompleto: auth.nombreCompleto,
      correoInstitucional: auth.correoInstitucional,
      rol: auth.rol,
      estadoConductor: auth.estadoConductor
    };
    localStorage.setItem('cr_usuario', JSON.stringify(state.usuario));
    $('btn-notificaciones').classList.remove('oculto');
    actualizarAvatarHeader(state.usuario.nombreCompleto, null);
    actualizarBadge();
    actualizarBadgeMensajes();
    conectarSignalR();
    aplicarModoAdministrador();
  }
  function cerrarSesion(expiro) {
    desconectarSignalR();
    fetch('/api/auth/logout', { method: 'POST', credentials: 'same-origin' }).catch(function () { /* sin conexión */ });
    localStorage.removeItem('cr_usuario');
    state.usuario = null;
    state.noLeidos = {};
    guardarNoLeidos();
    actualizarBadgeMensajes();
    state.misVehiculos = [];
    state.misReservas = [];
    state.misViajes = [];
    $('btn-notificaciones').classList.add('oculto');
    $('notif-badge').classList.add('oculto');
    actualizarAvatarHeader('', null);
    mostrarVista('auth');
    if (expiro) mostrarMensaje('error', 'Tu sesión venció. Inicia sesión de nuevo.');
  }
  function esAdmin() { return state.usuario && Number(state.usuario.rol) === 2; }
  function aplicarModoAdministrador() {
    var admin = !!esAdmin();
    var nav = $('nav-inferior');
    if (nav) nav.classList.toggle('oculto', admin);
    var notificaciones = $('btn-notificaciones');
    if (notificaciones) notificaciones.classList.toggle('oculto', admin);
    var salirAdmin = $('btn-salir-admin');
    if (salirAdmin) salirAdmin.classList.toggle('oculto', !admin);
  }

  function cambiarTabAuth(mostrarRegistro) {
    $('form-login').classList.toggle('oculto', mostrarRegistro);
    $('form-registro').classList.toggle('oculto', !mostrarRegistro);
    // Al cambiar de pestaña se sale de la pantalla de verificación.
    $('form-verificacion').classList.add('oculto');
    $('auth-tabs').classList.remove('oculto');
    $('btn-tab-login').className = mostrarRegistro ? 'boton-fantasma' : 'boton-secundario';
    $('btn-tab-registro').className = mostrarRegistro ? 'boton-secundario' : 'boton-fantasma';
    $('auth-cambio').classList.toggle('oculto', mostrarRegistro);
  }

  /* ---------------- Verificación de correo (Fase 1) ---------------- */
  // Muestra la pantalla del código de 6 dígitos para el correo dado.
  // Se llega aquí tras registrarse o cuando el login responde 403
  // CORREO_NO_VERIFICADO. El reenvío empieza con la cuenta atrás
  // de 60 s, porque el código se acaba de enviar.
  function mostrarVerificacion(correo) {
    state.verif.correo = correo;
    $('form-login').classList.add('oculto');
    $('form-registro').classList.add('oculto');
    $('auth-tabs').classList.add('oculto');
    $('auth-cambio').classList.add('oculto');
    $('form-verificacion').classList.remove('oculto');
    $('verif-correo').textContent = correo;
    $('verif-codigo').value = '';
    mostrarErrorCampo('verif-error', '');
    iniciarCuentaAtrasReenvio(60);
    $('verif-codigo').focus();
  }

  // Cuenta atrás del botón "Reenviar código": deshabilitado mientras
  // queden segundos y con el texto "Reenviar en N s".
  function iniciarCuentaAtrasReenvio(segundos) {
    var btn = $('btn-reenviar-codigo');
    if (state.verif.timer) { clearInterval(state.verif.timer); state.verif.timer = null; }
    var restantes = segundos;
    btn.disabled = true;
    btn.textContent = 'Reenviar en ' + restantes + ' s';
    state.verif.timer = setInterval(function () {
      restantes--;
      if (restantes <= 0) {
        clearInterval(state.verif.timer);
        state.verif.timer = null;
        btn.disabled = false;
        btn.textContent = 'Reenviar código';
      } else {
        btn.textContent = 'Reenviar en ' + restantes + ' s';
      }
    }, 1000);
  }

  async function verificarCodigo(codigo, boton) {
    boton.disabled = true;
    try {
      var auth = await api('/api/auth/verificar-correo', {
        method: 'POST',
        body: { correoInstitucional: state.verif.correo, codigo: codigo }
      });
      if (state.verif.timer) { clearInterval(state.verif.timer); state.verif.timer = null; }
      guardarSesion(auth);
      mostrarMensaje('exito', 'Correo verificado. Bienvenido a Cardi Raite, ' + auth.nombreCompleto.split(' ')[0] + '.');
      mostrarVista('buscar');
    } catch (e) {
      mostrarErrorCampo('verif-error', e.message);
    } finally {
      boton.disabled = false;
    }
  }

  async function reenviarCodigo(boton) {
    boton.disabled = true;
    try {
      var resp = await api('/api/auth/reenviar-codigo', {
        method: 'POST',
        body: { correoInstitucional: state.verif.correo }
      });
      mostrarErrorCampo('verif-error', '');
      mostrarMensaje('exito', resp.mensaje || 'Te enviamos un código nuevo.');
      iniciarCuentaAtrasReenvio(60);
    } catch (e) {
      mostrarErrorCampo('verif-error', e.message);
      // Si el servidor dice 429 con segundos restantes, se respeta
      // su cuenta atrás en vez de la de 60 s.
      var seg = e.datos && e.datos.segundosRestantes;
      if (e.status === 429 && seg) iniciarCuentaAtrasReenvio(Number(seg));
      else boton.disabled = false;
    }
  }

  async function iniciarSesion(correo, password, boton) {
    boton.disabled = true;
    try {
      var auth = await api('/api/auth/login', {
        method: 'POST',
        body: { correoInstitucional: correo, password: password }
      });
      guardarSesion(auth);
      mostrarMensaje('exito', 'Hola de nuevo, ' + auth.nombreCompleto.split(' ')[0] + '.');
      mostrarVista('buscar');
    } catch (e) {
      // Fase 1: la contraseña era correcta pero el correo no está
      // verificado. Se abre la pantalla del código para ese correo.
      if (e.codigo === 'CORREO_NO_VERIFICADO') {
        mostrarVerificacion(correo);
        mostrarMensaje('info', e.message);
      } else {
        mostrarErrorCampo('login-error', e.message);
      }
    } finally {
      boton.disabled = false;
    }
  }

  async function registrarse(datos, boton) {
    boton.disabled = true;
    try {
      // Fase 1: el registro ya NO devuelve token. Devuelve
      // { mensaje, correoInstitucional, requiereVerificacion: true }
      // y la app abre la pantalla del código de verificación.
      var resp = await api('/api/auth/registro', { method: 'POST', body: datos });
      mostrarVerificacion(resp.correoInstitucional || datos.correoInstitucional);
      mostrarMensaje('exito', resp.mensaje || 'Te enviamos un código de 6 dígitos a tu correo institucional.');
    } catch (e) {
      mostrarErrorCampo('registro-error', e.message);
    } finally {
      boton.disabled = false;
    }
  }

  /* ---------------- Notificaciones (badge) ---------------- */
  async function actualizarBadge() {
    if (!state.usuario) return;
    try {
      var d = await api('/api/notificaciones/no-leidas');
      var n = Number((d && d.cantidad) || 0);
      var badge = $('notif-badge');
      badge.textContent = n > 99 ? '99+' : String(n);
      badge.classList.toggle('oculto', n === 0);
    } catch (e) { /* sin conexión: el badge simplemente no se actualiza */ }
  }

  async function cargarNotificaciones() {
    var cont = $('lista-notificaciones');
    cont.innerHTML = '<p class="cargando">Cargando tus avisos…</p>';
    try {
      var lista = await api('/api/notificaciones');
      if (!lista.length) {
        cont.innerHTML = '<div class="vacio"><p class="vacio-titulo">No tienes avisos todavía</p><p>Cuando un conductor acepte tu reserva o te llegue una solicitud, aparecerá aquí.</p></div>';
        return;
      }
      cont.innerHTML = lista.map(function (n) {
        return '<button type="button" class="notif ' + (n.leida ? 'leida' : 'no-leida') + '" data-accion="abrir-notif" data-id="' + n.id + '" data-viaje="' + (n.viajeId || '') + '">' +
          '<span class="punto-notif" aria-hidden="true"></span>' +
          '<span><span>' + esc(n.titulo) + '</span><br><small>' + esc(n.mensaje) + '</small><br><small>' + fmtFechaHora(n.fecha) + '</small></span>' +
          '</button>';
      }).join('');
      actualizarBadge();
    } catch (e) {
      cont.innerHTML = '<p class="campo-error">' + esc(e.message) + '</p>';
    }
  }

  /* ---------------- Buscar / Resultados ---------------- */
  function normalizarBusqueda(datos) {
    // La API devuelve lista directa sin paginación, o { total, pagina, tamanoPagina, viajes } con paginación.
    if (Array.isArray(datos)) return { viajes: datos, total: datos.length, paginado: false };
    if (datos && Array.isArray(datos.viajes)) return { viajes: datos.viajes, total: datos.total || datos.viajes.length, paginado: true };
    return { viajes: [], total: 0, paginado: false };
  }

  function tarjetaViaje(v) {
    var quedan = Number(v.lugaresDisponibles || 0);
    var total = Number(v.lugaresTotales || 0);
    var casiLleno = quedan === 1;
    return '<article class="tarjeta viaje-card" data-accion="ver-viaje" data-id="' + v.id + '" tabindex="0" role="button" aria-label="Ver viaje de ' + esc(v.origen) + ' a ' + esc(v.destino) + '">' +
      '<div class="viaje-top">' +
        '<div class="viaje-hora"><div class="hora">' + fmtHora(v.fechaHoraSalida) + '</div><div class="fecha-corta">' + fmtFecha(v.fechaHoraSalida) + '</div></div>' +
        '<div class="viaje-ruta"><div class="ruta-linea">' +
          '<div class="ruta-punto"><span class="punto" aria-hidden="true"></span><span><span class="ruta-etiqueta">Salida</span><span class="ciudad">' + esc(v.origen) + '</span></span></div>' +
          '<div class="ruta-conector" aria-hidden="true"></div>' +
          '<div class="ruta-punto destino"><span class="punto" aria-hidden="true"></span><span><span class="ruta-etiqueta">Destino</span><span class="ciudad">' + esc(v.destino) + '</span></span></div>' +
        '</div></div>' +
        '<div class="viaje-precio"><div class="precio">' + fmtDinero(v.aportacion) + ' MXN</div><div class="por-asiento">por lugar</div></div>' +
      '</div>' +
      '<div class="viaje-meta">' +
        '<span class="conductor-mini">' + avatarHtml(v.conductorNombre, v.conductorFotoUrl, false) +
        '<button type="button" class="boton-fantasma btn-pequeno" style="border:none;padding:0;margin:0;min-height:44px;font-weight:700" data-accion="ver-perfil" data-id="' + v.conductorId + '">' + esc(v.conductorNombre) + '</button></span>' +
        estrellasHtml(v.promedioConductor) +
        (v.vehiculoDescripcion ? '<span>🚗 ' + esc(v.vehiculoDescripcion) + '</span>' : '') +
        '<span>' + puntosLugares(total, quedan) + ' ' + (casiLleno ? '<span class="insignia ambar">¡Solo 1 lugar!</span>' : quedan + ' disponibles') + '</span>' +
        (v.tipo === 1 ? '<span class="insignia">Recurrente</span>' : '') +
        '<span class="boton-teal btn-pequeno" aria-hidden="true" style="margin-left:auto">Ver y reservar →</span>' +
      '</div>' +
    '</article>';
  }

  async function ejecutarBusqueda() {
    var b = state.busqueda;
    var params = new URLSearchParams();
    if (b.destino) params.set('destino', b.destino);
    if (b.origen) params.set('origen', b.origen);
    if (b.fecha) params.set('fecha', b.fecha);
    if (b.minLugares) params.set('minLugares', b.minLugares);
    if (b.ordenar) params.set('ordenar', b.ordenar);
    if (b.aportacionMax) params.set('aportacionMax', b.aportacionMax);
    if (b.soloVerificados) params.set('soloVerificados', 'true');
    if (b.horaDesde) params.set('horaDesde', b.horaDesde);
    if (b.horaHasta) params.set('horaHasta', b.horaHasta);
    // La API siempre devuelve una página acotada; evita respuestas enormes
    // cuando hay muchos viajes publicados.
    params.set('pagina', '1');
    params.set('tamanoPagina', '50');
    $('resultados-cargando').classList.remove('oculto');
    $('lista-viajes').innerHTML =
      '<div class="tarjeta skeleton" style="min-height:120px;margin-bottom:12px;opacity:0.7"></div>' +
      '<div class="tarjeta skeleton" style="min-height:120px;margin-bottom:12px;opacity:0.4"></div>';
    $('resultados-vacio').classList.add('oculto');
    try {
      var datos = await api('/api/viajes/buscar?' + params.toString());
      var norm = normalizarBusqueda(datos);
      state.resultados = norm.viajes;
      $('resultados-cargando').classList.add('oculto');
      var resumen = norm.total + ' viaje' + (norm.total === 1 ? '' : 's');
      if (b.origen || b.destino) resumen += ' · ' + (b.origen || '…') + ' → ' + (b.destino || '…');
      if (b.fecha) resumen += ' · ' + fmtFechaLarga(b.fecha + 'T12:00:00');
      // Conductores con viajes en estos resultados (conductores activos).
      var conductores = {};
      norm.viajes.forEach(function (x) { conductores[x.conductorId] = true; });
      var nCond = Object.keys(conductores).length;
      if (nCond) resumen += ' · ' + nCond + ' conductor' + (nCond === 1 ? '' : 'es') + ' activo' + (nCond === 1 ? '' : 's');
      $('resultados-resumen').textContent = resumen;
      if (!norm.viajes.length) {
        $('resultados-vacio').classList.remove('oculto');
        return;
      }
      $('lista-viajes').innerHTML = norm.viajes.map(tarjetaViaje).join('');
    } catch (e) {
      $('resultados-cargando').classList.add('oculto');
      mostrarMensaje('error', e.message);
    }
  }

  /* ---------------- Rutas favoritas ---------------- */
  async function cargarFavoritas() {
    var cont = $('lista-favoritas');
    try {
      var lista = await api('/api/rutas-favoritas');
      if (!lista.length) {
        cont.innerHTML = '<p class="ayuda">Aún no tienes rutas guardadas. Busca una ruta y toca la estrellita para guardarla.</p>';
      } else {
        cont.innerHTML = lista.map(function (r) {
          return '<div class="fila" style="margin-bottom:8px">' +
            '<button type="button" class="chip chip-favorita" data-accion="usar-favorita" data-origen="' + esc(r.origen) + '" data-destino="' + esc(r.destino) + '">' + esc(r.origen) + ' → ' + esc(r.destino) + '</button>' +
            '<button type="button" class="boton-fantasma btn-pequeno" data-accion="quitar-favorita" data-id="' + r.id + '" aria-label="Quitar ruta favorita ' + esc(r.origen) + ' a ' + esc(r.destino) + '">Quitar</button>' +
          '</div>';
        }).join('');
      }
      var actual = $('buscar-origen').value.trim() && $('buscar-destino').value.trim()
        ? lista.some(function (r) {
            return r.origen.toLowerCase() === $('buscar-origen').value.trim().toLowerCase() &&
              r.destino.toLowerCase() === $('buscar-destino').value.trim().toLowerCase();
          })
        : false;
      $('btn-guardar-ruta').classList.toggle('guardada', actual);
      $('btn-guardar-ruta').textContent = actual ? '★' : '☆';
    } catch (e) {
      cont.innerHTML = '<p class="campo-error">' + esc(e.message) + '</p>';
    }
  }

  async function guardarRutaFavorita() {
    var origen = $('buscar-origen').value.trim();
    var destino = $('buscar-destino').value.trim();
    if (!origen || !destino) { mostrarMensaje('error', 'Escribe primero un origen y un destino para guardar la ruta.'); return; }
    if (origen.toLowerCase() === destino.toLowerCase()) { mostrarMensaje('error', 'El origen y el destino no pueden ser iguales.'); return; }
    try {
      await api('/api/rutas-favoritas', { method: 'POST', body: { origen: origen, destino: destino } });
      mostrarMensaje('exito', 'Ruta guardada en tus favoritas.');
      cargarFavoritas();
    } catch (e) { mostrarMensaje('error', e.message); }
  }

  /* ---------------- Detalle de viaje ---------------- */
  function htmlVerificaciones(v) {
    if (!v) return '';
    function li(ok, texto) {
      return '<li><span class="' + (ok ? 'si' : 'no') + '">' + (ok ? '✓ ' : '○ ') + '</span>' + texto + '</li>';
    }
    return '<ul class="lista-verificaciones">' +
      li(v.correoInstitucional, 'Correo institucional UTTT') +
      li(v.licencia, 'Licencia vigente registrada') +
      li(v.pase, 'Pase de estacionamiento UTTT') +
      li(v.conductorAprobado, 'Conductor aprobado por la universidad') +
    '</ul>';
  }

  function htmlResenas(resenas) {
    if (!resenas || !resenas.length) return '<p class="ayuda">Este conductor aún no tiene reseñas.</p>';
    return resenas.map(function (r) {
      return '<div class="resena"><div><span class="resena-autor">' + esc(r.nombreCalificador) + '</span> ' + estrellasHtml(r.puntuacion) + '</div>' +
        (r.comentario ? '<p>' + esc(r.comentario) + '</p>' : '') +
        '<span class="resena-fecha">' + fmtFecha(r.fecha) + '</span></div>';
    }).join('');
  }

  function htmlAsientos(detalle) {
    var viaje = detalle.viaje;
    var total = Number(viaje.lugaresTotales || 0);
    var disp = Number(viaje.lugaresDisponibles || 0);
    var ocupados = Math.max(0, total - disp);
    var html = '<div class="asientos" role="group" aria-label="Elige tus lugares">';
    // Fila delantera: volante (chofer) + primer asiento de pasajero.
    html += '<div class="fila-asientos"><span class="asiento-wrap"><button type="button" class="asiento volante" disabled aria-label="Volante del conductor">—</button><span class="asiento-etiqueta">Chofer</span></span>';
    if (total >= 1) html += asientoBtn(0, ocupados);
    html += '</div>';
    if (total > 1) {
      html += '<div class="fila-asientos">';
      for (var i = 1; i < total; i++) html += asientoBtn(i, ocupados);
      html += '</div>';
    }
    html += '<p class="ayuda">Toca los asientos azules para elegirlos. Los grises ya están ocupados.</p></div>';
    html += '<div class="total-linea"><span>Total a pagar al abordar · <span id="detalle-num-lugares">' + state.asientosElegidos + '</span> lugar(es)</span><span id="detalle-total">' + fmtDinero(viaje.aportacion * state.asientosElegidos) + ' MXN</span></div>';
    return html;
    function asientoBtn(i, ocupadosCount) {
      if (i < ocupadosCount) return '<span class="asiento-wrap"><button type="button" class="asiento ocupado" disabled aria-label="Asiento ocupado">' + (i + 1) + '</button><span class="asiento-etiqueta">Ocupado</span></span>';
      // El primer asiento libre se preselecciona; los demás se suman al tocarlos.
      var seleccionado = (i - ocupadosCount) < state.asientosElegidos;
      var etiqueta = seleccionado ? 'Tú' : String(i + 1);
      return '<span class="asiento-wrap"><button type="button" class="asiento' + (seleccionado ? ' seleccionado' : '') + '" data-accion="asiento" data-indice="' + i + '" aria-pressed="' + seleccionado + '" aria-label="Asiento ' + (i + 1) + '">' + (i + 1) + '</button><span class="asiento-etiqueta">' + etiqueta + '</span></span>';
    }
  }

  function renderDetalle() {
    var d = state.detalle;
    if (!d) return;
    var viaje = d.viaje, cond = d.conductor, veh = d.vehiculo;
    var soyConductor = state.usuario && Number(state.usuario.usuarioId) === Number(cond.id);
    var miReserva = d.miReserva; // { id, estado, cantidadLugares } o null
    var estadoReserva = miReserva ? Number(miReserva.estado) : null; // 3 Solicitada, 0 Activa
    var ocupados = Math.max(0, Number(viaje.lugaresTotales) - Number(viaje.lugaresDisponibles));
    var html = '';

    // Insignia de ruta activa + fecha (la duración no la conoce la app).
    html += '<p><span class="pildora pildora-amarilla">Ruta activa UTTT</span> <span class="pildora pildora-azul">' + fmtFecha(viaje.fechaHoraSalida) + '</span></p>';

    html += '<div class="tarjeta"><div class="viaje-top">' +
      '<div class="viaje-hora"><div class="hora">' + fmtHora(viaje.fechaHoraSalida) + '</div><div class="fecha-corta">' + fmtFecha(viaje.fechaHoraSalida) + '</div></div>' +
      '<div class="viaje-ruta"><div class="ruta-linea">' +
        '<div class="ruta-punto"><span class="punto" aria-hidden="true"></span><span><span class="ruta-etiqueta">Punto de encuentro</span><span class="ciudad">' + esc(viaje.origen) + '</span></span></div>' +
        '<div class="ruta-conector" aria-hidden="true"></div>' +
        '<div class="ruta-punto destino"><span class="punto" aria-hidden="true"></span><span><span class="ruta-etiqueta">Destino campus</span><span class="ciudad">' + esc(viaje.destino) + '</span></span></div>' +
      '</div><p class="ayuda" style="margin-top:8px">' + fmtFechaLarga(viaje.fechaHoraSalida) + (viaje.tipo === 1 ? ' · Viaje recurrente' : '') + '</p></div>' +
      '<div class="viaje-precio"><div class="precio">' + fmtDinero(viaje.aportacion) + ' MXN</div><div class="por-asiento">por asiento</div></div>' +
    '</div>' +
    '<div class="detalle-resumen-fila"><div><span class="etiqueta">Hora de salida</span><span class="valor">' + fmtHora(viaje.fechaHoraSalida) + '</span></div>' +
    '<div><span class="etiqueta">Aporte por asiento</span><span class="valor">' + fmtDinero(viaje.aportacion) + ' MXN</span></div></div>' +
    '<div class="viaje-meta"><span>' + puntosLugares(viaje.lugaresTotales, viaje.lugaresDisponibles) + ' quedan ' + viaje.lugaresDisponibles + ' de ' + viaje.lugaresTotales + ' lugares</span>' +
    '<span class="insignia ' + (viaje.estado === 0 ? '' : 'gris') + '">' + (ESTADO_VIAJE[viaje.estado] || 'Publicado') + '</span>' +
    '<span>Pasajeros confirmados: ' + ocupados + ' de ' + viaje.lugaresTotales + ' ocupados</span></div></div>';

    html += '<div class="franja-credencial-conductor"><span>CREDENCIAL DEL CONDUCTOR</span><span>' + (cond.matricula ? 'MATRÍCULA: ' + esc(cond.matricula) : 'Cuenta institucional @uttt.edu.mx') + '</span></div>';
    html += '<div class="tarjeta detalle-seccion"><h3>' + (soyConductor ? 'Conductor (tú)' : 'Tu conductor') + '</h3>' +
      '<div class="conductor-mini">' + avatarHtml(cond.nombre, cond.fotoPerfilUrl, true) +
      '<span><button type="button" class="boton-fantasma btn-pequeno" style="border:none;padding:0;margin:0;min-height:44px;font-size:1.05rem" data-accion="ver-perfil" data-id="' + cond.id + '">' + esc(cond.nombre) + '</button>' + (cond.carrera ? '<br><small>' + esc(cond.carrera) + '</small>' : '') + '<br>' +
      estrellasHtml(cond.promedio) + ' · ' + cond.totalResenas + ' reseña(s) · ' + cond.totalViajesComoConductor + ' viaje(s) como conductor</span></div>' +
      (cond.verificaciones && cond.verificaciones.conductorAprobado ? '<p style="margin-top:10px"><span class="insignia">✓ Conductor verificado</span></p>' : '') +
      '<p class="ayuda" style="margin-top:8px">Identidad verificada con correo institucional UTTT.</p>' +
      htmlVerificaciones(cond.verificaciones) +
      (cond.telefono ? '<p style="margin-top:10px"><strong>Teléfono del conductor:</strong> <a href="tel:' + esc(cond.telefono) + '">' + esc(cond.telefono) + '</a></p><p class="ayuda">' + (soyConductor ? 'Visible para pasajeros con reserva confirmada.' : 'Solo lo ves tú porque tu reserva está confirmada.') + '</p>' : '') +
      (!soyConductor ? '<div class="fila"><button type="button" class="boton-fantasma btn-pequeno" data-accion="reportar" data-id="' + cond.id + '" data-viaje="' + viaje.id + '">Reportar a este conductor</button></div>' : '') +
    '</div>';

    // Vehículo
    if (veh) {
      html += '<div class="tarjeta detalle-seccion"><h3>Vehículo</h3><div class="vehiculo-linea">' +
        '<svg width="34" height="34" viewBox="0 0 24 24" fill="none" stroke="#0B3D66" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M5 11 6.5 6.5A2 2 0 0 1 8.4 5h7.2a2 2 0 0 1 1.9 1.5L19 11"/><path d="M3 16v-2a2 2 0 0 1 2-2h14a2 2 0 0 1 2 2v2"/><circle cx="7.5" cy="16.5" r="1.8"/><circle cx="16.5" cy="16.5" r="1.8"/><path d="M9.3 16.5h5.4"/></svg>' +
        '<span><strong>' + esc(veh.marca) + ' ' + esc(veh.modelo) + ' ' + esc(veh.anio) + '</strong><br><small>' + esc(veh.color) + ' · Placas ' + esc(veh.placas) + '</small></span></div>' +
        (cond.verificaciones && cond.verificaciones.pase ? '<p style="margin-top:10px"><span class="insignia">Pase UTTT registrado</span></p>' : '') +
      '</div>';
    }

    // Reserva / solicitud
    html += '<div class="tarjeta detalle-seccion"><h3>Tu lugar</h3>';
    if (soyConductor) {
      html += '<p>Este viaje lo publicaste tú.</p>' +
        '<div class="fila">' +
        ((viaje.estado === 0 && esFuturo(viaje.fechaHoraSalida)) ? '<button type="button" class="boton-teal" data-accion="editar-viaje" data-id="' + viaje.id + '">Editar viaje</button>' : '') +
        '<button type="button" class="boton-secundario" data-accion="compartir-viaje" data-id="' + viaje.id + '">Compartir viaje</button>' +
        '<button type="button" class="boton-fantasma" data-accion="abrir-chat" data-id="' + viaje.id + '">Chat del viaje</button>' +
        '<button type="button" class="boton-fantasma" data-accion="ir-misviajes">Verlo en Mis viajes</button></div>';
    } else if (estadoReserva === 3) {
      html += '<p><span class="insignia ambar">Solicitud enviada</span></p><p>Pediste ' + miReserva.cantidadLugares + ' lugar(es). El conductor debe confirmar tu solicitud; te avisaremos cuando lo haga.</p>' +
        '<div class="fila"><button type="button" class="boton-teal" data-accion="abrir-chat" data-id="' + viaje.id + '">Contactar</button>' +
        '<button type="button" class="boton-secundario" data-accion="compartir-viaje" data-id="' + viaje.id + '">Compartir</button>' +
        '<button type="button" class="boton-peligro" data-accion="cancelar-reserva" data-id="' + miReserva.id + '">Cancelar mi solicitud</button></div>';
    } else if (estadoReserva === 0) {
      html += '<p><span class="insignia">✓ Reserva confirmada</span></p><p>Tienes ' + miReserva.cantidadLugares + ' lugar(es) en este viaje. Total a pagar al abordar: ' + fmtDinero(viaje.aportacion * miReserva.cantidadLugares) + ' MXN.</p>' +
        '<div class="fila"><button type="button" class="boton-teal" data-accion="abrir-chat" data-id="' + viaje.id + '">Contactar</button>' +
        '<button type="button" class="boton-secundario" data-accion="compartir-viaje" data-id="' + viaje.id + '">Compartir</button>' +
        '<button type="button" class="boton-peligro" data-accion="cancelar-reserva" data-id="' + miReserva.id + '">Cancelar mi reserva</button></div>';
    } else if (viaje.estado !== 0 || viaje.lugaresDisponibles <= 0 || !esFuturo(viaje.fechaHoraSalida)) {
      html += '<p class="ayuda">Este viaje ya no acepta reservas.</p>';
    } else {
      state.asientosElegidos = 1;
      html += '<p>Lugares disponibles — ' + viaje.lugaresDisponibles + ' de ' + viaje.lugaresTotales + ' asientos libres. Tu solicitud aparta el lugar, pero el viaje queda firme cuando el conductor la confirma.</p>' +
        htmlAsientos(d) +
        '<button type="button" class="boton-principal" id="btn-solicitar" data-accion="solicitar" data-id="' + viaje.id + '">Solicitar 1 lugar (' + fmtDinero(viaje.aportacion) + ' MXN)</button>' +
        '<p class="ayuda">Pago directo en efectivo al subir al auto, sin comisiones.</p>' +
        '<div class="fila"><button type="button" class="boton-fantasma" data-accion="compartir-viaje" data-id="' + viaje.id + '">Compartir</button></div>';
    }
    html += '</div>';

    // Mis pasajeros (solo el conductor los ve, como credenciales)
    if (soyConductor) {
      html += '<div class="tarjeta detalle-seccion"><h3>Mis pasajeros</h3><div id="pasajeros-contenido"><p class="cargando">Cargando tus pasajeros…</p></div></div>';
    }

    // Reseñas
    html += '<div class="tarjeta detalle-seccion"><h3>Reseñas del conductor</h3>' + htmlResenas(d.resenas) + '</div>';

    $('detalle-contenido').innerHTML = html;
    if (soyConductor) cargarPasajeros(viaje.id);
    // Sincroniza el texto del botón Solicitar con el asiento elegido.
    actualizarTotalDetalle();
  }

  // Lista de pasajeros de un viaje, como mini-credenciales.
  // Solo la ve el conductor dueño: incluye matrícula, carrera,
  // correo y teléfono (nunca salen en endpoints públicos).
  async function cargarPasajeros(viajeId) {
    var cont = $('pasajeros-contenido');
    if (!cont) return;
    try {
      var lista = await api('/api/viajes/' + viajeId + '/pasajeros');
      state.detallePasajeros = Array.isArray(lista) ? lista : [];
      if (!state.detallePasajeros.length) {
        cont.innerHTML = '<p class="ayuda">Aún no tienes pasajeros en este viaje. Compártelo para llenar tus lugares.</p>';
        return;
      }
      cont.innerHTML = state.detallePasajeros.map(htmlPasajeroCredencial).join('');
    } catch (e) {
      cont.innerHTML = '<p class="campo-error">' + esc(e.message) + '</p>';
    }
  }

  function htmlPasajeroCredencial(pas) {
    var e = Number(pas.estadoReserva);
    var clase = e === 0 ? '' : e === 3 ? 'ambar' : (e === 1 || e === 4) ? 'roja' : 'gris';
    return '<article class="pasajero-card">' +
      avatarHtml(pas.nombreCompleto, pas.fotoPerfilUrl, true) +
      '<div class="pasajero-datos">' +
        '<strong>' + esc(pas.nombreCompleto) + '</strong>' +
        '<span class="pasajero-matricula">' + esc(pas.matricula) + '</span>' +
        (pas.carrera ? '<span>' + esc(pas.carrera) + '</span>' : '') +
        '<span><a href="mailto:' + esc(pas.correoInstitucional) + '">' + esc(pas.correoInstitucional) + '</a></span>' +
        (pas.telefono ? '<span>Tel. <a href="tel:' + esc(pas.telefono) + '">' + esc(pas.telefono) + '</a></span>' : '') +
        '<span>' + pas.cantidadLugares + ' lugar(es) · Reservada el ' + fmtFecha(pas.fechaReserva) + '</span>' +
      '</div>' +
      '<span class="insignia ' + clase + '">' + (ESTADO_RESERVA[e] || '') + '</span>' +
    '</article>';
  }

  // Compartir un viaje: enlace con #viaje-{id} que abre el detalle.
  async function compartirViaje(viajeId) {
    var d = state.detalle && state.detalle.viaje;
    var url = location.origin + location.pathname + '#viaje-' + viajeId;
    var texto = d
      ? 'Viaje ' + d.origen + ' → ' + d.destino + ' · ' + fmtFechaHora(d.fechaHoraSalida) + ' · ' + fmtDinero(d.aportacion) + ' por asiento'
      : 'Viaje en Cardi Raite';
    if (navigator.share) {
      try { await navigator.share({ title: 'Cardi Raite · UTTT', text: texto, url: url }); return; }
      catch (e) { if (e && e.name === 'AbortError') return; }
    }
    try {
      await navigator.clipboard.writeText(url);
      mostrarMensaje('exito', 'Enlace copiado. Compártelo con tus compañeros.');
    } catch (e) {
      window.prompt('Copia el enlace del viaje:', url);
    }
  }

  // Editar viaje: abre el modal prellenado con los datos actuales.
  async function abrirModalEditarViaje(viajeId) {
    var v = null;
    if (state.detalle && state.detalle.viaje && Number(state.detalle.viaje.id) === Number(viajeId)) v = state.detalle.viaje;
    else if (state.misViajes) v = state.misViajes.find(function (x) { return Number(x.id) === Number(viajeId); });
    if (!v) {
      try { v = await api('/api/viajes/' + viajeId); }
      catch (e) { mostrarMensaje('error', e.message); return; }
    }
    var f = fechaDe(v.fechaHoraSalida);
    var fecha = f.getFullYear() + '-' + String(f.getMonth() + 1).padStart(2, '0') + '-' + String(f.getDate()).padStart(2, '0');
    var hora = String(f.getHours()).padStart(2, '0') + ':' + String(f.getMinutes()).padStart(2, '0');
    var ocupados = Math.max(0, Number(v.lugaresTotales) - Number(v.lugaresDisponibles));
    $('editar-viaje-id').value = v.id;
    $('editar-origen').value = v.origen;
    $('editar-destino').value = v.destino;
    $('editar-fecha').value = fecha;
    $('editar-hora').value = hora;
    $('editar-aportacion').value = v.aportacion;
    $('editar-lugares').value = v.lugaresTotales;
    $('editar-lugares-ocupados').textContent = ocupados > 0
      ? 'Ya hay ' + ocupados + ' lugar(es) ocupado(s): no puedes bajar de ' + ocupados + ' lugares.'
      : 'Aún no hay lugares ocupados en este viaje.';
    mostrarErrorCampo('editar-error', '');
    $('modal-editar-viaje').classList.remove('oculto');
  }

  async function guardarEdicionViaje(boton) {
    var id = Number($('editar-viaje-id').value);
    var origen = $('editar-origen').value.trim();
    var destino = $('editar-destino').value.trim();
    var fecha = $('editar-fecha').value;
    var hora = $('editar-hora').value;
    var aportacion = Number($('editar-aportacion').value);
    var lugares = Number($('editar-lugares').value);
    if (!origen || !destino) { mostrarErrorCampo('editar-error', 'Escribe el origen y el destino.'); return; }
    if (origen.toLowerCase() === destino.toLowerCase()) { mostrarErrorCampo('editar-error', 'El origen y el destino no pueden ser iguales.'); return; }
    if (!fecha || !hora) { mostrarErrorCampo('editar-error', 'Elige la fecha y la hora de salida.'); return; }
    if (new Date(fecha + 'T' + hora + ':00').getTime() <= Date.now()) { mostrarErrorCampo('editar-error', 'La fecha de salida debe ser en el futuro.'); return; }
    if (isNaN(aportacion) || aportacion < 0 || aportacion > 200) { mostrarErrorCampo('editar-error', 'La aportación debe estar entre $0 y $200 por pasajero.'); return; }
    if (!Number.isInteger(lugares) || lugares < 1 || lugares > 15) { mostrarErrorCampo('editar-error', 'Los lugares deben ser entre 1 y 15.'); return; }
    boton.disabled = true;
    try {
      var res = await api('/api/viajes/' + id, {
        method: 'PUT',
        body: { origen: origen, destino: destino, fechaHoraSalida: aISOlocal(fecha, hora), aportacion: aportacion, lugaresTotales: lugares }
      });
      $('modal-editar-viaje').classList.add('oculto');
      var aviso = res && Number(res.pasajerosAvisados) > 0
        ? ' Se avisó a ' + res.pasajerosAvisados + ' pasajero(s) confirmado(s) del cambio.'
        : '';
      mostrarMensaje('exito', 'Viaje actualizado.' + aviso);
      if ($('vista-detalle').classList.contains('activa')) abrirDetalle(id);
      else cargarMisViajes();
    } catch (e) {
      mostrarErrorCampo('editar-error', e.message);
    } finally {
      boton.disabled = false;
    }
  }

  async function abrirDetalle(id) {
    $('detalle-contenido').innerHTML = '<p class="cargando">Cargando el viaje…</p>';
    mostrarVista('detalle');
    try {
      var d = await api('/api/viajes/' + id + '/detalle');
      state.detalle = d;
      state.detalleViajeId = id;
      renderDetalle();
    } catch (e) {
      $('detalle-contenido').innerHTML = '<div class="tarjeta vacio"><p class="vacio-titulo">No pudimos cargar este viaje</p><p>' + esc(e.message) + '</p></div>';
    }
  }

  function actualizarTotalDetalle() {
    var num = $('detalle-num-lugares');
    var tot = $('detalle-total');
    if (!num || !tot || !state.detalle) return;
    num.textContent = String(state.asientosElegidos);
    tot.textContent = fmtDinero(state.detalle.viaje.aportacion * state.asientosElegidos) + ' MXN';
    var btn = $('btn-solicitar');
    if (btn) btn.textContent = 'Solicitar ' + state.asientosElegidos + ' lugar' + (state.asientosElegidos === 1 ? '' : 'es') + ' (' + fmtDinero(state.detalle.viaje.aportacion * state.asientosElegidos) + ' MXN)';
    // Las etiquetas de los asientos libres dicen "Tú" en los elegidos.
    $$('.asiento[data-indice]').forEach(function (b) {
      var etiqueta = b.parentNode && b.parentNode.querySelector('.asiento-etiqueta');
      if (etiqueta) etiqueta.textContent = b.classList.contains('seleccionado') ? 'Tú' : String(Number(b.dataset.indice) + 1);
    });
  }

  async function solicitarLugar(viajeId, boton) {
    boton.disabled = true;
    try {
      await api('/api/reservas', { method: 'POST', body: { viajeId: Number(viajeId), cantidadLugares: state.asientosElegidos } });
      var v = state.detalle && state.detalle.viaje;
      var c = state.detalle && state.detalle.conductor;
      // Toast real con los datos del viaje (punto, hora y pago en efectivo).
      toast('¡Solicitud enviada! ' + (c ? c.nombre : 'El conductor') + ' recibirá tu notificación. Punto: ' + (v ? v.origen : '') + ' · Hora: ' + (v ? fmtHora(v.fechaHoraSalida) : '') + ' · Pago en efectivo: ' + (v ? fmtDinero(v.aportacion * state.asientosElegidos) + ' MXN' : ''), Number(viajeId));
      await abrirDetalle(viajeId);
    } catch (e) {
      mostrarMensaje('error', e.message);
      boton.disabled = false;
    }
  }

  /* ---------------- Publicar (asistente en pasos) ---------------- */
  var PUB_TITULOS = { 1: 'Ruta', 2: 'Fecha y hora', 3: 'Lugares y aportación', 4: 'Vehículo', 5: 'Revisar y publicar' };

  function mostrarPaso(n) {
    state.pubPaso = n;
    for (var i = 1; i <= 5; i++) $('pub-paso-' + i).classList.toggle('activo', i === n);
    $('pub-progreso-barra').style.width = (n * 20) + '%';
    $('pub-progreso-texto').textContent = n === 5
      ? 'Paso final: Validación de Raite · 5 de 5'
      : 'Paso ' + n + ' de 5 · ' + PUB_TITULOS[n];
    // Stepper: completados con check azul, actual en amarillo.
    $$('#pub-stepper .paso-circulo').forEach(function (c) {
      var p = Number(c.dataset.paso);
      c.classList.toggle('completado', p < n);
      c.classList.toggle('actual', p === n);
      c.textContent = p < n ? '✓' : String(p);
    });
    $$('#pub-stepper .paso-linea').forEach(function (l) {
      l.classList.toggle('completada', Number(l.dataset.linea) < n);
    });
    $('pub-anterior').classList.toggle('oculto', n === 1);
    $('pub-siguiente').classList.toggle('oculto', n === 5);
    $('pub-publicar').classList.toggle('oculto', n !== 5);
    if (n === 5) renderResumenPublicar();
  }

  function validarPaso(n) {
    if (n === 1) {
      var o = $('pub-origen').value.trim(), d = $('pub-destino').value.trim();
      if (!o || !d) { mostrarErrorCampo('pub-error-1', 'Escribe el origen y el destino.'); return false; }
      if (o.toLowerCase() === d.toLowerCase()) { mostrarErrorCampo('pub-error-1', 'El origen y el destino no pueden ser iguales.'); return false; }
      var campus = /campus|uttt|universidad/i;
      if (!campus.test(o) && !campus.test(d)) { mostrarErrorCampo('pub-error-1', 'Uno de los extremos del viaje debe ser el Campus UTTT.'); return false; }
      mostrarErrorCampo('pub-error-1', '');
      return true;
    }
    if (n === 2) {
      var f = $('pub-fecha').value, h = $('pub-hora').value;
      if (!f || !h) { mostrarErrorCampo('pub-error-2', 'Elige la fecha y la hora de salida.'); return false; }
      if (new Date(f + 'T' + h + ':00').getTime() <= Date.now()) { mostrarErrorCampo('pub-error-2', 'La fecha de salida debe ser en el futuro.'); return false; }
      if ($('pub-tipo').value === '1' && !$('pub-dias').value.trim()) { mostrarErrorCampo('pub-error-2', 'Escribe los días en los que se repite el viaje (por ejemplo: Lunes,Martes,Miercoles,Jueves,Viernes).'); return false; }
      mostrarErrorCampo('pub-error-2', '');
      return true;
    }
    if (n === 3) {
      var ap = Number($('pub-aportacion').value), lg = Number($('pub-lugares').value);
      if (isNaN(ap) || ap < 0 || ap > 200) { mostrarErrorCampo('pub-error-3', 'La aportación debe estar entre $0 y $200 por pasajero.'); return false; }
      if (!Number.isInteger(lg) || lg < 1 || lg > 15) { mostrarErrorCampo('pub-error-3', 'Los lugares deben ser entre 1 y 15.'); return false; }
      mostrarErrorCampo('pub-error-3', '');
      return true;
    }
    if (n === 4) {
      if (!$('pub-vehiculo').value) { mostrarErrorCampo('pub-error-4', 'Elige tu vehículo. Si no tienes uno registrado, regístralo primero en tu perfil.'); return false; }
      var veh = state.misVehiculos.find(function (v) { return String(v.id) === $('pub-vehiculo').value; });
      if (veh && Number($('pub-lugares').value) > Number(veh.asientosPasajeros)) {
        mostrarErrorCampo('pub-error-4', 'Ese vehículo solo tiene ' + veh.asientosPasajeros + ' asientos para pasajeros. Baja el número de lugares en el paso 3.');
        return false;
      }
      mostrarErrorCampo('pub-error-4', '');
      return true;
    }
    return true;
  }

  function vehiculoSeleccionado() {
    var id = $('pub-vehiculo').value;
    return state.misVehiculos.find(function (v) { return String(v.id) === String(id); }) || null;
  }

  function renderResumenPublicar() {
    var veh = vehiculoSeleccionado();
    var fecha = $('pub-fecha').value, hora = $('pub-hora').value;
    var regreso = $('pub-regreso').checked;
    var aportacion = Number($('pub-aportacion').value) || 0;
    var lugares = Number($('pub-lugares').value) || 0;
    // Folio provisional de 4 dígitos para este borrador: el folio real
    // (#RTE-{id}) solo existe cuando el viaje ya se publicó.
    if (!state.pubFolio) state.pubFolio = String(1000 + Math.floor(Math.random() * 9000));
    var turno = (fecha && hora) ? turnoDe(fecha + 'T' + hora + ':00') : '';
    $('pub-resumen').innerHTML =
      '<div class="tarjeta resumen-raite">' +
        '<div class="resumen-raite-cabecera"><strong>Resumen de Raite</strong><span>Credencial Digital UTTT · Folio #RTE-' + state.pubFolio + ' (provisional)</span></div>' +
        '<div class="resumen-raite-cuerpo">' +
          resumenLinea('Fecha programada', fecha ? fmtFechaLarga(fecha + 'T12:00:00') : '—') +
          (turno ? '<p><span class="pildora pildora-azul">' + turno + '</span></p>' : '') +
          resumenLinea('Punto de salida', esc($('pub-origen').value.trim()) + ' · ' + esc(hora || '')) +
          resumenLinea('Destino universitario', esc($('pub-destino').value.trim())) +
          resumenLinea('Tipo', $('pub-tipo').value === '1' ? 'Recurrente (' + esc($('pub-dias').value.trim()) + ')' : 'Único') +
          '<div class="resumen-raite-rejilla">' +
            '<div class="resumen-raite-celda"><span class="celda-etiqueta">Vehículo</span><span class="celda-valor">' + (veh ? esc(veh.marca + ' ' + veh.modelo + ' ' + veh.anio) : '—') + '</span><br><small>' + (veh ? esc(veh.color + ' · ' + veh.placas) : '') + '</small></div>' +
            '<div class="resumen-raite-celda"><span class="celda-etiqueta">Capacidad</span><span class="celda-valor">' + lugares + ' lugares</span><br><small>Espacio en cajuela</small></div>' +
            '<div class="resumen-raite-celda amarilla"><span class="celda-etiqueta">Aportación por pasajero</span><span class="celda-valor">' + fmtDinero(aportacion) + ' MXN</span></div>' +
            '<div class="resumen-raite-celda marino"><span class="celda-etiqueta">Recaudación est.</span><span class="celda-valor">' + fmtDinero(aportacion * lugares) + ' MXN</span></div>' +
          '</div>' +
          (regreso ? resumenLinea('Regreso', ($('pub-regreso-fecha').value ? fmtFechaLarga($('pub-regreso-fecha').value + 'T12:00:00') : '—') + ' · ' + esc($('pub-regreso-hora').value)) : '') +
          '<p class="ayuda" style="margin-top:12px">Compromiso solidario UTTT: este servicio es de apoyo mutuo entre estudiantes para solventar gastos de gasolina, no con fines de lucro.</p>' +
        '</div>' +
      '</div>';
    function resumenLinea(et, val) {
      return '<div class="resumen-linea"><span>' + et + '</span><strong>' + val + '</strong></div>';
    }
  }

  async function cargarMisVehiculos() {
    try {
      var lista = await api('/api/conductores/mis-vehiculos');
      state.misVehiculos = Array.isArray(lista) ? lista : [];
    } catch (e) {
      state.misVehiculos = [];
    }
    var sel = $('pub-vehiculo');
    if (!state.misVehiculos.length) {
      sel.innerHTML = '<option value="">Sin vehículos registrados</option>';
      $('pub-vehiculo-vacio').textContent = 'No tienes vehículos registrados. Regístralo primero en tu perfil como conductor.';
      $('pub-lugares-max').textContent = 'Registra un vehículo para ver cuántos asientos tiene.';
    } else {
      sel.innerHTML = state.misVehiculos.map(function (v) {
        return '<option value="' + v.id + '">' + esc(v.marca + ' ' + v.modelo + ' ' + v.anio + ' · ' + v.color + ' · ' + v.placas + ' (' + v.asientosPasajeros + ' asientos)') + '</option>';
      }).join('');
      var max = Math.max.apply(null, state.misVehiculos.map(function (v) { return Number(v.asientosPasajeros); }));
      $('pub-lugares-max').textContent = 'Tu vehículo con más asientos tiene ' + max + ' lugar(es) para pasajeros. No puedes ofrecer más que eso.';
      $('pub-vehiculo-vacio').textContent = '';
    }
  }

  async function prepararPublicar() {
    await cargarMisVehiculos();
    var estado = state.usuario ? Number(state.usuario.estadoConductor) : 0;
    var aviso = $('publicar-aviso');
    if (estado === 2) {
      aviso.textContent = 'Eres conductor aprobado. Ya puedes publicar viajes.';
    } else if (estado === 1) {
      aviso.textContent = 'Tu solicitud de conductor está pendiente de validación por un administrador. Aún no puedes publicar.';
    } else if (estado === 3) {
      aviso.textContent = 'Tu solicitud de conductor fue rechazada. Revisa tus documentos en tu perfil y vuelve a registrar tu vehículo.';
    } else {
      aviso.textContent = 'Solo conductores aprobados por el administrador pueden publicar. Primero registra tu vehículo en tu perfil.';
    }
    mostrarPaso(1);
  }

  async function publicarViaje(boton) {
    if (!validarPaso(1) || !validarPaso(2) || !validarPaso(3) || !validarPaso(4)) {
      mostrarErrorCampo('pub-error-5', 'Revisa los pasos anteriores: falta un dato o hay un dato incorrecto.');
      return;
    }
    var veh = vehiculoSeleccionado();
    if (!veh) { mostrarErrorCampo('pub-error-5', 'Elige tu vehículo.'); return; }
    var fecha = $('pub-fecha').value, hora = $('pub-hora').value;
    var tipo = Number($('pub-tipo').value);
    var cuerpo = {
      vehiculoId: Number(veh.id),
      origen: $('pub-origen').value.trim(),
      destino: $('pub-destino').value.trim(),
      fechaHoraSalida: aISOlocal(fecha, hora),
      aportacion: Number($('pub-aportacion').value),
      lugaresTotales: Number($('pub-lugares').value),
      tipo: tipo,
      diasRecurrentes: tipo === 1 ? $('pub-dias').value.trim() : null,
      fechaFinRecurrencia: (tipo === 1 && $('pub-fecha-fin').value) ? aISOlocal($('pub-fecha-fin').value, '23:59') : null
    };
    boton.disabled = true;
    try {
      var creado = await api('/api/viajes', { method: 'POST', body: cuerpo });
      var idViaje = creado && creado.id;
      var textoRegreso = '';
      if ($('pub-regreso').checked && idViaje) {
        var rf = $('pub-regreso-fecha').value, rh = $('pub-regreso-hora').value;
        if (!rf || !rh || new Date(rf + 'T' + rh + ':00').getTime() <= Date.now()) {
          mostrarMensaje('error', 'El viaje de ida se publicó, pero la fecha del regreso no es válida. Publícalo de nuevo desde Mis viajes si lo necesitas.');
        } else {
          try {
            await api('/api/viajes/' + idViaje + '/regreso', { method: 'POST', body: { fechaHoraSalida: aISOlocal(rf, rh) } });
            textoRegreso = ' También se publicó el viaje de regreso.';
          } catch (e2) {
            mostrarMensaje('error', 'El viaje de ida se publicó, pero el regreso falló: ' + e2.message);
          }
        }
      }
      mostrarMensaje('exito', 'Viaje publicado · Folio #RTE-' + idViaje + '.' + textoRegreso);
      state.pubFolio = null; // el siguiente borrador tendrá otro folio provisional
      // Limpiar el asistente
      $('pub-destino').value = '';
      $('pub-fecha').value = '';
      $('pub-regreso').checked = false;
      $('pub-regreso-campos').classList.add('oculto');
      state.tabMisViajes = 'conductor';
      mostrarVista('misviajes');
    } catch (e) {
      mostrarErrorCampo('pub-error-5', e.message);
    } finally {
      boton.disabled = false;
    }
  }

  /* ---------------- Mis viajes ---------------- */
  function badgeReserva(estado) {
    var e = Number(estado);
    var clase = e === 0 ? '' : e === 3 ? 'ambar' : (e === 1 || e === 4) ? 'roja' : 'gris';
    return '<span class="insignia ' + clase + '">' + (ESTADO_RESERVA[e] || '—') + '</span>';
  }

  function tarjetaMiViajeConductor(v) {
    var futuro = esFuturo(v.fechaHoraSalida);
    var libres = Number(v.lugaresDisponibles || 0);
    var chipEstado = v.estado === 0
      ? (futuro ? 'Confirmado · Salida ' + tiempoHasta(v.fechaHoraSalida) : 'Confirmado')
      : (ESTADO_VIAJE[v.estado] || '');
    return '<article class="tarjeta">' +
      '<p><span class="insignia ' + (v.estado === 0 ? '' : 'gris') + '">' + chipEstado + '</span> <span class="pildora pildora-azul">Raite #UT-' + v.id + '</span></p>' +
      '<div class="viaje-top">' +
      '<div class="viaje-hora"><div class="hora">' + fmtHora(v.fechaHoraSalida) + '</div><div class="fecha-corta">' + fmtFecha(v.fechaHoraSalida) + '</div></div>' +
      '<div class="viaje-ruta"><div class="ruta-linea">' +
        '<div class="ruta-punto"><span class="punto" aria-hidden="true"></span><span><span class="ruta-etiqueta">Salida</span><span class="ciudad">' + esc(v.origen) + '</span></span></div>' +
        '<div class="ruta-conector" aria-hidden="true"></div>' +
        '<div class="ruta-punto destino"><span class="punto" aria-hidden="true"></span><span><span class="ruta-etiqueta">Destino</span><span class="ciudad">' + esc(v.destino) + '</span></span></div>' +
      '</div><p class="ayuda">Horario — ' + fmtFechaHora(v.fechaHoraSalida) + '<br>Automóvil — ' + esc(v.vehiculoDescripcion || '') + '</p></div>' +
      '<div class="viaje-precio"><div class="precio">' + fmtDinero(v.aportacion) + ' MXN</div><div class="por-asiento">por persona</div></div></div>' +
      '<div class="viaje-meta"><span>' + puntosLugares(v.lugaresTotales, libres) + ' quedan ' + libres + ' de ' + v.lugaresTotales + '</span>' +
      (v.tipo === 1 ? '<span class="insignia">Recurrente</span>' : '') + '</div>' +
      (futuro && v.estado === 0 && libres > 0 ? '<p style="margin-top:10px">' + libres + ' lugar' + (libres === 1 ? '' : 'es') + ' libre' + (libres === 1 ? '' : 's') + ' disponible' + (libres === 1 ? '' : 's') + ' — Visible en la lista de búsqueda <span class="pildora pildora-verde">Disponible</span></p>' : '') +
      '<div class="fila">' +
        '<button type="button" class="boton-teal btn-pequeno" data-accion="ver-solicitudes" data-id="' + v.id + '">Ver solicitudes y pasajeros</button>' +
        '<button type="button" class="boton-fantasma btn-pequeno" data-accion="abrir-chat" data-id="' + v.id + '">Chat del viaje</button>' +
        (futuro && v.estado === 0 ? '<button type="button" class="boton-teal btn-pequeno" data-accion="editar-viaje" data-id="' + v.id + '">Editar viaje</button>' : '') +
        (futuro && v.estado === 0 ? '<button type="button" class="boton-peligro btn-pequeno" data-accion="cancelar-viaje" data-id="' + v.id + '">Cancelar viaje</button>' : '') +
      '</div>' +
      '<div id="solicitudes-' + v.id + '"></div>' +
    '</article>';
  }

  function tarjetaMiReserva(r) {
    var futuro = esFuturo(r.fechaHoraSalida);
    var cancelable = Number(r.estado) === 0 || Number(r.estado) === 3;
    return '<article class="tarjeta"><div class="viaje-top">' +
      '<div class="viaje-hora"><div class="hora">' + fmtHora(r.fechaHoraSalida) + '</div><div class="fecha-corta">' + fmtFecha(r.fechaHoraSalida) + '</div></div>' +
      '<div class="viaje-ruta"><div class="ruta-linea">' +
        '<div class="ruta-punto"><span class="punto" aria-hidden="true"></span><span class="ciudad">' + esc(r.origen) + '</span></div>' +
        '<div class="ruta-conector" aria-hidden="true"></div>' +
        '<div class="ruta-punto destino"><span class="punto" aria-hidden="true"></span><span class="ciudad">' + esc(r.destino) + '</span></div>' +
      '</div><p class="ayuda">Conductor: ' + esc(r.conductorNombre) + ' · ' + r.cantidadLugares + ' lugar(es) · Reservada el ' + fmtFecha(r.fechaReserva) + '</p></div></div>' +
      '<div class="viaje-meta">' + badgeReserva(r.estado) + '</div>' +
      '<div class="fila">' +
        '<button type="button" class="boton-teal btn-pequeno" data-accion="ver-viaje" data-id="' + r.viajeId + '">Ver viaje</button>' +
        ((Number(r.estado) === 0 || Number(r.estado) === 3) ? '<button type="button" class="boton-fantasma btn-pequeno" data-accion="abrir-chat" data-id="' + r.viajeId + '">Mensaje</button>' : '') +
        (!futuro && (Number(r.estado) === 0 || Number(r.estado) === 2) ? '<button type="button" class="boton-secundario btn-pequeno" data-accion="calificar" data-viaje="' + r.viajeId + '">Calificar al conductor</button>' : '') +
        (cancelable ? '<button type="button" class="boton-peligro btn-pequeno" data-accion="cancelar-reserva" data-id="' + r.id + '">Cancelar reserva</button>' : '') +
      '</div>' +
    '</article>';
  }

  function vacioMisViajes(tab) {
    var textos = {
      proximos: ['No tienes viajes próximos', 'Busca un viaje o publica uno como conductor.'],
      pasados: ['No tienes viajes pasados', 'Cuando termines un viaje, aparecerá aquí para que lo califiques.'],
      conductor: ['Aún no publicas viajes', 'Cuando seas conductor aprobado, publica tu primer viaje desde la pestaña Publicar.'],
      pasajero: ['Aún no tienes reservas', 'Busca un viaje y solicita un lugar para verlo aquí.']
    };
    var t = textos[tab] || textos.proximos;
    return '<div class="tarjeta vacio"><p class="vacio-titulo">' + t[0] + '</p><p>' + t[1] + '</p></div>';
  }

  function renderMisViajes() {
    var cont = $('lista-misviajes');
    var tab = state.tabMisViajes;
    $$('.tab-misviajes, [data-accion="tab-misviajes"]').forEach(function (b) {
      b.classList.toggle('activo', b.dataset.tab === tab);
    });
    // Contadores reales en las pestañas Próximos / Pasados.
    var nProx = state.misViajes.filter(function (v) { return esFuturo(v.fechaHoraSalida); }).length +
      state.misReservas.filter(function (r) { return esFuturo(r.fechaHoraSalida); }).length;
    var nPas = state.misViajes.filter(function (v) { return !esFuturo(v.fechaHoraSalida); }).length +
      state.misReservas.filter(function (r) { return !esFuturo(r.fechaHoraSalida); }).length;
    $$('[data-accion="tab-misviajes"]').forEach(function (b) {
      if (b.dataset.tab === 'proximos') b.textContent = 'Próximos ' + nProx;
      if (b.dataset.tab === 'pasados') b.textContent = 'Pasados ' + nPas;
    });
    // Insignia "Modo Conductor" si el alumno es conductor aprobado.
    var modo = $('misviajes-modo');
    if (modo) modo.classList.toggle('oculto', !(state.usuario && Number(state.usuario.estadoConductor) === 2));
    var html = '';
    if (tab === 'conductor') {
      html = state.misViajes.length ? state.misViajes.map(tarjetaMiViajeConductor).join('') : vacioMisViajes(tab);
    } else if (tab === 'pasajero') {
      html = state.misReservas.length ? state.misReservas.map(tarjetaMiReserva).join('') : vacioMisViajes(tab);
    } else {
      var futuros = tab === 'proximos';
      var viajesC = state.misViajes.filter(function (v) { return esFuturo(v.fechaHoraSalida) === futuros; });
      var reservas = state.misReservas.filter(function (r) { return esFuturo(r.fechaHoraSalida) === futuros; });
      var partes = [];
      viajesC.forEach(function (v) { partes.push('<p class="ayuda"><strong>Como conductor</strong></p>' + tarjetaMiViajeConductor(v)); });
      reservas.forEach(function (r) { partes.push('<p class="ayuda"><strong>Como pasajero</strong></p>' + tarjetaMiReserva(r)); });
      html = partes.length ? partes.join('') : vacioMisViajes(tab);
    }
    cont.innerHTML = html;
  }

  async function cargarMisViajes() {
    var cont = $('lista-misviajes');
    cont.innerHTML = '<p class="cargando">Cargando tus viajes…</p>';
    try {
      var results = await Promise.all([api('/api/viajes/mis-viajes'), api('/api/reservas/mis-reservas')]);
      state.misViajes = Array.isArray(results[0]) ? results[0] : [];
      state.misReservas = Array.isArray(results[1]) ? results[1] : [];
      renderMisViajes();
    } catch (e) {
      cont.innerHTML = '<p class="campo-error">' + esc(e.message) + '</p>';
    }
  }

  async function cargarSolicitudes(viajeId, contenedor) {
    contenedor.innerHTML = '<p class="cargando">Cargando solicitudes…</p>';
    try {
      var viaje = await api('/api/viajes/' + viajeId);
      var pasado = new Date(viaje.fechaHoraSalida) < new Date();
      var lista = await api('/api/reservas/viaje/' + viajeId);
      if (!lista.length) {
        contenedor.innerHTML = '<p class="ayuda" style="margin-top:10px">Nadie ha solicitado lugar en este viaje todavía.</p>';
        return;
      }
      var confirmados = lista.filter(function (r) { return Number(r.estado) === 0; }).length;
      contenedor.innerHTML = '<h3 style="margin-top:14px">Solicitudes y pasajeros</h3>' +
        '<p class="ayuda">Pasajeros confirmados — ' + confirmados + ' de ' + lista.length + ' en este viaje.</p>' + lista.map(function (r) {
        var e = Number(r.estado);
        return '<div class="resumen-linea"><span><strong>' + esc(r.nombreCompleto) + '</strong> · ' + r.cantidadLugares + ' lugar(es)' +
          (r.matricula ? '<br><small>Mat. ' + esc(r.matricula) + (r.carrera ? ' · ' + esc(r.carrera) : '') + '</small>' : '') +
          (r.telefono ? '<br><small>Tel. ' + esc(r.telefono) + '</small>' : '') + '</span>' +
          '<span>' + badgeReserva(e) +
          (e === 3 ? ' <button type="button" class="boton-teal btn-pequeno" data-accion="aceptar-reserva" data-id="' + r.id + '" data-viaje="' + viajeId + '">Aceptar</button>' +
            ' <button type="button" class="boton-peligro btn-pequeno" data-accion="rechazar-reserva" data-id="' + r.id + '" data-viaje="' + viajeId + '">Rechazar</button>' : '') +
          (e === 0 ? ' <button type="button" class="boton-fantasma btn-pequeno" data-accion="abrir-chat" data-id="' + viajeId + '">Chat</button>' : '') +
          (e === 0 && r.telefono ? ' <a class="boton-fantasma btn-pequeno" href="tel:' + esc(r.telefono) + '" style="text-decoration:none">Llamar</a>' : '') +
          (e === 0 && pasado && r.pasajeroId ? ' <button type="button" class="boton-secundario btn-pequeno" data-accion="calificar-pasajero" data-viaje="' + viajeId + '" data-persona="' + r.pasajeroId + '" data-nombre="' + esc(r.nombreCompleto) + '">Calificar</button>' : '') +
          '</span></div>';
      }).join('');
    } catch (e) {
      contenedor.innerHTML = '<p class="campo-error">' + esc(e.message) + '</p>';
    }
  }

  /* ---------------- Mensajes / Chat ---------------- */
  async function cargarConversaciones() {
    var cont = $('lista-conversaciones');
    cont.innerHTML = '<p class="cargando">Cargando tus conversaciones…</p>';
    try {
      var results = await Promise.all([api('/api/viajes/mis-viajes'), api('/api/reservas/mis-reservas')]);
      state.misViajes = Array.isArray(results[0]) ? results[0] : [];
      state.misReservas = Array.isArray(results[1]) ? results[1] : [];
      var mapa = {};
      state.misViajes.forEach(function (v) {
        mapa[v.id] = { viajeId: v.id, origen: v.origen, destino: v.destino, fechaHoraSalida: v.fechaHoraSalida, rol: 'Conductor (tu viaje)' };
      });
      state.misReservas.forEach(function (r) {
        var e = Number(r.estado);
        if (e === 0 || e === 3) {
          mapa[r.viajeId] = { viajeId: r.viajeId, origen: r.origen, destino: r.destino, fechaHoraSalida: r.fechaHoraSalida, rol: 'Pasajero · con ' + r.conductorNombre };
        }
      });
      var lista = Object.keys(mapa).map(function (k) { return mapa[k]; })
        .sort(function (a, b) { return new Date(b.fechaHoraSalida) - new Date(a.fechaHoraSalida); });
      if (!lista.length) {
        cont.innerHTML = '<div class="tarjeta vacio"><p class="vacio-titulo">No tienes conversaciones todavía</p><p>Cuando reserves un lugar o publiques un viaje, podrás chatear aquí con el conductor o tus pasajeros.</p></div>';
        return;
      }
      cont.innerHTML = lista.map(function (c) {
        var sinLeer = Number(state.noLeidos[c.viajeId] || 0);
        return '<article class="tarjeta viaje-card" data-accion="abrir-chat" data-id="' + c.viajeId + '" tabindex="0" role="button">' +
          '<strong>' + esc(c.origen) + ' → ' + esc(c.destino) + '</strong>' +
          (sinLeer > 0 ? ' <span class="insignia ambar">' + sinLeer + ' sin leer</span>' : '') + '<br>' +
          '<small>' + fmtFechaHora(c.fechaHoraSalida) + ' · ' + esc(c.rol) + '</small>' +
        '</article>';
      }).join('');
    } catch (e) {
      cont.innerHTML = '<p class="campo-error">' + esc(e.message) + '</p>';
    }
  }

  async function cargarChat() {
    var cont = $('chat-mensajes');
    try {
      var lista = await api('/api/mensajes/viaje/' + state.chatViajeId);
      // Separador de fecha con la fecha real del primer mensaje (o hoy).
      var sep = $('chat-separador');
      if (sep) {
        var fSep = lista.length ? lista[0].fecha : new Date().toISOString();
        var dSep = fechaDe(fSep);
        var esHoy = dSep.toDateString() === new Date().toDateString();
        var diaSem = dSep.toLocaleDateString('es-MX', { weekday: 'long' }).toUpperCase();
        sep.querySelector('span').textContent = esHoy ? 'HOY • ' + diaSem : diaSem + ' • ' + dSep.toLocaleDateString('es-MX', { day: 'numeric', month: 'short' }).toUpperCase();
      }
      // Participantes (pasajero): quienes han escrito + conductor + yo.
      // El conductor usa el conteo exacto de la lista de pasajeros.
      if (!state.chatSoyConductor && !state.chatParticipantes) {
        var ids = {};
        lista.forEach(function (m) { ids[m.remitenteId] = true; });
        if (state.chatConductorId) ids[state.chatConductorId] = true;
        if (state.usuario) ids[state.usuario.usuarioId] = true;
        state.chatParticipantes = Object.keys(ids).length;
        actualizarEstadoChat();
      }
      if (!lista.length) {
        cont.innerHTML = '<p class="ayuda">Aún no hay mensajes en este viaje. Escribe el primero para coordinar el punto de encuentro.</p>';
        return;
      }
      cont.innerHTML = lista.map(function (m) {
        return '<div class="burbuja ' + (m.esMio ? 'mia' : 'ajena') + '">' +
          (m.esMio ? '' : avatarHtml(m.remitenteNombre, m.remitenteFotoUrl, false) + '<span class="autor">' + esc(m.remitenteNombre) + (m.remitenteCarrera ? ' · ' + esc(m.remitenteCarrera) : '') + '</span>') +
          esc(m.texto) + '<span class="hora-msg">' + fmtHora(m.fecha) + (m.esMio ? ' ✓✓' : '') + '</span></div>';
      }).join('');
      cont.scrollTop = cont.scrollHeight;
    } catch (e) {
      cont.innerHTML = '<p class="campo-error">' + esc(e.message) + '</p>';
    }
  }

  // Añade un mensaje que llegó por SignalR, sin recargar todo el chat.
  // esMio se calcula aquí (el DTO del hub trae esMio=true para todos).
  function agregarMensajeChat(m) {
    var cont = $('chat-mensajes');
    if (!cont) return;
    if (cont.querySelector('.ayuda') || cont.querySelector('.cargando')) cont.innerHTML = '';
    var esMio = state.usuario && Number(m.remitenteId) === Number(state.usuario.usuarioId);
    var div = document.createElement('div');
    div.className = 'burbuja ' + (esMio ? 'mia' : 'ajena');
    div.innerHTML = (esMio ? '' : avatarHtml(m.remitenteNombre, m.remitenteFotoUrl, false) + '<span class="autor">' + esc(m.remitenteNombre) + (m.remitenteCarrera ? ' · ' + esc(m.remitenteCarrera) : '') + '</span>') +
      esc(m.texto) + '<span class="hora-msg">' + fmtHora(m.fecha) + (esMio ? ' ✓✓' : '') + '</span>';
    cont.appendChild(div);
    cont.scrollTop = cont.scrollHeight;
  }

  async function abrirChat(viajeId) {
    state.chatViajeId = Number(viajeId);
    // Abrir el chat marca sus mensajes como leídos.
    if (state.noLeidos[viajeId]) {
      delete state.noLeidos[viajeId];
      guardarNoLeidos();
      actualizarBadgeMensajes();
    }
    var miReserva = state.misReservas.find(function (r) {
      return Number(r.viajeId) === Number(viajeId) && (Number(r.estado) === 0 || Number(r.estado) === 3);
    });
    state.chatReservaId = miReserva ? miReserva.id : null;
    // Datos del viaje para el título (buscar en lo que ya tenemos, si no, pedirlo).
    var viaje = state.misViajes.find(function (v) { return Number(v.id) === Number(viajeId); }) ||
      state.misReservas.find(function (r) { return Number(r.viajeId) === Number(viajeId); });
    state.chatSoyConductor = !!state.misViajes.find(function (v) { return Number(v.id) === Number(viajeId); });
    state.chatParticipantes = null;
    state.chatConductorId = null;
    if (viaje) {
      $('chat-titulo').textContent = viaje.origen + ' → ' + viaje.destino;
      $('chat-subtitulo').textContent = fmtFechaHora(viaje.fechaHoraSalida);
      state.chatViaje = { origen: viaje.origen, destino: viaje.destino, fechaHoraSalida: viaje.fechaHoraSalida, aportacion: viaje.aportacion != null ? viaje.aportacion : null };
    }
    try {
      var d = await api('/api/viajes/' + viajeId + '/detalle');
      $('chat-titulo').textContent = d.viaje.origen + ' → ' + d.viaje.destino;
      $('chat-subtitulo').textContent = fmtFechaHora(d.viaje.fechaHoraSalida);
      state.chatViaje = { origen: d.viaje.origen, destino: d.viaje.destino, fechaHoraSalida: d.viaje.fechaHoraSalida, aportacion: d.viaje.aportacion };
      state.chatConductorId = d.conductor.id;
      if (d.miReserva) state.chatReservaId = d.miReserva.id;
    } catch (e) { if (!viaje) $('chat-titulo').textContent = 'Chat del viaje'; }
    // Aviso de efectivo con la aportación real + punto de encuentro (el origen del viaje).
    var aviso = $('chat-aviso-efectivo');
    if (aviso && state.chatViaje && state.chatViaje.aportacion != null) {
      aviso.textContent = 'Recuerda llevar los ' + fmtDinero(state.chatViaje.aportacion) + ' exactos en efectivo al abordar.';
      aviso.classList.remove('oculto');
    } else if (aviso) aviso.classList.add('oculto');
    var punto = $('chat-punto');
    if (punto && state.chatViaje) {
      punto.innerHTML = '<strong>Punto de encuentro:</strong> ' + esc(state.chatViaje.origen) + '<br><small>Coordina la hora exacta con tu conductor en este chat.</small>';
      punto.classList.remove('oculto');
    } else if (punto) punto.classList.add('oculto');
    // Conductor: conteo exacto de participantes (yo + pasajeros con solicitud o reserva).
    if (state.chatSoyConductor) {
      try {
        var pas = await api('/api/viajes/' + viajeId + '/pasajeros');
        var activos = (Array.isArray(pas) ? pas : []).filter(function (p) { return Number(p.estadoReserva) === 0 || Number(p.estadoReserva) === 3; });
        state.chatParticipantes = 1 + activos.length;
      } catch (e) { state.chatParticipantes = null; }
    }
    $('chat-mensajes').innerHTML = '<p class="cargando">Cargando mensajes…</p>';
    mostrarVista('chat');
    actualizarEstadoChat();
    cargarChat();
    unirseGrupoViaje(state.chatViajeId);
    if (state.chatTimer) clearInterval(state.chatTimer);
    // Fallback: si SignalR no está conectado, el chat se actualiza
    // solo cada 15 s. Si está conectado, el tick no hace nada.
    state.chatTimer = setInterval(function () {
      if ($('vista-chat').classList.contains('activa') && state.signalR.estado !== 'conectado') cargarChat();
    }, 15000);
  }

  async function enviarMensaje(texto, boton) {
    if (!state.chatViajeId) return;
    boton.disabled = true;
    try {
      var cuerpo = { viajeId: state.chatViajeId, texto: texto };
      if (state.chatReservaId) cuerpo.reservaId = state.chatReservaId;
      await api('/api/mensajes', { method: 'POST', body: cuerpo });
      $('chat-input').value = '';
      cargarChat();
    } catch (e) {
      mostrarMensaje('error', e.message);
    } finally {
      boton.disabled = false;
    }
  }

  /* ---------------- Perfil ---------------- */
  async function cargarPerfil() {
    $('btn-ir-admin').classList.toggle('oculto', !esAdmin());
    try {
      var yo = await api('/api/usuarios/yo');
      state.usuario = {
        usuarioId: yo.id, nombreCompleto: yo.nombreCompleto, correoInstitucional: yo.correoInstitucional,
        rol: yo.rol, estadoConductor: yo.estadoConductor
      };
      localStorage.setItem('cr_usuario', JSON.stringify(state.usuario));
      // Credencial escolar UTTT (Stitch pantalla 8): franja azul marino,
      // foto con sello VÁLIDA y píldora ACTIVA, campos con etiqueta,
      // píldora de rol, vigencia oficial y código de barras con la
      // matrícula real. La fila de abajo dice lo que sí se verifica:
      // la cuenta institucional @uttt.edu.mx (la app no hace
      // validación biométrica).
      var rolCred = Number(yo.rol) === 2 ? 'ADMINISTRADOR UTTT' : Number(yo.estadoConductor) === 2 ? 'ALUMNO UTTT · Conductor verificado' : 'ALUMNO UTTT';
      var suspendido = !!yo.suspendido;
      $('perfil-info').innerHTML =
        '<div class="credencial">' +
          '<div class="credencial-header"><div><strong>UNIVERSIDAD TECNOLÓGICA DE TULA-TEPEJI</strong><span>Cardi Raite · Credencial de alumno</span></div><span class="credencial-logo" aria-hidden="true">Cardi Raite</span></div>' +
          '<div class="credencial-cuerpo">' +
            '<div class="credencial-foto-wrap">' + avatarHtml(yo.nombreCompleto, yo.fotoPerfilUrl, true) +
            (suspendido ? '' : '<span class="sello-valida">VÁLIDA</span>') + '</div>' +
            '<div class="credencial-datos">' +
              '<span class="credencial-campo-etiqueta">Nombre completo</span>' +
              '<strong class="credencial-nombre">' + esc(yo.nombreCompleto) + '</strong>' +
              '<span class="credencial-campo-etiqueta">Matrícula</span>' +
              '<span class="credencial-matricula">' + esc(yo.matricula) + '</span>' +
              '<span class="credencial-campo-etiqueta">División de carrera</span>' +
              (yo.carrera ? '<span>' + esc(yo.carrera) + '</span>' : '<span class="ayuda">Agrega tu carrera abajo para completar tu credencial.</span>') +
              '<span class="credencial-campo-etiqueta">Correo institucional</span>' +
              '<span>' + esc(yo.correoInstitucional) + '</span>' +
              // Fase 1: sello de correo verificado en la credencial.
              (yo.correoVerificado ? '<span style="margin-top:6px"><span class="insignia verde">✓ Correo verificado</span></span>' : '') +
              (yo.telefono ? '<span>Tel. ' + esc(yo.telefono) + '</span>' : '') +
              '<span style="margin-top:6px">' + (suspendido ? '<span class="pildora pildora-amarilla" style="background:#FDECEA;color:#DC2626">Suspendida</span>' : '<span class="pildora pildora-azul">Activa</span>') + '</span>' +
            '</div>' +
          '</div>' +
          '<div class="credencial-rol"><span class="pildora pildora-marino">' + esc(rolCred) + '</span></div>' +
          '<div class="credencial-pie"><span>Vigencia Oficial: Ciclo Escolar 2024 - 2025</span><span>Conductor: ' + (ESTADO_CONDUCTOR[yo.estadoConductor] || '') + '</span></div>' +
          '<div class="codigo-barras" aria-hidden="true"></div>' +
          '<div class="codigo-barras-texto">UTTT-CARDENAL-' + esc(yo.matricula) + '-VAL</div>' +
          '<div class="credencial-pie" style="border-top:none;background:#fff"><span>✓ Cuenta institucional @uttt.edu.mx activa</span></div>' +
        '</div>' +
        '<div style="margin-top:10px">' + estrellasHtml(yo.promedioCalificacion) +
        (suspendido ? ' <span class="insignia roja">Cuenta suspendida</span>' : '') + '</div>';
      actualizarAvatarHeader(yo.nombreCompleto, yo.fotoPerfilUrl);
      cargarEstadisticasPerfil(yo);
      $('perfil-nombre').value = yo.nombreCompleto || '';
      $('perfil-carrera').value = yo.carrera || '';
      $('perfil-telefono').value = yo.telefono || '';
      actualizarVistaFoto(yo.fotoPerfilUrl, yo.nombreCompleto);
      $('perfil-emergencia').value = yo.contactoEmergencia || '';
      if ($('cond-licencia') && yo.licenciaVigente && !$('cond-licencia').value) {
        $('cond-licencia').value = yo.licenciaVigente;
      }
      if ($('cond-pase') && yo.numeroPaseEstacionamiento && !$('cond-pase').value) {
        $('cond-pase').value = yo.numeroPaseEstacionamiento;
      }
      var estadoTxt = $('conductor-estado');
      if (Number(yo.estadoConductor) === 2) estadoTxt.textContent = 'Ya eres conductor aprobado. Puedes publicar viajes y registrar otro vehículo si quieres.';
      else if (Number(yo.estadoConductor) === 1) estadoTxt.textContent = 'Tu solicitud de conductor está pendiente de validación por un administrador.';
      else if (Number(yo.estadoConductor) === 3) estadoTxt.textContent = 'Tu solicitud de conductor fue rechazada. Puedes volver a registrar tu vehículo con los datos correctos.';
      else estadoTxt.textContent = 'Registra tu licencia, tu pase de estacionamiento y tu vehículo. Un administrador validará tus documentos.';
    } catch (e) {
      $('perfil-info').innerHTML = '<p class="campo-error">' + esc(e.message) + '</p>';
    }
    cargarVehiculosPerfil();
    cargarMisResenas();
    cargarMisReportes();
    cargarGestionRutas();
  }

  // Estadísticas reales del perfil: viajes como conductor y promedio
  // (del perfil público propio) y viajes como pasajero (mis reservas
  // Activas o Completadas). Sin endpoint de ahorro, no se inventa.
  async function cargarEstadisticasPerfil(yo) {
    var cont = $('perfil-stats');
    if (!cont || !yo) return;
    var viajesCond = 0, promedio = Number(yo.promedioCalificacion || 0), viajesPas = 0;
    try {
      var p = await api('/api/usuarios/' + yo.id + '/perfil');
      viajesCond = Number(p.totalViajesComoConductor || 0);
      if (p.promedio != null) promedio = Number(p.promedio);
    } catch (e) { /* sin perfil público: se muestran ceros */ }
    try {
      var res = await api('/api/reservas/mis-reservas');
      viajesPas = (Array.isArray(res) ? res : []).filter(function (r) { return Number(r.estado) === 0 || Number(r.estado) === 2; }).length;
    } catch (e) { /* sin reservas: cero */ }
    cont.innerHTML =
      '<div class="stat"><div class="numero">' + viajesCond + '</div><div class="etiqueta">Viajes como conductor</div></div>' +
      '<div class="stat"><div class="numero">' + promedio.toFixed(1) + ' ★</div><div class="etiqueta">Calificación promedio</div></div>' +
      '<div class="stat"><div class="numero">' + viajesPas + '</div><div class="etiqueta">Viajes como pasajero</div></div>';
  }

  // Subtexto real de la fila "Rutas y Paradas habituales".
  async function cargarGestionRutas() {
    var el = $('gestion-rutas-texto');
    if (!el) return;
    try {
      var lista = await api('/api/rutas-favoritas');
      var n = Array.isArray(lista) ? lista.length : 0;
      el.textContent = n ? n + ' ruta' + (n === 1 ? '' : 's') + ' guardada' + (n === 1 ? '' : 's') + ' · Tula Centro ⇄ Campus UTTT' : 'Sin rutas guardadas todavía';
    } catch (e) {
      el.textContent = 'Tula Centro ⇄ Campus UTTT';
    }
  }

  // ---- Foto de perfil ----
  // La foto elegida en el input (aún no subida). Se guarda al pulsar
  // "Guardar foto", después de reducirla en el navegador.
  var fotoElegida = null;

  // Muestra la foto actual en el editor del perfil, o las iniciales.
  function actualizarVistaFoto(fotoUrl, nombre) {
    var vista = $('perfil-foto-vista');
    var ini = $('perfil-foto-iniciales');
    if (!vista || !ini) return;
    ini.textContent = iniciales(nombre);
    if (fotoUrl) {
      vista.src = fotoUrl;
      vista.setAttribute('data-iniciales', iniciales(nombre));
      vista.style.display = '';
      ini.style.display = 'none';
    } else {
      vista.removeAttribute('src');
      vista.style.display = 'none';
      ini.style.display = '';
    }
  }

  // Valida el archivo elegido y muestra la vista previa inmediata.
  function elegirFoto(archivo) {
    var estado = $('foto-estado');
    if (!archivo) { fotoElegida = null; return; }
    var tipos = ['image/jpeg', 'image/png', 'image/webp'];
    if (tipos.indexOf(archivo.type) === -1) {
      estado.textContent = 'La foto debe ser JPG, PNG o WebP.';
      $('perfil-foto-archivo').value = '';
      fotoElegida = null;
      return;
    }
    if (archivo.size > 2 * 1024 * 1024) {
      estado.textContent = 'La foto no puede pesar más de 2 MB. Elige una imagen más pequeña.';
      $('perfil-foto-archivo').value = '';
      fotoElegida = null;
      return;
    }
    fotoElegida = archivo;
    var vista = $('perfil-foto-vista');
    vista.src = URL.createObjectURL(archivo);
    vista.setAttribute('data-iniciales', iniciales(state.usuario ? state.usuario.nombreCompleto : ''));
    vista.style.display = '';
    $('perfil-foto-iniciales').style.display = 'none';
    estado.textContent = 'Vista previa lista. Pulsa "Guardar foto" para subirla.';
  }

  // Reduce la imagen en el navegador a un máximo de 512x512 px
  // y la convierte a JPEG con calidad 0.85, para subir rápido y
  // no guardar fotos gigantes en el servidor.
  function redimensionarFoto(archivo) {
    return new Promise(function (resolver, rechazar) {
      var img = new Image();
      var url = URL.createObjectURL(archivo);
      img.onload = function () {
        URL.revokeObjectURL(url);
        var max = 512;
        var escala = Math.min(1, max / Math.max(img.width, img.height));
        var w = Math.max(1, Math.round(img.width * escala));
        var h = Math.max(1, Math.round(img.height * escala));
        var canvas = document.createElement('canvas');
        canvas.width = w;
        canvas.height = h;
        canvas.getContext('2d').drawImage(img, 0, 0, w, h);
        canvas.toBlob(function (blob) {
          if (blob) resolver(blob);
          else rechazar(new Error('No pudimos procesar la imagen. Inténtalo con otra foto.'));
        }, 'image/jpeg', 0.85);
      };
      img.onerror = function () {
        URL.revokeObjectURL(url);
        rechazar(new Error('Ese archivo no es una imagen válida.'));
      };
      img.src = url;
    });
  }

  // POST multipart (FormData): api() manda JSON, así que aquí va
  // un fetch aparte con el mismo manejo de errores y de sesión.
  async function apiFormData(ruta, formData) {
    var headers = {};
    var res;
    try {
      res = await fetch(ruta, { method: 'POST', headers: headers, credentials: 'same-origin', body: formData });
    } catch (e) {
      throw new Error('No pudimos conectarnos al servidor. Revisa tu conexión e inténtalo de nuevo.');
    }
    if (res.status === 401) {
      cerrarSesion(true);
      throw new Error('Tu sesión venció. Inicia sesión de nuevo.');
    }
    var texto = await res.text();
    var datos = null;
    if (texto) { try { datos = JSON.parse(texto); } catch (e) { datos = texto; } }
    if (!res.ok) {
      var msg = typeof datos === 'string' ? datos
        : (datos && (datos.mensaje || datos.message || datos.title)) || ('Error ' + res.status);
      throw new Error(amigable(msg));
    }
    return datos;
  }

  async function cargarVehiculosPerfil() {
    var cont = $('lista-vehiculos');
    var gestion = $('gestion-vehiculos-texto');
    try {
      var lista = await api('/api/conductores/mis-vehiculos');
      state.misVehiculos = Array.isArray(lista) ? lista : [];
      var activos = state.misVehiculos.filter(function (v) { return v.activo; });
      if (gestion) {
        gestion.textContent = state.misVehiculos.length
          ? activos.length + ' activo' + (activos.length === 1 ? '' : 's') + ' · ' + state.misVehiculos[0].marca + ' ' + state.misVehiculos[0].modelo + ' ' + state.misVehiculos[0].anio + ' · Placas ' + state.misVehiculos[0].placas
          : 'Sin vehículos registrados';
      }
      if (!state.misVehiculos.length) {
        cont.innerHTML = '<p class="ayuda">No tienes vehículos registrados. Usa el formulario de conductor de abajo.</p>';
        return;
      }
      cont.innerHTML = state.misVehiculos.map(function (v) {
        return '<div class="resumen-linea"><span><strong>' + esc(v.marca + ' ' + v.modelo + ' ' + v.anio) + '</strong><br><small>' + esc(v.color) + ' · Placas ' + esc(v.placas) + ' · ' + v.asientosPasajeros + ' asiento(s) para pasajeros</small></span><span class="insignia ' + (v.activo ? '' : 'gris') + '">' + (v.activo ? 'Activo' : 'Inactivo') + '</span></div>';
      }).join('');
    } catch (e) {
      cont.innerHTML = '<p class="campo-error">' + esc(e.message) + '</p>';
    }
  }

  async function cargarMisResenas() {
    var cont = $('lista-mis-resenas');
    if (!state.usuario) return;
    try {
      var d = await api('/api/calificaciones/usuario/' + state.usuario.usuarioId);
      var lista = (d && d.calificaciones) || [];
      if (!lista.length) { cont.innerHTML = '<p class="ayuda">Aún no recibes reseñas. Aparecerán aquí cuando tus compañeros te califiquen.</p>'; return; }
      cont.innerHTML = '<p><strong>Promedio: ' + Number(d.promedio || 0).toFixed(1) + ' de 5</strong> · ' + d.total + ' reseña(s)</p>' +
        lista.map(function (r) {
          return '<div class="resena"><div><span class="resena-autor">' + esc(r.calificador) + '</span> ' + estrellasHtml(r.puntuacion) + '</div>' +
            (r.comentario ? '<p>' + esc(r.comentario) + '</p>' : '') +
            '<span class="resena-fecha">' + fmtFecha(r.fecha) + '</span></div>';
        }).join('');
    } catch (e) {
      cont.innerHTML = '<p class="campo-error">' + esc(e.message) + '</p>';
    }
  }

  async function cargarMisReportes() {
    var cont = $('lista-mis-reportes');
    try {
      var lista = await api('/api/reportes/mis-reportes');
      if (!lista.length) { cont.innerHTML = '<p class="ayuda">No has enviado reportes.</p>'; return; }
      cont.innerHTML = lista.map(function (r) {
        return '<div class="resumen-linea"><span><strong>' + esc(r.motivo) + '</strong> · contra ' + esc(r.reportado) + '<br><small>' + esc(r.descripcion || '') + '</small><br><small>' + fmtFecha(r.fecha) + '</small></span>' +
          '<span class="insignia gris">' + (ESTADO_REPORTE[r.estado] || '') + '</span>' +
          (r.resolucionAdmin ? '<br><small>Resolución: ' + esc(r.resolucionAdmin) + '</small>' : '') + '</div>';
      }).join('');
    } catch (e) {
      cont.innerHTML = '<p class="campo-error">' + esc(e.message) + '</p>';
    }
  }

  /* ---------------- Perfil público ---------------- */
  async function abrirPerfilPublico(id, origen) {
    state.perfilPublicoId = Number(id);
    state.perfilPublicoOrigen = origen || 'resultados';
    $('perfil-publico-contenido').innerHTML = '<p class="cargando">Cargando el perfil…</p>';
    mostrarVista('perfil-publico');
    try {
      var p = await api('/api/usuarios/' + id + '/perfil');
      $('perfil-publico-contenido').innerHTML =
        '<div class="credencial compacta">' +
          '<div class="credencial-header"><div><strong>UNIVERSIDAD TECNOLÓGICA DE TULA-TEPEJI</strong><span>Cardi Raite · Credencial de alumno</span></div><span class="credencial-logo" aria-hidden="true">Cardi Raite</span></div>' +
          '<div class="credencial-cuerpo">' +
            '<div class="credencial-foto-wrap">' + avatarHtml(p.nombre, p.fotoPerfilUrl, true) + '</div>' +
            '<div class="credencial-datos">' +
              '<span class="credencial-campo-etiqueta">Nombre completo</span>' +
              '<strong class="credencial-nombre">' + esc(p.nombre) + '</strong>' +
              (p.carrera ? '<span class="credencial-campo-etiqueta">División de carrera</span><span>' + esc(p.carrera) + '</span>' : '') +
              '<span>' + estrellasHtml(p.promedio) + ' · ' + p.totalResenas + ' reseña(s) · ' + p.totalViajesComoConductor + ' viaje(s) como conductor</span>' +
              '<span><span class="pildora pildora-marino">' + (p.verificaciones && p.verificaciones.conductorAprobado ? 'ALUMNO UTTT · Conductor verificado' : 'ALUMNO UTTT') + '</span></span>' +
            '</div>' +
          '</div>' +
          '<div class="credencial-pie"><span>Vigencia Oficial: Ciclo Escolar 2024 - 2025</span><span>Cuenta institucional @uttt.edu.mx</span></div>' +
          '<div class="codigo-barras" aria-hidden="true"></div>' +
        '</div>' +
        '<div class="tarjeta">' +
        htmlVerificaciones(p.verificaciones) +
        '<p class="ayuda" style="margin-top:10px">Perfil público: no muestra correo, matrícula ni teléfono.</p>' +
        (!(state.usuario && Number(state.usuario.usuarioId) === Number(p.id))
          ? '<div class="fila"><button type="button" class="boton-fantasma btn-pequeno" data-accion="reportar" data-id="' + p.id + '" data-viaje="' + (state.detalleViajeId || '') + '">Reportar a este usuario</button></div>'
          : '') +
        '</div>' +
        '<div class="tarjeta"><h3>Reseñas recibidas</h3>' + htmlResenas(p.resenas) + '</div>';
    } catch (e) {
      $('perfil-publico-contenido').innerHTML = '<div class="tarjeta vacio"><p class="vacio-titulo">No pudimos cargar este perfil</p><p>' + esc(e.message) + '</p></div>';
    }
  }

  /* ---------------- Admin ---------------- */
  function adminPaginador(tipo, datos) {
    var total = Number(datos.total || 0);
    var tamano = Number(datos.tamanoPagina || 50);
    var pagina = Number(datos.pagina || 1);
    var paginas = Math.max(1, Math.ceil(total / tamano));
    if (paginas <= 1) return '';
    return '<div class="fila" style="justify-content:space-between;margin-top:10px">' +
      '<button type="button" class="boton-fantasma btn-pequeno" data-accion="admin-pagina" data-tipo="' + tipo + '" data-pagina="' + Math.max(1, pagina - 1) + '"' + (pagina <= 1 ? ' disabled' : '') + '>← Anterior</button>' +
      '<small>Página ' + pagina + ' de ' + paginas + ' · ' + total + ' registros</small>' +
      '<button type="button" class="boton-fantasma btn-pequeno" data-accion="admin-pagina" data-tipo="' + tipo + '" data-pagina="' + Math.min(paginas, pagina + 1) + '"' + (pagina >= paginas ? ' disabled' : '') + '>Siguiente →</button>' +
      '</div>';
  }

  async function cargarAdmin() {
    if (!esAdmin()) {
      mostrarMensaje('error', 'Solo el personal administrador puede ver este panel.');
      mostrarVista('perfil');
      return;
    }
    try {
      var est = await api('/api/admin/estadisticas');
      $('admin-stats').innerHTML =
        statHtml(est.viajesPublicados, 'Viajes publicados') +
        statHtml(est.conductoresPendientes, 'Por validar') +
        statHtml(est.reportesPendientes, 'Reportes') +
        '<div class="stat" style="grid-column:1/-1;text-align:left"><span class="etiqueta">Destinos populares</span><br>' +
        ((est.destinosPopulares || []).map(function (d) { return esc(d.destino) + ' (' + d.viajes + ')'; }).join(' · ') || 'Sin datos todavía') + '</div>' +
        '<div class="stat" style="grid-column:1/-1;text-align:left"><span class="etiqueta">Aportación promedio</span><br>' + fmtDinero(est.aportacionPromedio) + ' · ' + est.totalUsuarios + ' usuarios · ' + est.totalConductoresAprobados + ' conductores aprobados</div>';
      function statHtml(valor, etiqueta) {
        return '<div class="stat"><div class="numero">' + valor + '</div><div class="etiqueta">' + etiqueta + '</div></div>';
      }
    } catch (e) {
      $('admin-stats').innerHTML = '<p class="campo-error">' + esc(e.message) + '</p>';
    }
    try {
      var pend = await api('/api/conductores/pendientes');
      var contador = $('admin-pendientes-contador');
      if (contador) contador.textContent = pend.length ? '· ' + pend.length : '';
      $('admin-pendientes').innerHTML = !pend.length
        ? '<p class="ayuda">No hay conductores esperando validación.</p>'
        : pend.map(function (c) {
            return '<div class="tarjeta admin-conductor-card">' +
              '<div class="admin-conductor-banda"><span>MATRÍCULA: ' + esc(c.matricula) + '</span><span>Pendiente</span></div>' +
              '<div class="admin-conductor-cuerpo">' +
                '<strong style="color:var(--azul-marino)">' + esc(c.nombreCompleto) + '</strong>' + (c.carrera ? '<br><small>' + esc(c.carrera) + '</small>' : '') + '<br>' +
                '<small>' + esc(c.correoInstitucional) + '<br>Licencia: ' + esc(c.licenciaVigente || '—') + ' · Pase: ' + esc(c.numeroPaseEstacionamiento || '—') + '<br>Unidad declarada — ' + esc(c.vehiculoDescripcion) + ' · Placas ' + esc(c.placas) + '</small>' +
                '<div class="fila" style="margin-top:10px">' +
                  '<button type="button" class="boton-peligro btn-pequeno" data-accion="rechazar-conductor" data-id="' + c.usuarioId + '">Rechazar</button>' +
                  '<button type="button" class="boton-teal btn-pequeno" data-accion="aprobar-conductor" data-id="' + c.usuarioId + '">Aprobar</button>' +
                '</div>' +
              '</div></div>';
          }).join('');
    } catch (e) {
      $('admin-pendientes').innerHTML = '<p class="campo-error">' + esc(e.message) + '</p>';
    }
    try {
      var repsResp = await api('/api/admin/reportes?pagina=' + state.admin.reportesPagina + '&tamanoPagina=50&buscar=' + encodeURIComponent(state.admin.reportesBuscar));
      var reps = repsResp.reportes || [];
      var bitacora = $('admin-bitacora');
      if (bitacora) {
        if (!repsResp.total) {
          bitacora.textContent = 'Sin reportes registrados. La bitácora se actualiza cuando un alumno envía un reporte.';
        } else {
          var pendReps = reps.filter(function (r) { return Number(r.estado) === 0; }).length;
          var hoy = reps.filter(function (r) { return new Date(r.fecha).toDateString() === new Date().toDateString(); }).length;
          bitacora.textContent = repsResp.total + ' reporte(s) en total · ' + pendReps + ' pendiente(s) en esta página · ' + hoy + ' registrado(s) hoy.';
        }
      }
      $('admin-reportes').innerHTML = '<div class="fila"><input id="admin-reportes-buscar" class="campo" placeholder="Buscar reporte, alumno o motivo" value="' + esc(state.admin.reportesBuscar) + '"><button type="button" class="boton-fantasma btn-pequeno" data-accion="admin-buscar-reportes">Buscar</button></div>' + (!reps.length
        ? '<p class="ayuda">No hay reportes.</p>'
        : reps.map(function (r) {
            return '<div class="reporte-item" style="border-bottom:1px solid var(--borde-suave);padding:10px 0">' +
              '<p><strong>' + esc(r.motivo) + '</strong> · ' + esc(r.reportante) + ' reportó a ' + esc(r.reportado) + ' <span class="insignia gris">' + (ESTADO_REPORTE[r.estado] || '') + '</span><br>' +
              '<small>' + esc(r.descripcion || '') + (r.viajeId ? ' · Viaje #' + r.viajeId : '') + ' · ' + fmtFecha(r.fecha) + '</small>' +
              (r.resolucionAdmin ? '<br><small>Resolución: ' + esc(r.resolucionAdmin) + '</small>' : '') + '</p>' +
              '<div class="fila"><select class="resolver-resuelto" aria-label="Resultado del reporte" style="flex:1"><option value="true">Resolver a favor del reporte</option><option value="false">Desestimar el reporte</option></select>' +
              '<input class="resolver-texto" placeholder="Resolución para el alumno" style="flex:2">' +
              (r.viajeId ? '<button type="button" class="boton-peligro btn-pequeno" data-accion="cancelar-viaje-admin" data-id="' + r.viajeId + '">Cancelar viaje</button>' : '') +
              '<button type="button" class="boton-teal btn-pequeno" data-accion="resolver-reporte" data-id="' + r.id + '">Guardar</button></div>' +
            '</div>';
          }).join('') + adminPaginador('reportes', repsResp));
    } catch (e) {
      $('admin-reportes').innerHTML = '<p class="campo-error">' + esc(e.message) + '</p>';
    }
    try {
      var usResp = await api('/api/admin/usuarios?pagina=' + state.admin.usuariosPagina + '&tamanoPagina=50&buscar=' + encodeURIComponent(state.admin.usuariosBuscar));
      var us = usResp.usuarios || [];
      $('admin-usuarios').innerHTML = '<div class="fila"><input id="admin-usuarios-buscar" class="campo" placeholder="Buscar por nombre, matrícula o correo" value="' + esc(state.admin.usuariosBuscar) + '"><button type="button" class="boton-fantasma btn-pequeno" data-accion="admin-buscar-usuarios">Buscar</button></div>' + (!us.length
        ? '<p class="ayuda">No hay usuarios.</p>'
        : '<div style="overflow-x:auto"><table class="tabla-sencilla"><thead><tr><th>Nombre</th><th>Matrícula</th><th>Rol</th><th>Conductor</th><th>Acción</th></tr></thead><tbody>' +
          us.map(function (u) {
            return '<tr><td>' + esc(u.nombreCompleto) + '<br><small>' + esc(u.correoInstitucional) + '</small></td><td>' + esc(u.matricula) + '</td>' +
              '<td>' + (ROL[u.rol] || '') + '</td><td>' + (ESTADO_CONDUCTOR[u.estadoConductor] || '') + (u.suspendido ? '<br><span class="insignia roja">Suspendido</span>' : '') + '</td>' +
              '<td>' + ((u.estadoConductor === 2 || u.rol === 1) ? '<button type="button" class="boton-peligro btn-pequeno" data-accion="revocar-conductor" data-id="' + u.id + '">Revocar conductor</button> ' : '') + (u.suspendido
                ? '<button type="button" class="boton-teal btn-pequeno" data-accion="reactivar-usuario" data-id="' + u.id + '">Reactivar</button>'
                : '<button type="button" class="boton-peligro btn-pequeno" data-accion="suspender-usuario" data-id="' + u.id + '">Suspender</button>') + '</td></tr>';
          }).join('') + '</tbody></table></div>') + adminPaginador('usuarios', usResp);
    } catch (e) {
      $('admin-usuarios').innerHTML = '<p class="campo-error">' + esc(e.message) + '</p>';
    }
  }

  /* ---------------- Modales: calificar y reportar ---------------- */
  function abrirModalCalificar(viajeId, personaId, titulo) {
    $('calificar-viaje-id').value = viajeId;
    $('calificar-persona-id').value = personaId;
    $('calificar-titulo').textContent = titulo || 'Calificar al conductor';
    $('calificar-comentario').value = '';
    mostrarErrorCampo('calificar-error', '');
    $('modal-calificar').classList.remove('oculto');
  }
  function abrirModalReportar(reportadoId, viajeId) {
    $('reportar-reportado-id').value = reportadoId;
    $('reportar-viaje-id').value = viajeId || '';
    $('reportar-descripcion').value = '';
    mostrarErrorCampo('reportar-error', '');
    $('modal-reportar').classList.remove('oculto');
  }

  /* ---------------- Acciones delegadas ---------------- */
  document.addEventListener('click', async function (e) {
    var t = e.target.closest('[data-accion]');
    if (!t) return;
    var accion = t.dataset.accion;
    try {
      if (accion === 'ver-viaje') abrirDetalle(t.dataset.id);
      else if (accion === 'ver-perfil') {
        e.stopPropagation();
        abrirPerfilPublico(t.dataset.id, $('vista-detalle').classList.contains('activa') ? 'detalle' : 'resultados');
      }
      else if (accion === 'chip-ruta' || accion === 'usar-favorita') {
        $('buscar-origen').value = t.dataset.origen;
        $('buscar-destino').value = t.dataset.destino;
        state.busqueda.origen = t.dataset.origen;
        state.busqueda.destino = t.dataset.destino;
        state.busqueda.fecha = $('buscar-fecha').value;
        state.busqueda.minLugares = $('buscar-lugares').value;
        mostrarVista('resultados');
        ejecutarBusqueda();
      }
      else if (accion === 'quitar-favorita') {
        if (!confirm('¿Quitar esta ruta de tus favoritas?')) return;
        await api('/api/rutas-favoritas/' + t.dataset.id, { method: 'DELETE' });
        mostrarMensaje('exito', 'Ruta favorita eliminada.');
        cargarFavoritas();
      }
      else if (accion === 'ir-publicar') mostrarVista('publicar');
      else if (accion === 'ir-misviajes') { state.tabMisViajes = 'conductor'; mostrarVista('misviajes'); }
      else if (accion === 'solicitar') solicitarLugar(t.dataset.id, t);
      else if (accion === 'asiento') {
        var indice = Number(t.dataset.indice);
        var detalle = state.detalle;
        if (!detalle) return;
        var ocupados = Number(detalle.viaje.lugaresTotales) - Number(detalle.viaje.lugaresDisponibles);
        var libres = [];
        $$('.asiento[data-indice]').forEach(function (b) { if (!b.disabled) libres.push(b); });
        var pos = libres.indexOf(t);
        // Regla simple: se eligen los primeros N asientos libres seguidos.
        var nuevo = t.classList.contains('seleccionado') ? Math.max(1, pos) : pos + 1;
        nuevo = Math.min(Math.max(1, nuevo), Number(detalle.viaje.lugaresDisponibles));
        state.asientosElegidos = nuevo;
        libres.forEach(function (b, i) {
          b.classList.toggle('seleccionado', i < nuevo);
          b.setAttribute('aria-pressed', String(i < nuevo));
        });
        actualizarTotalDetalle();
      }
      else if (accion === 'cancelar-reserva') {
        if (!confirm('¿Cancelar esta reserva? El lugar volverá a estar disponible.')) return;
        await api('/api/reservas/' + t.dataset.id, { method: 'DELETE' });
        mostrarMensaje('exito', 'Reserva cancelada. El lugar volvió a estar disponible.');
        if ($('vista-detalle').classList.contains('activa')) abrirDetalle(state.detalleViajeId);
        else cargarMisViajes();
      }
      else if (accion === 'cancelar-viaje') {
        if (!confirm('¿Cancelar este viaje? Se avisará a los pasajeros con reserva.')) return;
        await api('/api/viajes/' + t.dataset.id, { method: 'DELETE' });
        mostrarMensaje('exito', 'Viaje cancelado y pasajeros avisados.');
        cargarMisViajes();
      }
      else if (accion === 'tab-misviajes') { state.tabMisViajes = t.dataset.tab; renderMisViajes(); }
      else if (accion === 'ver-solicitudes') {
        var cont = $('solicitudes-' + t.dataset.id);
        if (cont) cargarSolicitudes(t.dataset.id, cont);
      }
      else if (accion === 'aceptar-reserva') {
        await api('/api/reservas/' + t.dataset.id + '/aceptar', { method: 'POST' });
        mostrarMensaje('exito', 'Reserva aceptada. El pasajero ya fue avisado.');
        cargarSolicitudes(t.dataset.viaje, $('solicitudes-' + t.dataset.viaje));
        cargarMisViajes();
      }
      else if (accion === 'rechazar-reserva') {
        if (!confirm('¿Rechazar esta solicitud? El lugar volverá a estar disponible.')) return;
        await api('/api/reservas/' + t.dataset.id + '/rechazar', { method: 'POST' });
        mostrarMensaje('exito', 'Reserva rechazada. El lugar volvió a estar disponible.');
        cargarSolicitudes(t.dataset.viaje, $('solicitudes-' + t.dataset.viaje));
        cargarMisViajes();
      }
      else if (accion === 'editar-viaje') abrirModalEditarViaje(t.dataset.id);
      else if (accion === 'compartir-viaje') compartirViaje(t.dataset.id);
      else if (accion === 'abrir-chat') abrirChat(t.dataset.id);
      else if (accion === 'calificar') {
        var viajeId = t.dataset.viaje;
        var v = await api('/api/viajes/' + viajeId);
        abrirModalCalificar(viajeId, v.conductorId, 'Calificar a ' + v.conductorNombre);
      }
      else if (accion === 'calificar-pasajero') {
        abrirModalCalificar(t.dataset.viaje, t.dataset.persona, 'Calificar a ' + t.dataset.nombre);
      }
      else if (accion === 'reportar') abrirModalReportar(t.dataset.id, t.dataset.viaje);
      else if (accion === 'abrir-notif') {
        await api('/api/notificaciones/' + t.dataset.id + '/leer', { method: 'POST' });
        actualizarBadge();
        if (t.dataset.viaje) abrirDetalle(t.dataset.viaje);
        else cargarNotificaciones();
      }
      else if (accion === 'admin-buscar-usuarios') {
        state.admin.usuariosBuscar = ($('admin-usuarios-buscar').value || '').trim();
        state.admin.usuariosPagina = 1;
        cargarAdmin();
      }
      else if (accion === 'admin-buscar-reportes') {
        state.admin.reportesBuscar = ($('admin-reportes-buscar').value || '').trim();
        state.admin.reportesPagina = 1;
        cargarAdmin();
      }
      else if (accion === 'admin-pagina') {
        if (t.dataset.tipo === 'usuarios') state.admin.usuariosPagina = Number(t.dataset.pagina) || 1;
        if (t.dataset.tipo === 'reportes') state.admin.reportesPagina = Number(t.dataset.pagina) || 1;
        cargarAdmin();
      }
      else if (accion === 'aprobar-conductor' || accion === 'rechazar-conductor') {
        var ruta = accion === 'aprobar-conductor' ? 'aprobar' : 'rechazar';
        await api('/api/conductores/' + t.dataset.id + '/' + ruta, { method: 'POST' });
        toast('Acción ejecutada correctamente');
        cargarAdmin();
      }
      else if (accion === 'suspender-usuario' || accion === 'reactivar-usuario') {
        var ruta2 = accion === 'suspender-usuario' ? 'suspender' : 'reactivar';
        if (!confirm(accion === 'suspender-usuario' ? '¿Suspender esta cuenta? No podrá iniciar sesión.' : '¿Reactivar esta cuenta?')) return;
        await api('/api/admin/usuarios/' + t.dataset.id + '/' + ruta2, { method: 'POST' });
        mostrarMensaje('exito', accion === 'suspender-usuario' ? 'Cuenta suspendida.' : 'Cuenta reactivada.');
        cargarAdmin();
      }
      else if (accion === 'revocar-conductor') {
        if (!confirm('¿Revocar el permiso? Se desactivarán sus vehículos y se cancelarán sus viajes futuros.')) return;
        await api('/api/admin/usuarios/' + t.dataset.id + '/revocar-conductor', { method: 'POST' });
        mostrarMensaje('exito', 'Permiso de conductor revocado.');
        cargarAdmin();
      }
      else if (accion === 'cancelar-viaje-admin') {
        if (!confirm('¿Cancelar este viaje? Se notificará a los pasajeros.')) return;
        await api('/api/admin/viajes/' + t.dataset.id + '/cancelar', { method: 'POST' });
        mostrarMensaje('exito', 'Viaje cancelado y pasajeros notificados.');
        cargarAdmin();
      }
      else if (accion === 'resolver-reporte') {
        var item = t.closest('.reporte-item');
        var resuelto = item.querySelector('.resolver-resuelto').value === 'true';
        var resolucion = item.querySelector('.resolver-texto').value.trim();
        await api('/api/admin/reportes/' + t.dataset.id + '/resolver', { method: 'POST', body: { resuelto: resuelto, resolucion: resolucion || null } });
        mostrarMensaje('exito', 'Reporte actualizado.');
        cargarAdmin();
      }
    } catch (err) {
      mostrarMensaje('error', err.message);
    }
  });

  // Tarjetas clicables también con teclado (Enter).
  document.addEventListener('keydown', function (e) {
    if (e.key === 'Enter' && e.target.matches && e.target.matches('.viaje-card[data-accion]')) {
      e.target.click();
    }
  });

  /* ---------------- Listeners de formularios y botones ---------------- */
  function init() {
    cargarNoLeidos();
    actualizarBadgeMensajes();
    if ('serviceWorker' in navigator) {
      navigator.serviceWorker.register('/sw.js?v=12', { updateViaCache: 'none' }).catch(function () { /* sin SW no pasa nada: la app sigue funcionando */ });
    }

    // Manejo de conexión Offline / Online
    window.addEventListener('online', function () {
      var bo = $('banner-offline');
      if (bo) bo.classList.add('oculto');
      toast('Conexión a internet restaurada');
      if (haySignalR() && state.signalR.estado !== 'conectado') conectarSignalR();
    });
    window.addEventListener('offline', function () {
      var bo = $('banner-offline');
      if (bo) bo.classList.remove('oculto');
      toast('Sin conexión a internet. Mostrando datos locales.');
    });
    if (!navigator.onLine) {
      var bo = $('banner-offline');
      if (bo) bo.classList.remove('oculto');
    }

    // Instalación PWA (beforeinstallprompt)
    var promptInstalacion = null;
    window.addEventListener('beforeinstallprompt', function (e) {
      e.preventDefault();
      promptInstalacion = e;
      var banner = $('pwa-install-banner');
      if (banner && !sessionStorage.getItem('pwa_banner_dismissed')) {
        banner.classList.remove('oculto');
      }
    });
    var btnInstalar = $('btn-instalar-pwa');
    if (btnInstalar) {
      btnInstalar.addEventListener('click', async function () {
        if (!promptInstalacion) return;
        promptInstalacion.prompt();
        var res = await promptInstalacion.userChoice;
        if (res.outcome === 'accepted') {
          toast('¡Gracias por instalar Cardi Raite!');
        }
        promptInstalacion = null;
        var banner = $('pwa-install-banner');
        if (banner) banner.classList.add('oculto');
      });
    }
    var btnCerrarBanner = $('btn-cerrar-pwa-banner');
    if (btnCerrarBanner) {
      btnCerrarBanner.addEventListener('click', function () {
        var banner = $('pwa-install-banner');
        if (banner) banner.classList.add('oculto');
        sessionStorage.setItem('pwa_banner_dismissed', '1');
      });
    }

    // Navegación inferior
    $$('#nav-inferior button').forEach(function (b) {
      b.addEventListener('click', function () {
        if (!state.usuario) { mostrarVista('auth'); return; }
        mostrarVista(b.dataset.vista);
      });
    });

    // Auth
    $('btn-tab-login').addEventListener('click', function () { cambiarTabAuth(false); });
    $('btn-tab-registro').addEventListener('click', function () { cambiarTabAuth(true); });
    $('link-registro').addEventListener('click', function () { cambiarTabAuth(true); });
    $('btn-volver-login').addEventListener('click', function () { cambiarTabAuth(false); });
    // Verificación de correo (Fase 1): enviar el código, reenviarlo
    // y volver al inicio de sesión.
    $('form-verificacion').addEventListener('submit', function (e) {
      e.preventDefault();
      mostrarErrorCampo('verif-error', '');
      var codigo = $('verif-codigo').value.trim();
      if (!/^\d{6}$/.test(codigo)) { mostrarErrorCampo('verif-error', 'El código debe tener exactamente 6 dígitos.'); return; }
      verificarCodigo(codigo, e.target.querySelector('button[type="submit"]'));
    });
    $('btn-reenviar-codigo').addEventListener('click', function () { reenviarCodigo(this); });
    $('btn-volver-verificacion').addEventListener('click', function () { cambiarTabAuth(false); });
    // Ojo mostrar/ocultar contraseña (login y registro).
    function alternarOjo(botonId, inputId) {
      var btn = $(botonId);
      if (!btn) return;
      btn.addEventListener('click', function () {
        var input = $(inputId);
        input.type = input.type === 'password' ? 'text' : 'password';
      });
    }
    alternarOjo('btn-ojo-login', 'login-pass');
    alternarOjo('btn-ojo-registro', 'reg-pass');
    // ¿Olvidaste tu contraseña? Aún no hay recuperación automática:
    // se le dice al alumno dónde pedir ayuda.
    $('link-olvido').addEventListener('click', function () {
      mostrarMensaje('info', 'Para restablecer tu contraseña, pide ayuda en Servicios Escolares de la UTTT con tu matrícula. La recuperación automática llegará en una próxima versión.');
    });
    // Medidor de fuerza de contraseña (registro): débil / buena / segura.
    function actualizarMedidor() {
      var pass = $('reg-pass').value;
      var barra = $('medidor-pass-barra');
      var texto = $('medidor-pass-texto');
      if (!barra || !texto) return;
      var puntos = 0;
      if (pass.length >= 8) puntos++;
      if (/\d/.test(pass)) puntos++;
      if (pass.length >= 12) puntos++;
      if (/[A-Z]/.test(pass) || /[^A-Za-z0-9]/.test(pass)) puntos++;
      var pct = [8, 30, 60, 85, 100][puntos];
      var etiqueta = puntos <= 1 ? 'Débil' : puntos === 2 ? 'Buena' : 'Segura';
      var color = puntos <= 1 ? '#DC2626' : puntos === 2 ? '#D97706' : '#2275D7';
      barra.style.width = pct + '%';
      barra.style.background = color;
      texto.textContent = etiqueta;
      texto.style.color = color;
    }
    $('reg-pass').addEventListener('input', actualizarMedidor);
    // Las carreras se eligen con radio-opciones (Stitch pantalla 2).
    $$('#reg-carreras label').forEach(function (lab) {
      lab.addEventListener('click', function () {
        $$('#reg-carreras label').forEach(function (l) { l.classList.remove('seleccionada'); });
        lab.classList.add('seleccionada');
      });
    });
    $('form-login').addEventListener('submit', function (e) {
      e.preventDefault();
      mostrarErrorCampo('login-error', '');
      var correo = $('login-correo').value.trim();
      var pass = $('login-pass').value;
      if (!correo || !pass) { mostrarErrorCampo('login-error', 'Escribe tu correo y tu contraseña.'); return; }
      iniciarSesion(correo, pass, e.target.querySelector('button[type="submit"]'));
    });
    $('form-registro').addEventListener('submit', function (e) {
      e.preventDefault();
      mostrarErrorCampo('registro-error', '');
      var nombre = $('reg-nombre').value.trim();
      var matricula = $('reg-matricula').value.trim();
      var correo = $('reg-correo').value.trim();
      var telefono = $('reg-telefono').value.trim();
      var pass = $('reg-pass').value;
      if (!nombre || !matricula || !correo || !telefono || !pass) { mostrarErrorCampo('registro-error', 'Completa todos los campos obligatorios.'); return; }
      if (!correo.toLowerCase().endsWith('@uttt.edu.mx')) { mostrarErrorCampo('registro-error', 'El correo debe ser institucional (terminar en @uttt.edu.mx).'); return; }
      if (pass.length < 8 || !/\d/.test(pass)) { mostrarErrorCampo('registro-error', 'La contraseña debe tener al menos 8 caracteres y al menos un número.'); return; }
      if (!$('reg-conducta').checked) { mostrarErrorCampo('registro-error', 'Para crear tu cuenta debes aceptar el Código de Conducta y Movilidad Solidaria UTTT.'); return; }
      var carreraElegida = (document.querySelector('input[name="reg-carrera-radio"]:checked') || {}).value || null;
      registrarse({
        nombreCompleto: nombre, matricula: matricula, correoInstitucional: correo,
        password: pass, telefono: telefono,
        fotoPerfilUrl: null, contactoEmergencia: $('reg-emergencia').value.trim() || null,
        carrera: carreraElegida
      }, e.target.querySelector('button[type="submit"]'));
    });

    // Buscar
    $('form-buscar').addEventListener('submit', function (e) {
      e.preventDefault();
      mostrarErrorCampo('buscar-error', '');
      var origen = $('buscar-origen').value.trim();
      var destino = $('buscar-destino').value.trim();
      var fecha = $('buscar-fecha').value;
      if (origen && destino && origen.toLowerCase() === destino.toLowerCase()) { mostrarErrorCampo('buscar-error', 'El origen y el destino no pueden ser iguales.'); return; }
      if (fecha && fecha < hoyISO()) { mostrarErrorCampo('buscar-error', 'La fecha no puede ser en el pasado.'); return; }
      state.busqueda.origen = origen;
      state.busqueda.destino = destino;
      state.busqueda.fecha = fecha;
      state.busqueda.minLugares = $('buscar-lugares').value;
      state.busqueda.ordenar = $('filtro-ordenar').value;
      mostrarVista('resultados');
      ejecutarBusqueda();
    });
    $('btn-guardar-ruta').addEventListener('click', guardarRutaFavorita);
    $('btn-intercambiar').addEventListener('click', function () {
      var o = $('buscar-origen').value;
      $('buscar-origen').value = $('buscar-destino').value;
      $('buscar-destino').value = o;
    });
    // Avatar de la cabecera → Perfil.
    $('header-avatar').addEventListener('click', function () { mostrarVista('perfil'); });
    $('btn-volver-buscar').addEventListener('click', function () { mostrarVista('buscar'); });
    $('btn-aplicar-filtros').addEventListener('click', function () {
      state.busqueda.ordenar = $('filtro-ordenar').value;
      state.busqueda.aportacionMax = $('filtro-aportacion').value;
      state.busqueda.soloVerificados = $('filtro-verificados').checked;
      state.busqueda.horaDesde = $('filtro-hora-desde').value;
      state.busqueda.horaHasta = $('filtro-hora-hasta').value;
      ejecutarBusqueda();
    });
    $('btn-limpiar-filtros').addEventListener('click', function () {
      $('filtro-ordenar').value = 'hora';
      $('filtro-aportacion').value = '';
      $('filtro-verificados').checked = false;
      $('filtro-hora-desde').value = '';
      $('filtro-hora-hasta').value = '';
      state.busqueda.ordenar = 'hora';
      state.busqueda.aportacionMax = '';
      state.busqueda.soloVerificados = false;
      state.busqueda.horaDesde = '';
      state.busqueda.horaHasta = '';
      ejecutarBusqueda();
    });

    // Detalle
    $('btn-volver-resultados').addEventListener('click', function () { mostrarVista('resultados'); });

    // Publicar
    $('pub-tipo').addEventListener('change', function () {
      $('pub-dias-wrap').classList.toggle('oculto', $('pub-tipo').value !== '1');
    });
    $('pub-regreso').addEventListener('change', function () {
      $('pub-regreso-campos').classList.toggle('oculto', !$('pub-regreso').checked);
      if ($('pub-regreso').checked && $('pub-fecha').value) $('pub-regreso-fecha').value = $('pub-fecha').value;
    });
    $('pub-anterior').addEventListener('click', function () { if (state.pubPaso > 1) mostrarPaso(state.pubPaso - 1); });
    $('pub-siguiente').addEventListener('click', function () {
      if (validarPaso(state.pubPaso)) mostrarPaso(Math.min(5, state.pubPaso + 1));
    });
    $('pub-publicar').addEventListener('click', function () { publicarViaje(this); });
    $('btn-ir-conductor').addEventListener('click', function () {
      mostrarVista('perfil');
      setTimeout(function () { var el = $('tarjeta-conductor'); if (el) el.scrollIntoView({ behavior: 'smooth' }); }, 100);
    });

    // Chat
    $('btn-volver-mensajes').addEventListener('click', function () { mostrarVista('mensajes'); });
    // Respuestas rápidas: escriben el mensaje en el campo (el alumno lo envía).
    $$('#chat-respuestas [data-respuesta]').forEach(function (chip) {
      chip.addEventListener('click', function () {
        $('chat-input').value = chip.dataset.respuesta;
        $('chat-input').focus();
      });
    });
    $('form-chat').addEventListener('submit', function (e) {
      e.preventDefault();
      var texto = $('chat-input').value.trim();
      if (!texto) return;
      if (texto.length > 1000) { mostrarMensaje('error', 'El mensaje no puede tener más de 1000 caracteres.'); return; }
      enviarMensaje(texto, $('btn-enviar-chat'));
    });

    // Perfil
    $('btn-salir').addEventListener('click', function () { cerrarSesion(false); mostrarMensaje('info', 'Sesión cerrada. Hasta luego.'); });
    $('btn-salir-admin').addEventListener('click', function () { cerrarSesion(false); mostrarMensaje('info', 'Sesión administrativa cerrada.'); });
    $('btn-ir-admin').addEventListener('click', function () { mostrarVista('admin'); });
    // Gestión universitaria: filas que llevan a cada sección con datos reales.
    $('gestion-editar-perfil').addEventListener('click', function () {
      var f = $('form-perfil');
      if (f) f.scrollIntoView({ behavior: 'smooth' });
      var n = $('perfil-nombre');
      if (n) n.focus();
    });
    $('gestion-vehiculos').addEventListener('click', function () {
      var l = $('lista-vehiculos');
      if (l) l.scrollIntoView({ behavior: 'smooth' });
    });
    $('gestion-rutas').addEventListener('click', function () { mostrarVista('buscar'); });
    $('btn-volver-admin').addEventListener('click', function () { mostrarVista('perfil'); });
    $('btn-volver-perfil-publico').addEventListener('click', function () {
      mostrarVista(state.perfilPublicoOrigen === 'detalle' ? 'detalle' : 'resultados');
    });
    $('btn-notificaciones').addEventListener('click', function () { mostrarVista('notificaciones'); });
    $('btn-volver-notif').addEventListener('click', function () { mostrarVista('buscar'); });
    $('form-perfil').addEventListener('submit', async function (e) {
      e.preventDefault();
      var boton = e.target.querySelector('button[type="submit"]');
      boton.disabled = true;
      try {
        await api('/api/usuarios/yo', {
          method: 'PUT',
          body: {
            nombreCompleto: $('perfil-nombre').value.trim() || null,
            telefono: $('perfil-telefono').value.trim() || null,
            carrera: $('perfil-carrera').value.trim() || null,
            contactoEmergencia: $('perfil-emergencia').value.trim() || null
          }
        });
        cargarPerfil();
        mostrarMensaje('exito', 'Perfil actualizado.');
      } catch (err) { mostrarMensaje('error', err.message); }
      finally { boton.disabled = false; }
    });
    // Foto de perfil: elegir, previsualizar, subir o quitar.
    $('perfil-foto-archivo').addEventListener('change', function (e) {
      elegirFoto(e.target.files && e.target.files[0]);
    });
    $('btn-guardar-foto').addEventListener('click', async function () {
      var estado = $('foto-estado');
      if (!fotoElegida) { estado.textContent = 'Elige una foto primero.'; return; }
      var boton = $('btn-guardar-foto');
      boton.disabled = true;
      estado.textContent = 'Subiendo foto…';
      try {
        var blob = await redimensionarFoto(fotoElegida);
        var form = new FormData();
        form.append('foto', blob, 'foto.jpg');
        await apiFormData('/api/usuarios/yo/foto', form);
        fotoElegida = null;
        $('perfil-foto-archivo').value = '';
        estado.textContent = 'Foto guardada.';
        mostrarMensaje('exito', 'Tu foto de perfil se actualizó.');
        await cargarPerfil();
      } catch (e) { estado.textContent = e.message; }
      finally { boton.disabled = false; }
    });
    $('btn-quitar-foto').addEventListener('click', async function () {
      var estado = $('foto-estado');
      if (!window.confirm('¿Quitar tu foto de perfil? Volverás a verte con tus iniciales.')) return;
      estado.textContent = 'Quitando foto…';
      try {
        await api('/api/usuarios/yo/foto', { method: 'DELETE' });
        fotoElegida = null;
        $('perfil-foto-archivo').value = '';
        estado.textContent = 'Foto eliminada.';
        mostrarMensaje('exito', 'Tu foto de perfil se eliminó.');
        await cargarPerfil();
      } catch (e) { estado.textContent = e.message; }
    });
    $('form-conductor').addEventListener('submit', async function (e) {
      e.preventDefault();
      mostrarErrorCampo('conductor-error', '');

      var lic = $('cond-licencia').value.trim();
      var pase = $('cond-pase').value.trim();
      var marca = $('cond-marca').value.trim();
      var modelo = $('cond-modelo').value.trim();
      var anio = Number($('cond-anio').value);
      var color = $('cond-color').value.trim();
      var placasRaw = $('cond-placas').value.trim();
      var tarjeta = $('cond-tarjeta').value.trim();
      var asientos = Number($('cond-asientos').value);

      if (!lic) { mostrarErrorCampo('conductor-error', 'La licencia de conducir es obligatoria.'); return; }
      if (!pase) { mostrarErrorCampo('conductor-error', 'El número de pase de estacionamiento es obligatorio.'); return; }
      if (!marca) { mostrarErrorCampo('conductor-error', 'La marca del vehículo es obligatoria.'); return; }
      if (!modelo) { mostrarErrorCampo('conductor-error', 'El modelo del vehículo es obligatorio.'); return; }
      if (!anio || anio < 1980 || anio > 2030) { mostrarErrorCampo('conductor-error', 'El año del vehículo debe estar entre 1980 y 2030.'); return; }
      if (!color) { mostrarErrorCampo('conductor-error', 'El color del vehículo es obligatorio.'); return; }
      if (!placasRaw) { mostrarErrorCampo('conductor-error', 'Las placas del vehículo son obligatorias.'); return; }

      var placasLimpia = placasRaw.replace(/[\s-]/g, '').toUpperCase();
      if (placasLimpia.length < 5 || placasLimpia.length > 8 || !/^[A-Z0-9]+$/.test(placasLimpia)) {
        mostrarErrorCampo('conductor-error', 'Las placas deben tener entre 5 y 8 caracteres alfanuméricos (ej. HPX742A o HPX-742-A).');
        return;
      }

      if (!tarjeta) { mostrarErrorCampo('conductor-error', 'La tarjeta de circulación es obligatoria.'); return; }
      if (!Number.isInteger(asientos) || asientos < 1 || asientos > 15) { mostrarErrorCampo('conductor-error', 'Los asientos para pasajeros deben ser entre 1 y 15.'); return; }

      var boton = e.target.querySelector('button[type="submit"]');
      boton.disabled = true;
      try {
        var resp = await api('/api/conductores/registrar-vehiculo', {
          method: 'POST',
          body: {
            licenciaVigente: lic,
            numeroPaseEstacionamiento: pase,
            marca: marca,
            modelo: modelo,
            anio: anio,
            color: color,
            placas: placasLimpia,
            tarjetaCirculacion: tarjeta,
            asientosPasajeros: asientos
          }
        });
        mostrarMensaje('exito', (resp && resp.mensaje) || 'Vehículo registrado exitosamente.');
        $('cond-marca').value = '';
        $('cond-modelo').value = '';
        $('cond-color').value = '';
        $('cond-placas').value = '';
        $('cond-tarjeta').value = '';
        await cargarPerfil();
      } catch (err) { mostrarErrorCampo('conductor-error', err.message); }
      finally { boton.disabled = false; }
    });

    // Modal: editar viaje
    $('btn-cerrar-editar-viaje').addEventListener('click', function () { $('modal-editar-viaje').classList.add('oculto'); });
    $('modal-editar-viaje').addEventListener('click', function (e) { if (e.target === this) this.classList.add('oculto'); });
    $('form-editar-viaje').addEventListener('submit', function (e) {
      e.preventDefault();
      guardarEdicionViaje(e.target.querySelector('button[type="submit"]'));
    });

    // Modales
    $('btn-cerrar-calificar').addEventListener('click', function () { $('modal-calificar').classList.add('oculto'); });
    $('btn-cerrar-reportar').addEventListener('click', function () { $('modal-reportar').classList.add('oculto'); });
    $('modal-calificar').addEventListener('click', function (e) { if (e.target === this) this.classList.add('oculto'); });
    $('modal-reportar').addEventListener('click', function (e) { if (e.target === this) this.classList.add('oculto'); });
    $('form-calificar').addEventListener('submit', async function (e) {
      e.preventDefault();
      var boton = e.target.querySelector('button[type="submit"]');
      boton.disabled = true;
      try {
        await api('/api/calificaciones', {
          method: 'POST',
          body: {
            viajeId: Number($('calificar-viaje-id').value),
            calificadoId: Number($('calificar-persona-id').value),
            puntuacion: Number($('calificar-puntuacion').value),
            comentario: $('calificar-comentario').value.trim() || null
          }
        });
        $('modal-calificar').classList.add('oculto');
        mostrarMensaje('exito', 'Gracias por tu calificación.');
        cargarMisViajes();
      } catch (err) { mostrarErrorCampo('calificar-error', err.message); }
      finally { boton.disabled = false; }
    });
    $('form-reportar').addEventListener('submit', async function (e) {
      e.preventDefault();
      var descripcion = $('reportar-descripcion').value.trim();
      if (!descripcion) { mostrarErrorCampo('reportar-error', 'Cuéntanos brevemente qué pasó.'); return; }
      var boton = e.target.querySelector('button[type="submit"]');
      boton.disabled = true;
      try {
        await api('/api/reportes', {
          method: 'POST',
          body: {
            reportadoId: Number($('reportar-reportado-id').value),
            viajeId: $('reportar-viaje-id').value ? Number($('reportar-viaje-id').value) : null,
            motivo: $('reportar-motivo').value,
            descripcion: descripcion
          }
        });
        $('modal-reportar').classList.add('oculto');
        mostrarMensaje('exito', 'Reporte enviado. Un administrador lo revisará.');
        cargarMisReportes();
      } catch (err) { mostrarErrorCampo('reportar-error', err.message); }
      finally { boton.disabled = false; }
    });

    // Sesión guardada
    var usuarioGuardado = localStorage.getItem('cr_usuario');
    if (usuarioGuardado) {
      try { state.usuario = JSON.parse(usuarioGuardado); } catch (e) { state.usuario = null; }
      $('btn-notificaciones').classList.remove('oculto');
      api('/api/usuarios/yo').then(function (yo) {
        state.usuario = {
          usuarioId: yo.id, nombreCompleto: yo.nombreCompleto, correoInstitucional: yo.correoInstitucional,
          rol: yo.rol, estadoConductor: yo.estadoConductor
        };
        localStorage.setItem('cr_usuario', JSON.stringify(state.usuario));
        aplicarModoAdministrador();
        actualizarAvatarHeader(yo.nombreCompleto, yo.fotoPerfilUrl);
        actualizarBadge();
        conectarSignalR();
        mostrarVista(esAdmin() ? 'admin' : 'buscar');
        // Deep link: #viaje-{id} abre ese viaje directamente.
        var m = (location.hash || '').match(/^#viaje-(\d+)$/);
        if (m) abrirDetalle(Number(m[1]));
      }).catch(function () {
        // 401 ya llama a cerrarSesion dentro de api(); otros errores dejan la vista de login.
        if (!state.usuario) mostrarVista('auth');
      });
    } else {
      mostrarVista('auth');
    }
  }

  document.addEventListener('DOMContentLoaded', init);
})();
