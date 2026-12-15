document.querySelectorAll('[data-access-search]').forEach(dialog => {
  const form = dialog.querySelector('[data-access-search-form]');
  const input = dialog.querySelector('[data-access-search-input]');
  const rows = dialog.querySelector('[data-access-search-rows]');
  const status = dialog.querySelector('[data-access-search-status]');
  let pending;

  form.addEventListener('submit', async event => {
    event.preventDefault();
    pending?.abort();
    const request = new AbortController();
    pending = request;
    rows.replaceChildren();
    status.textContent = '';
    rows.setAttribute('aria-busy', 'true');
    try {
      const url = new URL(dialog.dataset.searchUrl, location.origin);
      url.searchParams.set('term', input.value);
      const response = await fetch(url, { signal: request.signal, headers: { Accept: 'application/json' } });
      if (!response.ok) throw new Error('Search failed');
      const results = await response.json();
      if (pending !== request) return;
      const fragment = document.createDocumentFragment();
      for (const result of results) {
        const row = document.createElement('tr');
        const action = document.createElement('td');
        const select = document.createElement('button');
        select.type = 'submit';
        select.name = 'entryId';
        select.value = result.id;
        select.className = 'btn btn-outline';
        select.textContent = dialog.dataset.selectLabel;
        action.append(select);
        row.append(action);
        for (const value of [result.code, result.name, result.address]) {
          const cell = document.createElement('td');
          cell.textContent = value ?? '';
          row.append(cell);
        }
        fragment.append(row);
      }
      rows.replaceChildren(fragment);
      if (!results.length) status.textContent = dialog.dataset.emptyLabel;
    } catch (error) {
      if (error.name !== 'AbortError' && pending === request) status.textContent = dialog.dataset.errorLabel;
    } finally {
      if (pending === request) rows.removeAttribute('aria-busy');
    }
  });
  dialog.addEventListener('close', () => {
    pending?.abort();
    pending = null;
    rows.replaceChildren();
    status.textContent = '';
    rows.removeAttribute('aria-busy');
  });
});
