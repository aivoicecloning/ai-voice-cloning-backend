# Voice cloning with REST and MCP

The studio, scripts and assistants share a voice library, projects, the job queue and one token balance.
A recording made through an integration appears in the studio. You can use preset voices or a voice you have
permission to clone.

## Connect an application

1. Sign in to the website with Google or Telegram. Open **Account → API keys · MCP** at `/account/keys`.
2. Create a separate named key per application. Read-only is the default. Enable creation to upload a voice or
   spend tokens on speech. An account can have ten active keys.
3. Save the secret when the dialog opens. Only the prefix will be visible later. Keep the secret in a server-side
   secret manager or environment variable. Revoke a lost key and issue another. Keys remain valid until revoked
   or the account is deleted.
4. Send `Authorization: Bearer <key>` on every request over HTTPS. Never put the secret in a URL, a browser
   bundle, a prompt or a tool argument. Browser cookies cannot replace keys on these routes.

The examples use Bash, curl and jq. Set `AVC_API_KEY` in your environment. For local development with Docker,
replace the base URL with `http://localhost:5080/api/v1`. The development engine produces a WAV tone.

## Generate speech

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
`errorCode`. Poll the same ID while queued or running. A timeout can mean a job is still running. Check the
studio before repeating a POST because each successful submission costs tokens. The existing worker refunds
failed jobs. Honor the audio response's Content-Type. The hosted service normally serves MP3.

## Add a voice

Only confirm consent if you have the right to use the voice. The multipart request limit is 20 MiB.
The default engine takes 5–30 seconds. A transcript of the recording is optional.

```bash
curl -fsS -H "$auth" "$api/voices" \
  -F 'name=Narrator' -F 'language=en' -F 'recording=@sample.wav' -F 'consentConfirmed=true'
```

## Endpoints

Paths below are relative to `/api/v1`. IDs are UUIDs. Lists and single objects belong to the key owner.
Keys have no account, payment, support, raw voice sample, deletion or administrative privileges.

| Method and path | Result or input | MCP tool |
|---|---|---|
| GET /access | Checks the key and returns `canCreate` | Checked on every MCP request |
| GET /balance | `balance` and `maxCharacters` | `get_balance` |
| GET /languages | Voice languages and translation targets | `list_languages` |
| GET /projects | Project IDs, names and `isDefault` | `list_projects` |
| GET /voices | Presets and personal voices, optional `?language=en` | `list_voices` |
| POST /voices | Multipart upload with explicit consent | Use REST or the studio |
| POST /speech | JSON with `voiceId`, `text`, optional `language` and `projectId` | `create_speech` |
| GET /speech/{id} | Status, language, token cost and error code | `get_speech` |
| GET /speech/{id}/audio | Completed audio, supports byte ranges | `download_audio` |

An omitted language uses the voice's language. An omitted project uses the default project.
API speech jobs keep external speech providers disabled. The same plan limits and character charges apply as in
the studio. Errors include HTTP 400 for validation, 401 for a missing or invalid key, 402 for insufficient tokens,
403 for a read-only key on a write operation, 404 for inaccessible or unavailable data, 409 for limits or
concurrent changes, 429 for a rate limit and 503 for an unavailable dependency. Application errors include
a stable JSON `code` such as `insufficient_tokens`.

## Model Context Protocol

The hosted MCP adapter uses **Streamable HTTP** at `https://aivoicecloning.dev/api/mcp`. It runs separately
from the self-hosted REST backend. Configure a client that supports custom bearer headers or API keys.
An OAuth-only client needs another authentication method. In clients that support environment variable
substitution, the connection settings look like this.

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

The exact configuration syntax depends on the client. Select `voice_id` with `list_voices`. Call
`create_speech` with `voice_id`, `text` and optionally `language` and `project_id` after confirming the cost.
Use the returned ID as `recording_id` for `get_speech` and `download_audio`. Audio over 8 MiB needs the REST
download route. Tools cannot mint new keys or purchase more tokens.
