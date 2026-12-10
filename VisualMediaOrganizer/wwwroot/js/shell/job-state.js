// Shared state of background jobs, fed by the global SSE stream GET /api/jobs/events.
// Pages subscribe to it for guard reasons and to refresh after jobs finish.
import { openStream } from '../core/sse.js';
import { toast } from '../core/toast.js';
import { enumLabel } from '../core/format.js';

const runningJobs = new Map();
const listeners = new Set();
let stream = null;

function notify(change) {
  for (const listener of listeners) listener(change);
}

function onSnapshot(overview) {
  runningJobs.clear();
  for (const job of overview.runningJobs) runningJobs.set(job.jobId, job);
  notify({ type: 'snapshot' });
}

function onProgress(progress) {
  if (progress.status === 'running') {
    runningJobs.set(progress.jobId, progress);
    notify({ type: 'progress', job: progress });
    return;
  }

  runningJobs.delete(progress.jobId);
  const message = `${enumLabel(progress.kind)}: ${enumLabel(progress.status).toLowerCase()}.`;
  if (progress.status === 'completed') toast.success(message);
  else if (progress.status === 'cancelled') toast.info(message);
  else toast.warning(message);
  notify({ type: 'finished', job: progress });
}

export const jobState = {
  /** Connects once per page. */
  start() {
    if (stream) return;
    stream = openStream('/api/jobs/events', { snapshot: onSnapshot, progress: onProgress });
  },

  /** Running job snapshots (JobProgressSnapshot). */
  get jobs() {
    return [...runningJobs.values()];
  },

  /** The input of the guard functions in core/guards.js. */
  get guardState() {
    return { runningKinds: new Set([...runningJobs.values()].map((j) => j.kind)) };
  },

  runningJob(kind) {
    return [...runningJobs.values()].find((j) => j.kind === kind) ?? null;
  },

  /** listener({ type: 'snapshot' | 'progress' | 'finished', job? }); returns an unsubscribe function. */
  subscribe(listener) {
    listeners.add(listener);
    return () => listeners.delete(listener);
  },
};
