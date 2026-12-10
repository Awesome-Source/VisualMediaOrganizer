// Import step 3: review the pending import. Counts and warnings, the decision sidebar (assignment tree), the filtered
// staging grid with the viewer, "already in library" items, and Complete / Cancel import.
import { api } from '../../core/api.js';
import { el, replace, setBlocked } from '../../core/dom.js';
import { formatCount, formatDateTime } from '../../core/format.js';
import { guards } from '../../core/guards.js';
import { confirmDialog } from '../../core/dialog.js';
import { toast } from '../../core/toast.js';
import { readItemHash } from '../../core/url-state.js';
import { jobState } from '../../shell/job-state.js';
import { createGridController } from '../../grid/grid-controller.js';
import { createStagingSource } from '../../grid/staging-source.js';
import { createStagingActionPanel } from '../../actions/staging-action-panel.js';
import { createViewer } from '../../viewer/viewer.js';
import { createReviewSidebar } from './review-sidebar.js';
import { createStagingFilterBar } from './staging-filter-bar.js';
import { createWarningsList } from './warnings-list.js';
import { createKnownItemsList } from './known-items-list.js';

const DEFAULT_QUERY = { needsDecision: true, sort: 'timestamp', dir: 'asc' };

function counts(c) {
  const item = (label, value, cls) => el('div', { class: `stat${cls ? ` ${cls}` : ''}` },
    el('span', { class: 'stat-value', text: formatCount(value) }), el('span', { class: 'stat-label', text: label }));
  return el('div', { class: 'stats-row' },
    item('Need a decision', c.needingDecision),
    item('Undecided', c.undecided, c.undecided > 0 ? 'attention' : null),
    item('To a collection', c.decidedCollection),
    item('Irrelevant', c.decidedIrrelevant),
    item('New', c.new),
    item('Known irrelevant', c.knownIrrelevant),
    item('Already in library', c.alreadyInLibrary),
    item('Failed', c.failed, c.failed > 0 ? 'danger' : null),
    item('Warnings', c.warnings, c.warnings > 0 ? 'attention' : null));
}

/**
 * @param {HTMLElement} host
 * @param {object} initialPending  PendingImportResponse
 * @param {{ onCompleteStarted: (jobId: number) => void, onGone: () => void }} handlers
 */
export function renderReviewStep(host, initialPending, { onCompleteStarted, onGone }) {
  let pending = initialPending;
  const source = createStagingSource();

  // Header with counts and the two resolving actions
  const summary = el('p', { class: 'muted' });
  const countsBox = el('div');
  const complete = el('button', { class: 'button primary', type: 'button' }, 'Complete import');
  const cancel = el('button', { class: 'button danger', type: 'button' }, 'Cancel import');
  const completeReason = el('p', { class: 'guard-reason' });
  const notice = el('div', { class: 'notice notice-warning', role: 'status', hidden: true });

  // Lazily loaded lists
  const warningsBody = el('div');
  const warningsTitle = el('summary');
  const warningsDetails = el('details', { class: 'card' }, warningsTitle, warningsBody);
  const knownBody = el('div');
  const knownTitle = el('summary');
  const knownDetails = el('details', { class: 'card' }, knownTitle, knownBody);

  const sidebarHost = el('aside', { class: 'side-panel review-sidebar', 'aria-label': 'Decisions' });
  const filterHost = el('div');
  const gridHost = el('div', { class: 'grid-host' });

  replace(host, el('section', { class: 'review' },
    notice,
    el('div', { class: 'card review-header' },
      el('h2', { text: 'Review the pending import' }), summary, countsBox,
      el('div', { class: 'button-row' }, complete, cancel), completeReason),
    warningsDetails,
    el('div', { class: 'work-layout review-layout' },
      el('div', { class: 'work-main' }, filterHost, gridHost),
      sidebarHost),
    knownDetails));

  const sidebar = createReviewSidebar(sidebarHost, { onDone: (ids) => afterChange(ids) });

  const warnings = createWarningsList(warningsBody);
  const known = createKnownItemsList(knownBody);
  warningsDetails.addEventListener('toggle', () => warningsDetails.open && warnings.load());
  knownDetails.addEventListener('toggle', () => knownDetails.open && known.load());

  const grid = createGridController(gridHost, {
    source,
    onOpen: (id) => viewer.open(id),
    emptyText: 'No staged items match the filter.',
  });

  const filterBar = createStagingFilterBar(filterHost, {
    onChange: (changes) => grid.setQuery({ ...grid.query, ...changes }),
  });

  let viewerPanel = null;
  const viewer = createViewer({
    source,
    getQuery: () => grid.query,
    createActions: (viewerApi) => {
      viewerPanel = createStagingActionPanel({ title: 'Decision', onDone: (ids) => viewerApi.afterAction(ids) });
      return {
        element: viewerPanel.element,
        show: (detail) => {
          viewerPanel.update({ ids: [detail.id], years: [detail.year] });
          viewerPanel.setGuard(guards.stagingEdit(jobState.guardState));
        },
      };
    },
    onItemsChanged: (ids) => afterChange(ids, { fromViewer: true }),
    timestampGuard: () => guards.stagingEdit(jobState.guardState),
  });

  // State updates
  const selectionYears = () => {
    const years = new Set();
    let unknown = false;
    for (const id of grid.selection.ids) {
      const item = grid.data.get(id);
      if (item) years.add(item.year);
      else unknown = true;
    }
    if (unknown && grid.query.year) years.add(grid.query.year);
    return [...years].sort();
  };

  const updateSidebar = () => sidebar.update({ ids: grid.selection.toArray(), years: selectionYears() });
  grid.selection.onChange(updateSidebar);

  // The year filter offers the years of the import; a filtered year that is gone is dropped from the query.
  async function loadSidebar() {
    await sidebar.load();
    const years = sidebar.years;
    filterBar.setYears(years);
    if (grid.query.year && !years.includes(grid.query.year)) grid.setQuery({ ...grid.query, year: null });
  }

  const renderPending = () => {
    summary.textContent = `${pending.rootPath} · scanned ${formatDateTime(pending.createdUtc)}${pending.isPrestructured ? ' · prestructured' : ''}`;
    replace(countsBox, counts(pending.counts));
    notice.textContent = pending.interruptedNotice || '';
    notice.hidden = !pending.interruptedNotice;
    warningsTitle.textContent = `Warnings (${formatCount(pending.counts.warnings)})`;
    knownTitle.textContent = `Already in library (${formatCount(pending.counts.alreadyInLibrary)})`;
    updateGuards();
  };

  function updateGuards() {
    const state = jobState.guardState;
    const completeBlocked = guards.completeImport(state) || (pending.canComplete ? null : pending.completeBlockedReason);
    setBlocked(complete, completeBlocked);
    completeReason.textContent = completeBlocked || '';
    const editBlocked = guards.stagingEdit(state);
    setBlocked(cancel, editBlocked);
    sidebar.setGuard(editBlocked);
    viewerPanel?.setGuard(editBlocked);
    viewer.refreshGuards();
  }

  async function refreshPending() {
    try {
      pending = await api.get('/api/imports/pending');
      renderPending();
    } catch (error) {
      if (error.status === 404) onGone();
      else toast.fromError(error);
    }
  }

  async function afterChange(ids, { fromViewer = false } = {}) {
    await grid.applyLookup(ids);
    await Promise.all([refreshPending(), loadSidebar()]);
    if (!fromViewer) updateSidebar();
    if (warningsDetails.open) warnings.load();
  }

  complete.addEventListener('click', async () => {
    complete.disabled = true;
    try {
      const result = await api.post('/api/imports/pending/complete');
      onCompleteStarted(result.jobId);
    } catch (error) {
      toast.fromError(error);
      refreshPending();
    }
  });

  cancel.addEventListener('click', async () => {
    const confirmed = await confirmDialog('Cancel import',
      'Discard the pending import? All decisions are lost; source files are not touched and nothing is copied.',
      { confirmLabel: 'Cancel import', danger: true });
    if (!confirmed) return;
    try {
      await api.del('/api/imports/pending');
      toast.success('The pending import was cancelled.');
      onGone();
    } catch (error) {
      toast.fromError(error);
    }
  });

  const unsubscribe = jobState.subscribe(() => updateGuards());
  const onHash = () => {
    const id = readItemHash();
    if (id) viewer.open(id);
  };
  window.addEventListener('hashchange', onHash);

  renderPending();
  loadSidebar();
  filterBar.set(DEFAULT_QUERY);
  grid.setQuery(DEFAULT_QUERY);
  onHash();

  return {
    dispose() {
      unsubscribe();
      window.removeEventListener('hashchange', onHash);
      viewer.destroy();
    },
  };
}
