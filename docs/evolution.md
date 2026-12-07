# Evolution Plan — `commerce-identity-federation`

## MVP (Delivered)
- Local login (Keycloak / Dev Token mode) and server-side authorization by role (`Buyer`, `Seller`, `CatalogAdmin`, `StoreOperator`) and organization (`orgId`).
- Catalog and order data isolation per organization.
- Claims normalization for Keycloak, Microsoft Entra ID, and AWS Cognito.
- Session expiration (`ClockSkew = Zero` in dev, `401` rejection).
- Access auditing (`Allowed` / `Denied`) and `xUnit` suite for privilege escalation and *cross-org* isolation.

## Next Evolutions
1. **Revocation / Back-Channel Logout**: Support for OIDC Back-Channel Logout and Redis *token blacklist* for immediate invalidation before `exp`.
2. **Fine-Grained Authorization (FGA / Zanzibar)**: Move complex rules (e.g., approval limits by order value or category) to a policy engine such as OpenFGA or OPA.
3. **SCIM 2.0 Provisioning**: Automatic synchronization of groups and offboarding from Microsoft Entra ID to `UserMemberships`.
4. **mTLS / DPoP (Demonstrating Proof-of-Possession)**: Bind the *Access Token* to the client key to mitigate reuse of intercepted tokens.
