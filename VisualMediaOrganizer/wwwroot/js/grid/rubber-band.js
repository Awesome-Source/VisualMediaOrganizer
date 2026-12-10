// Rubber-band selection: dragging with the mouse draws a rectangle; the tiles it touches are selected
// (added with Ctrl/Cmd). A short press without movement stays a normal click.
import { el } from '../core/dom.js';
import { itemIndexesInRect } from './grid-layout.js';

const DRAG_THRESHOLD = 6;
const AUTO_SCROLL_EDGE = 40;
const AUTO_SCROLL_STEP = 20;

/**
 * @param {import('./virtual-grid.js').VirtualGrid} grid
 * @param {(indexes: number[], additive: boolean) => void} onSelect
 */
export function attachRubberBand(grid, onSelect) {
  const box = el('div', { class: 'rubber-band', hidden: true });
  grid.spacer.append(box);
  let start = null;
  let dragging = false;
  let additive = false;
  let lastClient = null;
  let scrollTimer = 0;

  const rectFrom = (point) => ({
    left: Math.min(start.x, point.x),
    top: Math.min(start.y, point.y),
    right: Math.max(start.x, point.x),
    bottom: Math.max(start.y, point.y),
  });

  const update = () => {
    const point = grid.toContent(lastClient.x, lastClient.y);
    const rect = rectFrom(point);
    Object.assign(box.style, {
      transform: `translate(${rect.left}px, ${rect.top}px)`,
      width: `${rect.right - rect.left}px`,
      height: `${rect.bottom - rect.top}px`,
    });
    return rect;
  };

  const autoScroll = () => {
    const bounds = grid.viewport.getBoundingClientRect();
    if (lastClient.y < bounds.top + AUTO_SCROLL_EDGE) grid.viewport.scrollTop -= AUTO_SCROLL_STEP;
    else if (lastClient.y > bounds.bottom - AUTO_SCROLL_EDGE) grid.viewport.scrollTop += AUTO_SCROLL_STEP;
    else return;
    update();
  };

  const onMove = (event) => {
    lastClient = { x: event.clientX, y: event.clientY };
    if (!dragging) {
      const point = grid.toContent(event.clientX, event.clientY);
      if (Math.abs(point.x - start.x) < DRAG_THRESHOLD && Math.abs(point.y - start.y) < DRAG_THRESHOLD) return;
      dragging = true;
      box.hidden = false;
      scrollTimer = setInterval(autoScroll, 50);
    }
    event.preventDefault();
    update();
  };

  const onUp = () => {
    document.removeEventListener('mousemove', onMove);
    document.removeEventListener('mouseup', onUp);
    clearInterval(scrollTimer);
    if (dragging) {
      const rect = update();
      box.hidden = true;
      onSelect(itemIndexesInRect(grid.layout, rect), additive);
      // Swallow the click that follows the drag (if any).
      const swallow = (event) => event.stopPropagation();
      grid.viewport.addEventListener('click', swallow, { capture: true, once: true });
      setTimeout(() => grid.viewport.removeEventListener('click', swallow, { capture: true }), 0);
    }
    start = null;
    dragging = false;
  };

  grid.viewport.addEventListener('mousedown', (event) => {
    if (event.button !== 0 || event.shiftKey) return;
    if (event.clientX - grid.viewport.getBoundingClientRect().left > grid.viewport.clientWidth) return; // scrollbar
    start = grid.toContent(event.clientX, event.clientY);
    lastClient = { x: event.clientX, y: event.clientY };
    additive = event.ctrlKey || event.metaKey;
    document.addEventListener('mousemove', onMove);
    document.addEventListener('mouseup', onUp);
  });
}
