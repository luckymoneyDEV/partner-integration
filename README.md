# Partner Integration BFF

A .NET 8 Backend-for-Frontend that accepts partner transactions, verifies the partner against an
(intentionally flaky) external API, and reliably hands verified transactions to RabbitMQ for the
legacy systems to consume.

```
POST /api/v1/partner/transactions
```

## Contents

- [Architecture](#architecture)
- [Resilience strategy](#resilience-strategy)
- [Security](#security)
- [Error handling](#error-handling)
- [Running it](#running-it)
- [Running the tests](#running-the-tests)
- [Assumptions](#assumptions)
- [What I'd do next](#what-id-do-next-with-more-time)

## Architecture

Four projects, each with one job:

```
src/
├── PartnerIntegrationBff.Domain          Entities, value objects. Zero dependencies.
├── PartnerIntegrationBff.Application     The use case. Depends on interfaces it doesn't implement.
├── PartnerIntegrationBff.Infrastructure  HTTP client, RabbitMQ, resilience pipelines.
└── PartnerIntegrationBff.Api             Controllers, auth, exception handling, composition root.
```

`Domain` has no package references at all — if that ever changes, the layering has been broken.
`Application` orchestrates the use case (`SubmitTransactionHandler`) against two interfaces,
`IPartnerVerificationClient` and `IMessagePublisher`, that it does not implement. `Infrastructure`
provides the concrete HTTP and RabbitMQ implementations. `Api` is a thin composition root — the
controller's entire job is mapping a `SubmitTransactionResult` to an HTTP status code; it contains
no business logic and never touches `Infrastructure` types directly.

This is what makes the handler and the resilience pipeline unit-testable without a web host or a
real broker — only the integration tests touch real infrastructure (via Testcontainers).

**Every state transition goes through a named method, never a public setter.** `PartnerTransaction`
holds its data in private fields; the only way to advance it is `MarkAsQueued()`, which enforces
the legal transition and throws `InvalidTransactionStateException` otherwise. Nothing outside the
aggregate can set `Status = ...` directly. The one place external code may read the aggregate's data
is `ToSnapshot()`, which returns an immutable projection — this is also what lets
`RabbitMqMessagePublisher` build a wire message without ever depending on the aggregate's internals.

**Zero magic strings/values.** Every literal that mattered more than once — queue and exchange
names, HTTP header names, the auth scheme name, Polly pipeline keys, error codes, the ISO 4217
allow-list — lives in exactly one named constant, enum, or options record. If you find a bare
string literal doing real work inside a `Handler`, `Controller`, or `Infrastructure` class, that's
a bug; it belongs in one of those owning types instead.

## `HttpPartnerVerificationClient`, factories, and the auth handler

The brief specifically asked whether a plain `HttpPartnerVerificationClient` is the right call, and
whether a factory client + `DelegatingHandler` would be better. Both are already how this is built:

- **`IHttpClientFactory` typed client**, registered via `AddHttpClient<IPartnerVerificationClient,
  HttpPartnerVerificationClient>(...)` — not a hand-constructed `HttpClient`. This is what gives
  pooled/rotated `SocketsHttpHandler` connections, and what makes `AddResilienceHandler` and
  `AddHttpMessageHandler<T>` composable on the same client.
- **`PartnerVerificationAuthenticationHandler : DelegatingHandler`** attaches the outbound
  credential. `HttpPartnerVerificationClient` itself contains zero header-manipulation code — it
  makes a `GET`, interprets the response, and stays that simple regardless of whether auth is a
  static API key today or OAuth2 tomorrow.
- **Handler *order* is the detail that actually matters and is easy to get backwards.** The
  registration order in `InfrastructureServiceCollectionExtensions.AddPartnerVerificationClient` is:

  ```
  caller → resilience pipeline (retry, breaker, timeouts) → auth handler → socket handler
  ```

  The auth handler sits **inside** the retry loop. That means every retry attempt re-asks
  `IPartnerVerificationCredentialProvider` for a credential — with today's static key that changes
  nothing, but it's the difference between a retry that refreshes an expired OAuth2 token and one
  that faithfully replays the same expired token three times. Getting this order backwards is the
  single most common bug in hand-rolled `DelegatingHandler` auth.
- **`IPartnerVerificationCredentialProvider`** is its own interface, separate from the handler, so
  "how we obtain a credential" (static config today, a caching OAuth2 client-credentials flow
  tomorrow) can change without touching "how we attach one to a request".

## Resilience strategy

Built on Polly v8 (`Microsoft.Extensions.Http.Resilience`), registered once in
`InfrastructureServiceCollectionExtensions` — reading that one file answers "how many times do we
retry, and when do we give up?" without grepping the codebase for `retry`.

**Partner verification pipeline** (outer to inner):

1. **Total-request timeout** — bounds the whole call including every retry and backoff.
2. **Retry** — 3 attempts, exponential backoff with jitter. Jitter matters: without it, every
   instance that failed together retries together, hitting the partner with a synchronised second
   wave exactly when it's least able to absorb one.
3. **Circuit breaker** — opens after a 50% failure rate over a rolling window (min throughput 5),
   stays open 15s, then probes. This is what "handle failures gracefully" means at a systems
   level: without it, a genuinely-down partner API turns every incoming request into 3x latency
   forever, instead of failing fast once it's clearly down.
4. **Per-attempt timeout** — so one hung attempt can't consume the whole retry budget.

A definitive rejection (partner not found → `404`) is **not** retried — retrying an answer that was
never going to change just adds latency.

**Message publish pipeline** is deliberately smaller: 2 retries, no circuit breaker. A flaky
partner API and a flaky broker are different failure modes — fast-failing on a degraded partner
protects them and us; fast-failing on the broker just hides a real outage behind a breaker when the
caller needs to be told promptly that their transaction wasn't accepted. A deterministic routing
failure (`PublishReturnException`, unroutable message) is explicitly excluded from retry — it will
still be unroutable in 150ms.

**Tested against a scripted fake, not real randomness.** `ScriptedDelegatingHandler` plays back a
queued sequence of throws/responses; the resilience tests assert retry-then-succeed,
retry-then-exhaust, no-retry-on-4xx, and circuit-open behaviour deterministically. The tests run
through the *actual* production DI registration (`AddInfrastructureServices`) with only the wire
transport swapped — they fail the moment the real pipeline configuration drifts from what they
assert, unlike a test that reimplements the policy against a bare `ResiliencePipelineBuilder`.

## Security

**HMAC-SHA256 request signing**, scheme name `PartnerHmac`, implemented as a real
`AuthenticationHandler<HmacAuthenticationOptions>` (so `[Authorize(AuthenticationSchemes = ...)]`
composes with it normally, rather than a bespoke short-circuit).

A partner signs `METHOD\nPATH\nX-Partner-Id\nX-Timestamp\nSHA256(body)` with a shared secret and
sends the result in `X-Signature`, alongside `X-Partner-Id` and `X-Timestamp`:

```
partner                                          this service
   │  POST /api/v1/partner/transactions              │
   │  X-Partner-Id: P-1001                            │
   │  X-Timestamp: 1715349000                          │
   │  X-Signature: base64(HMAC-SHA256(secret, canonical)) │
   ├──────────────────────────────────────────────────►│
   │                                                    │ look up secret for P-1001
   │                                                    │ recompute HMAC over the same canonical string
   │                                                    │ compare in constant time
   │                                                    │ reject if |now - timestamp| > 5 min (replay window)
   │◄───────────────────────────────────── 401 / 200 ──┤
```

- **Constant-time comparison** (`CryptographicOperations.FixedTimeEquals`), never `==` — an
  ordinary string comparison leaks timing information a byte at a time.
- **The body is hashed into the signature**, not sent verbatim, so tampering with the payload after
  signing invalidates it — proven by an integration test that signs one body and sends another.
- **Timestamp + method + path are all in the canonical string**, so a captured signature can't be
  replayed against a different endpoint, and an old request can't be replayed past the clock-skew
  window.
- Chosen over full OAuth2/mTLS as the pragmatic, demonstrable choice for a B2B partner
  integration exercise: no external identity provider needed to run locally, while still
  demonstrating the same reasoning (authenticate the caller, verify integrity, resist replay).

## Error handling

.NET 8's built-in `IExceptionHandler` (`GlobalExceptionHandler`, registered via
`AddExceptionHandler<T>()` + `app.UseExceptionHandler()`) — the idiomatic .NET 8 mechanism, not
hand-rolled middleware. Every error response, expected or not, is RFC 7807 `ProblemDetails` with a
stable `errorCode` and (for unhandled exceptions) a `traceId` to correlate against logs. The
exception's own message never reaches the response body — only the log does.

| Outcome | Status | Body |
|---|---|---|
| Validation failed | 422 | `errorCode: VALIDATION_ERROR` + field errors |
| Partner rejected by verification | 409 | `errorCode: PARTNER_NOT_VERIFIED` |
| Verification unavailable (retries/circuit exhausted) | 503 + `Retry-After` | `errorCode: PARTNER_VERIFICATION_UNAVAILABLE` |
| Publish not confirmed by broker | 503 + `Retry-After` | `errorCode: PUBLISH_FAILED` |
| Duplicate `transactionReference` | 200 | original `transactionId`, no second publish |
| Auth header missing/invalid/stale | 401 | — |
| Unhandled exception | 500 | `errorCode: UNEXPECTED_ERROR` + `traceId` |

## Running it

### Docker (recommended — matches the brief's "spin up a local queue" requirement)

```bash
docker compose up --build
```

Brings up the API (`:8080`) and RabbitMQ (`:5672`, management UI at `:15672`, guest/guest). The
compose file waits for RabbitMQ's own health check before starting the API, and the API exposes
`/health` for its own container health check — a liveness probe only (it does not depend on
RabbitMQ or the partner verification API being reachable, since a temporary downstream outage is
exactly what the resilience pipeline exists to absorb, not a reason to restart the process).

Swagger UI: <http://localhost:8080/swagger>

Try the endpoint (the compose file provisions partner `P-1001` with the demo secret shown below):

```bash
python3 - <<'PY'
import hashlib, hmac, base64, json, time, urllib.request

secret, partner_id, path = "compose-demo-shared-secret", "P-1001", "/api/v1/partner/transactions"
body = json.dumps({
    "partnerId": partner_id, "transactionReference": f"TXN-{int(time.time())}",
    "amount": 250.00, "currency": "USD",
    "timestamp": time.strftime("%Y-%m-%dT%H:%M:%SZ", time.gmtime()),
}).encode()
ts = str(int(time.time()))
body_hash = base64.b64encode(hashlib.sha256(body).digest()).decode()
canonical = "\n".join(["POST", path, partner_id, ts, body_hash])
sig = base64.b64encode(hmac.new(secret.encode(), canonical.encode(), hashlib.sha256).digest()).decode()

req = urllib.request.Request(f"http://localhost:8080{path}", data=body, method="POST",
    headers={"Content-Type": "application/json", "X-Partner-Id": partner_id,
             "X-Timestamp": ts, "X-Signature": sig})
with urllib.request.urlopen(req) as resp:
    print(resp.status, resp.read().decode())
PY
```

Watch the message land in RabbitMQ's management UI under queue `partner.transactions.queue`.

### Locally (`dotnet run`)

Requires the .NET 8 SDK and a running RabbitMQ (`docker run -d -p 5672:5672 -p 15672:15672
rabbitmq:3.13-management`).

```bash
dotnet run --project src/PartnerIntegrationBff.Api
```

Listens on `http://localhost:8080` (see `Properties/launchSettings.json`). The demo partner secret
for local runs lives in `appsettings.Development.json` (clearly marked as dev-only — a real
partner secret is never committed; production values come from environment variables or a secrets
manager, e.g. `PartnerHmac__PartnerSecrets__P-1001=...`).

## Running the tests

```bash
dotnet test tests/PartnerIntegrationBff.UnitTests            # 89 tests, no Docker required
dotnet test tests/PartnerIntegrationBff.IntegrationTests     # 10 tests, needs Docker (Testcontainers)
```

The integration suite starts one real RabbitMQ container (shared across the test collection —
each test gets its own randomly-named queue/exchange so tests stay independent) and hosts the real
application via `WebApplicationFactory`. It proves, over real HTTP and a real broker: a valid
signed submission is `202`'d and the message is actually consumable off the queue; a duplicate
`transactionReference` returns the original result without a second publish; validation and
partner-rejection map to `422`/`409`; and the HMAC scheme genuinely gates the endpoint (missing
headers, tampered body, wrong secret, unregistered partner, stale timestamp all `401`).

The partner verification client's real HTTP calls are rerouted back into the same in-memory
`TestServer` instead of a socket (`Server.CreateHandler()`) — the call still traverses real ASP.NET
Core routing and the mock controller, so the resilience pipeline is exercised the same way it is by
`docker compose`, just without opening a port.

### Coverage report

```bash
dotnet test tests/PartnerIntegrationBff.UnitTests --collect:"XPlat Code Coverage" --results-directory ./coverage
dotnet tool install -g dotnet-reportgenerator-globaltool   # once
reportgenerator -reports:"./coverage/**/coverage.cobertura.xml" -targetdir:"./coverage/report" -reporttypes:Html
open ./coverage/report/index.htm
```

Last measured: **`Domain` 87% line / 70% branch, `Application` 93% line / 88% branch** — the two
layers the brief asks to prioritise (validation logic and the use case orchestration).
`Infrastructure`'s resilience pipeline is covered via the deterministic scripted-handler tests
described above, not by this line-coverage number, since retry/backoff/circuit-breaker behaviour is
what actually needed proving, not line hits. `Api` line coverage is intentionally lower from the
unit suite alone — its controllers and HTTP-facing behaviour (auth, status-code mapping, the full
round trip) are covered by the integration suite instead, per the split in
[Running the tests](#running-the-tests).

## Assumptions

Explicit calls made where the brief leaves room, matching the design plan:

1. **Duplicate `transactionReference`** is treated as an idempotency key — a second submission
   returns the original result (`200`) rather than an error, with no second publish.
2. **Message broker: RabbitMQ**, matching "spin up a local queue" and the client ecosystem.
3. **Partner verification returns "not verified" (not a timeout)** → `409 Conflict`, distinct from
   a validation error (`422`) or an infrastructure failure (`503`).
4. **Publish not confirmed after partner verification succeeds** → synchronous `503` +
   `Retry-After`. No outbox/background-retry — a deliberate scope cut for a 2–3h exercise, with the
   seam (`IMessagePublisher`) left clean to add one.
5. **Security: HMAC request signing** rather than full OAuth2/mTLS — see [Security](#security).
6. **Currency validation**: an in-memory ISO 4217 allow-list (~25 common codes) inside
   `CurrencyCode`, not a NuGet dependency or external service.
7. **Response semantics**: `202 Accepted` with `{ transactionId, status: "Queued" }` — this is a
   BFF fronting asynchronous downstream processing, not confirming the transaction is settled.

## What I'd do next (with more time)

- **Outbox pattern** for exactly-once delivery to the broker, if that becomes a hard requirement —
  the current design fails the request synchronously on an unconfirmed publish rather than risking
  a silently lost message, but a transactional outbox would let it succeed durably even through a
  broker outage.
- **Redis-backed idempotency store** in place of the in-memory `ConcurrentDictionary` — survives a
  restart and works across multiple instances (the in-memory version is explicit about this
  limitation in its own doc comment).
- **Real partner registry / ISO 4217 source** as external services rather than in-process
  allow-lists, once there's a system of record for either.
- **Structured logging (Serilog) + OpenTelemetry tracing** across the retry/circuit-breaker
  boundary — genuinely valuable for debugging this exact flaky-dependency shape in production, and
  currently the weakest-covered part of the observability story.
- **Dependency health checks** (RabbitMQ, partner verification) surfaced as a separate `/health/ready`
  readiness probe, distinct from the liveness probe this service ships today.
