// Settings page: read-only media store / database paths and supported file types, the ffmpeg path from
// config.json with its test, maintenance actions (verify store as a job with report, backup, rebuild thumbnails,
// empty trash).
import { api } from '../core/api.js';
import { el, replace, setBlocked } from '../core/dom.js';
import { enumLabel, formatCount, formatSize } from '../core/format.js';
import { confirmDialog } from '../core/dialog.js';
import { guards } from '../core/guards.js';
import { toast } from '../core/toast.js';
import { initPage } from '../shell/page-shell.js';
import { jobState } from '../shell/job-state.js';
import { runJobProgress } from '../jobs/job-progress.js';
import { renderVerifyReport } from '../jobs/verify-report.js';

initPage('settings');

const pathsHost = document.getElementById('paths');
const ffmpegHost = document.getElementById('ffmpeg');
const typesHost = document.getElementById('file-types');
const verifyHost = document.getElementById('verify-progress');
const verifyButton = document.getElementById('verify-store');
const backupButton = document.getElementById('backup-db');
const rebuildButton = document.getElementById('rebuild-thumbnails');
const emptyTrashButton = document.getElementById('empty-trash');
const maintenanceReason = document.getElementById('maintenance-reason');
let verifyRunning = false;

const row = (label, value) => [el('dt', { text: label }), el('dd', {}, value)];

function renderSettings(settings) {
  replace(pathsHost, el('dl', { class: 'metadata' },
    row('Media store', el('code', { class: 'break', text: settings.mediaStorePath })),
    row('Database', el('code', { class: 'break', text: settings.databasePath })),
    el('dd', { class: 'muted small full', text: 'Both come from MediaStorePath in %APPDATA%\\VisualMediaOrganizer\\config.json and cannot be changed here.' })));

  const result = el('div', { class: 'ffmpeg-result', 'aria-live': 'polite' });
  const testButton = el('button', { class: 'button', type: 'button' }, 'Test ffmpeg');
  testButton.addEventListener('click', async () => {
    testButton.disabled = true;
    try {
      const test = await api.post('/api/settings/test-ffmpeg');
      replace(result,
        test.works
          ? el('p', { class: 'success-text', text: `ffmpeg works: version ${test.version}.` })
          : el('p', { class: 'error-text', text: test.error || 'ffmpeg does not work.' }),
        test.warning ? el('p', { class: 'notice notice-warning', text: test.warning }) : null);
    } catch (error) {
      toast.fromError(error);
    } finally {
      testButton.disabled = false;
    }
  });

  replace(ffmpegHost,
    el('dl', { class: 'metadata' },
      row('Configured path', settings.ffmpegPath ? el('code', { class: 'break', text: settings.ffmpegPath }) : el('span', { class: 'muted', text: '(empty)' })),
      row('Status', settings.ffmpegAvailable
        ? el('span', { class: 'success-text', text: 'Available' })
        : el('span', { class: 'error-text', text: settings.ffmpegProblem || 'Not available' }))),
    el('p', { class: 'muted small', text: 'ffmpeg renders thumbnails of videos and of HEIC/HEIF/WebP images (version 7 or newer recommended). ' +
      'Set the absolute path to ffmpeg.exe as "FfmpegPath" in %APPDATA%\\VisualMediaOrganizer\\config.json and restart the app. Without it, placeholders are shown.' }),
    el('div', { class: 'button-row' }, testButton),
    result);

  replace(typesHost, el('div', { class: 'table-wrap' }, el('table', { class: 'table' },
    el('thead', {}, el('tr', {}, ['Extension', 'Media type', 'MIME type', 'Browser can display', 'Thumbnail via'].map((h) => el('th', { text: h })))),
    el('tbody', {}, settings.supportedFileTypes.map((t) => el('tr', {},
      el('td', {}, el('code', { text: `.${t.extension}` })),
      el('td', { text: enumLabel(t.mediaType) }),
      el('td', { text: t.mimeType }),
      el('td', { text: t.browserCanDisplay ? 'yes' : 'no' }),
      el('td', { text: t.thumbnailRenderer === 'ffmpeg' ? 'ffmpeg' : 'System.Drawing' })))))));
}

function updateGuards() {
  const state = jobState.guardState;
  const verifyReason = verifyRunning ? 'A store verification is running.' : guards.verify(state);
  const maintenanceBlocked = guards.maintenance(state);
  setBlocked(verifyButton, verifyReason);
  setBlocked(rebuildButton, maintenanceBlocked);
  setBlocked(emptyTrashButton, maintenanceBlocked);
  maintenanceReason.textContent = [verifyReason && `Verify store: ${verifyReason}`, maintenanceBlocked && `Rebuild thumbnails / empty trash: ${maintenanceBlocked}`]
    .filter(Boolean).join(' ');
}

async function followVerify(jobId) {
  verifyRunning = true;
  updateGuards();
  const progress = runJobProgress(verifyHost, { jobId, title: 'Verifying the media store' });
  const job = await progress.finished;
  verifyRunning = false;
  updateGuards();
  const findings = job.counters.missing + job.counters.corrupt + job.counters.orphan;
  replace(verifyHost, el('section', { class: 'card' },
    el('h3', { text: `Verify store: ${enumLabel(job.status).toLowerCase()}` }),
    el('p', { text: `${formatCount(job.counters.checked)} files checked, ${formatCount(findings)} finding(s). The report stays available in the import history.` }),
    renderVerifyReport(job.report)));
}

verifyButton.addEventListener('click', async () => {
  try {
    const result = await api.post('/api/maintenance/verify-store');
    followVerify(result.jobId);
  } catch (error) {
    toast.fromError(error);
  }
});

backupButton.addEventListener('click', async () => {
  backupButton.disabled = true;
  try {
    const result = await api.post('/api/maintenance/backup-db');
    toast.success(`Database backed up to ${result.relativePath} (${formatSize(result.sizeBytes)}).`);
  } catch (error) {
    toast.fromError(error);
  } finally {
    backupButton.disabled = false;
  }
});

rebuildButton.addEventListener('click', async () => {
  const confirmed = await confirmDialog('Rebuild thumbnails', 'Delete all cached thumbnails? They are generated again when they are shown.', { confirmLabel: 'Rebuild' });
  if (!confirmed) return;
  try {
    const result = await api.post('/api/maintenance/rebuild-thumbnails');
    toast.success(`${formatCount(result.count)} thumbnail(s) deleted; they are regenerated on demand.`);
  } catch (error) {
    toast.fromError(error);
  }
});

emptyTrashButton.addEventListener('click', async () => {
  const confirmed = await confirmDialog('Empty trash',
    'Delete all files in the trash? The items stay remembered as irrelevant, so later imports still recognize them.',
    { confirmLabel: 'Empty trash', danger: true });
  if (!confirmed) return;
  try {
    const result = await api.post('/api/maintenance/empty-trash');
    if (result.failedCount > 0) {
      toast.warning(`${formatCount(result.count)} file(s) deleted from the trash; ${formatCount(result.failedCount)} could not be deleted and stay in the trash.`);
    } else {
      toast.success(`${formatCount(result.count)} file(s) deleted from the trash.`);
    }
  } catch (error) {
    toast.fromError(error);
  }
});

jobState.subscribe((change) => {
  updateGuards();
  if (change.type === 'snapshot' && !verifyRunning) {
    const running = jobState.runningJob('verify');
    if (running) followVerify(running.jobId);
  }
});

updateGuards();
api.get('/api/settings').then(renderSettings).catch(toast.fromError);
