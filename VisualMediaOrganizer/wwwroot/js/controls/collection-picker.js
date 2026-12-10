// Collection picker for one year: the existing collections of that year plus "Create new…" with a name field.
import { api, qs } from '../core/api.js';
import { el, replace, setBlocked } from '../core/dom.js';

const NEW = '__new__';

/**
 * load(year) fills the options with the collections of that year.
 * value: { collectionId } | { newCollectionName } | null (nothing chosen).
 */
export function createCollectionPicker({ label = 'Collection' } = {}) {
  const select = el('select', { class: 'input', 'aria-label': label });
  const nameInput = el('input', { class: 'input', type: 'text', placeholder: 'New collection name', 'aria-label': 'New collection name', hidden: true });
  const element = el('div', { class: 'collection-picker' }, select, nameInput);
  let year = null;

  select.addEventListener('change', () => {
    nameInput.hidden = select.value !== NEW;
    if (!nameInput.hidden) nameInput.focus();
  });

  async function load(forYear) {
    year = forYear;
    const collections = forYear === null ? [] : await api.get(`/api/collections${qs({ year: forYear })}`);
    replace(select,
      el('option', { value: '' }, forYear === null ? 'Choose a year first' : `Choose a collection of ${forYear}…`),
      collections.map((c) => el('option', { value: String(c.id) }, c.name)),
      forYear === null ? null : el('option', { value: NEW }, 'Create new…'));
    nameInput.value = '';
    nameInput.hidden = true;
  }

  return {
    element,
    load,
    get year() {
      return year;
    },
    /** The display text of the chosen option (or the typed new name). */
    get selectedLabel() {
      if (select.value === NEW) return nameInput.value.trim();
      return select.selectedOptions[0]?.textContent ?? '';
    },
    get value() {
      if (select.value === NEW) {
        const name = nameInput.value.trim();
        return name ? { newCollectionName: name } : null;
      }
      return select.value ? { collectionId: Number(select.value) } : null;
    },
    setDisabled(reason) {
      setBlocked(select, reason);
      setBlocked(nameInput, reason);
    },
    /** Shows an existing collection as the chosen option (or the placeholder when null or not loaded). */
    select(collectionId) {
      const value = collectionId == null ? '' : String(collectionId);
      select.value = [...select.options].some((o) => o.value === value) ? value : '';
      nameInput.value = '';
      nameInput.hidden = true;
    },
    reset() {
      select.value = '';
      nameInput.value = '';
      nameInput.hidden = true;
    },
  };
}
