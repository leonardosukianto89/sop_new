(() => {
    for (const form of document.querySelectorAll('form[data-dashboard-run]')) {
        form.addEventListener('submit', event => {
            if (event.defaultPrevented || !form.checkValidity()) return;
            const loading = form.querySelector('[data-dashboard-loading]');
            if (loading) loading.hidden = false;
            for (const widget of document.querySelectorAll('[data-widget-state]')) widget.textContent = loading?.textContent || window.SopText('Loading…');
            for (const widget of document.querySelectorAll('.dashboard-widget')) widget.setAttribute('aria-busy', 'true');
            for (const button of form.querySelectorAll('button[type="submit"]')) button.disabled = true;
        });
    }
})();
