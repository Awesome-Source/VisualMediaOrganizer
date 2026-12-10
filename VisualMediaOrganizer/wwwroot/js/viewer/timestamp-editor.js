// Editing the file timestamp of the current item (rule 4.9 / spec 5.4). When the local year changes, a collection of
// the new year is chosen (required in the library, optional in staging). The file itself is never touched.
import { api } from '../core/api.js';
import { el, replace, setBlocked } from '../core/dom.js';
import { formatDateTime, fromLocalInputValue, localYear, toLocalInputValue } from '../core/format.js';
import { toast } from '../core/toast.js';
import { createCollectionPicker } from '../controls/collection-picker.js';

/**
 * @param {{ kind: 'library'|'staging', onSaved: (id: number) => void }} options
 */
export function createTimestampEditor({ kind, onSaved }) {
  const value = el('span');
  const editButton = el('button', { class: 'button button-small', type: 'button' }, 'Edit');
  const input = el('input', { class: 'input', type: 'datetime-local', step: '1', 'aria-label': 'New file timestamp (local time)' });
  const picker = createCollectionPicker({ label: 'Collection of the new year' });
  const pickerNote = el('p', { class: 'muted small' });
  const pickerBox = el('div', { class: 'year-change', hidden: true }, pickerNote, picker.element);
  const error = el('p', { class: 'field-error', role: 'alert' });
  const save = el('button', { class: 'button primary button-small', type: 'button' }, 'Save');
  const cancel = el('button', { class: 'button button-small', type: 'button' }, 'Cancel');
  const form = el('div', { class: 'timestamp-form', hidden: true }, input, pickerBox, error, el('div', { class: 'button-row' }, save, cancel));
  const element = el('section', { class: 'timestamp-editor', 'aria-label': 'File timestamp' },
    el('h3', { class: 'panel-title', text: 'File timestamp' }), el('div', { class: 'timestamp-current' }, value, editButton), form);

  let detail = null;
  let pickerYear = null;

  const newYear = () => {
    const iso = fromLocalInputValue(input.value);
    return iso ? localYear(iso) : null;
  };

  const updatePicker = async () => {
    const year = newYear();
    const changes = year !== null && detail && year !== detail.year;
    pickerBox.hidden = !changes;
    if (!changes || pickerYear === year) return;
    pickerYear = year;
    pickerNote.textContent = kind === 'library'
      ? `The year changes to ${year}. Choose a collection of ${year}; the file is moved.`
      : `The year changes to ${year}. Optionally choose a collection of ${year}; otherwise a conflicting decision is cleared.`;
    try {
      await picker.load(year);
    } catch (failure) {
      toast.fromError(failure);
    }
  };

  const close = () => {
    form.hidden = true;
    editButton.hidden = false;
    error.textContent = '';
  };

  editButton.addEventListener('click', () => {
    input.value = toLocalInputValue(detail.fileTimestampUtc);
    pickerYear = null;
    pickerBox.hidden = true;
    form.hidden = false;
    editButton.hidden = true;
    input.focus();
  });
  input.addEventListener('change', updatePicker);
  cancel.addEventListener('click', close);
  save.addEventListener('click', async () => {
    const iso = fromLocalInputValue(input.value);
    if (!iso) {
      error.textContent = 'Enter a valid date and time.';
      return;
    }
    const body = { fileTimestampUtc: iso };
    if (!pickerBox.hidden && picker.value) Object.assign(body, picker.value);
    const url = kind === 'library'
      ? `/api/media/${detail.id}/file-timestamp`
      : `/api/imports/pending/items/${detail.id}/file-timestamp`;
    try {
      const result = await api.put(url, body);
      toast.success('File timestamp saved.');
      if (result?.notice) toast.info(result.notice);
      close();
      onSaved(detail.id);
    } catch (failure) {
      error.textContent = failure.message;
    }
  });

  return {
    element,
    show(itemDetail) {
      detail = itemDetail;
      replace(value, formatDateTime(detail.fileTimestampUtc, true));
      close();
    },
    setGuard(reason) {
      setBlocked(editButton, reason);
      setBlocked(save, reason);
    },
  };
}
