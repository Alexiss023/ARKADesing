
"use strict";

// ======================================================
// ARKA DESIGN - GESTIÓN DE USUARIOS
// CRUD: listar, buscar, agregar, editar, desactivar y eliminar
// ======================================================

const API_USUARIOS = "/api/Usuarios";

// Si api.js de Samuel utiliza otro nombre para guardar
// el token, agregalo a esta lista.
const TOKEN_STORAGE_KEYS = [
    "accessToken",
    "token",
    "jwt",
    "arka_access_token"
];

let usuarios = [];
let idEditando = null;
let mensajeTimer = null;

// ======================================================
// ELEMENTOS HTML
// ======================================================

const $ = (id) => document.getElementById(id);

// ======================================================
// UTILIDADES
// ======================================================

function escapar(valor) {
    return String(valor ?? "").replace(/[&<>"']/g, caracter => ({
        "&": "&amp;",
        "<": "&lt;",
        ">": "&gt;",
        '"': "&quot;",
        "'": "&#39;"
    })[caracter]);
}

function obtenerTokenGuardado() {

    if (typeof window.accessToken === "string" && window.accessToken) {
        return window.accessToken;
    }

    for (const almacenamiento of [sessionStorage, localStorage]) {
        for (const clave of TOKEN_STORAGE_KEYS) {
            const valor = almacenamiento.getItem(clave);

            if (valor) {
                return valor;
            }
        }
    }

    return null;
}

function obtenerRolDelToken(token) {

    try {
        const partes = token.split(".");

        if (partes.length !== 3) return null;

        let contenido = partes[1]
            .replace(/-/g, "+")
            .replace(/_/g, "/");

        while (contenido.length % 4) {
            contenido += "=";
        }

        const payload = JSON.parse(atob(contenido));

        const claimRol =
            "http://schemas.microsoft.com/ws/2008/06/identity/claims/role";

        const rol = payload[claimRol] ||
            payload.role ||
            payload.roles;

        return Array.isArray(rol) ? rol[0] : rol;

    } catch {
        return null;
    }
}

async function obtenerRolActual() {

    try {
        if (typeof window.getCurrentRole === "function") {
            const rol = await window.getCurrentRole();

            if (rol) return String(rol).toLowerCase();
        }
    } catch {
        // Se intenta obtener el rol directamente del token.
    }

    const token = obtenerTokenGuardado();

    if (token) {
        const rol = obtenerRolDelToken(token);

        if (rol) return String(rol).toLowerCase();
    }

    return null;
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
// COMUNICACIÓN CON LA API
// ======================================================

async function solicitarAPI(url, opciones = {}) {

    const headers = new Headers(opciones.headers || {});

    headers.set("Accept", "application/json");

    if (opciones.body && !headers.has("Content-Type")) {
        headers.set("Content-Type", "application/json");
    }

    let respuesta;

    // Se prefiere la función compartida de api.js de Samuel.
    if (typeof window.apiFetch === "function") {

        respuesta = await window.apiFetch(url, {
            ...opciones,
            headers
        });

    } else {

        // Alternativa si api.js todavía no tiene apiFetch.
        const token = obtenerTokenGuardado();

        if (!token) {
            throw new Error(
                "No se encontró el Access Token. Iniciá sesión nuevamente."
            );
        }

        headers.set("Authorization", `Bearer ${token}`);

        respuesta = await fetch(url, {
            ...opciones,
            headers
        });
    }

    if (!respuesta || typeof respuesta.text !== "function") {
        throw new Error(
            "La función apiFetch debe devolver la respuesta original de fetch."
        );
    }

    const texto = await respuesta.text();

    let datos = null;

    if (texto) {
        try {
            datos = JSON.parse(texto);
        } catch {
            datos = texto;
        }
    }

    if (!respuesta.ok) {

        if (respuesta.status === 401) {
            throw new Error(
                "Tu sesión no es válida o el token venció. Iniciá sesión nuevamente."
            );
        }

        if (respuesta.status === 403) {
            throw new Error(
                "No tenés permisos para realizar esta operación."
            );
        }

        const mensajeServidor =
            datos?.mensaje ||
            datos?.title ||
            (typeof datos === "string" ? datos : null);

        throw new Error(
            mensajeServidor ||
            `La API respondió con el código ${respuesta.status}.`
        );
    }

    return datos;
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

        const resultado = await solicitarAPI(API_USUARIOS);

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

    const total = usuarios.length;

    const activos = usuarios.filter(u => u.activo === true).length;

    const inactivos = usuarios.filter(u => u.activo === false).length;

    $("totalUsuarios").textContent = total;
    $("usuariosActivos").textContent = activos;
    $("usuariosInactivos").textContent = inactivos;
}

// ======================================================
// ROLES
// ======================================================

function obtenerDatosRol(rol) {

    const roles = {
        administrador: {
            nombre: "Administrador",
            clase: "u-role-admin"
        },

        vendedor: {
            nombre: "Vendedor",
            clase: "u-role-sales"
        },

        disenador: {
            nombre: "Diseñador",
            clase: "u-role-designer"
        },

        operador: {
            nombre: "Operador",
            clase: "u-role-operator"
        }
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

    const busqueda = $("buscarUsuario").value
        .trim()
        .toLowerCase();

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

        return `
            <tr>

                <td>${escapar(id)}</td>

                <td>
                    <div class="u-person">
                        <span class="u-avatar">${inicial}</span>
                        <span class="u-person-name">
                            ${escapar(usuario.nombre)}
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

                        <button
                            type="button"
                            class="u-action"
                            data-accion="editar"
                            data-id="${id}">
                            Editar
                        </button>

                        <button
                            type="button"
                            class="u-action deactivate"
                            data-accion="desactivar"
                            data-id="${id}"
                            ${!usuario.activo ? "disabled" : ""}>
                            Desactivar
                        </button>

                        <button
                            type="button"
                            class="u-action delete"
                            data-accion="eliminar"
                            data-id="${id}">
                            Eliminar
                        </button>

                    </div>
                </td>

            </tr>
        `;

    }).join("");
}

// ======================================================
// ABRIR MODAL PARA AGREGAR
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
// ABRIR MODAL PARA EDITAR
// ======================================================

function abrirModalEditar(usuario) {

    idEditando = Number(usuario.idUsuario);

    $("idUsuario").value = usuario.idUsuario;

    $("nombre").value = usuario.nombre;

    $("correo").value = usuario.correo;

    $("rol").value = usuario.rol;

    $("contrasena").value = "";

    // El DTO de actualización no recibe contraseña.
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
// CERRAR MODAL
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
        mostrarMensaje(
            "Completá todos los campos obligatorios.",
            "error"
        );
        return;
    }

    const esNuevo = idEditando === null;

    const datos = {
        nombre,
        correo,
        rol
    };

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

            await solicitarAPI(API_USUARIOS, {
                method: "POST",
                body: JSON.stringify(datos)
            });

            mostrarMensaje(
                "El usuario se registró correctamente.",
                "success"
            );

        } else {

            await solicitarAPI(
                `${API_USUARIOS}/${idEditando}`,
                {
                    method: "PUT",
                    body: JSON.stringify(datos)
                }
            );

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

    const usuario = usuarios.find(
        u => Number(u.idUsuario) === Number(id)
    );

    if (!usuario) return;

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

        await solicitarAPI(`${API_USUARIOS}/${id}/desactivar`, {
            method: "PATCH"
        });

        mostrarMensaje(
            "El usuario fue desactivado correctamente.",
            "success"
        );

        await cargarUsuarios();

    } catch (error) {

        mostrarMensaje(error.message, "error");
    }
}

// ======================================================
// ELIMINAR USUARIO
// ======================================================

async function eliminarUsuario(id) {

    const usuario = usuarios.find(
        u => Number(u.idUsuario) === Number(id)
    );

    if (!usuario) return;

    const confirmar = confirm(
        `¿Estás segura de que deseás eliminar a ${usuario.nombre}?\n\n` +
        "Esta acción es diferente de desactivar la cuenta."
    );

    if (!confirmar) return;

    try {

        await solicitarAPI(`${API_USUARIOS}/${id}`, {
            method: "DELETE"
        });

        mostrarMensaje(
            "El usuario fue eliminado correctamente.",
            "success"
        );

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

    const usuario = usuarios.find(
        u => Number(u.idUsuario) === id
    );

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
// CONTROL DE ACCESO DE LA INTERFAZ
// ======================================================

async function verificarAcceso() {

    const rol = await obtenerRolActual();

    // Si conocemos el rol y no es administrador,
    // mostramos un aviso y no cargamos el módulo.
    if (rol && rol !== "administrador") {

        $("contenidoUsuarios").hidden = true;

        $("accesoDenegado").hidden = false;

        return false;
    }

    // Aunque no podamos leer el rol desde el frontend,
    // el backend sigue protegiendo todos los endpoints.
    return true;
}

// ======================================================
// INICIALIZAR PANTALLA
// ======================================================

async function iniciarModuloUsuarios() {

    const tieneAcceso = await verificarAcceso();

    if (!tieneAcceso) return;

    $("btnNuevoUsuario").addEventListener(
        "click",
        abrirModalNuevo
    );

    $("btnCerrarModal").addEventListener(
        "click",
        cerrarModal
    );

    $("btnCancelar").addEventListener(
        "click",
        cerrarModal
    );

    $("btnRecargar").addEventListener(
        "click",
        cargarUsuarios
    );

    $("formUsuario").addEventListener(
        "submit",
        guardarUsuario
    );

    $("tablaUsuarios").addEventListener(
        "click",
        manejarAccionTabla
    );

    $("buscarUsuario").addEventListener(
        "input",
        mostrarUsuarios
    );

    $("filtroRol").addEventListener(
        "change",
        mostrarUsuarios
    );

    $("filtroEstado").addEventListener(
        "change",
        mostrarUsuarios
    );

    $("btnLimpiarFiltros").addEventListener(
        "click",
        limpiarFiltros
    );

    $("modalUsuario").addEventListener("click", event => {
        if (event.target === $("modalUsuario")) {
            cerrarModal();
        }
    });

    document.addEventListener("keydown", event => {
        if (
            event.key === "Escape" &&
            !$("modalUsuario").hidden
        ) {
            cerrarModal();
        }
    });

    await cargarUsuarios();
}

document.addEventListener(
    "DOMContentLoaded",
    iniciarModuloUsuarios
);
