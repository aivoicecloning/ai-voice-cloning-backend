# Backend architecture

Domain owns entities and their invariants. Application defines use cases and the ports that adapters implement.
Infrastructure contains EF Core, messaging, storage, mail and external service clients.
The API and worker reference Infrastructure to assemble their hosts.

Keep related contracts and implementations together in their feature folder. The public surface consists of
use cases, data types and adapter contracts. Internal contracts such as `ISpeechSubmission` serve callers
inside Application. Ordinary entities, commands, results, settings and pure functions need no DI wrapper.

## Module boundaries

| Caller | Other modules used through contracts | Responsibility |
| --- | --- | --- |
| Identity | Billing, Voices, Speech, Support, Analytics | Sign-in bonus, voice transfer and ordered account cleanup |
| Speech | Billing, Identity, Voices, Gateway | Plans, charges, key permissions, voice samples and synthesis |
| Voices | Billing, Identity, Gateway | Quotas, training, language checks and webhook events |
| Billing, Gateway, Analytics, Support | Common | Independent operations and shared abstractions |

Use the owning module's narrow contracts for cross-module operations. For example, user lookup uses
`IUserReader`. Only sign-in requires identity providers and bonus handling. Account deletion cancels subscriptions
first. Recordings must be removed before their projects and training files before their voice.

## Recording lifecycle

1. A single order checks capacity. Batch ordering checks selected texts, plan, capacity, balance and key allowance
   before submitting the first job. Each job still has its own atomic charge.
2. `SpeechJobFactory` prepares the source text and job. `SpeechOrdering` charges the wallet, saves the text and job
   together, then publishes. Failed persistence triggers a refund. A broker failure leaves durable work for recovery.
3. The consumer claims a queued job through optimistic concurrency. `SpeechFailureHandler` handles both worker failures
   and abandoned jobs. Refunds precede a terminal failure. Webhook events are staged before saving the related status.
4. Recording reads check ownership and the key's access before opening a stream. A basic key may only read its own
   work. Library and management policies remain distinct from permission to spend tokens.

## Data boundaries

The modules share one scoped database context. Schema ownership does not imply independent transactions.
Wallet charges and refunds update API key usage and billing records together. Training admission locks the user
row when checking the quota. Keep these operations atomic when changing repository interfaces.
