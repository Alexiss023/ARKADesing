// Funciones comunes de Arka Desing. Las usan todas las pantallas.
const API = {
    token() { return sessionStorage.getItem("token"); },
    nombre() { return sessionStorage.getItem("nombre"); },
    rol() { return sessionStorage.getItem("rol"); },

    haySesion() {
        return !!sessionStorage.getItem("token");
    },

    // Ejemplo: API.tieneRol("administrador", "vendedor")
    tieneRol(...roles) {
        return roles.includes(sessionStorage.getItem("rol"));
    },

    // Cada pantalla la llama al inicio: si no hay sesión, manda al login
    exigirSesion() {
        if (!API.haySesion()) {
            window.location.href = "/index.html";
        }
    },

    cerrarSesion() {
        sessionStorage.clear();
        window.location.href = "/index.html";
    },

    // Llama a la API con el token. Ejemplo: await API.llamar("/api/Categoria")
    // Para crear: await API.llamar("/api/Categoria", "POST", { nombre: "..." })
    async llamar(url, metodo = "GET", cuerpo = null) {
        const opciones = {
            method: metodo,
            headers: { "Authorization": "Bearer " + API.token() }
        };

        if (cuerpo !== null) {
            opciones.headers["Content-Type"] = "application/json";
            opciones.body = JSON.stringify(cuerpo);
        }

        const respuesta = await fetch(url, opciones);

        if (respuesta.status === 401) {
            API.cerrarSesion();
            throw new Error("Su sesión venció. Inicie sesión de nuevo.");
        }

        if (respuesta.status === 403) {
            throw new Error("No tiene permiso para hacer esto.");
        }

        if (respuesta.status === 204) {
            return null;
        }

        const texto = await respuesta.text();
        let datos = null;
        try {
            datos = texto ? JSON.parse(texto) : null;
        } catch {
            datos = texto;
        }

        if (!respuesta.ok) {
            throw new Error(API.mensajeDeError(datos, respuesta.status));
        }

        return datos;
    },

    // Saca el mensaje legible de las respuestas de error de la API
    mensajeDeError(datos, estado) {
        if (typeof datos === "string" && datos) return datos;
        if (datos && datos.mensaje) return datos.mensaje;
        if (datos && datos.errors) return Object.values(datos.errors).flat().join(" ");
        return "Error " + estado;
    },

    // Para mostrar texto de la base dentro de HTML sin que se rompa
    escapar(texto) {
        return String(texto ?? "")
            .replace(/&/g, "&amp;")
            .replace(/</g, "&lt;")
            .replace(/>/g, "&gt;")
            .replace(/"/g, "&quot;");
    }
};