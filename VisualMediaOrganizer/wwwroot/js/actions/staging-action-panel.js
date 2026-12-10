// Bulk decisions of the pending import: assign a collection (existing, or a new name the server creates),
// mark irrelevant, clear the decision. Used by the review grid and the viewer.
import { el, setBlocked } from '../core/dom.js';
import { formatCount } from '../core/format.js';
import { toast } from '../core/toast.js';
import { createCollectionPicker } from '../controls/collection-picker.js';
import { stagingDecisions } from './staging-decisions.js';

/**
 * @param {{ title?: string, onDone: (ids: number[]) => void }} options
 * update({ ids, years }): years = distinct years of the selection (as far as known).
 */
export function createStagingActionPanel({ title = 'Decision', onDone }) {
  const picker = createCollectionPicker({ label: 'Collection to assign' });
  const assign = el('button', { class: 'button primary', type: 'button' }, 'Assign collection');
  const irrelevant = el('button', { class: 'button danger', type: 'button' }, 'Mark irrelevant');
  const clearDecision = el('button', { class: 'button', type: 'button' }, 'Clear decision');
  const yearNote = el('p', { class: 'muted small' });
  const heading = el('h3', { class: 'panel-title', text: title });
  const guardText = el('p', { class: 'guard-reason' });

  const element = el('section', { class: 'action-panel', 'aria-label': title },
    heading,
    el('div', { class: 'action-group' }, el('h4', { text: 'Collection' }), picker.element, yearNote, assign),
    el('div', { class: 'action-group button-row' }, irrelevant, clearDecision),
    guardText);

  let ids = [];
  let years = [];
  let guard = null;
  let reloadPicker = true;

  const refreshState = () => {
    const noSelection = ids.length === 0 ? 'Select items first.' : null;
    const severalYears = years.length > 1 ? 'The selection spans several years. Select items of one year to assign a collection.' : null;
    yearNote.textContent = severalYears || (years.length === 1 ? `Collections of ${years[0]}.` : '');
    picker.setDisabled(guard || noSelection || severalYears);
    setBlocked(assign, guard || noSelection || severalYears);
    setBlocked(irrelevant, guard || noSelection);
    setBlocked(clearDecision, guard || noSelection);
    guardText.textContent = guard || '';
  };

  const run = async (action) => {
    const target = [...ids];
    try {
      await action(target);
      onDone(target);
    } catch (error) {
      toast.fromError(error);
    }
  };

  assign.addEventListener('click', () => {
    const value = picker.value;
    if (!value) {
      toast.warning('Choose a collection or enter a new name.');
      return;
    }
    run(async (target) => {
      const result = await stagingDecisions.assignCollection(target, value);
      toast.success(`${formatCount(target.length)} item(s) assigned to “${result.collectionName}”.`);
      reloadPicker = true;
    });
  });

  irrelevant.addEventListener('click', () => run(async (target) => {
    const result = await stagingDecisions.markIrrelevant(target);
    toast.success(`${formatCount(result.count)} item(s) marked irrelevant.`);
  }));

  clearDecision.addEventListener('click', () => run(async (target) => {
    const result = await stagingDecisions.clearDecision(target);
    toast.success(`Decision cleared for ${formatCount(result.count)} item(s).`);
  }));

  refreshState();

  return {
    element,
    async update({ ids: selectedIds, years: selectedYears }) {
      ids = selectedIds;
      const yearChanged = selectedYears.length !== years.length || selectedYears[0] !== years[0];
      years = selectedYears;
      heading.textContent = ids.length > 1 ? `${title} (${formatCount(ids.length)} selected)` : title;
      if (yearChanged || reloadPicker) {
        reloadPicker = false;
        try {
          await picker.load(years.length === 1 ? years[0] : null);
        } catch (error) {
          toast.fromError(error);
        }
      }
      refreshState();
    },
    setGuard(reason) {
      guard = reason;
      refreshState();
    },
  };
}
