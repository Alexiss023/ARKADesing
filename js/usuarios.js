"use strict";

// ======================================================
// ARKA DESING - GESTIÓN DE USUARIOS
// CRUD: listar, buscar, agregar, editar, desactivar y eliminar
// Usa los archivos comunes: API (api.js) y Menu (menu.js)
// ======================================================

const API_USUARIOS = "/api/Usuarios";

let usuarios = [];
let idEditando = null;
let mensajeTimer = null;
let idUsuarioActual = null;

const $ = (id) => document.getElementById(id);

// ======================================================
// UTILIDADES
// ======================================================

const escapar = (valor) => API.escapar(valor);

// Lee el id de quien inició sesión desde el token.
// Se usa para que nadie desactive o elimine su propia cuenta.
function obtenerIdDelToken() {

    try {
        const token = API.token();

        if (!token) return null;

        let contenido = token.split(".")[1]
            .replace(/-/g, "+")
            .replace(/_/g, "/");

        while (contenido.length % 4) {
            contenido += "=";
        }

        const payload = JSON.parse(atob(contenido));

        const id = payload.nameid ||
            payload["http://schemas.xmlsoap.org/ws/2005/05/identity/claims/nameidentifier"] ||
            payload.sub;

        const numero = Number(id);

        return Number.isInteger(numero) ? numero : null;

    } catch {
        return null;
    }
}

// ======================================================
// MENSAJES
// ======================================================

function mostrarMensaje(texto, tipo = "success") {

    const elemento = $("mensaje");

    clearTimeout(mensajeTimer);

    elemento.textContent = texto;
    elemento.className = `u-message show ${tipo}`;

    mensajeTimer = setTimeout(() => {
        elemento.classList.remove("show");
    }, 5500);
}

// ======================================================
// CARGAR USUARIOS
// ======================================================

async function cargarUsuarios() {

    const tabla = $("tablaUsuarios");

    tabla.innerHTML = `
        <tr>
            <td colspan="6" class="u-empty">
                Cargando usuarios...
            </td>
        </tr>
    `;

    $("btnRecargar").disabled = true;

    try {

        const resultado = await API.llamar(API_USUARIOS);

        if (!Array.isArray(resultado)) {
            throw new Error("La API no devolvió una lista válida de usuarios.");
        }

        usuarios = resultado;

        actualizarEstadisticas();
        mostrarUsuarios();

    } catch (error) {

        tabla.innerHTML = `
            <tr>
                <td colspan="6" class="u-empty">
                    No fue posible cargar los usuarios.
                </td>
            </tr>
        `;

        mostrarMensaje(error.message, "error");

    } finally {
        $("btnRecargar").disabled = false;
    }
}

// ======================================================
// ESTADÍSTICAS
// ======================================================

function actualizarEstadisticas() {

    $("totalUsuarios").textContent = usuarios.length;
    $("usuariosActivos").textContent = usuarios.filter(u => u.activo === true).length;
    $("usuariosInactivos").textContent = usuarios.filter(u => u.activo === false).length;
}

// ======================================================
// ROLES
// ======================================================

function obtenerDatosRol(rol) {

    const roles = {
        administrador: { nombre: "Administrador", clase: "u-role-admin" },
        vendedor: { nombre: "Vendedor", clase: "u-role-sales" },
        disenador: { nombre: "Diseñador", clase: "u-role-designer" },
        operador: { nombre: "Operador", clase: "u-role-operator" }
    };

    return roles[String(rol || "").toLowerCase()] || {
        nombre: escapar(rol),
        clase: ""
    };
}

// ======================================================
// FILTRAR Y MOSTRAR USUARIOS
// ======================================================

function mostrarUsuarios() {

    const tabla = $("tablaUsuarios");

    const busqueda = $("buscarUsuario").value.trim().toLowerCase();
    const filtroRol = $("filtroRol").value.toLowerCase();
    const filtroEstado = $("filtroEstado").value.toLowerCase();

    const filtrados = usuarios.filter(usuario => {

        const rol = String(usuario.rol || "").toLowerCase();
        const estado = usuario.activo ? "activo" : "inactivo";
        const datosRol = obtenerDatosRol(rol);

        const coincideBusqueda = [
            usuario.idUsuario,
            usuario.nombre,
            usuario.correo,
            rol,
            datosRol.nombre,
            estado
        ].some(valor =>
            String(valor ?? "").toLowerCase().includes(busqueda)
        );

        const coincideRol = !filtroRol || rol === filtroRol;
        const coincideEstado = !filtroEstado || estado === filtroEstado;

        return coincideBusqueda && coincideRol && coincideEstado;
    });

    $("contadorUsuarios").textContent =
        `${filtrados.length} de ${usuarios.length} usuarios`;

    if (filtrados.length === 0) {

        tabla.innerHTML = `
            <tr>
                <td colspan="6" class="u-empty">
                    No se encontraron usuarios con esos criterios.
                </td>
            </tr>
        `;

        return;
    }

    tabla.innerHTML = filtrados.map(usuario => {

        const rol = obtenerDatosRol(usuario.rol);

        const inicial = escapar(
            (usuario.nombre || "U").trim().charAt(0).toUpperCase()
        );

        const estado = usuario.activo
            ? `<span class="u-badge u-active">Activo</span>`
            : `<span class="u-badge u-inactive">Inactivo</span>`;

        const id = Number(usuario.idUsuario);

        // Nadie puede desactivar ni eliminar su propia cuenta
        const esCuentaPropia = id === idUsuarioActual;

        const etiquetaPropia = esCuentaPropia
            ? `<span class="u-badge u-yo">Tu cuenta</span>`
            : "";

        return `
            <tr>

                <td>${escapar(id)}</td>

                <td>
                    <div class="u-person">
                        <span class="u-avatar">${inicial}</span>
                        <span class="u-person-name">
                            ${escapar(usuario.nombre)}${etiquetaPropia}
                        </span>
                    </div>
                </td>

                <td>${escapar(usuario.correo)}</td>

                <td>
                    <span class="u-badge ${rol.clase}">
                        ${rol.nombre}
                    </span>
                </td>

                <td>${estado}</td>

                <td>
                    <div class="u-actions">

                        <button type="button" class="u-action"
                            data-accion="editar" data-id="${id}">
                            Editar
                        </button>

                        <button type="button" class="u-action deactivate"
                            data-accion="desactivar" data-id="${id}"
                            ${(!usuario.activo || esCuentaPropia) ? "disabled" : ""}>
                            Desactivar
                        </button>

                        <button type="button" class="u-action delete"
                            data-accion="eliminar" data-id="${id}"
                            ${esCuentaPropia ? "disabled" : ""}>
                            Eliminar
                        </button>

                    </div>
                </td>

            </tr>
        `;

    }).join("");
}

// ======================================================
// VENTANA PARA AGREGAR
// ======================================================

function abrirModalNuevo() {

    idEditando = null;

    $("formUsuario").reset();
    $("idUsuario").value = "";

    $("tituloModal").textContent = "Agregar usuario";
    $("subtituloModal").textContent =
        "Completá los datos para registrar una nueva cuenta.";

    $("campoContrasena").hidden = false;
    $("contrasena").required = true;

    $("rol").value = "vendedor";

    $("btnGuardar").textContent = "Guardar usuario";

    $("modalUsuario").hidden = false;
    $("nombre").focus();
}

// ======================================================
// VENTANA PARA EDITAR
// ======================================================

function abrirModalEditar(usuario) {

    idEditando = Number(usuario.idUsuario);

    $("idUsuario").value = usuario.idUsuario;
    $("nombre").value = usuario.nombre;
    $("correo").value = usuario.correo;
    $("rol").value = usuario.rol;
    $("contrasena").value = "";

    // La edición no cambia la contraseña.
    $("campoContrasena").hidden = true;
    $("contrasena").required = false;

    $("tituloModal").textContent = "Editar usuario";
    $("subtituloModal").textContent =
        "Modificá los datos del usuario seleccionado.";

    $("btnGuardar").textContent = "Guardar cambios";

    $("modalUsuario").hidden = false;
    $("nombre").focus();
}

// ======================================================
// CERRAR VENTANA
// ======================================================

function cerrarModal() {

    $("modalUsuario").hidden = true;
    $("formUsuario").reset();

    $("campoContrasena").hidden = false;
    $("contrasena").required = true;

    idEditando = null;
}

// ======================================================
// GUARDAR: POST O PUT
// ======================================================

async function guardarUsuario(event) {

    event.preventDefault();

    const nombre = $("nombre").value.trim();
    const correo = $("correo").value.trim();
    const rol = $("rol").value;

    if (!nombre || !correo || !rol) {
        mostrarMensaje("Completá todos los campos obligatorios.", "error");
        return;
    }

    const esNuevo = idEditando === null;

    const datos = { nombre, correo, rol };

    // La contraseña solo se envía al crear.
    if (esNuevo) {

        const contrasena = $("contrasena").value;

        if (contrasena.length < 8) {
            mostrarMensaje(
                "La contraseña debe tener al menos 8 caracteres.",
                "error"
            );
            return;
        }

        datos.contrasena = contrasena;
    }

    const boton = $("btnGuardar");

    boton.disabled = true;
    boton.textContent = esNuevo ? "Guardando..." : "Actualizando...";

    try {

        if (esNuevo) {

            await API.llamar(API_USUARIOS, "POST", datos);

            mostrarMensaje("El usuario se registró correctamente.", "success");

        } else {

            await API.llamar(`${API_USUARIOS}/${idEditando}`, "PUT", datos);

            mostrarMensaje(
                "Los datos del usuario se actualizaron correctamente.",
                "success"
            );
        }

        cerrarModal();
        await cargarUsuarios();

    } catch (error) {

        mostrarMensaje(error.message, "error");

    } finally {

        boton.disabled = false;

        boton.textContent = idEditando === null
            ? "Guardar usuario"
            : "Guardar cambios";
    }
}

// ======================================================
// DESACTIVAR USUARIO
// ======================================================

async function desactivarUsuario(id) {

    const usuario = usuarios.find(u => Number(u.idUsuario) === Number(id));

    if (!usuario) return;

    if (id === idUsuarioActual) {
        mostrarMensaje("No podés desactivar tu propia cuenta.", "error");
        return;
    }

    if (!usuario.activo) {
        mostrarMensaje("Este usuario ya está inactivo.", "info");
        return;
    }

    const confirmar = confirm(
        `¿Deseás desactivar la cuenta de ${usuario.nombre}?\n\n` +
        "El usuario ya no podrá iniciar sesión, pero su información se conservará."
    );

    if (!confirmar) return;

    try {

        await API.llamar(`${API_USUARIOS}/${id}/desactivar`, "PATCH");

        mostrarMensaje("El usuario fue desactivado correctamente.", "success");

        await cargarUsuarios();

    } catch (error) {

        mostrarMensaje(error.message, "error");
    }
}

// ======================================================
// ELIMINAR USUARIO
// ======================================================

async function eliminarUsuario(id) {

    const usuario = usuarios.find(u => Number(u.idUsuario) === Number(id));

    if (!usuario) return;

    if (id === idUsuarioActual) {
        mostrarMensaje("No podés eliminar tu propia cuenta.", "error");
        return;
    }

    const confirmar = confirm(
        `¿Estás segura de que deseás eliminar a ${usuario.nombre}?\n\n` +
        "Esta acción es diferente de desactivar la cuenta."
    );

    if (!confirmar) return;

    try {

        await API.llamar(`${API_USUARIOS}/${id}`, "DELETE");

        mostrarMensaje("El usuario fue eliminado correctamente.", "success");

        await cargarUsuarios();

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

    const usuario = usuarios.find(u => Number(u.idUsuario) === id);

    if (!usuario) return;

    if (accion === "editar") {
        abrirModalEditar(usuario);
        return;
    }

    if (accion === "desactivar") {
        await desactivarUsuario(id);
        return;
    }

    if (accion === "eliminar") {
        await eliminarUsuario(id);
    }
}

// ======================================================
// LIMPIAR FILTROS
// ======================================================

function limpiarFiltros() {

    $("buscarUsuario").value = "";
    $("filtroRol").value = "";
    $("filtroEstado").value = "";

    mostrarUsuarios();
}

// ======================================================
// INICIALIZAR PANTALLA
// ======================================================

async function iniciarModuloUsuarios() {

    // Si no hay sesión, manda al login
    if (!API.haySesion()) {
        API.exigirSesion();
        return;
    }

    // Encabezado y menú según el rol. Si el rol no puede ver
    // esta pantalla, Menu.dibujar() lo manda al inicio.
    Menu.dibujar();

    // Solo el administrador gestiona usuarios.
    // La API lo exige de todos modos con un 403.
    if (!API.tieneRol("administrador")) return;

    idUsuarioActual = obtenerIdDelToken();

    $("btnNuevoUsuario").addEventListener("click", abrirModalNuevo);
    $("btnCerrarModal").addEventListener("click", cerrarModal);
    $("btnCancelar").addEventListener("click", cerrarModal);
    $("btnRecargar").addEventListener("click", cargarUsuarios);
    $("formUsuario").addEventListener("submit", guardarUsuario);
    $("tablaUsuarios").addEventListener("click", manejarAccionTabla);
    $("buscarUsuario").addEventListener("input", mostrarUsuarios);
    $("filtroRol").addEventListener("change", mostrarUsuarios);
    $("filtroEstado").addEventListener("change", mostrarUsuarios);
    $("btnLimpiarFiltros").addEventListener("click", limpiarFiltros);

    $("modalUsuario").addEventListener("click", event => {
        if (event.target === $("modalUsuario")) {
            cerrarModal();
        }
    });

    document.addEventListener("keydown", event => {
        if (event.key === "Escape" && !$("modalUsuario").hidden) {
            cerrarModal();
        }
    });

    await cargarUsuarios();
}

document.addEventListener("DOMContentLoaded", iniciarModuloUsuarios);