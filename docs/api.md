# Voice cloning with REST and MCP

The studio, scripts and assistants share a voice library, projects, the job queue and one token balance.
A recording made through an integration appears in the studio. You can use preset voices or a voice you have
permission to clone.

## Connect an application

1. Sign in to the website with Google or Telegram and choose a paid plan: the API and MCP are not part of the free one.
   Open **Account → API keys · MCP** at `/account/keys`.
2. Create a separate named key per application. An account can have ten active keys.
3. Save the secret when the dialog opens. Only the prefix will be visible later. Keep the secret in a server-side
   secret manager or environment variable. Revoke a lost key and issue another. Keys remain valid until revoked
   or the account is deleted.
4. Send `Authorization: Bearer <key>` on every request over HTTPS. Never put the secret in a URL, a browser
   bundle, a prompt or a tool argument. Browser cookies cannot replace keys on these routes.

When the plan ends, keys stay in the account but every request answers HTTP 402 with the code `api_plan_required`.
They work again with a new plan.

Keys are not browser sessions. They cannot sign anyone in, manage keys, buy tokens, change the account, write support
messages or use administrator routes.

### Key scopes

Every key can check itself, read the balance, languages, projects and voices, and read speech or training objects
that were ordered through the same key. Extra scopes are independent:

| Scope | Allows |
|---|---|
| `canCreate` | Upload voices, spend tokens on speech and start voice training. Also cancel training ordered by the same key. |
| `canReadLibrary` | List and read all projects, texts, recordings and training states, including objects made in the studio. |
| `canManage` | Rename, merge and delete projects, texts, recordings and voices, and cancel any training. Implies `canReadLibrary`. |

A basic creation key does not retroactively expose the whole library. This is deliberate: a leak of a small automation
key does not expose every historical text or recording. New raw text can be voiced with creation alone; using a saved
`textId` or voicing saved texts in a batch also needs `canReadLibrary`, because those operations use library objects.

A key can have an optional `tokenLimit`. Speech tokens are counted atomically when a job is accepted. `tokensSpent`
is cumulative, `tokensRefunded` is cumulative for failed jobs, and the enforced current usage is
`tokensSpent - tokensRefunded`. `orders` counts accepted speech jobs. Voice training is limited by the account plan,
not by speech tokens.

## Generate speech

The examples use Bash, curl and jq. Set `AVC_API_KEY` in your environment. For local development with Docker,
replace the base URL with `http://localhost:5080/api/v1`. The development engine produces a WAV tone.

```bash
set -eu
api=https://aivoicecloning.dev/api/v1
auth="Authorization: Bearer ${AVC_API_KEY:?Set AVC_API_KEY}"
curl -fsS -H "$auth" "$api/balance"
voice=$(curl -fsS -H "$auth" "$api/voices?language=en" | jq -er '.[0].id')
order=$(jq -n --arg id "$voice" '{voiceId:$id, text:"Welcome to the studio."}')
job=$(curl -fsS -H "$auth" -H 'Content-Type: application/json' -d "$order" "$api/speech" | jq -er '.id')

for i in {1..120}; do
  info=$(curl -fsS -H "$auth" "$api/speech/$job")
  case "$(jq -r .status <<< "$info")" in
    completed) curl -fsS -H "$auth" "$api/speech/$job/audio" -o speech.mp3 && break ;;
    failed) jq -r .errorCode <<< "$info" >&2; exit 1 ;;
    *) sleep 3 ;;
  esac
done
echo "Recording $job"
```

`POST /speech` returns HTTP 202, a Location header and JSON with `id`, `status`, `language`, `cost` and
`errorCode`. Poll the same ID while queued or running, or use a webhook. A timeout can mean a job is still running.
Check the studio before repeating a POST because each successful submission costs tokens. Failed jobs are refunded.
Honor the audio response's Content-Type. The hosted service normally serves MP3.

An omitted language uses the voice's language. An omitted project uses the default project. An
external speech service may make a recording only if our own servers cannot and the owner of the key has allowed it in the
account settings. An order cannot change that. The same plan limits and character charges apply as in the studio.

## Add a voice

Only confirm consent if you have the right to use the voice. The multipart request limit is 20 MiB.
The default engine takes 5–30 seconds. A transcript of the recording is optional.

```bash
curl -fsS -H "$auth" "$api/voices" \
  -F 'name=Narrator' -F 'language=en' -F 'recording=@sample.wav' -F 'consentConfirmed=true'
```

## Train a voice

Training creates a stronger personal adapter for a voice. Use 5–30 minutes of clean authorized speech. The REST
multipart upload is limited to 95 MiB. Training does not spend speech tokens, but the account plan has a rolling
30-day training quota. Only one unfinished training can exist per voice. The long training recording is removed after
the training finishes or is cancelled.

```bash
voice=<VOICE_ID>
curl -fsS -H "$auth" "$api/voices/$voice/training" \
  -F 'consentConfirmed=true' \
  -F 'recording=@long-sample.mp3;type=audio/mpeg'

state=$(curl -fsS -H "$auth" "$api/voices/$voice/training")
jq '.isAllowed, .latest' <<< "$state"

# If it is still queued or running:
curl -fsS -X DELETE -H "$auth" "$api/voices/$voice/training"
```

`POST` returns HTTP 202 and `{id,status,errorCode,createdAt}`. `GET` returns `isAllowed` and `latest` with the same
shape. Statuses are `queued`, `running`, `completed`, `failed` and `cancelled`. After completion, the voice has
`isTrained: true` in `GET /voices` and new speech uses the trained adapter. `DELETE` returns HTTP 204 when an
unfinished training was cancelled. It is not a delete operation for completed training history.

A creation key can start training and can cancel training it ordered itself. Cancelling training started in the studio
or by another key requires `canManage`.

## REST endpoints

Paths below are relative to `/api/v1`. IDs are UUIDs. Enum values are lowercase JSON strings.

| Method and path | Scope | Result or input |
|---|---|---|
| `GET /access` | basic | Key scopes, token counters and `lastUsedAt` |
| `GET /balance` | basic | `balance` and `maxCharacters` |
| `GET /languages` | basic | Voice languages and translation targets |
| `GET /projects` | basic | Project IDs, names and `isDefault` |
| `GET /voices?language=en` | basic | Presets and personal voices, including `isTrained` |
| `POST /voices` | create | Multipart `name`, `language`, `recording`, `consentConfirmed`, optional `transcript` |
| `DELETE /voices/{id}` | manage | Delete a personal voice and its files |
| `POST /speech` | create; `textId` also needs library | JSON `voiceId`, `text`, optional `language`, `projectId`, `textId` |
| `GET /speech` | library | Page of recordings; optional `projectId`, `textId`, `search`, `skip`, `take` |
| `GET /speech/{id}` | basic own object, otherwise library | Status, language, token cost and error code |
| `GET /speech/{id}/audio` | basic own object, otherwise library | Completed audio, supports byte ranges |
| `PUT /speech/{id}/name` | manage | JSON `name` |
| `DELETE /speech/{id}` | manage | Delete a recording |
| `GET /voices/{id}/training` | basic own object, otherwise library | `isAllowed` and `latest` training |
| `POST /voices/{id}/training` | create | Multipart `recording` and `consentConfirmed=true` |
| `DELETE /voices/{id}/training` | create for own object, manage otherwise | Cancel unfinished training |
| `GET /projects/{id}/texts?all=true` | library | Saved texts with their recording summaries |
| `POST /projects` | manage | JSON `name` |
| `PUT /projects/{id}` | manage | JSON `name` |
| `DELETE /projects/{id}` | manage | Delete a non-default project |
| `POST /projects/{id}/texts` | manage | JSON `text` |
| `PUT /projects/{id}/texts/{textId}` | manage | JSON `text` |
| `PUT /projects/{id}/texts/{textId}/name` | manage | JSON `name` |
| `POST /projects/{id}/texts/merge` | manage | JSON `textIds` |
| `DELETE /projects/{id}/texts/{textId}` | manage | Delete a text |
| `POST /projects/{id}/texts/voice` | create + library | JSON `textIds`, `voiceId`, optional `language`, `again` |

The recording list has `{items,total}`. `take` is bounded by the server. Recording objects include project and text
IDs, voice and text snapshots, status, cost and error code.

Errors include HTTP 400 for validation, 401 for a missing or invalid key, 402 for insufficient tokens, an exhausted
key token limit or a missing paid capability, 403 for a missing scope, 404 for inaccessible or unavailable data,
409 for limits or concurrent changes, 429 for a rate limit and 503 for an unavailable dependency. Application errors
include a stable JSON `code` such as `insufficient_tokens`, `api_key_token_limit`, `training_limit_reached` or
`training_in_progress`.

## Webhooks

A creation key can have one HTTPS webhook URL. The URL must use the standard HTTPS port 443, have no credentials,
query string or fragment, and use a public DNS host rather than an IP address. Redirects are not followed. These
restrictions are part of SSRF protection; the worker also refuses private, loopback, link-local and multicast DNS
results.

When a speech job or training ordered by that key reaches a final state, the backend persistently queues one event:

- `speech.completed`, `speech.failed`
- `voice_training.completed`, `voice_training.failed`, `voice_training.cancelled`

The body is compact JSON similar to:

```json
{
  "id": "6f1c0de6-6f42-4fc8-9096-b42b02d54087",
  "type": "speech.completed",
  "createdAt": "2026-12-25T14:00:00Z",
  "data": {
    "jobId": "8ef79f1e-f512-47b2-a754-fa3c3c047f19",
    "projectId": "7b8a88d6-2d63-4d39-bd91-45f1f3ed9807",
    "status": "completed",
    "language": "en",
    "cost": 23
  }
}
```

Speech failures add `errorCode`. Training data contains `trainingId`, `voiceId` and `status`; training failures add `errorCode`. `id` is the unique delivery/event ID.
Treat it as an idempotency key: delivery is at least once because a crash after a successful receiver response can be
retried.

Requests are POSTs with `Content-Type: application/json` and these headers:

```text
X-VoiceCloning-Delivery: 6f1c0de6-6f42-4fc8-9096-b42b02d54087
X-VoiceCloning-Event: speech.completed
X-VoiceCloning-Timestamp: 1766584800
X-VoiceCloning-Signature-256: sha256=<lowercase-hex-hmac>
```

The webhook signing secret is shown once when a key with a webhook is created. It is 64 lowercase hexadecimal
characters and is separate from the API key. Verify the exact raw UTF-8 body before parsing it:

```js
import crypto from "node:crypto";

function validSignature(rawBody, headers, webhookSecret) {
  const delivery = headers["x-voicecloning-delivery"];
  const timestamp = headers["x-voicecloning-timestamp"];
  const header = headers["x-voicecloning-signature-256"] ?? "";
  const signed = `${delivery}.${timestamp}.${rawBody.toString("utf8")}`;
  const expected = crypto.createHmac("sha256", Buffer.from(webhookSecret, "hex")).update(signed, "utf8").digest("hex");
  const received = header.replace(/^sha256=/, "");
  return received.length === expected.length && crypto.timingSafeEqual(Buffer.from(received), Buffer.from(expected));
}
```

Also check that the Unix timestamp is recent enough for your application and store the delivery ID after successful
processing. Answer any 2xx within ten seconds. Non-2xx responses, timeouts and connection failures are retried.
The first retry is after about 30 seconds; the delay doubles up to one hour, with ten attempts in total.
After that the delivery is marked failed. Revoking a key removes its undelivered webhook queue.

## Model Context Protocol

The hosted MCP adapter uses **Streamable HTTP** at `https://aivoicecloning.dev/api/mcp`. It runs separately
from the self-hosted REST backend and has no database or privileged service account: every request is authorized by
the same API key. The first-party adapter is in the public
[ai-voice-cloning-mcp](https://github.com/aivoicecloning/ai-voice-cloning-mcp) repository. Configure a client that
supports custom bearer headers or API keys. An OAuth-only client needs another authentication method. In clients that
support environment variable substitution, the connection settings look like this.

```json
{
  "mcpServers": {
    "voice-cloning": {
      "type": "http",
      "url": "https://aivoicecloning.dev/api/mcp",
      "headers": { "Authorization": "Bearer ${AVC_API_KEY}" }
    }
  }
}
```

| MCP tool | Input |
|---|---|
| `get_balance` | none |
| `list_languages` | none |
| `list_projects` | none |
| `list_voices` | optional `language` |
| `create_speech` | `voice_id`, `text`, optional `language`, `project_id` |
| `get_speech` | `recording_id` |
| `download_audio` | `recording_id` |
| `start_voice_training` | `voice_id`, `recording_base64`, `consent_confirmed`, optional `filename`, `content_type` |
| `get_voice_training` | `voice_id` |
| `cancel_voice_training` | `voice_id` |

Select `voice_id` with `list_voices`. Call `create_speech` only after confirming the text, voice and cost. Use the
returned ID as `recording_id` for `get_speech` and `download_audio`. Audio over 8 MiB needs the REST download route.

For training, set `consent_confirmed` only after explicit user confirmation. MCP accepts base64 training audio up to
32 MiB; use the multipart REST endpoint for larger recordings up to 95 MiB. MCP request bodies are capped at 48 MiB
to account for base64 overhead. Tools cannot mint new keys, purchase tokens or use browser-only account operations.
