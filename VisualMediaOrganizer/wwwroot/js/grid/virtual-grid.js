// Virtualized tile grid: only the rows near the viewport exist in the DOM, so tens of thousands of loaded items stay
// fast. Month headers are part of the virtual layout. Tile elements are reused by item id.
import { el } from '../core/dom.js';
import { computeLayout, rowIndexAt, tileLeft } from './grid-layout.js';

const OVERSCAN_PX = 600;
const LOAD_MORE_ROWS = 4;

export class VirtualGrid {
  /**
   * @param {HTMLElement} viewport  scroll container (overflow: auto)
   * @param {{ renderTile: (item) => HTMLElement, isSelected: (id) => boolean, onNeedMore: () => void,
   *           tileSize: number, monthHeaders: boolean, emptyText: string }} options
   */
  constructor(viewport, options) {
    this.viewport = viewport;
    this.options = options;
    this.items = [];
    this.tileSize = options.tileSize;
    this.monthHeaders = options.monthHeaders;
    this.layout = computeLayout([], { width: 0, tileSize: this.tileSize, monthHeaders: false });
    this.tiles = new Map(); // id -> { element, item }
    this.headers = new Map(); // key -> element
    this.spacer = el('div', { class: 'grid-spacer' });
    this.empty = el('p', { class: 'grid-empty', hidden: true, text: options.emptyText || 'No items.' });
    viewport.append(this.spacer, this.empty);

    this.frame = 0;
    viewport.addEventListener('scroll', () => this.schedule());
    new ResizeObserver(() => this.relayout()).observe(viewport);
  }

  setItems(items, { loading = false } = {}) {
    this.items = items;
    this.empty.hidden = loading || items.length > 0;
    this.relayout();
  }

  setTileSize(size) {
    this.tileSize = size;
    this.relayout();
  }

  setMonthHeaders(enabled) {
    this.monthHeaders = enabled;
    this.relayout();
  }

  relayout() {
    this.layout = computeLayout(this.items, {
      width: this.viewport.clientWidth,
      tileSize: this.tileSize,
      monthHeaders: this.monthHeaders,
    });
    this.spacer.style.height = `${this.layout.totalHeight}px`;
    this.render();
  }

  schedule() {
    if (this.frame) return;
    this.frame = requestAnimationFrame(() => {
      this.frame = 0;
      this.render();
    });
  }

  render() {
    const top = this.viewport.scrollTop - OVERSCAN_PX;
    const bottom = this.viewport.scrollTop + this.viewport.clientHeight + OVERSCAN_PX;
    const rows = this.layout.rows;
    const visibleTiles = new Set();
    const visibleHeaders = new Set();
    let lastRow = -1;

    for (let r = rowIndexAt(this.layout, top); r < rows.length && rows[r].top <= bottom; r++) {
      const row = rows[r];
      lastRow = r;
      if (row.type === 'header') {
        visibleHeaders.add(row.key);
        this.placeHeader(row);
        continue;
      }
      for (let index = row.start; index < row.end; index++) {
        const item = this.items[index];
        visibleTiles.add(item.id);
        this.placeTile(item, row.top, tileLeft(this.layout, index - row.start));
      }
    }

    for (const [id, entry] of this.tiles) {
      if (!visibleTiles.has(id)) {
        entry.element.remove();
        this.tiles.delete(id);
      }
    }
    for (const [key, element] of this.headers) {
      if (!visibleHeaders.has(key)) {
        element.remove();
        this.headers.delete(key);
      }
    }

    const nearEnd = rows.length === 0 || lastRow >= rows.length - LOAD_MORE_ROWS;
    if (nearEnd) this.options.onNeedMore();
  }

  placeTile(item, top, left) {
    let entry = this.tiles.get(item.id);
    if (!entry || entry.item !== item) {
      const element = this.options.renderTile(item);
      element.dataset.id = String(item.id);
      if (entry) entry.element.replaceWith(element);
      else this.spacer.append(element);
      entry = { element, item };
      this.tiles.set(item.id, entry);
    }
    const style = entry.element.style;
    style.transform = `translate(${left}px, ${top}px)`;
    style.width = `${this.tileSize}px`;
    style.height = `${this.tileSize}px`;
    entry.element.classList.toggle('selected', this.options.isSelected(item.id));
  }

  placeHeader(row) {
    let element = this.headers.get(row.key);
    if (!element) {
      element = el('div', { class: 'grid-month', role: 'heading', 'aria-level': '3', text: row.label });
      this.spacer.append(element);
      this.headers.set(row.key, element);
    }
    element.style.transform = `translateY(${row.top}px)`;
  }

  /** Updates the selected state of the rendered tiles. */
  refreshSelection() {
    for (const [id, entry] of this.tiles) entry.element.classList.toggle('selected', this.options.isSelected(id));
  }

  /** The id of the tile under a DOM event, or null. */
  idFromEvent(event) {
    const tile = event.target.closest?.('[data-id]');
    return tile && this.spacer.contains(tile) ? Number(tile.dataset.id) : null;
  }

  /** Converts client coordinates to content coordinates of the spacer. */
  toContent(clientX, clientY) {
    const rect = this.spacer.getBoundingClientRect();
    return { x: clientX - rect.left, y: clientY - rect.top };
  }

  scrollToTop() {
    this.viewport.scrollTop = 0;
  }
}
