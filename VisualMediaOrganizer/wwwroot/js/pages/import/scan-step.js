// Import step 1: the absolute path of the source directory and "Input is prestructured". Server validation errors
// are shown inline; the Scan button is disabled with the guard reason while a scan or import runs.
import { api } from '../../core/api.js';
import { el, replace, setBlocked } from '../../core/dom.js';
import { guards } from '../../core/guards.js';
import { jobState } from '../../shell/job-state.js';

const LAST_PATH_KEY = 'vmo.lastScanPath';

/**
 * @param {HTMLElement} host
 * @param {{ notice?: string|null, onStarted: (jobId: number) => void }} options
 */
export function renderScanStep(host, { notice, onStarted }) {
  const pathInput = el('input', {
    class: 'input', id: 'scan-path', type: 'text', required: true, spellcheck: 'false',
    placeholder: 'D:\\Photos\\ToImport', value: localStorage.getItem(LAST_PATH_KEY) || '', 'aria-describedby': 'scan-error',
  });
  const prestructured = el('input', { type: 'checkbox', id: 'scan-prestructured' });
  const error = el('p', { class: 'field-error', id: 'scan-error', role: 'alert' });
  const submit = el('button', { class: 'button primary', type: 'submit' }, 'Scan');
  const guardText = el('p', { class: 'guard-reason' });

  const form = el('form', { class: 'card scan-form' },
    el('h2', { text: 'Choose the source directory' }),
    notice ? el('div', { class: 'notice notice-warning', role: 'status', text: notice }) : null,
    el('label', { class: 'field', for: 'scan-path' }, el('span', { text: 'Absolute path of the folder to import' }), pathInput),
    error,
    el('label', { class: 'checkbox' }, prestructured, el('span', {}, 'Input is prestructured (', el('code', { text: '<year>/<collection>/…' }), ')')),
    el('div', { class: 'button-row' }, submit),
    guardText);
  replace(host, form);

  const updateGuard = () => {
    const reason = guards.scan(jobState.guardState, false);
    setBlocked(submit, reason);
    guardText.textContent = reason || '';
  };
  const unsubscribe = jobState.subscribe(updateGuard);
  updateGuard();

  form.addEventListener('submit', async (event) => {
    event.preventDefault();
    error.textContent = '';
    submit.disabled = true;
    try {
      const rootPath = pathInput.value.trim();
      const result = await api.post('/api/imports/scan', { rootPath, prestructured: prestructured.checked });
      localStorage.setItem(LAST_PATH_KEY, rootPath);
      onStarted(result.jobId);
    } catch (failure) {
      error.textContent = failure.message;
      pathInput.focus();
      updateGuard();
    }
  });
  pathInput.focus();

  return { dispose: unsubscribe };
}
