// Tag input with autocomplete (GET /api/{kind}/autocomplete) and, optionally, the 10 most recent tags as one-click
// chips (GET /api/{kind}/recent). Implements the ARIA combobox pattern with a listbox.
import { api, qs } from '../core/api.js';
import { el, replace, debounce, setBlocked } from '../core/dom.js';
import { toast } from '../core/toast.js';

let instanceCounter = 0;

/**
 * @param {{ kind: 'labels'|'people'|'locations', label: string, placeholder?: string, allowCreate?: boolean,
 *           showRecent?: boolean, onPick: (tag: {id: number|null, name: string}) => void }} options
 *   onPick gets an existing tag, or { id: null, name } for a new name (created by the server).
 */
export function createTagInput({ kind, label, placeholder, allowCreate = true, showRecent = true, onPick }) {
  const listId = `tag-list-${++instanceCounter}`;
  const input = el('input', {
    class: 'input', type: 'text', role: 'combobox', autocomplete: 'off', placeholder: placeholder || 'Type to search…',
    'aria-label': label, 'aria-autocomplete': 'list', 'aria-expanded': 'false', 'aria-controls': listId,
  });
  const list = el('ul', { class: 'autocomplete-list', role: 'listbox', id: listId, hidden: true });
  const recent = el('div', { class: 'chip-list recent-chips', 'aria-label': `Recent ${label.toLowerCase()}` });
  const element = el('div', { class: 'tag-input' }, el('div', { class: 'autocomplete' }, input, list), showRecent ? recent : null);

  let options = [];
  let active = -1;
  let disabledReason = null;

  const close = () => {
    list.hidden = true;
    input.setAttribute('aria-expanded', 'false');
    input.removeAttribute('aria-activedescendant');
    active = -1;
  };

  const pick = (option) => {
    close();
    input.value = '';
    onPick(option);
  };

  const highlight = (index) => {
    active = index;
    [...list.children].forEach((child, i) => child.setAttribute('aria-selected', String(i === index)));
    if (index >= 0) input.setAttribute('aria-activedescendant', `${listId}-${index}`);
  };

  const render = (text) => {
    const exact = options.some((o) => o.name === text);
    const entries = options.map((o) => ({ id: o.id, name: o.name, label: o.name }));
    if (allowCreate && text && !exact) entries.push({ id: null, name: text, label: `Create “${text}”` });
    replace(list, entries.map((entry, index) => el('li', {
      id: `${listId}-${index}`, role: 'option', class: entry.id === null ? 'create-option' : null,
      onMousedown: (event) => {
        event.preventDefault();
        pick({ id: entry.id, name: entry.name });
      },
    }, entry.label)));
    options = entries;
    list.hidden = entries.length === 0;
    input.setAttribute('aria-expanded', String(!list.hidden));
    highlight(entries.length > 0 ? 0 : -1);
  };

  const search = debounce(async () => {
    const text = input.value.trim();
    if (!text) {
      close();
      return;
    }
    try {
      options = await api.get(`/api/${kind}/autocomplete${qs({ q: text })}`);
      if (input.value.trim() === text) render(text);
    } catch (error) {
      toast.fromError(error);
    }
  }, 200);

  input.addEventListener('input', search);
  input.addEventListener('blur', () => setTimeout(close, 100));
  input.addEventListener('keydown', (event) => {
    if (event.key === 'ArrowDown' && options.length) {
      event.preventDefault();
      highlight(Math.min(options.length - 1, active + 1));
    } else if (event.key === 'ArrowUp' && options.length) {
      event.preventDefault();
      highlight(Math.max(0, active - 1));
    } else if (event.key === 'Enter') {
      event.preventDefault();
      const text = input.value.trim();
      if (!list.hidden && active >= 0) pick(options[active]);
      else if (text && allowCreate) pick({ id: null, name: text });
    } else if (event.key === 'Escape') {
      close();
    }
  });

  async function refreshRecent() {
    if (!showRecent) return;
    try {
      const tags = await api.get(`/api/${kind}/recent`);
      replace(recent, tags.map((tag) => el('button', {
        type: 'button', class: 'chip chip-button', disabled: !!disabledReason, title: disabledReason,
        onClick: () => onPick({ id: tag.id, name: tag.name }),
      }, tag.name)));
    } catch (error) {
      toast.fromError(error);
    }
  }

  function setDisabled(reason) {
    disabledReason = reason;
    setBlocked(input, reason);
    for (const chip of recent.querySelectorAll('button')) setBlocked(chip, reason);
  }

  return { element, refreshRecent, setDisabled, focus: () => input.focus() };
}
