/**
 * A `datetime-local` holding a date and no time answers `value === ''`, which a form reads as
 * "left empty". Where empty means "never expires" and native validation is off (`noValidate`),
 * the form has to ask the control itself.
 */
export const HALF_FILLED_DATETIME = 'Enter both a date and a time, or clear the field.';

export function isHalfFilled(form: unknown, fieldId: string): boolean {
  const field = form instanceof HTMLFormElement ? form.elements.namedItem(fieldId) : null;
  return field instanceof HTMLInputElement && field.validity.badInput;
}
