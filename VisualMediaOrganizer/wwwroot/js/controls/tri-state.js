// Tri-state filter chip (Any / Yes / No) as a radio group of buttons.
import { el } from '../core/dom.js';

const states = [
  { value: null, label: 'Any' },
  { value: true, label: 'Yes' },
  { value: false, label: 'No' },
];

/** onChange(value) receives null, true or false. */
export function createTriState(label, onChange) {
  let current = null;
  const buttons = states.map((state) => el('button', {
    type: 'button',
    class: 'segment',
    onClick: () => {
      if (current === state.value) return;
      set(state.value);
      onChange(state.value);
    },
  }, state.label));

  const element = el('div', { class: 'tri-state', role: 'group', 'aria-label': label },
    el('span', { class: 'tri-state-label', text: label }), el('div', { class: 'segments' }, buttons));

  function set(value) {
    current = value;
    states.forEach((state, index) => buttons[index].setAttribute('aria-pressed', String(state.value === value)));
  }

  set(null);
  return { element, set };
}
