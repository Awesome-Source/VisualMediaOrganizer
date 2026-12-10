// Import page: a wizard that opens at the matching step (running scan/import, pending import, interrupted scan, or a
// new import), with the job history below it.
import { api } from '../../core/api.js';
import { el, replace } from '../../core/dom.js';
import { toast } from '../../core/toast.js';
import { initPage } from '../../shell/page-shell.js';
import { jobState } from '../../shell/job-state.js';
import { runJobProgress } from '../../jobs/job-progress.js';
import { renderScanStep } from './scan-step.js';
import { renderReviewStep } from './review-step.js';
import { renderSummaryStep } from './summary-step.js';
import { createJobHistory } from './job-history.js';

const STEPS = ['Source', 'Scan', 'Review', 'Complete', 'Summary'];

initPage('import');

const stepper = document.getElementById('steps');
const wizard = document.getElementById('wizard');
const history = createJobHistory(document.getElementById('history'));
let current = { step: null, dispose: () => {} };

function enter(stepIndex, dispose = () => {}) {
  current.dispose();
  current = { step: stepIndex, dispose };
  replace(stepper, el('ol', { class: 'steps' }, STEPS.map((label, index) => el('li', {
    class: index === stepIndex ? 'current' : index < stepIndex ? 'done' : null,
    'aria-current': index === stepIndex ? 'step' : null,
  }, label))));
}

function showScan(notice = null) {
  enter(0);
  const step = renderScanStep(wizard, { notice, onStarted: (jobId) => showProgress(jobId, 'scan') });
  current.dispose = step.dispose;
}

async function showProgress(jobId, kind) {
  const isScan = kind === 'scan';
  enter(isScan ? 1 : 3);
  const progress = runJobProgress(wizard, {
    jobId,
    title: isScan ? 'Scanning the source directory' : 'Copying into the library',
    cancelLabel: isScan ? 'Cancel scan' : 'Cancel import',
  });
  const token = current;
  token.dispose = progress.dispose;
  const job = await progress.finished;
  if (current !== token) return;
  history.load(1);

  if (isScan) {
    if (job.status === 'completed' || job.status === 'completedWithErrors') await showFromPending();
    else showScan(job.status === 'cancelled' ? 'The scan was cancelled; the pending import was discarded.' : 'The scan failed. See the import history for details.');
    return;
  }
  showSummary(job);
}

function showReview(pending) {
  enter(2);
  const step = renderReviewStep(wizard, pending, {
    onCompleteStarted: (jobId) => showProgress(jobId, 'import'),
    onGone: () => showScan(),
  });
  current.dispose = step.dispose;
}

function showSummary(job) {
  enter(4);
  renderSummaryStep(wizard, job, { onBackToReview: () => showFromPending(), onNewImport: () => showScan() });
}

async function showFromPending() {
  try {
    showReview(await api.get('/api/imports/pending'));
  } catch (error) {
    if (error.status === 404) {
      showScan(error.extensions.lastScanInterrupted ? 'The last scan was interrupted by a restart of the app and has to be started again.' : null);
    } else {
      toast.fromError(error);
      showScan();
    }
  }
}

async function start() {
  try {
    const overview = await api.get('/api/jobs');
    const running = overview.runningJobs.find((job) => job.kind === 'scan' || job.kind === 'import');
    if (running) {
      showProgress(running.jobId, running.kind);
      return;
    }
  } catch (error) {
    toast.fromError(error);
  }
  await showFromPending();
}

// A scan or import started elsewhere (another tab) takes over the wizard.
jobState.subscribe((change) => {
  if (change.type !== 'progress' || (change.job.kind !== 'scan' && change.job.kind !== 'import')) return;
  if (current.step === 1 || current.step === 3) return;
  showProgress(change.job.jobId, change.job.kind);
});

start();
history.load(1);
