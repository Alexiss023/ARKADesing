// Menú y encabezado comunes. Cada pantalla solo llama a Menu.dibujar().
const Menu = {
    // Todas las pantallas del sistema y los roles que las ven.
    // Cada compañero crea la página con el nombre exacto que aparece en "pagina".
    pantallas: [
        { texto: "Inicio", pagina: "/panel.html", roles: ["administrador", "vendedor", "disenador", "operador"] },
        { texto: "Clientes", pagina: "/clientes.html", roles: ["administrador", "vendedor"] },
        { texto: "Cotizaciones", pagina: "/cotizaciones.html", roles: ["administrador", "vendedor"] },
        { texto: "Pedidos", pagina: "/pedidos.html", roles: ["administrador", "vendedor", "disenador", "operador"] },
        { texto: "Diseños", pagina: "/disenos.html", roles: ["administrador", "vendedor", "disenador"] },
        { texto: "Categorías", pagina: "/categorias.html", roles: ["administrador", "vendedor"] },
        { texto: "Proveedores", pagina: "/proveedores.html", roles: ["administrador", "vendedor"] },
        { texto: "Productos", pagina: "/productos.html", roles: ["administrador", "vendedor"] },
        { texto: "Insumos", pagina: "/insumos.html", roles: ["administrador", "operador"] },
        { texto: "Recetas", pagina: "/recetas.html", roles: ["administrador", "operador"] },
        { texto: "Movimientos", pagina: "/movimientos.html", roles: ["administrador", "operador"] },
        { texto: "Usuarios", pagina: "/usuarios.html", roles: ["administrador"] }
    ],

    dibujar() {
        const rol = API.rol();
        const ruta = window.location.pathname.toLowerCase();

        // Si el rol no puede ver esta página, vuelve al inicio.
        // Es solo comodidad: la seguridad real la hace la API con el 403.
        const actual = Menu.pantallas.find(p => p.pagina === ruta);
        if (actual && !actual.roles.includes(rol)) {
            window.location.href = "/panel.html";
            return;
        }

        // Encabezado
        const encabezado = document.getElementById("encabezado");
        if (encabezado) {
            encabezado.innerHTML =
                '<div class="marca">Arka Desing</div>' +
                '<div class="sesion">' +
                '<span>' + API.nombre() + ' (' + rol + ')</span>' +
                '<button type="button" id="botonSalir">Cerrar sesión</button>' +
                '</div>';
            document.getElementById("botonSalir").addEventListener("click", API.cerrarSesion);
        }

        // Menú lateral: solo lo que le toca a este rol
        const menu = document.getElementById("menu");
        if (menu) {
            menu.innerHTML = "";
            Menu.pantallas
                .filter(p => p.roles.includes(rol))
                .forEach(p => {
                    const enlace = document.createElement("a");
                    enlace.href = p.pagina;
                    enlace.textContent = p.texto;
                    if (p.pagina === ruta) enlace.className = "activo";
                    menu.appendChild(enlace);
                });
        }
    }
};