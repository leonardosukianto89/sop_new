(() => {
    const form = document.querySelector('[data-report-builder]');
    if (!form) return;
    const catalog = JSON.parse(document.querySelector('#report-builder-fields').textContent);
    const dataset = form.querySelector('#Input_DatasetCode');
    const storage = form.querySelector('#Input_Configuration');
    const chart = form.querySelector('[data-chart]');
    const category = form.querySelector('[data-category]');
    const measure = form.querySelector('[data-measure]');
    const sections = [...form.querySelectorAll('[data-builder-section]')];
    const empty = () => ({ columns: [], filters: [], sorts: [], groups: [], totals: [], chart: 'Table', category: '', measure: '' });
    const label = key => key.replace(/([a-z])([A-Z])/g, '$1 $2').replace(/^./, ch => ch.toUpperCase());
    const options = (select, entries, value) => {
        select.replaceChildren(new Option('Pilih…', ''), ...entries.map(([key, title]) => new Option(title, key)));
        select.value = value ?? '';
    };
    const fieldList = () => catalog[dataset.value] ?? [];
    const operations = [['eq','Sama dengan'],['ne','Tidak sama'],['contains','Mengandung'],['gt','Lebih dari'],['gte','Minimal'],['lt','Kurang dari'],['lte','Maksimal']];
    function control(row, title, element, key) {
        const wrapper = document.createElement('label');
        wrapper.append(title, element);
        element.dataset.key = key;
        element.required = true;
        row.append(wrapper);
        return element;
    }
    function select(row, title, key, entries, value) {
        const element = control(row, title, document.createElement('select'), key);
        options(element, entries, value);
        return element;
    }
    function read() {
        const state = empty();
        for (const section of sections) {
            const kind = section.dataset.builderSection;
            state[kind] = [...section.querySelectorAll('.report-builder-row')].map(row => {
                const data = Object.fromEntries([...row.querySelectorAll('[data-key]')].map(el => [el.dataset.key, el.value]));
                return kind === 'columns' || kind === 'groups' ? data.field : data;
            });
        }
        return Object.assign(state, {chart: chart.value, category: category.value, measure: measure.value});
    }
    function syncChart(current = read()) {
        for (const section of sections) {
            const kind = section.dataset.builderSection;
            section.querySelector('[data-builder-count]').textContent = '(' + current[kind].length + ')';
            section.querySelectorAll('.report-builder-row').forEach((row, index) => {
                const fields = [...row.querySelectorAll('[data-key]')];
                const summary = fields.map(input => input.value && (input.selectedOptions?.[0]?.text ?? input.value)).filter(Boolean);
                row.querySelector('summary span').textContent = summary.join(' · ') || 'Pilihan baru ' + (index + 1);
            });
        }
        const grouped = current.groups.length || current.totals.length;
        const categories = (grouped ? current.groups : current.columns).filter(Boolean);
        const measures = grouped ? current.totals.map(x => x.alias).filter(Boolean) :
            current.columns.filter(key => fieldList().some(f => f.key === key && f.kind === 'number' && f.canUseInRules));
        options(category, [...new Set(categories)].map(key => [key, label(key)]), current.category);
        options(measure, [...new Set(measures)].map(key => [key, grouped ? key : label(key)]), current.measure);
        for (const wrapper of form.querySelectorAll('[data-chart-option]')) wrapper.hidden = chart.value !== 'Bar';
        category.required = measure.required = chart.value === 'Bar';
    }
    function add(section, data = {}) {
        const kind = section.dataset.builderSection;
        const container = section.querySelector('[data-builder-rows]');
        if (container.children.length >= 30) return;
        const card = document.createElement('details');
        card.className = 'report-builder-row operational-filter';
        const summary = document.createElement('summary');
        summary.append(document.createElement('span'));
        card.append(summary);
        const row = document.createElement('div');
        row.className = 'report-builder-controls';
        card.append(row);
        const fields = fieldList().filter(f => kind === 'columns' || f.canUseInRules);
        const fieldOptions = fields.map(f => [f.key, label(f.key)]);
        if (kind === 'totals') fieldOptions.unshift(['*','Semua baris']);
        const field = select(row, 'Field', 'field', fieldOptions, typeof data === 'string' ? data : data.field);
        if (kind === 'sorts') select(row, 'Arah', 'direction', [['asc','Menaik'],['desc','Menurun']], data.direction ?? 'asc');
        if (kind === 'totals') {
            select(row, 'Cara hitung', 'operation', [['count','Hitung'],['sum','Jumlah'],['average','Rata-rata'],['min','Minimum'],['max','Maksimum']], data.operation ?? 'count');
            const alias = control(row, 'Nama hasil', document.createElement('input'), 'alias');
            alias.maxLength = 80;
            alias.value = data.alias ?? '';
        }
        if (kind === 'filters') {
            const operator = select(row, 'Kondisi', 'operator', [], '');
            const wrapper = document.createElement('div');
            row.append(wrapper);
            const refresh = (currentOperator, value) => {
                const type = fields.find(f => f.key === field.value)?.kind ?? 'text';
                const valid = type === 'text' ? ['eq','ne','contains'] :
                    ['number','date','datetime-local'].includes(type) ? ['eq','ne','gt','gte','lt','lte'] : ['eq','ne'];
                options(operator, operations.filter(([key]) => valid.includes(key)), currentOperator || 'eq');
                wrapper.replaceChildren();
                if (type === 'boolean') select(wrapper, 'Nilai', 'value', [['true','Ya'],['false','Tidak']], value);
                else {
                    const input = control(wrapper, 'Nilai', document.createElement('input'), 'value');
                    input.type = type === 'guid' ? 'text' : type;
                    if (type === 'number') input.step = 'any';
                    input.value = value ?? '';
                }
            };
            refresh(data.operator, data.value);
            field.addEventListener('change', () => refresh('eq', ''));
        }
        const actions = document.createElement('div');
        for (const [title, action] of [
            ['Naik', () => { if (card.previousElementSibling) container.insertBefore(card, card.previousElementSibling); }],
            ['Turun', () => { if (card.nextElementSibling) container.insertBefore(card.nextElementSibling, card); }],
            ['Hapus', () => card.remove()]
        ]) {
            const button = document.createElement('button');
            button.type = 'button';
            button.className = 'btn btn-outline';
            button.textContent = title;
            button.addEventListener('click', () => { action(); syncChart(); });
            actions.append(button);
        }
        actions.className = 'report-builder-row-actions';
        row.append(actions);
        container.append(card);
        return card;
    }
    function render(state) {
        const fixed = fieldList().length === 0;
        form.querySelector('[data-builder-sections]').hidden = fixed;
        form.querySelector('[data-fixed-layout]').hidden = !fixed;
        for (const section of sections) {
            section.querySelector('[data-builder-rows]').replaceChildren();
            if (!fixed) for (const data of state[section.dataset.builderSection] ?? []) add(section, data);
        }
        chart.value = fixed ? 'Table' : state.chart;
        syncChart(state);
    }
    function defaults() {
        const state = empty();
        const fields = fieldList();
        state.columns = fields.filter(f => ['code','number','name','displayName','status','totalAmount','onHandQuantity'].includes(f.key)).slice(0, 4).map(f => f.key);
        if (!state.columns.length && fields.length) state.columns = [fields[0].key];
        return state;
    }
    for (const section of sections)
        section.querySelector('[data-builder-add]').addEventListener('click', () => { const card = add(section); if (card) { card.open = true; card.querySelector("select").focus(); } syncChart(); });
    form.addEventListener('change', event => {
        if (event.target === dataset) render(defaults());
        else if (event.target !== category && event.target !== measure) syncChart();
    });
    form.addEventListener('input', event => { if (event.target.dataset.key) syncChart(); });
    form.addEventListener('invalid', event => {
        let panel = event.target.closest('details');
        while (panel) {
            panel.open = true;
            panel = panel.parentElement.closest('details');
        }
    }, true);
    form.addEventListener('submit', () => { storage.value = JSON.stringify(read()); });
    let initial;
    try { initial = JSON.parse(storage.value); } catch { initial = defaults(); }
    render(initial ?? defaults());
})();
