// Import step 5: the summary of a finished import completion: imported, marked irrelevant and failed items, the link
// to the imported items in the library, and the way back to the review when failed items remain.
import { api } from '../../core/api.js';
import { el, replace } from '../../core/dom.js';
import { enumLabel, formatCount } from '../../core/format.js';

/**
 * @param {HTMLElement} host
 * @param {object} job  the final JobResponse of the import job
 * @param {{ onBackToReview: () => void, onNewImport: () => void }} handlers
 */
export async function renderSummaryStep(host, job, { onBackToReview, onNewImport }) {
  const c = job.counters;
  let remaining = 0;
  try {
    remaining = (await api.get('/api/imports/pending')).counts.needingDecision;
  } catch {
    remaining = 0;
  }

  const stat = (label, value, cls) => el('div', { class: `stat${cls ? ` ${cls}` : ''}` },
    el('span', { class: 'stat-value', text: formatCount(value) }), el('span', { class: 'stat-label', text: label }));

  replace(host, el('section', { class: 'card summary' },
    el('h2', { text: `Import ${enumLabel(job.status).toLowerCase()}` }),
    el('div', { class: 'stats-row' },
      stat('Imported', c.imported),
      stat('Marked irrelevant', c.markedIrrelevant),
      stat('Failed', c.errors, c.errors > 0 ? 'danger' : null)),
    job.errors.length > 0 ? el('div', {},
      el('h3', { text: 'Failed items' }),
      el('ul', { class: 'plain-list error-list' }, job.errors.map((e) => el('li', {},
        e.path ? el('span', { class: 'break', text: `${e.path}: ` }) : null, e.message)))) : null,
    el('div', { class: 'button-row' },
      c.imported > 0
        ? el('a', { class: 'button primary', href: `library.html?importJobId=${job.id}` }, `Open the ${formatCount(c.imported)} imported items in the library`)
        : null,
      remaining > 0
        ? el('button', { class: 'button', type: 'button', onClick: onBackToReview }, `Back to the review (${formatCount(remaining)} items remain)`)
        : el('button', { class: 'button', type: 'button', onClick: onNewImport }, 'New import'))));
}
