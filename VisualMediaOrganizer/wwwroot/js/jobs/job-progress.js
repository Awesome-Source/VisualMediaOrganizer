// Live progress of one job (scan, import or verify) via SSE /api/imports/jobs/{id}/events, with Cancel.
// Resolves with the final JobResponse when the job has finished. Shared by the Import and Settings pages.
import { api } from '../core/api.js';
import { el, replace } from '../core/dom.js';
import { formatCount, formatEta } from '../core/format.js';
import { openStream } from '../core/sse.js';
import { toast } from '../core/toast.js';

/**
 * @param {HTMLElement} host
 * @param {{ jobId: number, title: string, cancelLabel?: string }} options
 * @returns {{ finished: Promise<object>, dispose: () => void }}
 */
export function runJobProgress(host, { jobId, title, cancelLabel = 'Cancel' }) {
  const phase = el('p', { class: 'progress-phase', text: 'Starting…' });
  const bar = el('progress', { class: 'progress-bar', max: 100, 'aria-label': title });
  const numbers = el('p', { class: 'progress-numbers' });
  const current = el('p', { class: 'progress-current muted' });
  const cancel = el('button', { class: 'button danger', type: 'button' }, cancelLabel);

  replace(host, el('section', { class: 'card job-progress', 'aria-live': 'polite' },
    el('h2', { text: title }), phase, bar, numbers, current, el('div', { class: 'button-row' }, cancel)));

  cancel.addEventListener('click', async () => {
    cancel.disabled = true;
    try {
      await api.post(`/api/imports/jobs/${jobId}/cancel`);
      phase.textContent = 'Cancelling after the current file…';
    } catch (error) {
      if (error.status !== 409) toast.fromError(error);
    }
  });

  const update = (progress) => {
    phase.textContent = progress.phase;
    if (progress.total > 0) {
      bar.value = Math.round((100 * progress.processed) / progress.total);
      numbers.textContent = `${formatCount(progress.processed)} of ${formatCount(progress.total)} · ${formatEta(progress.etaSeconds)}`;
    } else {
      bar.removeAttribute('value');
      numbers.textContent = progress.processed > 0 ? `${formatCount(progress.processed)} processed` : '';
    }
    current.textContent = progress.currentFile || '';
  };

  let stream = null;
  const finished = new Promise((resolve) => {
    stream = openStream(`/api/imports/jobs/${jobId}/events`, {
      progress: update,
      finished: (job) => {
        stream.close();
        resolve(job);
      },
    });
  });

  return { finished, dispose: () => stream?.close() };
}
