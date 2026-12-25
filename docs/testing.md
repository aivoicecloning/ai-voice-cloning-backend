# Testing the backend

Use the .NET SDK selected by `global.json` from the backend root.

## Fast checks

```powershell
dotnet test VoiceCloning.slnx -c Release --filter "FullyQualifiedName~Tests.Architecture|FullyQualifiedName~Tests.Unit"
```

The host tests build the API and worker with both stub and HTTP gateways without starting listeners.
They validate lifetimes, resolve registered services, activate controllers and check action dependencies.
Architecture tests use reflection and Mono.Cecil in the test project to inspect compiled calls, including
async state machines. Unit tests exercise speech submission, compensation, key access and the language cache.

## Full regression

Start Docker and make ffmpeg available on PATH. Testcontainers provisions PostgreSQL, RabbitMQ and Redis.

```powershell
dotnet restore VoiceCloning.slnx
dotnet build VoiceCloning.slnx -c Release --no-restore
dotnet test VoiceCloning.slnx -c Release --no-build
```

`WorkerTests` submits an order to the API while the consumer is offline, then starts an independent worker host
with the same database, queue and file storage. The test verifies that the API can serve the audio generated
by the worker's local stub gateway.

For HTTP changes, compare the development host's `/openapi/v1.json` with the baseline as JSON.
Check key and session authorization separately, including constraints on reads, creation and cancellation.
For persistence changes, run the concurrency, recovery, payment, quota and migration tests against real containers.
A successful host build alone cannot verify the behavior of external providers.
