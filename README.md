# AI Voice Cloning backend: self-hosted voice cloning API

**[Live service: aivoicecloning.dev](https://aivoicecloning.dev)** · [Website repository](https://github.com/aivoicecloning/ai-voice-cloning-frontend) · [Speech engine contract](docs/voice-gateway-contract.md)

The API and background worker behind [AI Voice Cloning](https://aivoicecloning.dev): record or upload a voice, type a
text, get it spoken in that voice, in the original or another language. Use it to build your own voice cloning tools or a
voice clone generator on .NET, PostgreSQL and RabbitMQ.

**The speech model is not included.** The backend works with any engine that implements three HTTP calls, see the
[contract](docs/voice-gateway-contract.md). Until one is connected, a stub answers with a tone.

## Features

- [REST API and MCP](docs/api.md) with revocable personal keys for scripts and assistants
- Voice samples from a recording or a file, checked and converted with ffmpeg
- Text to speech in a cloned voice, with translation before synthesis
- 62 ready voices in 30 languages
- A job queue with repeats, recovery after failures and return of tokens
- Plans with their own numbers of voices, projects and recordings at the same time
- Google sign-in, token packages and visit statistics without third-party counters
- Consent to clone a voice, and deletion of voices, recordings and the whole account

## Run

```bash
docker compose up --build
```

The API listens on <http://localhost:5080>, its description is at `/openapi/v1.json`. The development engine needs no
provider credentials and answers with a tone. The developer routes at `/api/v1` require a personal key.
To get real speech, connect a service that follows the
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
| `Application` | Use cases, their contracts and ports for external systems |
| `Infrastructure` | PostgreSQL, RabbitMQ, files, ffmpeg, Google, Telegram, voice gateway client |
| `Api`, `Worker` | Entry points: HTTP controllers and the queue consumer |

The [architecture guide](docs/architecture.md) describes the module boundaries and shared transactions.
The API and worker compose the same [service registrations](docs/dependency-injection.md).
Each request, queue delivery and maintenance pass has its own scope.

## Accounts

A visitor starts as a guest who can only save voices. Generating speech requires signing in with Google or Telegram, so
at least one of them has to be configured. The guest's voices join the account. Signing in with Google and with Telegram
gives two separate accounts.

## How a recording is made

1. The API charges the tokens, saves the job and publishes its identifier.
2. A worker takes the job, translates the text if needed and asks the voice gateway for speech.
3. A failed job is repeated up to three times, then the tokens are returned.

The database is the source of truth. If a message or a worker is lost, the recovery pass publishes the job again.

A worker asks the voice gateway how many recordings can be made at once and takes that many. The others wait in the
queue, the same one for everybody. Once a minute the worker marks in the database that it is still making a recording. If
it is silent for four minutes, the recording goes back to the queue.

Our own engines always come first. Whether a sample may go to an external service after they have failed is saved in the
account, so every application follows the same rule. Orders with an API key never use external services.

## Several servers

The API and the worker can run in any number of copies. They share PostgreSQL, which also keeps the keys of the session
cookies, and RabbitMQ. Copies on different servers also need `ConnectionStrings__Redis` for common request limits and
`Storage__S3__*` for the files.

## Projects

Recordings belong to projects. Everybody has one called `Default`, and it is used when a request names no project. Other
apps send texts to `POST /api/projects/{id}/texts`. They wait there, can be changed and merged, and cost nothing until
`POST /api/projects/{id}/texts/voice` voices them. A text can be voiced many times and keeps all its recordings, also
after a merge. `GET /api/projects/{id}/texts` returns the waiting texts, with `?all=true` all texts and their recordings.
`PUT /api/projects/{id}/texts/{textId}/name` names a text for lists; without a name they show its first words.
Recordings are called after their text, language and number until `PUT /api/speech/{id}/name` gives one a name of its own.
`GET /api/speech?projectId={id}&search={words}` finds recordings by the name, the text, its translation or the voice.

Apps do not have to ask for everything again. A project in `GET /api/projects` has a `version` that changes together
with its texts and recordings, so lists are loaded again only when it does. `GET /api/speech?ids={id}&ids={id}` returns
only the recordings that are being made. Browsers keep the audio itself for a day.

## Settings

Set through environment variables, `__` separates the levels.

| Variable | Purpose |
|---|---|
| `ConnectionStrings__Database` | PostgreSQL |
| `RabbitMq__Uri` | RabbitMQ |
| `VoiceGateway__BaseUrl`, `VoiceGateway__ApiKey` | Speech service; the stub is used when empty |
| `Google__ClientId` | Google sign-in; disabled when empty |
| `Telegram__ClientId` | Telegram sign-in, the numeric bot id; disabled when empty |
| `Admin__Emails__0` | Who can see the analytics summary |
| `Billing__TestPaymentsEnabled` | Orders are confirmed without money. Never enable in production |
| `RabbitMq__CapacityPeriod` | How often a worker asks how many recordings can be made at once, 10 seconds by default |
| `Speech__HeartbeatEvery`, `Speech__AbandonedAfter` | How often a worker says that it is alive, and after what silence its recordings go back to the queue |
| `ConnectionStrings__Redis` | Request limits common for all copies of the API; counted in memory when empty |
| `RateLimits__ApiPerMinute` | Read and key verification requests per IP, 240 by default. Uploads, new keys and speech orders share the existing expensive request limit |
| `PaymentGateway__BaseUrl`, `__ApiKey`, `__SigningSecret` | The service that takes payments, see [docs/payments.md](docs/payments.md). Without it nothing can be bought |
| `Mail__Host`, `__Port`, `__User`, `__Password`, `__From`, `__To` | Confirms purchases and withdrawals to buyers, and tells `To` about withdrawals and messages to the support. `From` is needed when the user is not an address. Without it letters wait |
| `Mail__SiteUrl`, `__SiteName`, `__Contact`, `__Seller` | Named in the letters to buyers |
| `Storage__Root` | Folder shared by the API and the worker |
| `Storage__S3__Bucket`, `ServiceUrl`, `Region`, `AccessKey`, `SecretKey` | A bucket instead of the folder |

## Tests

```bash
dotnet test
```

The integration tests use Docker and ffmpeg. See [testing](docs/testing.md) for fast local checks and the full suite.

## Licence

[AGPL-3.0](LICENSE)
