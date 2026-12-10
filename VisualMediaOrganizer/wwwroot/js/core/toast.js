// Toast notifications in an aria-live region (created by the page shell, or lazily here).
import { el } from './dom.js';

function region() {
  let node = document.getElementById('toasts');
  if (!node) {
    node = el('div', { id: 'toasts', class: 'toasts', role: 'status', 'aria-live': 'polite' });
    document.body.append(node);
  }
  return node;
}

function show(kind, message, timeout) {
  const close = el('button', { class: 'icon-button', type: 'button', 'aria-label': 'Dismiss', text: '×' });
  const toastNode = el('div', { class: `toast toast-${kind}` }, el('span', { text: message }), close);
  const remove = () => toastNode.remove();
  close.addEventListener('click', remove);
  region().append(toastNode);
  if (timeout) setTimeout(remove, timeout);
}

export const toast = {
  success: (message) => show('success', message, 4000),
  info: (message) => show('info', message, 5000),
  warning: (message) => show('warning', message, 8000),
  error: (message) => show('error', message, 10000),
  /** Shows an ApiError (ProblemDetails detail) or any other error. */
  fromError: (error) => show('error', error?.message || 'Something went wrong.', 10000),
};
