// Indicador visual para formularios HTML que realizan POST completo al servidor.
document.addEventListener("submit", (event) => {
    const form = event.target;
    if (!(form instanceof HTMLFormElement) || !form.classList.contains("auth-form")) return;

    const button = form.querySelector('button[type="submit"]');
    if (!(button instanceof HTMLButtonElement)) return;

    button.disabled = true;
    button.dataset.loading = "true";
    button.textContent = button.dataset.loadingLabel || "Procesando…";
});


// Impresión de ZProduct: el modo de recibo es aislado para no ocultar los reportes.
window.zproductPrint = {
    report: () => {
        document.body.classList.remove("printing-receipt");
        window.print();
    },
    receipt: () => {
        document.body.classList.remove("printing-receipt");
        document.body.classList.add("printing-receipt");

        const cleanup = () => {
            document.body.classList.remove("printing-receipt");
            window.removeEventListener("afterprint", cleanup);
        };

        window.addEventListener("afterprint", cleanup, { once: true });
        window.print();
    }
};
