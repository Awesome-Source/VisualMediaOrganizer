// Two-level assignment tree of the review sidebar: the years of the import, each with its collections. Years are
// headings; clicking a collection assigns the selected items to it (handled by the owner).
import { el, replace, setBlocked } from '../../core/dom.js';
import { formatCount } from '../../core/format.js';

/**
 * years: [{ year, itemCount, collections: [{ name, collectionId, isDetected, assignedCount }] }]
 * collectionId is null for detected names that are not collections yet (assigning one creates it).
 *
 * @param {HTMLElement} host
 * @param {{ onAssign: (target: { year: number, collectionId?: number, newCollectionName?: string, name: string }) => void }} options
 */
export function createAssignTree(host, { onAssign }) {
  const blockReason = (year, { assignableYear, blockedReason }) => {
    if (blockedReason) return blockedReason;
    if (assignableYear !== year) return `The selection is from ${assignableYear}.`;
    return null;
  };

  const collectionNode = (year, collection, state) => {
    const target = collection.collectionId != null
      ? { year, collectionId: collection.collectionId, name: collection.name }
      : { year, newCollectionName: collection.name, name: collection.name };
    const button = el('button', { type: 'button', class: 'tree-node', onClick: () => onAssign(target) },
      el('span', { class: 'tree-label', text: collection.name }),
      collection.isDetected ? el('span', { class: 'chip chip-small', text: 'detected' }) : null,
      collection.assignedCount > 0 ? el('span', { class: 'count', text: formatCount(collection.assignedCount) }) : null);
    setBlocked(button, blockReason(year, state));
    return el('li', {}, button);
  };

  const yearNode = (year, state) => el('li', { class: 'tree-year' },
    el('div', { class: 'tree-year-title' },
      el('span', { class: 'tree-label', text: String(year.year) }),
      el('span', { class: 'count', text: formatCount(year.itemCount) })),
    year.collections.length === 0
      ? el('p', { class: 'muted small tree-empty', text: 'No collections yet.' })
      : el('ul', { class: 'tree-children' }, year.collections.map((c) => collectionNode(year.year, c, state))));

  return {
    /** state: { assignableYear: number|null, blockedReason: string|null } */
    render(years, state) {
      replace(host, years.length === 0
        ? el('p', { class: 'muted small', text: 'No items to assign.' })
        : el('ul', { class: 'tree' }, years.map((year) => yearNode(year, state))));
    },
  };
}
