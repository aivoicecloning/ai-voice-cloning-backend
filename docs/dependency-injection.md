# Dependency injection

The API calls `AddApplication`, `AddInfrastructure` and `AddApi`. The worker calls the same first two methods
and `AddWorker`. The application entry point delegates to each module's `DependencyInjection.cs`.

## Adding a service

1. Identify the operations needed by the consumer. Define an interface in `Abstractions/` of the owning module, or in
   `Abstractions/Ports/` when Infrastructure implements it. Put commands and results into `Contracts/` and the internal
   implementation into `Services/` or a folder with a narrower role. Every type gets its own file, see
   [file layout](architecture.md#file-layout). Use separate interfaces when clients have distinct responsibilities.
2. Register the implementation in the module. Register external adapters in Infrastructure. The API owns
   request-specific HTTP abstractions such as `ICurrentUser`.
3. Inject the interface in the constructor. For a dependency needed by only one MVC action, use
   `[FromServices]` to avoid activating the service for unrelated requests.
4. Add tests for the behavior and any new configuration variants. Run the [boundary checks](testing.md).

## Lifetimes

| Lifetime | Services and constraints |
| --- | --- |
| Scoped | Repositories, application use cases, API key context and current user |
| Scoped aliases | `IUnitOfWork` uses the same `AppDbContext` as repositories. Key reader and writer share one `ApiKeyContext`. |
| Singleton | Clock, synchronized language cache, thread-safe gateways and storage adapters |
| Hosted service | Creates an async scope for each delivery or periodic pass. The scope ends before the next tick. |

A single contract normally uses `AddScoped<IContract, Implementation>()`. To share an instance across several
contracts, register the internal class once and map each interface to it with a factory in the registration code.
Do not inject the internal class into a consumer.

The gateway has independent capability, speech and training contracts. Without a configured gateway the stub
supports speech and languages. Training requires both the training gateway and enabled training storage.
The language cache serializes refreshes and expires after ten minutes.
