// Formatting of dates (UTC from the server, shown in local time), sizes, counts and durations.

const dateTime = new Intl.DateTimeFormat(undefined, { dateStyle: 'medium', timeStyle: 'short' });
const dateTimeSeconds = new Intl.DateTimeFormat(undefined, { dateStyle: 'medium', timeStyle: 'medium' });
const monthYear = new Intl.DateTimeFormat(undefined, { month: 'long', year: 'numeric' });
const number = new Intl.NumberFormat();

export function formatDateTime(value, withSeconds = false) {
  if (!value) return '–';
  return (withSeconds ? dateTimeSeconds : dateTime).format(new Date(value));
}

export function formatMonth(value) {
  return monthYear.format(new Date(value));
}

/** A key that changes with the local month, for month headers. */
export function monthKey(value) {
  const date = new Date(value);
  return date.getFullYear() * 12 + date.getMonth();
}

export function localYear(value) {
  return new Date(value).getFullYear();
}

export function formatCount(value) {
  return number.format(value ?? 0);
}

export function formatPercent(part, total) {
  if (!total) return '0 %';
  return `${Math.round((1000 * part) / total) / 10} %`;
}

export function formatSize(bytes) {
  if (bytes === null || bytes === undefined) return '–';
  const units = ['B', 'KB', 'MB', 'GB', 'TB'];
  let value = bytes;
  let unit = 0;
  while (value >= 1024 && unit < units.length - 1) {
    value /= 1024;
    unit++;
  }
  return `${unit === 0 ? value : value.toFixed(1)} ${units[unit]}`;
}

export function formatEta(seconds) {
  if (seconds === null || seconds === undefined || !isFinite(seconds)) return '';
  const total = Math.max(0, Math.round(seconds));
  const minutes = Math.floor(total / 60);
  const rest = total % 60;
  if (minutes >= 60) return `${Math.floor(minutes / 60)} h ${minutes % 60} min left`;
  return minutes > 0 ? `${minutes} min ${rest} s left` : `${rest} s left`;
}

/** Value for <input type="datetime-local" step="1"> in local time. */
export function toLocalInputValue(value) {
  const date = new Date(value);
  const pad = (n) => String(n).padStart(2, '0');
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}T${pad(date.getHours())}:${pad(date.getMinutes())}:${pad(date.getSeconds())}`;
}

/** Converts a datetime-local value (local time) to an ISO UTC string; null if invalid. */
export function fromLocalInputValue(text) {
  const date = new Date(text);
  return isNaN(date.getTime()) ? null : date.toISOString();
}

const labels = {
  scan: 'Scan', import: 'Import', verify: 'Verify store',
  running: 'Running', completed: 'Completed', completedWithErrors: 'Completed with errors',
  cancelled: 'Cancelled', failed: 'Failed', interrupted: 'Interrupted',
  new: 'New', knownIrrelevant: 'Known irrelevant', alreadyInLibrary: 'Already in library',
  undecided: 'Undecided', collection: 'Collection', irrelevant: 'Irrelevant',
  ok: 'OK', pending: 'Pending', image: 'Image', video: 'Video',
  moveFile: 'Move file', moveToTrash: 'Move to trash', deleteFile: 'Delete file',
  renameFolder: 'Rename folder', deleteEmptyFolder: 'Delete empty folder',
  inaccessible: 'Inaccessible folder', unreadable: 'Unreadable', nameTooLong: 'Name too long',
  yearConflict: 'Year conflict', duplicateConflict: 'Duplicate conflict',
  invalidCollectionName: 'Invalid collection name', browserUnsupported: 'Browser-unsupported',
};

/** Human label of a camelCase enum value from the API. */
export function enumLabel(value) {
  return labels[value] ?? value;
}
