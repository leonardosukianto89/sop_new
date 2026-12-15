document.addEventListener("DOMContentLoaded", () => {
  const t = window.SopText;
  document.querySelectorAll("[data-workspace-selector]").forEach((form) => {
    const company = form.querySelector("[data-workspace-company]");
    const branch = form.querySelector("[data-workspace-branch]");
    company?.addEventListener("change", () => {
      branch.value = "";
      branch.querySelectorAll("option[data-company-id]").forEach((option) => {
        const available = option.dataset.companyId === company.value;
        option.disabled = !available;
        option.hidden = !available;
      });
    });
  });
  const sidebar = document.querySelector("#app-sidebar");
  const sidebarCollapse = document.querySelector("[data-sidebar-collapse]");
  const setSidebarCollapsed = (collapsed) => {
    document.body.classList.toggle("sidebar-collapsed", collapsed);
    sidebarCollapse?.setAttribute("aria-expanded", String(!collapsed));
    sidebarCollapse?.setAttribute("aria-label", collapsed ? t("Expand sidebar") : t("Collapse sidebar"));
    try {
      localStorage.setItem("sop.sidebar.collapsed", String(collapsed));
    } catch {
      // Penyimpanan preferensi browser bersifat opsional.
    }
  };
  try {
    setSidebarCollapsed(localStorage.getItem("sop.sidebar.collapsed") === "true");
  } catch {
    setSidebarCollapsed(false);
  }
  sidebarCollapse?.addEventListener("click", () => {
    setSidebarCollapsed(!document.body.classList.contains("sidebar-collapsed"));
  });

  document.querySelectorAll("[data-nav-tree]").forEach((tree) => {
    const key = `sop.nav.${tree.dataset.navTree}.open`;
    try {
      const stored = localStorage.getItem(key);
      tree.open = stored === null || stored === "true";
    } catch {
      tree.open = true;
    }
    tree.addEventListener("toggle", () => {
      try {
        localStorage.setItem(key, String(tree.open));
      } catch {
        // Penyimpanan preferensi browser bersifat opsional.
      }
    });
    tree.querySelector("summary")?.addEventListener("click", (event) => {
      if (!document.body.classList.contains("sidebar-collapsed")) return;
      event.preventDefault();
      event.currentTarget.focus();
    });
  });

  document.querySelectorAll("[data-sidebar-open]").forEach((button) => {
    button.addEventListener("click", () => {
      sidebar?.classList.add("open");
      document.body.classList.add("sidebar-open");
    });
  });
  document.querySelectorAll("[data-sidebar-close]").forEach((button) => {
    button.addEventListener("click", () => {
      sidebar?.classList.remove("open");
      document.body.classList.remove("sidebar-open");
    });
  });

  document.querySelectorAll("[data-password-toggle]").forEach((button) => {
    button.addEventListener("click", () => {
      const input = button.closest(".password-field")?.querySelector("input");
      if (!input) return;
      const visible = input.type === "text";
      input.type = visible ? "password" : "text";
      button.textContent = visible ? t("Show") : t("Hide");
      button.setAttribute("aria-label", visible ? t("Show password") : t("Hide password"));
    });
  });

  document.querySelectorAll("[data-flash-close]").forEach((button) => {
    button.addEventListener("click", () => button.closest("[data-flash]")?.remove());
  });

  const openDialog = (dialog) => {
    if (!dialog) return;
    if (typeof dialog.showModal === "function") {
      dialog.showModal();
      return;
    }
    dialog.setAttribute("open", "");
  };

  const closeDialog = (dialog) => {
    if (!dialog) return;
    if (typeof dialog.close === "function") {
      dialog.close();
      return;
    }
    dialog.removeAttribute("open");
  };

  document.querySelectorAll("[data-dialog-target]").forEach((button) => {
    button.addEventListener("click", () => {
      openDialog(document.getElementById(button.dataset.dialogTarget));
    });
  });

  document.querySelectorAll(".compact-form input, .compact-form select, .compact-form textarea, .form-card input, .form-card select, .form-card textarea")
    .forEach((control) => {
      if (control.matches('[type="hidden"], [type="checkbox"], [type="radio"], [type="submit"], [type="button"]')) return;
      control.classList.add("form-control");
    });

  document.querySelectorAll("dialog.modal-dialog").forEach((dialog) => {
    dialog.addEventListener("click", (event) => {
      if (event.target === dialog) closeDialog(dialog);
    });
    dialog.querySelectorAll("[data-dialog-close]").forEach((button) => {
      button.addEventListener("click", () => closeDialog(dialog));
    });
  });

  document.querySelectorAll("[data-confirm]").forEach((form) => {
    form.addEventListener("submit", (event) => {
      if (!window.confirm(form.dataset.confirm)) event.preventDefault();
    });
  });

  document.querySelectorAll("[data-copy-target]").forEach((button) => {
    button.addEventListener("click", async () => {
      const input = document.querySelector(button.dataset.copyTarget);
      if (!input) return;
      try {
        await navigator.clipboard.writeText(input.value);
      } catch {
        input.select();
        document.execCommand("copy");
      }
      button.textContent = t("Copied");
      setTimeout(() => { button.textContent = t("Copy"); }, 1500);
    });
  });

  const updatePasswordMethod = () => {
    const selected = document.querySelector('input[name="Input.SetupMethod"]:checked');
    const field = document.querySelector("[data-password-method]");
    if (field) field.hidden = selected?.value !== "Password";
  };
  document.querySelectorAll('input[name="Input.SetupMethod"]').forEach((input) => input.addEventListener("change", updatePasswordMethod));
  updatePasswordMethod();

  document.addEventListener("click", (event) => {
    document.querySelectorAll("details[open].row-menu, details[open].user-menu, details[open].workspace-menu").forEach((details) => {
      if (!details.contains(event.target)) details.removeAttribute("open");
    });
  });

  document.querySelectorAll("[data-tabs]").forEach((tabs) => {
    const buttons = [...tabs.querySelectorAll("[data-tab-target]")];
    const root = tabs.closest("[data-tab-root]") ?? document;
    const panels = [...root.querySelectorAll("[data-tab-panel]")];
    const activate = (name) => {
      buttons.forEach((button) => {
        const active = button.dataset.tabTarget === name;
        button.classList.toggle("active", active);
        button.setAttribute("aria-selected", String(active));
      });
      panels.forEach((panel) => {
        panel.hidden = panel.dataset.tabPanel !== name;
      });
      if (window.location.hash !== `#${name}`) {
        history.replaceState(null, "", `#${name}`);
      }
    };
    buttons.forEach((button) => {
      button.addEventListener("click", () => activate(button.dataset.tabTarget));
    });
    const requested = window.location.hash.slice(1);
    activate(buttons.some((button) => button.dataset.tabTarget === requested)
      ? requested
      : buttons.find((button) => button.classList.contains("active"))?.dataset.tabTarget
        ?? buttons[0]?.dataset.tabTarget);
  });

  document.querySelectorAll("[data-list-root]").forEach((root) => {
    const rows = [...root.querySelectorAll("[data-list-row]")];
    const empty = root.querySelector("[data-list-empty]");
    const filter = root.querySelector("[data-list-filter]");
    const count = root.querySelector("[data-list-count]");
    const range = root.querySelector("[data-list-range]");
    const pages = root.querySelector("[data-list-pages]");
    const previous = root.querySelector("[data-list-previous]");
    const next = root.querySelector("[data-list-next]");
    const pageSize = Math.max(1, Number(root.dataset.pageSize) || 10);
    let currentPage = 1;
    let sortColumn = 0;
    let ascending = true;

    const render = () => {
      const term = filter?.value.trim().toLocaleLowerCase("id-ID") ?? "";
      const filtered = rows.filter((row) =>
        row.textContent.toLocaleLowerCase("id-ID").includes(term));
      filtered.sort((left, right) => {
        const leftCells = [...(left.cells ?? [])].filter(
          (cell) => !cell.classList.contains("bulk-delete-cell"));
        const rightCells = [...(right.cells ?? [])].filter(
          (cell) => !cell.classList.contains("bulk-delete-cell"));
        const leftValue =
          (leftCells[sortColumn] ?? left).textContent.trim();
        const rightValue =
          (rightCells[sortColumn] ?? right).textContent.trim();
        const result = leftValue.localeCompare(
          rightValue, "id-ID", { numeric: true, sensitivity: "base" });
        return ascending ? result : -result;
      });

      const totalPages = Math.max(1, Math.ceil(filtered.length / pageSize));
      currentPage = Math.min(currentPage, totalPages);
      const start = (currentPage - 1) * pageSize;
      const visible = new Set(filtered.slice(start, start + pageSize));
      rows.forEach((row) => { row.hidden = !visible.has(row); });
      if (empty) empty.hidden = filtered.length !== 0;
      if (count) count.textContent = String(filtered.length);
      if (range) {
        const first = filtered.length === 0 ? 0 : start + 1;
        const last = Math.min(start + pageSize, filtered.length);
        range.textContent = t("{0}–{1} of {2} · {3} per page", first, last, filtered.length, pageSize);
      }
      if (previous) previous.disabled = currentPage === 1;
      if (next) next.disabled = currentPage === totalPages;
      if (pages) {
        pages.replaceChildren();
        const firstPage = Math.max(1, currentPage - 2);
        const lastPage = Math.min(totalPages, currentPage + 2);
        for (let page = firstPage; page <= lastPage; page += 1) {
          const button = document.createElement("button");
          button.type = "button";
          button.textContent = String(page);
          button.classList.toggle("active", page === currentPage);
          button.addEventListener("click", () => {
            currentPage = page;
            render();
          });
          pages.append(button);
        }
      }
      root.dispatchEvent(new CustomEvent("list:rendered"));
    };

    filter?.addEventListener("input", () => {
      currentPage = 1;
      render();
    });
    root.querySelectorAll("[data-list-sort]").forEach((button) => {
      button.addEventListener("click", () => {
        const requestedColumn = Number(button.dataset.listSort);
        ascending = sortColumn === requestedColumn ? !ascending : true;
        sortColumn = requestedColumn;
        root.querySelectorAll("[data-list-sort] span").forEach(
          (indicator) => { indicator.textContent = ""; });
        const indicator = button.querySelector("span");
        if (indicator) indicator.textContent = ascending ? "↑" : "↓";
        currentPage = 1;
        render();
      });
    });
    previous?.addEventListener("click", () => {
      if (currentPage > 1) {
        currentPage -= 1;
        render();
      }
    });
    next?.addEventListener("click", () => {
      currentPage += 1;
      render();
    });
    render();
  });

  document.querySelectorAll("[data-bulk-delete-form]").forEach((form) => {
    const formId = form.id;
    const items = [...document.querySelectorAll(
      `[data-bulk-delete-item][form="${CSS.escape(formId)}"]`)];
    const selectAll = document.querySelector(
      `[data-bulk-select-all][data-bulk-form="${CSS.escape(formId)}"]`);
    const submit = form.querySelector("[data-bulk-delete-submit]");
    const count = form.querySelector("[data-bulk-delete-count]");
    const isVisible = (item) => !item.closest("tr")?.hidden;
    const update = () => {
      const checked = items.filter((item) => item.checked);
      const visible = items.filter((item) => !item.disabled && isVisible(item));
      const visibleChecked = visible.filter((item) => item.checked);
      if (submit) submit.disabled = checked.length === 0;
      if (count) count.textContent = t("{0} selected", checked.length);
      if (selectAll) {
        selectAll.checked = visible.length > 0 && visibleChecked.length === visible.length;
        selectAll.indeterminate = visibleChecked.length > 0 && visibleChecked.length < visible.length;
        selectAll.disabled = visible.length === 0;
      }
    };

    selectAll?.addEventListener("change", () => {
      items.filter((item) => !item.disabled && isVisible(item))
        .forEach((item) => { item.checked = selectAll.checked; });
      update();
    });
    items.forEach((item) => item.addEventListener("change", update));
    form.closest("[data-list-root]")?.addEventListener("list:rendered", update);
    update();
  });

  document.querySelectorAll("[data-check-all]").forEach((button) => {
    button.addEventListener("click", () => {
      const scope = button.closest("[data-check-scope]");
      if (!scope) return;
      const checked = button.dataset.checkAll === "true";
      scope.querySelectorAll('input[type="checkbox"][data-field]').forEach((input) => {
        if (input.disabled || input.checked === checked) return;
        input.checked = checked;
        input.dispatchEvent(new Event("change", { bubbles: true }));
      });
    });
  });

  document.querySelectorAll("[data-related-add]").forEach((button) => {
    button.addEventListener("click", () => {
      const key = button.dataset.relatedAdd;
      const form = document.querySelector(`[data-related-form="${key}"]`);
      if (!form) return;
      form.hidden = false;
      form.scrollIntoView({ behavior: "smooth", block: "nearest" });
      form.querySelector("input, select, textarea")?.focus();
    });
  });

  document.querySelectorAll("[data-related-cancel]").forEach((button) => {
    button.addEventListener("click", () => {
      const key = button.dataset.relatedCancel;
      const form = document.querySelector(`[data-related-form="${key}"]`);
      if (form) form.hidden = true;
    });
  });

  document.querySelectorAll('.scope-dimension select[data-field$=".mode"]').forEach((select) => {
    const updateScopeValues = () => {
      const values = select.closest(".scope-dimension")?.querySelector(".scope-values");
      if (values) values.hidden = select.value !== "SELECTED";
    };
    select.addEventListener("change", updateScopeValues);
    select.addEventListener("realtime:updated", updateScopeValues);
    updateScopeValues();
  });

  const lowerCamel = (value) => value
    ? `${value.charAt(0).toLowerCase()}${value.slice(1)}`
    : value;
  const configureAutosaveFields = (root) => {
    root.querySelectorAll("[data-autosave-field-prefix]").forEach((container) => {
      const prefix = container.dataset.autosaveFieldPrefix;
      container.querySelectorAll("input[name], select[name], textarea[name]").forEach((input) => {
        if (input.dataset.field || !input.name.startsWith(prefix)) return;
        input.dataset.field = lowerCamel(input.name.slice(prefix.length));
      });
    });
  };
  configureAutosaveFields(document);

  const autosaveForms = [
    ...document.querySelectorAll(
      '[data-autosave]:not([data-autosave="false"])'
    )
  ];
  if (autosaveForms.length > 0) {
    const documents = new Map();
    const debounceTimers = new Map();
    let socket;
    let heartbeat;
    let databaseRefreshTimer;
    let databaseRefreshInFlight = false;
    let reconnectTimer;
    let reconnectAttempt = 0;
    let clientId;

    const documentKey = (resource, entityId) => `${resource}:${entityId.toLowerCase()}`;
    const formKey = (form) => documentKey(form.dataset.resource, form.dataset.entityId);
    const updateStatus = (documentState, saveState, message) => {
      documentState.form.dataset.saveState = saveState;
      const status = documentState.form.querySelector("[data-save-status]");
      if (!status) return;
      status.dataset.state = saveState;
      status.textContent = message;
    };
    const setVersion = (state, version) => {
      if (!Number.isFinite(version) || version < state.version || version < 0) return;
      state.version = version;
      state.form.dataset.version = String(version);
      state.form.querySelectorAll('[data-current-version], input[name$="BaseVersion"]').forEach((input) => {
        input.value = String(version);
      });
      state.form.querySelectorAll("[data-version-label]").forEach((label) => {
        label.textContent = String(version);
      });
      state.form.querySelectorAll("form[action]").forEach((form) => {
        const action = new URL(form.action, window.location.origin);
        if (!action.searchParams.has("version")) return;
        action.searchParams.set("version", String(version));
        form.action = `${action.pathname}${action.search}${action.hash}`;
      });
    };
    const registerDocuments = () => {
      autosaveForms.forEach((form) => {
        documents.set(formKey(form), {
          form,
          resource: form.dataset.resource,
          entityId: form.dataset.entityId,
          version: Number(form.dataset.version || 0),
          joined: false,
          queue: [],
          inflight: null
        });
        updateStatus(documents.get(formKey(form)), "connecting", t("Connecting"));
      });
    };
    const send = (payload) => {
      if (socket?.readyState === WebSocket.OPEN) {
        socket.send(JSON.stringify(payload));
      }
    };
    const sendNext = (state) => {
      if (!state.joined || state.inflight || state.queue.length === 0 ||
          socket?.readyState !== WebSocket.OPEN) return;
      state.inflight = state.queue.shift();
      state.inflight.operationId = crypto.randomUUID();
      state.inflight.baseVersion = state.version;
      send(state.inflight);
      updateStatus(state, "saving", t("Saving…"));
    };
    const enqueue = (state, field, value) => {
      const existing = state.queue.find((item) => item.field === field);
      if (existing) {
        existing.value = value;
      } else {
        state.queue.push({
          type: "entity.patch",
          resource: state.resource,
          entityId: state.entityId,
          field,
          value
        });
      }
      updateStatus(state, "pending", "Perubahan menunggu sinkronisasi");
      sendNext(state);
    };
    const inputValue = (input) => {
      if (input.multiple) return [...input.selectedOptions].map((option) => option.value).filter(Boolean);
      if (input.dataset.field?.startsWith("custom.")) return input.value === "" ? null : input.value;
      if (input.type === "checkbox" || input.type === "radio") return input.checked;
      if (input.type === "number") return input.value === "" ? null : Number(input.value);
      return input.value;
    };
    const scheduleInput = (input, immediate = false) => {
      const form = input.closest(
        '[data-autosave]:not([data-autosave="false"])'
      );
      const state = form && documents.get(formKey(form));
      const field = input.dataset.field;
      if (!state || !field || input.disabled) return;
      const timerKey = `${formKey(form)}:${field}`;
      clearTimeout(debounceTimers.get(timerKey));
      debounceTimers.delete(timerKey);
      const valid = input.checkValidity();
      const fieldError = input.closest(".field-group")?.querySelector("[data-autosave-field-error]");
      if (fieldError) fieldError.textContent = valid ? "" : input.validationMessage;
      if (!valid) {
        state.queue = state.queue.filter(change => change.field !== field);
        const label = input.labels?.[0]?.textContent.trim() || field;
        updateStatus(state, "error", `${label}: ${input.validationMessage}`);
        return;
      }
      if (immediate) {
        enqueue(state, field, inputValue(input));
      } else {
        debounceTimers.set(timerKey, setTimeout(
          () => {
            debounceTimers.delete(timerKey);
            enqueue(state, field, inputValue(input));
          }, 1000));
      }
    };
    const matchingInput = (state, field) =>
      [...state.form.querySelectorAll("[data-field]")]
        .find((input) => input.dataset.field === field);
    const remoteInputValue = (input, value) => {
      if (input.type !== "datetime-local" || !value) return value ?? "";
      const parsed = new Date(value);
      if (Number.isNaN(parsed.getTime())) return value;
      if (input.dataset.companyTimezone) {
        const parts = new Intl.DateTimeFormat("en-CA", {
          timeZone: input.dataset.companyTimezone, year: "numeric", month: "2-digit", day: "2-digit",
          hour: "2-digit", minute: "2-digit", second: "2-digit", hourCycle: "h23"
        }).formatToParts(parsed);
        const get = (type) => parts.find((part) => part.type === type)?.value;
        return `${get("year")}-${get("month")}-${get("day")}T${get("hour")}:${get("minute")}:${get("second")}`;
      }
      const local = new Date(
        parsed.getTime() - parsed.getTimezoneOffset() * 60000);
      return local.toISOString().slice(0, 16);
    };
    const applyRemoteValue = (state, field, value) => {
      const input = matchingInput(state, field);
      if (!input || document.activeElement === input) return;
      if (input.multiple) {
        const selected = new Set(Array.isArray(value) ? value.map(String) : []);
        [...input.options].forEach((option) => option.selected = selected.has(option.value));
      } else if (input.dataset.field?.startsWith("custom.") && input.type === "datetime-local") {
        input.value = value ? String(value).slice(0, 19) : "";
      } else if (input.type === "checkbox" || input.type === "radio") {
        input.checked = Boolean(value);
      } else {
        input.value = remoteInputValue(input, value);
      }
      input.dispatchEvent(new CustomEvent("realtime:updated", { bubbles: true }));
    };
    const hasDebouncedChange = (state) => {
      const prefix = `${documentKey(state.resource, state.entityId)}:`;
      return [...debounceTimers.keys()].some((key) => key.startsWith(prefix));
    };
    const clearDebouncedChanges = (state) => {
      const prefix = `${documentKey(state.resource, state.entityId)}:`;
      [...debounceTimers.entries()].forEach(([key, timer]) => {
        if (!key.startsWith(prefix)) return;
        clearTimeout(timer);
        debounceTimers.delete(key);
      });
    };
    const sameInputValue = (left, right) =>
      left === right || (left == null && right == null);
    const refreshFromDatabase = async (force = false) => {
      if (databaseRefreshInFlight || (!force && document.hidden)) return;
      databaseRefreshInFlight = true;
      try {
        const response = await fetch(window.location.href, {
          cache: "no-store",
          credentials: "same-origin",
          headers: { "X-Realtime-Snapshot": "1" }
        });
        if (response.status === 404 || response.status === 410) {
          window.location.reload();
          return;
        }
        if (response.redirected && response.url !== window.location.href) {
          window.location.assign(response.url);
          return;
        }
        if (!response.ok || !response.headers.get("content-type")?.includes("text/html")) return;
        const snapshot = new DOMParser().parseFromString(
          await response.text(),
          "text/html");
        configureAutosaveFields(snapshot);
        const remoteForms = [
          ...snapshot.querySelectorAll("[data-autosave]")
        ];

        documents.forEach((state) => {
          if (state.inflight || state.queue.length > 0 || hasDebouncedChange(state)) return;
          const remoteForm = remoteForms.find((candidate) =>
            candidate.dataset.resource === state.resource &&
            candidate.dataset.entityId?.toLowerCase() === state.entityId.toLowerCase());
          if (!remoteForm) return;
          if (remoteForm.dataset.autosave === "false") {
            window.location.reload();
            return;
          }
          state.form.dataset.lastDatabaseRefresh = new Date().toISOString();

          const previousVersion = state.version;
          const remoteVersion = Number(remoteForm.dataset.version || previousVersion);
          if (!Number.isFinite(remoteVersion) || remoteVersion < state.version) return;
          const remoteInputs = [...remoteForm.querySelectorAll("[data-field]")];
          let changed = false;
          let focusedConflict = false;
          state.form.querySelectorAll("[data-field]").forEach((localInput) => {
            const remoteInput = remoteInputs.find((candidate) =>
              candidate.dataset.field === localInput.dataset.field &&
              (localInput.type !== "radio" || candidate.value === localInput.value));
            if (!remoteInput) return;
            const localValue = inputValue(localInput);
            const remoteValue = inputValue(remoteInput);
            if (sameInputValue(localValue, remoteValue)) return;
            if (document.activeElement === localInput) {
              focusedConflict = true;
              return;
            }
            if (localInput.type === "checkbox" || localInput.type === "radio") {
              localInput.checked = remoteInput.checked;
            } else {
              localInput.value = remoteInput.value;
            }
            localInput.dispatchEvent(new CustomEvent(
              "realtime:updated",
              { bubbles: true }));
            changed = true;
          });

          if (focusedConflict) {
            updateStatus(
              state,
              "conflict",
              t("The database changed a field you are editing"));
            return;
          }
          setVersion(state, remoteVersion);
          if ((changed || remoteVersion !== previousVersion) &&
              state.form.dataset.saveState !== "error") {
            updateStatus(state, "saved", t("Updated from database"));
          }
        });
      } catch {
        // WebSocket tetap menjadi kanal utama; polling snapshot akan mencoba lagi.
      } finally {
        databaseRefreshInFlight = false;
      }
    };
    const setLock = (state, field, locked, actor) => {
      const input = matchingInput(state, field);
      if (!input || input.dataset.originalDisabled === "true") return;
      input.disabled = locked;
      input.closest(".field-group, td")?.classList.toggle("field-locked", locked);
      const indicator = input.closest(".field-group, td")?.querySelector("[data-lock-indicator]");
      if (indicator) indicator.textContent = locked ? t("{0} is editing", actor) : "";
    };
    const handleMessage = (event) => {
      const message = JSON.parse(event.data);
      if (message.type === "joined") {
        const state = documents.get(documentKey(message.resource, message.entityId));
        if (state) {
          state.joined = true;
          updateStatus(state, "saved", t("All changes saved"));
          sendNext(state);
        }
        clientId = message.clientId;
        refreshFromDatabase(true);
        return;
      }
      const state = message.resource && message.entityId
        ? documents.get(documentKey(message.resource, message.entityId))
        : null;
      if (!state) return;
      if (message.type === "entity.changed") {
        if (Number(message.version) >= state.version) refreshFromDatabase(true);
        return;
      }
      if (message.type === "patch.accepted") {
        const acceptedVersion = Number(message.version);
        if (!Number.isFinite(acceptedVersion) || acceptedVersion < state.version) {
          if (state.inflight?.operationId === message.operationId) {
            state.inflight = null;
            sendNext(state);
          }
          return;
        }
        if (state.inflight?.operationId === message.operationId) {
          setVersion(state, acceptedVersion);
          state.inflight = null;
          updateStatus(state, "saved", t("All changes saved"));
          sendNext(state);
        } else {
          const input = matchingInput(state, message.field);
          if (state.inflight || state.queue.length > 0 || hasDebouncedChange(state) ||
              (input && document.activeElement === input)) {
            updateStatus(state, "conflict", t("The database changed a field you are editing"));
            return;
          }
          setVersion(state, acceptedVersion);
          applyRemoteValue(state, message.field, message.value);
          if (state.form.dataset.saveState !== "error") {
            updateStatus(state, "saved", t("Updated by {0}", message.userName));
          }
        }
        return;
      }
      if (message.type === "patch.rejected" || message.type === "patch.conflict") {
        if (state.inflight?.operationId === message.operationId) state.inflight = null;
        state.queue = [];
        clearDebouncedChanges(state);
        updateStatus(state, "error", message.error || t("Changes could not be saved"));
        refreshFromDatabase(true);
        return;
      }
      if (message.type === "presence") {
        const presence = state.form.querySelector("[data-presence]");
        if (presence) {
          const others = message.users.filter((user) => user.id !== clientId);
          presence.textContent = others.length === 0
            ? t("Only you")
            : t("{0} also viewing", others.map((user) => user.userName).join(", "));
        }
        return;
      }
      if ((message.type === "field.focused" || message.type === "field.blurred") &&
          message.clientId !== clientId) {
        setLock(
          state,
          message.field,
          message.type === "field.focused",
          message.userName);
      }
    };
    const connect = () => {
      clearTimeout(reconnectTimer);
      const protocol = window.location.protocol === "https:" ? "wss:" : "ws:";
      socket = new WebSocket(`${protocol}//${window.location.host}/realtime`);
      socket.addEventListener("open", () => {
        reconnectAttempt = 0;
        documents.forEach((state) => {
          state.joined = false;
          send({
            type: "join",
            resource: state.resource,
            entityId: state.entityId
          });
        });
        clearInterval(heartbeat);
        heartbeat = setInterval(() => send({ type: "heartbeat" }), 10000);
      });
      socket.addEventListener("message", handleMessage);
      socket.addEventListener("close", () => {
        clearInterval(heartbeat);
        documents.forEach((state) => {
          state.joined = false;
          updateStatus(state, "offline", t("Connection lost — reconnecting"));
        });
        const delay = Math.min(1000 * (2 ** reconnectAttempt++), 15000);
        reconnectTimer = setTimeout(connect, delay);
      });
      socket.addEventListener("error", () => socket.close());
    };

    registerDocuments();
    autosaveForms.forEach((form) => {
      form.querySelectorAll("[data-field]").forEach((input) => {
        input.dataset.originalDisabled = String(input.disabled);
        const immediate = input.matches(
          "select, input[type=checkbox], input[type=radio], input[type=date], input[type=datetime-local], input[type=time], input[type=month]"
        );
        input.addEventListener(immediate ? "change" : "input", () => scheduleInput(input, immediate));
        input.addEventListener("focus", () => send({
          type: "field.focused",
          resource: form.dataset.resource,
          entityId: form.dataset.entityId,
          field: input.dataset.field
        }));
        input.addEventListener("blur", () => send({
          type: "field.blurred",
          resource: form.dataset.resource,
          entityId: form.dataset.entityId,
          field: input.dataset.field
        }));
      });
    });
    window.addEventListener("beforeunload", () => {
      clearInterval(heartbeat);
      clearInterval(databaseRefreshTimer);
      socket?.close(1000, "Page closed");
    });
    document.addEventListener("visibilitychange", () => {
      if (!document.hidden) refreshFromDatabase(true);
    });
    databaseRefreshTimer = setInterval(refreshFromDatabase, 5000);
    connect();
  }
});

// Masked values are never put into editable inputs. Replacing one is explicit.
document.querySelectorAll("[data-replace-masked-field]").forEach((button) => {
  button.addEventListener("click", () => {
    const group = button.closest(".runtime-form-field");
    const editor = group?.querySelector("[data-masked-field-editor]");
    if (!editor) return;
    editor.hidden = false;
    editor.querySelectorAll("input,select,textarea").forEach((input) => input.disabled = false);
    button.hidden = true;
    editor.querySelector("input,select,textarea")?.focus();
  });
});
