(() => {
  const text = window.SopText || (key => key);
  let sequence = 0;
  document.querySelectorAll('select[data-searchable-select]:not([data-searchable-select="false"])').forEach(select => {
    const labels = [...select.labels];
    const wrapper = document.createElement('div');
    wrapper.className = 'searchable-select';
    const input = document.createElement('input');
    input.id = `${select.id || `searchable-${++sequence}`}-search`;
    input.type = 'search';
    input.className = 'form-control';
    input.autocomplete = 'off';
    input.placeholder = text('Search');
    input.setAttribute('role', 'combobox');
    input.setAttribute('aria-autocomplete', 'list');
    const list = document.createElement('div');
    list.id = `${input.id}-results`;
    list.className = 'searchable-select-results';
    list.hidden = true;
    list.setAttribute('role', 'listbox');
    input.setAttribute('aria-controls', list.id);
    input.setAttribute('aria-expanded', 'false');
    list.setAttribute('aria-label', labels.map(label => label.textContent.trim()).join(' ') || text('Search'));
    const hint = document.createElement('small');
    hint.id = `${input.id}-hint`;
    hint.className = 'searchable-select-hint';
    hint.setAttribute('aria-live', 'polite');
    input.setAttribute('aria-describedby', hint.id);
    labels.forEach(label => { if (label.htmlFor === select.id) label.htmlFor = input.id; });
    select.before(wrapper);
    wrapper.append(input, list, hint, select);
    select.hidden = true;
    select.tabIndex = -1;
    let active = -1;
    const close = () => {
      list.hidden = true;
      active = -1;
      input.setAttribute('aria-expanded', 'false');
      input.removeAttribute('aria-activedescendant');
    };
    const sync = () => {
      input.value = select.value ? select.selectedOptions[0]?.textContent.trim() || '' : '';
      input.disabled = select.disabled;
      input.required = select.required || select.hasAttribute('data-val-required') || ![...select.options].some(option => option.value === '');
      input.setCustomValidity('');
      hint.textContent = '';
    };
    const choose = option => {
      select.value = option.value;
      sync();
      close();
      select.dispatchEvent(new Event('change', { bubbles: true }));
    };
    const render = () => {
      if (input.disabled) return;
      const term = input.value.trim().toLocaleLowerCase();
      const options = [...select.options].filter(option => !option.disabled && !option.hidden &&
        (option.value === '' || option.textContent.toLocaleLowerCase().includes(term)));
      list.replaceChildren();
      active = -1;
      input.removeAttribute('aria-activedescendant');
      options.forEach((option, index) => {
        const button = document.createElement('button');
        button.type = 'button';
        button.id = `${list.id}-${index}`;
        button.setAttribute('role', 'option');
        button.setAttribute('aria-selected', String(select.value === option.value));
        button.textContent = option.textContent;
        button.addEventListener('mousedown', event => event.preventDefault());
        button.addEventListener('click', () => { choose(option); input.focus(); close(); });
        list.append(button);
      });
      hint.textContent = options.some(option => option.value) ? '' : text('No matching records');
      list.hidden = options.length === 0;
      input.setAttribute('aria-expanded', String(!list.hidden));
    };
    input.addEventListener('focus', () => {
      select.dispatchEvent(new FocusEvent('focus'));
      input.select(); render();
    });
    input.addEventListener('blur', () => select.dispatchEvent(new FocusEvent('blur')));
    input.addEventListener('click', render);
    input.addEventListener('input', () => {
      const selected = select.selectedOptions[0];
      const matches = input.value.trim() === (select.value ? selected?.textContent.trim() : '');
      input.setCustomValidity(matches ? '' : text('Select a record from the search results'));
      render();
    });
    input.addEventListener('change', () => {
      const empty = [...select.options].find(option => option.value === '');
      if (!input.value.trim() && empty && !input.required) choose(empty);
    });
    input.addEventListener('keydown', event => {
      if (event.key === 'Escape') { event.preventDefault(); sync(); close(); return; }
      if (event.key === 'ArrowDown' || event.key === 'ArrowUp') {
        event.preventDefault();
        if (list.hidden) render();
        const buttons = [...list.querySelectorAll('button')];
        if (!buttons.length) return;
        active = active < 0 ? event.key === 'ArrowDown' ? 0 : buttons.length - 1
          : (active + (event.key === 'ArrowDown' ? 1 : -1) + buttons.length) % buttons.length;
        buttons.forEach((button, index) => button.setAttribute('aria-selected', String(index === active)));
        input.setAttribute('aria-activedescendant', buttons[active].id);
        buttons[active].scrollIntoView({ block: 'nearest' });
      }
      if (event.key === 'Enter' && !list.hidden) {
        const buttons = [...list.querySelectorAll('button')];
        if (active >= 0) { event.preventDefault(); buttons[active].click(); }
      }
    });
    wrapper.addEventListener('focusout', () => {
      if (!wrapper.contains(document.activeElement)) close();
    });
    select.addEventListener('change', sync);
    select.addEventListener('realtime:updated', () => {
      if (document.activeElement !== input) { sync(); close(); }
      else if (input.value.trim() !== (select.value ? select.selectedOptions[0]?.textContent.trim() : ''))
        input.setCustomValidity(text('Select a record from the search results'));
    });
    select.addEventListener('lookup-reset', () => { sync(); close(); });
    select.form?.addEventListener('reset', () => setTimeout(() => { sync(); close(); }, 0));
    new MutationObserver(() => { sync(); close(); }).observe(select, { attributes: true, attributeFilter: ['disabled'], childList: true, subtree: true });
    sync();
  });
})();
