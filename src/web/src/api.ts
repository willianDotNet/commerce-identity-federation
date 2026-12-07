import {
  AccessAuditLog,
  DevTokenResponse,
  IdentityProviderType,
  NormalizedIdentity,
  Order,
  OrderStatus,
  Organization,
  Persona,
  Product
} from './types';

export function decodeJwtPayload(token: string): Record<string, unknown> | null {
  try {
    const parts = token.split('.');
    if (parts.length !== 3) return null;
    const base64 = parts[1].replace(/-/g, '+').replace(/_/g, '/');
    const json = decodeURIComponent(
      atob(base64)
        .split('')
        .map((c) => '%' + ('00' + c.charCodeAt(0).toString(16)).slice(-2))
        .join('')
    );
    return JSON.parse(json) as Record<string, unknown>;
  } catch {
    return null;
  }
}

async function apiFetch<T>(path: string, token?: string | null, init?: RequestInit): Promise<T> {
  const headers = new Headers(init?.headers);
  if (!headers.has('Content-Type') && init?.body) {
    headers.set('Content-Type', 'application/json');
  }
  if (token) {
    headers.set('Authorization', `Bearer ${token}`);
  }

  const res = await fetch(path, { ...init, headers });
  if (!res.ok) {
    let detail = `HTTP ${res.status} ${res.statusText}`;
    try {
      const errBody = (await res.json()) as { error?: string; title?: string };
      if (errBody.error) detail = `${res.status}: ${errBody.error}`;
      else if (errBody.title) detail = `${res.status}: ${errBody.title}`;
    } catch {
      // ignore non-json error body
    }
    throw new Error(detail);
  }
  if (res.status === 204) {
    return undefined as T;
  }
  return (await res.json()) as T;
}

export const api = {
  getPersonas: () => apiFetch<Persona[]>('/api/auth/personas'),
  getAllOrganizations: () => apiFetch<Organization[]>('/api/organizations/all'),
  issueDevToken: (subject: string, provider: IdentityProviderType, expiresInSeconds = 3600) =>
    apiFetch<DevTokenResponse>('/api/auth/dev-token', null, {
      method: 'POST',
      body: JSON.stringify({ subject, provider, expiresInSeconds })
    }),
  getMe: (token: string) => apiFetch<NormalizedIdentity>('/api/auth/me', token),
  listProducts: (orgId: string, token: string) =>
    apiFetch<Product[]>(`/api/orgs/${orgId}/products`, token),
  createProduct: (
    orgId: string,
    token: string,
    payload: {
      sku: string;
      name: string;
      description: string;
      price: number;
      stockQuantity: number;
      category: string;
    }
  ) =>
    apiFetch<Product>(`/api/orgs/${orgId}/products`, token, {
      method: 'POST',
      body: JSON.stringify(payload)
    }),
  listOrders: (orgId: string, token: string) =>
    apiFetch<Order[]>(`/api/orgs/${orgId}/orders`, token),
  createOrder: (orgId: string, token: string, productId: string, quantity: number) =>
    apiFetch<Order>(`/api/orgs/${orgId}/orders`, token, {
      method: 'POST',
      body: JSON.stringify({ items: [{ productId, quantity }] })
    }),
  updateOrderStatus: (orgId: string, token: string, orderId: string, status: OrderStatus) =>
    apiFetch<Order>(`/api/orgs/${orgId}/orders/${orderId}/status`, token, {
      method: 'PATCH',
      body: JSON.stringify({ status })
    }),
  listAuditLogs: (orgId: string, token: string) =>
    apiFetch<AccessAuditLog[]>(`/api/orgs/${orgId}/audit-logs?limit=30`, token)
};
