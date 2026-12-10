// The viewer overlay (deep-linkable via #item=<id>): media stage, prev/next within the current filter (neighbors by
// sort key), preloading of the next image, metadata, timestamp editing and an action panel with the optional
// "advance after action". Used by the Library and the Import review.
import { el, replace, setBlocked } from '../core/dom.js';
import { toast } from '../core/toast.js';
import { writeItemHash } from '../core/url-state.js';
import { createMediaStage } from './media-stage.js';
import { createMetadataPanel } from './metadata-panel.js';
import { createTimestampEditor } from './timestamp-editor.js';

const ADVANCE_KEY = 'vmo.advanceAfterAction';

/**
 * @param {{ source: import('../grid/grid-source.js').GridSource,
 *           getQuery: () => object,
 *           createActions: (viewerApi: { afterAction: (ids: number[], options?: { removed?: boolean }) => void })
 *                          => { element: HTMLElement, show: (detail: object) => void },
 *           onItemsChanged: (ids: number[], options: { removed: boolean }) => void,
 *           timestampGuard: () => string|null }} options
 */
export function createViewer({ source, getQuery, createActions, onItemsChanged, timestampGuard }) {
  const title = el('h2', { class: 'viewer-title', id: 'viewer-title' });
  const previous = el('button', { class: 'button', type: 'button', 'aria-label': 'Previous item' }, '‹ Previous');
  const next = el('button', { class: 'button', type: 'button', 'aria-label': 'Next item' }, 'Next ›');
  const advance = el('input', { type: 'checkbox', checked: localStorage.getItem(ADVANCE_KEY) === 'true' });
  const close = el('button', { class: 'icon-button viewer-close', type: 'button', 'aria-label': 'Close viewer' }, '×');

  const metadata = createMetadataPanel(source.kind);
  const stage = createMediaStage(source, { onDimensions: (w, h) => metadata.setDimensions(w, h) });
  const timestamp = createTimestampEditor({
    kind: source.kind,
    onSaved: (id) => {
      onItemsChanged([id], { removed: false });
      load(id);
    },
  });

  let currentId = null;
  let neighbors = { previousId: null, nextId: null };
  let loadToken = 0;
  let returnFocus = null;

  const viewerApi = {
    async afterAction(ids, { removed = false } = {}) {
      onItemsChanged(ids, { removed });
      if (removed) {
        const target = neighbors.nextId ?? neighbors.previousId;
        if (target) load(target);
        else hide();
        return;
      }
      if (advance.checked) {
        const fresh = await fetchNeighbors(currentId);
        if (fresh.nextId) {
          load(fresh.nextId);
          return;
        }
        toast.info('This was the last item of the current filter.');
      }
      load(currentId);
    },
  };
  const actions = createActions(viewerApi);

  const side = el('aside', { class: 'viewer-side' }, metadata.element, timestamp.element, actions.element);
  const overlay = el('div', { class: 'viewer', role: 'dialog', 'aria-modal': 'true', 'aria-labelledby': 'viewer-title', hidden: true },
    el('header', { class: 'viewer-bar' },
      title,
      el('div', { class: 'button-row' }, previous, next,
        el('label', { class: 'checkbox' }, advance, el('span', { text: 'Advance after action' })),
        close)),
    el('div', { class: 'viewer-body' }, stage.element, side));
  document.body.append(overlay);

  advance.addEventListener('change', () => localStorage.setItem(ADVANCE_KEY, String(advance.checked)));
  previous.addEventListener('click', () => neighbors.previousId && load(neighbors.previousId));
  next.addEventListener('click', () => neighbors.nextId && load(neighbors.nextId));
  close.addEventListener('click', () => hide());
  overlay.addEventListener('keydown', (event) => {
    if (event.key === 'Escape' && !event.target.closest('input, select, textarea')) hide();
  });

  async function fetchNeighbors(id) {
    try {
      return await source.neighbors(getQuery(), id);
    } catch {
      return { previousId: null, nextId: null };
    }
  }

  function preload(id) {
    source.detail(id).then((detail) => {
      if (stage.isPreloadableImage(detail)) new Image().src = source.contentUrl(id);
    }).catch(() => {});
  }

  async function load(id) {
    const token = ++loadToken;
    currentId = id;
    writeItemHash(id);
    setBlocked(previous, 'Loading…');
    setBlocked(next, 'Loading…');
    let detail;
    try {
      detail = await source.detail(id);
    } catch (error) {
      if (token !== loadToken) return;
      toast.fromError(error);
      hide();
      return;
    }
    if (token !== loadToken) return;

    replace(title, detail.fileName);
    stage.show(detail);
    metadata.show(detail);
    timestamp.show(detail);
    timestamp.setGuard(timestampGuard());
    actions.show(detail);

    neighbors = await fetchNeighbors(id);
    if (token !== loadToken) return;
    setBlocked(previous, neighbors.previousId ? null : 'No previous item in the current filter.');
    setBlocked(next, neighbors.nextId ? null : 'No next item in the current filter.');
    if (neighbors.nextId) preload(neighbors.nextId);
  }

  function show(id) {
    if (overlay.hidden) {
      returnFocus = document.activeElement;
      overlay.hidden = false;
      document.body.classList.add('viewer-open');
      close.focus();
    }
    load(id);
  }

  function hide() {
    if (overlay.hidden) return;
    loadToken++;
    overlay.hidden = true;
    document.body.classList.remove('viewer-open');
    stage.clear();
    currentId = null;
    writeItemHash(null);
    returnFocus?.focus?.();
  }

  return {
    open: show,
    close: hide,
    get isOpen() {
      return !overlay.hidden;
    },
    get currentId() {
      return currentId;
    },
    /** Removes the overlay (when the page part that owns the viewer goes away). */
    destroy() {
      hide();
      overlay.remove();
    },
    /** Re-applies guard reasons (after job state changes). */
    refreshGuards() {
      if (!overlay.hidden) timestamp.setGuard(timestampGuard());
    },
  };
}
