(() => {
  const text = window.SopText || ((key) => key);
  let sequence = 0;
  document.querySelectorAll('select[data-sales-lookup]').forEach(select => {
    const wrapper = document.createElement('div'); wrapper.className = 'sales-lookup';
    const input = document.createElement('input'); input.type = 'search'; input.autocomplete = 'off';
    input.setAttribute('role', 'combobox'); input.setAttribute('aria-autocomplete', 'list');
    input.setAttribute('aria-label', select.closest('label')?.childNodes[0]?.textContent.trim() || 'Search');
    input.placeholder = text('Type at least 3 characters');
    const list = document.createElement('div'); list.className = 'sales-lookup-results'; list.hidden = true;
    list.id = `sales-lookup-${++sequence}`; list.setAttribute('role', 'listbox');
    input.setAttribute('aria-controls', list.id); input.setAttribute('aria-expanded', 'false');
    const hint = document.createElement('small'); hint.className = 'sales-lookup-hint';
    hint.setAttribute('aria-live', 'polite'); hint.textContent = text('Type at least 3 characters · up to 100 results');
    select.before(wrapper); wrapper.append(input, list, hint, select); select.hidden = true;
    const empty = select.querySelector('option[value=""]');
    let timer, controller, generation = 0, active = -1;
    const sync = () => { input.value = select.selectedOptions[0]?.textContent || ''; input.setCustomValidity(''); };
    const close = () => { list.hidden = true; input.setAttribute('aria-expanded', 'false'); active = -1; input.removeAttribute('aria-activedescendant'); };
    const choose = (id, label) => {
      let option = [...select.options].find(x => x.value === id);
      if (!option) { option = new Option(label, id); select.add(option); }
      select.value = id; sync(); close(); select.dispatchEvent(new Event('change', { bubbles: true }));
    };
    const render = rows => {
      list.replaceChildren(); active = -1;
      const items = empty ? [{ id: '', text: empty.textContent }, ...rows] : rows;
      items.forEach((row, index) => {
        const button = document.createElement('button'); button.type = 'button'; button.setAttribute('role', 'option');
        button.id = `${list.id}-${index}`; button.textContent = row.text;
        button.addEventListener('mousedown', event => event.preventDefault());
        button.addEventListener('click', event => { event.preventDefault(); choose(String(row.id), row.text); });
        list.append(button);
      });
      list.hidden = items.length === 0; input.setAttribute('aria-expanded', String(!list.hidden));
      hint.textContent = rows.length ? text('Up to 100 matching results') : text('No matching records');
    };
    input.addEventListener('focus', () => {
      input.select(); if (empty) render([]);
      hint.textContent = text('Type at least 3 characters · up to 100 results');
    });
    input.addEventListener('input', () => {
      clearTimeout(timer); controller?.abort(); const current = ++generation; const term = input.value.trim();
      input.setCustomValidity(text('Select a record from the search results'));
      close();
      if (term.length < 3) { if (empty) render([]); hint.textContent = text('Type at least 3 characters · up to 100 results'); return; }
      timer = setTimeout(async () => {
        controller = new AbortController(); hint.textContent = text('Loading…');
        const url = new URL(select.dataset.salesLookup, location.origin); url.searchParams.set('term', term);
        if (select.dataset.opportunityInput) url.searchParams.set('opportunityId', document.getElementById(select.dataset.opportunityInput)?.value || '');
        const form = select.closest('form');
        if (form?.matches('[data-direct-sales]')) {
          for (const [key, name] of [['currencyId','Input.CurrencyId'],['priceListId','Input.SalesPriceListId'],['date','Input.Date']])
            url.searchParams.set(key, form.elements.namedItem(name)?.value || '');
          url.searchParams.set('quantity', select.closest('fieldset')?.querySelector('input[name$=".Quantity"]')?.value || '1');
        }
        if (form?.matches('[data-quotation-line]')) url.searchParams.set('quantity', form.querySelector('[name="Quantity"]').value);
        try {
          const response = await fetch(url, { signal: controller.signal, headers: { Accept: 'application/json' } });
          if (!response.ok) throw new Error('Lookup failed');
          const rows = await response.json(); if (current === generation) render(rows);
        } catch (error) { if (error.name !== 'AbortError' && current === generation) hint.textContent = text('Search failed. Please try again.'); }
      }, 250);
    });
    input.addEventListener('keydown', event => {
      const buttons = [...list.querySelectorAll('button')];
      if (event.key === 'Escape') { event.preventDefault(); controller?.abort(); generation++; sync(); close(); }
      if ((event.key === 'ArrowDown' || event.key === 'ArrowUp') && buttons.length && !list.hidden) {
        event.preventDefault(); active = (active + (event.key === 'ArrowDown' ? 1 : -1) + buttons.length) % buttons.length;
        buttons.forEach((button, index) => button.setAttribute('aria-selected', String(index === active)));
        input.setAttribute('aria-activedescendant', buttons[active].id); buttons[active].scrollIntoView({ block: 'nearest' });
      }
      if (event.key === 'Enter' && !list.hidden && active >= 0) { event.preventDefault(); buttons[active].click(); }
    });
    wrapper.addEventListener('focusout', () => setTimeout(() => {
      if (!wrapper.contains(document.activeElement)) { controller?.abort(); generation++; sync(); close(); }
    }, 0));
    select.addEventListener('change', sync); select.addEventListener('lookup-reset', sync); sync();
    if (select.dataset.opportunityInput) document.getElementById(select.dataset.opportunityInput)?.addEventListener('change', () => {
      select.value = ''; sync(); close();
    });
  });

  document.querySelectorAll('form[data-quotation-line]').forEach(form => {
    const product = form.querySelector('[name="ProductId"]'), uom = form.querySelector('[name="UnitOfMeasureId"]');
    const quantity = form.querySelector('[name="Quantity"]'), submit = form.querySelector('[type="submit"]');
    let generation = 0;
    const refresh = async (preserve = false) => {
      const current = ++generation, selected = preserve ? uom.value : '';
      uom.replaceChildren(new Option(text('Loading…'), '')); uom.disabled = true; submit.disabled = true;
      const url = new URL(form.dataset.uomLookup, location.origin);
      url.searchParams.set('productId', product.value); url.searchParams.set('quantity', quantity.value || '1');
      try {
        const response = await fetch(url, { headers: { Accept: 'application/json' } });
        if (!response.ok) throw new Error('Lookup failed');
        const rows = await response.json(); if (current !== generation) return;
        uom.replaceChildren(...rows.map(row => new Option(row.text, row.id)));
        if (rows.some(row => row.id === selected)) uom.value = selected;
        if (!rows.length) uom.add(new Option(text('No valid selling price for this quantity'), ''));
        uom.disabled = rows.length === 0; submit.disabled = rows.length === 0;
      } catch { if (current === generation) uom.replaceChildren(new Option(text('Search failed. Please try again.'), '')); }
    };
    product.addEventListener('change', () => refresh());
    quantity.addEventListener('change', () => refresh(true));
    form.addEventListener('line-loaded', () => refresh(true));
  });

  document.addEventListener('click', event => {
    const button = event.target.closest('[data-activity-id], [data-line-id]');
    if (!button) return;
    const form = document.getElementById(button.dataset.dialogTarget)?.querySelector('form');
    if (!form) return;
    const set = (name, value) => { form.elements.namedItem(name).value = value || ''; };
    if (button.dataset.activityId) {
      set('activityId', button.dataset.activityId); set('ActivityType', button.dataset.activityType);
      set('ActivitySubject', button.dataset.activitySubject); set('ActivityStatus', button.dataset.activityStatus);
      set('ActivityDueAt', button.dataset.activityDue); set('ActivityNote', button.dataset.activityNote);
    } else {
      set('lineId', button.dataset.lineId);
      const product = form.elements.namedItem('ProductId'), uom = form.elements.namedItem('UnitOfMeasureId');
      if (![...product.options].some(x => x.value === button.dataset.lineProduct)) product.add(new Option(button.dataset.lineProductLabel, button.dataset.lineProduct));
      set('ProductId', button.dataset.lineProduct); product.dispatchEvent(new Event('lookup-reset'));
      uom.replaceChildren(new Option(button.dataset.lineUomLabel, button.dataset.lineUom));
      set('Quantity', button.dataset.lineQuantity); set('DiscountPercent', button.dataset.lineDiscount);
      set('TaxPercent', button.dataset.lineTax); set('AlternativeGroupKey', button.dataset.lineGroup);
      form.querySelector('input[type="checkbox"][name="IsAlternative"]').checked = button.dataset.lineAlternative === 'true';
      form.dispatchEvent(new Event('line-loaded'));
    }
  });
})();
