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
