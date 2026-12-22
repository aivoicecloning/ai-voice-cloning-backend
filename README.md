# Voice cloning backend

API and background worker of a voice cloning service: record or upload a voice, type a text, get it spoken in that
voice, in the original or another language.

## Run

```bash
docker compose up --build
```

The API listens on <http://localhost:5080>, its description is at `/openapi/v1.json`. No keys are needed: a stub answers
with a tone instead of speech. To get real speech, connect a service that follows the
[voice gateway contract](docs/voice-gateway-contract.md).

## Structure

```
Api ─────────┐
             ├─► Infrastructure ─► Application ─► Domain
Worker ──────┘
```

| Layer | Contents |
|---|---|
| `Domain` | Entities and their rules, no dependencies |
| `Application` | Use cases, and interfaces for everything external |
| `Infrastructure` | PostgreSQL, RabbitMQ, files, ffmpeg, Google, voice gateway client |
| `Api`, `Worker` | Entry points: HTTP controllers and the queue consumer |

Every layer is divided into the same modules: `Identity`, `Voices`, `Speech`, `Billing`, `Analytics`. A module has its
own database schema, refers to other modules only by identifier, and has no foreign keys to them, so it can be moved to a
separate service.

## How a recording is made

1. The API charges the tokens, saves the job and publishes its identifier.
2. A worker takes the job, translates the text if needed and asks the voice gateway for speech.
3. A failed job is repeated up to three times, then the tokens are returned.

The database is the source of truth. If a message or a worker is lost, the recovery pass publishes the job again.

## Settings

Set through environment variables, `__` separates the levels.

| Variable | Purpose |
|---|---|
| `ConnectionStrings__Database` | PostgreSQL |
| `RabbitMq__Uri` | RabbitMQ |
| `VoiceGateway__BaseUrl`, `VoiceGateway__ApiKey` | Speech service; the stub is used when empty |
| `Google__ClientId` | Google sign-in, required to generate speech; disabled when empty |
| `Admin__Emails__0` | Who can see the analytics summary |
| `Billing__TestPaymentsEnabled` | Orders are confirmed without money. Never enable in production |
| `Storage__Root` | Folder shared by the API and the worker |

## Tests

```bash
dotnet test
```

Docker and ffmpeg are required: the tests run against real PostgreSQL and RabbitMQ.

## Licence

[AGPL-3.0](LICENSE)
