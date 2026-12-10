// Library page: sidebar (years, collections), filter bar (in the URL), the virtualized grid with selection, the action
// panel for the selection, and the viewer (#item=<id>).
import { guards } from '../../core/guards.js';
import { onQueryChange, readItemHash, readQuery, writeQuery } from '../../core/url-state.js';
import { initPage } from '../../shell/page-shell.js';
import { jobState } from '../../shell/job-state.js';
import { createGridController } from '../../grid/grid-controller.js';
import { createLibrarySource } from '../../grid/library-source.js';
import { createLibraryActionPanel } from '../../actions/library-action-panel.js';
import { createViewer } from '../../viewer/viewer.js';
import { createSidebar } from './sidebar.js';
import { createFilterBar } from './filter-bar.js';
import { normalizeQuery, withChanges } from './library-filters.js';

initPage('library');

const layout = document.getElementById('library-layout');
const source = createLibrarySource();
let query = normalizeQuery(readQuery());

const sidebar = createSidebar(document.getElementById('library-sidebar'), { onSelect: (changes) => navigate(changes) });
const filterBar = createFilterBar(document.getElementById('library-filters'), { onChange: (changes) => navigate(changes) });
const grid = createGridController(document.getElementById('library-grid'), {
  source,
  onOpen: (id) => viewer.open(id),
  onQueryChange: (next) => navigate(next),
  emptyText: 'No library items match the filter.',
});

const panel = createLibraryActionPanel({ onDone: (ids, { removed }) => afterChange(ids, removed) });
document.getElementById('library-actions').append(panel.element);
grid.selection.onChange(() => panel.setIds(grid.selection.toArray()));

let viewerPanel = null;
const viewer = createViewer({
  source,
  getQuery: () => grid.query,
  createActions: (viewerApi) => {
    viewerPanel = createLibraryActionPanel({ title: 'Actions', onDone: (ids, { removed }) => viewerApi.afterAction(ids, { removed }) });
    viewerPanel.setGuardState(jobState.guardState);
    return { element: viewerPanel.element, show: (detail) => viewerPanel.setIds([detail.id], { immediate: true }) };
  },
  onItemsChanged: (ids, { removed }) => {
    afterChange(ids, removed);
    // The selection's panel may show one of these items.
    if (!removed && ids.some((id) => grid.selection.has(id))) panel.refresh();
  },
  timestampGuard: () => guards.libraryAction(jobState.guardState, true),
});

function apply(next) {
  query = next;
  filterBar.set(query);
  sidebar.load(query);
  grid.setQuery(query);
}

function navigate(changes) {
  const next = withChanges(query, changes);
  writeQuery(next);
  apply(next);
}

/**
 * After an action: tiles that left the filter disappear (and the selection is cleared), the others are refreshed;
 * counts follow.
 */
async function afterChange(ids, removed) {
  if (removed) {
    grid.remove(ids);
  } else {
    await grid.applyLookup(ids);
  }
  sidebar.refresh();
}

jobState.subscribe(() => {
  const state = jobState.guardState;
  panel.setGuardState(state);
  viewerPanel?.setGuardState(state);
  viewer.refreshGuards();
});

onQueryChange((params) => apply(normalizeQuery(params)));
window.addEventListener('hashchange', () => {
  const id = readItemHash();
  if (id) viewer.open(id);
});

// Drawers below desktop width.
for (const button of document.querySelectorAll('[data-drawer]')) {
  button.addEventListener('click', () => {
    const name = button.dataset.drawer;
    const open = layout.classList.toggle(`show-${name}`);
    button.setAttribute('aria-expanded', String(open));
  });
}

apply(query);
const deepLink = readItemHash();
if (deepLink) viewer.open(deepLink);
