// Library filter bar: tri-state chips for the processing flags, media type, store status, label/location/person
// filters, the import-job chip and the file name search. Changes are reported as query changes.
import { el, debounce, replace } from '../../core/dom.js';
import { createTriState } from '../../controls/tri-state.js';
import { createTagFilter } from './tag-filter.js';

const toBool = (value) => (value === 'true' ? true : value === 'false' ? false : null);
const fromBool = (value) => (value === null ? null : String(value));

function select(label, options, onChange) {
  const node = el('select', { class: 'input input-small', 'aria-label': label },
    options.map(([value, text]) => el('option', { value }, text)));
  node.addEventListener('change', () => onChange(node.value || null));
  return node;
}

/** @param {{ onChange: (changes: object) => void }} options */
export function createFilterBar(host, { onChange }) {
  const flags = [
    ['labeled', 'Labeled'], ['located', 'Located'], ['peopleTagged', 'People tagged'], ['fullyProcessed', 'Fully processed'],
  ].map(([key, label]) => ({ key, control: createTriState(label, (value) => onChange({ [key]: fromBool(value) })) }));

  const mediaType = select('Media type', [['', 'All media'], ['image', 'Images'], ['video', 'Videos']], (v) => onChange({ mediaType: v }));
  const label = createTagFilter({ kind: 'labels', label: 'Label', onChange: (id) => onChange({ labelId: id }) });
  const location = createTagFilter({ kind: 'locations', label: 'Location', onChange: (id) => onChange({ locationId: id }) });
  const person = createTagFilter({ kind: 'people', label: 'Person', onChange: (id) => onChange({ personId: id }) });
  const search = el('input', { class: 'input input-small', type: 'search', placeholder: 'File name…', 'aria-label': 'Search file name' });
  search.addEventListener('input', debounce(() => onChange({ q: search.value.trim() || null }), 300));
  const importChip = el('div');

  host.append(el('div', { class: 'filter-bar library-filters' },
    el('div', { class: 'filter-row' }, flags.map((f) => f.control.element)),
    el('div', { class: 'filter-row' }, mediaType, label.element, location.element, person.element, search, importChip)));

  return {
    set(query) {
      for (const flag of flags) flag.control.set(toBool(query[flag.key]));
      mediaType.value = query.mediaType || '';
      label.set(query.labelId || null);
      location.set(query.locationId || null);
      person.set(query.personId || null);
      if (document.activeElement !== search) search.value = query.q || '';
      replace(importChip, query.importJobId ? el('span', { class: 'chip chip-filter' },
        el('span', { text: `Import #${query.importJobId}` }),
        el('button', { type: 'button', class: 'chip-remove', 'aria-label': 'Clear import filter', onClick: () => onChange({ importJobId: null }) }, '×')) : null);
    },
  };
}
