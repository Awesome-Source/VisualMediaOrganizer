// "Add collection" form of the review sidebar: a name, a year and an Add button. Adding is handled by the owner.
import { el, setBlocked } from '../../core/dom.js';
import { toast } from '../../core/toast.js';

/**
 * @param {{ onAdd: (entry: { year: number, name: string }) => boolean | Promise<boolean> }} options
 *   onAdd returns true when the entry was accepted (the name field is then cleared).
 */
export function createAddCollectionForm({ onAdd }) {
  const nameInput = el('input', { class: 'input', type: 'text', placeholder: 'Collection name', 'aria-label': 'New collection name' });
  const yearInput = el('input', { class: 'input year-input', type: 'number', step: '1', 'aria-label': 'Year of the new collection' });
  const add = el('button', { class: 'button', type: 'button' }, 'Add');

  const element = el('div', { class: 'add-collection-form' },
    nameInput,
    el('div', { class: 'add-collection-row' }, yearInput, add));

  let lastPreferredYear = null;

  const submit = async () => {
    const name = nameInput.value.trim();
    if (!name) {
      toast.warning('Enter a collection name.');
      nameInput.focus();
      return;
    }
    const year = Number(yearInput.value);
    if (!Number.isInteger(year)) {
      toast.warning('Enter a valid year.');
      yearInput.focus();
      return;
    }
    if (await onAdd({ year, name })) nameInput.value = '';
  };

  add.addEventListener('click', submit);
  nameInput.addEventListener('keydown', (event) => {
    if (event.key === 'Enter') submit();
  });

  return {
    element,
    /** years: the years of the import (ascending); preferredYear: the default (the selection's year) or null. */
    setYears(years, preferredYear) {
      if (years.length > 0) {
        yearInput.min = String(years[0]);
        yearInput.max = String(years[years.length - 1]);
      }
      const fallback = years.length > 0 ? years[years.length - 1] : null;
      const target = preferredYear ?? fallback;
      // Follow the selection, but keep a year the user typed while the selection's year stays the same.
      if (target !== null && (preferredYear !== lastPreferredYear || yearInput.value === '')) {
        yearInput.value = String(target);
      }
      lastPreferredYear = preferredYear;
    },
    setDisabled(reason) {
      setBlocked(nameInput, reason);
      setBlocked(yearInput, reason);
      setBlocked(add, reason);
    },
  };
}
