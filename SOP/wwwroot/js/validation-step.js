// jQuery Validation's decimal step arithmetic does not handle exponent notation.
// Native number inputs already implement the HTML step base and decimal rules.
(() => {
  const validator = window.jQuery?.validator;
  if (!validator) return;
  const original = validator.methods.step;
  validator.methods.step = function (value, element, param) {
    const step = element.getAttribute("step");
    if (element.type === "number" && element.validity && step &&
        Number(step) === Number(param)) {
      return this.optional(element) || (!element.validity.badInput && !element.validity.stepMismatch);
    }
    return original.call(this, value, element, param);
  };
})();
