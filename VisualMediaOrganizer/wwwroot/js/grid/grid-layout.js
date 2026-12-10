// Pure layout of the virtual grid: rows of tiles, optionally separated by month header rows (local month of the
// file timestamp), each with its vertical offset. Only the rows near the viewport are rendered.
import { formatMonth, monthKey } from '../core/format.js';

export const GAP = 8;
export const HEADER_HEIGHT = 40;
export const PADDING = 8;

/**
 * @param {object[]} items  grid items (with fileTimestampUtc)
 * @param {{width: number, tileSize: number, monthHeaders: boolean}} options
 */
export function computeLayout(items, { width, tileSize, monthHeaders }) {
  const usable = Math.max(tileSize, width - 2 * PADDING);
  const columns = Math.max(1, Math.floor((usable + GAP) / (tileSize + GAP)));
  const rowHeight = tileSize + GAP;
  const rows = [];
  let top = PADDING;

  const addTiles = (start, end) => {
    for (let index = start; index < end; index += columns) {
      rows.push({ type: 'tiles', start: index, end: Math.min(end, index + columns), top, height: rowHeight });
      top += rowHeight;
    }
  };

  if (!monthHeaders) {
    addTiles(0, items.length);
  } else {
    let groupStart = 0;
    while (groupStart < items.length) {
      const key = monthKey(items[groupStart].fileTimestampUtc);
      let groupEnd = groupStart + 1;
      while (groupEnd < items.length && monthKey(items[groupEnd].fileTimestampUtc) === key) groupEnd++;
      rows.push({ type: 'header', label: formatMonth(items[groupStart].fileTimestampUtc), key, top, height: HEADER_HEIGHT });
      top += HEADER_HEIGHT;
      addTiles(groupStart, groupEnd);
      groupStart = groupEnd;
    }
  }

  return { rows, columns, tileSize, totalHeight: top + PADDING };
}

/** Index of the first row whose bottom edge is below y (binary search). */
export function rowIndexAt(layout, y) {
  const rows = layout.rows;
  let low = 0;
  let high = rows.length - 1;
  let result = rows.length;
  while (low <= high) {
    const middle = (low + high) >> 1;
    if (rows[middle].top + rows[middle].height > y) {
      result = middle;
      high = middle - 1;
    } else {
      low = middle + 1;
    }
  }
  return result;
}

/** The position of tile number i inside its row. */
export function tileLeft(layout, column) {
  return PADDING + column * (layout.tileSize + GAP);
}

/** Item indexes whose tiles intersect a rectangle in content coordinates (for rubber-band selection). */
export function itemIndexesInRect(layout, rect) {
  const result = [];
  const first = rowIndexAt(layout, rect.top);
  for (let r = first; r < layout.rows.length; r++) {
    const row = layout.rows[r];
    if (row.top > rect.bottom) break;
    if (row.type !== 'tiles') continue;
    for (let index = row.start; index < row.end; index++) {
      const left = tileLeft(layout, index - row.start);
      const right = left + layout.tileSize;
      const bottom = row.top + layout.tileSize;
      if (right >= rect.left && left <= rect.right && bottom >= rect.top && row.top <= rect.bottom) result.push(index);
    }
  }
  return result;
}
