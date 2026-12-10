// The library action panel for a selection (or the single viewer item): collection (moves the files; one year only),
// "Irrelevant" (to the trash, with confirmation), labels, locations and people. The state of the selection comes from
// POST /api/media/selection-summary.
import { api } from '../core/api.js';
import { el, setBlocked, debounce } from '../core/dom.js';
import { formatCount } from '../core/format.js';
import { confirmDialog } from '../core/dialog.js';
import { guards } from '../core/guards.js';
import { toast } from '../core/toast.js';
import { createCollectionPicker } from '../controls/collection-picker.js';
import { createTagSection } from './tag-section.js';

const EMPTY_SUMMARY = { itemCount: 0, years: [], collectionIds: [], labels: [], people: [], locations: [],
  itemsWithNoLabel: 0, itemsWithNoLocation: 0, itemsWithNoPerson: 0 };

/**
 * @param {{ title?: string, onDone: (ids: number[], options: { removed: boolean }) => void }} options
 */
export function createLibraryActionPanel({ title = 'Actions', onDone }) {
  const heading = el('h3', { class: 'panel-title', text: title });
  const picker = createCollectionPicker({ label: 'Move to collection' });
  const yearNote = el('p', { class: 'muted small' });
  const move = el('button', { class: 'button primary', type: 'button' }, 'Move to collection');
  const irrelevant = el('button', { class: 'button danger', type: 'button' }, 'Irrelevant…');
  const guardText = el('p', { class: 'guard-reason' });

  let ids = [];
  let summary = EMPTY_SUMMARY;
  let guardState = { runningKinds: new Set() };
  let pickerYear = undefined;
  let requestToken = 0;

  const done = (target, removed = false) => {
    onDone(target, { removed });
    if (!removed) refreshSummary();
  };

  const labels = createTagSection({ kind: 'labels', title: 'Labels', noneLabel: 'No label', onDone: (t) => { done(t); labels.refreshRecent(); } });
  const locations = createTagSection({ kind: 'locations', title: 'Locations', noneLabel: 'No location', onDone: (t) => { done(t); locations.refreshRecent(); } });
  const people = createTagSection({ kind: 'people', title: 'People', noneLabel: 'No person', onDone: (t) => { done(t); people.refreshRecent(); } });

  const element = el('section', { class: 'action-panel', 'aria-label': title },
    heading,
    el('section', { class: 'action-group' }, el('h4', { text: 'Collection' }), picker.element, yearNote, move),
    labels.element,
    locations.element,
    people.element,
    el('section', { class: 'action-group' }, irrelevant),
    guardText);

  const render = () => {
    const noSelection = ids.length === 0 ? 'Select items first.' : null;
    const severalYears = summary.years.length > 1
      ? 'The selection spans several years. A collection can only be assigned to items of one year.' : null;
    const moveBlocked = guards.libraryAction(guardState, true);
    const tagBlocked = guards.libraryAction(guardState, false);

    heading.textContent = ids.length > 1 ? `${title} (${formatCount(ids.length)} selected)` : title;
    yearNote.textContent = severalYears || (summary.years.length === 1 ? `Collections of ${summary.years[0]}. The files are moved.` : '');
    picker.setDisabled(moveBlocked || noSelection || severalYears);
    setBlocked(move, moveBlocked || noSelection || severalYears);
    setBlocked(irrelevant, moveBlocked || noSelection);
    labels.setGuard(tagBlocked);
    locations.setGuard(tagBlocked);
    people.setGuard(tagBlocked);
    guardText.textContent = moveBlocked || tagBlocked || '';

    labels.show(ids, summary.labels, summary.itemsWithNoLabel, summary.itemCount);
    locations.show(ids, summary.locations, summary.itemsWithNoLocation, summary.itemCount);
    people.show(ids, summary.people, summary.itemsWithNoPerson, summary.itemCount);
  };

  async function refreshSummary() {
    const token = ++requestToken;
    const target = [...ids];
    try {
      const result = target.length === 0 ? EMPTY_SUMMARY : await api.post('/api/media/selection-summary', { ids: target });
      if (token !== requestToken) return;
      summary = result;
      const year = summary.years.length === 1 ? summary.years[0] : null;
      if (year !== pickerYear) {
        pickerYear = year;
        await picker.load(year);
        if (token !== requestToken) return;
      }
      // Show the current collection when the whole selection belongs to one.
      picker.select(summary.collectionIds.length === 1 ? summary.collectionIds[0] : null);
      render();
    } catch (error) {
      if (token === requestToken) toast.fromError(error);
    }
  }
  const refreshSoon = debounce(refreshSummary, 150);

  move.addEventListener('click', async () => {
    const value = picker.value;
    if (!value) {
      toast.warning('Choose a collection or enter a new name.');
      return;
    }
    const target = [...ids];
    try {
      const result = await api.post('/api/media/actions/assign-collection', { ids: target, ...value });
      toast.success(`${formatCount(result.movedCount)} item(s) moved to “${picker.selectedLabel}”.`);
      pickerYear = undefined; // a new collection may have been created
      done(target);
    } catch (error) {
      toast.fromError(error);
    }
  });

  irrelevant.addEventListener('click', async () => {
    const target = [...ids];
    const confirmed = await confirmDialog('Mark irrelevant',
      `Mark ${formatCount(target.length)} item(s) irrelevant? They leave the library, their labels, locations and people are removed, ` +
      'and their files move to the trash (trash/<year>/<collection>/). They stay remembered as irrelevant for later imports.',
      { confirmLabel: 'Mark irrelevant', danger: true });
    if (!confirmed) return;
    try {
      const result = await api.post('/api/media/actions/mark-irrelevant', { ids: target });
      toast.success(`${formatCount(result.count)} item(s) marked irrelevant and moved to the trash.`);
      done(target, true);
    } catch (error) {
      toast.fromError(error);
    }
  });

  labels.refreshRecent();
  locations.refreshRecent();
  people.refreshRecent();
  picker.load(null);
  render();

  return {
    element,
    /** Sets the items the panel acts on and reloads their summary. */
    setIds(selectedIds, { immediate = false } = {}) {
      ids = selectedIds;
      if (ids.length === 0) {
        summary = EMPTY_SUMMARY;
        requestToken++;
        picker.reset();
        render();
        return;
      }
      if (immediate) refreshSummary();
      else refreshSoon();
    },
    setGuardState(state) {
      guardState = state;
      render();
    },
    refresh: refreshSummary,
  };
}
