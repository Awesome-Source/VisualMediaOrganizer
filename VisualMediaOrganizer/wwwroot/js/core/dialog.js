// Modal dialogs on the native <dialog> element (focus stays inside while open). All return promises.
import { el } from './dom.js';

/**
 * Opens a dialog with a body and buttons. buttons: [{ label, value, primary, danger }].
 * Resolves with the value of the pressed button, or null when closed with Escape.
 * onSubmit (optional) validates before closing: return false to keep it open.
 */
export function openDialog({ title, body, buttons, onSubmit }) {
  return new Promise((resolve) => {
    const form = el('form', { method: 'dialog', class: 'dialog-form' });
    const footer = el('div', { class: 'dialog-buttons' });
    for (const button of buttons) {
      const cls = button.primary ? 'button primary' : button.danger ? 'button danger' : 'button';
      const skipValidation = button.value === 'cancel';
      footer.append(el('button', { class: cls, value: button.value, type: 'submit', formnovalidate: skipValidation }, button.label));
    }
    form.append(el('h2', { class: 'dialog-title', text: title }), el('div', { class: 'dialog-body' }, body), footer);

    const dialog = el('dialog', { class: 'dialog' }, form);
    let result = null;
    form.addEventListener('submit', async (event) => {
      const value = event.submitter?.value ?? null;
      if (onSubmit && value !== 'cancel') {
        event.preventDefault();
        const keepOpen = (await onSubmit(value)) === false;
        if (keepOpen) return;
        result = value;
        dialog.close();
        return;
      }
      result = value;
    });
    dialog.addEventListener('close', () => {
      dialog.remove();
      resolve(result === 'cancel' ? null : result);
    });
    document.body.append(dialog);
    dialog.showModal();
  });
}

/** Asks for confirmation; resolves true or false. */
export async function confirmDialog(title, message, { confirmLabel = 'OK', danger = false } = {}) {
  const value = await openDialog({
    title,
    body: el('p', { text: message }),
    buttons: [
      { label: 'Cancel', value: 'cancel' },
      { label: confirmLabel, value: 'ok', primary: !danger, danger },
    ],
  });
  return value === 'ok';
}

/**
 * Asks for a text. validate(text) may return an error message (or a promise of one) to keep the dialog open,
 * e.g. after a server-side rejection. Resolves with the text or null.
 */
export async function promptDialog(title, label, { value = '', confirmLabel = 'OK', validate } = {}) {
  const input = el('input', { class: 'input', type: 'text', value, required: true, 'aria-label': label });
  const error = el('p', { class: 'field-error', role: 'alert' });
  let text = null;
  const result = await openDialog({
    title,
    body: [el('label', { class: 'field' }, el('span', { text: label }), input), error],
    buttons: [
      { label: 'Cancel', value: 'cancel' },
      { label: confirmLabel, value: 'ok', primary: true },
    ],
    onSubmit: async () => {
      text = input.value.trim();
      const message = validate ? await validate(text) : null;
      error.textContent = message || '';
      return !message;
    },
  });
  return result === 'ok' ? text : null;
}

/**
 * Lets the user pick one of several options. options: [{ value, label }]. Resolves with the value or null.
 */
export async function chooseDialog(title, label, options, { confirmLabel = 'OK', validate } = {}) {
  const select = el('select', { class: 'input', 'aria-label': label },
    options.map((o) => el('option', { value: o.value }, o.label)));
  const error = el('p', { class: 'field-error', role: 'alert' });
  let chosen = null;
  const result = await openDialog({
    title,
    body: [el('label', { class: 'field' }, el('span', { text: label }), select), error],
    buttons: [
      { label: 'Cancel', value: 'cancel' },
      { label: confirmLabel, value: 'ok', primary: true },
    ],
    onSubmit: async () => {
      chosen = select.value;
      const message = validate ? await validate(chosen) : null;
      error.textContent = message || '';
      return !message;
    },
  });
  return result === 'ok' ? chosen : null;
}
