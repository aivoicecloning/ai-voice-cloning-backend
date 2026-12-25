# Backend development

Read [architecture](docs/architecture.md), [DI](docs/dependency-injection.md) and [testing](docs/testing.md).

- Keep business rules in Domain and Application. Keep HTTP concerns in Api and scheduling in Worker.
- Inject narrow interfaces for application behavior and external adapters. Keep implementations internal.
- Use constructor injection or action injection for an MVC dependency used by only one endpoint.
- Register services in the module composition code. Keep service resolution out of business logic.
- Share the existing scoped unit of work and API key context. Preserve transaction and recovery guarantees.
- Keep public HTTP contracts and permissions compatible. Preserve the distinction between browser sessions and API keys.
- Reuse existing rules and contracts. Avoid wrappers around data, pure functions and framework abstractions.
- Test new behavior. Run the architecture checks and full regression suite before integrating changes.
