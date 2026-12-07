# Architectural Trade-offs

| Decision | Alternative Considered | Adopted Trade-off |
| :--- | :--- | :--- |
| **`org_roles` claims in JWT + Normalizer** | Querying permissions database on every request | **Adopted JWT + Normalizer**: reduces latency and maintains direct compatibility with OIDC tokens from Keycloak/Entra/Cognito; in immediate revocation scenarios, requires short-lived tokens (`accessTokenLifespan: 900s`) or *introspection*. |
| **Keycloak as Local OIDC Broker** | Configuring 3 separate JWT middlewares in the API | **Adopted Keycloak + Normalizer**: Keycloak enables 100% local execution and can act as a *broker* for Entra ID and Cognito, while `MultiProviderClaimsNormalizer` also supports direct tokens from all 3 providers. |
| **Synchronous audit in `AccessAuditLogs`** | Logs only in stdout / external SIEM | **Adopted relational database**: enables immediate per-organization queries via `/api/orgs/{orgId}/audit-logs` and deterministic validation in automated tests (`xUnit`). |
| **Conditional `/api/auth/dev-token` endpoint** | Requiring Keycloak running even for unit tests | **Adopted conditional dev mode**: enables fast tests for expiration (`-60s`), invalid signatures, and provider variations in CI without depending on a Keycloak container for `dotnet test`. |
