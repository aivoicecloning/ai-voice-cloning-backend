# Backend architecture

Domain owns entities and their invariants. Application defines use cases and the ports that adapters implement.
Infrastructure contains EF Core, messaging, storage, mail and external service clients.
The API and worker reference Infrastructure to assemble their hosts.

The public surface consists of use cases, data types and adapter contracts. Internal contracts such as
`ISpeechSubmission` serve callers inside Application. Ordinary entities, commands, results, settings and pure
functions need no DI wrapper.

## File layout

Every top-level type of Application, Api and Infrastructure has its own file with the name of the type. Private nested
types stay with their owner. The feature module is the main folder of Application. Inside it files are grouped by role:

| Folder | Contents |
| --- | --- |
| `Abstractions/` | Interfaces that Application itself implements |
| `Abstractions/Ports/` | Interfaces that Infrastructure implements: repositories, queue, external services |
| `Contracts/` | Commands, results, enums, events and exceptions of the ports |
| `Services/` | Implementations of the use cases |
| `Policies/`, `Processing/`, `Validation/`, `Training/` | Implementations with a narrower role, where a module has them |
| root of the module | `DependencyInjection.cs` and `*Options.cs` |

`Common` has no ports. Its shared parts are in `Abstractions/`, `Exceptions/` and `Models/`. Api keeps request and response
types in `Contracts/<module>/`. Create a folder only when there is something to put into it.

Namespaces stop at the module: `Speech/Services/ProjectService.cs` belongs to `VoiceCloning.Application.Speech`.
Folders help people to find a file, a namespace marks the boundary of a module. Repeating the folders in it would only
add usings. `SourceLayoutTests` checks the layout.

## Module boundaries

| Caller | Other modules used through contracts | Responsibility |
| --- | --- | --- |
| Identity | Billing, Voices, Speech, Support, Analytics | Sign-in bonus, voice transfer and ordered account cleanup |
| Speech | Analytics, Billing, Identity, Voices, Gateway | Usage counts, plans, charges, key permissions, voice samples and synthesis |
| Voices | Analytics, Billing, Identity, Gateway | Usage counts, quotas, training, language checks and webhook events |
| Billing, Gateway, Analytics, Support | Common | Independent operations and shared abstractions |

Use the owning module's narrow contracts for cross-module operations. For example, user lookup uses
`IUserReader`. Only sign-in requires identity providers and bonus handling. Account deletion cancels subscriptions
first. Recordings must be removed before their projects and training files before their voice.

## Recording lifecycle

1. A single order checks capacity. Batch ordering checks selected texts, plan, capacity, balance and key allowance
   before submitting the first job. Each job still has its own atomic charge.
2. `SpeechJobFactory` prepares the source text and job. `SpeechOrdering` charges the wallet, saves the text and job
   together, then publishes. Failed persistence triggers a refund. A broker failure leaves durable work for recovery.
3. The consumer takes as many jobs as `IGatewayCapacity` allows and marks them alive every minute through
   `ISpeechHeartbeat`, in a table of its own so that the row version of the job stays the same. It claims a queued job through optimistic concurrency. `SpeechFailureHandler` handles both worker failures
   and abandoned jobs. Refunds precede a terminal failure. Webhook events are staged before saving the related status.
4. Recording reads check ownership and the key's access before opening a stream. A basic key may only read its own
   work. Library and management policies remain distinct from permission to spend tokens.

## Data boundaries

The modules share one scoped database context. Schema ownership does not imply independent transactions.
Wallet charges and refunds update API key usage and billing records together. Training admission locks the user
row when checking the quota. Keep these operations atomic when changing repository interfaces.
