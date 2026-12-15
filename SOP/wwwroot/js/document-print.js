"use strict";
document.querySelector("[data-print-audit]")?.addEventListener("submit", async event => {
    event.preventDefault();
    const form = event.currentTarget;
    const button = form.querySelector("button");
    const error = document.querySelector("[data-print-error]");
    button.disabled = true;
    error.textContent = "";
    try {
        const response = await fetch(form.action, { method: "POST", body: new FormData(form), credentials: "same-origin" });
        if (!response.ok) throw new Error(window.SopText("Print request could not be recorded. Try again."));
        const result = await response.json();
        if (!result.logged) throw new Error(window.SopText("Print request could not be recorded."));
        window.print();
    } catch (exception) { error.textContent = exception.message; }
    finally { button.disabled = false; }
});
