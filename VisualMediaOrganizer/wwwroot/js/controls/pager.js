// Previous / next pager for offset-paged tables (pages are 1-based).
import { el } from '../core/dom.js';
import { formatCount } from '../core/format.js';

export function createPager(onPage) {
  let page = 1;
  const previous = el('button', { class: 'button button-small', type: 'button', onClick: () => onPage(page - 1) }, '‹ Previous');
  const next = el('button', { class: 'button button-small', type: 'button', onClick: () => onPage(page + 1) }, 'Next ›');
  const info = el('span', { class: 'pager-info' });
  const element = el('div', { class: 'pager' }, previous, info, next);

  function update(currentPage, pageSize, totalCount) {
    page = currentPage;
    const pages = Math.max(1, Math.ceil(totalCount / pageSize));
    info.textContent = `Page ${page} of ${pages} · ${formatCount(totalCount)} total`;
    previous.disabled = page <= 1;
    next.disabled = page >= pages;
    element.hidden = totalCount <= pageSize && page === 1;
  }

  return { element, update };
}
