// The decision endpoints of the pending import: assign a collection, mark irrelevant, clear the decision.
import { api } from '../core/api.js';

const base = '/api/imports/pending/actions';

export const stagingDecisions = {
  /** target: { collectionId } | { newCollectionName } (created by the server). Returns { collectionId, collectionName }. */
  assignCollection: (ids, target) => api.post(`${base}/assign-collection`, { ids, ...target }),
  /** Returns { count }. */
  markIrrelevant: (ids) => api.post(`${base}/mark-irrelevant`, { ids }),
  /** Returns { count }. */
  clearDecision: (ids) => api.post(`${base}/clear-decision`, { ids }),
};
