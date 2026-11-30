// jQuery Validation's stock step rule rejects datetime-local. Keep the native
// minute step while letting supported browsers check it without throwing.
(() => {
  const validator = window.jQuery?.validator;
  if (!validator) return;
  const originalStep = validator.methods.step;
  validator.addMethod("step", function (value, element, parameter) {
    if (element.type === "datetime-local") return this.optional(element) || !element.validity.stepMismatch;
    return originalStep.call(this, value, element, parameter);
  }, "Giá trị không đúng bước cho phép. Thời gian phải chính xác đến phút.");
})();
