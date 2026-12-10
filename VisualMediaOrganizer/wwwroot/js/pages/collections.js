// Collections page: per year the collections with cover, count and processing progress; create (validated by the
// server), rename (renames the folders), merge (same year only) and delete (only without items and staged decisions).
import { api } from '../core/api.js';
import { el, replace, setBlocked } from '../core/dom.js';
import { formatCount, formatPercent } from '../core/format.js';
import { chooseDialog, confirmDialog, promptDialog } from '../core/dialog.js';
import { guards } from '../core/guards.js';
import { thumbnailUrl } from '../core/thumbnail-url.js';
import { toast } from '../core/toast.js';
import { initPage } from '../shell/page-shell.js';
import { jobState } from '../shell/job-state.js';

initPage('collections');

const listHost = document.getElementById('collections');
const createForm = document.getElementById('create-form');
const yearInput = document.getElementById('create-year');
const nameInput = document.getElementById('create-name');
const createError = document.getElementById('create-error');
const createButton = createForm.querySelector('button[type="submit"]');
const guardText = document.getElementById('guard-reason');
let collections = [];

yearInput.value = String(new Date().getFullYear());

const moveGuard = () => guards.libraryAction(jobState.guardState, true);

async function rename(collection) {
  const name = await promptDialog(`Rename “${collection.name}”`, 'New name', {
    value: collection.name,
    confirmLabel: 'Rename',
    validate: async (text) => {
      try {
        await api.put(`/api/collections/${collection.id}`, { name: text });
        return null;
      } catch (error) {
        return error.message;
      }
    },
  });
  if (name) {
    toast.success(`Renamed to “${name}”.`);
    load();
  }
}

async function merge(collection) {
  const targets = collections.filter((c) => c.year === collection.year && c.id !== collection.id);
  if (targets.length === 0) {
    toast.info(`There is no other collection in ${collection.year} to merge into.`);
    return;
  }
  const targetId = await chooseDialog(`Merge “${collection.name}”`, `Merge into (collections of ${collection.year})`,
    targets.map((c) => ({ value: String(c.id), label: `${c.name} (${formatCount(c.itemCount)})` })), {
      confirmLabel: 'Merge',
      validate: async (value) => {
        try {
          await api.post(`/api/collections/${collection.id}/merge-into/${value}`);
          return null;
        } catch (error) {
          return error.message;
        }
      },
    });
  if (targetId) {
    const target = targets.find((c) => String(c.id) === targetId);
    toast.success(`“${collection.name}” was merged into “${target.name}”.`);
    load();
  }
}

async function remove(collection) {
  const confirmed = await confirmDialog('Delete collection', `Delete the empty collection “${collection.name}” (${collection.year})?`,
    { confirmLabel: 'Delete', danger: true });
  if (!confirmed) return;
  try {
    await api.del(`/api/collections/${collection.id}`);
    toast.success(`“${collection.name}” was deleted.`);
    load();
  } catch (error) {
    toast.fromError(error);
  }
}

function row(collection) {
  const guard = moveGuard();
  const renameButton = el('button', { class: 'button button-small', type: 'button', onClick: () => rename(collection) }, 'Rename');
  const mergeButton = el('button', { class: 'button button-small', type: 'button', onClick: () => merge(collection) }, 'Merge…');
  const deleteButton = el('button', { class: 'button button-small danger', type: 'button', onClick: () => remove(collection) }, 'Delete');
  setBlocked(renameButton, guard);
  setBlocked(mergeButton, guard);
  setBlocked(deleteButton, guard || (collection.itemCount > 0 ? 'Only collections without library items can be deleted.' : null));
  const percent = collection.itemCount ? (100 * collection.fullyProcessedCount) / collection.itemCount : 0;

  return el('li', { class: 'collection-row' },
    collection.coverMediaId
      ? el('img', { class: 'cover', src: thumbnailUrl(`/api/media/${collection.coverMediaId}`, collection.coverSha256), alt: '', loading: 'lazy' })
      : el('div', { class: 'cover cover-empty', 'aria-hidden': 'true' }),
    el('div', { class: 'collection-info' },
      el('a', { class: 'collection-name', href: `library.html?year=${collection.year}&collectionId=${collection.id}` }, collection.name),
      el('span', { class: 'muted small', text: `${formatCount(collection.itemCount)} items · ${formatPercent(collection.fullyProcessedCount, collection.itemCount)} fully processed` }),
      el('div', { class: 'stacked-bar small-bar', role: 'img', 'aria-label': `${formatCount(collection.fullyProcessedCount)} of ${formatCount(collection.itemCount)} fully processed` },
        el('span', { class: 'bar-done', style: `width: ${percent}%` }),
        el('span', { class: 'bar-open', style: `width: ${collection.itemCount ? 100 - percent : 0}%` }))),
    el('div', { class: 'button-row' }, renameButton, mergeButton, deleteButton));
}

function render() {
  const years = [...new Set(collections.map((c) => c.year))].sort((a, b) => b - a);
  replace(listHost, years.length === 0
    ? el('p', { class: 'muted', text: 'No collections yet.' })
    : years.map((year) => el('section', { class: 'card' },
      el('h2', { text: String(year) }),
      el('ul', { class: 'collection-list' }, collections.filter((c) => c.year === year).map(row)))));
  const createGuard = guards.libraryAction(jobState.guardState, false);
  setBlocked(createButton, createGuard);
  guardText.textContent = moveGuard() || createGuard || '';
}

async function load() {
  try {
    collections = await api.get('/api/collections');
    render();
  } catch (error) {
    toast.fromError(error);
  }
}

createForm.addEventListener('submit', async (event) => {
  event.preventDefault();
  createError.textContent = '';
  try {
    const created = await api.post('/api/collections', { year: Number(yearInput.value), name: nameInput.value.trim() });
    toast.success(`Collection “${created.name}” (${created.year}) created.`);
    nameInput.value = '';
    load();
  } catch (error) {
    createError.textContent = error.message;
  }
});

// Re-render only when a guard reason changes (progress events are frequent).
const guardKey = () => `${moveGuard()}|${guards.libraryAction(jobState.guardState, false)}`;
let lastGuardKey = guardKey();
jobState.subscribe((change) => {
  if (change.type === 'finished') {
    load();
    return;
  }
  const key = guardKey();
  if (key !== lastGuardKey) {
    lastGuardKey = key;
    render();
  }
});
load();
