// The report of a verify-store job: missing, corrupt and orphan files (paths relative to the media store).
import { el } from '../core/dom.js';
import { formatCount } from '../core/format.js';

export function renderVerifyReport(report) {
  if (!report) return null;
  const section = (title, paths) => el('div', {},
    el('h4', { text: `${title} (${formatCount(paths.length)})` }),
    paths.length === 0 ? el('p', { class: 'muted', text: 'None.' })
      : el('ul', { class: 'plain-list path-list' }, paths.map((p) => el('li', { class: 'break', text: p }))));
  return el('div', { class: 'verify-report' },
    section('Missing files', report.missing),
    section('Corrupt files (hash differs)', report.corrupt),
    section('Orphan files (no library item)', report.orphan));
}
