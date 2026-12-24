# Voice gateway contract

The backend does not know how speech is made. It talks to any service that implements these three calls. Set its address
in `VoiceGateway__BaseUrl` and the shared key in `VoiceGateway__ApiKey`; the key is sent as `Authorization: Bearer`.
Without an address the built-in stub is used.

## `GET /v1/capabilities`

```json
{ "languages": ["en", "km", "ru"], "translations": ["en", "ru"] }
```

What voices speak and what a text can be translated into. Languages are ISO 639-1 codes.

## `POST /v1/translations`

```json
{ "text": "Hello", "targetLanguage": "ru" }
```

Answers `{ "text": "Привет" }`. Text that is already in the target language is returned unchanged.

## `POST /v1/speech`

`multipart/form-data`:

| Field | Meaning |
|---|---|
| `text` | What to say |
| `language` | Language of the text |
| `sample` | WAV recording of the voice, 5 to 30 seconds, mono |
| `sampleTranscript` | What is said in the recording; may be empty |
| `allowExternal` | `true` when the user agreed to processing by third-party services |

Answers with the audio itself and its `Content-Type`. The header `X-Used-Fallback: true` means that a backup engine was
used and the voice may differ slightly.

The call lasts as long as the synthesis. The sample must not be stored after the answer.

## Errors

```json
{ "code": "generation_failed", "message": "For the log, never shown to users" }
```

| Status | Meaning for the backend |
|---|---|
| 4xx except 429 | Final: the job fails and the tokens are returned |
| 429, 5xx, timeout | Temporary: the job is repeated, then fails with the same code |

| Code | When |
|---|---|
| `generation_failed` | Any synthesis or translation failure |
| `language_unsupported` | No engine speaks this language |
| `external_required` | Our own engine is unavailable and `allowExternal` is `false` |
