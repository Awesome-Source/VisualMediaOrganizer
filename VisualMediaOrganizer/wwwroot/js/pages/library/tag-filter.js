// A single label / location / person filter: pick a tag with autocomplete; the chosen tag is shown as a chip with a
// clear button. The name of a tag id from the URL is read from GET /api/{kind}/{id}.
import { api } from '../../core/api.js';
import { el, replace } from '../../core/dom.js';
import { createTagInput } from '../../controls/tag-input.js';

/**
 * @param {{ kind: 'labels'|'locations'|'people', label: string, onChange: (id: string|null) => void }} options
 */
export function createTagFilter({ kind, label, onChange }) {
  const input = createTagInput({
    kind, label: `Filter by ${label.toLowerCase()}`, placeholder: `${label}…`, allowCreate: false, showRecent: false,
    onPick: (tag) => onChange(String(tag.id)),
  });
  const element = el('div', { class: 'tag-filter' });
  let currentId = null;

  async function set(id) {
    if (id === currentId) return;
    currentId = id;
    if (!id) {
      replace(element, input.element);
      return;
    }
    let name = `#${id}`;
    try {
      name = (await api.get(`/api/${kind}/${id}`)).name;
    } catch {
      // Unknown id: keep the number.
    }
    if (currentId !== id) return;
    replace(element, el('span', { class: 'chip chip-filter' },
      el('span', { text: `${label}: ${name}` }),
      el('button', { type: 'button', class: 'chip-remove', 'aria-label': `Clear ${label.toLowerCase()} filter`, onClick: () => onChange(null) }, '×')));
  }

  replace(element, input.element);
  return { element, set };
}
