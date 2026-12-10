// Dashboard: global progress, the pending-import banner, one card per year with a stacked progress bar and quick
// links into the filtered library, and the last import.
import { api } from '../core/api.js';
import { el, replace } from '../core/dom.js';
import { enumLabel, formatCount, formatDateTime, formatPercent } from '../core/format.js';
import { toast } from '../core/toast.js';
import { initPage } from '../shell/page-shell.js';
import { jobState } from '../shell/job-state.js';

initPage('dashboard');

const banner = document.getElementById('pending-banner');
const globalStats = document.getElementById('global-stats');
const yearCards = document.getElementById('year-cards');
const lastImport = document.getElementById('last-import');

const stat = (label, value) => el('div', { class: 'stat' },
  el('span', { class: 'stat-value', text: value }), el('span', { class: 'stat-label', text: label }));

function renderGlobal(stats) {
  replace(globalStats,
    stat('Library items', formatCount(stats.libraryItems)),
    stat('Fully processed', `${stats.fullyProcessedPercent} %`),
    stat('Remembered irrelevant', formatCount(stats.irrelevantItems)),
    stat('Collections', formatCount(stats.collections)));

  banner.hidden = !stats.pendingImportStatus;
  if (stats.pendingImportStatus) {
    const text = stats.pendingImportStatus === 'scanning'
      ? 'A scan is running.'
      : `Continue reviewing the pending import (${formatCount(stats.pendingImportItems)} items)`;
    replace(banner, el('a', { class: 'banner-link', href: 'import.html' }, text, ' →'));
  }

  const job = stats.lastImport;
  replace(lastImport,
    el('h2', { text: 'Last import' }),
    job
      ? el('p', {},
        `${formatDateTime(job.finishedUtc || job.startedUtc)} · ${enumLabel(job.status)} · ${formatCount(job.counters.imported)} imported, ` +
        `${formatCount(job.counters.markedIrrelevant)} marked irrelevant, ${formatCount(job.counters.errors)} failed`,
        job.counters.imported > 0 ? [' · ', el('a', { href: `library.html?importJobId=${job.id}` }, 'Open in library')] : null)
      : el('p', { class: 'muted', text: 'No import yet.' }),
    el('a', { class: 'button primary', href: 'import.html' }, 'New import'));
}

function yearCard(year) {
  const notProcessed = year.total - year.fullyProcessed;
  const link = (label, params, count) => el('li', {},
    el('a', { href: `library.html?${new URLSearchParams({ year: year.year, ...params })}` }, label),
    el('span', { class: 'count', text: formatCount(count) }));
  return el('article', { class: 'card year-card' },
    el('h3', {}, el('a', { href: `library.html?year=${year.year}` }, String(year.year))),
    el('div', { class: 'stacked-bar', role: 'img', 'aria-label': `${formatCount(year.fullyProcessed)} of ${formatCount(year.total)} fully processed` },
      el('span', { class: 'bar-done', style: `width: ${year.total ? (100 * year.fullyProcessed) / year.total : 0}%` }),
      el('span', { class: 'bar-open', style: `width: ${year.total ? (100 * notProcessed) / year.total : 0}%` })),
    el('p', { class: 'muted small' },
      `${formatCount(year.fullyProcessed)} of ${formatCount(year.total)} fully processed (${formatPercent(year.fullyProcessed, year.total)})` +
      ` · ${formatCount(year.irrelevant)} irrelevant`),
    el('ul', { class: 'quick-links' },
      link('Missing labels', { labeled: 'false' }, year.missingLabels),
      link('Missing location', { located: 'false' }, year.missingLocation),
      link('Missing people', { peopleTagged: 'false' }, year.missingPeople),
      link('Not fully processed', { fullyProcessed: 'false' }, notProcessed)));
}

async function load() {
  try {
    const [stats, years] = await Promise.all([api.get('/api/stats'), api.get('/api/years')]);
    renderGlobal(stats);
    replace(yearCards, years.length === 0
      ? el('p', { class: 'muted', text: 'The library is empty. Start with an import.' })
      : years.map(yearCard));
  } catch (error) {
    toast.fromError(error);
  }
}

jobState.subscribe((change) => {
  if (change.type === 'finished') load();
});
load();
