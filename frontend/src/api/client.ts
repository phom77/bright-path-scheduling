export class ApiError extends Error {
  constructor(public status: number, message: string, public body?: unknown) {
    super(message);
  }
}

async function parse<T>(res: Response): Promise<T> {
  if (res.ok) return (await res.json()) as T;
  const data = await res.json().catch(() => null);
  if (res.status === 409 && data) throw new ApiError(409, data.message ?? "Conflict", data);
  throw new ApiError(res.status, data?.error ?? `Request failed (${res.status})`);
}

export async function get<T>(url: string): Promise<T> {
  return parse<T>(await fetch(url));
}

export async function send<T>(url: string, body: unknown): Promise<T> {
  return parse<T>(await fetch(url, {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify(body),
  }));
}
