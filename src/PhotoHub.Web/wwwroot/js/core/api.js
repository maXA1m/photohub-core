/**
 * Native fetch API wrapper with automatic ASP.NET Core antiforgery CSRF token
 * header injection and RFC 7807 ProblemDetails error extraction.
 */

const MUTATING_METHODS = new Set(['POST', 'PUT', 'PATCH', 'DELETE']);

export class ApiError extends Error {
  constructor(message, { status = 0, title = null, detail = null, errors = null } = {}) {
    super(message);
    this.name = 'ApiError';
    this.status = status;
    this.title = title;
    this.detail = detail;
    this.errors = errors;
  }
}

export function getCsrfToken() {
  const meta = document.querySelector('meta[name="csrf-token"]');
  return meta?.getAttribute('content') ?? '';
}

function extractProblemMessage(payload, fallback) {
  if (!payload || typeof payload !== 'object') {
    return fallback;
  }

  if (typeof payload.detail === 'string' && payload.detail.trim().length > 0) {
    return payload.detail;
  }

  if (payload.errors && typeof payload.errors === 'object') {
    for (const messages of Object.values(payload.errors)) {
      if (Array.isArray(messages) && messages.length > 0 && typeof messages[0] === 'string') {
        return messages[0];
      }
    }
  }

  if (typeof payload.title === 'string' && payload.title.trim().length > 0) {
    return payload.title;
  }

  return fallback;
}

async function parseResponseBody(response) {
  if (response.status === 204 || response.status === 205) {
    return null;
  }

  const text = await response.text();
  if (!text) {
    return null;
  }

  const contentType = response.headers.get('content-type') ?? '';
  if (contentType.includes('application/json') || contentType.includes('+json')) {
    try {
      return JSON.parse(text);
    } catch {
      return null;
    }
  }

  return text;
}

export async function apiRequest(url, { method = 'GET', body, headers = {}, signal } = {}) {
  const upperMethod = method.toUpperCase();
  const requestHeaders = new Headers({
    Accept: 'application/json',
    ...headers,
  });

  if (MUTATING_METHODS.has(upperMethod)) {
    const token = getCsrfToken();
    if (token) {
      requestHeaders.set('X-CSRF-TOKEN', token);
    }
  }

  let requestBody = body;
  if (body !== undefined && body !== null && !(body instanceof FormData) && typeof body !== 'string') {
    requestHeaders.set('Content-Type', 'application/json');
    requestBody = JSON.stringify(body);
  }

  const response = await fetch(url, {
    method: upperMethod,
    credentials: 'same-origin',
    headers: requestHeaders,
    body: requestBody,
    signal,
  });

  const payload = await parseResponseBody(response);

  if (!response.ok) {
    if (response.status === 401) {
      throw new ApiError('Please sign in to continue.', {
        status: 401,
        title: 'Unauthorized',
        detail: extractProblemMessage(payload, 'Please sign in to continue.'),
      });
    }

    const fallback = `Request failed (${response.status} ${response.statusText || 'Error'})`;
    const message = extractProblemMessage(payload, fallback);

    throw new ApiError(message, {
      status: response.status,
      title: payload && typeof payload === 'object' ? payload.title ?? null : null,
      detail: payload && typeof payload === 'object' ? payload.detail ?? null : null,
      errors: payload && typeof payload === 'object' ? payload.errors ?? null : null,
    });
  }

  return payload;
}

export function apiGet(url, options = {}) {
  return apiRequest(url, { ...options, method: 'GET' });
}

export function apiPost(url, body = undefined, options = {}) {
  return apiRequest(url, { ...options, method: 'POST', body });
}

export function apiPut(url, body = undefined, options = {}) {
  return apiRequest(url, { ...options, method: 'PUT', body });
}

export function apiPatch(url, body = undefined, options = {}) {
  return apiRequest(url, { ...options, method: 'PATCH', body });
}

export function apiDelete(url, options = {}) {
  return apiRequest(url, { ...options, method: 'DELETE' });
}
