// The global background-jobs indicator in the header: running jobs with progress.
import { el, replace } from '../core/dom.js';
import { enumLabel, formatCount, formatEta } from '../core/format.js';
import { jobState } from './job-state.js';

function renderJob(job) {
  const percent = job.total > 0 ? Math.round((100 * job.processed) / job.total) : null;
  const text = `${enumLabel(job.kind)}: ${job.phase}${job.total > 0 ? ` ${formatCount(job.processed)}/${formatCount(job.total)}` : ''}`;
  return el('div', { class: 'indicator-item', title: [job.currentFile, formatEta(job.etaSeconds)].filter(Boolean).join(' · ') },
    el('span', { class: 'spinner', 'aria-hidden': 'true' }),
    el('span', { text }),
    percent !== null ? el('progress', { class: 'mini-progress', max: 100, value: percent, 'aria-label': `${percent} %` }) : null);
}

export function mountJobIndicator(container) {
  const render = () => {
    const parts = jobState.jobs.map(renderJob);
    replace(container, parts);
    container.hidden = parts.length === 0;
  };
  jobState.subscribe(render);
  render();
}
