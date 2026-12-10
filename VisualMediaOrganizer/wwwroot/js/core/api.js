// JSON API client. Writes always send Content-Type: application/json (the server answers 415 otherwise),
// with the body {} when there is no payload. Errors are ProblemDetails and are thrown as ApiError.

export class ApiError extends Error {
  constructor(status, title, detail, extensions) {
    super(detail || title || `Request failed (${status})`);
    this.status = status;
    this.title = title;
    this.detail = detail;
    this.extensions = extensions || {};
  }
}

/** Builds a query string from an object; null, undefined and empty values are dropped. */
export function qs(params) {
  const search = new URLSearchParams();
  for (const [key, value] of Object.entries(params || {})) {
    if (value === null || value === undefined || value === '') continue;
    search.set(key, String(value));
  }
  const text = search.toString();
  return text ? `?${text}` : '';
}

async function request(method, url, body) {
  const options = { method, headers: { Accept: 'application/json' } };
  if (method !== 'GET') {
    options.headers['Content-Type'] = 'application/json';
    options.body = JSON.stringify(body ?? {});
  }

  let response;
  try {
    response = await fetch(url, options);
  } catch {
    throw new ApiError(0, 'Network error', 'The server cannot be reached.');
  }

  if (response.status === 204) return null;
  const isJson = (response.headers.get('Content-Type') || '').includes('json');
  const payload = isJson ? await response.json() : null;
  if (!response.ok) {
    const { status, title, detail, type, instance, ...extensions } = payload || {};
    throw new ApiError(response.status, title, detail, extensions);
  }
  return payload;
}

export const api = {
  get: (url) => request('GET', url),
  post: (url, body) => request('POST', url, body),
  put: (url, body) => request('PUT', url, body),
  del: (url, body) => request('DELETE', url, body),
};
