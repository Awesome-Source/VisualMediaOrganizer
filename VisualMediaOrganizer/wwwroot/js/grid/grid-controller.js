// Wires the shared grid: data (keyset paging), virtual grid, selection (click, Ctrl+click, Shift+click ranges via the
// server, rubber band, select all visible/matching), the toolbar (sort, tile size, refresh) and the selection counter.
// Used by the Library and the Import review.
import { el, replace } from '../core/dom.js';
import { formatCount } from '../core/format.js';
import { toast } from '../core/toast.js';
import { GridData } from './grid-data.js';
import { VirtualGrid } from './virtual-grid.js';
import { Selection } from './selection.js';
import { attachRubberBand } from './rubber-band.js';

const TILE_SIZE_KEY = 'vmo.tileSize';
const MIN_TILE = 120;
const MAX_TILE = 320;

function storedTileSize() {
  const value = Number(localStorage.getItem(TILE_SIZE_KEY));
  return value >= MIN_TILE && value <= MAX_TILE ? value : 180;
}

/**
 * @param {HTMLElement} host
 * @param {{ source: import('./grid-source.js').GridSource, onOpen: (id: number) => void,
 *           onQueryChange?: (query: object) => void, emptyText?: string }} options
 *   onQueryChange: called when the toolbar changes sort/dir; without it the controller applies the change itself.
 */
export function createGridController(host, { source, onOpen, onQueryChange, emptyText }) {
  const data = new GridData(source);
  const selection = new Selection();

  // Toolbar
  const sortSelect = el('select', { class: 'input input-small', 'aria-label': 'Sort by' },
    el('option', { value: 'timestamp' }, 'File timestamp'),
    el('option', { value: 'name' }, 'File name'),
    el('option', { value: 'size' }, 'File size'));
  const dirButton = el('button', { class: 'button button-small', type: 'button', 'aria-label': 'Sort direction' });
  const sizeSlider = el('input', { type: 'range', min: MIN_TILE, max: MAX_TILE, step: 20, value: storedTileSize(), 'aria-label': 'Tile size' });
  const refreshButton = el('button', { class: 'button button-small', type: 'button' }, 'Refresh');
  const countText = el('span', { class: 'grid-count' });
  const selectedText = el('strong', { class: 'selection-count', 'aria-live': 'polite' });
  const selectVisible = el('button', { class: 'button button-small', type: 'button' }, 'Select all visible');
  const selectMatching = el('button', { class: 'button button-small', type: 'button' }, 'Select all matching');
  const clearButton = el('button', { class: 'button button-small', type: 'button' }, 'Clear selection');

  const toolbar = el('div', { class: 'grid-toolbar' },
    el('div', { class: 'toolbar-group' }, sortSelect, dirButton, el('label', { class: 'tile-size' }, 'Size', sizeSlider), refreshButton, countText),
    el('div', { class: 'toolbar-group selection-bar' }, selectedText, selectVisible, selectMatching, clearButton));
  const viewport = el('div', { class: 'grid-viewport' });
  replace(host, toolbar, viewport);

  const grid = new VirtualGrid(viewport, {
    renderTile: source.renderTile,
    isSelected: (id) => selection.has(id),
    onNeedMore: () => {
      if (data.started && data.hasMore && !data.loading) data.loadMore().catch(toast.fromError);
    },
    tileSize: storedTileSize(),
    monthHeaders: true,
    emptyText: emptyText || 'No items match the filter.',
  });

  attachRubberBand(grid, (indexes, additive) => {
    const ids = indexes.map((index) => data.items[index].id);
    if (additive) selection.add(ids);
    else selection.set(ids, ids[0] ?? null);
  });

  // Rendering
  const renderSort = () => {
    sortSelect.value = data.query.sort || 'timestamp';
    const desc = data.query.dir === 'desc';
    dirButton.textContent = desc ? '↓ Desc' : '↑ Asc';
    grid.setMonthHeaders((data.query.sort || 'timestamp') === 'timestamp');
  };

  data.onChange(() => {
    grid.setItems(data.items, { loading: !data.started });
    countText.textContent = data.started ? `${formatCount(data.totalCount)} items` : 'Loading…';
  });

  selection.onChange(() => {
    grid.refreshSelection();
    selectedText.textContent = `${formatCount(selection.size)} selected`;
    clearButton.disabled = selection.size === 0;
  });
  selection.emit();

  // Interaction
  const changeQuery = (changes) => {
    const query = { ...data.query, ...changes };
    if (onQueryChange) onQueryChange(query);
    else controller.setQuery(query);
  };
  sortSelect.addEventListener('change', () => changeQuery({ sort: sortSelect.value }));
  dirButton.addEventListener('click', () => changeQuery({ dir: data.query.dir === 'desc' ? 'asc' : 'desc' }));
  sizeSlider.addEventListener('input', () => {
    localStorage.setItem(TILE_SIZE_KEY, sizeSlider.value);
    grid.setTileSize(Number(sizeSlider.value));
  });
  refreshButton.addEventListener('click', () => controller.refresh());
  selectVisible.addEventListener('click', () => selection.set(data.items.map((item) => item.id), null));
  selectMatching.addEventListener('click', async () => {
    try {
      selection.set(await source.ids(data.query), null);
    } catch (error) {
      toast.fromError(error);
    }
  });
  clearButton.addEventListener('click', () => selection.clear());

  viewport.addEventListener('click', async (event) => {
    const id = grid.idFromEvent(event);
    const additive = event.ctrlKey || event.metaKey;
    if (id === null) {
      if (!additive && !event.shiftKey) selection.clear();
      return;
    }
    if (event.shiftKey && selection.anchor !== null) {
      try {
        const range = await source.range(data.query, selection.anchor, id);
        if (additive) selection.add(range);
        else selection.set(range);
      } catch (error) {
        toast.fromError(error);
      }
      return;
    }
    if (additive) selection.toggle(id);
    else selection.selectOnly(id);
  });
  viewport.addEventListener('dblclick', (event) => {
    const id = grid.idFromEvent(event);
    if (id !== null) onOpen(id);
  });

  const controller = {
    data,
    selection,
    get query() {
      return data.query;
    },
    /** Applies a new filter/sort: clears the selection and loads the first page. */
    async setQuery(query) {
      selection.clear();
      grid.scrollToTop();
      const loading = data.reset(query);
      renderSort();
      try {
        await loading;
      } catch (error) {
        toast.fromError(error);
      }
    },
    /** Reloads the current query from the start, keeping the selection. */
    async refresh() {
      try {
        await data.reset(data.query);
      } catch (error) {
        toast.fromError(error);
      }
    },
    /**
     * After an action: drops tiles that left the filter and refreshes the others. If any tile left the filter, the
     * selection is cleared; otherwise it is kept.
     */
    async applyLookup(ids) {
      try {
        const removed = await data.applyLookup(ids);
        if (removed.length > 0) selection.clear();
      } catch (error) {
        toast.fromError(error);
      }
    },
    /** Removes items that left this context entirely (e.g. marked irrelevant). */
    remove(ids) {
      data.remove(ids);
      selection.remove(ids);
    },
  };
  return controller;
}
