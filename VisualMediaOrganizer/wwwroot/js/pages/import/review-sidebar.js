// Sidebar of the import review: Mark irrelevant / Clear decision for the selection, "Add collection" (creates the
// collection right away) and the year → collection tree, where a click assigns the selection.
// Shows only the years of the import; per year its collections and the detected names (prestructured imports).
import { api } from '../../core/api.js';
import { el, setBlocked } from '../../core/dom.js';
import { formatCount } from '../../core/format.js';
import { toast } from '../../core/toast.js';
import { stagingDecisions } from '../../actions/staging-decisions.js';
import { createAddCollectionForm } from './add-collection-form.js';
import { createAssignTree } from './assign-tree.js';

const key = (name) => name.trim().toLowerCase();

/** Merges the pending tree (GET /api/imports/pending/collections) and the collections per year. */
function buildYears(pendingTree, collections) {
  return pendingTree.map((year) => {
    const byKey = new Map();
    const put = (entry) => {
      if (!byKey.has(key(entry.name))) byKey.set(key(entry.name), entry);
    };
    const entry = (name, overrides) => ({ name, collectionId: null, isDetected: false, assignedCount: 0, ...overrides });

    for (const c of collections.filter((c) => c.year === year.year)) put(entry(c.name, { collectionId: c.id }));
    for (const node of year.assigned) {
      const existing = [...byKey.values()].find((e) => e.collectionId === node.collectionId);
      if (existing) existing.assignedCount = node.itemCount;
      else put(entry(node.name, { collectionId: node.collectionId, assignedCount: node.itemCount }));
    }
    for (const node of year.detected) put(entry(node.name, { isDetected: true }));

    const sorted = [...byKey.values()].sort((a, b) => a.name.localeCompare(b.name, undefined, { sensitivity: 'base' }));
    return { year: year.year, itemCount: year.itemCount, collections: sorted };
  });
}

/**
 * @param {HTMLElement} host
 * @param {{ onDone: (ids: number[]) => void }} options  onDone is called after a successful decision.
 */
export function createReviewSidebar(host, { onDone }) {
  const irrelevant = el('button', { class: 'button danger', type: 'button' }, 'Mark irrelevant');
  const clearDecision = el('button', { class: 'button', type: 'button' }, 'Clear decision');
  const selectionNote = el('p', { class: 'muted small' });
  const guardText = el('p', { class: 'guard-reason' });
  const form = createAddCollectionForm({ onAdd: (entry) => addName(entry) });
  const treeHost = el('div');
  const tree = createAssignTree(treeHost, { onAssign: (target) => assign(target) });

  host.append(el('section', { class: 'review-sidebar-content', 'aria-label': 'Decisions' },
    el('div', { class: 'action-group' },
      el('h3', { class: 'panel-title', text: 'Selection' }), selectionNote,
      el('div', { class: 'button-row' }, irrelevant, clearDecision), guardText),
    el('div', { class: 'action-group' }, el('h4', { text: 'Add collection' }), form.element),
    el('div', { class: 'action-group' }, el('h4', { text: 'Assign to collection' }), treeHost)));

  let pendingTree = [];
  let collections = [];
  let years = [];
  let ids = [];
  let selectionYears = [];
  let guard = null;
  let busy = false;

  const importYears = () => pendingTree.map((y) => y.year).sort((a, b) => a - b);

  function selectionBlock() {
    if (guard) return guard;
    if (busy) return 'Saving…';
    if (ids.length === 0) return 'Select items first.';
    return null;
  }

  function render() {
    const block = selectionBlock();
    const assignBlock = block
      || (selectionYears.length > 1 ? 'The selection spans several years. Select items of one year to assign a collection.' : null)
      || (selectionYears.length === 0 ? 'The year of the selection is unknown.' : null);
    selectionNote.textContent = ids.length === 0 ? 'No items selected.' : `${formatCount(ids.length)} item(s) selected.`;
    setBlocked(irrelevant, block);
    setBlocked(clearDecision, block);
    guardText.textContent = guard || '';
    form.setDisabled(guard);
    form.setYears(importYears(), selectionYears.length === 1 ? selectionYears[0] : null);
    tree.render(years, { assignableYear: selectionYears.length === 1 ? selectionYears[0] : null, blockedReason: assignBlock });
  }

  const rebuild = () => {
    years = buildYears(pendingTree, collections);
    render();
  };

  /** Creates the collection (validated by the server) and reloads the tree. Returns true when it was created. */
  async function addName({ year, name }) {
    if (!years.some((y) => y.year === year)) {
      toast.warning(`The import has no items from ${year}.`);
      return false;
    }
    try {
      const created = await api.post('/api/collections', { year, name });
      toast.success(`Collection “${created.name}” created in ${year}.`);
    } catch (error) {
      toast.fromError(error);
      return false;
    }
    await load();
    return true;
  }

  async function run(action) {
    const target = [...ids];
    busy = true;
    render();
    try {
      await action(target);
      onDone(target);
    } catch (error) {
      toast.fromError(error);
    } finally {
      busy = false;
      render();
    }
  }

  // A detected name without a collection is sent as newCollectionName; the server creates the collection.
  function assign({ year, collectionId, newCollectionName }) {
    const value = collectionId != null ? { collectionId } : { newCollectionName };
    run(async (selected) => {
      const result = await stagingDecisions.assignCollection(selected, value);
      toast.success(`${formatCount(selected.length)} item(s) of ${year} assigned to “${result.collectionName}”.`);
    });
  }

  irrelevant.addEventListener('click', () => run(async (selected) => {
    const result = await stagingDecisions.markIrrelevant(selected);
    toast.success(`${formatCount(result.count)} item(s) marked irrelevant.`);
  }));

  clearDecision.addEventListener('click', () => run(async (selected) => {
    const result = await stagingDecisions.clearDecision(selected);
    toast.success(`Decision cleared for ${formatCount(result.count)} item(s).`);
  }));

  async function load() {
    try {
      [pendingTree, collections] = await Promise.all([api.get('/api/imports/pending/collections'), api.get('/api/collections')]);
      rebuild();
    } catch (error) {
      toast.fromError(error);
    }
  }

  render();

  return {
    load,
    /** The years with items in the import, ascending. */
    get years() {
      return importYears();
    },
    /** ids: the selected item ids; years: the distinct years of the selection (as far as known). */
    update({ ids: selectedIds, years: selectedYears }) {
      ids = selectedIds;
      selectionYears = selectedYears;
      render();
    },
    setGuard(reason) {
      guard = reason;
      render();
    },
  };
}
