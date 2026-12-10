// Client-side mirror of the guards (spec 6.3) so blocked controls can be disabled with their reason.
// The server enforces the same rules (409); the texts match GuardService.

export const reasons = {
  scanRunning: 'A scan is running.',
  importRunning: 'An import is being completed.',
  verifyRunning: 'A store verification is running.',
  pendingImportExists: 'A pending import exists. Complete or cancel it before starting a new scan.',
};

/**
 * state: { runningKinds: Set<'scan'|'import'|'verify'> }.
 * Every function returns the reason the action is blocked, or null.
 */
function running(state, kind) {
  return state.runningKinds.has(kind);
}

export const guards = {
  scan(state, pendingImportExists) {
    if (running(state, 'scan')) return reasons.scanRunning;
    if (running(state, 'import')) return reasons.importRunning;
    if (pendingImportExists) return reasons.pendingImportExists;
    return null;
  },
  completeImport(state) {
    if (running(state, 'scan')) return reasons.scanRunning;
    if (running(state, 'import')) return reasons.importRunning;
    if (running(state, 'verify')) return reasons.verifyRunning;
    return null;
  },
  /** movesFiles: moves, renames, merges and mark-irrelevant (also blocked by a verify job). */
  libraryAction(state, movesFiles) {
    if (running(state, 'import')) return reasons.importRunning;
    if (movesFiles && running(state, 'verify')) return reasons.verifyRunning;
    return null;
  },
  stagingEdit(state) {
    return running(state, 'import') ? reasons.importRunning : null;
  },
  maintenance(state) {
    if (running(state, 'scan')) return reasons.scanRunning;
    if (running(state, 'import')) return reasons.importRunning;
    return null;
  },
  verify(state) {
    if (running(state, 'verify')) return reasons.verifyRunning;
    if (running(state, 'import')) return reasons.importRunning;
    return null;
  },
};
