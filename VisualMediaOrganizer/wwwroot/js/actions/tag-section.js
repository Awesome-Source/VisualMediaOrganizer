// Labels, locations or people of the action panel: input with autocomplete and the 10 recent tags as chips, the tags
// already on the selection ("on all" / "on some") with remove, and the "none" button ("No label" / "No location" /
// "No person", rule 4.7). The none mark is a flag on the item that excludes tags of the same kind.
import { api } from '../core/api.js';
import { el, replace, setBlocked } from '../core/dom.js';
import { formatCount } from '../core/format.js';
import { toast } from '../core/toast.js';
import { createTagInput } from '../controls/tag-input.js';

const PLACEHOLDERS = { labels: 'Add a label…', locations: 'Add a location…', people: 'Add a person…' };

/**
 * @param {{ kind: 'labels'|'locations'|'people', title: string, noneLabel: string, onDone: (ids: number[]) => void }} options
 */
export function createTagSection({ kind, title, noneLabel, onDone }) {
  const current = el('div', { class: 'chip-list current-tags', 'aria-label': `${title} on the selection` });
  const noneButton = el('button', { class: 'button', type: 'button' }, noneLabel);
  let ids = [];
  let guard = null;

  const apply = async (body, message) => {
    const target = [...ids];
    try {
      await api.post(`/api/media/actions/${kind}`, { ids: target, ...body });
      toast.success(message(target.length));
      onDone(target);
    } catch (error) {
      toast.fromError(error);
    }
  };

  const input = createTagInput({
    kind,
    label: `Add ${title.toLowerCase()}`,
    placeholder: PLACEHOLDERS[kind],
    onPick: (tag) => apply({ add: [tag.name] }, (n) => `“${tag.name}” added to ${formatCount(n)} item(s).`),
  });

  noneButton.addEventListener('click', () => apply({ none: true }, (n) => `${noneLabel} set on ${formatCount(n)} item(s).`));

  const element = el('section', { class: 'action-group' },
    el('h4', { text: title }), current, input.element, el('div', { class: 'button-row' }, noneButton));

  const refreshControls = () => {
    const blocked = guard || (ids.length === 0 ? 'Select items first.' : null);
    input.setDisabled(blocked);
    setBlocked(noneButton, blocked);
    for (const button of current.querySelectorAll('button')) setBlocked(button, blocked);
  };

  /** A chip for something on `count` of `itemCount` items, with a remove button. */
  const chip = (name, count, itemCount, extraClass, onRemove) => {
    const onAll = count === itemCount;
    return el('span', { class: `chip${onAll ? ' chip-all' : ' chip-some'}${extraClass}` },
      el('span', { text: name }),
      onAll ? null : el('span', { class: 'chip-meta', text: `${formatCount(count)} of ${formatCount(itemCount)}` }),
      el('button', { type: 'button', class: 'chip-remove', 'aria-label': `Remove ${name}`, onClick: onRemove }, '×'));
  };

  return {
    element,
    /** usages: TagUsage[] of the selection; noneCount: items marked "none"; itemCount: size of the selection. */
    show(selectedIds, usages, noneCount, itemCount) {
      ids = selectedIds;
      const chips = usages.map((tag) => chip(tag.name, tag.itemCount, itemCount, '',
        () => apply({ remove: [tag.id] }, (n) => `“${tag.name}” removed from ${formatCount(n)} item(s).`)));
      if (noneCount > 0) {
        chips.unshift(chip(noneLabel, noneCount, itemCount, ' chip-none',
          () => apply({ none: false }, (n) => `${noneLabel} cleared on ${formatCount(n)} item(s).`)));
      }
      replace(current, chips.length === 0
        ? el('span', { class: 'muted small', text: ids.length ? `No ${title.toLowerCase()} yet.` : '' })
        : chips);
      refreshControls();
    },
    setGuard(reason) {
      guard = reason;
      refreshControls();
    },
    refreshRecent: () => input.refreshRecent(),
  };
}
