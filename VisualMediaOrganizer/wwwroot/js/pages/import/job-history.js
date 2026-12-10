// The job history below the import wizard (GET /api/imports/jobs, offset paged): scans, imports and store
// verifications with their counters, error log and verify report. Running jobs show live progress.
import { api, qs } from '../../core/api.js';
import { el, replace } from '../../core/dom.js';
import { enumLabel, formatCount, formatDateTime } from '../../core/format.js';
import { toast } from '../../core/toast.js';
import { createPager } from '../../controls/pager.js';
import { jobState } from '../../shell/job-state.js';
import { renderVerifyReport } from '../../jobs/verify-report.js';

const PAGE_SIZE = 20;

function counterText(job) {
  const c = job.counters;
  if (job.kind === 'verify') {
    return `${formatCount(c.checked)} checked · ${formatCount(c.missing)} missing · ${formatCount(c.corrupt)} corrupt · ${formatCount(c.orphan)} orphan`;
  }
  if (job.kind === 'scan') {
    return `${formatCount(c.scanned)} scanned · ${formatCount(c.new)} new · ${formatCount(c.knownIrrelevant)} known irrelevant · ` +
      `${formatCount(c.alreadyInLibrary)} in library · ${formatCount(c.duplicates)} duplicates · ${formatCount(c.warnings)} warnings`;
  }
  return `${formatCount(c.imported)} imported · ${formatCount(c.markedIrrelevant)} irrelevant · ${formatCount(c.errors)} errors`;
}

function progressText(progress) {
  if (!progress) return 'Running';
  return `${progress.phase}${progress.total > 0 ? ` ${formatCount(progress.processed)}/${formatCount(progress.total)}` : ''}`;
}

function details(job) {
  const errors = job.errors.length === 0 ? null : el('div', {},
    el('h4', { text: `Errors and warnings (${formatCount(job.errors.length)})` }),
    el('ul', { class: 'plain-list error-list' }, job.errors.map((e) => el('li', {},
      e.path ? el('span', { class: 'break', text: `${e.path}: ` }) : null, e.message))));
  const report = renderVerifyReport(job.report);
  if (!errors && !report) return null;
  return el('details', {}, el('summary', {}, 'Details'), errors, report);
}

export function createJobHistory(host) {
  const body = el('tbody');
  const pager = createPager((page) => load(page));
  let currentPage = 1;
  let reloading = false;

  replace(host,
    el('h2', { text: 'Import history' }),
    el('div', { class: 'table-wrap' }, el('table', { class: 'table' },
      el('thead', {}, el('tr', {},
        ['#', 'Kind', 'Status', 'Started', 'Finished', 'Source', 'Result'].map((h) => el('th', { text: h })))),
      body)),
    pager.element);

  async function load(page = currentPage) {
    currentPage = page;
    try {
      const result = await api.get(`/api/imports/jobs${qs({ page, pageSize: PAGE_SIZE })}`);
      replace(body, result.items.length === 0
        ? el('tr', {}, el('td', { colspan: 7, class: 'muted', text: 'No jobs yet.' }))
        : result.items.map((job) => el('tr', { 'data-job-id': job.id },
          el('td', { text: String(job.id) }),
          el('td', { text: enumLabel(job.kind) }),
          el('td', {}, el('span', { class: `status status-${job.status}`, 'data-role': 'status',
            text: job.status === 'running' ? progressText(job.progress) : enumLabel(job.status) })),
          el('td', { text: formatDateTime(job.startedUtc) }),
          el('td', { text: formatDateTime(job.finishedUtc) }),
          el('td', { class: 'path-cell', text: job.rootPath || '–' }),
          el('td', {}, counterText(job), details(job),
            job.kind === 'import' && job.counters.imported > 0
              ? el('a', { class: 'link-small', href: `library.html?importJobId=${job.id}` }, ' Open in library')
              : null))));
      pager.update(result.page, result.pageSize, result.totalCount);
    } catch (error) {
      toast.fromError(error);
    }
  }

  jobState.subscribe((change) => {
    if (change.type === 'finished' || change.type === 'snapshot') {
      load();
      return;
    }
    if (change.type === 'progress') {
      const cell = body.querySelector(`tr[data-job-id="${change.job.jobId}"] [data-role="status"]`);
      if (cell) cell.textContent = progressText(change.job);
      else if (currentPage === 1 && !reloading) {
        reloading = true;
        load(1).finally(() => {
          reloading = false;
        });
      }
    }
  });

  return { load };
}
