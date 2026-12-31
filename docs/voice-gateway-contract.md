# Voice gateway contract

The backend does not know how speech is made. It talks to any service that implements these calls. Set its address
in `VoiceGateway__BaseUrl` and the shared key in `VoiceGateway__ApiKey`; the key is sent as `Authorization: Bearer`.
Without an address the built-in stub is used.

## `GET /v1/capabilities`

```json
{ "languages": ["en", "km", "ru"], "translations": ["en", "ru"] }
```

What voices speak and what a text can be translated into. Languages are ISO 639-1 codes.

## `GET /v1/capacity`

```json
{ "recordings": 2 }
```

How many recordings can be made at once now. The backend asks every few seconds, starts that many and keeps the rest in its
queue.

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
| `adapterUrl` | Optional link to the trained voice; an engine that cannot use it speaks by the sample |
| `seed` | Optional number from 0 to 2147483647. Our own engines speak nearly the same way for the same number, text and voice |
| `allowExternal` | `true` when the user agreed to processing by third-party services. They are used only after our own engines have failed |

Answers with the audio itself and its `Content-Type`. The header `X-Used-Fallback: true` means that a backup engine was
used and the voice may differ slightly.

The call lasts as long as the synthesis. The sample must not be stored after the answer.

## Training of voices

`POST /v1/trainings` rents a GPU that learns one voice from a recording of 5 to 30 minutes:

```json
{ "language": "ru", "recordingUrl": "https://...", "adapterUrl": "https://...", "resultUrl": "https://..." }
```

The links expire after hours. The first is for `GET`, the others for one `PUT` each. Answers
`{ "id": "...", "status": "queued" }`. `GET /v1/trainings/{id}` answers the same with `queued`, `running`, `completed`,
`failed` or `cancelled`. `DELETE /v1/trainings/{id}` stops the training and gives the GPU back.

The report at `resultUrl` is `{ "status": "completed" }` or `{ "status": "failed", "error": "not_enough_speech" }`.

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
| `training_unavailable` | Training is turned off or its service failed |
| `budget_used_up` | Too much was spent today, the training waits |
| `external_required` | Our own engine is unavailable and `allowExternal` is `false` |
