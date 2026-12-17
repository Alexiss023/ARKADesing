"use strict";

// ======================================================
// ARKA DESING - GESTIÓN DE DISEÑOS
// Consulta, registro, edición, aprobación y eliminación
// Usa los archivos comunes: API (api.js) y Menu (menu.js)
// ======================================================

const API_DISENOS = "/api/Diseno";

let disenos = [];
let idEditando = null;
let mensajeTimer = null;

const $ = (id) => document.getElementById(id);

// ======================================================
// UTILIDADES
// ======================================================

const escapar = (valor) => API.escapar(valor);

const tieneRol = (...roles) => API.tieneRol(...roles);

// ======================================================
// MENSAJES
// ======================================================

function mostrarMensaje(texto, tipo = "success") {

    const elemento = $("mensaje");

    clearTimeout(mensajeTimer);

    elemento.textContent = texto;
    elemento.className = `d-message show ${tipo}`;

    mensajeTimer = setTimeout(() => {
        elemento.classList.remove("show");
    }, 5500);
}

// ======================================================
// CONSULTAR DISEÑOS
// ======================================================

async function cargarDisenos() {

    const tabla = $("tablaDisenos");

    tabla.innerHTML = `
        <tr>
            <td colspan="8" class="d-empty">
                Cargando diseños...
            </td>
        </tr>
    `;

    $("btnRecargar").disabled = true;
    $("btnBuscar").disabled = true;

    try {

        const parametros = new URLSearchParams();

        const idDetalle = $("filtroDetalle").value.trim();
        const idPedido = $("filtroPedido").value.trim();
        const estado = $("filtroEstado").value;

        if (idDetalle) parametros.set("idDetalle", idDetalle);
        if (idPedido) parametros.set("idPedido", idPedido);
        if (estado) parametros.set("estado", estado);

        const consulta = parametros.toString();

        const url = consulta
            ? `${API_DISENOS}?${consulta}`
            : API_DISENOS;

        const resultado = await API.llamar(url);

        if (!Array.isArray(resultado)) {
            throw new Error("La API no devolvió una lista válida de diseños.");
        }

        disenos = resultado;

        actualizarEstadisticas();
        mostrarDisenos();

    } catch (error) {

        tabla.innerHTML = `
            <tr>
                <td colspan="8" class="d-empty">
                    No fue posible cargar los diseños.
                </td>
            </tr>
        `;

        mostrarMensaje(error.message, "error");

    } finally {

        $("btnRecargar").disabled = false;
        $("btnBuscar").disabled = false;
    }
}

// ======================================================
// ESTADÍSTICAS
// ======================================================

function actualizarEstadisticas() {

    const contar = (estado) => disenos.filter(
        d => String(d.estadoAprobacion).toLowerCase() === estado
    ).length;

    $("totalDisenos").textContent = disenos.length;
    $("disenosPendientes").textContent = contar("pendiente");
    $("disenosAprobados").textContent = contar("aprobado");
    $("disenosRechazados").textContent = contar("rechazado");
}

// ======================================================
// ESTADOS DE APROBACIÓN
// ======================================================

function obtenerEstado(estado) {

    const estados = {
        pendiente: { nombre: "Pendiente", clase: "d-pending" },
        aprobado: { nombre: "Aprobado", clase: "d-approved" },
        rechazado: { nombre: "Rechazado", clase: "d-rejected" }
    };

    const clave = String(estado || "").toLowerCase();

    return estados[clave] || {
        nombre: escapar(estado),
        clase: ""
    };
}

// ======================================================
// FECHAS
// ======================================================

function formatearFecha(fecha) {

    if (!fecha) return "No disponible";

    const valor = new Date(fecha);

    if (Number.isNaN(valor.getTime())) {
        return "No disponible";
    }

    return valor.toLocaleString("es-HN", {
        year: "numeric",
        month: "2-digit",
        day: "2-digit",
        hour: "2-digit",
        minute: "2-digit"
    });
}

// ======================================================
// MOSTRAR DIRECCIÓN DEL ARCHIVO
// ======================================================

function mostrarArchivo(url) {

    const valor = String(url || "").trim();

    if (!valor) return "Sin archivo";

    try {

        const direccion = new URL(valor);

        if (
            direccion.protocol === "https:" ||
            direccion.protocol === "http:"
        ) {
            return `
                <a
                    class="d-file-link"
                    href="${escapar(direccion.href)}"
                    target="_blank"
                    rel="noopener noreferrer"
                    title="Abrir archivo del diseño">
                    Ver archivo ↗
                </a>
            `;
        }

    } catch {
        // Si no es una URL válida, solo se muestra como texto.
    }

    return escapar(valor);
}

// ======================================================
// MOSTRAR DISEÑOS Y APLICAR BÚSQUEDA
// ======================================================

function mostrarDisenos() {

    const tabla = $("tablaDisenos");

    const busqueda = $("buscarDiseno")
        .value
        .trim()
        .toLowerCase();

    const filtrados = disenos.filter(diseno => {

        const valores = [
            diseno.idDiseno,
            diseno.idDetalle,
            diseno.idUsuario,
            diseno.archivoUrl,
            diseno.version,
            diseno.estadoAprobacion,
            formatearFecha(diseno.fechaSubida)
        ];

        return valores.some(valor =>
            String(valor ?? "").toLowerCase().includes(busqueda)
        );
    });

    $("contadorDisenos").textContent =
        `${filtrados.length} de ${disenos.length} diseños`;

    if (filtrados.length === 0) {

        tabla.innerHTML = `
            <tr>
                <td colspan="8" class="d-empty">
                    No se encontraron diseños con esos criterios.
                </td>
            </tr>
        `;

        return;
    }

    const puedeEditar = tieneRol("administrador", "disenador");
    const puedeAprobar = tieneRol("administrador", "vendedor");
    const puedeEliminar = tieneRol("administrador");

    tabla.innerHTML = filtrados.map(diseno => {

        const estado = obtenerEstado(diseno.estadoAprobacion);
        const estadoActual = String(diseno.estadoAprobacion).toLowerCase();

        let botones = "";

        if (puedeEditar) {
            botones += `
                <button type="button" class="d-action"
                    data-accion="editar" data-id="${Number(diseno.idDiseno)}">
                    Editar
                </button>
            `;
        }

        if (puedeAprobar) {

            if (estadoActual !== "aprobado") {
                botones += `
                    <button type="button" class="d-action approve"
                        data-accion="aprobar" data-id="${Number(diseno.idDiseno)}">
                        Aprobar
                    </button>
                `;
            }

            if (estadoActual !== "rechazado") {
                botones += `
                    <button type="button" class="d-action reject"
                        data-accion="rechazar" data-id="${Number(diseno.idDiseno)}">
                        Rechazar
                    </button>
                `;
            }
        }

        if (puedeEliminar) {
            botones += `
                <button type="button" class="d-action delete"
                    data-accion="eliminar" data-id="${Number(diseno.idDiseno)}">
                    Eliminar
                </button>
            `;
        }

        if (!botones) {
            botones = `<span>Solo consulta</span>`;
        }

        return `
            <tr>
                <td>${escapar(diseno.idDiseno)}</td>
                <td>${escapar(diseno.idDetalle)}</td>
                <td>${escapar(diseno.idUsuario)}</td>
                <td>${mostrarArchivo(diseno.archivoUrl)}</td>
                <td><span class="d-badge">V${escapar(diseno.version)}</span></td>
                <td><span class="d-badge ${estado.clase}">${estado.nombre}</span></td>
                <td>${escapar(formatearFecha(diseno.fechaSubida))}</td>
                <td><div class="d-actions">${botones}</div></td>
            </tr>
        `;

    }).join("");
}

// ======================================================
// VENTANA PARA REGISTRAR
// ======================================================

function abrirModalNuevo() {

    if (!tieneRol("administrador", "disenador")) {
        mostrarMensaje(
            "Solo el administrador o diseñador puede registrar diseños.",
            "error"
        );
        return;
    }

    idEditando = null;

    $("formDiseno").reset();
    $("idDiseno").value = "";
    $("version").value = "0";

    $("tituloModal").textContent = "Registrar diseño";
    $("subtituloModal").textContent =
        "Completá los datos para registrar un nuevo diseño.";
    $("btnGuardar").textContent = "Guardar diseño";

    $("modalDiseno").hidden = false;
    $("idDetalle").focus();
}

// ======================================================
// VENTANA PARA EDITAR
// ======================================================

function abrirModalEditar(diseno) {

    if (!tieneRol("administrador", "disenador")) {
        mostrarMensaje("No tenés permisos para editar diseños.", "error");
        return;
    }

    idEditando = Number(diseno.idDiseno);

    $("idDiseno").value = diseno.idDiseno;
    $("idDetalle").value = diseno.idDetalle;
    $("archivoUrl").value = diseno.archivoUrl;
    $("version").value = diseno.version;

    $("tituloModal").textContent = "Editar diseño";
    $("subtituloModal").textContent =
        "Modificá los datos del diseño seleccionado.";
    $("btnGuardar").textContent = "Guardar cambios";

    $("modalDiseno").hidden = false;
    $("idDetalle").focus();
}

// ======================================================
// CERRAR VENTANA
// ======================================================

function cerrarModal() {

    $("modalDiseno").hidden = true;
    $("formDiseno").reset();
    idEditando = null;
}

// ======================================================
// GUARDAR: POST O PUT
// ======================================================

async function guardarDiseno(event) {

    event.preventDefault();

    const idDetalle = Number($("idDetalle").value);
    const archivoUrl = $("archivoUrl").value.trim();
    const version = Number($("version").value);

    if (!Number.isInteger(idDetalle) || idDetalle <= 0) {
        mostrarMensaje("Ingresá un ID de detalle de pedido válido.", "error");
        return;
    }

    if (!archivoUrl || archivoUrl.length > 255) {
        mostrarMensaje(
            "Ingresá una dirección válida de máximo 255 caracteres.",
            "error"
        );
        return;
    }

    try {

        const direccion = new URL(archivoUrl);

        if (!["http:", "https:"].includes(direccion.protocol)) {
            throw new Error("La dirección debe utilizar HTTP o HTTPS.");
        }

    } catch (error) {

        mostrarMensaje(
            error.message || "Ingresá una URL válida para el archivo.",
            "error"
        );
        return;
    }

    if (!Number.isInteger(version) || version < 0) {
        mostrarMensaje(
            "La versión debe ser un número igual o mayor que cero.",
            "error"
        );
        return;
    }

    if (!tieneRol("administrador", "disenador")) {
        mostrarMensaje(
            "No tenés permisos para registrar o editar diseños.",
            "error"
        );
        return;
    }

    const esNuevo = idEditando === null;
    const boton = $("btnGuardar");

    boton.disabled = true;
    boton.textContent = esNuevo ? "Guardando..." : "Actualizando...";

    try {

        if (esNuevo) {

            // El servidor obtiene el usuario desde el token
            // y asigna la fecha de subida automáticamente.
            await API.llamar(API_DISENOS, "POST", {
                idDetalle: idDetalle,
                archivoUrl: archivoUrl,
                version: version,
                estadoAprobacion: "pendiente"
            });

            mostrarMensaje("El diseño se registró correctamente.", "success");

        } else {

            const existente = disenos.find(
                d => Number(d.idDiseno) === Number(idEditando)
            );

            if (!existente) {
                throw new Error(
                    "No se encontró el diseño que intentás actualizar."
                );
            }

            await API.llamar(`${API_DISENOS}/${idEditando}`, "PUT", {
                idDiseno: Number(idEditando),
                idDetalle: idDetalle,
                archivoUrl: archivoUrl,
                version: version,
                estadoAprobacion: existente.estadoAprobacion
            });

            mostrarMensaje("El diseño se actualizó correctamente.", "success");
        }

        cerrarModal();
        await cargarDisenos();

    } catch (error) {

        mostrarMensaje(error.message, "error");

    } finally {

        boton.disabled = false;
        boton.textContent = "Guardar diseño";
    }
}

// ======================================================
// APROBAR O RECHAZAR DISEÑO
// ======================================================

async function cambiarEstadoDiseno(id, nuevoEstado) {

    if (!tieneRol("administrador", "vendedor")) {
        mostrarMensaje(
            "No tenés permisos para aprobar o rechazar diseños.",
            "error"
        );
        return;
    }

    const diseno = disenos.find(d => Number(d.idDiseno) === Number(id));

    if (!diseno) return;

    const accion = nuevoEstado === "aprobado" ? "aprobar" : "rechazar";

    if (!confirm(`¿Deseás ${accion} el diseño ${id}?`)) return;

    try {

        await API.llamar(`${API_DISENOS}/${id}/estado`, "PATCH", {
            estadoAprobacion: nuevoEstado
        });

        mostrarMensaje(
            nuevoEstado === "aprobado"
                ? "El diseño fue aprobado correctamente."
                : "El diseño fue rechazado correctamente.",
            "success"
        );

        await cargarDisenos();

    } catch (error) {

        mostrarMensaje(error.message, "error");
    }
}

// ======================================================
// ELIMINAR DISEÑO
// ======================================================

async function eliminarDiseno(id) {

    if (!tieneRol("administrador")) {
        mostrarMensaje(
            "Solamente el administrador puede eliminar diseños.",
            "error"
        );
        return;
    }

    const diseno = disenos.find(d => Number(d.idDiseno) === Number(id));

    if (!diseno) return;

    const confirmar = confirm(
        `¿Estás seguro de eliminar el diseño ${id}?\n\n` +
        "Esta acción no se puede deshacer."
    );

    if (!confirmar) return;

    try {

        await API.llamar(`${API_DISENOS}/${id}`, "DELETE");

        mostrarMensaje("El diseño fue eliminado correctamente.", "success");

        await cargarDisenos();

    } catch (error) {

        mostrarMensaje(error.message, "error");
    }
}

// ======================================================
// ACCIONES DE LA TABLA
// ======================================================

async function manejarAccionTabla(event) {

    const boton = event.target.closest("button[data-accion]");

    if (!boton) return;

    const id = Number(boton.dataset.id);

    if (!Number.isInteger(id) || id <= 0) return;

    const accion = boton.dataset.accion;

    const diseno = disenos.find(d => Number(d.idDiseno) === id);

    if (!diseno) return;

    if (accion === "editar") {
        abrirModalEditar(diseno);
        return;
    }

    if (accion === "aprobar") {
        await cambiarEstadoDiseno(id, "aprobado");
        return;
    }

    if (accion === "rechazar") {
        await cambiarEstadoDiseno(id, "rechazado");
        return;
    }

    if (accion === "eliminar") {
        await eliminarDiseno(id);
    }
}

// ======================================================
// LIMPIAR FILTROS
// ======================================================

async function limpiarFiltros() {

    $("buscarDiseno").value = "";
    $("filtroDetalle").value = "";
    $("filtroPedido").value = "";
    $("filtroEstado").value = "";

    await cargarDisenos();
}

// ======================================================
// INICIALIZAR PANTALLA
// ======================================================

async function iniciarModuloDisenos() {

    // Si no hay sesión, manda al login
    if (!API.haySesion()) {
        API.exigirSesion();
        return;
    }

    // Encabezado y menú según el rol
    Menu.dibujar();

    $("btnNuevoDiseno").hidden = !tieneRol("administrador", "disenador");

    $("btnNuevoDiseno").addEventListener("click", abrirModalNuevo);
    $("btnCerrarModal").addEventListener("click", cerrarModal);
    $("btnCancelar").addEventListener("click", cerrarModal);
    $("btnRecargar").addEventListener("click", cargarDisenos);
    $("btnBuscar").addEventListener("click", cargarDisenos);
    $("btnLimpiarFiltros").addEventListener("click", limpiarFiltros);
    $("buscarDiseno").addEventListener("input", mostrarDisenos);
    $("formDiseno").addEventListener("submit", guardarDiseno);
    $("tablaDisenos").addEventListener("click", manejarAccionTabla);

    $("modalDiseno").addEventListener("click", event => {
        if (event.target === $("modalDiseno")) {
            cerrarModal();
        }
    });

    document.addEventListener("keydown", event => {
        if (event.key === "Escape" && !$("modalDiseno").hidden) {
            cerrarModal();
        }
    });

    await cargarDisenos();
}

document.addEventListener("DOMContentLoaded", iniciarModuloDisenos);