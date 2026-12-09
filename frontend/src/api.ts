export class ApiError extends Error {
  constructor(message: string, public readonly status: number) {
    super(message);
    this.name = 'ApiError';
  }
}

export type ApiOptions = {
  method?: 'GET' | 'POST' | 'PUT' | 'PATCH' | 'DELETE';
  body?: unknown;
  token?: string | null;
  headers?: Record<string, string>;
};

export async function api<T>(path: string, options: ApiOptions = {}): Promise<T> {
  const { method = 'GET', body, token, headers = {} } = options;
  let response: Response;
  try {
    response = await fetch(`/api${path}`, {
      method,
      headers: {
        ...(body !== undefined ? { 'Content-Type': 'application/json' } : {}),
        ...(token ? { Authorization: `Bearer ${token}` } : {}),
        ...headers,
      },
      body: body === undefined ? undefined : JSON.stringify(body),
    });
  } catch {
    throw new ApiError('Cannot reach the API. Start the .NET backend on port 5289.', 0);
  }
  if (response.status === 204) return undefined as T;
  const raw = await response.text();
  let parsed: unknown = null;
  try { parsed = raw ? JSON.parse(raw) as unknown : null; }
  catch { parsed = null; }

  if (!response.ok) {
    const data = (parsed && typeof parsed === 'object') ? parsed as Record<string, unknown> : null;
    const message = (data?.error ?? data?.message ?? data?.title) as string | undefined;
    throw new ApiError(message || `Request failed (${response.status}).`, response.status);
  }
  return parsed as T;
}
