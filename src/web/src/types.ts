export type PlatformRole = 'Buyer' | 'Seller' | 'CatalogAdmin' | 'StoreOperator';
export type IdentityProviderType = 'Keycloak' | 'EntraId' | 'Cognito' | 'LocalDev';
export type OrderStatus = 'Pending' | 'Confirmed' | 'Shipped' | 'Delivered' | 'Cancelled';

export interface OrgMembership {
  organizationId: string;
  role: PlatformRole;
}

export interface Persona {
  subject: string;
  email: string;
  displayName: string;
  memberships: OrgMembership[];
}

export interface Organization {
  id: string;
  name: string;
  slug: string;
  segment: string;
}

export interface DevTokenResponse {
  accessToken: string;
  tokenType: string;
  expiresInSeconds: number;
  expiresAt: string;
  provider: IdentityProviderType;
  issuer: string;
}

export interface NormalizedIdentity {
  subject: string;
  email: string;
  displayName: string;
  provider: IdentityProviderType;
  expiresAt: string | null;
  memberships: OrgMembership[];
  rawClaims: Record<string, string>;
}

export interface Product {
  id: string;
  organizationId: string;
  sku: string;
  name: string;
  description: string;
  price: number;
  stockQuantity: number;
  category: string;
  updatedBy: string;
  updatedAt: string;
}

export interface OrderItem {
  id: string;
  productId: string;
  productName: string;
  quantity: number;
  unitPrice: number;
}

export interface Order {
  id: string;
  organizationId: string;
  buyerSubject: string;
  buyerEmail: string;
  totalAmount: number;
  status: OrderStatus;
  createdAt: string;
  items: OrderItem[];
}

export interface AccessAuditLog {
  id: string;
  timestamp: string;
  subject: string;
  email: string;
  provider: string;
  organizationId: string;
  requiredRoles: string;
  userRolesInOrg: string;
  action: string;
  resourcePath: string;
  outcome: 'Allowed' | 'Denied';
  statusCode: number;
  reason: string;
}
