// Two-level filter tree of the library sidebar: "All years", then the years (collapsible), each with its collections.
// Clicking a year or a collection selects it as filter; the toggles only expand/collapse (handled by the owner).
import { el, replace } from '../../core/dom.js';
import { formatCount } from '../../core/format.js';

/**
 * years: [{ year, total, collections: [{ id, name, itemCount }] }]
 *
 * @param {HTMLElement} host
 * @param {{ onSelect: (changes: { year: string|null, collectionId: string|null }) => void,
 *           onToggle: (year: number) => void }} options
 */
export function createYearCollectionTree(host, { onSelect, onToggle }) {
  const node = (label, count, active, onClick) =>
    el('button', { type: 'button', class: `tree-node${active ? ' active' : ''}`, 'aria-pressed': String(active), onClick },
      el('span', { class: 'tree-label', text: label }), el('span', { class: 'count', text: formatCount(count) }));

  const toggle = (year, open) => el('button', {
    type: 'button',
    class: 'tree-toggle',
    'aria-expanded': String(open),
    'aria-label': `${open ? 'Collapse' : 'Expand'} ${year}`,
    text: open ? '▾' : '▸',
    onClick: () => onToggle(year),
  });

  const collectionNode = (year, collection, state) => el('li', {},
    node(collection.name, collection.itemCount, collection.id === state.collectionId,
      () => onSelect({ year: String(year), collectionId: String(collection.id) })));

  const yearNode = (year, state) => {
    const open = state.expanded.has(year.year);
    const active = year.year === state.year && state.collectionId === null;
    return el('li', { class: 'tree-year' },
      el('div', { class: 'tree-row' },
        toggle(year.year, open),
        node(String(year.year), year.total, active, () => onSelect({ year: String(year.year), collectionId: null }))),
      !open ? null : year.collections.length === 0
        ? el('p', { class: 'muted small tree-empty', text: 'No collections.' })
        : el('ul', { class: 'tree-children' }, year.collections.map((c) => collectionNode(year.year, c, state))));
  };

  return {
    /** state: { year: number|null, collectionId: number|null, expanded: Set<number> } */
    render(years, state) {
      const total = years.reduce((sum, y) => sum + y.total, 0);
      replace(host, el('ul', { class: 'tree' },
        el('li', {},
          el('div', { class: 'tree-row' },
            el('span', { class: 'tree-toggle-spacer' }),
            node('All years', total, state.year === null, () => onSelect({ year: null, collectionId: null })))),
        years.map((year) => yearNode(year, state))));
    },
  };
}
