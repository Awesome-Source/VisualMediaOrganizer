// The warnings of the pending import (GET /api/imports/pending/warnings, offset paged): files that were not staged
// (too long, unreadable, inaccessible folders) and staged items that need attention.
import { api, qs } from '../../core/api.js';
import { el, replace } from '../../core/dom.js';
import { enumLabel } from '../../core/format.js';
import { toast } from '../../core/toast.js';
import { createPager } from '../../controls/pager.js';

const PAGE_SIZE = 100;

export function createWarningsList(host) {
  const body = el('tbody');
  const pager = createPager((page) => load(page));
  replace(host,
    el('div', { class: 'table-wrap' }, el('table', { class: 'table' },
      el('thead', {}, el('tr', {}, el('th', { text: 'Kind' }), el('th', { text: 'Path' }), el('th', { text: 'Message' }), el('th', { text: 'Staged' }))),
      body)),
    pager.element);

  async function load(page = 1) {
    try {
      const result = await api.get(`/api/imports/pending/warnings${qs({ page, pageSize: PAGE_SIZE })}`);
      replace(body, result.items.length === 0
        ? el('tr', {}, el('td', { colspan: 4, class: 'muted', text: 'No warnings.' }))
        : result.items.map((w) => el('tr', {},
          el('td', { text: enumLabel(w.kind) }),
          el('td', { class: 'path-cell', text: w.fullPath }),
          el('td', { text: w.message }),
          el('td', { text: w.stagedItemId ? 'yes' : 'no' }))));
      pager.update(result.page, result.pageSize, result.totalCount);
    } catch (error) {
      toast.fromError(error);
    }
  }

  return { load };
}
