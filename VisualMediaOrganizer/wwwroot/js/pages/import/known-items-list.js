// The "already in library" items of the pending import: they need no decision and are not imported again.
// Listed separately (kind=alreadyInLibrary) with "load more".
import { api, qs } from '../../core/api.js';
import { el, replace } from '../../core/dom.js';
import { formatDateTime, formatSize } from '../../core/format.js';
import { toast } from '../../core/toast.js';

const PAGE_SIZE = 100;

export function createKnownItemsList(host) {
  const body = el('tbody');
  const more = el('button', { class: 'button button-small', type: 'button', hidden: true }, 'Load more');
  let cursor = null;

  replace(host,
    el('div', { class: 'table-wrap' }, el('table', { class: 'table' },
      el('thead', {}, el('tr', {}, el('th', { text: 'File name' }), el('th', { text: 'File timestamp' }), el('th', { text: 'Size' }))),
      body)),
    more);

  async function loadPage() {
    try {
      const page = await api.get(`/api/imports/pending/items${qs({ kind: 'alreadyInLibrary', sort: 'name', cursor, pageSize: PAGE_SIZE })}`);
      body.append(...page.items.map((item) => el('tr', {},
        el('td', { text: item.fileName }),
        el('td', { text: formatDateTime(item.fileTimestampUtc) }),
        el('td', { text: formatSize(item.fileSize) }))));
      cursor = page.nextCursor;
      more.hidden = !cursor;
    } catch (error) {
      toast.fromError(error);
    }
  }

  more.addEventListener('click', loadPage);

  return {
    async load() {
      replace(body);
      cursor = null;
      await loadPage();
    },
  };
}
