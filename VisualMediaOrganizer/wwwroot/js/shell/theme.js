// The colour theme of the app: dark (default) or light, stored in localStorage and applied as <html data-theme>.
// theme-boot.js applies the stored value before the first paint; this module reads and changes it afterwards.

const THEME_KEY = 'vmo.theme';

export const DARK = 'dark';
export const LIGHT = 'light';

export function currentTheme() {
  return document.documentElement.dataset.theme === LIGHT ? LIGHT : DARK;
}

export function setTheme(theme) {
  const value = theme === LIGHT ? LIGHT : DARK;
  document.documentElement.dataset.theme = value;
  localStorage.setItem(THEME_KEY, value);
}

export function toggleTheme() {
  setTheme(currentTheme() === DARK ? LIGHT : DARK);
}
