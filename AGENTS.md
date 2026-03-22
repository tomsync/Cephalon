# AI Instructions For Cephalon Solution

## Standard Format Code For This Project
1. `PascalCase`
   Use for class names, record names, interface names, enum names, method names, namespace names, generic type names, generic type arguments, and all type identifiers such as object/class types.
2. `snake_case`
   Use for data model attributes/properties, model field names, record parameters that become request/response payload fields, database table names, and database column names.
3. `camelCase`
   Use for local variables, method parameters, dependency variables, and general instance variable names.
4. `_camelCase`
   Use for private fields only.

## Additional Guidance
- For DTO, entity, command, query, event, read model, and response model members, default to `snake_case`.
- A single-word model member may stay lowercase and still follows the `snake_case` rule.
- Keep Minimal API and Wolverine as the default API style for this solution; do not add controllers for new work unless explicitly required.
- If a library requires a different external name, keep the project naming rule in code and add explicit mapping.
- Prefer targeted refactors in the area being changed instead of sweeping renames across unrelated modules.

## Library Boundaries
- `Cephalon.Core` is the reusable runtime-capable foundation for other projects. Put `Setting`, `Config`, `Infrastructure`, `Design pattern`, `Logging`, startup wiring, transport integration, persistence abstractions, middleware, health/runtime management, and shared standards here.
- `Cephalon.Extensions` is the reusable library for code that should stay lightweight and broadly shareable, including frontend-friendly scenarios such as Blazor standalone. Put `Helper`, `Utils`, `Common Model`, reusable `Class`, custom `Extension`, `Converter`, and localization/resource helpers here.
- Prefer moving cross-project reusable code into `Cephalon.Core` or `Cephalon.Extensions` instead of leaving it in `Neza.*`.
- Keep `Neza.*` for domain-specific feature code, product-specific workflows, sample application composition, and implementation details that are not broadly reusable.
- If code in `Neza.*` becomes generic enough to serve multiple projects, move it to `Cephalon.Core` or `Cephalon.Extensions` and leave `Neza.*` as a thin composition layer.
- Keep localization support in `Cephalon.Extensions` so it can be reused by frontend applications as well as backend projects.

## Performance And Scaling Guidance
- Prefer designs that can be turned off by config when a capability is not needed so the default path stays lean.
- Evaluate both application-scale and infrastructure-scale behavior for new work: query shape, batching, allocations, retries, background worker concurrency, health/readiness, graceful shutdown, cluster safety, container startup, and rolling deployment impact.
- Avoid hidden cross-request or cross-tenant contention. Favor explicit scope boundaries, async-safe context propagation, idempotent work, and measurable hot paths.
- When a change touches throughput, background processing, or data access, prefer adding focused tests or benchmarks alongside the code.

## Multi-Tenancy Guidance
- Multi-tenancy belongs in `Cephalon.Core` as reusable runtime infrastructure; project-specific tenant APIs or product policy stay in `Neza.*`.
- Always account for both shared-database and dedicated-database tenants, and keep tenant mobility in mind so data can move between those topologies without rewriting feature code.
- Propagate tenant context consistently through HTTP, background workers, outbox/event publishing, and persistence. Do not assume host-based resolution alone is sufficient once work leaves the request thread.
- Prefer normalized tenant database roles and registry-driven orchestration so projects can add new `DbContext` roles over time without replacing the multi-tenant foundation.
- Keep control-plane data separate from tenant-owned business data where possible, and ensure startup/runtime migration flows include dedicated tenant databases for clustered deployments.
- For new tenant-owned entities, default to implementing `ITenantOwnedEntity`, mapping `tenant_id`, and validating that read/write/background flows stay tenant-aware.
- When adding a new `DbContext` in a project that uses Cephalon, explicitly consider `AddConfiguredDbContext(...)`, migration target registration, whether pooled registration is safe under tenant-aware routing, and whether an `ITenantDataMigrationTarget` is needed for shared-to-dedicated and dedicated-to-shared tenant mobility.
- Avoid tenant-blind caching, tenant-agnostic singleton state, or cross-tenant batching that can mix routing, state, or data between tenants.
- Multi-tenant changes must be evaluated for both performance and scaling impact: connection churn, registry caching, background worker scope isolation, dedicated database startup migrations, readiness during topology changes, and cluster-safe behavior.
- Keep docs and config examples up to date whenever multi-tenancy behavior changes, especially for control-plane hosts, system base domains, database routes, and tenant mobility flows.
