(() => {
    "use strict";
    const t = window.SopText;

    const root = document.querySelector("[data-form-designer]");
    if (!root) return;

    const layoutInput = root.querySelector("[data-form-layout-json]");
    const resourceInput = root.querySelector("[data-form-resource]");
    const registryNode = root.querySelector("[data-form-field-registry]");
    const componentHost = root.querySelector("[data-form-components]");
    const unplacedHost = root.querySelector("[data-form-unplaced]");
    let registry = [];
    let layout = { components: [] };
    let draggedIndex = null;
    let initialized = false;

    try {
        registry = JSON.parse(registryNode.textContent || "[]");
    } catch {
        registry = [];
    }

    const parseLayout = () => {
        try {
            const parsed = JSON.parse(layoutInput.value || "{}");
            if (!parsed || !Array.isArray(parsed.components)) {
                throw new Error("components missing");
            }
            layout = parsed;
        } catch {
            window.alert(t("Invalid Layout JSON."));
            return false;
        }
        return true;
    };

    const sync = () => {
        layout.components.forEach((component, index) => {
            component.order = index + 1;
        });
        layoutInput.value = JSON.stringify(layout);
        if (initialized && root.dataset.autosave === "true") {
            layoutInput.dispatchEvent(new Event("input", { bubbles: true }));
        }
    };

    const element = (tag, className, text) => {
        const node = document.createElement(tag);
        if (className) node.className = className;
        if (text !== undefined) node.textContent = text;
        return node;
    };

    const uniqueId = (prefix) => {
        const base = (prefix || "component")
            .replace(/[^A-Za-z0-9_-]/g, "_")
            .replace(/^[^A-Za-z]/, "c_");
        let candidate = base;
        let counter = 2;
        const ids = new Set(layout.components.map(x => x.id));
        while (ids.has(candidate)) {
            candidate = `${base}_${counter++}`;
        }
        return candidate;
    };

    const fieldsForResource = () => {
        const resource = resourceInput?.value || "";
        return registry.filter(x => x.Resource === resource);
    };

    const addField = (field) => {
        layout.components.push({
            id: uniqueId(`field_${field.Key}`),
            type: "Field",
            fieldKey: field.Key,
            parentId: layout.components.find(x =>
                x.type === "Tab" &&
                String(x.title).toLowerCase() === "overview")?.id || null,
            order: layout.components.length + 1,
            widthDesktop: 6,
            widthTablet: 12,
            readOnlyDisplay: false,
            condition: {}
        });
        render();
    };

    const addComponent = (type) => {
        layout.components.push({
            id: uniqueId(type.toLowerCase()),
            type,
            title: type,
            parentId: null,
            order: layout.components.length + 1,
            widthDesktop: 12,
            widthTablet: 12,
            condition: {}
        });
        render();
    };

    const labeledInput = (labelText, value, onChange, options) => {
        const label = element("label", "designer-field");
        label.append(element("span", "", labelText));
        let input;
        if (options) {
            input = document.createElement("select");
            options.forEach(option => {
                const optionNode = document.createElement("option");
                optionNode.value = option.value;
                optionNode.textContent = option.label;
                optionNode.selected = option.value === (value || "");
                input.append(optionNode);
            });
        } else {
            input = document.createElement("input");
            input.value = value ?? "";
        }
        input.addEventListener("change", () => onChange(input.value));
        label.append(input);
        return label;
    };

    const renderComponents = () => {
        componentHost.replaceChildren();
        const parentOptions = [
            { value: "", label: t("Root") },
            ...layout.components
                .filter(x => x.type !== "Field")
                .map(x => ({
                    value: x.id,
                    label: `${x.type}: ${x.title || x.id}`
                }))
        ];

        layout.components.forEach((component, index) => {
            const card = element("article", "designer-component");
            card.draggable = true;
            card.dataset.index = String(index);
            card.addEventListener("dragstart", () => {
                draggedIndex = index;
                card.classList.add("dragging");
            });
            card.addEventListener("dragend", () => {
                draggedIndex = null;
                card.classList.remove("dragging");
            });
            card.addEventListener("dragover", event => event.preventDefault());
            card.addEventListener("drop", event => {
                event.preventDefault();
                if (draggedIndex === null || draggedIndex === index) return;
                const [moved] = layout.components.splice(draggedIndex, 1);
                layout.components.splice(index, 0, moved);
                render();
            });

            const heading = element("div", "designer-component-heading");
            heading.append(
                element("span", "designer-drag-handle", "::"),
                element(
                    "strong",
                    "",
                    `${component.type} - ${component.fieldKey || component.title || component.id}`)
            );
            const remove = element("button", "btn btn-danger", t("Delete"));
            remove.type = "button";
            remove.addEventListener("click", () => {
                const removedId = component.id;
                layout.components.splice(index, 1);
                layout.components.forEach(x => {
                    if (x.parentId === removedId) x.parentId = null;
                });
                render();
            });
            heading.append(remove);
            card.append(heading);

            const grid = element("div", "designer-component-grid");
            grid.append(
                labeledInput("ID", component.id, value => {
                    const previous = component.id;
                    component.id = value;
                    layout.components.forEach(x => {
                        if (x.parentId === previous) x.parentId = value;
                    });
                    sync();
                }),
                labeledInput(t("Parent"), component.parentId || "", value => {
                    component.parentId = value || null;
                    sync();
                }, parentOptions),
                labeledInput(t("Desktop (1-12)"), component.widthDesktop ?? 12, value => {
                    component.widthDesktop = Number(value);
                    sync();
                }),
                labeledInput(t("Tablet (1-12)"), component.widthTablet ?? 12, value => {
                    component.widthTablet = Number(value);
                    sync();
                })
            );
            if (component.type !== "Field") {
                grid.append(labeledInput(t("Title"), component.title || "", value => {
                    component.title = value;
                    sync();
                }));
            } else {
                const readOnly = element("label", "designer-check");
                const checkbox = document.createElement("input");
                checkbox.type = "checkbox";
                checkbox.checked = Boolean(component.readOnlyDisplay);
                checkbox.addEventListener("change", () => {
                    component.readOnlyDisplay = checkbox.checked;
                    sync();
                });
                readOnly.append(
                    checkbox,
                    document.createTextNode(" " + t("Display read-only"))
                );
                grid.append(readOnly);
            }
            card.append(grid);

            const conditionLabel = element("label", "designer-condition");
            conditionLabel.append(element("span", "", t("Safe Condition JSON")));
            const condition = document.createElement("textarea");
            condition.rows = 2;
            condition.value = JSON.stringify(component.condition || {});
            condition.addEventListener("change", () => {
                try {
                    component.condition = JSON.parse(condition.value || "{}");
                    condition.setCustomValidity("");
                    sync();
                } catch {
                    condition.setCustomValidity(
                        t("Invalid Condition JSON.")
                    );
                    condition.reportValidity();
                }
            });
            conditionLabel.append(condition);
            card.append(conditionLabel);
            componentHost.append(card);
        });
    };

    const renderUnplaced = () => {
        unplacedHost.replaceChildren();
        const placed = new Set(
            layout.components
                .filter(x => x.type === "Field" && !x.readOnlyDisplay)
                .map(x => x.fieldKey)
        );
        fieldsForResource()
            .filter(field => !placed.has(field.Key))
            .forEach(field => {
                const button = element(
                    "button",
                    "designer-palette-field",
                    `${field.Label} (${field.Key})${field.Required ? " *" : ""}`
                );
                button.type = "button";
                button.draggable = true;
                button.addEventListener("click", () => addField(field));
                button.addEventListener("dragstart", event => {
                    event.dataTransfer.setData(
                        "application/x-form-field",
                        JSON.stringify(field)
                    );
                });
                unplacedHost.append(button);
            });
        if (!unplacedHost.childElementCount) {
            unplacedHost.append(
                element(
                    "div",
                    "empty-state compact",
                    "Semua field telah ditempatkan."
                )
            );
        }
    };

    const render = () => {
        sync();
        renderComponents();
        renderUnplaced();
    };

    componentHost.addEventListener(
        "dragover",
        event => event.preventDefault()
    );
    componentHost.addEventListener("drop", event => {
        const raw = event.dataTransfer.getData(
            "application/x-form-field"
        );
        if (!raw) return;
        event.preventDefault();
        try {
            addField(JSON.parse(raw));
        } catch {
            // Invalid drag payload is ignored.
        }
    });

    root.querySelectorAll("[data-add-component]").forEach(button => {
        button.addEventListener("click", () => {
            addComponent(button.dataset.addComponent);
        });
    });
    root.querySelector("[data-form-apply-json]")
        ?.addEventListener("click", () => {
            if (parseLayout()) render();
        });
    resourceInput?.addEventListener("change", renderUnplaced);
    root.addEventListener("submit", sync);

    if (parseLayout()) render();
    initialized = true;
})();
