import { settings } from '../../settings';

/** A failed request: the HTTP status (0 when the server could not be reached) and the parsed error body, if any. */
export class HttpError extends Error {
  constructor(
    readonly status: number,
    readonly body: unknown,
  ) {
    super(`HTTP ${status}`);
    this.name = 'HttpError';
  }
}

type TokenProvider = () => Promise<string | null>;
let tokenProvider: TokenProvider = async () => null;

/** Wired once at start-up to the signed-in session; kept apart so the HTTP layer does not depend on the OIDC library. */
export function setTokenProvider(provider: TokenProvider): void {
  tokenProvider = provider;
}

/** The token goes only to our own API (same origin, under `/api/`), never to tile servers, Keycloak or anything else. */
export function isSecureRoute(url: string): boolean {
  const target = new URL(url, window.location.origin);
  return target.origin === window.location.origin && target.pathname.startsWith(`${settings.apiBaseUrl}/`);
}

export type QueryParams = Record<string, string | boolean | undefined>;

function withParams(url: string, params?: QueryParams): string {
  if (!params) return url;
  const search = new URLSearchParams();
  for (const [key, value] of Object.entries(params)) {
    if (value !== undefined) search.set(key, String(value));
  }
  const query = search.toString();
  return query ? `${url}?${query}` : url;
}

async function readBody(response: Response): Promise<unknown> {
  const text = await response.text();
  if (!text) return null;
  try {
    return JSON.parse(text);
  } catch {
    return text;
  }
}

interface RequestOptions {
  params?: QueryParams;
  /** Sent as JSON; `null` or left out sends no body. */
  body?: unknown;
}

/** One JSON call to the gateway. Resolves with the parsed body (`undefined` for an empty one), rejects with an `HttpError`. */
export async function request<T>(method: 'GET' | 'POST' | 'PUT' | 'DELETE', url: string, options: RequestOptions = {}): Promise<T> {
  const target = withParams(url, options.params);
  const headers = new Headers({ Accept: 'application/json' });
  if (options.body !== undefined && options.body !== null) headers.set('Content-Type', 'application/json');
  if (isSecureRoute(target)) {
    const token = await tokenProvider();
    if (token) headers.set('Authorization', `Bearer ${token}`);
  }
  let response: Response;
  try {
    response = await fetch(target, {
      method,
      headers,
      body: options.body !== undefined && options.body !== null ? JSON.stringify(options.body) : undefined,
      credentials: 'same-origin',
    });
  } catch {
    throw new HttpError(0, null);
  }
  const body = await readBody(response);
  if (!response.ok) throw new HttpError(response.status, body);
  return (body ?? undefined) as T;
}

export const http = {
  get: <T>(url: string, params?: QueryParams) => request<T>('GET', url, { params }),
  post: <T>(url: string, body: unknown = null) => request<T>('POST', url, { body }),
  put: <T>(url: string, body: unknown) => request<T>('PUT', url, { body }),
  delete: <T>(url: string) => request<T>('DELETE', url),
};
