const form = document.querySelector('[data-operational-filters]');
if (form) {
    const rows = form.querySelector('[data-operational-rows]');
    const template = form.querySelector('[data-filter-template]');
    const add = form.querySelector('[data-add-filter]');
    const group = form.querySelector('#Group');
    const dataset = form.querySelector('[data-operational-dataset]');
    function refresh() {
        [...rows.children].forEach((card, index) => {
            const [field, operation, value] = card.querySelectorAll('[data-filter-key]');
            for (const input of [field, operation, value]) input.name = `Filters[${index}].${input.dataset.filterKey}`;
            const numeric = field.selectedOptions[0]?.dataset.numeric === 'true';
            operation.querySelector('[value=contains]').disabled = numeric;
            if (numeric && operation.value === 'contains') operation.value = 'eq';
            value.inputMode = numeric ? 'decimal' : 'text';
            card.querySelector('[data-filter-label]').textContent = field.value ? field.selectedOptions[0].text : 'Filter baru';
            card.querySelector('[data-filter-summary]').textContent = value.value
                ? `${operation.selectedOptions[0].text} ${value.value}` : 'Pilih kondisi dan nilai';
        });
        if (add) add.disabled = rows.children.length >= 64;
        form.querySelector('[data-operational-metrics]').hidden = !group.value;
        form.querySelector('[data-group-summary]').textContent = group.selectedOptions[0]?.text ?? '';
        const dates = ['From', 'To'].map(id => form.querySelector('#' + id).value);
        if (dates.every(Boolean)) form.querySelector('[data-period-summary]').textContent = dates.join(' – ');
    }
    add?.addEventListener('click', () => {
        const card = template.content.firstElementChild.cloneNode(true);
        card.open = true;
        rows.append(card);
        refresh();
        card.querySelector('select').focus();
    });
    rows.addEventListener('click', event => {
        const button = event.target.closest('[data-remove-filter]');
        if (button) {
            button.closest('[data-filter-card]').remove();
            refresh();
            add?.focus();
        }
    });
    dataset.addEventListener('change', () => {
        const url = new URL(form.action || location.href, location.href);
        url.search = new URLSearchParams({ Dataset: dataset.value, From: form.querySelector('#From').value,
            To: form.querySelector('#To').value, AsOf: form.querySelector('#AsOf').value }).toString();
        location.assign(url);
    });
    form.addEventListener('input', refresh);
    form.addEventListener('change', refresh);
    form.addEventListener('invalid', event => {
        let parent = event.target.closest('details');
        while (parent) {
            parent.open = true;
            parent = parent.parentElement.closest('details');
        }
    }, true);
    form.addEventListener('submit', refresh);
    refresh();
}
